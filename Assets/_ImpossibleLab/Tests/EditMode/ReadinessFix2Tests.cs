using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>2026-12-03：全体の点検（docs/SERVICE_READINESS.md の「今すぐ直したい不具合」）で見つかった不具合の修正。</summary>
    public class ReadinessFix2Tests
    {
        string _root;

        [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "ilab-ready2-" + Guid.NewGuid().ToString("N")); }
        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static InventionDna Sample() => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/handsfree_rain").text).Dna;

        static RainExperimentConfig Cfg() =>
            new RainExperimentConfig { Mode = LabModes.Reality, RainIntensity = 20, WindSpeed = 3, WindDirectionDeg = 90, Seed = 1234, DurationSec = 10 };

        static JObject Publish(SavedInvention inv) =>
            (JObject)PublicationBuilder.Build(inv, new PublishOptions { Anonymous = true, AgreedAt = "2026-12-03T10:00:00" })["invention"];

        static InventionDna Apply(InventionDna dna, string behavior, string param, float v)
        {
            var p = new RevisionProposal { Source = "offline", Summary = "値を変える" };
            p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = behavior, Parameter = param, Value = v });
            var res = RevisionEngine.Apply(dna, p);
            Assert.IsTrue(res.Success, string.Join(" / ", res.Errors));
            return res.NewDna;
        }

        // ---------------- 公開 ----------------
        [Test] public void Publish_LeavesOutThisRevisionsExperimentsMeasuredWithAnOlderModel()
        {
            var dna = Sample();
            var inv = new SavedInvention { Current = dna };
            var old = new RainSimulator(dna, Cfg()).RunToEnd();
            old.ModelVersion = RainExperimentResult.CurrentModelVersion - 1;
            old.MassKg = old.MassKg + 1f; // 前の計算のしかたで出た、今の部品表と合わない重さ
            inv.Experiments.Add(old);
            inv.Experiments.Add(new RainSimulator(dna, Cfg()).RunToEnd());
            Assert.IsNull(LibraryProtocol.PublishProblem(inv, true));
            JObject o = null;
            Assert.DoesNotThrow(() => o = Publish(inv), "画面の案内どおり実験し直せば公開できる");
            Assert.AreEqual(1, ((JArray)o["experiments"]).Count);
            Assert.AreEqual(1, PublicationBuilder.PublishedExperiments(inv).Count, "同意の画面の回数も、送る数と同じ数え方");
        }

        [Test] public void PublishedExperiments_KeepOlderRevisions_AndTheNewest40()
        {
            var dna = Sample();
            var inv = new SavedInvention { Current = dna };
            var r1 = new RainSimulator(dna, Cfg()).RunToEnd();
            r1.ModelVersion = RainExperimentResult.CurrentModelVersion - 1;
            inv.Experiments.Add(r1);
            var d2 = Apply(dna, "rain_shield", "radius", dna.GetParameter("rain_shield", "radius", 0.6f) + 0.1f);
            inv.History.Add(dna); inv.Current = d2;
            var r2 = new RainSimulator(d2, Cfg()).RunToEnd();
            inv.Experiments.Add(r2);
            CollectionAssert.AreEqual(new[] { r1, r2 }, PublicationBuilder.PublishedExperiments(inv), "前の版の記録は、改良の前後の比べに残す");
            for (int i = 0; i < 45; i++) inv.Experiments.Add(r2);
            Assert.AreEqual(PublicationBuilder.MaxExperiments, PublicationBuilder.PublishedExperiments(inv).Count);
            Assert.DoesNotThrow(() => Publish(inv));
        }

        [Test] public void Publish_KeepsEveryPartsRow_WhenTheDesignHasTheMostParts()
        {
            var json = JObject.Parse(DnaJson.ToJson(Sample()));
            json["constraints"]["maxParts"] = InventionConstraints.HardMaxParts; // 見本は 12 個までにしている
            var parts = (JArray)json["parts"];
            var eye = (JObject)parts.First(p => (string)p["id"] == "eye");
            for (int i = 0; parts.Count < InventionConstraints.HardMaxParts; i++)
            {
                var c = (JObject)eye.DeepClone();
                c["id"] = "eye" + i.ToString(CultureInfo.InvariantCulture);
                c["position"] = new JArray(-0.1 + 0.01 * i, -0.103, 0.09);
                parts.Add(c);
            }
            var rep = DnaJson.Parse(json.ToString());
            Assert.IsTrue(rep.IsValid, rep.Summary);
            var dna = Apply(rep.Dna, "rain_shield", "skirtLength", 0.25f);
            Assert.AreEqual(InventionConstraints.HardMaxParts, dna.Parts.Count);
            int rows = MassBudget.Of(dna).Items.Count;
            Assert.Greater(rows, InventionConstraints.HardMaxParts, "設計の部品 24 に、計算で足す部品が加わる");
            Assert.LessOrEqual(rows, MassBudget.MaxItems);
            var inv = new SavedInvention { Current = dna };
            inv.Experiments.Add(new RainSimulator(dna, Cfg()).RunToEnd());
            JObject o = null;
            Assert.DoesNotThrow(() => o = Publish(inv), "部品表を途中で切らないので、重さの合計が合う");
            Assert.AreEqual(rows, ((JArray)o["parts"]).Count);
        }

        [Test] public void ConsistencyCheck_AgreesWithTheServerOnTheSharedCases()
        {
            // PC 側の proxy/test/library.test.ts も同じ例を回す（2 つの検査がずれないように）
            var doc = JObject.Parse(File.ReadAllText("Assets/_ImpossibleLab/Tests/EditMode/Fixtures/consistency_cases.json"));
            foreach (var c in doc["cases"].OfType<JObject>())
            {
                string name = (string)c["name"];
                var problems = PublicationCheck.Problems((JObject)c["invention"]);
                var expect = c["expect"].Select(x => (string)x).ToList();
                Assert.AreEqual(expect.Count, problems.Count, name + "：" + string.Join(" / ", problems));
                foreach (var word in expect)
                    Assert.AreEqual(1, problems.Count(p => p.Contains(word)), name + "：" + word);
            }
        }

        // ---------------- 保存 ----------------
        [Test] public void UniqueId_DoesNotReuseAnIdInTheTrashOrUsedForAPublication()
        {
            var repo = new InventionRepository(_root);
            var a = Sample();
            repo.Save(new SavedInvention { Current = a });
            Assert.IsTrue(repo.Delete(a.Id));
            Assert.IsTrue(repo.InTrash(a.Id));
            Assert.IsFalse(repo.InTrash(a.Id + "-2"));
            Assert.AreNotEqual(a.Id, repo.UniqueIdFor(a.Id), "ごみ箱にある発明の ID は使い直さない");

            var copy = a.Clone();
            copy.Id = repo.NewCopyId(a.Id);
            repo.Save(new SavedInvention { Current = copy });
            repo.Delete(copy.Id);
            Assert.AreNotEqual(copy.Id, repo.NewCopyId(a.Id), "複製の ID も、ごみ箱の ID を避ける");

            Assert.AreEqual("inv-other", repo.UniqueIdFor("inv-other"));
            Assert.AreNotEqual("inv-other", repo.UniqueIdFor("inv-other", id => id == "inv-other"), "公開に使った ID は使い直さない");
        }

        [Test] public void Recover_KeepsTheNewerSave_WhenItStoppedBeforeTheRename()
        {
            var repo = new InventionRepository(_root);
            var dna = Sample();
            dna.Name = "古い保存";
            repo.Save(new SavedInvention { Current = dna });
            string path = Path.Combine(_root, "inventions", dna.Id + ".json");
            string oldText = File.ReadAllText(path);
            dna.Name = "新しい保存";
            repo.Save(new SavedInvention { Current = dna });
            string newText = File.ReadAllText(path);

            // 元を .bak へ移したあと、新しい .tmp を本体の名前にする前に止まった
            File.Delete(path);
            File.WriteAllText(path + ".bak", oldText);
            File.WriteAllText(path + ".tmp", newText);
            var again = new InventionRepository(_root);
            Assert.AreEqual("新しい保存", again.Load(dna.Id, out var err)?.Current.Name, err);
            Assert.IsFalse(File.Exists(path + ".bak"));
            Assert.IsFalse(File.Exists(path + ".tmp"));

            // 新しい .tmp を書き終えたが、元を .bak へ移す前に止まった
            File.WriteAllText(path, oldText);
            File.WriteAllText(path + ".tmp", newText.Replace("新しい保存", "もっと新しい保存"));
            again = new InventionRepository(_root);
            Assert.AreEqual("もっと新しい保存", again.Load(dna.Id, out err)?.Current.Name, err);
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [Test] public void Trash_CountsTheDaysFromTheDeletion_NotFromTheLastSave()
        {
            var repo = new InventionRepository(_root);
            var dna = Sample();
            repo.Save(new SavedInvention { Current = dna });
            string path = Path.Combine(_root, "inventions", dna.Id + ".json");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-40)); // 最後に保存したのは 40 日前
            Assert.IsTrue(repo.Delete(dna.Id));
            string trash = Path.Combine(_root, "inventions", "trash");
            new InventionRepository(_root);
            Assert.AreEqual(1, Directory.GetFiles(trash).Length, "削除したばかりの発明は、次の起動で消さない");

            string old = Path.Combine(trash, "old-one." + DateTime.UtcNow.AddDays(-31).Ticks.ToString(CultureInfo.InvariantCulture) + ".json");
            File.WriteAllText(old, "{}");
            new InventionRepository(_root);
            Assert.IsFalse(File.Exists(old), "削除してから 30 日を過ぎたものは消す");
            Assert.AreEqual(1, Directory.GetFiles(trash).Length);
        }

        [Test] public void LibraryLocal_KeepsTheKeyAndPublications_WhenASaveStopsHalfway()
        {
            Directory.CreateDirectory(_root);
            var l = LibraryLocal.Load(_root);
            l.Published["inv-a"] = "p-abc";
            l.Save(_root);
            string path = Path.Combine(_root, LibraryLocal.FileName);
            Assert.IsFalse(File.Exists(path + ".tmp"));
            // 元を .bak へ移したところで止まった
            File.Move(path, path + ".bak");
            var back = LibraryLocal.Load(_root);
            Assert.AreEqual(l.CreatorKey, back.CreatorKey, "発案者の鍵を作り直さない");
            Assert.AreEqual("p-abc", back.Published["inv-a"]);
            Assert.IsTrue(File.Exists(path));
            Assert.IsFalse(File.Exists(path + ".bak"));
        }

        // ---------------- AI の文 ----------------
        const string Plan = @"{ ""scenario"": ""stand"", ""mode"": ""reality"", ""durationSec"": 5, ""seed"": 7,
  ""modules"": [ { ""type"": ""darkness"", ""lux"": 2 } ],
  ""metrics"": [ ""footIlluminance"" ],
  ""criteria"": [ { ""metric"": ""footIlluminance"", ""op"": "">="", ""value"": 10, ""reason"": ""<size=300>段差</size>が見える"" } ] }";

        [Test] public void AiTexts_AreNotReadAsRichTextTags()
        {
            var plan = ExperimentPlanJson.Parse(Plan);
            Assert.IsNotNull(plan.Plan, plan.Summary);
            Assert.AreEqual("＜size=300＞段差＜/size＞が見える", plan.Plan.Criteria[0].Reason, "実験の計画の理由");
            Assert.AreEqual(">=", plan.Plan.Criteria[0].Op, "比べ方の記号はそのまま");
            var badPlan = ExperimentPlanJson.Parse(Plan.Replace("\"darkness\"", "\"<size=500>x\""));
            StringAssert.DoesNotContain("<", badPlan.Summary, "エラーの文に入る AI の値");

            Assert.IsTrue(RevisionEngine.TryParseProposal("{\"summary\":\"<color=red>赤</color>にする\",\"notes\":[\"<b>注意</b>\"],\"operations\":[{\"op\":\"update_parameter\",\"behavior\":\"<size=400>rain\",\"parameter\":\"radius\",\"value\":0.9}]}", out var p, out var err), err);
            Assert.AreEqual("＜color=red＞赤＜/color＞にする", p.Summary, "改良の要約");
            Assert.AreEqual("＜b＞注意＜/b＞", p.Notes[0]);
            var res = RevisionEngine.Apply(Sample(), p);
            Assert.IsFalse(res.Success);
            StringAssert.DoesNotContain("<", string.Join(" / ", res.Errors), "改良のエラーの文に入る AI の値");

            var design = ProxyProtocol.ParseDesign(400, "{\"status\":\"error\",\"code\":\"bad_request\",\"message\":\"<size=200>大きい</size>\"}", null);
            StringAssert.DoesNotContain("<", design.Message, "サーバーの理由の文");

            var dna = JObject.Parse(DnaJson.ToJson(Sample()));
            dna["parts"][0]["type"] = "<size=300>body";
            StringAssert.DoesNotContain("<", DnaJson.Parse(dna.ToString()).Summary, "設計の検証のエラーの文");
        }

        // ---------------- 乱数を変えた計算し直し ----------------
        [Test] public void SeedSweep_RepeatsRandomExperiments_AndSkipsFixedOnes()
        {
            // 雨の実験：雨粒の位置が乱数で変わる
            var dna = Sample();
            var shown = new RainSimulator(dna, Cfg()).RunToEnd();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var rain = SeedSweep.For(dna, shown);
            long rainMs = watch.ElapsedMilliseconds;
            Assert.IsNotNull(rain);
            Assert.AreEqual(SeedSweep.Runs, rain.Runs);
            Assert.That(rain.Passed, Is.InRange(0, SeedSweep.Runs));
            Assert.LessOrEqual(rain.Min, shown.CoverageRatio);
            Assert.GreaterOrEqual(rain.Max, shown.CoverageRatio);
            Assert.IsTrue(rain.Ratio);
            Assert.AreEqual(rain.Passed, SeedSweep.For(dna, shown).Passed, "同じ発明なら何度計算しても同じ");

            // 障害物のあるコース：障害物の置き方が乱数で変わる
            var carrier = DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/carrier_robot").text).Dna;
            var cfg = new RainExperimentConfig { Environment = LabEnvironments.ObstacleCourse, Mode = LabModes.Reality, Seed = 7, ObstacleCount = 6, PayloadKg = 5f, TargetDistance = 7f, WindSpeed = 4f };
            var course = CourseSimulator.Run(carrier, cfg).Result;
            watch.Restart();
            var c = SeedSweep.For(carrier, course);
            long courseMs = watch.ElapsedMilliseconds;
            Assert.IsNotNull(c, "障害物の置き方で結果が変わる");
            Assert.AreEqual(SeedSweep.Runs, c.Runs);

            // 計算だけの実験（身に付けて歩く）：乱数で結果が変わらないので計算し直さない
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.WearWalk, Mode = LabModes.Reality, Seed = 1234 };
            plan.Criteria.Add(new PlanCriterion { Metric = "walkLoadRatio", Op = "<=", Value = 1f });
            var head = DnaJson.Parse(File.ReadAllText("Assets/_ImpossibleLab/Tests/EditMode/Fixtures/head_worn_umbrella.json")).Dna;
            var wear = ScenarioRunner.RunPlan(head, plan).Result;
            Assume.That(wear.Passed.HasValue, "目安のある実験");
            Assert.IsNull(SeedSweep.For(head, wear));

            Debug.Log($"[ILAB] seed sweep: rain {rainMs} ms, course {courseMs} ms for {SeedSweep.Runs} runs");
        }

        // ---------------- 合格の基準 ----------------
        [Test] public void SafetyCriteria_RejectLooserThanTheStandards_AndShowTheAppGuideOtherwise()
        {
            static InventionDna One(string mount, string type) => new InventionDna { Id = "t", Name = "t", Mount = mount,
                Parts = new List<PartSpec> { new PartSpec { Id = "p", Type = type, Position = Vector3.zero, Scale = Vector3.one * 0.2f } } };
            static PlanCriterion C(string metric, string op, float v) => new PlanCriterion { Metric = metric, Op = op, Value = v };
            var helmet = One("head", "helmet_shell");
            var box = One("ground", "body");
            var errors = new List<string>();

            // はさまれる力：ISO/TS 15066 の手・指の上限 140 N より緩いと断る
            SafetyCriteria.Check(C("pinchForceN", "<=", 200f), box, errors);
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("ISO/TS 15066", errors[0]);
            errors.Clear();
            SafetyCriteria.Check(C("pinchForceN", "<=", 140f), box, errors);
            Assert.IsEmpty(errors);

            // ヘルメット：規格の 300 g より緩いと断る。規格より厳しい 150 G は使え、中身の目安 100 G は並べない
            Assert.IsTrue(SafetyCriteria.IsHelmet(helmet));
            SafetyCriteria.Check(C("peakImpactG", "<=", 350f), helmet, errors);
            Assert.AreEqual(1, errors.Count);
            errors.Clear();
            SafetyCriteria.Check(C("peakImpactG", "<=", 150f), helmet, errors);
            Assert.IsEmpty(errors);
            Assert.IsNull(SafetyCriteria.LooserDefault(C("peakImpactG", "<=", 150f), helmet));

            // ヘルメットでない物：中身の目安 100 G より緩くても断らず、既定の目安を並べる
            SafetyCriteria.Check(C("peakImpactG", "<=", 350f), box, errors);
            Assert.IsEmpty(errors);
            Assert.AreEqual(100f, SafetyCriteria.LooserDefault(C("peakImpactG", "<=", 350f), box).Value, 1e-4f);

            // やけど（2026-12-07 に変更。D-81）：1 分を超えて触れる上限 48 °C より緩い 60 °C は断る。
            // 身に付ける物は、長く触れる目安 43 °C より緩い 46 °C なら既定の目安を並べ、厳しい 40 °C なら並べない。安全と体の負担以外は比べない
            SafetyCriteria.Check(C("surfaceTempC", "<=", 60f), box, errors);
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("IEC 62368-1", errors[0]);
            errors.Clear();
            var worn = One("back", "body");
            Assert.AreEqual(BlockCoefficients.V("burnLimitC"), SafetyCriteria.LooserDefault(C("surfaceTempC", "<=", 46f), worn).Value, 1e-4f);
            Assert.IsNull(SafetyCriteria.LooserDefault(C("surfaceTempC", "<=", 40f), worn));
            Assert.IsNull(SafetyCriteria.LooserDefault(C("coverageRatio", ">=", 0.1f), box));

            // 実験計画の検証でも断る
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.SafetyCheck, Mode = LabModes.Reality, Seed = 1 };
            plan.Criteria.Add(C("pinchForceN", "<=", 200f));
            ExperimentPlanJson.Validate(plan, box, errors);
            Assert.IsTrue(errors.Any(e => e.Contains("ISO/TS 15066")), string.Join(" / ", errors));
        }

        // ---------------- 実験計画を設計のあとに頼む ----------------
        [Test] public void PlansLater_DesignComesWithoutPlans_AndThePlanAnswerIsRead()
        {
            string dnaJson = Resources.Load<TextAsset>("ImpossibleLabSamples/handsfree_rain").text;
            var o = ProxyProtocol.ParseDesign(200, "{\"status\":\"ok\",\"dna\":" + dnaJson + ",\"designPoints\":[],\"plans\":[],\"plansLater\":true,\"message\":\"ok\"}", null);
            Assert.AreEqual(DesignStatus.Success, o.Status, o.Message);
            Assert.IsTrue(o.PlansLater);
            Assert.IsEmpty(o.Plans);
            Assert.IsFalse(ProxyProtocol.ParseDesign(200, "{\"status\":\"ok\",\"dna\":" + dnaJson + ",\"message\":\"ok\"}", null).PlansLater, "前の形の答え");

            const string Plan = @"{""title"":""雨の中に立つ"",""aim"":""雨を防ぐ"",""plan"":{""scenario"":""stand"",""mode"":""reality"",""durationSec"":10,""seed"":1234,
""modules"":[{""type"":""rain"",""intensity"":20}],""metrics"":[""coverageRatio""],""criteria"":[{""metric"":""coverageRatio"",""op"":"">="",""value"":0.8,""reason"":""8割""}]}}";
            var plans = new List<ProposedPlan>(); var errors = new List<string>();
            ProxyProtocol.ParsePlanResponse(200, "{\"status\":\"ok\",\"plans\":[" + Plan + "]}", null, o.Dna, plans, errors);
            Assert.AreEqual(1, plans.Count, string.Join(" / ", errors));
            Assert.AreEqual("雨の中に立つ", plans[0].Title);

            // 断られた・つながらない：案は無く、理由が残る（標準の実験から選べる）
            plans.Clear(); errors.Clear();
            ProxyProtocol.ParsePlanResponse(200, "{\"status\":\"unsupported\",\"message\":\"合う実験がありません\",\"plans\":[]}", null, o.Dna, plans, errors);
            Assert.IsEmpty(plans);
            Assert.AreEqual("合う実験がありません", errors.Single());
            errors.Clear();
            ProxyProtocol.ParsePlanResponse(0, null, "timeout", o.Dna, plans, errors);
            Assert.AreEqual(1, errors.Count);
            Assert.IsEmpty(plans);
        }

        // ---------------- サイトの住所 ----------------
        [Test] public void SiteAddress_FollowsTheServerSetting()
        {
            Assert.AreEqual("http://127.0.0.1:8787/", LibrarySite.Address("http://127.0.0.1:8787"));
            Assert.AreEqual("http://127.0.0.1:8787/pair", LibrarySite.Address("http://127.0.0.1:8787/", "pair"));
            Assert.AreEqual("https://lab.example.com/terms", LibrarySite.Address("https://lab.example.com", "terms"));
            Assert.AreEqual(LibrarySite.DefaultServer + "/", LibrarySite.Address(null));
            Assert.IsTrue(LibrarySite.IsLocal("http://127.0.0.1:8787"));
            Assert.IsTrue(LibrarySite.IsLocal("http://192.168.1.20:8787"));
            Assert.IsTrue(LibrarySite.IsLocal("http://localhost:8787"));
            Assert.IsFalse(LibrarySite.IsLocal("https://lab.example.com"));
            Assert.IsFalse(LibrarySite.IsLocal("https://203.0.113.5"));
        }
    }
}
