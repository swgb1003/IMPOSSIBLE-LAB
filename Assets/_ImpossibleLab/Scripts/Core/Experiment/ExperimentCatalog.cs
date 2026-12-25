using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>シナリオ（人型モデルや装置の行動）。</summary>
    public sealed class ScenarioInfo
    {
        public string Id, LabelJa, Description;
        /// <summary>このシナリオで使える環境モジュール。</summary>
        public string[] AllowedModules = new string[0];
        /// <summary>合否を実験計画の合格条件で決める（4週目以降のシナリオ）。既存の3デモはモデルが決める。</summary>
        public bool JudgedByCriteria;
        /// <summary>画面で外せない環境モジュール（シナリオの計算に必要）。</summary>
        public string[] RequiredModules = new string[0];
    }

    public sealed class ModuleParam
    {
        public string Key, LabelJa, Unit = "";
        public float Min, Max, Default;
        /// <summary>画面の −／＋ で変える幅（0 なら範囲の 1/20 をきりのよい値に丸める）。</summary>
        public float Step;
        /// <summary>段階で選ぶ値（明るさのように桁が変わるもの）。指定があれば Step より優先。</summary>
        public float[] Levels;
        public bool Integer;
    }

    /// <summary>環境モジュール（雨・風・障害物など）。</summary>
    public sealed class ModuleInfo
    {
        public string Id, LabelJa;
        public ModuleParam[] Params;
        public ModuleParam Param(string key) => Params.FirstOrDefault(p => p.Key == key);
    }

    /// <summary>計測項目。計算式は docs/experiments.md。必要な条件がそろわない計測は実験計画の検証で拒否する。</summary>
    public sealed class MetricInfo
    {
        public string Key, LabelJa, Unit = "", Format = "0.00";
        public bool LowerIsBetter = true, Primary = true, RealityOnly;
        /// <summary>使えるシナリオ。</summary>
        public string[] Scenarios = new string[0];
        /// <summary>このどれかの機能が発明にあること（空なら不要）。</summary>
        public string[] AnyBlocks = new string[0];
        /// <summary>
        /// 発明にあれば値に効く機能（必須ではない。無くても測れる）。機能対応表とプロキシの計画の点検は、この機能の要望をこの計測で確かめられるとみなす
        /// （例：取り付けの余裕は、くっつく機能の取り付けの力を使う。2026-12-07）。
        /// </summary>
        public string[] UsesBlocks = new string[0];
        /// <summary>動作プログラムが必要（仕様 28.7）。</summary>
        public bool RequiresProgram;
        /// <summary>電気を使う部品か機能が必要（1日使う：EnergyModel.UsesPower）。</summary>
        public bool NeedsPower;
        /// <summary>確かめる実験の計測に要る発明の形（CheckModels.WhyNot のキー：worn・head・electric・battery・joint・heater・ground・flying・container・attacher・wind_resist・noisy・speaker・handle）。</summary>
        public string Needs;
        /// <summary>すべて必要な環境モジュール。</summary>
        public string[] Modules = new string[0];
        /// <summary>stand で測るときだけ追加で必要な環境モジュール（例：消費エネルギーは雨の実験でだけ出す）。</summary>
        public string[] StandModules = new string[0];
        /// <summary>合格条件に使える値の範囲。</summary>
        public float Min, Max;
        /// <summary>はい・いいえの計測（1＝はい）。画面では YesText／NoText と書く。</summary>
        public bool YesNo;
        public string YesText = "はい", NoText = "いいえ";

        public ExperimentMetric Make(float value) => new ExperimentMetric
        { Key = Key, LabelJa = LabelJa, Value = value, Format = Format, LowerIsBetter = LowerIsBetter, Unit = Unit, Primary = Primary };
    }

    /// <summary>
    /// 組み立て式の実験のカタログ（docs/GENERAL_INVENTION_DESIGN.md 5章）。唯一の出典はこのクラス。
    /// 2週目：既存3デモ（雨具・運搬・移動）。4週目：機能ブロック第1弾のためのシナリオ・環境モジュール・計測項目。
    /// </summary>
    public static class ExperimentCatalog
    {
        public const int MaxModules = 6, MaxMetrics = 8, MaxCriteria = 4, MaxReasonLength = 80;
        public const string Stand = "stand", WalkRoute = "walk_route", FlyToTarget = "fly_to_target";
        public const string SitStill = "sit_still", DropTest = "drop_test", LiftTask = "lift_task";
        public const string ClimbSlope = "climb_slope";
        /// <summary>動作プログラム（仕様 28.7）：人型モデルが設置した発明に近づいて離れる。</summary>
        public const string ApproachDevice = "approach_device";
        /// <summary>1日使う（電池の持ち。docs/blocks.md 9章）。</summary>
        public const string DailyUse = "daily_use";
        /// <summary>確かめる実験（2026-11-27。docs/blocks.md 14章）。</summary>
        public const string WearWalk = "wear_walk", OutdoorWeather = "outdoor_weather", SafetyCheck = "safety_check", KeepTemp = "keep_temp",
            StrengthCheck = "strength_check", NightRoad = "night_road", NoiseCheck = "noise_check", StepOver = "step_over";
        /// <summary>案内で歩く（2026-12-01、道案内。docs/blocks.md 15章）。確かめる実験と同じく開始時に一括で計算する。</summary>
        public const string GuidedWalk = "guided_walk";
        public static readonly string[] CheckScenarioIds = { WearWalk, OutdoorWeather, SafetyCheck, KeepTemp, StrengthCheck, NightRoad, NoiseCheck, StepOver, GuidedWalk };
        /// <summary>関節が目標に着く前に実験が終わったときの反応時間（秒）。</summary>
        public const float ReactionTimeout = 30f;

        public static readonly ScenarioInfo[] Scenarios =
        new ScenarioInfo[] {
            new ScenarioInfo { Id = Stand, LabelJa = "その場に立つ", Description = "人型モデルが立ち、装置が頭上などで働く",
                AllowedModules = new[] { "rain", "wind", "darkness", "sunlight", "targets", "obstacles", "garden", "breeze", "viewer", "phone", "floor", "room", "dispense", "items", "payload", "bag" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = WalkRoute, LabelJa = "ルートを歩く", Description = "案内役の人型モデルが決まったルートを歩き、装置がついていく",
                AllowedModules = new[] { "obstacles", "payload" }, RequiredModules = new[] { "obstacles", "payload" } },
            new ScenarioInfo { Id = FlyToTarget, LabelJa = "目標まで飛ぶ", Description = "人型モデルが装置で目標地点まで飛ぶ",
                AllowedModules = new[] { "target", "wind" }, RequiredModules = new[] { "target" } },
            new ScenarioInfo { Id = SitStill, LabelJa = "座って過ごす", Description = "人型モデルが座って過ごし、装置が温める・冷やす・もむ",
                AllowedModules = new[] { "temperature" }, RequiredModules = new[] { "temperature" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = DropTest, LabelJa = "落とす", Description = "発明品か守る物を落とし、床に当たるときの衝撃を測る",
                AllowedModules = new[] { "drop" }, RequiredModules = new[] { "drop" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = LiftTask, LabelJa = "持ち上げて置く", Description = "装置の持ち上げ機構か、つかみ具を使う人が、荷物を棚の高さまで持ち上げる",
                AllowedModules = new[] { "payload", "shelf" }, RequiredModules = new[] { "payload", "shelf" }, JudgedByCriteria = true },
            // 6週目：機能ブロック第2弾
            new ScenarioInfo { Id = ClimbSlope, LabelJa = "坂を上る", Description = "発明品が坂を上る。荷物を載せることもある",
                AllowedModules = new[] { "slope", "payload" }, RequiredModules = new[] { "slope" }, JudgedByCriteria = true },
            // 8週目：動作プログラム
            new ScenarioInfo { Id = ApproachDevice, LabelJa = "近づいて離れる", Description = "人型モデルが、設置した発明に近づいて留まり、離れる",
                AllowedModules = new[] { "approach" }, RequiredModules = new[] { "approach" }, JudgedByCriteria = true },
            // 2026-11-27：電池の持ち
            new ScenarioInfo { Id = DailyUse, LabelJa = "1日使う", Description = "人型モデルが発明を使って1日を過ごし、電池の減り方を見る",
                AllowedModules = new[] { "usage" }, RequiredModules = new[] { "usage" }, JudgedByCriteria = true },
            // 2026-11-27：確かめる実験
            new ScenarioInfo { Id = WearWalk, LabelJa = "身に付けて歩く", Description = "人型モデルが発明を身に付けて歩き、重さ・首にかかる力・前の見やすさを見る", JudgedByCriteria = true },
            // 風（任意）：あれば横風で斜めに降る雨も確かめる（2026-12-03）
            new ScenarioInfo { Id = OutdoorWeather, LabelJa = "雨と寒さの中で使う", Description = "雨・水たまり・寒さの中で使い、電気部品が濡れないか、電池が弱らないかを見る。風の条件を足すと、横風で斜めに降る雨も確かめる",
                AllowedModules = new[] { "outdoor", "wind" }, RequiredModules = new[] { "outdoor" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = SafetyCheck, LabelJa = "安全を確かめる", Description = "関節にはさまれる力・加熱部の表面温度・置いたときの倒れにくさ・落ちたときのエネルギーを見る", JudgedByCriteria = true },
            new ScenarioInfo { Id = KeepTemp, LabelJa = "中身の温度を保つ", Description = "格納部の中身の温度が、保ちたい時間のあいだ境目の温度を越えないかを見る",
                AllowedModules = new[] { "keep" }, RequiredModules = new[] { "keep" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = StrengthCheck, LabelJa = "取り付けと風", Description = "取り付け具が揺れに耐えるか、風で飛ばされないか、つかむ力で物がつぶれないかを見る",
                AllowedModules = new[] { "wind", "fragile" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = NightRoad, LabelJa = "夜道で車から見えるか", Description = "夜、車の運転者が発明に気づく距離と、車が止まるのに要る距離を比べる",
                AllowedModules = new[] { "car" }, RequiredModules = new[] { "car" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = NoiseCheck, LabelJa = "音を確かめる", Description = "動く音の大きさと、周りの騒音の中で知らせる音が聞こえる距離を見る",
                AllowedModules = new[] { "noise" }, RequiredModules = new[] { "noise" }, JudgedByCriteria = true },
            new ScenarioInfo { Id = StepOver, LabelJa = "段差を越える", Description = "床を走る発明が、段差に乗り上がれるかを見る",
                AllowedModules = new[] { "step" }, RequiredModules = new[] { "step" }, JudgedByCriteria = true },
            // 2026-12-01：機能 第1弾の追加（道案内）
            new ScenarioInfo { Id = GuidedWalk, LabelJa = "案内で歩く", Description = "人型モデルが知らない道を歩き、曲がり角ごとに発明の知らせで曲がれるかを見る",
                AllowedModules = new[] { "route" }, RequiredModules = new[] { "route" }, JudgedByCriteria = true },
        }.Concat(FieldCatalog.Scenarios).ToArray(); // 2026-12-25：分野の実験 15

        public static readonly ModuleInfo[] Modules =
        new ModuleInfo[] {
            new ModuleInfo { Id = "rain", LabelJa = "雨", Params = new[] { P("intensity", "雨量", "mm/h", 5f, 80f, 20f, step: 5f) } },
            new ModuleInfo { Id = "wind", LabelJa = "風", Params = new[] { P("speed", "風速", "m/s", 0f, 15f, 3f, step: 1f), P("directionDeg", "風向", "°", 0f, 359.9f, 90f, step: 45f) } },
            new ModuleInfo { Id = "obstacles", LabelJa = "障害物", Params = new[] { P("count", "障害物の数", "個", 0f, 10f, 4f, step: 1f, integer: true) } },
            new ModuleInfo { Id = "payload", LabelJa = "積荷", Params = new[] { P("kg", "積荷の重さ", "kg", 0f, 30f, 5f, step: 5f), P("sizeM", "積荷の幅", "m", 0.05f, 0.8f, 0.3f, step: 0.05f) } },
            new ModuleInfo { Id = "target", LabelJa = "目標地点", Params = new[] { P("distanceM", "目標までの距離", "m", 4f, 10f, 7f, step: 1f) } },
            // 4週目
            new ModuleInfo { Id = "darkness", LabelJa = "暗さ", Params = new[] { P("lux", "周りの明るさ", "lx", 0f, 1000f, 2f, levels: new[] { 0f, 0.2f, 1f, 2f, 5f, 10f, 20f, 50f, 100f, 300f, 1000f }) } },
            new ModuleInfo { Id = "temperature", LabelJa = "気温", Params = new[] { P("ambientC", "気温", "°C", -20f, 45f, 5f, step: 5f), P("targetDeltaC", "目標の温度変化", "°C", 1f, 20f, 5f, step: 1f), P("minutes", "過ごす時間", "分", 1f, 60f, 15f, step: 5f) } },
            new ModuleInfo { Id = "sunlight", LabelJa = "日差し", Params = new[] { P("elevationDeg", "太陽の高さ", "°", 5f, 90f, 60f, step: 5f), P("azimuthDeg", "太陽の方位", "°", 0f, 359.9f, 180f, step: 45f), P("irradiance", "日射の強さ", "W/m²", 100f, 1100f, 800f, step: 100f) } },
            new ModuleInfo { Id = "drop", LabelJa = "落下", Params = new[] { P("heightM", "落とす高さ", "m", 0.2f, 3f, 1f, step: 0.2f), P("massKg", "落とす物の重さ", "kg", 0.1f, 5f, 0.5f, step: 0.1f) } },
            new ModuleInfo { Id = "targets", LabelJa = "検知対象", Params = new[] { P("count", "対象の数", "個", 1f, 12f, 6f, step: 1f, integer: true) } },
            new ModuleInfo { Id = "shelf", LabelJa = "棚", Params = new[] { P("heightM", "棚の高さ", "m", 0.2f, 2f, 0.8f, step: 0.1f) } },
            // 6週目。4.76° は車いす用スロープの最大勾配（ADA 1:12）
            // 8週目：近づき方（approach_device）
            new ModuleInfo { Id = "approach", LabelJa = "近づき方", Params = new[] {
                P("count", "くり返す回数", "回", 1f, 10f, 3f, step: 1f, integer: true),
                P("speed", "歩く速さ", "m/s", 0.3f, 2f, 1f, step: 0.1f),
                P("nearM", "いちばん近づく距離", "m", 0.2f, 3f, 0.5f, step: 0.1f),
                P("farM", "離れる距離", "m", 1.5f, 6f, 3f, step: 0.5f),
                P("dwellSec", "近くに留まる時間", "秒", 0f, 10f, 2f, step: 1f) } },
            new ModuleInfo { Id = "slope", LabelJa = "坂", Params = new[] {
                P("angleDeg", "坂の角度", "°", 0f, 20f, 4.76f, levels: new[] { 0f, 2f, 4.76f, 6f, 8f, 10f, 12f, 15f, 20f }),
                P("lengthM", "坂の長さ", "m", 2f, 10f, 5f, step: 1f) } },
            // 2026-11-27：1日使う
            new ModuleInfo { Id = "usage", LabelJa = "使い方", Params = new[] {
                P("hoursPerDay", "1日に使う時間", "時間", 0.5f, 24f, 4f, step: 0.5f),
                P("activePercent", "動く時間の割合", "%", 5f, 100f, 20f, step: 5f),
                P("sunHours", "日なたにいる時間", "時間", 0f, 12f, 2f, step: 1f) } },
            // 2026-11-27：確かめる実験
            new ModuleInfo { Id = "outdoor", LabelJa = "雨の日の外", Params = new[] {
                P("puddleM", "水たまりの深さ", "m", 0f, 0.3f, 0.03f, levels: new[] { 0f, 0.01f, 0.03f, 0.05f, 0.1f, 0.2f, 0.3f }),
                P("ambientC", "気温", "°C", -20f, 40f, 0f, step: 5f) } },
            new ModuleInfo { Id = "keep", LabelJa = "中身の温度", Params = new[] {
                P("startC", "初めの温度", "°C", -20f, 100f, 70f, step: 5f),
                P("limitC", "保ちたい温度の境目", "°C", -20f, 100f, 55f, step: 5f),
                P("ambientC", "周りの気温", "°C", -20f, 45f, 10f, step: 5f),
                P("hours", "保ちたい時間", "時間", 0.5f, 24f, 3f, step: 0.5f) } },
            new ModuleInfo { Id = "fragile", LabelJa = "つかむ物", Params = new[] {
                P("crushN", "物がつぶれる力", "N", 5f, 500f, 50f, levels: new[] { 5f, 10f, 20f, 30f, 50f, 100f, 200f, 500f }) } },
            new ModuleInfo { Id = "car", LabelJa = "車", Params = new[] { P("speedKmh", "車の速さ", "km/h", 10f, 80f, 40f, step: 10f) } },
            new ModuleInfo { Id = "noise", LabelJa = "周りの騒音", Params = new[] { P("ambientDb", "騒音の大きさ", "dB", 30f, 90f, 55f, step: 5f) } },
            new ModuleInfo { Id = "step", LabelJa = "段差", Params = new[] {
                P("heightM", "段差の高さ", "m", 0.01f, 0.3f, 0.05f, levels: new[] { 0.01f, 0.02f, 0.03f, 0.05f, 0.08f, 0.1f, 0.15f, 0.2f, 0.3f }) } },
            // 2026-12-01：機能 第1弾の追加（水を出す・風を送る・画面に出す・スマホに知らせる・道案内）
            new ModuleInfo { Id = "garden", LabelJa = "花壇", Params = new[] {
                P("distanceM", "花壇の真ん中までの距離", "m", 0.5f, 10f, 3f, step: 0.5f),
                P("widthM", "花壇の幅", "m", 0.3f, 5f, 1f, step: 0.1f),
                P("depthM", "花壇の奥行き", "m", 0.3f, 3f, 1f, step: 0.1f) } },
            new ModuleInfo { Id = "breeze", LabelJa = "風を当てる相手", Params = new[] {
                P("distanceM", "相手までの距離", "m", 0.3f, 10f, 1.5f, levels: new[] { 0.3f, 0.5f, 1f, 1.5f, 2f, 3f, 5f, 7f, 10f }) } },
            new ModuleInfo { Id = "viewer", LabelJa = "画面を見る人", Params = new[] {
                P("distanceM", "見る人までの距離", "m", 0.3f, 30f, 3f, levels: new[] { 0.3f, 0.5f, 1f, 2f, 3f, 5f, 10f, 20f, 30f }),
                P("lux", "周りの明るさ", "lx", 0f, 100000f, 10000f, levels: new[] { 0f, 1f, 10f, 100f, 500f, 1000f, 10000f, 30000f, 100000f }) } },
            new ModuleInfo { Id = "phone", LabelJa = "スマホの場所", Params = new[] {
                P("distanceM", "スマホまでの距離", "m", 1f, 300f, 10f, levels: new[] { 1f, 3f, 5f, 10f, 20f, 30f, 50f, 100f, 200f, 300f }),
                P("walls", "間の壁の数", "枚", 0f, 5f, 1f, step: 1f, integer: true) } },
            new ModuleInfo { Id = "route", LabelJa = "歩く道", Params = new[] {
                P("turns", "曲がり角の数", "か所", 1f, 10f, 4f, step: 1f, integer: true),
                P("speedMps", "歩く速さ", "m/s", 0.5f, 2f, 1.3f, step: 0.1f) } },
            // 2026-12-01：機能 第2弾（吸い込む・こする・空気をきれいにする・加湿・決まった量を出す）
            new ModuleInfo { Id = "floor", LabelJa = "掃除する床", Params = new[] {
                P("areaM2", "床の広さ", "m²", 1f, 30f, 4f, levels: new[] { 1f, 2f, 4f, 6f, 10f, 15f, 20f, 30f }),
                P("minutes", "掃除する時間", "分", 1f, 60f, 5f, levels: new[] { 1f, 2f, 3f, 5f, 10f, 15f, 20f, 30f, 60f }),
                P("grainMm", "ゴミの粒の大きさ", "mm", 0.05f, 5f, 1f, levels: new[] { 0.05f, 0.1f, 0.3f, 0.5f, 1f, 2f, 3f, 5f }),
                P("stainLevel", "汚れの落ちにくさ", "段階", 1f, 5f, 2f, step: 1f, integer: true) } },
            new ModuleInfo { Id = "room", LabelJa = "部屋", Params = new[] {
                P("areaM2", "部屋の広さ", "m²", 5f, 50f, 10f, levels: new[] { 5f, 7.5f, 10f, 13f, 16.5f, 20f, 30f, 50f }),
                P("heightM", "天井の高さ", "m", 2.2f, 3.5f, 2.4f, step: 0.1f),
                P("startRH", "初めの湿度", "%", 10f, 80f, 30f, step: 5f) } },
            new ModuleInfo { Id = "dispense", LabelJa = "出す回数", Params = new[] {
                P("count", "続けて出す回数", "回", 3f, 30f, 10f, step: 1f, integer: true) } },
            // 2026-12-01：機能 第3弾（ベルトで運ぶ・折りたたむ。台を回すは「積荷」を載せる）
            new ModuleInfo { Id = "items", LabelJa = "運ぶ物", Params = new[] {
                P("perMin", "1分に運びたい数", "個", 1f, 120f, 20f, step: 1f, integer: true),
                P("kg", "1個の重さ", "kg", 0.05f, 20f, 0.5f, levels: new[] { 0.05f, 0.1f, 0.2f, 0.5f, 1f, 2f, 5f, 10f, 20f }),
                P("lengthM", "1個の長さ", "m", 0.03f, 0.6f, 0.15f, step: 0.01f) } },
            new ModuleInfo { Id = "bag", LabelJa = "しまうかばん", Params = new[] {
                P("lengthM", "かばんに入る長さ", "m", 0.15f, 1f, 0.35f, step: 0.05f) } },
        }.Concat(FieldCatalog.Modules).ToArray();

        static readonly string[] Rain = { "rain" };

        /// <summary>総質量を出すシナリオ（合格条件で判定する組み立て式の実験。雨の stand は RainSimulator のため出さない）。
        /// Metrics より前に宣言する（静的フィールドは書いた順に初期化される）。</summary>
        static readonly string[] MassScenarios = new[] { Stand, SitStill, DropTest, LiftTask, ClimbSlope, DailyUse, WearWalk, OutdoorWeather, SafetyCheck, KeepTemp, StrengthCheck, NightRoad, NoiseCheck, StepOver, GuidedWalk }
            .Concat(FieldCatalog.Ids).ToArray();
        static readonly string[] Daily = { DailyUse };
        static readonly string[] Usage = { "usage" };

        public static readonly MetricInfo[] Metrics =
        new MetricInfo[] {
            // 雨具（stand + rain）。値は RainExperimentResult の専用の項目にも入る
            new MetricInfo { Key = "wetnessScore", LabelJa = "被濡れスコア", Unit = " 粒/秒", Format = "0.0", Scenarios = new[] { Stand }, AnyBlocks = new[] { "rain_shield" }, Modules = Rain, Min = 0, Max = 1000 },
            new MetricInfo { Key = "coverageRatio", LabelJa = "防護率", Format = "0.000", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "rain_shield" }, Modules = Rain, Min = 0, Max = 1 },
            // 運搬（walk_route）
            new MetricInfo { Key = "collisionCount", LabelJa = "衝突回数", Unit = " 回", Format = "0", Scenarios = new[] { WalkRoute }, AnyBlocks = new[] { "follow_user" }, Min = 0, Max = 100 },
            new MetricInfo { Key = "arrivalDelay", LabelJa = "到着の遅れ", Unit = " 秒", Format = "0.0", Scenarios = new[] { WalkRoute }, AnyBlocks = new[] { "follow_user" }, Min = 0, Max = 60 },
            new MetricInfo { Key = "followError", LabelJa = "追従距離の誤差", Unit = " m", Scenarios = new[] { WalkRoute }, AnyBlocks = new[] { "follow_user" }, Min = 0, Max = 20 },
            new MetricInfo { Key = "averageFollowDistance", LabelJa = "平均追従距離", Unit = " m", Primary = false, Scenarios = new[] { WalkRoute }, AnyBlocks = new[] { "follow_user" }, Min = 0, Max = 50 },
            new MetricInfo { Key = "maxGap", LabelJa = "最大の離れ", Unit = " m", Primary = false, Scenarios = new[] { WalkRoute }, AnyBlocks = new[] { "follow_user" }, Min = 0, Max = 50 },
            new MetricInfo { Key = "energyWh", LabelJa = "消費エネルギー", Unit = " Wh", RealityOnly = true, Scenarios = new[] { Stand, WalkRoute }, StandModules = Rain, Min = 0, Max = 10000 },
            // 移動（fly_to_target）
            new MetricInfo { Key = "requiredPowerKW", LabelJa = "必要電力", Unit = " kW", Format = "0", Primary = false, RealityOnly = true, Scenarios = new[] { FlyToTarget }, AnyBlocks = new[] { "hover" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "availableFlightSec", LabelJa = "電池で飛べる時間", Unit = " 秒", Format = "0.0", LowerIsBetter = false, Primary = false, RealityOnly = true, Scenarios = new[] { FlyToTarget }, AnyBlocks = new[] { "hover" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "completionTime", LabelJa = "所要時間", Unit = " 秒", Format = "0.0", Scenarios = new[] { FlyToTarget }, Min = 0, Max = 60 },
            new MetricInfo { Key = "stabilityScore", LabelJa = "安定度", Unit = " 点", Format = "0", LowerIsBetter = false, Scenarios = new[] { FlyToTarget }, Min = 0, Max = 100 },
            new MetricInfo { Key = "maxDeviation", LabelJa = "横の最大の揺れ", Unit = " m", Scenarios = new[] { FlyToTarget }, Min = 0, Max = 20 },
            new MetricInfo { Key = "landingError", LabelJa = "着地点のずれ", Unit = " m", Scenarios = new[] { FlyToTarget }, Min = 0, Max = 50 },
            new MetricInfo { Key = "maxAltitude", LabelJa = "最高高度", Unit = " m", LowerIsBetter = false, Primary = false, Scenarios = new[] { FlyToTarget }, Min = 0, Max = 10 },
            // 4週目：機能ブロック第1弾（式は docs/blocks.md）
            new MetricInfo { Key = "footIlluminance", LabelJa = "足元の照度", Unit = " lx", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "illuminate" }, Modules = new[] { "darkness" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "illuminanceMin", LabelJa = "照度の最小", Unit = " lx", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "illuminate" }, Modules = new[] { "darkness" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "shadeRatio", LabelJa = "日陰率", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "sun_shade" }, Modules = new[] { "sunlight" }, Min = 0, Max = 1 },
            new MetricInfo { Key = "sunExposureW", LabelJa = "体が受ける日射", Unit = " W", Format = "0", Primary = false, Scenarios = new[] { Stand }, Modules = new[] { "sunlight" }, Min = 0, Max = 10000 },
            new MetricInfo { Key = "detectionRate", LabelJa = "検知率", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "detect" }, Modules = new[] { "targets" }, Min = 0, Max = 1 },
            new MetricInfo { Key = "alertRange", LabelJa = "通知の届く距離", Unit = " m", Format = "0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "alert" }, Min = 0, Max = 5000 },
            new MetricInfo { Key = "temperatureGain", LabelJa = "狙った向きの温度変化", Unit = " °C", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { SitStill }, AnyBlocks = new[] { "heat", "cool" }, Modules = new[] { "temperature" }, Min = -50, Max = 50 },
            new MetricInfo { Key = "timeToTarget", LabelJa = "目標の温度に届くまで", Unit = " 分", Format = "0.0", Scenarios = new[] { SitStill }, AnyBlocks = new[] { "heat", "cool" }, Modules = new[] { "temperature" }, Min = 0, Max = NotReached },
            new MetricInfo { Key = "peakImpactG", LabelJa = "最大の衝撃", Unit = " G", Format = "0", Scenarios = new[] { DropTest }, Modules = new[] { "drop" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "cushionCompression", LabelJa = "緩衝材のつぶれ", Unit = " m", Format = "0.000", Primary = false, Scenarios = new[] { DropTest }, AnyBlocks = new[] { "impact_cushion" }, Modules = new[] { "drop" }, Min = 0, Max = 10 },
            new MetricInfo { Key = "dropCount", LabelJa = "落とした回数", Unit = " 回", Format = "0", Scenarios = new[] { LiftTask }, AnyBlocks = new[] { "grip", "lift_load", "hoist" }, Min = 0, Max = 100 },
            new MetricInfo { Key = "liftTime", LabelJa = "持ち上げ時間", Unit = " 秒", Format = "0.0", Scenarios = new[] { LiftTask }, AnyBlocks = new[] { "grip", "lift_load", "hoist" }, Min = 0, Max = LiftTimeout },
            new MetricInfo { Key = "liftPowerW", LabelJa = "持ち上げの電力", Unit = " W", Format = "0.0", Primary = false, Scenarios = new[] { LiftTask }, AnyBlocks = new[] { "lift_load", "hoist" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "blockPowerW", LabelJa = "機能の消費電力", Unit = " W", Format = "0.0", Primary = false, RealityOnly = true, Scenarios = new[] { Stand, SitStill, LiftTask, ClimbSlope }.Concat(FieldCatalog.Ids).ToArray(), Min = 0, Max = 100000 },
            // 6週目：走行（坂）
            new MetricInfo { Key = "climbedRatio", LabelJa = "坂を上った割合", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { ClimbSlope }, AnyBlocks = new[] { "drive" }, Modules = new[] { "slope" }, Min = 0, Max = 1 },
            new MetricInfo { Key = "climbTime", LabelJa = "坂を上り切る時間", Unit = " 秒", Format = "0.0", Scenarios = new[] { ClimbSlope }, AnyBlocks = new[] { "drive" }, Modules = new[] { "slope" }, Min = 0, Max = ClimbTimeout },
            new MetricInfo { Key = "tipAngleDeg", LabelJa = "後ろに倒れずに上れる坂", Unit = "°", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { ClimbSlope }, AnyBlocks = new[] { "drive" }, Modules = new[] { "slope" }, Min = 0, Max = 90 },
            new MetricInfo { Key = "drivePowerW", LabelJa = "坂を上る電力", Unit = " W", Format = "0", Primary = false, RealityOnly = true, Scenarios = new[] { ClimbSlope }, AnyBlocks = new[] { "drive" }, Modules = new[] { "slope" }, Min = 0, Max = 100000 },
            // 6週目：REALITY の共通層（組み立て式の実験で出す。部品の形・大きさ・素材から推定）
            // 8週目：動作プログラム（approach_device）
            new MetricInfo { Key = "ruleFiredCount", LabelJa = "動作の回数", Unit = " 回", Format = "0", LowerIsBetter = false, Primary = false, Scenarios = new[] { ApproachDevice }, RequiresProgram = true, Min = 0, Max = 1000 },
            new MetricInfo { Key = "reactionTime", LabelJa = "反応時間", Unit = " 秒", Format = "0.00", Scenarios = new[] { ApproachDevice }, RequiresProgram = true, Min = 0, Max = ReactionTimeout },
            new MetricInfo { Key = "expectationRate", LabelJa = "期待の達成率", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { ApproachDevice }, RequiresProgram = true, Min = 0, Max = 1 },
            new MetricInfo { Key = "jointEnergyWh", LabelJa = "関節の消費電力量", Unit = " Wh", Format = "0.0000", Primary = false, RealityOnly = true, Scenarios = new[] { ApproachDevice }, RequiresProgram = true, Min = 0, Max = 10000 },
            new MetricInfo { Key = "totalMassKg", LabelJa = "総質量", Unit = " kg", Format = "0.00", Primary = false, RealityOnly = true, Scenarios = MassScenarios, Min = 0, Max = 10000 },
            new MetricInfo { Key = "mountLoadRatio", LabelJa = "体に付ける重さと目安の比", Format = "0.00", RealityOnly = true, Scenarios = MassScenarios, Min = 0, Max = 1000 },
            // 2026-11-27：部品代（REALITY の共通層）と、1日使う（電池の持ち。モードによらず同じ計算）
            new MetricInfo { Key = "partsCostJpy", LabelJa = "部品代", Unit = " 円", Format = "0", Primary = false, RealityOnly = true, Scenarios = MassScenarios, Min = 0, Max = 10000000 },
            new MetricInfo { Key = "batteryHours", LabelJa = "電池で動ける時間", Unit = " 時間", Format = "0.0", LowerIsBetter = false, Scenarios = Daily, Modules = Usage, NeedsPower = true, Min = 0, Max = EnergyModel.MaxHours },
            new MetricInfo { Key = "chargeDays", LabelJa = "充電1回で使える日数", Unit = " 日", Format = "0.0", LowerIsBetter = false, Scenarios = Daily, Modules = Usage, NeedsPower = true, Min = 0, Max = EnergyModel.MaxDays },
            new MetricInfo { Key = "usePowerW", LabelJa = "使っている間の平均電力", Unit = " W", Format = "0.00", Primary = false, Scenarios = Daily, Modules = Usage, NeedsPower = true, Min = 0, Max = 100000 },
            new MetricInfo { Key = "dailyEnergyWh", LabelJa = "1日に使う電力量", Unit = " Wh", Format = "0.0", Primary = false, Scenarios = Daily, Modules = Usage, NeedsPower = true, Min = 0, Max = 1000000 },
            // 2026-11-27：確かめる実験（式は docs/blocks.md 14章）
            new MetricInfo { Key = "walkLoadRatio", LabelJa = "歩くときの重さと目安の比", Format = "0.00", Scenarios = new[] { WearWalk }, Needs = "worn", Min = 0, Max = 1000 },
            new MetricInfo { Key = "loadArmM", LabelJa = "重心のずれ", Unit = " m", Format = "0.000", Primary = false, Scenarios = new[] { WearWalk }, Needs = "worn", Min = 0, Max = 10 },
            new MetricInfo { Key = "neckMomentNm", LabelJa = "首にかかる力のモーメント", Unit = " N·m", Format = "0.00", Scenarios = new[] { WearWalk }, Needs = "head", Min = 0, Max = 1000 },
            new MetricInfo { Key = "viewBlockedRatio", LabelJa = "前の視界をさえぎる割合", Format = "0.00", Scenarios = new[] { WearWalk }, Needs = "head", Min = 0, Max = 1 },
            // 2026-12-07：使う人の体重に対する重さの割合（BodyStats。子どものかばんは体重の 15 % 以下：米国小児科学会。既定の合格条件には入れない）
            new MetricInfo { Key = "bodyWeightRatio", LabelJa = "使う人の体重に対する重さの割合", Format = "0.00", Scenarios = new[] { WearWalk }, Needs = "worn", Min = 0, Max = 1000 },
            new MetricInfo { Key = "wetPartCount", LabelJa = "濡れて壊れるおそれのある電気部品", Unit = " 個", Format = "0", Scenarios = new[] { OutdoorWeather }, Modules = new[] { "outdoor" }, Needs = "electric", Min = 0, Max = 100 },
            new MetricInfo { Key = "coldBatteryRatio", LabelJa = "寒さでの電池の容量", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { OutdoorWeather }, Modules = new[] { "outdoor" }, Needs = "battery", Min = 0, Max = 1 },
            new MetricInfo { Key = "pinchForceN", LabelJa = "関節にはさまれる力", Unit = " N", Format = "0", Scenarios = new[] { SafetyCheck }, Needs = "joint", Min = 0, Max = 100000 },
            new MetricInfo { Key = "surfaceTempC", LabelJa = "加熱部の表面温度", Unit = " °C", Format = "0.0", Scenarios = new[] { SafetyCheck }, Needs = "heater", Min = -50, Max = 1000 },
            // 2026-12-07：使い方に合うやけどの上限（身に付ける物 43 °C・ほか 48 °C）− 表面温度。既定の合格条件はこちら（D-81）
            new MetricInfo { Key = "burnMarginC", LabelJa = "やけどの目安までの余裕", Unit = " °C", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { SafetyCheck }, Needs = "heater", Min = -1000, Max = 100 },
            new MetricInfo { Key = "standTipDeg", LabelJa = "置いたときに倒れない傾き", Unit = "°", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { SafetyCheck }, Needs = "ground", Min = 0, Max = 90 },
            new MetricInfo { Key = "fallEnergyJ", LabelJa = "落ちたときのエネルギー", Unit = " J", Format = "0.0", Scenarios = new[] { SafetyCheck }, Needs = "flying", Min = 0, Max = 1000000 },
            // 2026-12-07：1 人で床から持ち上げる負担（NIOSH の持ち上げ指数。CheckModels.Lift。既定の合格条件には入れない）
            new MetricInfo { Key = "liftIndex", LabelJa = "1 人で持ち上げる負担（持ち上げ指数）", Format = "0.00", Scenarios = new[] { SafetyCheck }, Needs = "ground", Min = 0, Max = CheckModels.LiftIndexCap },
            // 2026-12-07：取っ手の太さと長さが握りやすい範囲から外れる量（NIOSH。CheckModels.Grip。既定の合格条件には入れない）
            new MetricInfo { Key = "handleOffMm", LabelJa = "取っ手の寸法の、握りやすい範囲からのずれ", Unit = " mm", Format = "0", Scenarios = new[] { SafetyCheck }, Needs = "handle", Min = 0, Max = 10000 },
            new MetricInfo { Key = "keepRatio", LabelJa = "保てる時間と保ちたい時間の比", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { KeepTemp }, Modules = new[] { "keep" }, Needs = "container", Min = 0, Max = 1000 },
            new MetricInfo { Key = "holdHours", LabelJa = "温度を保てる時間", Unit = " 時間", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { KeepTemp }, Modules = new[] { "keep" }, Needs = "container", Min = 0, Max = CheckModels.MaxHoldHours },
            new MetricInfo { Key = "endTempC", LabelJa = "最後の中身の温度", Unit = " °C", Format = "0.0", Primary = false, Scenarios = new[] { KeepTemp }, Modules = new[] { "keep" }, Needs = "container", Min = -100, Max = 200 },
            new MetricInfo { Key = "holdRatio", LabelJa = "取り付けの力の余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { StrengthCheck }, UsesBlocks = new[] { "attach" }, Needs = "attacher", Min = 0, Max = 100000 },
            new MetricInfo { Key = "windRatio", LabelJa = "風に耐える余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { StrengthCheck }, Modules = new[] { "wind" }, UsesBlocks = new[] { "attach" }, Needs = "wind_resist", Min = 0, Max = 100000 },
            new MetricInfo { Key = "blowAwayMs", LabelJa = "飛ばされる風速", Unit = " m/s", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { StrengthCheck }, Modules = new[] { "wind" }, UsesBlocks = new[] { "attach" }, Needs = "wind_resist", Min = 0, Max = 100000 },
            new MetricInfo { Key = "squeezeRatio", LabelJa = "つかむ力とつぶれる力の比", Format = "0.00", Scenarios = new[] { StrengthCheck }, AnyBlocks = new[] { "grip" }, Modules = new[] { "fragile" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "visibleM", LabelJa = "車から見える距離", Unit = " m", Format = "0", LowerIsBetter = false, Scenarios = new[] { NightRoad }, Modules = new[] { "car" }, Min = 0, Max = AlertModel.MaxRangeM },
            new MetricInfo { Key = "visibleMarginM", LabelJa = "車が止まれる距離との差", Unit = " m", Format = "0", LowerIsBetter = false, Scenarios = new[] { NightRoad }, Modules = new[] { "car" }, Min = -1000, Max = AlertModel.MaxRangeM },
            new MetricInfo { Key = "operatingNoiseDb", LabelJa = "1 m 先の動く音", Unit = " dB", Format = "0", Scenarios = new[] { NoiseCheck }, Needs = "noisy", Min = 0, Max = 200 },
            new MetricInfo { Key = "alertHeardM", LabelJa = "騒音の中で知らせる音が聞こえる距離", Unit = " m", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { NoiseCheck }, Modules = new[] { "noise" }, Needs = "speaker", Min = 0, Max = AlertModel.MaxRangeM },
            new MetricInfo { Key = "stepCleared", LabelJa = "段差を越えられたか", YesNo = true, YesText = "越えた", NoText = "越えられない", Format = "0", LowerIsBetter = false, Scenarios = new[] { StepOver }, Modules = new[] { "step" }, Needs = "ground", Min = 0, Max = 1 },
            new MetricInfo { Key = "maxStepM", LabelJa = "越えられる段差", Unit = " m", Format = "0.000", LowerIsBetter = false, Primary = false, Scenarios = new[] { StepOver }, Needs = "ground", Min = 0, Max = 10 },
            // 2026-12-01：機能 第1弾の追加（式は docs/blocks.md 15章）
            new MetricInfo { Key = "gardenCoverRatio", LabelJa = "花壇に水がかかる割合", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "spray_water" }, Modules = new[] { "garden" }, Min = 0, Max = 1 },
            new MetricInfo { Key = "waterReachM", LabelJa = "水が届く距離", Unit = " m", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "spray_water" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "waterRateMmH", LabelJa = "水がかかる所に降る量", Unit = " mm/時", Format = "0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "spray_water" }, Min = 0, Max = 1000000 },
            new MetricInfo { Key = "tankMinutes", LabelJa = "タンク1杯で水を出せる時間", Unit = " 分", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "spray_water" }, Needs = "tank", Min = 0, Max = 100000 },
            new MetricInfo { Key = "breezeAtTargetMs", LabelJa = "相手に当たる風速", Unit = " m/s", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "blow_air" }, Modules = new[] { "breeze" }, Min = 0, Max = 100 },
            new MetricInfo { Key = "breezeReachM", LabelJa = "風を感じる風が届く距離", Unit = " m", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "blow_air" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "readableM", LabelJa = "文字が読める距離", Unit = " m", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "show_display" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "readMarginM", LabelJa = "読める距離と見る人までの距離の差", Unit = " m", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "show_display" }, Modules = new[] { "viewer" }, Min = -1000, Max = 1000 },
            new MetricInfo { Key = "screenContrast", LabelJa = "周りの明るさの中のコントラスト比", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "show_display" }, Modules = new[] { "viewer" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "holdKg", LabelJa = "揺れても支えられる重さ", Unit = " kg", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { StrengthCheck }, UsesBlocks = new[] { "attach" }, Needs = "attacher", Min = 0, Max = 100000 },
            new MetricInfo { Key = "openWaitSec", LabelJa = "着いてから開き切るまで待つ時間", Unit = " 秒", Format = "0.0", Scenarios = new[] { ApproachDevice }, AnyBlocks = new[] { "open_close" }, Modules = new[] { "approach" }, Min = 0, Max = 60 },
            new MetricInfo { Key = "voiceClearM", LabelJa = "騒音の中で声が聞き取れる距離", Unit = " m", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { NoiseCheck }, AnyBlocks = new[] { "play_audio" }, Modules = new[] { "noise" }, Min = 0, Max = AlertModel.MaxRangeM },
            new MetricInfo { Key = "phoneMarginDb", LabelJa = "スマホの場所での電波の余裕", Unit = " dB", Format = "0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "notify_phone" }, Modules = new[] { "phone" }, Min = -200, Max = 200 },
            new MetricInfo { Key = "phoneRangeM", LabelJa = "電波が届く距離", Unit = " m", Format = "0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "notify_phone" }, Modules = new[] { "phone" }, Min = 0, Max = AlertModel.MaxRangeM },
            new MetricInfo { Key = "turnRate", LabelJa = "曲がり角で曲がれた割合", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { GuidedWalk }, AnyBlocks = new[] { "navigate" }, Modules = new[] { "route" }, Min = 0, Max = 1 },
            new MetricInfo { Key = "missedTurns", LabelJa = "通り過ぎた曲がり角", Unit = " か所", Format = "0", Primary = false, Scenarios = new[] { GuidedWalk }, AnyBlocks = new[] { "navigate" }, Modules = new[] { "route" }, Min = 0, Max = 100 },
            // 2026-12-01：機能 第2弾（式は docs/blocks.md 16章）
            new MetricInfo { Key = "pickedRatio", LabelJa = "床のゴミを取った割合", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "vacuum" }, Modules = new[] { "floor" }, Min = 0, Max = 1 },
            new MetricInfo { Key = "inletSpeedMs", LabelJa = "吸い込み口の風速", Unit = " m/s", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "vacuum" }, Modules = new[] { "floor" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "floorPassMin", LabelJa = "床の9割を通るまでの時間", Unit = " 分", Format = "0.0", Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "vacuum", "scrub" }, Modules = new[] { "floor" }, Min = 0, Max = 9999 },
            new MetricInfo { Key = "stainLeft", LabelJa = "汚れの残り", Format = "0.00", Scenarios = new[] { Stand }, AnyBlocks = new[] { "scrub" }, Modules = new[] { "floor" }, Min = 0, Max = 1 },
            new MetricInfo { Key = "wipeM2Min", LabelJa = "1分で拭ける広さ", Unit = " m²", Format = "0.0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "scrub" }, Modules = new[] { "floor" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "airChangesH", LabelJa = "1時間に空気が入れ替わる回数", Unit = " 回", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "purify_air" }, Modules = new[] { "room" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "cleanHalfMin", LabelJa = "空気の汚れが半分になるまで", Unit = " 分", Format = "0.0", Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "purify_air" }, Modules = new[] { "room" }, Min = 0, Max = 9999 },
            new MetricInfo { Key = "humidityPct", LabelJa = "1時間後の湿度", Unit = " %", Format = "0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "humidify" }, Modules = new[] { "room" }, Min = 0, Max = 100 },
            new MetricInfo { Key = "mistTankHours", LabelJa = "タンク1杯で霧を出せる時間", Unit = " 時間", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "humidify" }, Needs = "tank", Min = 0, Max = 100000 },
            new MetricInfo { Key = "doseCvPct", LabelJa = "出す量のばらつき", Unit = " %", Format = "0.0", Scenarios = new[] { Stand }, AnyBlocks = new[] { "dispense" }, Modules = new[] { "dispense" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "doseWorstPct", LabelJa = "いちばん外れた回の差", Unit = " %", Format = "0", Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "dispense" }, Modules = new[] { "dispense" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "hopperDays", LabelJa = "ホッパー1杯で出せる日数", Unit = " 日", Format = "0.0", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "dispense" }, Needs = "hopper", Min = 0, Max = 100000 },
            new MetricInfo { Key = "massageKPa", LabelJa = "もみ玉が当たる強さ", Unit = " kPa", Format = "0", LowerIsBetter = false, Scenarios = new[] { SitStill }, AnyBlocks = new[] { "massage" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "painRatio", LabelJa = "痛みを感じ始める強さとの比", Format = "0.00", Scenarios = new[] { SitStill }, AnyBlocks = new[] { "massage" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "massageMin", LabelJa = "1回にもむ時間", Unit = " 分", Format = "0", Scenarios = new[] { SitStill }, AnyBlocks = new[] { "massage" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "seatLoadKg", LabelJa = "座面が支えられる重さ", Unit = " kg", Format = "0", LowerIsBetter = false, Primary = false, Scenarios = new[] { SafetyCheck }, AnyBlocks = new[] { "support_body" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "seatLoadRatio", LabelJa = "座面の強さの余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { SafetyCheck }, AnyBlocks = new[] { "support_body" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "backTipRatio", LabelJa = "もたれても倒れない余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { SafetyCheck }, AnyBlocks = new[] { "support_body" }, Needs = "backrest", Min = 0, Max = 100000 },
            // 2026-12-01：機能 第3弾（式は docs/blocks.md 17章）
            new MetricInfo { Key = "ropeSafetyRatio", LabelJa = "ロープの強さの余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { LiftTask }, AnyBlocks = new[] { "hoist" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "conveyRatio", LabelJa = "運べる数と運びたい数の比", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "convey" }, Modules = new[] { "items" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "conveyPerMin", LabelJa = "1分に運べる数", Unit = " 個", Format = "0", LowerIsBetter = false, Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "convey" }, Modules = new[] { "items" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "beltLoadRatio", LabelJa = "ベルトに載る重さと耐荷重の比", Format = "0.00", Scenarios = new[] { Stand }, AnyBlocks = new[] { "convey" }, Modules = new[] { "items" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "spinLoadRatio", LabelJa = "台が支えられる重さの余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "rotate_table" }, Modules = new[] { "payload" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "slideMargin", LabelJa = "載せた物が滑らない余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "rotate_table" }, Modules = new[] { "payload" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "turnSec", LabelJa = "1回りする時間", Unit = " 秒", Format = "0.0", Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "rotate_table" }, Modules = new[] { "payload" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "inflateMarginSec", LabelJa = "床に当たる前にふくらむ余裕", Unit = " 秒", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { DropTest }, AnyBlocks = new[] { "inflate" }, Modules = new[] { "drop" }, Min = -1000, Max = 1000 },
            new MetricInfo { Key = "generatedWh", LabelJa = "1日に作る電力量", Unit = " Wh", Format = "0.00", LowerIsBetter = false, Primary = false, Scenarios = Daily, AnyBlocks = new[] { "generate_power" }, Modules = Usage, NeedsPower = true, Min = 0, Max = 1000000 },
            new MetricInfo { Key = "selfPowerRatio", LabelJa = "作る電気と使う電気の比", Format = "0.00", LowerIsBetter = false, Scenarios = Daily, AnyBlocks = new[] { "generate_power" }, Modules = Usage, NeedsPower = true, Min = 0, Max = 100000 },
            new MetricInfo { Key = "foldedM", LabelJa = "たたんだ長さ", Unit = " m", Format = "0.00", Primary = false, Scenarios = new[] { Stand }, AnyBlocks = new[] { "fold" }, Modules = new[] { "bag" }, Min = 0, Max = 100 },
            new MetricInfo { Key = "bagFitRatio", LabelJa = "たたんだ長さとかばんの比", Format = "0.00", Scenarios = new[] { Stand }, AnyBlocks = new[] { "fold" }, Modules = new[] { "bag" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "deploySec", LabelJa = "広げるまでの時間", Unit = " 秒", Format = "0.0", Scenarios = new[] { Stand }, AnyBlocks = new[] { "fold" }, Modules = new[] { "bag" }, Min = 0, Max = 1000 },
            new MetricInfo { Key = "slopeHoldRatio", LabelJa = "坂で止まっていられる余裕", Format = "0.00", LowerIsBetter = false, Scenarios = new[] { ClimbSlope }, AnyBlocks = new[] { "brake_stop" }, Modules = new[] { "slope" }, Min = 0, Max = 100000 },
            new MetricInfo { Key = "stopDistanceM", LabelJa = "下り坂で止まるまでの距離", Unit = " m", Format = "0.00", Primary = false, Scenarios = new[] { ClimbSlope }, AnyBlocks = new[] { "brake_stop" }, Modules = new[] { "slope" }, Min = 0, Max = 10000 },
        }.Concat(FieldCatalog.Metrics).ToArray();

        /// <summary>坂を上り切れなかったときの「坂を上り切る時間」の値（秒）。</summary>
        public const float ClimbTimeout = 60f;

        /// <summary>届かなかったときの「目標の温度に届くまで」の値（分）。</summary>
        public const float NotReached = 999f;
        /// <summary>持ち上げられなかったときの「持ち上げ時間」の値（秒）。</summary>
        public const float LiftTimeout = 60f;

        /// <summary>
        /// 合格条件が計画にないときの目安（4週目以降のシナリオ）。値は調整用・要出典で、6週目の係数調査で見直す。
        /// 結果に出た計測項目の分だけ使う。理由の文には（要出典）（調整用）を付けない（画面の合格の基準の板に、出典未確認の目安と出す）。
        /// </summary>
        public static readonly PlanCriterion[] DefaultCriteria =
        new PlanCriterion[] {
            new PlanCriterion { Metric = "footIlluminance", Op = ">=", Value = 10f, Reason = "足元の段差が見える目安" },
            new PlanCriterion { Metric = "shadeRatio", Op = ">=", Value = 0.6f, Reason = "体の6割以上を日陰にする" },
            new PlanCriterion { Metric = "detectionRate", Op = ">=", Value = 0.8f, Reason = "8割以上の対象に気づく" },
            new PlanCriterion { Metric = "alertRange", Op = ">=", Value = 30f, Reason = "30 m 先の人・車に気づいてもらう" },
            new PlanCriterion { Metric = "timeToTarget", Op = "<=", Value = 15f, Reason = "15分以内に目標の温度変化に届く" },
            new PlanCriterion { Metric = "peakImpactG", Op = "<=", Value = 100f, Reason = "中身が壊れにくい衝撃の目安" },
            new PlanCriterion { Metric = "dropCount", Op = "<=", Value = 0f, Reason = "落とさない" },
            new PlanCriterion { Metric = "liftTime", Op = "<=", Value = 10f, Reason = "10秒以内に棚へ置く" },
            new PlanCriterion { Metric = "climbedRatio", Op = ">=", Value = 1f, Reason = "坂を上り切る" },
            new PlanCriterion { Metric = "chargeDays", Op = ">=", Value = 1f, Reason = "毎日の充電で1日もつ" },
            new PlanCriterion { Metric = "mountLoadRatio", Op = "<=", Value = 1f, Reason = "体に付ける重さの目安以内" },
            new PlanCriterion { Metric = "expectationRate", Op = ">=", Value = 0.7f, Reason = "期待どおりに動いている時間が7割以上" },
            // 2026-11-27：確かめる実験（値は BlockCoefficients。出典は docs/blocks.md 14章）
            new PlanCriterion { Metric = "walkLoadRatio", Op = "<=", Value = 1f, Reason = "歩いても体に付ける重さの目安以内" },
            new PlanCriterion { Metric = "neckMomentNm", Op = "<=", Value = BlockCoefficients.V("neckMomentLimitNm"), Reason = "首にかかる力のモーメントの目安" },
            new PlanCriterion { Metric = "viewBlockedRatio", Op = "<=", Value = 0.1f, Reason = "前の視界の 1 割まで" },
            new PlanCriterion { Metric = "wetPartCount", Op = "<=", Value = 0f, Reason = "濡れて壊れる電気部品がない" },
            new PlanCriterion { Metric = "pinchForceN", Op = "<=", Value = BlockCoefficients.V("pinchLimitN"), Reason = "ISO/TS 15066 で手・指が耐えられる力" },
            new PlanCriterion { Metric = "burnMarginC", Op = ">=", Value = 0f, Reason = "使い方に合うやけどの目安以下" },
            new PlanCriterion { Metric = "standTipDeg", Op = ">=", Value = BlockCoefficients.V("standTipLimitDeg"), Reason = "少し傾いても倒れない" },
            new PlanCriterion { Metric = "keepRatio", Op = ">=", Value = 1f, Reason = "保ちたい時間のあいだ温度を保つ" },
            new PlanCriterion { Metric = "holdRatio", Op = ">=", Value = 1f, Reason = "揺れても外れない" },
            new PlanCriterion { Metric = "windRatio", Op = ">=", Value = 1f, Reason = "この風で飛ばされない" },
            new PlanCriterion { Metric = "squeezeRatio", Op = "<=", Value = 1f, Reason = "つかむ物をつぶさない" },
            new PlanCriterion { Metric = "visibleMarginM", Op = ">=", Value = 0f, Reason = "車が止まれる距離より先から見える" },
            new PlanCriterion { Metric = "operatingNoiseDb", Op = "<=", Value = BlockCoefficients.V("noiseLimitDb"), Reason = "静かな事務所くらいの音まで" },
            new PlanCriterion { Metric = "alertHeardM", Op = ">=", Value = 5f, Reason = "5 m 先の人に気づいてもらう" },
            new PlanCriterion { Metric = "stepCleared", Op = ">=", Value = 1f, Reason = "段差を越えられる" },
            // 2026-12-01：機能 第1弾の追加
            new PlanCriterion { Metric = "gardenCoverRatio", Op = ">=", Value = 0.8f, Reason = "花壇の8割以上に水がかかる" },
            new PlanCriterion { Metric = "breezeAtTargetMs", Op = ">=", Value = BlockCoefficients.V("breezeFeelMs"), Reason = "相手が風を感じる速さ" },
            new PlanCriterion { Metric = "readMarginM", Op = ">=", Value = 0f, Reason = "見る人の位置から文字が読める" },
            new PlanCriterion { Metric = "openWaitSec", Op = "<=", Value = 0.5f, Reason = "着いたときにはほぼ開いている" },
            new PlanCriterion { Metric = "voiceClearM", Op = ">=", Value = 3f, Reason = "3 m 先の人に声が伝わる" },
            new PlanCriterion { Metric = "phoneMarginDb", Op = ">=", Value = 0f, Reason = "スマホの場所まで電波が届く" },
            new PlanCriterion { Metric = "turnRate", Op = ">=", Value = 1f, Reason = "すべての曲がり角で曲がれる" },
            // 2026-12-01：機能 第2弾
            new PlanCriterion { Metric = "pickedRatio", Op = ">=", Value = 0.8f, Reason = "床のゴミの8割以上を取る" },
            new PlanCriterion { Metric = "stainLeft", Op = "<=", Value = 0.2f, Reason = "汚れの8割以上を落とす" },
            new PlanCriterion { Metric = "airChangesH", Op = ">=", Value = BlockCoefficients.V("airChangeTarget"), Reason = "花粉・ほこり向けの空気清浄の目安" },
            new PlanCriterion { Metric = "humidityPct", Op = ">=", Value = BlockCoefficients.V("humidityTargetPct"), Reason = "建築物衛生法の湿度の基準 40〜70% に届く" },
            new PlanCriterion { Metric = "doseCvPct", Op = "<=", Value = 10f, Reason = "出す量のばらつきが1割まで" },
            new PlanCriterion { Metric = "massageKPa", Op = ">=", Value = BlockCoefficients.V("massageMinKPa"), Reason = "ほぐれる強さ" },
            new PlanCriterion { Metric = "painRatio", Op = "<=", Value = 1f, Reason = "痛みを感じ始める強さを超えない" },
            new PlanCriterion { Metric = "massageMin", Op = "<=", Value = BlockCoefficients.V("massageMaxMin"), Reason = "同じ所を続けてもむのは15分まで" },
            new PlanCriterion { Metric = "seatLoadRatio", Op = ">=", Value = 1f, Reason = "座る人の重さを支えられる" },
            new PlanCriterion { Metric = "backTipRatio", Op = ">=", Value = 1f, Reason = "もたれても後ろに倒れない" },
            // 2026-12-01：機能 第3弾
            new PlanCriterion { Metric = "ropeSafetyRatio", Op = ">=", Value = 1f, Reason = "吊るすロープの安全率 5 を満たす" },
            new PlanCriterion { Metric = "conveyRatio", Op = ">=", Value = 1f, Reason = "運びたい数を運べる" },
            new PlanCriterion { Metric = "beltLoadRatio", Op = "<=", Value = 1f, Reason = "ベルトの耐荷重の中で運ぶ" },
            new PlanCriterion { Metric = "spinLoadRatio", Op = ">=", Value = 1f, Reason = "載せる物の重さを支えられる" },
            new PlanCriterion { Metric = "slideMargin", Op = ">=", Value = 1f, Reason = "回しても載せた物が滑らない" },
            new PlanCriterion { Metric = "inflateMarginSec", Op = ">=", Value = 0f, Reason = "床に当たる前にふくらみ切る" },
            new PlanCriterion { Metric = "selfPowerRatio", Op = ">=", Value = 1f, Reason = "作る電気で1日に使う分をまかなう" },
            new PlanCriterion { Metric = "bagFitRatio", Op = "<=", Value = 1f, Reason = "たたむとかばんに入る" },
            new PlanCriterion { Metric = "deploySec", Op = "<=", Value = BlockCoefficients.V("deployTargetSec"), Reason = "すぐに広げて使える" },
            new PlanCriterion { Metric = "slopeHoldRatio", Op = ">=", Value = 1f, Reason = "手を離しても坂で止まっていられる" },
        }.Concat(FieldCatalog.Criteria).ToArray();

        /// <summary>計画に合格条件がないときの条件。期待（動きの手順の実験）を決めた計画では、期待の達成率の基準を期待の時間の割合にする。</summary>
        public static IEnumerable<PlanCriterion> DefaultCriteriaFor(ExperimentPlan plan)
        {
            foreach (var c in DefaultCriteria)
            {
                if (c.Metric == "expectationRate" && plan?.Expect != null && !Mathf.Approximately(plan.Expect.MinRatio, c.Value))
                    yield return new PlanCriterion { Metric = c.Metric, Op = c.Op, Value = plan.Expect.MinRatio, Reason = "実験の画面で決めた期待" };
                else yield return c;
            }
        }

        static ModuleParam P(string key, string label, string unit, float min, float max, float def, float step = 0f, bool integer = false, float[] levels = null) =>
            new ModuleParam { Key = key, LabelJa = label, Unit = unit, Min = min, Max = max, Default = def, Step = step, Integer = integer, Levels = levels };

        public static ScenarioInfo Scenario(string id) => Scenarios.FirstOrDefault(s => s.Id == id);
        public static ModuleInfo Module(string id) => Modules.FirstOrDefault(m => m.Id == id);
        public static MetricInfo Metric(string key) => Metrics.FirstOrDefault(m => m.Key == key);
    }
}
