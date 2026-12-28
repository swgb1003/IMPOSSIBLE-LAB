using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 確かめる実験（2026-11-27）の計算。体への負担・雨と寒さ・安全・温度を保つ・取り付けと風・夜道で見えるか・音・段差。
    /// 式と係数の出典は docs/blocks.md 14章。部品の形・大きさ・素材・品番の値だけから出す、止まった状態の簡易モデル。
    /// ゲーム・教育向けの目安で、製品の安全や性能の保証ではない。
    /// </summary>
    public static class CheckModels
    {
        const float G = 9.81f;

        // ---------------- 共通 ----------------

        /// <summary>重心（発明の座標）と総質量。</summary>
        public static Vector3 Center(InventionDna dna, out float kg)
        {
            Vector3 sum = Vector3.zero; kg = 0f;
            foreach (var p in dna.Parts) { float m = MassModel.Part(p).Kg; sum += p.Position * m; kg += m; }
            return kg > 0f ? sum / kg : Vector3.zero;
        }

        /// <summary>電気を使う・ためる部品か。</summary>
        public static bool IsElectric(PartSpec p) =>
            EnergyModel.Continuous.Contains(p.Type) || EnergyModel.Intermittent.Contains(p.Type) || EnergyModel.Unmodeled.Contains(p.Type)
            || EnergyModel.Storage.Contains(p.Type) || p.Type == EnergyModel.Solar || p.Type == "switch" || p.Type == "charger" || EnergyModel.Sources.Contains(p.Type) || EnergyModel.FieldPowered(p);

        /// <summary>この発明の中で電気部品か。脚は歩く・走るなど動かす機能があるときだけ（いすや机の脚は電気を使わない。2026-12-01）。</summary>
        public static bool IsElectric(InventionDna dna, PartSpec p) => IsElectric(p) && !EnergyModel.IsManual(p) && (p.Type != "leg" || EnergyModel.IsMoved(dna, p));

        /// <summary>体に付ける取り付け位置（頭の上に浮いてついていく物は除く）。</summary>
        public static bool WornOnBody(InventionDna dna) => MassModel.BodyLoadLimitKg(dna).HasValue;

        static string Inv(float v, string f) => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);
        static string Name(PartSpec p) => p.ModelInfo?.LabelJa ?? LabCatalog.Part(p.Type)?.LabelJa ?? p.Type;

        /// <summary>a の箱が b の箱の中に入っている（内蔵）。</summary>
        public static bool Inside(PartSpec a, PartSpec b)
        {
            Vector3 ha = LayoutFixer.Half(a), hb = LayoutFixer.Half(b), d = a.Position - b.Position;
            for (int k = 0; k < 3; k++) if (Mathf.Abs(d[k]) + ha[k] > hb[k] + 1e-4f) return false;
            return true;
        }

        /// <summary>原点 o から向き d の光線が部品の箱に当たる距離（当たらなければ null）。</summary>
        static float? Ray(Vector3 o, Vector3 d, PartSpec p)
        {
            var h = LayoutFixer.Half(p);
            float t0 = 0f, t1 = float.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                float lo = p.Position[k] - h[k], hi = p.Position[k] + h[k];
                if (Mathf.Abs(d[k]) < 1e-8f) { if (o[k] < lo || o[k] > hi) return null; continue; }
                float a = (lo - o[k]) / d[k], b = (hi - o[k]) / d[k];
                if (a > b) { var t = a; a = b; b = t; }
                t0 = Mathf.Max(t0, a); t1 = Mathf.Min(t1, b);
                if (t0 > t1) return null;
            }
            return t0;
        }

        static readonly HashSet<string> Attachers = new HashSet<string> { "clip", "magnet", "suction_cup", "velcro", "hook", "latch", "holder" };

        /// <summary>計測に要る発明の形がそろっていなければ、その理由（「〜だけで測れます」の形）。</summary>
        public static string WhyNot(string needs, InventionDna dna)
        {
            // "parts:種類,種類"（2026-12-25）：どれかの種類の部品があれば測れる
            if (needs != null && needs.StartsWith("parts:", System.StringComparison.Ordinal))
            {
                var types = needs.Substring(6).Split(',');
                if (dna.Parts.Any(p => types.Contains(p.Type))) return null;
                return string.Join("・", types.Take(3).Select(t => LabCatalog.Part(t)?.LabelJa ?? t)) + (types.Length > 3 ? "など" : "") + "のある発明だけで測れます";
            }
            switch (needs)
            {
                case "worn": return WornOnBody(dna) ? null : "体に付ける発明だけで測れます";
                case "head": return WornOnBody(dna) && dna.Mount == "head" ? null : "頭に付ける発明だけで測れます";
                case "electric": return dna.Parts.Any(p => IsElectric(dna, p)) ? null : "電気部品のある発明だけで測れます";
                case "battery": return dna.Parts.Any(p => EnergyModel.Storage.Contains(p.Type)) ? null : "電池のある発明だけで測れます";
                case "joint": return dna.Parts.Any(p => p.Joint != null) ? null : "関節のある発明だけで測れます";
                case "heater": return dna.Parts.Any(p => p.Type == "heater") ? null : "加熱部のある発明だけで測れます";
                case "ground": return dna.Mount == "ground" ? null : "床に置く・床を走る発明だけで測れます";
                case "flying": return dna.Mount == "air" || MassModel.FloatsOverHead(dna) || dna.FindBehavior("hover") != null ? null : "空中に浮かぶ発明だけで測れます";
                case "container": return dna.Parts.Any(p => p.Type == "container") ? null : "格納部のある発明だけで測れます";
                case "attacher": return dna.Parts.Any(p => Attachers.Contains(p.Type)) ? null : "クリップ・磁石・吸盤などの取り付け具がある発明だけで測れます";
                case "wind_resist": return dna.Parts.Any(p => Attachers.Contains(p.Type)) || dna.Mount == "ground" || dna.Mount == "fixed" ? null : "取り付け具のある発明か、床に置く発明だけで測れます";
                case "noisy": return Noise(dna, 55f).OperatingDb.HasValue ? null : "モーター・ファンなど動く音を出す部品がある発明だけで測れます";
                case "speaker": return Noise(dna, 55f).AlertDb.HasValue ? null : "知らせる音を出す発明だけで測れます";
                case "tank": return dna.Parts.Any(p => p.Type == "tank") ? null : "タンクのある発明だけで測れます";
                case "hopper": return dna.Parts.Any(p => p.Type == "hopper") ? null : "ホッパーのある発明だけで測れます";
                case "backrest": return dna.Parts.Any(p => p.Type == "backrest") && dna.Mount == "ground" ? null : "背もたれのある、床に置く発明だけで測れます";
                case "handle": return dna.Parts.Any(p => p.Type == "handle") ? null : "取っ手のある発明だけで測れます";
                default: return null;
            }
        }

        // ---------------- 1. 体への負担（wear_walk） ----------------

        public struct BodyResult
        {
            public bool Worn, Head;
            public float Kg, LimitKg, WalkKg, WalkRatio;
            /// <summary>重心の、取り付けた点からの横のずれ（m）。</summary>
            public float ArmM;
            /// <summary>頭に付けたとき：首の付け根にかかる力のモーメント（N·m）と、そのときの付け根から重心までの水平の距離（m）。前に傾けた頭の方が大きいか。</summary>
            public float MomentNm, NeckArmM;
            public bool NeckFlexed;
            /// <summary>頭に付けたとき、前の視界のうち部品でさえぎられる割合。</summary>
            public float ViewBlocked;
        }

        /// <summary>
        /// 目の位置（頭に付ける発明の座標。原点は頭のてっぺん、+Z が前）。実験に出る人の目の玉のメッシュの中心を
        /// 2026-12-07 に測った値（高さ 1.622〜1.651 m、いちばん前が 0.143 m。前は 前 8 cm の仮の値で、モデルの目より 5 cm 奥だった）。
        /// </summary>
        public static readonly Vector3 EyeFromHeadTop = new Vector3(0f, -0.113f, 0.13f);
        /// <summary>
        /// 首の付け根（頭に付ける発明の座標。原点は頭のてっぺん、+Z が前）。実験に出る人（身長 1.75 m）の
        /// 人型の骨 Neck の根元を 2026-12-07 に測った値（HumanNeckTests で、いまのモデル LabHuman.fbx と合うことを確かめる）。
        /// </summary>
        public static readonly Vector3 NeckBaseFromHeadTop = new Vector3(0f, -0.255f, 0.007f);

        /// <summary>首の付け根を支点に、頭（と首）を前に flexDeg 傾けたときの、付け根から点 p（頭の座標）までの水平の距離（m）。</summary>
        public static float NeckArm(Vector3 p, float flexDeg)
        {
            var r = p - NeckBaseFromHeadTop;
            float a = flexDeg * Mathf.Deg2Rad;
            float forward = r.z * Mathf.Cos(a) + r.y * Mathf.Sin(a);
            return new Vector2(r.x, forward).magnitude;
        }

        /// <summary>
        /// 頭に付けた物（kg・重心 c）で首の付け根にかかる力のモーメント（N·m）。重さ × g × 歩くときの倍率 × 水平の距離。
        /// まっすぐな頭と、スマホを見るように前に傾けた頭（neckFlexDeg）の大きい方（2026-12-07。前は重心の横のずれだけで、左右前後に対称な形は 0 になった）。
        /// </summary>
        public static float NeckMoment(float kg, Vector3 c, out float armM, out bool flexed)
        {
            float up = NeckArm(c, 0f), down = NeckArm(c, BlockCoefficients.V("neckFlexDeg"));
            flexed = down > up;
            armM = Mathf.Max(up, down);
            return kg * G * BlockCoefficients.V("walkLoadFactor") * armM;
        }

        /// <summary>前の視界として見る範囲（左右 ±50°、下 35°〜上 25°）。</summary>
        public const float ViewHalfWidthDeg = 50f, ViewDownDeg = 35f, ViewUpDeg = 25f;

        public static BodyResult Body(InventionDna dna)
        {
            var r = new BodyResult { Worn = WornOnBody(dna), Head = dna.Mount == "head" };
            var c = Center(dna, out r.Kg);
            if (!r.Worn) return r;
            r.LimitKg = MassModel.BodyLoadLimitKg(dna) ?? 0f;
            r.WalkKg = r.Kg * BlockCoefficients.V("walkLoadFactor");
            r.WalkRatio = r.LimitKg > 0f ? r.WalkKg / r.LimitKg : 0f;
            r.ArmM = new Vector2(c.x, c.z).magnitude;
            if (r.Head)
            {
                r.MomentNm = NeckMoment(r.Kg, c, out r.NeckArmM, out r.NeckFlexed);
                r.ViewBlocked = ViewBlocked(dna);
            }
            return r;
        }

        /// <summary>目から前へ出した光線（左右 21 本 × 上下 13 本）のうち、部品に当たる割合。透明な窓・ガラスの部品は数えない。</summary>
        public static float ViewBlocked(InventionDna dna)
        {
            var solid = dna.Parts.Where(p => p.Type != "window" && p.MaterialOrDefault != "glass").ToList();
            int hit = 0, n = 0;
            for (int i = 0; i <= 20; i++)
                for (int j = 0; j <= 12; j++)
                {
                    float yaw = Mathf.Lerp(-ViewHalfWidthDeg, ViewHalfWidthDeg, i / 20f) * Mathf.Deg2Rad;
                    float pitch = Mathf.Lerp(-ViewDownDeg, ViewUpDeg, j / 12f) * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    n++;
                    // 目の近く（2 cm 以内）で当たる部品は、顔に付く部品の裏側とみなして数えない
                    if (solid.Any(p => Ray(EyeFromHeadTop, d, p) is float t && t > 0.02f && t < 2f)) hit++;
                }
            return n > 0 ? (float)hit / n : 0f;
        }

        // ---------------- 2. 雨と寒さ（outdoor_weather） ----------------

        public struct WetPart { public string Id, Name, Why; public int Need, Have; }

        public struct WeatherResult
        {
            public int ElectricCount;
            public readonly List<WetPart> Wet;
            public bool HasBattery, Sealed;
            public float ColdRatio;
            /// <summary>電気部品を真上の雨から守っている布の部品の名前（布は水を通さないとして計算している。SERVICE_READINESS 111）。</summary>
            public readonly List<string> FabricCovers;
            public WeatherResult(int n) { ElectricCount = n; Wet = new List<WetPart>(); HasBattery = false; Sealed = false; ColdRatio = 1f; FabricCovers = new List<string>(); }
        }

        /// <summary>
        /// 雨と水たまりで濡れて壊れるおそれのある電気部品。雨が上から直接当たる部品は IPX4、水たまりにつかる部品は IPX7 が要る。
        /// 防水パッキンのある発明では、硬い本体・格納部の中の部品は濡れない（パッキンがなければ、すき間から雨が入る）。
        /// windSpeed（m/s）が 0 より大きいと、横風で斜めに降る雨も確かめる（2026-12-03）：雨粒は雨と風の実験場と同じく、
        /// 落ちる速さ RainSimulator.FallSpeed のまま横へ風速 × RainSimulator.WindFactor で流される。使う人がどちらを向くか分からないので、8 方向から確かめる。
        /// </summary>
        public static WeatherResult Weather(InventionDna dna, float puddleM, float ambientC, float windSpeed = 0f)
        {
            var electric = dna.Parts.Where(p => IsElectric(dna, p)).ToList();
            var r = new WeatherResult(electric.Count) { Sealed = dna.Parts.Any(p => p.Type == "gasket") };
            // 床に着く発明（足・床）は、いちばん低い部品の底が床。ほかは取り付け位置の高さ
            float baseY = dna.Mount == "foot" || dna.Mount == "ground"
                ? -dna.Parts.Min(q => q.Position.y - LayoutFixer.Half(q).y)
                : BodyGeometry.MountHeight(dna.Mount);
            var housings = dna.Parts.Where(p => (p.Type == "body" || p.Type == "container") && p.MaterialOrDefault != "fabric" && p.MaterialOrDefault != "foam").ToList();
            foreach (var p in electric)
            {
                bool inside = housings.Any(h => h != p && Inside(p, h));
                if (inside && r.Sealed) continue;
                var h = LayoutFixer.Half(p);
                float bottom = baseY + p.Position.y - h.y;
                int have = p.ModelInfo?.Ip ?? -1;
                bool under = !inside && Covered(dna, p, Vector3.up);
                // 布が無ければ雨が当たる部品：布の覆いに頼っている（布の耐水圧は分からない）
                if (under && !Covered(dna, p, Vector3.up, q => q.MaterialOrDefault == "fabric"))
                    foreach (var cover in dna.Parts.Where(q => q != p && q.MaterialOrDefault == "fabric" && Ray(p.Position + new Vector3(0f, h.y + 1e-3f, 0f), Vector3.up, q) is float t && t >= 0f))
                        if (!r.FabricCovers.Contains(Name(cover))) r.FabricCovers.Add(Name(cover));
                // 真上からの雨は覆いで防げても、横風で斜めに降る雨が当たる
                bool slantHits = under && windSpeed > 0f && RainDirections(windSpeed).Any(d => !Covered(dna, p, d));
                if (bottom < puddleM)
                {
                    if (have < 7) r.Wet.Add(new WetPart { Id = p.Id, Name = Name(p), Need = 7, Have = have, Why = "水たまりにつかる" });
                }
                else if ((!under || slantHits) && have < 4)
                    r.Wet.Add(new WetPart { Id = p.Id, Name = Name(p), Need = 4, Have = have,
                        Why = inside ? "本体のすき間から雨が入る" : slantHits ? "横風で斜めに降る雨が当たる" : "雨が直接当たる" });
            }
            r.HasBattery = dna.Parts.Any(p => EnergyModel.Storage.Contains(p.Type));
            r.ColdRatio = ColdBatteryRatio(ambientC);
            return r;
        }

        /// <summary>
        /// 部品の上に、ほかの部品（覆い・板・本体）があり、toRain の向きから落ちる雨が当たらない。
        /// 部品の上の面の中央と四隅から、雨の来る向き（toRain。真上なら Vector3.up）へ光線を出して調べる。
        /// </summary>
        static bool Covered(InventionDna dna, PartSpec p, Vector3 toRain, System.Func<PartSpec, bool> ignore = null)
        {
            var h = LayoutFixer.Half(p);
            var top = p.Position + new Vector3(0f, h.y + 1e-3f, 0f);
            var pts = new[] { top, top + new Vector3(h.x, 0, h.z) * 0.9f, top + new Vector3(-h.x, 0, h.z) * 0.9f, top + new Vector3(h.x, 0, -h.z) * 0.9f, top + new Vector3(-h.x, 0, -h.z) * 0.9f };
            foreach (var o in pts)
                if (!dna.Parts.Any(q => q != p && q.Type != "mesh_cover" && (ignore == null || !ignore(q)) && Ray(o, toRain, q) is float t && t >= 0f)) return false;
            return true;
        }

        /// <summary>
        /// 布の覆いは水を通さないとして計算している、という前提の文（雨と寒さの確認・雨と風の実験場。SERVICE_READINESS 111）。
        /// 布の耐水圧は布ごとの値の出典が無いので計算に入れず、雨具の規格 EN 343 のいちばん下のクラスの値を並べる。
        /// </summary>
        public static string FabricWaterNote(IEnumerable<string> parts)
        {
            var names = parts?.Take(2).ToList() ?? new List<string>();
            float pa = BlockCoefficients.V("rainwearWaterHeadPa");
            string who = names.Count > 0 ? string.Join("・", names) + "の布" : "布の部品";
            return $"{who}は水を通さないとして計算した。布の耐水圧は分からない（雨具の規格 EN 343 のいちばん下のクラスは "
                + $"{((int)pa).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)} Pa＝水柱 約 {(pa / 9.80665f / 10f).ToString("0", System.Globalization.CultureInfo.InvariantCulture)} cm 以上）";
        }

        /// <summary>横風の雨が来る向き（部品から雨の来る方へ）を 8 方向。雨と風の実験場と同じ速さの比で傾ける。</summary>
        public static IEnumerable<Vector3> RainDirections(float windSpeed)
        {
            float side = windSpeed * RainSimulator.WindFactor;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                yield return new Vector3(Mathf.Sin(a) * side, RainSimulator.FallSpeed, Mathf.Cos(a) * side).normalized;
            }
        }

        /// <summary>横風の雨が真上から傾く角度（度）。</summary>
        public static float RainSlantDeg(float windSpeed) => Mathf.Atan2(windSpeed * RainSimulator.WindFactor, RainSimulator.FallSpeed) * Mathf.Rad2Deg;

        /// <summary>寒さでの電池の容量の割合：20 °C 以上で 1、0 °C で coldBattery0C、−20 °C で coldBatteryMinus20C（間は直線）。</summary>
        public static float ColdBatteryRatio(float c)
        {
            float a = BlockCoefficients.V("coldBattery0C"), b = BlockCoefficients.V("coldBatteryMinus20C");
            if (c >= 20f) return 1f;
            if (c >= 0f) return Mathf.Lerp(a, 1f, c / 20f);
            return Mathf.Max(0f, Mathf.Lerp(a, b, -c / 20f));
        }

        // ---------------- 3. 安全（safety_check） ----------------

        public struct SafetyResult
        {
            public float? PinchN, SurfaceC, TipDeg, FallJ;
            /// <summary>パラシュート・翼で降りる発明が、床に着くときの速さ（m/s。それ以外は null）。</summary>
            public float? GlideMps;
            public string PinchPart, HotPart;
            /// <summary>いちばん熱い部品の素材（触れる時間ごとの目安を選ぶ）。</summary>
            public string HotMaterial;
            public float FallHeightM;
            /// <summary>床に置く発明だけ：1 人で持ち上げる負担（NIOSH の持ち上げ指数）。</summary>
            public LiftResult? Lift;
        }

        public const float RoomC = 25f;
        /// <summary>止められたときの力は、動いている（最大出力の）ときの約 4 倍（直流モーターの特性）。</summary>
        public const float StallFactor = 4f;

        public static SafetyResult Safety(InventionDna dna)
        {
            var r = new SafetyResult();
            // 関節のはさみ込み：止められたときの力のモーメント ÷ 支点から部品の先までの長さ。
            // 品番がなければ、直流モーターの最大出力 = 止動トルク × 無負荷の速さ ÷ 4 から、止動トルク ≈ 4 × 電力 ÷ 関節の速さ（スライドは 4 × 電力 ÷ 速さ）
            foreach (var p in dna.Parts.Where(x => x.Joint != null))
            {
                var j = p.Joint;
                float force;
                var at = p.Position + j.Pivot;
                if (j.IsHinge)
                {
                    float omega = Mathf.Max(0.1f, j.Speed * Mathf.Deg2Rad);
                    float torque = JointTorque(dna, p) ?? StallFactor * BlockCoefficients.V("jointMotorPowerW") / omega;
                    var h = LayoutFixer.Half(p);
                    float reach = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        var corner = p.Position + new Vector3((k & 1) == 0 ? -h.x : h.x, (k & 2) == 0 ? -h.y : h.y, (k & 4) == 0 ? -h.z : h.z);
                        reach = Mathf.Max(reach, (corner - at).magnitude);
                    }
                    force = torque / Mathf.Max(0.02f, reach);
                }
                else force = StallFactor * BlockCoefficients.V("jointMotorPowerW") / Mathf.Max(0.01f, j.Speed);
                if (!r.PinchN.HasValue || force > r.PinchN.Value) { r.PinchN = force; r.PinchPart = Name(p); }
            }
            // やけど：加熱部の表面温度 = 室温 + 電力 ÷ (熱伝達率 × 表面積)
            foreach (var p in dna.Parts.Where(x => x.Type == "heater"))
            {
                float w = dna.Behaviors.Where(b => b.Type == "heat" && b.TargetPart == p.Id).Select(b => b.Parameters.TryGetValue("powerW", out var v) ? v : 0f).DefaultIfEmpty(0f).Max();
                if (w <= 0f) w = p.ModelInfo?.Spec("powerW") ?? 0f;
                if (w <= 0f) continue;
                float area = Mathf.Max(1e-4f, MassModel.Part(p).AreaM2);
                float t = RoomC + w * BlockCoefficients.V("heaterEfficiency") / (BlockCoefficients.V("convectionH") * area);
                if (!r.SurfaceC.HasValue || t > r.SurfaceC.Value) { r.SurfaceC = t; r.HotPart = Name(p); r.HotMaterial = p.MaterialOrDefault; }
            }
            // 倒れにくさ：床に置く発明の、前・後ろ・横のうちいちばん小さい倒れる傾き
            if (StabilityModel.Applies(dna))
            {
                var st = StabilityModel.Evaluate(dna);
                if (st.Valid) r.TipDeg = Mathf.Min(st.TipBackDeg, Mathf.Min(st.TipFrontDeg, st.TipSideDeg));
            }
            // 落ちたとき：空中に浮かぶ・頭上を飛ぶ発明が、使う高さから落ちたときのエネルギー m g h
            if (dna.Mount == "air" || MassModel.FloatsOverHead(dna) || dna.FindBehavior("hover") != null)
            {
                Center(dna, out float kg);
                r.FallHeightM = MassModel.FloatsOverHead(dna) ? BodyGeometry.Height + dna.GetParameter("follow_head", "heightOffset", 0.35f) : BodyGeometry.MountHeight("air");
                r.FallJ = kg * G * r.FallHeightM;
                // パラシュート・翼で降りる発明は、開いたまま落ちるので、着くときの速さのエネルギー ½ m v² にする（2026-12-25）
                if (dna.FindBehavior("glide_down") != null)
                {
                    var d = DescentModel.Evaluate(dna.GetParameter("glide_down", "areaM2", 0.6f), kg, r.FallHeightM, 0f, FieldParts.Target(dna, "glide_down")?.Type == "wing", 0f);
                    r.GlideMps = d.LandingMps;
                    r.FallJ = Mathf.Min(r.FallJ.Value, 0.5f * kg * d.LandingMps * d.LandingMps);
                }
            }
            // 1 人で床から持ち上げる負担：床に置く発明（2026-12-07。SERVICE_READINESS 113）
            if (dna.Mount == "ground") r.Lift = Lift(dna);
            return r;
        }

        /// <summary>
        /// 触れる時間ごとの、やけどしない表面温度の上限（°C。金属 ／ 樹脂とゴム）。IEC 62368-1 の TS1 の表（ISO 13732-1:2006 に基づく）。
        /// UL の技術資料「IEC 62368-1 の接触温度」（2010）にある表 42 の抜粋で確かめた（2026-12-07。SERVICE_READINESS 112）。
        /// 1 分を超える行は、倒れかかって離れられない場合も含む。8 時間のような長い接触の行は、この抜粋に無い。
        /// </summary>
        public static readonly (string Ja, float Metal, float Plastic)[] TouchLimits =
        {
            ("1 分を超えて触れる", 48f, 48f),
            ("10 秒〜1 分", 51f, 60f),
            ("1〜10 秒", 60f, 77f),
            ("1 秒未満", 70f, 94f),
        };

        /// <summary>
        /// 使い方に合うやけどの上限（°C）：身に付ける物は長く触れる 43 °C（低温やけど：NITE）、ほかは 1 分を超えて触れる 48 °C（IEC 62368-1）。
        /// 既定の合格条件「やけどの目安までの余裕 ≥ 0」に使う（2026-12-07。SERVICE_READINESS 112・D-81）。
        /// </summary>
        public static float BurnLimitC(InventionDna dna) => BlockCoefficients.V(WornOnBody(dna) ? "burnLimitC" : "burnLimitMinuteC");

        /// <summary>触れる時間ごとの目安の列（"metal"：金属 ／ "plastic"：樹脂とゴム ／ null：表に無い素材）。</summary>
        public static string TouchColumn(string material) =>
            material == "aluminum" || material == "steel" ? "metal" : material == "plastic" || material == "rubber" ? "plastic" : null;

        /// <summary>NIOSH の持ち上げ指数の計算の中身（画面の前提に出す）。</summary>
        public struct LiftResult
        {
            public float Kg, RwlKg, Index;
            /// <summary>手の高さ V・体からの水平の距離 H・持ち上げる高さ D（cm）。</summary>
            public float Vcm, Hcm, Dcm;
            public float HM, VM, DM, CM;
            /// <summary>持ちやすさ：good（取っ手が握りやすい）/ fair / poor。</summary>
            public string Coupling;
            public bool HasHandle;
        }

        /// <summary>持ち上げ先の高さ（cm）。机の高さで、NIOSH の手の高さの最適値（握りこぶしの高さ 75 cm）と同じ。</summary>
        public const float LiftDestCm = 75f;
        /// <summary>持ち上げ指数の上限（体から 63 cm より遠くを持つと、推奨重量が 0 になる）。</summary>
        public const float LiftIndexCap = 100f;

        /// <summary>
        /// 1 人で床から机の高さへ、まれに（5 分に 1 回より少なく）、体をひねらずに両手で持ち上げるときの NIOSH の持ち上げ指数
        /// （Applications Manual for the Revised NIOSH Lifting Equation、DHHS (NIOSH) Publication No. 94-110、2021 年 9 月改訂）。
        /// 推奨重量 RWL = 23 kg × HM × VM × DM × AM × FM × CM、持ち上げ指数 = 重さ ÷ RWL。
        /// HM = 25 / H（H は 25〜63 cm。測れないときの近似 H = 25 + W/2（V &lt; 25 cm）、20 + W/2（V ≥ 25 cm）。W は体の前後方向の物の幅）、
        /// VM = 1 − 0.003 |V − 75|、DM = 0.82 + 4.5 / D（D ≥ 25 cm）、AM = 1（ひねらない）、FM = 1.00（0.2 回/分以下・1 時間以内）、
        /// CM は表 7（握りやすい取っ手 1.00、ほどほど 0.95（V &lt; 75 cm）、持ちにくい 0.90）。
        /// 取っ手が無いときは、側面の高さの真ん中を持つとする（アプリの仮定）。物は狭い方の横幅を体の前後に向けて持つ。
        /// </summary>
        public static LiftResult Lift(InventionDna dna)
        {
            var r = new LiftResult { Kg = MassModel.TotalKg(dna) };
            if (dna.Parts.Count == 0) return r;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var p in dna.Parts) { var h = LayoutFixer.Half(p); lo = Vector3.Min(lo, p.Position - h); hi = Vector3.Max(hi, p.Position + h); }
            var size = (hi - lo) * 100f; // cm
            float depth = Mathf.Min(size.x, size.z), front = Mathf.Max(size.x, size.z), height = size.y;

            // 手の高さと持ちやすさ（表 6：取っ手は太さ 1.9〜3.8 cm・長さ 11.5 cm 以上が握りやすい。取っ手の無い箱は、前の長さ 40 cm 以下・高さ 30 cm 以下なら指を 90° 曲げて持てる）
            var handle = dna.Parts.Where(p => p.Type == "handle").OrderByDescending(p => p.Position.y).FirstOrDefault();
            r.HasHandle = handle != null;
            if (handle != null)
            {
                var d = LayoutFixer.Half(handle) * 200f; // cm
                float thick = Mathf.Min(d.x, Mathf.Min(d.y, d.z)), len = Mathf.Max(d.x, Mathf.Max(d.y, d.z));
                r.Vcm = (handle.Position.y - lo.y) * 100f;
                r.Coupling = thick >= 1.9f && thick <= 3.8f && len >= 11.5f ? "good" : "fair";
            }
            else
            {
                r.Vcm = height / 2f;
                r.Coupling = front <= 40f && height <= 30f ? "fair" : "poor";
            }
            r.Vcm = Mathf.Clamp(r.Vcm, 0f, 175f);
            r.Hcm = Mathf.Max(25f, (r.Vcm < 25f ? 25f : 20f) + depth / 2f);
            r.Dcm = Mathf.Max(25f, Mathf.Abs(LiftDestCm - r.Vcm));
            r.HM = r.Hcm > 63f ? 0f : Mathf.Min(1f, 25f / r.Hcm);
            r.VM = Mathf.Max(0f, 1f - 0.003f * Mathf.Abs(r.Vcm - 75f));
            r.DM = Mathf.Min(1f, 0.82f + 4.5f / r.Dcm);
            r.CM = r.Coupling == "good" ? 1f : r.Coupling == "fair" ? (r.Vcm < 75f ? 0.95f : 1f) : 0.9f;
            r.RwlKg = 23f * r.HM * r.VM * r.DM * r.CM;
            r.Index = r.RwlKg > 1e-4f ? Mathf.Min(LiftIndexCap, r.Kg / r.RwlKg) : LiftIndexCap;
            return r;
        }

        // ---------------- 握りやすさ（取っ手。2026-12-07。SERVICE_READINESS 113） ----------------

        public struct GripResult
        {
            public string Part;
            /// <summary>取っ手の太さ（いちばん細い寸法）と長さ（いちばん長い寸法）（mm）。</summary>
            public float ThickMm, LengthMm;
            /// <summary>握りやすい太さの範囲と、長さの下限（mm）。</summary>
            public float MinMm, MaxMm, MinLengthMm;
            /// <summary>太さが範囲から外れる量と、長さが足りない量の大きい方（mm）。0 なら範囲の中。</summary>
            public float OffMm;
            /// <summary>手に持って使う道具の取っ手として見た（取り付け位置が手）。false なら運ぶ取っ手。</summary>
            public bool Tool;
        }

        /// <summary>手に持って力を入れる道具の取っ手：太さ 1¼〜2 インチ、長さは手のいちばん広い所より長く、ふつう 4〜6 インチ（NIOSH 2004-164。4 インチを下限にする）。</summary>
        public const float ToolGripMinMm = 31.75f, ToolGripMaxMm = 50.8f, ToolGripMinLengthMm = 101.6f;
        /// <summary>運ぶ取っ手：太さ 1.9〜3.8 cm・長さ 11.5 cm 以上（NIOSH の持ち上げの手引き 94-110 の表 6。持ち上げ指数の「握りやすい取っ手」と同じ）。</summary>
        public const float CarryGripMinMm = 19f, CarryGripMaxMm = 38f, CarryGripMinLengthMm = 115f;

        /// <summary>
        /// 取っ手の太さと長さが、握りやすい範囲から外れる量（mm）。取り付け位置が手の発明は手に持って使う道具の取っ手、ほかは運ぶ取っ手として見る。
        /// 太さは取っ手のいちばん細い寸法、長さはいちばん長い寸法（持ち上げ指数と同じ）。取っ手が何本かあれば、いちばん外れるもの。取っ手が無ければ null。
        /// </summary>
        public static GripResult? Grip(InventionDna dna)
        {
            GripResult? worst = null;
            bool tool = dna.Mount == "hand";
            foreach (var p in dna.Parts.Where(x => x.Type == "handle"))
            {
                var d = LayoutFixer.Half(p) * 2000f; // mm
                var g = new GripResult
                {
                    Part = Name(p), Tool = tool,
                    ThickMm = Mathf.Min(d.x, Mathf.Min(d.y, d.z)), LengthMm = Mathf.Max(d.x, Mathf.Max(d.y, d.z)),
                    MinMm = tool ? ToolGripMinMm : CarryGripMinMm, MaxMm = tool ? ToolGripMaxMm : CarryGripMaxMm,
                    MinLengthMm = tool ? ToolGripMinLengthMm : CarryGripMinLengthMm,
                };
                g.OffMm = Mathf.Max(Mathf.Max(g.MinMm - g.ThickMm, g.ThickMm - g.MaxMm), g.MinLengthMm - g.LengthMm);
                g.OffMm = Mathf.Max(0f, g.OffMm);
                if (worst == null || g.OffMm > worst.Value.OffMm) worst = g;
            }
            return worst;
        }

        /// <summary>関節の部品か、その親の部品の品番の力のモーメント（N·m）。なければ駆動部の品番の最大。</summary>
        static float? JointTorque(InventionDna dna, PartSpec p)
        {
            float? t = p.ModelInfo?.Spec("torqueNm");
            if (t.HasValue && t.Value > 0f) return t;
            var motors = dna.Parts.Where(x => x.Type == "motor" || x.Type == "hinge").Select(x => x.ModelInfo?.Spec("torqueNm") ?? 0f).Where(v => v > 0f).ToList();
            return motors.Count > 0 ? motors.Max() : (float?)null;
        }

        // ---------------- 4. 温度を保つ（keep_temp） ----------------

        public struct KeepResult
        {
            public bool HasContainer, Sealed;
            public string Container;
            public float ContentKg, AreaM2, InsulationM, UaWPerK, TauH, HoldHours, LeakW, ActiveW, EndC;
            public bool Holds;
        }

        public const float MaxHoldHours = 48f;

        /// <summary>素材の熱伝導率（W/(m·K)）。樹脂 0.2・アルミ 200・鉄 50・ガラス 1・布 0.06・ゴム 0.15・発泡材 0.04 の目安。</summary>
        static float WallK(string mat)
        {
            switch (mat)
            {
                case "aluminum": return 200f;
                case "steel": return 50f;
                case "glass": return 1f;
                case "fabric": return 0.06f;
                case "rubber": return 0.15f;
                case "foam": return 0.04f;
                default: return 0.2f;
            }
        }

        /// <summary>
        /// 格納部の中身（水と同じ熱容量）の温度の変わり方：T(t) = T∞ + (T0 − T∞) e^(−t/τ)、τ = 熱容量 ÷ 熱の通りやすさ（UA）。
        /// 壁 = 外殻（厚み × 素材）＋ 断熱材（格納部に触れる断熱材・発泡材の薄い向きの厚み）＋ 外の空気の膜。加温・冷却の機能があれば T∞ が動く。
        /// </summary>
        public static KeepResult Keep(InventionDna dna, float startC, float ambientC, float limitC, float hours)
        {
            var r = new KeepResult { Sealed = dna.Parts.Any(p => p.Type == "gasket") };
            var box = dna.Parts.Where(p => p.Type == "container").OrderByDescending(p => MassModel.Part(p).SolidM3).FirstOrDefault();
            if (box == null) return r;
            r.HasContainer = true; r.Container = Name(box);
            var m = MassModel.Part(box);
            r.AreaM2 = Mathf.Max(1e-4f, m.AreaM2);
            r.ContentKg = m.SolidM3 * BlockCoefficients.V("contentFill") * 1000f;
            float shell = BlockCoefficients.V("shellThicknessM");
            float rWall = shell / WallK(box.MaterialOrDefault);
            // 断熱材：格納部に触れている（中・外）断熱材・発泡材の、いちばん薄い向きの厚みの最大
            foreach (var p in dna.Parts.Where(p => p != box && (p.Type == "insulation" || p.MaterialOrDefault == "foam") && LayoutFixer.SurfaceGap(p, box) <= LayoutFixer.Touch))
            {
                var s = p.Scale;
                r.InsulationM = Mathf.Max(r.InsulationM, Mathf.Min(Mathf.Abs(s.x), Mathf.Min(Mathf.Abs(s.y), Mathf.Abs(s.z))));
            }
            float rIns = r.InsulationM / BlockCoefficients.V("insulationK");
            float ua = r.AreaM2 / (rWall + rIns + 1f / BlockCoefficients.V("convectionH"));
            if (!r.Sealed) ua *= 1f + BlockCoefficients.V("leakFactor");
            r.UaWPerK = ua;
            float cap = r.ContentKg * 4186f;
            r.TauH = cap / Mathf.Max(1e-6f, ua) / 3600f;
            // 加温・冷却の機能：中身へ入れる熱（冷却は奪う熱）
            foreach (var b in dna.Behaviors)
            {
                if (b.Type == "heat") r.ActiveW += b.Parameters.TryGetValue("powerW", out var w) ? w * BlockCoefficients.V("heaterEfficiency") : 0f;
                if (b.Type == "cool") r.ActiveW -= b.Parameters.TryGetValue("powerW", out var w2) ? w2 * BlockCoefficients.V("peltierCop") : 0f;
            }
            float tInf = ambientC + r.ActiveW / Mathf.Max(1e-6f, ua);
            r.LeakW = ua * Mathf.Abs(startC - ambientC);
            // 周りが境目より低ければ温かさを保つ（下がって境目を下回るまで）、高ければ冷たさを保つ
            bool hot = ambientC < limitC;
            float Temp(float h) => tInf + (startC - tInf) * Mathf.Exp(-h / Mathf.Max(1e-6f, r.TauH));
            // 境目を越えるまでの時間
            bool reachable = hot ? tInf < limitC : tInf > limitC;
            if ((hot && startC < limitC) || (!hot && startC > limitC)) r.HoldHours = 0f; // 初めから境目の外
            else if (!reachable) r.HoldHours = MaxHoldHours;
            else r.HoldHours = Mathf.Min(MaxHoldHours, r.TauH * Mathf.Log((startC - tInf) / (limitC - tInf)));
            r.EndC = Temp(hours);
            r.Holds = r.HoldHours >= hours - 1e-4f;
            return r;
        }

        /// <summary>再生用：その時間の中身の温度。</summary>
        public static float KeepTempAt(KeepResult r, float startC, float ambientC, float hours)
        {
            float tInf = ambientC + r.ActiveW / Mathf.Max(1e-6f, r.UaWPerK);
            return tInf + (startC - tInf) * Mathf.Exp(-hours / Mathf.Max(1e-6f, r.TauH));
        }

        // ---------------- 5. 取り付けと風（strength_check） ----------------

        public struct StrengthResult
        {
            public float Kg, HoldN, NeedN, FrontAreaM2, DragN, ResistN, BlowAwayMs;
            public float? HoldRatio, WindRatio, SqueezeRatio;
            /// <summary>揺れても支えられる重さ（kg）= 取り付けの力 ÷ (g × 揺れの倍率)。取り付け具がなければ null。</summary>
            public float? HoldKg;
            public float GripN;
            public string HoldBy;
        }

        /// <summary>取り付け具の保持力（N）：くっつく機能の対象ならその取り付けの力、なければ品番の力（フックは耐荷重 × g）、品番もなければ同じ種類の中央値。</summary>
        static float HoldForce(InventionDna dna, PartSpec p)
        {
            var at = dna.Behaviors.FirstOrDefault(b => b.Type == "attach" && b.TargetPart == p.Id);
            if (at != null && at.Parameters.TryGetValue("holdForceN", out var f)) return Mathf.Max(0f, f);
            var m = p.ModelInfo;
            if (p.Type == "hook") return (m?.Spec("loadKg") ?? Median(p.Type, "loadKg") ?? 0f) * G;
            return m?.Spec("forceN") ?? Median(p.Type, "forceN") ?? 0f;
        }

        static float? Median(string type, string spec) => PartModels.TypicalSpec(type, spec);

        public static StrengthResult Strength(InventionDna dna, float windMs, float? crushN)
        {
            var r = new StrengthResult();
            Center(dna, out r.Kg);
            var att = dna.Parts.Where(p => Attachers.Contains(p.Type)).ToList();
            r.HoldN = att.Sum(p => HoldForce(dna, p));
            r.HoldBy = string.Join("・", att.Select(Name).Distinct());
            r.NeedN = r.Kg * G * BlockCoefficients.V("shakeFactor");
            if (att.Count > 0 && r.NeedN > 0f) r.HoldRatio = r.HoldN / r.NeedN;
            if (att.Count > 0) r.HoldKg = r.HoldN / (G * BlockCoefficients.V("shakeFactor"));
            // 風：抗力 F = ½ ρ Cd A v²。押さえる力は取り付け具、なければ床に置く発明の摩擦（μ m g）
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue); var max = -min;
            foreach (var p in dna.Parts) { var h = LayoutFixer.Half(p); min = Vector3.Min(min, p.Position - h); max = Vector3.Max(max, p.Position + h); }
            var size = max - min;
            r.FrontAreaM2 = Mathf.Max(size.x * size.y, size.z * size.y);
            const float rho = 1.2f;
            float cd = BlockCoefficients.V("dragCd");
            r.DragN = 0.5f * rho * cd * r.FrontAreaM2 * windMs * windMs;
            if (att.Count > 0) r.ResistN = r.HoldN;
            else if (dna.Mount == "ground" || dna.Mount == "fixed") r.ResistN = BlockCoefficients.V("groundFriction") * r.Kg * G;
            if (r.ResistN > 0f)
            {
                r.WindRatio = r.DragN > 1e-6f ? r.ResistN / r.DragN : 99f;
                r.BlowAwayMs = Mathf.Sqrt(2f * r.ResistN / Mathf.Max(1e-6f, rho * cd * r.FrontAreaM2));
            }
            // つかむ力で物がつぶれないか
            var grip = dna.FindBehavior("grip");
            if (grip != null && crushN.HasValue && crushN.Value > 0f)
            {
                r.GripN = grip.Parameters.TryGetValue("gripForceN", out var gf) ? gf : 30f;
                r.SqueezeRatio = r.GripN / crushN.Value;
            }
            return r;
        }

        // ---------------- 6. 夜道で見えるか（night_road） ----------------

        public struct NightResult
        {
            public float VisibleM, StopM, MarginM;
            public string By;
        }

        /// <summary>
        /// 夜、車の運転者から見える距離：光る部品は通知の光と同じ式（点の光が気づく照度に届く距離）、反射材・明るい色・暗い色は実験の値。
        /// 止まるのに要る距離 = 速さ × 反応時間 ＋ 速さ² ÷ (2 × 摩擦係数 × g)。
        /// </summary>
        public static NightResult Night(InventionDna dna, float speedKmh)
        {
            var r = new NightResult();
            float lumens = 0f;
            foreach (var p in dna.Parts.Where(p => p.Type == "light")) lumens = Mathf.Max(lumens, p.ModelInfo?.Spec("lumens") ?? 0f);
            foreach (var b in dna.Behaviors)
            {
                if (b.Type == "illuminate" && b.Parameters.TryGetValue("lumens", out var lm)) lumens = Mathf.Max(lumens, lm);
                if (b.Type == "alert" && b.Parameters.TryGetValue("lightLumens", out var al)) lumens = Mathf.Max(lumens, al);
            }
            float light = lumens > 0f ? AlertModel.LightRangeM(lumens, 1f) : 0f;
            bool reflector = dna.Parts.Any(p => p.Type == "reflector");
            bool bright = dna.Appearance == "lab_white" || dna.Appearance == "safety_orange";
            float passive = reflector ? BlockCoefficients.V("reflectorVisibleM") : bright ? BlockCoefficients.V("brightVisibleM") : BlockCoefficients.V("darkVisibleM");
            if (light >= passive) { r.VisibleM = light; r.By = "光る部品"; }
            else { r.VisibleM = passive; r.By = reflector ? "反射材" : bright ? "明るい色の本体" : "暗い色の本体"; }
            float v = speedKmh / 3.6f;
            r.StopM = v * BlockCoefficients.V("reactionSec") + v * v / (2f * BlockCoefficients.V("brakeFriction") * G);
            r.MarginM = r.VisibleM - r.StopM;
            return r;
        }

        // ---------------- 7. 音（noise_check） ----------------

        public struct NoiseResult
        {
            public float? OperatingDb, AlertDb, HeardM;
            public string Loudest;
            public int Sources;
            /// <summary>ファンの回転を求める風量に合わせたときの説明（風量を決める機能が無ければ null）。</summary>
            public string FanNote;
        }

        /// <summary>ファンの品番を、求める風量（m³/時）で回したときの音（1 m、dB）。最大の風量が足りない品番は null。</summary>
        public static float? FanDbAt(PartModelInfo m, float needM3h)
        {
            float max = m.Spec("airflowM3h") ?? 0f, db = m.Spec("noiseDb") ?? 0f;
            if (max <= 0f || db <= 0f || needM3h > max) return null;
            return db + BlockCoefficients.V("fanNoiseSpeedDb") * Mathf.Log10(Mathf.Max(needM3h / max, BlockCoefficients.V("fanMinSpeedRatio")));
        }

        /// <summary>ファンの最大の風量（m³/時）：品番の値か、同じ種類の中央値。</summary>
        public static float FanMaxM3h(PartSpec p) => p.ModelInfo?.Spec("airflowM3h") ?? Median("fan", "airflowM3h") ?? 0f;

        /// <summary>
        /// ファンごとの、求める風量（m³/時）。吸い込む・空気をきれいにするは風量の値、風を送るは 吹き出しの風速 × 口の面積。
        /// 機能の相手がファンならそのファン、ほかの部品（吸い込み口・フィルター）なら、相手にされていないファンが最大の風量の比で分ける。
        /// 風量を決める機能が無いファンは入れない（最大の回転とみなす）。
        /// </summary>
        public static Dictionary<string, float> FanNeedM3h(InventionDna dna) =>
            FanShares(dna).ToDictionary(kv => kv.Key, kv => kv.Value.Sum(x => x.M3h));

        /// <summary>ファンが受け持つ風：どの機能の風を、何 m³/時 受け持つか（分け方は <see cref="FanNeedM3h"/> と同じ）。</summary>
        public struct FanShare { public BehaviorSpec Behavior; public float M3h; }

        /// <summary>ファンごとの、受け持つ機能の風（<see cref="FanNeedM3h"/> の内訳。電力を機能ごとに分けるのに使う。2026-12-09）。</summary>
        public static Dictionary<string, List<FanShare>> FanShares(InventionDna dna)
        {
            var fans = dna.Parts.Where(p => p.Type == "fan").ToList();
            var shares = new Dictionary<string, List<FanShare>>();
            if (fans.Count == 0) return shares;
            void Add(string id, BehaviorSpec b, float q)
            {
                if (!shares.TryGetValue(id, out var list)) shares[id] = list = new List<FanShare>();
                list.Add(new FanShare { Behavior = b, M3h = q });
            }
            var shared = new List<FanShare>();
            float P(BehaviorSpec b, string k, float d) => b.Parameters.TryGetValue(k, out var v) ? v : d;
            foreach (var b in dna.Behaviors)
            {
                var target = b.TargetPart != null ? dna.FindPart(b.TargetPart) : null;
                float q;
                if (b.Type == "vacuum") q = P(b, "airflowM3h", 40f);
                else if (b.Type == "purify_air") q = P(b, "airflowM3h", 120f);
                else if (b.Type == "blow_air" || b.Type == "dry" && target?.Type == "fan")
                {
                    float d = target != null ? BlockParts.FaceDiameter(target) : 0.08f;
                    q = P(b, "airSpeed", b.Type == "dry" ? 0.5f : 4f) * Mathf.PI * d * d * 0.25f * 3600f;
                }
                else continue;
                if (target != null && target.Type == "fan") Add(target.Id, b, Mathf.Max(0f, q));
                else shared.Add(new FanShare { Behavior = b, M3h = Mathf.Max(0f, q) });
            }
            if (shared.Sum(x => x.M3h) > 0f)
            {
                var free = fans.Where(f => !shares.ContainsKey(f.Id)).ToList();
                if (free.Count == 0) free = fans;
                float total = free.Sum(FanMaxM3h);
                foreach (var f in free)
                    foreach (var s in shared)
                        Add(f.Id, s.Behavior, total > 0f ? s.M3h * FanMaxM3h(f) / total : s.M3h / free.Count);
            }
            return shares;
        }

        /// <summary>
        /// ファンを、求める風量（m³/時）で回したときの電力（W。2026-12-09、D-94）：品番の電力（最大の回転。品番が無ければ同じ種類の上側の中央値）×
        /// 回転数の比の 3 乗（ファンの相似則。風量は回転数に、電力は回転数の 3 乗に比例する。回転の比は音と同じで、下げられるのは fanMinSpeedRatio まで、最大を超えれば最大）。
        /// </summary>
        public static float FanWattsAt(PartSpec fan, float needM3h)
        {
            float rated = fan.ModelInfo?.Spec("powerW") ?? Median("fan", "powerW") ?? 0f, max = FanMaxM3h(fan);
            if (rated <= 0f || max <= 0f) return 0f;
            float ratio = Mathf.Clamp(needM3h / max, BlockCoefficients.V("fanMinSpeedRatio"), 1f);
            return rated * ratio * ratio * ratio;
        }

        /// <summary>
        /// モーターで物を動かす機能（もむ・拭く・流して運ぶ・回す・開け閉め・吊り上げる・出す）。機能の対象が別の部品（もみ玉など）でも、
        /// 発明にモーターがあれば、そのモーターが動いて音を出すとみなす（音の計算だけ。電力は機能の値で数えているので変えない。2026-12-07）。
        /// </summary>
        static readonly HashSet<string> MotorDriven = new HashSet<string> { "massage", "scrub", "convey", "rotate_table", "open_close", "hoist", "dispense", "wash", "stir" };

        /// <summary>防音材で囲める、音を出す部品（風を出す物と、物を載せて動く物は囲めない。2026-12-27、D-120）。</summary>
        public static readonly HashSet<string> Enclosable = new HashSet<string> { "motor", "pump", "winch" };

        /// <summary>モーターで回る部品（回転台・リフト・コンベア・ウインチ）のうち、音の値が無い品番。</summary>
        public static bool DrivenByMotor(PartSpec p) =>
            (p.Type == "winch" || p.Type == "conveyor" || p.Type == "turntable" || p.Type == "scissor_lift") && !EnergyModel.IsManual(p) && !((p.ModelInfo?.Spec("noiseDb") ?? 0f) > 0f);

        /// <summary>音の値が無いモーターの音（品番の中央値）。</summary>
        public static float TypicalMotorDb => Median("motor", "noiseDb") ?? 66f;

        /// <summary>動いて音を出しているモーターか（動かす物が無いモーターは数えない）。ほかの種類は true。</summary>
        public static bool MakesNoise(InventionDna dna, PartSpec p) =>
            p.Type != "motor" || EnergyModel.IsMoved(dna, p) || dna.Behaviors.Any(b => MotorDriven.Contains(b.Type));

        /// <summary>
        /// コンベア・ウインチを、品番のいちばん速い速さより遅く動かすときの音の変わり方（dB、0 以下。2026-12-27、D-120）：
        /// driveNoiseSpeedDb × log10(速さの比)。比は driveMinSpeedRatio まで。品番の音か速さが無ければ null。
        /// </summary>
        public static float? DriveSlowDb(InventionDna dna, PartSpec p)
        {
            var (type, key) = p.Type == "conveyor" ? ("convey", "beltSpeed") : p.Type == "winch" ? ("hoist", "speed") : (null, null);
            float max = p.ModelInfo?.Spec("speedMs") ?? 0f;
            var b = type == null ? null : dna.FindBehavior(type);
            if (b == null || max <= 0f || !((p.ModelInfo.Spec("noiseDb") ?? 0f) > 0f) || !b.Parameters.TryGetValue(key, out float v)) return null;
            return BlockCoefficients.V("driveNoiseSpeedDb") * Mathf.Log10(Mathf.Clamp(v / max, BlockCoefficients.V("driveMinSpeedRatio"), 1f));
        }

        /// <summary>
        /// 部品をまるごと囲む防音材の箱で下がる音（dB。囲まれていなければ 0）：音をさえぎる機能と同じ式（HushModel.PanelDb）で、
        /// 箱の面の重さと、囲える割合（block_sound の coverPct。機能が無ければその既定値）から出す。モーターの音は 500 Hz とみなす。
        /// </summary>
        public static float HushedDb(InventionDna dna, PartSpec p)
        {
            if (!Enclosable.Contains(p.Type)) return 0f;
            var box = dna.Parts.FirstOrDefault(q => q != p && q.Type == "sound_panel" && Inside(p, q));
            if (box == null) return 0f;
            var m = MassModel.Part(box);
            float cover = dna.GetParameter("block_sound", "coverPct", LabCatalog.Behavior("block_sound")?.Param("coverPct")?.Default ?? 90f);
            return HushModel.PanelDb(m.Kg / Mathf.Max(1e-4f, m.AreaM2), 500f, cover);
        }

        /// <summary>
        /// 動く音（1 m、dB）：動く部品の音の大きさを足し合わせる L = 10 log10(Σ 10^(Li/10))。知らせる音は騒音の中で聞こえる距離。
        /// ファンは、品番の音（最大の回転）を、求める風量に合わせた回転で出し直す：風量は回転数に比例し、音は fanNoiseSpeedDb × log10(回転数の比) 変わる
        /// （2026-12-07。下げられるのは fanMinSpeedRatio まで。求める風量が最大を超えるときは最大の回転のまま）。
        /// </summary>
        public static NoiseResult Noise(InventionDna dna, float ambientDb)
        {
            var r = new NoiseResult();
            double sum = 0; float loud = 0f;
            var fanNeed = FanNeedM3h(dna);
            var slowed = new List<string>();
            var shortOf = new List<string>();
            var hushed = new List<string>();
            var slowDrive = new List<string>();
            bool ownMotor = dna.Parts.Any(p => p.Type == "motor" && MakesNoise(dna, p));
            foreach (var p in dna.Parts)
            {
                float? db = null;
                switch (p.Type)
                {
                    case "motor": case "fan":
                        if (!MakesNoise(dna, p)) break;
                        db = p.ModelInfo?.Spec("noiseDb") ?? Median(p.Type, "noiseDb");
                        if (p.Type == "fan" && db.HasValue && fanNeed.TryGetValue(p.Id, out var need))
                        {
                            float max = FanMaxM3h(p);
                            if (max <= 0f) break;
                            if (need > max) { shortOf.Add($"{Name(p)}（求める {Inv(need, "0")} m³/時、最大 {Inv(max, "0")} m³/時）"); break; }
                            float ratio = Mathf.Max(need / max, BlockCoefficients.V("fanMinSpeedRatio"));
                            float change = BlockCoefficients.V("fanNoiseSpeedDb") * Mathf.Log10(ratio);
                            db += change;
                            slowed.Add($"{Name(p)} 最大の {Inv(ratio * 100f, "0")} %（{Inv(change, "0.0")} dB）");
                        }
                        break;
                    case "thruster": db = BlockCoefficients.V("thrusterNoiseDb"); break;
                    // 2026-12-01：機能 第3弾。モーターで動く部品は、動かす機能があるときモーターと同じ音で数える
                    case "winch": case "conveyor": case "turntable": case "scissor_lift":
                        if (!EnergyModel.IsMoved(dna, p) || EnergyModel.IsManual(p)) break; // 手巻きのウインチはモーターの音がしない（2026-12-27）
                        // 音の値が無い品番は、回しているモーターの音で数える。モーターが別の部品としてあれば、そちらで数えている（二重に数えない。2026-12-27）
                        if (DrivenByMotor(p) && ownMotor) break;
                        db = p.ModelInfo?.Spec("noiseDb") ?? Median("motor", "noiseDb");
                        if (DriveSlowDb(dna, p) is float less && less < 0f) { db += less; slowDrive.Add($"{Name(p)} {Inv(less, "0.0")} dB"); }
                        break;
                    case "pump": db = BlockCoefficients.V("pumpNoiseDb"); break;
                    // 2026-12-25：換気フード（ファン入りの品番）
                    case "range_hood": if (!EnergyModel.IsManual(p)) db = p.ModelInfo?.Spec("noiseDb") ?? Median("range_hood", "noiseDb"); break;
                }
                if (!db.HasValue || db.Value <= 0f) continue;
                float cut = HushedDb(dna, p);
                if (cut > 0f) { db -= cut; hushed.Add($"{PartNames.Label(dna, p)} −{Inv(cut, "0.0")} dB"); }
                r.Sources++;
                sum += System.Math.Pow(10, db.Value / 10.0);
                if (db.Value > loud) { loud = db.Value; r.Loudest = Name(p); }
            }
            if (r.Sources > 0) r.OperatingDb = (float)(10.0 * System.Math.Log10(sum));
            var notes = new List<string>();
            if (slowed.Count > 0)
                notes.Add($"ファンの回転を、求める風量に合わせて下げた：{string.Join("、", slowed)}。音は {Inv(BlockCoefficients.V("fanNoiseSpeedDb"), "0")} × log10(回転数の比) dB、電力は回転数の比の 3 乗で変わる（ASHRAE・AMCA の相似則。下げられるのは最大の {Inv(BlockCoefficients.V("fanMinSpeedRatio") * 100f, "0")} % まで）");
            if (shortOf.Count > 0)
                notes.Add($"求める風量が最大の風量を超えるので、最大の回転の音のまま：{string.Join("、", shortOf)}");
            if (slowDrive.Count > 0)
                notes.Add($"いちばん速いときより遅く動かすので、音を下げた：{string.Join("、", slowDrive)}（{Inv(BlockCoefficients.V("driveNoiseSpeedDb"), "0")} × log10(速さの比)。大きいコンベアの実測より控えめにした目安）");
            if (hushed.Count > 0)
                notes.Add($"防音材で囲んだ部品の音を下げた：{string.Join("、", hushed)}（面の重さの式。すき間から漏れる音を含む。中にこもる熱は計算していない）");
            if (notes.Count > 0) r.FanNote = string.Join("。", notes);
            float alert = 0f;
            var al = dna.FindBehavior("alert");
            if (al != null && al.Parameters.TryGetValue("loudnessDb", out var ld)) alert = ld;
            var voice = dna.FindBehavior("play_audio");
            if (voice != null && voice.Parameters.TryGetValue("loudnessDb", out var vd)) alert = Mathf.Max(alert, vd);
            foreach (var p in dna.Parts.Where(p => p.Type == "speaker")) alert = Mathf.Max(alert, p.ModelInfo?.Spec("db") ?? 0f);
            if (alert > 0f) { r.AlertDb = alert; r.HeardM = AlertModel.SoundRangeM(alert, ambientDb); }
            return r;
        }

        // ---------------- 8. 段差（terrain_course） ----------------

        public struct StepResult
        {
            public bool Ground;
            public float MaxStepM, ClearanceM, WheelLimitM;
            public string By;
        }

        /// <summary>
        /// 越えられる段差：車輪は、段の角で滑らずに乗り上がれる高さ h = r (1 − 1/√(1+μ²))（自分で回る車輪）。
        /// クローラーは高さ × crawlerStepRatio、脚は長さ × legStepRatio。車輪以外の部品の底が段差より低いと、底がつかえる。
        /// </summary>
        public static StepResult Step(InventionDna dna)
        {
            var r = new StepResult { Ground = dna.Mount == "ground" };
            if (!r.Ground || dna.Parts.Count == 0) return r;
            float mu = BlockCoefficients.V("wheelStepFriction");
            float best = 0f;
            foreach (var p in dna.Parts)
            {
                var h = LayoutFixer.Half(p);
                float s = 0f;
                if (p.Type == "wheel" || p.Type == "caster") s = Mathf.Min(h.y, h.z) * (1f - 1f / Mathf.Sqrt(1f + mu * mu));
                else if (p.Type == "crawler") s = h.y * 2f * BlockCoefficients.V("crawlerStepRatio");
                else if (p.Type == "leg") s = h.y * 2f * BlockCoefficients.V("legStepRatio");
                if (s > best) { best = s; r.By = Name(p); }
            }
            r.WheelLimitM = best;
            var movers = new HashSet<string> { "wheel", "caster", "crawler", "leg" };
            float floor = dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y);
            var others = dna.Parts.Where(p => !movers.Contains(p.Type) && p.Type != "canopy").ToList();
            r.ClearanceM = others.Count > 0 ? others.Min(p => p.Position.y - LayoutFixer.Half(p).y) - floor : 1f;
            r.MaxStepM = Mathf.Max(0f, Mathf.Min(best, r.ClearanceM));
            return r;
        }
    }
}
