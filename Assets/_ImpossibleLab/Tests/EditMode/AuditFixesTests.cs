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
    /// 部品の能力を超える性能の値（SERVICE_READINESS 126）・逆向きの合格条件と周りの明るさを足す照度（127）・
    /// 承認待ちの設計を残す（132）・AI の実験の案を保存する（135）・改良に送る結果（136）・名前を変える（D-97））。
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

        // ---------- D-94：ファンの電力は、音と同じ回転で数える ----------
        static EnergyModel.Consumer FanUse(InventionDna dna) =>
            EnergyModel.Evaluate(dna, 8f, 20f, 0f).Consumers.Single(c => c.Type == "fan");

        [Test]
        public void FanPower_FollowsTheSpin_LikeTheNoise_AndKeepsTheFilterWork()
        {
            // 上限で回す扇風機（120 mm・品番 3.0 W）は品番の電力。実験の「機能の消費電力」も同じ値
            var full = Sample("desk_fan");
            float area = Mathf.PI * 0.12f * 0.12f * 0.25f;
            float r = 2.7f * area * 3600f / 110f;
            Assert.AreEqual(3f * r * r * r, FanUse(full).Watts, 1e-3f);
            Assert.AreEqual(EnergyModel.Source.Model, FanUse(full).From);
            var breeze = PlanEditor.Clone(PlanCandidates.Standard(full).First(c => c.Plan.Scenario == ExperimentCatalog.Stand && c.Plan.Modules.Any(m => m.Type == "breeze")).Plan);
            breeze.Mode = LabModes.Reality;
            Assert.AreEqual(FanUse(full).Watts, ScenarioRunner.RunPlan(full, breeze).Result.Metric("blockPowerW").Value, 1e-3f, "吹き出しの風の式（0.5 W）ではなく、ファンを回す電力");

            // 風を半分にすると、回転も半分で、電力は 3 乗の 1/8
            var half = Edited("desk_fan", (@"{""airSpeed"": 2.7}", @"{""airSpeed"": 1.35}"));
            Assert.AreEqual(3f * (r / 2f) * (r / 2f) * (r / 2f), FanUse(half).Watts, 1e-3f);

            // 空気清浄機は、フィルターに風を通す電力（式）の方が大きいので、式の値のまま
            var purifier = Sample("air_purifier");
            AirCleanModel.FilterSpec(purifier.FindPart("hepa"), out float eff, out float pa);
            float filterWork = AirCleanModel.Evaluate(110f, eff, pa, 30f).PowerW;
            Assert.Greater(filterWork, 3f);
            Assert.AreEqual(filterWork, FanUse(purifier).Watts, 1e-3f);
            Assert.AreEqual(EnergyModel.Source.Behavior, FanUse(purifier).From);

            // 吸い込む機能の相手が吸い込み口でも、電力は風を受け持つファンで 1 回だけ数える
            var vacuum = Sample("desk_vacuum");
            var use = EnergyModel.Evaluate(vacuum, 8f, 20f, 0f);
            Assert.IsFalse(use.Consumers.Any(c => c.PartId == "inlet"), string.Join(", ", use.Consumers.Select(c => c.PartId + " " + c.Watts)));
            Assert.AreEqual(FanUse(vacuum).Watts, use.UsePowerW, 1e-4f);
        }

        // ---------- 改良を頼むときに送る結果（136） ----------
        [Test]
        public void Revise_SendsOnlyTheResultOfTheVersionBeingRevised()
        {
            var rev1 = Rev(Sample("desk_fan"), 1, null);
            var rev2 = Rev(rev1, 2, 1);
            var inv = new SavedInvention { Current = rev2 };
            inv.History.Add(rev1);
            var r1 = Run(1);
            inv.Experiments.Add(r1);
            // Rev.2 はまだ実験していない：最後の結果が Rev.1 でも、Rev.2 の結果として送らない
            Assert.IsNull(inv.ResultForRevision(rev2, r1));
            var r2 = Run(2);
            inv.Experiments.Add(r2);
            Assert.AreSame(r2, inv.ResultForRevision(rev2, null), "開き直したあと（画面の最後の結果が無い）も、その版の記録から選ぶ");
            Assert.AreSame(r2, inv.ResultForRevision(rev2, r1));
            // 元に戻した Rev.1 を直すときは、Rev.1 の結果
            Assert.AreSame(r1, inv.ResultForRevision(rev1, r2));
            // 重さと電力を入れない、前の版の空想の条件の記録は送らない
            var dream = new RainExperimentResult { Revision = 2, Environment = LabEnvironments.RainLab, Config = new RainExperimentConfig { Mode = LabModes.Dream } };
            inv.Experiments.Add(dream);
            Assert.AreSame(r2, inv.ResultForRevision(rev2, dream));
        }

        // ---------- AI の実験の案を発明と一緒に保存する（135） ----------
        [Test]
        public void AiPlans_AreSavedWithTheInvention_AndBrokenOnesAreDropped()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ilab-aiplans-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new InventionRepository(dir);
                var fan = Sample("desk_fan");
                var plan = PlanCandidates.Standard(fan).First().Plan;
                var inv = new SavedInvention { Current = fan };
                inv.AiPlans.Add(new ProposedPlan { Title = "<size=90>風の強さ</size>", Aim = "机の上で風を測る", Plan = plan });
                repo.Save(inv);
                var back = repo.Load(fan.Id, out var err);
                Assert.IsNotNull(back, err);
                Assert.AreEqual(1, back.AiPlans.Count);
                Assert.IsFalse(back.AiPlans[0].Title.Contains("<"), "書式のタグとして読まれない：" + back.AiPlans[0].Title);
                Assert.AreEqual("机の上で風を測る", back.AiPlans[0].Aim);
                Assert.IsTrue(PlanCandidates.SameShape(plan, back.AiPlans[0].Plan), "計画の形がそのまま戻る");
                Assert.IsTrue(PlanCandidates.Build(back.Current, back.AiPlans).Any(c => c.FromAi), "読み直した案が実験の候補に出る");

                // 形の検証を通らない案は外す（発明そのものは読める）
                string path = Path.Combine(dir, "inventions", fan.Id + ".json");
                var root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path));
                ((Newtonsoft.Json.Linq.JArray)root["aiPlans"]).Add(Newtonsoft.Json.Linq.JObject.Parse(@"{""title"": ""壊れた案"", ""plan"": {""scenario"": ""no_such_scenario""}}"));
                File.WriteAllText(path, root.ToString());
                back = repo.Load(fan.Id, out err);
                Assert.IsNotNull(back, err);
                Assert.AreEqual(1, back.AiPlans.Count);

                // 案の欄が無い前の保存も読める
                root.Remove("aiPlans");
                File.WriteAllText(path, root.ToString());
                back = repo.Load(fan.Id, out err);
                Assert.IsNotNull(back, err);
                Assert.AreEqual(0, back.AiPlans.Count);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        // ---------- 承認待ちの設計を残す（132） ----------
        [Test]
        public void PendingDesign_SurvivesARestart_UntilApprovedOrReplaced()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ilab-pending-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new InventionRepository(dir);
                var fan = Sample("desk_fan");
                var outcome = new DesignOutcome { Status = DesignStatus.Success, Dna = fan, Source = "ai", Message = "AI が設計しました", PlansLater = true };
                outcome.DesignPoints.Add("<b>風</b>を首振りで広げる");
                PendingDesignStore.Save(dir, outcome, "机の上で使う小さな扇風機");
                Assert.AreEqual(0, repo.List().Count, "保存した発明の一覧には出さない");

                var back = PendingDesignStore.Load(dir, out string request);
                Assert.IsNotNull(back);
                Assert.AreEqual(DesignStatus.Success, back.Status);
                Assert.AreEqual(DnaJson.ToJson(fan), DnaJson.ToJson(back.Dna));
                Assert.AreEqual("机の上で使う小さな扇風機", request);
                Assert.AreEqual("ai", back.Source);
                Assert.AreEqual("AI が設計しました", back.Message);
                Assert.IsTrue(back.PlansLater, "案を頼んでいる途中で止まったら、戻ったときに頼み直す");
                Assert.IsFalse(back.DesignPoints[0].Contains("<"), back.DesignPoints[0]);
                Assert.IsNotNull(back.Report);

                // 案が届いたら、案ごと残す（もう頼まない）
                outcome.Plans.Add(new ProposedPlan { Title = "風の強さ", Plan = PlanCandidates.Standard(fan).First().Plan });
                outcome.PlansLater = false;
                PendingDesignStore.Save(dir, outcome, "机の上で使う小さな扇風機");
                back = PendingDesignStore.Load(dir, out _);
                Assert.AreEqual(1, back.Plans.Count);
                Assert.IsFalse(back.PlansLater);

                // 壊れた・検証を通らない設計は使わない
                string path = PendingDesignStore.PathIn(dir);
                File.WriteAllText(path, "{");
                Assert.IsNull(PendingDesignStore.Load(dir, out _));
                var bad = Newtonsoft.Json.Linq.JObject.Parse(@"{""format"": 1, ""dna"": {""id"": ""../x""}}");
                File.WriteAllText(path, bad.ToString());
                Assert.IsNull(PendingDesignStore.Load(dir, out _));

                // 承認した・新しく頼んだら消す
                PendingDesignStore.Save(dir, outcome, "机の上で使う小さな扇風機");
                PendingDesignStore.Clear(dir);
                Assert.IsFalse(File.Exists(path));
                Assert.IsNull(PendingDesignStore.Load(dir, out _));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Test]
        public void InstructionScreen_CanGoBackToThePendingDesign()
        {
            var sm = new AppStateMachine();
            Assert.IsTrue(sm.Transition(LabState.AwaitingApproval), "起動した直後の指示の画面から");
            Assert.IsTrue(sm.Transition(LabState.Drafting), "指示に戻る");
            Assert.IsTrue(sm.Transition(LabState.AwaitingApproval), "設計の確認に戻る");
            Assert.IsTrue(sm.Transition(LabState.Building));
            Assert.IsTrue(sm.Transition(LabState.Editing));
            Assert.IsFalse(sm.Transition(LabState.AwaitingApproval), "編集の画面からは戻らない（指示の画面を通る）");
        }

        // ---------- 名前を変える（D-97） ----------
        [Test]
        public void NameRules_MatchTheDesignCheck()
        {
            Assert.AreEqual("名前を入れてください", NameRules.Check("　 ", out var clean));
            Assert.IsNull(clean);
            Assert.AreEqual("名前を入れてください", NameRules.Check(null, out _));
            Assert.AreEqual("名前は 1 行で入れてください", NameRules.Check("雨よけ\n帽子", out _));
            Assert.IsNotNull(NameRules.Check(new string('長', LabCatalog.MaxNameLength + 1), out _));
            Assert.IsNull(NameRules.Check(new string('長', LabCatalog.MaxNameLength), out clean));
            Assert.AreEqual(LabCatalog.MaxNameLength, clean.Length);
            // 書式のタグとして読まれる山かっこは普通の文字にし、前後の空白は除く（設計の検証の name と同じ）
            Assert.IsNull(NameRules.Check("  頭の上の<b>雨よけ</b> ", out clean));
            Assert.AreEqual("頭の上の＜b＞雨よけ＜/b＞", clean);
            Assert.AreEqual("雨よけ帽子", NameRules.FromSpeech(" 雨よけ帽子。"));
        }

        [Test]
        public void Rename_KeepsTheRevision_NamesTheOlderVersions_AndSurvivesSaveAndLoad()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ilab-rename-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new InventionRepository(dir);
                var rev1 = Rev(Sample("desk_fan"), 1, null);
                var inv = new SavedInvention { Current = Rev(rev1, 2, 1) };
                inv.History.Add(rev1);
                inv.Experiments.Add(Run(1));
                string id = inv.Current.Id;
                inv.Rename("風の机上ファン");
                Assert.AreEqual(2, inv.Current.Revision, "版の番号は上げない");
                Assert.AreEqual("風の机上ファン", inv.Current.Name);
                Assert.AreEqual("風の机上ファン", inv.History[0].Name, "元に戻しても古い名前に戻らない");
                repo.Save(inv);
                var back = repo.Load(id, out var err);
                Assert.IsNull(err);
                Assert.AreEqual(id, back.Current.Id, "ID は変えない");
                Assert.AreEqual("風の机上ファン", back.Current.Name);
                Assert.IsTrue(back.History.All(h => h.Name == "風の机上ファン"));
                Assert.AreEqual(1, back.Experiments.Count, "実験の記録はそのまま");
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        /// <summary>
        /// ごみ箱（2026-12-14、SERVICE_READINESS 131）：削除した発明が並び、戻すと改良の履歴と実験の記録も戻る。
        /// 同じ ID の保存がある間は出さない。2 回削除したら新しいほうを出す。期限（30 日）を過ぎたものは出さず、戻せない。
        /// </summary>
        [Test]
        public void Trash_ListsDeletedInventions_AndRestoresThemWithTheirRecords()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ilab-trash-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new InventionRepository(dir);
                string trashDir = Path.Combine(dir, "inventions", "trash");
                var rev1 = Rev(Sample("desk_fan"), 1, null);
                var inv = new SavedInvention { Current = Rev(rev1, 2, 1) };
                inv.History.Add(rev1);
                inv.Experiments.Add(Run(1));
                string id = inv.Current.Id;
                repo.Save(inv);
                Assert.AreEqual(0, repo.ListTrash().Count);
                Assert.IsTrue(repo.Delete(id));
                var trash = repo.ListTrash();
                Assert.AreEqual(1, trash.Count);
                Assert.AreEqual(id, trash[0].Id);
                Assert.AreEqual(inv.Current.Name, trash[0].Name);
                Assert.AreEqual(2, trash[0].Revision);
                Assert.IsNotNull(trash[0].Dna);
                Assert.AreEqual(InventionRepository.TrashDays, trash[0].DaysLeft(System.DateTime.UtcNow), "削除したときは 30 日");

                Assert.IsTrue(repo.Restore(id, out var err), err);
                Assert.IsTrue(repo.Exists(id));
                Assert.AreEqual(0, repo.ListTrash().Count);
                var back = repo.Load(id, out err);
                Assert.IsNull(err);
                Assert.AreEqual(1, back.History.Count, "改良の履歴も戻る");
                Assert.AreEqual(1, back.Experiments.Count, "実験の記録も戻る");
                Assert.IsFalse(repo.Restore(id, out err), "ごみ箱に無いものは戻せない");

                // 同じ ID を 2 回削除したときは、新しく削除したほうを出す。同じ ID の保存がある間は出さない
                repo.Delete(id);
                var newest = Directory.GetFiles(trashDir).Single();
                var olderAt = System.DateTime.UtcNow.AddDays(-2);
                File.Copy(newest, Path.Combine(trashDir, $"{id}.{olderAt.Ticks}.json"));
                trash = repo.ListTrash();
                Assert.AreEqual(1, trash.Count, "同じ ID は 1 件だけ");
                Assert.Greater(trash[0].DeletedAtUtc, olderAt.AddDays(1), "新しく削除したほう");
                repo.Save(back);
                Assert.AreEqual(0, repo.ListTrash().Count, "同じ ID の保存がある間は出さない");
                Assert.IsFalse(repo.Restore(id, out err), "同じ ID の保存があるときは戻さない");

                // 期限を過ぎたものは出さず、戻せない（次にアプリを開いたときに消える）
                foreach (var f in Directory.GetFiles(trashDir)) File.Delete(f);
                repo.Delete(id);
                var only = Directory.GetFiles(trashDir).Single();
                long expired = System.DateTime.UtcNow.AddDays(-(InventionRepository.TrashDays + 1)).Ticks;
                File.Move(only, Path.Combine(trashDir, $"{id}.{expired}.json"));
                Assert.AreEqual(0, repo.ListTrash().Count, "期限を過ぎたものは出さない");
                Assert.IsFalse(repo.Restore(id, out err));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        // ---------- 版の一覧・比べる・選んだ版に戻す（SERVICE_READINESS 137） ----------
        static RevisionResult Change(InventionDna dna, RevisionOperation op)
        {
            var proposal = new RevisionProposal { Source = "manual", Summary = "test" };
            proposal.Operations.Add(op);
            var res = RevisionEngine.Apply(dna, proposal);
            Assert.IsTrue(res.Success, string.Join(" / ", res.Errors));
            return res;
        }

        [Test]
        public void Versions_CompareAnyTwo_AndRestoreAddsANewRevisionWithoutDroppingLaterOnes()
        {
            // Rev.1 → Rev.2（風を弱く）→ Rev.3（台の素材と、ファンの品番）
            var rev1 = Rev(Sample("desk_fan"), 1, null);
            var r2 = Change(rev1, new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = "blow_air", Parameter = "airSpeed", Value = 2.0f });
            var inv = new SavedInvention { Current = rev1 };
            inv.Renumber(r2.NewDna); inv.History.Add(inv.Current); inv.Current = r2.NewDna; inv.RecordRevision(r2, new RevisionProposal { Source = "ai", Summary = "風を弱く" }, "音を静かに", "2026-12-14T10:00:00");
            var basePart = inv.Current.FindPart("base");
            string otherMaterial = LabCatalog.Materials.First(m => m.Id != basePart.MaterialOrDefault).Id;
            var r3 = Change(inv.Current, new RevisionOperation { Op = RevisionOps.UpdatePart, PartId = "base", Material = otherMaterial });
            inv.Renumber(r3.NewDna); inv.History.Add(inv.Current); inv.Current = r3.NewDna; inv.RecordRevision(r3, null, null, "2026-12-14T10:05:00");
            var fan = inv.Current.FindPart("fan");
            var otherFan = PartModels.OfType("fan").FirstOrDefault(m => m.Id != fan.Model && m.Shape == fan.ShapeOrDefault);
            if (otherFan != null) fan.Model = otherFan.Id;
            inv.Experiments.Add(Run(1)); inv.Experiments.Add(Run(2)); inv.Experiments.Add(Run(3));

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, VersionCompare.Lineage(inv).Select(d => d.Revision).ToArray());
            Assert.AreEqual(2, VersionCompare.LastResult(inv, 2).Revision);
            Assert.IsNull(VersionCompare.LastResult(inv, 9));

            // 違い：Before は比べる相手（Rev.3）、After は選んだ版（Rev.1）。値・素材・品番が出る
            var lines = VersionCompare.Changes(inv.Current, rev1);
            var speed = lines.Single(l => l.Label.Contains("風") || l.Label.Contains(LabCatalog.Behavior("blow_air").Param("airSpeed").LabelJa));
            StringAssert.StartsWith("2.0", speed.Before);
            StringAssert.StartsWith("2.7", speed.After);
            Assert.IsTrue(lines.Any(l => l.Label.EndsWith("：素材") && l.Before == LabCatalog.Material(otherMaterial).LabelJa), "素材の違い");
            if (otherFan != null) Assert.IsTrue(lines.Any(l => l.Label.EndsWith("：品番") && l.Before == otherFan.LabelJa), "品番の違い");
            Assert.IsTrue(lines.All(l => !l.Label.Contains("fan") && !l.Label.Contains("base")), "内部の id は出さない");
            // 部品の有無と位置
            var moved = Rev(rev1, 7, 6);
            moved.FindPart("button").Position += new Vector3(0f, 0.05f, 0f);
            moved.Parts.RemoveAll(x => x.Id == "guard");
            var ml = VersionCompare.Changes(rev1, moved);
            Assert.IsTrue(ml.Any(l => l.Label.EndsWith("：位置")), "位置の違い");
            Assert.IsTrue(ml.Any(l => l.Label == "部品" && l.After == "なし"), "なくなった部品");

            // 名前・外観・版の番号だけが違うものは、同じ中身
            var look = Rev(rev1, 5, 4);
            look.Name = "別の名前"; look.Appearance = LabCatalog.Appearances.First(a => a.Id != rev1.Appearance).Id;
            Assert.IsTrue(VersionCompare.SameDesign(rev1, look));
            Assert.IsEmpty(VersionCompare.Changes(rev1, look));
            Assert.IsFalse(VersionCompare.SameDesign(rev1, inv.Current));

            // 戻せないとき
            Assert.IsNull(inv.BuildRestore(3, out var err)); StringAssert.Contains("今の版", err);
            Assert.IsNull(inv.BuildRestore(9, out err)); StringAssert.Contains("残っていません", err);

            // Rev.1 に戻す：Rev.4 として足し、Rev.2・Rev.3 と実験はそのまま。名前と外観は今のまま
            inv.Current.Appearance = look.Appearance;
            var res = inv.BuildRestore(1, out err);
            Assert.IsNotNull(res, err);
            inv.Renumber(res.NewDna);
            Assert.AreEqual(4, res.NewDna.Revision);
            Assert.AreEqual(3, res.NewDna.ParentRevision);
            Assert.IsTrue(VersionCompare.SameDesign(rev1, res.NewDna), "中身は Rev.1 と同じ");
            Assert.AreEqual(look.Appearance, res.NewDna.Appearance, "外観は今のまま");
            Assert.IsNotEmpty(res.Changes);
            inv.History.Add(inv.Current); inv.Current = res.NewDna;
            inv.RecordRevision(res, new RevisionProposal { Source = "manual", Summary = "Rev.1 の中身に戻した" }, null, "2026-12-14T10:10:00");
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, VersionCompare.Lineage(inv).Select(d => d.Revision).ToArray());
            Assert.AreEqual(3, inv.Experiments.Count, "実験の記録は消さない");
            Assert.IsTrue(inv.InLineage(2) && inv.InLineage(3), "後の版も今の版に至る版のまま");
            Assert.AreEqual("manual", inv.NoteFor(4).Source);
            Assert.AreEqual(3, inv.NoteFor(4).ParentRevision);
            Assert.IsNotNull(inv.NoteFor(2), "Rev.2 の記録も残る");
            Assert.IsNull(VersionCompare.LastResult(inv, 4), "戻した版は、まだ実験していない");
            // 今の版と同じ中身の版には戻さない
            Assert.IsNull(inv.BuildRestore(1, out err)); StringAssert.Contains("同じ中身", err);
            // 保存して読み直しても、版の一覧は同じ
            string dir = Path.Combine(Path.GetTempPath(), "ilab-versions-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new InventionRepository(dir);
                repo.Save(inv);
                var back = repo.Load(inv.Current.Id, out err);
                Assert.IsNull(err);
                CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, VersionCompare.Lineage(back).Select(d => d.Revision).ToArray());
                Assert.IsTrue(VersionCompare.SameDesign(back.Current, rev1));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }
    }
}
