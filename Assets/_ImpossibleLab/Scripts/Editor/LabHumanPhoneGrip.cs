using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 実験に出る人がスマホを持つ形（<see cref="LabHuman.PhoneGrip"/>）を求める道具。手の皮の点とスマホの箱との距離を計算し、
    /// 突き抜けず、手のひらと指の腹が触れ、指先が画面の上に出ない曲げ角を探す。結果は Logs/human/phone_grip.txt に書くので、LabHuman.cs に写す。
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.LabHumanPhoneGrip.Run
    /// </summary>
    public static class LabHumanPhoneGrip
    {
        struct Skin { public Transform[] B; public Matrix4x4[] Bind; public BoneWeight[] W; public Vector3[] V; public int[] Part; }

        static LabHuman _h;
        static Transform _phone;
        static Bounds _box;
        static Vector3 _r, _u, _n;      // スマホの右・上・画面の向き（スマホの座標の軸）
        static Vector3 _half;           // 右・上・画面の向きの半分の大きさ（m）
        static readonly List<Skin> _skins = new List<Skin>();
        // 点ごとの部位：0＝手のひら、1〜5＝親指・人差し指・中指・薬指・小指 ×10 ＋ 関節（1〜3）
        static readonly Dictionary<int, List<Vector3>> _pts = new Dictionary<int, List<Vector3>>();

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath);
            _h = LabHuman.Create(a, null);
            _h.SetMode(LabHuman.Act.HandsBusy);
            _h.Apply(2f);
            _phone = _h.transform.Find("PROP_Phone");
            _box = _phone.GetComponent<MeshFilter>().sharedMesh.bounds;
            Learn();
            var g = LabHuman.PhoneGrip;
            var log = new StringBuilder();
            log.AppendLine($"half(cm) right {_half.x * 100:0.00} up {_half.y * 100:0.00} thick {_half.z * 100:0.00}");
            float best = Cost();
            log.AppendLine($"before  cost {best:0.000} " + Report());
            // 出発点（手のひらの高さと傾き）をいくつか試し、いちばんよい形を採る
            var start = (float[])g.Clone(); var win = (float[])g.Clone(); float winCost = best;
            foreach (float low in new[] { 0.010f, 0.025f, 0.040f })
            foreach (float slant in new[] { 32f, 42f, 52f })
            {
                System.Array.Copy(start, g, g.Length); g[21] = low; g[23] = slant;
                best = Search(g, Cost(), log);
                log.AppendLine($"start low {low * 100f:0.0} slant {slant:0} -> {best:0.000}");
                if (best < winCost) { winCost = best; System.Array.Copy(g, win, g.Length); }
            }
            System.Array.Copy(win, g, g.Length);
            best = Cost();
            log.AppendLine($"after   cost {best:0.000} " + Report());
            for (int i = 0; i < 24; i += 4) log.AppendLine($"            {string.Join(", ", g.Skip(i).Take(4).Select(x => (i < 16 ? x.ToString("0.##") : x.ToString("0.####")) + "f"))},");
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "human"));
            File.WriteAllText(Path.Combine(dir, "phone_grip.txt"), log.ToString());
            Debug.Log("ILAB_HUMAN grip " + best);
        }

        /// <summary>手のひらの位置と傾きを少しずつ変え、そのたびに指を合わせ直す。</summary>
        static float Search(float[] g, float best, StringBuilder log)
        {
            float[] step = { 12f, 16f, 16f, 0.3f };
            for (int round = 0; round < 7; round++)
            {
                float k = Mathf.Pow(0.62f, round);
                for (int pass = 0; pass < 3; pass++)
                {
                    for (int i = 0; i < 20; i++) best = Try(g, i, (i < 16 ? step[i % 4] : 0.35f) * k, best);
                    best = Try(g, 20, 0.004f * k, best); best = Try(g, 21, 0.012f * k, best);
                    best = Try(g, 22, 0.008f * k, best); best = Try(g, 23, 8f * k, best);
                }
            }
            return best;
        }

        static float Try(float[] g, int i, float d, float best)
        {
            foreach (float s in new[] { d, -d })
            {
                float old = g[i];
                g[i] = Mathf.Clamp(old + s, Lo(i), Hi(i));
                float c = Cost();
                if (c < best - 1e-6f) return c;
                g[i] = old;
            }
            return best;
        }

        static float Lo(int i) => i < 16 ? (i % 4 == 3 ? -1f : i % 4 == 0 ? -12f : 2f) : i < 20 ? -1.1f : i == 20 ? 0.012f : i == 21 ? 0.0f : i == 22 ? 0.0f : 25f;
        static float Hi(int i) => i < 16 ? (i % 4 == 3 ? 0.6f : i % 4 == 0 ? 70f : i % 4 == 1 ? 95f : 65f) : i < 20 ? 1.1f : i == 20 ? 0.045f : i == 21 ? 0.055f : i == 22 ? 0.045f : 55f;

        static void Learn()
        {
            var b = _box.size; var ls = _phone.lossyScale;
            Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
            var order = new[] { 0, 1, 2 }.OrderBy(i => b[i] * Mathf.Abs(ls[i])).ToArray(); // 薄い・幅・長い
            _n = ax[order[0]]; _r = ax[order[1]]; _u = ax[order[2]];
            var toEye = (_h.Eye - _phone.position).normalized;
            if (Vector3.Dot(_phone.TransformDirection(_n), toEye) < 0f) _n = -_n;
            if (Vector3.Dot(_phone.TransformDirection(_r), _h.transform.right) < 0f) _r = -_r;
            if (Vector3.Dot(_phone.TransformDirection(_u), Vector3.up) < 0f) _u = -_u;
            _half = new Vector3(b[order[1]] * Mathf.Abs(ls[order[1]]), b[order[2]] * Mathf.Abs(ls[order[2]]), b[order[0]] * Mathf.Abs(ls[order[0]])) * 0.5f;
            var an = _h.GetComponent<Animator>();
            var part = new Dictionary<Transform, int>();
            void Add(HumanBodyBones hb, int id) { var t = an.GetBoneTransform(hb); if (t != null) part[t] = id; }
            Add(HumanBodyBones.LeftHand, 0);
            for (int f = 0; f < 5; f++) for (int j = 0; j < 3; j++) Add(HumanBodyBones.LeftThumbProximal + f * 3 + j, (f + 1) * 10 + j + 1);
            Debug.Log("ILAB_HUMAN grip bones " + string.Join(" ", part.Select(k => k.Value + "=" + k.Key.name)));
            _skins.Clear();
            foreach (var smr in _h.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = smr.sharedMesh; var bones = smr.bones; var w = mesh.boneWeights; var v = mesh.vertices;
                int PartOf(Transform t) { for (int k = 0; t != null && k < 3; k++, t = t.parent) if (part.TryGetValue(t, out int id)) return id; return -1; }
                var ids = bones.Select(PartOf).ToArray();
                var pick = Enumerable.Range(0, v.Length).Where(i => ids[w[i].boneIndex0] >= 0).ToArray();
                if (pick.Length == 0) continue;
                _skins.Add(new Skin { B = bones, Bind = mesh.bindposes, W = pick.Select(i => w[i]).ToArray(), V = pick.Select(i => v[i]).ToArray(), Part = pick.Select(i => ids[w[i].boneIndex0]).ToArray() });
                Debug.Log($"ILAB_HUMAN grip skin {smr.name} {pick.Length} " + string.Join(" ", pick.GroupBy(i => ids[w[i].boneIndex0]).OrderBy(q => q.Key).Select(q => q.Key + ":" + q.Count())));
            }
        }

        /// <summary>今の姿勢の手の皮の点を、スマホの座標（右・上・画面、m。原点は箱の中心）に直す。</summary>
        static void Points()
        {
            _h.Apply(2f);
            foreach (var l in _pts.Values) l.Clear();
            Vector3 c = _phone.TransformPoint(_box.center), r = _phone.TransformDirection(_r), u = _phone.TransformDirection(_u), n = _phone.TransformDirection(_n);
            foreach (var s in _skins)
            {
                var m = new Matrix4x4[s.B.Length];
                for (int i = 0; i < m.Length; i++) m[i] = s.B[i].localToWorldMatrix * s.Bind[i];
                for (int i = 0; i < s.V.Length; i++)
                {
                    var w = s.W[i]; var v = s.V[i];
                    var p = m[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0;
                    if (w.weight1 > 0f) p += m[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1;
                    if (w.weight2 > 0f) p += m[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2;
                    if (w.weight3 > 0f) p += m[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                    p -= c;
                    if (!_pts.TryGetValue(s.Part[i], out var l)) _pts[s.Part[i]] = l = new List<Vector3>();
                    l.Add(new Vector3(Vector3.Dot(p, r), Vector3.Dot(p, u), Vector3.Dot(p, n)));
                }
            }
        }

        /// <summary>箱の外は正、中は負の距離（m）。</summary>
        static float Sdf(Vector3 p)
        {
            var q = new Vector3(Mathf.Abs(p.x) - _half.x, Mathf.Abs(p.y) - _half.y, Mathf.Abs(p.z) - _half.z);
            return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f);
        }

        static float MinD(int part) => _pts.TryGetValue(part, out var l) && l.Count > 0 ? l.Min(Sdf) : 0f;
        static Vector3 Mean(int part) { var s = Vector3.zero; var l = _pts[part]; foreach (var p in l) s += p; return s / l.Count; }
        /// <summary>指先（いちばん先の関節の皮の、付け根から遠い 1/3）の中心。</summary>
        static Vector3 Tip(int f)
        {
            var root = Mean(f * 10 + 2);
            var l = _pts[f * 10 + 3].OrderByDescending(p => (p - root).sqrMagnitude).Take(Mathf.Max(3, _pts[f * 10 + 3].Count / 3)).ToList();
            var s = Vector3.zero; foreach (var p in l) s += p; return s / l.Count;
        }

        /// <summary>T ポーズでの指の開き（ここから大きく離さない）。</summary>
        static readonly float[] Spread0 = { -0.30f, -0.61f, -0.61f, -0.40f };

        static float Cost()
        {
            Points();
            float c = 0f;
            const float mm = 1000f;
            foreach (var kv in _pts)
            {
                float pen = 0f, over = 0f;
                foreach (var p in kv.Value)
                {
                    float d = Sdf(p) * mm;
                    if (d < -0.5f) pen += (d + 0.5f) * (d + 0.5f);
                    // 画面の上に出た所（縁から 4 mm より内側）。親指は縁に添うので 8 mm まで
                    float inside = (_half.x - Mathf.Abs(p.x)) * mm;
                    if (p.z > _half.z && Mathf.Abs(p.y) < _half.y && kv.Key != 0) over += Mathf.Max(0f, inside - (kv.Key / 10 == 1 ? 8f : 3.5f));
                }
                c += 14f * pen / kv.Value.Count + 1.5f * over / kv.Value.Count;
            }
            float Sq(float x) => x * x;
            // 触れる所：手のひら・指の付け根・第 2 関節・指先・親指
            c += 0.5f * Sq(MinD(0) * mm);
            for (int f = 2; f <= 5; f++)
            {
                c += 0.10f * Sq(MinD(f * 10 + 1) * mm) + 0.25f * Sq(MinD(f * 10 + 2) * mm) + 0.8f * Sq(MinD(f * 10 + 3) * mm);
                // 指先は右の縁の外側、画面と同じくらいの高さ
                var tip = Tip(f);
                c += 0.04f * Sq((tip.z - (_half.z - 0.001f)) * mm);
                c += 0.8f * Sq(Mathf.Max(0f, (_half.x + 0.004f - tip.x) * mm));
                c += 4f * Sq(Mathf.Max(0f, -MinD(f * 10 + 3) * mm - 0.8f)); // 指先が縁に食い込むのは 0.8 mm まで
            }
            c += 0.8f * Sq(MinD(13) * mm) + 0.2f * Sq(MinD(12) * mm);
            var th = Tip(1);
            c += 0.05f * (Sq((th.x + _half.x) * mm) + Sq((th.z - (_half.z + 0.006f)) * mm) + 0.3f * Sq((th.y - 0.015f) * mm));
            // 自然な曲がり：第 3 関節は第 2 関節の 0.6 倍ほど、隣の指と大きく違わない、指を開きすぎない
            var g = LabHuman.PhoneGrip;
            for (int f = 0; f < 4; f++)
            {
                c += 0.004f * Sq(g[f * 4 + 2] - 0.6f * g[f * 4 + 1]) + 25f * Sq(g[f * 4 + 3] - Spread0[f]);
                if (f == 0) continue;
                for (int j = 0; j < 3; j++) c += 0.006f * Sq(g[f * 4 + j] - g[f * 4 - 4 + j]);
                c += 0.05f * Sq(Mathf.Max(0f, Mathf.Abs((Tip(f + 1) - Tip(f + 2)).magnitude * mm - 20f) - 3f)); // 隣の指先との間はおよそ 2 cm
            }
            for (int i = 16; i < 20; i++) c += 0.8f * Sq(g[i]);
            c += 0.01f * Sq(g[23] - 42f);
            c += 0.6f * Sq(Mathf.Max(0f, (Tip(2).y - (_half.y - 0.016f)) * mm)); // 人差し指がスマホの上の端より上に出ない
            return c;
        }

        static string Report()
        {
            var sb = new StringBuilder();
            foreach (var k in _pts.Keys.OrderBy(x => x)) sb.Append($"{k}:{MinD(k) * 1000f:0.0} ");
            for (int f = 1; f <= 5; f++) { var t = Tip(f) * 100f; sb.Append($"| tip{f} ({t.x:0.0},{t.y:0.0},{t.z:0.0}) "); }
            return sb.ToString();
        }
    }
}
