using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// CAD で作った部品キット（ArtSource/cad/part_kit、docs/DECISIONS.md D-103）を DNA の大きさに合わせる変形（見た目のみ。寸法は DNA のまま）。
    /// キットは決まった実寸（Design）で設計してあり、軸・ねじ穴・レンズなどは設計の比率のまま拡大縮小する。
    /// 大きさの比率が違う部品では、設計で決めた「伸ばしてよい範囲」（缶の胴・レールの真ん中など）だけを伸ばして外形を合わせるので、丸い所は丸いまま残る。
    /// 範囲の無い向きは、これまでどおり全体を伸ばす。
    /// </summary>
    public sealed class KitFit
    {
        public const string ResourcePath = "ImpossibleLabCatalog/part_kit_fit";

        /// <summary>設計の大きさ（m。Unity の X・Y・Z。円柱も高さそのもの）。</summary>
        public Vector3 Design = Vector3.one;
        /// <summary>伸ばしてよい範囲（m、部品の中心が原点）。Has が偽の向きは範囲が無い。</summary>
        public Vector3 Lo, Hi;
        public readonly bool[] Has = new bool[3];
        /// <summary>形の比率を決める向き（薄い板は面の向きだけで決める）。</summary>
        public readonly bool[] Uses = { true, true, true };
        /// <summary>本体も FBX の素材で描く（基板・電池の袋・太陽電池の枠など、部品の素材の色で塗ると別の物に見えるもの）。</summary>
        public bool Own;

        /// <summary>伸ばす範囲が1つも無いキットは、変形せずそのまま拡大縮小する。</summary>
        public bool Any => Has[0] || Has[1] || Has[2];

        /// <summary>ファイル（ArtSource/cad/part_kit/to_fbx.py が書く）を読む。</summary>
        public static Dictionary<string, KitFit> Parse(string json)
        {
            var all = new Dictionary<string, KitFit>();
            foreach (var p in JObject.Parse(json).Properties())
            {
                var o = (JObject)p.Value;
                var d = (JArray)o["d"];
                var f = new KitFit { Design = new Vector3((float)d[0], (float)d[1], (float)d[2]) * 0.001f };
                f.Own = (bool?)o["own"] ?? false;
                string u = (string)o["u"] ?? "xyz";
                for (int i = 0; i < 3; i++)
                {
                    string axis = "xyz".Substring(i, 1);
                    f.Uses[i] = u.Contains(axis);
                    if (!(o[axis] is JArray r)) continue;
                    f.Has[i] = true; f.Lo[i] = (float)r[0] * 0.001f; f.Hi[i] = (float)r[1] * 0.001f;
                }
                all[p.Name] = f;
            }
            return all;
        }

        /// <summary>
        /// 頂点・法線・接線を変換する。scale は部品の Transform の大きさ、tall は高さ 2 を基準にする形（円柱・カプセル）。
        /// 返す座標は Transform の scale を掛ける前のもの（Unity が法線に scale の逆数を掛けるので、法線もその前の向きで返す）。
        /// 形の比率が設計と同じなら何もせず false。
        /// </summary>
        public bool Apply(Vector3[] verts, Vector3[] normals, Vector4[] tangents, Vector3 scale, bool tall)
        {
            var axes = new Axis[3];
            float s = float.MaxValue;
            var target = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y) * (tall ? 2f : 1f), Mathf.Abs(scale.z));
            for (int i = 0; i < 3; i++) target[i] = Mathf.Max(1e-5f, target[i]);
            for (int i = 0; i < 3; i++) if (Uses[i]) s = Mathf.Min(s, target[i] / Design[i]);
            if (s == float.MaxValue) s = Mathf.Min(target.x / Design.x, Mathf.Min(target.y / Design.y, target.z / Design.z));
            bool any = false;
            for (int i = 0; i < 3; i++)
            {
                axes[i] = new Axis(Has[i], i == 1 && tall ? 1f : 0.5f, Design[i], target[i], Lo[i], Hi[i], s);
                any |= axes[i].Changes;
            }
            if (!any) return false;
            for (int k = 0; k < verts.Length; k++)
            {
                var v = verts[k]; var slope = Vector3.one;
                for (int i = 0; i < 3; i++) { v[i] = axes[i].Map(v[i], out float g); slope[i] = g; }
                verts[k] = v;
                if (normals != null && k < normals.Length)
                {
                    var n = new Vector3(normals[k].x / slope.x, normals[k].y / slope.y, normals[k].z / slope.z);
                    if (n.sqrMagnitude > 1e-20f) normals[k] = n.normalized;
                }
                if (tangents != null && k < tangents.Length)
                {
                    var t = new Vector3(tangents[k].x * slope.x, tangents[k].y * slope.y, tangents[k].z * slope.z);
                    if (t.sqrMagnitude > 1e-20f) { t.Normalize(); tangents[k] = new Vector4(t.x, t.y, t.z, tangents[k].w); }
                }
            }
            return true;
        }

        /// <summary>1つの向きの変換：範囲の外は比率 s のまま両端に寄せ、範囲の中を残りの長さに合わせて伸ばす。</summary>
        readonly struct Axis
        {
            public readonly bool Changes;
            readonly float _unit, _design, _target, _lo, _hi, _s, _mid;

            public Axis(bool has, float unitHalf, float design, float target, float lo, float hi, float s)
            {
                _unit = 2f * unitHalf; _design = design; _target = target; _lo = lo; _hi = hi;
                float rigid = design - (hi - lo);
                // 比率を決めない向きがとても短いときは、両端の部分も縮めて収める
                _s = has && rigid > 0f ? Mathf.Min(s, 0.96f * target / rigid) : s;
                _mid = has && hi > lo ? (target - _s * rigid) / (hi - lo) : _s;
                Changes = has && Mathf.Abs(target / design - s) > 0.002f * s;
            }

            /// <summary>キットの単位の座標を変換する。slope は変換の傾き（法線を直すのに使う）。</summary>
            public float Map(float u, out float slope)
            {
                slope = 1f;
                if (!Changes) return u;
                float p = u / _unit * _design, q;
                bool inside = p > _lo && p < _hi;
                if (p <= _lo) q = -0.5f * _target + _s * (p + 0.5f * _design);
                else if (p >= _hi) q = 0.5f * _target - _s * (0.5f * _design - p);
                else q = -0.5f * _target + _s * (_lo + 0.5f * _design) + _mid * (p - _lo);
                slope = (inside ? _mid : _s) * _design / _target;
                return q / _target * _unit;
            }
        }
    }
}
