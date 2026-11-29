using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>離れた部品をつなぐ部品（車輪の軸・センサーの台座・支柱）。見た目のみ。</summary>
    public class PartConnectorTests
    {
        static PartSpec P(string id, string type, Vector3 pos, Vector3 scale, string shape = "") =>
            new PartSpec { Id = id, Type = type, Position = pos, Scale = scale, Shape = shape };

        static InventionDna Dna(params PartSpec[] parts) => new InventionDna { Id = "t", Name = "t", Parts = parts.ToList() };

        [Test] public void WheelOffTheSide_GetsAnAxleAlongItsAxis()
        {
            var dna = Dna(
                P("body", "body", Vector3.zero, new Vector3(0.4f, 0.12f, 0.5f), "box"),
                P("w", "wheel", new Vector3(0.28f, -0.03f, 0.15f), new Vector3(0.16f, 0.04f, 0.16f), "cylinder"));
            var l = PartConnectors.Plan(dna).Single();
            Assert.AreEqual(PartConnectors.Kind.Axle, l.Kind);
            Assert.AreEqual(new Vector3(0.28f, -0.03f, 0.15f), l.A, "車輪の中心から");
            Assert.AreEqual(l.A.y, l.B.y, 1e-5f); Assert.AreEqual(l.A.z, l.B.z, 1e-5f, "軸の向き（横）にまっすぐ");
            Assert.LessOrEqual(l.B.x, 0.2f, "本体の側面まで届く");
        }

        [Test] public void SensorAboveTheBody_GetsAShortMount()
        {
            var dna = Dna(
                P("body", "body", Vector3.zero, new Vector3(0.3f, 0.1f, 0.3f), "box"),
                P("eye", "sensor", new Vector3(0f, 0.1f, 0f), Vector3.one * 0.04f, "sphere"));
            var l = PartConnectors.Plan(dna).Single();
            Assert.AreEqual(PartConnectors.Kind.Mount, l.Kind);
            Assert.AreEqual(0f, l.A.x, 1e-4f); Assert.AreEqual(0f, l.B.z, 1e-4f, "真下へ");
            Assert.Greater(l.A.y, 0.05f); Assert.Less(l.B.y, 0.05f + 1e-4f, "両端を部品の中へ入れる");
            Assert.LessOrEqual(l.Radius, 0.012f);
        }

        [Test] public void TouchingMovingOrFarParts_AreNotConnected()
        {
            var touching = Dna(P("body", "body", Vector3.zero, Vector3.one * 0.2f, "box"), P("eye", "sensor", new Vector3(0f, 0.12f, 0f), Vector3.one * 0.04f, "sphere"));
            Assert.IsEmpty(PartConnectors.Plan(touching));
            var far = Dna(P("body", "body", Vector3.zero, Vector3.one * 0.2f, "box"), P("eye", "sensor", new Vector3(0f, 1f, 0f), Vector3.one * 0.04f, "sphere"));
            Assert.IsEmpty(PartConnectors.Plan(far), "50 cm より離れた部品は意図した配置");
            var lid = P("lid", "panel", new Vector3(0f, 0.15f, 0f), new Vector3(0.2f, 0.02f, 0.2f), "box");
            lid.Joint = new JointSpec { Parent = "body", Max = 90f, Speed = 90f };
            Assert.IsEmpty(PartConnectors.Plan(Dna(P("body", "body", Vector3.zero, Vector3.one * 0.2f, "box"), lid)), "関節で動く部品はつながない");
        }

        [Test] public void Samples_NeedNoConnectors()
        {
            foreach (var ta in Resources.LoadAll<TextAsset>("ImpossibleLabSamples"))
            {
                var dna = DnaJson.Parse(ta.text).Dna;
                var links = PartConnectors.Plan(dna);
                Assert.IsEmpty(links, ta.name + "：見本の部品はどれも触れている " + string.Join(" / ", links.Select(l => $"{l.From}->{l.To} {l.Kind} {l.Length:0.000}")));
            }
        }
    }
}
