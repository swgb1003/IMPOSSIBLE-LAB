using System.Text;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>2026-11-28：雨具が現実の条件で合格できるように足した「風上への寄せ」（雨の傾きの分だけ覆いが風上に寄る）。</summary>
    public class WindLeadTests
    {
        static InventionDna Sample() => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/handsfree_rain").text).Dna;
        static RainExperimentConfig Cfg(float wind) => new RainExperimentConfig { Mode = LabModes.Reality, RainIntensity = 30, WindSpeed = wind, WindDirectionDeg = 90, Seed = 2026, DurationSec = 10 };

        static float Coverage(InventionDna dna, float wind) => new RainSimulator(dna, Cfg(wind)).RunToEnd().CoverageRatio;

        static InventionDna Revise(InventionDna dna, string request)
        {
            var p = OfflineRevisionRules.Propose(dna, request);
            Assert.IsTrue(p.Operations.Count > 0, request + "：" + string.Join(" / ", p.Notes));
            var r = RevisionEngine.Apply(dna, p);
            Assert.IsTrue(r.Success, string.Join(" / ", r.Errors));
            return r.NewDna;
        }

        [Test] public void WindwardLead_LetsTheRainSamplePassInRealConditions()
        {
            var log = new StringBuilder();
            foreach (float wind in new[] { 3f, 4f })
            {
                var dna = Sample();
                float c0 = Coverage(dna, wind);
                var once = Revise(dna, "風上に寄せて");
                float c1 = Coverage(once, wind);
                var twice = Revise(once, "風上に寄せて");
                float c2 = Coverage(twice, wind);
                log.AppendLine($"wind {wind}: base {c0:0.000} lead0.5 {c1:0.000} lead1 {c2:0.000}");
                Assert.Greater(c1, c0, "風上に寄せると防げる雨が増える");
                Assert.GreaterOrEqual(c2, RainExperimentResult.SuccessCoverage, $"風 {wind} m/s：2回寄せると目安の 80 % に届く（{c2:0.000}）");
            }
            System.IO.File.WriteAllText("Logs/windlead.txt", log.ToString());
        }

        [Test] public void WindwardLead_DoesNotAlsoStrengthenStabilization()
        {
            var dna = Sample();
            var p = OfflineRevisionRules.Propose(dna, "風上に寄せて");
            Assert.AreEqual(1, p.Operations.Count, p.Summary);
            Assert.AreEqual("windLead", p.Operations[0].Parameter);
        }

        [Test] public void NoWind_NoLead()
        {
            var dna = Revise(Sample(), "風上に寄せて");
            var dev = ModeRules.Evaluate(dna, Cfg(0f));
            Assert.AreEqual(Vector2.zero, dev.Lead);
        }
    }
}
