using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 機能 第3弾（2026-12-01、動きと電気）：巻き上げる・ベルトで運ぶ・台を回す・ふくらませる・発電する・折りたたむ・止める。
    // 式と仮定は docs/blocks.md 17章、係数は BlockCoefficients。乱数は使わない。
    // ゲーム・教育向けの簡易モデルで、現実の性能や安全性の予測ではない。

    // ================= 巻き上げる hoist =================

    public struct HoistResult
    {
        public bool CanLift;
        public string Reason;
        /// <summary>巻き上げる時間（秒）と電力（W）。</summary>
        public float TimeSec, PowerW;
        /// <summary>ロープが切れる力（N）と、安全率をかけた重さとの比（1 以上なら足りる）。</summary>
        public float RopeBreakN, RopeSafetyRatio;
    }

    /// <summary>
    /// ロープで吊るして一定の速さで巻き上げる：時間 = 高さ ÷ 速さ、電力 = 重さ × g × 速さ ÷ 効率。
    /// ロープの強さの余裕 = 切れる力 ÷ (重さ × g × 安全率)。切れる力は品番の値、なければ太さ（mm）の二乗 × 係数（ワイヤーと繊維で違う）。
    /// </summary>
    public static class HoistModel
    {
        public static HoistResult Evaluate(float maxLoadKg, float speedMs, float loadKg, float heightM, float ropeBreakN)
        {
            var r = new HoistResult { CanLift = true, Reason = "", RopeBreakN = ropeBreakN };
            float g = RealityModel.Gravity;
            r.RopeSafetyRatio = loadKg > 1e-4f ? ropeBreakN / (loadKg * g * BlockCoefficients.V("ropeSafetyFactor")) : 1000f;
            if (loadKg > maxLoadKg + 1e-4f) { r.CanLift = false; r.Reason = $"荷物 {BlockText.F(loadKg, "0.0")} kg が巻き上げられる重さ {BlockText.F(maxLoadKg, "0.0")} kg を超える"; }
            if (speedMs <= 0f) { r.CanLift = false; r.Reason = "巻き上げる速さが 0"; }
            if (!r.CanLift) return r;
            r.TimeSec = heightM / speedMs;
            r.PowerW = loadKg * g * speedMs / BlockCoefficients.V("liftEfficiency");
            return r;
        }

        /// <summary>ロープが切れる力（N）と、どの部品で決めたか。ロープの部品がなければウインチの品番、それもなければ付属のワイヤーの太さの目安。</summary>
        public static float RopeBreakN(InventionDna dna, out string by)
        {
            var rope = dna.Parts.FirstOrDefault(p => p.Type == "rope");
            if (rope != null)
            {
                by = rope.ModelInfo?.LabelJa ?? LabCatalog.Part("rope").LabelJa;
                float? rated = rope.ModelInfo?.Spec("breakN");
                if (rated.HasValue && rated.Value > 0f) return rated.Value;
                float mm = Mathf.Min(Mathf.Abs(rope.Scale.x), Mathf.Abs(rope.Scale.z)) * 1000f;
                bool wire = rope.MaterialOrDefault == "steel" || rope.MaterialOrDefault == "aluminum";
                return mm * mm * BlockCoefficients.V(wire ? "ropeSteelKNmm2" : "ropeFiberKNmm2") * 1000f;
            }
            var winch = dna.Parts.FirstOrDefault(p => p.Type == "winch");
            float? wr = winch?.ModelInfo?.Spec("breakN");
            if (wr.HasValue && wr.Value > 0f) { by = winch.ModelInfo.LabelJa + "に付くワイヤー"; return wr.Value; }
            float d = BlockCoefficients.V("winchDefaultRopeMm");
            by = $"付属の太さ {BlockText.F(d, "0")} mm のワイヤー（目安）";
            return d * d * BlockCoefficients.V("ropeSteelKNmm2") * 1000f;
        }
    }

    // ================= ベルトで運ぶ convey =================

    public struct ConveyResult
    {
        /// <summary>1 分に運べる数と、運びたい数との比。</summary>
        public float PerMin, Ratio;
        /// <summary>ベルトに同時に載る数・重さ（kg）と、耐荷重との比。</summary>
        public float OnBelt, OnBeltKg, LoadRatio;
        /// <summary>傾きで物が滑り落ちる。</summary>
        public bool Slips;
        public float SpacingM, PowerW;
    }

    /// <summary>
    /// 物を「物の長さ × (1 ＋ 間の割合)」おきに載せる：1 分に運べる数 = 速さ × 60 ÷ 間隔。ベルトに載る数 = ベルトの長さ ÷ 間隔（1 以上）。
    /// 傾きの tan が摩擦係数を超えると滑り落ちて運べない。電力 = 載った重さ × g × (抵抗 cosθ ＋ sinθ) × 速さ ÷ 効率。
    /// </summary>
    public static class ConveyModel
    {
        public static ConveyResult Evaluate(float beltSpeed, float inclineDeg, float beltLengthM, float itemKg, float itemLengthM, float wantPerMin, float capacityKg)
        {
            var r = new ConveyResult();
            float th = Mathf.Clamp(inclineDeg, 0f, 89f) * Mathf.Deg2Rad;
            r.SpacingM = Mathf.Max(0.01f, itemLengthM) * (1f + BlockCoefficients.V("conveyGapRatio"));
            r.Slips = Mathf.Tan(th) > BlockCoefficients.V("beltFriction");
            r.PerMin = r.Slips ? 0f : Mathf.Max(0f, beltSpeed) * 60f / r.SpacingM;
            r.Ratio = wantPerMin > 1e-4f ? r.PerMin / wantPerMin : 1f;
            r.OnBelt = Mathf.Max(1f, Mathf.Floor(Mathf.Max(0f, beltLengthM) / r.SpacingM));
            r.OnBeltKg = r.OnBelt * Mathf.Max(0f, itemKg);
            r.LoadRatio = r.OnBeltKg / Mathf.Max(0.1f, capacityKg);
            r.PowerW = r.OnBeltKg * RealityModel.Gravity * (BlockCoefficients.V("beltDrag") * Mathf.Cos(th) + Mathf.Sin(th)) * Mathf.Max(0f, beltSpeed) / BlockCoefficients.V("liftEfficiency");
            return r;
        }

        /// <summary>ベルトの長さ（m）：部品のいちばん長い水平の辺（奥行き）。</summary>
        public static float LengthM(PartSpec conveyor) => conveyor == null ? 0.6f : Mathf.Max(Mathf.Abs(conveyor.Scale.z), Mathf.Abs(conveyor.Scale.x));

        public static float CapacityKg(PartSpec conveyor) => conveyor?.ModelInfo?.Spec("loadKg") ?? BlockCoefficients.V("conveyorDefaultLoadKg");
    }

    // ================= 台を回す rotate_table =================

    public struct SpinResult
    {
        /// <summary>台が支えられる重さの余裕（耐荷重 ÷ 載せる重さ）・載せた物が滑らない余裕（μg ÷ 加速度）。</summary>
        public float LoadRatio, SlideMargin;
        /// <summary>1 回りする時間（秒）と、載せた物の中心の半径（m）。</summary>
        public float TurnSec, RadiusM, AccelMs2;
    }

    /// <summary>
    /// 載せた物（中心が台の縁から物の半分だけ内側）は、外へ ω² r、回り始めに ω r ÷ 回り始めの時間 の加速度を受ける。
    /// 合わせた加速度が μ g を超えると滑る（μ は床に置いた物の摩擦係数）。
    /// </summary>
    public static class SpinModel
    {
        public static SpinResult Evaluate(float rpm, float tableDiameterM, float itemKg, float itemSizeM, float capacityKg)
        {
            var r = new SpinResult();
            float w = Mathf.Max(0f, rpm) * 2f * Mathf.PI / 60f;
            float half = Mathf.Max(0.01f, tableDiameterM) * 0.5f;
            r.RadiusM = Mathf.Clamp(half - Mathf.Max(0f, itemSizeM) * 0.5f, 0.02f, half);
            float ac = w * w * r.RadiusM, at = w * r.RadiusM / BlockCoefficients.V("spinRampSec");
            r.AccelMs2 = Mathf.Sqrt(ac * ac + at * at);
            r.SlideMargin = r.AccelMs2 > 1e-6f ? Mathf.Min(1000f, BlockCoefficients.V("groundFriction") * RealityModel.Gravity / r.AccelMs2) : 1000f;
            r.LoadRatio = Mathf.Min(1000f, Mathf.Max(0f, capacityKg) / Mathf.Max(0.01f, itemKg));
            r.TurnSec = rpm > 1e-3f ? 60f / rpm : 9999f;
            return r;
        }

        /// <summary>台の直径（m）：円柱は直径、それ以外は短い水平の辺。</summary>
        public static float DiameterM(PartSpec table) => table == null ? 0.3f : Mathf.Min(Mathf.Abs(table.Scale.x), Mathf.Abs(table.Scale.z));

        public static float CapacityKg(PartSpec table) => table?.ModelInfo?.Spec("loadKg") ?? BlockCoefficients.V("turntableDefaultLoadKg");
    }

    // ================= ふくらませる inflate =================

    public struct InflateResult
    {
        /// <summary>落ちる時間・ふくらむ時間・床に当たる前にふくらむ余裕（秒。負なら間に合わない）。</summary>
        public float FallSec, InflateSec, MarginSec;
        public bool Inflated, BottomedOut;
        /// <summary>最大の衝撃（G）・止めるのに使った厚み（m）・使える厚み（m）・止める力（N）。</summary>
        public float PeakG, StopM, StrokeM, ForceN;
    }

    /// <summary>
    /// 落ち始めに気づいて（気づくまでの時間）からふくらませ、床に当たるまで（√(2h/g)）にふくらみ切れば、中の圧力 × 当たる面積 の力で止める。
    /// 止まるまでの距離 = v² ÷ (2 (F/m − g))。使える厚みの中で止まれば、最大の衝撃 = F × 圧力の上がり ÷ (m g)。
    /// 止まり切らない・間に合わないときは、残った速さで硬い床に当たる（CushionModel の緩衝材なし）。
    /// </summary>
    public static class InflateModel
    {
        public static InflateResult Evaluate(float pressureKPa, float inflateSec, float detectSec, float areaM2, float thickM, float massKg, float heightM)
        {
            float g = RealityModel.Gravity, m = Mathf.Max(0.01f, massKg), h = Mathf.Max(0f, heightM);
            var r = new InflateResult { FallSec = Mathf.Sqrt(2f * h / g), InflateSec = Mathf.Max(0f, inflateSec) };
            r.MarginSec = r.FallSec - (Mathf.Max(0f, detectSec) + r.InflateSec);
            r.Inflated = r.MarginSec >= 0f;
            float v2 = 2f * g * h;
            if (!r.Inflated) { r.PeakG = CushionModel.Drop(m, h, 0f, 0f).PeakG; return r; }
            r.ForceN = Mathf.Max(0f, pressureKPa) * 1000f * Mathf.Max(1e-4f, areaM2);
            r.StrokeM = Mathf.Max(0f, thickM) * BlockCoefficients.V("airbagStrokeRatio");
            float a = r.ForceN / m - g;
            if (a > 1e-4f && v2 / (2f * a) <= r.StrokeM)
            {
                r.StopM = v2 / (2f * a);
                r.PeakG = Mathf.Max(1f, r.ForceN * BlockCoefficients.V("airbagPeakFactor") / (m * g));
                return r;
            }
            // 使える厚みで止まり切らない（やわらかすぎる）：残った速さで底つき
            r.BottomedOut = true;
            r.StopM = r.StrokeM;
            float vres2 = Mathf.Max(0f, v2 - 2f * a * r.StrokeM);
            r.PeakG = Mathf.Max(r.ForceN * BlockCoefficients.V("airbagPeakFactor") / (m * g), CushionModel.Drop(m, vres2 / (2f * g), 0f, 0f).PeakG);
            return r;
        }

        /// <summary>袋の容積（L）：箱の形の 6 割（ふくらんだ枕の形）。</summary>
        public static float BagLiters(PartSpec bag) => bag == null ? 0f : bag.ModelInfo?.Spec("volumeL") ?? Mathf.Abs(bag.Scale.x * bag.Scale.y * bag.Scale.z) * 0.6f * 1000f;

        /// <summary>ふくらんだ厚み（m）：いちばん薄い向き（袋は、その向きで床に当たると考える）。</summary>
        public static float ThickM(PartSpec bag) => bag == null ? 0.05f : Mathf.Min(Mathf.Abs(bag.Scale.x), Mathf.Min(Mathf.Abs(bag.Scale.y), Mathf.Abs(bag.Scale.z)));

        /// <summary>床に当たる面積（m²）：厚みの向きから見た面積の 8 割。</summary>
        public static float AreaM2(PartSpec bag) => bag == null ? 0.01f : Mathf.Abs(bag.Scale.x * bag.Scale.y * bag.Scale.z) / Mathf.Max(1e-4f, ThickM(bag)) * 0.8f;

        /// <summary>
        /// ふくらませる仕組みで決まる、いちばん短いふくらむ時間（秒）。ガスの品番はその時間、ポンプがあれば 容積 ÷ ポンプの流量。
        /// どちらもなければ null（前もってふくらませた袋）。
        /// </summary>
        public static float? SourceSec(InventionDna dna, PartSpec bag, out string how)
        {
            float? gas = bag?.ModelInfo?.Spec("inflateSec");
            if (gas.HasValue && gas.Value > 0f) { how = $"ガスでふくらむ（{BlockText.F(gas.Value, "0.0#")} 秒）"; return gas.Value; }
            var pump = dna.Parts.FirstOrDefault(p => p.Type == "pump");
            if (pump != null)
            {
                float lpm = pump.ModelInfo?.Spec("flowLpm") ?? EnergyModel.TypeMedian("pump", "flowLpm") ?? 2f;
                float sec = BagLiters(bag) / Mathf.Max(0.01f, lpm) * 60f;
                how = $"{pump.ModelInfo?.LabelJa ?? LabCatalog.Part("pump").LabelJa}（{BlockText.F(lpm, "0.#")} L/分）で {BlockText.F(BagLiters(bag), "0.#")} L を送る：{BlockText.F(sec, "0.#")} 秒";
                return sec;
            }
            how = "ポンプもガスもないため、前もってふくらませておく袋とみなす";
            return null;
        }
    }

    // ================= 発電する generate_power =================

    public struct GenerateResult
    {
        /// <summary>手回し・圧電で 1 日に作る電力量（Wh。太陽電池は EnergyModel が数える）。</summary>
        public float CrankWh, PiezoWh;
        public float CrankW, PiezoMj, Steps;
        /// <summary>風車・水車（2026-12-25）：ふだんの風と流れでの電力（W）と、1 日にためる電力量（Wh）。</summary>
        public float FlowW, FlowWh;
        public float Wh => CrankWh + PiezoWh + FlowWh;
    }

    /// <summary>
    /// 手回し：発電の電力 × 回す時間 × ためる効率（手回し発電機が何個あっても、回す人は 1 人として 1 個分）。
    /// 圧電：1 歩の電気 × 歩数（回す・踏む時間 × 1 分の歩数）× ためる効率（圧電板の数だけ足す）。
    /// </summary>
    public static class GenerateModel
    {
        public static GenerateResult Evaluate(InventionDna dna, float useMinutes)
        {
            var r = new GenerateResult();
            float eta = BlockCoefficients.V("chargeEfficiency"), min = Mathf.Max(0f, useMinutes);
            var crank = dna.Parts.Where(p => p.Type == "hand_generator").Select(p => p.ModelInfo?.Spec("genW") ?? BlockCoefficients.V("handCrankW")).DefaultIfEmpty(0f).Max();
            r.CrankW = crank;
            r.CrankWh = crank * min / 60f * eta;
            r.Steps = min * BlockCoefficients.V("stepsPerMin");
            r.PiezoMj = dna.Parts.Where(p => p.Type == "piezo").Sum(p => p.ModelInfo?.Spec("mjPerStep") ?? BlockCoefficients.V("piezoMjPerStep"));
            r.PiezoWh = r.PiezoMj / 1000f * r.Steps / 3600f * eta;
            if (dna.FindBehavior("generate_power") != null)
            {
                bool vane = FieldParts.Has(dna, "wind_vane");
                r.FlowW = FieldParts.Of(dna, "wind_turbine").Sum(p => HarvestModel.WindW(FieldParts.Spec(p, "areaM2") ?? 0.1f, BlockCoefficients.V("dailyWindMps"), FieldParts.Spec(p, "efficiency") ?? 0.25f, FieldParts.Spec(p, "powerW") ?? 0f, vane))
                    + FieldParts.Of(dna, "water_wheel").Sum(p => HarvestModel.StreamW(FieldParts.Spec(p, "areaM2") ?? 0.01f, BlockCoefficients.V("dailyStreamMps"), FieldParts.Spec(p, "powerW") ?? 0f));
                r.FlowWh = r.FlowW * BlockCoefficients.V("dailyFlowHours") * eta;
            }
            return r;
        }

        /// <summary>発電の機能の 1 日の値（機能がなければ 0 分）。</summary>
        public static float Minutes(InventionDna dna) => dna.FindBehavior("generate_power") != null ? dna.GetParameter("generate_power", "useMinutes", 10f) : 0f;
    }

    // ================= 折りたたむ・広げる fold =================

    public struct FoldResult
    {
        /// <summary>広げた長さ・たたんだ長さ（m）。</summary>
        public float OpenM, FoldedM;
        /// <summary>たためる段数（仕組みで決まる上限まで）と、広げるまでの時間（秒）。</summary>
        public int Sections, MaxSections;
        public float DeploySec, MechSec;
        public string By;
    }

    /// <summary>
    /// 傘の骨は、骨が軸に沿って閉じるので 長さ = 高さと半径の大きい方。ほかは発明のいちばん長い辺。
    /// たたんだ長さ = 長さ ÷ 段数 ＋ つなぎ目 × (段数 − 1)。段数は仕組みの上限まで（傘の骨は品番の段数、伸縮ポール 3、ちょうつがいは数 ＋ 1）。
    /// 広げる時間は、仕組みで決まる時間（ワンタッチ・手で広げる・伸ばす）より短くできない。
    /// </summary>
    public static class FoldModel
    {
        public static FoldResult Evaluate(InventionDna dna, PartSpec target, float sections, float openSec)
        {
            var r = new FoldResult { By = target?.ModelInfo?.LabelJa ?? LabCatalog.Part(target?.Type ?? "")?.LabelJa ?? "" };
            Bounds(dna, out var size);
            string t = target?.Type ?? "";
            r.OpenM = t == "umbrella_frame" ? Mathf.Max(size.y, 0.5f * Mathf.Max(size.x, size.z)) : Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            int hinges = dna.Parts.Count(p => p.Type == "hinge");
            r.MaxSections = t == "umbrella_frame" ? Mathf.RoundToInt(target?.ModelInfo?.Spec("sections") ?? 3f)
                          : t == "telescopic" ? Mathf.RoundToInt(target?.ModelInfo?.Spec("sections") ?? 3f)
                          : t == "hinge" ? Mathf.Max(2, hinges + 1) : 1;
            r.MaxSections = Mathf.Max(1, r.MaxSections);
            r.Sections = Mathf.Clamp(Mathf.RoundToInt(sections), 1, r.MaxSections);
            r.FoldedM = r.OpenM / r.Sections + BlockCoefficients.V("foldJointM") * (r.Sections - 1);
            bool auto = (target?.ModelInfo?.Spec("autoOpen") ?? 0f) > 0.5f;
            r.MechSec = t == "umbrella_frame" ? (auto ? BlockCoefficients.V("openAutoSec") : BlockCoefficients.V("openManualSec") + (r.Sections - 1))
                      : t == "telescopic" ? r.Sections * 1f
                      : Mathf.Max(1, hinges) * 1f;
            r.DeploySec = Mathf.Max(Mathf.Max(0f, openSec), r.MechSec);
            return r;
        }

        /// <summary>発明全体の外形（m）。</summary>
        public static Vector3 Bounds(InventionDna dna, out Vector3 size)
        {
            if (dna.Parts.Count == 0) { size = Vector3.zero; return Vector3.zero; }
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            foreach (var p in dna.Parts)
            {
                var h = LayoutFixer.Half(p);
                lo = Vector3.Min(lo, p.Position - h); hi = Vector3.Max(hi, p.Position + h);
            }
            size = hi - lo;
            return (lo + hi) * 0.5f;
        }
    }

    // ================= 止める brake_stop =================

    public struct BrakeResult
    {
        /// <summary>止めておける力・坂で下へ引く力（N）と、その比（1 以上なら止まっていられる）。</summary>
        public float HoldN, PullN, HoldRatio;
        /// <summary>タイヤの摩擦で出せる力の上限（N）と、ブレーキがかかる接地の割合。</summary>
        public float FrictionN, Share;
        /// <summary>下り坂を押して歩く速さから止まるまでの距離（m）。止まれなければ CanStop = false。</summary>
        public float StopM, SpeedMs;
        public bool CanStop;
    }

    /// <summary>
    /// 止めておける力 = min(ブレーキの力, 摩擦係数 × m g cosθ × ブレーキのかかる接地の割合)。下へ引く力 = m g sinθ。
    /// 止まるまでの距離 = 速さ × 効き始めるまでの時間 ＋ 速さ² ÷ (2 × (止める力 ÷ m − g sinθ))。
    /// </summary>
    public static class BrakeModel
    {
        public static BrakeResult Evaluate(float massKg, float slopeDeg, float brakeForceN, float share, float speedMs)
        {
            float g = RealityModel.Gravity, m = Mathf.Max(0.05f, massKg), th = Mathf.Clamp(slopeDeg, 0f, 89f) * Mathf.Deg2Rad;
            var r = new BrakeResult { Share = Mathf.Clamp01(share), SpeedMs = Mathf.Max(0f, speedMs) };
            r.FrictionN = BlockCoefficients.V("brakeFriction") * m * g * Mathf.Cos(th) * r.Share;
            r.HoldN = Mathf.Min(Mathf.Max(0f, brakeForceN), r.FrictionN);
            r.PullN = m * g * Mathf.Sin(th);
            r.HoldRatio = r.PullN > 1e-4f ? Mathf.Min(1000f, r.HoldN / r.PullN) : 1000f;
            float dec = r.HoldN / m - g * Mathf.Sin(th);
            r.CanStop = dec > 1e-4f;
            r.StopM = r.CanStop ? r.SpeedMs * BlockCoefficients.V("brakeEngageSec") + r.SpeedMs * r.SpeedMs / (2f * dec) : 9999f;
            return r;
        }

        static readonly string[] Contacts = { "wheel", "caster", "crawler", "leg" };

        /// <summary>
        /// ブレーキのかかる接地の割合：ブレーキの部品は少なくとも後ろの 2 つにかかり、3 つ目からは 1 つで 1 つの接地にかかる（接地の数まで）。
        /// 車輪・キャスターが対象ならその 1 つ。2026-12-07：前は部品の数を見ず、前輪にブレーキを足しても止める力が変わらなかった（改良の評価の v11）。
        /// </summary>
        public static float Share(InventionDna dna, PartSpec target)
        {
            int n = dna.Parts.Count(p => Contacts.Contains(p.Type));
            if (n == 0) return 1f;
            if (target != null && (target.Type == "wheel" || target.Type == "caster")) return 1f / n;
            int brakes = dna.Parts.Count(p => p.Type == "brake");
            return Mathf.Min(1f, Mathf.Max(2, brakes) / (float)n);
        }
    }
}
