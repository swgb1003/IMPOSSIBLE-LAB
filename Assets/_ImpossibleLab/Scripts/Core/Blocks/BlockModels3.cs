using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 機能 第2弾（2026-12-01、暮らしの家事・健康）：吸い込む・こする/拭く・空気をきれいにする・加湿・決まった量を出す・もむ・体を支える。
    // 第1弾の表で★を付けた部品（スプリンクラー・ダクト・プロジェクター）の式も、ここに置く。
    // 式と仮定は docs/blocks.md 16章、係数は BlockCoefficients。乱数は出す量のばらつきだけで、シードで決める。
    // ゲーム・教育向けの簡易モデルで、現実の性能や安全性の予測ではない。

    static class Coef3
    {
        public static float V(string id) => BlockCoefficients.V(id);
    }

    // ================= 吸い込む vacuum =================

    public struct VacuumResult
    {
        /// <summary>吸い込み口の風速と、ゴミを吸い上げるのに要る風速（m/s）。</summary>
        public float InletMs, NeedMs;
        /// <summary>通ったところのゴミを吸い上げる割合・床を通った割合・床のゴミを取った割合（0〜1）。</summary>
        public float PickProb, Coverage, PickedRatio;
        /// <summary>床の 9 割を通るまでの時間（分）。</summary>
        public float Pass90Min;
        public float PowerW;
    }

    /// <summary>
    /// 吸い込み口の風速 v = 風量 ÷ (口の幅 × 床との隙間)。粒を吸い上げるのに要る風速 v₀ = 係数 × √(粒の大きさ mm)（回転ブラシがあれば × 倍率）。
    /// 吸い上げる割合 = (v ÷ v₀ − 0.5) ÷ 0.5（0〜1）。床を通った割合 = 1 − e^(−口の幅 × 動かす速さ × 時間 ÷ 床の広さ)（まんべんなく動く仮定）。
    /// 電力 = 風量 × (口の動圧 × 2 ＋ 流れの圧力損失) ÷ ファンの効率。
    /// </summary>
    public static class VacuumModel
    {
        public static float NeedMs(float grainMm, bool brush) =>
            Coef3.V("pickupMs1mm") * Mathf.Sqrt(Mathf.Max(0.01f, grainMm)) * (brush ? Coef3.V("vacuumBrushFactor") : 1f);

        public static float InletMs(float airflowM3h, float widthM) =>
            Mathf.Max(0f, airflowM3h) / 3600f / (Mathf.Max(0.005f, widthM) * Coef3.V("vacuumGapM"));

        public static float Coverage(float widthM, float speedMs, float minutes, float areaM2) =>
            1f - Mathf.Exp(-Mathf.Max(0f, widthM) * Mathf.Max(0f, speedMs) * Mathf.Max(0f, minutes) * 60f / Mathf.Max(0.1f, areaM2));

        public static VacuumResult Evaluate(float airflowM3h, float widthM, float speedMs, float areaM2, float minutes, float grainMm, bool brush)
        {
            var r = new VacuumResult { InletMs = InletMs(airflowM3h, widthM), NeedMs = NeedMs(grainMm, brush) };
            r.PickProb = Mathf.Clamp01((r.InletMs / Mathf.Max(0.01f, r.NeedMs) - 0.5f) / 0.5f);
            r.Coverage = Coverage(widthM, speedMs, minutes, areaM2);
            r.PickedRatio = r.Coverage * r.PickProb;
            float sweep = Mathf.Max(1e-4f, widthM * speedMs * 60f);
            r.Pass90Min = Mathf.Min(9999f, Mathf.Max(0.1f, areaM2) * Mathf.Log(10f) / sweep);
            float q = Mathf.Max(0f, airflowM3h) / 3600f;
            float dp = 0.5f * BreezeModel.AirDensity * r.InletMs * r.InletMs * 2f + Coef3.V("vacuumLossPa");
            r.PowerW = q * dp / Coef3.V("fanEfficiency");
            return r;
        }
    }

    // ================= こする・拭く scrub =================

    public struct ScrubResult
    {
        /// <summary>当たる面積（m²）と押し付ける圧力（Pa）。</summary>
        public float ContactM2, PressurePa;
        /// <summary>1 回通ると落ちる割合・平均で通る回数・汚れの残り（0〜1）。</summary>
        public float PerPass, Passes, StainLeft;
        /// <summary>1 分で拭ける広さ（m²）。</summary>
        public float WipeM2Min;
        public float PowerW;
    }

    /// <summary>
    /// 1 回通ると落ちる割合 f = 1 − e^(−圧力 ÷ (基準の圧力 × 落ちにくさ))。平均で通る回数 n = 幅 × 速さ × 時間 ÷ 広さ。
    /// 汚れの残り = e^(−n f)（まんべんなく動く仮定）。モーターで回すブラシ・ローラーの電力 = 摩擦係数 × 押し付ける力 × 表面の速さ ÷ 効率。
    /// </summary>
    public static class ScrubModel
    {
        /// <summary>道具の幅（m）：ローラーは長さ（円柱の高さ）、ほかは横幅。</summary>
        public static float WidthM(PartSpec tool)
        {
            if (tool == null) return 0.2f;
            if (tool.Type == "roller" && tool.ShapeOrDefault == "cylinder") return Mathf.Abs(tool.Scale.y);
            return Mathf.Abs(tool.Scale.x);
        }

        /// <summary>床に当たる面積（m²）：モップ・ワイパーは底（奥行き 15 cm まで）、ブラシは毛先の分、ローラーはつぶれて当たる幅。</summary>
        public static float ContactM2(PartSpec tool)
        {
            if (tool == null) return 0.02f;
            float w = WidthM(tool);
            switch (tool.Type)
            {
                case "brush": return Mathf.Max(1e-4f, w * Mathf.Min(Mathf.Abs(tool.Scale.z), 0.1f) * Coef3.V("scrubBrushContact"));
                case "roller":
                    float dia = tool.ShapeOrDefault == "cylinder" ? Mathf.Abs(tool.Scale.x) : Mathf.Abs(tool.Scale.y);
                    return Mathf.Max(1e-4f, w * dia * Coef3.V("scrubRollerContact"));
                default: return Mathf.Max(1e-4f, w * Mathf.Min(Mathf.Abs(tool.Scale.z), 0.15f));
            }
        }

        public static ScrubResult Evaluate(float pressN, float contactM2, float widthM, float speedMs, float minutes, float areaM2, float stainLevel, bool motor)
        {
            var r = new ScrubResult { ContactM2 = contactM2, PressurePa = Mathf.Max(0f, pressN) / Mathf.Max(1e-4f, contactM2) };
            r.PerPass = 1f - Mathf.Exp(-r.PressurePa / (Coef3.V("scrubPressPa") * Mathf.Max(1f, stainLevel)));
            r.Passes = Mathf.Max(0f, widthM) * Mathf.Max(0f, speedMs) * Mathf.Max(0f, minutes) * 60f / Mathf.Max(0.1f, areaM2);
            r.StainLeft = Mathf.Exp(-r.Passes * r.PerPass);
            r.WipeM2Min = Mathf.Max(0f, widthM) * Mathf.Max(0f, speedMs) * 60f;
            r.PowerW = motor ? Coef3.V("scrubFriction") * Mathf.Max(0f, pressN) * Coef3.V("scrubSurfaceMs") / Coef3.V("liftEfficiency") : 0f;
            return r;
        }
    }

    // ================= 空気をきれいにする purify_air =================

    public struct AirCleanResult
    {
        /// <summary>きれいな空気の量（m³/時）・1 時間に入れ替わる回数・汚れが半分になるまで（分）。</summary>
        public float CleanM3h, ChangesPerHour, HalfMin;
        public float PowerW;
    }

    /// <summary>
    /// きれいな空気の量 = 風量 × 捕集率。入れ替わる回数 = きれいな空気の量 ÷ 部屋の容積。
    /// 汚れ（ほこり・花粉）は e^(−回数 × 時間) で減るので、半分になるまで 60 ln2 ÷ 回数 分。電力 = 風量 × (フィルターの圧力損失 ＋ 30 Pa) ÷ ファンの効率。
    /// </summary>
    public static class AirCleanModel
    {
        public static AirCleanResult Evaluate(float airflowM3h, float efficiency, float filterPa, float roomM3)
        {
            var r = new AirCleanResult { CleanM3h = Mathf.Max(0f, airflowM3h) * Mathf.Clamp01(efficiency) };
            r.ChangesPerHour = r.CleanM3h / Mathf.Max(1f, roomM3);
            r.HalfMin = r.ChangesPerHour > 1e-4f ? Mathf.Min(9999f, 60f * Mathf.Log(2f) / r.ChangesPerHour) : 9999f;
            r.PowerW = Mathf.Max(0f, airflowM3h) / 3600f * (Mathf.Max(0f, filterPa) + 30f) / Coef3.V("fanEfficiency");
            return r;
        }

        /// <summary>フィルターの捕集率と圧力損失：品番の値、なければ係数。</summary>
        public static void FilterSpec(PartSpec filter, out float efficiency, out float pressurePa)
        {
            var m = filter?.ModelInfo;
            efficiency = m?.Spec("efficiency") ?? Coef3.V("filterEfficiency");
            pressurePa = m?.Spec("pressurePa") ?? Coef3.V("filterPressurePa");
        }
    }

    // ================= 加湿・香り humidify =================

    public struct HumidifyResult
    {
        /// <summary>時間後の湿度と、ずっと続けたときの湿度（%、100 まで）。</summary>
        public float RhAfter, RhSteady;
        public float PowerW;
    }

    /// <summary>
    /// 空気に残る水分 g = 霧の量 × 残る割合（壁・家具が吸う分を除く）。換気 n 回/時 で外へ出るので、
    /// 湿度の上がり ΔRH = 100 g ÷ (n × 容積 × 飽和水蒸気量) × (1 − e^(−n t))。電力 = 霧の量 × 係数。
    /// </summary>
    public static class HumidifyModel
    {
        public static HumidifyResult Evaluate(float mistMlH, float roomM3, float startRh, float hours)
        {
            float n = Coef3.V("roomVentAch"), sat = Coef3.V("satVaporGm3");
            float g = Mathf.Max(0f, mistMlH) * Coef3.V("humidKeepFactor");
            float steadyRise = 100f * g / (n * Mathf.Max(1f, roomM3) * sat);
            var r = new HumidifyResult
            {
                RhSteady = Mathf.Min(100f, startRh + steadyRise),
                RhAfter = Mathf.Min(100f, startRh + steadyRise * (1f - Mathf.Exp(-n * Mathf.Max(0f, hours)))),
                PowerW = Mathf.Max(0f, mistMlH) * Coef3.V("atomizerWPerMlH"),
            };
            return r;
        }

        /// <summary>タンク 1 杯で霧を出せる時間（時間）。</summary>
        public static float TankHours(float tankLiters, float mistMlH) => mistMlH > 1e-3f ? tankLiters * 1000f * Coef3.V("tankFill") / mistMlH : 0f;
    }

    // ================= 決まった量を出す dispense =================

    public struct DispenseResult
    {
        /// <summary>使ったばらつき（%）と、出した量のばらつき（標準偏差 ÷ 平均、%）・いちばん外れた回（%）。</summary>
        public float CvUsedPct, CvPct, WorstPct;
        /// <summary>出した量（g）。</summary>
        public float[] Doses;
        /// <summary>ホッパー 1 杯で出せる回数と日数（ホッパーがなければ −1）。</summary>
        public float Servings, Days;
    }

    /// <summary>
    /// 1 回の量 = 決めた量 × (1 ＋ ばらつき × 正規分布の乱数)。ばらつきは品番の値（なければ係数）で、1 回の量が少ないと √(基準 ÷ 量) 倍。
    /// 出せる回数 = ホッパーの容積 × かさ密度 ÷ 1 回の量。
    /// </summary>
    public static class DispenseModel
    {
        public static float CvFor(float baseCvPct, float portionG)
        {
            float small = Coef3.V("dispenseGrainG");
            return baseCvPct * (portionG < small ? Mathf.Sqrt(small / Mathf.Max(0.1f, portionG)) : 1f);
        }

        public static DispenseResult Evaluate(float portionG, float timesPerDay, float baseCvPct, float hopperLiters, int count, int seed)
        {
            var r = new DispenseResult { CvUsedPct = CvFor(baseCvPct, portionG), Doses = new float[Mathf.Max(1, count)] };
            var rng = new XorShift(seed ^ 0x64737065);
            float sum = 0f, sq = 0f, worst = 0f;
            for (int i = 0; i < r.Doses.Length; i++)
            {
                // 正規分布の乱数（Box–Muller）
                float u1 = Mathf.Max(1e-6f, rng.NextFloat()), u2 = rng.NextFloat();
                float z = Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
                float d = Mathf.Max(0f, portionG * (1f + r.CvUsedPct / 100f * z));
                r.Doses[i] = d;
                sum += d; sq += d * d;
                worst = Mathf.Max(worst, Mathf.Abs(d - portionG) / Mathf.Max(1e-3f, portionG) * 100f);
            }
            int n = r.Doses.Length;
            float mean = sum / n, var = Mathf.Max(0f, sq / n - mean * mean);
            r.CvPct = mean > 1e-4f ? Mathf.Sqrt(var) / mean * 100f : 0f;
            r.WorstPct = worst;
            if (hopperLiters > 0f)
            {
                r.Servings = hopperLiters * Coef3.V("bulkKgPerL") * 1000f / Mathf.Max(0.1f, portionG);
                r.Days = r.Servings / Mathf.Max(1f, timesPerDay);
            }
            else { r.Servings = -1f; r.Days = -1f; }
            return r;
        }
    }

    // ================= もむ・ほぐす massage =================

    public struct MassageResult
    {
        /// <summary>当たる面積（m²）・当たる強さ（kPa）・痛みの目安との比。</summary>
        public float ContactM2, KPa, PainRatio;
        public float PowerW;
    }

    /// <summary>当たる強さ = 押す力 ÷ (π/4 × (玉の直径 × 割合)²)。痛みを感じ始める圧力と比べる。電力 = 押す力 × 玉の動く速さ ÷ 効率。</summary>
    public static class MassageModel
    {
        public static MassageResult Evaluate(float pressN, float ballDiameterM)
        {
            float d = Mathf.Max(0.005f, ballDiameterM) * Coef3.V("massageContactRatio");
            var r = new MassageResult { ContactM2 = Mathf.PI * 0.25f * d * d };
            r.KPa = Mathf.Max(0f, pressN) / r.ContactM2 / 1000f;
            r.PainRatio = r.KPa / Coef3.V("painPressureKPa");
            r.PowerW = Mathf.Max(0f, pressN) * Coef3.V("kneadSpeedMs") / Coef3.V("liftEfficiency");
            return r;
        }

        /// <summary>玉の直径（m）：いちばん小さい寸法。</summary>
        public static float BallDiameter(PartSpec ball) =>
            ball == null ? 0.04f : Mathf.Min(Mathf.Abs(ball.Scale.x), Mathf.Min(Mathf.Abs(ball.Scale.y), Mathf.Abs(ball.Scale.z)));
    }

    // ================= 体を支える support_body =================

    public struct SeatResult
    {
        /// <summary>座面が支えられる重さ（kg）と、どの部品で支えたか・品番の耐荷重か。</summary>
        public float LoadKg;
        public string By;
        public bool Rated;
        /// <summary>もたれても倒れない余裕（戻す力のモーメント ÷ 倒す力のモーメント）。床に置く発明で背もたれがあるときだけ。</summary>
        public float? BackTipRatio;
        public float LeanN, LeanHeightM;
    }

    /// <summary>
    /// 座面を、長い辺の両端で支えた板とみなす：曲げで支えられる力 P = 2 σ b t² ÷ (3 L)（σ = 素材の強さ ÷ 安全率、b：短い辺、t：厚み、L：長い辺）。
    /// 座るときの勢いの倍率で割って、支えられる重さにする。品番の耐荷重があればその値。すぐ下に板・骨組みがあれば、強い方で支える。
    /// もたれる力 = 体重 × g × 割合 を背もたれの高さに後ろ向きにかけ、人と発明の重心の、後ろの接地からの前後の距離で戻す力と比べる。
    /// </summary>
    public static class SeatModel
    {
        /// <summary>素材の強さ（降伏応力、MPa）の代表値：ABS 樹脂 40、アルミ合金 150、一般構造用鋼 245。布・発泡材は板として支えない。</summary>
        public static float YieldMPa(string material)
        {
            switch (material)
            {
                case "aluminum": return 150f;
                case "steel": return 245f;
                case "glass": return 30f;
                case "rubber": return 5f;
                case "fabric": return 2f;
                case "foam": return 0.2f;
                default: return 40f;
            }
        }

        /// <summary>板として支えられる重さ（kg）。</summary>
        public static float PlateKg(PartSpec p)
        {
            float x = Mathf.Abs(p.Scale.x), y = Mathf.Abs(p.Scale.y), z = Mathf.Abs(p.Scale.z);
            float span = Mathf.Max(x, z), b = Mathf.Min(x, z), t = y;
            float sigma = YieldMPa(p.MaterialOrDefault) * 1e6f / Coef3.V("seatSafetyFactor");
            float n = 2f * sigma * b * t * t / (3f * Mathf.Max(0.01f, span));
            return n / (RealityModel.Gravity * Coef3.V("seatDynamicFactor"));
        }

        static readonly string[] Supports = { "panel", "frame", "body", "container", "seat" };

        public static SeatResult Evaluate(InventionDna dna, PartSpec seat, float userKg)
        {
            var r = new SeatResult();
            if (seat == null) return r;
            float? rated = seat.ModelInfo?.Spec("loadKg");
            if (rated.HasValue && rated.Value > 0f) { r.LoadKg = rated.Value; r.By = Name(seat); r.Rated = true; }
            else { r.LoadKg = PlateKg(seat); r.By = Name(seat); }
            // すぐ下（2 cm 以内）で重なる板・骨組み
            var hs = LayoutFixer.Half(seat);
            float bottom = seat.Position.y - hs.y;
            foreach (var p in dna.Parts)
            {
                if (p == seat || !Supports.Contains(p.Type)) continue;
                var h = LayoutFixer.Half(p);
                float top = p.Position.y + h.y;
                if (top > bottom + 0.005f || top < bottom - 0.02f) continue;
                bool overlap = Mathf.Abs(p.Position.x - seat.Position.x) < h.x + hs.x && Mathf.Abs(p.Position.z - seat.Position.z) < h.z + hs.z;
                if (!overlap) continue;
                float kg = PlateKg(p);
                if (kg > r.LoadKg) { r.LoadKg = kg; r.By = Name(p); r.Rated = false; }
            }

            // もたれても倒れないか（床に置く発明で、背もたれがあるとき）
            var back = dna.Parts.FirstOrDefault(p => p.Type == "backrest");
            if (back != null && StabilityModel.Applies(dna))
            {
                var st = StabilityModel.Evaluate(dna);
                if (st.Valid)
                {
                    float m = st.TotalKg + Mathf.Max(0f, userKg);
                    float cz = (st.Center.z * st.TotalKg + seat.Position.z * Mathf.Max(0f, userKg)) / Mathf.Max(1e-3f, m);
                    r.LeanN = Coef3.V("leanBackFactor") * Mathf.Max(0f, userKg) * RealityModel.Gravity;
                    r.LeanHeightM = Mathf.Max(0.01f, back.Position.y - st.Floor);
                    float restore = m * RealityModel.Gravity * (cz - st.MinZ);
                    r.BackTipRatio = restore <= 0f ? 0f : restore / Mathf.Max(1e-3f, r.LeanN * r.LeanHeightM);
                }
            }
            return r;
        }

        static string Name(PartSpec p) => p.ModelInfo?.LabelJa ?? LabCatalog.Part(p.Type)?.LabelJa ?? p.Type;
    }

    // ================= 第1弾の★の部品：プロジェクター =================

    /// <summary>
    /// 壁に幅 W（横 16：縦 9）で映す。映った絵の明るさ = 光束 × 壁の反射率 ÷ (π × 面積)。周りの光も壁で同じ割合で返るので、
    /// コントラスト比 = (絵の明るさ ＋ 周りの明るさ) ÷ 周りの明るさ。電力 = 光束 ÷ 光の効率。
    /// </summary>
    public static class ProjectorModel
    {
        public static float ImageAreaM2 => Coef3.V("projectorImageWidthM") * Coef3.V("projectorImageWidthM") * 9f / 16f;

        public static ScreenResult Evaluate(float charHeightMm, float lumens, float ambientLx)
        {
            float refl = Coef3.V("wallReflectance");
            float nits = Mathf.Max(0f, lumens) * refl / (Mathf.PI * ImageAreaM2);
            float lr = Mathf.Max(0f, ambientLx) * refl / Mathf.PI;
            var r = new ScreenResult { Contrast = lr < 1e-3f ? 1000f : Mathf.Min(1000f, (nits + lr) / lr) };
            float ang = Coef3.V("readArcmin") / 60f * Mathf.Deg2Rad;
            r.ReadableM = r.Contrast >= Coef3.V("minContrast") ? Mathf.Max(0f, charHeightMm) / 1000f / Mathf.Tan(ang) : 0f;
            r.PowerW = Mathf.Max(0f, lumens) / Coef3.V("projectorLmPerW");
            return r;
        }

        public static float Lumens(PartSpec projector) => projector?.ModelInfo?.Spec("lumens") ?? Coef3.V("projectorDefaultLm");

        public static float Nits(float lumens) => Mathf.Max(0f, lumens) * Coef3.V("wallReflectance") / (Mathf.PI * ImageAreaM2);
    }
}
