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

        // 値を読むだけの基準（≤ 1000 は範囲の端で、どんな結果でも満たすので検証で断られる。SERVICE_READINESS 127）
        static float ScenarioRunnerMetric(InventionDna dna) => NeckRun(dna, 500f).Metric("neckMomentNm").Value;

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
            // 改良案を当てるときの検証（目的と分類が要る）を通すため
            dna.Purpose = "温める"; dna.Tags.Add("daily");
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

        [Test] public void Burn_DefaultCriterionUsesTheLimitThatFitsTheUse()
        {
            // 表面温度 = 室温 ＋ k × 電力（電力に比例）。45.5 °C にする電力で、身に付ける物は不合格・机に置く物は合格
            float k = (CheckModels.Safety(Heater("ground", "aluminum", 1f)).SurfaceC.Value - CheckModels.RoomC) / 1f;
            float w = (45.5f - CheckModels.RoomC) / k;
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.SafetyCheck, Mode = LabModes.Dream, Seed = 1 };
            var worn = ScenarioRunner.RunPlan(Heater("back", "aluminum", w), plan).Result;
            var desk = ScenarioRunner.RunPlan(Heater("ground", "aluminum", w), plan).Result;
            Assert.AreEqual(45.5f, worn.Metric("surfaceTempC").Value, 0.01f);
            Assert.AreEqual(43f - 45.5f, worn.Metric("burnMarginC").Value, 0.01f);
            Assert.AreEqual(48f - 45.5f, desk.Metric("burnMarginC").Value, 0.01f);
            Assert.AreEqual(false, worn.Passed, "身に付ける物は長く触れる 43 °C で判定する");
            Assert.AreEqual(true, desk.Passed, "身に付けない物は 1 分を超えて触れる 48 °C で判定する");
            // 冷やす改良案は、使い方に合う上限まで電力を下げる
            var fixes = FixSuggestions.For(Heater("back", "aluminum", w), worn);
            Assert.IsTrue(fixes.Count > 0, "不合格なら冷やす案が出る");
        }

        // ---------- 音：ファンは求める風量に合わせた回転の音（112 番。2026-12-07） ----------

        static InventionDna Purifier(string fanModel, float airflowM3h)
        {
            var fan = P("fan", "fan", new Vector3(0f, 0.1f, 0f), new Vector3(0.12f, 0.04f, 0.12f));
            fan.Model = fanModel;
            var dna = Dna("ground", P("body", "body", Vector3.zero, new Vector3(0.2f, 0.2f, 0.2f)), P("filter", "filter", new Vector3(0f, -0.05f, 0f), new Vector3(0.15f, 0.03f, 0.15f)), fan);
            var b = new BehaviorSpec { Type = "purify_air", TargetPart = "filter" };
            b.Parameters["airflowM3h"] = airflowM3h;
            dna.Behaviors.Add(b);
            dna.Purpose = "空気をきれいにする"; dna.Tags.Add("daily");
            return dna;
        }

        [Test] public void Noise_FanFollowsTheAirflowItIsAskedFor()
        {
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.NoiseCheck, Mode = LabModes.Dream, Seed = 1 };
            // 120 mm のファン（最大 110 m³/時・32 dB）で 55 m³/時：回転は半分、音は 50 log10(0.5) ≈ −15.1 dB
            var half = ScenarioRunner.RunPlan(Purifier("fan-120", 55f), plan).Result;
            Assert.AreEqual(32f + 50f * Mathf.Log10(0.5f), half.Metric("operatingNoiseDb").Value, 0.05f);
            Assert.IsTrue(half.Assumptions.Any(a => a.Contains("最大の 50 %") && a.Contains("ASHRAE")), string.Join(" / ", half.Assumptions));
            // 下げられるのは最大の 40 % まで（20 m³/時 でも 40 % の音）
            var slow = ScenarioRunner.RunPlan(Purifier("fan-120", 20f), plan).Result;
            Assert.AreEqual(32f + 50f * Mathf.Log10(0.4f), slow.Metric("operatingNoiseDb").Value, 0.05f);
            // 最大の風量を超えて求めるときは、最大の回転の音のまま（足りないと書く）
            var over = ScenarioRunner.RunPlan(Purifier("fan-120", 200f), plan).Result;
            Assert.AreEqual(32f, over.Metric("operatingNoiseDb").Value, 0.05f);
            Assert.IsTrue(over.Assumptions.Any(a => a.Contains("最大の回転の音のまま") && a.Contains("求める 200 m³/時、最大 110 m³/時")));
            // 風量を決める機能が無いファンは、品番の音（最大の回転）のまま
            var fanOnly = Purifier("fan-120", 55f);
            fanOnly.Behaviors.Clear();
            var full = ScenarioRunner.RunPlan(fanOnly, plan).Result;
            Assert.AreEqual(32f, full.Metric("operatingNoiseDb").Value, 0.05f);
            Assert.IsFalse(full.Assumptions.Any(a => a.Contains("回転を、求める風量")));
        }

        [Test] public void Noise_QuieterFixPicksAFanThatCanRunSlowly()
        {
            // 30 mm のファン（最大 5 m³/時・25 dB）で 4.5 m³/時 → 22.7 dB。120 mm を 40 % で回すと 12.1 dB
            Assert.AreEqual(25f + 50f * Mathf.Log10(0.9f), CheckModels.FanDbAt(PartModels.Find("fan-30"), 4.5f).Value, 0.01f);
            Assert.IsNull(CheckModels.FanDbAt(PartModels.Find("fan-30"), 6f), "最大の風量が足りない品番は使えない");
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.NoiseCheck, Mode = LabModes.Dream, Seed = 1 };
            plan.Criteria.Add(new PlanCriterion { Metric = "operatingNoiseDb", Op = "<=", Value = 15f });
            var dna = Purifier("fan-30", 4.5f);
            var r = ScenarioRunner.RunPlan(dna, plan).Result;
            Assert.AreEqual(false, r.Passed);
            var fixes = FixSuggestions.For(dna, r);
            Assert.IsTrue(fixes.Any(f => f.Title.Contains("ゆっくり回せる")), string.Join(" / ", fixes.Select(f => f.Title)));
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
            // 自転車を天井へ吊ってしまう道具は、走るときに使わないので出さない（12/07 の評価の h01）
            var lift = Dna("fixed", P("m", "motor", Vector3.zero, Vector3.one * 0.1f));
            lift.Purpose = "ガレージの天井から自転車を吊り上げてしまう";
            lift.Behaviors.Add(new BehaviorSpec { Type = "hoist", TargetPart = "m" });
            CollectionAssert.DoesNotContain(Ids(lift), "bicycle");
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
