using System.Collections.Generic;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 部品の形どうしの距離（GJK）。部品を見た目に近い凸の形（箱・楕円体・楕円の円柱・カプセル・半楕円体のドーム・円すい台）として、
    /// いちばん近い 2 点と距離を出す。重なっていれば距離 0。
    /// 輪は外側を包む円柱、細い骨組みは箱として扱う。部品は回さない（車輪の円柱だけ横倒し）。
    /// </summary>
    public static class ShapeDistance
    {
        public struct Result
        {
            public float Distance;
            /// <summary>a・b の上のいちばん近い点（発明の座標）。重なっているときは意味を持たない。</summary>
            public Vector3 OnA, OnB;
            public bool Overlap => Distance <= 0f;
        }

        /// <summary>形の中心からの支え点（d の向きにいちばん遠い点）。</summary>
        public static Vector3 Support(PartSpec p, Vector3 d)
        {
            var s = new Vector3(Mathf.Abs(p.Scale.x), Mathf.Abs(p.Scale.y), Mathf.Abs(p.Scale.z));
            Vector3 local;
            switch (p.ShapeOrDefault)
            {
                case "sphere":
                    local = Ellipsoid(s * 0.5f, d); break;
                case "capsule":
                {
                    // Unity のカプセル（高さ 2・半径 0.5）を (x, y/2, z) に伸ばした形 = 長さ y/2 の線分 ＋ 半径 (x/2, y/4, z/2) の楕円体
                    var r = new Vector3(s.x * 0.5f, s.y * 0.25f, s.z * 0.5f);
                    local = Ellipsoid(r, d) + new Vector3(0f, (d.y >= 0f ? 1f : -1f) * s.y * 0.25f, 0f);
                    break;
                }
                case "cylinder":
                    // 車輪・ローラーは横倒し：軸が x、長さは scale.y、断面の半径は (y: scale.x/2, z: scale.z/2)
                    local = LayoutFixer.Sideways(p)
                        ? Cylinder(0, s.y * 0.5f, s.x * 0.5f, s.z * 0.5f, d)
                        : Cylinder(1, s.y * 0.5f, s.x * 0.5f, s.z * 0.5f, d);
                    break;
                case "ring":
                    local = Cylinder(1, FormMesher.RingTube(s) * 0.5f, s.x * 0.5f, s.z * 0.5f, d); break;
                case "dome":
                {
                    // 底（-y/2）から上へ高さ y の半楕円体
                    var r = new Vector3(s.x * 0.5f, s.y, s.z * 0.5f);
                    var baseC = new Vector3(0f, -s.y * 0.5f, 0f);
                    local = d.y > 0f ? baseC + Ellipsoid(r, d) : baseC + Disk(s.x * 0.5f, s.z * 0.5f, d);
                    break;
                }
                case "cone":
                {
                    var lo = new Vector3(0f, -s.y * 0.5f, 0f) + Disk(s.x * 0.5f, s.z * 0.5f, d);
                    var hi = new Vector3(0f, s.y * 0.5f, 0f) + Disk(s.x * 0.5f * FormMesher.ConeTop, s.z * 0.5f * FormMesher.ConeTop, d);
                    local = Vector3.Dot(lo, d) >= Vector3.Dot(hi, d) ? lo : hi;
                    break;
                }
                default:
                {
                    var h = s * 0.5f;
                    local = new Vector3(d.x >= 0f ? h.x : -h.x, d.y >= 0f ? h.y : -h.y, d.z >= 0f ? h.z : -h.z);
                    break;
                }
            }
            return p.Position + local;
        }

        static Vector3 Ellipsoid(Vector3 r, Vector3 d)
        {
            var rd = Vector3.Scale(r, d);
            float n = rd.magnitude;
            return n < 1e-12f ? Vector3.zero : Vector3.Scale(r, rd) / n;
        }

        /// <summary>xz 面の楕円の板の支え点。</summary>
        static Vector3 Disk(float rx, float rz, Vector3 d)
        {
            float x = rx * d.x, z = rz * d.z, n = Mathf.Sqrt(x * x + z * z);
            return n < 1e-12f ? Vector3.zero : new Vector3(rx * x / n, 0f, rz * z / n);
        }

        /// <summary>軸 axis（0=x・1=y）の楕円の円柱。断面の半径はほかの2軸（x 軸なら y・z、y 軸なら x・z）。</summary>
        static Vector3 Cylinder(int axis, float half, float r1, float r2, Vector3 d)
        {
            if (axis == 1)
                return Disk(r1, r2, d) + new Vector3(0f, d.y >= 0f ? half : -half, 0f);
            float y = r1 * d.y, z = r2 * d.z, n = Mathf.Sqrt(y * y + z * z);
            var disk = n < 1e-12f ? Vector3.zero : new Vector3(0f, r1 * y / n, r2 * z / n);
            return disk + new Vector3(d.x >= 0f ? half : -half, 0f, 0f);
        }

        struct Vert { public Vector3 W, A, B; }

        /// <summary>a と b の形のいちばん近い点と距離。</summary>
        public static Result Between(PartSpec a, PartSpec b)
        {
            var simplex = new List<Vert>(4);
            var dir = b.Position - a.Position;
            if (dir.sqrMagnitude < 1e-12f) dir = Vector3.right;
            var first = Make(a, b, -dir);
            simplex.Add(first);
            Vector3 v = first.W;
            var lam = new float[] { 1f };
            for (int iter = 0; iter < 64; iter++)
            {
                float vv = v.sqrMagnitude;
                if (vv < 1e-12f) return new Result { Distance = 0f };
                var w = Make(a, b, -v);
                // 近づかなくなったら終わり（相対の許容誤差）
                if (vv - Vector3.Dot(v, w.W) <= 1e-7f * vv + 1e-12f) break;
                bool dup = false;
                foreach (var s in simplex) if ((s.W - w.W).sqrMagnitude < 1e-14f) { dup = true; break; }
                if (dup) break;
                simplex.Add(w);
                if (!Closest(simplex, out v, out lam)) return new Result { Distance = 0f };
                if (simplex.Count == 4) return new Result { Distance = 0f };
            }
            Vector3 pa = Vector3.zero, pb = Vector3.zero;
            for (int i = 0; i < simplex.Count; i++) { pa += lam[i] * simplex[i].A; pb += lam[i] * simplex[i].B; }
            return new Result { Distance = v.magnitude, OnA = pa, OnB = pb };
        }

        static Vert Make(PartSpec a, PartSpec b, Vector3 d)
        {
            var sa = Support(a, d);
            var sb = Support(b, -d);
            return new Vert { W = sa - sb, A = sa, B = sb };
        }

        /// <summary>
        /// 単体（点・線分・三角形・四面体）の中で原点にいちばん近い点。使った頂点だけに単体を縮め、その重みを返す。
        /// 原点が四面体の中にあれば false（重なり）。部分集合を全部調べる（4 点まで）。
        /// </summary>
        static bool Closest(List<Vert> s, out Vector3 v, out float[] lam)
        {
            int n = s.Count;
            float best = float.MaxValue; int bestMask = 0; float[] bestLam = null; Vector3 bestV = Vector3.zero;
            for (int mask = 1; mask < (1 << n); mask++)
            {
                var idx = new List<int>();
                for (int i = 0; i < n; i++) if ((mask & (1 << i)) != 0) idx.Add(i);
                if (!Affine(s, idx, out var l, out var p)) continue;
                bool inside = true;
                foreach (var x in l) if (x < -1e-6f) { inside = false; break; }
                if (!inside) continue;
                float dd = p.sqrMagnitude;
                if (dd < best - 1e-14f || (Mathf.Abs(dd - best) <= 1e-14f && idx.Count < CountBits(bestMask)))
                {
                    best = dd; bestMask = mask; bestLam = l; bestV = p;
                }
            }
            if (bestLam == null) { var last = s[n - 1]; s.Clear(); s.Add(last); v = last.W; lam = new[] { 1f }; return true; }
            if (CountBits(bestMask) == 4) { v = Vector3.zero; lam = bestLam; return false; }
            var keep = new List<Vert>(); var kl = new List<float>(); int j = 0;
            for (int i = 0; i < n; i++) if ((bestMask & (1 << i)) != 0) { keep.Add(s[i]); kl.Add(bestLam[j++]); }
            s.Clear(); s.AddRange(keep);
            v = bestV; lam = kl.ToArray();
            return true;
        }

        static int CountBits(int m) { int c = 0; while (m != 0) { c += m & 1; m >>= 1; } return c; }

        /// <summary>点の集まりの張る平面（直線・点）の上で原点にいちばん近い点と重み（重みの和は 1）。</summary>
        static bool Affine(List<Vert> s, List<int> idx, out float[] l, out Vector3 p)
        {
            int k = idx.Count;
            l = new float[k]; p = Vector3.zero;
            if (k == 1) { l[0] = 1f; p = s[idx[0]].W; return true; }
            var p0 = s[idx[0]].W;
            int m = k - 1;
            var e = new Vector3[m];
            for (int i = 0; i < m; i++) e[i] = s[idx[i + 1]].W - p0;
            // (E^T E) t = -E^T p0
            var A = new double[m, m]; var rhs = new double[m];
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < m; j++) A[i, j] = Vector3.Dot(e[i], e[j]);
                rhs[i] = -Vector3.Dot(e[i], p0);
            }
            if (!Solve(A, rhs, m)) return false;
            double sum = 0;
            for (int i = 0; i < m; i++) { l[i + 1] = (float)rhs[i]; sum += rhs[i]; }
            l[0] = (float)(1 - sum);
            p = p0;
            for (int i = 0; i < m; i++) p += (float)rhs[i] * e[i];
            if (k == 4)
            {
                // 四面体は張る空間が 3 次元なので、原点そのものが重みの解（中にあるかは重みの符号で決まる）
                p = Vector3.zero;
            }
            return true;
        }

        static bool Solve(double[,] A, double[] b, int n)
        {
            for (int c = 0; c < n; c++)
            {
                int piv = c; double max = System.Math.Abs(A[c, c]);
                for (int r = c + 1; r < n; r++) if (System.Math.Abs(A[r, c]) > max) { max = System.Math.Abs(A[r, c]); piv = r; }
                if (max < 1e-18) return false;
                if (piv != c)
                {
                    for (int j = 0; j < n; j++) { var t = A[c, j]; A[c, j] = A[piv, j]; A[piv, j] = t; }
                    var tb = b[c]; b[c] = b[piv]; b[piv] = tb;
                }
                for (int r = c + 1; r < n; r++)
                {
                    double f = A[r, c] / A[c, c];
                    for (int j = c; j < n; j++) A[r, j] -= f * A[c, j];
                    b[r] -= f * b[c];
                }
            }
            for (int r = n - 1; r >= 0; r--)
            {
                double acc = b[r];
                for (int j = r + 1; j < n; j++) acc -= A[r, j] * b[j];
                b[r] = acc / A[r, r];
            }
            return true;
        }
    }
}
