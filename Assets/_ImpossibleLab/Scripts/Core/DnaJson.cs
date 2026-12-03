using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    public sealed class ValidationReport
    {
        public InventionDna Dna;
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public bool IsValid => Errors.Count == 0 && Dna != null;
        public string Summary => IsValid
            ? (Warnings.Count == 0 ? "検証OK" : $"検証OK・{Warnings.Count} 件を補正")
            // エラーの文には AI が書いた値（部品の種類・機能の名前など）がそのまま入るので、画面で書式のタグとして読まれないようにする
            : string.Join(" / ", Errors.Take(3).Select(PlainText.Of));
    }

    /// <summary>
    /// 発明DNAのJSON入出力とスキーマ検証（仕様5.2, 24.3）。
    /// AI出力・保存ファイル・サンプルはすべてここを通る。データとしてのみ扱い、コードやパスは実行しない。
    /// </summary>
    public static class DnaJson
    {
        public const int MaxJsonLength = 32 * 1024;
        static readonly Regex IdPattern = new Regex("^[a-z0-9][a-z0-9_-]{0,47}$");
        static readonly HashSet<string> RootFieldsV1 = new HashSet<string>
        { "schemaVersion", "id", "name", "category", "purpose", "mode", "appearance", "parts", "behaviors", "constraints", "revision", "parentRevision", "overview", "scenes", "users" };
        static readonly HashSet<string> RootFieldsV2 = new HashSet<string>
        { "schemaVersion", "id", "name", "purpose", "tags", "mount", "appearance", "mode", "parts", "behaviors", "functionMap", "constraints", "revision", "parentRevision", "overview", "scenes", "users" };
        static readonly HashSet<string> RootFieldsV3 = new HashSet<string>(RootFieldsV2) { "program" };
        // role（部品の役割の説明）はどの版でも書ける（表示だけの文。見本の設計図にも書く）
        static readonly HashSet<string> PartFieldsV1 = new HashSet<string> { "id", "type", "position", "scale", "role" };
        static readonly HashSet<string> PartFieldsV2 = new HashSet<string> { "id", "type", "shape", "material", "position", "scale", "role" };
        static readonly HashSet<string> PartFieldsV3 = new HashSet<string>(PartFieldsV2) { "joint", "model" };
        static readonly HashSet<string> NeedFields = new HashSet<string> { "need", "blocks", "metrics", "status", "note", "how" };
        static readonly HashSet<string> BehaviorFields = new HashSet<string> { "type", "targetPart", "parameters" };
        static readonly HashSet<string> ConstraintFields = new HashSet<string> { "maxParts", "maxSpeed" };

        public static bool IsSafeId(string id) => id != null && IdPattern.IsMatch(id);

        public static ValidationReport Parse(string json)
        {
            var report = new ValidationReport();
            if (string.IsNullOrWhiteSpace(json)) { report.Errors.Add("設計データが空です"); return report; }
            if (json.Length > MaxJsonLength) { report.Errors.Add("設計データが大きすぎます"); return report; }
            JToken token;
            try
            {
                using (var reader = new JsonTextReader(new System.IO.StringReader(json)) { DateParseHandling = DateParseHandling.None, MaxDepth = 16 })
                {
                    token = JToken.ReadFrom(reader);
                    if (reader.Read()) { report.Errors.Add("JSONの後ろに余分なデータがあります"); return report; }
                }
            }
            catch (JsonException e)
            {
                report.Errors.Add("JSON構文エラー: " + Shorten(e.Message));
                return report;
            }
            if (!(token is JObject obj)) { report.Errors.Add("ルートがオブジェクトではありません"); return report; }
            return Validate(obj, report);
        }

        static ValidationReport Validate(JObject root, ValidationReport r)
        {
            var dna = new InventionDna();
            var sv = Int(root, "schemaVersion", r, required: true);
            if (sv.HasValue && sv.Value != 1 && sv.Value != 2 && sv.Value != 3)
            { r.Errors.Add($"schemaVersion {sv.Value} は非対応です（対応: 1, 2, 3）"); return r; }
            int version = sv ?? InventionDna.CurrentSchemaVersion;
            RejectUnknown(root, version == 1 ? RootFieldsV1 : version == 2 ? RootFieldsV2 : RootFieldsV3, "ルート", r);

            dna.Id = Str(root, "id", r, true, LabCatalog.MaxIdLength) ?? "";
            if (dna.Id.Length > 0 && !IsSafeId(dna.Id)) r.Errors.Add("id は英小文字・数字・-・_ のみ使用できます");
            dna.Name = Str(root, "name", r, true, LabCatalog.MaxNameLength) ?? "";
            dna.Purpose = Str(root, "purpose", r, true, LabCatalog.MaxPurposeLength) ?? "";
            dna.Overview = Explain(root, "overview", LabCatalog.MaxOverviewLength, r);
            dna.Users = Explain(root, "users", LabCatalog.MaxUsersLength, r);
            ParseScenes(root, dna, r);
            if (version == 1)
            {
                string cat = Str(root, "category", r, true, 32) ?? "";
                if (cat.Length > 0 && LabCatalog.Category(cat) == null) r.Errors.Add($"未対応のカテゴリ: {cat}");
                else dna.Category = cat;
            }
            else
            {
                ParseTags(root, dna, r);
                var mount = Str(root, "mount", r, true, 16);
                if (mount != null && LabCatalog.Mount(mount) == null) r.Errors.Add($"未対応の取り付け位置: {mount}（使用可能: {string.Join(", ", LabCatalog.Mounts.Select(m => m.Id))}）");
                else if (mount != null) dna.Mount = mount;
            }
            var mode = Str(root, "mode", r, false, 16);
            if (mode != null && !LabModes.IsValid(mode)) r.Errors.Add($"mode の値が未対応です: {mode}");
            dna.Mode = mode != null && LabModes.IsValid(mode) ? mode : LabModes.Dream;
            var look = Str(root, "appearance", r, false, 32);
            if (look != null && LabCatalog.Appearance(look) == null) r.Errors.Add($"未対応の外観: {look}");
            dna.Appearance = look != null && LabCatalog.Appearance(look) != null ? look : LabCatalog.DefaultAppearance;

            var rev = Int(root, "revision", r, required: false);
            dna.Revision = rev.HasValue ? rev.Value : 1;
            if (dna.Revision < 1 || dna.Revision > 100000) r.Errors.Add("revision が範囲外です");
            if (root.TryGetValue("parentRevision", out var pr) && pr.Type != JTokenType.Null)
            {
                if (pr.Type != JTokenType.Integer) r.Errors.Add("parentRevision は整数か null です");
                else dna.ParentRevision = pr.Value<int>();
            }

            if (root.TryGetValue("constraints", out var ct))
            {
                if (ct is JObject cobj)
                {
                    RejectUnknown(cobj, ConstraintFields, "constraints", r);
                    var mp = Int(cobj, "maxParts", r, false);
                    if (mp.HasValue) dna.Constraints.MaxParts = ClampInt(mp.Value, 1, InventionConstraints.HardMaxParts, "constraints.maxParts", r);
                    var ms = Num(cobj, "maxSpeed", r, false);
                    if (ms.HasValue) dna.Constraints.MaxSpeed = Clamp(ms.Value, 0.1f, 3f, "constraints.maxSpeed", r);
                }
                else r.Errors.Add("constraints はオブジェクトです");
            }

            ParseParts(root, dna, r, version);
            ParseBehaviors(root, dna, r);
            PartModels.ApplySpecLimits(dna, r);
            if (version == 1) dna.Mount = InferMount(dna);
            else ParseFunctionMap(root, dna, r);
            if (version >= 3)
            {
                MotionProgramJson.ValidateJoints(dna, r);
                if (r.Errors.Count == 0 && root.TryGetValue("program", out var prog)) dna.Program = MotionProgramJson.ParseProgram(prog, dna, r);
            }
            dna.SchemaVersion = InventionDna.CurrentSchemaVersion; // v1・v2 は読み込み時に v3 へ変換する（追加の項目は空）
            if (r.Errors.Count == 0) { HeadForm.SyncHeight(dna); MassBudget.SyncCanopy(dna); r.Dna = dna; }
            return r;
        }

        /// <summary>v1 には取り付け位置がないため、機能から推定する（docs/GENERAL_INVENTION_DESIGN.md 2章）。</summary>
        public static string InferMount(InventionDna dna)
        {
            if (dna.FindBehavior("follow_head") != null) return "head";
            if (dna.FindBehavior("follow_user") != null) return "ground";
            if (dna.FindBehavior("hover") != null) return dna.Category == "mobility" ? "foot" : "air";
            return "fixed";
        }

        /// <summary>使う場面のタグ（任意）。知らない場面・重なりは警告して外す（表示だけに使うので、設計は止めない）。</summary>
        static void ParseScenes(JObject root, InventionDna dna, ValidationReport r)
        {
            if (!root.TryGetValue("scenes", out var t) || t.Type == JTokenType.Null) return;
            if (!(t is JArray arr)) { r.Errors.Add("scenes は配列です"); return; }
            foreach (var x in arr)
            {
                var id = x.Type == JTokenType.String ? x.Value<string>() : null;
                if (id == null || LabCatalog.Scene(id) == null) { r.Warnings.Add($"未対応の場面を外しました: {Shorten(id ?? x.ToString())}"); continue; }
                if (dna.Scenes.Contains(id) || dna.Scenes.Count >= LabCatalog.MaxScenes) continue;
                dna.Scenes.Add(id);
            }
        }

        static void ParseTags(JObject root, InventionDna dna, ValidationReport r)
        {
            if (!root.TryGetValue("tags", out var t) || !(t is JArray arr)) { r.Errors.Add("tags（分類タグの配列）がありません"); return; }
            if (arr.Count == 0 || arr.Count > LabCatalog.MaxTags) { r.Errors.Add($"tags は1〜{LabCatalog.MaxTags}個です"); return; }
            foreach (var item in arr)
            {
                if (item.Type != JTokenType.String) { r.Errors.Add("tags は文字列の配列です"); return; }
                string tag = item.Value<string>();
                if (LabCatalog.Tag(tag) == null) { r.Errors.Add($"未対応のタグ: {Shorten(tag)}（使用可能: {string.Join(", ", LabCatalog.Tags.Select(x => x.Id))}）"); continue; }
                if (dna.Tags.Contains(tag)) { r.Errors.Add($"タグが重複しています: {tag}"); continue; }
                dna.Tags.Add(tag);
            }
        }

        static void ParseFunctionMap(JObject root, InventionDna dna, ValidationReport r)
        {
            if (!root.TryGetValue("functionMap", out var t) || t.Type == JTokenType.Null) return;
            if (!(t is JArray arr)) { r.Errors.Add("functionMap は配列です"); return; }
            if (arr.Count > LabCatalog.MaxFunctionNeeds) { r.Errors.Add($"functionMap は{LabCatalog.MaxFunctionNeeds}件までです"); return; }
            for (int i = 0; i < arr.Count; i++)
            {
                string at = $"functionMap[{i}]";
                if (!(arr[i] is JObject o)) { r.Errors.Add(at + " がオブジェクトではありません"); continue; }
                RejectUnknown(o, NeedFields, at, r);
                var n = new FunctionNeed
                {
                    Need = Str(o, "need", r, true, LabCatalog.MaxNeedLength, at) ?? "",
                    Status = Str(o, "status", r, true, 16, at) ?? "",
                    Note = Str(o, "note", r, false, LabCatalog.MaxNoteLength, at) ?? "",
                    How = Explain(o, "how", LabCatalog.MaxHowLength, r, at),
                };
                if (n.Status.Length > 0 && !LabCatalog.FunctionStatuses.Contains(n.Status)) r.Errors.Add($"{at}.status が不正です: {Shorten(n.Status)}");
                if (o.TryGetValue("blocks", out var bt) && bt.Type != JTokenType.Null)
                {
                    if (!(bt is JArray blocks) || blocks.Count > LabCatalog.MaxBehaviors) { r.Errors.Add($"{at}.blocks は{LabCatalog.MaxBehaviors}件までの配列です"); continue; }
                    foreach (var b in blocks)
                    {
                        string type = b.Type == JTokenType.String ? b.Value<string>() : null;
                        if (type == null || dna.FindBehavior(type) == null) { r.Errors.Add($"{at}.blocks にこの発明に無い機能があります: {Shorten(type ?? b.ToString())}"); continue; }
                        if (!n.Blocks.Contains(type)) n.Blocks.Add(type);
                    }
                }
                if (o.TryGetValue("metrics", out var mt) && mt.Type != JTokenType.Null)
                {
                    if (!(mt is JArray mets) || mets.Count > ExperimentCatalog.MaxMetrics) { r.Errors.Add($"{at}.metrics は{ExperimentCatalog.MaxMetrics}件までの配列です"); continue; }
                    foreach (var m in mets)
                    {
                        string key = m.Type == JTokenType.String ? m.Value<string>() : null;
                        if (key == null || ExperimentCatalog.Metric(key) == null) { r.Errors.Add($"{at}.metrics に未対応の計測項目があります: {Shorten(key ?? m.ToString())}"); continue; }
                        if (!n.Metrics.Contains(key)) n.Metrics.Add(key);
                    }
                }
                if (n.Status == "unverifiable" && n.Note.Length == 0) r.Errors.Add($"{at}：検証できない要望には理由（note）が必要です");
                // 「動きを見せる」は動作プログラムの動き（関節など）で見せるので、機能ブロックがなくてもよい（仕様 28.7）。プログラムのない発明では機能が必要
                bool shownByProgram = n.Status == "demonstrated" && root.TryGetValue("program", out var pg) && pg.Type == JTokenType.Object;
                if ((n.Status == "simulated" || n.Status == "simplified" || n.Status == "demonstrated") && n.Blocks.Count == 0 && n.Metrics.Count == 0 && !shownByProgram) r.Errors.Add($"{at}：検証する要望には対応する機能（blocks）か計測項目（metrics）が必要です");
                dna.FunctionMap.Add(n);
            }
        }

        static void ParseParts(JObject root, InventionDna dna, ValidationReport r, int version)
        {
            if (!root.TryGetValue("parts", out var pt) || !(pt is JArray parts)) { r.Errors.Add("parts（部品配列）がありません"); return; }
            if (parts.Count == 0) { r.Errors.Add("部品が1つもありません"); return; }
            if (parts.Count > dna.Constraints.MaxParts) { r.Errors.Add($"部品数 {parts.Count} が上限 {dna.Constraints.MaxParts} を超えています"); return; }
            var ids = new HashSet<string>();
            for (int i = 0; i < parts.Count; i++)
            {
                string at = $"parts[{i}]";
                if (!(parts[i] is JObject po)) { r.Errors.Add(at + " がオブジェクトではありません"); continue; }
                RejectUnknown(po, version == 1 ? PartFieldsV1 : version == 2 ? PartFieldsV2 : PartFieldsV3, at, r);
                var p = new PartSpec();
                p.Id = Str(po, "id", r, true, LabCatalog.MaxIdLength, at) ?? "";
                if (p.Id.Length > 0 && !IsSafeId(p.Id)) r.Errors.Add($"{at}.id が不正です");
                if (p.Id.Length > 0 && !ids.Add(p.Id)) r.Errors.Add($"部品 id が重複しています: {p.Id}");
                p.Type = Str(po, "type", r, true, 32, at) ?? "";
                var info = LabCatalog.Part(p.Type);
                if (p.Type.Length > 0 && info == null) r.Errors.Add($"未対応の部品タイプ: {p.Type}（使用可能: {string.Join(", ", LabCatalog.PartTypeIds)}）");
                if (version >= 2)
                {
                    var shape = Str(po, "shape", r, false, 16, at);
                    if (shape != null && LabCatalog.Shape(shape) == null) r.Errors.Add($"{at}.shape が未対応です: {shape}（使用可能: {string.Join(", ", LabCatalog.Shapes.Select(x => x.Id))}）");
                    else if (shape != null)
                    {
                        p.Shape = shape;
                        var fixedShape = LabCatalog.FixShape(p.Type, shape);
                        if (fixedShape != null)
                        {
                            r.Warnings.Add($"{at} の{info?.LabelJa ?? p.Type}は{LabCatalog.Shape(shape)?.LabelJa ?? shape}にできないので、{LabCatalog.Shape(fixedShape)?.LabelJa ?? fixedShape}にしました");
                            p.Shape = fixedShape;
                        }
                    }
                    var mat = Str(po, "material", r, false, 16, at);
                    if (mat != null && LabCatalog.Material(mat) == null) r.Errors.Add($"{at}.material が未対応です: {mat}（使用可能: {string.Join(", ", LabCatalog.Materials.Select(x => x.Id))}）");
                    else if (mat != null) p.Material = mat;
                }
                var pos = Vec(po, "position", r, at, true);
                if (pos.HasValue)
                {
                    var v = pos.Value;
                    p.Position = new Vector3(
                        Clamp(v.x, -LabCatalog.PositionLimitXZ, LabCatalog.PositionLimitXZ, at + ".position.x", r),
                        Clamp(v.y, LabCatalog.PositionMinY, LabCatalog.PositionMaxY, at + ".position.y", r),
                        Clamp(v.z, -LabCatalog.PositionLimitXZ, LabCatalog.PositionLimitXZ, at + ".position.z", r));
                }
                var sc = Vec(po, "scale", r, at, true);
                if (sc.HasValue && info != null)
                {
                    var v = sc.Value;
                    p.Scale = new Vector3(
                        Clamp(v.x, info.MinScale, info.MaxScale, at + ".scale.x", r),
                        Clamp(v.y, info.MinScale, info.MaxScale, at + ".scale.y", r),
                        Clamp(v.z, info.MinScale, info.MaxScale, at + ".scale.z", r));
                }
                p.Role = Explain(po, "role", LabCatalog.MaxRoleLength, r, at);
                if (version >= 3) ParseModel(po, p, r, at);
                if (version >= 3 && po.TryGetValue("joint", out var jt) && jt.Type != JTokenType.Null) p.Joint = MotionProgramJson.ParseJoint(jt, at + ".joint", r);
                dna.Parts.Add(p);
            }
        }

        /// <summary>
        /// 品番（任意）。無い品番・種類の違う品番は外して警告にする（設計は拒否しない）。
        /// 品番の形と部品の形が違うときは、品番の形にそろえる（見た目と重さの見積もりを品番に合わせるため）。
        /// </summary>
        static void ParseModel(JObject po, PartSpec p, ValidationReport r, string at)
        {
            var id = Str(po, "model", r, false, PartModels.MaxIdLength, at);
            if (string.IsNullOrEmpty(id)) return;
            var m = PartModels.Find(id);
            if (m == null) { r.Warnings.Add($"{at}.model の品番 {id} は無いので外しました"); return; }
            if (m.Type != p.Type) { r.Warnings.Add($"{at}.model の品番 {id} は {LabCatalog.Part(m.Type)?.LabelJa ?? m.Type} 用なので外しました"); return; }
            p.Model = m.Id;
            if (p.ShapeOrDefault != m.Shape)
            {
                r.Warnings.Add($"{at} の形を品番「{m.LabelJa}」に合わせて {LabCatalog.Shape(m.Shape)?.LabelJa ?? m.Shape} にしました");
                p.Shape = m.Shape;
            }
        }

        static void ParseBehaviors(JObject root, InventionDna dna, ValidationReport r)
        {
            if (!root.TryGetValue("behaviors", out var bt) || !(bt is JArray arr)) { r.Errors.Add("behaviors（動作配列）がありません"); return; }
            if (arr.Count > LabCatalog.MaxBehaviors) { r.Errors.Add($"動作数が上限 {LabCatalog.MaxBehaviors} を超えています"); return; }
            var seen = new HashSet<string>();
            for (int i = 0; i < arr.Count; i++)
            {
                string at = $"behaviors[{i}]";
                if (!(arr[i] is JObject bo)) { r.Errors.Add(at + " がオブジェクトではありません"); continue; }
                RejectUnknown(bo, BehaviorFields, at, r);
                var b = new BehaviorSpec { Type = Str(bo, "type", r, true, 32, at) ?? "" };
                var info = LabCatalog.Behavior(b.Type);
                if (info == null)
                {
                    if (b.Type.Length > 0)
                        r.Errors.Add($"未対応の機能: {b.Type}（使用可能: {string.Join(", ", LabCatalog.BehaviorTypeIds)}）");
                    continue;
                }
                if (!seen.Add(b.Type)) r.Errors.Add($"機能が重複しています: {b.Type}");

                b.TargetPart = Str(bo, "targetPart", r, false, LabCatalog.MaxIdLength, at);
                if (info.RequiresTargetPart && b.TargetPart == null)
                {
                    var auto = dna.Parts.FirstOrDefault(p => info.AllowedTargetTypes.Contains(p.Type));
                    if (auto != null) { b.TargetPart = auto.Id; r.Warnings.Add($"{b.Type} の対象部品を {auto.Id} に自動設定しました"); }
                    else r.Errors.Add($"{info.LabelJa}（{b.Type}）には {string.Join("/", info.AllowedTargetTypes)} 部品が必要です");
                }
                if (b.TargetPart != null)
                {
                    var target = dna.FindPart(b.TargetPart);
                    if (target == null) r.Errors.Add($"{b.Type} の対象部品 {b.TargetPart} が存在しません");
                    else if (info.AllowedTargetTypes.Length > 0 && !info.AllowedTargetTypes.Contains(target.Type))
                        r.Errors.Add($"{b.Type} は {target.Type} 部品に接続できません");
                }

                JObject po = null;
                if (bo.TryGetValue("parameters", out var ptok))
                {
                    po = ptok as JObject;
                    if (po == null) r.Errors.Add($"{at}.parameters はオブジェクトです");
                }
                if (po != null)
                    foreach (var prop in po.Properties())
                        if (info.Param(prop.Name) == null)
                            r.Errors.Add($"{b.Type} に未対応のパラメータ: {prop.Name}");
                foreach (var pinfo in info.Parameters)
                {
                    float? v = po != null ? Num(po, pinfo.Key, r, false, $"{at}.parameters") : null;
                    b.Parameters[pinfo.Key] = v.HasValue ? Clamp(v.Value, pinfo.Min, pinfo.Max, $"{b.Type}.{pinfo.Key}", r) : pinfo.Default;
                }
                dna.Behaviors.Add(b);
            }
        }

        // ---------- serialize ----------
        public static string ToJson(InventionDna dna, Formatting formatting = Formatting.Indented) => ToJObject(dna).ToString(formatting);

        public static JObject ToJObject(InventionDna dna)
        {
            var parts = new JArray();
            foreach (var p in dna.Parts)
            {
                var po = new JObject
                {
                    ["id"] = p.Id, ["type"] = p.Type, ["shape"] = p.ShapeOrDefault, ["material"] = p.MaterialOrDefault,
                    ["position"] = V(p.Position), ["scale"] = V(p.Scale),
                };
                if (p.Joint != null) po["joint"] = MotionProgramJson.JointToJson(p.Joint);
                if (!string.IsNullOrEmpty(p.Role)) po["role"] = p.Role;
                if (!string.IsNullOrEmpty(p.Model)) po["model"] = p.Model;
                parts.Add(po);
            }
            var needs = new JArray();
            foreach (var n in dna.FunctionMap)
            {
                var no = new JObject { ["need"] = n.Need, ["blocks"] = new JArray(n.Blocks), ["status"] = n.Status };
                if (n.Metrics.Count > 0) no["metrics"] = new JArray(n.Metrics);
                if (!string.IsNullOrEmpty(n.Note)) no["note"] = n.Note;
                if (!string.IsNullOrEmpty(n.How)) no["how"] = n.How;
                needs.Add(no);
            }
            var behaviors = new JArray();
            foreach (var b in dna.Behaviors)
            {
                var bo = new JObject { ["type"] = b.Type };
                if (b.TargetPart != null) bo["targetPart"] = b.TargetPart;
                var po = new JObject();
                foreach (var kv in b.Parameters.OrderBy(k => k.Key, StringComparer.Ordinal)) po[kv.Key] = Round(kv.Value);
                bo["parameters"] = po;
                behaviors.Add(bo);
            }
            var root = new JObject
            {
                ["schemaVersion"] = InventionDna.CurrentSchemaVersion, ["id"] = dna.Id, ["name"] = dna.Name,
                ["purpose"] = dna.Purpose, ["tags"] = new JArray(dna.Tags), ["mount"] = dna.Mount ?? "fixed",
                ["appearance"] = dna.Appearance ?? LabCatalog.DefaultAppearance, ["mode"] = dna.Mode,
                ["parts"] = parts, ["behaviors"] = behaviors, ["functionMap"] = needs,
                ["constraints"] = new JObject { ["maxParts"] = dna.Constraints.MaxParts, ["maxSpeed"] = Round(dna.Constraints.MaxSpeed) },
                ["revision"] = dna.Revision,
                ["parentRevision"] = dna.ParentRevision.HasValue ? new JValue(dna.ParentRevision.Value) : JValue.CreateNull(),
            };
            if (dna.Program != null) root["program"] = MotionProgramJson.ProgramToJson(dna.Program);
            if (!string.IsNullOrEmpty(dna.Overview)) root["overview"] = dna.Overview;
            if (dna.Scenes.Count > 0) root["scenes"] = new JArray(dna.Scenes);
            if (!string.IsNullOrEmpty(dna.Users)) root["users"] = dna.Users;
            return root;
        }

        static JArray V(Vector3 v) => new JArray(Round(v.x), Round(v.y), Round(v.z));
        static double Round(float f) => Math.Round(f, 4);

        // ---------- helpers ----------
        static void RejectUnknown(JObject o, HashSet<string> allowed, string at, ValidationReport r)
        {
            foreach (var p in o.Properties())
                if (!allowed.Contains(p.Name)) r.Errors.Add($"{at} に未知のフィールド: {Shorten(p.Name)}");
        }

        /// <summary>
        /// 説明の文（任意）。表示だけに使うので、長すぎる分は切り詰め、改行と &lt; &gt; は表示の書式として解釈されないよう置き換える（設計は拒否しない）。
        /// </summary>
        static string Explain(JObject o, string key, int maxLen, ValidationReport r, string at = null)
        {
            if (!o.TryGetValue(key, out var t) || t.Type == JTokenType.Null) return "";
            if (t.Type != JTokenType.String) { r.Errors.Add($"{(at == null ? key : at + "." + key)} は文字列です"); return ""; }
            return ExplainText(t.Value<string>(), maxLen);
        }

        /// <summary>説明の文を表示用に整える（改行・タブを空白に、&lt; &gt; を全角に、長すぎる分を切り詰め）。</summary>
        public static string ExplainText(string text, int maxLen)
        {
            var s = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Replace('<', '＜').Replace('>', '＞').Trim();
            return s.Length > maxLen ? s.Substring(0, maxLen) : s;
        }

        static string Str(JObject o, string key, ValidationReport r, bool required, int maxLen, string at = null)
        {
            string label = at == null ? key : at + "." + key;
            if (!o.TryGetValue(key, out var t) || t.Type == JTokenType.Null)
            {
                if (required) r.Errors.Add($"必須項目 {label} がありません");
                return null;
            }
            if (t.Type != JTokenType.String) { r.Errors.Add($"{label} は文字列です"); return null; }
            // 名前や説明は画面に出すので、書式のタグとして読まれる山かっこと制御文字を普通の文字にする
            var s = PlainText.Of(t.Value<string>().Trim());
            if (required && s.Length == 0) { r.Errors.Add($"{label} が空です"); return null; }
            if (s.Length > maxLen) { r.Errors.Add($"{label} が長すぎます（最大{maxLen}文字）"); return null; }
            return s;
        }

        static int? Int(JObject o, string key, ValidationReport r, bool required)
        {
            if (!o.TryGetValue(key, out var t) || t.Type == JTokenType.Null)
            {
                if (required) r.Errors.Add($"必須項目 {key} がありません");
                return null;
            }
            if (t.Type != JTokenType.Integer) { r.Errors.Add($"{key} は整数です"); return null; }
            try { return t.Value<int>(); }
            catch (OverflowException) { r.Errors.Add($"{key} が範囲外です"); return null; }
        }

        static float? Num(JObject o, string key, ValidationReport r, bool required, string at = null)
        {
            string label = at == null ? key : at + "." + key;
            if (!o.TryGetValue(key, out var t) || t.Type == JTokenType.Null)
            {
                if (required) r.Errors.Add($"必須項目 {label} がありません");
                return null;
            }
            if (t.Type != JTokenType.Integer && t.Type != JTokenType.Float) { r.Errors.Add($"{label} は数値です"); return null; }
            double d = t.Value<double>();
            if (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) > 1e6) { r.Errors.Add($"{label} が不正な数値です"); return null; }
            return (float)d;
        }

        static Vector3? Vec(JObject o, string key, ValidationReport r, string at, bool required)
        {
            if (!o.TryGetValue(key, out var t)) { if (required) r.Errors.Add($"必須項目 {at}.{key} がありません"); return null; }
            if (!(t is JArray a) || a.Count != 3) { r.Errors.Add($"{at}.{key} は数値3つの配列です"); return null; }
            var f = new float[3];
            for (int i = 0; i < 3; i++)
            {
                if (a[i].Type != JTokenType.Integer && a[i].Type != JTokenType.Float) { r.Errors.Add($"{at}.{key} に数値以外があります"); return null; }
                double d = a[i].Value<double>();
                if (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) > 1e6) { r.Errors.Add($"{at}.{key} が不正な数値です"); return null; }
                f[i] = (float)d;
            }
            return new Vector3(f[0], f[1], f[2]);
        }

        static float Clamp(float v, float min, float max, string label, ValidationReport r)
        {
            if (v < min || v > max)
            {
                float c = Mathf.Clamp(v, min, max);
                r.Warnings.Add($"{label} を {v.ToString("0.###", CultureInfo.InvariantCulture)} → {c.ToString("0.###", CultureInfo.InvariantCulture)} に制限しました");
                return c;
            }
            return v;
        }

        static int ClampInt(int v, int min, int max, string label, ValidationReport r)
        {
            if (v < min || v > max) { r.Warnings.Add($"{label} を {v} → {Mathf.Clamp(v, min, max)} に制限しました"); return Mathf.Clamp(v, min, max); }
            return v;
        }

        static string Shorten(string s) => s.Length > 80 ? s.Substring(0, 80) + "…" : s;
    }
}
