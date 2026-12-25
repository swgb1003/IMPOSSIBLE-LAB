using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 傘の中棒と受け骨の置き方（見た目のみ。DNA・重さ・実験には入れない）。
    /// 覆いは見た目だけ中央が盛り上がったドームなので（FormMesher.Dome、KIT_canopy_dome）、下の本体とのあいだに空きができる。
    /// 真ん中にある部品の上から、傘の頂点の金具まで中棒を伸ばしてつなぐ。
    /// </summary>
    public static class CanopyMast
    {
        // 傘布のキット（ArtSource/cad/part_kit/designs/h_body.py の KIT_canopy_dome・KIT_canopy_mast。高さ 200・直径 1000）の中の高さと半径の割合
        const float HubY = 52f / 200f, RunnerY = -46f / 200f, RibY = 38f / 200f, HemY = -60f / 200f, RibR = 250f / 1000f, RunnerR = 31f / 1000f;
        /// <summary>台座の直径 ÷ 中棒の直径、中棒の太さ（m。直径 1.2 m の傘）。</summary>
        const float FlangeRatio = 110f / 18f, Pole = 0.018f;

        public struct Plan
        {
            public string Canopy;
            /// <summary>受け骨（布と同じ大きさで置く）を付けるか。</summary>
            public bool Struts;
            /// <summary>中棒の下と上（発明の座標）。同じなら中棒は要らない。</summary>
            public Vector3 Bottom, Top;
            /// <summary>中棒の直径（m）。</summary>
            public float Diameter;
            /// <summary>下が細い柱なので、台座ではなく継ぎ足しの形にする。</summary>
            public bool Rod;
            public bool HasPole => Top.y - Bottom.y > 0.01f;
        }

        /// <summary>傘の頂点側の高さ：キットの中の高さの割合（−0.5〜0.5）→ 発明の座標。</summary>
        static float Level(PartSpec c, float radius, float at)
        {
            if (c.ShapeOrDefault != "cylinder") return c.Position.y + at * Mathf.Abs(c.Scale.y);
            float h = FormMesher.DomeHeight(radius);
            return c.Position.y + h * 0.5f + at * (h + Mathf.Abs(c.Scale.y));
        }

        static bool IsUmbrella(PartSpec p) => p.Joint == null && LooksDome(p);

        /// <summary>傘布（8枚の布のドーム）で描く覆い。薄い円柱・ドームと、平たい球・カプセル。</summary>
        public static bool LooksDome(PartSpec p) => p != null && p.Type == "canopy" && (FormMesher.IsDomeCanopy(p) || p.ShapeOrDefault == "dome"
            || (p.ShapeOrDefault == "sphere" || p.ShapeOrDefault == "capsule") && Mathf.Abs(p.Scale.y) < 0.4f * Mathf.Min(Mathf.Abs(p.Scale.x), Mathf.Abs(p.Scale.z)));

        /// <summary>傘の縁の下の面の高さ（部品の中心から。横の覆いはここから下がる）。</summary>
        public static float Hem(PartSpec c, float radius) => Level(c, radius, HemY) - c.Position.y;

        static float Radius(InventionDna dna, PartSpec c)
        {
            var b = dna.FindBehavior("rain_shield");
            if (b != null && b.TargetPart == c.Id) return dna.GetParameter("rain_shield", "radius", Mathf.Abs(c.Scale.x) * 0.5f);
            return Mathf.Max(Mathf.Abs(c.Scale.x), Mathf.Abs(c.Scale.z)) * 0.5f;
        }

        public static List<Plan> Plans(InventionDna dna)
        {
            var list = new List<Plan>();
            if (dna?.Parts == null) return list;
            foreach (var c in dna.Parts.Where(IsUmbrella))
            {
                float r = Radius(dna, c);
                if (r < 0.1f) continue;
                float hub = Level(c, r, HubY), low = Level(c, r, RunnerY), rib = Level(c, r, RibY);
                float edge = c.ShapeOrDefault != "cylinder" ? c.Position.y - Mathf.Abs(c.Scale.y) * 0.5f : c.Position.y;
                // 傘の骨の部品があれば、それが布を支えている
                if (dna.Parts.Any(p => p.Type == "umbrella_frame" && Flat(p, c) < 0.1f * r && Mathf.Abs(Top(p) - hub) < 0.15f)) continue;

                // 真ん中の線の下にあって、いちばん高い部品。頂点まで届いている部品があれば、中棒は要らない
                PartSpec on = null; float top = float.MinValue; bool through = false;
                foreach (var p in dna.Parts)
                {
                    if (p == c || p.Joint != null || p.Type == "canopy") continue;
                    var h = LayoutFixer.Half(p);
                    if (Mathf.Abs(p.Position.x - c.Position.x) > h.x + 0.005f || Mathf.Abs(p.Position.z - c.Position.z) > h.z + 0.005f) continue;
                    float t = p.Position.y + h.y, b = p.Position.y - h.y;
                    if (b > hub) continue;
                    if (t >= hub - 0.012f) { through = true; continue; }
                    if (t > top) { top = t; on = p; }
                }
                if (!through && (on == null || edge - top > PartConnectors.MaxGap)) continue; // 支える部品が真ん中に無い

                var plan = new Plan { Canopy = c.Id, Struts = true };
                if (!through)
                {
                    var h = LayoutFixer.Half(on);
                    float wide = 2f * Mathf.Min(h.x, h.z);
                    plan.Diameter = Mathf.Clamp(Pole * r / 0.6f, 0.008f, 0.022f);
                    plan.Rod = wide < plan.Diameter * FlangeRatio * 0.5f && !(on.ShapeOrDefault == "box" && Mathf.Max(h.x, h.z) > 0.15f);
                    if (plan.Rod) plan.Diameter = Mathf.Clamp(wide * 0.86f, 0.006f, 0.03f);
                    plan.Bottom = new Vector3(c.Position.x, top - (plan.Rod ? 0.012f : 0.002f), c.Position.z);
                    plan.Top = new Vector3(c.Position.x, hub, c.Position.z);
                }
                // 受け骨の通り道（中棒の輪から、布の中骨の途中まで）に部品があれば付けない
                foreach (var p in dna.Parts)
                {
                    if (p == c || !plan.Struts) continue;
                    var h = LayoutFixer.Half(p);
                    float t = p.Position.y + h.y;
                    if (p.Type == "canopy") { if (IsUmbrella(p) && t < rib) { float q = Radius(dna, p); t = Level(p, q, HubY); if (t > low && p.Position.y < rib && q < r) plan.Struts = false; } continue; }
                    float near = Mathf.Max(0f, Flat(p, c) - Mathf.Max(h.x, h.z));
                    bool slim = near <= 0f && Mathf.Max(h.x, h.z) < RunnerR * 2f * r * 0.9f; // 真ん中を通る柱は輪の中を通る
                    float line = Mathf.Lerp(low, rib, Mathf.InverseLerp(RunnerR * 2f * r, RibR * 2f * r, near));
                    if (!slim && near < RibR * 2f * r && t > line - 0.004f && p.Position.y - h.y < rib) plan.Struts = false;
                }
                if (plan.HasPole && plan.Top.y - plan.Bottom.y < 0.05f) plan.Struts = false;
                if (plan.HasPole || plan.Struts) list.Add(plan);
            }
            return list;
        }

        static float Top(PartSpec p) => p.Position.y + LayoutFixer.Half(p).y;
        static float Flat(PartSpec a, PartSpec b) => new Vector2(a.Position.x - b.Position.x, a.Position.z - b.Position.z).magnitude;
    }
}
