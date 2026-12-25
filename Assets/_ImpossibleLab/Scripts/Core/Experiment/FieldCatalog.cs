using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 分野の機能 22 と実験 15 の表（2026-12-25、docs/parts_200_plan.md）。LabCatalog.Behaviors・ExperimentCatalog の表に足して使う。
    /// 式は Core/Blocks/FieldModels.cs、係数は FieldCoefficients.cs、計算は FieldScenarios.cs、説明は docs/blocks.md 18章・docs/experiments.md。
    /// </summary>
    public static class FieldCatalog
    {
        public const string RepeatMotion = "repeat_motion", BodyMove = "body_move", WaterSurface = "water_surface", WaterClean = "water_clean",
            AirDescent = "air_descent", WindSite = "wind_generate", CookFood = "cook_food", ReadText = "read_text", ElectricCheck = "electric_check",
            PutTake = "put_take", SlipLean = "slip_lean", SoundBlock = "sound_block", WashDry = "wash_dry", AwayCare = "away_care", PlaySound = "play_sound";

        /// <summary>分野の実験の ID（足した順）。</summary>
        public static readonly string[] Ids = { RepeatMotion, BodyMove, WaterSurface, WaterClean, AirDescent, WindSite, CookFood, ReadText, ElectricCheck, PutTake, SlipLean, SoundBlock, WashDry, AwayCare, PlaySound };

        public static bool Is(string scenario) => System.Array.IndexOf(Ids, scenario) >= 0;

        // ---------------- 機能 ----------------

        static ParameterInfo P(string key, string label, string unit, float min, float max, float def, string format = "0.00") =>
            new ParameterInfo { Key = key, LabelJa = label, Unit = unit, Min = min, Max = max, Default = def, Format = format };

        static BehaviorInfo B(string type, string label, string[] targets, string model, params ParameterInfo[] ps) =>
            new BehaviorInfo { Type = type, LabelJa = label, RequiresTargetPart = true, AllowedTargetTypes = targets, ModelJa = model, Parameters = ps };

        public static readonly BehaviorInfo[] Behaviors =
        {
            B("spring_drive", "ぜんまいで動かす", new[] { "mainspring" }, "ためた力は巻いた回数の二乗に比例。動く時間 = ためた力 × 効率 ÷ 使う力",
                P("turns", "巻く回数", "回", 1f, 40f, 10f, "0"), P("outputW", "動かすのに使う力", "W", 0.01f, 5f, 0.1f)),
            B("soft_stop", "ゆっくり閉まる", new[] { "damper", "clutch", "flywheel" }, "閉まる端の速さ = 端が動く長さ ÷ 閉まる秒数。ブレーキが吸い取れる力を、動く部品が落ちる力と比べる",
                P("closeSec", "閉まるまでの時間", "秒", 0.2f, 30f, 3f, "0.0")),
            B("assist_motion", "体の動きを助ける", new[] { "air_muscle", "sma_wire", "air_cylinder", "power_band", "joint_brace", "exo_frame", "lumbar_belt" }, "前かがみの腰を曲げる力から、助ける力 × 背骨からの距離 を引き、腰を押しつぶす力を NIOSH の 3400 N と比べる",
                P("assistForceN", "助ける力", "N", 5f, 1300f, 80f, "0"), P("strokeM", "動く長さ", "m", 0.01f, 0.6f, 0.15f)),
            B("float_on_water", "水に浮く", new[] { "float", "airbag", "body", "container" }, "1 L の浮きで 1 kg を支える。浮く力の余裕 = 浮きの体積 ÷ 全部の重さ",
                P("floatVolumeL", "浮きの体積（合計）", "L", 0.05f, 400f, 4f, "0.#")),
            B("propel_water", "水の上を進む", new[] { "screw_prop", "sail" }, "進む速さ = √(2 × 押す力 ÷ (水の密度 × 抵抗係数 × 沈んだ断面))",
                P("thrustN", "押す力", "N", 0.1f, 200f, 8f, "0.#"), P("speedLimit", "速さの上限", "m/s", 0.1f, 5f, 1f)),
            B("purify_water", "水をきれいにする", new[] { "water_filter" }, "決められた流れより速く流すと、にごりが取れる割合が下がる",
                P("flowLpm", "水の流れ", "L/分", 0.05f, 20f, 1f)),
            B("glide_down", "ゆっくり降りる", new[] { "parachute", "wing" }, "落ちる速さの上限 = √(2 m g ÷ (空気の密度 × 抵抗係数 × 面積))。翼は滑空比で沈む",
                P("areaM2", "風を受ける面積", "m²", 0.005f, 5f, 0.6f, "0.000")),
            B("heat_cook", "温めて調理する", new[] { "hot_plate", "induction_coil", "steam_maker" }, "中身の温度は、電力と外へ逃げる熱がつり合う温度に近づく。混ぜないと底だけ熱くなる",
                P("powerW", "加熱の電力", "W", 5f, 1500f, 500f, "0"), P("targetC", "設定する温度", "°C", 35f, 230f, 180f, "0")),
            B("stir", "かき混ぜる", new[] { "stirrer", "motor" }, "混ぜる速さが上がるほど、上と下の温度の差が小さくなる：差 ÷ (1 ＋ 回転 ÷ 15)",
                P("rpm", "混ぜる速さ", "回/分", 5f, 1500f, 20f, "0")),
            B("magnify", "大きく見せる", new[] { "lens" }, "らくに読める距離 = 文字の大きさ × 倍率 × 視力 ÷ 見分ける角度",
                P("magnify", "倍率", "倍", 1.1f, 10f, 2f, "0.0")),
            B("soften_light", "まぶしさをおさえる", new[] { "diffuser", "lampshade", "dimming_film", "color_filter", "optical_fiber" }, "光る面の明るさ = 光束 × 通す割合 ÷ (π × 面積)。3000 cd/m² と比べる",
                P("transmission", "光を通す割合", "", 0.02f, 1f, 0.6f)),
            B("protect_circuit", "電気を守る", new[] { "fuse", "relay", "control_board", "motor_driver", "emergency_stop" }, "切れるまでの時間 = 10 ÷ ((流れた電流 ÷ 決められた電流)² − 1)",
                P("ratingA", "流せる電流", "A", 0.1f, 60f, 5f, "0.#"), P("stopSec", "止まるまでの時間", "秒", 0.01f, 5f, 0.2f)),
            B("store_sort", "しまって分ける", new[] { "divider", "pill_case", "basket", "lid", "sliding_door", "shutter", "zipper" }, "取り出す時間 = 手を伸ばす時間 ＋ 同じ所に入った物から探す時間",
                P("slots", "分ける数", "個", 1f, 60f, 4f, "0")),
            B("lock_access", "鍵をかける", new[] { "code_lock", "ic_tag" }, "番号を 3 回試して当たる割合 = 3 ÷ 10 の桁数乗",
                P("digits", "番号の桁数", "桁", 1f, 10f, 4f, "0")),
            B("prevent_slip", "すべりを止める", new[] { "anti_slip_sheet", "cane_tip", "shoe_sole", "shoe" }, "すべりにくさの余裕 = ぬれた床でのまさつ ÷ (歩くのに要る 0.4 ＋ 坂の傾き)",
                P("friction", "ぬれた床でのまさつ", "", 0.2f, 1.5f, 0.7f)),
            B("support_lean", "寄りかかりを支える", new[] { "handrail", "fence", "safety_belt" }, "支えられる力 ÷ 寄りかかる力",
                P("ratedLoadN", "支えられる力", "N", 50f, 15000f, 1000f, "0")),
            B("block_sound", "音をさえぎる", new[] { "sound_panel", "earmuff" }, "板は重いほど、高い音ほどさえぎる。囲えていないすき間から音がもれる",
                P("coverPct", "囲える割合", "%", 10f, 100f, 90f, "0")),
            B("wash", "洗う", new[] { "rotary_drum", "sponge", "wringer", "shower_head" }, "落ちる汚れ = 1 − e^(−洗う時間 × こする強さ × 水の足りる割合)",
                P("waterL", "使う水", "L", 0.05f, 60f, 8f, "0.#"), P("washMin", "洗う時間", "分", 0.5f, 120f, 15f, "0")),
            B("dry", "乾かす", new[] { "hanger", "drying_rod", "desiccant", "fan" }, "乾く速さ = 布の広さ × (25 ＋ 19 × 風速) × 空気がまだ含める水",
                P("airSpeed", "布に当たる風", "m/s", 0f, 10f, 0.5f, "0.0")),
            B("grow", "植物を育てる", new[] { "potting_soil", "hydro_tray", "greenhouse_cover", "plant_stake" }, "水がもつ日数 = ためた水 ÷ 1 日に使う水",
                P("waterStoreL", "ためる水", "L", 0.05f, 60f, 2f, "0.0")),
            B("play_tone", "音を鳴らす", new[] { "music_string", "keyboard_keys", "drum_skin", "bell" }, "いちばん近い音（ラ＝440 Hz の平均律）との差と、聞く人の所での大きさ",
                P("pitchHz", "音の高さ", "Hz", 20f, 6000f, 440f, "0"), P("strikeN", "鳴らす力", "N", 0.1f, 50f, 3f, "0.0")),
            B("play_control", "操作して遊ぶ", new[] { "joystick", "ball", "toy_block", "swing_seat" }, "押してから動くまでの時間を、曲の速さや人が遅れを感じる時間と比べる",
                P("delayMs", "動くまでの遅れ", "ミリ秒", 0f, 300f, 20f, "0")),
        };

        // ---------------- 実験 ----------------

        static ScenarioInfo S(string id, string label, string description, string module, params string[] more) => new ScenarioInfo
        {
            Id = id, LabelJa = label, Description = description, AllowedModules = new[] { module }.Concat(more).ToArray(), RequiredModules = new[] { module }, JudgedByCriteria = true,
        };

        public static readonly ScenarioInfo[] Scenarios =
        {
            S(RepeatMotion, "くり返し動かす", "開け閉めや回す動きを何年もくり返し、部品がもつか、ゆっくり閉まるか、ぜんまいで動くかを見る", "cycles"),
            S(BodyMove, "体を動かして確かめる", "人型モデルが前かがみで荷物を持ち、腰の負担と、発明が助ける割合を見る", "posture"),
            S(WaterSurface, "水に浮かべる", "池に浮かべて、沈まないか、波で倒れないか、流れに負けずに進めるかを見る", "pond"),
            S(WaterClean, "水をきれいにする", "にごった水を通して、にごりと、かかる時間を見る", "dirty_water"),
            S(AirDescent, "空から降りる", "高い所から放して、降りる速さ、かかる時間、風で流される距離を見る", "descent", "wind"),
            S(WindSite, "風や流れの中に置く", "風や川の流れの中に置いて、作れる電気と、風よけの後ろの風を見る", "power_site"),
            S(CookFood, "温めて調理する", "食べ物を温めて、目標の温度になる時間、温めむら、焦げるまでの余裕を見る", "food"),
            S(ReadText, "読む・見る", "人型モデルが文字を読み、読める距離、まぶしさ、手元の明るさを見る", "reading"),
            S(ElectricCheck, "電気をつないで確かめる", "全部を同時に動かして、電流の余裕、電圧の落ち、危ないときに止まる時間を見る", "circuit"),
            S(PutTake, "しまう・取り出す", "人型モデルが物をしまい、手が届くか、入り切るか、すぐ見つかるかを見る", "shelf_use"),
            S(SlipLean, "すべる・寄りかかる", "ぬれた床や坂を歩いて寄りかかり、すべらないか、支えられるかを見る", "slip_floor"),
            S(SoundBlock, "音をさえぎる", "うるさい音の中で、耳に届く音がどれだけ下がるかを見る", "noise_source"),
            S(WashDry, "洗って乾かす", "洗濯物を洗って干し、落ちた汚れと、乾くまでの時間を見る", "laundry"),
            S(AwayCare, "留守のあいだ世話をする", "何日か留守にして、植物の水とペットのえさがもつかを見る", "away"),
            S(PlaySound, "鳴らす・遊ぶ", "鳴らして遊び、音の高さ、聞こえる大きさ、動くまでの遅れを見る", "play"),
        };

        static ModuleParam Q(string key, string label, string unit, float min, float max, float def, float step = 0f, bool integer = false, float[] levels = null) =>
            new ModuleParam { Key = key, LabelJa = label, Unit = unit, Min = min, Max = max, Default = def, Step = step, Integer = integer, Levels = levels };

        static ModuleInfo M(string id, string label, params ModuleParam[] ps) => new ModuleInfo { Id = id, LabelJa = label, Params = ps };

        public static readonly ModuleInfo[] Modules =
        {
            M("cycles", "使う回数", Q("perDay", "1日に動かす回数", "回", 1f, 2000f, 50f, levels: new[] { 1f, 2f, 5f, 10f, 20f, 50f, 100f, 200f, 500f, 1000f, 2000f }), Q("years", "使う年数", "年", 0.5f, 20f, 5f, 0.5f)),
            M("posture", "持つ荷物と体", Q("liftKg", "持つ荷物", "kg", 0f, 40f, 20f, 1f), Q("bodyKg", "使う人の体重", "kg", 15f, 120f, 65f, 5f)),
            M("pond", "池", Q("distanceM", "渡る距離", "m", 2f, 200f, 20f, 2f), Q("currentMps", "逆向きの流れ", "m/s", 0f, 1.5f, 0.2f, 0.05f), Q("waveM", "波の高さ", "m", 0f, 0.5f, 0.05f, 0.05f), Q("loadKg", "載せる重さ", "kg", 0f, 120f, 1f, levels: new[] { 0f, 0.5f, 1f, 2f, 5f, 10f, 20f, 40f, 60f, 80f, 120f })),
            M("dirty_water", "にごった水", Q("liters", "水の量", "L", 1f, 500f, 10f, levels: new[] { 1f, 2f, 5f, 10f, 20f, 50f, 100f, 200f, 500f }), Q("turbidity", "にごり", "度", 1f, 200f, 10f, levels: new[] { 1f, 2f, 5f, 10f, 20f, 50f, 100f, 200f })),
            M("descent", "降ろす高さと荷物", Q("heightM", "放す高さ", "m", 1f, 100f, 10f, levels: new[] { 1f, 2f, 5f, 10f, 20f, 50f, 100f }), Q("loadKg", "荷物の重さ", "kg", 0f, 20f, 0.5f, levels: new[] { 0f, 0.1f, 0.2f, 0.5f, 1f, 2f, 5f, 10f, 20f })),
            M("power_site", "置く場所", Q("windMps", "風速", "m/s", 0f, 20f, 5f, 1f), Q("streamMps", "水の流れ", "m/s", 0f, 3f, 1f, 0.1f), Q("hours", "1日の時間", "時間", 1f, 24f, 8f, 1f), Q("useWh", "1日に使う電気", "Wh", 1f, 1000f, 10f, levels: new[] { 1f, 2f, 5f, 10f, 20f, 50f, 100f, 200f, 500f, 1000f })),
            M("food", "食べ物", Q("massKg", "量", "kg", 0.05f, 5f, 0.5f, levels: new[] { 0.05f, 0.1f, 0.2f, 0.5f, 1f, 2f, 5f }), Q("startC", "始めの温度", "°C", -20f, 60f, 20f, 5f), Q("targetC", "目標の温度", "°C", 30f, 200f, 75f, 5f)),
            M("reading", "読む条件", Q("charMm", "文字の大きさ", "mm", 1f, 50f, 3f, levels: new[] { 1f, 1.5f, 2f, 3f, 4f, 5f, 8f, 10f, 20f, 30f, 50f }), Q("distanceM", "読む距離", "m", 0.1f, 10f, 0.4f, 0.1f), Q("roomLux", "部屋の明るさ", "lx", 1f, 2000f, 100f, levels: new[] { 1f, 5f, 10f, 50f, 100f, 200f, 300f, 500f, 1000f, 2000f }), Q("eyesight", "視力", "", 0.05f, 2f, 0.4f, levels: new[] { 0.05f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.7f, 1f, 1.5f, 2f })),
            M("circuit", "つなぐ条件", Q("cableM", "配線の長さ", "m", 0.1f, 20f, 1f, levels: new[] { 0.1f, 0.2f, 0.5f, 1f, 2f, 5f, 10f, 20f }), Q("extraW", "足してつなぐ電力", "W", 0f, 1000f, 0f, levels: new[] { 0f, 5f, 10f, 20f, 50f, 100f, 200f, 500f, 1000f })),
            M("shelf_use", "しまう物", Q("itemCount", "物の数", "個", 1f, 200f, 12f, 1f, true), Q("itemSizeM", "物の幅", "m", 0.01f, 0.5f, 0.05f, levels: new[] { 0.01f, 0.02f, 0.03f, 0.05f, 0.08f, 0.1f, 0.15f, 0.2f, 0.3f, 0.5f }), Q("shelfM", "置く高さ", "m", 0f, 2.2f, 1f, 0.1f), Q("userCm", "使う人の身長", "cm", 80f, 200f, 160f, 5f)),
            M("slip_floor", "床と人", Q("wet", "床がぬれている（1＝ぬれている）", "", 0f, 1f, 1f, 1f, true), Q("slopeDeg", "床の傾き", "°", 0f, 20f, 3f, 1f), Q("pushN", "寄りかかる力", "N", 50f, 3000f, 500f, 50f), Q("bodyKg", "体重", "kg", 15f, 120f, 65f, 5f)),
            M("noise_source", "うるさい音", Q("levelDb", "音の大きさ", "dB", 40f, 120f, 85f, 5f), Q("hz", "音の高さ", "Hz", 63f, 8000f, 500f, levels: new[] { 63f, 125f, 250f, 500f, 1000f, 2000f, 4000f, 8000f })),
            M("laundry", "洗濯物", Q("clothKg", "洗濯物の重さ（乾いたとき）", "kg", 0.05f, 6f, 1f, levels: new[] { 0.05f, 0.1f, 0.2f, 0.5f, 1f, 2f, 3f, 6f }), Q("dirt", "汚れの強さ（1〜5）", "", 1f, 5f, 3f, 1f, true), Q("airC", "気温", "°C", 0f, 40f, 20f, 5f), Q("humidityPct", "湿度", "%", 20f, 95f, 60f, 5f)),
            M("away", "留守", Q("days", "留守の日数", "日", 1f, 14f, 3f, 1f, true), Q("plants", "植物の数", "株", 0f, 30f, 4f, 1f, true), Q("plantMl", "1株が1日に使う水", "mL", 10f, 1000f, 100f, levels: new[] { 10f, 20f, 50f, 100f, 200f, 500f, 1000f }), Q("petKg", "ペットの体重", "kg", 0f, 40f, 4f, levels: new[] { 0f, 0.05f, 0.1f, 0.3f, 1f, 2f, 4f, 6f, 10f, 15f, 20f, 30f, 40f })),
            M("play", "遊び方", Q("listenerM", "聞く人までの距離", "m", 0.3f, 20f, 2f, levels: new[] { 0.3f, 0.5f, 1f, 2f, 3f, 5f, 10f, 20f }), Q("bpm", "曲の速さ", "拍/分", 40f, 240f, 120f, 10f), Q("playerKg", "乗る人の体重", "kg", 5f, 120f, 25f, 5f)),
        };

        public static bool IsField(string scenario) => Scenarios.Any(s => s.Id == scenario);

        /// <summary>分野の機能が主な目的のときに、最初に確かめる実験（それ以外の機能は null）。</summary>
        public static string MainScenario(string behavior)
        {
            switch (behavior)
            {
                case "spring_drive": case "soft_stop": return RepeatMotion;
                case "assist_motion": return BodyMove;
                case "float_on_water": case "propel_water": return WaterSurface;
                case "purify_water": return WaterClean;
                case "glide_down": return AirDescent;
                case "generate_power": return WindSite; // 風車・水車がある発明だけに候補がある
                case "heat_cook": case "stir": return CookFood;
                case "magnify": case "soften_light": return ReadText;
                case "protect_circuit": return ElectricCheck;
                case "store_sort": case "lock_access": return PutTake;
                case "prevent_slip": case "support_lean": return SlipLean;
                case "block_sound": return SoundBlock;
                case "wash": case "dry": return WashDry;
                case "grow": return AwayCare;
                case "play_tone": case "play_control": return PlaySound;
                default: return null;
            }
        }

        // ---------------- 計測 ----------------

        /// <summary>機能で決まる計測（blocks）か、部品で決まる計測（parts：＝ needs "parts:種類,種類"）。</summary>
        static MetricInfo X(string scenario, string key, string label, string unit, string format, bool lower, float min, float max, string[] blocks = null, string parts = null, string[] uses = null, bool primary = true) => new MetricInfo
        {
            Key = key, LabelJa = label, Unit = unit, Format = format, LowerIsBetter = lower, Primary = primary, Scenarios = new[] { scenario },
            AnyBlocks = blocks ?? new string[0], UsesBlocks = uses ?? new string[0], Needs = parts == null ? null : "parts:" + parts,
            Modules = Scenarios.First(s => s.Id == scenario).RequiredModules, Min = min, Max = max,
        };

        static string[] A(params string[] v) => v;
        const string LifeParts = "cam,crank,lead_screw,ratchet,clutch,damper,flywheel,universal_joint,bearing,mainspring,air_muscle,sma_wire,air_cylinder,power_band,joint_brace,exo_frame,lumbar_belt,cane_tip";
        /// <summary>電流を流す部品（決められた電流より多く流れないかを見る）。</summary>
        public static readonly string[] CurrentParts = { "cable", "relay", "motor_driver", "fuse", "voltage_converter", "charge_controller", "thermostat", "emergency_stop" };
        /// <summary>寿命（動かせる回数）の分かる部品。</summary>
        public static readonly string[] LifeTypes = LifeParts.Split(',');

        public static readonly MetricInfo[] Metrics =
        {
            X(RepeatMotion, "cycleLifeRatio", "壊れるまでの回数の余裕", "", "0.0", false, 0, 100000, parts: LifeParts),
            X(RepeatMotion, "springRunSec", "ぜんまいで動く時間", " 秒", "0", false, 0, 86400, A("spring_drive")),
            X(RepeatMotion, "slamSpeedMps", "閉まる端の速さ", " m/s", "0.00", true, 0, 100, A("soft_stop")),
            X(RepeatMotion, "damperRatio", "ゆっくり閉める力の余裕", "", "0.00", false, 0, 1000, A("soft_stop")),
            X(BodyMove, "lowBackLoadRatio", "腰の負担と目安の比", "", "0.00", true, 0, 100, A("assist_motion")),
            X(BodyMove, "assistShare", "発明が助ける割合", "", "0.00", false, 0, 1, A("assist_motion")),
            X(BodyMove, "shoulderKPa", "肩にかかる圧力", " kPa", "0.0", true, 0, 1000, parts: "shoulder_pad"),
            X(WaterSurface, "buoyancyRatio", "浮く力の余裕", "", "0.00", false, 0, 1000, A("float_on_water")),
            X(WaterSurface, "tiltMarginDeg", "波で倒れるまでの余裕", "°", "0", false, -90, 90, A("float_on_water")),
            X(WaterSurface, "waterSpeedMps", "水の上を進む速さ", " m/s", "0.00", false, 0, 100, A("propel_water"), primary: false),
            X(WaterSurface, "waterCourseSec", "渡り切る時間", " 秒", "0", true, 0, 9999, A("propel_water")),
            X(WaterSurface, "turnRadiusM", "曲がる半径", " m", "0.0", true, 0, 9999, parts: "rudder_fin", primary: false),
            X(WaterSurface, "anchorRatio", "いかりで止まる余裕", "", "0.0", false, 0, 1000, parts: "anchor"),
            X(WaterClean, "clearTurbidity", "通した後のにごり", " 度", "0.0", true, 0, 1000, A("purify_water")),
            X(WaterClean, "cleanMinutes", "全部を通す時間", " 分", "0.0", true, 0, 100000, A("purify_water")),
            X(WaterClean, "filterLifeL", "交換までに通せる水", " L", "0", false, 0, 1000000, A("purify_water"), primary: false),
            X(AirDescent, "landingSpeedMps", "着地の速さ", " m/s", "0.0", true, 0, 100, A("glide_down")),
            X(AirDescent, "descentSec", "降りる時間", " 秒", "0.0", false, 0, 100000, A("glide_down"), primary: false),
            X(AirDescent, "landingG", "着地の衝撃", " G", "0", true, 0, 100000, A("glide_down")),
            X(AirDescent, "driftM", "風で流される距離", " m", "0", true, 0, 100000, A("glide_down"), primary: false),
            X(AirDescent, "tailVolume", "まっすぐ飛ぶ尾翼の効き", "", "0.000", false, 0, 100, parts: "tail_fin"),
            X(AirDescent, "openBladeCount", "むき出しの回る羽根", " 個", "0", true, 0, 100, parts: "thruster,fan,screw_prop,prop_guard"),
            X(WindSite, "sitePowerW", "その場で作れる電力", " W", "0.0", false, 0, 100000, parts: "wind_turbine,water_wheel", uses: A("generate_power"), primary: false),
            X(WindSite, "siteWh", "1日に作れる電気", " Wh", "0", false, 0, 1000000, parts: "wind_turbine,water_wheel", uses: A("generate_power")),
            X(WindSite, "siteSupplyRatio", "作る電気と使う電気の比", "", "0.0", false, 0, 100000, parts: "wind_turbine,water_wheel", uses: A("generate_power")),
            X(WindSite, "behindShieldMps", "風よけの後ろの風", " m/s", "0.0", true, 0, 100, parts: "windshield,sail"),
            X(CookFood, "cookMinutes", "目標の温度になる時間", " 分", "0.0", true, 0, 9999, A("heat_cook")),
            X(CookFood, "unevenC", "上と下の温度の差", " °C", "0", true, 0, 1000, A("heat_cook"), uses: A("stir")),
            X(CookFood, "scorchMarginC", "焦げるまでの余裕", " °C", "0", false, -1000, 1000, A("heat_cook"), uses: A("stir")),
            X(CookFood, "hoodRatio", "湯気を吸い込む余裕", "", "0.0", false, 0, 1000, parts: "range_hood"),
            X(CookFood, "packHours", "蓄熱材・保冷剤がもつ時間", " 時間", "0.0", false, 0, 1000, parts: "heat_store,ice_pack"),
            X(ReadText, "readRatio", "らくに読める距離の余裕", "", "0.00", false, 0, 1000, uses: A("magnify")),
            X(ReadText, "glareRatio", "まぶしさと目安の比", "", "0.0", true, 0, 1000000, parts: "light", uses: A("soften_light", "illuminate")),
            X(ReadText, "pageLux", "手元の明るさ", " lx", "0", false, 0, 1000000, parts: "light", uses: A("soften_light", "illuminate")),
            X(ReadText, "touchChars", "指で一度に読める文字の数", " 文字", "0", false, 0, 1000, parts: "braille_display", primary: false),
            X(ReadText, "mirrorDeg", "鏡で見える広さ", "°", "0", false, 0, 180, parts: "mirror", primary: false),
            X(ElectricCheck, "currentMargin", "流せる電流の余裕", "", "0.0", false, 0, 100000, parts: string.Join(",", CurrentParts), uses: A("protect_circuit")),
            X(ElectricCheck, "voltageDropPct", "配線で落ちる電圧", " %", "0.0", true, 0, 1000, parts: "cable"),
            X(ElectricCheck, "fuseSec", "ショートしてヒューズが切れるまで", " 秒", "0.00", true, 0, 9999, parts: "fuse", uses: A("protect_circuit")),
            X(ElectricCheck, "emergencyStopSec", "押してから止まるまで", " 秒", "0.00", true, 0, 100, parts: "emergency_stop", uses: A("protect_circuit")),
            X(ElectricCheck, "linkM", "電波が届く距離", " m", "0", false, 0, 1000000, parts: "antenna", primary: false),
            X(PutTake, "reachMarginM", "手が届く高さの余裕", " m", "0.00", false, -10, 10),
            X(PutTake, "fitRatio", "入る数としまう数の比", "", "0.0", false, 0, 100000, parts: "basket,pill_case,drawer,container,trash_bin,pouch"),
            X(PutTake, "takeSec", "1つ取り出す時間", " 秒", "0.0", true, 0, 1000, A("store_sort", "lock_access")),
            X(PutTake, "guessPct", "番号を当てられる割合", " %", "0.000", true, 0, 100, A("lock_access")),
            X(SlipLean, "slipMargin", "すべりにくさの余裕", "", "0.00", false, 0, 100, A("prevent_slip")),
            X(SlipLean, "leanMargin", "寄りかかりを支える余裕", "", "0.00", false, 0, 1000, A("support_lean")),
            X(SlipLean, "fallForceKN", "転んだときに腰にかかる力", " kN", "0.0", true, 0, 100, parts: "joint_pad", primary: false),
            X(SoundBlock, "insideDb", "耳に届く音", " dB", "0", true, 0, 200, A("block_sound")),
            X(SoundBlock, "reductionDb", "下がる音", " dB", "0", false, 0, 200, A("block_sound"), primary: false),
            X(WashDry, "dirtRemovedPct", "落ちた汚れ", " %", "0", false, 0, 100, A("wash")),
            X(WashDry, "waterPerKg", "洗濯物 1 kg に使う水", " L", "0.0", true, 0, 10000, A("wash"), primary: false),
            X(WashDry, "dryHours", "乾くまでの時間", " 時間", "0.0", true, 0, 999, A("dry")),
            X(AwayCare, "waterDaysRatio", "水がもつ日数と留守の日数の比", "", "0.0", false, 0, 1000, parts: "tank,potting_soil,hydro_tray,pet_bowl", uses: A("grow", "spray_water")),
            X(AwayCare, "feedDaysRatio", "えさがもつ日数と留守の日数の比", "", "0.0", false, 0, 1000, parts: "hopper,pet_bowl", uses: A("dispense")),
            X(AwayCare, "greenhouseGainC", "温室の中が暖かくなる分", " °C", "0.0", false, 0, 100, parts: "greenhouse_cover", uses: A("grow"), primary: false),
            X(AwayCare, "petHoldRatio", "ペットを支える強さの余裕", "", "0.0", false, 0, 10000, parts: "pet_collar,pet_leash,perch"),
            X(PlaySound, "pitchErrorCent", "音の高さのずれ", " セント", "0", true, 0, 100, A("play_tone")),
            X(PlaySound, "toneDb", "聞く人に届く音", " dB", "0", false, -100, 200, A("play_tone")),
            X(PlaySound, "responseMs", "動くまでの遅れ", " ミリ秒", "0", true, 0, 10000, A("play_control")),
            X(PlaySound, "swingLoadRatio", "ブランコが支える重さの余裕", "", "0.0", false, 0, 1000, parts: "swing_seat"),
        };

        public static readonly PlanCriterion[] Criteria =
        {
            D("cycleLifeRatio", ">=", 1f, "使う年数のあいだ部品がもつ"),
            D("springRunSec", ">=", 30f, "1 回巻いて 30 秒は動く"),
            D("slamSpeedMps", "<=", BlockCoefficients.V("slamLimitMps"), "手に当たっても痛くない速さで閉まる"),
            D("damperRatio", ">=", 1f, "動く部品の重さを受け止められる"),
            D("lowBackLoadRatio", "<=", 1f, "NIOSH の腰の負担の目安 3400 N 以内"),
            D("assistShare", ">=", 0.1f, "腰の力の 1 割以上を助ける"),
            D("shoulderKPa", "<=", BlockCoefficients.V("skinPressureKPa"), "長く背負っても痛くない圧力"),
            D("buoyancyRatio", ">=", 1.3f, "荷物を載せても、3 割の余裕を残して浮く"),
            D("tiltMarginDeg", ">=", 10f, "波を受けても、10° の余裕を残して倒れない"),
            D("waterCourseSec", "<=", 120f, "2 分以内に渡り切る"),
            D("anchorRatio", ">=", 1f, "流れに負けずに止まっていられる"),
            D("clearTurbidity", "<=", BlockCoefficients.V("clearTargetNtu"), "水道水のにごりの基準 2 度以下"),
            D("cleanMinutes", "<=", 30f, "30 分以内に全部を通す"),
            D("landingSpeedMps", "<=", BlockCoefficients.V("landingLimitMps"), "荷物が壊れにくい速さで着地する"),
            D("landingG", "<=", 100f, "中身が壊れにくい衝撃の目安"),
            D("tailVolume", ">=", BlockCoefficients.V("tailVolumeMin"), "まっすぐ飛べる尾翼の大きさ"),
            D("openBladeCount", "<=", 0f, "回る羽根をすべて囲む"),
            D("siteSupplyRatio", ">=", 1f, "使う電気を、作る電気でまかなう"),
            D("behindShieldMps", "<=", 3f, "火や体に当たる風を弱くする"),
            D("cookMinutes", "<=", 15f, "15 分以内に温まる"),
            D("unevenC", "<=", 15f, "上と下の温度の差が 15 °C 以内"),
            D("scorchMarginC", ">=", 0f, "底が焦げる温度にならない"),
            D("hoodRatio", ">=", 1f, "湯気を吸い切る"),
            D("packHours", ">=", 2f, "2 時間は温度を保つ"),
            D("readRatio", ">=", 1f, "読む距離で、らくに読める"),
            D("glareRatio", "<=", 1f, "まぶしく感じにくい明るさの面"),
            D("pageLux", ">=", BlockCoefficients.V("readLuxTarget"), "読書の明るさ 500 lx（JIS Z 9110）"),
            D("currentMargin", ">=", 1f, "全部を同時に動かしても、流せる電流の中"),
            D("voltageDropPct", "<=", 5f, "配線で落ちる電圧が 5% 以内"),
            D("fuseSec", "<=", 1f, "ショートしたら 1 秒以内に切れる"),
            D("emergencyStopSec", "<=", 0.5f, "押したら 0.5 秒以内に止まる"),
            D("reachMarginM", ">=", 0f, "背伸びをせずに手が届く"),
            D("fitRatio", ">=", 1f, "しまいたい数が入る"),
            D("takeSec", "<=", 5f, "5 秒以内に取り出せる"),
            D("guessPct", "<=", 0.1f, "3 回試して当たるのは 1000 回に 1 回以下"),
            D("slipMargin", ">=", 1f, "ぬれた床でもすべらない"),
            D("leanMargin", ">=", 1f, "寄りかかる力に耐える"),
            D("insideDb", "<=", BlockCoefficients.V("quietTargetDb"), "耳に負担の少ない大きさ（WHO の目安）"),
            D("dirtRemovedPct", ">=", 80f, "汚れの 8 割以上を落とす"),
            D("dryHours", "<=", BlockCoefficients.V("dryLimitHours"), "におわないうちに乾く"),
            D("waterDaysRatio", ">=", 1f, "留守のあいだ水がもつ"),
            D("feedDaysRatio", ">=", 1f, "留守のあいだえさがもつ"),
            D("petHoldRatio", ">=", 1f, "ペットの力に耐える"),
            D("pitchErrorCent", "<=", 20f, "音がずれて聞こえない"),
            D("toneDb", ">=", 50f, "聞く人に届く"),
            D("responseMs", "<=", 100f, "遅れを感じにくい"),
            D("swingLoadRatio", ">=", 1f, "ゆれても支えられる"),
        };

        static PlanCriterion D(string metric, string op, float value, string reason) => new PlanCriterion { Metric = metric, Op = op, Value = value, Reason = reason };
    }
}
