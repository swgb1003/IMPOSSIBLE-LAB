using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 頭上追従（follow_head）の2つの形（2026-11-28、D-60）。
    /// 浮かぶ形：頭の上に浮いてついていく（飛ぶ電力・風で流される・体に触れない）。取り付け位置は空中（air）。
    /// 頭に付ける形：バンドや帽子を頭に載せ、支柱で覆いを支える（飛ばない・流されない・頭に重さと風の力がかかる）。取り付け位置は頭（head）。
    /// AI に形を決めさせ、実験の計算・実験場での表示・説明をその形にそろえる。
    /// </summary>
    public static class HeadForm
    {
        public static bool HasFollowHead(InventionDna dna) => dna != null && dna.FindBehavior("follow_head") != null;

        /// <summary>
        /// 頭に付ける形か。取り付け位置が空中なら浮かぶ形。頭（または未指定）のときは、体に付ける部品（ベルト・取り付け具）か
        /// 覆いを支える部品（接続部）があり、推進ユニットが無ければ頭に付ける形（前の版の見本は取り付け位置が頭のまま浮かぶ形のため）。
        /// </summary>
        public static bool Worn(InventionDna dna)
        {
            if (!HasFollowHead(dna) || dna.Mount == "air") return false;
            if (dna.Mount != null && dna.Mount != "" && dna.Mount != "head") return false;
            bool support = dna.Parts.Any(p => p.Type == "strap" || p.Type == "connector");
            bool thrust = dna.Parts.Any(p => p.Type == "thruster");
            return support && !thrust;
        }

        public static bool Floats(InventionDna dna) => HasFollowHead(dna) && !Worn(dna);

        /// <summary>覆いの部品：雨よけ・日よけの対象、なければ頭上追従の対象、なければ最初のキャノピー。</summary>
        public static PartSpec Canopy(InventionDna dna)
        {
            if (dna == null) return null;
            foreach (var t in new[] { "rain_shield", "sun_shade" })
            {
                var b = dna.FindBehavior(t);
                var p = b != null ? dna.Parts.FirstOrDefault(x => x.Id == b.TargetPart) : null;
                if (p != null) return p;
            }
            var f = dna.FindBehavior("follow_head");
            return dna.Parts.FirstOrDefault(x => f != null && x.Id == f.TargetPart && x.Type == "canopy")
                ?? dna.Parts.FirstOrDefault(x => x.Type == "canopy")
                ?? dna.Parts.FirstOrDefault(x => f != null && x.Id == f.TargetPart);
        }

        static float Bottom(PartSpec p) => p.Position.y - Mathf.Abs(p.Scale.y) * 0.5f;
        static float Top(PartSpec p) => p.Position.y + Mathf.Abs(p.Scale.y) * 0.5f;

        /// <summary>頭に触れる高さ（設計の座標）：本体の下端。本体が無ければ、ベルト・取り付け具を除いた一番下の部品の下端。</summary>
        public static float ContactY(InventionDna dna)
        {
            var body = dna.Parts.FirstOrDefault(p => p.Type == "body");
            if (body != null) return Bottom(body);
            var rest = dna.Parts.Where(p => p.Type != "strap").ToList();
            return rest.Count > 0 ? rest.Min(Bottom) : 0f;
        }

        /// <summary>頭に付ける形で、頭のてっぺんから覆いの下面までの高さ（m）。</summary>
        public static float CanopyHeight(InventionDna dna)
        {
            var c = Canopy(dna);
            if (c == null) return dna.GetParameter("follow_head", "heightOffset", 0.35f);
            return Mathf.Max(0.05f, Bottom(c) - ContactY(dna));
        }

        /// <summary>
        /// 頭に付ける形で頭上からの高さを変えたとき、形も合わせる：覆いとそれより上の部品を動かし、覆いを支える接続部を伸び縮みさせる。
        /// 浮かぶ形では何もしない（高さは浮く位置で決まる）。
        /// </summary>
        public static void ShiftCanopy(InventionDna dna, float delta)
        {
            if (!Worn(dna) || Mathf.Abs(delta) < 1e-5f) return;
            var c = Canopy(dna);
            if (c == null) return;
            float cb = Bottom(c);
            const float Eps = 0.03f;
            foreach (var p in dna.Parts)
            {
                if (p == c || Bottom(p) >= cb - 0.005f)
                {
                    p.Position += Vector3.up * delta; // 覆いと、その上に載る部品
                }
                else if (p.Type == "connector" && Top(p) >= cb - Eps && Top(p) <= cb + Eps + Mathf.Abs(p.Scale.y))
                {
                    // 覆いを支える支柱：下端はそのまま、上端を覆いに合わせる
                    float bottom = Bottom(p);
                    float h = Mathf.Max(0.01f, Mathf.Abs(p.Scale.y) + delta);
                    p.Scale = new Vector3(p.Scale.x, h, p.Scale.z);
                    p.Position = new Vector3(p.Position.x, bottom + h * 0.5f, p.Position.z);
                }
            }
        }

        /// <summary>
        /// AI の設計を形にそろえる：浮かぶ形（取り付け位置が空中）に付いた、体に付けるベルト・取り付け具を外す。外した数を返す。
        /// 機能の対象になっている部品は外さない。
        /// </summary>
        public static int FixParts(InventionDna dna)
        {
            if (!HasFollowHead(dna) || dna.Mount != "air") return 0;
            var targets = new System.Collections.Generic.HashSet<string>(dna.Behaviors.Select(b => b.TargetPart).Where(t => !string.IsNullOrEmpty(t)));
            int n = dna.Parts.RemoveAll(p => p.Type == "strap" && !targets.Contains(p.Id));
            if (n > 0) foreach (var p in dna.Parts) if (p.Joint != null && dna.FindPart(p.Joint.Parent) == null) p.Joint = null;
            return n;
        }

        /// <summary>頭に付ける形の、頭上からの高さの値を形に合わせる（読み込みのとき）。</summary>
        public static void SyncHeight(InventionDna dna)
        {
            if (!Worn(dna)) return;
            var b = dna.FindBehavior("follow_head");
            var info = LabCatalog.Behavior("follow_head")?.Param("heightOffset");
            if (b == null || info == null) return;
            b.Parameters["heightOffset"] = Mathf.Clamp(CanopyHeight(dna), info.Min, info.Max);
        }
    }
}
