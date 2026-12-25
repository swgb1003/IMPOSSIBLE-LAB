using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 電池の持ち（1日使う：daily_use）。式は docs/blocks.md 9章、決めたことは docs/DECISIONS.md D-45。
    /// 部品の消費電力・電池の容量・太陽電池の発電は品番の値を使い、品番のない部品は機能の値か、同じ種類の品番の中央値で見積もる。
    /// 使っている間ずっと動く部品（照明・センサーなど）と、必要なときだけ動く部品（モーターなど）に分け、後者は「動いている割合」だけ電力を使う。
    /// 動作プログラムで入り切りする機能の部品は、照明でも必要なときだけ動く部品として数える。動かす機能のないモーター・脚などは数えない。
    /// ゲーム・教育向けの簡易モデルで、実際の電池の持ちの予測ではない。
    /// </summary>
    public static class EnergyModel
    {
        /// <summary>使っている間ずっと動く部品の種類。</summary>
        public static readonly HashSet<string> Continuous = new HashSet<string> { "light", "display", "sensor", "radio", "heater", "cooler", "fan", "pump", "atomizer", "projector",
            // 2026-12-25：分野の電気部品
            "hot_plate", "induction_coil", "steam_maker", "range_hood", "dimming_film", "control_board", "antenna", "memory_card", "braille_display", "keyboard_keys" };
        /// <summary>必要なときだけ動く部品の種類。</summary>
        public static readonly HashSet<string> Intermittent = new HashSet<string> { "motor", "leg", "thruster", "latch", "valve", "vibrator", "speaker", "dispenser",
            "winch", "conveyor", "turntable", "solenoid", "scissor_lift",
            "stirrer", "screw_prop", "clutch", "sma_wire", "code_lock", "emergency_bell", "relay", "joystick" };
        /// <summary>電気を作る・取り込む部品の種類（手回し発電機・圧電板・電源プラグ。2026-12-01、機能 第3弾）。電気部品だが電力は使わない。</summary>
        public static readonly HashSet<string> Sources = new HashSet<string> { "hand_generator", "piezo", "power_plug",
            // 2026-12-25：風車・水車と、電気を通す・切るだけの部品
            "wind_turbine", "water_wheel", "fuse", "motor_driver", "voltage_converter", "charge_controller", "thermostat", "emergency_stop" };
        /// <summary>電気を使うが品番がなく、電力を見積もれない種類。</summary>
        public static readonly HashSet<string> Unmodeled = new HashSet<string> { "stabilizer" };
        /// <summary>電気をためる部品の種類。</summary>
        public static readonly HashSet<string> Storage = new HashSet<string> { "battery", "capacitor" };
        public const string Solar = "solar";
        /// <summary>電気を使う機能（部品の種類によらず、機能の値から電力が分かる）。</summary>
        static readonly string[] PoweredBehaviors = { "heat", "cool", "illuminate", "detect",
            "spray_water", "blow_air", "show_display", "play_audio", "notify_phone", "navigate", "open_close",
            "vacuum", "scrub", "purify_air", "humidify", "dispense", "massage", "hoist", "convey", "rotate_table",
            "heat_cook", "stir", "propel_water" };
        /// <summary>電気を使うかが作りで決まる機能（手で開ける開け閉め・モーターのない拭き掃除・帆で進む・蛇口につなぐ水は使わない）。</summary>
        static readonly HashSet<string> ConditionalPower = new HashSet<string> { "open_close", "scrub", "propel_water", "stir" };
        /// <summary>必要なときだけ電気を使う機能（話す・振動する・開け閉めする・出す間だけ）。</summary>
        static readonly HashSet<string> IntermittentBehaviors = new HashSet<string> { "play_audio", "navigate", "open_close", "dispense", "hoist", "stir", "propel_water" };
        /// <summary>部品を動かす機能（対象の部品を決めなくても、モーター・脚・推進ユニットを使う）。</summary>
        static readonly HashSet<string> MovingBehaviors = new HashSet<string> { "follow_user", "avoid_obstacle", "carry_load", "hover", "move_forward", "stabilize", "follow_head", "grip", "lift_load", "drive", "wash", "stir", "propel_water" };
        static readonly HashSet<string> Movers = new HashSet<string> { "motor", "leg", "thruster" };
        /// <summary>1日の流れ（再生用）：使い始める時刻と、日なたに出る時刻。</summary>
        public const float UseStartHour = 8f, SunStartHour = 10f;
        /// <summary>充電1回で使える日数の上限（発電で足りるときもこの値）。</summary>
        public const float MaxDays = 365f;
        public const float MaxHours = 10000f;

        public enum Source { Model, Behavior, TypeMedian, Mass }

        /// <summary>Switched：動作プログラムで入り切りするので、ずっと動く種類でも必要なときだけ動く部品として数えた。</summary>
        public struct Consumer { public string PartId, Type; public float Watts; public bool Continuous, Switched; public Source From; }
        public struct Store { public string PartId; public float Wh; public Source From; }

        public sealed class Result
        {
            /// <summary>使っている間の平均電力（W）。</summary>
            public float UsePowerW;
            /// <summary>1日に使う電力量（Wh）。</summary>
            public float DailyWh;
            /// <summary>1日の発電量（Wh）。</summary>
            public float SolarWh, SolarRatedW;
            /// <summary>手回し・圧電で 1 日に作る電力量（Wh。2026-12-01）。</summary>
            public GenerateResult Gen;
            public float GenWh => Gen.Wh;
            /// <summary>電源プラグでコンセントから電気を取る（電池の持ちは制限にならない）。</summary>
            public bool Plugged;
            /// <summary>電池の容量（Wh）と、そのうち使える分。</summary>
            public float NominalWh, UsableWh;
            /// <summary>電池で動ける時間（使っている間、時間）。</summary>
            public float BatteryHours;
            /// <summary>充電1回で使える日数（発電で足りるときは MaxDays）。</summary>
            public float ChargeDays;
            public bool NoBattery, SelfSufficient;
            /// <summary>満充電で使い始めて、1日の使う時間の途中で電池が切れる（使い始めからの時間）。</summary>
            public float? RunsOutAfterHours;
            public float HoursPerDay, ActiveRatio, SunHours;
            public readonly List<Consumer> Consumers = new List<Consumer>();
            public readonly List<Store> Stores = new List<Store>();
            /// <summary>電気を使うのに電力を見積もれなかった部品の id。</summary>
            public readonly List<string> Unknown = new List<string>();
            /// <summary>動かす機能がないので電力を数えなかった部品の id（モーター・脚など）。</summary>
            public readonly List<string> Idle = new List<string>();
            /// <summary>再生用：0〜24 時の電池の残り（%、0.1 時間ごと）。</summary>
            public float[] PercentByTenthHour = new float[0];

            public float PercentAt(float hour)
            {
                var a = PercentByTenthHour;
                if (a.Length == 0) return 0f;
                float x = Mathf.Clamp(hour * 10f, 0f, a.Length - 1);
                int i = Mathf.Min((int)x, a.Length - 2);
                return i < 0 ? a[0] : Mathf.Lerp(a[i], a[i + 1], x - i);
            }
        }

        /// <summary>電気を使う部品か機能がある（1日使う実験で測れる）。</summary>
        public static bool UsesPower(InventionDna dna) =>
            dna != null && (dna.Parts.Any(p => !IsManual(p) && (Continuous.Contains(p.Type) || FieldPowered(p) || (Intermittent.Contains(p.Type) && (p.Type != "leg" || IsMoved(dna, p))) || Unmodeled.Contains(p.Type)))
                            || dna.Behaviors.Any(b => PoweredBehaviors.Contains(b.Type) && !IsManual(dna.FindPart(b.TargetPart ?? "")) && !TapWater(dna, b) && (!ConditionalPower.Contains(b.Type) || BehaviorWatts(dna, b).HasValue)));

        static Dictionary<string, float> _medianPower, _medianCapacity;

        /// <summary>同じ種類の品番の仕様の中央値（品番がなければ null）。</summary>
        public static float? TypeMedian(string type, string spec)
        {
            var cache = spec == "powerW" ? (_medianPower ?? (_medianPower = new Dictionary<string, float>()))
                      : spec == "capacityWh" ? (_medianCapacity ?? (_medianCapacity = new Dictionary<string, float>())) : null;
            if (cache != null && cache.TryGetValue(type, out var hit)) return hit > 0f ? hit : (float?)null;
            var values = PartModels.OfType(type).Select(m => m.Spec(spec) ?? 0f).Where(v => v > 0f).OrderBy(v => v).ToList();
            float med = values.Count == 0 ? 0f : values.Count % 2 == 1 ? values[values.Count / 2] : 0.5f * (values[values.Count / 2 - 1] + values[values.Count / 2]);
            if (cache != null) cache[type] = med;
            return med > 0f ? med : (float?)null;
        }

        /// <summary>動作プログラムで入り切りする機能（set_behavior の対象）。</summary>
        public static bool Switched(InventionDna dna, string behaviorType) =>
            dna?.Program != null && dna.Program.Rules.Any(r => r.Enabled && r.Do.Any(a => a.Action == ProgramAction.SetBehavior && a.Behavior == behaviorType));

        /// <summary>
        /// 必要なときだけ動く部品に、動かすものがあるか：対象にする機能・その部品の関節、
        /// モーター・脚・推進ユニットは部品を動かす機能（走行・浮遊など）、モーターはほかの部品の関節も。
        /// </summary>
        public static bool IsMoved(InventionDna dna, PartSpec p) =>
            dna.Behaviors.Any(b => b.TargetPart == p.Id) || p.Joint != null
            || (Movers.Contains(p.Type) && dna.Behaviors.Any(b => MovingBehaviors.Contains(b.Type)))
            || (p.Type == "motor" && dna.Parts.Any(x => x.Joint != null));

        /// <summary>
        /// 部品の消費電力：加温・冷却の機能の電力 → 品番の消費電力 → 照明・検知の機能の値 → 同じ種類の品番の中央値 の順。
        /// 電気を使わない部品と、動かす機能のない「必要なときだけ動く部品」は null。対象にする機能を動作プログラムで入り切りする部品は Switched。
        /// </summary>
        public static Consumer? PartPower(InventionDna dna, PartSpec p)
        {
            var c = PartPowerRaw(dna, p);
            if (!c.HasValue) return null;
            var v = c.Value;
            if (v.Continuous && dna.Behaviors.Any(b => b.TargetPart == p.Id && Switched(dna, b.Type))) { v.Continuous = false; v.Switched = true; }
            return v;
        }

        /// <summary>手で動かす品番（手巻きウインチなど。電気を使わない。2026-12-01）。</summary>
        public static bool IsManual(PartSpec p) => (p?.ModelInfo?.Spec("manual") ?? 0f) > 0.5f || PassiveModel(p);

        /// <summary>電気部品の種類だが、電気を使わない品番（ダイヤル錠・すべって力を逃がすクラッチ・ファンの無い吸い込み口。2026-12-25）。</summary>
        static bool PassiveModel(PartSpec p) => p?.ModelInfo != null && LabCatalog.IsFieldPart(p.Type) && (Continuous.Contains(p.Type) || Intermittent.Contains(p.Type))
            && !((p.ModelInfo.Spec("powerW") ?? 0f) > 0f) && !((p.ModelInfo.Spec("voltageV") ?? 0f) > 0f);

        /// <summary>電気を使わない種類の中の、電気を使う品番（たたくと合図が出るパッドなど。2026-12-25）。</summary>
        public static bool FieldPowered(PartSpec p) => p?.ModelInfo != null && LabCatalog.IsFieldPart(p.Type) && !Sources.Contains(p.Type) && !Continuous.Contains(p.Type) && !Intermittent.Contains(p.Type)
            && (p.ModelInfo.Spec("powerW") ?? 0f) > 0f;

        /// <summary>蛇口につなぐ水（シャワー・蛇口のアダプター）：ポンプが無ければ、水道の圧力で出るので電気を使わない。</summary>
        public static bool TapWater(InventionDna dna, BehaviorSpec b)
        {
            if (b?.Type != "spray_water" || dna.Parts.Any(x => x.Type == "pump")) return false;
            var t = dna.FindPart(b.TargetPart ?? "")?.Type;
            return t == "shower_head" || t == "faucet_adapter";
        }

        static Consumer? PartPowerRaw(InventionDna dna, PartSpec p)
        {
            if (IsManual(p)) return null;
            bool cont = Continuous.Contains(p.Type) || FieldPowered(p), inter = Intermittent.Contains(p.Type);
            if (inter && !IsMoved(dna, p)) return null;
            // 植物に水をやるだけのポンプは、足りなくなったときだけ動く（2026-12-25）
            bool allTime = cont && !(p.Type == "pump" && dna.FindBehavior("grow") != null && !dna.Behaviors.Any(b => b.TargetPart == p.Id || b.Type == "spray_water"));
            var targeting = dna.Behaviors.Where(b => b.TargetPart == p.Id).ToList();
            var thermal = targeting.FirstOrDefault(b => b.Type == "heat" || b.Type == "cool" || b.Type == "heat_cook");
            if (thermal != null && thermal.Parameters.TryGetValue("powerW", out float tw))
                return new Consumer { PartId = p.Id, Type = p.Type, Watts = Mathf.Max(0f, tw), Continuous = true, From = Source.Behavior };
            // 風を送る・吸い込む・空気をきれいにする風を受け持つファンは、回す回転と機能の式から数える（FanWatts。2026-12-09、D-94）
            if (p.Type == "fan" && FanWatts(dna, p, out var fanFrom) is float fw)
                return new Consumer { PartId = p.Id, Type = p.Type, Watts = fw, Continuous = true, From = fanFrom };
            if (!cont && !inter)
            {
                // 電気を使わない種類の部品でも、対象にする機能の値から電力が分かれば数える（もみ玉・ブラシ・吸い込み口・ノズルなど。2026-12-01）
                foreach (var b in targeting)
                {
                    var bw = BehaviorWatts(dna, b);
                    if (bw.HasValue) return new Consumer { PartId = p.Id, Type = p.Type, Watts = bw.Value, Continuous = !IntermittentBehaviors.Contains(b.Type), From = Source.Behavior };
                }
                return null;
            }
            var model = p.ModelInfo;
            float? mw = model?.Spec("powerW");
            if (mw.HasValue && mw.Value > 0f) return new Consumer { PartId = p.Id, Type = p.Type, Watts = mw.Value, Continuous = allTime, From = Source.Model };
            var lamp = targeting.FirstOrDefault(b => b.Type == "illuminate");
            if (lamp != null) return new Consumer { PartId = p.Id, Type = p.Type, Watts = LampWatts(lamp), Continuous = true, From = Source.Behavior };
            foreach (var b in targeting)
            {
                var bw = BehaviorWatts(dna, b);
                if (bw.HasValue) return new Consumer { PartId = p.Id, Type = p.Type, Watts = bw.Value, Continuous = !IntermittentBehaviors.Contains(b.Type), From = Source.Behavior };
            }
            if (targeting.Any(b => b.Type == "detect")) return new Consumer { PartId = p.Id, Type = p.Type, Watts = BlockCoefficients.V("detectPowerW"), Continuous = true, From = Source.Behavior };
            var med = TypeMedian(p.Type, "powerW");
            if (med.HasValue) return new Consumer { PartId = p.Id, Type = p.Type, Watts = med.Value, Continuous = allTime, From = Source.TypeMedian };
            return null;
        }

        static float Param(BehaviorSpec b, string key, float fallback) => b.Parameters.TryGetValue(key, out var v) ? v : fallback;

        /// <summary>
        /// 機能 第1弾の追加（2026-12-01）の電力：機能の値から式で出す（docs/blocks.md 15章）。品番の消費電力がある部品は品番の値を先に使う。
        /// 水を出す機能は、ポンプの部品があればポンプの電力で数える（二重に数えない）。手で開ける開け閉めは電気を使わない。
        /// </summary>
        public static float? BehaviorWatts(InventionDna dna, BehaviorSpec b)
        {
            var target = b.TargetPart != null ? dna.FindPart(b.TargetPart) : null;
            switch (b.Type)
            {
                case "spray_water":
                    if (TapWater(dna, b)) return null;
                    if (target?.Type != "pump" && dna.Parts.Any(x => x.Type == "pump")) return null;
                    return SprayModel.Evaluate(Param(b, "flowLpm", 2f), Param(b, "pressureKPa", 150f), Param(b, "sprayDeg", 30f), Param(b, "aimDeg", 20f), 0.5f).PowerW;
                case "blow_air":
                    if (target?.Type != "fan" && dna.Parts.Any(x => x.Type == "fan")) return null; // 風を受け持つファンで数える（FanWatts）
                    return AirFormulaWatts(dna, b);
                case "show_display":
                    if (target?.Type == "projector") return ProjectorModel.Lumens(target) / BlockCoefficients.V("projectorLmPerW");
                    return ScreenModel.Evaluate(Param(b, "charHeightMm", 20f), Param(b, "brightnessNits", 400f), 0f, target != null ? BlockParts.FaceArea(target) : 0.003f).PowerW;
                case "play_audio": return VoiceModel.PowerW(Param(b, "loudnessDb", 70f));
                case "notify_phone": return RadioModel.Evaluate(Param(b, "txPowerDbm", 0f), Param(b, "sendPerHour", 60f), 1f, 0).PowerW;
                case "navigate": return Mathf.Max(0f, Param(b, "vibrationG", 1f)) * BlockCoefficients.V("vibratorWPerG");
                case "open_close":
                    // 関節の駆動部が別の部品としてあれば、その部品で数える（二重に数えない）
                    if (target?.Type != "motor" && dna.Parts.Any(x => x.Type == "motor")) return null;
                    return Param(b, "triggerM", 1f) > 0f ? BlockCoefficients.V("jointMotorPowerW") : (float?)null;
                // 2026-12-01：機能 第2弾（docs/blocks.md 16章）
                case "vacuum":
                case "purify_air":
                    if (target?.Type != "fan" && dna.Parts.Any(x => x.Type == "fan")) return null; // 風を受け持つファンで数える（FanWatts）
                    return AirWatts(dna, b);
                case "scrub":
                    if (!dna.Parts.Any(x => x.Type == "motor")) return null; // 手で動かす
                    return ScrubModel.Evaluate(Param(b, "pressN", 10f), 0.01f, 0.2f, 0.3f, 1f, 1f, 1f, true).PowerW;
                case "humidify": return HumidifyModel.Evaluate(Param(b, "mistMlH", 300f), 30f, 30f, 1f).PowerW;
                case "dispense": return BlockCoefficients.V("jointMotorPowerW");
                case "massage": return MassageModel.Evaluate(Param(b, "pressN", 30f), 0.04f).PowerW;
                // 2026-12-01：機能 第3弾（docs/blocks.md 17章）
                case "hoist": return Mathf.Max(0f, Param(b, "maxLoadKg", 20f)) * RealityModel.Gravity * Mathf.Max(0f, Param(b, "speed", 0.15f)) / BlockCoefficients.V("liftEfficiency");
                case "convey": return ConveyModel.Evaluate(Param(b, "beltSpeed", 0.2f), Param(b, "inclineDeg", 0f), ConveyModel.LengthM(target), 0.5f, 0.15f, 20f, 10f).PowerW;
                case "rotate_table": return TypeMedian("turntable", "powerW") ?? BlockCoefficients.V("jointMotorPowerW");
                // 2026-12-25：分野の機能（docs/blocks.md 18章）
                case "heat_cook": return Mathf.Max(0f, Param(b, "powerW", 500f));
                case "stir": return target?.Type != "motor" && dna.Parts.Any(x => x.Type == "motor") ? (float?)null : TypeMedian("stirrer", "powerW") ?? BlockCoefficients.V("jointMotorPowerW");
                case "propel_water": return target?.Type == "sail" ? (float?)null : Mathf.Max(0f, Param(b, "thrustN", 8f)) * Mathf.Max(0.3f, Param(b, "speedLimit", 1f)) / BlockCoefficients.V("screwEfficiency");
                case "dry": return target?.Type == "fan" ? AirFormulaWatts(dna, b) : (float?)null;
                default: return null;
            }
        }

        /// <summary>
        /// ファンの電力（W。2026-12-09、D-94）：受け持つ風量で回す電力（<see cref="CheckModels.FanWattsAt"/>：品番の電力 × 回転数の比の 3 乗）と、
        /// 受け持つ機能の式の電力（風を起こすのに要る力 ÷ ファンの効率。機能の風のうち受け持つ割合の分。フィルターや吸い込み口の抵抗を含む）の大きい方。
        /// 風を決める機能が無いファンは null（品番の電力か、同じ種類の中央値で数える）。
        /// </summary>
        public static float? FanWatts(InventionDna dna, PartSpec fan, out Source from, Dictionary<string, List<CheckModels.FanShare>> shares = null)
        {
            from = Source.Behavior;
            shares = shares ?? CheckModels.FanShares(dna);
            if (fan == null || !shares.TryGetValue(fan.Id, out var mine) || mine.Count == 0) return null;
            float formula = 0f;
            foreach (var s in mine)
            {
                float total = shares.Values.SelectMany(l => l).Where(x => x.Behavior == s.Behavior).Sum(x => x.M3h);
                if (total > 0f) formula += AirFormulaWatts(dna, s.Behavior) * s.M3h / total;
            }
            float spin = CheckModels.FanWattsAt(fan, mine.Sum(x => x.M3h));
            if (spin >= formula) from = fan.ModelInfo?.Spec("powerW") != null ? Source.Model : Source.TypeMedian;
            return Mathf.Max(spin, formula);
        }

        /// <summary>
        /// 風を起こす機能の電力（実験の「機能の消費電力」。2026-12-09）：その機能の風を受け持つファンの電力（<see cref="FanWatts"/>）を、
        /// ファンが受け持つ風量のうちこの機能の分の割合で足す。ファンが無ければ式の値 <paramref name="formulaW"/>。
        /// </summary>
        public static float AirBehaviorWatts(InventionDna dna, BehaviorSpec b, float formulaW)
        {
            if (b == null) return formulaW;
            var shares = CheckModels.FanShares(dna);
            float w = 0f; bool any = false;
            foreach (var kv in shares)
            {
                float need = kv.Value.Sum(x => x.M3h), mine = kv.Value.Where(x => x.Behavior == b).Sum(x => x.M3h);
                if (mine <= 0f || need <= 0f) continue;
                if (FanWatts(dna, dna.FindPart(kv.Key), out _, shares) is float fw) { w += fw * mine / need; any = true; }
            }
            return any ? w : formulaW;
        }

        /// <summary>風を起こす機能の、式の電力（W）：風を送るは吹き出しの風の運動エネルギー、吸い込む・空気をきれいにするは風量 × 圧力。どれも ÷ ファンの効率。</summary>
        static float AirFormulaWatts(InventionDna dna, BehaviorSpec b)
        {
            if (b.Type != "blow_air" && b.Type != "dry") return AirWatts(dna, b);
            var target = b.TargetPart != null ? dna.FindPart(b.TargetPart) : null;
            return BreezeModel.Evaluate(Param(b, "airSpeed", b.Type == "dry" ? 0.5f : 4f), target != null ? BlockParts.FaceDiameter(target) : 0.08f, 1f).PowerW;
        }

        /// <summary>吸い込む・空気をきれいにする機能の、風を起こす電力（W）。</summary>
        static float AirWatts(InventionDna dna, BehaviorSpec b)
        {
            var target = b.TargetPart != null ? dna.FindPart(b.TargetPart) : null;
            if (b.Type == "purify_air")
            {
                AirCleanModel.FilterSpec(target, out float eff, out float pa);
                return AirCleanModel.Evaluate(Param(b, "airflowM3h", 120f), eff, pa, 30f).PowerW;
            }
            float width = target == null ? 0.2f : target.Type == "fan" ? BlockParts.FaceDiameter(target) : Mathf.Abs(target.Scale.x);
            return VacuumModel.Evaluate(Param(b, "airflowM3h", 40f), width, 0.3f, 4f, 5f, 1f, false).PowerW;
        }

        static float LampWatts(BehaviorSpec b) => Mathf.Max(0f, b.Parameters.TryGetValue("lumens", out var lm) ? lm : 150f) / BlockCoefficients.V("ledEfficacy");

        /// <summary>電池・キャパシタの容量（Wh、使える割合をかける前）。品番の容量（大きさの違いは体積の比）→ 電池は重さ × エネルギー密度 → 同じ種類の中央値。</summary>
        public static Store? PartStore(PartSpec p, RealityCase c = RealityCase.Nominal)
        {
            if (!Storage.Contains(p.Type)) return null;
            var model = p.ModelInfo;
            float? cap = model?.Spec("capacityWh");
            if (cap.HasValue && cap.Value > 0f) return new Store { PartId = p.Id, Wh = cap.Value * PartModels.SizeRatio(p, model), From = Source.Model };
            if (p.Type == "battery") return new Store { PartId = p.Id, Wh = MassModel.Part(p, c).Kg * Reality("batteryEnergyDensity", 190f, c), From = Source.Mass };
            var med = TypeMedian(p.Type, "capacityWh");
            return med.HasValue ? new Store { PartId = p.Id, Wh = med.Value, From = Source.TypeMedian } : (Store?)null;
        }

        static float Reality(string id, float fallback, RealityCase c)
        {
            var coef = RealityModel.Default?.Get(id);
            return coef == null ? fallback : coef.Pick(c);
        }

        /// <param name="hoursPerDay">1日に使う時間（時間）。</param>
        /// <param name="activePercent">必要なときだけ動く部品（動作プログラムで入り切りする部品を含む）が、使う時間のうち動いている割合（%）。</param>
        /// <param name="sunHours">太陽電池が日なたにある時間（時間）。</param>
        public static Result Evaluate(InventionDna dna, float hoursPerDay, float activePercent, float sunHours)
        {
            var r = new Result { HoursPerDay = Mathf.Clamp(hoursPerDay, 0f, 24f), ActiveRatio = Mathf.Clamp01(activePercent / 100f), SunHours = Mathf.Clamp(sunHours, 0f, 24f) };
            var counted = new HashSet<string>();
            foreach (var p in dna.Parts)
            {
                var c = PartPower(dna, p);
                if (c.HasValue) { r.Consumers.Add(c.Value); counted.Add(p.Id); }
                else if (Unmodeled.Contains(p.Type)) r.Unknown.Add(p.Id);
                else if (Intermittent.Contains(p.Type)) r.Idle.Add(p.Id);
                var s = PartStore(p);
                if (s.HasValue) r.Stores.Add(s.Value);
                if (p.Type == Solar)
                {
                    float? w = p.ModelInfo?.Spec("powerW") ?? TypeMedian(Solar, "powerW");
                    if (w.HasValue) r.SolarRatedW += w.Value;
                }
            }
            // 電気を使う部品の種類でない部品（本体など）に付いた機能の電力も数える
            foreach (var b in dna.Behaviors)
            {
                if (!PoweredBehaviors.Contains(b.Type) || (b.TargetPart != null && (counted.Contains(b.TargetPart) || IsManual(dna.FindPart(b.TargetPart)))) || TapWater(dna, b)) continue;
                float w = b.Type == "illuminate" ? LampWatts(b)
                        : b.Type == "detect" ? BlockCoefficients.V("detectPowerW")
                        : BehaviorWatts(dna, b) is float bw ? bw
                        : b.Parameters.TryGetValue("powerW", out var pw) ? Mathf.Max(0f, pw) : 0f;
                if (w <= 0f) continue;
                bool sw = Switched(dna, b.Type), onlyWhenUsed = IntermittentBehaviors.Contains(b.Type);
                r.Consumers.Add(new Consumer { PartId = b.TargetPart ?? "", Type = b.Type, Watts = w, Continuous = !sw && !onlyWhenUsed, Switched = sw, From = Source.Behavior });
                if (b.TargetPart != null) counted.Add(b.TargetPart);
            }
            float cont = r.Consumers.Where(x => x.Continuous).Sum(x => x.Watts), inter = r.Consumers.Where(x => !x.Continuous).Sum(x => x.Watts);
            r.UsePowerW = cont + inter * r.ActiveRatio;
            r.DailyWh = r.UsePowerW * r.HoursPerDay;
            r.SolarWh = r.SolarRatedW * r.SunHours * BlockCoefficients.V("solarDerate");
            r.Gen = GenerateModel.Evaluate(dna, GenerateModel.Minutes(dna));
            r.Plugged = dna.Parts.Any(p => p.Type == "power_plug");
            r.NominalWh = r.Stores.Sum(x => x.Wh);
            r.UsableWh = r.NominalWh * Reality("usableFraction", 0.8f, RealityCase.Nominal);
            r.NoBattery = r.UsableWh <= 0f && !r.Plugged;
            r.BatteryHours = r.Plugged ? MaxHours : r.UsePowerW > 0f ? Mathf.Min(MaxHours, r.UsableWh / r.UsePowerW) : (r.NoBattery ? 0f : MaxHours);
            float net = r.DailyWh - r.SolarWh - r.GenWh;
            if (r.Plugged) r.ChargeDays = MaxDays;
            else if (r.NoBattery) r.ChargeDays = 0f;
            else if (net <= 1e-6f) { r.ChargeDays = MaxDays; r.SelfSufficient = r.SolarWh + r.GenWh > 0f; }
            else r.ChargeDays = Mathf.Min(MaxDays, r.UsableWh / net);
            r.PercentByTenthHour = Timeline(r);
            float start = UseStart(r.HoursPerDay);
            for (int i = 0; i < r.PercentByTenthHour.Length; i++)
                if (r.PercentByTenthHour[i] <= 0f && !r.NoBattery) { float h = i / 10f - start; if (h > 0f && h <= r.HoursPerDay + 1e-3f) r.RunsOutAfterHours = h; break; }
            return r;
        }

        /// <summary>使い始める時刻（使う時間が長くて 24 時を越えるときは前にずらす）。</summary>
        public static float UseStart(float hoursPerDay) => Mathf.Clamp(24f - hoursPerDay, 0f, UseStartHour);

        /// <summary>満充電から 1 日を 0.1 時間ずつ進めた電池の残り（%）。使う時間は電力を使い、日なたの時間は発電でためる。</summary>
        static float[] Timeline(Result r)
        {
            var a = new float[241];
            if (r.Plugged) { for (int i = 0; i < a.Length; i++) a[i] = 100f; return a; }
            if (r.NoBattery) return a;
            float e = r.UsableWh, use0 = UseStart(r.HoursPerDay), sun0 = Mathf.Min(SunStartHour, 24f - r.SunHours);
            // 手回しは使い始める 1 時間前から回す時間だけ、圧電は使う時間に歩いて作る（0.1 時間ずつに分ける）
            float crank0 = Mathf.Max(0f, use0 - 1f), crankH = Mathf.Max(0.1f, r.Gen.CrankW > 0f ? r.Gen.CrankWh / (r.Gen.CrankW * BlockCoefficients.V("chargeEfficiency")) : 0.1f);
            a[0] = 100f;
            for (int i = 1; i < a.Length; i++)
            {
                float t = (i - 0.5f) / 10f;
                if (t >= use0 && t < use0 + r.HoursPerDay) e -= r.UsePowerW * 0.1f;
                if (t >= sun0 && t < sun0 + r.SunHours) e += r.SolarRatedW * BlockCoefficients.V("solarDerate") * 0.1f;
                if (r.Gen.CrankWh > 0f && t >= crank0 && t < crank0 + crankH) e += r.Gen.CrankWh / crankH * 0.1f;
                e += r.Gen.FlowWh / 24f * 0.1f; // 風車・水車は 1 日の中で均等にためる
                if (r.Gen.PiezoWh > 0f && r.HoursPerDay > 0f && t >= use0 && t < use0 + r.HoursPerDay) e += r.Gen.PiezoWh / r.HoursPerDay * 0.1f;
                e = Mathf.Clamp(e, 0f, r.UsableWh);
                a[i] = 100f * e / r.UsableWh;
            }
            return a;
        }

        public static string SourceLabel(Source s) =>
            s == Source.Model ? "品番" : s == Source.Behavior ? "機能の値" : s == Source.Mass ? "重さから" : "同じ種類の品番の中央値";
    }

    /// <summary>
    /// 推定価格（2026-11-30、D-62）。部品表の1行ごとの値段と、その合計（実験の部品代）。部品表・実験・サイトの値段はすべてここから取る。
    /// ・品番のある部品：品番の値段 × 大きさの比（重さと同じ決まり）。
    /// ・品番を選んでいない部品：同じ種類の品番の値段の中央値。
    /// ・形に合わせて作る部品（種類に品番が無い本体・覆い・骨組みなど。機能が足す側面カバーも）：重さ × 素材の 1 kg あたりの推定価格。
    ///   中に市販の部品が入る種類（姿勢安定ユニットの傾きセンサー）は、その品番の値段を足す。
    /// ・計算で仮定した部品：同じ種類で「飛ぶ」の付いた品番の 1 kg あたりの値段の中央値 × 重さ。
    /// 1行ずつ円に丸めてから足すので、部品表の合計と実験の部品代は必ず同じになる。組み立て・送料・税は入れない。
    /// </summary>
    public static class CostModel
    {
        public enum Basis { Model, TypeMedian, Made, Assumed, None }

        public sealed class Line
        {
            public BudgetItem Item;
            public float Jpy;
            public Basis Basis;
        }

        public sealed class Result
        {
            public readonly List<Line> Lines = new List<Line>();
            public float Jpy => Lines.Sum(l => l.Jpy);
            public int Count(Basis b) => Lines.Count(l => l.Basis == b);
            /// <summary>値段を出せなかった部品（日本語）。</summary>
            public IEnumerable<string> Uncounted => Lines.Where(l => l.Basis == Basis.None).Select(l => l.Item.LabelJa);
        }

        /// <summary>形に合わせて作る種類のうち、中に市販の部品が入るもの（種類 → 品番）。</summary>
        static readonly Dictionary<string, string> Inside = new Dictionary<string, string> { ["stabilizer"] = "sen-imu9" };

        static readonly Dictionary<string, float> _median = new Dictionary<string, float>();

        public static float? TypeMedianJpy(string type)
        {
            if (!_median.TryGetValue(type, out var med))
            {
                med = Median(PartModels.OfType(type).Select(m => m.PriceJpy).Where(x => x > 0f)) ?? 0f;
                _median[type] = med;
            }
            return med > 0f ? med : (float?)null;
        }

        /// <summary>計算で仮定した部品の 1 kg あたりの値段（同じ種類で「飛ぶ」の付いた品番の中央値。無ければその種類の全品番）。</summary>
        public static float? AssumedJpyPerKg(string type)
        {
            var all = PartModels.OfType(type).Where(m => m.PriceJpy > 0f && m.MassKg > 0f).ToList();
            var fly = all.Where(m => m.Tags.Contains("飛ぶ")).ToList();
            return Median((fly.Count > 0 ? fly : all).Select(m => m.PriceJpy / m.MassKg));
        }

        static float? Median(IEnumerable<float> xs)
        {
            var v = xs.OrderBy(x => x).ToList();
            if (v.Count == 0) return null;
            return v.Count % 2 == 1 ? v[v.Count / 2] : 0.5f * (v[v.Count / 2 - 1] + v[v.Count / 2]);
        }

        public static Line Of(BudgetItem i)
        {
            var line = new Line { Item = i, Basis = Basis.None };
            float raw = 0f;
            var p = i.Part;
            var model = p?.ModelInfo;
            if (model != null && model.PriceJpy > 0f) { raw = model.PriceJpy * PartModels.SizeRatio(p, model); line.Basis = Basis.Model; }
            else if (i.Assumed)
            {
                var perKg = AssumedJpyPerKg(i.Type);
                if (perKg.HasValue) { raw = perKg.Value * i.Kg; line.Basis = Basis.Assumed; }
            }
            else if (TypeMedianJpy(i.Type) is float med) { raw = med; line.Basis = Basis.TypeMedian; }
            else
            {
                float perKg = LabCatalog.Material(i.MaterialId)?.PriceJpyPerKg ?? 0f;
                if (perKg > 0f)
                {
                    raw = perKg * i.Kg;
                    if (Inside.TryGetValue(i.Type, out var id)) raw += PartModels.Find(id)?.PriceJpy ?? 0f;
                    line.Basis = Basis.Made;
                }
            }
            line.Jpy = float.IsNaN(raw) || float.IsInfinity(raw) ? 0f : Mathf.Round(Mathf.Clamp(raw, 0f, 10000000f));
            return line;
        }

        public static Result Evaluate(InventionDna dna)
        {
            var r = new Result();
            foreach (var i in MassBudget.Of(dna).Items) r.Lines.Add(Of(i));
            return r;
        }

        /// <summary>出し方の短い説明（実験の前提・部品表の注記）。</summary>
        public static string HowJa(Result r)
        {
            var parts = new List<string>();
            if (r.Count(Basis.Model) > 0) parts.Add($"品番の {r.Count(Basis.Model)} 個は品番の値段");
            if (r.Count(Basis.TypeMedian) > 0) parts.Add($"品番を選んでいない {r.Count(Basis.TypeMedian)} 個は同じ種類の品番の中央値");
            if (r.Count(Basis.Made) > 0) parts.Add($"形に合わせて作る {r.Count(Basis.Made)} 個は重さ × 素材の 1 kg あたりの値段");
            if (r.Count(Basis.Assumed) > 0) parts.Add($"計算で仮定した {r.Count(Basis.Assumed)} 個は近い品番の 1 kg あたりの値段 × 重さ");
            return string.Join("、", parts);
        }
    }
}
