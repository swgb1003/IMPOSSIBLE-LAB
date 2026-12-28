using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 案を探すとき（FixSearch）に、1 つずつ当てて確かめる変更（2026-12-27、D-120）。
    // 重さ・防水・音・電池・倒れにくさは、部品ごとの小さい変更に分けて出し、組み合わせて届かせる。
    // 部品の能力（持ち上げる重さ・風量・回す力など）を今より落とす品番は使わない。
    public static partial class FixSuggestions
    {
        /// <summary>その基準に効く変更（試す順）。前からの案、部品ごとの案、機能の値を動かす案の順。</summary>
        internal static IEnumerable<(string, RevisionProposal)> Moves(InventionDna dna, RainExperimentResult r, ExperimentPlan plan, string metric)
        {
            if (r.IsRain) return RainMoves(dna).Concat(Asked(dna, r));
            if (!r.IsScenarioLab) return (r.Environment == LabEnvironments.ObstacleCourse ? Avoiding(dna) : Enumerable.Empty<(string, RevisionProposal)>()).Concat(Asked(dna, r)).Concat(Values(dna, new[] { "drive", "follow_user", "avoid_obstacle", "carry_load", "hover", "move_forward", "stabilize" })).Concat(LighterParts(dna));
            return Candidates(dna, r, plan, metric).Concat(More(dna, plan, metric)).Concat(Values(dna, BlocksOf(metric))).Concat(Asked(dna, r));
        }

        /// <summary>改良の手がかり（CourseSimulator.Hints）の依頼文から作る変更（機能を足す・外すなど、値だけでは直せないもの）。</summary>
        static IEnumerable<(string, RevisionProposal)> Asked(InventionDna dna, RainExperimentResult r)
        {
            foreach (var hint in CourseSimulator.Hints(r, dna))
            {
                var m = Regex.Match(hint, "→ ?「([^」]+)」");
                var p = m.Success ? OfflineRevisionRules.Propose(dna, m.Groups[1].Value) : null;
                if (p == null || p.Operations.Count == 0) continue;
                var done = RevisionEngine.Apply(dna, p);
                if (!done.Success) continue;
                yield return (JoinTitles(done.Changes.Take(3).Select(ChangeTitle).ToList()), P(p.Operations.ToArray()));
            }
        }

        /// <summary>障害物に引っかかって遅れるときは、よける機能を足す。</summary>
        static IEnumerable<(string, RevisionProposal)> Avoiding(InventionDna dna)
        {
            if (dna.FindBehavior("avoid_obstacle") != null) yield break;
            foreach (float range in new[] { 1.5f, 3f })
            {
                var op = new RevisionOperation { Op = RevisionOps.AddBehavior, BehaviorType = "avoid_obstacle" };
                op.Parameters["detectionRange"] = range;
                yield return ($"{range.ToString("0.#", Ci)} m 先の障害物をよける機能を足す", P(op));
            }
        }

        static string ChangeTitle(ChangeLine c)
        {
            if (c.Label == "機能追加") return $"{c.After.Split('・')[0]}の機能を足す";
            if (c.Label == "部品追加") return $"{c.After.Split('・')[0]}を足す";
            if (c.Label == "機能削除") return $"{c.Before}の機能を外す";
            if (c.Label == "部品削除") return $"{c.Before}を外す";
            int at = c.Label.LastIndexOf('：');
            if (at < 0) return $"{c.Label}を {c.After} にする";
            // 機能の値は値の名前だけ、部品は部品の名前から
            if (c.Parameter != null) return $"{c.Label.Substring(at + 1)}を {c.After} にする";
            string part = c.Label.Substring(0, at), what = c.Label.Substring(at + 1);
            return what == "品番" ? $"{part}を {c.After} にする" : $"{part}の{what}を {c.After} にする";
        }

        static IEnumerable<string> BlocksOf(string metric)
        {
            var info = ExperimentCatalog.Metric(metric);
            return info == null ? Enumerable.Empty<string>() : (info.AnyBlocks ?? new string[0]).Concat(info.UsesBlocks ?? new string[0]);
        }

        static IEnumerable<(string, RevisionProposal)> More(InventionDna dna, ExperimentPlan plan, string metric)
        {
            switch (metric)
            {
                case "mountLoadRatio": case "walkLoadRatio": return LighterParts(dna);
                case "neckMomentNm": return LowerCanopy(dna).Concat(LighterParts(dna));
                case "wetPartCount": return KeepDry(dna, plan);
                case "operatingNoiseDb": return Hush(dna);
                case "chargeDays": return LessPower(dna, plan).Concat(MoreSun(dna));
                case "selfPowerRatio": return PartModel(dna, "genW", true, "hand_generator").Concat(LessPower(dna, plan)).Concat(MoreSun(dna));
                case "readMarginM": return PartModel(dna, "lumens", true, "projector");
                case "partsCostJpy": return Cheaper(dna);
                case "bagFitRatio": return ShorterPole(dna);
                case "standTipDeg": case "climbedRatio": case "backTipRatio": return Steadier(dna, plan, metric);
                case "stepCleared": return TallerDrive(dna, plan);
                case "expectationRate": return FasterProgram(dna);
                case "detectionRate": return WiderEye(dna);
                case "timeToTarget": return Up(dna, "heat", ("powerW", 1.6f)).Concat(Up(dna, "cool", ("powerW", 1.6f)));
                case "peakImpactG": return ThickerCushion(dna, plan);
                case "arrivalDelay": case "collisionCount": return Avoiding(dna);
                default: return Enumerable.Empty<(string, RevisionProposal)>();
            }
        }

        // ---------------- 共通 ----------------

        static string Label(InventionDna dna, PartSpec p) => PartNames.Label(dna, p);

        /// <summary>案を続けて読める文につなぐ（「布にする」「細くする」→「布にし、細くする」）。同じ変更は、部品の名前を並べて 1 つにまとめる。</summary>
        public static string JoinTitles(IList<string> titles)
        {
            var s = Compact(titles);
            for (int i = 0; i < s.Count - 1; i++) s[i] = Continue(s[i]);
            return Spaced(string.Join("、", s));
        }

        /// <summary>まとめられる変更：部品の名前と、そのあとが同じ文（素材・品番・細くする）。</summary>
        static readonly Regex SameKind = new Regex("^(?<name>[^、]+?)(?<what>の素材を.+にする|の上に覆いを付ける|を ?太さ .+ cm まで細くする|を .+ にする)$");

        internal static List<string> Compact(IList<string> titles)
        {
            var groups = new List<(string what, List<string> names, string whole)>();
            foreach (var t in titles)
            {
                var m = SameKind.Match(t);
                string what = m.Success ? m.Groups["what"].Value : null;
                if (what != null && what.Contains("まで細くする")) what = "を細くする";
                int at = what == null ? -1 : groups.FindIndex(g => g.what == what);
                if (at >= 0) groups[at].names.Add(m.Groups["name"].Value);
                else groups.Add((what, new List<string> { m.Success ? m.Groups["name"].Value : t }, t));
            }
            return groups.Select(g => g.names.Count == 1 ? g.whole
                : g.names.Count == 2 ? $"{g.names[0]}と{g.names[1]}{g.what}" : $"{g.names[0]}など {g.names.Count} 個{g.what}").ToList();
        }

        /// <summary>英字・数字と日本語の間だけを空ける。</summary>
        public static string Spaced(string s)
        {
            s = Regex.Replace(s, "(?<=[をにはの、]) +(?=[ぁ-んァ-ヶー一-龥])|(?<=[ぁ-んァ-ヶー一-龥]) +(?=(に[しす]|を|から|まで))", "");
            return Regex.Replace(s, "(?<=[A-Za-z0-9])(?=[をにのとがはな])|(?<=[A-Za-z])(?=[ァ-ヶ一-龥])|(?<=[をにはの])(?=[A-Za-z0-9])", " ");
        }

        static readonly (string end, string mid)[] Endings =
        {
            ("する", "し"), ("足す", "足し"), ("移す", "移し"), ("増やす", "増やし"), ("外す", "外し"), ("動かす", "動かし"),
            ("付ける", "付け"), ("下げる", "下げ"), ("上げる", "上げ"), ("広げる", "広げ"), ("寄せる", "寄せ"), ("入れる", "入れ"), ("替える", "替え"),
            ("載せる", "載せ"), ("囲む", "囲み"), ("包む", "包み"), ("温める", "温め"),
        };

        static string Continue(string t)
        {
            foreach (var (end, mid) in Endings) if (t.EndsWith(end, StringComparison.Ordinal)) return t.Substring(0, t.Length - end.Length) + mid;
            return t;
        }

        static string PlainLabel(string metric) => Regex.Replace(ExperimentCatalog.Metric(metric)?.LabelJa ?? metric, "（[^）]*）", "");

        /// <summary>計測の値を 1 つ書く（はい・いいえは言葉、届かなかった時間は「届かない」）。</summary>
        static string Reading(string metric, float? v)
        {
            var info = ExperimentCatalog.Metric(metric);
            if (!v.HasValue) return "—";
            if (info != null && !info.YesNo && info.Max == ExperimentCatalog.NotReached && v.Value >= ExperimentCatalog.NotReached - 0.01f) return "届かない";
            if (metric == "coverageRatio" || info != null && (info.YesNo || MetricText.IsRatio(info))) return MetricText.Value(info, v.Value).Trim();
            return v.Value.ToString(info?.Format ?? "0.##", Ci) + (info?.Unit ?? "").TrimEnd();
        }

        /// <summary>計測の前と後（例：体に付ける重さと目安の比 1.87 → 0.95）。測れなければ null。</summary>
        internal static string BeforeAfter(string metric, RainExperimentResult before, RainExperimentResult after)
        {
            var info = ExperimentCatalog.Metric(metric);
            float? now = ResultCriteria.ValueOf(after, metric);
            if (!now.HasValue) return null;
            return (info != null && info.YesNo ? "" : PlainLabel(metric) + " ") + $"{Reading(metric, ResultCriteria.ValueOf(before, metric))} → {Reading(metric, now)}";
        }

        /// <summary>ほかの品番に替えると役目が変わる品番（熱を見るカメラ・紫外線の光など）。</summary>
        static readonly HashSet<string> OneOfAKind = new HashSet<string> { "sen-cam-thermal", "led-uv", "led-marker", "pump-air", "pump-peri", "lock-solenoid", "fan-neck" };
        /// <summary>同じ種類の中でも、測るものが品番ごとに違うセンサー（温度・水位・傾き・位置）。</summary>
        static readonly HashSet<string> OwnSense = new HashSet<string> { "climate", "rain", "imu", "gps" };
        /// <summary>作り（variant）が違うと役目も変わる部品。</summary>
        static readonly HashSet<string> SameMake = new HashSet<string> { "sensor", "speaker", "light", "display", "heater", "cooler", "spring", "gear" };

        /// <summary>品番を替えても、部品の役目が変わらないか（無線の種類・センサーの測り方・モーターの作り・電気を使うかどうか）。</summary>
        public static bool SameRole(PartSpec part, PartModelInfo next)
        {
            var now = part.ModelInfo;
            if (now != null && now.Id == next.Id) return true;
            if (part.Type == "radio" || OneOfAKind.Contains(next.Id) || now != null && OneOfAKind.Contains(now.Id)) return false;
            if (part.Type == "sensor" && OwnSense.Contains(next.Variant ?? "")) return false;
            if (next.Id == "sw-dial" || now?.Id == "sw-dial") return false;
            if (now == null) return true;
            string a = now.Variant ?? "", b = next.Variant ?? "";
            if (SameMake.Contains(part.Type) && a != b) return false;
            // モーター：ギア付きモーターに替えるほかは、同じ作りの中で替える（プロペラ用・車輪一体・まっすぐ押すものは替えない）
            if (part.Type == "motor" && a != b && !(b == "gear" && (a == "dc" || a == "servo" || a == "stepper"))) return false;
            return (now.Spec("powerW") ?? 0f) > 0f == (next.Spec("powerW") ?? 0f) > 0f;
        }

        /// <summary>
        /// 電池が続けて出せる電力（W）の目安。容量 1 Wh あたりで、コイン電池 0.05・角形 0.5・ドローン用 15・乾電池形など 1・リチウムイオンのセルと電動アシスト用 2、
        /// USB のモバイルバッテリーは 15 W まで。案を選ぶときにだけ使い、合格・不合格の計算には使わない。
        /// </summary>
        static float BatteryWatts(PartModelInfo m)
        {
            float wh = m?.Spec("capacityWh") ?? 0f;
            if (m == null || m.Type != "battery") return wh;
            if (m.Id.StartsWith("bat-drone", StringComparison.Ordinal)) return wh * 15f;
            if (m.Id.StartsWith("bat-ebike", StringComparison.Ordinal)) return wh * 2f;
            switch (m.Variant)
            {
                case "coin": return wh * 0.05f;
                case "cell9v": return wh * 0.5f;
                case "cell": return wh * 2f;
                case "power_bank": return Mathf.Min(15f, wh);
                default: return wh;
            }
        }

        /// <summary>この品番の電池で、発明が使う電力を出せるか（もとの電池でも出せていなければ、もとより弱くしない）。</summary>
        public static bool CanDrive(InventionDna dna, PartSpec old, PartModelInfo next)
        {
            float peak = EnergyModel.Evaluate(dna, 4f, 20f, 2f).Consumers.Sum(c => c.Watts);
            float rest = dna.Parts.Where(p => p.Type == "battery" && p != old).Sum(p => BatteryWatts(p.ModelInfo));
            float before = rest + BatteryWatts(old?.ModelInfo), after = rest + BatteryWatts(next);
            if (next.Variant == "coin" && old?.ModelInfo?.Variant != "coin" && peak <= 0f) return false; // 使う電力が分からないときは、弱い電池にしない
            return after >= peak || old?.ModelInfo != null && after >= before;
        }

        /// <summary>部品を替えても役目が変わらず、機能の値を支える能力と、回す力・押す力・耐荷重が今より落ちないか。</summary>
        static bool KeepsWork(InventionDna dna, PartSpec part, PartModelInfo next)
        {
            if (!SameRole(part, next) || part.Type == "battery" && !CanDrive(dna, part, next)) return false;
            foreach (var key in new[] { "torqueNm", "forceN", "loadKg", "thrustN", "genW", "lumens", "breakN", "strokeM" })
            {
                float now = part.ModelInfo?.Spec(key) ?? 0f;
                if (now > 0f && (next.Spec(key) ?? 0f) < now * 0.999f) return false;
            }
            var trial = dna.Clone();
            var tp = trial.FindPart(part.Id);
            tp.Model = next.Id; tp.Scale = next.Size;
            foreach (var b in dna.Behaviors)
                foreach (var kv in b.Parameters)
                {
                    var after = PartModels.CapacityOf(trial, trial.FindBehavior(b.Type), kv.Key);
                    if (!after.HasValue || after.Value.Value >= kv.Value * 0.999f) continue;
                    var was = PartModels.CapacityOf(dna, b, kv.Key);
                    if (!was.HasValue || after.Value.Value < was.Value.Value * 0.999f) return false;
                }
            return true;
        }

        /// <summary>手や足で発電する時間の案の上限（分／日）。</summary>
        const float MaxCrankMinutes = 60f;

        /// <summary>
        /// 機能の値を上げてよい上限。部品の能力が分かればその値。品番の無いセンサーは、ふつうのカメラや距離センサーで見える範囲（視野 120°・15 m）まで
        /// （全方向や遠くを見るには、その能力の品番に替える）。
        /// </summary>
        static float TopOf(InventionDna dna, string behavior, ParameterInfo pi)
        {
            var cap = PartModels.CapacityOf(dna, dna.FindBehavior(behavior), pi.Key);
            if (cap.HasValue) return Mathf.Min(pi.Max, cap.Value.Value);
            float now = dna.GetParameter(behavior, pi.Key, pi.Default);
            if (behavior == "detect" && pi.Key == "fovDeg") return Mathf.Max(now, 120f);
            if (behavior == "detect" && pi.Key == "rangeM") return Mathf.Max(now, 15f);
            return pi.Max;
        }

        static readonly HashSet<string> Rolling = new HashSet<string> { "wheel", "caster", "crawler" };

        /// <summary>機能の値を、上げる・下げる・上限まで動かす（計算し直して届くものだけが残る）。働かなくなるほど小さい値は試さない。</summary>
        static IEnumerable<(string, RevisionProposal)> Values(InventionDna dna, IEnumerable<string> blocks)
        {
            foreach (var type in blocks.Distinct().Where(t => dna.FindBehavior(t) != null).ToList())
            {
                var info = LabCatalog.Behavior(type);
                if (info?.Parameters == null) continue;
                foreach (var pi in info.Parameters)
                {
                    float now = dna.GetParameter(type, pi.Key, pi.Default);
                    var cap = PartModels.CapacityOf(dna, dna.FindBehavior(type), pi.Key);
                    float top = TopOf(dna, type, pi);
                    if (pi.RealityMax.HasValue) top = Mathf.Min(top, pi.RealityMax.Value);
                    if (type == "generate_power" && pi.Key == "useMinutes") top = Mathf.Min(top, Mathf.Max(now, MaxCrankMinutes));
                    var tried = new HashSet<string> { LabCatalog.FormatValue(pi, now) };
                    bool db = (pi.Unit ?? "").Trim() == "dB";
                    // 角度と時間は 0 にしてもよい。ほかの値は、今の値と標準の値の小さい方の半分まで（音は 60 dB まで）
                    bool toZero = (pi.Unit ?? "").Contains("°") && pi.Key != "fovDeg" && pi.Key != "sprayDeg" || (pi.Unit ?? "").Trim() == "秒";
                    float least = toZero ? pi.Min : db ? Mathf.Clamp(60f, pi.Min, pi.Max) : Mathf.Max(pi.Min, Mathf.Min(now, pi.Default) * 0.5f);
                    // 音は、小さい方から試す（いきなり最大の 110 dB にしない）
                    foreach (float raw in db ? new[] { now + 6f, now - 6f, now + 12f, now - 12f }.Concat(new[] { 70f, 80f, 90f, 100f }.Where(x => x > now)).Concat(new[] { top }).ToArray() : new[] { now * 1.5f, now * 0.67f, now * 2.5f, now * 0.5f, top, least })
                    {
                        float v = Mathf.Clamp(raw, least, Mathf.Max(least, top));
                        string text = LabCatalog.FormatValue(pi, v);
                        if (!tried.Add(text)) continue;
                        yield return ($"{pi.LabelJa}を {text} にする", P(Param(type, pi.Key, v)));
                    }
                    if (cap.HasValue) foreach (var x in StrongerModelFull(dna, type, pi.Key).Take(3)) yield return x;
                }
            }
        }

        // ---------------- 重さ：部品ごとに、素材・太さ・大きさ・品番 ----------------

        static readonly HashSet<string> SoftParts = new HashSet<string>
        { "strap", "cushion", "seat", "backrest", "shoulder_pad", "lumbar_belt", "joint_pad", "garment", "glove", "pouch", "joint_brace", "safety_belt", "velcro", "helmet_shell" };
        static readonly HashSet<string> BarParts = new HashSet<string> { "frame", "arm", "telescopic", "connector", "slide_rail", "handle", "exo_frame" };
        static readonly HashSet<string> BoxParts = new HashSet<string> { "body", "container", "panel", "tray", "holder", "lid" };

        static string[] LighterChoices(InventionDna dna, PartSpec p)
        {
            if (SoftParts.Contains(p.Type)) return new[] { "fabric", "foam" };
            if (p.Type == "shoe" || p.Type == "shoe_sole" || p.Type == "body" && dna.Mount == "foot") return new[] { "foam", "plastic" };
            if (BoxParts.Contains(p.Type)) return CheckModels.WornOnBody(dna) ? new[] { "plastic", "foam", "fabric" } : new[] { "aluminum", "plastic" };
            return new[] { "aluminum", "plastic" };
        }

        /// <summary>重い部品から順に、1 つずつ軽くする変更（軽くなる量の大きい順）。</summary>
        static IEnumerable<(string, RevisionProposal)> LighterParts(InventionDna dna)
        {
            var list = new List<(float saved, string title, RevisionProposal p)>();
            float total = Mathf.Max(0.01f, MassModel.TotalKg(dna));
            // 左右の靴・4 つのファンなど、種類・素材・品番・大きさが同じ部品は、片方だけ変えずにまとめて変える
            List<PartSpec> Twins(PartSpec p) => dna.Parts.Where(q => q.Type == p.Type && q.MaterialOrDefault == p.MaterialOrDefault && (q.Model ?? "") == (p.Model ?? "") && (q.Scale - p.Scale).sqrMagnitude < 1e-6f).ToList();
            void Put(string title, PartSpec before, Vector3? scale = null, string material = null, string model = null)
            {
                var c = before.Clone();
                if (scale.HasValue) c.Scale = scale.Value;
                if (material != null) c.Material = material;
                if (model != null) c.Model = model;
                var all = Twins(before);
                float saved = (MassModel.Part(before).Kg - MassModel.Part(c).Kg) * all.Count;
                if (saved > total * 0.01f) list.Add((saved, title, P(all.Select(p => Update(p, scale: scale, material: material, model: model)).ToArray())));
            }
            var seen = new HashSet<string>();
            float days = Mathf.Min(1f, Days(dna));
            foreach (var p in dna.Parts.OrderByDescending(x => MassModel.Part(x).Kg).Take(10))
            {
                if (seen.Contains(p.Id)) continue;
                var same = Twins(p);
                foreach (var q in same) seen.Add(q.Id);
                string name = Names(dna, same);
                var m = p.ModelInfo;
                bool made = (m == null || m.MassKg <= 0f) && p.Type != "battery" && p.Type != "umbrella_frame" && p.Type != "weight";
                if (made && p.Type != "canopy")
                    foreach (var mat in LighterChoices(dna, p).Where(x => x != p.MaterialOrDefault))
                        Put($"{name}の素材を{LabCatalog.Material(mat).LabelJa}にする", p, material: mat);
                // 棒は細くする（太さ 1.2 cm まで）
                if (made && BarParts.Contains(p.Type) && p.Joint == null)
                {
                    int len = p.Scale.x >= p.Scale.y && p.Scale.x >= p.Scale.z ? 0 : p.Scale.y >= p.Scale.z ? 1 : 2;
                    var s = p.Scale; float widest = 0f;
                    for (int i = 0; i < 3; i++) if (i != len) { s[i] = Mathf.Max(Mathf.Min(0.012f, s[i]), s[i] * 0.6f); widest = Mathf.Max(widest, s[i]); }
                    Put($"{name}を太さ {Cm(widest)} cm まで細くする", p, scale: s);
                }
                // 品番：能力を落とさない、軽いもの
                if (m != null && m.MassKg > 0f || p.Type == "battery" || p.Type == "umbrella_frame")
                {
                    float now = MassModel.Part(p).Kg;
                    foreach (var x in PartModels.OfType(p.Type).Where(x => x.Id != p.Model && x.MassKg > 0f && x.MassKg < now * 0.85f && KeepsWork(dna, p, x)).OrderBy(x => x.MassKg).Take(12))
                    {
                        if (EnergyModel.Storage.Contains(p.Type))
                        {
                            var trial = dna.Clone(); var tp = trial.FindPart(p.Id); tp.Model = x.Id; tp.Scale = x.Size;
                            if (Days(trial) < days * 0.999f) continue; // 1 日もつ容量は残す
                        }
                        Put($"{name}を {x.LabelJa} にする", p, scale: x.Size, model: x.Id);
                        break;
                    }
                }
            }
            // 覆い・日よけを小さくする（骨も一緒に）
            foreach (var (title, p) in SmallerCanopy(dna)) list.Add((total * 0.05f, title, p));
            float skirt = dna.GetParameter("rain_shield", "skirtLength", 0f);
            if (skirt > 0.1f) list.Add((total * 0.03f, $"側面カバーの長さを {Cm(skirt * 0.5f)} cm にする", P(Param("rain_shield", "skirtLength", skirt * 0.5f))));
            foreach (var x in list.OrderByDescending(x => x.saved).Take(18)) yield return (x.title, x.p);
        }

        static float Days(InventionDna dna) => EnergyModel.UsesPower(dna) ? EnergyModel.Evaluate(dna, 4f, 20f, 2f).ChargeDays : float.MaxValue;

        static IEnumerable<(string, RevisionProposal)> SmallerCanopy(InventionDna dna)
        {
            foreach (var type in new[] { "rain_shield", "sun_shade" })
            {
                var b = dna.FindBehavior(type);
                var cover = b == null ? null : dna.FindPart(b.TargetPart ?? "");
                if (cover == null) continue;
                float r = dna.GetParameter(type, "radius", 0.6f);
                foreach (float k in new[] { 0.85f, 0.7f, 0.6f })
                {
                    float v = Mathf.Round(r * k * 100f) / 100f;
                    if (v < 0.25f) continue;
                    // 覆いと傘の骨の大きさは、半径に合わせて RevisionEngine が変える
                    yield return ($"{Label(dna, cover)}を直径 {Cm(v * 2f)} cm にする", P(Param(type, "radius", v)));
                }
            }
        }

        static IEnumerable<(string, RevisionProposal)> LowerCanopy(InventionDna dna) =>
            Toward(dna, "follow_head", "heightOffset", now => new[] { now * 0.7f, 0.2f, 0.15f }.Where(v => v < now).ToArray());

        // ---------------- 防水 ----------------

        /// <summary>防水ケースに入れられない部品（外に出ていないと働かない）。</summary>
        static readonly HashSet<string> OpenAir = new HashSet<string>
        {
            "thruster", "fan", "atomizer", "steam_maker", "hot_plate", "induction_coil", "range_hood", "heater", "cooler", "leg", "conveyor", "turntable", "scissor_lift",
            "screw_prop", "stirrer", "wind_turbine", "water_wheel", "power_plug", "solar", "keyboard_keys", "braille_display", "hand_generator", "winch", "speaker",
        };
        /// <summary>透明なケースに入れる部品（光や像を通す）。</summary>
        static readonly HashSet<string> SeeThrough = new HashSet<string> { "light", "display", "sensor", "projector" };

        static IEnumerable<(string, RevisionProposal)> KeepDry(InventionDna dna, ExperimentPlan plan)
        {
            float puddle = plan.Get("outdoor", "puddleM"), wind = plan.Has("wind") ? plan.Get("wind", "speed") : 0f;
            var w = CheckModels.Weather(dna, puddle, plan.Get("outdoor", "ambientC"), wind);
            var wet = w.Wet.Select(x => (part: dna.FindPart(x.Id), need: x.Need)).Where(x => x.part != null).ToList();
            if (wet.Count == 0) yield break;

            // 1. 部品ごとに、防水の品番 → 防水ケース → 上の覆い の順に選んで、まとめて直す
            var ops = new List<RevisionOperation>(); var cased = new List<PartSpec>(); var roofed = new List<PartSpec>(); var modeled = new List<string>();
            foreach (var (p, need) in wet)
            {
                var m = DryModel(dna, p, need);
                if (m != null) { ops.Add(Update(p, scale: m.Size, model: m.Id)); modeled.Add(DryTitle(dna, p, m)); }
                else if (!OpenAir.Contains(p.Type)) cased.Add(p);
                else if (need == 4) roofed.Add(p);
            }
            foreach (var p in cased) ops.Add(Case(dna, p));
            if (cased.Count > 0 && !w.Sealed) ops.Add(SealFor(dna, cased[0]));
            foreach (var p in roofed) ops.Add(Roof(dna, "rain-cover-" + p.Id, p.Position, LayoutFixer.Half(p), wind));
            if (ops.Count > 0) yield return (JoinTitles(DryTitles(dna, modeled, cased, roofed)), P(ops.ToArray()));

            // 2. 1 つの大きい防水ケースにまとめる
            var box = wet.Where(x => !OpenAir.Contains(x.part.Type) && x.part.Joint == null).Select(x => x.part).ToList();
            if (box.Count >= 2)
            {
                var b = FieldParts.Box(box);
                if (Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) <= 0.6f)
                    yield return ($"濡れる電気部品 {box.Count} 個を 1 つの防水ケースに入れる", P(
                        Add(dna, "wetcase", "body", b.center, b.size + Vector3.one * 0.016f, "box", "plastic"),
                        w.Sealed ? null : Add(dna, "seal", "gasket", b.center + new Vector3(0f, b.extents.y + 0.01f, 0f), new Vector3(b.size.x * 0.95f, 0.004f, b.size.z * 0.95f), material: "rubber")));
            }

            // 3. 雨が当たる部品の上に、まとめて 1 枚の屋根
            var rained = wet.Where(x => x.need == 4).Select(x => x.part).ToList();
            if (rained.Count > 0)
            {
                var b = FieldParts.Box(rained);
                bool clear = rained.Any(p => p.Type == "solar" || SeeThrough.Contains(p.Type));
                yield return ($"上に幅 {Cm(b.size.x + RoofMargin(b.size.y, wind) * 2f)} cm の{(clear ? "透明な" : "")}屋根を付ける", P(Roof(dna, "rain-roof", b.center, b.extents, wind)));
            }

            // 4. 水たまりにつかる部品：床に置く物は台に載せ、ほかは部品を高い所へ移す
            var low = wet.Where(x => x.need == 7).Select(x => x.part).ToList();
            if (low.Count == 0) yield break;
            float floor = dna.Parts.Min(q => q.Position.y - LayoutFixer.Half(q).y);
            float up = Mathf.Ceil((puddle - low.Min(p => p.Position.y - LayoutFixer.Half(p).y - floor) + 0.005f) * 100f) / 100f;
            if (up <= 0f) yield break;
            if (dna.Mount == "ground" && !dna.Parts.Any(p => Rolling.Contains(p.Type)))
            {
                var b = FieldParts.Box(dna.Parts.Where(p => p.Position.y - LayoutFixer.Half(p).y <= floor + 0.05f));
                yield return ($"高さ {Cm(up)} cm の台に載せる", P(Add(dna, "base", "panel", new Vector3(b.center.x, floor - up * 0.5f, b.center.z), new Vector3(b.size.x, up, b.size.z), "box", "plastic")));
            }
            yield return ($"{Names(dna, low)}を {Cm(up)} cm 高い所へ移す", P(low.Select(p => Update(p, pos: p.Position + Vector3.up * up)).ToArray()));
        }

        static string Names(InventionDna dna, IList<PartSpec> l) => string.Join("と", l.Take(2).Select(p => Label(dna, p))) + (l.Count > 2 ? $"など {l.Count} 個" : "");

        /// <summary>役目と大きさの合う、防水の品番（電池は容量と重さが変わるので、品番でなくケースで防ぐ）。</summary>
        static PartModelInfo DryModel(InventionDna dna, PartSpec p, int need) => p.Type == "battery" ? null
            : PartModels.OfType(p.Type).Where(x => x.Ip >= need && x.Size.magnitude < p.Scale.magnitude * 2.5f && KeepsWork(dna, p, x)
                && (x.Spec("powerW") ?? 0f) <= Mathf.Max(1f, (p.ModelInfo?.Spec("powerW") ?? 1.5f) * 2f)).OrderBy(x => (x.Size - p.Scale).sqrMagnitude).FirstOrDefault();

        static string DryTitle(InventionDna dna, PartSpec p, PartModelInfo m) => $"{Label(dna, p)}を{(m.LabelJa.Contains("防水") ? "" : "防水の")}{m.LabelJa}にする";

        static List<string> DryTitles(InventionDna dna, List<string> modeled, List<PartSpec> cased, List<PartSpec> roofed)
        {
            var t = new List<string>();
            if (cased.Count > 0) t.Add($"{Names(dna, cased)}を{(cased.All(p => SeeThrough.Contains(p.Type)) ? "透明な" : "")}防水ケースに入れる");
            if (roofed.Count > 0) t.Add($"{Names(dna, roofed)}の上に覆いを付ける");
            if (modeled.Count > 0) t.Add(modeled.Count == 1 ? modeled[0] : $"電気部品 {modeled.Count} 個を防水の品番にする");
            return t;
        }

        static RevisionOperation Case(InventionDna dna, PartSpec p)
        {
            var h = LayoutFixer.Half(p);
            float Side(float half) => Mathf.Max(0.03f, half * 2f + 0.01f);
            return Add(dna, "wetcase-" + p.Id, "body", p.Position, new Vector3(Side(h.x), Side(h.y), Side(h.z)), "box", "plastic");
        }

        static RevisionOperation SealFor(InventionDna dna, PartSpec p)
        {
            var h = LayoutFixer.Half(p);
            return Add(dna, "seal", "gasket", p.Position + new Vector3(0f, h.y + 0.007f, 0f), new Vector3(Mathf.Max(0.02f, h.x * 1.9f), 0.004f, Mathf.Max(0.02f, h.z * 1.9f)), material: "rubber");
        }

        /// <summary>横風で傾いた雨も防ぐために、屋根を縁から出す長さ。</summary>
        static float RoofMargin(float height, float wind) => 0.02f + (wind > 0f ? (height + 0.02f) * Mathf.Tan(CheckModels.RainSlantDeg(wind) * Mathf.Deg2Rad) * 1.1f : 0f);

        static RevisionOperation Roof(InventionDna dna, string id, Vector3 center, Vector3 half, float wind)
        {
            float m = RoofMargin(half.y * 2f, wind);
            return Add(dna, id, "window", center + new Vector3(0f, half.y + 0.012f, 0f), new Vector3(half.x * 2f + m * 2f, 0.004f, half.z * 2f + m * 2f), "box", "plastic");
        }

        // ---------------- 音：静かな品番・防音材で囲む ----------------

        static IEnumerable<(string, RevisionProposal)> Hush(InventionDna dna)
        {
            // 自分でモーターを持つ回転台・リフト・コンベア・ウインチ：静かな品番
            foreach (var p in dna.Parts.Where(p => p.Type == "winch" || p.Type == "conveyor" || p.Type == "turntable" || p.Type == "scissor_lift"))
            {
                float now = p.ModelInfo?.Spec("noiseDb") ?? CheckModels.TypicalMotorDb;
                foreach (var m in PartModels.OfType(p.Type).Where(m => (m.Spec("noiseDb") ?? 0f) > 0f && m.Spec("noiseDb").Value < now - 0.5f && KeepsWork(dna, p, m)).OrderBy(m => m.Spec("noiseDb").Value).Take(2))
                    yield return ($"{Label(dna, p)}を静かな{m.LabelJa}にする", P(Update(p, scale: m.Size, model: m.Id)));
            }
            // モーターの値が無いもの：静かなギア付きモーターを別に付けて回す
            var self = dna.Parts.FirstOrDefault(CheckModels.DrivenByMotor);
            if (self != null && !dna.Parts.Any(p => p.Type == "motor"))
            {
                float need = self.ModelInfo?.Spec("powerW") ?? 0f;
                var g = PartModels.OfType("motor").Where(m => (m.Spec("noiseDb") ?? 0f) > 0f && m.Spec("noiseDb").Value <= 50.5f && (m.Spec("powerW") ?? 0f) >= need)
                    .OrderBy(m => m.MassKg).FirstOrDefault()
                    ?? PartModels.OfType("motor").Where(m => (m.Spec("noiseDb") ?? 0f) > 0f && m.Spec("noiseDb").Value <= 50.5f).OrderByDescending(m => m.Spec("powerW") ?? 0f).FirstOrDefault();
                if (g != null)
                {
                    var op = Add(dna, "quiet-motor", "motor", self.Position + new Vector3(0f, -LayoutFixer.Half(self).y - g.Size.y * 0.5f, 0f), g.Size, string.IsNullOrEmpty(g.Shape) ? "cylinder" : g.Shape);
                    op.Part.Model = g.Id;
                    yield return ($"{Label(dna, self)}を回すモーターを、静かな{g.LabelJa}にする", P(op));
                }
            }
            // 防音材で囲む
            var open = dna.Parts.Where(p => CheckModels.Enclosable.Contains(p.Type) && CheckModels.HushedDb(dna, p) <= 0f && CheckModels.MakesNoise(dna, p)).ToList();
            if (open.Count > 0)
                foreach (var (mat, ja) in new[] { ("rubber", "ゴムの防音材"), ("steel", "鉄板の防音材") })
                    yield return ($"{(open.Count == 1 ? Label(dna, open[0]) : $"音を出す部品 {open.Count} 個")}を{ja}で囲む", P(open.Select(p =>
                    {
                        var h = LayoutFixer.Half(p);
                        return Add(dna, "hush-" + p.Id, "sound_panel", p.Position, h * 2f + Vector3.one * 0.02f, "box", mat);
                    }).ToArray()));
            // 風を弱める
            foreach (var (b, k) in new[] { ("blow_air", "airSpeed"), ("vacuum", "airflowM3h"), ("purify_air", "airflowM3h") })
                foreach (var x in Toward(dna, b, k, now => new[] { now * 0.8f, now * 0.6f })) yield return x;
        }

        // ---------------- 電池：使う電力を減らす・太陽電池 ----------------

        static readonly (string behavior, string key)[] PowerKeys =
        {
            ("heat", "powerW"), ("cool", "powerW"), ("illuminate", "lumens"), ("blow_air", "airSpeed"), ("vacuum", "airflowM3h"), ("purify_air", "airflowM3h"),
            ("humidify", "mistMlH"), ("show_display", "brightnessNits"), ("spray_water", "pressureKPa"), ("spray_water", "flowLpm"), ("notify_phone", "sendPerHour"),
            ("play_audio", "loudnessDb"), ("heat_cook", "powerW"), ("propel_water", "speedLimit"),
        };

        static IEnumerable<(string, RevisionProposal)> LessPower(InventionDna dna, ExperimentPlan plan)
        {
            var e = EnergyModel.Evaluate(dna, plan.Get("usage", "hoursPerDay"), plan.Get("usage", "activePercent"), plan.Get("usage", "sunHours"));
            // 電力の大きい部品：同じ能力で電力の小さい品番
            foreach (var c in e.Consumers.OrderByDescending(c => c.Watts * (c.Continuous ? 1f : e.ActiveRatio)).Take(4))
            {
                var p = dna.FindPart(c.PartId);
                if (p?.ModelInfo == null) continue;
                var m = PartModels.OfType(p.Type).Where(x => (x.Spec("powerW") ?? 0f) > 0f && x.Spec("powerW").Value < c.Watts * 0.8f && KeepsWork(dna, p, x)).OrderBy(x => x.Spec("powerW").Value).FirstOrDefault();
                if (m != null) yield return ($"{Label(dna, p)}を電力の小さい{m.LabelJa}にする", P(Update(p, scale: m.Size, model: m.Id)));
            }
            foreach (var (b, k) in PowerKeys)
                foreach (var x in Toward(dna, b, k, now => new[] { now * 0.7f, now * 0.4f })) yield return x;
            // 品番の電力で数える部品（照明・画面など）：弱い品番に替えて、機能の値も下げる
            foreach (var (b, k) in PowerKeys)
            {
                var p = dna.FindPart(dna.FindBehavior(b)?.TargetPart ?? "");
                float w = p?.ModelInfo?.Spec("powerW") ?? 0f;
                var info = LabCatalog.Behavior(b)?.Param(k);
                if (w <= 0f || info == null) continue;
                float now = dna.GetParameter(b, k, info.Default);
                foreach (var m in PartModels.OfType(p.Type).Where(m => SameRole(p, m) && (m.Spec("powerW") ?? 0f) > 0f && m.Spec("powerW").Value < w * 0.8f).OrderByDescending(m => m.Spec("powerW").Value).Take(4))
                {
                    var trial = dna.Clone(); var tp = trial.FindPart(p.Id); tp.Model = m.Id; tp.Scale = m.Size;
                    float v = Mathf.Min(now, PartModels.CapacityOf(trial, trial.FindBehavior(b), k)?.Value ?? now);
                    if (v < info.Min || v < now * 0.3f) continue; // 弱くしすぎると、役目を果たせない
                    yield return ($"{Label(dna, p)}を {m.LabelJa} にし、{info.LabelJa}を {LabCatalog.FormatValue(info, v)} にする", P(Update(p, scale: m.Size, model: m.Id), Param(b, k, v)));
                }
            }
        }

        // ---------------- 部品代：安い品番・素材 ----------------

        static IEnumerable<(string, RevisionProposal)> Cheaper(InventionDna dna)
        {
            float now = CostModel.Evaluate(dna).Jpy;
            var list = new List<(float saved, string title, RevisionProposal p)>();
            void Put(string title, PartSpec p, Vector3? scale, string material, string model)
            {
                var trial = dna.Clone(); var tp = trial.FindPart(p.Id);
                if (scale.HasValue) tp.Scale = scale.Value;
                if (material != null) tp.Material = material;
                if (model != null) tp.Model = model;
                float saved = now - CostModel.Evaluate(trial).Jpy;
                if (saved > now * 0.01f) list.Add((saved, title, P(Update(p, scale: scale, material: material, model: model))));
            }
            foreach (var p in dna.Parts)
            {
                var m = p.ModelInfo;
                if (m != null && m.PriceJpy > 0f)
                {
                    var x = PartModels.OfType(p.Type).Where(x => x.PriceJpy > 0f && x.PriceJpy < m.PriceJpy * 0.85f && KeepsWork(dna, p, x)).OrderBy(x => (x.Size - p.Scale).sqrMagnitude).FirstOrDefault();
                    if (x != null) Put($"{Label(dna, p)}を {x.LabelJa} にする", p, x.Size, null, x.Id);
                }
                else foreach (var mat in new[] { "plastic", "fabric", "foam" }.Where(x => x != p.MaterialOrDefault))
                        Put($"{Label(dna, p)}の素材を{LabCatalog.Material(mat).LabelJa}にする", p, null, mat, null);
            }
            foreach (var x in list.OrderByDescending(x => x.saved).Take(12)) yield return (x.title, x.p);
        }

        // ---------------- たたむ：長い柄を短くする・小さくする ----------------

        static IEnumerable<(string, RevisionProposal)> ShorterPole(InventionDna dna)
        {
            foreach (var x in MoreFolds(dna)) yield return x;
            var pole = dna.Parts.Where(p => BarParts.Contains(p.Type) && p.Joint == null).OrderByDescending(p => Mathf.Abs(p.Scale.y)).FirstOrDefault();
            if (pole != null)
                foreach (float k in new[] { 0.8f, 0.65f, 0.5f })
                {
                    float now = Mathf.Abs(pole.Scale.y), cut = now * (1f - k);
                    if (now * k < 0.35f) break; // 短すぎる柄は使えない
                    // 柄より上の部品も、短くした分だけ下げる
                    var ops = new List<RevisionOperation> { Update(pole, scale: new Vector3(pole.Scale.x, now * k, pole.Scale.z), pos: pole.Position + Vector3.down * cut * 0.5f) };
                    ops.AddRange(dna.Parts.Where(p => p != pole && p.Joint == null && p.Position.y > pole.Position.y).Select(p => Update(p, pos: p.Position + Vector3.down * cut)));
                    yield return ($"{Label(dna, pole)}を長さ {Cm(now * k)} cm にする", P(ops.ToArray()));
                }
            foreach (var x in SmallerCanopy(dna)) yield return x;
        }

        /// <summary>折る所を増やす：ヒンジを足す・段数の多い伸縮する柄の品番にする（段数の値も合わせる）。</summary>
        static IEnumerable<(string, RevisionProposal)> MoreFolds(InventionDna dna)
        {
            var part = dna.FindPart(dna.FindBehavior("fold")?.TargetPart ?? "");
            var info = LabCatalog.Behavior("fold")?.Param("sections");
            if (part == null || info == null) yield break;
            int now = FoldModel.Evaluate(dna, part, info.Max, 2f).MaxSections;
            if (part.Type == "hinge")
                foreach (int more in new[] { 1, 2 })
                {
                    if (now + more > info.Max) yield break;
                    var add = Enumerable.Range(1, more).Select(i =>
                    {
                        var op = Add(dna, "fold-hinge-" + i, "hinge", part.Position + Vector3.up * LayoutFixer.Half(part).y * 2f * i, part.Scale, part.ShapeOrDefault, part.MaterialOrDefault);
                        op.Part.Model = part.Model;
                        return op;
                    }).ToList();
                    add.Add(Param("fold", "sections", now + more));
                    yield return ($"折る所を {more} つ増やして {now + more} つ折りにする", P(add.ToArray()));
                }
            else if (part.Type == "telescopic")
                foreach (var m in PartModels.OfType(part.Type).Where(m => (m.Spec("sections") ?? 0f) > now).OrderBy(m => m.Spec("sections")).Take(2))
                    yield return ($"{Label(dna, part)}を {m.LabelJa} にする", P(Update(part, scale: m.Size, model: m.Id), Param("fold", "sections", Mathf.Min(info.Max, m.Spec("sections").Value))));
        }

        static IEnumerable<(string, RevisionProposal)> MoreSun(InventionDna dna)
        {
            var sun = dna.Parts.Where(p => p.Type == EnergyModel.Solar).OrderBy(p => p.ModelInfo?.Spec("powerW") ?? 0f).FirstOrDefault();
            float now = sun?.ModelInfo?.Spec("powerW") ?? 0f;
            if (sun == null && !PlanCandidates.UsedOutdoors(dna)) yield break;
            foreach (var m in PartModels.OfType(EnergyModel.Solar).Where(m => (m.Spec("powerW") ?? 0f) > now * 1.05f).OrderBy(m => m.Spec("powerW").Value))
            {
                if (sun != null) { yield return ($"太陽電池を {m.LabelJa} にする", P(Update(sun, scale: m.Size, model: m.Id))); continue; }
                var top = dna.Parts.Where(p => p.Joint == null).OrderByDescending(p => p.Position.y + LayoutFixer.Half(p).y).First();
                var op = Add(dna, "solar", EnergyModel.Solar, top.Position + new Vector3(0f, LayoutFixer.Half(top).y + m.Size.y * 0.5f, 0f), m.Size);
                op.Part.Model = m.Id;
                yield return ($"{m.LabelJa}を足す", P(op));
            }
        }

        // ---------------- 倒れにくさ：足りない側に支えとキャスターを足す ----------------

        static IEnumerable<(string, RevisionProposal)> Steadier(InventionDna dna, ExperimentPlan plan, string metric)
        {
            if (!StabilityModel.Applies(dna)) yield break;
            var st = plan.Has("payload") ? StabilityModel.Evaluate(dna, plan.Get("payload", "kg"), plan.Get("payload", "sizeM")) : StabilityModel.Evaluate(dna);
            if (!st.Valid) yield break;
            bool wheels = dna.Parts.Any(p => Rolling.Contains(p.Type));
            float limit = metric == "climbedRatio" ? plan.Get("slope", "angleDeg") + 3f : BlockCoefficients.V("standTipLimitDeg") + 2f;
            foreach (float need in new[] { limit, limit + 8f })
            {
                float d = (st.Center.y - st.Floor) * Mathf.Tan(need * Mathf.Deg2Rad) + 0.01f;
                var sides = new List<(string ja, Vector3 at, bool alongZ)>();
                if (st.Center.z - st.MinZ < d) sides.Add(("後ろ", new Vector3(st.Center.x, 0f, st.Center.z - d), true));
                if (metric == "standTipDeg")
                {
                    if (st.MaxZ - st.Center.z < d) sides.Add(("前", new Vector3(st.Center.x, 0f, st.Center.z + d), true));
                    if (st.Center.x - st.MinX < d) sides.Add(("左", new Vector3(st.Center.x - d, 0f, st.Center.z), false));
                    if (st.MaxX - st.Center.x < d) sides.Add(("右", new Vector3(st.Center.x + d, 0f, st.Center.z), false));
                }
                if (sides.Count == 0) continue;
                var ops = new List<RevisionOperation>(); int n = 0;
                foreach (var s in sides) Support(dna, st.Floor, s.at, s.alongZ ? 2 : 0, wheels, ++n, ops);
                yield return ($"{string.Join("・", sides.Select(s => s.ja))}に{(need > limit ? "長い" : "")}支えと{(wheels ? "キャスター" : "足")}を付ける", P(ops.ToArray()));
            }
            // いちばん後ろの車輪を、後ろへ動かす
            var rear = dna.Parts.Where(p => p.Type == "wheel" && p.Joint == null).ToList();
            if (rear.Count < 3) yield break;
            float z = rear.Min(p => p.Position.z);
            var back = rear.Where(p => p.Position.z <= z + 0.02f).ToList();
            foreach (float by in new[] { 0.05f, 0.1f, 0.2f })
                yield return ($"後ろの車輪を {Cm(by)} cm 後ろへ移す", P(back.Select(p => Update(p, pos: p.Position + Vector3.back * by)).ToArray()));
        }

        /// <summary>
        /// at（床の上の点）で床に着く支えを足す：本体の側面から横に棒を出し、その先に床まで届くキャスター（走らない物は足）を付ける。
        /// 本体がその点の上まで張り出していれば、本体の底に直接付ける。axis は棒を出す向き（0 = 左右、2 = 前後）。
        /// </summary>
        static void Support(InventionDna dna, float floor, Vector3 at, int axis, bool wheels, int n, List<RevisionOperation> ops)
        {
            var solid = dna.Parts.Where(p => !Rolling.Contains(p.Type) && p.Type != "canopy" && p.Joint == null).ToList();
            if (solid.Count == 0) return;
            float Low(PartSpec p) => p.Position.y - LayoutFixer.Half(p).y;
            var body = solid.Where(p => Low(p) <= floor + 0.35f).OrderByDescending(p => MassModel.Part(p).SolidM3).FirstOrDefault() ?? solid.OrderBy(Low).First();
            var h = LayoutFixer.Half(body);
            float sign = at[axis] >= body.Position[axis] ? 1f : -1f, face = body.Position[axis] + sign * h[axis];
            int cross = axis == 0 ? 2 : 0;
            at[cross] = Mathf.Clamp(at[cross], body.Position[cross] - h[cross], body.Position[cross] + h[cross]);
            float under = Low(body);
            if (sign * at[axis] > sign * face - 0.01f)
            {
                float y = Mathf.Clamp(floor + 0.065f, under + 0.01f, Mathf.Max(under + 0.01f, body.Position.y + h.y - 0.01f));
                float from = face - sign * 0.002f, len = Mathf.Abs(at[axis] - from) + 0.02f;
                var pos = at; pos.y = y; pos[axis] = from + sign * len * 0.5f;
                var scale = new Vector3(0.03f, 0.02f, 0.03f); scale[axis] = len;
                ops.Add(Add(dna, "outrigger-" + n, "frame", pos, scale, "box", "aluminum"));
                under = y - 0.01f;
            }
            float tall = under - floor;
            if (tall < 0.016f) return;
            float roll = Mathf.Min(tall, 0.1f), wide = Mathf.Clamp(roll * 0.75f, 0.02f, 0.06f);
            if (tall > roll + 1e-3f)
                ops.Add(Add(dna, "outrigger-" + n + "-leg", "frame", new Vector3(at.x, floor + roll + (tall - roll) * 0.5f, at.z), new Vector3(0.025f, tall - roll, 0.025f), "box", "aluminum"));
            ops.Add(Add(dna, (wheels ? "caster-" : "support-foot-") + n, wheels ? "caster" : "frame", new Vector3(at.x, floor + roll * 0.5f, at.z), new Vector3(wide, roll, wide), "cylinder", "rubber"));
        }

        // ---------------- 気づく：距離と視野を一緒に広げる・見える範囲の広いセンサー ----------------

        /// <summary>周りの物や人までの距離・向きが分かるセンサー。</summary>
        static readonly HashSet<string> Sees = new HashSet<string> { "camera", "stereo", "ultrasonic", "tof", "lidar" };

        static IEnumerable<(string, RevisionProposal)> WiderEye(InventionDna dna)
        {
            var b = dna.FindBehavior("detect");
            var info = LabCatalog.Behavior("detect");
            if (b == null || info == null) yield break;
            var range = info.Param("rangeM"); var fov = info.Param("fovDeg");
            (string, RevisionProposal) Both(InventionDna d, float r, float f, string lead, RevisionOperation op)
            {
                string t = $"{range.LabelJa}を {LabCatalog.FormatValue(range, r)}、{fov.LabelJa}を {LabCatalog.FormatValue(fov, f)} にする";
                return (lead == null ? t : lead + "にし、" + t, P(op, Param("detect", "rangeM", r), Param("detect", "fovDeg", f)));
            }
            float Top(InventionDna d, ParameterInfo pi) => TopOf(d, "detect", pi);
            float r0 = dna.GetParameter("detect", "rangeM", range.Default), f0 = dna.GetParameter("detect", "fovDeg", fov.Default), rTop = Top(dna, range), fTop = Top(dna, fov);
            foreach (float k in new[] { 1.5f, 2.5f, 100f })
                yield return Both(dna, Mathf.Min(rTop, r0 * k), Mathf.Min(fTop, f0 * k), null, null);
            var eye = dna.FindPart(b.TargetPart ?? "");
            if (eye == null) yield break;
            foreach (var m in PartModels.OfType(eye.Type).Where(m => m.Id != eye.Model && Sees.Contains(m.Variant ?? "") && !OneOfAKind.Contains(m.Id) && (m.Spec("rangeM") ?? 0f) * (m.Spec("fovDeg") ?? 0f) > rTop * fTop * 0.5f).OrderByDescending(m => Mathf.Min(12f, m.Spec("rangeM") ?? 0f) * (m.Spec("fovDeg") ?? 0f)).Take(4))
            {
                var trial = dna.Clone(); var tp = trial.FindPart(eye.Id); tp.Model = m.Id; tp.Scale = m.Size;
                yield return Both(trial, Mathf.Min(12f, Top(trial, range)), Top(trial, fov), $"{Label(dna, eye)}を {m.LabelJa} ", Update(eye, scale: m.Size, model: m.Id));
            }
        }

        // ---------------- 段差：クローラー・脚を高くする ----------------

        static IEnumerable<(string, RevisionProposal)> TallerDrive(InventionDna dna, ExperimentPlan plan)
        {
            float h = plan.Get("step", "heightM");
            foreach (var (type, ratio) in new[] { ("crawler", BlockCoefficients.V("crawlerStepRatio")), ("leg", BlockCoefficients.V("legStepRatio")) })
            {
                var parts = dna.Parts.Where(p => p.Type == type && p.Joint == null).ToList();
                if (parts.Count == 0) continue;
                float need = Mathf.Ceil(h / ratio * 1.05f * 100f) / 100f;
                foreach (float down in new[] { 0f, h, h * 2f })
                    yield return ($"{TypeName(type)}の高さを {Cm(Mathf.Max(need, Mathf.Abs(parts[0].Scale.y) + down))} cm にする", P(parts.Select(p =>
                    {
                        float now = Mathf.Abs(p.Scale.y), next = Mathf.Max(need, now + down);
                        return Update(p, scale: new Vector3(p.Scale.x, next, p.Scale.z), pos: p.Position + Vector3.down * (next - now) * 0.5f);
                    }).ToArray()));
            }
            // 底がつかえるときは、床に着く物を全部下げて本体を上げる
            var st = CheckModels.Step(dna);
            var movers = dna.Parts.Where(p => (Rolling.Contains(p.Type) || p.Type == "leg") && p.Joint == null).ToList();
            if (st.ClearanceM < h && movers.Count > 0)
            {
                float down = h - st.ClearanceM + 0.005f;
                yield return ($"車輪や脚を {Cm(down)} cm 下げる", P(movers.Select(p => Update(p, pos: p.Position + Vector3.down * down)).ToArray()));
            }
        }

        // ---------------- 動きの手順：速く・早めに動かす ----------------

        static IEnumerable<(string, RevisionProposal)> FasterProgram(InventionDna dna)
        {
            if (dna.Program == null) yield break;
            var joints = dna.Program.Rules.SelectMany(r => r.Do).Where(a => a.Action == ProgramAction.MoveJoint).Select(a => a.Joint).Distinct().ToList();
            foreach (var id in joints)
            {
                var j = dna.FindPart(id)?.Joint;
                if (j == null) continue;
                foreach (float k in new[] { 1.5f, 2.5f })
                {
                    float v = Mathf.Min(j.Speed * k, j.IsHinge ? ProgramCatalog.HingeSpeedMax : ProgramCatalog.SliderSpeedMax);
                    if (v <= j.Speed * 1.01f) continue;
                    var ops = new List<RevisionOperation> { new RevisionOperation { Op = RevisionOps.UpdateJoint, PartId = id, RuleField = "speed", Value = v } };
                    foreach (var r in dna.Program.Rules)
                        for (int i = 0; i < r.Do.Count; i++)
                            if (r.Do[i].Action == ProgramAction.MoveJoint && r.Do[i].Joint == id && r.Do[i].Speed.HasValue)
                                ops.Add(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = r.Id, RuleField = "speed", Index = i, Value = v });
                    yield return ($"{PartNames.Label(dna, id)}を動かす速さを {v.ToString(j.IsHinge ? "0" : "0.00", Ci)}{(j.IsHinge ? "°" : " m")}/秒 にする", P(ops.ToArray()));
                }
            }
            for (int n = 0; n < dna.Program.Rules.Count; n++)
            {
                var r = dna.Program.Rules[n];
                if (!r.Enabled) continue;
                string name = $"ルール {n + 1} ";
                for (int i = 0; i < r.Do.Count; i++)
                    if (r.Do[i].Action == ProgramAction.Wait)
                        foreach (float k in new[] { 0.5f, 0f, 2f })
                        {
                            float v = Mathf.Max(ProgramCatalog.MinWait, r.Do[i].Seconds * k);
                            if (Mathf.Abs(v - r.Do[i].Seconds) < 0.01f) continue;
                            yield return ($"{name}の待つ時間を {v.ToString("0.0", Ci)} 秒 にする", P(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = r.Id, RuleField = "seconds", Index = i, Value = v }));
                        }
                for (int i = 0; i < r.When.Count; i++)
                    if (r.When[i].Sensor == "target_distance")
                        foreach (float k in new[] { 1.5f, 2f, 0.7f })
                            yield return ($"{name}の始まる距離を {(r.When[i].Value * k).ToString("0.0", Ci)} m にする", P(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = r.Id, RuleField = "when", Index = i, Value = r.When[i].Value * k }));
            }
        }

        // ---------------- 衝撃：厚みと硬さを合わせる ----------------

        static IEnumerable<(string, RevisionProposal)> ThickerCushion(InventionDna dna, ExperimentPlan plan)
        {
            var b = dna.FindBehavior("impact_cushion");
            var part = b == null ? null : dna.FindPart(b.TargetPart ?? "");
            var kInfo = LabCatalog.Behavior("impact_cushion")?.Param("stiffness");
            if (part == null || kInfo == null || !plan.Has("drop")) yield break;
            float weight = plan.Get("drop", "massKg") * RealityModel.Gravity, energy = weight * plan.Get("drop", "heightM");
            float now = dna.GetParameter("impact_cushion", "thicknessM", 0.03f);
            int thin = part.Scale.x <= part.Scale.y && part.Scale.x <= part.Scale.z ? 0 : part.Scale.y <= part.Scale.z ? 1 : 2;
            foreach (float t in new[] { now, 0.03f, 0.05f, 0.08f, 0.12f }.Where(t => t >= now - 1e-4f))
                foreach (float use in new[] { 0.6f, 0.8f })
                {
                    // 落ちるエネルギーを、厚みの 6〜8 割つぶれて受け止める硬さ：½kx² = mg(h+x)
                    float x = t * use, k = Mathf.Clamp(2f * (energy + weight * x) / (x * x), kInfo.Min, kInfo.Max);
                    var ops = new List<RevisionOperation>();
                    bool thicker = t > now + 1e-4f;
                    if (thicker)
                    {
                        var s = part.Scale; s[thin] = Mathf.Max(s[thin], t);
                        ops.Add(Update(part, scale: s)); ops.Add(Param("impact_cushion", "thicknessM", t));
                    }
                    ops.Add(Param("impact_cushion", "stiffness", k));
                    yield return ((thicker ? $"{Label(dna, part)}の厚みを {Cm(t)} cm にし、" : "") + $"硬さを {LabCatalog.FormatValue(kInfo, k)} にする", P(ops.ToArray()));
                }
        }

        // ---------------- 雨：寄せる・下げる・広げる・側面 ----------------

        static IEnumerable<(string, RevisionProposal)> RainMoves(InventionDna dna)
        {
            foreach (var x in Toward(dna, "follow_head", "windLead", now => new[] { 1f, 0.5f })) yield return x;
            foreach (var x in Toward(dna, "follow_head", "heightOffset", now => new[] { 0.25f, 0.15f }.Where(v => v < now).ToArray())) yield return x;
            foreach (var key in new[] { "radius", "skirtLength", "effectiveness" })
            {
                var pi = LabCatalog.Behavior("rain_shield")?.Param(key);
                if (pi == null || dna.FindBehavior("rain_shield") == null) continue;
                float now = dna.GetParameter("rain_shield", key, pi.Default), top = pi.RealityMax ?? pi.Max;
                foreach (float raw in key == "skirtLength" ? new[] { 0.2f, 0.4f, 0.6f, 0f } : new[] { now * 1.2f, top, now * 0.85f })
                {
                    float v = Mathf.Clamp(raw, pi.Min, top);
                    if (Mathf.Abs(v - now) > 1e-3f) yield return ($"{pi.LabelJa}を {LabCatalog.FormatValue(pi, v)} にする", P(Param("rain_shield", key, v)));
                }
            }
            foreach (var x in Toward(dna, "stabilize", "stabilizationStrength", now => new[] { 1f, 0.6f })) yield return x;
            foreach (var x in LighterParts(dna).Take(8)) yield return x;
        }

        // ---------------- 届かないとき ----------------

        /// <summary>どの変更でも届かなかった理由と、別の仕組みで設計を頼む文。</summary>
        internal static FixLimit WhyNot(InventionDna dna, RainExperimentResult before, ExperimentPlan plan, List<CriterionCheck> unreached, Dictionary<string, float> best, Dictionary<string, string> against = null)
        {
            bool flies = dna.Parts.Any(p => p.Type == "thruster") || HeadForm.Floats(dna) || dna.FindBehavior("hover") != null;
            string purpose = (string.IsNullOrWhiteSpace(dna.Purpose) ? dna.Name : dna.Purpose).TrimEnd('。', '．', '.', ' ');
            if (purpose.Length > 90) purpose = purpose.Substring(0, 90);
            var c = unreached.FirstOrDefault();
            if (c == null)
            {
                // 合格条件の数値は届いたのに、運べない・電池切れなどで不合格の実験
                var (a, q) = OtherWay(dna, "", flies);
                string limit = before.Limits.Count > 0 ? ProductExplain.Plain(before.Limits[0]) : "最後まで動き続けられません";
                return new FixLimit { Reason = limit, Alternative = a, Request = $"{purpose}。ただし、{q}" };
            }
            string label = PlainLabel(c.Metric);
            float? v0 = ResultCriteria.ValueOf(before, c.Metric);
            float? b = best.TryGetValue(c.Metric, out float bv) ? bv : v0;
            if (b.HasValue && v0.HasValue && (c.Criterion.Op == ">=" ? v0.Value > b.Value : v0.Value < b.Value)) b = v0;
            string got = Reading(c.Metric, b);
            var l = new FixLimit { Metric = c.Metric };
            if (flies && c.Metric == "operatingNoiseDb")
                l.Reason = $"浮かぶための推進ユニットは 1 個で約 {BlockCoefficients.V("thrusterNoiseDb"):0} dB の音を出し、囲うと風が出ないので静かにできません";
            else if (flies && (c.Metric == "chargeDays" || c.Metric == "selfPowerRatio"))
                l.Reason = $"浮かんでいる間は大きな電力を使い続けるので、{label}は {got} までです";
            else if (b.HasValue && c.Criterion.Check(b.Value))
                l.Reason = against != null && against.TryGetValue(c.Metric, out var other) ? $"{label}を合格にすると、{Worse(other)}" : $"{label}だけなら届きますが、ほかの合格条件と同時には満たせません";
            else if (!b.HasValue)
                l.Reason = $"{label}を測れません";
            else
            {
                bool up = c.Criterion.Op == ">=";
                string goal = MetricText.Value(ExperimentCatalog.Metric(c.Metric), c.Criterion.Value).Trim() + (up ? " 以上" : c.Criterion.Value > 0f ? " 以下" : "");
                l.Reason = $"部品と値を変えても、{label}は {got} までしか{(up ? "上がりません" : "下がりません")}。合格は {goal}です";
            }
            // 重くなるために合格できないときは、体に付けない形をすすめる
            bool heavy = against != null && against.TryGetValue(c.Metric, out var blocked) && (blocked == "mountLoadRatio" || blocked == "walkLoadRatio" || blocked == "neckMomentNm");
            l.Reason = Spaced(l.Reason);
            var (alt, ask) = OtherWay(dna, heavy ? "mountLoadRatio" : c.Metric, flies);
            l.Alternative = alt;
            l.Request = $"{purpose}。ただし、{ask}";
            return l;
        }

        /// <summary>代わりに不合格になる基準を、起きることの言葉で。</summary>
        static string Worse(string metric)
        {
            switch (metric)
            {
                case "mountLoadRatio": case "walkLoadRatio": return "体に付ける重さが目安を超えます";
                case "neckMomentNm": return "首の負担が目安を超えます";
                case "standTipDeg": case "backTipRatio": case "climbedRatio": return "倒れやすくなります";
                case "operatingNoiseDb": return "音が大きくなりすぎます";
                case "wetPartCount": return "雨で濡れる電気部品が残ります";
                case "partsCostJpy": return "部品代が上限を超えます";
                case "viewBlockedRatio": return "前が見えにくくなります";
                default: return $"{PlainLabel(metric)}が不合格になります";
            }
        }

        /// <summary>別の仕組み：短い説明と、設計を頼む文の後半。</summary>
        static (string alt, string ask) OtherWay(InventionDna dna, string metric, bool flies)
        {
            if (flies)
            {
                if (dna.Mount == "foot") return ("浮かべずに、ばねで歩きを助ける靴", "推進ユニットで浮かべず、ばねと軽い靴底で歩きを助ける靴にして");
                if (dna.FindBehavior("rain_shield") != null || dna.FindBehavior("sun_shade") != null) return ("浮かべずに、頭に付けて支える形", "推進ユニットで浮かべず、頭に付けて支える軽い形にして");
                return ("浮かべずに、車輪で走る形", "推進ユニットで浮かべず、車輪で走る形にして");
            }
            switch (metric)
            {
                case "operatingNoiseDb": return ("モーターを使わず、手やばねで動かす形", "モーターを使わず、手かばねで動かす静かな形にして");
                case "mountLoadRatio": case "walkLoadRatio": case "neckMomentNm": return ("体に付けずに、床に置くか車輪で動かす形", "体に付けず、床に置くか車輪で動かす形にして");
                case "chargeDays": case "selfPowerRatio": return ("コンセントから電気を取る形", "電池でなく、コンセントから電気を取る形にして");
                case "wetPartCount": return ("電気を使わない形", "電気部品を使わず、雨に濡れても使える形にして");
                case "standTipDeg": case "climbedRatio": case "backTipRatio": return ("低くて幅の広い形", "重心が低く、床に着く幅の広い形にして");
                case "bagFitRatio": return ("柄を外して、覆いと別々にたたむ形", "柄を外せて、覆いと柄を別々にたたんでかばんにしまえる形にして");
                case "coverageRatio": return ("横からの雨も防ぐ、側面のある形", "上だけでなく、横からの雨も防ぐ側面のある形にして");
                default: return ("ほかの仕組みで同じ目的をかなえる形", "今とは違う仕組みで作って");
            }
        }
    }
}
