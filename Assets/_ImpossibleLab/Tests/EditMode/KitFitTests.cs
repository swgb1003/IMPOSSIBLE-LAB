using System.Collections.Generic;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>CAD で作った部品キットを DNA の大きさ・向きに合わせる変形（docs/DECISIONS.md D-103）。</summary>
    public class KitFitTests
    {
        /// <summary>長さ 200 mm・太さ 40 mm の円柱。胴（±50 mm）だけを伸ばしてよい。</summary>
        static KitFit Can() => KitFit.Parse("{\"KIT_can_cylinder\": {\"d\": [40, 200, 40], \"u\": \"xyz\", \"y\": [-50, 50]}}")["KIT_can_cylinder"];

        [Test] public void Parse_ReadsSizeRangesAndOwnMaterial()
        {
            var all = KitFit.Parse("{\"A\": {\"d\": [60, 6, 45], \"u\": \"xz\", \"x\": [-6, 6]}, \"B\": {\"d\": [10, 10, 10], \"own\": true}}");
            Assert.AreEqual(0.06f, all["A"].Design.x, 1e-6f);
            Assert.IsTrue(all["A"].Has[0]);
            Assert.IsFalse(all["A"].Has[1]);
            Assert.IsFalse(all["A"].Uses[1], "厚みは比率を決めない");
            Assert.IsFalse(all["A"].Own);
            Assert.IsTrue(all["B"].Own);
            Assert.IsFalse(all["B"].Any);
        }

        [Test] public void SameProportions_ChangeNothing()
        {
            var v = new[] { new Vector3(0.5f, 1f, 0f) };
            Assert.IsFalse(Can().Apply(v, null, null, new Vector3(0.08f, 0.2f, 0.08f), true));
            Assert.AreEqual(1f, v[0].y);
        }

        [Test] public void LongerPart_StretchesOnlyTheMiddle()
        {
            // 太さはそのまま、長さ 2 倍（400 mm）。円柱の高さの単位は ±1
            var v = new[] { new Vector3(0, 1f, 0), new Vector3(0, 0.5f, 0), new Vector3(0, 0.8f, 0), new Vector3(0, -1f, 0), Vector3.zero };
            var scale = new Vector3(0.04f, 0.2f, 0.04f);
            Assert.IsTrue(Can().Apply(v, null, null, scale, true));
            Assert.AreEqual(0.2f, v[0].y * scale.y, 1e-5f, "外形は DNA の大きさ");
            Assert.AreEqual(-0.2f, v[3].y * scale.y, 1e-5f);
            Assert.AreEqual(0.15f, v[1].y * scale.y, 1e-5f, "端から 50 mm の所は、端から 50 mm のまま");
            Assert.AreEqual(0.18f, v[2].y * scale.y, 1e-5f);
            Assert.AreEqual(0f, v[4].y, 1e-6f);
        }

        [Test] public void VeryShortPart_KeepsTheOrderOfPoints()
        {
            var v = new[] { new Vector3(0, -1f, 0), new Vector3(0, -0.5f, 0), new Vector3(0, 0.5f, 0), new Vector3(0, 1f, 0) };
            Can().Apply(v, null, null, new Vector3(0.04f, 0.02f, 0.04f), true);
            for (int i = 1; i < v.Length; i++) Assert.Greater(v[i].y, v[i - 1].y);
            Assert.AreEqual(1f, v[3].y, 1e-4f);
        }

        [Test] public void Normals_StayUnitLength()
        {
            var v = new[] { new Vector3(0.1f, 0.8f, 0) }; var n = new[] { new Vector3(1f, 1f, 0f).normalized };
            Assert.IsTrue(Can().Apply(v, n, null, new Vector3(0.04f, 0.2f, 0.04f), true));
            Assert.AreEqual(1f, n[0].magnitude, 1e-5f);
        }

        // ---- 向き（KitPose） ----
        static readonly Vector3 Panel = new Vector3(0.06f, 0.006f, 0.045f);

        static bool Align(string key, string type, string shape, Vector3 design, Vector3 size, out Vector3 scale, out Quaternion rot, Vector3? open = null) =>
            KitPose.Align(key, type, shape, design, size, open ?? Vector3.one, out scale, out rot);

        /// <summary>回した後の外形が、DNA の大きさと同じ。</summary>
        static void SameBox(Vector3 size, Vector3 scale, Quaternion rot)
        {
            var b = rot * scale;
            for (int i = 0; i < 3; i++) Assert.AreEqual(size[i], Mathf.Abs(b[i]), 1e-5f, "軸 " + i);
        }

        [Test] public void FlatPart_OnAWall_FacesForward_TopStaysUp()
        {
            var size = new Vector3(0.3f, 0.2f, 0.01f);
            Assert.IsTrue(Align("KIT_display_box", "display", "box", Panel, size, out var scale, out var rot));
            SameBox(size, scale, rot);
            Assert.Less((rot * Vector3.up - Vector3.forward).magnitude, 1e-4f, "画面は前を向く");
            Assert.Less((rot * Vector3.back - Vector3.up).magnitude, 1e-4f, "画面の上の辺は上");
        }

        [Test] public void FlatPart_BehindTheBody_FacesBack()
        {
            var size = new Vector3(0.3f, 0.2f, 0.01f);
            Align("KIT_display_box", "display", "box", Panel, size, out var scale, out var rot, new Vector3(1, 1, -1));
            SameBox(size, scale, rot);
            Assert.Less((rot * Vector3.up - Vector3.back).magnitude, 1e-4f);
        }

        [Test] public void FlatPart_AlreadyLyingFlat_IsNotTurned()
        {
            var size = new Vector3(0.3f, 0.01f, 0.2f);
            Assert.IsFalse(Align("KIT_display_box", "display", "box", Panel, size, out var scale, out var rot));
            Assert.AreEqual(size, scale);
            Assert.AreEqual(Quaternion.identity, rot);
        }

        [Test] public void Conveyor_IsNeverTurned()
        {
            Assert.IsFalse(Align("KIT_conveyor_box", "conveyor", "box", new Vector3(0.3f, 0.12f, 1f), new Vector3(0.05f, 0.4f, 1f), out _, out var rot));
            Assert.AreEqual(Quaternion.identity, rot);
        }

        [Test] public void Frame_RunsAlongTheLongestSide()
        {
            var design = new Vector3(0.04f, 0.4f, 0.04f);
            foreach (var size in new[] { new Vector3(0.6f, 0.03f, 0.03f), new Vector3(0.03f, 0.03f, 0.6f), new Vector3(0.03f, 0.6f, 0.03f) })
            {
                Align("KIT_frame_box", "frame", "box", design, size, out var scale, out var rot);
                SameBox(size, scale, rot);
                Assert.AreEqual(0.6f, scale.y, 1e-5f, "溝の向きが長い向き");
            }
        }

        [Test] public void Strap_RunsAlongItsLongSide()
        {
            var size = new Vector3(0.022f, 0.003f, 0.08f);
            Assert.IsTrue(Align("KIT_strap_box", "strap", "box", new Vector3(0.2f, 0.008f, 0.04f), size, out var scale, out var rot));
            SameBox(size, scale, rot);
            Assert.AreEqual(0.08f, scale.x, 1e-5f);
        }

        [Test] public void RoundLamp_FollowsItsRoundFace()
        {
            var size = new Vector3(0.05f, 0.05f, 0.02f);
            Assert.IsTrue(Align("KIT_light_cylinder", "light", "cylinder", new Vector3(0.05f, 0.02f, 0.05f), size, out var scale, out var rot));
            SameBox(size, scale, rot);
            Assert.Less((rot * Vector3.up - Vector3.forward).magnitude, 1e-4f);
            Assert.IsFalse(Align("KIT_tank_cylinder", "tank", "cylinder", Vector3.one, size, out _, out _), "容器は横に倒さない");
        }

        [Test] public void OpenSide_TurnsBack_OnlyWhenTheFrontIsCovered()
        {
            var body = new PartSpec { Id = "body", Type = "body", Shape = "box", Position = Vector3.zero, Scale = new Vector3(0.3f, 0.4f, 0.1f) };
            var back = new PartSpec { Id = "lamp", Type = "light", Shape = "cylinder", Position = new Vector3(0, 0, -0.06f), Scale = new Vector3(0.05f, 0.05f, 0.02f) };
            var front = new PartSpec { Id = "lamp2", Type = "light", Shape = "cylinder", Position = new Vector3(0, 0, 0.06f), Scale = new Vector3(0.05f, 0.05f, 0.02f) };
            var dna = new InventionDna { Parts = new List<PartSpec> { body, back } };
            Assert.AreEqual(-1f, KitPose.OpenSide(back, dna).z);
            dna.Parts = new List<PartSpec> { body, front };
            Assert.AreEqual(1f, KitPose.OpenSide(front, dna).z);
        }

        [Test] public void FootLamp_FacesDown_ButNotWhenItStandsOnSomething()
        {
            var body = new PartSpec { Id = "body", Type = "body", Shape = "box", Position = Vector3.zero, Scale = new Vector3(0.12f, 0.07f, 0.04f) };
            var lamp = new PartSpec { Id = "lamp", Type = "light", Shape = "cylinder", Position = new Vector3(0, -0.01f, 0.03f), Scale = new Vector3(0.05f, 0.02f, 0.05f) };
            var b = new BehaviorSpec { Type = "illuminate", TargetPart = "lamp" };
            b.Parameters["tiltDeg"] = 60f;
            var dna = new InventionDna { Parts = new List<PartSpec> { body, lamp }, Behaviors = new List<BehaviorSpec> { b } };
            Assert.IsTrue(KitPose.FacesDown(lamp, dna));
            b.Parameters["tiltDeg"] = 10f;
            Assert.IsFalse(KitPose.FacesDown(lamp, dna), "前を照らすランプは回さない");
            b.Parameters["tiltDeg"] = 60f;
            lamp.Position = new Vector3(0, 0.05f, 0);
            Assert.IsFalse(KitPose.FacesDown(lamp, dna), "台の上に載せたランプは回さない");
        }
    }
}
