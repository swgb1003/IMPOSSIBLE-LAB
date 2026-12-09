using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// 2026-12-09 の点検で直したもの（版の番号の使い回し・条件を外して測れなくなった合格条件・期待の割合の下限・
    /// 部品の能力を超える性能の値（SERVICE_READINESS 126）・逆向きの合格条件と周りの明るさを足す照度（127））。
    /// </summary>
    public class AuditFixesTests
    {
        static InventionDna Sample(string file)
        {
            var r = DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text);
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static InventionDna Rev(InventionDna dna, int revision, int? parent)
        {
            var d = DnaJson.Parse(DnaJson.ToJson(dna)).Dna;
            d.Revision = revision; d.ParentRevision = parent;
            return d;
        }

        static RainExperimentResult Run(int revision) =>
            new RainExperimentResult { Revision = revision, Environment = LabEnvironments.RainLab, Config = new RainExperimentConfig { Mode = LabModes.Reality } };

        // ---------- 元に戻したあとの版の番号 ----------
        [Test]
        public void AfterUndo_NewRevisionSkipsTheDiscardedNumber_AndItsRunsLeaveTheLineage()
        {
            var rev1 = Rev(Sample("desk_fan"), 1, null);
            var inv = new SavedInvention { Current = Rev(rev1, 2, 1) };
            inv.History.Add(rev1);
            inv.Experiments.Add(Run(1));
            inv.Experiments.Add(Run(2)); // Rev.2 の実験
            // Rev.2 を元に戻す（アプリの Undo と同じ：履歴から戻し、版の記録を消す。実験は残る）
            inv.ForgetRevision(2);
            inv.Current = inv.History[inv.History.Count - 1];
            inv.History.RemoveAt(inv.History.Count - 1);
            // 次の変更は Rev.1 + 1 = 2 で作られるが、2 は使ったことがあるので 3 にする
            var next = Rev(inv.Current, 2, 1);
            inv.Renumber(next);
            Assert.AreEqual(3, next.Revision);
            Assert.AreEqual(1, next.ParentRevision);
            inv.History.Add(inv.Current); inv.Current = next;
            // 捨てた Rev.2 の実験は、今の版の実験にも、前の版の実験にも入らない
            Assert.IsFalse(inv.InLineage(2));
            Assert.IsTrue(inv.InLineage(1) && inv.InLineage(3));
            Assert.IsEmpty(DeveloperInfo.CurrentExperiments(inv));
            CollectionAssert.AreEqual(new[] { 1 }, PublicationBuilder.PublishedExperiments(inv).Select(e => e.Revision).ToArray());
        }

        [Test]
        public void AfterUndoBeforeAnyRun_TheNumberIsReused_AndSurvivesSaveAndLoad()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ilab-audit-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new InventionRepository(dir);
                var rev1 = Rev(Sample("desk_fan"), 1, null);
                var inv = new SavedInvention { Current = rev1 };
                // 実験する前に元に戻した版は何も残らないので、同じ番号を使ってよい
                var again = Rev(rev1, 2, 1);
                inv.Renumber(again);
                Assert.AreEqual(2, again.Revision);
                // 捨てた版の実験が保存に残っていれば、読み直したあとも番号を飛ばす
                inv.Experiments.Add(Run(2));
                repo.Save(inv);
                var back = repo.Load(rev1.Id, out var err);
                Assert.IsNull(err);
                var next = Rev(back.Current, 2, 1);
                back.Renumber(next);
                Assert.AreEqual(3, next.Revision);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        // ---------- 条件を外して測れなくなった合格条件 ----------
        static ExperimentPlan BreezePlan(InventionDna fan)
        {
            var p = new ExperimentPlan { Scenario = ExperimentCatalog.Stand, Mode = LabModes.Reality };
            Assert.IsTrue(PlanEditor.AddModule(p, "breeze", fan), "風を当てる相手を足せる");
            p.Criteria.Add(new PlanCriterion { Metric = "breezeAtTargetMs", Op = ">=", Value = 5f });
            p.Criteria.Add(new PlanCriterion { Metric = "breezeReachM", Op = ">=", Value = 1f });
            return p;
        }

        [Test]
        public void RemovingACondition_ReportsTheCriterionItMeasured()
        {
            var fan = Sample("desk_fan");
            var plan = BreezePlan(fan);
            CollectionAssert.IsEmpty(PlanEditor.LostCriteria(plan, fan));
            Assert.IsTrue(PlanEditor.RemoveModule(plan, "breeze"));
            var lost = PlanEditor.LostCriteria(plan, fan);
            Assert.AreEqual(1, lost.Count, string.Join(" / ", lost));
            StringAssert.Contains("相手に当たる風速", lost[0]);
            // 実行する計画からは外れる（これまでどおり）。だから実行の前に止める
            var removed = new List<string>();
            var eff = PlanEditor.Effective(plan, LabModes.Reality, 1, fan, removed);
            Assert.IsFalse(eff.Criteria.Any(c => c.Metric == "breezeAtTargetMs"));
        }

        [Test]
        public void ARealityOnlyCriterion_InADreamRun_IsNotLost()
        {
            var fan = Sample("desk_fan");
            var plan = BreezePlan(fan);
            plan.Criteria.Add(new PlanCriterion { Metric = "totalMassKg", Op = "<=", Value = 3f });
            plan.Mode = LabModes.Dream;
            CollectionAssert.IsEmpty(PlanEditor.LostCriteria(plan, fan), "重さと電力を入れた計算でだけ測れる基準は、空想の条件では外してよい");
        }

        // ---------- 期待の割合の下限 ----------
        [Test]
        public void ExpectedRatio_CannotGoBelowTheOriginalPlan()
        {
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.ApproachDevice, Expect = new ProgramExpectation { Joint = "", Behavior = "illuminate", MinRatio = 0.6f } };
            Assert.IsFalse(PlanEditor.StepExpect(plan, null, "minRatio", -1, 0.6f), "元の 60 % より下げない");
            Assert.IsTrue(PlanEditor.StepExpect(plan, null, "minRatio", +1, 0.6f));
            Assert.AreEqual(0.65f, plan.Expect.MinRatio, 1e-4f);
            Assert.IsTrue(PlanEditor.StepExpect(plan, null, "minRatio", -1, 0.6f));
            Assert.AreEqual(0.6f, plan.Expect.MinRatio, 1e-4f);
        }

        // ---------- 126：性能の値は部品の能力まで ----------
        static InventionDna Edited(string file, params (string from, string to)[] edits)
        {
            string text = Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text;
            foreach (var (a, b) in edits) { StringAssert.Contains(a, text); text = text.Replace(a, b); }
            var r = DnaJson.Parse(text);
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static ValidationReport EditedReport(string file, params (string from, string to)[] edits)
        {
            string text = Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text;
            foreach (var (a, b) in edits) text = text.Replace(a, b);
            return DnaJson.Parse(text);
        }

        [Test]
        public void AirSpeed_IsCappedByTheFan_PartNumberOrTypical()
        {
            // 品番「ファン（120 mm）」：110 m³/時 ÷ 直径 12 cm の口の面積 = 2.70 m/s
            var withModel = EditedReport("desk_fan", (@"{""airSpeed"": 2.7}", @"{""airSpeed"": 25}"));
            float q = 110f / 3600f / (Mathf.PI * 0.12f * 0.12f * 0.25f);
            Assert.AreEqual(q, withModel.Dna.FindBehavior("blow_air").Parameters["airSpeed"], 1e-3f);
            Assert.IsTrue(withModel.Warnings.Any(w => w.Contains("品番「ファン（120 mm）」") && w.Contains("能力の上限")), string.Join(" / ", withModel.Warnings));
            // 品番が無いファンは、ファンの品番の中央値（30 m³/時）で数える
            var typical = EditedReport("desk_fan", (@"""model"": ""fan-120"", ", ""), (@"{""airSpeed"": 2.7}", @"{""airSpeed"": 25}"));
            Assert.AreEqual(30f / 3600f / (Mathf.PI * 0.12f * 0.12f * 0.25f), typical.Dna.FindBehavior("blow_air").Parameters["airSpeed"], 1e-3f);
            Assert.IsTrue(typical.Warnings.Any(w => w.Contains("品番が無いので") && w.Contains("中央値")), string.Join(" / ", typical.Warnings));
            // 上限より弱い値は、そのまま
            Assert.AreEqual(1.5f, Edited("desk_fan", (@"{""airSpeed"": 2.7}", @"{""airSpeed"": 1.5}")).FindBehavior("blow_air").Parameters["airSpeed"], 1e-4f);
        }

        [Test]
        public void RaisingOnlyTheNumber_DoesNotChangeTheBreezeOrTheNoise_AndTheResultSaysWhy()
        {
            var atCap = Sample("desk_fan");
            var asked = Edited("desk_fan", (@"{""airSpeed"": 2.7}", @"{""airSpeed"": 25}"));
            var breeze = PlanCandidates.Standard(atCap).First(c => c.Plan.Scenario == ExperimentCatalog.Stand && c.Plan.Modules.Any(m => m.Type == "breeze")).Plan;
            var a = ScenarioRunner.RunPlan(atCap, PlanEditor.Clone(breeze)).Result;
            var b = ScenarioRunner.RunPlan(asked, PlanEditor.Clone(breeze)).Result;
            // 見本は 2.7 m/s（上限 2.702 m/s のすぐ下）
            Assert.AreEqual(a.Metric("breezeAtTargetMs").Value, b.Metric("breezeAtTargetMs").Value, 2e-3f, "25 m/s と書いても、ファンの能力の風しか届かない");
            Assert.IsTrue(b.Assumptions.Any(x => x.Contains("部品の能力の上限") && x.Contains("最大の回転")), string.Join(" / ", b.Assumptions));
            // 音は最大の回転（品番の 32 dB）で数える
            var noise = PlanCandidates.Standard(asked).First(c => c.Plan.Scenario == ExperimentCatalog.NoiseCheck).Plan;
            Assert.AreEqual(32f, ScenarioRunner.RunPlan(asked, PlanEditor.Clone(noise)).Result.Metric("operatingNoiseDb").Value, 1e-3f);
        }

        [Test]
        public void HoldForce_WithoutAModel_IsTheTypicalHook_AndARaiseAloneDoesNotImproveIt()
        {
            var board = Sample("door_board");
            float hook = PartModels.TypicalSpec("hook", "loadKg").Value * RealityModel.Gravity;
            // 評価の v10：部品はそのままで、取り付けの力だけ 200 N に上げる改良 → 部品の能力で切られて変わらない
            var p = new RevisionProposal { Source = "test" };
            p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = "attach", Parameter = "holdForceN", Value = 200f });
            Assert.AreEqual(hook, board.FindBehavior("attach").Parameters["holdForceN"], 0.1f, "見本はフックの中央値の力");
            var applied = RevisionEngine.Apply(board, p);
            Assert.IsFalse(applied.Success, "能力いっぱいなので、設計は変わらない");
            Assert.IsTrue(applied.Errors.Any(e => e.Contains("部品の能力の上限")), string.Join(" / ", applied.Errors));
            // 上限より下から上げたときは、変更の行も切られたあとの値になる
            var low = RevisionEngine.Apply(board, new RevisionProposal { Source = "test", Operations = { new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = "attach", Parameter = "holdForceN", Value = 10f } } });
            var back = RevisionEngine.Apply(low.NewDna, p);
            Assert.IsTrue(back.Success, string.Join(" / ", back.Errors));
            Assert.AreEqual(hook, back.NewDna.FindBehavior("attach").Parameters["holdForceN"], 1e-3f);
            StringAssert.StartsWith("49", back.Changes.Single().After, "200 N でなく、切られたあとの値");
            // オフラインの改良は、能力の高いフックの品番に替えて、その力まで上げる
            var offline = OfflineRevisionRules.Propose(board, "外れないようにしっかり付けて");
            Assert.IsTrue(offline.Operations.Any(o => o.Op == RevisionOps.SetModel && o.PartId == "hook-l" && o.Model == "hook-carabiner"), offline.Summary);
            var up = RevisionEngine.Apply(board, offline);
            Assert.IsTrue(up.Success, string.Join(" / ", up.Errors));
            float before = board.FindBehavior("attach").Parameters["holdForceN"];
            Assert.AreEqual(before + 30f, up.NewDna.FindBehavior("attach").Parameters["holdForceN"], 1e-2f, "規則の分（+30 N）だけ上がり、カラビナの力 196 N で切られない");
        }

        [Test]
        public void CushionThickness_IsCappedByThePart()
        {
            var r = EditedReport("phone_bumper", (@"""thicknessM"": 0.015", @"""thicknessM"": 0.15"));
            Assert.IsTrue(r.IsValid, r.Summary);
            var foam = r.Dna.FindPart(r.Dna.FindBehavior("impact_cushion").TargetPart);
            float thin = Mathf.Min(Mathf.Abs(foam.Scale.x), Mathf.Min(Mathf.Abs(foam.Scale.y), Mathf.Abs(foam.Scale.z)));
            Assert.AreEqual(thin, r.Dna.FindBehavior("impact_cushion").Parameters["thicknessM"], 1e-5f);
        }

        // ---------- 127：逆向きの合格条件・照度 ----------
        [Test]
        public void Criteria_InTheWrongDirection_OrAlwaysMet_AreRejected()
        {
            var breeze = ExperimentCatalog.Metric("breezeAtTargetMs");
            StringAssert.Contains("逆向き", ExperimentPlanJson.CriterionDirectionError(breeze, new PlanCriterion { Metric = "breezeAtTargetMs", Op = "<=", Value = 100f }));
            StringAssert.Contains("どんな結果でも", ExperimentPlanJson.CriterionDirectionError(ExperimentCatalog.Metric("detectionRate"), new PlanCriterion { Metric = "detectionRate", Op = ">=", Value = 0f }));
            Assert.IsNull(ExperimentPlanJson.CriterionDirectionError(breeze, new PlanCriterion { Metric = "breezeAtTargetMs", Op = ">=", Value = 1f }));
            Assert.IsNull(ExperimentPlanJson.CriterionDirectionError(ExperimentCatalog.Metric("burnMarginC"), new PlanCriterion { Metric = "burnMarginC", Op = ">=", Value = 0f }), "範囲の端でなければ 0 も使える");
            // 保温と保冷で良い向きが変わる計測は、どちらの向きも使える
            var end = ExperimentCatalog.Metric("endTempC");
            Assert.IsNull(ExperimentPlanJson.CriterionDirectionError(end, new PlanCriterion { Metric = "endTempC", Op = ">=", Value = 60f }));
            // 計画の検証でも断る
            var fan = Sample("desk_fan");
            var plan = PlanCandidates.Standard(fan).First(c => c.Plan.Modules.Any(m => m.Type == "breeze")).Plan;
            plan = PlanEditor.Clone(plan);
            plan.Criteria.Clear();
            plan.Criteria.Add(new PlanCriterion { Metric = "breezeAtTargetMs", Op = "<=", Value = 100f });
            var errors = new List<string>();
            ExperimentPlanJson.Validate(plan, fan, errors);
            Assert.IsTrue(errors.Any(e => e.Contains("逆向き")), string.Join(" / ", errors));
            // 既定の基準は、どれも向きの決まりを守る
            foreach (var d in ExperimentCatalog.DefaultCriteria)
                Assert.IsNull(ExperimentPlanJson.CriterionDirectionError(ExperimentCatalog.Metric(d.Metric), d), d.Metric);
        }

        [Test]
        public void FootIlluminance_CountsOnlyTheLightTheInventionAdds()
        {
            var r = DnaJson.Parse(@"{ ""schemaVersion"": 3, ""id"": ""dim"", ""name"": ""t"", ""purpose"": ""t"", ""tags"": [""lighting""], ""mount"": ""back"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0, 0], ""scale"": [0.2, 0.2, 0.1] }, { ""id"": ""lamp"", ""type"": ""light"", ""position"": [0, 0, 0.075], ""scale"": [0.05, 0.05, 0.05] } ],
  ""behaviors"": [ { ""type"": ""illuminate"", ""targetPart"": ""lamp"", ""parameters"": { ""lumens"": 10, ""beamAngleDeg"": 60, ""tiltDeg"": 50 } } ], ""revision"": 1, ""parentRevision"": null }");
            Assert.IsTrue(r.IsValid, r.Summary);
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.Stand, Mode = LabModes.Dream, Seed = 1 };
            var dark = new PlanModule { Type = "darkness" };
            dark.Params["lux"] = 1000f; // 周りが明るい
            plan.Modules.Add(dark);
            plan.Criteria.Add(new PlanCriterion { Metric = "footIlluminance", Op = ">=", Value = 10f });
            var res = ScenarioRunner.RunPlan(r.Dna, plan).Result;
            float added = IlluminateModel.Evaluate(10f, 60f, 50f, BodyGeometry.MountHeight("back")).AverageLx;
            Assert.AreEqual(added, res.Metric("footIlluminance").Value, 1e-4f, "周りの 1000 lx は足さない");
            Assert.IsFalse(res.Passed == true, "周りを明るくしても、暗い明かりは合格にならない");
        }
    }
}
