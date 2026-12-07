using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 開発者が製品化を考えるための情報（2026-11-29、D-61）：仕様の要約（数値の幅つき）と、現実にするための課題。
    /// どちらも設計と、今の版を今の計算のしかたで測った実験だけから作る（前の版の値を混ぜない）。
    /// </summary>
    public static class DeveloperInfo
    {
        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        /// <summary>今の版を、今の計算のしかたで測った REALITY の実験（同じ実験は新しいものだけ）。</summary>
        public static List<RainExperimentResult> CurrentExperiments(SavedInvention inv)
        {
            var dna = inv.Current;
            return inv.Experiments
                .Where(e => e.IsReality && e.Revision == dna.Revision && e.ModelVersion == RainExperimentResult.CurrentModelVersion)
                .GroupBy(e => PublicationBuilder.Title(e)).Select(g => g.Last()).ToList();
        }

        // ---------------- 仕様の要約 ----------------
        public sealed class SpecRow { public string Label = "", Value = "", Range = "", Note = ""; }

        public static List<SpecRow> Spec(InventionDna dna, List<RainExperimentResult> current)
        {
            var rows = new List<SpecRow>();
            var budget = MassBudget.Of(dna);
            // 大きさは載せない：サイトが試作品の 3D（覆いの丸みなど、見た目の形を含む）から測って出す。部品の箱から出すと 3D と食い違う
            string mount = LabCatalog.Mount(dna.Mount)?.LabelJa ?? dna.Mount;
            rows.Add(new SpecRow
            {
                Label = "付け方",
                Value = HeadForm.Worn(dna) ? "頭に付ける（バンドと支柱で覆いを支える）"
                    : HeadForm.Floats(dna) ? "頭の上に浮いてついていく（体に触れない）"
                    : MassModel.BodyLoadLimitKg(dna) != null ? $"{mount}に付ける" : $"{mount}（体に付けない）",
            });
            float lo = MassModel.TotalKg(dna, RealityCase.Optimistic), hi = MassModel.TotalKg(dna, RealityCase.Pessimistic);
            var assumed = budget.Assumed.Select(a => a.LabelJa).ToList();
            rows.Add(new SpecRow
            {
                Label = "重さ", Value = $"{F2(budget.TotalKg)} kg", Range = Range(lo, hi, "0.00", "kg"),
                Note = assumed.Count > 0 ? $"設計に無い{string.Join("と", assumed)}を計算で仮定して含む" : "",
            });
            var rain = current.LastOrDefault(e => e.IsRain && e.PowerW.HasValue);
            if (rain != null)
            {
                rows.Add(new SpecRow { Label = "使う電力", Value = $"{rain.PowerW.Value.ToString("0", Ci)} W", Range = Range(rain.PowerWMin, rain.PowerWMax, "0", "W") });
                if (rain.RuntimeMinutes.HasValue)
                    rows.Add(new SpecRow { Label = "電池で使える時間", Value = $"{rain.RuntimeMinutes.Value.ToString("0", Ci)} 分", Range = Range(rain.RuntimeMinutesMin, rain.RuntimeMinutesMax, "0", "分") });
            }
            if (StabilityModel.Applies(dna)) { var st = StabilityModel.Evaluate(dna); if (st.Valid) rows.Add(new SpecRow { Label = "後ろに倒れずに上れる坂", Value = $"{Mathf.Clamp(st.TipBackDeg, 0f, 90f).ToString("0.0", Ci)}°" }); }
            // 実験ごとの主な結果と条件（どの条件で、どこまでできたか）
            foreach (var r in current)
            {
                if (rows.Count >= 12) break;
                var m = PublicationBuilder.Metrics(r).FirstOrDefault(x => x.Value<bool>("primary"));
                if (m == null) continue;
                string unit = m.Value<string>("unit");
                var cond = string.Join("・", PublicationBuilder.Conditions(r).Where(c => c.label != "時間").Take(4).Select(c => $"{c.label} {c.value}"));
                bool passed = r.IsRain ? r.Success : r.Passed ?? false;
                rows.Add(new SpecRow
                {
                    Label = PublicationBuilder.Title(r),
                    Value = $"{m.Value<string>("label")} {m.Value<string>("display")}{(string.IsNullOrEmpty(unit) ? "" : " " + unit)}",
                    Note = (passed ? "目安を満たした" : "目安に届かない") + (string.IsNullOrEmpty(cond) ? "" : "：" + cond),
                });
            }
            return rows.Take(12).ToList();
        }

        static string Range(float lo, float hi, string fmt, string unit) =>
            Mathf.Abs(hi - lo) < 1e-4f ? "" : $"{Mathf.Min(lo, hi).ToString(fmt, Ci)}〜{Mathf.Max(lo, hi).ToString(fmt, Ci)} {unit}";
        static string Range(float? lo, float? hi, string fmt, string unit) => lo.HasValue && hi.HasValue ? Range(lo.Value, hi.Value, fmt, unit) : "";
        static string F2(float v) => v.ToString("0.00", Ci);

        // ---------------- 現実にするための課題 ----------------
        /// <summary>電気で動く部品（電池・電源が要る）。</summary>
        static readonly HashSet<string> Powered = new HashSet<string>
        { "motor", "light", "heater", "cooler", "fan", "pump", "display", "speaker", "vibrator", "radio", "thruster", "valve", "atomizer", "projector", "dispenser",
          "winch", "conveyor", "turntable", "solenoid", "scissor_lift" };
        static readonly HashSet<string> PowerSources = new HashSet<string> { "battery", "solar", "charger", "capacitor", "hand_generator", "piezo", "power_plug" };

        /// <summary>
        /// 現実にするための課題：確かめられない要望・目安に届かない実験に加えて、形と使い方から決まる課題
        /// （浮かぶ機械の落下・音・法規、計算で仮定した部品、体に載る重さ、電源の無い電気部品、熱・回る羽根）。
        /// </summary>
        public static List<string> Challenges(InventionDna dna, List<FunctionNeed> needs, List<RainExperimentResult> current)
        {
            var list = new List<string>();
            foreach (var n in needs.Where(n => n.Status == "unverifiable"))
                list.Add(string.IsNullOrEmpty(n.Note) ? $"{n.Need}は確かめられていない" : $"{n.Need}：{n.Note}");
            foreach (var r in current)
            {
                bool passed = r.IsRain ? r.Success : r.Passed ?? true;
                if (passed) continue;
                var m = PublicationBuilder.Metrics(r).FirstOrDefault(x => x.Value<bool>("primary"));
                if (m == null) { list.Add($"{PublicationBuilder.Title(r)}で目安に届かない"); continue; }
                string unit = m.Value<string>("unit");
                list.Add($"{PublicationBuilder.Title(r)}で、{m.Value<string>("label")}が {m.Value<string>("display")}{(string.IsNullOrEmpty(unit) ? "" : " " + unit)} と目安に届かない");
            }
            // 確かめるべき法律（2026-12-07。SERVICE_READINESS 114。合否は出さない）。頭の上を飛ぶ物は、下で人の上を飛ぶことと合わせて書く
            foreach (var law in LegalChecklist.For(dna))
                if (!(HeadForm.Floats(dna) && law.Id.StartsWith("drone")))
                    list.Add($"確かめる法律：{law.Law}。{law.Check}");

            var budget = MassBudget.Of(dna);
            float kg = budget.TotalKg;
            var assumed = budget.Assumed.Select(a => a.LabelJa).ToList();
            if (assumed.Count > 0)
                list.Add($"{string.Join("と", assumed)}は設計に無く、計算で仮定している。部品を選び、重さと電力を確かめ直す必要がある");

            if (HeadForm.Floats(dna))
            {
                list.Add($"頭の上を約 {F2(kg)} kg の機械が飛ぶ。止まったときにゆっくり降りるしくみなど、落ちても頭を守るしくみが要る");
                list.Add("ローターが頭のすぐ上で回る。髪や手が入らない覆いと、音と吹き下ろしの風の大きさの確認が要る");
                list.Add("日本では 100 g 以上の無人航空機は機体の登録が要り、人の上を飛ばすには厳しい条件がある。航空法でこの使い方ができるかの確認が要る");
                var rain = current.LastOrDefault(e => e.IsRain && e.RuntimeMinutes.HasValue);
                if (rain != null && rain.RuntimeMinutes.Value < 60f)
                    list.Add($"電池で使えるのは約 {rain.RuntimeMinutes.Value.ToString("0", Ci)} 分。使いたい時間に足りるかの確認が要る");
            }
            else if (dna.Mount == "air" && !dna.Parts.Any(p => p.Type == "thruster"))
                list.Add("空中に浮かぶ設計なのに、推進ユニットが無い。浮かぶしくみを決める必要がある");

            if (HeadForm.Worn(dna))
                list.Add("風が強いと、覆いが支柱を通して首を横に倒そうとする。頭と首への負担を人で確かめる必要がある");
            var limit = MassModel.BodyLoadLimitKg(dna);
            if (limit.HasValue && kg > limit.Value)
                list.Add($"{LabCatalog.Mount(dna.Mount)?.LabelJa ?? dna.Mount}に付けるには重い：約 {F2(kg)} kg で、目安は {limit.Value.ToString("0.0", Ci)} kg");

            var powered = dna.Parts.Where(p => Powered.Contains(p.Type)).Select(p => LabCatalog.Part(p.Type)?.LabelJa ?? p.Type).Distinct().ToList();
            if (powered.Count > 0 && !dna.Parts.Any(p => PowerSources.Contains(p.Type)) && !HeadForm.Floats(dna))
                list.Add($"電気で動く部品（{string.Join("・", powered.Take(3))}）があるのに、電池や電源が設計に無い");
            if (dna.Parts.Any(p => p.Type == "heater"))
                list.Add("加熱部がある。やけどと発火を防ぐ温度の上限と、止めるしくみが要る");
            if (dna.Parts.Any(p => p.Type == "fan" || p.Type == "thruster") && MassModel.BodyLoadLimitKg(dna) != null)
                list.Add("回る羽根が体の近くにある。指や髪が入らない覆いが要る");

            if (current.Any(e => e.IsRain && e.PowerW.HasValue))
            {
                var model = RealityModel.Default;
                int estimate = model?.CountStatus("estimate") ?? 0;
                if (estimate > 0) list.Add($"電力の計算に使った係数のうち {estimate} 件は、文献の裏付けがない要調査の値");
            }
            if (list.Count == 0)
                list.Add("試作品を作り、実験の数値を実物で測り直す必要がある（ここの数値は簡単な計算による参考値）");
            return list.Distinct().Take(12).ToList();
        }
    }

    /// <summary>
    /// 公開データの食い違いの検査（2026-11-29、D-61）。公開する前にアプリで、受け取るときに PC で同じことを確かめる
    /// （proxy/src/library/consistency.ts）。食い違いがあれば公開しない。
    /// 2 つの検査がずれないように、同じ例（Tests/EditMode/Fixtures/consistency_cases.json）を両方のテストで回す。
    /// </summary>
    public static class PublicationCheck
    {
        public static List<string> Problems(JObject inv)
        {
            var list = new List<string>();
            if (inv == null) { list.Add("公開データがありません"); return list; }
            int rev = inv.Value<int>("revision");
            var dev = inv["developer"] as JObject;
            double? total = dev?["totalMassKg"]?.Type == JTokenType.Float || dev?["totalMassKg"]?.Type == JTokenType.Integer ? dev.Value<double>("totalMassKg") : (double?)null;
            var parts = (inv["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            var masses = parts.Select(p => p["massKg"]).Where(t => t != null && t.Type != JTokenType.Null).Select(t => t.Value<double>()).ToList();
            if (total.HasValue && masses.Count == parts.Count && parts.Count > 0)
            {
                double sum = masses.Sum();
                if (Math.Abs(sum - total.Value) > Math.Max(0.01, total.Value * 0.01))
                    list.Add($"部品表の重さの合計 {sum:0.00} kg と、全体の重さ {total.Value:0.00} kg が違う");
            }
            var prices = parts.Select(p => p["priceJpy"]).Where(t => t != null && t.Type != JTokenType.Null).Select(t => t.Value<double>()).ToList();
            foreach (var e in (inv["experiments"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
            {
                if (e.Value<int>("revision") != rev) continue;
                // 部品代（推定価格の合計）は、部品表の推定価格を足したものと同じ（CostModel。2026-11-30）
                foreach (var m in (e["metrics"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                {
                    if (m.Value<string>("key") != "partsCostJpy" || prices.Count != parts.Count || parts.Count == 0) continue;
                    double v = m.Value<double>("value"), sum = prices.Sum();
                    if (Math.Abs(v - sum) > Math.Max(1.0, parts.Count))
                        list.Add($"{e.Value<string>("title")}の部品代 {v:#,0} 円と、部品表の推定価格の合計 {sum:#,0} 円が違う");
                }
                // 全体の重さが無いときは重さだけ飛ばし、電源の検査は続ける（PC 側の consistency.ts と同じ。2026-12-03 まで電源の検査も飛ばしていた）
                if (total.HasValue)
                    foreach (var m in (e["metrics"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                    {
                        string key = m.Value<string>("key");
                        if (key != "massKg" && key != "totalMassKg") continue;
                        double v = m.Value<double>("value");
                        if (Math.Abs(v - total.Value) > Math.Max(0.02, total.Value * 0.02))
                            list.Add($"{e.Value<string>("title")}の重さ {v:0.00} kg と、部品表の重さ {total.Value:0.00} kg が違う");
                    }
                bool usesPower = ((e["metrics"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>()).Any(m => m.Value<string>("key") == "powerW");
                if (usesPower && !parts.Any(p => new[] { "battery", "solar", "charger", "capacitor" }.Contains(p.Value<string>("type"))))
                    list.Add($"{e.Value<string>("title")}で電力を計算したのに、部品表に電池や電源が無い");
            }
            foreach (var p in parts.Where(p => p.Value<string>("origin") == "assumed" && string.IsNullOrWhiteSpace(p.Value<string>("basis"))))
                list.Add($"計算で仮定した部品（{p.Value<string>("label")}）に、重さの出し方が書かれていない");
            var assumptions = (inv["research"]?["assumptions"] as JArray)?.Select(t => (string)t).ToList() ?? new List<string>();
            var seen = new HashSet<string>();
            foreach (var a in assumptions)
                if (!seen.Add(Shape(a))) list.Add($"計算の前提に、数字だけ違う同じ前提が重なっている（{Shorten(a)}）");
            var challenges = dev?["challenges"] as JArray;
            if (challenges == null || challenges.Count == 0) list.Add("現実にするための課題が空");
            // 同じ文は 1 つにする（PC 側と同じ）
            return list.Distinct().ToList();
        }

        /// <summary>数字を除いた形（同じ前提の、版ごとの値違いを見つける）。</summary>
        public static string Shape(string s) => Regex.Replace(s ?? "", @"[0-9０-９]+([.,][0-9]+)?", "#");
        static string Shorten(string s) => s.Length <= 24 ? s : s.Substring(0, 24) + "…";
    }
}

namespace ImpossibleLab.Core
{
    /// <summary>使う場面のタグ。設計に無ければ（前に保存した発明）、機能のタグから仮に決める（docs/PUBLISH_LIBRARY.md 9章の8）。</summary>
    public static class SceneTags
    {
        static readonly System.Collections.Generic.Dictionary<string, string> FromTag = new System.Collections.Generic.Dictionary<string, string>
        {
            ["daily"] = "life", ["lighting"] = "life", ["sensing"] = "life", ["outdoor"] = "outdoor", ["protection"] = "outdoor",
            ["mobility"] = "travel", ["assist"] = "health", ["thermal"] = "health", ["carrier"] = "work", ["safety"] = "work",
        };

        public static System.Collections.Generic.List<string> Of(InventionDna dna)
        {
            if (dna.Scenes.Count > 0) return dna.Scenes.Take(LabCatalog.MaxScenes).ToList();
            return dna.Tags.Select(t => FromTag.TryGetValue(t, out var s) ? s : null).Where(s => s != null).Distinct().Take(LabCatalog.MaxScenes).ToList();
        }
    }
}
