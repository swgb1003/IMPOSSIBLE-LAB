using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 機能 第1弾の追加（2026-12-01、いまある部品だけで作れる機能）：水を出す・風を送る・画面に出す・スマホに知らせる・道案内・音声を流す。
    // くっつく・開け閉めは、取り付けと風の実験（CheckModels.Strength）と、近づいて離れる実験（OpenCloseBlock）で計算する。
    // 式と仮定は docs/blocks.md 15章、係数は BlockCoefficients。どれも乱数を使わない（道案内の GPS のずれはシードで決める）。
    // ゲーム・教育向けの簡易モデルで、現実の性能や安全性の予測ではない。

    // ================= 水を出す spray_water =================

    public struct SprayResult
    {
        /// <summary>ノズルを出る水の速さ（m/s）と、届く距離（m、いちばん遠い所・いちばん近い所）。</summary>
        public float ExitSpeed, ReachM, NearM;
        /// <summary>水がかかる床の面積（m²）と、そこへ降る水の量（mm/時）。</summary>
        public float AreaM2, RateMmH;
        /// <summary>花壇（長方形）のうち水がかかる割合。花壇がなければ 0。</summary>
        public float CoverRatio;
        public float PowerW;
    }

    /// <summary>
    /// ノズルから出る水：速さ v = Cv √(2P/ρ)。届く距離は、高さ h から角度 θ で投げた放物線の距離に、空気抵抗と水の粒の分かれで減る割合をかける。
    /// 広がり（全角 φ）の水は、θ ± φ/2 の距離のあいだの扇形（横にも φ）に一様に降る。電力 = 圧力 × 流量 ÷ ポンプの効率。
    /// </summary>
    public static class SprayModel
    {
        public const float WaterDensity = 1000f;

        public static float ExitSpeed(float pressureKPa) => BlockCoefficients.V("nozzleCv") * Mathf.Sqrt(2f * Mathf.Max(0f, pressureKPa) * 1000f / WaterDensity);

        /// <summary>高さ h（m）から、速さ v・上向きの角度 deg で出た水が床に落ちるまでの水平の距離（空気抵抗なし）。</summary>
        public static float Ballistic(float v, float deg, float h)
        {
            float g = RealityModel.Gravity, a = Mathf.Clamp(deg, -89f, 89f) * Mathf.Deg2Rad;
            float vx = v * Mathf.Cos(a), vy = v * Mathf.Sin(a);
            float t = (vy + Mathf.Sqrt(vy * vy + 2f * g * Mathf.Max(0f, h))) / g;
            return vx * t;
        }

        /// <summary>空気抵抗と水の粒の分かれで届く距離が減る割合。広がるほど粒が細かくなり、さらに減る。</summary>
        public static float ReachFactor(float sprayDeg) => BlockCoefficients.V("sprayReachFactor") * (1f - 0.6f * Mathf.Clamp(sprayDeg, 0f, 120f) / 120f);

        /// <param name="rotating">回るスプリンクラー：水は前の扇形ではなく、まわり 360° の輪に降る（上下の広がりは sprayDeg）。</param>
        public static SprayResult Evaluate(float flowLpm, float pressureKPa, float sprayDeg, float aimDeg, float heightM, Rect? bed = null, bool rotating = false)
        {
            var r = new SprayResult { ExitSpeed = ExitSpeed(pressureKPa) };
            float k = ReachFactor(sprayDeg), half = Mathf.Clamp(sprayDeg, 0f, 120f) * 0.5f;
            // 広がりの中の向き（9 本）で、いちばん遠い・いちばん近い落ちる所
            float far = 0f, near = float.MaxValue;
            for (int i = 0; i <= 8; i++)
            {
                float d = Ballistic(r.ExitSpeed, aimDeg - half + 2f * half * i / 8f, heightM);
                far = Mathf.Max(far, d); near = Mathf.Min(near, d);
            }
            r.ReachM = Mathf.Max(0f, far * k);
            r.NearM = Mathf.Clamp(near * k, 0f, r.ReachM);
            // 一筋の水（広がり 5° 未満）は、幅 5° の細い扇形とみなす
            float width = rotating ? 360f : Mathf.Max(5f, Mathf.Clamp(sprayDeg, 0f, 120f));
            r.AreaM2 = Mathf.PI * (r.ReachM * r.ReachM - r.NearM * r.NearM) * width / 360f;
            if (r.ReachM - r.NearM < 0.05f) r.AreaM2 = Mathf.Max(r.AreaM2, 0.05f * r.ReachM * width * Mathf.Deg2Rad);
            float lph = Mathf.Max(0f, flowLpm) * 60f;
            r.RateMmH = r.AreaM2 > 1e-6f ? lph / r.AreaM2 : 0f;
            if (bed.HasValue) r.CoverRatio = Cover(bed.Value, r.NearM, r.ReachM, width);
            float q = Mathf.Max(0f, flowLpm) / 60000f;
            r.PowerW = Mathf.Max(0f, pressureKPa) * 1000f * q / BlockCoefficients.V("pumpEfficiency");
            return r;
        }

        /// <summary>花壇（x：横、y：前後。前は +z）のうち、扇形（前向き、半径 near〜far、全角 width）に入る点の割合（20 × 20 点）。</summary>
        public static float Cover(Rect bed, float near, float far, float widthDeg)
        {
            const int N = 20;
            int hit = 0;
            float cosHalf = Mathf.Cos(Mathf.Clamp(widthDeg, 0f, 359f) * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    float x = bed.xMin + bed.width * (i + 0.5f) / N, z = bed.yMin + bed.height * (j + 0.5f) / N;
                    float d = Mathf.Sqrt(x * x + z * z);
                    if (d < near - 1e-4f || d > far + 1e-4f || d < 1e-4f) continue;
                    if (z / d >= cosHalf - 1e-6f) hit++;
                }
            return (float)hit / (N * N);
        }

        /// <summary>タンクの水で出し続けられる時間（分）。タンクの容積（L）× 入れる割合 ÷ 流量。</summary>
        public static float TankMinutes(float tankLiters, float flowLpm) => flowLpm > 1e-6f ? tankLiters * BlockCoefficients.V("tankFill") / flowLpm : 0f;
    }

    // ================= 風を送る blow_air =================

    public struct BreezeResult
    {
        /// <summary>相手の位置の風速と、風を感じる速さの風が届く距離（m/s・m）。</summary>
        public float SpeedAtTarget, FeelReachM;
        public float PowerW;
    }

    /// <summary>
    /// 丸い吹き出し口（直径 D）からの風：口から K·D までは吹き出しの速さのまま、その先は u(x) = u0 · K·D ÷ x で弱まる（円形の自由噴流）。
    /// 電力 = ½ ρ A u0³ ÷ ファンの効率。
    /// </summary>
    public static class BreezeModel
    {
        public const float AirDensity = 1.2f;

        public static float SpeedAt(float u0, float diameterM, float distanceM)
        {
            float core = BlockCoefficients.V("jetDecayK") * Mathf.Max(0.005f, diameterM);
            return distanceM <= core ? u0 : u0 * core / distanceM;
        }

        public static BreezeResult Evaluate(float u0, float diameterM, float targetM)
        {
            var r = new BreezeResult { SpeedAtTarget = SpeedAt(u0, diameterM, Mathf.Max(0f, targetM)) };
            float feel = BlockCoefficients.V("breezeFeelMs"), core = BlockCoefficients.V("jetDecayK") * Mathf.Max(0.005f, diameterM);
            r.FeelReachM = u0 < feel ? 0f : u0 * core / feel;
            float area = Mathf.PI * diameterM * diameterM * 0.25f;
            r.PowerW = 0.5f * AirDensity * area * u0 * u0 * u0 / BlockCoefficients.V("fanEfficiency");
            return r;
        }
    }

    // ================= 画面に出す show_display =================

    public struct ScreenResult
    {
        /// <summary>文字が読める距離（m。周りが明るすぎてコントラストが足りなければ 0）と、周りの明るさでのコントラスト比。</summary>
        public float ReadableM, Contrast;
        public float PowerW;
    }

    /// <summary>
    /// 読める距離 d = 文字の高さ ÷ tan(読める見込み角)。周りの光が画面に映る明るさ Lr = 照度 × 反射率 ÷ π、
    /// コントラスト比 = (画面の明るさ + Lr) ÷ Lr が読める比より小さければ読めない。電力 = 画面の面積 × 明るさ × 係数。
    /// </summary>
    public static class ScreenModel
    {
        public static float Contrast(float nits, float ambientLx)
        {
            float lr = Mathf.Max(0f, ambientLx) * BlockCoefficients.V("screenReflectance") / Mathf.PI;
            return lr < 1e-3f ? 1000f : Mathf.Min(1000f, (Mathf.Max(0f, nits) + lr) / lr);
        }

        public static ScreenResult Evaluate(float charHeightMm, float nits, float ambientLx, float screenAreaM2)
        {
            var r = new ScreenResult { Contrast = Contrast(nits, ambientLx) };
            float ang = BlockCoefficients.V("readArcmin") / 60f * Mathf.Deg2Rad;
            r.ReadableM = r.Contrast >= BlockCoefficients.V("minContrast") ? Mathf.Max(0f, charHeightMm) / 1000f / Mathf.Tan(ang) : 0f;
            r.PowerW = Mathf.Max(0f, screenAreaM2) * Mathf.Max(0f, nits) * BlockCoefficients.V("displayWPerNitM2");
            return r;
        }
    }

    // ================= 音声を流す play_audio =================

    /// <summary>声が聞き取れる距離：1 m で L dB の声が距離の逆二乗で弱まり（L − 20 log10 r）、周りの騒音より speechSnrDb 大きい所まで。</summary>
    public static class VoiceModel
    {
        public static float ClearRangeM(float loudnessDbAt1m, float ambientDb)
        {
            if (loudnessDbAt1m <= 0f) return 0f;
            return Mathf.Min(AlertModel.MaxRangeM, Mathf.Pow(10f, (loudnessDbAt1m - ambientDb - BlockCoefficients.V("speechSnrDb")) / 20f));
        }

        /// <summary>電力（話している間）：音響出力 4π × 10^-12 × 10^(L/10) ÷ スピーカーの変換効率（通知の音と同じ式）。</summary>
        public static float PowerW(float loudnessDbAt1m) =>
            loudnessDbAt1m > 0f ? 4f * Mathf.PI * 1e-12f * Mathf.Pow(10f, loudnessDbAt1m / 10f) / BlockCoefficients.V("speakerEfficiency") : 0f;
    }

    // ================= スマホに知らせる notify_phone =================

    public struct RadioResult
    {
        /// <summary>電波が届く距離（m、壁を含む）。</summary>
        public float RangeM;
        /// <summary>スマホの位置での電波の強さと、受信に要る強さとの差（dB。0 以上なら届く）。</summary>
        public float MarginDb;
        public float PowerW;
    }

    /// <summary>
    /// 対数距離のモデル：弱まり PL(d) = PL(1 m) + 10 n log10(d) ＋ 壁の数 × 壁1枚の弱まり。
    /// 届く距離は、送信の強さ − 弱まり が スマホの受信感度 ＋ 余裕 になる距離。電力 = 待ち受け ＋ 送信の電力 × 送っている時間の割合。
    /// </summary>
    public static class RadioModel
    {
        public static float Need => BlockCoefficients.V("radioSensitivityDbm") + BlockCoefficients.V("radioMarginDb");

        /// <summary>壁のない見通しのよい場所で届く距離（m）。品番の届く距離（ratedRangeM）があれば、大きい方。</summary>
        public static float OpenRangeM(float txDbm, float? ratedRangeM = null)
        {
            float budget = txDbm - Need - BlockCoefficients.V("radioPathLoss1mDb");
            float m = Mathf.Pow(10f, budget / (10f * BlockCoefficients.V("radioPathExp")));
            return Mathf.Min(AlertModel.MaxRangeM, Mathf.Max(m, ratedRangeM ?? 0f));
        }

        public static RadioResult Evaluate(float txDbm, float sendPerHour, float distanceM, int walls, float? ratedRangeM = null)
        {
            float n = BlockCoefficients.V("radioPathExp"), wall = BlockCoefficients.V("wallLossDb") * Mathf.Max(0, walls);
            var r = new RadioResult();
            // 壁は届く距離を 10^(−壁の弱まり ÷ 10n) 倍にする。余裕 = 10 n log10(届く距離 ÷ スマホまでの距離)
            r.RangeM = OpenRangeM(txDbm, ratedRangeM) * Mathf.Pow(10f, -wall / (10f * n));
            r.MarginDb = 10f * n * Mathf.Log10(Mathf.Max(1e-3f, r.RangeM) / Mathf.Max(1f, distanceM));
            float txW = Mathf.Pow(10f, txDbm / 10f) / 1000f / BlockCoefficients.V("radioTxEfficiency");
            float duty = Mathf.Clamp01(Mathf.Max(0f, sendPerHour) * BlockCoefficients.V("radioMsgSec") / 3600f);
            r.PowerW = BlockCoefficients.V("radioIdleW") + txW * duty;
            return r;
        }
    }

    // ================= 部品の形から読む値 =================

    /// <summary>機能の計算に使う、部品の大きさから決まる値。</summary>
    public static class BlockParts
    {
        static float[] Sorted(PartSpec p)
        {
            var a = new[] { Mathf.Abs(p.Scale.x), Mathf.Abs(p.Scale.y), Mathf.Abs(p.Scale.z) };
            System.Array.Sort(a);
            return a;
        }

        /// <summary>吹き出し口の直径（m）：いちばん薄い向きを軸とみなし、残りの2つの小さい方。</summary>
        public static float FaceDiameter(PartSpec p) => Mathf.Max(0.005f, Sorted(p)[1]);

        /// <summary>画面の面積（m²）：大きい2つの寸法の積の 8 割（縁を除く）。</summary>
        public static float FaceArea(PartSpec p) { var a = Sorted(p); return a[1] * a[2] * 0.8f; }

        /// <summary>タンクの容積（L）：品番の容積（大きさの違いは体積の比）、なければ形の体積。</summary>
        public static float TankLiters(PartSpec p)
        {
            var m = p.ModelInfo;
            float? v = m?.Spec("volumeL");
            if (v.HasValue && v.Value > 0f) return v.Value * PartModels.SizeRatio(p, m);
            var s = new Vector3(Mathf.Abs(p.Scale.x), Mathf.Abs(p.Scale.y), Mathf.Abs(p.Scale.z));
            float m3 = p.ShapeOrDefault == "cylinder" ? Mathf.PI * 0.25f * s.x * s.z * s.y
                     : p.ShapeOrDefault == "sphere" ? Mathf.PI / 6f * s.x * s.y * s.z
                     : s.x * s.y * s.z;
            return m3 * 1000f;
        }

        /// <summary>
        /// 位置のずれ（m）：GPS の品番のセンサーがあれば GPS のずれ、無線があればスマホの GPS を使うとして同じずれ。どちらもなければ −1（位置が分からない）。
        /// </summary>
        public static float GpsErrorM(InventionDna dna, out string by)
        {
            if (dna.Parts.Any(p => p.Type == "sensor" && p.ModelInfo?.Variant == "gps")) { by = "GPS のセンサー"; return BlockCoefficients.V("gpsErrorM"); }
            if (dna.Parts.Any(p => p.Type == "radio")) { by = "無線でつないだスマホの GPS"; return BlockCoefficients.V("gpsErrorM"); }
            by = null;
            return -1f;
        }
    }

    // ================= 道案内 navigate =================

    public struct GuideResult
    {
        public int Turns, Made;
        public float Rate => Turns > 0 ? (float)Made / Turns : 0f;
        /// <summary>振動に気づくか（取り付け位置で気づく強さ以上か）と、気づく強さ（G）。</summary>
        public bool Felt;
        public float FeelG;
        /// <summary>位置のずれ（m）。GPS がなければ −1。</summary>
        public float GpsErrorM;
        /// <summary>曲がり角ごとの、知らせを受けてから曲がり角までに残った距離（m。負なら通り過ぎた）。</summary>
        public List<float> SlackM;
        public float PowerW;
    }

    /// <summary>
    /// 曲がり角の手前 noticeM で振動して知らせる。位置は GPS のずれ（±e、曲がり角ごとにシードで決める）だけ前後する。
    /// 知らせに気づいてから曲がり始めるまで反応の時間がかかり、その間に歩いた距離より知らせが遅ければ通り過ぎる。
    /// 振動が取り付け位置で気づく強さより弱ければ、どの曲がり角も知らせに気づかない。電力 = 振動の強さ × 係数（振動している間だけ）。
    /// </summary>
    public static class GuideModel
    {
        /// <summary>振動に気づく強さの倍率：手首・手・頭は敏感、腰・背中・足は鈍い。</summary>
        public static float FeelG(string mount)
        {
            float g = BlockCoefficients.V("vibeFeelG");
            switch (mount)
            {
                case "wrist": case "hand": case "head": return g;
                default: return g * BlockCoefficients.V("vibeFeelBodyFactor");
            }
        }

        public static GuideResult Evaluate(float vibrationG, float noticeM, string mount, float gpsErrorM, int turns, float speedMps, int seed)
        {
            var r = new GuideResult { Turns = Mathf.Max(0, turns), FeelG = FeelG(mount), GpsErrorM = gpsErrorM, SlackM = new List<float>() };
            r.Felt = vibrationG >= r.FeelG - 1e-6f;
            float react = BlockCoefficients.V("navReactionSec") * Mathf.Max(0.1f, speedMps);
            var rng = new XorShift(seed ^ 0x6e61);
            for (int i = 0; i < r.Turns; i++)
            {
                float e = gpsErrorM < 0f ? 0f : (rng.NextFloat() * 2f - 1f) * gpsErrorM;
                float slack = noticeM - e - react;
                r.SlackM.Add(slack);
                if (r.Felt && gpsErrorM >= 0f && slack >= 0f) r.Made++;
            }
            r.PowerW = Mathf.Max(0f, vibrationG) * BlockCoefficients.V("vibratorWPerG");
            return r;
        }
    }
}
