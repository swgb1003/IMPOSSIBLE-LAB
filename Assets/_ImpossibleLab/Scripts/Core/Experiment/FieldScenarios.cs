using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 分野の実験 15 種類（2026-12-25）。計算は始めに一括で行い（FieldModels）、再生は短い動きだけ。
    // 合否は実験計画の合格条件で決める。ゲーム・教育向けの簡易モデルで、現実の性能の予測ではない。

    /// <summary>分野の実験の再生：Aux は進み具合（0〜1）。空から降りる実験は、最後の 4 m を実際の速さで見せる。水の実験は池を横切る。</summary>
    public sealed class FieldScenario : IScenario
    {
        public const float PlaybackSec = 10f;
        /// <summary>空から降りる実験で見せる高さ（m）と、放すまでの時間（秒）。</summary>
        public const float ShownHeightM = 4f, HoldSec = 1f;
        /// <summary>水に浮かべる実験で見せる池の長さ（m）。</summary>
        public const float PondLengthM = 3f;
        readonly string _id;
        public FieldScenario(string id) { _id = id; }
        public float MaxTime => PlaybackSec;

        public void Begin(SimContext ctx)
        {
            ctx.Run.Layout = new CourseLayout();
            string mount = LabCatalog.Mount(ctx.Dna.Mount)?.LabelJa ?? ctx.Dna.Mount;
            ctx.Device = new Vector3(0f, BodyGeometry.MountHeight(ctx.Dna.Mount), 0f);
            if (_id == FieldCatalog.AirDescent)
            {
                ctx.Device = new Vector3(0f, Mathf.Min(ShownHeightM, ctx.Plan.Get("descent", "heightM")), 0f);
                ctx.Result.Assumptions.Add($"再生では、着地の前の {ctx.Device.y:0.#} m を実際の速さで見せる");
            }
            else if (_id == FieldCatalog.WaterSurface)
            {
                ctx.Device = new Vector3(-PondLengthM * 0.5f, 0f, 0f);
                ctx.Result.Assumptions.Add($"再生では、{ctx.Plan.Get("pond", "distanceM"):0} m の池を長さ {PondLengthM:0} m の水槽に縮めて見せる");
            }
            else ctx.Result.Assumptions.Add($"発明は{mount}の高さ {ctx.Device.y:0.00} m。部品の種類・大きさ・品番の値から、始めにまとめて計算する。再生の動きは見本");
        }

        public void StepAvatar(SimContext ctx) => ctx.Aux = Mathf.Clamp01(ctx.T / PlaybackSec);
    }

    /// <summary>分野の実験の計算：計測・前提・制限を結果に入れる。</summary>
    public sealed class FieldBlock : StaticBlockModel
    {
        readonly string _id;
        float _speed, _start;
        bool _moves;
        public FieldBlock(string id) { _id = id; }

        static string F(float v, string fmt = "0.##") => BlockText.F(v, fmt);
        static float K(string id) => BlockCoefficients.V(id);
        static string Name(PartSpec p) => p?.ModelInfo?.LabelJa ?? LabCatalog.Part(p?.Type ?? "")?.LabelJa ?? "";

        public override void Begin(SimContext ctx)
        {
            _start = ctx.Device.y;
            switch (_id)
            {
                case FieldCatalog.RepeatMotion: Repeat(ctx); break;
                case FieldCatalog.BodyMove: Body(ctx); break;
                case FieldCatalog.WaterSurface: Water(ctx); break;
                case FieldCatalog.WaterClean: Clean(ctx); break;
                case FieldCatalog.AirDescent: Descent(ctx); break;
                case FieldCatalog.WindSite: Site(ctx); break;
                case FieldCatalog.CookFood: Cook(ctx); break;
                case FieldCatalog.ReadText: Read(ctx); break;
                case FieldCatalog.ElectricCheck: Electric(ctx); break;
                case FieldCatalog.PutTake: Store(ctx); break;
                case FieldCatalog.SlipLean: Slip(ctx); break;
                case FieldCatalog.SoundBlock: Hush(ctx); break;
                case FieldCatalog.WashDry: Laundry(ctx); break;
                case FieldCatalog.AwayCare: Away(ctx); break;
                case FieldCatalog.PlaySound: Play(ctx); break;
            }
        }

        public override void Step(SimContext ctx)
        {
            if (!_moves) return;
            if (_id == FieldCatalog.AirDescent)
                ctx.Device = new Vector3(0f, Mathf.Max(0f, _start - _speed * Mathf.Max(0f, ctx.T - FieldScenario.HoldSec)), 0f);
            else if (_id == FieldCatalog.WaterSurface)
                ctx.Device = new Vector3(FieldScenario.PondLengthM * (Mathf.Clamp01(ctx.T / FieldScenario.PlaybackSec) - 0.5f), 0f, 0f);
        }

        // ================= くり返し動かす =================
        static void Repeat(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            float day = ctx.Plan.Get("cycles", "perDay"), years = ctx.Plan.Get("cycles", "years");
            var parts = FieldParts.Of(dna, FieldCatalog.LifeTypes).Select(p => (p, life: FieldParts.Spec(p, "lifeCycles"))).Where(x => x.life.HasValue).OrderBy(x => x.life.Value).ToList();
            if (parts.Count > 0)
            {
                var (weak, life) = parts[0];
                ctx.AddMetric("cycleLifeRatio", RepeatModel.LifeRatio(life.Value, day, years));
                res.Assumptions.Add($"1 日 {F(day)} 回 × 365 日 × {F(years)} 年 ＝ {day * 365f * years:#,0} 回。いちばん先に寿命が来る{Name(weak)}の動かせる回数 {life.Value:#,0} 回（目安）と比べる");
            }
            if (dna.FindBehavior("spring_drive") != null)
            {
                var sp = FieldParts.Target(dna, "spring_drive");
                float turns = dna.GetParameter("spring_drive", "turns", 10f), w = dna.GetParameter("spring_drive", "outputW", 0.1f);
                float e = FieldParts.Spec(sp, "energyJ") ?? 0f, max = FieldParts.Spec(sp, "turns") ?? turns;
                ctx.AddMetric("springRunSec", RepeatModel.SpringRunSec(e, turns, max, w));
                res.Assumptions.Add($"ぜんまい（{Name(sp)}）は {F(max, "0")} 回まで巻けて {F(e)} J をためる。{F(turns, "0")} 回巻くと、力は巻いた回数の二乗に比例して {F(e * Mathf.Pow(Mathf.Clamp01(turns / Mathf.Max(1f, max)), 2f))} J。効率 {F(K("springEfficiency"))} で、{F(w, "0.00")} W の力を使う");
            }
            if (dna.FindBehavior("soft_stop") != null)
            {
                var dp = FieldParts.Target(dna, "soft_stop");
                var move = MovingPart(dna);
                float r = move == null ? 0.2f : Mathf.Max(Mathf.Abs(move.Scale.y), Mathf.Min(Mathf.Abs(move.Scale.x), Mathf.Abs(move.Scale.z)));
                float kg = move == null ? 0.3f : MassModel.Part(move).Kg, sec = dna.GetParameter("soft_stop", "closeSec", 3f);
                float v = RepeatModel.SlamMps(r, sec, true);
                ctx.AddMetric("slamSpeedMps", v);
                float f = FieldParts.Spec(dp, "forceN") ?? 0f, s = FieldParts.Spec(dp, "strokeM") ?? 0f, tq = FieldParts.Spec(dp, "torqueNm") ?? 0f;
                ctx.AddMetric("damperRatio", RepeatModel.DamperRatio(f, s, tq, kg, r));
                res.Assumptions.Add($"動く部品（{(move == null ? "部品がないので 20 cm・0.3 kg と仮定" : $"{Name(move)}、端まで {F(r * 100f, "0")} cm・{F(kg)} kg")}）が {F(sec, "0.0")} 秒で閉まる。{Name(dp)}が無ければ端は {F(RepeatModel.SlamMps(r, sec, false), "0.0")} m/s で閉まる");
            }
            res.Limits.Add("油切れ・さび・砂やほこりでの傷みは扱わない。動かせる回数は、品番の目安の値");
        }

        /// <summary>開け閉めで動く部品：ふた・扉・引き戸・シャッター・引き出し、無ければ関節のある部品。</summary>
        static PartSpec MovingPart(InventionDna dna) =>
            FieldParts.Of(dna, "lid", "sliding_door", "shutter", "drawer").FirstOrDefault() ?? dna.Parts.FirstOrDefault(p => p.Joint != null) ?? FieldParts.Of(dna, "seat", "panel").FirstOrDefault();

        // ================= 体を動かす =================
        static void Body(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            float lift = ctx.Plan.Get("posture", "liftKg"), body = ctx.Plan.Get("posture", "bodyKg");
            float assist = dna.GetParameter("assist_motion", "assistForceN", 0f), stroke = dna.GetParameter("assist_motion", "strokeM", 0f);
            if (dna.FindBehavior("assist_motion") != null)
            {
                var r = BackModel.Evaluate(body, lift, assist, stroke);
                ctx.AddMetric("lowBackLoadRatio", r.Ratio);
                ctx.AddMetric("assistShare", r.Share);
                res.Assumptions.Add($"体重 {F(body)} kg の人が 45° 前かがみで {F(lift)} kg を持つ。腰を曲げる力 {F(r.MomentNm, "0")} N·m のうち、発明が {F(r.AssistNm, "0")} N·m を助ける（{F(assist, "0")} N × 背骨から {F(K("assistArmM") * 100f, "0")} cm × 動く長さの足りる割合 {F(Mathf.Clamp01(stroke / K("backStrokeM")))}）");
                res.Assumptions.Add($"腰を押しつぶす力 {F(r.CompressionN, "0")} N を、NIOSH の目安 {F(K("backLimitN"), "0")} N と比べる");
                res.Limits.Add("ひねる動き、急に持ち上げる動き、くり返しの疲れ、病気やけがのある人は扱わない");
            }
            var pads = FieldParts.Of(dna, "shoulder_pad").ToList();
            if (pads.Count > 0)
            {
                float area = pads.Average(p => FieldParts.Spec(p, "areaM2") ?? 0.018f);
                ctx.AddMetric("shoulderKPa", BackModel.ShoulderKPa(lift + MassModel.TotalKg(dna), area));
                res.Assumptions.Add($"荷物と発明の重さ {F(lift + MassModel.TotalKg(dna), "0.0")} kg を両肩で支え、片方の肩当ての広さ {F(area * 10000f, "0")} cm² で割る");
            }
        }

        // ================= 水に浮かべる =================
        void Water(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float load = plan.Get("pond", "loadKg"), kg = MassModel.TotalKg(dna) + load;
            var floats = FieldParts.Of(dna, "float", "airbag").ToList();
            if (floats.Count == 0 && FieldParts.Target(dna, "float_on_water") is PartSpec hull) floats.Add(hull);
            var box = FieldParts.Box(floats.Count > 0 ? floats : dna.Parts);
            float w = Mathf.Min(box.size.x, box.size.z), len = Mathf.Max(box.size.x, box.size.z);
            float cg = dna.Parts.Sum(p => MassModel.Part(p).Kg * p.Position.y) / Mathf.Max(1e-3f, dna.Parts.Sum(p => MassModel.Part(p).Kg));
            float top = dna.Parts.Max(p => p.Position.y + LayoutFixer.Half(p).y);
            float cgLoaded = (cg * (kg - load) + top * load) / Mathf.Max(1e-3f, kg) - box.center.y; // 荷物はいちばん上に載せる
            float thrust = dna.GetParameter("propel_water", "thrustN", 0f), limit = dna.GetParameter("propel_water", "speedLimit", 1f);
            float rudder = FieldParts.Sum(dna, "areaM2", "rudder_fin"), anchor = FieldParts.Sum(dna, "forceN", "anchor");
            float vol = dna.GetParameter("float_on_water", "floatVolumeL", 0f);
            var r = BoatModel.Evaluate(vol, kg, w, len, cgLoaded, thrust, limit, plan.Get("pond", "distanceM"), plan.Get("pond", "currentMps"), plan.Get("pond", "waveM"), rudder, anchor);
            if (dna.FindBehavior("float_on_water") != null)
            {
                ctx.AddMetric("buoyancyRatio", r.BuoyancyRatio);
                ctx.AddMetric("tiltMarginDeg", r.TiltMarginDeg);
                res.Assumptions.Add($"浮きの体積 {F(vol, "0.#")} L（1 L で 1 kg を支える）を、発明と荷物の重さ {F(kg, "0.0")} kg と比べる");
                res.Assumptions.Add($"浮きの幅 {F(w * 100f, "0")} cm、荷物を上に載せたときの重心は浮きの中心から {F(cgLoaded * 100f, "0")} cm 上：{F(r.CapsizeDeg, "0")}° 傾くと倒れる。波の傾きは {F(r.WaveDeg, "0")}°（波の長さ {F(K("pondWaveLengthM"))} m）");
                if (r.BuoyancyRatio < 1f) res.Limits.Add("浮く力が足りず、沈む");
            }
            if (dna.FindBehavior("propel_water") != null)
            {
                ctx.AddMetric("waterSpeedMps", r.SpeedMps);
                ctx.AddMetric("waterCourseSec", r.CourseSec);
                if (FieldParts.Target(dna, "propel_water")?.Type != "sail") ctx.BlockPowerW += thrust * r.SpeedMps / K("screwEfficiency");
                res.Assumptions.Add($"押す力 {F(thrust, "0.#")} N、沈んだ断面 {F(r.DragAreaM2 * 10000f, "0")} cm²、抵抗係数 {F(K("hullDrag"))} → {F(r.SpeedMps, "0.00")} m/s。逆向きの流れ {F(plan.Get("pond", "currentMps"), "0.00")} m/s を引いて {F(plan.Get("pond", "distanceM"), "0")} m を渡る");
                if (!r.Arrives) res.Limits.Add("流れに負けて、前に進めない");
                _moves = r.Arrives && r.BuoyancyRatio >= 1f;
            }
            if (rudder > 0f) ctx.AddMetric("turnRadiusM", r.TurnRadiusM);
            if (anchor > 0f) { ctx.AddMetric("anchorRatio", r.AnchorRatio); res.Assumptions.Add($"いかりの引っかかる力 {F(anchor, "0")} N（砂の底の目安）を、流れが押す力と比べる"); }
            res.Limits.Add("水もれ、風、人が乗ったときの体の動き、波が船の中に入ることは扱わない");
        }

        // ================= 水をきれいにする =================
        static void Clean(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            if (dna.FindBehavior("purify_water") == null) return;
            var f = FieldParts.Target(dna, "purify_water");
            float flow = dna.GetParameter("purify_water", "flowLpm", 1f), rm = FieldParts.Spec(f, "removePct") ?? 80f, rated = FieldParts.Spec(f, "flowLpm") ?? 2f, life = FieldParts.Spec(f, "lifeL") ?? 900f;
            float l = ctx.Plan.Get("dirty_water", "liters"), t = ctx.Plan.Get("dirty_water", "turbidity");
            var r = ClearModel.Evaluate(rm, rated, life, flow, l, t);
            ctx.AddMetric("clearTurbidity", r.TurbidityAfter);
            ctx.AddMetric("cleanMinutes", r.Minutes);
            ctx.AddMetric("filterLifeL", r.LifeL);
            res.Assumptions.Add($"{Name(f)}：流れ {F(rated)} L/分 までなら、にごりの {F(rm)}% を取る。流れ {F(flow)} L/分 で {F(l)} L を 1 回通す → 取れる割合 {F(r.Removed * 100f, "0")}%");
            res.Limits.Add("細菌・ウイルス・薬品・塩は扱わない。飲める水かどうかは、この計算では決められない");
        }

        // ================= 空から降りる =================
        void Descent(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float h = plan.Get("descent", "heightM"), kg = MassModel.TotalKg(dna) + plan.Get("descent", "loadKg"), wind = plan.Has("wind") ? plan.Get("wind", "speed") : 0f;
            if (dna.FindBehavior("glide_down") != null)
            {
                var c = FieldParts.Target(dna, "glide_down");
                bool wing = c?.Type == "wing";
                float area = dna.GetParameter("glide_down", "areaM2", 0.6f), leg = FieldParts.Of(dna, "landing_leg").Select(p => FieldParts.Spec(p, "strokeM") ?? 0f).DefaultIfEmpty(0f).Max();
                var r = DescentModel.Evaluate(area, kg, h, wind, wing, leg);
                ctx.AddMetric("landingSpeedMps", r.LandingMps);
                ctx.AddMetric("landingG", r.LandingG);
                ctx.AddMetric("descentSec", r.Sec);
                ctx.AddMetric("driftM", r.DriftM);
                _speed = Mathf.Max(0.2f, r.LandingMps); _moves = true;
                res.Assumptions.Add($"発明と荷物 {F(kg)} kg を、{F(area)} m² の{(wing ? "翼" : "パラシュート")}で降ろす。落ちる速さの上限 {F(r.TerminalMps, "0.0")} m/s、{F(h, "0")} m を {F(r.Sec, "0.0")} 秒で降りる"
                    + (wing ? $"。翼は 1 m 沈むあいだに {F(K("glideRatio"), "0")} m 前へ進む" : ""));
                res.Assumptions.Add(leg > 0f ? $"着地は、着陸脚が {F(leg * 1000f, "0")} mm 縮んで止まる" : "着陸脚が無いので、5 mm で止まるとした");
                if (wind > 0f) res.Assumptions.Add($"風速 {F(wind)} m/s で、降りるあいだ横に流される");
                res.Limits.Add("パラシュートが開くまでの時間、からまり、突風は扱わない。人が使う物の安全は、この計算では確かめられない");
            }
            var tails = FieldParts.Of(dna, "tail_fin").ToList(); var wings = FieldParts.Of(dna, "wing").ToList();
            if (tails.Count > 0)
            {
                float wa = wings.Sum(FieldParts.WideFace), span = wings.Count > 0 ? FieldParts.Box(wings).size.x : 0f;
                Vector3 wc = wings.Count > 0 ? FieldParts.Box(wings).center : Vector3.zero;
                float arm = tails.Max(t => Mathf.Abs(t.Position.z - wc.z));
                if (wa <= 0f || span <= 0f) res.Limits.Add("翼の部品が無いので、尾翼の効きは計算できない");
                else { ctx.AddMetric("tailVolume", DescentModel.TailVolume(tails.Sum(t => FieldParts.Spec(t, "areaM2") ?? 0f), arm, wa, span)); res.Assumptions.Add($"尾翼の効き：翼 {F(wa)} m²・幅 {F(span)} m、尾翼は翼から {F(arm)} m 後ろ"); }
            }
            var blades = FieldParts.Of(dna, "thruster", "fan", "screw_prop").ToList();
            if (blades.Count > 0 || FieldParts.Has(dna, "prop_guard"))
            {
                var guards = FieldParts.Of(dna, "prop_guard").ToList();
                int open = blades.Count(b => !guards.Any(g => (g.Position - b.Position).magnitude < Mathf.Max(0.05f, BlockParts.FaceDiameter(b) * 0.6f) && Mathf.Max(Mathf.Abs(g.Scale.x), Mathf.Abs(g.Scale.z)) >= BlockParts.FaceDiameter(b) * 0.95f));
                ctx.AddMetric("openBladeCount", open);
                res.Assumptions.Add($"回る羽根 {blades.Count} 個のうち、同じか大きい直径のガードがすぐ近くにあるものを、囲んであると数える");
            }
        }

        // ================= 風や流れの中に置く =================
        static void Site(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            float wind = ctx.Plan.Get("power_site", "windMps"), stream = ctx.Plan.Get("power_site", "streamMps"), hours = ctx.Plan.Get("power_site", "hours"), use = ctx.Plan.Get("power_site", "useWh");
            float w = 0f; bool vane = FieldParts.Has(dna, "wind_vane");
            foreach (var p in FieldParts.Of(dna, "wind_turbine")) w += HarvestModel.WindW(FieldParts.Spec(p, "areaM2") ?? 0.1f, wind, FieldParts.Spec(p, "efficiency") ?? 0.25f, FieldParts.Spec(p, "powerW") ?? 0f, vane);
            bool any = FieldParts.Has(dna, "wind_turbine", "water_wheel");
            if (FieldParts.Has(dna, "wind_turbine")) res.Assumptions.Add($"風車：風速 {F(wind)} m/s、電力は風速の 3 乗に比例。" + (vane ? "風向き板で、いつも風を向く" : $"風向き板が無いので、風を向くのは {F(K("noVaneShare") * 100f, "0")}% の時間とした"));
            foreach (var p in FieldParts.Of(dna, "water_wheel")) w += HarvestModel.StreamW(FieldParts.Spec(p, "areaM2") ?? 0.01f, stream, FieldParts.Spec(p, "powerW") ?? 0f);
            if (FieldParts.Has(dna, "water_wheel")) res.Assumptions.Add($"水車：流れ {F(stream)} m/s、効率 {F(K("waterWheelEfficiency"))}");
            if (any)
            {
                float store = K("chargeEfficiency"), wh = w * hours * store;
                ctx.AddMetric("sitePowerW", w);
                ctx.AddMetric("siteWh", wh);
                ctx.AddMetric("siteSupplyRatio", wh / Mathf.Max(0.01f, use));
                res.Assumptions.Add($"1 日 {F(hours, "0")} 時間の風や流れを、充電の効率 {F(store)} でためて、使う電気 {F(use)} Wh と比べる");
            }
            if (FieldParts.Has(dna, "windshield", "sail"))
            {
                ctx.AddMetric("behindShieldMps", HarvestModel.BehindShieldMps(wind));
                res.Assumptions.Add($"風よけの、高さの 2 倍だけ後ろの風。すき間のない板で、風の {F(K("shieldLeak") * 100f, "0")}% が残るとした");
            }
            res.Limits.Add("風や流れの強さの変化、台風、流れてくるごみは扱わない");
        }

        // ================= 温めて調理する =================
        static void Cook(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float kg = plan.Get("food", "massKg"), t0 = plan.Get("food", "startC"), t1 = plan.Get("food", "targetC");
            if (dna.FindBehavior("heat_cook") != null)
            {
                float p = dna.GetParameter("heat_cook", "powerW", 500f), set = dna.GetParameter("heat_cook", "targetC", 180f), rpm = dna.GetParameter("stir", "rpm", 0f);
                var pot = FieldParts.Of(dna, "pot").FirstOrDefault() ?? FieldParts.Target(dna, "heat_cook");
                float d = pot == null ? 0.18f : Mathf.Min(Mathf.Abs(pot.Scale.x), Mathf.Abs(pot.Scale.z)), area = Mathf.PI * 0.25f * d * d;
                bool lid = FieldParts.Has(dna, "lid");
                var r = CookModel.Evaluate(p, set, area, kg, t0, t1, lid, rpm);
                ctx.AddMetric("cookMinutes", r.Minutes);
                ctx.AddMetric("unevenC", r.UnevenC);
                ctx.AddMetric("scorchMarginC", r.ScorchMarginC);
                ctx.BlockPowerW += p;
                res.Assumptions.Add($"{F(kg)} kg の食べ物を {F(t0, "0")} °C から {F(t1, "0")} °C へ、{F(p, "0")} W（中身に届くのは {F(K("cookEfficiency") * 100f, "0")}%）で温める。ふたは{(lid ? "ある" : "ない")}");
                res.Assumptions.Add($"底の直径 {F(d * 100f, "0")} cm、かき混ぜは{(rpm > 0f ? $" {F(rpm, "0")} 回/分" : "なし")} → 上と下の差 {F(r.UnevenC, "0")} °C、底は {F(r.BottomC, "0")} °C。焦げ始めは {F(K("scorchC"), "0")} °C");
                if (!r.Reaches) res.Limits.Add("電力か設定温度が足りず、目標の温度に届かない");
                res.Limits.Add("食べ物の種類・形・水分が蒸発する分は扱わない。食中毒を防げるかは、この計算では決められない");
            }
            var hood = FieldParts.Of(dna, "range_hood").FirstOrDefault();
            if (hood != null)
            {
                float q = (hood.ModelInfo?.Spec("airflowM3h") ?? 0f) + FieldParts.Of(dna, "fan").Sum(CheckModels.FanMaxM3h), a = Mathf.Abs(hood.Scale.x * hood.Scale.z);
                ctx.AddMetric("hoodRatio", CookModel.HoodRatio(q, a));
                res.Assumptions.Add($"換気フードの風量 {F(q, "0")} m³/時 を、口 {F(a)} m² で湯気をつかまえる風速 {F(K("hoodCaptureMs"))} m/s と比べる");
                if (q <= 0f) res.Limits.Add("この吸い込み口には風を起こす部品がない。ファンを付ける");
            }
            var packs = FieldParts.Of(dna, "heat_store", "ice_pack").ToList();
            if (packs.Count > 0)
            {
                float wh = packs.Sum(p => FieldParts.Spec(p, "heatWh") ?? 0f), temp = packs.Average(p => FieldParts.Spec(p, "tempC") ?? 20f);
                var box = dna.Parts.FirstOrDefault(p => p.Type == "container" || p.Type == "pouch");
                float a = box == null ? 2f * FieldParts.WideFace(packs[0]) : 2f * (Mathf.Abs(box.Scale.x * box.Scale.y) + Mathf.Abs(box.Scale.y * box.Scale.z) + Mathf.Abs(box.Scale.x * box.Scale.z));
                bool ins = FieldParts.Has(dna, "insulation") || box != null && box.MaterialOrDefault == "foam";
                ctx.AddMetric("packHours", CookModel.PackHours(wh, a, temp - 20f, ins));
                res.Assumptions.Add($"蓄熱材・保冷剤 {packs.Count} 個で {F(wh, "0")} Wh（{F(temp, "0")} °C）。囲い {F(a)} m²、断熱は{(ins ? "ある" : "ない")}。まわりは 20 °C");
            }
        }

        // ================= 読む・見る =================
        static void Read(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float ch = plan.Get("reading", "charMm"), d = plan.Get("reading", "distanceM"), room = plan.Get("reading", "roomLux"), eye = plan.Get("reading", "eyesight");
            float mag = dna.GetParameter("magnify", "magnify", 1f), lm = Lumens(dna), lux = room;
            bool soft = dna.FindBehavior("soften_light") != null;
            var cover = soft ? FieldParts.Target(dna, "soften_light") : FieldParts.Of(dna, "diffuser", "lampshade").FirstOrDefault();
            float tau = soft ? dna.GetParameter("soften_light", "transmission", 0.6f) : cover != null ? FieldParts.Spec(cover, "transmission") ?? 0.6f : 1f;
            if (lm > 0f)
            {
                var lamp = FieldParts.Of(dna, "light").FirstOrDefault();
                float area = cover != null ? FieldParts.WideFace(cover) : Mathf.Min(0.002f, lamp == null ? 0.001f : FieldParts.WideFace(lamp)); // むき出しの LED は小さな点で光る
                lux = ReadModel.PageLux(lm, tau, d, room);
                ctx.AddMetric("glareRatio", ReadModel.GlareRatio(lm, tau, area));
                ctx.AddMetric("pageLux", lux);
                res.Assumptions.Add($"光 {F(lm, "0")} lm が、{(cover != null ? $"{Name(cover)}（{F(tau * 100f, "0")}% 通す・{F(area * 10000f, "0")} cm²）" : "むき出しのまま")}で光る。手元の明るさは光から {F(d, "0.0")} m で {F(lux, "0")} lx");
            }
            ctx.AddMetric("readRatio", ReadModel.ReadDistanceM(ch, mag, eye, lux) / Mathf.Max(0.05f, d));
            res.Assumptions.Add($"視力 {F(eye)} の人が {F(ch, "0.#")} mm の文字を{(mag > 1f ? $" {F(mag, "0.0")} 倍に大きくして" : "そのまま")}読む。見分けられる大きさの {F(K("readComfort"), "0.0")} 倍を、らくに読める大きさとした");
            var br = FieldParts.Of(dna, "braille_display").FirstOrDefault();
            if (br != null) { ctx.AddMetric("touchChars", Mathf.Floor(Mathf.Abs(br.Scale.x) * 1000f * 0.6f / K("brailleCellMm"))); res.Assumptions.Add($"点字 1 マスの幅 {F(K("brailleCellMm"), "0.0")} mm、表示面は部品の幅の 6 割"); }
            var mi = FieldParts.Of(dna, "mirror").FirstOrDefault();
            if (mi != null) ctx.AddMetric("mirrorDeg", ReadModel.MirrorDeg(Mathf.Abs(mi.Scale.x), d, Mathf.Min(Mathf.Abs(mi.Scale.z), Mathf.Abs(mi.Scale.y)) > Mathf.Abs(mi.Scale.x) * 0.1f));
            res.Limits.Add("目の病気、色の見分け、文字の形、紙の色は扱わない");
        }

        static float Lumens(InventionDna dna) => dna.FindBehavior("illuminate") != null ? dna.GetParameter("illuminate", "lumens", 150f)
            : FieldParts.Of(dna, "light").Sum(p => FieldParts.Spec(p, "lumens") ?? 0f);

        // ================= 電気をつなぐ =================
        static void Electric(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            float len = ctx.Plan.Get("circuit", "cableM"), extra = ctx.Plan.Get("circuit", "extraW");
            var use = dna.Parts.Select(p => (p, w: FullPower(dna, p))).Where(x => x.w > 0f).ToList();
            float w = use.Sum(x => x.w) + extra, volt = Volt(dna, out string from);
            var cable = FieldParts.Of(dna, "cable").FirstOrDefault();
            float ca = cable != null ? FieldParts.Spec(cable, "currentA") ?? 5f : 5f;
            var r = CircuitModel.Evaluate(w, volt, len, ca);
            res.Assumptions.Add($"全部を同時に動かす電力 {F(w, "0.0")} W（{string.Join("・", use.OrderByDescending(x => x.w).Take(3).Select(x => $"{Name(x.p)} {F(x.w, "0.0")} W"))}{(extra > 0f ? $"・足した分 {F(extra, "0")} W" : "")}）÷ {F(volt, "0.0")} V（{from}）＝ {F(r.Amp, "0.00")} A");
            var limits = FieldParts.Of(dna, FieldCatalog.CurrentParts).Select(p => (p, a: FieldParts.Spec(p, "currentA"))).Where(x => x.a.HasValue).OrderBy(x => x.a.Value).ToList();
            if (limits.Count > 0)
            {
                ctx.AddMetric("currentMargin", Mathf.Min(100000f, limits[0].a.Value / Mathf.Max(1e-4f, r.Amp)));
                res.Assumptions.Add($"流せる電流がいちばん小さいのは{Name(limits[0].p)}の {F(limits[0].a.Value, "0.#")} A");
                if (limits[0].a.Value < r.Amp) res.Limits.Add($"{Name(limits[0].p)}に、決められた電流より多く流れて熱くなる");
            }
            if (cable != null) { ctx.AddMetric("voltageDropPct", r.DropPct); res.Assumptions.Add($"配線 {F(len, "0.0")} m を往復。太さは、流せる電流 {F(ca, "0")} A から {F(ca / K("cableAPerMm2"), "0.0")} mm² とみなす"); }
            var fuse = FieldParts.Of(dna, "fuse").FirstOrDefault();
            if (fuse != null)
            {
                float rated = FieldParts.Spec(fuse, "currentA") ?? 5f;
                ctx.AddMetric("fuseSec", CircuitModel.FuseSec(r.ShortA, rated));
                res.Assumptions.Add($"ショートすると {F(r.ShortA, "0")} A が流れ、{F(rated, "0.#")} A のヒューズが切れる");
            }
            else if (FieldParts.Has(dna, "battery")) res.Limits.Add("ヒューズの部品が無いので、ショートしたときに切れる仕組みが無い");
            var stop = FieldParts.Of(dna, "emergency_stop").FirstOrDefault();
            if (stop != null) ctx.AddMetric("emergencyStopSec", dna.GetParameter("protect_circuit", "stopSec", 0.2f));
            var ant = FieldParts.Of(dna, "antenna").Select(p => FieldParts.Spec(p, "rangeM") ?? 0f).DefaultIfEmpty(0f).Max();
            if (ant > 0f) { ctx.AddMetric("linkM", ant); res.Assumptions.Add("電波が届く距離は、見通しのよい場所での品番の目安。壁や木があると短くなる"); }
            ctx.BlockPowerW += w;
            res.Limits.Add("動き始めに一瞬だけ流れる大きな電流、熱のこもり、濡れたときは扱わない。家のコンセントの電気を自分でつなぐのは危険で、資格が要る作業もある");
        }

        /// <summary>全部を同時に動かしたときの、部品の電力（W）。動かす機能を決めていないモーターなども、つないで回したときの電力で数える。</summary>
        static float FullPower(InventionDna dna, PartSpec p)
        {
            var c = EnergyModel.PartPower(dna, p);
            if (c.HasValue && c.Value.Watts > 0f) return c.Value.Watts;
            return p.Type == "motor" || p.Type == "leg" || p.Type == "thruster" ? FieldParts.Spec(p, "powerW") ?? 0f : 0f;
        }

        /// <summary>発明の電圧：電圧変換器 → 電池 → コンセントの部品 → 電気を使う部品の仕様 → 5 V。</summary>
        static float Volt(InventionDna dna, out string from)
        {
            foreach (var type in new[] { "voltage_converter", "battery", "power_plug", "hot_plate", "induction_coil", "steam_maker", "range_hood" })
            {
                var p = FieldParts.Of(dna, type).FirstOrDefault();
                // 品番の無いプラグは、100 V で動く部品があれば家のコンセントに直接つなぐ物とみなす（品番の中央値はアダプターの 12 V）
                if (type == "power_plug" && p != null && p.ModelInfo == null && dna.Parts.Any(x => x.ModelInfo != null && (FieldParts.Spec(x, "voltageV") ?? 0f) >= 100f)) { from = "コンセント"; return 100f; }
                float? v = p == null ? null : FieldParts.Spec(p, "voltageV");
                if (v.HasValue) { from = Name(p); return v.Value; }
                if (p != null && type == "power_plug") { from = "コンセント"; return 100f; }
            }
            from = "電源の部品が無いので USB とみなす";
            return 5f;
        }

        // ================= しまう・取り出す =================
        static void Store(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float n = plan.Get("shelf_use", "itemCount"), size = plan.Get("shelf_use", "itemSizeM"), shelf = plan.Get("shelf_use", "shelfM"), user = plan.Get("shelf_use", "userCm");
            ctx.AddMetric("reachMarginM", StoreModel.ReachM(user) - shelf);
            res.Assumptions.Add($"身長 {F(user, "0")} cm の人がらくに手を伸ばせる高さ {F(StoreModel.ReachM(user), "0.00")} m と、置く高さ {F(shelf, "0.00")} m を比べる");
            float vol = 0f;
            foreach (var p in dna.Parts)
            {
                if (p.Type == "container") { var s = p.Scale; vol += Mathf.Abs(s.x * s.y * s.z) * 0.8f * 1000f; }
                else if (p.Type == "basket" || p.Type == "pill_case" || p.Type == "drawer" || p.Type == "trash_bin" || p.Type == "pouch") vol += FieldParts.Spec(p, "volumeL") ?? 0f;
            }
            if (vol > 0f)
            {
                float fit = StoreModel.Fit(vol, size);
                ctx.AddMetric("fitRatio", fit / Mathf.Max(1f, n));
                res.Assumptions.Add($"中の広さ {F(vol, "0.0")} L に、幅 {F(size * 100f, "0")} cm の物が {F(fit, "0")} 個入る（詰められる割合 {F(K("packRatio"))}）");
            }
            bool tag = FieldParts.Has(dna, "ic_tag");
            if (dna.FindBehavior("store_sort") != null || dna.FindBehavior("lock_access") != null)
            {
                float slots = dna.GetParameter("store_sort", "slots", 1f);
                ctx.AddMetric("takeSec", StoreModel.TakeSec(tag ? 1f : n, slots) + (dna.FindBehavior("lock_access") != null ? 0.5f * dna.GetParameter("lock_access", "digits", 4f) * (tag ? 0f : 1f) : 0f));
                res.Assumptions.Add(tag ? "IC タグで場所が分かるので、探す時間は 1 個分とした" : $"{F(slots, "0")} つに分けると、1 か所に {F(Mathf.Max(1f, n / Mathf.Max(1f, slots)), "0.#")} 個。1 個を見分けるのに {F(K("searchSecPerItem"), "0.0")} 秒、平均で半分を見て見つかる");
            }
            if (dna.FindBehavior("lock_access") != null)
            {
                float digits = dna.GetParameter("lock_access", "digits", 4f);
                ctx.AddMetric("guessPct", StoreModel.GuessPct(digits));
                res.Assumptions.Add($"{F(digits, "0")} 桁の番号は {Mathf.Pow(10f, Mathf.Round(digits)):#,0} 通り。3 回試せるとした");
                res.Limits.Add("誕生日など当てやすい番号、こじ開け、番号をのぞき見られることは扱わない");
            }
        }

        // ================= すべる・寄りかかる =================
        static void Slip(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            bool wet = plan.Get("slip_floor", "wet") >= 0.5f; float slope = plan.Get("slip_floor", "slopeDeg"), push = plan.Get("slip_floor", "pushN"), body = plan.Get("slip_floor", "bodyKg");
            if (dna.FindBehavior("prevent_slip") != null)
            {
                float mu = dna.GetParameter("prevent_slip", "friction", 0.7f);
                ctx.AddMetric("slipMargin", SlipModel.Margin(mu, wet, slope));
                res.Assumptions.Add($"{(wet ? "ぬれた" : "乾いた")}床・傾き {F(slope, "0")}°。まさつ {F(mu * (wet ? 1f : K("dryFrictionGain")))} を、歩くのに要る {F(K("walkFrictionNeed"))} と坂の分の合計と比べる（床のすべり抵抗係数 0.4 以上が、多くの指針の目安）");
            }
            if (dna.FindBehavior("support_lean") != null)
            {
                float rated = dna.GetParameter("support_lean", "ratedLoadN", 1000f);
                bool belt = FieldParts.Target(dna, "support_lean")?.Type == "safety_belt";
                float need = belt ? body * RealityModel.Gravity * K("beltG") : push;
                ctx.AddMetric("leanMargin", Mathf.Min(1000f, rated / Mathf.Max(1f, need)));
                res.Assumptions.Add(belt ? $"体重 {F(body, "0")} kg の人が急に止まり、体重の {F(K("beltG"), "0")} 倍の力 {F(need, "0")} N がかかる" : $"寄りかかる力 {F(push, "0")} N（体重の約 {F(push / RealityModel.Gravity, "0")} kg 分）を、支えられる力 {F(rated, "0")} N と比べる");
                res.Limits.Add("取り付ける壁や床の強さ、ねじのゆるみは扱わない");
            }
            var pad = FieldParts.Of(dna, "joint_pad").FirstOrDefault();
            if (pad != null)
            {
                float crush = FieldParts.Spec(pad, "crushM") ?? 0.015f;
                ctx.AddMetric("fallForceKN", SlipModel.FallKN(body, crush));
                res.Assumptions.Add($"立った高さから転ぶと、パッド無しで {F(SlipModel.FallKN(body, 0f), "0.0")} kN、{F(crush * 1000f, "0")} mm つぶれるパッドで {F(SlipModel.FallKN(body, crush), "0.0")} kN。お年寄りの骨が折れ始める目安は約 {F(K("hipLimitKN"), "0.0")} kN");
            }
        }

        // ================= 音をさえぎる =================
        static void Hush(SimContext ctx)
        {
            var dna = ctx.Dna; var res = ctx.Result;
            if (dna.FindBehavior("block_sound") == null) return;
            float level = ctx.Plan.Get("noise_source", "levelDb"), hz = ctx.Plan.Get("noise_source", "hz"), cover = dna.GetParameter("block_sound", "coverPct", 90f);
            var t = FieldParts.Target(dna, "block_sound");
            float down;
            if (t?.Type == "earmuff")
            {
                float rated = FieldParts.Spec(t, "reductionDb") ?? 25f;
                down = HushModel.EarDb(rated, hz, cover);
                res.Assumptions.Add($"{Name(t)}：{F(rated, "0")} dB 下げる。500 Hz より低い音は効きにくい。耳のまわりの {F(cover, "0")}% をすき間なくおおう");
            }
            else
            {
                float m2 = 0f;
                foreach (var p in FieldParts.Of(dna, "sound_panel")) m2 += MassModel.Part(p).Kg / Mathf.Max(0.001f, FieldParts.WideFace(p));
                int n = Mathf.Max(1, FieldParts.Of(dna, "sound_panel").Count());
                down = HushModel.PanelDb(m2 / n, hz, cover);
                res.Assumptions.Add($"板 1 m² の重さ {F(m2 / n, "0.0")} kg、音の高さ {F(hz, "0")} Hz。まわりの {F(cover, "0")}% を囲い、残りのすき間から音がもれる");
            }
            ctx.AddMetric("reductionDb", down);
            ctx.AddMetric("insideDb", level - down);
            res.Assumptions.Add($"まわりの音 {F(level, "0")} dB から {F(down, "0")} dB 下がる");
            res.Limits.Add("骨を伝わる音、部屋の響き、車の音や警報に気づきにくくなる危険は扱わない");
        }

        // ================= 洗って乾かす =================
        static void Laundry(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float kg = plan.Get("laundry", "clothKg"), dirt = plan.Get("laundry", "dirt");
            if (dna.FindBehavior("wash") != null)
            {
                var t = FieldParts.Target(dna, "wash");
                float water = dna.GetParameter("wash", "waterL", 8f), min = dna.GetParameter("wash", "washMin", 15f);
                float act = t?.Type == "sponge" ? 1.3f : t?.Type == "wringer" ? 0.6f : t?.Type == "shower_head" ? 0.4f : 1f;
                ctx.AddMetric("dirtRemovedPct", LaundryModel.RemovedPct(min, act, water, kg, dirt));
                ctx.AddMetric("waterPerKg", water / Mathf.Max(0.01f, kg));
                res.Assumptions.Add($"{F(kg)} kg を水 {F(water, "0.#")} L で {F(min, "0")} 分洗う。こする強さ {F(act, "0.0")}（回転ドラム＝1）、布 1 kg に水 {F(K("washWaterPerKg"), "0")} L で足りるとした");
            }
            if (dna.FindBehavior("dry") != null)
            {
                bool spun = FieldParts.Of(dna, "rotary_drum").Any(p => (FieldParts.Spec(p, "rpm") ?? 0f) >= 400f), wrung = FieldParts.Has(dna, "wringer");
                float left = spun ? 0.5f : wrung ? 0.8f : 1.2f, air = dna.GetParameter("dry", "airSpeed", 0.5f), dry = FieldParts.Sum(dna, "waterL", "desiccant");
                var r = LaundryModel.Dry(kg, left, dry, plan.Get("laundry", "airC"), plan.Get("laundry", "humidityPct"), air);
                ctx.AddMetric("dryHours", r.Hours);
                res.Assumptions.Add($"布に残る水は、{(spun ? "脱水して" : wrung ? "しぼり器で" : "手でしぼって")}布の重さの {F(left, "0.0")} 倍 → {F(r.WaterL)} L。気温 {F(plan.Get("laundry", "airC"), "0")} °C・湿度 {F(plan.Get("laundry", "humidityPct"), "0")}%・風 {F(air, "0.0")} m/s で 1 時間に {F(r.RateLh)} L 乾く");
            }
            res.Limits.Add("布の種類・厚み、洗剤、部屋の湿度が上がること、日ざしは扱わない");
        }

        // ================= 留守のあいだ世話をする =================
        static void Away(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            float days = plan.Get("away", "days"), plants = plan.Get("away", "plants"), ml = plan.Get("away", "plantMl"), pet = plan.Get("away", "petKg");
            bool green = dna.FindBehavior("grow") != null || FieldParts.Has(dna, "potting_soil", "hydro_tray", "planter", "sprinkler"), animal = FieldParts.Has(dna, "pet_bowl", "hopper", "pet_collar", "pet_leash", "perch");
            if (!green) plants = 0f;
            if (!animal) pet = 0f;
            // 器は、ホッパーがあればえさ、2 つ以上あれば半分ずつ水とえさ、1 つだけなら水の器とみなす
            float bowl = FieldParts.Sum(dna, "volumeL", "pet_bowl"); int bowls = FieldParts.Of(dna, "pet_bowl").Count(); bool hopper = FieldParts.Has(dna, "hopper");
            float store = (dna.FindBehavior("grow") != null ? dna.GetParameter("grow", "waterStoreL", 0f) : FieldParts.Sum(dna, "waterL", "potting_soil", "hydro_tray"))
                + FieldParts.Sum(dna, "volumeL", "tank") + (hopper ? 0f : bowls >= 2 ? bowl * 0.5f : bowl);
            if (store > 0f && (plants > 0f || pet > 0f))
            {
                float d = AwayModel.WaterDays(store, plants, ml, pet);
                ctx.AddMetric("waterDaysRatio", d / Mathf.Max(1f, days));
                res.Assumptions.Add($"ためた水 {F(store, "0.0")} L。1 日に、{(plants > 0f ? $"植物 {F(plants, "0")} 株 × {F(ml, "0")} mL" : "")}{(plants > 0f && pet > 0f ? "、" : "")}{(pet > 0f ? $"ペット {F(pet, "0")} kg × {F(K("petWaterMlKg"), "0")} mL" : "")} を使う → {F(d, "0.0")} 日もつ");
            }
            float feed = hopper ? FieldParts.Sum(dna, "volumeL", "hopper") : bowls >= 2 ? bowl * 0.5f : 0f;
            if (feed > 0f && pet > 0f)
            {
                float d = AwayModel.FeedDays(feed, pet);
                ctx.AddMetric("feedDaysRatio", d / Mathf.Max(1f, days));
                res.Assumptions.Add($"えさは {F(feed, "0.0")} L（1 L で {F(K("feedKgPerL"), "0.0")} kg）。1 日に体重 1 kg あたり {F(K("petFeedGKg"), "0")} g 食べる → {F(d, "0.0")} 日もつ");
            }
            var gh = FieldParts.Of(dna, "greenhouse_cover").FirstOrDefault();
            if (gh != null)
            {
                var s = gh.Scale; float foot = Mathf.Abs(s.x * s.z), side = 2f * Mathf.Abs(s.y) * (Mathf.Abs(s.x) + Mathf.Abs(s.z));
                ctx.AddMetric("greenhouseGainC", AwayModel.GreenhouseGainC(FieldParts.Spec(gh, "transmission") ?? 0.85f, foot, foot + side));
                res.Assumptions.Add($"温室の中：晴れた冬の昼の日ざし {F(K("winterSunWm2"), "0")} W/m²。夜は外と同じ温度まで下がる");
            }
            // 引っかかると外れる首輪（50 N 未満）は、首が締まらないように外れるのが正しいので、支える強さの計算に入れない
            if (FieldParts.Of(dna, "pet_collar").Any(p => (FieldParts.Spec(p, "forceN") ?? 0f) < 50f)) res.Assumptions.Add("引っかかると外れる首輪は、首が締まらないように外れる物なので、支える強さの計算に入れない");
            var holds = FieldParts.Of(dna, "pet_collar", "pet_leash").Select(p => (p, n: FieldParts.Spec(p, "forceN") ?? 0f)).Where(x => x.n >= 50f)
                .Concat(FieldParts.Of(dna, "perch").Select(p => (p, n: (FieldParts.Spec(p, "loadKg") ?? 0f) * RealityModel.Gravity * K("leashPullG")))).OrderBy(x => x.n).ToList();
            if (holds.Count > 0 && pet > 0f)
            {
                float pull = pet * RealityModel.Gravity * K("leashPullG");
                ctx.AddMetric("petHoldRatio", holds[0].n / Mathf.Max(0.1f, pull));
                res.Assumptions.Add($"{F(pet, "0")} kg のペットが、体重の {F(K("leashPullG"), "0")} 倍の力 {F(pull, "0")} N で引く。いちばん弱い{Name(holds[0].p)}で比べる");
            }
            res.Limits.Add("水やえさが傷むこと、病気、脱走は扱わない。長い留守のときは、人に世話を頼む");
        }

        // ================= 鳴らす・遊ぶ =================
        static void Play(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            if (dna.FindBehavior("play_tone") != null)
            {
                var t = FieldParts.Target(dna, "play_tone");
                float hz = dna.GetParameter("play_tone", "pitchHz", 440f), n = dna.GetParameter("play_tone", "strikeN", 3f), d = plan.Get("play", "listenerM");
                float cent = PlayModel.CentError(hz, out string note);
                ctx.AddMetric("pitchErrorCent", cent);
                ctx.AddMetric("toneDb", PlayModel.ToneDb(t?.ModelInfo?.Spec("db"), n, d));
                res.Assumptions.Add($"{F(hz, "0")} Hz は「{note}」から {F(cent, "0")} セントずれている（100 セントで半音）。{F(n, "0.0")} N で鳴らし、{F(d, "0.0")} m 先で聞く");
            }
            if (dna.FindBehavior("play_control") != null)
            {
                var t = FieldParts.Target(dna, "play_control");
                float ms = dna.GetParameter("play_control", "delayMs", 20f) + (FieldParts.Spec(t, "delayMs") ?? 0f), beat = 60000f / Mathf.Max(1f, plan.Get("play", "bpm"));
                ctx.AddMetric("responseMs", ms);
                res.Assumptions.Add($"押してから動くまで {F(ms, "0")} ミリ秒（部品の遅れを足した値）。曲の 1 拍は {F(beat, "0")} ミリ秒で、その {F(ms / beat * 100f, "0")}%");
            }
            var sw = FieldParts.Of(dna, "swing_seat").FirstOrDefault();
            if (sw != null)
            {
                float kg = plan.Get("play", "playerKg"), cap = FieldParts.Spec(sw, "loadKg") ?? 50f;
                ctx.AddMetric("swingLoadRatio", cap / Mathf.Max(0.1f, kg * K("swingLoadFactor")));
                res.Assumptions.Add($"{F(kg, "0")} kg の人が乗ってゆれると、いちばん下で重さが {F(K("swingLoadFactor"), "0")} 倍になる。座面が支えられる重さ {F(cap, "0")} kg と比べる");
            }
            res.Limits.Add("楽器の箱の響き、人の演奏の上手さ、つるす枠やひもの強さは扱わない");
        }
    }
}
