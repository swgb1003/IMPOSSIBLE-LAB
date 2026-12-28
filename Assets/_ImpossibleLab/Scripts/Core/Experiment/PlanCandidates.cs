using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>S04 に並べる実験計画の候補1件（AI の提案、または発明の機能から決まる標準の計画）。</summary>
    public sealed class PlanCandidate
    {
        public string Title = "", Aim = "";
        public bool FromAi;
        public ExperimentPlan Plan;
        /// <summary>既存の実験場（雨・障害物コース・飛行デッキ）で動く計画か。条件は RainExperimentConfig で持つ。</summary>
        public bool Legacy => PlanCandidates.IsLegacy(Plan);
    }

    /// <summary>
    /// 実験計画の候補づくり（6週目 S04）。AI がなくても、発明にある機能ブロックから標準の計画を作る。
    /// どの候補も ExperimentPlanJson.Validate を発明つきで通ったものだけ。
    /// </summary>
    public static partial class PlanCandidates
    {
        /// <summary>候補の数の上限（実験の画面では 3 件ずつページを送る）。</summary>
        public const int MaxCandidates = 12;

        /// <summary>雨・運搬・移動の既存の実験場で実行する計画か（画面の条件は RainExperimentConfig と同期する）。</summary>
        public static bool IsLegacy(ExperimentPlan p) => p != null &&
            (p.Scenario == ExperimentCatalog.WalkRoute || p.Scenario == ExperimentCatalog.FlyToTarget || (p.Scenario == ExperimentCatalog.Stand && p.Has("rain")));

        public static string LegacyEnvironment(ExperimentPlan p) =>
            p.Scenario == ExperimentCatalog.WalkRoute ? LabEnvironments.ObstacleCourse
            : p.Scenario == ExperimentCatalog.FlyToTarget ? LabEnvironments.FlightDeck : LabEnvironments.RainLab;

        /// <summary>
        /// 候補を作る。AI の提案（今の設計で検証し直す）→ 機能から決まる標準の計画（AI 案と同じ組み合わせは省く）の順。
        /// 通らなかった AI 案の理由は rejected に入れる（黙って捨てない）。
        /// </summary>
        public static List<PlanCandidate> Build(InventionDna dna, IEnumerable<ProposedPlan> aiPlans, List<string> rejected = null)
        {
            var list = new List<PlanCandidate>();
            if (dna == null) return list;
            foreach (var ai in aiPlans ?? Enumerable.Empty<ProposedPlan>())
            {
                if (ai?.Plan == null) continue;
                var errors = new List<string>();
                ExperimentPlanJson.Validate(ai.Plan, dna, errors);
                if (errors.Count == 0 && ai.Plan.Has("rain") && !RainMeasurable(dna)) errors.Add("服で防ぐ雨は、頭の上の覆いの計算では測れません");
                if (errors.Count > 0) { rejected?.Add($"{Short(ai.Title, 20)}：{errors[0]}"); continue; }
                var plan = PlanEditor.Clone(ai.Plan);
                FitPayload(plan, dna);
                list.Add(new PlanCandidate { Title = string.IsNullOrWhiteSpace(ai.Title) ? ScenarioLabel(ai.Plan.Scenario) : Short(ai.Title, 24), Aim = Short(ProductExplain.Aim(ai.Aim), 80), FromAi = true, Plan = plan });
            }
            foreach (var c in Standard(dna))
            {
                if (list.Any(x => SameShape(x.Plan, c.Plan))) continue;
                var errors = new List<string>();
                ExperimentPlanJson.Validate(c.Plan, dna, errors);
                if (errors.Count == 0) list.Add(c);
            }
            return list.Take(MaxCandidates).ToList();
        }

        /// <summary>坂の実験の荷物を、格納部に入る大きさまで小さくする（AI 案・条件の追加）。</summary>
        public static void FitPayload(ExperimentPlan plan, InventionDna dna)
        {
            if (plan?.Scenario != ExperimentCatalog.ClimbSlope) return;
            var m = plan.Modules.FirstOrDefault(x => x.Type == "payload");
            if (m == null || !m.Params.TryGetValue("sizeM", out var size)) return;
            m.Params["sizeM"] = StabilityModel.FitPayloadSize(dna, size);
        }

        /// <summary>
        /// 機能ブロックから決まる標準の計画。発明に合わない実験（雨よけでない物の雨、案内役について行かない物の障害物コース、足元を照らさない物の夜道、
        /// 部屋の中だけで使う物の雨と寒さなど）は出さない（2026-12-27、D-120。前は合わない実験も並べ、何度改良しても不合格のままだった）。
        /// </summary>
        /// <remarks>
        /// 主な機能（最初の機能）が分野の機能なら、その機能を測る実験を最初に、ほかの分野の実験を次に並べる（2026-12-25）。
        /// 耳当てに雨の実験、拡大鏡に夜道の実験が最初に選ばれるのを防ぐ。それ以外の発明の順は変えない。
        /// </remarks>
        public static IEnumerable<PlanCandidate> Standard(InventionDna dna)
        {
            string main = FieldCatalog.MainScenario(dna.Behaviors.FirstOrDefault()?.Type);
            var all = InOrder(dna).ToList();
            return !all.Any(c => c.Plan.Scenario == main) ? all : (IEnumerable<PlanCandidate>)all.OrderBy(c => c.Plan.Scenario == main ? 0 : FieldCatalog.IsField(c.Plan.Scenario) ? 1 : 2);
        }

        static IEnumerable<PlanCandidate> InOrder(InventionDna dna)
        {
            bool Has(string b) => dna.FindBehavior(b) != null;
            // 動作プログラム（仕様 28.7）：近づいて離れる。距離で動く手順がある発明では最初の候補にする
            if (Features.MotionProgram && ProgramExpectation.FromProgram(dna) != null)
                yield return C("近づいて離れる", "人が近づいたとき、期待どおりに動くか", ExperimentCatalog.ApproachDevice,
                    M("approach", ("count", 3f), ("speed", 1f), ("nearM", 0.5f), ("farM", 3f), ("dwellSec", 2f)));
            if (RainMeasurable(dna))
                yield return C("雨と風の中に立つ", "頭上の雨をどれだけ防げるか", ExperimentCatalog.Stand,
                    M("rain", ("intensity", 20f)), M("wind", ("speed", 3f), ("directionDeg", 90f)));
            // 床を走ってついてくる物の実験（頭の上に浮いてついてくる物には合わない）。物を載せる機能が無ければ、積荷は載せない
            if (Has("follow_user") && !Has("hover") && !HeadForm.Floats(dna))
                yield return C("障害物コースを歩く", "ぶつからずに、遅れずについて来られるか", ExperimentCatalog.WalkRoute,
                    M("obstacles", ("count", 4f)), M("payload", ("kg", Has("carry_load") ? 5f : 0f)));
            // 頭の上に浮いてついてくる物（進む機能が無い）は、目標へ飛ばない
            if (Has("hover") && Has("move_forward"))
                yield return C("目標まで飛ぶ", "横風の中で、揺れずに目標へ着地できるか", ExperimentCatalog.FlyToTarget,
                    M("target", ("distanceM", 7f)), M("wind", ("speed", 4f), ("directionDeg", 0f)));
            if (Has("illuminate") && LightsGround(dna))
                yield return C("暗い道で足元を照らす", "夜道で足元が見える明るさか", ExperimentCatalog.Stand, M("darkness", ("lux", 2f)));
            else if (Has("alert"))
                yield return C("夜道で知らせる", "暗い中で気づいてもらえる距離", ExperimentCatalog.Stand, M("darkness", ("lux", 2f)));
            if (Has("sun_shade"))
                yield return C("日差しの下に立つ", "体のどれだけを日陰にできるか", ExperimentCatalog.Stand,
                    M("sunlight", ("elevationDeg", 60f), ("azimuthDeg", 180f), ("irradiance", 800f)));
            if (Has("detect"))
                yield return C("周りの物に気づく", "周りの対象にいくつ気づけるか", ExperimentCatalog.Stand,
                    M("targets", ("count", 6f)), M("obstacles", ("count", 2f)));
            if (Has("heat"))
                yield return C("寒い場所で座って過ごす", "15 分以内に 5 °C 温められるか", ExperimentCatalog.SitStill,
                    M("temperature", ("ambientC", 5f), ("targetDeltaC", 5f), ("minutes", 15f)));
            else if (Has("cool"))
                yield return C("暑い場所で座って過ごす", "15 分以内に 5 °C 冷やせるか", ExperimentCatalog.SitStill,
                    M("temperature", ("ambientC", 35f), ("targetDeltaC", 5f), ("minutes", 15f)));
            if (Has("inflate"))
                yield return C("落ちる前にふくらむ", "床に当たる前にふくらむか", ExperimentCatalog.DropTest,
                    M("drop", ("heightM", 1f), ("massKg", 0.5f)));
            else if (Has("impact_cushion"))
                yield return C("落としたときの衝撃", "中身が壊れにくい衝撃に収まるか", ExperimentCatalog.DropTest,
                    M("drop", ("heightM", 1f), ("massKg", 0.5f)));
            if (Has("drive"))
            {
                // 車いす用スロープの最大勾配（ADA 1:12、約 4.76°）。運ぶ機能があれば荷物を載せる
                float ramp = BlockCoefficients.V("rampMaxSlopeDeg");
                var mods = new List<PlanModule> { M("slope", ("angleDeg", ramp), ("lengthM", 5f)) };
                // 荷物の大きさは格納部に入る大きさにする（入らない箱を上に載せて上るのは、運ぶ道具の使い方と違う）
                if (Has("carry_load")) mods.Add(M("payload", ("kg", 5f), ("sizeM", StabilityModel.FitPayloadSize(dna, 0.3f))));
                yield return C("スロープを上る", Has("carry_load") ? "車いす用の坂を、荷物を載せて上れるか" : "車いす用の坂を上れるか",
                    ExperimentCatalog.ClimbSlope, mods.ToArray());
            }
            else if (Has("brake_stop"))
                yield return C("坂で手を離す", "坂で手を離しても止まっていられるか", ExperimentCatalog.ClimbSlope,
                    M("slope", ("angleDeg", BlockCoefficients.V("rampMaxSlopeDeg")), ("lengthM", 5f)));
            if (Has("hoist"))
            {
                // ウインチは 1 分に 5〜10 m 巻くのがふつうなので、持ち上げの「10 秒以内」ではなく 30 秒を目安にする
                var c = C("ロープで吊り上げる", "荷物を安全に吊り上げられるか", ExperimentCatalog.LiftTask,
                    M("payload", ("kg", 10f), ("sizeM", 0.3f)), M("shelf", ("heightM", 1.5f)));
                c.Plan.Criteria.Add(new PlanCriterion { Metric = "ropeSafetyRatio", Op = ">=", Value = 1f, Reason = "吊るすロープの安全率 5 を満たす" });
                c.Plan.Criteria.Add(new PlanCriterion { Metric = "dropCount", Op = "<=", Value = 0f, Reason = "落とさない" });
                c.Plan.Criteria.Add(new PlanCriterion { Metric = "liftTime", Op = "<=", Value = 30f, Reason = "30 秒以内に吊り上げる" });
                yield return c;
            }
            else if (Has("grip") || Has("lift_load"))
                yield return C("荷物を棚へ上げる", "荷物を落とさずに棚へ上げられるか", ExperimentCatalog.LiftTask,
                    M("payload", ("kg", 5f), ("sizeM", 0.3f)), M("shelf", ("heightM", 0.8f)));
            // 2026-12-01：機能 第1弾の追加
            if (Has("spray_water"))
                yield return C("花壇に水をまく", "3 m 先の花壇に水がかかるか", ExperimentCatalog.Stand,
                    M("garden", ("distanceM", 3f), ("widthM", 1f), ("depthM", 1f)));
            if (Has("blow_air"))
                yield return C("風を当てる", "1.5 m 先の人に風が届くか", ExperimentCatalog.Stand, M("breeze", ("distanceM", 1.5f)));
            if (Has("show_display"))
                yield return dna.FindPart(dna.FindBehavior("show_display").TargetPart ?? "")?.Type == "projector"
                    ? C("映した文字を読む", "3 m 先から、映した文字が読めるか", ExperimentCatalog.Stand, M("viewer", ("distanceM", 3f), ("lux", 100f)))
                    : C("画面を読む", "明るい屋外で 3 m 先から読めるか", ExperimentCatalog.Stand, M("viewer", ("distanceM", 3f), ("lux", 10000f)));
            if (Has("open_close") && !(Features.MotionProgram && ProgramExpectation.FromProgram(dna) != null))
                yield return C("近づくと開く", "人が着くまでに開き切るか", ExperimentCatalog.ApproachDevice,
                    M("approach", ("count", 3f), ("speed", 1f), ("nearM", 0.5f), ("farM", 3f), ("dwellSec", 2f)));
            if (Has("notify_phone"))
                yield return C("スマホに知らせる", "壁をはさんだスマホまで電波が届くか", ExperimentCatalog.Stand, M("phone", ("distanceM", 10f), ("walls", 1f)));
            if (Has("navigate"))
                yield return C("案内で歩く", "知らせを受けて曲がり角を曲がれるか", ExperimentCatalog.GuidedWalk, M("route", ("turns", 4f), ("speedMps", 1.3f)));
            // 2026-12-01：機能 第2弾
            if (Has("vacuum"))
                yield return dna.Mount == "hand"
                    ? C("机や床の一部を吸う", "2 分でゴミを 8 割以上取れるか", ExperimentCatalog.Stand,
                        M("floor", ("areaM2", 1f), ("minutes", 2f), ("grainMm", 1f), ("stainLevel", 2f)))
                    : C("床のゴミを吸う", "5 分でゴミを 8 割以上取れるか", ExperimentCatalog.Stand,
                        M("floor", ("areaM2", 4f), ("minutes", 5f), ("grainMm", 1f), ("stainLevel", 2f)));
            else if (Has("scrub"))
                yield return C("床を拭く", "5 分で汚れを 8 割以上落とせるか", ExperimentCatalog.Stand,
                    M("floor", ("areaM2", 4f), ("minutes", 5f), ("grainMm", 1f), ("stainLevel", 2f)));
            if (Has("purify_air"))
                yield return C("部屋の空気をきれいにする", "空気が 1 時間に 4 回以上入れ替わるか", ExperimentCatalog.Stand,
                    M("room", ("areaM2", 10f), ("heightM", 2.4f), ("startRH", 30f)));
            else if (Has("humidify"))
                yield return C("部屋を加湿する", "1 時間で湿度 40% 以上になるか", ExperimentCatalog.Stand,
                    M("room", ("areaM2", 10f), ("heightM", 2.4f), ("startRH", 30f)));
            if (Has("dispense"))
                yield return C("決まった量を出す", "量のばらつきが 1 割以内か", ExperimentCatalog.Stand, M("dispense", ("count", 10f)));
            if (Has("massage"))
                yield return C("座ってもむ", "痛くなく、ほぐれる強さか", ExperimentCatalog.SitStill,
                    M("temperature", ("ambientC", 20f), ("targetDeltaC", 5f), ("minutes", 15f)));
            // 2026-12-01：機能 第3弾
            if (Has("convey"))
                yield return C("物を流して運ぶ", "1 分に 20 個運べるか", ExperimentCatalog.Stand,
                    M("items", ("perMin", 20f), ("kg", 0.5f), ("lengthM", 0.15f)));
            if (Has("rotate_table"))
                yield return C("載せて回す", "載せた物を滑らせずに回せるか", ExperimentCatalog.Stand,
                    M("payload", ("kg", 1f), ("sizeM", 0.15f)));
            if (Has("fold"))
                yield return C("たたんでかばんにしまう", "かばんに入り、5 秒以内に広げられるか", ExperimentCatalog.Stand,
                    M("bag", ("lengthM", 0.35f)));
            // 2026-12-25：分野の実験 15 種類
            foreach (var c in FieldCandidates(dna)) yield return c;
            // 電気を使う発明は、1日の使い方で電池がもつかを見る。発電する発明は、作る電気でまかなえるかを見る
            if (Has("generate_power") && EnergyModel.UsesPower(dna))
                yield return C("作った電気で使う", "使う分を、作る電気でまかなえるか", ExperimentCatalog.DailyUse,
                    M("usage", ("hoursPerDay", 1f), ("activePercent", 50f), ("sunHours", 2f)));
            else if (EnergyModel.UsesPower(dna))
                yield return C("1日使う", "毎日の充電でもつか", ExperimentCatalog.DailyUse,
                    M("usage", ("hoursPerDay", 4f), ("activePercent", 20f), ("sunHours", 2f)));
            foreach (var c in CheckCandidates(dna)) yield return c;
        }

        /// <summary>確かめる実験（2026-11-27）：発明の形に合うものだけを候補にする。</summary>
        static IEnumerable<PlanCandidate> CheckCandidates(InventionDna dna)
        {
            bool Has(string b) => dna.FindBehavior(b) != null;
            bool Part(string t) => dna.Parts.Any(p => p.Type == t);
            bool worn = CheckModels.WornOnBody(dna), ground = dna.Mount == "ground";
            if (worn)
                yield return C("身に付けて歩く", dna.Mount == "head" ? "重さ、首にかかる力、前が見えるか" : "付ける場所に合う重さか", ExperimentCatalog.WearWalk);
            if (dna.Parts.Any(p => CheckModels.IsElectric(dna, p)) && dna.Mount != "fixed" && UsedOutdoors(dna))
                yield return C("雨と寒さの中で使う", "電気部品が濡れないか、電池が弱らないか", ExperimentCatalog.OutdoorWeather,
                    M("outdoor", ("puddleM", 0.03f), ("ambientC", 0f)));
            if (Has("support_body"))
                yield return C("座って確かめる", "座って壊れないか、もたれて倒れないか", ExperimentCatalog.SafetyCheck);
            else if (dna.Parts.Any(p => p.Joint != null) || Part("heater") || ground || CheckModels.WhyNot("flying", dna) == null)
                yield return C("安全を確かめる", "はさみ込み・やけど・転倒・落下", ExperimentCatalog.SafetyCheck);
            if (Part("container") && (Part("insulation") || Has("heat") || Has("cool") || dna.Parts.Any(p => p.MaterialOrDefault == "foam")))
                yield return Has("cool")
                    ? C("中身を冷たく保つ", "3 時間 10 °C 以下に保てるか", ExperimentCatalog.KeepTemp,
                        M("keep", ("startC", 4f), ("limitC", 10f), ("ambientC", 30f), ("hours", 3f)))
                    : C("中身を温かく保つ", "3 時間 55 °C 以上に保てるか", ExperimentCatalog.KeepTemp,
                        M("keep", ("startC", 70f), ("limitC", 55f), ("ambientC", 10f), ("hours", 3f)));
            if (CheckModels.WhyNot("attacher", dna) == null || Has("grip"))
                yield return Has("grip")
                    ? C("取り付けと風", "風に耐えるか、つぶさずにつかめるか", ExperimentCatalog.StrengthCheck,
                        M("wind", ("speed", 8f), ("directionDeg", 90f)), M("fragile", ("crushN", 50f)))
                    : C("取り付けと風", "揺れて外れないか、風で飛ばされないか", ExperimentCatalog.StrengthCheck,
                        M("wind", ("speed", 8f), ("directionDeg", 90f)));
            // 取り付け具のない、床に置く・据え付ける発明でも、風で飛ばされないかの要望があれば風だけを確かめる（2026-12-07。評価で候補が無かった要望）
            else if ((ground || dna.Mount == "fixed") && dna.FunctionMap.Any(n => n.Status != "unverifiable" && n.Metrics.Any(k => k == "windRatio" || k == "blowAwayMs")))
                yield return C("風で飛ばされないか", "風速 8 m/s で飛ばされないか", ExperimentCatalog.StrengthCheck,
                    M("wind", ("speed", 8f), ("directionDeg", 90f)));
            if ((Part("light") || Part("reflector") || Has("illuminate") || Has("alert")) && (worn || ground && UsedOutdoors(dna)))
                yield return C("夜道で車から見えるか", "車が止まれる距離より先から見えるか", ExperimentCatalog.NightRoad, M("car", ("speedKmh", 40f)));
            if (CheckModels.WhyNot("noisy", dna) == null || CheckModels.WhyNot("speaker", dna) == null)
                yield return C("音を確かめる", Has("play_audio") ? "騒音の中で声が聞き取れる距離" : "動く音の大きさ、知らせが聞こえる距離",
                    ExperimentCatalog.NoiseCheck, M("noise", ("ambientDb", 55f)));
            if (ground && UsedOutdoors(dna) && (Part("wheel") || Part("caster") || Part("crawler") || Part("leg")))
                yield return C("段差を越える", "5 cm の段差に乗り上がれるか", ExperimentCatalog.StepOver, M("step", ("heightM", 0.05f)));
        }

        /// <summary>外で使う働き（この機能があれば、使う場面の書き方によらず外で使う物とみなす）。</summary>
        static readonly HashSet<string> OutdoorBehaviors = new HashSet<string>
        { "rain_shield", "sun_shade", "follow_user", "hover", "navigate", "float_on_water", "propel_water", "glide_down" };

        /// <summary>
        /// 外で使う発明か：体に付ける物、タグ・使う場面が外か移動、外で使う働きのどれか。手に持つ物・床に置く物で、部屋の中の場面しか無ければ外で使わない。
        /// 使う場面が無い前の発明は、走る・運ぶ物だけを外で使うとみなす（どこで使うかが書いていないため）。
        /// </summary>
        public static bool UsedOutdoors(InventionDna dna)
        {
            if (dna == null) return false;
            if (dna.Mount == "air" || CheckModels.WornOnBody(dna) && dna.Mount != "hand") return true;
            if (dna.Tags.Contains("outdoor") || dna.Scenes.Contains("outdoor") || dna.Scenes.Contains("travel")) return true;
            if (dna.Behaviors.Any(b => OutdoorBehaviors.Contains(b.Type))) return true;
            return dna.Scenes.Count == 0 && dna.Behaviors.Any(b => b.Type == "drive" || b.Type == "carry_load");
        }

        /// <summary>雨と風の実験で測れる雨よけか：計算は頭の上の覆いだけを見るので、服（レインコート）が防ぐ雨は測れない。</summary>
        public static bool RainMeasurable(InventionDna dna) => dna?.FindBehavior("rain_shield") != null && !dna.Parts.Any(p => p.Type == "garment");

        /// <summary>前の足元を照らす照明か。手元を大きく見せる・まぶしさを抑える卓上の明かりは、足元でなく手元を照らす（「読む・見る」で確かめる）。</summary>
        static bool LightsGround(InventionDna dna) =>
            dna.FindBehavior("magnify") == null && (dna.FindBehavior("soften_light") == null || UsedOutdoors(dna));

        static PlanCandidate C(string title, string aim, string scenario, params PlanModule[] modules)
        {
            var p = new ExperimentPlan { Scenario = scenario };
            p.Modules.AddRange(modules);
            return new PlanCandidate { Title = title, Aim = aim, Plan = p };
        }

        static PlanModule M(string type, params (string key, float v)[] values)
        {
            var m = new PlanModule { Type = type };
            foreach (var (k, v) in values) m.Params[k] = v;
            return m;
        }

        /// <summary>シナリオと環境モジュールの種類が同じか（値は問わない）。</summary>
        public static bool SameShape(ExperimentPlan a, ExperimentPlan b) =>
            a != null && b != null && a.Scenario == b.Scenario &&
            a.Modules.Select(m => m.Type).OrderBy(t => t, StringComparer.Ordinal).SequenceEqual(b.Modules.Select(m => m.Type).OrderBy(t => t, StringComparer.Ordinal));

        /// <summary>同じ条件の実験か（モード・合格条件・計測項目は問わない）を比べるための文字列。</summary>
        public static string ConditionKey(ExperimentPlan p)
        {
            if (p == null) return "";
            var ci = CultureInfo.InvariantCulture;
            var mods = p.Modules.OrderBy(m => m.Type, StringComparer.Ordinal).Select(m =>
                m.Type + ":" + string.Join(",", m.Params.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + Math.Round(k.Value, 4).ToString(ci))));
            string expect = p.Expect == null ? "" : $"|expect:{p.Expect.Sensor}{p.Expect.Op}{Math.Round(p.Expect.Value, 4).ToString(ci)},{p.Expect.Joint},{Math.Round(p.Expect.AtLeast, 4).ToString(ci)},{Math.Round(p.Expect.MinRatio, 4).ToString(ci)},{p.Expect.Behavior}";
            return $"{p.Scenario}|{p.Seed}|{p.DurationSec.ToString("0.###", ci)}|{string.Join(";", mods)}{expect}";
        }

        /// <summary>既存の実験場で、モデルが使う機能（計測項目の AnyBlocks に出てこないものを含む）。</summary>
        static readonly Dictionary<string, string[]> LegacyBlocks = new Dictionary<string, string[]>
        {
            [ExperimentCatalog.Stand] = new[] { "rain_shield", "follow_head", "stabilize" },
            [ExperimentCatalog.WalkRoute] = new[] { "follow_user", "avoid_obstacle", "carry_load" },
            [ExperimentCatalog.FlyToTarget] = new[] { "hover", "move_forward", "stabilize" },
        };

        /// <summary>
        /// この計画で、発明のどの機能が実際に動いて結果に効くか。組み立て式の実験は「測れる計測項目が必要とする機能」、
        /// 既存の実験場はそのモデルが使う機能。
        /// </summary>
        public static HashSet<string> BlocksExercised(ExperimentPlan plan, InventionDna dna)
        {
            var set = new HashSet<string>();
            if (plan == null || dna == null) return set;
            if (IsLegacy(plan) && LegacyBlocks.TryGetValue(plan.Scenario, out var used))
            {
                foreach (var b in used) if (dna.FindBehavior(b) != null) set.Add(b);
                return set;
            }
            foreach (var m in PlanEditor.ExpectedMetrics(plan, dna))
                foreach (var b in m.AnyBlocks.Concat(m.UsesBlocks)) if (dna.FindBehavior(b) != null) set.Add(b);
            return set;
        }

        public static string ScenarioLabel(string id) => ExperimentCatalog.Scenario(id)?.LabelJa ?? id;

        static string Short(string s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length > max ? s.Substring(0, max) + "…" : s;
    }

    /// <summary>S04 での実験計画の編集（値の増減・環境モジュールの追加と削除・モードに合わない計測の除外）。</summary>
    public static class PlanEditor
    {
        public static ExperimentPlan Clone(ExperimentPlan p) => p == null ? null : new ExperimentPlan
        {
            Scenario = p.Scenario, Mode = p.Mode, DurationSec = p.DurationSec, Seed = p.Seed,
            Modules = p.Modules.Select(m => new PlanModule { Type = m.Type, Params = new Dictionary<string, float>(m.Params) }).ToList(),
            Metrics = new List<string>(p.Metrics),
            Criteria = p.Criteria.Select(c => new PlanCriterion { Metric = c.Metric, Op = c.Op, Value = c.Value, Reason = c.Reason }).ToList(),
            Expect = p.Expect?.Clone(),
        };

        /// <summary>方位のように一周する値か（0〜359.9）。</summary>
        public static bool Wraps(ModuleParam p) => p.Min <= 0f && p.Max >= 359f && p.Unit == "°";

        public static float StepSize(ModuleParam p)
        {
            if (p.Step > 0f) return p.Step;
            float raw = (p.Max - p.Min) / 20f;
            float mag = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(Mathf.Max(raw, 1e-6f))));
            float n = raw / mag;
            float nice = n <= 1f ? 1f : n <= 2f ? 2f : n <= 5f ? 5f : 10f;
            float s = nice * mag;
            return p.Integer ? Mathf.Max(1f, Mathf.Round(s)) : s;
        }

        /// <summary>値を1段階変える（範囲で止める・方位は一周する）。変わったら true。</summary>
        public static bool StepParam(ExperimentPlan plan, string type, string key, int dir)
        {
            var m = plan?.Module(type);
            var info = ExperimentCatalog.Module(type)?.Param(key);
            if (m == null || info == null || dir == 0) return false;
            float now = m.Get(key), next;
            if (info.Levels != null && info.Levels.Length > 0)
            {
                int i = NearestLevel(info.Levels, now);
                // 段階の間の値なら、まずその向きの隣の段階へ
                if (dir > 0 && info.Levels[i] > now + 1e-4f) next = info.Levels[i];
                else if (dir < 0 && info.Levels[i] < now - 1e-4f) next = info.Levels[i];
                else next = info.Levels[Mathf.Clamp(i + Math.Sign(dir), 0, info.Levels.Length - 1)];
            }
            else
            {
                float step = StepSize(info);
                next = now + step * Math.Sign(dir);
                if (Wraps(info)) next = Mathf.Repeat(next, 360f);
                else next = Mathf.Clamp(next, info.Min, info.Max);
                next = info.Integer ? Mathf.Round(next) : (float)Math.Round(next, 4);
                if (Wraps(info) && next > info.Max) next = 0f;
            }
            next = Mathf.Clamp(next, info.Min, info.Max);
            if (Mathf.Approximately(next, now)) return false;
            m.Params[key] = next;
            return true;
        }

        /// <summary>
        /// 動きの手順の実験（approach_device）の期待の値の行：条件の距離・関節の開き（機能のオンを見る期待にはない）・時間の割合。
        /// 計画に期待がなければ、動作プログラムから作る既定の期待の値を出す。決められなければ空。
        /// </summary>
        public static List<(string Key, string Label, string Value)> ExpectRows(ExperimentPlan plan, InventionDna dna)
        {
            var rows = new List<(string, string, string)>();
            if (plan == null || plan.Scenario != ExperimentCatalog.ApproachDevice) return rows;
            var e = plan.Expect ?? ProgramExpectation.FromProgram(dna);
            if (e == null) return rows;
            var ci = CultureInfo.InvariantCulture;
            var s = ProgramCatalog.Sensor(e.Sensor);
            rows.Add(("value", s?.LabelJa ?? e.Sensor, e.Value.ToString("0.0#", ci) + " " + (s?.Unit ?? "")));
            var j = dna?.FindPart(e.Joint)?.Joint;
            if (j != null) rows.Add(("atLeast", j.IsHinge ? "開く角度" : "動かす長さ", j.IsHinge ? e.AtLeast.ToString("0", ci) + "°" : e.AtLeast.ToString("0.00", ci) + " m"));
            rows.Add(("minRatio", "時間の割合", (e.MinRatio * 100f).ToString("0", ci) + "%"));
            return rows;
        }

        /// <summary>
        /// 期待の値を1段階変える（距離 0.1 m・角度 5°・長さ 1 cm・割合 5%）。範囲で止める。変わったら true。
        /// 時間の割合は minRatioFloor（元の計画の値）より下げない。下げられると、5 % まで緩めて合格にできた（2026-12-09）。
        /// </summary>
        public static bool StepExpect(ExperimentPlan plan, InventionDna dna, string key, int dir, float minRatioFloor = 0.05f)
        {
            if (plan == null || dir == 0 || plan.Scenario != ExperimentCatalog.ApproachDevice) return false;
            var e = plan.Expect?.Clone() ?? ProgramExpectation.FromProgram(dna);
            if (e == null) return false;
            float sgn = Math.Sign(dir);
            float Step(float now, float step, float min, float max) => Mathf.Clamp((float)Math.Round(now + sgn * step, 4), min, max);
            switch (key)
            {
                case "value":
                {
                    var s = ProgramCatalog.Sensor(e.Sensor);
                    float max = e.Sensor == "target_distance" ? dna.GetParameter("detect", "rangeM", s?.Max ?? 30f) : s?.Max ?? 30f;
                    float min = Mathf.Max(s?.Min ?? 0f, e.Sensor == "target_distance" ? 0.1f : float.MinValue);
                    float next = Step(e.Value, e.Sensor == "target_distance" ? 0.1f : Mathf.Max(0.1f, (max - min) / 20f), min, max);
                    if (Mathf.Approximately(next, e.Value)) return false;
                    e.Value = next; break;
                }
                case "atLeast":
                {
                    var j = dna?.FindPart(e.Joint)?.Joint;
                    if (j == null) return false;
                    float next = Step(e.AtLeast, j.IsHinge ? 5f : 0.01f, j.Min, j.Max);
                    if (Mathf.Approximately(next, e.AtLeast)) return false;
                    e.AtLeast = next; break;
                }
                case "minRatio":
                {
                    float next = Step(e.MinRatio, 0.05f, Mathf.Clamp(minRatioFloor, 0.05f, 1f), 1f);
                    if (Mathf.Approximately(next, e.MinRatio)) return false;
                    e.MinRatio = next; break;
                }
                default: return false;
            }
            plan.Expect = e;
            return true;
        }

        static int NearestLevel(float[] levels, float v)
        {
            int best = 0;
            for (int i = 1; i < levels.Length; i++) if (Mathf.Abs(levels[i] - v) < Mathf.Abs(levels[best] - v)) best = i;
            return best;
        }

        /// <summary>
        /// 画面で追加できる環境モジュール。既存の実験場の計画は値の変更だけ（追加・削除なし）。
        /// 雨は既存の雨の実験だけ。発明の機能では何も変わらないモジュールは出さない。
        /// </summary>
        public static List<string> Addable(ExperimentPlan plan, InventionDna dna)
        {
            var list = new List<string>();
            var sc = ExperimentCatalog.Scenario(plan?.Scenario);
            if (sc == null || PlanCandidates.IsLegacy(plan) || plan.Modules.Count >= ExperimentCatalog.MaxModules) return list;
            foreach (var type in sc.AllowedModules)
                if (type != "rain" && !plan.Has(type) && Useful(type, plan.Scenario, dna)) list.Add(type);
            return list;
        }

        /// <summary>そのモジュールで、この発明の計測やモデルが変わるか。</summary>
        public static bool Useful(string type, string scenario, InventionDna dna)
        {
            bool Has(string b) => dna != null && dna.FindBehavior(b) != null;
            foreach (var m in ExperimentCatalog.Metrics)
            {
                if (m.Scenarios.Length > 0 && !m.Scenarios.Contains(scenario)) continue;
                bool uses = m.Modules.Contains(type) || (scenario == ExperimentCatalog.Stand && m.StandModules.Contains(type));
                if (uses && (m.AnyBlocks.Length == 0 || m.AnyBlocks.Any(Has))) return true;
            }
            if (scenario == ExperimentCatalog.Stand && type == "obstacles" && Has("detect")) return true; // 視線を遮る
            if (scenario == ExperimentCatalog.Stand && type == "darkness" && Has("alert")) return true;   // 光の通知が届く距離
            if (scenario == ExperimentCatalog.FlyToTarget && type == "wind") return true;
            if (scenario == ExperimentCatalog.ClimbSlope && type == "payload" && Has("drive")) return true; // 荷物で必要な電力が変わる
            return false;
        }

        public static bool CanRemove(ExperimentPlan plan, string type) =>
            plan != null && plan.Has(type) && !PlanCandidates.IsLegacy(plan) && !(ExperimentCatalog.Scenario(plan.Scenario)?.RequiredModules.Contains(type) ?? false);

        public static bool AddModule(ExperimentPlan plan, string type, InventionDna dna)
        {
            if (!Addable(plan, dna).Contains(type)) return false;
            var info = ExperimentCatalog.Module(type);
            var m = new PlanModule { Type = type };
            foreach (var p in info.Params) m.Params[p.Key] = p.Default;
            plan.Modules.Add(m);
            PlanCandidates.FitPayload(plan, dna);
            return true;
        }

        public static bool RemoveModule(ExperimentPlan plan, string type)
        {
            if (!CanRemove(plan, type)) return false;
            plan.Modules.RemoveAll(m => m.Type == type);
            return true;
        }

        /// <summary>
        /// 実行する計画：モード・シードを入れ、今の条件・モード・発明では測れない計測項目と合格条件を外したもの（元の計画は変えない）。
        /// 外したものは removed に「計測項目名：理由」で入れる（画面に出す）。
        /// </summary>
        public static ExperimentPlan Effective(ExperimentPlan plan, string mode, int seed, InventionDna dna, List<string> removed = null)
        {
            var p = Clone(plan);
            if (p == null) return null;
            p.Mode = LabModes.IsValid(mode) ? mode : LabModes.Dream;
            p.Seed = seed;
            foreach (var key in p.Metrics.ToList())
            {
                var mi = ExperimentCatalog.Metric(key);
                string why = mi == null ? "未対応の計測項目" : ExperimentPlanJson.WhyCannotMeasure(mi, p, dna);
                if (why == null) continue;
                p.Metrics.Remove(key);
                removed?.Add($"{mi?.LabelJa ?? key}：{why}");
            }
            foreach (var c in p.Criteria.ToList())
            {
                var mi = ExperimentCatalog.Metric(c.Metric);
                string why = mi == null ? "未対応の計測項目" : (p.Metrics.Count > 0 && !p.Metrics.Contains(c.Metric)) ? "計測項目にない" : ExperimentPlanJson.WhyCannotMeasure(mi, p, dna);
                if (why == null) continue;
                p.Criteria.Remove(c);
                if (removed != null && !removed.Any(r => r.StartsWith((mi?.LabelJa ?? c.Metric) + "：", StringComparison.Ordinal)))
                    removed.Add($"{mi?.LabelJa ?? c.Metric}：{why}");
            }
            return p;
        }

        /// <summary>
        /// 今の条件と発明では測れない合格条件（モードのせいで測れないものは除く）。実験の画面で条件を外すと、その条件で測る基準が
        /// 黙って外れ、残りの基準だけで合格になっていた。これがあるときは実行しない（2026-12-09）。
        /// 重さと電力を入れた計算でだけ測れる基準は、空想の条件（DREAM）では外してよい（DREAM の結果は公開しない）。
        /// </summary>
        public static List<string> LostCriteria(ExperimentPlan plan, InventionDna dna)
        {
            var lost = new List<string>();
            if (plan == null) return lost;
            var reality = Clone(plan);
            reality.Mode = LabModes.Reality;
            foreach (var c in plan.Criteria)
            {
                var mi = ExperimentCatalog.Metric(c.Metric);
                if (mi == null) continue; // 未対応の計測項目は検証で断る
                if (ExperimentPlanJson.WhyCannotMeasure(mi, reality, dna) != null) lost.Add(PlanText.Criterion(c));
            }
            return lost;
        }

        /// <summary>
        /// 結果に出る計測項目（表示用）。計画で指定があればそれ、なければシナリオで測れるものすべて。
        /// </summary>
        public static List<MetricInfo> ExpectedMetrics(ExperimentPlan p, InventionDna dna)
        {
            var keys = p.Metrics.Count > 0 ? p.Metrics : ExperimentCatalog.Metrics.Select(m => m.Key).ToList();
            return keys.Select(ExperimentCatalog.Metric).Where(mi => mi != null && ExperimentPlanJson.WhyCannotMeasure(mi, p, dna) == null).ToList();
        }

        /// <summary>判定に使う合格条件（計画になければ目安のうち測れるもの。ScenarioRunner.Judge と同じ選び方）。</summary>
        public static List<PlanCriterion> EffectiveCriteria(ExperimentPlan p, InventionDna dna)
        {
            if (p.Criteria.Count > 0) return p.Criteria;
            var expected = new HashSet<string>(ExpectedMetrics(p, dna).Select(m => m.Key));
            return ExperimentCatalog.DefaultCriteriaFor(p).Where(c => expected.Contains(c.Metric)).ToList();
        }
    }

    /// <summary>実験計画の表示用の文字列。</summary>
    public static class PlanText
    {
        /// <summary>はい・いいえで答える条件（0 か 1）。</summary>
        public static bool IsFlag(ModuleParam p) => p.Integer && p.Min == 0f && p.Max == 1f;

        public static string FormatParam(ModuleParam p, float v)
        {
            var ci = CultureInfo.InvariantCulture;
            string fmt;
            if (IsFlag(p)) return v >= 0.5f ? "はい" : "いいえ";
            if (p.Integer) fmt = "0";
            else if (p.Levels != null) fmt = v < 1f ? "0.0#" : "0";
            else
            {
                float s = PlanEditor.StepSize(p);
                fmt = s >= 1f ? "0" : s >= 0.1f - 1e-6f ? "0.0" : "0.00";
            }
            string unit = p.Unit;
            return v.ToString(fmt, ci) + (unit == "°" || unit == "%" || unit == "" ? unit : " " + unit);
        }

        public static string Criterion(PlanCriterion c)
        {
            var info = ExperimentCatalog.Metric(c.Metric);
            if (info == null) return c.Metric;
            return MetricText.Criterion(info, c.Op, c.Value);
        }

        /// <summary>例：「その場に立つ ／ 暗さ 2 lx ／ 検知対象 6 個」。</summary>
        public static string Describe(ExperimentPlan p)
        {
            if (p == null) return "";
            var parts = new List<string> { PlanCandidates.ScenarioLabel(p.Scenario) };
            foreach (var m in p.Modules)
            {
                var info = ExperimentCatalog.Module(m.Type);
                if (info == null) continue;
                parts.Add(info.LabelJa + " " + string.Join("・", info.Params.Where(x => m.Params.ContainsKey(x.Key)).Select(x => IsFlag(x) ? (m.Params[x.Key] >= 0.5f ? x.LabelJa : "") : FormatParam(x, m.Params[x.Key])).Where(x => x.Length > 0)));
            }
            return string.Join(" ／ ", parts);
        }
    }
}
