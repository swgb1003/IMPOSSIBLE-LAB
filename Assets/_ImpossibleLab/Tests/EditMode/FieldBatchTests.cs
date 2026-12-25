using System;
using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// 分野の部品 110 種類・機能 22・実験 15（2026-12-25、docs/parts_200_plan.md・docs/blocks.md 18章）。
    /// 表の登録、式の手計算、見本 15 件の候補・合格、弱くしたときの改良の案、電力、オフラインの改良を確かめる。
    /// </summary>
    public class FieldBatchTests
    {
        /// <summary>見本：ファイル・種類・依頼・実験・主な計測。</summary>
        static readonly (string file, string kind, string request, string scenario, string metric)[] Samples =
        {
            ("windup_box", "wind_up", "電池を使わない、ぜんまいで鳴る宝石箱がほしい", FieldCatalog.RepeatMotion, "springRunSec"),
            ("back_assist", "body_assist", "荷物を持ち上げるときの、腰の負担を減らすベルト", FieldCatalog.BodyMove, "lowBackLoadRatio"),
            ("pond_boat", "boat", "池のごみのようすを見て回る小さなボート", FieldCatalog.WaterSurface, "buoyancyRatio"),
            ("water_cleaner", "water_filter", "くんできたにごった水をきれいにする道具", FieldCatalog.WaterClean, "clearTurbidity"),
            ("cargo_chute", "parachute", "高い所から荷物をそっと降ろすパラシュート", FieldCatalog.AirDescent, "landingSpeedMps"),
            ("camp_windmill", "windmill", "キャンプ場の風で電気を作って灯りをつける風車", FieldCatalog.WindSite, "siteSupplyRatio"),
            ("porridge_pot", "cooking", "焦がさずに自動でかき混ぜてくれるおかゆの鍋", FieldCatalog.CookFood, "cookMinutes"),
            ("reading_lens", "magnifier", "新聞の小さな文字が読める、明るい拡大鏡", FieldCatalog.ReadText, "readRatio"),
            ("safe_motor_bench", "circuit", "ショートしても安全な、工作用のモーターの台", FieldCatalog.ElectricCheck, "currentMargin"),
            ("pill_box", "medicine", "毎日の薬をまちがえずに取り出せる箱", FieldCatalog.PutTake, "takeSec"),
            ("bath_rail", "handrail", "お風呂に置くだけで使える手すり", FieldCatalog.SlipLean, "leanMargin"),
            ("quiet_ears", "quiet", "大きな音が苦手な子どものための耳当て", FieldCatalog.SoundBlock, "insideDb"),
            ("camp_laundry", "laundry", "キャンプで使える、少ない水の洗濯の道具", FieldCatalog.WashDry, "dirtRemovedPct"),
            ("veranda_garden", "away", "旅行のあいだも野菜が枯れないプランター", FieldCatalog.AwayCare, "waterDaysRatio"),
            ("big_key_piano", "music", "指が動かしにくい人でも弾ける大きな鍵盤の楽器", FieldCatalog.PlaySound, "pitchErrorCent"),
        };

        static InventionDna Load(string file)
        {
            var ta = Resources.Load<TextAsset>("ImpossibleLabSamples/" + file);
            Assert.IsNotNull(ta, file);
            var rep = DnaJson.Parse(ta.text);
            Assert.IsTrue(rep.IsValid, file + "：" + rep.Summary);
            return rep.Dna;
        }

        static CourseRun Run(InventionDna dna, ExperimentPlan p)
        {
            var errors = new List<string>();
            ExperimentPlanJson.Validate(p, dna, errors);
            Assert.IsEmpty(errors, string.Join(" / ", errors));
            return ScenarioRunner.RunPlan(dna, PlanEditor.Clone(p));
        }

        static ExperimentPlan Candidate(InventionDna dna, string scenario) => PlanCandidates.Build(dna, null).FirstOrDefault(x => x.Plan.Scenario == scenario)?.Plan;
        static string All(CourseRun run) => run.Result.Criteria + " | " + string.Join(" ", run.Result.Metrics.Select(m => m.Key + "=" + m.Display)) + " | " + string.Join(" / ", run.Result.Limits);

        // ---------- カタログ ----------

        [Test] public void Catalog_FieldTablesAreConsistent()
        {
            var bad = new List<string>();
            Assert.AreEqual(201, LabCatalog.PartTypes.Length);
            Assert.AreEqual(15, FieldCatalog.Ids.Length);
            Assert.AreEqual(22, FieldCatalog.Behaviors.Length);
            Assert.AreEqual(33, ExperimentCatalog.Scenarios.Length);
            if (LabCatalog.PartTypes.Select(p => p.Type).Distinct().Count() != LabCatalog.PartTypes.Length) bad.Add("部品の種類が重なっている");
            if (LabCatalog.Behaviors.Select(p => p.Type).Distinct().Count() != LabCatalog.Behaviors.Length) bad.Add("機能が重なっている");
            foreach (var d in ExperimentCatalog.Metrics.GroupBy(m => m.Key).Where(g => g.Count() > 1)) bad.Add("計測が重なっている " + d.Key);
            foreach (var b in FieldCatalog.Behaviors)
            {
                if (!b.ExposeToAi) bad.Add(b.Type + " が AI に渡らない");
                foreach (var t in b.AllowedTargetTypes) if (LabCatalog.Part(t) == null) bad.Add($"{b.Type} の対象 {t} が無い");
                foreach (var p in b.Parameters) if (p.Default < p.Min || p.Default > p.Max) bad.Add($"{b.Type}.{p.Key} の既定が範囲の外");
                if (!ExperimentCatalog.Metrics.Any(m => m.AnyBlocks.Contains(b.Type) || m.UsesBlocks.Contains(b.Type))) bad.Add(b.Type + " を測る計測が無い");
            }
            foreach (var s in FieldCatalog.Scenarios)
            {
                foreach (var m in s.AllowedModules) if (ExperimentCatalog.Module(m) == null) bad.Add($"{s.Id} の条件 {m} が無い");
                if (!FieldCatalog.Criteria.Any(c => ExperimentCatalog.Metric(c.Metric).Scenarios.Contains(s.Id))) bad.Add(s.Id + " に合格の目安が無い");
            }
            foreach (var m in FieldCatalog.Modules) foreach (var p in m.Params) if (p.Default < p.Min || p.Default > p.Max) bad.Add($"{m.Id}.{p.Key} の既定が範囲の外");
            foreach (var m in FieldCatalog.Metrics.Where(x => x.Needs != null))
                foreach (var t in m.Needs.Substring(6).Split(',')) if (LabCatalog.Part(t) == null) bad.Add($"{m.Key} の部品 {t} が無い");
            // 新しい品番：形と大きさの範囲、3 つ以上
            foreach (var t in LabCatalog.PartTypes.Skip(91))
            {
                if (PartModels.OfType(t.Type).Count() < 3) bad.Add(t.Type + " の品番が 3 つより少ない");
                foreach (var m in PartModels.OfType(t.Type))
                {
                    if (Mathf.Min(m.Size.x, Mathf.Min(m.Size.y, m.Size.z)) < t.MinScale - 1e-6f || Mathf.Max(m.Size.x, Mathf.Max(m.Size.y, m.Size.z)) > t.MaxScale + 1e-6f) bad.Add($"{m.Id} の大きさ {m.Size} が {t.MinScale}〜{t.MaxScale} の外");
                    if (LabCatalog.Shape(m.Shape) == null) bad.Add($"{m.Id} の形 {m.Shape} が無い");
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        // ---------- 式（手計算） ----------

        [Test] public void Models_MatchHandCalculation()
        {
            // 1 日 10 回・3 年 ＝ 10950 回。30000 ÷ 10950 = 2.74
            Assert.AreEqual(30000f / 10950f, RepeatModel.LifeRatio(30000f, 10f, 3f), 1e-3f);
            // 6 J を 18 回中 9 回巻く → 1/4。1.5 J × 0.6 ÷ 0.05 W = 18 秒
            Assert.AreEqual(18f, RepeatModel.SpringRunSec(6f, 9f, 18f, 0.05f), 0.01f);
            // 端まで 20 cm が 3 秒で閉まる：0.314 ÷ 3。ダンパー無し √(3 × 9.81 × 0.2) = 2.43
            Assert.AreEqual(Mathf.PI * 0.1f / 3f, RepeatModel.SlamMps(0.2f, 3f, true), 1e-4f);
            Assert.AreEqual(2.426f, RepeatModel.SlamMps(0.2f, 3f, false), 0.01f);
            // 体重 65・荷物 20 kg：腰を曲げる力 9.81 × (32.5 × 0.2 ＋ 20 × 0.4) = 142 N·m。350 N × 12 cm = 42 N·m を助ける
            var b = BackModel.Evaluate(65f, 20f, 350f, 0.35f);
            Assert.AreEqual(142.2f, b.MomentNm, 0.5f);
            Assert.AreEqual(42f, b.AssistNm, 0.01f);
            Assert.AreEqual((b.MomentNm - 42f) / 0.055f + 52.5f * RealityModel.Gravity * 0.7071f, b.CompressionN, 0.5f);
            // 10 L の浮きで 5 kg：余裕 2。押す力 8 N・抵抗 0.5・断面 0.01 m² → √(16 ÷ 5) = 1.79 m/s、上限 1 m/s、流れ 0.2 で 20 m → 25 秒
            var w = BoatModel.Evaluate(10f, 5f, 0.4f, 0.5f, 0.1f, 8f, 1f, 20f, 0.2f, 0.05f, 0f, 0f);
            Assert.AreEqual(2f, w.BuoyancyRatio, 1e-3f);
            Assert.AreEqual(0.01f, w.DragAreaM2, 1e-5f);
            Assert.AreEqual(25f, w.CourseSec, 0.01f);
            Assert.AreEqual(Mathf.Atan2(0.2f, 0.1f) * Mathf.Rad2Deg, w.CapsizeDeg, 0.01f);
            // 流れが 2 倍だと、取れる割合は半分：10 度 → 10 × (1 − 0.4) = 6 度
            Assert.AreEqual(6f, ClearModel.Evaluate(80f, 1f, 900f, 2f, 10f, 10f).TurbidityAfter, 1e-3f);
            // 0.5 kg・0.64 m²：√(2 × 0.5 × 9.81 ÷ (1.2 × 1.3 × 0.64)) = 3.13 m/s
            var d = DescentModel.Evaluate(0.64f, 0.5f, 10f, 2f, false, 0.02f);
            Assert.AreEqual(3.135f, d.TerminalMps, 0.01f);
            Assert.AreEqual(d.TerminalMps, d.LandingMps, 0.01f);
            Assert.AreEqual(d.LandingMps * d.LandingMps / (2f * RealityModel.Gravity * 0.02f), d.LandingG, 0.01f);
            // 0.283 m²・5 m/s・効率 0.28：0.5 × 1.2 × 0.283 × 125 × 0.28 = 5.94 W
            Assert.AreEqual(5.94f, HarvestModel.WindW(0.283f, 5f, 0.28f, 60f, true), 0.01f);
            Assert.AreEqual(5.94f * 0.5f, HarvestModel.WindW(0.283f, 5f, 0.28f, 60f, false), 0.01f);
            // 直径 18 cm・450 W・0.5 kg を 20 → 75 ℃：つり合う温度 20 ＋ 450 ÷ 1.5 = 320 ℃。t = 1850 ÷ 1.5 × ln(300 ÷ 245) = 250 秒
            var c = CookModel.Evaluate(600f, 200f, 0.02545f, 0.5f, 20f, 75f, false, 0f);
            Assert.AreEqual(1850f / 1.5f * Mathf.Log(300f / 245f) / 60f, c.Minutes, 0.01f);
            Assert.IsFalse(CookModel.Evaluate(20f, 200f, 0.02545f, 0.5f, 20f, 75f, false, 0f).Reaches, "20 W では届かない");
            // 視力 1.0・3 mm：らくに読める距離 = 0.003 ÷ (5 分 × 2.5) = 0.825 m
            Assert.AreEqual(0.825f, ReadModel.ReadDistanceM(3f, 1f, 1f, 500f), 0.002f);
            // 500 lm × 0.6 が 0.4 m 先で 300 ÷ (π × 0.16) = 597 lx ＋ 部屋 100
            Assert.AreEqual(697f, ReadModel.PageLux(500f, 0.6f, 0.4f, 100f), 1f);
            // 12 W ÷ 12 V = 1 A。6 A の線は 1 mm²：1 m 往復 0.035 Ω → 0.29%
            var e = CircuitModel.Evaluate(12f, 12f, 1f, 6f);
            Assert.AreEqual(1f, e.Amp, 1e-4f);
            Assert.AreEqual(0.2917f, e.DropPct, 1e-3f);
            Assert.AreEqual(12f / 0.085f, e.ShortA, 0.1f);
            Assert.AreEqual(10f / 3f, CircuitModel.FuseSec(10f, 5f), 1e-3f);
            // 12 個を 4 つに分ける：1.5 ＋ 0.4 × 3 ÷ 2 = 2.1 秒。4 桁を 3 回：0.03%
            Assert.AreEqual(2.1f, StoreModel.TakeSec(12f, 4f), 1e-4f);
            Assert.AreEqual(0.03f, StoreModel.GuessPct(4f), 1e-5f);
            Assert.AreEqual(0.7f / (0.4f + Mathf.Tan(3f * Mathf.Deg2Rad)), SlipModel.Margin(0.7f, true, 3f), 1e-4f);
            // 1 m² 5 kg の板・500 Hz：20 log10(2500) − 47 = 21 dB。すき間 10% だと約 9.6 dB
            Assert.AreEqual(20.96f, HushModel.PanelDb(5f, 500f, 100f), 0.05f);
            Assert.Less(HushModel.PanelDb(5f, 500f, 90f), 10f);
            // 20 分・ドラム・水が足りる：1 − e^(−2.4) = 91%
            Assert.AreEqual(90.9f, LaundryModel.RemovedPct(20f, 1f, 8f, 1f, 3f), 0.1f);
            // 7 L ÷ (2 株 × 100 mL) = 35 日
            Assert.AreEqual(35f, AwayModel.WaterDays(7f, 2f, 100f, 0f), 1e-3f);
            // 440 Hz はちょうどラ。450 Hz は 38.9 セント高い
            Assert.AreEqual(0f, PlayModel.CentError(440f, out var la), 1e-3f);
            Assert.AreEqual("ラ", la);
            Assert.AreEqual(38.9f, PlayModel.CentError(450f, out _), 0.1f);
        }

        // ---------- 見本 15 件 ----------

        [Test] public void Samples_ParseCleanly_AndPassTheirExperiment()
        {
            var bad = new List<string>();
            foreach (var (file, kind, request, scenario, metric) in Samples)
            {
                if (OfflineDesignService.KindOf(request) != kind) bad.Add($"{request} → {OfflineDesignService.KindOf(request)}（{kind} のはず）");
                var rep = DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text);
                if (!rep.IsValid) { bad.Add(file + "：" + rep.Summary); continue; }
                if (rep.Warnings.Count > 0) bad.Add(file + " の警告：" + string.Join(" / ", rep.Warnings));
                var dna = rep.Dna;
                var before = dna.Parts.ToDictionary(p => p.Id, p => p.Position);
                if (LayoutFixer.Apply(dna) > 0)
                    bad.Add(file + " の離れた部品：" + string.Join("、", dna.Parts.Where(p => (before[p.Id] - p.Position).magnitude > 1e-4f).Select(p => $"{p.Id} {before[p.Id]:0.000}→{p.Position:0.000}")));
                var plan = Candidate(dna, scenario);
                if (plan == null) { bad.Add($"{file}：{scenario} の候補が無い（{string.Join("、", PlanCandidates.Build(dna, null).Select(x => x.Title))}）"); continue; }
                var run = Run(dna, plan);
                if (run.Result.Metric(metric) == null) bad.Add($"{file}：{metric} が無い：{All(run)}");
                if (run.Result.Passed != true) bad.Add($"{file} が合格しない：{All(run)}");
                if (run.Result.Assumptions.Count < 2) bad.Add(file + "：前提の説明が無い");
                // 設計の要望に書いた計測は、どれかの標準の実験で実際に測れる
                var measured = new HashSet<string>();
                foreach (var c in PlanCandidates.Build(dna, null))
                    foreach (var mode in new[] { LabModes.Dream, LabModes.Reality })
                    {
                        var p = PlanEditor.Effective(c.Plan, mode, 1, dna);
                        if (p.Has("rain")) continue;
                        foreach (var m in ScenarioRunner.RunPlan(dna, p).Result.Metrics) measured.Add(m.Key);
                    }
                foreach (var k in dna.FunctionMap.SelectMany(n => n.Metrics).Distinct()) if (!measured.Contains(k)) bad.Add($"{file}：要望の計測 {k} を測る候補が無い");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>画面で最初に選ばれる実験が、その発明の主な機能を測る実験になる（パラシュートに「目標まで飛ぶ」を出さない）。</summary>
        [Test] public void Samples_FirstCandidate_MeasuresTheMainFunction()
        {
            var bad = new List<string>();
            foreach (var (file, _, _, scenario, _) in Samples)
            {
                var list = PlanCandidates.Build(Load(file), null);
                if (list[0].Plan.Scenario != scenario) bad.Add($"{file}：最初が {list[0].Title}（{string.Join("、", list.Select(x => x.Title))}）");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.IsFalse(PlanCandidates.Build(Load("cargo_chute"), null).Any(c => c.Plan.Scenario == ExperimentCatalog.FlyToTarget));
        }

        /// <summary>品番の無いプラグと 100 V の電熱プレートは、家のコンセントの 100 V で計算する（アダプターの 12 V で計算すると電流が 8 倍になる）。</summary>
        [Test] public void Electric_PlainPlugWithHotPlate_IsWallPower()
        {
            var pot = Load("porridge_pot");
            var run = Run(pot, Candidate(pot, FieldCatalog.ElectricCheck));
            Assert.That(run.Result.Metric("currentMargin").Value, Is.InRange(2f, 3f), All(run));
            Assert.IsTrue(run.Result.Assumptions.Any(a => a.Contains("コンセント")), All(run));
        }

        /// <summary>パラシュートは自由落下ではなく、開いたまま着く速さで落ちたときのエネルギーを出す。開かない場合を含まないことも書く。</summary>
        [Test] public void SafetyCheck_ParachuteUsesLandingSpeed()
        {
            var dna = Load("cargo_chute");
            float kg = MassModel.TotalKg(dna), area = dna.GetParameter("glide_down", "areaM2", 0f);
            float v2 = 2f * kg * RealityModel.Gravity / (1.2f * BlockCoefficients.V("chuteDrag") * area), h = BodyGeometry.MountHeight("air");
            float want = 0.5f * kg * v2 * (1f - Mathf.Exp(-2f * RealityModel.Gravity * h / v2));
            var run = Run(dna, Candidate(dna, ExperimentCatalog.SafetyCheck));
            Assert.AreEqual(want, run.Result.Metric("fallEnergyJ").Value, want * 0.05f, All(run));
            Assert.IsTrue(run.Result.Assumptions.Any(a => a.Contains("開かずに落ちた場合は含まない")));
        }

        /// <summary>水やりのポンプは足りないときだけ動く。水をまく機能のポンプは、前と同じく動かし続ける。</summary>
        [Test] public void Energy_WateringPumpRunsOnlyWhenNeeded()
        {
            var dna = Load("veranda_garden");
            var pump = dna.Parts.First(p => p.Type == "pump");
            Assert.IsFalse(EnergyModel.PartPower(dna, pump).Value.Continuous);
            var run = Run(dna, Candidate(dna, ExperimentCatalog.DailyUse));
            Assert.AreEqual(true, run.Result.Passed, All(run));
            dna.Behaviors.Add(new BehaviorSpec { Type = "spray_water", TargetPart = pump.Id });
            Assert.IsTrue(EnergyModel.PartPower(dna, pump).Value.Continuous);
        }

        /// <summary>前からある見本の依頼は、前と同じ見本を選ぶ。</summary>
        [Test] public void Samples_OldRequestsStillPickTheOldOnes()
        {
            foreach (var (kind, request) in new[]
            {
                ("protection", "雨と風を自動で防ぎたい。傘を手で持たなくていい道具"), ("spray", "花壇に毎朝自動で水をまく、庭に置きっぱなしにできるじょうろ"), ("dispense", "留守の間も、決まった時間に決まった量のえさを出すペットの給餌機"),
                ("lifting", "腰が痛いおばあちゃんが、重い米袋を台の上に持ち上げられるようにしたい"), ("voice", "台所で料理しながら、手順を声で読み上げてくれるスタンド"), ("generator", "停電のときに、手で回して電気を作れるライト"),
                ("purify", "寝室の花粉やほこりを取ってくれる空気清浄機"), ("mobility", "駅まで空を飛んで行ける靴がほしい"), ("display", "玄関で、出かける前に天気と予定を大きな文字で見せてくれる板"),
            })
                Assert.AreEqual(kind, OfflineDesignService.KindOf(request), request);
        }

        // ---------- 弱くしたとき：不合格になり、改良の案で合格する ----------

        static InventionDna With(string file, Action<InventionDna> change)
        {
            var dna = Load(file);
            change(dna);
            return dna;
        }

        static void Set(InventionDna dna, string behavior, string key, float v) => dna.FindBehavior(behavior).Parameters[key] = v;
        static void Model(InventionDna dna, string part, string model)
        {
            var p = dna.FindPart(part); var m = PartModels.Find(model);
            Assert.IsNotNull(m, model);
            p.Model = m.Id; p.Scale = m.Size;
        }

        [Test] public void WeakDesigns_Fail_AndFixesPass()
        {
            var bad = new List<string>();
            void Case(string name, InventionDna dna, string scenario, string metric, params (string module, string key, float v)[] change)
            {
                var plan = Candidate(dna, scenario);
                if (plan == null) { bad.Add(name + "：候補が無い"); return; }
                foreach (var (m, k, v) in change) plan.Module(m).Params[k] = v;
                var run = Run(dna, plan);
                if (run.Result.Metric(metric) == null) { bad.Add($"{name}：{metric} が無い：{All(run)}"); return; }
                if (run.Result.Passed == true) { bad.Add($"{name}：不合格のはずが合格：{All(run)}"); return; }
                var fixes = FixSuggestions.For(dna, run.Result, 3);
                if (!fixes.Any(f => f.Metric == metric && f.PassesAll)) bad.Add($"{name}：{metric} の直し方が無い：{string.Join(" / ", fixes.Select(f => f.Title + "：" + f.Detail))} ← {All(run)}");
            }
            Case("ぜんまいの寿命", With("windup_box", d => Model(d, "spring", "msp-toy")), FieldCatalog.RepeatMotion, "cycleLifeRatio", ("cycles", "perDay", 20f), ("cycles", "years", 3.5f));
            Case("ぜんまいを少しだけ巻く", With("windup_box", d => Set(d, "spring_drive", "turns", 4f)), FieldCatalog.RepeatMotion, "springRunSec");
            Case("すぐ閉まる", With("windup_box", d => Set(d, "soft_stop", "closeSec", 0.4f)), FieldCatalog.RepeatMotion, "slamSpeedMps");
            Case("助ける力が弱い", With("back_assist", d => Set(d, "assist_motion", "assistForceN", 40f)), FieldCatalog.BodyMove, "assistShare");
            Case("浮きが小さい", With("pond_boat", d => Set(d, "float_on_water", "floatVolumeL", 2.5f)), FieldCatalog.WaterSurface, "buoyancyRatio");
            Case("浮きの間がせまい", With("pond_boat", d => { d.FindPart("float-l").Position.x = -0.051f; d.FindPart("float-r").Position.x = 0.051f; }), FieldCatalog.WaterSurface, "tiltMarginDeg", ("pond", "waveM", 0.4f));
            Case("押す力が弱い", With("pond_boat", d => { Set(d, "propel_water", "thrustN", 0.2f); Set(d, "propel_water", "speedLimit", 0.3f); }), FieldCatalog.WaterSurface, "waterCourseSec");
            Case("水を速く流しすぎる", With("water_cleaner", d => Set(d, "purify_water", "flowLpm", 3f)), FieldCatalog.WaterClean, "clearTurbidity");
            Case("水がゆっくりすぎる", With("water_cleaner", d => Set(d, "purify_water", "flowLpm", 0.2f)), FieldCatalog.WaterClean, "cleanMinutes");
            Case("パラシュートが小さい", With("cargo_chute", d => Set(d, "glide_down", "areaM2", 0.15f)), FieldCatalog.AirDescent, "landingSpeedMps");
            Case("着陸脚が無い", With("cargo_chute", d => { d.Parts.RemoveAll(p => p.Id == "leg"); Set(d, "glide_down", "areaM2", 0.45f); }), FieldCatalog.AirDescent, "landingG");
            Case("風向き板が無い", With("camp_windmill", d => d.Parts.RemoveAll(p => p.Id == "vane")), FieldCatalog.WindSite, "siteSupplyRatio", ("power_site", "useWh", 20f));
            Case("弱火すぎる", With("porridge_pot", d => Set(d, "heat_cook", "powerW", 120f)), FieldCatalog.CookFood, "cookMinutes");
            Case("混ぜない", With("porridge_pot", d => { d.Behaviors.RemoveAll(b => b.Type == "stir"); d.Parts.RemoveAll(p => p.Id == "stirrer"); d.FunctionMap.Clear(); }), FieldCatalog.CookFood, "unevenC");
            Case("倍率が低い", With("reading_lens", d => Set(d, "magnify", "magnify", 1.1f)), FieldCatalog.ReadText, "readRatio");
            Case("まぶしい", With("reading_lens", d => { Set(d, "soften_light", "transmission", 0.6f); d.FindPart("diffuser").Scale = new Vector3(0.18f, 0.006f, 0.12f); }), FieldCatalog.ReadText, "glareRatio");
            Case("電流が多すぎる", With("safe_motor_bench", d => { Model(d, "motor", "mot-dc540"); }), FieldCatalog.ElectricCheck, "currentMargin");
            Case("止まるのが遅い", With("safe_motor_bench", d => Set(d, "protect_circuit", "stopSec", 2f)), FieldCatalog.ElectricCheck, "emergencyStopSec");
            Case("分けていない", With("pill_box", d => Set(d, "store_sort", "slots", 1f)), FieldCatalog.PutTake, "takeSec");
            Case("桁が少ない", With("pill_box", d => Set(d, "lock_access", "digits", 2f)), FieldCatalog.PutTake, "guessPct");
            Case("手すりが弱い", With("bath_rail", d => Set(d, "support_lean", "ratedLoadN", 300f)), FieldCatalog.SlipLean, "leanMargin");
            Case("すべる", With("bath_rail", d => Set(d, "prevent_slip", "friction", 0.35f)), FieldCatalog.SlipLean, "slipMargin");
            Case("耳がすき間だらけ", With("quiet_ears", d => Set(d, "block_sound", "coverPct", 40f)), FieldCatalog.SoundBlock, "insideDb");
            Case("洗う時間が短い", With("camp_laundry", d => Set(d, "wash", "washMin", 5f)), FieldCatalog.WashDry, "dirtRemovedPct");
            Case("風が無い", With("camp_laundry", d => Set(d, "dry", "airSpeed", 0f)), FieldCatalog.WashDry, "dryHours", ("laundry", "humidityPct", 75f));
            Case("水が足りない", With("veranda_garden", d => Set(d, "grow", "waterStoreL", 0.5f)), FieldCatalog.AwayCare, "waterDaysRatio", ("away", "days", 14f), ("away", "plants", 4f));
            Case("音がずれている", With("big_key_piano", d => Set(d, "play_tone", "pitchHz", 452f)), FieldCatalog.PlaySound, "pitchErrorCent");
            Case("音が小さい", With("big_key_piano", d => Set(d, "play_tone", "strikeN", 0.5f)), FieldCatalog.PlaySound, "toneDb", ("play", "listenerM", 5f));
            Case("反応が遅い", With("big_key_piano", d => Set(d, "play_control", "delayMs", 200f)), FieldCatalog.PlaySound, "responseMs");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        // ---------- 部品だけで決まる計測 ----------

        static InventionDna Simple(string mount, string parts, string behaviors = "")
        {
            var r = DnaJson.Parse($@"{{ ""schemaVersion"": 3, ""id"": ""field-{mount}"", ""name"": ""テスト"", ""purpose"": ""テスト"", ""tags"": [""daily""], ""mount"": ""{mount}"",
  ""parts"": [ {parts} ], ""behaviors"": [ {behaviors} ], ""revision"": 1, ""parentRevision"": null }}");
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }

        static string P(string id, string model, float x = 0f, float y = 0f, float z = 0f)
        {
            var m = PartModels.Find(model);
            Assert.IsNotNull(m, model);
            string F(float v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
            return $@"{{ ""id"": ""{id}"", ""type"": ""{m.Type}"", ""model"": ""{model}"", ""position"": [{F(x)}, {F(y)}, {F(z)}], ""scale"": [{F(m.Size.x)}, {F(m.Size.y)}, {F(m.Size.z)}] }}";
        }

        [Test] public void PartOnlyMetrics_AreMeasured()
        {
            var bad = new List<string>();
            void Case(string scenario, string metric, float? expected, InventionDna dna)
            {
                var plan = Candidate(dna, scenario);
                if (plan == null) { bad.Add($"{metric}：{scenario} の候補が無い"); return; }
                var run = Run(dna, plan); var m = run.Result.Metric(metric);
                if (m == null) { bad.Add($"{metric} が無い：{All(run)}"); return; }
                if (expected.HasValue && Mathf.Abs(m.Value - expected.Value) > Mathf.Max(0.02f, Mathf.Abs(expected.Value) * 0.02f)) bad.Add($"{metric} ＝ {m.Value}（{expected} のはず）");
            }
            // 羽根 2 つのうち、1 つだけガードがある
            Case(FieldCatalog.AirDescent, "openBladeCount", 1f, Simple("air", @"{ ""id"": ""t1"", ""type"": ""thruster"", ""position"": [-0.2, 0, 0], ""scale"": [0.15, 0.03, 0.15] }, { ""id"": ""t2"", ""type"": ""thruster"", ""position"": [0.2, 0, 0], ""scale"": [0.15, 0.03, 0.15] }, " + P("g", "pgd-18", -0.2f)));
            Case(FieldCatalog.AirDescent, "tailVolume", null, Simple("air", P("w", "wng-60") + ", " + P("t", "tlf-20", 0f, 0f, -0.35f)));
            Case(FieldCatalog.WindSite, "behindShieldMps", 5f * 0.35f, Simple("ground", P("s", "wsh-table")));
            Case(FieldCatalog.CookFood, "hoodRatio", null, Simple("fixed", P("h", "rhd-60")));
            Case(FieldCatalog.CookFood, "packHours", null, Simple("hand", P("i", "icp-500") + @", { ""id"": ""b"", ""type"": ""container"", ""material"": ""foam"", ""position"": [0, 0.1, 0], ""scale"": [0.25, 0.18, 0.2] }"));
            Case(FieldCatalog.ReadText, "touchChars", null, Simple("hand", P("b", "brl-8")));
            Case(FieldCatalog.ReadText, "mirrorDeg", null, Simple("fixed", P("m", "mir-round")));
            Case(FieldCatalog.ElectricCheck, "linkM", 3000f, Simple("fixed", P("a", "ant-long")));
            Case(FieldCatalog.BodyMove, "shoulderKPa", null, Simple("back", P("a", "shp-wide", -0.1f) + ", " + P("b", "shp-wide", 0.1f)));
            Case(FieldCatalog.SlipLean, "fallForceKN", null, Simple("waist", P("a", "jpd-hip")));
            Case(FieldCatalog.PlaySound, "swingLoadRatio", 80f / 50f, Simple("fixed", P("s", "swg-flat")));
            // 4 kg の猫と犬の首輪：800 N ÷ (4 × 9.81 × 2) = 10.2（首輪が 800 N 以上なら、10 kg の犬とみなす → 4.08）
            Case(FieldCatalog.AwayCare, "petHoldRatio", 800f / (10f * RealityModel.Gravity * 2f), Simple("ground", P("c", "pcl-dog") + ", " + P("w", "pbw-m", 0.2f) + ", " + P("f", "pbw-m", 0.4f)));
            Case(FieldCatalog.WaterSurface, "anchorRatio", null, Simple("ground", P("a", "anc-1")));
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        // ---------- 電力 ----------

        [Test] public void Energy_FieldPartsUsePower()
        {
            foreach (var (file, uses) in new[] { ("windup_box", false), ("back_assist", false), ("water_cleaner", false), ("cargo_chute", false), ("bath_rail", false), ("quiet_ears", false),
                         ("pond_boat", true), ("camp_windmill", true), ("porridge_pot", true), ("reading_lens", true), ("safe_motor_bench", true), ("pill_box", true), ("camp_laundry", true), ("big_key_piano", true) })
                Assert.AreEqual(uses, EnergyModel.UsesPower(Load(file)), file);
            var boat = EnergyModel.Evaluate(Load("pond_boat"), 1f, 100f, 0f);
            Assert.Greater(boat.UsePowerW, 5f, "スクリューが電力を使う");
            Assert.IsTrue(EnergyModel.Evaluate(Load("porridge_pot"), 1f, 50f, 0f).Plugged, "鍋はコンセントで動く");
        }

        // ---------- オフラインの改良 ----------

        [Test] public void OfflineRevision_FieldRequestsBecomeParameterChanges()
        {
            var bad = new List<string>();
            foreach (var (file, req, behavior, sign) in new[]
            {
                ("windup_box", "もっとゆっくり閉まるようにして", "soft_stop", 1f), ("back_assist", "もっと腰が楽になるように助けて", "assist_motion", 1f), ("pond_boat", "流れに負けずに速く進んで", "propel_water", 1f),
                ("water_cleaner", "水のにごりをもっと取って", "purify_water", -1f), ("water_cleaner", "もっと早く通して", "purify_water", 1f), ("cargo_chute", "もっとゆっくり降りるようにして", "glide_down", 1f),
                ("porridge_pot", "もっと早く温めて", "heat_cook", 1f), ("porridge_pot", "焦げないようにして", "heat_cook", -1f), ("reading_lens", "もっと大きく見えるようにして", "magnify", 1f), ("reading_lens", "まぶしくないようにして", "soften_light", -1f),
                ("safe_motor_bench", "危ないときに早く止めて", "protect_circuit", -1f), ("pill_box", "もっと分けて見つけやすくして", "store_sort", 1f), ("bath_rail", "寄りかかってもしっかり支えて", "support_lean", 1f),
                ("quiet_ears", "もっと静かにして", "block_sound", 1f), ("camp_laundry", "汚れをもっと落として", "wash", 1f), ("camp_laundry", "もっと早く乾かして", "dry", 1f), ("veranda_garden", "留守のあいだも枯れないようにして", "grow", 1f),
                ("big_key_piano", "聞こえるように大きな音で鳴らして", "play_tone", 1f), ("big_key_piano", "遅れなくすぐ反応して", "play_control", -1f),
            })
            {
                var dna = Load(file);
                if (behavior == "assist_motion") Set(dna, behavior, "assistForceN", 200f); // 見本は、バンドの能力いっぱいで助けている
                if (behavior == "store_sort") Set(dna, behavior, "slots", 14f);
                var p = OfflineRevisionRules.Propose(dna, req);
                var op = p.Operations.FirstOrDefault(o => o.BehaviorType == behavior);
                if (op == null) { bad.Add($"{file}：{req} → {behavior} が変わらない（{p.Summary}）"); continue; }
                if (Mathf.Sign(op.Value - dna.FindBehavior(behavior).Parameters[op.Parameter]) != sign) bad.Add($"{file}：{req} の向きが逆（{p.Summary}）");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
