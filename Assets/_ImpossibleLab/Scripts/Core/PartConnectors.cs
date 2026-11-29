using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 部品どうしをつなぐ部品（見た目のみ）：どの部品にも触れていない部品のまとまりを、いちばん近い部品へ細い棒でつなぐ。
    /// ・車輪の軸：車輪の中心から、車輪の軸の向き（横）に本体の面まで。
    /// ・センサーの台座：小さい部品（センサー・照明・スピーカー）から近い面まで、短く細い柱。
    /// ・支柱：そのほか（頭上の覆いと本体など）。
    /// 関節で動く部品は、動くと棒が外れて見えるのでつながない。MaxGap より離れた部品は、意図して離したものとしてつながない。
    /// DNA には入れない（重さ・実験の計算に入らない）。
    /// </summary>
    public static class PartConnectors
    {
        public const float MaxGap = 0.5f;
        /// <summary>触れているとみなす隙間（LayoutFixer.Touch に丸めの誤差を足したもの）。</summary>
        const float TouchGap = LayoutFixer.Touch + 1e-4f;

        public enum Kind { Axle, Mount, Strut }

        public struct Link
        {
            public string From, To;
            public Kind Kind;
            /// <summary>棒の両端（発明の座標）。部品の中へ少し入れてある。</summary>
            public Vector3 A, B;
            public float Radius;
            public float Length => (B - A).magnitude;
        }

        static readonly HashSet<string> Small = new HashSet<string> { "sensor", "light", "speaker", "display", "vibrator", "camera" };

        public static List<Link> Plan(InventionDna dna)
        {
            var links = new List<Link>();
            if (dna?.Parts == null || dna.Parts.Count < 2) return links;
            var fixedParts = dna.Parts.Where(p => p.Joint == null).ToList();
            if (fixedParts.Count < 2) return links;
            float Vol(PartSpec p) { var h = LayoutFixer.Half(p); return h.x * h.y * h.z; }
            var main = fixedParts.Where(p => p.Type != "canopy").OrderByDescending(Vol).FirstOrDefault() ?? fixedParts[0];

            // 触れている部品のまとまり（関節で動く部品も、触れていればまとまりをつなぐ）
            var connected = Grow(dna.Parts, new HashSet<PartSpec> { main });
            for (int guard = 0; guard < dna.Parts.Count; guard++)
            {
                var rest = fixedParts.Where(p => !connected.Contains(p)).ToList();
                if (rest.Count == 0) break;
                // 離れたまとまりのうち、いちばん近いものからつなぐ
                float best = float.MaxValue; PartSpec ba = null, bb = null; ShapeDistance.Result hit = default;
                foreach (var a in rest)
                    foreach (var b in connected)
                    {
                        if (b.Joint != null || LayoutFixer.Gap(a, b) > MaxGap) continue;
                        var r = ShapeDistance.Between(a, b);
                        if (r.Distance < best) { best = r.Distance; ba = a; bb = b; hit = r; }
                    }
                if (ba == null || best > MaxGap) break;
                var group = Grow(dna.Parts, new HashSet<PartSpec> { ba });
                // 左右で一組の道具（靴・手袋など）のもう片方は、別の品物なのでつながない
                if (best > TouchGap && !IsMirroredItem(group, connected)) links.Add(Make(ba, bb, hit));
                foreach (var g in group) connected.Add(g);
            }
            return links;
        }

        static readonly HashSet<string> Housings = new HashSet<string> { "body", "container", "frame" };

        /// <summary>まとまりが本体を含み、その本体に左右反対の同じ本体があるか（左右で一組の道具のもう片方。付属の部品は片方だけでもよい）。</summary>
        static bool IsMirroredItem(HashSet<PartSpec> group, HashSet<PartSpec> others)
        {
            var housings = group.Where(p => Housings.Contains(p.Type)).ToList();
            if (housings.Count == 0 || housings.Any(p => Mathf.Abs(p.Position.x) <= 0.02f)) return false;
            foreach (var p in housings)
            {
                bool mirror = others.Any(q => q.Type == p.Type && Mathf.Abs(q.Position.x + p.Position.x) <= 0.03f
                    && Mathf.Abs(q.Position.y - p.Position.y) <= 0.03f && Mathf.Abs(q.Position.z - p.Position.z) <= 0.03f
                    && (q.Scale - p.Scale).magnitude <= 0.15f * p.Scale.magnitude + 1e-4f);
                if (!mirror) return false;
            }
            return true;
        }

        static HashSet<PartSpec> Grow(List<PartSpec> parts, HashSet<PartSpec> seed)
        {
            var set = new HashSet<PartSpec>(seed);
            var queue = new Queue<PartSpec>(seed);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var q in parts)
                    if (!set.Contains(q) && LayoutFixer.SurfaceGap(p, q) <= TouchGap) { set.Add(q); queue.Enqueue(q); }
            }
            return set;
        }

        static Link Make(PartSpec a, PartSpec b, ShapeDistance.Result r)
        {
            var ha = LayoutFixer.Half(a);
            float minA = Mathf.Min(ha.x, Mathf.Min(ha.y, ha.z));
            // 車輪：中心から軸の向き（x）に、本体のいちばん近い点の横まで。本体がその高さ・前後に無ければ支柱にする
            if (a.Type == "wheel" && a.ShapeOrDefault == "cylinder")
            {
                float wheelR = Mathf.Min(ha.y, ha.z);
                var to = new Vector3(r.OnB.x, a.Position.y, a.Position.z);
                if (Mathf.Abs(r.OnB.y - a.Position.y) <= wheelR && Mathf.Abs(r.OnB.z - a.Position.z) <= wheelR && Mathf.Abs(to.x - a.Position.x) > ha.x)
                {
                    float rad = Mathf.Clamp(wheelR * 0.18f, 0.004f, 0.02f);
                    var dir = (to - a.Position).normalized;
                    return new Link { From = a.Id, To = b.Id, Kind = Kind.Axle, A = a.Position, B = to + dir * Mathf.Min(0.01f, rad), Radius = rad };
                }
            }
            bool small = Small.Contains(a.Type);
            var d = r.OnB - r.OnA;
            var u = d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.down;
            float radius = small ? Mathf.Clamp(minA * 0.45f, 0.003f, 0.012f) : Mathf.Clamp(minA * 0.25f, 0.005f, 0.02f);
            // 両端を部品の中へ少し入れて、付け根にすき間を見せない
            float inset = Mathf.Min(radius * 1.5f, 0.01f);
            return new Link { From = a.Id, To = b.Id, Kind = small ? Kind.Mount : Kind.Strut, A = r.OnA - u * inset, B = r.OnB + u * inset, Radius = radius };
        }
    }
}
