using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>首の負担の計算に使う首の付け根が、実験に出る人のモデルと合っている（モデルを作り直したら値も直す。2026-12-07）。</summary>
    public class HumanNeckTests
    {
        const string ModelPath = "Assets/_ImpossibleLab/Art/Characters/LabHuman/LabHuman.fbx";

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
    }
}
