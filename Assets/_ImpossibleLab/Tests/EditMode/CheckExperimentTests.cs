using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>確かめる実験（2026-11-27）：体への負担・雨と寒さ・安全・温度を保つ・取り付けと風・夜道・音・段差。</summary>
    public class CheckExperimentTests
    {
        static PartSpec P(string id, string type, Vector3 pos, Vector3 scale, string shape = "box", string material = "") =>
            new PartSpec { Id = id, Type = type, Position = pos, Scale = scale, Shape = shape, Material = material };

        static InventionDna Dna(string mount, params PartSpec[] parts) => new InventionDna { Id = "t", Name = "t", Mount = mount, Parts = parts.ToList() };

        static ExperimentPlan Plan(string scenario, params PlanModule[] modules)
        {
            var p = new ExperimentPlan { Scenario = scenario, Mode = LabModes.Dream, Seed = 1 };
            p.Modules.AddRange(modules);
            return p;
        }

        static PlanModule M(string type, params (string k, float v)[] values)
        {
            var m = new PlanModule { Type = type };
            foreach (var (k, v) in values) m.Params[k] = v;
            return m;
        }

        [Test] public void Body_HeadDevice_NeckMomentAndView()
        {
            // 頭のてっぺんに付ける箱：重心が前に 10 cm、目の前にひさし
            var dna = Dna("head", P("pack", "body", new Vector3(0f, 0.03f, 0.1f), new Vector3(0.1f, 0.06f, 0.1f)),
                                  P("visor", "panel", new Vector3(0f, -0.12f, 0.2f), new Vector3(0.3f, 0.12f, 0.01f)));
            var r = CheckModels.Body(dna);
            Assert.IsTrue(r.Worn && r.Head);
            float kg = MassModel.TotalKg(dna);
            Assert.AreEqual(kg, r.Kg, 1e-4f);
            Assert.AreEqual(CheckModels.NeckMoment(kg, CheckModels.Center(dna, out _), out _, out _), r.MomentNm, 1e-4f);
            Assert.Greater(r.NeckArmM, r.ArmM, "首の付け根から測ると、取り付けた点からのずれより遠い");
            Assert.Greater(r.ArmM, 0.09f);
            Assert.AreEqual(kg * BlockCoefficients.V("walkLoadFactor") / BlockCoefficients.V("mountLimitHead"), r.WalkRatio, 1e-4f);
            Assert.Greater(r.ViewBlocked, 0.2f, "目の前の板が視界をさえぎる");
            dna.Parts[1].Material = "glass";
            Assert.AreEqual(0f, CheckModels.ViewBlocked(dna), 1e-4f, "ガラスは透けて見える");
            // 床に置く発明は対象外
            Assert.IsFalse(CheckModels.Body(Dna("ground", P("b", "body", Vector3.zero, Vector3.one * 0.2f))).Worn);
        }

        /// <summary>首の負担（2026-12-07）：左右前後に対称な形でも 0 にならず、重ければ目安を超える。</summary>
        [Test] public void Neck_SymmetricHelmet_IsNotZero_AndHeavyOneFails()
        {
            float limit = BlockCoefficients.V("neckMomentLimitNm"), k = BlockCoefficients.V("walkLoadFactor");
            // 頭のてっぺんにかぶる、左右前後に対称な殻
            var dna = Dna("head", P("shell", "body", new Vector3(0f, 0.03f, 0f), new Vector3(0.24f, 0.08f, 0.28f), "dome"));
            var r = CheckModels.Body(dna);
            Assert.Less(r.ArmM, 1e-3f, "取り付けた点からの横のずれはない");
            Assert.IsTrue(r.NeckFlexed, "頭のてっぺんの物は、前に傾けた頭で首の負担が大きい");
            Assert.Greater(r.MomentNm, 0.1f, "前は 0.00 N·m と出ていた");
            Assert.AreEqual(r.Kg * 9.81f * k * r.NeckArmM, r.MomentNm, 1e-4f);
            // 同じ位置で 1 kg なら目安を超え、300 g なら超えない
            var c = new Vector3(0f, 0.03f, 0f);
            Assert.Greater(CheckModels.NeckMoment(1f, c, out _, out _), limit);
            Assert.Less(CheckModels.NeckMoment(0.3f, c, out _, out _), limit);
        }

        [Test] public void Neck_LimitIsTheReferenceObject_AndPostureAndSideAreCounted()
        {
            // 目安は、515 g の物の重心が目の高さで頭の前 10 cm にあるときの値
            float refNm = CheckModels.NeckMoment(0.515f, new Vector3(0f, CheckModels.EyeFromHeadTop.y, 0.10f), out _, out bool refFlexed);
            Assert.AreEqual(BlockCoefficients.V("neckMomentLimitNm"), refNm, 0.01f);
            Assert.IsTrue(refFlexed);
            // 後頭部の物は、まっすぐな頭の方が負担が大きい（前に傾けると重心が付け根の上に来る）
            var back = new Vector3(0f, -0.10f, -0.12f);
            CheckModels.NeckMoment(0.5f, back, out float backArm, out bool backFlexed);
            Assert.IsFalse(backFlexed);
            Assert.AreEqual(CheckModels.NeckArm(back, 0f), backArm, 1e-5f);
            // 横にずれた物は、横のずれも距離に入る
            var side = new Vector3(0.15f, 0f, 0f);
            Assert.Greater(CheckModels.NeckArm(side, 0f), 0.149f);
            Assert.Greater(CheckModels.NeckArm(side, 33f), CheckModels.NeckArm(new Vector3(0f, 0f, 0f), 33f));
        }

        [Test] public void Weather_RainPuddleGasketAndCold()
        {
            // 背中の箱の上に照明（品番なし＝等級なし）：雨が直接当たる
            var lamp = P("lamp", "light", new Vector3(0f, 0.11f, 0f), new Vector3(0.04f, 0.02f, 0.04f), "cylinder");
            var dna = Dna("back", P("body", "body", Vector3.zero, new Vector3(0.3f, 0.2f, 0.1f)), lamp);
            var r = CheckModels.Weather(dna, 0.03f, 20f);
            Assert.AreEqual(1, r.Wet.Count);
            Assert.AreEqual(4, r.Wet[0].Need);
            // 上に覆い（板）を足すと、真上からの雨は当たらない
            dna.Parts.Add(P("roof", "panel", new Vector3(0f, 0.2f, 0f), new Vector3(0.3f, 0.01f, 0.2f)));
            Assert.AreEqual(0, CheckModels.Weather(dna, 0.03f, 20f).Wet.Count);
            // 本体の中の電池：パッキンがなければ、すき間から雨が入る。パッキンがあれば濡れない
            var inside = Dna("back", P("body", "body", Vector3.zero, new Vector3(0.3f, 0.2f, 0.1f)), P("cell", "battery", Vector3.zero, new Vector3(0.1f, 0.05f, 0.05f)));
            Assert.AreEqual("本体のすき間から雨が入る", CheckModels.Weather(inside, 0.03f, 20f).Wet.Single().Why);
            inside.Parts.Add(P("seal", "gasket", new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.005f, 0.1f)));
            Assert.IsEmpty(CheckModels.Weather(inside, 0.03f, 20f).Wet);
            // 足に付ける靴の底のセンサーは、3 cm の水たまりにつかる（IPX7 が要る）
            var shoe = Dna("foot", P("shoe", "body", new Vector3(0f, 0.04f, 0f), new Vector3(0.1f, 0.08f, 0.28f)), P("eye", "sensor", new Vector3(0f, -0.005f, 0.1f), Vector3.one * 0.02f, "sphere"));
            var w = CheckModels.Weather(shoe, 0.03f, 20f).Wet.Single();
            Assert.AreEqual(7, w.Need);
            // 横風の雨（2026-12-03）：真上は覆いで防げても、斜めに降る雨が覆いの端から入る。風が弱い・覆いが広ければ防げる
            var roofed = Dna("back", P("body", "body", Vector3.zero, new Vector3(0.3f, 0.2f, 0.1f)),
                P("lamp", "light", new Vector3(0f, 0.11f, 0f), new Vector3(0.04f, 0.02f, 0.04f), "cylinder"),
                P("roof", "panel", new Vector3(0f, 0.2f, 0f), new Vector3(0.3f, 0.01f, 0.2f)));
            Assert.IsEmpty(CheckModels.Weather(roofed, 0.03f, 20f, 1f).Wet, "弱い風なら覆いの下は濡れない");
            Assert.AreEqual("横風で斜めに降る雨が当たる", CheckModels.Weather(roofed, 0.03f, 20f, 10f).Wet.Single().Why);
            roofed.Parts[2].Scale = new Vector3(0.6f, 0.01f, 0.6f);
            Assert.IsEmpty(CheckModels.Weather(roofed, 0.03f, 20f, 10f).Wet, "広い覆いなら横風の雨も防げる");
            Assert.AreEqual(0f, CheckModels.RainSlantDeg(0f), 1e-4f);
            Assert.AreEqual(Mathf.Atan2(10f * RainSimulator.WindFactor, RainSimulator.FallSpeed) * Mathf.Rad2Deg, CheckModels.RainSlantDeg(10f), 1e-3f, "雨と風の実験場と同じ傾き");
            CollectionAssert.Contains(ExperimentCatalog.Scenario(ExperimentCatalog.OutdoorWeather).AllowedModules, "wind");
            // 寒さ：20 °C 以上で 1、0 °C で 0.8、−10 °C で 0.65（係数の既定値）
            Assert.AreEqual(1f, CheckModels.ColdBatteryRatio(25f), 1e-4f);
            Assert.AreEqual(0.8f, CheckModels.ColdBatteryRatio(0f), 1e-4f);
            Assert.AreEqual(0.65f, CheckModels.ColdBatteryRatio(-10f), 1e-4f);
        }

        [Test] public void Safety_PinchHeatTipAndFall()
        {
            // 関節：5 W・90°/秒 → 止められたときの力のモーメント 4 × 5 ÷ (π/2) N·m。支点から先まで約 0.38 m
            var lid = P("lid", "panel", new Vector3(0f, 0.31f, 0f), new Vector3(0.38f, 0.025f, 0.38f));
            lid.Joint = new JointSpec { Parent = "bin", Pivot = new Vector3(0f, 0f, -0.19f), Max = 110f, Speed = 90f };
            var bin = Dna("ground", P("bin", "container", new Vector3(0f, 0.15f, 0f), new Vector3(0.38f, 0.3f, 0.38f)), lid);
            var s = CheckModels.Safety(bin);
            float torque = CheckModels.StallFactor * BlockCoefficients.V("jointMotorPowerW") / (90f * Mathf.Deg2Rad);
            float reach = new Vector3(0.19f, 0.0125f, 0.38f).magnitude;
            Assert.AreEqual(torque / reach, s.PinchN.Value, 1e-3f);
            Assert.IsTrue(s.TipDeg.HasValue, "床に置く発明は倒れにくさを出す");
            Assert.IsFalse(s.SurfaceC.HasValue); Assert.IsFalse(s.FallJ.HasValue);
            // 加熱部 10 W・表面積 → 室温 ＋ 熱 ÷ (h A)
            var heater = P("pad", "heater", Vector3.zero, new Vector3(0.2f, 0.01f, 0.2f));
            var warm = Dna("back", P("body", "body", new Vector3(0f, 0f, -0.02f), new Vector3(0.25f, 0.3f, 0.03f)), heater);
            warm.Behaviors.Add(new BehaviorSpec { Type = "heat", TargetPart = "pad", Parameters = { ["powerW"] = 10f } });
            float area = MassModel.Part(heater).AreaM2;
            Assert.AreEqual(CheckModels.RoomC + 10f * BlockCoefficients.V("heaterEfficiency") / (BlockCoefficients.V("convectionH") * area), CheckModels.Safety(warm).SurfaceC.Value, 1e-3f);
            // 空中：m g h
            var drone = Dna("air", P("core", "body", Vector3.zero, Vector3.one * 0.2f));
            Assert.AreEqual(MassModel.TotalKg(drone) * 9.81f * BodyGeometry.MountHeight("air"), CheckModels.Safety(drone).FallJ.Value, 1e-3f);
        }

        [Test] public void Keep_InsulationHoldsLonger_AndTheFormulaIsConsistent()
        {
            var box = P("box", "container", Vector3.zero, new Vector3(0.2f, 0.2f, 0.2f));
            var bare = Dna("hand", box);
            var a = CheckModels.Keep(bare, 70f, 10f, 55f, 3f);
            Assert.IsTrue(a.HasContainer);
            Assert.AreEqual(0.008f * BlockCoefficients.V("contentFill") * 1000f, a.ContentKg, 1e-3f);
            // 境目に届く時間に、温度がちょうど境目になる
            Assert.AreEqual(55f, CheckModels.KeepTempAt(a, 70f, 10f, a.HoldHours), 0.05f);
            var lined = Dna("hand", box, P("wrap", "insulation", new Vector3(0f, 0f, 0.11f), new Vector3(0.2f, 0.2f, 0.02f)), P("seal", "gasket", new Vector3(0f, 0.1f, 0f), new Vector3(0.2f, 0.004f, 0.2f)));
            var b = CheckModels.Keep(lined, 70f, 10f, 55f, 3f);
            Assert.AreEqual(0.02f, b.InsulationM, 1e-5f);
            Assert.IsTrue(b.Sealed);
            Assert.Greater(b.HoldHours, a.HoldHours * 3f, "断熱材とパッキンで、ずっと長く保てる");
            // 保冷：境目より高い所から始めたら 0 時間
            Assert.AreEqual(0f, CheckModels.Keep(bare, 15f, 30f, 10f, 3f).HoldHours, 1e-4f);
            Assert.IsFalse(CheckModels.Keep(Dna("hand", P("b", "body", Vector3.zero, Vector3.one * 0.1f)), 70f, 10f, 55f, 3f).HasContainer);
        }

        [Test] public void Strength_HoldWindAndSqueeze()
        {
            var dna = Dna("ground", P("base", "body", new Vector3(0f, 0.05f, 0f), new Vector3(0.3f, 0.1f, 0.3f)));
            var r = CheckModels.Strength(dna, 8f, null);
            Assert.IsFalse(r.HoldRatio.HasValue, "取り付け具がなければ外れる心配はない");
            float drag = 0.5f * 1.2f * BlockCoefficients.V("dragCd") * (0.3f * 0.1f) * 64f;
            Assert.AreEqual(drag, r.DragN, 1e-4f);
            Assert.AreEqual(BlockCoefficients.V("groundFriction") * r.Kg * 9.81f / drag, r.WindRatio.Value, 1e-3f);
            Assert.AreEqual(Mathf.Sqrt(2f * r.ResistN / (1.2f * BlockCoefficients.V("dragCd") * 0.03f)), r.BlowAwayMs, 1e-3f);
            // 磁石で付けた発明：保持力 ÷ (重さ × g × 揺れの倍率)
            var clip = Dna("wrist", P("body", "body", Vector3.zero, Vector3.one * 0.05f), P("mag", "magnet", new Vector3(0f, -0.03f, 0f), new Vector3(0.02f, 0.01f, 0.02f)));
            var c = CheckModels.Strength(clip, 0f, null);
            Assert.Greater(c.HoldN, 0f, "品番のない磁石は同じ種類の中央値");
            Assert.AreEqual(c.HoldN / (c.Kg * 9.81f * BlockCoefficients.V("shakeFactor")), c.HoldRatio.Value, 1e-3f);
            // つかむ力 60 N で、50 N でつぶれる物はつぶれる
            var hand = Dna("ground", P("base", "body", Vector3.zero, Vector3.one * 0.2f), P("g", "gripper", new Vector3(0f, 0.15f, 0f), new Vector3(0.05f, 0.1f, 0.05f)));
            hand.Behaviors.Add(new BehaviorSpec { Type = "grip", TargetPart = "g", Parameters = { ["gripForceN"] = 60f, ["openingM"] = 0.2f } });
            Assert.AreEqual(1.2f, CheckModels.Strength(hand, 0f, 50f).SqueezeRatio.Value, 1e-4f);
        }

        [Test] public void Night_PassiveAndLights_AgainstStoppingDistance()
        {
            var dark = Dna("back", P("pack", "body", Vector3.zero, Vector3.one * 0.3f));
            dark.Appearance = "graphite";
            var r = CheckModels.Night(dark, 40f);
            Assert.AreEqual(BlockCoefficients.V("darkVisibleM"), r.VisibleM, 1e-4f);
            float v = 40f / 3.6f;
            Assert.AreEqual(v * BlockCoefficients.V("reactionSec") + v * v / (2f * BlockCoefficients.V("brakeFriction") * 9.81f), r.StopM, 1e-3f);
            dark.Parts.Add(P("ref", "reflector", new Vector3(0f, 0f, -0.16f), new Vector3(0.1f, 0.05f, 0.005f)));
            Assert.AreEqual(BlockCoefficients.V("reflectorVisibleM"), CheckModels.Night(dark, 40f).VisibleM, 1e-4f);
            dark.Behaviors.Add(new BehaviorSpec { Type = "alert", Parameters = { ["loudnessDb"] = 0f, ["lightLumens"] = 30f, ["flashHz"] = 2f } });
            var lit = CheckModels.Night(dark, 40f);
            Assert.AreEqual(AlertModel.LightRangeM(30f, 1f), lit.VisibleM, 1e-2f);
            Assert.AreEqual("光る部品", lit.By);
        }

        [Test] public void Noise_SumsMovingParts_AndAlertIsHeardInNoise()
        {
            var dna = Dna("ground", P("base", "body", Vector3.zero, Vector3.one * 0.3f), P("fan1", "fan", new Vector3(0.1f, 0.16f, 0f), new Vector3(0.05f, 0.02f, 0.05f), "cylinder"),
                P("fan2", "fan", new Vector3(-0.1f, 0.16f, 0f), new Vector3(0.05f, 0.02f, 0.05f), "cylinder"));
            var r = CheckModels.Noise(dna, 55f);
            Assert.AreEqual(2, r.Sources);
            float one = PartModels.OfType("fan").Select(m => m.Spec("noiseDb") ?? 0f).Where(x => x > 0f).OrderBy(x => x).ToList() is var l ? l[l.Count / 2] : 0f;
            Assert.AreEqual(one + 10f * Mathf.Log10(2f), r.OperatingDb.Value, 1e-3f, "同じ音 2 つで 3 dB 大きい");
            Assert.IsFalse(r.HeardM.HasValue);
            dna.Behaviors.Add(new BehaviorSpec { Type = "alert", Parameters = { ["loudnessDb"] = 80f, ["lightLumens"] = 0f, ["flashHz"] = 0f } });
            Assert.AreEqual(Mathf.Pow(10f, (80f - 55f - BlockCoefficients.V("audibleMarginDb")) / 20f), CheckModels.Noise(dna, 55f).HeardM.Value, 1e-3f);
            // 動かす機能のないモーターは音を出さない
            var idle = Dna("ground", P("base", "body", Vector3.zero, Vector3.one * 0.3f), P("m", "motor", new Vector3(0f, 0.18f, 0f), Vector3.one * 0.05f, "cylinder"));
            Assert.IsFalse(CheckModels.Noise(idle, 55f).OperatingDb.HasValue);
        }

        [Test] public void Step_WheelRadiusAndClearance()
        {
            var cart = Dna("ground", P("body", "body", new Vector3(0f, 0.15f, 0f), new Vector3(0.4f, 0.1f, 0.5f)),
                P("w", "wheel", new Vector3(0.22f, 0.1f, 0.15f), new Vector3(0.2f, 0.04f, 0.2f), "cylinder"));
            var r = CheckModels.Step(cart);
            float mu = BlockCoefficients.V("wheelStepFriction");
            Assert.AreEqual(0.1f * (1f - 1f / Mathf.Sqrt(1f + mu * mu)), r.WheelLimitM, 1e-4f);
            Assert.AreEqual(0.1f, r.ClearanceM, 1e-4f, "床（車輪の底 0）から本体の底 0.1 m");
            Assert.AreEqual(Mathf.Min(r.WheelLimitM, r.ClearanceM), r.MaxStepM, 1e-5f);
            Assert.IsFalse(CheckModels.Step(Dna("back", P("b", "body", Vector3.zero, Vector3.one * 0.1f))).Ground);
        }

        [Test] public void Scenarios_Run_AndJudgeWithDefaultCriteria()
        {
            // 段差：越えられない段差では止まり、不合格
            var cart = Dna("ground", P("body", "body", new Vector3(0f, 0.15f, 0f), new Vector3(0.4f, 0.1f, 0.5f)),
                P("w1", "wheel", new Vector3(0.22f, 0.1f, 0.15f), new Vector3(0.2f, 0.04f, 0.2f), "cylinder"),
                P("w2", "wheel", new Vector3(-0.22f, 0.1f, 0.15f), new Vector3(0.2f, 0.04f, 0.2f), "cylinder"));
            var low = ScenarioRunner.RunPlan(cart, Plan(ExperimentCatalog.StepOver, M("step", ("heightM", 0.01f))));
            Assert.AreEqual(1f, low.Result.Metric("stepCleared").Value);
            Assert.IsTrue(low.Result.Passed == true, string.Join(" / ", low.Result.Limits));
            Assert.Greater(low.Frames.Last().Device.y, 0.009f, "段の上に乗る");
            var high = ScenarioRunner.RunPlan(cart, Plan(ExperimentCatalog.StepOver, M("step", ("heightM", 0.1f))));
            Assert.AreEqual(0f, high.Result.Metric("stepCleared").Value);
            Assert.IsTrue(high.Result.Passed == false);
            Assert.AreEqual(0f, high.Frames.Last().Device.y, 1e-5f, "段の手前で止まる");
            Assert.LessOrEqual(high.Frames.Last().Device.z + 0.25f, CheckScenario.StepEdgeZ + 1e-4f);
            // 温度を保つ：再生の Aux は中身の温度
            var box = Dna("hand", P("box", "container", Vector3.zero, Vector3.one * 0.2f));
            var keep = ScenarioRunner.RunPlan(box, Plan(ExperimentCatalog.KeepTemp, M("keep", ("startC", 70f), ("limitC", 55f), ("ambientC", 10f), ("hours", 3f))));
            Assert.AreEqual(70f, keep.Frames.First().Aux, 0.5f);
            Assert.AreEqual(keep.Result.Metric("endTempC").Value, keep.Frames.Last().Aux, 0.5f);
            // 測れる項目がない発明：不合格ではなく合否なし、理由を出す
            var plain = ScenarioRunner.RunPlan(Dna("fixed", P("b", "body", Vector3.zero, Vector3.one * 0.1f)), Plan(ExperimentCatalog.SafetyCheck));
            Assert.IsEmpty(plain.Result.Metrics.Where(m => m.Primary));
            Assert.IsTrue(plain.Result.Limits.Any(l => l.Contains("測れる項目がない")));
        }

        [Test] public void Needs_RejectPlansThatCannotMeasure()
        {
            var plan = Plan(ExperimentCatalog.WearWalk);
            plan.Metrics.Add("neckMomentNm");
            var errors = new List<string>();
            ExperimentPlanJson.Validate(plan, Dna("back", P("b", "body", Vector3.zero, Vector3.one * 0.2f)), errors);
            Assert.IsTrue(errors.Any(e => e.Contains("頭に付ける発明だけで測れます")), string.Join(" / ", errors));
        }

        /// <summary>見本の発明の候補をすべて DREAM・REALITY で実行できる（例外・不正な計測値なし）。</summary>
        [Test] public void Samples_AllCandidates_Run()
        {
            int checks = 0;
            foreach (var ta in Resources.LoadAll<TextAsset>("ImpossibleLabSamples"))
            {
                var dna = DnaJson.Parse(ta.text).Dna;
                foreach (var c in PlanCandidates.Build(dna, null).Where(c => !c.Legacy && ExperimentCatalog.CheckScenarioIds.Contains(c.Plan.Scenario)))
                {
                    var errors = new List<string>();
                    ExperimentPlanJson.Validate(c.Plan, dna, errors);
                    Assert.IsEmpty(errors, $"{ta.name}/{c.Title}");
                    foreach (var mode in new[] { LabModes.Dream, LabModes.Reality })
                    {
                        var p = PlanEditor.Clone(c.Plan); p.Mode = mode; p.Seed = 1;
                        var r = ScenarioRunner.RunPlan(dna, p).Result;
                        Assert.IsNotEmpty(r.Metrics, $"{ta.name}/{c.Title}/{mode}：{string.Join(" / ", r.Limits)}");
                    }
                    checks++;
                }
            }
            Assert.Greater(checks, 15, "見本のどれかに、確かめる実験の候補がひととおり出る");
        }
    }
}
