using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// 機能 第3弾（2026-12-01）：巻き上げる・ベルトで運ぶ・台を回す・ふくらませる・発電する・折りたたむ・止める と、部品の表の残り 20 種類。
    /// 式は手計算と比べ、実験は標準の候補で動くこと・合否・改良の案・電力を確かめる（docs/blocks.md 17章）。
    /// </summary>
    public class FunctionBatch3Tests
    {
        static readonly string[] NewTypes = { "winch", "rope", "conveyor", "turntable", "brake", "solenoid", "scissor_lift", "weight", "airbag", "tray", "pouch",
            "hand_generator", "piezo", "power_plug", "helmet_shell", "glove", "shoe_sole", "garment", "planter", "umbrella_frame" };
        static readonly string[] NewBehaviors = { "hoist", "convey", "rotate_table", "inflate", "generate_power", "fold", "brake_stop" };

        static InventionDna Dna(string mount, string parts, string behaviors, bool body = true)
        {
            string bodyPart = body ? @"{ ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0.1, 0], ""scale"": [0.2, 0.2, 0.2] }, " : "";
            string json = $@"{{ ""schemaVersion"": 3, ""id"": ""f3-{mount}"", ""name"": ""テスト"", ""purpose"": ""テスト"", ""tags"": [""daily""], ""mount"": ""{mount}"",
  ""parts"": [ {bodyPart}{parts} ],
  ""behaviors"": [ {behaviors} ], ""revision"": 1, ""parentRevision"": null }}";
            var r = DnaJson.Parse(json);
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static string Part(string id, string type, float x, float y, float z, float px = 0f, float py = 0.25f, float pz = 0.12f, string extra = "") =>
            $@"{{ ""id"": ""{id}"", ""type"": ""{type}"", ""position"": [{px}, {py}, {pz}], ""scale"": [{x}, {y}, {z}]{extra} }}";
        static string Model(string id) => $@", ""model"": ""{id}""";
        static string Beh(string type, string target, string pars) => $@"{{ ""type"": ""{type}"", ""targetPart"": ""{target}"", ""parameters"": {{ {pars} }} }}";

        /// <summary>rope が null なら、品番のない太さ 1.5 mm の繊維のひも（切れる力 2.25 × 0.15 kN = 338 N）。</summary>
        static InventionDna Hoist(string rope = "rope-nylon6", float load = 20f) => Dna("fixed",
            Part("winch", "winch", 0.16f, 0.09f, 0.08f, 0f, 0.05f, 0f, Model("winch-mini"))
            + ", " + (rope != null ? Part("rope", "rope", 0.006f, 1f, 0.006f, 0f, 0.6f, 0.1f, Model(rope)) : Part("rope", "rope", 0.0015f, 1f, 0.0015f, 0f, 0.6f, 0.1f))
            + ", " + Part("pulley", "gear", 0.05f, 0.015f, 0.05f, 0f, 1.2f, 0.1f, Model("gear-pulley")),
            Beh("hoist", "winch", $@"""maxLoadKg"": {load}, ""speed"": 0.1"), body: false);
        static InventionDna Conveyor(float speed = 0.2f, float incline = 0f) => Dna("ground",
            Part("belt", "conveyor", 0.3f, 0.12f, 1f, 0f, 0.06f, 0f, Model("cnv-100")),
            Beh("convey", "belt", $@"""beltSpeed"": {speed}, ""inclineDeg"": {incline}"), body: false);
        static InventionDna Turntable(float rpm = 5f, string model = "tt-photo") => Dna("ground",
            Part("tt", "turntable", 0.4f, 0.05f, 0.4f, 0f, 0.025f, 0f, model != null ? Model(model) : ""),
            Beh("rotate_table", "tt", $@"""rpm"": {rpm}"), body: false);
        static InventionDna Airbag(string bag = "bag-gas", bool pump = false, float kpa = 2f, float sec = 0.05f) => Dna("hand",
            Part("case", "body", 0.08f, 0.16f, 0.01f, 0f, 0f, 0f) + ", " + Part("bag", "airbag", 0.3f, 0.12f, 0.3f, 0f, -0.08f, 0f, Model(bag))
            + (pump ? ", " + Part("pump", "pump", 0.03f, 0.025f, 0.05f, 0f, 0.05f, 0f, Model("pump-air")) : ""),
            Beh("inflate", "bag", $@"""pressureKPa"": {kpa}, ""inflateSec"": {sec}"), body: false);
        static InventionDna CrankLight(float minutes = 10f) => Dna("hand",
            Part("gen", "hand_generator", 0.1f, 0.07f, 0.06f, 0f, 0f, 0f, Model("gen-crank5")) + ", " + Part("bat", "battery", 0.05f, 0.02f, 0.03f, 0f, 0f, 0.05f)
            + ", " + Part("lamp", "light", 0.03f, 0.03f, 0.03f, 0f, 0f, 0.09f),
            Beh("illuminate", "lamp", @"""lumens"": 100, ""beamAngleDeg"": 60, ""tiltDeg"": 30") + ", " + Beh("generate_power", "gen", $@"""useMinutes"": {minutes}"), body: false);
        static InventionDna Umbrella(string model = "umb-fold3a", float sections = 3f) => Dna("hand",
            Part("frame", "umbrella_frame", 0.95f, 0.55f, 0.95f, 0f, 0.3f, 0f, Model(model)) + ", " + Part("canopy", "canopy", 0.95f, 0.15f, 0.95f, 0f, 0.55f, 0f, @", ""shape"": ""dome"""),
            Beh("fold", "frame", $@"""sections"": {sections}, ""openSec"": 1"), body: false);
        /// <summary>heavy：底に 5 kg のおもりを積む。</summary>
        static InventionDna Cart(float force = 200f, string target = "c1", bool heavy = false) => Dna("ground",
            Part("basket", "container", 0.4f, 0.3f, 0.5f, 0f, 0.4f, 0f)
            + (heavy ? ", " + Part("wt", "weight", 0.14f, 0.04f, 0.115f, 0f, 0.27f, 0f, Model("wt-5kg")) : "")
            + ", " + Part("c1", "caster", 0.075f, 0.1f, 0.075f, 0.17f, 0.05f, 0.22f) + ", " + Part("c2", "caster", 0.075f, 0.1f, 0.075f, -0.17f, 0.05f, 0.22f)
            + ", " + Part("c3", "caster", 0.075f, 0.1f, 0.075f, 0.17f, 0.05f, -0.22f) + ", " + Part("c4", "caster", 0.075f, 0.1f, 0.075f, -0.17f, 0.05f, -0.22f)
            + ", " + Part("brk", "brake", 0.03f, 0.04f, 0.05f, 0f, 0.1f, -0.22f),
            Beh("brake_stop", target, $@"""brakeForceN"": {force}"), body: false);

        static CourseRun Run(InventionDna dna, ExperimentPlan p)
        {
            var errors = new List<string>();
            ExperimentPlanJson.Validate(p, dna, errors);
            Assert.IsEmpty(errors, string.Join(" / ", errors));
            return ScenarioRunner.RunPlan(dna, PlanEditor.Clone(p));
        }

        static CourseRun RunCandidate(InventionDna dna, string scenario, string metric)
        {
            foreach (var c in PlanCandidates.Standard(dna).Where(x => x.Plan.Scenario == scenario))
            {
                var run = Run(dna, c.Plan);
                if (run.Result.Metric(metric) != null) return run;
            }
            Assert.Fail($"{scenario} で {metric} を測る候補がない（{string.Join("、", PlanCandidates.Standard(dna).Select(x => x.Title))}）");
            return null;
        }

        static float V(CourseRun run, string key) => run.Result.Metric(key)?.Value ?? float.NaN;
        static string All(CourseRun run) => run.Result.Criteria + " | " + string.Join(" ", run.Result.Metrics.Select(m => m.Key + "=" + m.Display)) + " | " + string.Join(" / ", run.Result.Limits);

        static void FailsThenFixes(InventionDna dna, CourseRun run, string metric)
        {
            Assert.IsFalse(run.Result.Passed == true, All(run));
            var fixes = FixSuggestions.For(dna, run.Result, 3);
            Assert.IsTrue(fixes.Any(f => f.Metric == metric && f.PassesAll), metric + "：" + string.Join(" / ", fixes.Select(f => f.Title + "：" + f.Detail)));
        }

        // ---------- カタログ ----------

        [Test] public void Catalog_NewPartsAndBehaviorsAreRegistered()
        {
            foreach (var t in NewTypes)
            {
                var info = LabCatalog.Part(t);
                Assert.IsNotNull(info, t);
                Assert.IsTrue(LabCatalog.PartGroups.Any(g => g.Id == info.Group), $"{t} のまとまり {info.Group}");
                Assert.GreaterOrEqual(PartModels.OfType(t).Count(), 3, t + " の品番");
                foreach (var m in PartModels.OfType(t)) Assert.AreEqual(info.DefaultShape, m.Shape, m.Id + " の形はキットの形と同じ");
            }
            foreach (var b in NewBehaviors)
            {
                var info = LabCatalog.Behavior(b);
                Assert.IsNotNull(info, b);
                Assert.IsTrue(info.ExposeToAi, b);
                foreach (var t in info.AllowedTargetTypes) Assert.IsNotNull(LabCatalog.Part(t), $"{b} の対象 {t}");
            }
            Assert.AreEqual(201, LabCatalog.PartTypes.Length, "部品の種類 54 + 16 + 20 + 靴 + 分野の 110（2026-12-25）");
            Assert.Contains("scissor_lift", LabCatalog.Behavior("lift_load").AllowedTargetTypes);
            Assert.Contains("solenoid", LabCatalog.Behavior("open_close").AllowedTargetTypes);
            Assert.Contains("helmet_shell", LabCatalog.Behavior("impact_cushion").AllowedTargetTypes);
            Assert.Contains("shoe", LabCatalog.Behavior("impact_cushion").AllowedTargetTypes);
            Assert.AreEqual(4, PartModels.OfType("shoe").Count(), "スニーカー・長靴・安全靴・サンダル");
        }

        // ---------- 式（手計算） ----------

        [Test] public void Hoist_Convey_Spin_MatchHandCalculation()
        {
            // 10 kg を 0.1 m/s で 1.5 m：15 秒、電力 10 × 9.81 × 0.1 ÷ 0.6 = 16.3 W。ナイロン 6 mm の 6000 N ÷ (98.1 × 5) = 12.2
            var h = HoistModel.Evaluate(20f, 0.1f, 10f, 1.5f, 6000f);
            Assert.AreEqual(15f, h.TimeSec, 1e-3f);
            Assert.AreEqual(10f * RealityModel.Gravity * 0.1f / 0.6f, h.PowerW, 1e-2f);
            Assert.AreEqual(6000f / (10f * RealityModel.Gravity * 5f), h.RopeSafetyRatio, 1e-3f);
            Assert.IsFalse(HoistModel.Evaluate(5f, 0.1f, 10f, 1.5f, 6000f).CanLift);
            // 太さで決める：鉄 3 mm は 9 × 0.5 kN = 4500 N、繊維 3 mm は 1350 N
            var wire = Dna("fixed", Part("winch", "winch", 0.16f, 0.09f, 0.08f, 0f, 0.05f, 0f) + ", " + Part("rope", "rope", 0.003f, 1f, 0.003f, extra: @", ""material"": ""steel"""),
                Beh("hoist", "winch", @"""maxLoadKg"": 10, ""speed"": 0.1"), body: false);
            Assert.AreEqual(4500f, HoistModel.RopeBreakN(wire, out _), 1f);
            // 長さ 15 cm の物を 22.5 cm おき・0.2 m/s：1 分に 53.3 個。1 m のベルトに 4 個 × 0.5 kg = 2 kg
            var c = ConveyModel.Evaluate(0.2f, 0f, 1f, 0.5f, 0.15f, 20f, 20f);
            Assert.AreEqual(0.2f * 60f / 0.225f, c.PerMin, 1e-2f);
            Assert.AreEqual(4f, c.OnBelt);
            Assert.AreEqual(0.1f, c.LoadRatio, 1e-4f);
            Assert.IsTrue(ConveyModel.Evaluate(0.2f, 30f, 1f, 0.5f, 0.15f, 20f, 20f).Slips, "tan30° = 0.58 > 摩擦 0.5");
            // 直径 40 cm に 15 cm の物：中心から 12.5 cm。10 回/分 → 外へ 0.137 m/s²、回り始め 0.131 → 合わせて 0.19。0.5 × 9.81 ÷ 0.19 = 25.9
            var s = SpinModel.Evaluate(10f, 0.4f, 1f, 0.15f, 20f);
            float w = 10f * 2f * Mathf.PI / 60f, ac = w * w * 0.125f, at = w * 0.125f / 1f;
            Assert.AreEqual(0.125f, s.RadiusM, 1e-4f);
            Assert.AreEqual(0.5f * RealityModel.Gravity / Mathf.Sqrt(ac * ac + at * at), s.SlideMargin, 1e-2f);
            Assert.AreEqual(6f, s.TurnSec, 1e-4f);
            Assert.AreEqual(20f, s.LoadRatio, 1e-4f);
        }

        [Test] public void Inflate_Generate_Fold_Brake_MatchHandCalculation()
        {
            // 1 m から落ちるのに 0.452 秒。0.1 秒で気づき 0.06 秒でふくらむ → 余裕 0.29 秒
            var i = InflateModel.Evaluate(8f, 0.06f, 0.1f, 0.072f, 0.12f, 0.5f, 1f);
            Assert.AreEqual(Mathf.Sqrt(2f / RealityModel.Gravity), i.FallSec, 1e-4f);
            Assert.AreEqual(i.FallSec - 0.16f, i.MarginSec, 1e-4f);
            // 8 kPa × 0.072 m² = 576 N で 0.5 kg を止める：減速 1142 m/s²、止まるまで 19.62 ÷ 2284 = 8.6 mm（使える厚み 9.6 cm）
            Assert.AreEqual(576f, i.ForceN, 0.1f);
            Assert.IsFalse(i.BottomedOut);
            Assert.AreEqual(576f * 1.3f / (0.5f * RealityModel.Gravity), i.PeakG, 0.5f);
            // 間に合わない：硬い床
            Assert.IsFalse(InflateModel.Evaluate(8f, 2f, 0.1f, 0.072f, 0.12f, 0.5f, 1f).Inflated);
            // 手回し 5 W を 10 分・効率 0.7 → 0.583 Wh。圧電 3 mJ × 1000 歩 × 0.7 = 0.000583 Wh
            var g = GenerateModel.Evaluate(CrankLight(10f), 10f);
            Assert.AreEqual(5f * 10f / 60f * 0.7f, g.CrankWh, 1e-4f);
            // 3 段の傘の骨：（キャノピーを含む）高さと半径の長い方 ÷ 3 ＋ つなぎ目 0.03 × 2。ワンタッチで 1 秒
            var u = Umbrella();
            FoldModel.Bounds(u, out var size);
            var f = FoldModel.Evaluate(u, u.FindPart("frame"), 3f, 0.3f);
            Assert.AreEqual(Mathf.Max(size.y, size.x * 0.5f) / 3f + 0.06f, f.FoldedM, 1e-3f);
            Assert.AreEqual(1f, f.DeploySec, 1e-4f);
            Assert.AreEqual(1, FoldModel.Evaluate(Umbrella("umb-long"), Umbrella("umb-long").FindPart("frame"), 3f, 1f).Sections, "長傘はたためない");
            // 10 kg・4.76°：下へ引く力 8.14 N。摩擦 0.7 × 97.8 × 0.5 = 34.2 N ＞ ブレーキ 20 N → 余裕 2.46
            var b = BrakeModel.Evaluate(10f, 4.76f, 20f, 0.5f, 1f);
            float th = 4.76f * Mathf.Deg2Rad;
            Assert.AreEqual(10f * RealityModel.Gravity * Mathf.Sin(th), b.PullN, 1e-3f);
            Assert.AreEqual(20f / b.PullN, b.HoldRatio, 1e-3f);
            float dec = 20f / 10f - RealityModel.Gravity * Mathf.Sin(th);
            Assert.AreEqual(1f * 0.3f + 1f / (2f * dec), b.StopM, 1e-3f);
        }

        // ---------- 標準の実験の候補で動くこと・合否・改良の案 ----------

        [Test] public void Hoist_LiftTask_RopeStrength()
        {
            var ok = RunCandidate(Hoist(), ExperimentCatalog.LiftTask, "ropeSafetyRatio");
            Assert.IsTrue(ok.Result.Passed == true, All(ok));
            Assert.AreEqual(1.5f / 0.1f, V(ok, "liftTime"), 1e-2f);
            var thin = Hoist(null);
            FailsThenFixes(thin, RunCandidate(thin, ExperimentCatalog.LiftTask, "ropeSafetyRatio"), "ropeSafetyRatio");
        }

        [Test] public void Convey_Stand_ItemsPerMinute()
        {
            var ok = RunCandidate(Conveyor(0.2f), ExperimentCatalog.Stand, "conveyRatio");
            Assert.IsTrue(ok.Result.Passed == true, All(ok));
            var slow = Conveyor(0.04f);
            FailsThenFixes(slow, RunCandidate(slow, ExperimentCatalog.Stand, "conveyRatio"), "conveyRatio");
            var steep = Conveyor(0.2f, 30f);
            FailsThenFixes(steep, RunCandidate(steep, ExperimentCatalog.Stand, "conveyRatio"), "conveyRatio");
        }

        [Test] public void Spin_Stand_SlideAndLoad()
        {
            var ok = RunCandidate(Turntable(5f), ExperimentCatalog.Stand, "slideMargin");
            Assert.IsTrue(ok.Result.Passed == true, All(ok));
            var fast = Turntable(60f, null); // 品番の上限（回/分）で丸めないよう、品番なし
            var run = RunCandidate(fast, ExperimentCatalog.Stand, "slideMargin");
            Assert.Less(V(run, "slideMargin"), 1f);
            FailsThenFixes(fast, run, "slideMargin");
        }

        [Test] public void Inflate_DropTest_InTimeAndImpact()
        {
            var gas = RunCandidate(Airbag(), ExperimentCatalog.DropTest, "inflateMarginSec");
            Assert.IsTrue(gas.Result.Passed == true, All(gas));
            Assert.Greater(V(gas, "inflateMarginSec"), 0f);
            // ポンプ 2 L/分で 20 L の袋は 10 分かかる：間に合わない（改良の案はふくらむ時間では届かないので、合格の案は出なくてよい）
            var pumped = Airbag("bag-air20", pump: true, sec: 0.5f);
            var slow = RunCandidate(pumped, ExperimentCatalog.DropTest, "inflateMarginSec");
            Assert.Less(V(slow, "inflateMarginSec"), 0f, All(slow));
            Assert.IsFalse(slow.Result.Passed == true);
            // 圧力が低すぎて底つき → 圧力を上げる案
            var soft = Airbag(kpa: 0.5f);
            var softRun = RunCandidate(soft, ExperimentCatalog.DropTest, "peakImpactG");
            FailsThenFixes(soft, softRun, "peakImpactG");
        }

        [Test] public void Generate_DailyUse_SelfPower()
        {
            var light = CrankLight(10f);
            var run = RunCandidate(light, ExperimentCatalog.DailyUse, "selfPowerRatio");
            Assert.Less(V(run, "selfPowerRatio"), 1f, All(run));
            Assert.Greater(V(run, "generatedWh"), 0f);
            FailsThenFixes(light, run, "selfPowerRatio");
            // 電源プラグ：電池の持ちは制限にならない
            var plugged = Dna("fixed", Part("plug", "power_plug", 0.05f, 0.04f, 0.035f, extra: Model("plug-12v")) + ", " + Part("fan", "fan", 0.12f, 0.12f, 0.04f, 0f, 0.3f, 0f),
                Beh("blow_air", "fan", @"""airSpeed"": 4"));
            var e = EnergyModel.Evaluate(plugged, 4f, 20f, 0f);
            Assert.IsTrue(e.Plugged);
            Assert.AreEqual(EnergyModel.MaxDays, e.ChargeDays);
            Assert.IsFalse(e.NoBattery);
        }

        [Test] public void Fold_Stand_BagAndDeploy()
        {
            var ok = RunCandidate(Umbrella(), ExperimentCatalog.Stand, "bagFitRatio");
            Assert.IsTrue(ok.Result.Passed == true, All(ok));
            var lng = Umbrella("umb-long", 1f);
            FailsThenFixes(lng, RunCandidate(lng, ExperimentCatalog.Stand, "bagFitRatio"), "bagFitRatio");
        }

        [Test] public void Brake_ClimbSlope_HoldsWithoutDrive()
        {
            var ok = RunCandidate(Cart(200f, "brk"), ExperimentCatalog.ClimbSlope, "slopeHoldRatio");
            Assert.IsTrue(ok.Result.Passed == true, All(ok));
            Assert.IsNull(ok.Result.Metric("climbedRatio"), "走行のない台車は上る計測をしない");
            // ブレーキが弱い：坂の下へ転がる（坂の真ん中から下の端まで）
            var weak = Cart(5f, "brk", heavy: true); // 5 kg のおもりで下へ引く力が増え、5 N では止まれない
            var run = RunCandidate(weak, ExperimentCatalog.ClimbSlope, "slopeHoldRatio");
            Assert.Less(V(run, "slopeHoldRatio"), 1f);
            var last = run.Frames[run.Frames.Count - 1];
            Assert.AreEqual(ClimbSlopeScenario.StartX(BlockCoefficients.V("rampMaxSlopeDeg"), 5f), last.Device.x, 0.02f, "坂の下まで転がる");
            FailsThenFixes(weak, run, "slopeHoldRatio");
        }

        /// <summary>ブレーキの部品を足すと、ブレーキのかかる接地が増える（2026-12-07。改良の評価の v11：前輪にも付けても変わらなかった）。</summary>
        [Test] public void Brake_MoreBrakeParts_BrakeMoreContacts()
        {
            var cart = Cart(200f, "brk");
            var brk = cart.FindPart("brk");
            Assert.AreEqual(0.5f, BrakeModel.Share(cart, brk), 1e-6f, "1 つでも後ろの 2 つにかかる（今までと同じ）");
            cart.Parts.Add(new PartSpec { Id = "brk2", Type = "brake", Position = brk.Position, Scale = brk.Scale });
            Assert.AreEqual(0.5f, BrakeModel.Share(cart, brk), 1e-6f, "2 つまでは今までと同じ");
            cart.Parts.Add(new PartSpec { Id = "brk3", Type = "brake", Position = brk.Position, Scale = brk.Scale });
            Assert.AreEqual(0.75f, BrakeModel.Share(cart, brk), 1e-6f);
            cart.Parts.Add(new PartSpec { Id = "brk4", Type = "brake", Position = brk.Position, Scale = brk.Scale });
            Assert.AreEqual(1f, BrakeModel.Share(cart, brk), 1e-6f, "4 輪すべて");
            Assert.AreEqual(0.25f, BrakeModel.Share(cart, cart.FindPart("c1")), 1e-6f, "車輪が対象ならその 1 つのまま");
        }

        // ---------- 電力・電気部品 ----------

        [Test] public void Energy_NewPartsAndBehaviors()
        {
            foreach (var dna in new[] { Hoist(), Conveyor(), Turntable() })
            {
                Assert.IsTrue(EnergyModel.UsesPower(dna), dna.Behaviors[0].Type);
                Assert.Greater(EnergyModel.Evaluate(dna, 4f, 20f, 0f).UsePowerW, 0f, dna.Behaviors[0].Type);
            }
            // 手巻きウインチは電気を使わない
            var hand = Dna("fixed", Part("winch", "winch", 0.18f, 0.12f, 0.1f, extra: Model("winch-hand")), Beh("hoist", "winch", @"""maxLoadKg"": 20, ""speed"": 0.05"), body: false);
            Assert.IsFalse(EnergyModel.UsesPower(hand));
            Assert.IsFalse(hand.Parts.Any(p => CheckModels.IsElectric(hand, p)));
            // 手回し発電機・圧電板・電源プラグは電気部品（雨の実験で数える）だが、電力は使わない
            var gen = CrankLight();
            Assert.IsTrue(CheckModels.IsElectric(gen, gen.FindPart("gen")));
            Assert.IsFalse(EnergyModel.Evaluate(gen, 1f, 50f, 0f).Consumers.Any(c => c.PartId == "gen"));
        }

        // ---------- オフラインの改良 ----------

        [Test] public void OfflineRevision_RequestsBecomeParameterChanges()
        {
            var cases = new (InventionDna dna, string req, string behavior, float sign)[]
            {
                (Hoist(), "もっと重い物も吊り上げて", "hoist", 1f), (Hoist(), "もっと速く巻き上げて", "hoist", 1f), (Conveyor(), "もっとたくさん流して運んで", "convey", 1f),
                (Turntable(), "載せた物が滑らないようにゆっくり回して", "rotate_table", -1f), (Airbag(sec: 0.5f), "もっと早くふくらませて", "inflate", -1f),
                (CrankLight(), "もっと発電して", "generate_power", 1f), (Umbrella(sections: 2f), "もっと小さくたためるようにして", "fold", 1f),
                (Umbrella(), "すぐ広げられるようにして", "fold", -1f), (Cart(), "坂でしっかり止まるようにして", "brake_stop", 1f),
            };
            foreach (var (dna, req, behavior, sign) in cases)
            {
                var p = OfflineRevisionRules.Propose(dna, req);
                var op = p.Operations.FirstOrDefault(o => o.BehaviorType == behavior);
                Assert.IsNotNull(op, $"{req} → {behavior}：{p.Summary}");
                float now = dna.FindBehavior(behavior).Parameters[op.Parameter];
                Assert.AreEqual(sign, Mathf.Sign(op.Value - now), req);
            }
        }

        // ---------- 見本の設計図（AI の設計を見本にしたもの。評価セット h01〜h07） ----------

        [Test] public void Samples_RequestsPickThem_AndTheirFunctionPlanRuns()
        {
            var cases = new (string file, string kind, string request, string behavior, string scenario, string metric)[]
            {
                ("ceiling_bike_hoist", "hoist", "ガレージの天井から、自転車をロープで吊り上げてしまっておける道具", "hoist", ExperimentCatalog.LiftTask, "ropeSafetyRatio"),
                ("kitchen_conveyor", "conveyor", "台所のカウンターの端から端へ、食器を流して運ぶ小さなベルトコンベア", "convey", ExperimentCatalog.Stand, "conveyRatio"),
                ("photo_turntable", "turntable", "撮影のときに、置いた商品をゆっくり回して見せる回転台", "rotate_table", ExperimentCatalog.Stand, "slideMargin"),
                ("airbag_phone_case", "airbag", "スマホを落としたときに、床に当たる前にふくらんで守るケース", "inflate", ExperimentCatalog.DropTest, "inflateMarginSec"),
                ("crank_lantern", "generator", "停電のときに、手で回して電気を作れるライト", "generate_power", ExperimentCatalog.DailyUse, "selfPowerRatio"),
                ("folding_head_shade", "folding", "かばんに入る大きさに折りたためる、頭の上の日よけ", "fold", ExperimentCatalog.Stand, "bagFitRatio"),
                ("brake_cart", "brake", "坂道で手を離しても転がっていかない、ブレーキ付きの買い物カート", "brake_stop", ExperimentCatalog.ClimbSlope, "slopeHoldRatio"),
            };
            foreach (var (file, kind, request, behavior, scenario, metric) in cases)
            {
                Assert.AreEqual(kind, OfflineDesignService.KindOf(request), request);
                var ta = Resources.Load<TextAsset>("ImpossibleLabSamples/" + file);
                Assert.IsNotNull(ta, file);
                var rep = DnaJson.Parse(ta.text);
                Assert.IsTrue(rep.IsValid, file + "：" + rep.Summary);
                Assert.IsNotNull(rep.Dna.FindBehavior(behavior), file);
                var run = RunCandidate(rep.Dna, scenario, metric);
                Assert.IsTrue(run.Result.Passed.HasValue, file + "：" + All(run));
                Assert.IsTrue(run.Result.Passed == true, file + "：" + All(run));
            }
            // 前からある見本の依頼は、前と同じ見本を選ぶ
            Assert.AreEqual("sun_shade", OfflineDesignService.KindOf("夏の通学路で日差しがきついので、頭の上で日陰を作ってくれる道具"));
            Assert.AreEqual("lighting", OfflineDesignService.KindOf("夜道で足元が暗くて怖いので、自動で足元を照らしてくれる道具"));
            Assert.AreEqual("lifting", OfflineDesignService.KindOf("床に置いた段ボールを棚の上まで持ち上げてくれる道具"));
            Assert.AreEqual("impact", OfflineDesignService.KindOf("落としても割れないように守るケース"));
        }
    }
}
