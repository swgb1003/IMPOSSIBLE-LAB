using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>首の負担の計算に使う首の付け根が、実験に出る人のモデルと合っている（モデルを作り直したら値も直す。2026-12-07）。</summary>
    public class HumanNeckTests
    {
        const string ModelPath = "Assets/_ImpossibleLab/Art/Characters/LabHumanPhoto/LabHumanPhoto.fbx";

        [Test]
        public void NeckBase_MatchesTheLabHumanModel()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            Assert.IsNotNull(fbx, ModelPath);
            var go = Object.Instantiate(fbx);
            try
            {
                var anim = go.GetComponent<Animator>();
                Assert.IsNotNull(anim);
                var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
                Assert.IsNotNull(neck, "人型の骨 Neck");
                // 足の裏が原点、頭のてっぺんが 1.75 m（判定の円筒と同じ）、+Z が前
                var headTop = new Vector3(0f, BodyGeometry.Height, 0f);
                var measured = neck.position - headTop;
                Assert.AreEqual(1.75f, BodyGeometry.Height, 1e-4f);
                Assert.Less(Vector3.Distance(measured, CheckModels.NeckBaseFromHeadTop), 0.005f,
                    $"モデルの首の付け根 {measured:F4} と計算の値 {CheckModels.NeckBaseFromHeadTop:F4} が 5 mm 以上ずれている");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>視界の計算の目の位置が、モデルの目の玉（メッシュ low-poly）の中心と合う（2026-12-07）。</summary>
        [Test]
        public void Eye_MatchesTheLabHumanModel()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            try
            {
                var eyes = go.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(r => r.name == "low-poly");
                Assert.IsNotNull(eyes, "目の玉のメッシュ low-poly（モデルを作り直したら名前を直す）");
                var m = new Mesh();
                eyes.BakeMesh(m);
                var w = m.vertices.Select(v => eyes.transform.TransformPoint(v)).ToList();
                var center = new Vector3(0f, (w.Min(v => v.y) + w.Max(v => v.y)) * 0.5f, w.Max(v => v.z) - 0.012f); // 目の玉の前の面から半径 1.2 cm 奥
                var measured = center - new Vector3(0f, BodyGeometry.Height, 0f);
                Assert.Less(Vector3.Distance(measured, CheckModels.EyeFromHeadTop), 0.01f, $"モデルの目 {measured:F3} と計算の目 {CheckModels.EyeFromHeadTop:F3} が 1 cm 以上ずれている");
                Object.DestroyImmediate(m);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// 実験に出る人は、姿勢を当てても背が計算の人（頭のてっぺん 1.75 m）と同じ（2026-12-07）。
        /// 前は姿勢を当てると脚と背が伸びて約 1.91 m になり、頭に付けた発明があごの高さに見えていた。
        /// </summary>
        [Test]
        public void LabHuman_StandsAsTallAsTheCalculation()
        {
            var assets = AssetDatabase.LoadAssetAtPath<LabAssets>("Assets/_ImpossibleLab/Settings/LabAssets.asset");
            Assert.IsNotNull(assets);
            Assert.IsNotNull(assets.LabHuman, "LabAssets に人のモデルが無い");
            var h = LabHuman.Create(assets, null);
            Assert.IsNotNull(h);
            try
            {
                Assert.That(h.HeightScale, Is.InRange(0.85f, 1.05f), "姿勢を当てたときの伸び縮みを直す倍率（今の人は約 0.92、3D Builds の人はほぼ 1）");
                Assert.AreEqual(BodyGeometry.Height, h.HeadTopY - h.transform.position.y, 0.03f, "立った背");
                var neck = h.Bone(HumanBodyBones.Neck);
                Assert.AreEqual(BodyGeometry.Height + CheckModels.NeckBaseFromHeadTop.y, neck.position.y - h.transform.position.y, 0.03f, "首の付け根の高さも計算と 3 cm 以内");
            }
            finally { Object.DestroyImmediate(h.gameObject); }
        }
    }
}
