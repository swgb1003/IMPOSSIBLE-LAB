using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 分野の実験 15 種類の式（2026-12-25、docs/parts_200_plan.md・docs/blocks.md 18章）。
    // 係数は FieldCoefficients。乱数は使わない。ゲーム・教育向けの簡易モデルで、現実の性能や安全性の予測ではない。

    /// <summary>発明の部品から、分野の計算に使う値を集める。</summary>
    public static class FieldParts
    {
        public static IEnumerable<PartSpec> Of(InventionDna dna, params string[] types) => dna.Parts.Where(p => types.Contains(p.Type));
        public static bool Has(InventionDna dna, params string[] types) => dna.Parts.Any(p => types.Contains(p.Type));

        /// <summary>部品の仕様（品番の値。品番が無ければ同じ種類の中央値）。0 と値の無いものは null。</summary>
        public static float? Spec(PartSpec p, string key) => PartModels.SpecOrTypical(p, key, out _);

        /// <summary>種類の合う部品の仕様の合計。</summary>
        public static float Sum(InventionDna dna, string key, params string[] types) => Of(dna, types).Sum(p => Spec(p, key) ?? 0f);

        /// <summary>その機能の対象の部品。</summary>
        public static PartSpec Target(InventionDna dna, string behavior) => dna.FindPart(dna.FindBehavior(behavior)?.TargetPart ?? "");

        /// <summary>いちばん広い面の面積（m²）。</summary>
        public static float WideFace(PartSpec p)
        {
            float x = Mathf.Abs(p.Scale.x), y = Mathf.Abs(p.Scale.y), z = Mathf.Abs(p.Scale.z);
            return Mathf.Max(x * y, Mathf.Max(y * z, x * z));
        }

        /// <summary>箱で囲んだ範囲（発明のローカル座標）。</summary>
        public static Bounds Box(IEnumerable<PartSpec> parts)
        {
            bool any = false; var b = new Bounds();
            foreach (var p in parts)
            {
                var pb = new Bounds(p.Position, LayoutFixer.Half(p) * 2f);
                if (!any) { b = pb; any = true; } else b.Encapsulate(pb);
            }
            return b;
        }
    }

    // ================= くり返し動かす =================

    public static class RepeatModel
    {
        /// <summary>壊れるまでの回数 ÷ 使う回数（1 日の回数 × 365 × 年数）。</summary>
        public static float LifeRatio(float lifeCycles, float perDay, float years) => Mathf.Min(100000f, lifeCycles / Mathf.Max(1f, perDay * 365f * years));

        /// <summary>ぜんまい 1 回巻きで動く時間（秒）：ためた力は巻いた角度の二乗に比例。時間 = 力 × 効率 ÷ 使う力（W）。</summary>
        public static float SpringRunSec(float energyJ, float turns, float maxTurns, float outputW)
        {
            float t = Mathf.Clamp01(turns / Mathf.Max(1f, maxTurns));
            return Mathf.Min(86400f, energyJ * t * t * BlockCoefficients.V("springEfficiency") / Mathf.Max(1e-3f, outputW));
        }

        /// <summary>閉まるときの端の速さ（m/s）：端が 90° 回る長さ ÷ 閉まる秒数。ダンパーが無ければ、端の高さから落ちたときの速さ √(3 g r)。</summary>
        public static float SlamMps(float radiusM, float closeSec, bool damped) =>
            damped ? Mathf.PI * 0.5f * radiusM / Mathf.Max(0.05f, closeSec) : Mathf.Sqrt(3f * RealityModel.Gravity * radiusM);

        /// <summary>ブレーキが吸い取れる力の余裕 = 吸い取れる力（力 × 長さ、または回す力 × 90°）÷ 動く部品が落ちる力 m g r ÷ 2。</summary>
        public static float DamperRatio(float forceN, float strokeM, float torqueNm, float massKg, float radiusM) =>
            Mathf.Min(1000f, Mathf.Max(forceN * strokeM, torqueNm * Mathf.PI * 0.5f) / Mathf.Max(1e-3f, massKg * RealityModel.Gravity * radiusM * 0.5f));
    }

    // ================= 体を動かす =================

    public struct BackResult { public float MomentNm, AssistNm, CompressionN, Ratio, Share; }

    /// <summary>
    /// 前かがみで物を持つときの腰の負担：曲げる力 = 上半身の重さ × うで ＋ 荷物 × うで。背中の筋肉（背骨から約 5.5 cm）が支えるので、
    /// 腰を押しつぶす力 = (曲げる力 − 助ける力) ÷ 0.055 ＋ 上の重さの、背骨に沿う分。NIOSH の 3400 N と比べる。
    /// </summary>
    public static class BackModel
    {
        public static BackResult Evaluate(float bodyKg, float liftKg, float assistN, float strokeM)
        {
            float g = RealityModel.Gravity, upper = bodyKg * BlockCoefficients.V("upperBodyShare");
            var r = new BackResult { MomentNm = g * (upper * BlockCoefficients.V("upperBodyArmM") + liftKg * BlockCoefficients.V("liftArmM")) };
            float reach = Mathf.Clamp01(strokeM / BlockCoefficients.V("backStrokeM")); // 動く長さが足りないと、かがみ始めだけ助ける
            r.AssistNm = Mathf.Min(r.MomentNm, assistN * BlockCoefficients.V("assistArmM") * reach);
            r.CompressionN = (r.MomentNm - r.AssistNm) / BlockCoefficients.V("backMuscleArmM") + (upper + liftKg) * g * 0.7071f;
            r.Ratio = r.CompressionN / BlockCoefficients.V("backLimitN");
            r.Share = r.MomentNm > 0f ? r.AssistNm / r.MomentNm : 0f;
            return r;
        }

        /// <summary>肩にかかる圧力（kPa）：荷物を両肩で支え、当てる面積で割る。</summary>
        public static float ShoulderKPa(float loadKg, float padAreaM2) => loadKg * RealityModel.Gravity * 0.5f / Mathf.Max(1e-4f, padAreaM2) / 1000f;
    }

    // ================= 水に浮かべる =================

    public struct BoatResult { public float BuoyancyRatio, CapsizeDeg, WaveDeg, TiltMarginDeg, SpeedMps, CourseSec, DragAreaM2, TurnRadiusM, AnchorRatio; public bool Arrives; }

    public static class BoatModel
    {
        /// <summary>
        /// 浮く力の余裕 = 浮きの体積（1 L で 1 kg）÷ 全部の重さ。倒れる傾き = atan(浮きの幅の半分 ÷ 重心の高さ)、波の傾き = atan(π × 波の高さ ÷ 波の長さ)。
        /// 進む速さ = √(2 × 押す力 ÷ (水の密度 × 抵抗係数 × 沈んだ断面))。着くまで = 距離 ÷ (速さ − 逆向きの流れ)。
        /// </summary>
        public static BoatResult Evaluate(float volumeL, float massKg, float widthM, float lengthM, float cgAboveM, float thrustN, float speedLimit, float distanceM, float currentMps, float waveM, float rudderM2, float anchorN)
        {
            const float Rho = 1000f;
            var r = new BoatResult { BuoyancyRatio = Mathf.Min(1000f, volumeL / Mathf.Max(0.01f, massKg)) };
            r.CapsizeDeg = Mathf.Atan2(Mathf.Max(0.005f, widthM) * 0.5f, Mathf.Max(0.02f, cgAboveM)) * Mathf.Rad2Deg;
            r.WaveDeg = Mathf.Atan(Mathf.PI * waveM / BlockCoefficients.V("pondWaveLengthM")) * Mathf.Rad2Deg;
            r.TiltMarginDeg = r.CapsizeDeg - r.WaveDeg;
            float cd = BlockCoefficients.V("hullDrag");
            r.DragAreaM2 = Mathf.Max(1e-4f, massKg / Rho / Mathf.Max(0.05f, lengthM));
            r.SpeedMps = thrustN > 0f ? Mathf.Min(speedLimit, Mathf.Sqrt(2f * thrustN / (Rho * cd * r.DragAreaM2))) : 0f;
            float over = r.SpeedMps - currentMps;
            r.Arrives = over > 0.02f;
            r.CourseSec = r.Arrives ? distanceM / over : 9999f;
            r.TurnRadiusM = rudderM2 > 0f ? 2f * massKg / (Rho * rudderM2 * BlockCoefficients.V("rudderLift")) : 9999f;
            float push = 0.5f * Rho * cd * r.DragAreaM2 * currentMps * currentMps;
            r.AnchorRatio = anchorN > 0f ? Mathf.Min(1000f, anchorN / Mathf.Max(0.01f, push)) : 0f;
            return r;
        }
    }

    // ================= 水をきれいにする =================

    public struct ClearResult { public float Removed, TurbidityAfter, Minutes, LifeL; }

    public static class ClearModel
    {
        /// <summary>取れる割合は、決められた流れより速く流すと、その比だけ下がる。寿命は、にごり 20 度のときの量を、にごりに反比例させる。</summary>
        public static ClearResult Evaluate(float removePct, float ratedLpm, float lifeL, float flowLpm, float liters, float turbidity)
        {
            var r = new ClearResult { Removed = Mathf.Clamp01(removePct / 100f) * Mathf.Min(1f, ratedLpm / Mathf.Max(0.01f, flowLpm)) };
            r.TurbidityAfter = turbidity * (1f - r.Removed);
            r.Minutes = liters / Mathf.Max(0.01f, flowLpm);
            r.LifeL = lifeL * BlockCoefficients.V("filterRatedTurbidity") / Mathf.Max(1f, turbidity);
            return r;
        }
    }

    // ================= 空から降りる =================

    public struct DescentResult { public float TerminalMps, LandingMps, Sec, DriftM, LandingG; }

    public static class DescentModel
    {
        public const float AirDensity = 1.2f;

        /// <summary>
        /// 落ちる速さの上限 v = √(2 m g ÷ (ρ C A))。静かに放すと v(h) = v √(1 − e^(−2 g h ÷ v²))、時間 = (v ÷ g) acosh(e^(g h ÷ v²))。
        /// 翼はすべり降りるので、沈む速さ = 前へ進む速さ ÷ 滑空比。止まる距離は着陸脚の縮む長さ（無ければ 5 mm）。
        /// </summary>
        public static DescentResult Evaluate(float areaM2, float massKg, float heightM, float windMps, bool wing, float legStrokeM)
        {
            float g = RealityModel.Gravity, m = Mathf.Max(0.001f, massKg), h = Mathf.Max(0.1f, heightM);
            var r = new DescentResult();
            if (wing)
            {
                float glide = BlockCoefficients.V("glideRatio");
                r.TerminalMps = Mathf.Sqrt(2f * m * g / (AirDensity * BlockCoefficients.V("wingLift") * Mathf.Max(1e-4f, areaM2))) / glide;
                r.LandingMps = r.TerminalMps;
                r.Sec = h / Mathf.Max(0.01f, r.TerminalMps);
            }
            else
            {
                r.TerminalMps = Mathf.Sqrt(2f * m * g / (AirDensity * BlockCoefficients.V("chuteDrag") * Mathf.Max(1e-4f, areaM2)));
                float v2 = r.TerminalMps * r.TerminalMps, x = g * h / v2;
                r.LandingMps = r.TerminalMps * Mathf.Sqrt(1f - Mathf.Exp(-2f * x));
                r.Sec = r.TerminalMps / g * (x > 20f ? x + Mathf.Log(2f) : Mathf.Log(Mathf.Exp(x) + Mathf.Sqrt(Mathf.Max(0f, Mathf.Exp(2f * x) - 1f))));
            }
            r.DriftM = windMps * r.Sec;
            r.LandingG = r.LandingMps * r.LandingMps / (2f * g * Mathf.Max(0.005f, legStrokeM));
            return r;
        }

        /// <summary>尾翼の効き = 尾翼の面積 × 翼からの距離 ÷ (翼の面積 × 翼の幅)。</summary>
        public static float TailVolume(float tailM2, float armM, float wingM2, float spanM) => tailM2 * armM / Mathf.Max(1e-5f, wingM2 * spanM);
    }

    // ================= 風や流れの中に置く =================

    public static class HarvestModel
    {
        /// <summary>風車の電力 = ½ ρ A v³ × 効率（決められた電力まで）。風向き板が無いと、風を向くのは一部の時間だけ。</summary>
        public static float WindW(float areaM2, float windMps, float efficiency, float ratedW, bool vane) =>
            Mathf.Min(ratedW > 0f ? ratedW : 1e6f, 0.5f * DescentModel.AirDensity * areaM2 * windMps * windMps * windMps * efficiency) * (vane ? 1f : BlockCoefficients.V("noVaneShare"));

        /// <summary>水車の電力 = ½ × 1000 × 羽根に当たる面積 × 流れの速さ³ × 効率。</summary>
        public static float StreamW(float areaM2, float streamMps, float ratedW) =>
            Mathf.Min(ratedW > 0f ? ratedW : 1e6f, 500f * areaM2 * streamMps * streamMps * streamMps * BlockCoefficients.V("waterWheelEfficiency"));

        /// <summary>風よけの後ろ（板の高さの 2 倍）での風速。</summary>
        public static float BehindShieldMps(float windMps) => windMps * BlockCoefficients.V("shieldLeak");
    }

    // ================= 温めて調理する =================

    public struct CookResult { public bool Reaches; public float Minutes, UnevenC, BottomC, ScorchMarginC; }

    public static class CookModel
    {
        /// <summary>
        /// 中身の温度は一定の電力で上がり、外へ逃げる熱（鍋の広さに比例し、ふたがあると少ない）とつり合う温度に近づく：t = (m c ÷ k) ln((Teq − T0) ÷ (Teq − Tt))。
        /// 上と下の温度差は電力 ÷ 底の面積に比例し、かき混ぜると 1 ÷ (1 ＋ rpm ÷ 15) になる。底の温度は、設定温度と「中身 ＋ 差の 3 倍」の低い方。
        /// </summary>
        public static CookResult Evaluate(float powerW, float plateC, float bottomAreaM2, float massKg, float startC, float targetC, bool lid, float rpm)
        {
            float k = BlockCoefficients.V("potLossWK") * Mathf.Max(0.05f, bottomAreaM2 / 0.02545f) * (lid ? BlockCoefficients.V("lidLossShare") : 1f), air = 20f; // 直径 18 cm の鍋に対する広さの比
            float q = powerW * BlockCoefficients.V("cookEfficiency"), eq = air + q / k;
            var r = new CookResult { Reaches = eq > targetC + 0.1f && plateC > targetC + 0.1f };
            r.Minutes = targetC <= startC ? 0f
                : r.Reaches ? massKg * BlockCoefficients.V("foodHeatJkgK") / k * Mathf.Log((eq - startC) / (eq - targetC)) / 60f : 9999f;
            r.UnevenC = BlockCoefficients.V("unevenCPerWcm2") * powerW / Mathf.Max(1f, bottomAreaM2 * 10000f) / (1f + rpm / 15f);
            r.BottomC = Mathf.Min(plateC, targetC + 3f * r.UnevenC);
            r.ScorchMarginC = BlockCoefficients.V("scorchC") - r.BottomC;
            return r;
        }

        /// <summary>フードが吸い切れるか = 風量 ÷ (口の面積 × 湯気をつかまえる風速)。</summary>
        public static float HoodRatio(float airflowM3h, float areaM2) => airflowM3h / Mathf.Max(1f, areaM2 * BlockCoefficients.V("hoodCaptureMs") * 3600f);

        /// <summary>蓄熱材・保冷剤がもつ時間 = ためた熱 ÷ (囲いの面積 × 熱の通りやすさ × 温度の差)。</summary>
        public static float PackHours(float heatWh, float areaM2, float diffC, bool insulated) =>
            Mathf.Min(1000f, heatWh / Mathf.Max(0.05f, areaM2 * BlockCoefficients.V(insulated ? "boxLossInsulated" : "boxLossBare") * Mathf.Max(1f, Mathf.Abs(diffC))));
    }

    // ================= 読む・見る =================

    public static class ReadModel
    {
        /// <summary>視力 1.0 で文字が見分けられる角度は 5 分。らくに読める大きさはその 2.5 倍。暗いと視力が落ちる（100 lx 未満で 0.2 乗）。</summary>
        public static float ReadDistanceM(float charMm, float magnify, float eyesight, float lux)
        {
            float v = Mathf.Max(0.01f, eyesight) * Mathf.Min(1f, Mathf.Pow(Mathf.Max(0.1f, lux) / 100f, 0.2f));
            float angle = 5f / 60f * Mathf.Deg2Rad / v * BlockCoefficients.V("readComfort");
            return charMm / 1000f * Mathf.Max(1f, magnify) / angle;
        }

        /// <summary>光る面の明るさ（cd/m²）= 光束 × 通す割合 ÷ (π × 面積)。まぶしさの比は 3000 cd/m² と比べる。</summary>
        public static float GlareRatio(float lumens, float transmission, float areaM2) =>
            lumens * transmission / (Mathf.PI * Mathf.Max(1e-5f, areaM2)) / BlockCoefficients.V("glareLimitNits");

        /// <summary>手元（光から d m）の明るさ（lx）= 光束 × 通す割合 ÷ (π d²) ＋ 部屋の明るさ。</summary>
        public static float PageLux(float lumens, float transmission, float distanceM, float roomLux) =>
            roomLux + lumens * transmission / (Mathf.PI * Mathf.Max(0.01f, distanceM * distanceM));

        /// <summary>鏡で見える広さ（度）：2 atan(幅 ÷ (2 × 目までの距離))。広く映る丸い鏡（厚みが幅の 1 割以上）は約 3 倍。</summary>
        public static float MirrorDeg(float widthM, float eyeM, bool convex) =>
            Mathf.Min(180f, 2f * Mathf.Atan(widthM / (2f * Mathf.Max(0.05f, eyeM))) * Mathf.Rad2Deg * (convex ? 3f : 1f));
    }

    // ================= 電気をつないで確かめる =================

    public struct CircuitResult { public float Volt, Watt, Amp, DropPct, ShortA; }

    public static class CircuitModel
    {
        /// <summary>電流 = 電力 ÷ 電圧。線の太さは、流せる電流 6 A で 1 mm²。電圧の落ち = 往復の長さ × 銅の抵抗 ÷ 太さ × 電流。</summary>
        public static CircuitResult Evaluate(float watt, float volt, float cableM, float cableA)
        {
            var r = new CircuitResult { Watt = watt, Volt = Mathf.Max(0.5f, volt) };
            r.Amp = watt / r.Volt;
            float mm2 = Mathf.Max(0.05f, cableA / BlockCoefficients.V("cableAPerMm2"));
            float ohm = 2f * cableM * BlockCoefficients.V("copperOhmMm2M") / mm2;
            r.DropPct = r.Amp * ohm / r.Volt * 100f;
            r.ShortA = r.Volt / (ohm + BlockCoefficients.V("batteryOhm"));
            return r;
        }

        /// <summary>ヒューズが切れるまで（秒）：10 ÷ ((流れた電流 ÷ 決められた電流)² − 1)。決められた電流の 1.35 倍より少ないと切れない。</summary>
        public static float FuseSec(float shortA, float ratedA)
        {
            float x = shortA / Mathf.Max(0.01f, ratedA);
            return x < 1.35f ? 9999f : Mathf.Max(0.001f, 10f / (x * x - 1f));
        }
    }

    // ================= しまう・取り出す =================

    public static class StoreModel
    {
        /// <summary>らくに手が届く高さ（m）= 身長 × 1.2。</summary>
        public static float ReachM(float userCm) => userCm / 100f * BlockCoefficients.V("reachRatio");
        /// <summary>入る数 = 中の容積 × 詰められる割合 ÷ 物 1 個の体積（幅の 3 乗）。</summary>
        public static float Fit(float volumeL, float itemSizeM) => Mathf.Floor(volumeL / 1000f * BlockCoefficients.V("packRatio") / Mathf.Max(1e-7f, itemSizeM * itemSizeM * itemSizeM));
        /// <summary>取り出す時間 = 手を伸ばす 1.5 秒 ＋ 同じ所に入った物から探す時間（1 個 0.4 秒 × 半分）。</summary>
        public static float TakeSec(float items, float slots) => BlockCoefficients.V("reachSec") + BlockCoefficients.V("searchSecPerItem") * Mathf.Max(1f, items / Mathf.Max(1f, slots)) * 0.5f;
        /// <summary>番号を 3 回試して当たる割合（%）。</summary>
        public static float GuessPct(float digits) => Mathf.Min(100f, 300f / Mathf.Pow(10f, Mathf.Max(0f, Mathf.Round(digits))));
    }

    // ================= すべる・寄りかかる =================

    public static class SlipModel
    {
        /// <summary>すべりにくさの余裕 = ぬれた床でのまさつ ÷ (歩くのに要る 0.4 ＋ 坂の tan)。乾いた床ではまさつが 1.2 倍。</summary>
        public static float Margin(float friction, bool wet, float slopeDeg) =>
            friction * (wet ? 1f : BlockCoefficients.V("dryFrictionGain")) / (BlockCoefficients.V("walkFrictionNeed") + Mathf.Tan(slopeDeg * Mathf.Deg2Rad));

        /// <summary>腰から転んだときの力（kN）：速さ 2.6 m/s、体の半分の重さ、体のやわらかさ 71 kN/m と、パッドの硬さ（つぶれる厚みで 4 kN）を直列にする。</summary>
        public static float FallKN(float bodyKg, float padCrushM)
        {
            float k = BlockCoefficients.V("hipStiffnessKNm") * 1000f;
            if (padCrushM > 0f) { float kp = 4000f / padCrushM; k = k * kp / (k + kp); }
            return BlockCoefficients.V("hipFallMs") * Mathf.Sqrt(k * bodyKg * 0.5f) / 1000f;
        }
    }

    // ================= 音をさえぎる =================

    public static class HushModel
    {
        /// <summary>板で囲んだときに下がる音（dB）：板は 20 log10(面の重さ × 高さ) − 47。囲えていないすき間からの音を足す。</summary>
        public static float PanelDb(float kgPerM2, float hz, float coverPct)
        {
            float tl = Mathf.Max(0f, 20f * Mathf.Log10(Mathf.Max(0.01f, kgPerM2) * hz) - 47f), s = Mathf.Clamp01(coverPct / 100f);
            return -10f * Mathf.Log10(Mathf.Max(1e-9f, 1f - s + s * Mathf.Pow(10f, -tl / 10f)));
        }

        /// <summary>耳をおおう物で下がる音（dB）：500 Hz より低い音は、1 オクターブごとに 25% ずつ効きにくい。</summary>
        public static float EarDb(float ratedDb, float hz, float coverPct)
        {
            float f = Mathf.Clamp(1f + 0.25f * Mathf.Log(hz / 500f, 2f), 0.25f, 1f), s = Mathf.Clamp01(coverPct / 100f);
            return -10f * Mathf.Log10(Mathf.Max(1e-9f, (1f - s) * 0.1f + Mathf.Pow(10f, -ratedDb * f / 10f)));
        }
    }

    // ================= 洗って乾かす =================

    public struct DryResult { public float WaterL, RateLh, Hours; }

    public static class LaundryModel
    {
        /// <summary>落ちる汚れ（%）= 1 − e^(−0.12 × 洗う分 × こする強さ × 水の足りる割合 ÷ (汚れ ÷ 3))。</summary>
        public static float RemovedPct(float minutes, float action, float waterL, float clothKg, float dirt) =>
            100f * (1f - Mathf.Exp(-BlockCoefficients.V("washRate") * minutes * action * Mathf.Min(1f, waterL / Mathf.Max(0.01f, clothKg * BlockCoefficients.V("washWaterPerKg"))) / Mathf.Max(0.1f, dirt / 3f)));

        /// <summary>空気が含める水（kg/kg）。Magnus の式。</summary>
        public static float SaturationKgKg(float c)
        {
            float p = 610.94f * Mathf.Exp(17.625f * c / (c + 243.04f));
            return 0.622f * p / (101325f - p);
        }

        /// <summary>乾く速さ（L/時）= 布の表に出る面積 × (25 ＋ 19 × 風速) × (含める水 − 今の水) × 0.4（布は蒸発で冷える）。</summary>
        public static DryResult Dry(float clothKg, float leftRatio, float absorbL, float airC, float rh, float airMps)
        {
            float gap = SaturationKgKg(airC) * (1f - Mathf.Clamp01(rh / 100f));
            var r = new DryResult { WaterL = Mathf.Max(0f, clothKg * leftRatio - absorbL) };
            r.RateLh = clothKg * BlockCoefficients.V("clothAreaPerKg") * (25f + 19f * airMps) * gap * BlockCoefficients.V("wetCoolingShare");
            r.Hours = r.RateLh > 1e-5f ? Mathf.Min(999f, r.WaterL / r.RateLh) : 999f;
            return r;
        }
    }

    // ================= 留守のあいだ世話をする =================

    public static class AwayModel
    {
        /// <summary>水がもつ日数 = ためた水 ÷ (植物の数 × 1 日の水 ＋ ペットの体重 × 50 mL)。</summary>
        public static float WaterDays(float storeL, float plants, float plantMl, float petKg) =>
            Mathf.Min(999f, storeL * 1000f / Mathf.Max(1f, plants * plantMl + petKg * BlockCoefficients.V("petWaterMlKg")));
        /// <summary>えさがもつ日数 = 入る量（1 L で 0.4 kg）÷ (体重 × 15 g)。</summary>
        public static float FeedDays(float volumeL, float petKg) => Mathf.Min(999f, volumeL * BlockCoefficients.V("feedKgPerL") * 1000f / Mathf.Max(1f, petKg * BlockCoefficients.V("petFeedGKg")));
        /// <summary>温室の中が外より暖かくなる分（℃）：日ざし 300 W/m² × 通す割合 × 底の面積 ÷ (表の面積 × 6 W/m²K)。</summary>
        public static float GreenhouseGainC(float transmission, float footM2, float surfaceM2) =>
            BlockCoefficients.V("winterSunWm2") * transmission * footM2 / Mathf.Max(0.01f, surfaceM2 * BlockCoefficients.V("greenhouseLoss"));
    }

    // ================= 鳴らす・遊ぶ =================

    public static class PlayModel
    {
        static readonly string[] Names = { "ラ", "ラ♯", "シ", "ド", "ド♯", "レ", "レ♯", "ミ", "ファ", "ファ♯", "ソ", "ソ♯" };

        /// <summary>いちばん近い音（ラ＝440 Hz の平均律）との差（セント。100 で半音）と、音の名前。</summary>
        public static float CentError(float hz, out string name)
        {
            float semi = 12f * Mathf.Log(Mathf.Max(1f, hz) / 440f, 2f), near = Mathf.Round(semi);
            name = Names[(((int)near % 12) + 12) % 12];
            return Mathf.Abs(semi - near) * 100f;
        }

        /// <summary>聞く人の所の音（dB）= 1 m での音 − 20 log10(距離)。1 m の音は、品番の値か、60 ＋ 20 log10(たたく力)。</summary>
        public static float ToneDb(float? ratedDb, float strikeN, float listenerM) =>
            (ratedDb ?? BlockCoefficients.V("toneBaseDb") + 20f * Mathf.Log10(Mathf.Max(0.1f, strikeN))) - 20f * Mathf.Log10(Mathf.Max(0.1f, listenerM));
    }
}
