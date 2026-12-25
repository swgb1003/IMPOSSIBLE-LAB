using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 機能 第1弾の追加（2026-12-01）を実験計画で動かすブロック。式は Core/Blocks/BlockModels2.cs（docs/blocks.md 15章）。
    // 合否は実験計画の合格条件で決める。ゲーム・教育向けの簡易モデルで、現実の性能の予測ではない。

    static class BlockText
    {
        public static string F(float v, string fmt) => v.ToString(fmt, CultureInfo.InvariantCulture);
        public static string Name(InventionDna dna, string partId)
        {
            var p = dna.FindPart(partId ?? "");
            return p == null ? "部品" : p.ModelInfo?.LabelJa ?? LabCatalog.Part(p.Type)?.LabelJa ?? p.Type;
        }

        /// <summary>機能の対象の部品の高さ（m）。床に置く・設置する発明は部品の位置から、体に付ける発明は取り付け位置の高さ。</summary>
        public static float Height(InventionDna dna, string partId)
        {
            var p = dna.FindPart(partId ?? "");
            if ((dna.Mount == "ground" || dna.Mount == "fixed") && p != null) return Mathf.Max(0.05f, p.Position.y);
            return BodyGeometry.MountHeight(dna.Mount);
        }
    }

    /// <summary>水を出す：水が届く距離・花壇に水がかかる割合（花壇があるとき）・タンク1杯で出せる時間（タンクがあるとき）。</summary>
    public sealed class SprayBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("spray_water");
            float flow = dna.GetParameter("spray_water", "flowLpm", 2f), kpa = dna.GetParameter("spray_water", "pressureKPa", 150f);
            float spray = dna.GetParameter("spray_water", "sprayDeg", 30f), aim = dna.GetParameter("spray_water", "aimDeg", 20f);
            float h = BlockText.Height(dna, b?.TargetPart);
            Rect? bed = null;
            if (plan.Has("garden"))
            {
                float d = plan.Get("garden", "distanceM"), w = plan.Get("garden", "widthM"), dep = plan.Get("garden", "depthM");
                bed = new Rect(-w * 0.5f, d - dep * 0.5f, w, dep);
            }
            bool rotating = dna.FindPart(b?.TargetPart ?? "")?.Type == "sprinkler";
            var r = SprayModel.Evaluate(flow, kpa, spray, aim, h, bed, rotating);
            ctx.AddMetric("waterReachM", r.ReachM);
            ctx.AddMetric("waterRateMmH", r.RateMmH);
            if (bed.HasValue) ctx.AddMetric("gardenCoverRatio", r.CoverRatio);
            if (!EnergyModel.TapWater(dna, b)) ctx.BlockPowerW += r.PowerW;
            res.Assumptions.Add($"水を出す：高さ {BlockText.F(h, "0.00")} m から、圧力 {BlockText.F(kpa, "0")} kPa → 水の速さ {BlockText.F(r.ExitSpeed, "0.0")} m/s。上向き {BlockText.F(aim, "0")}°・広がり {BlockText.F(spray, "0")}° で、前の {BlockText.F(r.NearM, "0.0")}〜{BlockText.F(r.ReachM, "0.0")} m に降る");
            res.Assumptions.Add($"届く距離は、空気抵抗のない放物線の距離 × {BlockText.F(SprayModel.ReachFactor(spray), "0.00")}（空気抵抗と水の粒の分かれ。広がるほど減る）。流量 {BlockText.F(flow, "0.0#")} L/分 が{(rotating ? "スプリンクラーが回って、まわり 360° の輪" : "扇形")}に一様に降る");
            if (bed.HasValue)
                res.Assumptions.Add($"花壇：前 {BlockText.F(plan.Get("garden", "distanceM"), "0.0")} m に幅 {BlockText.F(bed.Value.width, "0.0")} m・奥行き {BlockText.F(bed.Value.height, "0.0")} m。20 × 20 の点のうち水が降る点の割合");
            var tank = dna.Parts.FirstOrDefault(p => p.Type == "tank");
            if (tank != null)
            {
                float liters = BlockParts.TankLiters(tank);
                ctx.AddMetric("tankMinutes", SprayModel.TankMinutes(liters, flow));
                res.Assumptions.Add($"タンク {BlockText.F(liters, "0.0#")} L の {BlockText.F(BlockCoefficients.V("tankFill") * 100f, "0")}% に水を入れ、流量 {BlockText.F(flow, "0.0#")} L/分 で出す");
            }
            if (!dna.Parts.Any(p => p.Type == "pump") && b != null && dna.FindPart(b.TargetPart)?.Type != "pump")
                res.Limits.Add("ポンプがないため、水道や高い所のタンクから水の圧力をもらう前提");
            res.Limits.Add("風で流される分、水の粒の大きさのばらつき、地面にしみ込む速さは扱わない");
        }
    }

    /// <summary>風を送る：相手の位置の風速（相手があるとき）と、風を感じる風が届く距離。</summary>
    public sealed class BreezeBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("blow_air");
            var fan = dna.FindPart(b?.TargetPart ?? "");
            float u0 = dna.GetParameter("blow_air", "airSpeed", 4f);
            float dia = fan != null ? BlockParts.FaceDiameter(fan) : 0.08f;
            float dist = plan.Has("breeze") ? plan.Get("breeze", "distanceM") : 1f;
            float power = BreezeModel.Evaluate(u0, dia, dist).PowerW;
            // ダクト（2026-12-01）：吹き出し口がダクトの長さだけ相手に近づき、口はダクトの太さになる。中の摩擦で風速は少し下がる
            var duct = dna.Parts.FirstOrDefault(p => p.Type == "duct");
            float ductLen = 0f;
            if (duct != null)
            {
                ductLen = Mathf.Max(Mathf.Abs(duct.Scale.x), Mathf.Max(Mathf.Abs(duct.Scale.y), Mathf.Abs(duct.Scale.z)));
                u0 *= BlockCoefficients.V("ductSpeedFactor");
                dia = BlockParts.FaceDiameter(duct);
            }
            var r = BreezeModel.Evaluate(u0, dia, Mathf.Max(0f, dist - ductLen));
            if (plan.Has("breeze")) ctx.AddMetric("breezeAtTargetMs", r.SpeedAtTarget);
            ctx.AddMetric("breezeReachM", r.FeelReachM + ductLen);
            ctx.BlockPowerW += EnergyModel.AirBehaviorWatts(dna, b, power); // ファンがあれば、回す回転と式の大きい方（D-94）
            if (duct != null)
                res.Assumptions.Add($"ダクト（長さ {BlockText.F(ductLen, "0.00")} m・直径 {BlockText.F(dia * 100f, "0.#")} cm）を通すので、吹き出し口は相手に {BlockText.F(ductLen, "0.00")} m 近く、風速は {BlockText.F(BlockCoefficients.V("ductSpeedFactor") * 100f, "0")}% になる");
            float core = BlockCoefficients.V("jetDecayK") * dia;
            res.Assumptions.Add($"風を送る：直径 {BlockText.F(dia * 100f, "0.#")} cm の吹き出し口から {BlockText.F(u0, "0.0")} m/s。口から {BlockText.F(core, "0.00")} m（{BlockText.F(BlockCoefficients.V("jetDecayK"), "0.#")} × 直径）の先は、距離に反比例して弱まる");
            if (plan.Has("breeze"))
                res.Assumptions.Add($"{BlockText.F(dist, "0.0")} m 先の相手に当たる風速 {BlockText.F(r.SpeedAtTarget, "0.0")} m/s。風を感じる目安は {BlockText.F(BlockCoefficients.V("breezeFeelMs"), "0.0")} m/s");
            res.Limits.Add("吹き出し口が相手の方を向いている計算。周りの風・壁で跳ね返る風・首を振る動きは扱わない");
        }
    }

    /// <summary>画面に出す：文字が読める距離・見る人の位置で読めるか・周りの明るさでのコントラスト比。</summary>
    public sealed class ScreenBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("show_display");
            var disp = dna.FindPart(b?.TargetPart ?? "");
            float ch = dna.GetParameter("show_display", "charHeightMm", 20f), nits = dna.GetParameter("show_display", "brightnessNits", 400f);
            float lux = plan.Has("viewer") ? plan.Get("viewer", "lux") : BlockPlacement.DaylightLux;
            float area = disp != null ? BlockParts.FaceArea(disp) : 0.003f;
            bool proj = disp?.Type == "projector";
            float lm = ProjectorModel.Lumens(disp);
            var r = proj ? ProjectorModel.Evaluate(ch, lm, lux) : ScreenModel.Evaluate(ch, nits, lux, area);
            ctx.AddMetric("readableM", r.ReadableM);
            if (plan.Has("viewer"))
            {
                float d = plan.Get("viewer", "distanceM");
                ctx.AddMetric("readMarginM", r.ReadableM - d);
                ctx.AddMetric("screenContrast", r.Contrast);
                res.Assumptions.Add($"見る人は {BlockText.F(d, "0.0")} m 先。周りの明るさ {BlockText.F(lux, "0")} lx");
            }
            ctx.BlockPowerW += r.PowerW;
            res.Assumptions.Add($"画面に出す：高さ {BlockText.F(ch, "0")} mm の文字は、見込む角度 {BlockText.F(BlockCoefficients.V("readArcmin"), "0")} 分になる {BlockText.F(ch / 1000f / Mathf.Tan(BlockCoefficients.V("readArcmin") / 60f * Mathf.Deg2Rad), "0.0")} m 先まで読める");
            if (proj)
                res.Assumptions.Add($"プロジェクター：{BlockText.F(lm, "0")} lm を白い壁に幅 {BlockText.F(BlockCoefficients.V("projectorImageWidthM"), "0.0")} m で映す → 絵の明るさ {BlockText.F(ProjectorModel.Nits(lm), "0")} cd/m²（壁の反射率 {BlockText.F(BlockCoefficients.V("wallReflectance"), "0.00")}）。周りの光も壁で同じだけ返るので、コントラスト比 {BlockText.F(r.Contrast, "0.0")}（{BlockText.F(BlockCoefficients.V("minContrast"), "0")} 以上で読める）。画面の明るさの値は使わない");
            else
                res.Assumptions.Add($"周りの光が画面に映る明るさ = 照度 × 反射率 {BlockText.F(BlockCoefficients.V("screenReflectance"), "0.00")} ÷ π。{BlockText.F(nits, "0")} cd/m² の画面とのコントラスト比 {BlockText.F(r.Contrast, "0.0")}（{BlockText.F(BlockCoefficients.V("minContrast"), "0")} 以上で読める）");
            if (r.ReadableM <= 0f) res.Limits.Add(proj ? "周りが明るすぎて、映した文字が見えない。部屋を暗くするか、明るいプロジェクターにする" : "周りが明るすぎて、画面の文字が見えない。画面を明るくするか、日よけで影を作る");
            res.Limits.Add("画面を見る角度、文字の太さ・色、見る人の視力の違いは扱わない");
        }
    }

    /// <summary>スマホに知らせる：電波が届く距離と、スマホの場所での電波の余裕。</summary>
    public sealed class PhoneBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            var b = dna.FindBehavior("notify_phone");
            var radio = dna.FindPart(b?.TargetPart ?? "");
            float tx = dna.GetParameter("notify_phone", "txPowerDbm", 0f), per = dna.GetParameter("notify_phone", "sendPerHour", 60f);
            float d = plan.Get("phone", "distanceM");
            int walls = Mathf.RoundToInt(plan.Get("phone", "walls"));
            float? rated = radio?.ModelInfo?.Spec("rangeM");
            var r = RadioModel.Evaluate(tx, per, d, walls, rated);
            ctx.AddMetric("phoneRangeM", r.RangeM);
            ctx.AddMetric("phoneMarginDb", r.MarginDb);
            ctx.BlockPowerW += r.PowerW;
            res.Assumptions.Add($"スマホに知らせる：{BlockText.F(tx, "0")} dBm の電波。1 m で {BlockText.F(BlockCoefficients.V("radioPathLoss1mDb"), "0")} dB 弱まり、距離が 10 倍で {BlockText.F(10f * BlockCoefficients.V("radioPathExp"), "0")} dB 弱まる。壁1枚で {BlockText.F(BlockCoefficients.V("wallLossDb"), "0")} dB");
            res.Assumptions.Add($"スマホの受信感度 {BlockText.F(BlockCoefficients.V("radioSensitivityDbm"), "0")} dBm に、揺らぎの余裕 {BlockText.F(BlockCoefficients.V("radioMarginDb"), "0")} dB を足した強さまで届く。{(rated.HasValue ? $"品番の届く距離 {BlockText.F(rated.Value, "0")} m も見る。" : "")}{BlockText.F(d, "0")} m 先・壁 {walls} 枚のスマホの場所で、余裕 {BlockText.F(r.MarginDb, "0")} dB");
            res.Limits.Add("電波の反射・混み合い、スマホの向き、通知が届くまでの遅れは扱わない");
        }
    }

    /// <summary>
    /// 開け閉め（近づいて離れる実験）：近づくと開く距離に入ると開き始め、開き切るまでの時間がかかる。
    /// 着いてから開き切るまで待つ時間 = max(0, 開き切るまでの時間 − (近づくと開く距離 − いちばん近づく距離) ÷ 歩く速さ)。手で開けるときは、着いてから開き切るまでの時間。
    /// 再生では、開いている割合（0〜1）を Aux に入れる。
    /// </summary>
    public sealed class OpenCloseBlock : StaticBlockModel
    {
        float _trigger, _openSec, _open;
        bool _manual;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            _trigger = dna.GetParameter("open_close", "triggerM", 1f);
            _openSec = Mathf.Max(0.05f, dna.GetParameter("open_close", "openSec", 1.5f));
            float angle = dna.GetParameter("open_close", "openAngleDeg", 90f);
            float near = plan.Get("approach", "nearM"), speed = Mathf.Max(0.05f, plan.Get("approach", "speed"));
            _manual = _trigger <= 0f || _trigger < near;
            float wait = _manual ? _openSec : Mathf.Max(0f, _openSec - (_trigger - near) / speed);
            ctx.AddMetric("openWaitSec", wait);
            _open = 0f;
            var target = dna.FindPart(dna.FindBehavior("open_close")?.TargetPart ?? "");
            if (!_manual) ctx.BlockPowerW += BlockCoefficients.V("jointMotorPowerW");
            res.Assumptions.Add(_manual
                ? $"開け閉め：{BlockText.Name(dna, target?.Id)}を、着いてから手で {BlockText.F(angle, "0")}° 開ける。開き切るまで {BlockText.F(_openSec, "0.0")} 秒"
                : $"開け閉め：{BlockText.F(_trigger, "0.0")} m まで近づくと{BlockText.Name(dna, target?.Id)}が開き始め、{BlockText.F(_openSec, "0.0")} 秒で {BlockText.F(angle, "0")}° 開く。{BlockText.F(speed, "0.0")} m/s で歩くと、着くまで {BlockText.F((_trigger - near) / speed, "0.0")} 秒");
            if (_trigger > 0f && _trigger < near) res.Limits.Add($"近づくと開く距離 {BlockText.F(_trigger, "0.0")} m が、いちばん近づく距離 {BlockText.F(near, "0.0")} m より短く、自動では開かない");
            res.Limits.Add("開け閉めの力が足りるか、はさまれる力は扱わない（はさまれる力は「安全を確かめる」で見る）");
            ctx.Aux = 0f;
        }

        public override void Step(SimContext ctx)
        {
            if (_manual) { ctx.Aux = 0f; return; }
            bool near = ctx.Leader.y <= _trigger + 1e-4f;
            _open = Mathf.Clamp01(_open + (near ? 1f : -1f) * ScenarioRunner.Dt / _openSec);
            ctx.Aux = _open;
        }
    }
}
