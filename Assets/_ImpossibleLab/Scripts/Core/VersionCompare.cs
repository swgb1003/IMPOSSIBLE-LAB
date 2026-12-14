using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 版どうしを比べる（2026-12-14、SERVICE_READINESS 137）。編集の画面の「版の一覧」で、2 つの版の違いと実験の結果を並べ、
    /// 選んだ版の中身で新しい版を作るのに使う。前は「元に戻す」で 1 段ずつ捨てるしかなく、前の版と比べる手段も無かった。
    /// 名前と外観は比べない（名前は全部の版で同じ。外観は版を増やさずに変えるので、前の版の外観は記録ではない）。
    /// </summary>
    public static class VersionCompare
    {
        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        /// <summary>比べない項目（版の番号・親の版・名前・外観）。</summary>
        static readonly string[] Ignored = { "revision", "parentRevision", "name", "appearance" };

        /// <summary>細かく比べない項目の呼び名（違えば「〜が違います」とだけ出す）。</summary>
        static readonly (string Key, string Label)[] Other =
        {
            ("purpose", "目的"), ("tags", "分類"), ("mount", "付け方"), ("mode", "実験のモード"), ("constraints", "部品の数と速さの上限"),
            ("functionMap", "機能の対応"), ("overview", "概要"), ("scenes", "使う場面"), ("users", "使う人"),
        };

        /// <summary>版の一覧に出す版：今の版に至る版（履歴と今の版）を古い順に。元に戻して捨てた版は中身が残っていないので出ない。</summary>
        public static List<InventionDna> Lineage(SavedInvention inv)
        {
            if (inv?.Current == null) return new List<InventionDna>();
            return inv.History.Where(h => h != null).Concat(new[] { inv.Current })
                .GroupBy(d => d.Revision).Select(g => g.Last()).OrderBy(d => d.Revision).ToList();
        }

        /// <summary>その版の最後の実験（重さと電力を入れた計算）。無ければ null。</summary>
        public static RainExperimentResult LastResult(SavedInvention inv, int revision) =>
            inv?.Experiments.LastOrDefault(e => e != null && e.IsReality && e.Revision == revision);

        /// <summary>2 つの結果を、そのまま比べてよいか（同じ実験・同じ条件）。</summary>
        public static bool Comparable(RainExperimentResult a, RainExperimentResult b) =>
            a != null && b != null && a.SameConditionsAs(b, compareMode: true);

        /// <summary>中身が同じか（版の番号・親の版・名前・外観は比べない）。</summary>
        public static bool SameDesign(InventionDna a, InventionDna b)
        {
            if (a == null || b == null) return a == b;
            return JToken.DeepEquals(Body(a), Body(b));
        }

        static JObject Body(InventionDna d)
        {
            var o = DnaJson.ToJObject(d);
            foreach (var k in Ignored) o.Remove(k);
            return o;
        }

        /// <summary>
        /// 版 a（比べる相手）から版 b（選んだ版）への違い。Before が a の値、After が b の値。
        /// 機能の値・機能の有無・部品の有無・形・素材・品番・大きさ・位置・関節・動きの手順を比べる。
        /// それ以外の項目は「〜が違います」の行にする（Before と After は空）。
        /// </summary>
        public static List<ChangeLine> Changes(InventionDna a, InventionDna b)
        {
            var list = new List<ChangeLine>();
            if (a == null || b == null) return list;

            // 機能と、その値
            foreach (var bb in b.Behaviors)
            {
                var ab = a.FindBehavior(bb.Type);
                var info = LabCatalog.Behavior(bb.Type);
                string bl = info?.LabelJa ?? bb.Type;
                if (ab == null) { Add(list, "機能", "なし", bl); continue; }
                if ((ab.TargetPart ?? "") != (bb.TargetPart ?? ""))
                    Add(list, bl + "：付ける部品", PartName(a, ab.TargetPart), PartName(b, bb.TargetPart));
                var keys = info != null ? info.Parameters.Select(p => p.Key).Where(bb.Parameters.ContainsKey).ToList() : new List<string>();
                keys.AddRange(bb.Parameters.Keys.Where(k => !keys.Contains(k)).OrderBy(k => k, StringComparer.Ordinal));
                foreach (var key in keys)
                {
                    float nv = bb.Parameters[key];
                    bool had = ab.Parameters.TryGetValue(key, out float ov);
                    var p = info?.Param(key);
                    string label = $"{bl}：{p?.LabelJa ?? key}";
                    if (!had) { Add(list, label, "なし", Value(p, nv, nv)); continue; }
                    if (Math.Round(ov, 4) == Math.Round(nv, 4)) continue;
                    Add(list, label, Value(p, ov, nv), Value(p, nv, ov));
                }
            }
            foreach (var ab in a.Behaviors.Where(x => b.FindBehavior(x.Type) == null))
                Add(list, "機能", LabCatalog.Behavior(ab.Type)?.LabelJa ?? ab.Type, "なし");

            // 部品（名前は画面と同じ日本語の名前。内部の id は出さない）
            foreach (var bp in b.Parts)
            {
                var ap = a.FindPart(bp.Id);
                string name = PartNames.Label(b, bp);
                if (ap == null) { Add(list, "部品", "なし", name); continue; }
                if (ap.ShapeOrDefault != bp.ShapeOrDefault) Add(list, name + "：形", ShapeLabel(ap), ShapeLabel(bp));
                if (ap.MaterialOrDefault != bp.MaterialOrDefault) Add(list, name + "：素材", MaterialLabel(ap), MaterialLabel(bp));
                if ((ap.Model ?? "") != (bp.Model ?? "")) Add(list, name + "：品番", ap.ModelInfo?.LabelJa ?? "標準", bp.ModelInfo?.LabelJa ?? "標準");
                if (Differs(ap.Scale, bp.Scale)) Add(list, name + "：大きさ", Cm(ap.Scale), Cm(bp.Scale));
                if (Differs(ap.Position, bp.Position)) Add(list, name + "：位置", At(ap.Position), At(bp.Position));
                if (!JointSame(ap.Joint, bp.Joint)) Add(list, name + "：関節", JointText(ap.Joint), JointText(bp.Joint));
            }
            foreach (var ap in a.Parts.Where(x => b.FindPart(x.Id) == null))
                Add(list, "部品", PartNames.Label(a, ap), "なし");

            // 動きの手順（ルールの id で対応を取る）
            var ar = a.Program?.Rules ?? new List<ProgramRule>();
            var br = b.Program?.Rules ?? new List<ProgramRule>();
            var aj = RulesJson(a); var bj = RulesJson(b);
            for (int i = 0; i < br.Count; i++)
            {
                var r = br[i];
                int k = ar.FindIndex(x => x.Id == r.Id);
                if (k < 0) { Add(list, "動きの手順：ルール", "なし", ProgramText.Rule(r, i, b)); continue; }
                if (k < aj.Count && i < bj.Count && JToken.DeepEquals(aj[k], bj[i])) continue;
                Add(list, "動きの手順：" + (string.IsNullOrEmpty(r.Label) ? r.Id : r.Label), ProgramText.Rule(ar[k], k, a), ProgramText.Rule(r, i, b));
            }
            for (int i = 0; i < ar.Count; i++)
                if (!br.Any(x => x.Id == ar[i].Id)) Add(list, "動きの手順：ルール", ProgramText.Rule(ar[i], i, a), "なし");

            // 細かく比べない項目
            var ao = Body(a); var bo = Body(b);
            foreach (var (key, label) in Other)
                if (!JToken.DeepEquals(ao[key], bo[key])) list.Add(new ChangeLine { Label = label + "が違います", Before = "", After = "" });
            // ここまでで違いが見つからないのに中身が違う（部品の役目など）：何が違うかだけ出す
            if (list.Count == 0 && !JToken.DeepEquals(ao, bo))
                foreach (var key in new[] { "parts", "behaviors", "program" })
                    if (!JToken.DeepEquals(ao[key], bo[key]))
                        list.Add(new ChangeLine { Label = (key == "parts" ? "部品" : key == "behaviors" ? "機能" : "動きの手順") + "の細かい設定が違います", Before = "", After = "" });
            return list;
        }

        static void Add(List<ChangeLine> list, string label, string before, string after) =>
            list.Add(new ChangeLine { Label = label, Before = before ?? "", After = after ?? "" });

        /// <summary>値の表示。表示の桁では同じに見えるときだけ、桁を増やす（違いがあるのに同じ数字が並ばないように）。</summary>
        static string Value(ParameterInfo p, float v, float other)
        {
            string s = p != null ? LabCatalog.FormatValue(p, v) : v.ToString("0.###", Ci);
            string o = p != null ? LabCatalog.FormatValue(p, other) : other.ToString("0.###", Ci);
            if (s != o || Math.Round(v, 4) == Math.Round(other, 4)) return s;
            string unit = string.IsNullOrEmpty(p?.Unit) ? "" : " " + p.Unit;
            return v.ToString("0.####", Ci) + unit;
        }

        static string PartName(InventionDna d, string id) => string.IsNullOrEmpty(id) ? "なし" : PartNames.Label(d, id);
        static string ShapeLabel(PartSpec p) => LabCatalog.Shape(p.ShapeOrDefault)?.LabelJa ?? p.ShapeOrDefault;
        static string MaterialLabel(PartSpec p) => LabCatalog.Material(p.MaterialOrDefault)?.LabelJa ?? p.MaterialOrDefault;

        static bool Differs(Vector3 a, Vector3 b) =>
            Math.Round(a.x, 4) != Math.Round(b.x, 4) || Math.Round(a.y, 4) != Math.Round(b.y, 4) || Math.Round(a.z, 4) != Math.Round(b.z, 4);

        static string At(Vector3 v) => string.Format(Ci, "({0:0.#}, {1:0.#}, {2:0.#}) cm", v.x * 100f, v.y * 100f, v.z * 100f);
        static string Cm(Vector3 v) => string.Format(Ci, "{0:0.#}×{1:0.#}×{2:0.#} cm", Mathf.Abs(v.x) * 100f, Mathf.Abs(v.y) * 100f, Mathf.Abs(v.z) * 100f);

        static bool JointSame(JointSpec a, JointSpec b)
        {
            if (a == null || b == null) return a == b;
            return JToken.DeepEquals(MotionProgramJson.JointToJson(a), MotionProgramJson.JointToJson(b));
        }

        static string JointText(JointSpec j)
        {
            if (j == null) return "なし";
            string unit = j.IsHinge ? "°" : " m";
            return string.Format(Ci, "{0} {1:0.##}〜{2:0.##}{3}・速さ {4:0.##}{3}/秒", j.IsHinge ? "回転" : "直動", j.Min, j.Max, unit, j.Speed);
        }

        static List<JToken> RulesJson(InventionDna d) =>
            d.Program == null ? new List<JToken>() : (MotionProgramJson.ProgramToJson(d.Program)["rules"] as JArray)?.ToList() ?? new List<JToken>();
    }
}
