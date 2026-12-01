using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 機能 第3弾（2026-12-01）を実験計画で動かすブロック。式は Core/Blocks/BlockModels4.cs（docs/blocks.md 17章）。
    // 合否は実験計画の合格条件で決める。ゲーム・教育向けの簡易モデルで、現実の性能の予測ではない。

    /// <summary>
    /// 巻き上げる（持ち上げて置く）：ロープで吊るした荷物を棚の高さまで巻き上げる時間・ロープの強さの余裕・電力。
    /// ロープが荷物の重さで切れれば落とす（落とした回数 1）。
    /// </summary>
    public sealed class HoistBlock : StaticBlockModel
    {
        float _shelf, _speed, _done;
        bool _ok;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float kg = plan.Get("payload", "kg");
            _shelf = plan.Get("shelf", "heightM");
            _speed = dna.GetParameter("hoist", "speed", 0.15f);
            float max = dna.GetParameter("hoist", "maxLoadKg", 20f);
            float rope = HoistModel.RopeBreakN(dna, out string by);
            var r = HoistModel.Evaluate(max, _speed, kg, _shelf, rope);
            bool snapped = rope < kg * RealityModel.Gravity;
            _ok = r.CanLift && !snapped;
            _done = _ok ? r.TimeSec : 0f;
            ctx.AddMetric("ropeSafetyRatio", r.RopeSafetyRatio);
            ctx.AddMetric("dropCount", snapped ? 1f : 0f);
            ctx.AddMetric("liftTime", _ok ? r.TimeSec : ExperimentCatalog.LiftTimeout);
            if (_ok) { ctx.AddMetric("liftPowerW", r.PowerW); ctx.BlockPowerW += r.PowerW; }
            res.Assumptions.Add($"巻き上げる：荷物を上の滑車からロープで吊るし、{BlockText.F(_speed, "0.00")} m/s で高さ {BlockText.F(_shelf, "0.00")} m まで巻き上げる → {BlockText.F(r.TimeSec, "0.0")} 秒。電力 = 重さ × g × 速さ ÷ 効率 {BlockText.F(BlockCoefficients.V("liftEfficiency"), "0.0")}");
            res.Assumptions.Add($"ロープ：{by}の切れる力 {BlockText.F(rope, "0")} N を、荷物の重さ {BlockText.F(kg * RealityModel.Gravity, "0")} N × 安全率 {BlockText.F(BlockCoefficients.V("ropeSafetyFactor"), "0")} と比べる（余裕 {BlockText.F(r.RopeSafetyRatio, "0.00")}）");
            if (!r.CanLift) res.Limits.Add("巻き上げられない：" + r.Reason);
            if (snapped) res.Limits.Add("ロープが荷物の重さで切れる。太いロープかワイヤーに替える");
            else if (r.RopeSafetyRatio < 1f) res.Limits.Add("ロープは切れないが、安全率 5 に足りない（揺れや傷みで切れるおそれ）");
            if (!dna.Parts.Any(p => p.Type == "rope")) res.Limits.Add("ロープの部品がないため、ウインチに付くワイヤーで計算した");
            res.Limits.Add("揺れ・巻き始めと止めるときの加速、滑車の摩擦は扱わない");
        }

        public override void Step(SimContext ctx)
        {
            ctx.Device = new Vector3(0f, _ok ? Mathf.Min(_shelf, _speed * ctx.T) : 0f, 0f);
            ctx.Aux = _ok ? 0f : 1f;
        }

        public override void AfterFrame(SimContext ctx)
        {
            if (ctx.T > _done + 1f) ctx.Stop = true;
        }
    }

    /// <summary>ベルトで運ぶ（その場に立つ ＋ 運ぶ物）：1 分に運べる数・運びたい数との比・ベルトに載る重さ。</summary>
    public sealed class ConveyBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var conv = dna.FindPart(dna.FindBehavior("convey")?.TargetPart ?? "");
            float speed = dna.GetParameter("convey", "beltSpeed", 0.2f), incline = dna.GetParameter("convey", "inclineDeg", 0f);
            float want = plan.Get("items", "perMin"), kg = plan.Get("items", "kg"), len = plan.Get("items", "lengthM");
            float belt = ConveyModel.LengthM(conv), cap = ConveyModel.CapacityKg(conv);
            var r = ConveyModel.Evaluate(speed, incline, belt, kg, len, want, cap);
            ctx.AddMetric("conveyRatio", r.Ratio);
            ctx.AddMetric("conveyPerMin", r.PerMin);
            ctx.AddMetric("beltLoadRatio", r.LoadRatio);
            ctx.BlockPowerW += r.PowerW;
            res.Assumptions.Add($"ベルトで運ぶ：長さ {BlockText.F(len * 100f, "0")} cm・{BlockText.F(kg, "0.##")} kg の物を、{BlockText.F(r.SpacingM * 100f, "0")} cm おき（物の長さの {BlockText.F(1f + BlockCoefficients.V("conveyGapRatio"), "0.0")} 倍）に載せ、{BlockText.F(speed, "0.00")} m/s で運ぶ → 1 分に {BlockText.F(r.PerMin, "0")} 個（運びたい数 {BlockText.F(want, "0")} 個）");
            res.Assumptions.Add($"長さ {BlockText.F(belt, "0.00")} m のベルトに {BlockText.F(r.OnBelt, "0")} 個・{BlockText.F(r.OnBeltKg, "0.#")} kg が載り、耐荷重 {BlockText.F(cap, "0.#")} kg と比べる");
            if (incline > 0f) res.Assumptions.Add($"傾き {BlockText.F(incline, "0")}°：tan が摩擦係数 {BlockText.F(BlockCoefficients.V("beltFriction"), "0.0")} を超えると物が滑り落ちる");
            if (r.Slips) res.Limits.Add("ベルトの傾きが急で、物が滑り落ちて運べない");
            res.Limits.Add("物の形の違い、載せ下ろしの仕組み、ベルトの片寄りは扱わない");
        }
    }

    /// <summary>台を回す（その場に立つ ＋ 積荷）：台が支えられる重さの余裕・載せた物が滑らない余裕・1 回りの時間。</summary>
    public sealed class SpinBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var target = dna.FindPart(dna.FindBehavior("rotate_table")?.TargetPart ?? "");
            var table = target?.Type == "turntable" ? target : dna.Parts.FirstOrDefault(p => p.Type == "turntable") ?? target;
            float rpm = dna.GetParameter("rotate_table", "rpm", 5f), kg = plan.Get("payload", "kg"), size = plan.Get("payload", "sizeM");
            float dia = SpinModel.DiameterM(table), cap = SpinModel.CapacityKg(table);
            var r = SpinModel.Evaluate(rpm, dia, kg, size, cap);
            ctx.AddMetric("spinLoadRatio", r.LoadRatio);
            ctx.AddMetric("slideMargin", r.SlideMargin);
            ctx.AddMetric("turnSec", r.TurnSec);
            float w = table?.ModelInfo?.Spec("powerW") ?? EnergyModel.TypeMedian("turntable", "powerW") ?? 0f;
            ctx.BlockPowerW += w;
            res.Assumptions.Add($"台を回す：直径 {BlockText.F(dia * 100f, "0")} cm の台に、{BlockText.F(kg, "0.#")} kg・幅 {BlockText.F(size * 100f, "0")} cm の物を、縁にそろえて（中心から {BlockText.F(r.RadiusM * 100f, "0")} cm）載せ、{BlockText.F(rpm, "0.#")} 回/分で回す");
            res.Assumptions.Add($"載せた物にかかる加速度 {BlockText.F(r.AccelMs2, "0.00")} m/s²（外へ ω²r と、{BlockText.F(BlockCoefficients.V("spinRampSec"), "0.0")} 秒で回り始める分）を、摩擦 {BlockText.F(BlockCoefficients.V("groundFriction"), "0.0")} × g と比べる。台の耐荷重 {BlockText.F(cap, "0.#")} kg");
            if (r.SlideMargin < 1f) res.Limits.Add("回すと載せた物が滑って、台から落ちる");
            res.Limits.Add("物の重心の高さ（倒れ）、台の傾き、軸の摩擦は扱わない");
        }
    }

    /// <summary>
    /// ふくらませる（落とす）：落ち始めに気づいてふくらませ、床に当たる前にふくらみ切るか。ふくらめば袋の圧力で止め、最大の衝撃を出す。
    /// </summary>
    public sealed class InflateBlock : StaticBlockModel
    {
        float _h, _peak;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            _h = plan.Get("drop", "heightM");
            float m = plan.Get("drop", "massKg");
            var bag = dna.FindPart(dna.FindBehavior("inflate")?.TargetPart ?? "");
            float p = dna.GetParameter("inflate", "pressureKPa", 8f), want = dna.GetParameter("inflate", "inflateSec", 0.5f);
            float? src = InflateModel.SourceSec(dna, bag, out string how);
            float detect = src.HasValue ? BlockCoefficients.V("fallDetectSec") : 0f;
            float sec = src.HasValue ? Mathf.Max(want, src.Value) : 0f;
            float area = InflateModel.AreaM2(bag), thick = InflateModel.ThickM(bag);
            var r = InflateModel.Evaluate(p, sec, detect, area, thick, m, _h);
            _peak = r.PeakG;
            ctx.AddMetric("peakImpactG", r.PeakG);
            ctx.AddMetric("inflateMarginSec", r.MarginSec);
            res.Assumptions.Add(src.HasValue
                ? $"ふくらませる：{how}。落ち始めに {BlockText.F(detect, "0.0#")} 秒で気づき、{BlockText.F(sec, "0.0#")} 秒でふくらむ。{BlockText.F(_h, "0.0")} m から落ちて床に当たるまで {BlockText.F(r.FallSec, "0.00")} 秒"
                : $"ふくらませる：{how}。{BlockText.F(_h, "0.0")} m から落ちて床に当たるまで {BlockText.F(r.FallSec, "0.00")} 秒");
            if (r.Inflated)
                res.Assumptions.Add($"袋（厚み {BlockText.F(thick * 100f, "0")} cm・当たる面積 {BlockText.F(area * 10000f, "0")} cm²）を中の圧力 {BlockText.F(p, "0.#")} kPa で押し、{BlockText.F(r.ForceN, "0")} N で止める。使える厚み {BlockText.F(r.StrokeM * 100f, "0.#")} cm のうち {BlockText.F(r.StopM * 100f, "0.#")} cm で止まる");
            if (!r.Inflated) res.Limits.Add($"床に当たるまでにふくらみ切らない（{BlockText.F(-r.MarginSec, "0.00")} 秒遅い）。袋なしで床に当たる");
            else if (r.BottomedOut) res.Limits.Add("袋の圧力が低くて止まり切らず、底つきした");
            if (dna.FindBehavior("impact_cushion") != null) res.Limits.Add("緩衝材も付いているが、この実験ではエアバッグだけで計算した");
            res.Limits.Add("袋の破れ、空気の抜ける穴、斜めに当たることは扱わない");
        }

        public override void Step(SimContext ctx)
        {
            float y = Mathf.Max(0f, _h - 0.5f * RealityModel.Gravity * ctx.T * ctx.T);
            ctx.Device = new Vector3(0f, y, 0f);
            ctx.Aux = y > 0f ? 0f : _peak;
        }
    }

    /// <summary>折りたたむ・広げる（その場に立つ ＋ しまうかばん）：たたんだ長さ・かばんとの比・広げるまでの時間。</summary>
    public sealed class FoldBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var target = dna.FindPart(dna.FindBehavior("fold")?.TargetPart ?? "");
            float sec = dna.GetParameter("fold", "sections", 3f), open = dna.GetParameter("fold", "openSec", 2f);
            var r = FoldModel.Evaluate(dna, target, sec, open);
            float bag = plan.Get("bag", "lengthM");
            ctx.AddMetric("foldedM", r.FoldedM);
            ctx.AddMetric("bagFitRatio", r.FoldedM / Mathf.Max(0.01f, bag));
            ctx.AddMetric("deploySec", r.DeploySec);
            string what = target?.Type == "umbrella_frame" ? "骨が軸に沿って閉じるので、高さと半径の長い方" : "発明のいちばん長い辺";
            res.Assumptions.Add($"折りたたむ：広げた長さ {BlockText.F(r.OpenM, "0.00")} m（{what}）を {r.Sections} 段にたたむ → {BlockText.F(r.FoldedM, "0.00")} m（つなぎ目 1 か所 {BlockText.F(BlockCoefficients.V("foldJointM") * 100f, "0")} cm を足す）。長さ {BlockText.F(bag, "0.00")} m のかばんと比べる");
            res.Assumptions.Add($"広げる：{r.By}の仕組みで {BlockText.F(r.MechSec, "0.0")} 秒より速くは広げられない → {BlockText.F(r.DeploySec, "0.0")} 秒");
            if (Mathf.RoundToInt(sec) > r.MaxSections) res.Limits.Add($"{r.By}は {r.MaxSections} 段までしかたためない");
            res.Limits.Add("たたんだときの太さ、骨の強さ、布のしわは扱わない");
        }
    }

    /// <summary>
    /// 止める（坂を上る）：坂で止まっていられる余裕・下り坂を押して歩く速さ（走るなら走る速さ）から止まるまでの距離。
    /// 走行の機能がない発明は坂の真ん中に置き、止まっていられなければ坂の下まで転がる（見せ方）。
    /// </summary>
    public sealed class BrakeBlock : StaticBlockModel
    {
        float _angle, _len, _a, _s0, _done;
        bool _moves;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            _angle = plan.Get("slope", "angleDeg"); _len = plan.Get("slope", "lengthM");
            var target = dna.FindPart(dna.FindBehavior("brake_stop")?.TargetPart ?? "");
            float payload = plan.Has("payload") ? plan.Get("payload", "kg") : 0f;
            float mass = MassModel.TotalKg(dna) + payload;
            bool drive = dna.FindBehavior("drive") != null;
            float speed = drive ? Mathf.Min(dna.GetParameter("drive", "speedLimit", 1f), BlockCoefficients.V("pushSpeedMs") * 2f) : BlockCoefficients.V("pushSpeedMs");
            float share = BrakeModel.Share(dna, target);
            var r = BrakeModel.Evaluate(mass, _angle, dna.GetParameter("brake_stop", "brakeForceN", 150f), share, speed);
            ctx.AddMetric("slopeHoldRatio", r.HoldRatio);
            ctx.AddMetric("stopDistanceM", Mathf.Min(r.StopM, 9999f));
            res.Assumptions.Add($"止める：総質量 {BlockText.F(mass, "0.0")} kg{(payload > 0f ? $"（荷物 {BlockText.F(payload, "0.#")} kg を含む）" : "")}。ブレーキの力 {BlockText.F(dna.GetParameter("brake_stop", "brakeForceN", 150f), "0")} N と、ブレーキのかかる接地（重さの {BlockText.F(share * 100f, "0")}%）の摩擦 {BlockText.F(r.FrictionN, "0")} N の小さい方 {BlockText.F(r.HoldN, "0")} N で止める");
            res.Assumptions.Add($"坂 {BlockText.F(_angle, "0.0")}° で下へ引く力 {BlockText.F(r.PullN, "0")} N と比べる（余裕 {BlockText.F(r.HoldRatio, "0.00")}）。{(drive ? "走る" : "押して歩く")}速さ {BlockText.F(speed, "0.0")} m/s から、効き始めるまで {BlockText.F(BlockCoefficients.V("brakeEngageSec"), "0.0")} 秒");
            if (!r.CanStop) res.Limits.Add("ブレーキをかけても坂で止まれず、下へ転がる");
            res.Limits.Add("濡れた床、段差、ブレーキの摩耗は扱わない");
            // 走行の機能がない発明の見せ方：坂の真ん中から、止まれなければ転がる
            _moves = !drive;
            _s0 = _len * 0.5f;
            _a = r.HoldRatio >= 1f ? 0f : RealityModel.Gravity * Mathf.Sin(_angle * Mathf.Deg2Rad) * (1f - r.HoldRatio);
            _done = _a > 0f ? Mathf.Sqrt(2f * _s0 / _a) + 1f : 3f;
            if (_moves) Place(ctx, _s0);
        }

        void Place(SimContext ctx, float s)
        {
            float th = _angle * Mathf.Deg2Rad;
            ctx.Device = new Vector3(ClimbSlopeScenario.StartX(_angle, _len) + s * Mathf.Cos(th), s * Mathf.Sin(th), ClimbSlopeScenario.LaneZ);
            ctx.Aux = s;
        }

        public override void Step(SimContext ctx)
        {
            if (!_moves) return;
            const float Hold = 1f; // 手を離してから転がり始めるまでの見せ方
            float t = Mathf.Max(0f, ctx.T - Hold);
            Place(ctx, Mathf.Max(0f, _s0 - 0.5f * _a * t * t));
        }

        public override void AfterFrame(SimContext ctx)
        {
            if (_moves && ctx.T > _done + 1f) ctx.Stop = true;
        }
    }
}
