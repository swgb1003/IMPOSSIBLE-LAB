using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>傘の中棒と受け骨の置き方（CanopyMast、見た目のみ。2026-12-24）。傘布と下の機械のあいだに空きを残さない。</summary>
    public class CanopyMastTests
    {
        static InventionDna Sample(string id) => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + id).text).Dna;

        static PartSpec Part(string id, string type, string shape, Vector3 at, Vector3 size) =>
            new PartSpec { Id = id, Type = type, Shape = shape, Position = at, Scale = size };

        static InventionDna Dna(params PartSpec[] parts)
        {
            var d = Sample("handsfree_rain");
            d.Behaviors.Clear(); d.Parts.Clear(); d.Parts.AddRange(parts);
            return d;
        }

        [Test] public void Handsfree_PoleReachesFromCoreToCrown()
        {
            var dna = Sample("handsfree_rain");
            var plan = CanopyMast.Plans(dna).Single();
            var core = dna.Parts.Find(p => p.Id == "core");
            float top = core.Position.y + core.Scale.y * 0.5f, r = dna.GetParameter("rain_shield", "radius", 0.6f);
            Assert.IsTrue(plan.HasPole); Assert.IsTrue(plan.Struts); Assert.IsFalse(plan.Rod);
            Assert.LessOrEqual(plan.Bottom.y, top, "中棒の下が、機械の上の面に届いていない");
            Assert.Greater(plan.Top.y, FormMesher.DomeHeight(r) * 0.8f, "中棒の上が、傘の頂点の金具に届いていない");
            Assert.Less(plan.Top.y, FormMesher.DomeHeight(r) + 0.015f, "中棒が布を突き抜けている");
        }

        [Test] public void SunCanopy_StandsOnCrossFrame()
        {
            var dna = Sample("sun_canopy");
            var plan = CanopyMast.Plans(dna).Single();
            var frame = dna.Parts.Find(p => p.Id == "rib-frame");
            Assert.IsTrue(plan.HasPole); Assert.IsFalse(plan.Rod);
            Assert.AreEqual(frame.Position.y + frame.Scale.y * 0.5f, plan.Bottom.y, 0.004f);
        }

        [Test] public void UmbrellaFrame_HoldsClothByItself() => Assert.IsEmpty(CanopyMast.Plans(Sample("folding_head_shade")));

        [Test] public void ThinPole_IsExtendedAtItsOwnWidth()
        {
            var plan = CanopyMast.Plans(Dna(
                Part("band", "body", "ring", Vector3.zero, new Vector3(0.2f, 0.04f, 0.2f)),
                Part("pole", "connector", "cylinder", new Vector3(0, 0.2f, 0), new Vector3(0.02f, 0.36f, 0.02f)),
                Part("cloth", "canopy", "dome", new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.18f, 1.2f)))).Single();
            Assert.IsTrue(plan.Rod); Assert.IsTrue(plan.HasPole);
            Assert.Less(plan.Diameter, 0.02f);
            Assert.Less(plan.Bottom.y, 0.38f);
        }

        [Test] public void PoleThatReachesCrown_GetsOnlyStruts()
        {
            var plan = CanopyMast.Plans(Dna(
                Part("band", "body", "cylinder", Vector3.zero, new Vector3(0.2f, 0.06f, 0.2f)),
                Part("pole", "frame", "box", new Vector3(0, 0.25f, 0), new Vector3(0.02f, 0.46f, 0.02f)),
                Part("cloth", "canopy", "dome", new Vector3(0, 0.40f, 0), new Vector3(1.1f, 0.18f, 1.1f)))).Single();
            Assert.IsFalse(plan.HasPole); Assert.IsTrue(plan.Struts);
        }

        [Test] public void NothingInTheMiddle_OrNotAnUmbrella_GetsNoPole()
        {
            var side = Part("body", "body", "box", new Vector3(0.4f, -0.05f, 0), new Vector3(0.1f, 0.08f, 0.1f));
            Assert.IsEmpty(CanopyMast.Plans(Dna(side, Part("cloth", "canopy", "cylinder", Vector3.zero, new Vector3(1.2f, 0.03f, 1.2f)))));
            var under = Part("body", "body", "box", new Vector3(0, -0.05f, 0), new Vector3(0.1f, 0.08f, 0.1f));
            Assert.IsEmpty(CanopyMast.Plans(Dna(under, Part("cloth", "canopy", "box", Vector3.zero, new Vector3(1.2f, 0.03f, 1.2f)))));
        }

        [Test] public void TallMachineUnderCloth_HasNoStrutsThroughIt()
        {
            var plan = CanopyMast.Plans(Dna(
                Part("body", "body", "cylinder", new Vector3(0, 0f, 0), new Vector3(0.4f, 0.16f, 0.4f)),
                Part("cloth", "canopy", "cylinder", Vector3.zero, new Vector3(1.2f, 0.03f, 1.2f)))).Single();
            Assert.IsTrue(plan.HasPole); Assert.IsFalse(plan.Struts, "機械を突き抜ける受け骨は付けない");
        }
    }
}
