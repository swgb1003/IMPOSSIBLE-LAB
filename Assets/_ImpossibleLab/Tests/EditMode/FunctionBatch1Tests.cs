using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// 機能 第1弾の追加（2026-12-01）：水を出す・風を送る・画面に出す・くっつく・開け閉め・音声を流す・スマホに知らせる・道案内。
    /// 式は手計算と比べ、実験は標準の候補で動くこと・合否・改良の案・電力を確かめる（docs/blocks.md 15章）。
    /// </summary>
    public class FunctionBatch1Tests
    {
        static readonly string[] NewBehaviors = { "spray_water", "blow_air", "show_display", "attach", "open_close", "play_audio", "notify_phone", "navigate" };

        static InventionDna Dna(string mount, string parts, string behaviors)
        {
            string json = $@"{{ ""schemaVersion"": 3, ""id"": ""f1-{mount}"", ""name"": ""テスト"", ""purpose"": ""テスト"", ""tags"": [""daily""], ""mount"": ""{mount}"",
  ""parts"": [ {{ ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0.1, 0], ""scale"": [0.2, 0.2, 0.2] }}, {parts} ],
  ""behaviors"": [ {behaviors} ], ""revision"": 1, ""parentRevision"": null }}";
            var r = DnaJson.Parse(json);
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static string Part(string id, string type, float x = 0.05f, float y = 0.05f, float z = 0.05f, float py = 0.25f, string extra = "") =>
            $@"{{ ""id"": ""{id}"", ""type"": ""{type}"", ""position"": [0, {py}, 0.12], ""scale"": [{x}, {y}, {z}]{extra} }}";
        static string Beh(string type, string target, string pars) => $@"{{ ""type"": ""{type}"", ""targetPart"": ""{target}"", ""parameters"": {{ {pars} }} }}";

        static InventionDna Sprinkler(float kpa = 150f) => Dna("ground", Part("noz", "nozzle") + ", " + Part("pump", "pump") + ", " + Part("tank", "tank", 0.12f, 0.22f, 0.12f, 0.11f),
            Beh("spray_water", "noz", $@"""flowLpm"": 2, ""pressureKPa"": {kpa}, ""sprayDeg"": 30, ""aimDeg"": 20"));
        // 品番「ファン（120 mm）」：最大風量 110 m³/時 ÷ 口の面積 → 吹き出しの風速は 2.7 m/s まで（SERVICE_READINESS 126）
        static InventionDna Fan(float speed = 2.7f) => Dna("fixed", Part("fan", "fan", 0.12f, 0.12f, 0.04f, extra: @", ""model"": ""fan-120"""), Beh("blow_air", "fan", $@"""airSpeed"": {speed}"));
        static InventionDna Sign(float mm = 20f, float nits = 400f) => Dna("fixed", Part("disp", "display", 0.17f, 0.11f, 0.006f), Beh("show_display", "disp", $@"""charHeightMm"": {mm}, ""brightnessNits"": {nits}"));
        static InventionDna Holder(float n = 30f) => Dna("fixed", Part("mag", "magnet", 0.02f, 0.004f, 0.02f), Beh("attach", "mag", $@"""holdForceN"": {n}"));
        static InventionDna Bin(float trigger = 1f, float sec = 1.5f) => Dna("fixed", Part("hng", "hinge", 0.05f, 0.004f, 0.04f) + ", " + Part("mot", "motor"),
            Beh("open_close", "mot", $@"""openAngleDeg"": 90, ""openSec"": {sec}, ""triggerM"": {trigger}"));
        static InventionDna Guide(float db = 70f) => Dna("hand", Part("spk", "speaker", 0.04f, 0.018f, 0.04f), Beh("play_audio", "spk", $@"""loudnessDb"": {db}"));
        static InventionDna Notifier(float dbm = 0f) => Dna("fixed", Part("rf", "radio", 0.018f, 0.003f, 0.025f), Beh("notify_phone", "rf", $@"""txPowerDbm"": {dbm}, ""sendPerHour"": 60"));
        static InventionDna Band(float g = 1f, float notice = 10f, bool radio = true) => Dna("wrist", Part("vib", "vibrator", 0.01f, 0.003f, 0.01f) + (radio ? ", " + Part("rf", "radio", 0.018f, 0.003f, 0.025f) : ""),
            Beh("navigate", "vib", $@"""vibrationG"": {g}, ""noticeM"": {notice}"));

        static PlanCandidate Candidate(InventionDna dna, string title) => PlanCandidates.Standard(dna).First(c => c.Title == title);

        static CourseRun Run(InventionDna dna, ExperimentPlan p)
        {
            var errors = new List<string>();
            ExperimentPlanJson.Validate(p, dna, errors);
            Assert.IsEmpty(errors, string.Join(" / ", errors));
            return ScenarioRunner.RunPlan(dna, PlanEditor.Clone(p));
        }

        static float V(CourseRun run, string key)
        {
            var m = run.Result.Metric(key);
            Assert.IsNotNull(m, key + " が結果にない：" + string.Join(", ", run.Result.Metrics.Select(x => x.Key)));
            return m.Value;
        }

        // ---------- カタログ ----------

        [Test] public void Catalog_NewBehaviorsAreRegisteredWithModelsAndTargets()
        {
            foreach (var type in NewBehaviors)
            {
                var info = LabCatalog.Behavior(type);
                Assert.IsNotNull(info, type);
                Assert.IsTrue(info.ExposeToAi, type);
                Assert.IsNotEmpty(info.ModelJa, type);
                foreach (var t in info.AllowedTargetTypes) Assert.IsNotNull(LabCatalog.Part(t), $"{type} → {t}");
                foreach (var p in info.Parameters) Assert.That(p.Default, Is.InRange(p.Min, p.Max), $"{type}.{p.Key}");
                // どの機能にも、測る実験の計測項目がある
                Assert.IsTrue(ExperimentCatalog.Metrics.Any(m => m.AnyBlocks.Contains(type)) || type == "attach", type + " の計測項目");
            }
            var proxy = Newtonsoft.Json.Linq.JObject.Parse(LabCatalog.ToProxyJson());
            var exported = proxy["behaviors"].Select(b => (string)b["type"]).ToList();
            foreach (var type in NewBehaviors) CollectionAssert.Contains(exported, type);
        }

        // ---------- 式（手計算と比べる） ----------

        [Test] public void Spray_ExitSpeedAndBallistic_MatchHandCalculation()
        {
            // v = 0.9 √(2 × 150000 ÷ 1000) = 15.59 m/s
            Assert.AreEqual(15.59f, SprayModel.ExitSpeed(150f), 0.01f);
            // 高さ 0 から 45°、空気抵抗なし：v² ÷ g
            Assert.AreEqual(10f * 10f / RealityModel.Gravity, SprayModel.Ballistic(10f, 45f, 0f), 1e-3f);
            var r = SprayModel.Evaluate(2f, 150f, 30f, 20f, 0.3f, new Rect(-0.5f, 2.5f, 1f, 1f));
            Assert.Greater(r.ReachM, 4f); Assert.Less(r.ReachM, 15f);
            Assert.Less(r.NearM, 2.5f);
            Assert.AreEqual(1f, r.CoverRatio, 1e-4f, "3 m 先の 1 m 四方は扇形（30°）の中");
            // 電力 = 150 kPa × 2 L/分 ÷ 効率 0.3 = 16.7 W
            Assert.AreEqual(150000f * 2f / 60000f / 0.3f, r.PowerW, 0.01f);
            // 花壇が届く距離より先なら水はかからない
            Assert.AreEqual(0f, SprayModel.Evaluate(2f, 20f, 30f, 20f, 0.3f, new Rect(-0.5f, 9.5f, 1f, 1f)).CoverRatio);
            Assert.AreEqual(18f, SprayModel.TankMinutes(20f, 1f), 1e-4f, "タンク 20 L の 9 割を 1 L/分 で出すと 18 分");
        }

        [Test] public void Breeze_DecaysInverseWithDistance()
        {
            // 直径 0.12 m・4 m/s：口から 0.72 m までは 4 m/s、1.44 m で半分
            Assert.AreEqual(4f, BreezeModel.SpeedAt(4f, 0.12f, 0.5f), 1e-4f);
            Assert.AreEqual(2f, BreezeModel.SpeedAt(4f, 0.12f, 1.44f), 1e-3f);
            var r = BreezeModel.Evaluate(4f, 0.12f, 1.5f);
            Assert.AreEqual(4f * 0.72f / 1f, r.FeelReachM, 1e-3f);
            Assert.AreEqual(0f, BreezeModel.Evaluate(0.8f, 0.12f, 1f).FeelReachM, "風を感じる速さより弱い風はどこにも届かない");
        }

        [Test] public void Screen_ReadableDistanceAndSunlight()
        {
            // 20 mm ÷ tan(20 分) = 3.44 m
            var r = ScreenModel.Evaluate(20f, 400f, 10000f, 0.01f);
            Assert.AreEqual(3.44f, r.ReadableM, 0.01f);
            Assert.AreEqual((400f + 10000f * 0.05f / Mathf.PI) / (10000f * 0.05f / Mathf.PI), r.Contrast, 0.01f);
            Assert.AreEqual(0f, ScreenModel.Evaluate(20f, 400f, 100000f, 0.01f).ReadableM, "直射日光では 400 cd/m² の画面は読めない");
            Assert.AreEqual(0.01f * 400f * 0.5f, r.PowerW, 1e-4f);
        }

        [Test] public void Radio_RangeAndWalls()
        {
            // 0 dBm、受信 −90 ＋ 余裕 10、1 m で 40 dB、n = 2 → 10^((0 + 80 − 40) ÷ 20) = 100 m
            Assert.AreEqual(100f, RadioModel.OpenRangeM(0f), 0.5f);
            var r = RadioModel.Evaluate(0f, 60f, 10f, 1);
            Assert.AreEqual(100f * Mathf.Pow(10f, -6f / 20f), r.RangeM, 0.5f);
            Assert.AreEqual(20f * Mathf.Log10(r.RangeM / 10f), r.MarginDb, 0.01f);
            Assert.AreEqual(2000f, RadioModel.OpenRangeM(0f, 2000f), 1e-3f, "品番の届く距離（LoRa など）が長ければそちら");
            Assert.AreEqual(AlertModel.MaxRangeM, RadioModel.OpenRangeM(0f, 10000f), 1e-3f, "計算の上限（5 km）で止める");
        }

        [Test] public void Voice_ClearRange()
        {
            // 70 dB − 55 dB − 15 dB = 0 → 1 m。80 dB なら 10^(10/20) = 3.16 m
            Assert.AreEqual(1f, VoiceModel.ClearRangeM(70f, 55f), 1e-3f);
            Assert.AreEqual(3.162f, VoiceModel.ClearRangeM(80f, 55f), 0.01f);
        }

        [Test] public void Guide_LateNoticeOrWeakVibrationMissesTurns()
        {
            var ok = GuideModel.Evaluate(1f, 10f, "wrist", 5f, 6, 1.3f, 1);
            Assert.AreEqual(6, ok.Made, "10 m 手前・ずれ 5 m・反応 2.6 m なら通り過ぎない");
            var late = GuideModel.Evaluate(1f, 3f, "wrist", 5f, 6, 1.3f, 1);
            Assert.Less(late.Made, 6, "3 m 手前ではずれと反応で通り過ぎる");
            Assert.AreEqual(0, GuideModel.Evaluate(0.2f, 10f, "back", 5f, 6, 1.3f, 1).Made, "背中に 0.2 G は気づかない");
            Assert.AreEqual(0, GuideModel.Evaluate(1f, 10f, "wrist", -1f, 6, 1.3f, 1).Made, "位置が分からなければ案内できない");
        }

        // ---------- 標準の実験の候補で動く ----------

        [Test] public void Spray_GardenCandidate_PassesAndMeasuresTank()
        {
            var dna = Sprinkler();
            var run = Run(dna, Candidate(dna, "花壇に水をまく").Plan);
            Assert.AreEqual(1f, V(run, "gardenCoverRatio"), 1e-4f);
            Assert.Greater(V(run, "tankMinutes"), 0f);
            Assert.IsTrue(run.Result.Passed, string.Join(" / ", run.Result.Limits));
            var weak = Sprinkler(15f);
            var failed = Run(weak, Candidate(weak, "花壇に水をまく").Plan);
            Assert.IsFalse(failed.Result.Passed, "弱い圧力では花壇に届かない");
            var fixes = FixSuggestions.For(weak, failed.Result);
            Assert.IsNotEmpty(fixes, "圧力を上げる案");
            Assert.IsTrue(fixes[0].PassesAll, fixes[0].Title);
        }

        [Test] public void Breeze_Candidate_FailsWhenWeak_AndFixRaisesSpeed()
        {
            var dna = Fan(1f);
            var run = Run(dna, Candidate(dna, "風を当てる").Plan);
            Assert.IsFalse(run.Result.Passed);
            var fixes = FixSuggestions.For(dna, run.Result);
            Assert.IsNotEmpty(fixes);
            Assert.IsTrue(Run(Fan(2.7f), Candidate(Fan(2.7f), "風を当てる").Plan).Result.Passed);
        }

        [Test] public void Screen_Candidate_SmallTextFails_BigTextPasses()
        {
            Assert.IsFalse(Run(Sign(8f), Candidate(Sign(8f), "画面を読む").Plan).Result.Passed, "8 mm の文字は 3 m 先から読めない");
            var ok = Run(Sign(30f), Candidate(Sign(30f), "画面を読む").Plan);
            Assert.IsTrue(ok.Result.Passed, string.Join(" / ", ok.Result.Limits));
            Assert.Greater(V(ok, "readMarginM"), 0f);
        }

        [Test] public void Attach_StrengthCheck_UsesHoldForce()
        {
            var weak = Holder(1f);
            var plan = PlanCandidates.Standard(weak).First(c => c.Plan.Scenario == ExperimentCatalog.StrengthCheck).Plan;
            var run = Run(weak, plan);
            Assert.Less(V(run, "holdRatio"), 1f, "1 N では外れる");
            // 品番の無い磁石は、磁石の品番の中央値 80 N までしか付かない（200 N と書いても 80 N。SERVICE_READINESS 126）
            var typical = Holder(200f);
            Assert.AreEqual(80f, typical.FindBehavior("attach").Parameters["holdForceN"], 1e-3f);
            var r2 = Run(typical, plan);
            Assert.Greater(V(r2, "holdRatio"), 1f);
            Assert.AreEqual(80f / (RealityModel.Gravity * BlockCoefficients.V("shakeFactor")), V(r2, "holdKg"), 0.01f);
            // 強い品番（250 N）なら 200 N のまま
            var pot = Dna("fixed", Part("mag", "magnet", 0.04f, 0.01f, 0.04f, extra: @", ""model"": ""mag-pot40"""), Beh("attach", "mag", @"""holdForceN"": 200"));
            Assert.AreEqual(200f / (RealityModel.Gravity * BlockCoefficients.V("shakeFactor")), V(Run(pot, plan), "holdKg"), 0.01f);
        }

        [Test] public void OpenClose_ApproachCandidate_WaitDependsOnTrigger()
        {
            var late = Bin(0.6f, 1.5f);
            var r = Run(late, Candidate(late, "近づくと開く").Plan);
            // 1.5 秒 − (0.6 − 0.5) ÷ 1 m/s = 1.4 秒待つ
            Assert.AreEqual(1.4f, V(r, "openWaitSec"), 1e-3f);
            Assert.IsFalse(r.Result.Passed);
            var early = Bin(2.5f, 1.5f);
            Assert.AreEqual(0f, V(Run(early, Candidate(early, "近づくと開く").Plan), "openWaitSec"), 1e-4f);
            var fixes = FixSuggestions.For(late, r.Result);
            Assert.IsNotEmpty(fixes, "手前から開く・速く開く案");
        }

        [Test] public void PlayAudio_NoiseCheck_MeasuresVoice()
        {
            var dna = Guide(80f);
            var plan = PlanCandidates.Standard(dna).First(c => c.Plan.Scenario == ExperimentCatalog.NoiseCheck).Plan;
            var run = Run(dna, plan);
            Assert.AreEqual(VoiceModel.ClearRangeM(80f, 55f), V(run, "voiceClearM"), 1e-3f);
            Assert.IsTrue(run.Result.Passed, string.Join(" / ", run.Result.Limits));
            Assert.IsFalse(Run(Guide(70f), plan).Result.Passed, "70 dB は 55 dB の騒音の中で 1 m まで");
        }

        [Test] public void NotifyPhone_Candidate_WallsCutRange()
        {
            var dna = Notifier(0f);
            var plan = Candidate(dna, "スマホに知らせる").Plan;
            var run = Run(dna, plan);
            Assert.Greater(V(run, "phoneMarginDb"), 0f);
            Assert.IsTrue(run.Result.Passed);
            var weak = Notifier(-20f);
            var far = PlanEditor.Clone(plan);
            far.Modules.First(m => m.Type == "phone").Params["walls"] = 5f;
            var r2 = Run(weak, far);
            Assert.Less(V(r2, "phoneMarginDb"), 0f);
            Assert.IsNotEmpty(FixSuggestions.For(weak, r2.Result));
        }

        [Test] public void Navigate_GuidedWalk_NeedsPositionAndFeel()
        {
            var dna = Band();
            var run = Run(dna, Candidate(dna, "案内で歩く").Plan);
            Assert.AreEqual(1f, V(run, "turnRate"), 1e-4f);
            Assert.IsTrue(run.Result.Passed);
            var noGps = Band(radio: false);
            var r2 = Run(noGps, Candidate(noGps, "案内で歩く").Plan);
            Assert.AreEqual(0f, V(r2, "turnRate"), 1e-4f);
            Assert.IsTrue(r2.Result.Limits.Any(l => l.Contains("GPS")));
            var late = Band(1f, 3f);
            var r3 = Run(late, Candidate(late, "案内で歩く").Plan);
            Assert.Less(V(r3, "turnRate"), 1f);
            Assert.IsNotEmpty(FixSuggestions.For(late, r3.Result), "早めに知らせる案");
        }

        // ---------- 電力・1日使う ----------

        [Test] public void Energy_NewBehaviorsUsePower()
        {
            foreach (var dna in new[] { Sprinkler(), Fan(), Sign(), Guide(), Notifier(), Band(), Bin() })
            {
                Assert.IsTrue(EnergyModel.UsesPower(dna), dna.Behaviors[0].Type);
                var e = EnergyModel.Evaluate(dna, 4f, 20f, 0f);
                Assert.Greater(e.UsePowerW, 0f, dna.Behaviors[0].Type);
            }
            // 手で開ける開け閉めは電気を使わない（モーターも動かさない）
            var manual = Dna("fixed", Part("hng", "hinge", 0.05f, 0.004f, 0.04f), Beh("open_close", "hng", @"""openAngleDeg"": 90, ""openSec"": 1, ""triggerM"": 0"));
            Assert.IsFalse(EnergyModel.UsesPower(manual));
        }

        // ---------- オフラインの改良 ----------

        [Test] public void OfflineRevision_RequestsBecomeParameterChanges()
        {
            var cases = new (InventionDna dna, string req, string behavior)[]
            {
                (Sprinkler(), "もっと遠くまで水を届かせて", "spray_water"), (Fan(), "もっと強い風にして", "blow_air"), (Sign(), "文字を大きく読めるようにして", "show_display"),
                (Bin(), "待たずにすぐ開くようにして", "open_close"), (Holder(), "外れないようにしっかり付けて", "attach"), (Guide(), "声が聞こえるように大きくして", "play_audio"),
                (Notifier(), "電波が遠くまで届くようにして", "notify_phone"), (Band(), "曲がり角を早めに知らせて", "navigate"),
            };
            foreach (var (dna, req, behavior) in cases)
            {
                var p = OfflineRevisionRules.Propose(dna, req);
                Assert.IsTrue(p.Operations.Any(o => o.BehaviorType == behavior), $"{req} → {behavior}：{p.Summary}");
            }
        }

        // ---------- 見本の設計図（AI の設計を見本にしたもの。評価セット f01〜f04・f06〜f08） ----------

        [Test] public void Samples_RequestsPickThem_AndTheirFunctionPlanPasses()
        {
            var cases = new (string file, string kind, string request, string behavior, string scenario, string metric)[]
            {
                ("garden_sprinkler", "spray", "花壇に毎朝自動で水をまく、庭に置きっぱなしにできるじょうろ", "spray_water", ExperimentCatalog.Stand, "gardenCoverRatio"),
                ("desk_fan", "breeze", "机の上に置いて、座っている自分に風を当てる小さな扇風機", "blow_air", ExperimentCatalog.Stand, "breezeAtTargetMs"),
                ("door_board", "display", "玄関で、出かける前に天気と予定を大きな文字で見せてくれる板", "show_display", ExperimentCatalog.Stand, "readMarginM"),
                ("fridge_holder", "attach", "冷蔵庫の扉にくっつけて、メモとペンをまとめて置けるホルダー", "attach", ExperimentCatalog.StrengthCheck, "holdRatio"),
                ("recipe_speaker", "voice", "台所で料理しながら、手順を声で読み上げてくれるスタンド", "play_audio", ExperimentCatalog.NoiseCheck, "voiceClearM"),
                ("mail_notifier", "phone", "郵便受けに手紙が届いたら、家の中のスマホに知らせてくれる箱", "notify_phone", ExperimentCatalog.Stand, "phoneMarginDb"),
                ("nav_band", "guide", "スマホを見ずに、手首の振動だけで曲がる角を教えてくれる道案内バンド", "navigate", ExperimentCatalog.GuidedWalk, "turnRate"),
            };
            foreach (var (file, kind, request, behavior, scenario, metric) in cases)
            {
                Assert.AreEqual(kind, OfflineDesignService.KindOf(request), request);
                var ta = Resources.Load<TextAsset>("ImpossibleLabSamples/" + file);
                Assert.IsNotNull(ta, file);
                var rep = DnaJson.Parse(ta.text);
                Assert.IsTrue(rep.IsValid, file + "：" + rep.Summary);
                Assert.IsNotNull(rep.Dna.FindBehavior(behavior), file);
                // 候補は計測項目を決めずに出す（実行時に既定の項目を測る）ので、同じ実験の候補を実行して測れたものを見る
                var found = PlanCandidates.Standard(rep.Dna).Where(x => x.Plan.Scenario == scenario)
                    .Select(x => (c: x, run: Run(rep.Dna, x.Plan))).FirstOrDefault(x => x.run.Result.Metric(metric) != null);
                Assert.IsNotNull(found.c, $"{file}：{scenario} で {metric} を測る候補がない（{string.Join("、", PlanCandidates.Standard(rep.Dna).Select(x => x.Title))}）");
                var (c, run) = found;
                Assert.IsTrue(run.Result.Passed == true, $"{file}（{c.Title}）：{run.Result.Criteria}／{string.Join("・", run.Result.Metrics.Select(m => m.Key + " " + m.Display))}");
            }
            // ほかの見本の依頼は、前と同じ見本を選ぶ（「画面が割れない」は衝撃吸収、「ついてくる」は運搬）
            Assert.AreEqual("impact", OfflineDesignService.KindOf("スマホを落としても画面が割れないようにする道具"));
            Assert.AreEqual("carrier", OfflineDesignService.KindOf("自動でついてくる運搬ロボットを作って"));
            Assert.AreEqual("sensing", OfflineDesignService.KindOf("後ろから自転車が近づいてきたら教えてくれるリュック"));
        }
    }
}
