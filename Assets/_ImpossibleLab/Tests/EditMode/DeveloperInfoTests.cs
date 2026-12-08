using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// 開発者向けの情報（2026-11-29、D-61）：重さを1つの内訳から出す・計算で仮定した部品を部品表に載せる・
    /// 前提は今の版だけ・形から決まる課題・仕様の要約・食い違いの検査・使う場面・製品にするときの希望。
    /// </summary>
    public class DeveloperInfoTests
    {
        static InventionDna Sample(string name)
        {
            var r = DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + name).text);
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static RainExperimentConfig Cfg(float wind = 3f) =>
            new RainExperimentConfig { Mode = LabModes.Reality, RainIntensity = 20, WindSpeed = wind, WindDirectionDeg = 90, Seed = 1234, DurationSec = 10 };

        static InventionDna Apply(InventionDna dna, string behavior, string param, float v)
        {
            var p = new RevisionProposal { Source = "offline", Summary = "値を変える" };
            p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = behavior, Parameter = param, Value = v });
            var res = RevisionEngine.Apply(dna, p);
            Assert.IsTrue(res.Success, string.Join(" / ", res.Errors));
            return res.NewDna;
        }

        /// <summary>浮かぶ雨よけ：Rev.1 を実験し、風上に寄せた Rev.2 を風 3 と 4 で実験（前の版の前提が混ざりやすい形）。</summary>
        static SavedInvention FloatingStory()
        {
            var dna = Sample("handsfree_rain");
            var inv = new SavedInvention { Current = dna, RequestText = "手を使わず雨を防ぐ装置を作って", DesignSource = "offline" };
            inv.Experiments.Add(new RainSimulator(dna, Cfg()).RunToEnd());
            var d2 = Apply(dna, "follow_head", "windLead", 0.6f);
            inv.History.Add(inv.Current); inv.Current = d2;
            inv.Experiments.Add(new RainSimulator(d2, Cfg(4f)).RunToEnd());
            inv.Experiments.Add(new RainSimulator(d2, Cfg(3f)).RunToEnd());
            return inv;
        }

        static JObject Publish(SavedInvention inv, string terms = PublishTerms.Undecided) =>
            (JObject)PublicationBuilder.Build(inv, new PublishOptions { Anonymous = true, AgreedAt = "2026-11-29T18:00:00", Terms = terms })["invention"];

        [Test] public void Floating_PartsListCarriesTheAssumedPropulsionAndBattery()
        {
            var dna = Sample("handsfree_rain");
            Assert.IsTrue(HeadForm.Floats(dna));
            var b = MassBudget.Of(dna);
            var assumed = b.Assumed.ToList();
            CollectionAssert.AreEquivalent(new[] { "推進と制御", "電池" }, assumed.Select(a => a.LabelJa).ToArray());
            Assert.IsTrue(assumed.All(a => a.BasisJa.Length > 0), "仮定の部品には重さの出し方を書く");
            Assert.AreEqual(b.TotalKg, MassModel.TotalKg(dna), 1e-5f, "全体の重さは部品表の合計");
            Assert.Greater(b.BatteryKg, 0f);
        }

        [Test] public void Canopy_IsAMembrane_AndFollowsTheRadius()
        {
            var dna = Sample("handsfree_rain");
            var canopy = HeadForm.Canopy(dna);
            float r = dna.GetParameter("rain_shield", "radius", 0f);
            Assert.AreEqual(r * 2f, Mathf.Abs(canopy.Scale.x), 1e-4f, "覆いの大きさは防護半径にそろう");
            float kg = MassModel.Part(canopy).Kg;
            Assert.Less(kg, 1.5f, "覆いは骨組み付きの膜（アルミの板の塊ではない）");
            var wider = Apply(dna, "rain_shield", "radius", r + 0.2f);
            var c2 = HeadForm.Canopy(wider);
            Assert.AreEqual((r + 0.2f) * 2f, Mathf.Abs(c2.Scale.x), 1e-4f, "広げると部品表の大きさも変わる");
            Assert.Greater(MassModel.Part(c2).Kg, kg, "広げると重くなる");
        }

        [Test] public void Experiment_UsesThePartsListMass()
        {
            var dna = Sample("handsfree_rain");
            var r = new RainSimulator(dna, Cfg()).RunToEnd();
            Assert.AreEqual(MassModel.TotalKg(dna), r.MassKg.Value, 1e-4f, "実験の重さ＝部品表の合計");
            Assert.AreEqual(RainExperimentResult.CurrentModelVersion, r.ModelVersion);
            Assert.IsTrue(r.Assumptions.Any(a => a.Contains("部品表の重さの合計") && a.Contains("計算で仮定")));
        }

        [Test] public void Publication_IsConsistent_PartsMassExperimentAndAssumptions()
        {
            var inv = Publish(FloatingStory());
            Assert.IsEmpty(PublicationCheck.Problems(inv));
            var parts = (JArray)inv["parts"];
            double sum = parts.Sum(p => (double)p["massKg"]);
            double total = (double)inv["developer"]["totalMassKg"];
            Assert.AreEqual(total, sum, 0.01);
            Assert.IsTrue(parts.Any(p => (string)p["origin"] == "assumed" && (string)p["type"] == "battery"), "電池は計算で仮定した部品として載る");
            Assert.IsTrue(parts.All(p => p["priceJpy"] != null && (double)p["priceJpy"] > 0), "品番の無い部品・仮定の部品にも推定価格がある");
            foreach (var e in ((JArray)inv["experiments"]).Where(e => (int)e["revision"] == 2))
                Assert.AreEqual(total, (double)e["metrics"].First(m => (string)m["key"] == "massKg")["value"], 0.01);
            // 前提は今の版の実験だけ。数字だけ違う同じ前提は重ならない
            var a = ((JArray)inv["research"]["assumptions"]).Select(x => (string)x).ToList();
            Assert.AreEqual(a.Count, a.Select(PublicationCheck.Shape).Distinct().Count());
            Assert.AreEqual(1, a.Count(x => x.StartsWith("風上への寄せ")));
        }

        [Test] public void Check_FindsContradictions()
        {
            var inv = Publish(FloatingStory());
            var bad = (JObject)inv.DeepClone();
            bad["developer"]["totalMassKg"] = 13.17;
            Assert.IsTrue(PublicationCheck.Problems(bad).Any(p => p.Contains("部品表の重さの合計")));
            bad = (JObject)inv.DeepClone();
            ((JArray)bad["research"]["assumptions"]).Add("風上への寄せ：雨の傾きに合わせて風上へ 0.29 m 寄る（風の向きと強さを測れる前提）");
            ((JArray)bad["research"]["assumptions"]).Add("風上への寄せ：雨の傾きに合わせて風上へ 0.44 m 寄る（風の向きと強さを測れる前提）");
            Assert.IsTrue(PublicationCheck.Problems(bad).Any(p => p.Contains("数字だけ違う")));
            bad = (JObject)inv.DeepClone();
            bad["parts"] = new JArray(((JArray)bad["parts"]).Where(p => (string)p["origin"] != "assumed"));
            bad["developer"]["totalMassKg"] = ((JArray)bad["parts"]).Sum(p => (double)p["massKg"]);
            Assert.IsTrue(PublicationCheck.Problems(bad).Any(p => p.Contains("電池や電源が無い")));
            bad = (JObject)inv.DeepClone();
            double price = ((JArray)bad["parts"]).Sum(p => (double)p["priceJpy"]);
            var cur = ((JArray)bad["experiments"]).First(e => (int)e["revision"] == (int)bad["revision"]);
            ((JArray)cur["metrics"]).Add(new JObject { ["key"] = "partsCostJpy", ["label"] = "部品代", ["value"] = price });
            Assert.IsFalse(PublicationCheck.Problems(bad).Any(p => p.Contains("部品代")), "部品代が部品表の合計と同じなら食い違いではない");
            cur["metrics"].Last()["value"] = price + 5000;
            Assert.IsTrue(PublicationCheck.Problems(bad).Any(p => p.Contains("部品代")));
            bad = (JObject)inv.DeepClone();
            bad["developer"]["challenges"] = new JArray();
            Assert.IsTrue(PublicationCheck.Problems(bad).Any(p => p.Contains("課題が空")));
        }

        [Test] public void Challenges_ForAFloatingDevice()
        {
            var c = ((JArray)Publish(FloatingStory())["developer"]["challenges"]).Select(x => (string)x).ToList();
            Assert.IsTrue(c.Any(x => x.Contains("計算で仮定")), "仮定の部品を確かめ直す");
            Assert.IsTrue(c.Any(x => x.Contains("落ちても頭を守る")));
            Assert.IsTrue(c.Any(x => x.Contains("航空法")));
            Assert.IsTrue(c.Any(x => x.Contains("電池で使えるのは")));
        }

        [Test] public void Spec_HasSizeMassPowerRuntimeAndResults_WithRanges()
        {
            var spec = ((JArray)Publish(FloatingStory())["developer"]["spec"]).OfType<JObject>().ToList();
            string Row(string label) => spec.FirstOrDefault(r => (string)r["label"] == label)?.ToString() ?? "";
            Assert.IsEmpty(Row("大きさ"), "大きさはサイトが 3D から測る（部品の箱からは出さない）");
            StringAssert.Contains("浮いて", Row("付け方"));
            StringAssert.Contains("〜", (string)spec.First(r => (string)r["label"] == "重さ")["range"]);
            StringAssert.Contains("計算で仮定", (string)spec.First(r => (string)r["label"] == "重さ")["note"]);
            StringAssert.Contains("〜", (string)spec.First(r => (string)r["label"] == "使う電力")["range"]);
            StringAssert.Contains("〜", (string)spec.First(r => (string)r["label"] == "電池で使える時間")["range"]);
            var rain = spec.First(r => (string)r["label"] == "雨と風の実験場");
            StringAssert.Contains("雨を防いだ割合", (string)rain["value"]);
            StringAssert.Contains("風速 3.0 m/s", (string)rain["note"], "同じ実験は新しい条件だけ");
        }

        [Test] public void Worn_HasNoAssumedPropulsion_AndNamesTheNeckLoad()
        {
            var dna = DnaJson.Parse(System.IO.File.ReadAllText("Assets/_ImpossibleLab/Tests/EditMode/Fixtures/head_worn_umbrella.json")).Dna;
            Assert.IsTrue(HeadForm.Worn(dna));
            Assert.IsEmpty(MassBudget.Of(dna).Assumed.ToList(), "頭に付ける形は飛ばないので、推進と電池を仮定しない");
            var inv = new SavedInvention { Current = dna };
            inv.Experiments.Add(new RainSimulator(dna, Cfg()).RunToEnd());
            var o = Publish(inv);
            Assert.IsEmpty(PublicationCheck.Problems(o));
            Assert.IsTrue(((JArray)o["developer"]["challenges"]).Any(x => ((string)x).Contains("首")));
        }

        [Test] public void AllSamples_PublishWithoutContradictions()
        {
            foreach (var ta in Resources.LoadAll<TextAsset>("ImpossibleLabSamples"))
            {
                var dna = DnaJson.Parse(ta.text).Dna;
                var inv = new SavedInvention { Current = dna };
                if (dna.FindBehavior("rain_shield") != null) inv.Experiments.Add(new RainSimulator(dna, Cfg()).RunToEnd());
                var o = Publish(inv);
                CollectionAssert.IsEmpty(PublicationCheck.Problems(o), ta.name);
                Assert.Greater(((JArray)o["developer"]["challenges"]).Count, 0, ta.name);
                Assert.Greater(((JArray)o["sceneTags"]).Count, 0, ta.name + "：使う場面");
                Assert.IsNotEmpty((string)o["users"], ta.name + "：使う人");
            }
        }

        [Test] public void Scenes_FromTheDesign_OrFromTheTags()
        {
            var dna = Sample("handsfree_rain");
            CollectionAssert.AreEqual(new[] { "outdoor", "travel" }, dna.Scenes);
            var again = DnaJson.Parse(DnaJson.ToJson(dna)).Dna;
            CollectionAssert.AreEqual(dna.Scenes, again.Scenes, "保存し直しても残る");
            Assert.AreEqual(dna.Users, again.Users);
            dna.Scenes.Clear();
            dna.Tags = new List<string> { "carrier", "daily" };
            CollectionAssert.AreEqual(new[] { "work", "life" }, SceneTags.Of(dna), "前の発明は機能のタグから仮に決める");
            var json = JObject.Parse(DnaJson.ToJson(Sample("handsfree_rain")));
            json["scenes"] = new JArray("outdoor", "space");
            var r = DnaJson.Parse(json.ToString());
            Assert.IsTrue(r.IsValid);
            CollectionAssert.AreEqual(new[] { "outdoor" }, r.Dna.Scenes, "知らない場面は外す");
        }

        [Test] public void Terms_AreSentAndNormalized()
        {
            var o = PublicationBuilder.Build(FloatingStory(), new PublishOptions { Anonymous = true, Terms = PublishTerms.Royalty });
            Assert.AreEqual("royalty", (string)o["creator"]["terms"]);
            Assert.AreEqual(PublishTerms.Undecided, PublishTerms.Normalize("anything"));
            Assert.AreEqual("一緒に開発したい", PublishTerms.LabelJa(PublishTerms.Codevelop));
        }

        [Test] public void PublishNeedsAnExperimentOfThisRevision_WithTheCurrentModel()
        {
            var inv = FloatingStory();
            Assert.IsNull(LibraryProtocol.PublishProblem(inv, true));
            var d3 = Apply(inv.Current, "rain_shield", "radius", 0.7f);
            inv.History.Add(inv.Current); inv.Current = d3;
            StringAssert.Contains("Rev.3 で実験", LibraryProtocol.PublishProblem(inv, true));
            var old = new RainSimulator(d3, Cfg()).RunToEnd();
            old.ModelVersion = 1;
            inv.Experiments.Add(old);
            StringAssert.Contains("もう一度実験", LibraryProtocol.PublishProblem(inv, true));
        }

        // ---------------- 雨の実験場の係数の幅（2026-12-07。SERVICE_READINESS 47 の残り） ----------------
        [Test] public void CoefRange_RainLab_UsesThePessimisticDrift()
        {
            var inv = FloatingStory();
            int checkedRuns = 0;
            foreach (var r in inv.Experiments)
            {
                var dna = r.Revision == inv.Current.Revision ? inv.Current : inv.History[0];
                var c = CoefficientRange.For(dna, r);
                Assert.IsNotNull(c, "重さと電力を入れた雨の実験は、係数の幅を出す");
                if (!r.Success) { Assert.AreEqual(CoefficientRangeResult.Failed, c.Level); continue; }
                var dev = ModeRules.Evaluate(dna, r.Config.Clamped(), RealityCase.Pessimistic);
                Assert.GreaterOrEqual(dev.Pessimistic.Value.DriftM, dev.Nominal.Value.DriftM - 1e-6f, "悲観の係数では、流される距離が中央値以上");
                var pess = new RainSimulator(dna, r.Config, driftCase: RealityCase.Pessimistic).RunToEnd();
                Assert.AreEqual(pess.Success ? CoefficientRangeResult.Robust : CoefficientRangeResult.NominalOnly, c.Level);
                if (c.Level == CoefficientRangeResult.NominalOnly) { Assert.AreEqual("雨を防いだ割合", c.FailedMetric); StringAssert.EndsWith("%", c.PessimisticValue); }
                checkedRuns++;
            }
            // 合格する例：風 2 m/s で風上へ寄せた浮かぶ雨よけ（中央値 90.3 % → 悲観の流され方で 89.9 %）。風が無ければ流されず、結果は変わらない
            var lead = Apply(Sample("handsfree_rain"), "follow_head", "windLead", 0.6f);
            var w2 = new RainSimulator(lead, Cfg(2f)).RunToEnd();
            Assert.IsTrue(w2.Success);
            var c2 = CoefficientRange.For(lead, w2);
            Assert.AreEqual(CoefficientRangeResult.Robust, c2.Level);
            Assert.Greater(c2.Varied, 0, "流される距離が変わり、防いだ割合が動いた");
            var w0 = new RainSimulator(lead, Cfg(0f)).RunToEnd();
            var c0 = CoefficientRange.For(lead, w0);
            Assert.AreEqual(CoefficientRangeResult.Robust, c0.Level);
            Assert.AreEqual(0, c0.Varied);
            StringAssert.Contains("結果が変わらず", c0.Line());
            // 空想の条件の雨の実験は対象外
            var dream = new RainSimulator(inv.Current, new RainExperimentConfig { Mode = LabModes.Dream, RainIntensity = 20, WindSpeed = 3, Seed = 1, DurationSec = 10 }).RunToEnd();
            Assert.IsNull(CoefficientRange.For(inv.Current, dream));
            Assert.Pass($"合格した実験 {checkedRuns} 件で確かめた");
        }

        // ---------------- 合否の確かさを保存と公開に載せる（2026-12-07。SERVICE_READINESS 109・47） ----------------
        [Test] public void Recheck_IsSavedAndPublished()
        {
            var inv = FloatingStory();
            var last = inv.Experiments.Last();
            var sweep = SeedSweep.For(inv.Current, last);
            Assert.IsNotNull(sweep, "雨の実験は乱数で変わる");
            last.Sweep = sweep;
            last.CoefRange = new CoefficientRangeResult { Level = CoefficientRangeResult.NominalOnly, Varied = 2, FailedMetric = "防護率", PessimisticValue = "68.0 %" };
            last.Rechecked = true;
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ilab-test-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                new InventionRepository(dir).Save(inv);
                var loaded = new InventionRepository(dir).Load(inv.Current.Id, out var err);
                Assert.IsNull(err);
                var l = loaded.Experiments.Last();
                Assert.IsTrue(l.Rechecked);
                Assert.AreEqual(sweep.Runs, l.Sweep.Runs);
                Assert.AreEqual(sweep.Passed, l.Sweep.Passed);
                Assert.AreEqual(sweep.Min, l.Sweep.Min, 1e-4f);
                Assert.AreEqual(CoefficientRangeResult.NominalOnly, l.CoefRange.Level);
                Assert.IsFalse(loaded.Experiments[0].Rechecked, "計算していない記録はそのまま");
                // 公開：割合は % にした値。計算していない実験には載せない
                var exps = (JArray)Publish(loaded)["experiments"];
                var pub = exps.OfType<JObject>().Last();
                Assert.AreEqual(sweep.Runs, pub["sweep"].Value<int>("runs"));
                Assert.AreEqual(sweep.Ratio ? sweep.Min * 100f : sweep.Min, pub["sweep"].Value<float>("min"), 0.01f);
                Assert.AreEqual("nominal", pub["coefRange"].Value<string>("level"));
                Assert.IsNull(exps[0]["sweep"]);
            }
            finally { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); }
            // 壊れた保存（合格の回数が回数より多い）は、計算していない扱い
            var r = new RainExperimentResult();
            RecheckJson.Read(JObject.Parse("{\"sweep\":{\"runs\":5,\"passed\":8,\"min\":0,\"max\":1},\"coef\":null}"), r);
            Assert.IsFalse(r.Rechecked);
            RecheckJson.Read(JObject.Parse("{\"sweep\":null,\"coef\":{\"level\":\"robust\",\"varied\":0}}"), r);
            Assert.IsTrue(r.Rechecked);
            Assert.IsNull(r.Sweep, "乱数で変わらない実験");
        }

        /// <summary>サーバーでの計算し直し（SERVICE_READINESS 46）：公開に今の版の DNA と計画・条件を添え、同じ計算で公開の値と合否がそろう。</summary>
        [Test] public void Recompute_MatchesThePublishedExperiments()
        {
            var inv = FloatingStory();
            var plan = new ExperimentPlan { Scenario = ExperimentCatalog.SafetyCheck, Mode = LabModes.Reality, Seed = 7 };
            var check = ScenarioRunner.RunPlan(inv.Current, plan).Result;
            check.Revision = inv.Current.Revision;
            inv.Experiments.Add(check);
            var pub = Publish(inv);
            var exps = (JArray)pub["experiments"];
            var source = (JObject)pub["recompute"];
            Assert.IsNotNull(source, "今の版の実験があれば元を添える");
            var items = ((JArray)source["experiments"]).OfType<JObject>().ToList();
            Assert.AreEqual(3, items.Count, "今の版（Rev.2）の雨の 2 件と安全の確認。前の版の実験は計算し直さない");
            Assert.AreEqual(2, items.Count(i => i["rain"] != null));
            Assert.AreEqual(1, items.Count(i => i["plan"] != null));
            var results = ((JArray)PublicationBuilder.Recompute(source)["results"]).OfType<JObject>().ToList();
            Assert.AreEqual(3, results.Count);
            foreach (var r in results)
            {
                Assert.IsNull(r["error"], (string)r["error"]);
                var e = (JObject)exps[r.Value<int>("at")];
                Assert.AreEqual(e["passed"].Type == JTokenType.Null ? (bool?)null : e.Value<bool>("passed"), r["passed"].Type == JTokenType.Null ? (bool?)null : r.Value<bool>("passed"), (string)e["title"]);
                foreach (var m in ((JArray)e["metrics"]).OfType<JObject>())
                    Assert.AreEqual(m.Value<double>("value"), ((JObject)r["metrics"]).Value<double>(m.Value<string>("key")), 1e-4, $"{e["title"]} の {m["key"]}");
            }
            // 壊れた元：DNA が読めなければ例外、計画の無い項目は error
            Assert.Throws<System.ArgumentException>(() => PublicationBuilder.Recompute(JObject.Parse("{\"dna\":{},\"experiments\":[]}")));
            var bad = (JObject)source.DeepClone();
            bad["experiments"] = new JArray(new JObject { ["at"] = 0 });
            Assert.IsNotNull(PublicationBuilder.Recompute(bad)["results"][0]["error"]);
        }

        /// <summary>品番の値の根拠（SERVICE_READINESS 47）：出典のある品番は「出典：…」、無い品番はファイルの先頭の目安の文。公開の部品表にも載る。</summary>
        [Test] public void PartModel_BasisIsReadAndPublished()
        {
            Assert.IsTrue(PartModels.Basis.Contains("目安"), PartModels.Basis);
            Assert.IsTrue(PartModels.All.All(m => m.Source.Length == 0), "今の品番に出典は無い（確かめた資料がある品番だけ書く）");
            const string json = "{\"basis\":\"  \",\"models\":[{\"id\":\"bat-x\",\"type\":\"battery\",\"labelJa\":\"電池\",\"shape\":\"box\",\"size\":[0.1,0.1,0.1],\"massKg\":0.1,\"source\":\" 試験用の資料 \"}]}";
            Assert.AreEqual(PartModels.DefaultBasis, PartModels.ParseBasis(json), "空の basis は既定の文");
            var withSource = PartModels.Parse(json).Single();
            Assert.AreEqual("出典：試験用の資料", PartModels.BasisOf(withSource));
            Assert.AreEqual(PartModels.Basis, PartModels.BasisOf(PartModels.OfType("battery").First()));
            Assert.AreEqual("", PartModels.BasisOf(null));

            var inv = FloatingStory();
            var part = inv.Current.Parts.First(p => LabCatalog.Part(p.Type) != null && PartModels.OfType(p.Type).Any());
            part.Model = PartModels.OfType(part.Type).First().Id;
            var parts = Publish(inv)["parts"].OfType<JObject>().ToList();
            var withModel = parts.Where(p => p["model"] != null).ToList();
            Assert.IsNotEmpty(withModel);
            Assert.IsTrue(withModel.All(p => p.Value<string>("modelBasis") == PartModels.Basis));
            Assert.IsTrue(parts.Where(p => p["model"] == null).All(p => p["modelBasis"] == null), "品番の無い部品には載せない");
        }
    }
}
