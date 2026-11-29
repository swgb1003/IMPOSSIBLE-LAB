using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>失敗したときの改良の案（D-53）：案を当てた設計で同じ実験を計算し直し、その条件を満たす案だけを出す。</summary>
    public class FixSuggestionsTests
    {
        static InventionDna Sample(string file) => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text).Dna;

        static PartSpec P(string id, string type, Vector3 pos, Vector3 scale, string shape = "box", string material = "") =>
            new PartSpec { Id = id, Type = type, Position = pos, Scale = scale, Shape = shape, Material = material };

        static InventionDna Dna(string mount, params PartSpec[] parts)
        {
            var d = new InventionDna { Id = "t", Name = "テスト", Purpose = "テスト", Mount = mount, Parts = parts.ToList() };
            d.Tags.Add("daily");
            var r = DnaJson.Parse(DnaJson.ToJson(d));
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static ExperimentPlan Plan(string scenario, string module, params (string k, float v)[] values)
        {
            var p = new ExperimentPlan { Scenario = scenario, Mode = LabModes.Dream, Seed = 1 };
            var m = new PlanModule { Type = module };
            foreach (var (k, v) in values) m.Params[k] = v;
            p.Modules.Add(m);
            return p;
        }

        static void AssertFixPasses(InventionDna dna, ExperimentPlan plan, string metric)
        {
            var r = ScenarioRunner.RunPlan(dna, plan).Result;
            Assert.IsTrue(r.Passed == false, "まず不合格になる：" + string.Join(" / ", r.Metrics.Select(m => m.Key + "=" + m.Value)));
            var fixes = FixSuggestions.For(dna, r);
            Assert.IsNotEmpty(fixes, metric + " の案が出る");
            foreach (var f in fixes)
            {
                Assert.AreEqual(metric, f.Metric);
                var applied = RevisionEngine.Apply(dna, f.Proposal);
                Assert.IsTrue(applied.Success, f.Title + "：" + string.Join(" / ", applied.Errors));
                var after = ScenarioRunner.RunPlan(applied.NewDna, PlanEditor.Clone(plan)).Result;
                Assert.IsTrue(ResultCriteria.Evaluate(after).Single(c => c.Metric == metric).Passed, f.Title + " で条件を満たす");
                StringAssert.Contains("→", f.Detail);
            }
        }

        [Test] public void Step_BiggerWheels()
        {
            var dna = Sample("carrier_robot");
            var plan = Plan(ExperimentCatalog.StepOver, "step", ("heightM", 0.05f));
            AssertFixPasses(dna, plan, "stepCleared");
            var first = FixSuggestions.For(dna, ScenarioRunner.RunPlan(dna, plan).Result)[0];
            StringAssert.StartsWith("車輪を直径", first.Title);
            Assert.IsTrue(first.PassesAll);
        }

        [Test] public void Weather_GasketAndWaterproofModels()
        {
            var dna = Dna("back", P("pack", "body", Vector3.zero, new Vector3(0.25f, 0.3f, 0.1f)),
                P("cell", "battery", new Vector3(0f, -0.05f, 0f), new Vector3(0.1f, 0.05f, 0.05f)),
                P("lamp", "light", new Vector3(0f, 0.1f, -0.06f), new Vector3(0.06f, 0.06f, 0.02f)));
            AssertFixPasses(dna, Plan(ExperimentCatalog.OutdoorWeather, "outdoor", ("puddleM", 0.03f), ("ambientC", 10f)), "wetPartCount");
        }

        [Test] public void Keep_Insulation()
        {
            var dna = Dna("hand", P("box", "container", Vector3.zero, new Vector3(0.2f, 0.1f, 0.15f)));
            AssertFixPasses(dna, Plan(ExperimentCatalog.KeepTemp, "keep", ("startC", 70f), ("limitC", 55f), ("ambientC", 10f), ("hours", 3f)), "keepRatio");
        }

        [Test] public void Night_Reflector()
        {
            var dna = Dna("back", P("pack", "body", Vector3.zero, new Vector3(0.25f, 0.3f, 0.1f)));
            dna.Appearance = "graphite";
            AssertFixPasses(dna, Plan(ExperimentCatalog.NightRoad, "car", ("speedKmh", 60f)), "visibleMarginM");
        }

        [Test] public void Passed_OrLegacy_HasNoSuggestions()
        {
            var dna = Sample("carrier_robot");
            var ok = ScenarioRunner.RunPlan(dna, Plan(ExperimentCatalog.StepOver, "step", ("heightM", 0.01f))).Result;
            Assert.IsTrue(ok.Passed == true);
            Assert.IsEmpty(FixSuggestions.For(dna, ok));
            Assert.IsEmpty(FixSuggestions.For(dna, null));
        }

        [Test] public void UpdatePart_ChangesSizeAndPosition_WithinLimits()
        {
            var dna = Sample("carrier_robot");
            var w = dna.FindPart("wheel-fl");
            var p = new RevisionProposal();
            p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdatePart, PartId = w.Id, Scale = new Vector3(0.4f, 0.06f, 0.4f), Position = w.Position + Vector3.down * 0.05f });
            var r = RevisionEngine.Apply(dna, p);
            Assert.IsTrue(r.Success, string.Join(" / ", r.Errors));
            Assert.AreEqual(0.4f, r.NewDna.FindPart(w.Id).Scale.x, 1e-5f);
            Assert.AreEqual(w.Position.y - 0.05f, r.NewDna.FindPart(w.Id).Position.y, 1e-5f);
            Assert.IsTrue(r.Changes.Any(c => c.Label.EndsWith("：大きさ")) && r.Changes.Any(c => c.Label.EndsWith("：位置")));
            Assert.IsFalse(RevisionOps.IsValid(RevisionOps.UpdatePart), "AI の改良提案では大きさ・位置を変えられない（今までどおり）");
        }
    }
}
