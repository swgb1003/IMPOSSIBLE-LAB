using System.Collections.Generic;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 部品キット（Blender 制作の FBX、DECISIONS D-26・D-27）から部品の見た目を引く。
    /// 名前は KIT_[部品タイプ]_[形]（無ければ KIT_any_[形]）。KIT_…__ACC は機能の色で塗る飾り、それ以外の __X は FBX のマテリアルのまま。
    /// キットに無い組み合わせは null（従来の基本形状で表示）。
    /// </summary>
    public static class PartKitLibrary
    {
        /// <summary>
        /// 飾り。IsAccent（名前が __ACC）は機能の色で塗る。Uniform（名前の終わりが _U）は、部品がどんな比率に伸びても形を保つ細部
        /// （留め具・銘板・端子など。ProductLook.Uniform）。
        /// </summary>
        public sealed class Extra { public string Name; public Mesh Mesh; public Material Material; public bool IsAccent; public bool Uniform; }

        public sealed class Entry
        {
            /// <summary>KIT_[部品タイプ]_[形]。</summary>
            public string Key;
            public Mesh Mesh;
            /// <summary>FBX での本体の素材（KitFit.Own の形だけが使う）。</summary>
            public Material Material;
            /// <summary>CAD で作った形の、大きさの合わせ方（D-103）。それ以前の形は null（ProductLook.Fits の決まりを使う）。</summary>
            public Core.KitFit Fit;
            public readonly List<Extra> Extras = new List<Extra>();
            public bool HasAccent => Extras.Exists(x => x.IsAccent);
        }

        static LabAssets _for;
        static Dictionary<string, Entry> _entries;

        /// <summary>
        /// 部品のメッシュ：その品番だけの形（KIT_&lt;type&gt;_&lt;shape&gt;@&lt;品番の頭&gt;。同じ種類の中で形がはっきり違う品番）→ 品番の見た目（KIT_&lt;type&gt;_&lt;shape&gt;-&lt;variant&gt;）→ 種類の見た目（KIT_&lt;type&gt;_&lt;shape&gt;）→ 形だけの見た目（KIT_any_&lt;shape&gt;）の順に探す。
        /// </summary>
        public static Entry Find(LabAssets assets, string type, string shape, string variant = null, string modelId = null)
        {
            var all = Load(assets);
            if (all == null) return null;
            if (!string.IsNullOrEmpty(modelId))
            {
                string head = $"KIT_{type}_{shape}@", look = $"KIT_{type}_{shape}-{variant}@";
                foreach (var kv in all)
                {
                    int at = kv.Key.IndexOf('@') + 1;
                    if (at > 0 && string.CompareOrdinal(kv.Key, at, modelId, 0, kv.Key.Length - at) == 0
                        && (at == head.Length && kv.Key.StartsWith(head, System.StringComparison.Ordinal) || at == look.Length && kv.Key.StartsWith(look, System.StringComparison.Ordinal))) return kv.Value;
                }
            }
            if (!string.IsNullOrEmpty(variant) && all.TryGetValue($"KIT_{type}_{shape}-{variant}", out var v)) return v;
            return all.TryGetValue($"KIT_{type}_{shape}", out var e) ? e : all.TryGetValue($"KIT_any_{shape}", out e) ? e : null;
        }

        /// <summary>キットにある見た目の名前（確かめ用）。</summary>
        public static IEnumerable<string> Keys(LabAssets assets) => (IEnumerable<string>)Load(assets)?.Keys ?? new string[0];

        static Dictionary<string, Entry> Load(LabAssets assets)
        {
            if (assets == null || assets.PartKit == null) return null;
            if (_for == assets && _entries != null) return _entries;
            _for = assets;
            _entries = new Dictionary<string, Entry>();
            var extras = new List<(string key, Extra x)>();
            foreach (var mf in assets.PartKit.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.gameObject.name;
                if (!n.StartsWith("KIT_") || mf.sharedMesh == null) continue;
                if (Quaternion.Angle(mf.transform.localRotation, Quaternion.identity) > 0.1f || (mf.transform.localScale - Vector3.one).sqrMagnitude > 1e-4f)
                    Debug.LogWarning($"[ILAB] PartKit {n}: 回転・拡大が残っています（{mf.transform.localEulerAngles} / {mf.transform.localScale}）。取り込み設定を確認してください");
                int sep = n.IndexOf("__", System.StringComparison.Ordinal);
                var r = mf.GetComponent<MeshRenderer>();
                if (sep < 0) { var main = Get(n); main.Mesh = mf.sharedMesh; main.Material = r != null ? r.sharedMaterial : null; continue; }
                extras.Add((n.Substring(0, sep), new Extra { Name = n.Substring(sep + 2), Mesh = mf.sharedMesh, Material = r != null ? r.sharedMaterial : null, IsAccent = n.EndsWith("__ACC") || n.EndsWith("__ACC_U"), Uniform = n.EndsWith("_U") }));
            }
            foreach (var (key, x) in extras) Get(key).Extras.Add(x);
            // 本体のメッシュが無いものは使わない
            var drop = new List<string>();
            foreach (var kv in _entries) if (kv.Value.Mesh == null) drop.Add(kv.Key);
            foreach (var k in drop) _entries.Remove(k);
            foreach (var kv in _entries) if (kv.Key.StartsWith("KIT_canopy_", System.StringComparison.Ordinal)) kv.Value.Mesh = InsideFirst(kv.Value.Mesh, kv.Key == "KIT_canopy_skirt");
            var fit = Resources.Load<TextAsset>(Core.KitFit.ResourcePath);
            if (fit != null)
                foreach (var kv in Core.KitFit.Parse(fit.text))
                    if (_entries.TryGetValue(kv.Key, out var e)) e.Fit = kv.Value;
            return _entries;
        }

        /// <summary>透ける布は、下を向いた面（内側）→ 上を向いた面（外側）の順に描く。逆だと、横から見たときに向こう側の内面が手前の布の上に出る。</summary>
        static Mesh InsideFirst(Mesh src, bool around)
        {
            if (src == null || !src.isReadable) return src;
            var v = src.vertices; var t = src.triangles;
            var inside = new List<int>(t.Length); var outside = new List<int>(t.Length);
            for (int i = 0; i < t.Length; i += 3)
            {
                var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                var c = v[t[i]] + v[t[i + 1]] + v[t[i + 2]]; // 縁から下がる覆いは、軸を向いた面が内側
                var into = (around ? n.x * c.x + n.z * c.z : n.y) < 0f ? inside : outside;
                into.Add(t[i]); into.Add(t[i + 1]); into.Add(t[i + 2]);
            }
            inside.AddRange(outside);
            var m = Object.Instantiate(src);
            m.name = src.name;
            m.triangles = inside.ToArray();
            return m;
        }

        static Entry Get(string key)
        {
            if (!_entries.TryGetValue(key, out var e)) _entries[key] = e = new Entry { Key = key };
            return e;
        }
    }
}
