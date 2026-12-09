using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// 機能 第2弾（2026-12-01）：吸い込む・こする/拭く・空気をきれいにする・加湿・決まった量を出す・もむ・体を支える。
    /// あわせて第1弾の表で★を付けた部品（スプリンクラー・ダクト・プロジェクター・ホルダー・引き出し）。
    /// 式は手計算と比べ、実験は標準の候補で動くこと・合否・改良の案・電力を確かめる（docs/blocks.md 16章）。
    /// </summary>
    public class FunctionBatch2Tests
    {
        static readonly string[] NewTypes = { "sprinkler", "duct", "suction_inlet", "filter", "atomizer", "brush", "wiper", "roller",
            "dispenser", "hopper", "drawer", "holder", "projector", "seat", "backrest", "massage_ball" };
        static readonly string[] NewBehaviors = { "vacuum", "scrub", "purify_air", "humidify", "dispense", "massage", "support_body" };

        static InventionDna Dna(string mount, string parts, string behaviors, bool body = true)
        {
            string bodyPart = body ? @"{ ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0.1, 0], ""scale"": [0.2, 0.2, 0.2] }, " : "";
            string json = $@"{{ ""schemaVersion"": 3, ""id"": ""f2-{mount}"", ""name"": ""テスト"", ""purpose"": ""テスト"", ""tags"": [""daily""], ""mount"": ""{mount}"",
  ""parts"": [ {bodyPart}{parts} ],
  ""behaviors"": [ {behaviors} ], ""revision"": 1, ""parentRevision"": null }}";
            var r = DnaJson.Parse(json);
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static string Part(string id, string type, float x, float y, float z, float py = 0.25f, float pz = 0.12f, string extra = "") =>
            $@"{{ ""id"": ""{id}"", ""type"": ""{type}"", ""position"": [0, {py}, {pz}], ""scale"": [{x}, {y}, {z}]{extra} }}";
        static string Beh(string type, string target, string pars) => $@"{{ ""type"": ""{type}"", ""targetPart"": ""{target}"", ""parameters"": {{ {pars} }} }}";

        static InventionDna Vacuum(float q = 40f, bool brush = false) => Dna("ground",
            Part("inlet", "suction_inlet", 0.25f, 0.04f, 0.07f, 0.02f) + ", " + Part("fan", "fan", 0.08f, 0.08f, 0.025f, 0.15f, 0f)
            + (brush ? ", " + Part("brs", "brush", 0.22f, 0.03f, 0.04f, 0.02f, 0.2f) : ""),
            Beh("vacuum", "inlet", $@"""airflowM3h"": {q}, ""sweepSpeed"": 0.3"));
        static InventionDna Mop(float press = 10f, bool motor = false) => Dna("ground",
            Part("mop", "wiper", 0.3f, 0.03f, 0.12f, 0.015f) + (motor ? ", " + Part("mot", "motor", 0.04f, 0.04f, 0.04f, 0.15f, 0f) : ""),
            Beh("scrub", "mop", $@"""pressN"": {press}, ""sweepSpeed"": 0.3"));
        static InventionDna Purifier(float q = 120f, string model = "flt-hepa") => Dna("ground",
            Part("flt", "filter", 0.25f, 0.25f, 0.04f, 0.35f, 0.08f, $@", ""model"": ""{model}""") + ", " + Part("fan", "fan", 0.12f, 0.12f, 0.04f, 0.35f, 0f, @", ""model"": ""fan-120"""),
            Beh("purify_air", "flt", $@"""airflowM3h"": {q}"));
        static InventionDna Humidifier(float ml = 300f) => Dna("ground",
            Part("mist", "atomizer", 0.08f, 0.06f, 0.08f, 0.25f, 0f) + ", " + Part("tank", "tank", 0.15f, 0.2f, 0.15f, 0.1f, 0f),
            Beh("humidify", "mist", $@"""mistMlH"": {ml}"), body: false);
        static InventionDna Feeder(float g = 20f, string model = "dsp-rotary") => Dna("ground",
            Part("dsp", "dispenser", 0.1f, 0.12f, 0.1f, 0.06f, 0f, $@", ""model"": ""{model}""") + ", " + Part("hop", "hopper", 0.18f, 0.2f, 0.18f, 0.22f, 0f, @", ""model"": ""hop-3l"""),
            Beh("dispense", "dsp", $@"""portionG"": {g}, ""timesPerDay"": 2"), body: false);
        static InventionDna Massager(float press = 30f, float dia = 0.04f) => Dna("back",
            Part("ball", "massage_ball", dia, dia, dia, 0.1f, 0.12f, @", ""shape"": ""sphere"""),
            Beh("massage", "ball", $@"""pressN"": {press}, ""minutes"": 15"));
        static InventionDna Chair(float seatT = 0.03f, string seatMat = "plastic", float backY = 0.75f) => Dna("ground",
            Part("leg1", "leg", 0.03f, 0.43f, 0.03f, 0.215f, 0.17f) + ", " + Part("leg2", "leg", 0.03f, 0.43f, 0.03f, 0.215f, -0.17f)
            + $@", {{ ""id"": ""leg3"", ""type"": ""leg"", ""position"": [0.17, 0.215, 0], ""scale"": [0.03, 0.43, 0.03] }}"
            + $@", {{ ""id"": ""leg4"", ""type"": ""leg"", ""position"": [-0.17, 0.215, 0], ""scale"": [0.03, 0.43, 0.03] }}"
            + ", " + Part("seat", "seat", 0.4f, seatT, 0.4f, 0.43f + seatT * 0.5f, 0f, $@", ""material"": ""{seatMat}""")
            + ", " + Part("back", "backrest", 0.4f, 0.4f, 0.03f, backY, -0.2f),
            Beh("support_body", "seat", @"""userKg"": 70"), body: false);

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

        static float V(CourseRun run, string key)
        {
            var m = run.Result.Metric(key);
            Assert.IsNotNull(m, key + " が結果にない：" + string.Join(", ", run.Result.Metrics.Select(x => x.Key)));
            return m.Value;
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
            }
            foreach (var b in NewBehaviors)
            {
                var info = LabCatalog.Behavior(b);
                Assert.IsNotNull(info, b);
                Assert.IsTrue(info.ExposeToAi, b);
                foreach (var t in info.AllowedTargetTypes) Assert.IsNotNull(LabCatalog.Part(t), $"{b} の対象 {t}");
            }
            Assert.Contains("sprinkler", LabCatalog.Behavior("spray_water").AllowedTargetTypes);
            Assert.Contains("projector", LabCatalog.Behavior("show_display").AllowedTargetTypes);
            Assert.Contains("holder", LabCatalog.Behavior("attach").AllowedTargetTypes);
            Assert.Contains("drawer", LabCatalog.Behavior("open_close").AllowedTargetTypes);
        }

        // ---------- 式（手計算） ----------

        [Test] public void Vacuum_InletSpeedAndPickup_MatchHandCalculation()
        {
            // 30 m³/時 ÷ (0.17 m × 0.01 m) = 4.90 m/s。1 mm の粒は 6 m/s（ブラシで 3.6 m/s）
            Assert.AreEqual(30f / 3600f / (0.17f * 0.01f), VacuumModel.InletMs(30f, 0.17f), 1e-3f);
            Assert.AreEqual(6f, VacuumModel.NeedMs(1f, false), 1e-4f);
            Assert.AreEqual(3.6f, VacuumModel.NeedMs(1f, true), 1e-4f);
            var weak = VacuumModel.Evaluate(30f, 0.17f, 0.3f, 4f, 5f, 1f, false);
            Assert.AreEqual((4.902f / 6f - 0.5f) / 0.5f, weak.PickProb, 2e-3f);
            var brushed = VacuumModel.Evaluate(30f, 0.17f, 0.3f, 4f, 5f, 1f, true);
            Assert.AreEqual(1f, brushed.PickProb, 1e-4f);
            Assert.AreEqual(1f - Mathf.Exp(-0.17f * 0.3f * 300f / 4f), brushed.Coverage, 1e-4f);
            Assert.Greater(brushed.PickedRatio, 0.95f);
        }

        [Test] public void Scrub_PressureAndPasses_MatchHandCalculation()
        {
            // モップ 30 × 12 cm に 10 N → 278 Pa。落ちにくさ 2：1 回で 1 − e^(−278/600) = 37%。6.75 回通って残り e^(−2.5) = 8%
            var r = ScrubModel.Evaluate(10f, 0.036f, 0.3f, 0.3f, 5f, 4f, 2f, false);
            Assert.AreEqual(277.8f, r.PressurePa, 0.1f);
            Assert.AreEqual(1f - Mathf.Exp(-277.8f / 600f), r.PerPass, 1e-3f);
            Assert.AreEqual(6.75f, r.Passes, 1e-3f);
            Assert.AreEqual(Mathf.Exp(-6.75f * r.PerPass), r.StainLeft, 1e-4f);
            Assert.AreEqual(0f, r.PowerW);
            Assert.Greater(ScrubModel.Evaluate(10f, 0.036f, 0.3f, 0.3f, 5f, 4f, 2f, true).PowerW, 0f);
        }

        [Test] public void AirCleanAndHumidify_MatchHandCalculation()
        {
            // 120 m³/時 × 0.997 ÷ 24 m³ = 4.99 回/時。半分になるまで 60 ln2 ÷ 4.99 = 8.3 分。電力 120/3600 × 180 ÷ 0.25 = 24 W
            var a = AirCleanModel.Evaluate(120f, 0.997f, 150f, 24f);
            Assert.AreEqual(120f * 0.997f / 24f, a.ChangesPerHour, 1e-3f);
            Assert.AreEqual(60f * Mathf.Log(2f) / a.ChangesPerHour, a.HalfMin, 1e-3f);
            Assert.AreEqual(24f, a.PowerW, 1e-3f);
            // 300 mL/時 × 0.5 = 150 g/時。ずっと続けると 100 × 150 ÷ (0.5 × 24 × 17.3) = 72%、1 時間で (1 − e^−0.5) = 39% → 30 + 28 = 58%
            var h = HumidifyModel.Evaluate(300f, 24f, 30f, 1f);
            float rise = 100f * 150f / (0.5f * 24f * 17.3f);
            Assert.AreEqual(30f + rise * (1f - Mathf.Exp(-0.5f)), h.RhAfter, 1e-2f);
            Assert.AreEqual(Mathf.Min(100f, 30f + rise), h.RhSteady, 1e-2f);
            Assert.AreEqual(24f, h.PowerW, 1e-3f);
        }

        [Test] public void DispenseMassageSeatProjector_MatchHandCalculation()
        {
            // ホッパー 3 L × 0.45 kg/L ÷ 20 g = 67.5 回、1 日 2 回で 33.75 日。シードが同じなら同じ量
            var d = DispenseModel.Evaluate(20f, 2f, 6f, 3f, 10, 1234);
            Assert.AreEqual(67.5f, d.Servings, 1e-3f);
            Assert.AreEqual(33.75f, d.Days, 1e-3f);
            CollectionAssert.AreEqual(d.Doses, DispenseModel.Evaluate(20f, 2f, 6f, 3f, 10, 1234).Doses);
            Assert.AreEqual(6f * Mathf.Sqrt(5f / 2f), DispenseModel.CvFor(6f, 2f), 1e-4f); // 少ない量はばらつきが増える
            // もみ玉 4 cm、当たる径 1.6 cm、30 N → 149 kPa（痛みの目安 300 kPa の約半分）
            var m = MassageModel.Evaluate(30f, 0.04f);
            Assert.AreEqual(30f / (Mathf.PI * 0.25f * 0.016f * 0.016f) / 1000f, m.KPa, 0.1f);
            Assert.AreEqual(m.KPa / 300f, m.PainRatio, 1e-4f);
            // 樹脂の座面 40 × 3 × 40 cm：2 × (40 MPa ÷ 2) × 0.4 × 0.03² ÷ (3 × 0.4) = 12000 N → ÷ (g × 2) = 612 kg
            var seat = new PartSpec { Id = "s", Type = "seat", Shape = "box", Material = "plastic", Scale = new Vector3(0.4f, 0.03f, 0.4f) };
            Assert.AreEqual(12000f / (RealityModel.Gravity * 2f), SeatModel.PlateKg(seat), 0.5f);
            // プロジェクター 200 lm を幅 1 m（0.5625 m²）に映す：90 cd/m²。100 lx の部屋ならコントラスト比 4.5 で読める、500 lx では読めない
            Assert.AreEqual(200f * 0.8f / (Mathf.PI * 0.5625f), ProjectorModel.Nits(200f), 0.01f);
            Assert.Greater(ProjectorModel.Evaluate(20f, 200f, 100f).ReadableM, 3f);
            Assert.AreEqual(0f, ProjectorModel.Evaluate(20f, 200f, 500f).ReadableM);
        }

        [Test] public void Sprinkler_RotatesAndWetsAllAround()
        {
            // 後ろ側の花壇：回るスプリンクラーはかかり、前向きのノズルはかからない
            var behind = new Rect(-0.5f, -3.5f, 1f, 1f);
            Assert.AreEqual(0f, SprayModel.Evaluate(2f, 150f, 30f, 20f, 0.3f, behind).CoverRatio);
            Assert.Greater(SprayModel.Evaluate(2f, 150f, 30f, 20f, 0.3f, behind, rotating: true).CoverRatio, 0.9f);
        }

        // ---------- 標準の実験の候補で動くこと・合否・改良の案 ----------

        [Test] public void Vacuum_Candidate_WeakFails_FixPasses()
        {
            var weak = Vacuum(40f);
            var run = RunCandidate(weak, ExperimentCatalog.Stand, "pickedRatio");
            Assert.IsFalse(run.Result.Passed == true, "40 m³/時・幅 25 cm の口は 1 mm の粒を吸い上げきれない");
            var fixes = FixSuggestions.For(weak, run.Result, 3);
            Assert.IsTrue(fixes.Any(f => f.PassesAll), string.Join(" / ", fixes.Select(f => f.Title + "：" + f.Detail)));
            var strong = RunCandidate(Vacuum(40f, brush: true), ExperimentCatalog.Stand, "pickedRatio");
            Assert.IsTrue(strong.Result.Passed == true, strong.Result.Criteria + " " + V(strong, "pickedRatio"));
        }

        [Test] public void Scrub_Candidate_PassesAndShowsStain()
        {
            var run = RunCandidate(Mop(10f), ExperimentCatalog.Stand, "stainLeft");
            Assert.IsTrue(run.Result.Passed == true, run.Result.Criteria + " " + V(run, "stainLeft"));
            var light = RunCandidate(Mop(0.5f), ExperimentCatalog.Stand, "stainLeft");
            Assert.IsFalse(light.Result.Passed == true);
            Assert.IsTrue(FixSuggestions.For(Mop(0.5f), light.Result, 3).Any(f => f.PassesAll));
        }

        [Test] public void AirAndHumidity_Candidates_PassAndFix()
        {
            Assert.IsTrue(RunCandidate(Purifier(120f), ExperimentCatalog.Stand, "airChangesH").Result.Passed == true);
            var weak = Purifier(40f, "flt-pre");
            var run = RunCandidate(weak, ExperimentCatalog.Stand, "airChangesH");
            Assert.IsFalse(run.Result.Passed == true);
            Assert.IsTrue(FixSuggestions.For(weak, run.Result, 3).Any(f => f.PassesAll));
            var hum = RunCandidate(Humidifier(300f), ExperimentCatalog.Stand, "humidityPct");
            Assert.IsTrue(hum.Result.Passed == true, V(hum, "humidityPct").ToString());
            Assert.Greater(V(hum, "mistTankHours"), 0f);
            var dry = Humidifier(60f);
            var dryRun = RunCandidate(dry, ExperimentCatalog.Stand, "humidityPct");
            Assert.IsFalse(dryRun.Result.Passed == true);
            Assert.IsTrue(FixSuggestions.For(dry, dryRun.Result, 3).Any(f => f.PassesAll));
        }

        [Test] public void Dispense_Candidate_MeasuresSpreadAndDays()
        {
            var run = RunCandidate(Feeder(20f, "dsp-auger"), ExperimentCatalog.Stand, "doseCvPct");
            Assert.IsTrue(run.Result.Passed == true, V(run, "doseCvPct").ToString());
            Assert.AreEqual(3f * 0.45f * 1000f / 20f / 2f, V(run, "hopperDays"), 0.01f);
            var rough = Feeder(20f, "dsp-gate");
            var bad = RunCandidate(rough, ExperimentCatalog.Stand, "doseCvPct");
            Assert.IsFalse(bad.Result.Passed == true, V(bad, "doseCvPct").ToString());
            Assert.IsTrue(FixSuggestions.For(rough, bad.Result, 3).Any(f => f.PassesAll && f.Title.Contains("スクリュー")));
        }

        [Test] public void Massage_SitStill_MeasuresPressure()
        {
            var run = RunCandidate(Massager(30f), ExperimentCatalog.SitStill, "massageKPa");
            Assert.IsTrue(run.Result.Passed == true, run.Result.Criteria);
            Assert.IsNull(run.Result.Metric("temperatureGain"));
            var hard = Massager(120f, 0.03f);
            var hardRun = RunCandidate(hard, ExperimentCatalog.SitStill, "painRatio");
            Assert.Greater(V(hardRun, "painRatio"), 1f);
            Assert.IsTrue(FixSuggestions.For(hard, hardRun.Result, 3).Any(f => f.PassesAll));
        }

        [Test] public void SupportBody_SafetyCheck_SeatAndLeanBack()
        {
            var ok = RunCandidate(Chair(), ExperimentCatalog.SafetyCheck, "seatLoadRatio");
            Assert.IsTrue(ok.Result.Passed == true, ok.Result.Criteria + " " + string.Join(" ", ok.Result.Metrics.Select(m => m.Key + "=" + m.Display)));
            Assert.IsNotNull(ok.Result.Metric("backTipRatio"));
            var thin = Chair(0.006f);
            var thinRun = RunCandidate(thin, ExperimentCatalog.SafetyCheck, "seatLoadRatio");
            Assert.Less(V(thinRun, "seatLoadRatio"), 1f);
            Assert.IsTrue(FixSuggestions.For(thin, thinRun.Result, 3).Any(f => f.Metric == "seatLoadRatio"));
            // 背もたれを高くすると、もたれる力のモーメントが大きくなり余裕が減る
            var tall = RunCandidate(Chair(backY: 1.2f), ExperimentCatalog.SafetyCheck, "backTipRatio");
            Assert.Less(V(tall, "backTipRatio"), V(ok, "backTipRatio"));
        }

        [Test] public void BatchOneParts_DuctProjectorHolderDrawer()
        {
            // ダクトで吹き出し口が相手に近づくと、相手に当たる風速が上がる
            var fan = Part("fan", "fan", 0.12f, 0.12f, 0.04f);
            var plain = Dna("fixed", fan, Beh("blow_air", "fan", @"""airSpeed"": 4"));
            var ducted = Dna("fixed", fan + ", " + Part("duct", "duct", 0.1f, 1f, 0.1f, 0.25f, 0.6f), Beh("blow_air", "fan", @"""airSpeed"": 4"));
            Assert.Greater(V(RunCandidate(ducted, ExperimentCatalog.Stand, "breezeAtTargetMs"), "breezeAtTargetMs"),
                           V(RunCandidate(plain, ExperimentCatalog.Stand, "breezeAtTargetMs"), "breezeAtTargetMs"));
            // プロジェクターは暗い部屋の候補で測る
            var proj = Dna("fixed", Part("prj", "projector", 0.1f, 0.03f, 0.1f, 0.25f, 0.12f, @", ""model"": ""prj-mini"""), Beh("show_display", "prj", @"""charHeightMm"": 40, ""brightnessNits"": 400"));
            var c = PlanCandidates.Standard(proj).First(x => x.Plan.Has("viewer"));
            Assert.AreEqual(100f, c.Plan.Get("viewer", "lux"));
            Assert.IsTrue(Run(proj, c.Plan).Result.Passed == true);
            Assert.IsTrue(EnergyModel.UsesPower(proj));
            // ホルダーは取り付け具、引き出しは開け閉めの対象
            var holder = Dna("fixed", Part("hld", "holder", 0.09f, 0.06f, 0.04f), Beh("attach", "hld", @"""holdForceN"": 30"));
            Assert.IsNull(CheckModels.WhyNot("attacher", holder));
            var drawer = Dna("fixed", Part("drw", "drawer", 0.24f, 0.08f, 0.32f), Beh("open_close", "drw", @"""openAngleDeg"": 90, ""openSec"": 1, ""triggerM"": 0"));
            Assert.IsNotNull(RunCandidate(drawer, ExperimentCatalog.ApproachDevice, "openWaitSec"));
        }

        // ---------- 電力 ----------

        [Test] public void Energy_NewBehaviorsUsePower()
        {
            foreach (var dna in new[] { Vacuum(), Purifier(), Humidifier(), Feeder(), Massager(), Mop(10f, motor: true) })
            {
                Assert.IsTrue(EnergyModel.UsesPower(dna), dna.Behaviors[0].Type);
                Assert.Greater(EnergyModel.Evaluate(dna, 4f, 20f, 0f).UsePowerW, 0f, dna.Behaviors[0].Type);
            }
            Assert.IsFalse(EnergyModel.UsesPower(Mop(10f)), "モーターのないモップは手で動かす");
            Assert.IsFalse(EnergyModel.UsesPower(Chair()));
            // 吸い込む風の電力は最初のファンで数え、吸い込み口では数えない
            var e = EnergyModel.Evaluate(Vacuum(80f), 4f, 20f, 0f);
            Assert.AreEqual(1, e.Consumers.Count(x => x.PartId == "fan"));
            Assert.AreEqual(0, e.Consumers.Count(x => x.PartId == "inlet"));
        }

        // ---------- オフラインの改良 ----------

        [Test] public void OfflineRevision_RequestsBecomeParameterChanges()
        {
            var cases = new (InventionDna dna, string req, string behavior, float sign)[]
            {
                (Vacuum(), "もっと強く吸い込んで", "vacuum", 1f), (Mop(), "汚れがよく落ちるようにして", "scrub", 1f), (Purifier(60f), "空気を早くきれいにして", "purify_air", 1f),
                (Humidifier(), "もっと加湿して", "humidify", 1f), (Feeder(), "1回の量を増やして", "dispense", 1f), (Massager(), "もっと強くもんで", "massage", 1f),
                (Massager(), "痛いので弱くして", "massage", -1f),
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

        // ---------- 見本の設計図（AI の設計を見本にしたもの。評価セット g01〜g08） ----------

        [Test] public void Samples_RequestsPickThem_AndTheirFunctionPlanPasses()
        {
            var cases = new (string file, string kind, string request, string behavior, string scenario, string metric)[]
            {
                ("desk_vacuum", "vacuum", "机の上の消しゴムのかすを吸い取ってくれる小さな掃除機", "vacuum", ExperimentCatalog.Stand, "pickedRatio"),
                ("mop_robot", "scrub", "床の汚れを自動で拭いてくれるモップのロボット", "scrub", ExperimentCatalog.Stand, "stainLeft"),
                ("air_purifier", "purify", "寝室の花粉やほこりを取ってくれる空気清浄機", "purify_air", ExperimentCatalog.Stand, "airChangesH"),
                ("aroma_humidifier", "humidify", "冬の乾燥した部屋を加湿して、香りも出せる卓上の道具", "humidify", ExperimentCatalog.Stand, "humidityPct"),
                ("pet_feeder", "dispense", "留守の間も、決まった時間に決まった量のえさを出すペットの給餌機", "dispense", ExperimentCatalog.Stand, "doseCvPct"),
                ("shoulder_massager", "massage", "仕事の合間にいすに付けて、肩をもんでくれる背当て", "massage", ExperimentCatalog.SitStill, "massageKPa"),
                ("kitchen_stool", "seat", "台所で料理しながら座れる、背もたれ付きの軽いスツール", "support_body", ExperimentCatalog.SafetyCheck, "backTipRatio"),
                ("ceiling_clock", "projector", "暗い寝室の天井に、時刻を大きく映してくれる時計", "show_display", ExperimentCatalog.Stand, "readMarginM"),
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
                Assert.IsTrue(run.Result.Passed == true, $"{file}：{run.Result.Criteria}／{string.Join("・", run.Result.Metrics.Select(m => m.Key + " " + m.Display))}");
            }
            // 前からある見本の依頼は、前と同じ見本を選ぶ
            Assert.AreEqual("sun_shade", OfflineDesignService.KindOf("夏の通学路で日差しがきついので、頭の上で日陰を作ってくれる道具"));
            Assert.AreEqual("heating", OfflineDesignService.KindOf("冬のバス停で待つ間、背中を温めてくれる道具"));
            Assert.AreEqual("lighting", OfflineDesignService.KindOf("夜道で足元が暗くて怖いので、自動で足元を照らしてくれる道具"));
            Assert.AreEqual("lifting", OfflineDesignService.KindOf("床に置いた段ボールを棚の上まで持ち上げてくれる道具"));
        }
    }
}
