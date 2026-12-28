using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 発表スライドの人（docs/presentation/web/tools/vr_human.py）に、アプリと同じスマホの持ち方をさせるための書き出し。
    /// 左腕と左手の骨ごとに「休みの姿勢からの回り」と「骨の付け根の位置」を、Blender の向き（上＝Z、人の前＝-Y、人の左＝+X、m）で書く。
    /// 骨の軸の決め方は Unity と Blender で違うが、休みの姿勢からの回りなら軸によらず写せる。
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.LabHumanPoseDump.Run
    /// </summary>
    public static class LabHumanPoseDump
    {
        const string OutPath = "docs/presentation/web/tools/phone_hold.json";

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath);
            var h = LabHuman.Create(a, null);
            h.SetMode(LabHuman.Act.HandsBusy);
            h.Apply(2f);
            var root = h.transform;
            var smr = h.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(s => s.bones.Length).First();
            var rest = new Dictionary<Transform, Matrix4x4>();
            var binds = smr.sharedMesh.bindposes;
            for (int i = 0; i < smr.bones.Length; i++) rest[smr.bones[i]] = root.worldToLocalMatrix * smr.transform.localToWorldMatrix * binds[i].inverse;

            var an = h.GetComponent<Animator>();
            var hand = an.GetBoneTransform(HumanBodyBones.LeftHand);
            var names = new List<string>();
            foreach (var b in smr.bones)
            {
                if (!b.name.EndsWith("_l")) continue;
                bool arm = b.name.StartsWith("clavicle") || b.name.StartsWith("upperarm") || b.name.StartsWith("lowerarm") || b == hand || b.IsChildOf(hand);
                if (!arm) continue;
                var pose = root.worldToLocalMatrix * b.localToWorldMatrix;
                var d = pose.rotation * Quaternion.Inverse(rest[b].rotation);
                names.Add($"  \"{b.name}\": {{\"turn\": {Mat(d)}, \"rest\": {Vec(rest[b].GetColumn(3))}, \"at\": {Vec(pose.GetColumn(3))}}}");
            }

            // スマホ：箱の中心と、右・上・画面の向き（本人から見て）。体に対する位置と、休みの姿勢の左手に対する位置の両方
            var phone = root.Find("PROP_Phone");
            var box = phone.GetComponent<MeshFilter>().sharedMesh.bounds;
            var size = Vector3.Scale(box.size, phone.lossyScale);
            Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
            var order = new[] { 0, 1, 2 }.OrderBy(i => Mathf.Abs(size[i])).ToArray(); // 薄い・幅・長い
            Vector3 n = phone.TransformDirection(ax[order[0]]), r = phone.TransformDirection(ax[order[1]]), u = phone.TransformDirection(ax[order[2]]);
            if (Vector3.Dot(n, h.Eye - phone.position) < 0f) n = -n;
            if (Vector3.Dot(r, root.right) < 0f) r = -r;
            if (Vector3.Dot(u, Vector3.up) < 0f) u = -u;
            var toRest = rest[hand] * (root.worldToLocalMatrix * hand.localToWorldMatrix).inverse;
            var w2r = root.worldToLocalMatrix;
            Vector3 c = w2r.MultiplyPoint3x4(phone.TransformPoint(box.center));
            Vector3 nr = w2r.MultiplyVector(n).normalized, rr = w2r.MultiplyVector(r).normalized, ur = w2r.MultiplyVector(u).normalized;
            string Phone(Matrix4x4 m) => $"{{\"center\": {Vec(m.MultiplyPoint3x4(c))}, \"right\": {Vec(m.MultiplyVector(rr).normalized)}, \"up\": {Vec(m.MultiplyVector(ur).normalized)}, \"screen\": {Vec(m.MultiplyVector(nr).normalized)}}}";
            string json = "{\n" + string.Join(",\n", names.Select(x => x).Prepend("  \"_note\": \"アプリ（LabHuman）のスマホの持ち方。LabHumanPoseDump.cs が書く。turn は休みの姿勢からの回り（3×3、行ごと）\""))
                + $",\n  \"_eye\": {Vec(w2r.MultiplyPoint3x4(h.Eye))},\n  \"_phone\": {Phone(Matrix4x4.identity)},\n  \"_phone_on_rest_hand\": {Phone(toRest)},\n  \"_phone_size\": {Vec(new Vector3(Mathf.Abs(size[order[1]]), Mathf.Abs(size[order[2]]), Mathf.Abs(size[order[0]])), raw: true)}\n}}\n";
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutPath)), json);
            Debug.Log($"ILAB_HUMAN pose dump {names.Count} bones, root scale {root.lossyScale.x:0.000}, eye {h.Eye.y:0.000}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
        /// <summary>Unity（上＝Y、前＝Z、人の左＝-X）→ Blender（上＝Z、前＝-Y、人の左＝+X）。</summary>
        static Vector3 ToBlender(Vector3 v) => new Vector3(-v.x, -v.z, v.y);
        static Vector3 FromBlender(Vector3 v) => new Vector3(-v.x, v.z, -v.y);
        static string Vec(Vector3 v, bool raw = false) { if (!raw) v = ToBlender(v); return $"[{F(v.x)}, {F(v.y)}, {F(v.z)}]"; }
        static string Mat(Quaternion q)
        {
            // Blender の x・y・z の向きを、Unity で回して、Blender の向きに戻す（列）
            Vector3 x = ToBlender(q * FromBlender(Vector3.right)), y = ToBlender(q * FromBlender(Vector3.up)), z = ToBlender(q * FromBlender(Vector3.forward));
            return $"[[{F(x.x)}, {F(y.x)}, {F(z.x)}], [{F(x.y)}, {F(y.y)}, {F(z.y)}], [{F(x.z)}, {F(y.z)}, {F(z.z)}]]";
        }
    }
}
