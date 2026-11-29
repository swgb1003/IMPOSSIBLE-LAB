using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>AI の設計の部品の配置を整える（浮き・深いめり込み・左右のずれ）。</summary>
    public class LayoutFixerTests
    {
        static PartSpec P(string id, string type, Vector3 pos, Vector3 scale, string shape = "") =>
            new PartSpec { Id = id, Type = type, Position = pos, Scale = scale, Shape = shape };

        static InventionDna Dna(params PartSpec[] parts) => new InventionDna { Id = "t", Name = "t", Parts = parts.ToList() };

        /// <summary>見本の発明（クイック発明・ライブラリの見本）は、どの部品もほかの部品に触れている（形で見て 1 mm まで）。</summary>
        [Test] public void Samples_HaveNoFloatingParts()
        {
            var samples = Resources.LoadAll<TextAsset>("ImpossibleLabSamples");
            Assert.GreaterOrEqual(samples.Length, 11);
            var floating = new List<string>();
            foreach (var ta in samples)
            {
                var r = DnaJson.Parse(ta.text);
                Assert.IsTrue(r.IsValid, ta.name + "：" + r.Summary);
                foreach (var a in r.Dna.Parts)
                {
                    float gap = r.Dna.Parts.Where(b => b != a).Min(b => LayoutFixer.SurfaceGap(a, b));
                    if (gap > 0.001f) floating.Add($"{ta.name}/{a.Id} {gap * 100f:0.0}cm");
                }
            }
            Assert.IsEmpty(floating, string.Join(" / ", floating));
        }

        [Test] public void ShapeDistance_MatchesHandCalculation()
        {
            var s1 = P("a", "sensor", Vector3.zero, Vector3.one * 0.2f, "sphere");
            var s2 = P("b", "sensor", new Vector3(0.3f, 0f, 0f), Vector3.one * 0.2f, "sphere");
            Assert.AreEqual(0.1f, ShapeDistance.Between(s1, s2).Distance, 1e-4f, "球どうし");
            var box = P("c", "body", Vector3.zero, Vector3.one * 0.2f, "box");
            var ball = P("d", "sensor", new Vector3(0.2f, 0.2f, 0f), Vector3.one * 0.1f, "sphere");
            Assert.AreEqual(Mathf.Sqrt(0.02f) - 0.05f, ShapeDistance.Between(box, ball).Distance, 1e-4f, "箱の角と球");
            var r = ShapeDistance.Between(box, ball);
            Assert.AreEqual(0.1f, r.OnA.x, 1e-3f); Assert.AreEqual(0.1f, r.OnA.y, 1e-3f);
            // 楕円の円柱（直径 0.5 × 0.62）の正面と球
            var body = P("e", "body", Vector3.zero, new Vector3(0.5f, 0.16f, 0.62f), "cylinder");
            var eye = P("f", "sensor", new Vector3(0f, 0f, 0.4f), Vector3.one * 0.08f, "sphere");
            Assert.AreEqual(0.4f - 0.31f - 0.04f, ShapeDistance.Between(body, eye).Distance, 1e-4f);
            // 横倒しの車輪（軸が x）と楕円の本体の側面
            var wheel = P("g", "wheel", new Vector3(0.3f, 0f, 0f), new Vector3(0.2f, 0.06f, 0.2f), "cylinder");
            Assert.AreEqual(0.3f - 0.25f - 0.03f, ShapeDistance.Between(body, wheel).Distance, 1e-4f);
            Assert.IsTrue(ShapeDistance.Between(body, P("h", "battery", Vector3.zero, Vector3.one * 0.05f, "box")).Overlap, "中に入った部品は重なり");
        }

        [Test] public void RoundBody_SensorOffTheCurvedSide_IsAttached()
        {
            // 箱で見ると本体の範囲に入っているが、楕円の本体の角の外側で浮いているセンサー
            var dna = Dna(
                P("body", "body", Vector3.zero, new Vector3(0.5f, 0.16f, 0.62f), "cylinder"),
                P("eye", "sensor", new Vector3(0.2f, 0f, 0.3f), Vector3.one * 0.08f, "sphere"));
            Assert.Less(LayoutFixer.Gap(dna.Parts[0], dna.Parts[1]), 0f, "箱では重なって見える");
            Assert.Greater(LayoutFixer.SurfaceGap(dna.Parts[0], dna.Parts[1]), 0.02f, "形では離れている（約 3 cm）");
            Assert.Greater(LayoutFixer.Apply(dna), 0);
            Assert.LessOrEqual(LayoutFixer.SurfaceGap(dna.FindPart("eye"), dna.FindPart("body")), LayoutFixer.Touch);
            Assert.Less((dna.FindPart("eye").Position - new Vector3(0.2f, 0f, 0.3f)).magnitude, 0.04f, "面の近くへ寄せるだけで、深く埋めない");
            Assert.AreEqual(0, LayoutFixer.Apply(dna), "2回目は何も動かさない");
        }

        [Test] public void FloatingWheels_AttachToBody_AndStaySymmetric()
        {
            var dna = Dna(
                P("body", "body", Vector3.zero, new Vector3(0.4f, 0.12f, 0.5f), "box"),
                P("wl", "wheel", new Vector3(-0.3f, -0.05f, 0.15f), new Vector3(0.16f, 0.05f, 0.16f)),
                P("wr", "wheel", new Vector3(0.32f, -0.04f, 0.15f), new Vector3(0.16f, 0.05f, 0.16f)));
            Assert.Greater(LayoutFixer.Apply(dna), 0);
            var wl = dna.FindPart("wl"); var wr = dna.FindPart("wr");
            Assert.LessOrEqual(LayoutFixer.Gap(wl, dna.FindPart("body")), LayoutFixer.Touch, "車輪が本体に触れる");
            Assert.LessOrEqual(LayoutFixer.Gap(wr, dna.FindPart("body")), LayoutFixer.Touch);
            Assert.AreEqual(-wl.Position.x, wr.Position.x, 1e-4f, "左右対称");
            Assert.AreEqual(wl.Position.y, wr.Position.y, 1e-4f);
            Assert.AreEqual(0, LayoutFixer.Apply(dna), "2回目は何も動かさない");
        }

        [Test] public void GroundProduct_PartsBelowWheels_AreLiftedOffTheFloor()
        {
            // 保存してあったキャリーバッグ：縦長のモーターが車輪の接地より 5 cm 下へ突き出ていた
            var dna = Dna(
                P("case", "container", Vector3.zero, new Vector3(0.4f, 0.55f, 0.25f), "box"),
                P("wfl", "wheel", new Vector3(0.17f, -0.31f, 0.09f), new Vector3(0.08f, 0.04f, 0.08f), "cylinder"),
                P("wfr", "wheel", new Vector3(-0.17f, -0.31f, 0.09f), new Vector3(0.08f, 0.04f, 0.08f), "cylinder"),
                P("motor", "motor", new Vector3(0f, -0.25f, -0.09f), new Vector3(0.06f, 0.3f, 0.06f), "cylinder"),
                P("pack", "battery", new Vector3(0f, -0.2f, 0f), new Vector3(0.25f, 0.06f, 0.15f), "box"));
            dna.Mount = "ground";
            float floor = -0.31f - 0.04f;
            Assert.AreEqual(1, LayoutFixer.LiftAboveFloor(dna), "モーターだけを持ち上げる");
            var m = dna.FindPart("motor");
            Assert.AreEqual(floor + LayoutFixer.Clearance, m.Position.y - 0.15f, 1e-4f, "モーターの底は床から 1 cm 上");
            Assert.AreEqual(-0.31f, dna.FindPart("wfl").Position.y, 1e-6f, "車輪は動かさない");
            Assert.AreEqual(0, LayoutFixer.LiftAboveFloor(dna), "2回目は何も動かさない");

            m.Position = new Vector3(0f, -0.25f, -0.09f);
            LayoutFixer.Apply(dna);
            Assert.GreaterOrEqual(m.Position.y - 0.15f, floor + LayoutFixer.Clearance - 1e-4f, "AI の設計を受け取ったときも持ち上げる");

            m.Position = new Vector3(0f, -0.25f, -0.09f);
            dna.Mount = "back";
            Assert.AreEqual(0, LayoutFixer.LiftAboveFloor(dna), "地面を走らない製品は対象外");
        }

        [Test] public void Canopy_JointParts_AndFarParts_AreKept()
        {
            var lid = P("lid", "panel", new Vector3(0, 0.5f, 0), new Vector3(0.3f, 0.02f, 0.3f), "box");
            lid.Joint = new JointSpec { Type = JointSpec.Hinge, Axis = "x", Min = 0, Max = 90, Speed = 60 };
            var dna = Dna(
                P("core", "body", Vector3.zero, new Vector3(0.2f, 0.08f, 0.2f)),
                P("shade", "canopy", new Vector3(0, 0.2f, 0), new Vector3(1.2f, 0.03f, 1.2f)),
                lid,
                P("far", "light", new Vector3(1.5f, 0, 0), new Vector3(0.05f, 0.05f, 0.05f)));
            LayoutFixer.Apply(dna);
            Assert.AreEqual(new Vector3(0, 0.2f, 0), dna.FindPart("shade").Position);
            Assert.AreEqual(new Vector3(0, 0.5f, 0), dna.FindPart("lid").Position);
            Assert.AreEqual(new Vector3(1.5f, 0, 0), dna.FindPart("far").Position, "30 cm より遠いものは意図して離したとみなす");
        }

        [Test] public void DeepIntersection_PushedOut_ButInternalPartKept()
        {
            var dna = Dna(
                P("body", "body", Vector3.zero, new Vector3(0.4f, 0.2f, 0.4f), "box"),
                P("panel", "panel", new Vector3(0, 0, 0.17f), new Vector3(0.2f, 0.1f, 0.1f), "box"),
                P("cell", "battery", new Vector3(0, 0, -0.05f), new Vector3(0.1f, 0.05f, 0.1f), "box"));
            LayoutFixer.Apply(dna);
            var panel = dna.FindPart("panel");
            float pen = 0.2f + 0.05f - panel.Position.z;
            Assert.AreEqual(0.3f * 0.1f, pen, 1e-4f, "食い込みは厚みの3割");
            Assert.AreEqual(new Vector3(0, 0, -0.05f), dna.FindPart("cell").Position, "中に入った電池は内蔵として残す");
        }

        [Test] public void Revision_MovesOnlyAddedParts()
        {
            var dna = Dna(
                P("body", "body", Vector3.zero, new Vector3(0.3f, 0.1f, 0.3f), "box"),
                P("old", "light", new Vector3(0, 0.2f, 0), new Vector3(0.05f, 0.05f, 0.05f)),
                P("new", "sensor", new Vector3(0, 0, 0.25f), new Vector3(0.05f, 0.05f, 0.05f)));
            LayoutFixer.Apply(dna, new List<string> { "new" });
            Assert.AreEqual(new Vector3(0, 0.2f, 0), dna.FindPart("old").Position);
            Assert.LessOrEqual(LayoutFixer.Gap(dna.FindPart("new"), dna.FindPart("body")), LayoutFixer.Touch);
        }

        [Test] public void Samples_StayValid_AndFixIsStable()
        {
            foreach (var t in Resources.LoadAll<TextAsset>("ImpossibleLabSamples"))
            {
                var r = DnaJson.Parse(t.text);
                if (!r.IsValid) continue;
                LayoutFixer.Apply(r.Dna);
                Assert.IsTrue(DnaJson.Parse(DnaJson.ToJson(r.Dna)).IsValid, t.name);
                Assert.AreEqual(0, LayoutFixer.Apply(r.Dna), t.name + "：2回目は何も動かさない");
            }
        }
    }
}
