using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// 実験の信頼性（2026-12-07。SERVICE_READINESS 47・113・114）：係数の幅で 3 段の合否、NIOSH の持ち上げ指数、確かめるべき法律の一覧。
    /// </summary>
    public class ReliabilityTests
    {
        static PartSpec P(string id, string type, Vector3 pos, Vector3 scale, string shape = "box") =>
            new PartSpec { Id = id, Type = type, Position = pos, Scale = scale, Shape = shape };

        static InventionDna Dna(string mount, params PartSpec[] parts) => new InventionDna { Id = "t", Name = "t", Mount = mount, Parts = parts.ToList() };

        // ---------------- 47. 係数の幅で 3 段の合否 ----------------

        static RainExperimentResult NeckRun(InventionDna dna, float limitNm)
        {
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.WearWalk, Mode = LabModes.Dream, Seed = 1 };
            plan.Criteria.Add(new PlanCriterion { Metric = "neckMomentNm", Op = "<=", Value = limitNm });
            return ScenarioRunner.RunPlan(dna, plan).Result;
        }

        [Test] public void CoefficientRange_ThreeLevels_AndRestoresTheCoefficients()
        {
            // 頭のてっぺんの前寄りに付ける箱
            var dna = Dna("head", P("pack", "body", new Vector3(0f, 0.03f, 0.08f), new Vector3(0.12f, 0.06f, 0.12f)));
            float m0 = ScenarioRunnerMetric(dna);
            Assert.Greater(m0, 0.05f);

            // 真ん中の値ぎりぎりで合格 → 歩くときの倍率・頭の傾きの悲観の値で未達
            var tight = CoefficientRange.For(dna, NeckRun(dna, m0 * 1.02f));
            Assert.AreEqual(CoefficientRangeResult.NominalOnly, tight.Level);
            StringAssert.Contains("首にかかる力のモーメント", tight.FailedCriterion);
            Assert.GreaterOrEqual(tight.Varied, 2, "歩くときの倍率と頭の傾き（と殻の厚み）が結果を動かす");
            StringAssert.StartsWith("係数の幅：悲観の値では不合格（首にかかる力のモーメント：", tight.Line());

            // 余裕があれば悲観の値でも合格
            var loose = CoefficientRange.For(dna, NeckRun(dna, m0 * 4f));
            Assert.AreEqual(CoefficientRangeResult.Robust, loose.Level);
            StringAssert.StartsWith("係数の幅：悲観の値でも合格", loose.Line());

            // 真ん中の値で不合格なら、計算し直さずに不合格
            var fail = CoefficientRange.For(dna, NeckRun(dna, m0 * 0.5f));
            Assert.AreEqual(CoefficientRangeResult.Failed, fail.Level);
            Assert.IsNull(fail.Line(), "不合格は見出しに出ているので、行を足さない");

            // 計算し直したあとは、係数が元の値に戻っている
            Assert.AreEqual(1.3f, BlockCoefficients.V("walkLoadFactor"), 1e-6f);
            Assert.AreEqual(33f, BlockCoefficients.V("neckFlexDeg"), 1e-6f);
            Assert.AreEqual(1.3f, BlockCoefficients.Get("walkLoadFactor").Value, 1e-6f);
        }

        static float ScenarioRunnerMetric(InventionDna dna) => NeckRun(dna, 1000f).Metric("neckMomentNm").Value;

        [Test] public void CoefficientRange_DoesNotMoveTargets_AndSkipsTheRainLab()
        {
            Assert.IsTrue(BlockCoefficients.IsTarget(BlockCoefficients.Get("neckMomentLimitNm")));
            Assert.IsTrue(BlockCoefficients.IsTarget(BlockCoefficients.Get("mountLimitHead")));
            Assert.IsFalse(BlockCoefficients.IsTarget(BlockCoefficients.Get("walkLoadFactor")));
            Assert.IsNull(CoefficientRange.For(Dna("head"), new RainExperimentResult { Environment = LabEnvironments.RainLab }));
        }

        // ---------------- 113. NIOSH の持ち上げ指数 ----------------

        [Test] public void Lift_MatchesTheNioshEquation()
        {
            // 床に置く 30×20×30 cm の箱（取っ手なし）：手の高さ 10 cm、H = 25 + 30/2 = 40 cm、D = 65 cm、持ちやすさ fair
            var dna = Dna("ground", P("box", "body", new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.3f)));
            var l = CheckModels.Lift(dna);
            Assert.AreEqual(10f, l.Vcm, 1e-3f);
            Assert.AreEqual(40f, l.Hcm, 1e-3f);
            Assert.AreEqual(65f, l.Dcm, 1e-3f);
            Assert.AreEqual("fair", l.Coupling);
            Assert.AreEqual(0.625f, l.HM, 1e-4f, "手引きの表 1：40 cm で 0.63");
            Assert.AreEqual(0.805f, l.VM, 1e-4f, "表 2：10 cm で 0.81");
            Assert.AreEqual(0.82f + 4.5f / 65f, l.DM, 1e-4f);
            Assert.AreEqual(0.95f, l.CM, 1e-4f, "表 7：fair・V < 75 cm");
            Assert.AreEqual(23f * 0.625f * 0.805f * (0.82f + 4.5f / 65f) * 0.95f, l.RwlKg, 1e-3f);
            Assert.AreEqual(l.Kg / l.RwlKg, l.Index, 1e-4f);

            // 握りやすい取っ手（太さ 3 cm・長さ 12 cm）を上に付けると、その高さで持ち、持ちやすさは good
            dna.Parts.Add(P("grip", "handle", new Vector3(0f, 0.25f, 0f), new Vector3(0.12f, 0.03f, 0.03f), "cylinder"));
            var g = CheckModels.Lift(dna);
            Assert.AreEqual("good", g.Coupling);
            Assert.AreEqual(25f, g.Vcm, 1e-3f);
            Assert.AreEqual(1f, g.CM, 1e-6f);

            // 奥行き 1 m の物は体から 63 cm より遠くを持つので、推奨重量 0（指数は上限）
            var big = CheckModels.Lift(Dna("ground", P("b", "body", new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.6f, 1.0f))));
            Assert.AreEqual(0f, big.HM);
            Assert.AreEqual(CheckModels.LiftIndexCap, big.Index);
        }

        [Test] public void Lift_IsMeasuredInTheSafetyCheck_ForFloorDevicesOnly()
        {
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.SafetyCheck, Mode = LabModes.Dream, Seed = 1 };
            var dna = Dna("ground", P("box", "body", new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.3f)));
            var r = ScenarioRunner.RunPlan(dna, plan).Result;
            Assert.AreEqual(CheckModels.Lift(dna).Index, r.Metric("liftIndex").Value, 1e-4f);
            Assert.IsTrue(r.Assumptions.Any(a => a.Contains("NIOSH")));
            Assert.IsNull(CheckModels.Safety(Dna("head", P("b", "body", Vector3.zero, Vector3.one * 0.1f))).Lift, "体に付ける発明は対象外");
        }

        // ---------------- 112. やけどの目安は触れる時間で変わる ----------------

        static InventionDna Heater(string mount, string material, float powerW)
        {
            var heater = P("heat", "heater", new Vector3(0f, 0.05f, 0f), new Vector3(0.1f, 0.02f, 0.1f));
            heater.Material = material;
            var dna = Dna(mount, P("body", "body", Vector3.zero, new Vector3(0.12f, 0.04f, 0.12f)), heater);
            var b = new BehaviorSpec { Type = "heat", TargetPart = "heat" };
            b.Parameters["powerW"] = powerW;
            dna.Behaviors.Add(b);
            return dna;
        }

        [Test] public void Burn_LimitDependsOnHowLongItIsTouched()
        {
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.SafetyCheck, Mode = LabModes.Dream, Seed = 1 };
            // 身に付ける物：長く触れる 43 °C（NITE）。机に置く物：1 分を超える 48 °C（IEC 62368-1）と、素材ごとの短い時間の上限
            var worn = ScenarioRunner.RunPlan(Heater("back", "plastic", 2f), plan).Result;
            Assert.IsNotNull(worn.Metric("surfaceTempC"));
            Assert.IsTrue(worn.Assumptions.Any(a => a.Contains("長く触れるので、目安は 43 °C")), string.Join("\n", worn.Assumptions));
            var desk = ScenarioRunner.RunPlan(Heater("ground", "aluminum", 2f), plan).Result;
            Assert.IsTrue(desk.Assumptions.Any(a => a.Contains("上限は 48 °C")));
            Assert.IsTrue(desk.Assumptions.Any(a => a.Contains("アルミの部品に短く触れる場合の上限") && a.Contains("10 秒〜1 分 51 °C") && a.Contains("1 秒未満 70 °C")));
            var plastic = ScenarioRunner.RunPlan(Heater("ground", "plastic", 2f), plan).Result;
            Assert.IsTrue(plastic.Assumptions.Any(a => a.Contains("1〜10 秒 77 °C")));
            var fabric = ScenarioRunner.RunPlan(Heater("ground", "fabric", 2f), plan).Result;
            Assert.IsTrue(fabric.Assumptions.Any(a => a.Contains("布の部品の、触れる時間ごとの上限は、確かめた資料に無い")));
        }

        [Test] public void Burn_CriteriaAboveTheMinuteLimitAreRejected_AndWornDevicesShowTheLongContactTarget()
        {
            var errors = new System.Collections.Generic.List<string>();
            SafetyCriteria.Check(new PlanCriterion { Metric = "surfaceTempC", Op = "<=", Value = 50f }, Heater("ground", "aluminum", 2f), errors);
            Assert.AreEqual(1, errors.Count, "1 分を超える上限 48 °C より緩い基準は断る");
            errors.Clear();
            SafetyCriteria.Check(new PlanCriterion { Metric = "surfaceTempC", Op = "<=", Value = 48f }, Heater("ground", "aluminum", 2f), errors);
            Assert.AreEqual(0, errors.Count);
            var c46 = new PlanCriterion { Metric = "surfaceTempC", Op = "<=", Value = 46f };
            Assert.IsNull(SafetyCriteria.LooserDefault(c46, Heater("ground", "aluminum", 2f)), "身に付けない物は、確かめた上限の内なら既定の目安を並べない");
            var def = SafetyCriteria.LooserDefault(c46, Heater("back", "plastic", 2f));
            Assert.IsNotNull(def, "身に付ける物は、長く触れる目安を並べる");
            Assert.AreEqual(43f, def.Value, 1e-4f);
        }

        // ---------------- 114. 確かめるべき法律 ----------------

        static string[] Ids(InventionDna dna) => LegalChecklist.For(dna).Select(l => l.Id).ToArray();

        [Test] public void Legal_PartsListTheLawsToCheck()
        {
            var dna = Dna("fixed", P("r", "radio", Vector3.zero, Vector3.one * 0.02f), P("plug", "power_plug", Vector3.right * 0.1f, Vector3.one * 0.03f),
                P("bat", "battery", Vector3.left * 0.1f, Vector3.one * 0.05f), P("shell", "helmet_shell", Vector3.up * 0.2f, Vector3.one * 0.2f));
            CollectionAssert.AreEquivalent(new[] { "radio", "pse_plug", "pse_battery", "helmet" }, Ids(dna));
            Assert.IsTrue(LegalChecklist.For(dna).All(l => l.Law.Length > 0 && l.Check.Length > 0 && l.Source.Length > 0 && l.Why.Length > 0));
            Assert.IsEmpty(Ids(Dna("fixed", P("b", "body", Vector3.zero, Vector3.one * 0.1f))), "法律に関わる部品の無い発明は空");
        }

        [Test] public void Legal_FlyingDrivingAndBicycle()
        {
            // 人が乗らずに浮かぶ：100 g 以上は無人航空機の登録
            var drone = Dna("air", P("b", "body", Vector3.zero, new Vector3(0.3f, 0.1f, 0.3f)), P("t", "thruster", Vector3.up * 0.06f, Vector3.one * 0.1f));
            drone.Behaviors.Add(new BehaviorSpec { Type = "hover", TargetPart = "t" });
            Assert.GreaterOrEqual(MassModel.TotalKg(drone), LegalChecklist.DroneRegisterKg);
            CollectionAssert.Contains(Ids(drone), "drone");
            // 体に付けて浮かぶ：人が身に付けて飛ぶ物として確かめる
            var shoes = Dna("foot", P("s", "body", Vector3.zero, new Vector3(0.1f, 0.05f, 0.25f)));
            shoes.Behaviors.Add(new BehaviorSpec { Type = "hover", TargetPart = "s" });
            CollectionAssert.Contains(Ids(shoes), "worn_flight");
            CollectionAssert.DoesNotContain(Ids(shoes), "drone");
            // 自分で走るロボット・人が乗って走る物
            var robot = Dna("ground", P("b", "body", Vector3.up * 0.2f, new Vector3(0.4f, 0.3f, 0.5f)), P("w", "wheel", new Vector3(0.2f, 0.05f, 0f), new Vector3(0.1f, 0.03f, 0.1f), "cylinder"));
            robot.Behaviors.Add(new BehaviorSpec { Type = "drive", TargetPart = "w" });
            CollectionAssert.Contains(Ids(robot), "road_robot");
            robot.Parts.Add(P("seat", "seat", Vector3.up * 0.45f, new Vector3(0.4f, 0.05f, 0.4f)));
            CollectionAssert.Contains(Ids(robot), "road_ride");
            CollectionAssert.DoesNotContain(Ids(robot), "road_robot");
            // 自転車で使う（説明の文）
            var cover = Dna("fixed", P("c", "canopy", Vector3.zero, Vector3.one * 0.5f));
            cover.Purpose = "自転車に付ける雨よけ";
            CollectionAssert.Contains(Ids(cover), "bicycle");
        }

        [Test] public void Legal_NeedsAndChallenges()
        {
            Assert.IsTrue(LegalChecklist.IsLegalNeed(new FunctionNeed { Need = "法律を守って飛ぶ" }));
            Assert.IsTrue(LegalChecklist.IsLegalNeed(new FunctionNeed { Need = "公道を走る", Note = "道路交通法に合うかはこの実験では確かめられない" }));
            Assert.IsFalse(LegalChecklist.IsLegalNeed(new FunctionNeed { Need = "使い方が分かる", Note = "説明の方法は確かめられない" }), "「方法」は法律ではない");
            // 公開の「課題」に、確かめる法律が入る
            var dna = Dna("fixed", P("r", "radio", Vector3.zero, Vector3.one * 0.02f));
            var c = DeveloperInfo.Challenges(dna, new System.Collections.Generic.List<FunctionNeed>(), new System.Collections.Generic.List<RainExperimentResult>());
            Assert.IsTrue(c.Any(x => x.StartsWith("確かめる法律：電波法")));
            Assert.IsTrue(c.All(x => x.Length <= 200));
        }
    }
}
