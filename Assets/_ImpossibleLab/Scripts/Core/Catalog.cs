using System.Collections.Generic;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>部品タイプの許可リスト（仕様7.1）。</summary>
    public sealed class PartTypeInfo
    {
        public string Type;
        public string LabelJa;
        public float MinScale;
        public float MaxScale;
        /// <summary>形の指定がないときの形（DNA v1 の見た目と同じになるよう決めてある）。</summary>
        public string DefaultShape = "cylinder";
        public string DefaultMaterial = "plastic";
        /// <summary>まとまり（LabCatalog.PartGroups）。AI への部品の説明と画面の並びに使う。</summary>
        public string Group = "structure";
    }

    /// <summary>名前つきの選択肢（タグ・取り付け位置・形）。</summary>
    public sealed class NamedOption
    {
        public string Id, LabelJa;
        public NamedOption(string id, string label) { Id = id; LabelJa = label; }
    }

    /// <summary>素材（REALITY の質量計算に使う密度）。値は代表値で、出典は要確認（docs/GENERAL_INVENTION_DESIGN.md 5.5）。</summary>
    public sealed class MaterialInfo
    {
        public string Id, LabelJa;
        public float DensityKgM3;
        /// <summary>形に合わせて作る部品の 1 kg あたりの推定価格（円）。少量で作るときの材料と加工を合わせた設計上の仮定（2026-11-30）。</summary>
        public float PriceJpyPerKg;
    }

    public sealed class ParameterInfo
    {
        public string Key;
        public string LabelJa;
        public string Unit;
        public float Min;
        public float Max;
        public float Default;
        /// <summary>REALITY MODE で適用する上限（null なら制限なし）。</summary>
        public float? RealityMax;
        public string RealityReason;
        public string Format = "0.00";
    }

    public sealed class BehaviorInfo
    {
        public string Type;
        public string LabelJa;
        public bool RequiresTargetPart;
        public string[] AllowedTargetTypes = new string[0];
        public ParameterInfo[] Parameters;
        /// <summary>AI設計プロキシのカタログ（proxy/catalog.json）に載せるか。実験場がまだないブロックは載せない（5週目に AI 側を対応）。</summary>
        public bool ExposeToAi = true;
        /// <summary>簡易モデルの説明（式の要約。詳しくは docs/blocks.md）。</summary>
        public string ModelJa = "";
        public ParameterInfo Param(string key) => Parameters.FirstOrDefault(p => p.Key == key);
    }

    public sealed class CategoryInfo
    {
        public string Id;
        public string LabelJa;
        /// <summary>このビルドで実験場が用意されているか。</summary>
        public bool ExperimentAvailable;
    }

    /// <summary>
    /// 外観プリセット（色の組み合わせ）。性能には影響しない。3D外観の生成AIの代わりに、AIまたは利用者が
    /// この一覧から選ぶ（任意の形・テクスチャは生成しない）。色は sRGB の 0xRRGGBB。
    /// </summary>
    public sealed class AppearancePreset
    {
        public string Id, LabelJa;
        public int BodyRgb, AccentRgb;
    }

    /// <summary>LLMにもこの一覧を渡し、出力はこの範囲に制限する。</summary>
    public static class LabCatalog
    {
        public const float PositionLimitXZ = 2f;
        public const float PositionMinY = -1f; // 発明品ローカル座標（本体中心が原点）
        public const float PositionMaxY = 3f;
        public const int MaxBehaviors = 8;
        public const int MaxIdLength = 48;
        public const int MaxTags = 3, MaxFunctionNeeds = 8, MaxNeedLength = 60, MaxNoteLength = 120;
        public const int MaxNameLength = 40;
        public const int MaxPurposeLength = 200;
        /// <summary>説明の文の長さ（製品の概要・部品の役割・しくみ）。超えた分は切り詰める（設計は拒否しない）。</summary>
        public const int MaxOverviewLength = 160, MaxRoleLength = 50, MaxHowLength = 100, MaxUsersLength = 40, MaxScenes = 3;

        public static readonly PartTypeInfo[] PartTypes =
        {
            new PartTypeInfo { Type = "body", LabelJa = "本体", MinScale = 0.03f, MaxScale = 1.0f },
            new PartTypeInfo { Type = "wheel", LabelJa = "車輪", MinScale = 0.015f, MaxScale = 0.6f, DefaultMaterial = "rubber" },
            new PartTypeInfo { Type = "container", LabelJa = "格納部", MinScale = 0.05f, MaxScale = 1.0f, DefaultShape = "box" },
            new PartTypeInfo { Type = "sensor", LabelJa = "センサー", MinScale = 0.001f, MaxScale = 0.3f, DefaultShape = "sphere" },
            new PartTypeInfo { Type = "arm", LabelJa = "アーム", MinScale = 0.02f, MaxScale = 1.0f, DefaultShape = "capsule", DefaultMaterial = "aluminum" },
            new PartTypeInfo { Type = "canopy", LabelJa = "キャノピー", MinScale = 0.02f, MaxScale = 3.0f, DefaultMaterial = "fabric" },
            new PartTypeInfo { Type = "thruster", LabelJa = "推進ユニット", MinScale = 0.03f, MaxScale = 0.5f, DefaultMaterial = "aluminum" },
            new PartTypeInfo { Type = "stabilizer", LabelJa = "姿勢安定ユニット", MinScale = 0.02f, MaxScale = 0.5f, DefaultShape = "box" },
            new PartTypeInfo { Type = "connector", LabelJa = "接続部", MinScale = 0.01f, MaxScale = 1.0f, DefaultMaterial = "aluminum" },
            // DNA v2 で追加（docs/GENERAL_INVENTION_DESIGN.md 3章）。薄い部品・背の高い骨組みの範囲は AI 評価1回目（2026-11-09）の結果で広げた
            new PartTypeInfo { Type = "frame", LabelJa = "骨組み", MinScale = 0.005f, MaxScale = 2.2f, DefaultShape = "box", DefaultMaterial = "aluminum" },
            new PartTypeInfo { Type = "panel", LabelJa = "板", MinScale = 0.003f, MaxScale = 2.0f, DefaultShape = "box" },
            new PartTypeInfo { Type = "light", LabelJa = "発光部", MinScale = 0.002f, MaxScale = 1.0f },
            new PartTypeInfo { Type = "heater", LabelJa = "加熱部", MinScale = 0.001f, MaxScale = 0.5f, DefaultShape = "box", DefaultMaterial = "aluminum" },
            new PartTypeInfo { Type = "cooler", LabelJa = "冷却部", MinScale = 0.003f, MaxScale = 0.5f, DefaultShape = "box", DefaultMaterial = "aluminum" },
            new PartTypeInfo { Type = "motor", LabelJa = "駆動部", MinScale = 0.008f, MaxScale = 0.8f, DefaultMaterial = "steel" },
            new PartTypeInfo { Type = "gripper", LabelJa = "つかみ具", MinScale = 0.02f, MaxScale = 0.4f, DefaultShape = "box" },
            new PartTypeInfo { Type = "cushion", LabelJa = "緩衝材", MinScale = 0.005f, MaxScale = 1.0f, DefaultShape = "box", DefaultMaterial = "foam" },
            new PartTypeInfo { Type = "battery", LabelJa = "電池", MinScale = 0.002f, MaxScale = 0.5f, DefaultShape = "box" },
            new PartTypeInfo { Type = "solar", LabelJa = "太陽電池", MinScale = 0.002f, MaxScale = 1.0f, DefaultShape = "box", DefaultMaterial = "glass" },
            new PartTypeInfo { Type = "speaker", LabelJa = "音を出す部品", MinScale = 0.005f, MaxScale = 0.3f },
            new PartTypeInfo { Type = "strap", LabelJa = "ベルト・取り付け具", MinScale = 0.005f, MaxScale = 1.0f, DefaultShape = "box", DefaultMaterial = "fabric" },

            // 部品の拡充（2026-11-27、docs/DECISIONS.md D-41）。品番は Data/Catalog/Resources/ImpossibleLabCatalog/part_models.json（PartModels）
            // 動き
            new PartTypeInfo { Type = "hinge", LabelJa = "ちょうつがい", MinScale = 0.002f, MaxScale = 0.6f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "slide_rail", LabelJa = "スライドレール", MinScale = 0.005f, MaxScale = 1.5f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "telescopic", LabelJa = "伸縮ポール", MinScale = 0.01f, MaxScale = 2.0f, DefaultShape = "cylinder", DefaultMaterial = "aluminum", Group = "motion" },
            new PartTypeInfo { Type = "spring", LabelJa = "ばね", MinScale = 0.005f, MaxScale = 0.5f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "gear", LabelJa = "歯車・ベルト", MinScale = 0.005f, MaxScale = 0.5f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "latch", LabelJa = "ロック・留め金", MinScale = 0.005f, MaxScale = 0.2f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "crawler", LabelJa = "クローラー", MinScale = 0.03f, MaxScale = 1.2f, DefaultShape = "box", DefaultMaterial = "rubber", Group = "motion" },
            new PartTypeInfo { Type = "caster", LabelJa = "キャスター", MinScale = 0.015f, MaxScale = 0.2f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "motion" },
            new PartTypeInfo { Type = "leg", LabelJa = "脚", MinScale = 0.01f, MaxScale = 1.2f, DefaultShape = "cylinder", DefaultMaterial = "aluminum", Group = "motion" },
            // 流体・風
            new PartTypeInfo { Type = "pump", LabelJa = "ポンプ", MinScale = 0.01f, MaxScale = 0.4f, DefaultShape = "cylinder", Group = "fluid" },
            new PartTypeInfo { Type = "tank", LabelJa = "タンク", MinScale = 0.02f, MaxScale = 1.0f, DefaultShape = "cylinder", Group = "fluid" },
            new PartTypeInfo { Type = "nozzle", LabelJa = "ノズル", MinScale = 0.005f, MaxScale = 0.2f, DefaultShape = "cone", Group = "fluid" },
            new PartTypeInfo { Type = "valve", LabelJa = "弁", MinScale = 0.008f, MaxScale = 0.2f, DefaultShape = "box", DefaultMaterial = "steel", Group = "fluid" },
            new PartTypeInfo { Type = "hose", LabelJa = "ホース・チューブ", MinScale = 0.002f, MaxScale = 2.0f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "fluid" },
            new PartTypeInfo { Type = "fan", LabelJa = "ファン", MinScale = 0.005f, MaxScale = 0.5f, DefaultShape = "box", Group = "fluid" },
            // 光・音・知らせる
            new PartTypeInfo { Type = "display", LabelJa = "画面", MinScale = 0.002f, MaxScale = 0.6f, DefaultShape = "box", Group = "output" },
            new PartTypeInfo { Type = "vibrator", LabelJa = "振動モーター", MinScale = 0.002f, MaxScale = 0.06f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "output" },
            new PartTypeInfo { Type = "reflector", LabelJa = "反射材", MinScale = 0.001f, MaxScale = 1.0f, DefaultShape = "box", Group = "output" },
            // 電気
            new PartTypeInfo { Type = "switch", LabelJa = "スイッチ・ボタン", MinScale = 0.003f, MaxScale = 0.1f, DefaultShape = "box", Group = "power" },
            new PartTypeInfo { Type = "radio", LabelJa = "無線モジュール", MinScale = 0.002f, MaxScale = 0.15f, DefaultShape = "box", Group = "power" },
            new PartTypeInfo { Type = "charger", LabelJa = "ワイヤレス充電", MinScale = 0.002f, MaxScale = 0.3f, DefaultShape = "cylinder", Group = "power" },
            new PartTypeInfo { Type = "capacitor", LabelJa = "コンデンサ", MinScale = 0.005f, MaxScale = 0.15f, DefaultShape = "cylinder", DefaultMaterial = "aluminum", Group = "power" },
            // 熱
            new PartTypeInfo { Type = "heat_sink", LabelJa = "放熱板", MinScale = 0.005f, MaxScale = 0.4f, DefaultShape = "box", DefaultMaterial = "aluminum", Group = "thermal" },
            new PartTypeInfo { Type = "insulation", LabelJa = "断熱材", MinScale = 0.002f, MaxScale = 1.5f, DefaultShape = "box", DefaultMaterial = "foam", Group = "thermal" },
            // 取り付け
            new PartTypeInfo { Type = "clip", LabelJa = "クリップ", MinScale = 0.005f, MaxScale = 0.15f, DefaultShape = "box", Group = "mounting" },
            new PartTypeInfo { Type = "suction_cup", LabelJa = "吸盤", MinScale = 0.003f, MaxScale = 0.15f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "mounting" },
            new PartTypeInfo { Type = "magnet", LabelJa = "磁石", MinScale = 0.003f, MaxScale = 0.1f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mounting" },
            new PartTypeInfo { Type = "hook", LabelJa = "フック", MinScale = 0.005f, MaxScale = 0.2f, DefaultShape = "box", DefaultMaterial = "steel", Group = "mounting" },
            new PartTypeInfo { Type = "velcro", LabelJa = "面ファスナー", MinScale = 0.003f, MaxScale = 0.6f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "mounting" },
            new PartTypeInfo { Type = "handle", LabelJa = "取っ手", MinScale = 0.01f, MaxScale = 0.6f, DefaultShape = "box", Group = "mounting" },
            // 守る
            new PartTypeInfo { Type = "gasket", LabelJa = "防水パッキン", MinScale = 0.001f, MaxScale = 1.0f, DefaultShape = "ring", DefaultMaterial = "rubber", Group = "protection" },
            new PartTypeInfo { Type = "mesh_cover", LabelJa = "メッシュの覆い", MinScale = 0.001f, MaxScale = 1.0f, DefaultShape = "box", DefaultMaterial = "steel", Group = "protection" },
            new PartTypeInfo { Type = "window", LabelJa = "透明な窓", MinScale = 0.001f, MaxScale = 1.0f, DefaultShape = "box", DefaultMaterial = "glass", Group = "protection" },

            // 部品の拡充 第2弾（2026-12-01、機能 第2弾と、第1弾の表で★を付けた部品。docs/DECISIONS.md D-68）
            // 流体・風
            new PartTypeInfo { Type = "sprinkler", LabelJa = "スプリンクラー", MinScale = 0.01f, MaxScale = 0.5f, DefaultShape = "cylinder", Group = "fluid" },
            new PartTypeInfo { Type = "duct", LabelJa = "ダクト", MinScale = 0.01f, MaxScale = 2.0f, DefaultShape = "cylinder", Group = "fluid" },
            new PartTypeInfo { Type = "suction_inlet", LabelJa = "吸い込み口", MinScale = 0.005f, MaxScale = 0.6f, DefaultShape = "box", Group = "fluid" },
            new PartTypeInfo { Type = "filter", LabelJa = "フィルター", MinScale = 0.002f, MaxScale = 0.8f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "fluid" },
            new PartTypeInfo { Type = "atomizer", LabelJa = "霧化器", MinScale = 0.005f, MaxScale = 0.3f, DefaultShape = "cylinder", Group = "fluid" },
            // 掃除と手入れ
            new PartTypeInfo { Type = "brush", LabelJa = "ブラシ", MinScale = 0.005f, MaxScale = 0.8f, DefaultShape = "box", Group = "cleaning" },
            new PartTypeInfo { Type = "wiper", LabelJa = "モップ・ワイパー", MinScale = 0.003f, MaxScale = 0.8f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "cleaning" },
            new PartTypeInfo { Type = "roller", LabelJa = "ローラー", MinScale = 0.01f, MaxScale = 0.6f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "cleaning" },
            // 入れる・出す
            new PartTypeInfo { Type = "dispenser", LabelJa = "ディスペンサー", MinScale = 0.01f, MaxScale = 0.4f, DefaultShape = "box", Group = "storage" },
            new PartTypeInfo { Type = "hopper", LabelJa = "ホッパー", MinScale = 0.03f, MaxScale = 1.0f, DefaultShape = "box", Group = "storage" },
            new PartTypeInfo { Type = "drawer", LabelJa = "引き出し", MinScale = 0.03f, MaxScale = 1.0f, DefaultShape = "box", Group = "storage" },
            new PartTypeInfo { Type = "holder", LabelJa = "ホルダー", MinScale = 0.01f, MaxScale = 0.4f, DefaultShape = "box", Group = "storage" },
            // 光・音・知らせる
            new PartTypeInfo { Type = "projector", LabelJa = "プロジェクター", MinScale = 0.02f, MaxScale = 0.5f, DefaultShape = "box", Group = "output" },
            // 体と暮らし
            new PartTypeInfo { Type = "seat", LabelJa = "座面", MinScale = 0.01f, MaxScale = 1.2f, DefaultShape = "box", Group = "living" },
            new PartTypeInfo { Type = "backrest", LabelJa = "背もたれ", MinScale = 0.01f, MaxScale = 1.2f, DefaultShape = "box", Group = "living" },
            new PartTypeInfo { Type = "massage_ball", LabelJa = "もみ玉", MinScale = 0.01f, MaxScale = 0.15f, DefaultShape = "sphere", DefaultMaterial = "rubber", Group = "living" },

            // 部品の拡充 第3弾（2026-12-01、機能 第3弾と、部品の表の残り。docs/DECISIONS.md D-69）
            // 動き
            new PartTypeInfo { Type = "winch", LabelJa = "ウインチ", MinScale = 0.02f, MaxScale = 0.6f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "rope", LabelJa = "ロープ・ワイヤー", MinScale = 0.001f, MaxScale = 3.0f, DefaultShape = "cylinder", DefaultMaterial = "fabric", Group = "motion" },
            new PartTypeInfo { Type = "conveyor", LabelJa = "コンベア", MinScale = 0.03f, MaxScale = 3.0f, DefaultShape = "box", DefaultMaterial = "rubber", Group = "motion" },
            new PartTypeInfo { Type = "turntable", LabelJa = "ターンテーブル", MinScale = 0.005f, MaxScale = 1.5f, DefaultShape = "cylinder", Group = "motion" },
            new PartTypeInfo { Type = "brake", LabelJa = "ブレーキ", MinScale = 0.005f, MaxScale = 0.4f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "solenoid", LabelJa = "ソレノイド", MinScale = 0.005f, MaxScale = 0.15f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "scissor_lift", LabelJa = "はさみ型リフト", MinScale = 0.02f, MaxScale = 2.0f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            new PartTypeInfo { Type = "weight", LabelJa = "おもり", MinScale = 0.01f, MaxScale = 0.6f, DefaultShape = "box", DefaultMaterial = "steel", Group = "motion" },
            // 流体・風
            new PartTypeInfo { Type = "airbag", LabelJa = "エアバッグ・風船", MinScale = 0.01f, MaxScale = 2.0f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "fluid" },
            // 入れる・出す
            new PartTypeInfo { Type = "tray", LabelJa = "トレイ・棚板", MinScale = 0.003f, MaxScale = 1.5f, DefaultShape = "box", Group = "storage" },
            new PartTypeInfo { Type = "pouch", LabelJa = "袋・ポーチ", MinScale = 0.02f, MaxScale = 0.8f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "storage" },
            // 電気
            new PartTypeInfo { Type = "hand_generator", LabelJa = "手回し発電機", MinScale = 0.02f, MaxScale = 0.4f, DefaultShape = "box", Group = "power" },
            new PartTypeInfo { Type = "piezo", LabelJa = "圧電板", MinScale = 0.0003f, MaxScale = 0.5f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "power" },
            new PartTypeInfo { Type = "power_plug", LabelJa = "電源プラグ", MinScale = 0.01f, MaxScale = 0.2f, DefaultShape = "box", Group = "power" },
            // 体と暮らし
            new PartTypeInfo { Type = "helmet_shell", LabelJa = "ヘルメットの殻", MinScale = 0.05f, MaxScale = 0.5f, DefaultShape = "box", Group = "living" },
            new PartTypeInfo { Type = "glove", LabelJa = "手袋", MinScale = 0.01f, MaxScale = 0.4f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "living" },
            new PartTypeInfo { Type = "shoe_sole", LabelJa = "靴底", MinScale = 0.01f, MaxScale = 0.4f, DefaultShape = "box", DefaultMaterial = "rubber", Group = "living" },
            new PartTypeInfo { Type = "shoe", LabelJa = "靴（片足）", MinScale = 0.03f, MaxScale = 0.5f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "living" },
            new PartTypeInfo { Type = "garment", LabelJa = "服の生地", MinScale = 0.002f, MaxScale = 2.0f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "living" },
            new PartTypeInfo { Type = "planter", LabelJa = "プランター", MinScale = 0.05f, MaxScale = 1.5f, DefaultShape = "box", Group = "living" },
            new PartTypeInfo { Type = "umbrella_frame", LabelJa = "傘の骨", MinScale = 0.02f, MaxScale = 1.6f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "living" },
            // ↓ 部品 110 種類（2026-12-25、ArtSource/data/parts_200*.py から書き出し。手で直さない）
            // からくり
            new PartTypeInfo { Type = "cam", LabelJa = "カム", MinScale = 0.0048f, MaxScale = 0.084f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "crank", LabelJa = "クランク", MinScale = 0.0096f, MaxScale = 0.2f, DefaultShape = "box", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "lead_screw", LabelJa = "送りねじ", MinScale = 0.0072f, MaxScale = 0.56f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "ratchet", LabelJa = "ラチェット", MinScale = 0.006f, MaxScale = 0.12f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "clutch", LabelJa = "クラッチ", MinScale = 0.015f, MaxScale = 0.089f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "damper", LabelJa = "ダンパー", MinScale = 0.0072f, MaxScale = 0.35f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "flywheel", LabelJa = "はずみ車", MinScale = 0.0048f, MaxScale = 0.28f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "universal_joint", LabelJa = "自在継手", MinScale = 0.0096f, MaxScale = 0.16f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "bearing", LabelJa = "軸受け", MinScale = 0.0042f, MaxScale = 0.17f, DefaultShape = "ring", DefaultMaterial = "steel", Group = "mechanism" },
            new PartTypeInfo { Type = "mainspring", LabelJa = "ぜんまい", MinScale = 0.0096f, MaxScale = 0.13f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "mechanism" },
            // 体の補助
            new PartTypeInfo { Type = "air_muscle", LabelJa = "空気の人工筋肉", MinScale = 0.0084f, MaxScale = 0.56f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "assist" },
            new PartTypeInfo { Type = "sma_wire", LabelJa = "形状記憶ワイヤー", MinScale = 0.0048f, MaxScale = 0.14f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "assist" },
            new PartTypeInfo { Type = "air_cylinder", LabelJa = "空気シリンダー", MinScale = 0.014f, MaxScale = 0.45f, DefaultShape = "cylinder", DefaultMaterial = "aluminum", Group = "assist" },
            new PartTypeInfo { Type = "power_band", LabelJa = "強いゴム", MinScale = 0.0024f, MaxScale = 0.84f, DefaultShape = "box", DefaultMaterial = "rubber", Group = "assist" },
            new PartTypeInfo { Type = "joint_brace", LabelJa = "関節サポーター", MinScale = 0.039f, MaxScale = 0.45f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "assist" },
            new PartTypeInfo { Type = "exo_frame", LabelJa = "体に沿う骨組み", MinScale = 0.054f, MaxScale = 1.2f, DefaultShape = "box", DefaultMaterial = "aluminum", Group = "assist" },
            new PartTypeInfo { Type = "lumbar_belt", LabelJa = "腰ベルト", MinScale = 0.072f, MaxScale = 0.49f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "assist" },
            new PartTypeInfo { Type = "cane_tip", LabelJa = "つえの先", MinScale = 0.025f, MaxScale = 0.24f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "assist" },
            new PartTypeInfo { Type = "shoulder_pad", LabelJa = "肩当て", MinScale = 0.01f, MaxScale = 0.49f, DefaultShape = "box", DefaultMaterial = "foam", Group = "assist" },
            // 水
            new PartTypeInfo { Type = "float", LabelJa = "浮き", MinScale = 0.03f, MaxScale = 1.2f, DefaultShape = "cylinder", DefaultMaterial = "foam", Group = "water" },
            new PartTypeInfo { Type = "screw_prop", LabelJa = "スクリュー", MinScale = 0.014f, MaxScale = 0.26f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "water" },
            new PartTypeInfo { Type = "rudder_fin", LabelJa = "かじ・ひれ", MinScale = 0.0048f, MaxScale = 0.59f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "water" },
            new PartTypeInfo { Type = "anchor", LabelJa = "いかり", MinScale = 0.06f, MaxScale = 0.59f, DefaultShape = "box", DefaultMaterial = "steel", Group = "water" },
            new PartTypeInfo { Type = "water_wheel", LabelJa = "水車", MinScale = 0.024f, MaxScale = 0.84f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "water" },
            new PartTypeInfo { Type = "rain_gutter", LabelJa = "雨どい", MinScale = 0.015f, MaxScale = 1.4f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "water" },
            new PartTypeInfo { Type = "water_filter", LabelJa = "浄水カートリッジ", MinScale = 0.03f, MaxScale = 0.42f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "water" },
            new PartTypeInfo { Type = "faucet_adapter", LabelJa = "蛇口アダプター", MinScale = 0.012f, MaxScale = 0.13f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "water" },
            new PartTypeInfo { Type = "shower_head", LabelJa = "シャワーヘッド", MinScale = 0.036f, MaxScale = 0.31f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "water" },
            new PartTypeInfo { Type = "absorb_mat", LabelJa = "吸水マット", MinScale = 0.0048f, MaxScale = 0.84f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "water" },
            // 空と風
            new PartTypeInfo { Type = "wing", LabelJa = "翼", MinScale = 0.0036f, MaxScale = 1.7f, DefaultShape = "box", DefaultMaterial = "foam", Group = "air" },
            new PartTypeInfo { Type = "tail_fin", LabelJa = "尾翼", MinScale = 0.024f, MaxScale = 0.56f, DefaultShape = "box", DefaultMaterial = "foam", Group = "air" },
            new PartTypeInfo { Type = "parachute", LabelJa = "パラシュート", MinScale = 0.1f, MaxScale = 2f, DefaultShape = "dome", DefaultMaterial = "fabric", Group = "air" },
            new PartTypeInfo { Type = "sail", LabelJa = "帆", MinScale = 0.0024f, MaxScale = 2f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "air" },
            new PartTypeInfo { Type = "wind_turbine", LabelJa = "風車", MinScale = 0.036f, MaxScale = 1.7f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "air" },
            new PartTypeInfo { Type = "prop_guard", LabelJa = "プロペラガード", MinScale = 0.01f, MaxScale = 0.49f, DefaultShape = "ring", DefaultMaterial = "plastic", Group = "air" },
            new PartTypeInfo { Type = "landing_leg", LabelJa = "着陸脚", MinScale = 0.03f, MaxScale = 0.63f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "air" },
            new PartTypeInfo { Type = "wind_vane", LabelJa = "風向き板", MinScale = 0.018f, MaxScale = 0.7f, DefaultShape = "box", DefaultMaterial = "aluminum", Group = "air" },
            new PartTypeInfo { Type = "windshield", LabelJa = "風よけ", MinScale = 0.036f, MaxScale = 0.84f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "air" },
            // 熱と料理
            new PartTypeInfo { Type = "hot_plate", LabelJa = "ホットプレート", MinScale = 0.012f, MaxScale = 0.37f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "cooking" },
            new PartTypeInfo { Type = "induction_coil", LabelJa = "IHコイル", MinScale = 0.015f, MaxScale = 0.28f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "cooking" },
            new PartTypeInfo { Type = "steam_maker", LabelJa = "蒸気発生器", MinScale = 0.03f, MaxScale = 0.28f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "cooking" },
            new PartTypeInfo { Type = "stirrer", LabelJa = "かき混ぜ棒", MinScale = 0.027f, MaxScale = 0.31f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "cooking" },
            new PartTypeInfo { Type = "pot", LabelJa = "鍋", MinScale = 0.06f, MaxScale = 0.35f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "cooking" },
            new PartTypeInfo { Type = "thermostat", LabelJa = "サーモスタット", MinScale = 0.0096f, MaxScale = 0.12f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "cooking" },
            new PartTypeInfo { Type = "heat_store", LabelJa = "蓄熱材", MinScale = 0.0072f, MaxScale = 0.35f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "cooking" },
            new PartTypeInfo { Type = "ice_pack", LabelJa = "保冷剤", MinScale = 0.009f, MaxScale = 0.37f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "cooking" },
            new PartTypeInfo { Type = "range_hood", LabelJa = "換気フード", MinScale = 0.09f, MaxScale = 0.84f, DefaultShape = "box", DefaultMaterial = "steel", Group = "cooking" },
            // 光と表示
            new PartTypeInfo { Type = "lens", LabelJa = "レンズ", MinScale = 0.006f, MaxScale = 0.16f, DefaultShape = "cylinder", DefaultMaterial = "glass", Group = "optics" },
            new PartTypeInfo { Type = "mirror", LabelJa = "ミラー", MinScale = 0.0024f, MaxScale = 0.42f, DefaultShape = "box", DefaultMaterial = "glass", Group = "optics" },
            new PartTypeInfo { Type = "diffuser", LabelJa = "拡散板", MinScale = 0.001f, MaxScale = 0.42f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "optics" },
            new PartTypeInfo { Type = "color_filter", LabelJa = "カラーフィルター", MinScale = 0.0024f, MaxScale = 0.12f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "optics" },
            new PartTypeInfo { Type = "optical_fiber", LabelJa = "光ファイバー", MinScale = 0.006f, MaxScale = 0.42f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "optics" },
            new PartTypeInfo { Type = "braille_display", LabelJa = "点字表示", MinScale = 0.01f, MaxScale = 0.26f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "optics" },
            new PartTypeInfo { Type = "dimming_film", LabelJa = "調光フィルム", MinScale = 0.001f, MaxScale = 1.3f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "optics" },
            new PartTypeInfo { Type = "lampshade", LabelJa = "ランプシェード", MinScale = 0.084f, MaxScale = 0.42f, DefaultShape = "cone", DefaultMaterial = "fabric", Group = "optics" },
            new PartTypeInfo { Type = "sign_plate", LabelJa = "表示プレート", MinScale = 0.0012f, MaxScale = 0.3f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "optics" },
            // 電気と制御
            new PartTypeInfo { Type = "control_board", LabelJa = "制御基板", MinScale = 0.006f, MaxScale = 0.097f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "control" },
            new PartTypeInfo { Type = "motor_driver", LabelJa = "モータードライバー", MinScale = 0.0072f, MaxScale = 0.098f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "control" },
            new PartTypeInfo { Type = "relay", LabelJa = "リレー", MinScale = 0.012f, MaxScale = 0.087f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "control" },
            new PartTypeInfo { Type = "fuse", LabelJa = "ヒューズ", MinScale = 0.0024f, MaxScale = 0.063f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "control" },
            new PartTypeInfo { Type = "voltage_converter", LabelJa = "電圧変換器", MinScale = 0.0084f, MaxScale = 0.16f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "control" },
            new PartTypeInfo { Type = "charge_controller", LabelJa = "充電回路", MinScale = 0.0036f, MaxScale = 0.19f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "control" },
            new PartTypeInfo { Type = "cable", LabelJa = "配線", MinScale = 0.012f, MaxScale = 0.35f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "control" },
            new PartTypeInfo { Type = "antenna", LabelJa = "アンテナ", MinScale = 0.0078f, MaxScale = 0.28f, DefaultShape = "cylinder", DefaultMaterial = "rubber", Group = "control" },
            new PartTypeInfo { Type = "emergency_stop", LabelJa = "非常停止ボタン", MinScale = 0.018f, MaxScale = 0.16f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "control" },
            new PartTypeInfo { Type = "memory_card", LabelJa = "記録カード", MinScale = 0.0024f, MaxScale = 0.084f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "control" },
            // しまう・開ける
            new PartTypeInfo { Type = "lid", LabelJa = "ふた", MinScale = 0.009f, MaxScale = 0.28f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "opening" },
            new PartTypeInfo { Type = "sliding_door", LabelJa = "引き戸", MinScale = 0.0048f, MaxScale = 2f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "opening" },
            new PartTypeInfo { Type = "shutter", LabelJa = "シャッター", MinScale = 0.027f, MaxScale = 1.4f, DefaultShape = "box", DefaultMaterial = "aluminum", Group = "opening" },
            new PartTypeInfo { Type = "zipper", LabelJa = "ファスナー", MinScale = 0.0018f, MaxScale = 0.56f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "opening" },
            new PartTypeInfo { Type = "divider", LabelJa = "仕切り板", MinScale = 0.027f, MaxScale = 0.42f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "opening" },
            new PartTypeInfo { Type = "pill_case", LabelJa = "薬ケース", MinScale = 0.015f, MaxScale = 0.3f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "opening" },
            new PartTypeInfo { Type = "code_lock", LabelJa = "暗証番号の鍵", MinScale = 0.012f, MaxScale = 0.23f, DefaultShape = "box", DefaultMaterial = "steel", Group = "opening" },
            new PartTypeInfo { Type = "basket", LabelJa = "かご", MinScale = 0.072f, MaxScale = 0.56f, DefaultShape = "box", DefaultMaterial = "steel", Group = "opening" },
            new PartTypeInfo { Type = "ic_tag", LabelJa = "ICタグ", MinScale = 0.0012f, MaxScale = 0.14f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "opening" },
            // 安全・防災
            new PartTypeInfo { Type = "anti_slip_sheet", LabelJa = "滑り止めシート", MinScale = 0.0012f, MaxScale = 0.84f, DefaultShape = "box", DefaultMaterial = "rubber", Group = "guard" },
            new PartTypeInfo { Type = "handrail", LabelJa = "手すり", MinScale = 0.042f, MaxScale = 1.2f, DefaultShape = "box", DefaultMaterial = "steel", Group = "guard" },
            new PartTypeInfo { Type = "fence", LabelJa = "柵", MinScale = 0.012f, MaxScale = 1.4f, DefaultShape = "box", DefaultMaterial = "steel", Group = "guard" },
            new PartTypeInfo { Type = "safety_belt", LabelJa = "安全ベルト", MinScale = 0.0072f, MaxScale = 0.84f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "guard" },
            new PartTypeInfo { Type = "joint_pad", LabelJa = "ひざ・ひじ当て", MinScale = 0.015f, MaxScale = 0.31f, DefaultShape = "box", DefaultMaterial = "foam", Group = "guard" },
            new PartTypeInfo { Type = "goggles", LabelJa = "ゴーグル", MinScale = 0.027f, MaxScale = 0.26f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "guard" },
            new PartTypeInfo { Type = "earmuff", LabelJa = "イヤーマフ", MinScale = 0.0084f, MaxScale = 0.28f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "guard" },
            new PartTypeInfo { Type = "sound_panel", LabelJa = "防音材", MinScale = 0.0024f, MaxScale = 1.4f, DefaultShape = "box", DefaultMaterial = "foam", Group = "guard" },
            new PartTypeInfo { Type = "face_mask", LabelJa = "マスク", MinScale = 0.024f, MaxScale = 0.24f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "guard" },
            new PartTypeInfo { Type = "emergency_bell", LabelJa = "非常ベル", MinScale = 0.03f, MaxScale = 0.21f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "guard" },
            // 洗う・乾かす
            new PartTypeInfo { Type = "sponge", LabelJa = "洗うスポンジ", MinScale = 0.021f, MaxScale = 0.38f, DefaultShape = "box", DefaultMaterial = "foam", Group = "laundry" },
            new PartTypeInfo { Type = "sticky_roller", LabelJa = "粘着ローラー", MinScale = 0.027f, MaxScale = 0.42f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "laundry" },
            new PartTypeInfo { Type = "hanger", LabelJa = "ハンガー", MinScale = 0.0072f, MaxScale = 0.77f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "laundry" },
            new PartTypeInfo { Type = "drying_rod", LabelJa = "物干しざお", MinScale = 0.015f, MaxScale = 2f, DefaultShape = "cylinder", DefaultMaterial = "aluminum", Group = "laundry" },
            new PartTypeInfo { Type = "rotary_drum", LabelJa = "回転ドラム", MinScale = 0.1f, MaxScale = 0.54f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "laundry" },
            new PartTypeInfo { Type = "wringer", LabelJa = "しぼり器", MinScale = 0.06f, MaxScale = 0.54f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "laundry" },
            new PartTypeInfo { Type = "desiccant", LabelJa = "乾燥剤", MinScale = 0.0048f, MaxScale = 0.34f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "laundry" },
            new PartTypeInfo { Type = "trash_bin", LabelJa = "ごみ箱", MinScale = 0.072f, MaxScale = 0.87f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "laundry" },
            // 庭とペット
            new PartTypeInfo { Type = "plant_stake", LabelJa = "支柱", MinScale = 0.0036f, MaxScale = 1.3f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "garden" },
            new PartTypeInfo { Type = "greenhouse_cover", LabelJa = "温室カバー", MinScale = 0.13f, MaxScale = 1.7f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "garden" },
            new PartTypeInfo { Type = "potting_soil", LabelJa = "培養土", MinScale = 0.036f, MaxScale = 0.42f, DefaultShape = "box", DefaultMaterial = "foam", Group = "garden" },
            new PartTypeInfo { Type = "seeder", LabelJa = "種まき器", MinScale = 0.027f, MaxScale = 0.76f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "garden" },
            new PartTypeInfo { Type = "hydro_tray", LabelJa = "水耕トレー", MinScale = 0.054f, MaxScale = 0.84f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "garden" },
            new PartTypeInfo { Type = "pet_bowl", LabelJa = "ペットの器", MinScale = 0.03f, MaxScale = 0.3f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "garden" },
            new PartTypeInfo { Type = "pet_collar", LabelJa = "首輪", MinScale = 0.0072f, MaxScale = 0.25f, DefaultShape = "ring", DefaultMaterial = "fabric", Group = "garden" },
            new PartTypeInfo { Type = "pet_leash", LabelJa = "リード", MinScale = 0.018f, MaxScale = 0.56f, DefaultShape = "box", DefaultMaterial = "fabric", Group = "garden" },
            new PartTypeInfo { Type = "perch", LabelJa = "止まり木", MinScale = 0.0084f, MaxScale = 0.56f, DefaultShape = "cylinder", DefaultMaterial = "plastic", Group = "garden" },
            // 音楽と遊び
            new PartTypeInfo { Type = "music_string", LabelJa = "弦", MinScale = 0.0036f, MaxScale = 0.2f, DefaultShape = "cylinder", DefaultMaterial = "steel", Group = "play" },
            new PartTypeInfo { Type = "keyboard_keys", LabelJa = "鍵盤", MinScale = 0.015f, MaxScale = 0.73f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "play" },
            new PartTypeInfo { Type = "drum_skin", LabelJa = "太鼓の皮", MinScale = 0.015f, MaxScale = 0.35f, DefaultShape = "cylinder", DefaultMaterial = "fabric", Group = "play" },
            new PartTypeInfo { Type = "bell", LabelJa = "鈴", MinScale = 0.006f, MaxScale = 0.084f, DefaultShape = "sphere", DefaultMaterial = "steel", Group = "play" },
            new PartTypeInfo { Type = "toy_block", LabelJa = "積み木", MinScale = 0.0066f, MaxScale = 0.28f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "play" },
            new PartTypeInfo { Type = "ball", LabelJa = "ボール", MinScale = 0.04f, MaxScale = 0.28f, DefaultShape = "sphere", DefaultMaterial = "rubber", Group = "play" },
            new PartTypeInfo { Type = "swing_seat", LabelJa = "ブランコの座面", MinScale = 0.018f, MaxScale = 1.3f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "play" },
            new PartTypeInfo { Type = "joystick", LabelJa = "ジョイスティック", MinScale = 0.015f, MaxScale = 0.2f, DefaultShape = "box", DefaultMaterial = "plastic", Group = "play" },
            // ↑ 部品 110 種類
        };

        /// <summary>部品のまとまり（AI への説明と画面の並び）。</summary>
        public static readonly NamedOption[] PartGroups =
        {
            new NamedOption("structure", "本体・骨組み"), new NamedOption("motion", "動き"), new NamedOption("power", "電気"),
            new NamedOption("sensing", "センサー"), new NamedOption("output", "光・音・知らせる"), new NamedOption("thermal", "熱"),
            new NamedOption("fluid", "流体・風"), new NamedOption("mounting", "取り付け"), new NamedOption("protection", "守る"),
            new NamedOption("cleaning", "掃除と手入れ"), new NamedOption("storage", "入れる・出す"), new NamedOption("living", "体と暮らし"),
            // 2026-12-25：部品 110 種類の分野
            new NamedOption("mechanism", "からくり"), new NamedOption("assist", "体の補助"), new NamedOption("water", "水"),
            new NamedOption("air", "空と風"), new NamedOption("cooking", "熱と料理"), new NamedOption("optics", "光と表示"),
            new NamedOption("control", "電気と制御"), new NamedOption("opening", "しまう・開ける"), new NamedOption("guard", "安全・防災"),
            new NamedOption("laundry", "洗う・乾かす"), new NamedOption("garden", "庭とペット"), new NamedOption("play", "音楽と遊び"),
        };

        static readonly HashSet<string> FieldGroups = new HashSet<string>
        {
            "mechanism", "assist", "water", "air", "cooking", "optics", "control", "opening", "guard", "laundry", "garden", "play",
        };

        /// <summary>種類の名前だけで何の部品か分かる種類か（分野ごとに足した 110 種類。部品の id から名前を推測しない）。</summary>
        public static bool IsFieldPart(string type) => Part(type) is PartTypeInfo p && FieldGroups.Contains(p.Group);

        /// <summary>前からある部品のまとまり（表に Group を書かずに済むよう、ここでまとめて決める）。</summary>
        static readonly Dictionary<string, string> LegacyGroups = new Dictionary<string, string>
        {
            ["wheel"] = "motion", ["arm"] = "motion", ["thruster"] = "motion", ["motor"] = "motion", ["gripper"] = "motion", ["stabilizer"] = "motion",
            ["sensor"] = "sensing", ["light"] = "output", ["speaker"] = "output", ["heater"] = "thermal", ["cooler"] = "thermal",
            ["battery"] = "power", ["solar"] = "power", ["strap"] = "mounting", ["cushion"] = "protection",
        };

        static LabCatalog()
        {
            foreach (var p in PartTypes) if (LegacyGroups.TryGetValue(p.Type, out var g)) p.Group = g;
        }

        /// <summary>
        /// 部品の形。箱・円柱・球・カプセルは Unity の標準の形（と部品キット）、ドーム・円すい・輪は組み立てるときに作る形（Core/FormMesher）。
        /// 大きさ：ドームは [直径, 盛り上がりの高さ, 直径]（下が開いた曲面の板）、円すいは [下の直径, 高さ, 下の直径]（上は下の 30%）、輪は [外の直径, 輪の太さ, 外の直径]（寝かせた輪）。
        /// </summary>
        public static readonly NamedOption[] Shapes =
        {
            new NamedOption("box", "箱"), new NamedOption("cylinder", "円柱"), new NamedOption("sphere", "球"), new NamedOption("capsule", "カプセル"),
            new NamedOption("dome", "ドーム"), new NamedOption("cone", "円すい"), new NamedOption("ring", "輪"),
        };

        public static readonly MaterialInfo[] Materials =
        {
            new MaterialInfo { Id = "plastic", LabelJa = "樹脂", DensityKgM3 = 1050f, PriceJpyPerKg = 5000f },
            new MaterialInfo { Id = "aluminum", LabelJa = "アルミ", DensityKgM3 = 2700f, PriceJpyPerKg = 8000f },
            new MaterialInfo { Id = "steel", LabelJa = "鉄", DensityKgM3 = 7850f, PriceJpyPerKg = 3000f },
            new MaterialInfo { Id = "fabric", LabelJa = "布", DensityKgM3 = 400f, PriceJpyPerKg = 4000f },
            new MaterialInfo { Id = "foam", LabelJa = "発泡材", DensityKgM3 = 30f, PriceJpyPerKg = 20000f },
            new MaterialInfo { Id = "rubber", LabelJa = "ゴム", DensityKgM3 = 1100f, PriceJpyPerKg = 4000f },
            new MaterialInfo { Id = "glass", LabelJa = "ガラス", DensityKgM3 = 2500f, PriceJpyPerKg = 6000f },
        };

        /// <summary>分類用のタグ（実験場とは結び付けない）。最初の3つは DNA v1 のカテゴリと同じ。</summary>
        public static readonly NamedOption[] Tags =
        {
            new NamedOption("protection", "防護"), new NamedOption("carrier", "運搬"), new NamedOption("mobility", "移動"),
            new NamedOption("lighting", "照明"), new NamedOption("thermal", "温度"), new NamedOption("safety", "安全"),
            new NamedOption("assist", "身体補助"), new NamedOption("sensing", "検知・通知"), new NamedOption("daily", "生活"),
            new NamedOption("outdoor", "屋外"),
        };

        /// <summary>使う場面のタグ（発明ライブラリーの絞り込み。docs/PUBLISH_LIBRARY.md 9章の8）。</summary>
        public static readonly NamedOption[] Scenes =
        {
            new NamedOption("life", "生活"), new NamedOption("work", "仕事"), new NamedOption("leisure", "娯楽"),
            new NamedOption("travel", "移動"), new NamedOption("health", "健康"), new NamedOption("outdoor", "屋外"),
        };

        public static NamedOption Scene(string id) => Scenes.FirstOrDefault(x => x.Id == id);

        /// <summary>取り付け位置（人型モデルのどこに付くか、または自走・飛行・設置）。</summary>
        public static readonly NamedOption[] Mounts =
        {
            new NamedOption("head", "頭"), new NamedOption("back", "背中"), new NamedOption("waist", "腰"),
            new NamedOption("wrist", "手首"), new NamedOption("hand", "手"), new NamedOption("foot", "足"),
            new NamedOption("ground", "床"), new NamedOption("air", "空中"), new NamedOption("fixed", "設置"),
        };

        /// <summary>タグを日本語で「防護・安全」のようにつなぐ。</summary>
        public static string TagsJa(IEnumerable<string> tags) => string.Join("・", tags.Select(t => Tag(t)?.LabelJa ?? t));

        public static NamedOption Shape(string id) => Shapes.FirstOrDefault(x => x.Id == id);

        /// <summary>
        /// 部品の種類に合わない形を直す。車輪の箱は円柱にする（車輪の scale は [直径, 幅, 直径] で、アプリが円柱を横倒しにして表す。
        /// 箱のままだと寝かせた板になる。2026-12-01、AI の設計で 4 件あった）。傘の骨は開いた骨の形（円柱のキット）だけにする
        /// （ドームにすると骨が中の詰まった殻になる。2026-12-01、AI の設計で 1 件）。直さないときは null。
        /// </summary>
        public static string FixShape(string type, string shape) =>
            type == "wheel" && shape == "box" ? "cylinder"
            : type == "umbrella_frame" && shape != "cylinder" ? "cylinder" : null;
        public static MaterialInfo Material(string id) => Materials.FirstOrDefault(x => x.Id == id);
        public static NamedOption Tag(string id) => Tags.FirstOrDefault(x => x.Id == id);
        public static NamedOption Mount(string id) => Mounts.FirstOrDefault(x => x.Id == id);
        /// <summary>demonstrated：動きを再現して見せるが、数値では検証しない（動作プログラム、仕様 28.7）。</summary>
        public static readonly string[] FunctionStatuses = { "simulated", "simplified", "demonstrated", "unverifiable" };
        public static string FunctionStatusJa(string s) => s == "simulated" ? "検証する" : s == "simplified" ? "単純化して検証" : s == "demonstrated" ? "動きで見せる" : "検証できない";

        public static readonly BehaviorInfo[] Behaviors =
        new BehaviorInfo[] {
            new BehaviorInfo { Type = "follow_user", LabelJa = "ユーザー追従", Parameters = new[] {
                P("speed", "追従速度", "m/s", 0.1f, 3f, 1f),
                P("followDistance", "追従距離", "m", 0.5f, 3f, 1.2f) } },
            new BehaviorInfo { Type = "avoid_obstacle", LabelJa = "障害物回避", Parameters = new[] {
                P("detectionRange", "検知距離", "m", 0.2f, 5f, 1.5f) } },
            new BehaviorInfo { Type = "carry_load", LabelJa = "積載", Parameters = new[] {
                P("capacity", "積載量", "kg", 0f, 30f, 5f, "0.0") } },
            new BehaviorInfo { Type = "hover", LabelJa = "浮遊", Parameters = new[] {
                P("lift", "揚力", "", 0f, 1f, 0.5f),
                P("maxHeight", "最大高度", "m", 0.2f, 3f, 2f) } },
            new BehaviorInfo { Type = "move_forward", LabelJa = "推進", Parameters = new[] {
                P("thrust", "推力", "", 0f, 1f, 0.5f),
                P("speedLimit", "速度上限", "m/s", 0.1f, 3f, 1.5f) } },
            new BehaviorInfo { Type = "stabilize", LabelJa = "姿勢安定", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "stabilizer", "body" }, Parameters = new[] {
                P("stabilizationStrength", "安定化の強さ", "", 0f, 1f, 0.3f) } },
            new BehaviorInfo { Type = "follow_head", LabelJa = "頭上追従", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "body", "canopy" }, Parameters = new[] {
                P("heightOffset", "頭上からの高さ", "m", 0.15f, 0.8f, 0.35f),
                // 風上への寄せ：0 は頭の真上、1 は雨の傾きの分だけ風上に寄り、胴の中ほどを覆う位置（風の向きと強さを測れる前提）
                P("windLead", "風上への寄せ", "", 0f, 1f, 0f) } },
            new BehaviorInfo { Type = "rain_shield", LabelJa = "雨よけ判定", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "canopy" }, Parameters = new[] {
                P("radius", "防護半径", "m", 0.2f, 1.5f, 0.6f, "0.00", 0.9f, "大型化で重量と風荷重が増すと仮定"),
                P("effectiveness", "遮水効率", "", 0.1f, 1f, 0.9f, "0.00", 0.95f, "縁からの跳ね返り・漏れを仮定"),
                P("skirtLength", "側面カバーの長さ", "m", 0f, 0.6f, 0f) } },

            // ---- 機能ブロック 第1弾（3週目）。計算式は Core/Blocks/BlockModels.cs・docs/blocks.md。実験場への組み込みは4週目 ----
            new BehaviorInfo { Type = "illuminate", LabelJa = "照明", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "light" }, ModelJa = "光度 I = lm ÷ (2π(1−cos(θ/2)))、床の照度 E = I cosα ÷ d²", Parameters = new[] {
                P("lumens", "明るさ", "lm", 10f, 2000f, 150f, "0"),
                P("beamAngleDeg", "光の広がり", "°", 10f, 160f, 60f, "0"),
                P("tiltDeg", "下向きの角度", "°", 0f, 90f, 45f, "0") } },
            new BehaviorInfo { Type = "heat", LabelJa = "加温", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "heater" }, ModelJa = "集中定数の熱モデル C dT/dt = 電力×効率 − G(T − 外気温)", Parameters = new[] {
                P("powerW", "加熱の電力", "W", 1f, 100f, 10f, "0") } },
            new BehaviorInfo { Type = "cool", LabelJa = "冷却", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "cooler", "fan" }, ModelJa = "集中定数の熱モデル C dT/dt = −電力×成績係数 − G(T − 外気温)", Parameters = new[] {
                P("powerW", "冷却の電力", "W", 1f, 100f, 10f, "0") } },
            new BehaviorInfo { Type = "sun_shade", LabelJa = "日よけ", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "canopy", "panel" }, ModelJa = "平行光線で、円柱にした人型モデルの影を判定する", Parameters = new[] {
                P("radius", "日よけの半径", "m", 0.2f, 1.5f, 0.6f),
                P("opacity", "遮光率", "", 0.1f, 1f, 0.9f) } },
            new BehaviorInfo { Type = "impact_cushion", LabelJa = "衝撃吸収", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "cushion", "helmet_shell", "shoe_sole", "shoe", "joint_pad", "landing_leg" }, ModelJa = "ばね・ダンパーの落下モデル。厚みを使い切ると硬くなる", Parameters = new[] {
                P("thicknessM", "緩衝材の厚み", "m", 0.005f, 0.2f, 0.03f, "0.000"),
                P("stiffness", "緩衝材の硬さ", "N/m", 500f, 200000f, 20000f, "0") } },
            new BehaviorInfo { Type = "grip", LabelJa = "つかむ", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "gripper", "arm" }, ModelJa = "2面ではさむ：2μF ≥ m(g + 揺れの加速度)", Parameters = new[] {
                P("gripForceN", "つかむ力", "N", 1f, 200f, 30f, "0"),
                P("openingM", "開き幅", "m", 0.02f, 0.6f, 0.2f) } },
            new BehaviorInfo { Type = "lift_load", LabelJa = "持ち上げ", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "arm", "motor", "telescopic", "slide_rail", "scissor_lift", "air_cylinder", "lead_screw" }, ModelJa = "一定の速さで持ち上げる：電力 = m g v ÷ 効率", Parameters = new[] {
                P("maxLoadKg", "持ち上げられる重さ", "kg", 0.5f, 30f, 5f, "0.0"),
                P("liftHeightM", "持ち上げられる高さ", "m", 0.1f, 2f, 0.8f),
                P("speed", "持ち上げる速さ", "m/s", 0.05f, 1f, 0.2f) } },
            // ---- 機能ブロック 第2弾（6週目）。計算式は Core/Blocks/MassAndDriveModels.cs・docs/blocks.md 8章 ----
            new BehaviorInfo { Type = "drive", LabelJa = "走行", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "wheel", "motor", "body", "crawler" }, ModelJa = "坂の角度 ≤ 上れる角度なら制限速度で上る。電力 P = m g (sinθ + 転がり抵抗係数 cosθ) v ÷ 駆動効率", Parameters = new[] {
                P("speedLimit", "走る速さ", "m/s", 0.1f, 3f, 1f, "0.0"),
                P("maxSlopeDeg", "上れる坂の角度", "°", 0f, 30f, 10f, "0") } },
            new BehaviorInfo { Type = "detect", LabelJa = "検知", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "sensor" }, ModelJa = "距離・視野角・障害物による遮りの幾何判定", Parameters = new[] {
                P("rangeM", "検知距離", "m", 0.5f, 30f, 5f, "0.0"),
                P("fovDeg", "視野角", "°", 10f, 360f, 90f, "0") } },
            new BehaviorInfo { Type = "alert", LabelJa = "通知", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "light", "speaker", "display", "vibrator", "emergency_bell", "bell" }, ModelJa = "音：距離の逆二乗で弱まる、光：点の光が気づく照度に届く距離", Parameters = new[] {
                P("loudnessDb", "1 m 先の音の大きさ", "dB", 0f, 110f, 80f, "0"),
                P("lightLumens", "光の明るさ", "lm", 0f, 500f, 50f, "0"),
                P("flashHz", "点滅の速さ", "Hz", 0f, 10f, 2f, "0.0") } },
            // ---- 機能 第1弾の追加（2026-12-01、いまある部品だけで作れる機能）。計算式は Core/Blocks/BlockModels2.cs・docs/blocks.md 15章 ----
            new BehaviorInfo { Type = "spray_water", LabelJa = "水を出す", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "nozzle", "pump", "hose", "valve", "sprinkler", "shower_head", "faucet_adapter" }, ModelJa = "水の速さ v = Cv√(2P/ρ)、放物線の距離 × 空気抵抗の割合、扇形（スプリンクラーは回って円）に降る。電力 = 圧力 × 流量 ÷ ポンプの効率", Parameters = new[] {
                P("flowLpm", "流量", "L/分", 0.05f, 30f, 2f, "0.0#"),
                P("pressureKPa", "水の圧力", "kPa", 10f, 500f, 150f, "0"),
                P("sprayDeg", "水の広がり", "°", 0f, 120f, 30f, "0"),
                P("aimDeg", "上向きの角度", "°", -60f, 60f, 20f, "0") } },
            new BehaviorInfo { Type = "blow_air", LabelJa = "風を送る", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "fan" }, ModelJa = "丸い吹き出し口の風：口から K·D の先は u = u0 K D ÷ 距離 で弱まる。電力 = ½ρAu0³ ÷ ファンの効率（ファンをその回転で回す電力 = 品番の電力 × 回転数の比³ の方が大きければ、そちら）", Parameters = new[] {
                P("airSpeed", "吹き出しの風速", "m/s", 0.5f, 25f, 4f, "0.0") } },
            new BehaviorInfo { Type = "show_display", LabelJa = "画面に出す", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "display", "projector" }, ModelJa = "読める距離 = 文字の高さ ÷ tan(20 分)。周りの光が映る分とのコントラスト比 3 以上で読める。プロジェクターは光束 ÷ 映す面積で明るさが決まる", Parameters = new[] {
                P("charHeightMm", "文字の高さ", "mm", 2f, 500f, 20f, "0"),
                P("brightnessNits", "画面の明るさ", "cd/m²", 50f, 5000f, 400f, "0") } },
            new BehaviorInfo { Type = "attach", LabelJa = "くっつく", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "magnet", "suction_cup", "clip", "hook", "velcro", "latch", "holder" }, ModelJa = "取り付けの力 ≥ 重さ × g × 揺れの倍率 なら外れない", Parameters = new[] {
                P("holdForceN", "取り付けの力", "N", 1f, 2000f, 30f, "0") } },
            new BehaviorInfo { Type = "open_close", LabelJa = "開け閉め", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "hinge", "latch", "slide_rail", "motor", "drawer", "solenoid", "lid", "sliding_door", "shutter", "zipper" }, ModelJa = "近づいて決めた距離に入ると開き始め、開き切るまでの時間がかかる。着くまでに開き切らなければ待つ", Parameters = new[] {
                P("openAngleDeg", "開く角度", "°", 10f, 180f, 90f, "0"),
                P("openSec", "開き切るまでの時間", "秒", 0.2f, 10f, 1.5f, "0.0"),
                P("triggerM", "近づくと開く距離（0 は手で開ける）", "m", 0f, 3f, 1f, "0.0") } },
            new BehaviorInfo { Type = "play_audio", LabelJa = "音声を流す", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "speaker" }, ModelJa = "声は距離の逆二乗で弱まり、周りの騒音より 15 dB 大きい所まで聞き取れる", Parameters = new[] {
                P("loudnessDb", "1 m 先の声の大きさ", "dB", 40f, 110f, 70f, "0") } },
            new BehaviorInfo { Type = "notify_phone", LabelJa = "スマホに知らせる", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "radio", "antenna", "control_board" }, ModelJa = "電波の弱まり PL = 40 + 10 n log10(距離) ＋ 壁の数 × 壁1枚の弱まり。スマホの受信感度 ＋ 余裕 まで届く", Parameters = new[] {
                P("txPowerDbm", "電波の強さ", "dBm", -20f, 20f, 0f, "0"),
                P("sendPerHour", "1時間に送る回数", "回", 1f, 3600f, 60f, "0") } },
            new BehaviorInfo { Type = "navigate", LabelJa = "道案内", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "vibrator" }, ModelJa = "曲がり角の手前で振動して知らせる。GPS のずれと、気づいて曲がるまでに歩く距離より早く知らせれば曲がれる", Parameters = new[] {
                P("vibrationG", "振動の強さ", "G", 0.1f, 5f, 1f, "0.0"),
                P("noticeM", "曲がり角の手前で知らせる距離", "m", 2f, 30f, 10f, "0") } },
            // ---- 機能 第2弾（2026-12-01、暮らしの家事・健康）。計算式は Core/Blocks/BlockModels3.cs・docs/blocks.md 16章 ----
            new BehaviorInfo { Type = "vacuum", LabelJa = "吸い込む", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "suction_inlet", "fan" }, ModelJa = "吸い込み口の風速 = 風量 ÷ (口の幅 × 床との隙間)。粒の大きさで決まる風速以上なら吸い上げる。通った床の割合 1 − e^(−幅 × 速さ × 時間 ÷ 広さ)", Parameters = new[] {
                P("airflowM3h", "風量", "m³/時", 5f, 300f, 40f, "0"),
                P("sweepSpeed", "動かす速さ", "m/s", 0.05f, 1.5f, 0.3f, "0.00") } },
            new BehaviorInfo { Type = "scrub", LabelJa = "こする・拭く", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "brush", "wiper", "roller", "sponge", "sticky_roller" }, ModelJa = "押し付ける圧力で 1 回に落ちる割合 1 − e^(−圧力 ÷ 落ちにくさ)。拭いた回数だけ重ねる", Parameters = new[] {
                P("pressN", "押し付ける力", "N", 0.5f, 100f, 10f, "0.0"),
                P("sweepSpeed", "動かす速さ", "m/s", 0.05f, 1.5f, 0.3f, "0.00") } },
            new BehaviorInfo { Type = "purify_air", LabelJa = "空気をきれいにする", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "filter" }, ModelJa = "きれいな空気の量 = 風量 × フィルターの捕集率。部屋の空気が 1 時間に入れ替わる回数 = きれいな空気の量 ÷ 部屋の容積", Parameters = new[] {
                P("airflowM3h", "風量", "m³/時", 10f, 1000f, 120f, "0") } },
            new BehaviorInfo { Type = "humidify", LabelJa = "加湿・香り", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "atomizer" }, ModelJa = "霧の量と換気で、部屋の湿度は 1 − e^(−換気回数 × 時間) の形で上がる", Parameters = new[] {
                P("mistMlH", "霧の量", "mL/時", 10f, 1500f, 300f, "0") } },
            new BehaviorInfo { Type = "dispense", LabelJa = "決まった量を出す", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "dispenser", "seeder" }, ModelJa = "1 回の量は、仕組みで決まるばらつきで前後する。ホッパーの容積 × かさ密度 ÷ 1 回の量 が出せる回数", Parameters = new[] {
                P("portionG", "1回の量", "g", 1f, 500f, 20f, "0"),
                P("timesPerDay", "1日に出す回数", "回", 1f, 24f, 2f, "0") } },
            new BehaviorInfo { Type = "massage", LabelJa = "もむ・ほぐす", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "massage_ball" }, ModelJa = "当たる強さ = 押す力 ÷ 玉が当たる面積。痛みを感じ始める圧力と比べる", Parameters = new[] {
                P("pressN", "押す力", "N", 1f, 200f, 30f, "0"),
                P("minutes", "1回の時間", "分", 1f, 60f, 15f, "0") } },
            new BehaviorInfo { Type = "support_body", LabelJa = "体を支える", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "seat", "backrest" }, ModelJa = "座面を両端で支えた板とみなし、曲げの強さで支えられる重さを出す。もたれる力で後ろに倒れないかを見る", Parameters = new[] {
                P("userKg", "支える人の重さ", "kg", 10f, 150f, 70f, "0") } },
            // ---- 機能 第3弾（2026-12-01、動きと電気）。計算式は Core/Blocks/BlockModels4.cs・docs/blocks.md 17章 ----
            new BehaviorInfo { Type = "hoist", LabelJa = "巻き上げる", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "winch", "motor" }, ModelJa = "ロープで吊るして巻き上げる：電力 = 重さ × g × 速さ ÷ 効率。ロープが切れる力 ÷ 重さ を安全率 5 と比べる", Parameters = new[] {
                P("maxLoadKg", "巻き上げられる重さ", "kg", 0.5f, 500f, 20f, "0.#"),
                P("speed", "巻き上げる速さ", "m/s", 0.02f, 1f, 0.15f) } },
            new BehaviorInfo { Type = "convey", LabelJa = "ベルトで運ぶ", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "conveyor" }, ModelJa = "1 分に運べる数 = 速さ × 60 ÷ (物の長さ ＋ 間)。ベルトに載る重さを耐荷重と比べる。傾きが摩擦の角度を超えると物が滑り落ちる", Parameters = new[] {
                P("beltSpeed", "ベルトの速さ", "m/s", 0.02f, 2f, 0.2f),
                P("inclineDeg", "ベルトの傾き", "°", 0f, 30f, 0f, "0") } },
            new BehaviorInfo { Type = "rotate_table", LabelJa = "台を回す", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "turntable", "motor" }, ModelJa = "載せた物は 角速度² × 半径 の加速度で外へ押される。摩擦で支えられる μg を超えると滑る。台の耐荷重と比べる", Parameters = new[] {
                P("rpm", "回る速さ", "回/分", 0.5f, 60f, 5f, "0.#") } },
            new BehaviorInfo { Type = "inflate", LabelJa = "ふくらませる", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "airbag" }, ModelJa = "床に当たる前にふくらめば、中の圧力 × 当たる面積の力で止める。つぶれる厚みの中で止まれば衝撃は小さい", Parameters = new[] {
                P("pressureKPa", "中の圧力", "kPa", 0.3f, 60f, 4f, "0.#"),
                P("inflateSec", "ふくらむまでの時間", "秒", 0.03f, 30f, 0.5f, "0.0#") } },
            new BehaviorInfo { Type = "generate_power", LabelJa = "発電する", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "hand_generator", "piezo", "solar", "wind_turbine", "water_wheel" }, ModelJa = "手回し：発電の電力 × 回す時間 × 充電の効率。圧電：1 歩の電気 × 歩数。太陽電池：定格 × 日なたの時間 × 割合", Parameters = new[] {
                P("useMinutes", "1日に回す・踏む時間", "分", 0f, 240f, 10f, "0") } },
            new BehaviorInfo { Type = "fold", LabelJa = "折りたたむ・広げる", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "umbrella_frame", "hinge", "telescopic" }, ModelJa = "たたんだ長さ = 広げた長さ ÷ 段数 ＋ つなぎ目の分。広げる時間は仕組みの速さより短くできない", Parameters = new[] {
                P("sections", "たたむ段数", "段", 1f, 6f, 3f, "0"),
                P("openSec", "広げる時間", "秒", 0.3f, 30f, 2f, "0.0") } },
            new BehaviorInfo { Type = "brake_stop", LabelJa = "止める", RequiresTargetPart = true,
                AllowedTargetTypes = new[] { "brake", "wheel", "caster" }, ModelJa = "止める力 = ブレーキの力とタイヤの摩擦の小さい方。坂で下へ引く力 m g sinθ より大きければ止まっていられる。止まるまでの距離 = 速さ² ÷ (2 × 減速)", Parameters = new[] {
                P("brakeForceN", "ブレーキの力", "N", 5f, 3000f, 150f, "0") } },
        }.Concat(FieldCatalog.Behaviors).ToArray(); // 2026-12-25：分野の機能 22

        public static readonly CategoryInfo[] Categories =
        {
            new CategoryInfo { Id = "protection", LabelJa = "防護", ExperimentAvailable = true },
            new CategoryInfo { Id = "carrier", LabelJa = "運搬", ExperimentAvailable = true },
            new CategoryInfo { Id = "mobility", LabelJa = "移動", ExperimentAvailable = true },
        };

        public const string DefaultAppearance = "lab_white";
        public static readonly AppearancePreset[] Appearances =
        {
            new AppearancePreset { Id = "lab_white", LabelJa = "研究所ホワイト", BodyRgb = 0xE8EDF1, AccentRgb = 0x0EA5E9 },
            new AppearancePreset { Id = "safety_orange", LabelJa = "セーフティオレンジ", BodyRgb = 0xE8862A, AccentRgb = 0x1E293B },
            new AppearancePreset { Id = "night_navy", LabelJa = "ナイトネイビー", BodyRgb = 0x2B3A55, AccentRgb = 0x38BDF8 },
            new AppearancePreset { Id = "field_green", LabelJa = "フィールドグリーン", BodyRgb = 0x4E7A5A, AccentRgb = 0xF8FAFC },
            new AppearancePreset { Id = "graphite", LabelJa = "グラファイト", BodyRgb = 0x4A4F57, AccentRgb = 0xF59E0B },
        };
        public static AppearancePreset Appearance(string id) => Appearances.FirstOrDefault(a => a.Id == id);

        static ParameterInfo P(string key, string label, string unit, float min, float max, float def,
            string format = "0.00", float? realityMax = null, string realityReason = null) =>
            new ParameterInfo { Key = key, LabelJa = label, Unit = unit, Min = min, Max = max, Default = def,
                Format = format, RealityMax = realityMax, RealityReason = realityReason };

        public static PartTypeInfo Part(string type) => PartTypes.FirstOrDefault(p => p.Type == type);
        public static BehaviorInfo Behavior(string type) => Behaviors.FirstOrDefault(b => b.Type == type);
        public static CategoryInfo Category(string id) => Categories.FirstOrDefault(c => c.Id == id);

        public static IEnumerable<string> PartTypeIds => PartTypes.Select(p => p.Type);
        public static IEnumerable<string> BehaviorTypeIds => Behaviors.Select(b => b.Type);
        /// <summary>AI設計プロキシに渡す機能（ExposeToAi）。</summary>
        public static IEnumerable<BehaviorInfo> AiBehaviors => Behaviors.Where(b => b.ExposeToAi);

        /// <summary>AI設計プロキシ用に書き出すカタログ（proxy/catalog.json）。部品・機能の唯一の出典はこのクラス。</summary>
        public static string ToProxyJson()
        {
            var parts = new Newtonsoft.Json.Linq.JArray(PartTypes.Select(p => new Newtonsoft.Json.Linq.JObject
            {
                ["type"] = p.Type, ["labelJa"] = p.LabelJa, ["minScale"] = p.MinScale, ["maxScale"] = p.MaxScale, ["group"] = p.Group,
                ["defaultShape"] = p.DefaultShape, ["defaultMaterial"] = p.DefaultMaterial,
            }));
            var behaviors = new Newtonsoft.Json.Linq.JArray(AiBehaviors.Select(b => new Newtonsoft.Json.Linq.JObject
            {
                ["type"] = b.Type, ["labelJa"] = b.LabelJa, ["requiresTargetPart"] = b.RequiresTargetPart,
                ["allowedTargetTypes"] = new Newtonsoft.Json.Linq.JArray(b.AllowedTargetTypes),
                ["parameters"] = new Newtonsoft.Json.Linq.JArray(b.Parameters.Select(p => new Newtonsoft.Json.Linq.JObject
                {
                    ["key"] = p.Key, ["labelJa"] = p.LabelJa, ["unit"] = p.Unit ?? "", ["min"] = p.Min, ["max"] = p.Max, ["default"] = p.Default,
                })),
                ["modelJa"] = b.ModelJa ?? "",
            }));
            Newtonsoft.Json.Linq.JArray Named(IEnumerable<NamedOption> xs) => new Newtonsoft.Json.Linq.JArray(xs.Select(x => new Newtonsoft.Json.Linq.JObject { ["id"] = x.Id, ["labelJa"] = x.LabelJa }));
            Newtonsoft.Json.Linq.JArray Strs(IEnumerable<string> xs) => new Newtonsoft.Json.Linq.JArray(xs);
            var experiments = new Newtonsoft.Json.Linq.JObject
            {
                ["scenarios"] = new Newtonsoft.Json.Linq.JArray(ExperimentCatalog.Scenarios.Select(x => new Newtonsoft.Json.Linq.JObject
                {
                    ["id"] = x.Id, ["labelJa"] = x.LabelJa, ["description"] = x.Description, ["allowedModules"] = Strs(x.AllowedModules),
                })),
                ["modules"] = new Newtonsoft.Json.Linq.JArray(ExperimentCatalog.Modules.Select(m => new Newtonsoft.Json.Linq.JObject
                {
                    ["id"] = m.Id, ["labelJa"] = m.LabelJa,
                    ["params"] = new Newtonsoft.Json.Linq.JArray(m.Params.Select(p => new Newtonsoft.Json.Linq.JObject
                    { ["key"] = p.Key, ["labelJa"] = p.LabelJa, ["unit"] = p.Unit ?? "", ["min"] = p.Min, ["max"] = p.Max, ["default"] = p.Default })),
                })),
                ["metrics"] = new Newtonsoft.Json.Linq.JArray(ExperimentCatalog.Metrics.Select(m => new Newtonsoft.Json.Linq.JObject
                {
                    ["key"] = m.Key, ["labelJa"] = m.LabelJa, ["unit"] = (m.Unit ?? "").Trim(), ["lowerIsBetter"] = m.LowerIsBetter, ["realityOnly"] = m.RealityOnly,
                    ["scenarios"] = Strs(m.Scenarios), ["anyBlocks"] = Strs(m.AnyBlocks), ["usesBlocks"] = Strs(m.UsesBlocks), ["modules"] = Strs(m.Modules), ["standModules"] = Strs(m.StandModules), ["min"] = m.Min, ["max"] = m.Max,
                    ["needsPower"] = m.NeedsPower, ["needs"] = m.Needs ?? "",
                    // アプリの既定の目安（AI が実験計画の基準に使う。2026-12-03）
                    ["defaultCriterion"] = ExperimentCatalog.DefaultCriteria.FirstOrDefault(d => d.Metric == m.Key) is PlanCriterion dc
                        ? new Newtonsoft.Json.Linq.JObject { ["op"] = dc.Op, ["value"] = dc.Value } : null,
                    // 安全と体の負担の計測か・規格で確かめた上限（サーバーが AI の計画を点検するのに使う。2026-12-07）
                    ["bodyOrSafety"] = SafetyCriteria.BodyAndSafetyMetrics.Contains(m.Key),
                    ["verifiedLimit"] = SafetyCriteria.Verified.FirstOrDefault(v => v.Metric == m.Key) is VerifiedLimit vl
                        ? new Newtonsoft.Json.Linq.JObject { ["op"] = vl.Op, ["value"] = vl.Value, ["appliesTo"] = vl.AppliesTo, ["sourceJa"] = vl.SourceJa } : null,
                })),
            };
            var cats = new Newtonsoft.Json.Linq.JArray(Categories.Select(c => new Newtonsoft.Json.Linq.JObject
            {
                ["id"] = c.Id, ["labelJa"] = c.LabelJa, ["experimentAvailable"] = c.ExperimentAvailable,
            }));
            var program = new Newtonsoft.Json.Linq.JObject
            {
                ["sensors"] = new Newtonsoft.Json.Linq.JArray(ProgramCatalog.Sensors.Select(s => new Newtonsoft.Json.Linq.JObject
                {
                    ["id"] = s.Id, ["labelJa"] = s.LabelJa, ["unit"] = s.Unit ?? "", ["min"] = s.Min, ["max"] = s.Max, ["isBool"] = s.IsBool, ["requires"] = s.Requires ?? "",
                })),
                ["actions"] = Strs(ProgramCatalog.Actions),
                ["ops"] = Strs(ProgramCatalog.Ops),
                ["limits"] = new Newtonsoft.Json.Linq.JObject
                {
                    ["maxRules"] = ProgramCatalog.MaxRules, ["maxActionsPerRule"] = ProgramCatalog.MaxActionsPerRule, ["maxFlags"] = ProgramCatalog.MaxFlags,
                    ["maxConditions"] = ProgramCatalog.MaxConditions, ["maxLabelLength"] = ProgramCatalog.MaxLabelLength,
                    ["maxJoints"] = ProgramCatalog.MaxJoints, ["maxJointDepth"] = ProgramCatalog.MaxJointDepth,
                    ["maxCooldown"] = ProgramCatalog.MaxCooldown, ["minWait"] = ProgramCatalog.MinWait, ["maxWait"] = ProgramCatalog.MaxWait,
                    ["hingeLimit"] = ProgramCatalog.HingeLimit, ["hingeSpeedMin"] = ProgramCatalog.HingeSpeedMin, ["hingeSpeedMax"] = ProgramCatalog.HingeSpeedMax,
                    ["sliderLimit"] = ProgramCatalog.SliderLimit, ["sliderSpeedMin"] = ProgramCatalog.SliderSpeedMin, ["sliderSpeedMax"] = ProgramCatalog.SliderSpeedMax,
                },
            };
            var root = new Newtonsoft.Json.Linq.JObject
            {
                ["generatedBy"] = "ImpossibleLab.Core.LabCatalog.ToProxyJson (Unity で再生成すること。手で編集しない)",
                ["schemaVersion"] = InventionDna.CurrentSchemaVersion,
                ["partTypes"] = parts, ["behaviors"] = behaviors, ["categories"] = cats,
                ["tags"] = Named(Tags), ["scenes"] = Named(Scenes), ["mounts"] = Named(Mounts), ["shapes"] = Named(Shapes), ["partGroups"] = Named(PartGroups),
                ["partModels"] = PartModels.ToProxyJson(),
                ["materials"] = new Newtonsoft.Json.Linq.JArray(Materials.Select(m => new Newtonsoft.Json.Linq.JObject { ["id"] = m.Id, ["labelJa"] = m.LabelJa, ["densityKgM3"] = m.DensityKgM3, ["priceJpyPerKg"] = m.PriceJpyPerKg })),
                ["functionStatuses"] = Strs(FunctionStatuses),
                ["experiments"] = experiments,
                ["program"] = program,
                ["appearances"] = new Newtonsoft.Json.Linq.JArray(Appearances.Select(a => new Newtonsoft.Json.Linq.JObject { ["id"] = a.Id, ["labelJa"] = a.LabelJa })),
                ["limits"] = new Newtonsoft.Json.Linq.JObject
                {
                    ["maxParts"] = InventionConstraints.HardMaxParts, ["maxBehaviors"] = MaxBehaviors,
                    ["positionLimitXZ"] = PositionLimitXZ, ["positionMinY"] = PositionMinY, ["positionMaxY"] = PositionMaxY,
                    ["maxNameLength"] = MaxNameLength, ["maxPurposeLength"] = MaxPurposeLength, ["maxRequestLength"] = RequestRules.MaxRequestLength,
                    ["maxTags"] = MaxTags, ["maxFunctionNeeds"] = MaxFunctionNeeds, ["maxNeedLength"] = MaxNeedLength, ["maxNoteLength"] = MaxNoteLength,
                    ["maxOverviewLength"] = MaxOverviewLength, ["maxRoleLength"] = MaxRoleLength, ["maxHowLength"] = MaxHowLength,
                    ["maxUsersLength"] = MaxUsersLength, ["maxScenes"] = MaxScenes,
                    ["maxPlans"] = ProxyProtocol.MaxPlans, ["maxModules"] = ExperimentCatalog.MaxModules, ["maxMetrics"] = ExperimentCatalog.MaxMetrics,
                    ["maxCriteria"] = ExperimentCatalog.MaxCriteria, ["maxReasonLength"] = ExperimentCatalog.MaxReasonLength,
                    ["minDurationSec"] = RainExperimentConfig.MinDuration, ["maxDurationSec"] = RainExperimentConfig.MaxDuration,
                },
            };
            return root.ToString(Newtonsoft.Json.Formatting.Indented);
        }

        public static string FormatValue(ParameterInfo info, float value) =>
            value.ToString(info.Format, System.Globalization.CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(info.Unit) ? "" : " " + info.Unit);
    }
}
