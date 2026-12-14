using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 機能 第2弾（2026-12-01）を実験計画で動かすブロック。式は Core/Blocks/BlockModels3.cs（docs/blocks.md 16章）。
    // 合否は実験計画の合格条件で決める。ゲーム・教育向けの簡易モデルで、現実の性能の予測ではない。

    static class FloorPlan
    {
        public static float Area(ExperimentPlan p) => p.Get("floor", "areaM2");
        public static float Minutes(ExperimentPlan p) => p.Get("floor", "minutes");
        public static string Describe(ExperimentPlan p) =>
            $"床 {BlockText.F(Area(p), "0.#")} m² を {BlockText.F(Minutes(p), "0")} 分で掃除する。まんべんなく動く仮定（同じ所を何度も通ることも、通らない所が残ることもある）";
    }

    /// <summary>吸い込む：吸い込み口の風速・床のゴミを取った割合・床の 9 割を通るまでの時間。</summary>
    public sealed class VacuumBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("vacuum");
            var inlet = dna.FindPart(b?.TargetPart ?? "");
            float q = dna.GetParameter("vacuum", "airflowM3h", 40f), speed = dna.GetParameter("vacuum", "sweepSpeed", 0.3f);
            float width = inlet == null ? 0.2f : inlet.Type == "fan" ? BlockParts.FaceDiameter(inlet) : Mathf.Abs(inlet.Scale.x);
            bool brush = dna.Parts.Any(p => p.Type == "brush");
            float grain = plan.Get("floor", "grainMm");
            var r = VacuumModel.Evaluate(q, width, speed, FloorPlan.Area(plan), FloorPlan.Minutes(plan), grain, brush);
            ctx.AddMetric("pickedRatio", r.PickedRatio);
            ctx.AddMetric("inletSpeedMs", r.InletMs);
            ctx.AddMetric("floorPassMin", r.Pass90Min);
            ctx.BlockPowerW += EnergyModel.AirBehaviorWatts(dna, b, r.PowerW); // ファンがあれば、回す回転と式の大きい方（D-94）
            res.Assumptions.Add($"吸い込む：風量 {BlockText.F(q, "0")} m³/時 を、幅 {BlockText.F(width * 100f, "0")} cm・床との隙間 {BlockText.F(BlockCoefficients.V("vacuumGapM") * 100f, "0.#")} cm の口から吸う → 口の風速 {BlockText.F(r.InletMs, "0.0")} m/s");
            res.Assumptions.Add($"粒 {BlockText.F(grain, "0.##")} mm のゴミを吸い上げるのに要る風速 {BlockText.F(r.NeedMs, "0.0")} m/s（粒の大きさの平方根に比例{(brush ? "。回転ブラシでかき出すので " + BlockText.F(BlockCoefficients.V("vacuumBrushFactor"), "0.0") + " 倍" : "")}）。通った所のゴミを {BlockText.F(r.PickProb * 100f, "0")}% 吸い上げる");
            res.Assumptions.Add(FloorPlan.Describe(plan) + $"。{BlockText.F(speed, "0.00")} m/s で動かし、床の {BlockText.F(r.Coverage * 100f, "0")}% を通る");
            if (!dna.Parts.Any(p => p.Type == "fan") && inlet?.Type != "fan") res.Limits.Add("風を起こすファンの部品がないため、吸い込み口の中にファンがある前提");
            res.Limits.Add("ゴミの重さ・形の違い、壁ぎわ・家具の下、ごみ袋がいっぱいになることは扱わない");
        }
    }

    /// <summary>こする・拭く：汚れの残り・1 分で拭ける広さ・床の 9 割を通るまでの時間。</summary>
    public sealed class ScrubBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("scrub");
            var tool = dna.FindPart(b?.TargetPart ?? "");
            float press = dna.GetParameter("scrub", "pressN", 10f), speed = dna.GetParameter("scrub", "sweepSpeed", 0.3f);
            float level = plan.Get("floor", "stainLevel");
            bool motor = dna.Parts.Any(p => p.Type == "motor");
            float width = ScrubModel.WidthM(tool), contact = ScrubModel.ContactM2(tool);
            var r = ScrubModel.Evaluate(press, contact, width, speed, FloorPlan.Minutes(plan), FloorPlan.Area(plan), level, motor);
            ctx.AddMetric("stainLeft", r.StainLeft);
            ctx.AddMetric("wipeM2Min", r.WipeM2Min);
            ctx.AddMetric("floorPassMin", Mathf.Min(9999f, FloorPlan.Area(plan) * Mathf.Log(10f) / Mathf.Max(1e-4f, r.WipeM2Min)));
            ctx.BlockPowerW += r.PowerW;
            res.Assumptions.Add($"こする・拭く：{BlockText.Name(dna, tool?.Id)}（幅 {BlockText.F(width * 100f, "0")} cm）を {BlockText.F(press, "0.#")} N で押し付ける。当たる面積 {BlockText.F(contact * 10000f, "0")} cm² → 圧力 {BlockText.F(r.PressurePa, "0")} Pa");
            res.Assumptions.Add($"落ちにくさ {BlockText.F(level, "0")} 段階の汚れは、1 回通ると {BlockText.F(r.PerPass * 100f, "0")}% 落ちる。平均 {BlockText.F(r.Passes, "0.0")} 回通って、残り = e^(−回数 × 落ちる割合)");
            res.Assumptions.Add(FloorPlan.Describe(plan) + $"。{BlockText.F(speed, "0.00")} m/s で動かす");
            res.Assumptions.Add(motor ? $"モーターでブラシ・ローラーを回す電力 = 摩擦係数 {BlockText.F(BlockCoefficients.V("scrubFriction"), "0.0")} × 押し付ける力 × 表面の速さ ÷ 効率 = {BlockText.F(r.PowerW, "0.0")} W"
                                      : "モーターがないので、道具は回さずに動かすだけ（電気は使わない）");
            res.Limits.Add("洗剤・水の量、汚れの種類の違い、壁ぎわ・すみは扱わない");
        }
    }

    /// <summary>空気をきれいにする：1 時間に空気が入れ替わる回数・汚れが半分になるまでの時間。</summary>
    public sealed class AirCleanBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("purify_air");
            var filter = dna.FindPart(b?.TargetPart ?? "");
            float q = dna.GetParameter("purify_air", "airflowM3h", 120f);
            AirCleanModel.FilterSpec(filter, out float eff, out float pa);
            float area = plan.Get("room", "areaM2"), h = plan.Get("room", "heightM");
            var r = AirCleanModel.Evaluate(q, eff, pa, area * h);
            ctx.AddMetric("airChangesH", r.ChangesPerHour);
            ctx.AddMetric("cleanHalfMin", r.HalfMin);
            ctx.BlockPowerW += EnergyModel.AirBehaviorWatts(dna, b, r.PowerW); // ファンがあれば、回す回転と式の大きい方（D-94）
            res.Assumptions.Add($"空気をきれいにする：風量 {BlockText.F(q, "0")} m³/時 を、捕集率 {BlockText.F(eff * 100f, "0.#")}% の{BlockText.Name(dna, filter?.Id)}に通す → きれいな空気 {BlockText.F(r.CleanM3h, "0")} m³/時");
            res.Assumptions.Add($"部屋 {BlockText.F(area, "0.#")} m² × 天井 {BlockText.F(h, "0.0")} m = {BlockText.F(area * h, "0")} m³。1 時間に {BlockText.F(r.ChangesPerHour, "0.0")} 回入れ替わり、空気の汚れは {BlockText.F(r.HalfMin, "0")} 分で半分になる（部屋の空気がよく混ざる仮定）");
            if (!dna.Parts.Any(p => p.Type == "fan")) res.Limits.Add("風を起こすファンの部品がないため、フィルターに風を通す仕組みがある前提");
            res.Limits.Add("においやガス、フィルターの目詰まり、部屋の空気の混ざり方の違いは扱わない");
        }
    }

    /// <summary>加湿・香り：1 時間後の湿度・タンク 1 杯で霧を出せる時間（タンクがあるとき）。</summary>
    public sealed class HumidifyBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float mist = dna.GetParameter("humidify", "mistMlH", 300f);
            float area = plan.Get("room", "areaM2"), h = plan.Get("room", "heightM"), start = plan.Get("room", "startRH");
            var r = HumidifyModel.Evaluate(mist, area * h, start, 1f);
            ctx.AddMetric("humidityPct", r.RhAfter);
            ctx.BlockPowerW += r.PowerW;
            var tank = dna.Parts.FirstOrDefault(p => p.Type == "tank");
            if (tank != null)
            {
                float liters = BlockParts.TankLiters(tank);
                ctx.AddMetric("mistTankHours", HumidifyModel.TankHours(liters, mist));
                res.Assumptions.Add($"タンク {BlockText.F(liters, "0.0#")} L の {BlockText.F(BlockCoefficients.V("tankFill") * 100f, "0")}% に水を入れ、{BlockText.F(mist, "0")} mL/時 で霧にする");
            }
            res.Assumptions.Add($"加湿：{BlockText.F(mist, "0")} mL/時 の霧のうち {BlockText.F(BlockCoefficients.V("humidKeepFactor") * 100f, "0")}% が空気に残る（壁・家具が吸う分を除く）。部屋 {BlockText.F(area * h, "0")} m³、換気 {BlockText.F(BlockCoefficients.V("roomVentAch"), "0.0")} 回/時（建築基準法の 24 時間換気）");
            res.Assumptions.Add($"20 °C の飽和水蒸気量 {BlockText.F(BlockCoefficients.V("satVaporGm3"), "0.0")} g/m³。湿度 {BlockText.F(start, "0")}% → 1 時間後 {BlockText.F(r.RhAfter, "0")}%（ずっと続けると {BlockText.F(r.RhSteady, "0")}%）");
            if (r.RhSteady > 70f) res.Limits.Add("ずっと続けると湿度が 70% を超え、結露やかびのおそれがある。湿度で止める仕組みが要る");
            res.Limits.Add("部屋の温度の変化、霧の届き方のむら、香りの強さは扱わない");
        }
    }

    /// <summary>決まった量を出す：出す量のばらつき・いちばん外れた回・ホッパー 1 杯で出せる日数（ホッパーがあるとき）。</summary>
    public sealed class DispenseBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("dispense");
            var disp = dna.FindPart(b?.TargetPart ?? "");
            float portion = dna.GetParameter("dispense", "portionG", 20f), times = dna.GetParameter("dispense", "timesPerDay", 2f);
            float cv = disp?.ModelInfo?.Spec("cvPct") ?? BlockCoefficients.V("dispenseCvPct");
            var hopper = dna.Parts.FirstOrDefault(p => p.Type == "hopper");
            float liters = hopper != null ? BlockParts.TankLiters(hopper) : -1f;
            int count = Mathf.RoundToInt(plan.Get("dispense", "count"));
            var r = DispenseModel.Evaluate(portion, times, cv, liters, count, plan.Seed);
            ctx.AddMetric("doseCvPct", r.CvPct);
            ctx.AddMetric("doseWorstPct", r.WorstPct);
            if (hopper != null) ctx.AddMetric("hopperDays", r.Days);
            res.Assumptions.Add($"決まった量を出す：1 回 {BlockText.F(portion, "0.#")} g を {count} 回続けて出す。{BlockText.Name(dna, disp?.Id)}のばらつき {BlockText.F(cv, "0.#")}%{(r.CvUsedPct > cv + 1e-3f ? $"（1 回の量が少ないので {BlockText.F(r.CvUsedPct, "0.#")}%）" : "")} で、正規分布の乱数（シード {plan.Seed}）で前後させる");
            res.Assumptions.Add($"出した量：{string.Join("・", r.Doses.Take(10).Select(d => BlockText.F(d, "0.#")))} g{(r.Doses.Length > 10 ? " …" : "")}");
            if (hopper != null)
                res.Assumptions.Add($"ホッパー {BlockText.F(liters, "0.#")} L × かさ密度 {BlockText.F(BlockCoefficients.V("bulkKgPerL"), "0.00")} kg/L ÷ {BlockText.F(portion, "0.#")} g = {BlockText.F(r.Servings, "0")} 回。1 日 {BlockText.F(times, "0")} 回で {BlockText.F(r.Days, "0.0")} 日");
            else res.Limits.Add("ホッパーがないため、何日分ためておけるかは計算しない");
            res.Limits.Add("湿気による詰まり、粒の大きさ・形の違い、出口からのこぼれは扱わない");
        }
    }

    /// <summary>もむ・ほぐす（座って過ごす）：当たる強さ・痛みの目安との比・1 回の時間。</summary>
    public sealed class MassageBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            var b = dna.FindBehavior("massage");
            var ball = dna.FindPart(b?.TargetPart ?? "");
            float press = dna.GetParameter("massage", "pressN", 30f), minutes = dna.GetParameter("massage", "minutes", 15f);
            float dia = MassageModel.BallDiameter(ball);
            var r = MassageModel.Evaluate(press, dia);
            ctx.AddMetric("massageKPa", r.KPa);
            ctx.AddMetric("painRatio", r.PainRatio);
            ctx.AddMetric("massageMin", minutes);
            ctx.BlockPowerW += r.PowerW;
            res.Assumptions.Add($"もむ：直径 {BlockText.F(dia * 100f, "0.#")} cm の玉を {BlockText.F(press, "0")} N で押し当てる。当たる丸の直径は玉の {BlockText.F(BlockCoefficients.V("massageContactRatio") * 100f, "0")}% → 当たる強さ {BlockText.F(r.KPa, "0")} kPa");
            res.Assumptions.Add($"肩・背中の筋肉が痛みを感じ始める圧力 {BlockText.F(BlockCoefficients.V("painPressureKPa"), "0")} kPa と比べる（比 {BlockText.F(r.PainRatio, "0.00")}）。ほぐれる強さの目安 {BlockText.F(BlockCoefficients.V("massageMinKPa"), "0")} kPa");
            res.Limits.Add("人による痛みの感じ方の違い、骨の上・けがのある所、もむ動きの形は扱わない。医療の効果は示さない");
        }
    }

    /// <summary>体を支える（安全を確かめる）：座面が支えられる重さ・その余裕・もたれても倒れない余裕（背もたれがあるとき）。</summary>
    public sealed class SeatBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            var b = dna.FindBehavior("support_body");
            var target = dna.FindPart(b?.TargetPart ?? "");
            var seat = dna.Parts.FirstOrDefault(p => p.Type == "seat") ?? target;
            float user = dna.GetParameter("support_body", "userKg", 70f);
            var r = SeatModel.Evaluate(dna, seat, user);
            if (seat == null) { res.Limits.Add("座面がないため、支えられる重さを計算できない"); return; }
            ctx.AddMetric("seatLoadKg", r.LoadKg);
            ctx.AddMetric("seatLoadRatio", r.LoadKg / Mathf.Max(1f, user));
            res.Assumptions.Add(r.Rated
                ? $"体を支える：{r.By}の耐荷重 {BlockText.F(r.LoadKg, "0")} kg と、座る人 {BlockText.F(user, "0")} kg を比べる"
                : $"体を支える：{r.By}を、長い辺の両端で支えた板とみなす。曲げで支えられる力 = 2 × 強さ × 短い辺 × 厚み² ÷ (3 × 長い辺)。強さは素材の代表値 ÷ 安全率 {BlockText.F(BlockCoefficients.V("seatSafetyFactor"), "0.0")}、座るときの勢い {BlockText.F(BlockCoefficients.V("seatDynamicFactor"), "0.0")} 倍で割って {BlockText.F(r.LoadKg, "0")} kg");
            if (r.BackTipRatio.HasValue)
            {
                ctx.AddMetric("backTipRatio", r.BackTipRatio.Value);
                res.Assumptions.Add($"もたれる力 = 体重 × g × {BlockText.F(BlockCoefficients.V("leanBackFactor"), "0.00")} = {BlockText.F(r.LeanN, "0")} N を、床から {BlockText.F(r.LeanHeightM, "0.00")} m の背もたれに後ろ向きにかける。人と発明の重さが後ろの接地のまわりに戻す力と比べる");
            }
            else if (dna.Parts.Any(p => p.Type == "backrest")) res.Limits.Add("床に置く発明ではないため、もたれて倒れるかは計算しない");
            res.Limits.Add("脚の曲がり・つなぎ目の強さ、長く使ったときの劣化、横にずれる力は扱わない");
        }
    }
}
