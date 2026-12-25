using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 4週目：機能ブロック第1弾を実験計画で動かすシナリオとモデル。式は Core/Blocks/BlockModels.cs（docs/blocks.md）。
    // 合否は実験計画の合格条件で決める（ScenarioRunner.Judge）。ゲーム・教育向けの簡易モデルで、現実の性能の予測ではない。

    /// <summary>取り付け位置から決める、ブロックの置き場所・向き。</summary>
    public static class BlockPlacement
    {
        /// <summary>日よけ（水平な円板）の中心の高さ。頭：頭上追従の高さ、背中・腰・手首・手：柄や支柱で頭上 2.0 m、空中・設置：その高さ。</summary>
        public static float ShadeCenterHeight(InventionDna dna)
        {
            switch (dna.Mount)
            {
                case "head": return BodyGeometry.Height + dna.GetParameter("follow_head", "heightOffset", 0.35f);
                case "back": case "waist": case "wrist": case "hand": return 2.0f;
                default: return BodyGeometry.MountHeight(dna.Mount);
            }
        }

        /// <summary>センサーの向き（0° = 前方）。背中に付けたものは後ろを見る。</summary>
        public static float SensorHeadingDeg(string mount) => mount == "back" ? 180f : 0f;

        /// <summary>暗さモジュールがないときの周りの明るさ（昼の屋外の目安、lx）。</summary>
        public const float DaylightLux = 10000f;
    }

    // ================= シナリオ =================

    /// <summary>stand（雨なし）：人型モデルがその場に立つ。装置は取り付け位置の高さにある。</summary>
    public sealed class StandScenario : IScenario
    {
        float _max;
        public float MaxTime => _max;
        public void Begin(SimContext ctx)
        {
            _max = ctx.Plan.DurationSec;
            ctx.Run.Layout = new CourseLayout();
            ctx.Device = new Vector3(0f, BodyGeometry.MountHeight(ctx.Dna.Mount), 0f);
            ctx.Result.Assumptions.Add($"身長 {BodyGeometry.Height:0.00} m の人型モデルがその場に立ち、装置は{LabCatalog.Mount(ctx.Dna.Mount)?.LabelJa ?? ctx.Dna.Mount}の高さ {ctx.Device.y:0.00} m に付く");
        }
        public void StepAvatar(SimContext ctx) { }
    }

    /// <summary>sit_still：座って過ごす。過ごす時間（分）を 10 秒に早送りして再生する。</summary>
    public sealed class SitStillScenario : IScenario
    {
        public const float PlaybackSec = 10f;
        public float MaxTime => PlaybackSec;
        public void Begin(SimContext ctx)
        {
            ctx.Run.Layout = new CourseLayout();
            ctx.Device = new Vector3(0f, 0.9f, 0f);
            // もむ機能だけの実験は気温を決めない（2026-12-01、機能 第2弾）
            if (ctx.Plan.Has("temperature"))
                ctx.Result.Assumptions.Add($"人型モデルが気温 {ctx.Plan.Get("temperature", "ambientC"):0} °C の中で座って {ctx.Plan.Get("temperature", "minutes"):0} 分過ごす。{PlaybackSec:0} 秒に早送りして再生");
            else
                ctx.Result.Assumptions.Add($"人型モデルが座って過ごす。{PlaybackSec:0} 秒に早送りして再生");
        }
        public void StepAvatar(SimContext ctx) { }
    }

    /// <summary>drop_test：落とす高さから自由落下させ、床に当たったあと 1 秒見せる。</summary>
    public sealed class DropTestScenario : IScenario
    {
        float _max;
        public float MaxTime => _max;
        public void Begin(SimContext ctx)
        {
            float h = ctx.Plan.Get("drop", "heightM");
            _max = Mathf.Sqrt(2f * h / RealityModel.Gravity) + 1f;
            ctx.Run.Layout = new CourseLayout();
            ctx.Device = new Vector3(0f, h, 0f);
            ctx.Result.Assumptions.Add($"{ctx.Plan.Get("drop", "massKg"):0.0} kg の物を {h:0.00} m から硬い床へまっすぐ落とす。空気抵抗と回転は扱わない");
        }
        public void StepAvatar(SimContext ctx) { }
    }

    /// <summary>lift_task：床の荷物を棚の高さまで持ち上げる。</summary>
    public sealed class LiftTaskScenario : IScenario
    {
        public float MaxTime => 30f;
        public void Begin(SimContext ctx)
        {
            ctx.Run.Layout = new CourseLayout();
            ctx.Device = Vector3.zero;
            ctx.Result.Assumptions.Add($"{ctx.Plan.Get("payload", "kg"):0.0} kg・幅 {ctx.Plan.Get("payload", "sizeM"):0.00} m の荷物を、床から高さ {ctx.Plan.Get("shelf", "heightM"):0.00} m の棚まで持ち上げる");
        }
        public void StepAvatar(SimContext ctx) { }
    }

    // ================= 機能ブロックのモデル =================

    /// <summary>計算を Begin でまとめて行うブロック用の土台。</summary>
    public abstract class StaticBlockModel : IBlockModel
    {
        public abstract void Begin(SimContext ctx);
        public virtual void Step(SimContext ctx) { }
        public virtual void AfterTick(SimContext ctx) { }
        public virtual void AfterFrame(SimContext ctx) { }
        public virtual void End(SimContext ctx) { }
    }

    /// <summary>照明：前方の床の照度。発明の照明が足した分だけを測る（周りの明るさは足さない。足すと、周りを明るくするだけで合格になる。SERVICE_READINESS 127）。</summary>
    public sealed class IlluminateBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna;
            float lm = dna.GetParameter("illuminate", "lumens", 150f), beam = dna.GetParameter("illuminate", "beamAngleDeg", 60f), tilt = dna.GetParameter("illuminate", "tiltDeg", 45f);
            float h = BodyGeometry.MountHeight(dna.Mount), amb = ctx.Plan.Get("darkness", "lux");
            var r = IlluminateModel.Evaluate(lm, beam, tilt, h);
            ctx.AddMetric("footIlluminance", r.AverageLx);
            ctx.AddMetric("illuminanceMin", r.MinLx);
            ctx.BlockPowerW += r.PowerW;
            ctx.Result.Assumptions.Add($"照明：高さ {h:0.00} m から {lm:0} lm・広がり {beam:0}°・下向き {tilt:0}° → 光度 {r.IntensityCd:0} cd。前方 {IlluminateModel.NearM}〜{IlluminateModel.FarM} m の床の平均照度。照明が足した分だけで、周りの明るさ {amb:0.#} lx は含めない");
            if (r.CoveredRatio < 1f) ctx.Result.Limits.Add($"光の円錐に入るのは前方の床の {r.CoveredRatio * 100f:0}% だけ。向きか広がりを見直す");
        }
    }

    /// <summary>日よけ：体が受ける日射と日陰率（日差しモジュールがあるとき）。日よけがなくても日射は測る（比較用）。</summary>
    public sealed class SunShadeBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan;
            float e = plan.Get("sunlight", "elevationDeg"), az = plan.Get("sunlight", "azimuthDeg"), irr = plan.Get("sunlight", "irradiance");
            bool has = dna.FindBehavior("sun_shade") != null;
            float radius = has ? dna.GetParameter("sun_shade", "radius", 0.6f) : 0f, opacity = has ? dna.GetParameter("sun_shade", "opacity", 0.9f) : 0f;
            float hc = BlockPlacement.ShadeCenterHeight(dna);
            var r = SunShadeModel.Evaluate(radius, opacity, new Vector3(0f, hc, 0f), e, az);
            if (has) ctx.AddMetric("shadeRatio", r.ShadeRatio);
            ctx.AddMetric("sunExposureW", irr * r.SunlitArea * (1f - r.ShadeRatio));
            ctx.Result.Assumptions.Add(has
                ? $"日よけ：高さ {hc:0.00} m・半径 {radius:0.00} m・遮光率 {opacity:0.00} の水平な円板。太陽の高さ {e:0}°・方位 {az:0}°の平行光線で、円柱にした体の影を判定"
                : $"日よけの機能なし：太陽の高さ {e:0}°・方位 {az:0}°で体が受ける日射だけを測る");
            ctx.Result.Assumptions.Add($"体が受ける日射 = 日射の強さ {irr:0} W/m² × 日の当たる面積（cos つき）× (1 − 日陰率)");
        }
    }

    /// <summary>検知：周りに置いた対象（シード固定）のうち、検知距離・視野角の中で障害物に遮られないものの割合。</summary>
    public sealed class DetectBlock : StaticBlockModel
    {
        public const float TargetMinR = 1f, TargetMaxR = 12f, ObstacleRadius = 0.3f;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var L = ctx.Run.Layout ?? (ctx.Run.Layout = new CourseLayout());
            float range = dna.GetParameter("detect", "rangeM", 5f), fov = dna.GetParameter("detect", "fovDeg", 90f);
            float heading = BlockPlacement.SensorHeadingDeg(dna.Mount);
            var rng = new XorShift(plan.Seed ^ 0x5151);
            int n = Mathf.RoundToInt(plan.Get("targets", "count"));
            for (int i = 0; i < n; i++)
            {
                float r = Mathf.Lerp(TargetMinR, TargetMaxR, rng.NextFloat()), a = rng.NextFloat() * 2f * Mathf.PI;
                L.Targets.Add(new Vector2(r * Mathf.Sin(a), r * Mathf.Cos(a)));
            }
            int obs = plan.Has("obstacles") ? Mathf.RoundToInt(plan.Get("obstacles", "count")) : 0;
            for (int i = 0; i < obs; i++)
            {
                float r = Mathf.Lerp(1.5f, 6f, rng.NextFloat()), a = rng.NextFloat() * 2f * Mathf.PI;
                L.Obstacles.Add(new Vector3(r * Mathf.Sin(a), r * Mathf.Cos(a), ObstacleRadius));
            }
            var res = DetectModel.Evaluate(Vector2.zero, heading, range, fov, L.Targets, L.Obstacles);
            ctx.AddMetric("detectionRate", res.Rate);
            ctx.BlockPowerW += res.PowerW;
            ctx.Result.Assumptions.Add($"検知：{(heading == 0f ? "前" : "後ろ")}向き・検知距離 {range:0.0} m・視野角 {fov:0}°。対象 {n} 個を {TargetMinR:0}〜{TargetMaxR:0} m の周りに置く{(obs > 0 ? $"。障害物 {obs} 個が視線を遮る" : "")}");
            ctx.Result.Assumptions.Add("検知は距離・視野角・遮りの幾何判定だけ。誤検知・暗さ・反射は扱わない");
        }
    }

    /// <summary>通知：音・光で気づいてもらえる距離（暗さモジュールがなければ昼の屋外）。</summary>
    public sealed class AlertBlock : StaticBlockModel
    {
        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna;
            float db = dna.GetParameter("alert", "loudnessDb", 80f), lm = dna.GetParameter("alert", "lightLumens", 50f), hz = dna.GetParameter("alert", "flashHz", 2f);
            float amb = ctx.Plan.Has("darkness") ? ctx.Plan.Get("darkness", "lux") : BlockPlacement.DaylightLux;
            var r = AlertModel.Evaluate(db, lm, hz, amb);
            ctx.AddMetric("alertRange", r.RangeM);
            ctx.BlockPowerW += r.PowerW;
            ctx.Result.Assumptions.Add($"通知：1 m 先で {db:0} dB の音 → {r.SoundRangeM:0} m、周りの明るさ {amb:0.#} lx の中の {lm:0} lm の光 → {r.LightRangeM:0} m。届く距離は大きい方");
            ctx.Result.Assumptions.Add("音は距離の逆二乗・騒音との差、光は気づく照度で判定。点滅による気づきやすさの違いは扱わない");
        }
    }

    /// <summary>加温・冷却：集中定数の熱モデル（解析解）。再生では早送りした温度の変化を Aux に入れる。</summary>
    public sealed class ThermalBlock : StaticBlockModel
    {
        float _start, _steady, _tau, _scale;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan;
            bool hasHeat = dna.FindBehavior("heat") != null, hasCool = dna.FindBehavior("cool") != null;
            bool cooling = !hasHeat;
            if (hasHeat && hasCool) ctx.Result.Limits.Add("加温と冷却の両方があるため、この版では加温だけで計算する");
            float p = cooling ? dna.GetParameter("cool", "powerW", 10f) : dna.GetParameter("heat", "powerW", 10f);
            float amb = plan.Get("temperature", "ambientC"), target = plan.Get("temperature", "targetDeltaC"), minutes = plan.Get("temperature", "minutes");
            var r = ThermalModel.Evaluate(cooling, p, amb, amb, minutes * 60f, target);
            _start = amb; _steady = r.SteadyC; _tau = BlockCoefficients.V("thermalCapacity") / BlockCoefficients.V("thermalLoss");
            _scale = minutes * 60f / SitStillScenario.PlaybackSec;
            float gain = cooling ? -r.DeltaC : r.DeltaC;
            ctx.AddMetric("temperatureGain", gain);
            ctx.AddMetric("timeToTarget", r.TimeToTargetSec < 0f ? ExperimentCatalog.NotReached : Mathf.Min(ExperimentCatalog.NotReached, r.TimeToTargetSec / 60f));
            ctx.BlockPowerW += p;
            string verb = cooling ? "冷却" : "加温";
            ctx.Result.Assumptions.Add($"{verb}：電力 {p:0} W → 熱 {r.HeatFlowW:+0.0;-0.0} W。装着部の熱容量 {BlockCoefficients.V("thermalCapacity"):0} J/K・熱損失 {BlockCoefficients.V("thermalLoss"):0.0} W/K → 定常で {r.SteadyC - amb:+0.0;-0.0} °C");
            if (r.TimeToTargetSec < 0f) ctx.Result.Limits.Add($"目標の温度変化 {target:0.0} °C に届かない。定常でも {Mathf.Abs(r.SteadyC - amb):0.0} °C");
            else if (r.TimeToTargetSec > minutes * 60f) ctx.Result.Limits.Add($"目標の温度変化に届くのは {r.TimeToTargetSec / 60f:0.0} 分後で、過ごす時間 {minutes:0} 分より長い");
            if (cooling) ctx.Result.Limits.Add("冷却部の反対側が熱くなる排熱は扱わない");
            ctx.Aux = amb;
        }

        public override void AfterTick(SimContext ctx) => ctx.Aux = ThermalModel.TemperatureAt(ctx.T * _scale, _start, _steady, _tau);
    }

    /// <summary>衝撃吸収：落下の最大の衝撃。緩衝材がなければ硬い床に当たる（比較のため、どちらの値も出す）。</summary>
    public sealed class CushionBlock : StaticBlockModel
    {
        float _h, _peak;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan;
            _h = plan.Get("drop", "heightM");
            float m = plan.Get("drop", "massKg");
            bool has = dna.FindBehavior("impact_cushion") != null;
            float thick = dna.GetParameter("impact_cushion", "thicknessM", 0.03f), k = dna.GetParameter("impact_cushion", "stiffness", 20000f);
            var none = CushionModel.Drop(m, _h, 0f, 0f);
            var r = has ? CushionModel.Drop(m, _h, thick, k) : none;
            _peak = r.PeakG;
            ctx.AddMetric("peakImpactG", r.PeakG);
            if (has) ctx.AddMetric("cushionCompression", r.MaxCompressionM);
            ctx.Result.Assumptions.Add(has
                ? $"衝撃吸収：厚み {thick * 1000f:0} mm・硬さ {k:0} N/m・減衰比 {BlockCoefficients.V("cushionDamping"):0.0} の緩衝材。緩衝材なしなら約 {none.PeakG:0} G"
                : $"衝撃吸収の機能なし：硬い床に約 {none.PeakG:0} G で当たる");
            ctx.Result.Assumptions.Add($"ばね・ダンパーの落下モデル：床に当たる速さ {r.ImpactSpeed:0.0} m/s、止まるまで {r.ContactMs:0.0} ms");
            if (r.BottomedOut) ctx.Result.Limits.Add("緩衝材がつぶれ切り、厚みを使い切った");
        }

        public override void Step(SimContext ctx)
        {
            float y = Mathf.Max(0f, _h - 0.5f * RealityModel.Gravity * ctx.T * ctx.T);
            ctx.Device = new Vector3(0f, y, 0f);
            ctx.Aux = y > 0f ? 0f : _peak;
        }
    }

    /// <summary>
    /// 持ち上げ・つかむ：持ち上げ機構があればその速さで、なければ人がつかみ具で持ち上げる（0.5 m/s と仮定）。
    /// つかみ具があれば、持ち上げ始めの加速（上向き）で落とさないかを判定する。持ち上げ機構だけなら荷台に載せる（落とさない）。
    /// </summary>
    public sealed class LiftBlock : StaticBlockModel
    {
        public const float HumanLiftSpeed = 0.5f, HumanRampSec = 0.2f, MachineRampSec = 0.25f;
        float _shelf, _speed, _done;
        bool _ok;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float kg = plan.Get("payload", "kg"), size = plan.Get("payload", "sizeM");
            _shelf = plan.Get("shelf", "heightM");
            bool hasLift = dna.FindBehavior("lift_load") != null, hasGrip = dna.FindBehavior("grip") != null;
            float power = 0f;
            bool can = true;
            if (hasLift)
            {
                var lr = LiftModel.Evaluate(dna.GetParameter("lift_load", "maxLoadKg", 5f), dna.GetParameter("lift_load", "liftHeightM", 0.8f), dna.GetParameter("lift_load", "speed", 0.2f), kg, _shelf);
                can = lr.CanLift;
                _speed = dna.GetParameter("lift_load", "speed", 0.2f);
                if (!can) res.Limits.Add("持ち上げられない：" + lr.Reason);
                else { power = lr.PowerW; ctx.BlockPowerW += power; }
                res.Assumptions.Add($"持ち上げ機構：効率 {BlockCoefficients.V("liftEfficiency"):0.0}、{_speed:0.00} m/s で持ち上げる。加速・減速の時間は数えない");
            }
            else
            {
                _speed = HumanLiftSpeed;
                res.Assumptions.Add($"持ち上げ機構なし：人がつかみ具を持ち、{HumanLiftSpeed} m/s で持ち上げると仮定");
            }
            bool dropped = false;
            if (hasGrip && can)
            {
                float ramp = hasLift ? MachineRampSec : HumanRampSec;
                float a = _speed / ramp;
                var g = GripModel.Evaluate(dna.GetParameter("grip", "gripForceN", 30f), dna.GetParameter("grip", "openingM", 0.2f), kg, size, new List<float> { a, 0f, -a });
                dropped = g.Dropped;
                res.Assumptions.Add($"つかむ：摩擦係数 {BlockCoefficients.V("gripFriction"):0.0} の2面ではさむ。持ち上げ始めの上向きの加速 {a:0.0} m/s² でも支えられるか");
                if (!g.CanGrasp) res.Limits.Add($"荷物の幅 {size:0.00} m がつかみ具の開き幅より大きく、つかめない");
                else if (dropped) res.Limits.Add($"つかむ力が足りず落とした。必要な力は {g.RequiredForceN:0} N");
            }
            else if (hasLift) res.Assumptions.Add("つかみ具なし：荷台に載せて持ち上げるので落とさない");
            _ok = can && !dropped;
            _done = _ok ? _shelf / _speed : 0f;
            ctx.AddMetric("dropCount", dropped ? 1f : 0f);
            ctx.AddMetric("liftTime", _ok ? _done : ExperimentCatalog.LiftTimeout);
            if (hasLift && can) ctx.AddMetric("liftPowerW", power);
        }

        public override void Step(SimContext ctx)
        {
            float y = _ok ? Mathf.Min(_shelf, _speed * ctx.T) : 0f;
            ctx.Device = new Vector3(0f, y, 0f);
            ctx.Aux = _ok ? 0f : 1f;
        }

        public override void AfterFrame(SimContext ctx)
        {
            if (ctx.T > _done + 1f) ctx.Stop = true;
        }
    }
    // ================= 6週目：走行（坂） =================

    /// <summary>climb_slope：坂の下から上まで走る。坂は人型モデルの奥（z = 3 m）に置く（操作パネル越しに見えるように）。</summary>
    public sealed class ClimbSlopeScenario : IScenario
    {
        public const float LaneZ = 3.0f;
        public float MaxTime => ExperimentCatalog.ClimbTimeout + 2f;
        public void Begin(SimContext ctx)
        {
            ctx.Run.Layout = new CourseLayout();
            float a = ctx.Plan.Get("slope", "angleDeg"), L = ctx.Plan.Get("slope", "lengthM");
            ctx.Device = new Vector3(StartX(a, L), 0f, LaneZ);
            ctx.Result.Assumptions.Add((ctx.Plan.Has("payload") ? $"荷物 {ctx.Plan.Get("payload", "kg"):0.0} kg を載せて、" : "") + $"長さ {L:0.0} m・角度 {a:0.0}° の坂を下から上まで走る");
        }
        public void StepAvatar(SimContext ctx) { }
        /// <summary>坂の下の端の x（坂の中央を x = 0 に置く）。</summary>
        public static float StartX(float angleDeg, float lengthM) => -0.5f * lengthM * Mathf.Cos(angleDeg * Mathf.Deg2Rad);
    }

    /// <summary>
    /// 走行：坂を上れるか・上り切る時間・必要な電力（docs/blocks.md 8章）。走行の機能がなければ上れない（理由を制限に出す）。
    /// 地面を走る発明は、重心（荷物を含む）が後ろの接地より外に出る坂では後ろに倒れる（StabilityModel）。
    /// 滑り・段差・加速と減速は扱わない。
    /// </summary>
    public sealed class DriveBlock : StaticBlockModel
    {
        /// <summary>倒れ始めてから止まるまでの時間（秒。見せ方だけ）。</summary>
        const float FallTime = 0.8f;
        float _angle, _len, _speed, _reach, _done, _tipTo;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            _angle = plan.Get("slope", "angleDeg"); _len = plan.Get("slope", "lengthM");
            bool has = dna.FindBehavior("drive") != null;
            float payload = plan.Has("payload") ? plan.Get("payload", "kg") : 0f;
            float payloadSize = plan.Has("payload") ? plan.Get("payload", "sizeM") : 0f;
            if (payload > 0f) ctx.Run.PayloadAt = StabilityModel.PayloadCenter(dna, payloadSize);
            _tipTo = 0f;
            var st = StabilityModel.Evaluate(dna, payload, payloadSize);
            if (st.Valid)
            {
                ctx.AddMetric("tipAngleDeg", st.TipBackDeg);
                ctx.Run.TipPivot = st.BackPivot;
                res.Assumptions.Add($"倒れる角度：部品{(payload > 0f ? "と荷物" : "")}の位置と重さから求めた重心は、床から {(st.Center.y - st.Floor) * 100f:0} cm、後ろの接地から前へ {(st.Center.z - st.MinZ) * 100f:0} cm。atan(前後 ÷ 高さ) = {st.TipBackDeg:0.0}° を超える坂で後ろに倒れる。止まった状態で見て、加速・揺れは数えない");
                if (_angle >= st.TipBackDeg - 1e-3f)
                {
                    res.Limits.Add(st.Center.z <= st.MinZ
                        ? "後ろに倒れる：重心が後ろの接地より後ろにある"
                        : $"後ろに倒れる：坂の角度 {_angle:0.0}° が倒れる角度 {st.TipBackDeg:0.0}° を超え、重心が後ろの接地より外に出る");
                    _tipTo = st.RestBackDeg;
                    _speed = 0f; _reach = 0f; _done = FallTime;
                    ctx.AddMetric("climbedRatio", 0f);
                    ctx.AddMetric("climbTime", ExperimentCatalog.ClimbTimeout);
                    return;
                }
            }
            if (!has)
            {
                res.Limits.Add("走行の機能がないため、坂を上れない");
                _speed = 0f; _reach = 0f; _done = 0f;
                ctx.AddMetric("climbedRatio", 0f);
                ctx.AddMetric("climbTime", ExperimentCatalog.ClimbTimeout);
                return;
            }
            float mass = MassModel.TotalKg(dna) + payload;
            var r = DriveModel.Climb(mass, dna.GetParameter("drive", "speedLimit", 1f), dna.GetParameter("drive", "maxSlopeDeg", 10f), _angle, _len);
            _speed = r.Speed;
            if (!r.CanClimb)
            {
                res.Limits.Add("坂を上れない：" + r.Reason);
                _reach = 0f; _done = 0f;
            }
            else
            {
                _reach = Mathf.Min(_len, _speed * ExperimentCatalog.ClimbTimeout);
                _done = _reach / _speed;
                if (_reach < _len) res.Limits.Add($"遅すぎて {ExperimentCatalog.ClimbTimeout:0} 秒以内に上り切れなかった");
            }
            bool full = r.CanClimb && _reach >= _len - 1e-4f;
            ctx.AddMetric("climbedRatio", _len > 0f ? _reach / _len : 0f);
            ctx.AddMetric("climbTime", full ? r.TimeSec : ExperimentCatalog.ClimbTimeout);
            res.Assumptions.Add($"走行：{_speed:0.0} m/s の一定の速さで上る。坂の角度が上れる角度 {dna.GetParameter("drive", "maxSlopeDeg", 10f):0}° 以下なら上れる。滑り・段差・加減速は扱わない");
            if (ctx.Reality && r.CanClimb)
            {
                ctx.AddMetric("drivePowerW", r.PowerW);
                ctx.BlockPowerW += r.PowerW;
                res.Assumptions.Add($"電力 P = m g (sinθ + 転がり抵抗 {BlockCoefficients.V("rollingResistance"):0.00} × cosθ) v ÷ 効率 {BlockCoefficients.V("driveEfficiency"):0.0} = 約 {r.PowerW:0} W。m は総質量 {mass - payload:0.00} kg と荷物 {payload:0.0} kg の和");
            }
        }

        public override void Step(SimContext ctx)
        {
            float s = Mathf.Min(_reach, _speed * ctx.T);
            float th = _angle * Mathf.Deg2Rad;
            // 倒れるとき：坂の下で、後ろの接地を支点にだんだん速く倒れる（見せ方だけ）
            if (_tipTo > 0f) { float k = Mathf.Clamp01(ctx.T / FallTime); ctx.DeviceTip = _tipTo * k * k; }
            ctx.Device = new Vector3(ClimbSlopeScenario.StartX(_angle, _len) + s * Mathf.Cos(th), s * Mathf.Sin(th), ClimbSlopeScenario.LaneZ);
            ctx.Aux = s;
        }

        public override void AfterFrame(SimContext ctx)
        {
            if (ctx.T > _done + 1f) ctx.Stop = true;
        }
    }

    // ================= 2026-11-27：1日使う（電池の持ち） =================

    /// <summary>daily_use：人型モデルが発明を身に付けて（置いて）1日を過ごす。24 時間を 10 秒に早送りして再生する。</summary>
    public sealed class DailyUseScenario : IScenario
    {
        public const float PlaybackSec = 10f;
        public float MaxTime => PlaybackSec;
        public void Begin(SimContext ctx)
        {
            ctx.Run.Layout = new CourseLayout();
            ctx.Device = new Vector3(0f, BodyGeometry.MountHeight(ctx.Dna.Mount), 0f);
            float hours = ctx.Plan.Get("usage", "hoursPerDay"), start = EnergyModel.UseStart(hours);
            ctx.Result.Assumptions.Add($"満充電から 1 日を過ごし、{Clock(start)}〜{Clock(start + hours)} の {hours:0.#} 時間使う。24 時間を {PlaybackSec:0} 秒に早送りして再生");
        }
        public void StepAvatar(SimContext ctx) { }
        public static string Clock(float hour) { int m = Mathf.RoundToInt(hour * 60f); return $"{m / 60}:{m % 60:00}"; }
    }

    /// <summary>
    /// 電池の持ち：使っている間の電力・1日の電力量・電池で動ける時間・充電1回で使える日数（EnergyModel）。
    /// 再生では、その時刻の電池の残り（%）を Aux に入れる。
    /// </summary>
    public sealed class EnergyBlock : StaticBlockModel
    {
        EnergyModel.Result _r;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            _r = EnergyModel.Evaluate(dna, plan.Get("usage", "hoursPerDay"), plan.Get("usage", "activePercent"), plan.Get("usage", "sunHours"));
            var r = _r;
            ctx.AddMetric("usePowerW", r.UsePowerW);
            ctx.AddMetric("dailyEnergyWh", r.DailyWh);
            ctx.AddMetric("batteryHours", r.BatteryHours);
            ctx.AddMetric("chargeDays", r.ChargeDays);
            ctx.BlockPowerW += r.UsePowerW;

            string Name(string id) { var p = dna.FindPart(id); return p == null ? LabCatalog.Behavior(id)?.LabelJa ?? id : (p.ModelInfo?.LabelJa ?? LabCatalog.Part(p.Type)?.LabelJa ?? p.Type); }
            var top = r.Consumers.OrderByDescending(c => c.Watts).Take(4)
                .Select(c => $"{Name(c.PartId.Length > 0 ? c.PartId : c.Type)} {Watts(c.Watts)}（{EnergyModel.SourceLabel(c.From)}{(c.Continuous ? "" : c.Switched ? "・プログラムで入り切り" : "・動くときだけ")}）");
            res.Assumptions.Add($"電気を使う部品：{string.Join("、", top)}{(r.Consumers.Count > 4 ? $" ほか {r.Consumers.Count - 4} 個" : "")}");
            if (r.Idle.Count > 0) res.Assumptions.Add($"{string.Join("・", r.Idle.Select(Name).Distinct())}は、動かす機能がないので電力を数えていない");
            string inter = r.Consumers.Any(c => c.Switched) ? "プログラムで入り切りする部品を含む、動くときだけの部品" : "動くときだけの部品";
            res.Assumptions.Add($"使っている間の電力 = ずっと動く部品の合計 ＋ {inter}の合計 × 動く時間の割合 {r.ActiveRatio * 100f:0}% = {Watts(r.UsePowerW)}。1日に {r.HoursPerDay:0.#} 時間使うと {r.DailyWh:0.0} Wh");
            if (!r.NoBattery && r.NominalWh > 0f)
                res.Assumptions.Add($"電池の容量 {r.NominalWh:0.0} Wh（{string.Join("・", r.Stores.Select(s => EnergyModel.SourceLabel(s.From)).Distinct())}）に使用可能な割合をかけ、使えるのは {r.UsableWh:0.0} Wh。電池で動ける時間 = 使える容量 ÷ 使っている間の電力");
            if (r.SolarRatedW > 0f)
                res.Assumptions.Add($"太陽電池：定格 {r.SolarRatedW:0.#} W × 日なた {r.SunHours:0.#} 時間 × 発電の割合 {BlockCoefficients.V("solarDerate"):0.0} = 1日 {r.SolarWh:0.0} Wh をためる");
            // 2026-12-01：機能 第3弾（発電する・電源プラグ）
            float eta = BlockCoefficients.V("chargeEfficiency"), minutes = GenerateModel.Minutes(dna);
            if (r.Gen.CrankWh > 0f)
                res.Assumptions.Add($"手回し発電：{Watts(r.Gen.CrankW)} で 1 日 {minutes:0} 分回し、ためる効率 {eta:0.0} → {r.Gen.CrankWh:0.00} Wh（使い始める 1 時間前に回す）");
            if (r.Gen.PiezoWh > 0f)
                res.Assumptions.Add($"圧電：1 歩 {r.Gen.PiezoMj:0.#} mJ × {r.Gen.Steps:0} 歩（{minutes:0} 分 × {BlockCoefficients.V("stepsPerMin"):0} 歩/分）× 効率 {eta:0.0} → {r.Gen.PiezoWh:0.000} Wh");
            if (r.Gen.FlowWh > 0f)
                res.Assumptions.Add($"風車・水車：ふだんの風 {BlockCoefficients.V("dailyWindMps"):0.#} m/s・流れ {BlockCoefficients.V("dailyStreamMps"):0.0} m/s で {Watts(r.Gen.FlowW)}。1 日 {BlockCoefficients.V("dailyFlowHours"):0} 時間、ためる効率 {eta:0.0} → {r.Gen.FlowWh:0.00} Wh（場所の条件を決めて確かめるのは「風や流れの中に置く」）");
            if (dna.FindBehavior("generate_power") != null)
            {
                float made = r.SolarWh + r.GenWh;
                ctx.AddMetric("generatedWh", made);
                ctx.AddMetric("selfPowerRatio", r.DailyWh > 1e-6f ? Mathf.Min(100000f, made / r.DailyWh) : 100000f);
                if (made < r.DailyWh) res.Limits.Add($"作る電気 {made:0.00} Wh は、1 日に使う {r.DailyWh:0.00} Wh の {100f * made / Mathf.Max(1e-6f, r.DailyWh):0}%");
            }
            res.Assumptions.Add(r.Plugged ? "電源プラグでコンセントから電気を取るので、電池の持ちは制限にならない"
                : "充電1回で使える日数 = 使える容量 ÷ (1日に使う電力量 − 1日の発電量)。待機中の電力・寒さによる容量の低下・電池の劣化は扱わない");

            if (r.UsePowerW <= 0f) res.Limits.Add("使っている間に電力を使う部品がない計算");
            if (r.Plugged) res.Limits.Add("コンセントのある場所で、コードの届く範囲でしか使えない");
            else if (r.NoBattery) res.Limits.Add("電池がない：コンセントや別の電源につなぐ必要がある");
            else if (r.SelfSufficient) res.Limits.Add(r.GenWh > 0f ? "作る電気で 1 日の電力をまかなえる計算。回す・歩く時間が減ると足りない" : "太陽電池の発電で 1 日の電力をまかなえる計算。曇りや雨の日は足りない");
            if (r.RunsOutAfterHours.HasValue) res.Limits.Add($"使い始めて {r.RunsOutAfterHours.Value:0.0} 時間で電池が切れる。1日に使う時間 {r.HoursPerDay:0.#} 時間より短い");
            if (r.Unknown.Count > 0) res.Limits.Add($"{string.Join("・", r.Unknown.Select(Name).Distinct())}の電力は見積もれないため数えていない");
            ctx.Aux = 100f;
        }

        public override void AfterTick(SimContext ctx) =>
            ctx.Aux = _r.Plugged ? 100f : _r.NoBattery ? 0f : _r.PercentAt(ctx.T / DailyUseScenario.PlaybackSec * 24f);

        static string Watts(float w) => w < 1f ? $"{w:0.00} W" : w < 10f ? $"{w:0.0} W" : $"{w:0} W";
    }
}
