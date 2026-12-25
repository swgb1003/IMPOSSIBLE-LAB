using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 部品キットの形を、DNA の大きさに合う向きへ回す（見た目のみ。DNA の大きさ・位置・実験の計算は変えない。docs/DECISIONS.md D-103）。
    /// キットは「平たい物は上向き、棒は縦」のように決まった向きで設計してあるので、壁に付けた画面・前へ風を送るファン・横に寝かせた骨組みなどは、
    /// そのまま縦横を引き伸ばすと形が崩れる。いちばん薄い向き（棒ではいちばん長い向き）が合うように回し、大きさも回した後の向きに入れ替える。
    /// </summary>
    public static class KitPose
    {
        /// <summary>ほぼ同じ長さのときは回さない（薄い辺が、次の辺のこの割合より短いときだけ「平たい」とみなす）。</summary>
        const float Clearly = 0.8f;
        /// <summary>設計でこれより薄いキットは、平たい向きが決まっているとみなす。</summary>
        const float FlatDesign = 0.45f;

        /// <summary>厚みの比率に関係なく、いつも平たい向きに合わせるキット（風や光が抜ける板・板・クッション・ベルト・すき間のゴム）。</summary>
        static readonly string[] Always = { "KIT_fan_box", "KIT_mesh_cover_box", "KIT_window_box", "KIT_filter_box", "KIT_panel_box", "KIT_cushion_box", "KIT_strap_box", "KIT_gasket_box" };
        /// <summary>平たくても上下が決まっていて回さないキット。</summary>
        static readonly string[] Upright = { "KIT_conveyor", "KIT_scissor_lift", "KIT_thruster", "KIT_projector", "KIT_drawer", "KIT_tray", "KIT_suction_inlet", "KIT_vibrator", "KIT_crawler" };
        /// <summary>軸を前や横へ向けてよい円筒の部品（光・音・センサーなどの向きのある物と、棒・管）。</summary>
        static readonly string[] Turnable = { "light", "sensor", "speaker", "switch", "fan", "magnet", "reflector", "suction_cup", "motor", "connector", "frame", "rope", "hose", "duct",
            // 2026-12-25：軸を前や横へ向けて使う新しい部品
            "cam", "lead_screw", "ratchet", "clutch", "damper", "flywheel", "universal_joint", "mainspring", "air_muscle", "sma_wire", "air_cylinder", "float", "screw_prop", "water_wheel", "water_filter",
            "faucet_adapter", "shower_head", "lens", "color_filter", "optical_fiber", "cable", "antenna", "emergency_stop", "emergency_bell", "sticky_roller", "drying_rod", "rotary_drum", "plant_stake", "perch",
            "music_string", "drum_skin" };

        /// <summary>
        /// 向きを決める。size は DNA の大きさ（m。円柱も高さそのもの）、open は面を向けてよい側（OpenSide。向きごとに +1 か -1）。
        /// scale は回した後の部品の座標での大きさ。回さないときは rot が単位で scale は size のまま（false を返す）。
        /// </summary>
        public static bool Align(string key, string type, string shape, Vector3 design, Vector3 size, Vector3 open, out Vector3 scale, out Quaternion rot)
        {
            scale = size; rot = Quaternion.identity;
            var s = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            if (shape == "cylinder") return AlignRound(type, s, open, ref scale, ref rot);
            if (shape != "box") return false;
            if (key == "KIT_frame_box") return LongUp(s, ref scale, ref rot);

            bool always = StartsWithAny(key, Always);
            int flat = Thin(design, out float designRatio);
            if (!always && (designRatio >= FlatDesign || StartsWithAny(key, Upright))) return false;
            int thin = Thin(s, out float ratio);
            bool turned = false;
            if (thin != flat && ratio < Clearly)
            {
                if (flat == 1)
                {
                    // 上を向いた平たい物：面を前か横へ向ける。画面などの上の辺は上のまま
                    var face = Face(thin, open, key.StartsWith("KIT_fan_box", System.StringComparison.Ordinal));
                    rot = Quaternion.LookRotation(Vector3.down, face);
                    scale = thin == 2 ? new Vector3(s.x, s.z, s.y) : new Vector3(s.z, s.x, s.y);
                    turned = true;
                }
                else if (flat == 2)
                {
                    // 前を向いた平たい物：上に寝かせるか、横へ向ける
                    if (thin == 1) { rot = Quaternion.LookRotation(Vector3.up, Vector3.back); scale = new Vector3(s.x, s.z, s.y); }
                    else { rot = Quaternion.LookRotation(Face(0, open, false), Vector3.up); scale = new Vector3(s.z, s.y, s.x); }
                    turned = true;
                }
            }
            // 細長い物（ベルト・テープなど）は、面の中で長い向きも合わせる
            if (flat == 1 && design.x > 2.5f * design.z && Mathf.Abs(scale.z) > Mathf.Abs(scale.x) * 1.25f)
            {
                rot *= Quaternion.Euler(0f, 90f, 0f);
                scale = new Vector3(Mathf.Abs(scale.z), Mathf.Abs(scale.y), Mathf.Abs(scale.x));
                turned = true;
            }
            return turned;
        }

        /// <summary>角材：溝の通った向き（縦）を、いちばん長い向きに合わせる。</summary>
        static bool LongUp(Vector3 s, ref Vector3 scale, ref Quaternion rot)
        {
            if (s.y < s.x * Clearly && s.x >= s.z) { rot = Quaternion.Euler(0f, 0f, -90f); scale = new Vector3(s.y, s.x, s.z); return true; }
            if (s.y < s.z * Clearly && s.z > s.x) { rot = Quaternion.Euler(90f, 0f, 0f); scale = new Vector3(s.x, s.z, s.y); return true; }
            return false;
        }

        /// <summary>円筒：丸い断面（長さがほぼ同じ2辺）が前か横を向いているときは、軸をその向きに合わせる。</summary>
        static bool AlignRound(string type, Vector3 s, Vector3 open, ref Vector3 scale, ref Quaternion rot)
        {
            if (System.Array.IndexOf(Turnable, type) < 0 || Round(s.x, s.z)) return false;
            if (Round(s.x, s.y)) { rot = Quaternion.LookRotation(Vector3.down, Face(2, open, false)); scale = new Vector3(s.x, s.z, s.y); return true; }
            if (Round(s.y, s.z)) { rot = Quaternion.LookRotation(Vector3.down, Face(0, open, false)); scale = new Vector3(s.z, s.x, s.y); return true; }
            return false;
        }

        static bool Round(float a, float b) => Mathf.Min(a, b) >= 0.85f * Mathf.Max(a, b);

        /// <summary>
        /// 平たい丸いランプを下へ向けるか：足元や机を照らす働き（illuminate の下向きの角度が 45° 以上）の部品で、すぐ下がふさがっていないとき。
        /// 縦長のランプ（電球）は、台の上に立てて使うので回さない。
        /// </summary>
        public static bool FacesDown(PartSpec part, InventionDna dna)
        {
            if (part.Type != "light" || part.ShapeOrDefault != "cylinder" || dna == null) return false;
            var s = part.Scale;
            if (Mathf.Abs(s.y) >= Clearly * Mathf.Min(Mathf.Abs(s.x), Mathf.Abs(s.z))) return false;
            bool aimed = false;
            foreach (var b in dna.Behaviors) aimed |= b.Type == "illuminate" && b.TargetPart == part.Id && (!b.Parameters.TryGetValue("tiltDeg", out var tilt) || tilt >= 45f);
            if (!aimed) return false;
            foreach (var p in dna.Parts)
            {
                if (p == part) continue;
                var d = p.Position - part.Position; var h = LayoutFixer.Half(p);
                if (d.y < 0f && Mathf.Abs(d.x) < h.x && Mathf.Abs(d.z) < h.z) return false;
            }
            return true;
        }

        /// <summary>
        /// 面を向けてよい側。前（＋）がほかの部品でふさがり、後ろ（−）が空いているときだけ −1（背中側に付けたランプ・画面など）。
        /// </summary>
        public static Vector3 OpenSide(PartSpec part, InventionDna dna)
        {
            var open = Vector3.one;
            for (int i = 0; i < 3; i++)
            {
                bool plus = false, minus = false;
                foreach (var p in dna.Parts)
                {
                    if (p == part) continue;
                    var d = p.Position - part.Position;
                    var h = LayoutFixer.Half(p);
                    int u = (i + 1) % 3, v = (i + 2) % 3;
                    if (Mathf.Abs(d[u]) >= h[u] || Mathf.Abs(d[v]) >= h[v] || Mathf.Abs(d[i]) < 1e-4f) continue; // 部品の真ん中の正面に無い
                    if (d[i] > 0f) plus = true; else minus = true;
                }
                if (plus && !minus) open[i] = -1f;
            }
            return open;
        }

        /// <summary>面を向ける方向。</summary>
        static Vector3 Face(int axis, Vector3 open, bool keep)
        {
            float sign = !keep && open[axis] < 0f ? -1f : 1f;
            return axis == 0 ? Vector3.right * sign : Vector3.forward * sign;
        }

        /// <summary>いちばん薄い向きと、次に薄い辺との比率。</summary>
        static int Thin(Vector3 v, out float ratio)
        {
            int a = v.x < v.y && v.x < v.z ? 0 : v.y <= v.z ? 1 : 2;
            float mid = Mathf.Min(v[(a + 1) % 3], v[(a + 2) % 3]);
            ratio = mid > 1e-6f ? v[a] / mid : 1f;
            return a;
        }

        static bool StartsWithAny(string key, string[] list)
        {
            foreach (var k in list) if (key.StartsWith(k, System.StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
