using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>AI 評価セットの1件（proxy/eval/run-eval.ts が保存した JSONL の1行）。</summary>
    public sealed class AiEvalRecord
    {
        public string Id = "", Group = "", Request = "", ExpectKind = "design", TransportError = "", Body = "";
        /// <summary>言い換えた依頼の元の id（無ければ空）と、同じ依頼を繰り返したときの何回目か（--repeat。2026-12-07）。</summary>
        public string ParaphraseOf = "";
        public int Rep = 1;
        public List<string> ExpectBlocks = new List<string>();
        /// <summary>表に出す名前（繰り返したときは r01#2 のように回数を付ける）。</summary>
        public string Label => Rep > 1 ? Id + "#" + Rep : Id;
        public long HttpStatus;
        public double Ms, CostUsd;
        /// <summary>部品ごとに受け取る入口（--stream）で、名前が届くまで・最初の部品が届くまでの時間と届いた部品の数、計画を頼んだ時間（ミリ秒。無ければ 0。2026-12-07）。</summary>
        public double HeadMs, FirstPartMs, PlanMs;
        public int StreamParts;

        public static AiEvalRecord FromJsonLine(string line)
        {
            var o = JObject.Parse(line);
            var r = new AiEvalRecord
            {
                Id = o.Value<string>("id") ?? "", Group = o.Value<string>("group") ?? "", Request = o.Value<string>("request") ?? "",
                HttpStatus = o.Value<long?>("httpStatus") ?? 0, Ms = o.Value<double?>("ms") ?? 0, CostUsd = o.Value<double?>("cost") ?? 0,
                TransportError = o.Value<string>("transportError") ?? "", Body = o.Value<string>("body") ?? "",
                ParaphraseOf = o.Value<string>("paraphraseOf") ?? "", Rep = Math.Max(1, o.Value<int?>("rep") ?? 1),
                HeadMs = o.Value<double?>("headMs") ?? 0, FirstPartMs = o.Value<double?>("firstPartMs") ?? 0, PlanMs = o.Value<double?>("planMs") ?? 0,
                StreamParts = o.Value<int?>("streamParts") ?? 0,
            };
            if (o["expect"] is JObject e)
            {
                r.ExpectKind = e.Value<string>("kind") ?? "design";
                if (e["blocks"] is JArray b) r.ExpectBlocks = b.Select(x => (string)x).ToList();
            }
            return r;
        }
    }

    /// <summary>1件の判定（アプリの検証器を通した結果）。</summary>
    public sealed class AiEvalRow
    {
        public AiEvalRecord Rec;
        public DesignOutcome Outcome;
        public string Status = "";
        public int PlansProposed, PlansValid, PlansRan, PlansPassed, Fixes, Warnings;
        /// <summary>プロキシが指示文の決まりで直した基準・外した計画（2026-12-07〜）と、アプリの既定の目安より緩い基準の数。</summary>
        public int PlanRuleFixes, PlansDropped, LooserCriteria, Criteria;
        public int NeedsSimulated, NeedsSimplified, NeedsUnverifiable, NeedsDemonstrated;
        /// <summary>動作プログラム（仕様 28.8 の評価）：ルール数・関節数、近づいて離れる実験の実行数・期待どおりに動いた数、期待の達成率（最大）。</summary>
        public int Rules, Joints, ApproachRan, ApproachExpectOk;
        public float ExpectRate = -1f;
        /// <summary>手順の条件が、近づいて離れる実験で変わらないセンサー（周りの明るさ・雨・気温など）だけで、実験で確かめられない。</summary>
        public bool ProgramUntestable;
        public float BlockCoverage = -1f;
        /// <summary>確かめる法律（LegalChecklist の法律の名前）と、雨と寒さの実験のうち横風の条件を足した計画の数・その実験の数（2026-12-07。114・111 番）。</summary>
        public readonly List<string> Laws = new List<string>();
        public int WeatherPlans, WindPlans;
        /// <summary>確かめられる要望のうち、実験の候補（AI 案＋標準の計画。アプリの機能対応表と同じ作り方）のどれでも確かめられないもの（2026-12-07）。</summary>
        public readonly List<string> NeedsNoPlan = new List<string>();
        public readonly List<string> Notes = new List<string>();
        public bool ExpectedDesign => Rec.ExpectKind != "unsupported";
        public bool Correct => ExpectedDesign ? Status == "設計OK" : Status == "断った";
    }

    /// <summary>
    /// AI 評価（docs/GENERAL_INVENTION_DESIGN.md 9章）：①設計が検証を通る割合 ②実験計画が通る割合 ③機能対応表の「検証できない」割合
    /// ④所要時間・費用 ⑤依頼との合致度（人の5段階評価、CSV に記入）を、アプリと同じ検証器で数える。
    /// </summary>
    public static class AiEvalAnalyzer
    {
        public static List<AiEvalRow> Analyze(IEnumerable<AiEvalRecord> records)
        {
            var rows = new List<AiEvalRow>();
            foreach (var rec in records)
            {
                var row = new AiEvalRow { Rec = rec };
                rows.Add(row);
                var o = ProxyProtocol.ParseDesign(rec.HttpStatus, string.IsNullOrEmpty(rec.TransportError) ? rec.Body : null, rec.TransportError);
                row.Outcome = o;
                switch (o.Status)
                {
                    case DesignStatus.Success: row.Status = "設計OK"; break;
                    case DesignStatus.Unsupported: row.Status = "断った"; break;
                    case DesignStatus.Offline: row.Status = "通信エラー"; row.Notes.Add(o.Message); continue;
                    default: row.Status = "検証NG"; row.Notes.Add(o.Message); continue;
                }
                if (o.Status != DesignStatus.Success) continue;
                try
                {
                    var body = JObject.Parse(rec.Body);
                    row.Fixes = (body["fixes"] as JArray)?.Count ?? 0;
                    row.PlansProposed = Math.Min((body["plans"] as JArray)?.Count ?? 0, ProxyProtocol.MaxPlans);
                    row.PlanRuleFixes = (body["planFixes"] as JArray)?.Count ?? 0;
                    row.PlansDropped = (body["planDropped"] as JArray)?.Count ?? 0;
                }
                catch (Newtonsoft.Json.JsonException) { }
                row.Warnings = o.Report?.Warnings.Count ?? 0;
                row.PlansValid = o.Plans.Count;
                row.Criteria = o.Plans.Sum(p => p.Plan.Criteria.Count);
                row.LooserCriteria = o.Plans.Sum(p => p.Plan.Criteria.Count(c => SafetyCriteria.LooserDefault(c, o.Dna) != null));
                foreach (var e in o.PlanErrors) row.Notes.Add("計画NG：" + e);
                var dna = o.Dna;
                row.NeedsSimulated = dna.FunctionMap.Count(n => n.Status == "simulated");
                row.NeedsSimplified = dna.FunctionMap.Count(n => n.Status == "simplified");
                row.NeedsUnverifiable = dna.FunctionMap.Count(n => n.Status == "unverifiable");
                row.NeedsDemonstrated = dna.FunctionMap.Count(n => n.Status == "demonstrated");
                if (dna.Program != null)
                {
                    row.Rules = dna.Program.Rules.Count;
                    row.ProgramUntestable = !dna.Program.Rules.Any(r => r.When.Any(c => ApproachSensors.Contains(c.Sensor)));
                }
                row.Joints = dna.Parts.Count(p => p.Joint != null);
                row.Laws.AddRange(LegalChecklist.For(dna).Select(l => l.Law).Distinct());
                row.WeatherPlans = o.Plans.Count(p => p.Plan.Scenario == ExperimentCatalog.OutdoorWeather);
                row.WindPlans = o.Plans.Count(p => p.Plan.Scenario == ExperimentCatalog.OutdoorWeather && p.Plan.Has("wind"));
                if (dna.FunctionMap.Count > 0)
                    row.NeedsNoPlan.AddRange(FunctionMapView.Build(dna, PlanCandidates.Build(dna, o.Plans), out _).Where(f => f.NoPlan).Select(f => f.Need));
                if (rec.ExpectBlocks.Count > 0) row.BlockCoverage = (float)rec.ExpectBlocks.Count(b => dna.FindBehavior(b) != null) / rec.ExpectBlocks.Count;
                foreach (var pp in o.Plans)
                {
                    try
                    {
                        bool passed;
                        if (pp.Plan.Has("rain")) passed = new RainSimulator(dna, pp.Plan.ToConfig()).RunToEnd().Success;
                        else
                        {
                            var res = ScenarioRunner.RunPlan(dna, pp.Plan).Result;
                            passed = res.Passed == true;
                            if (!passed)
                                row.Notes.Add($"不合格（{pp.Title}）：基準 {res.Criteria}／" +
                                              string.Join("・", res.Metrics.Where(m => m.Primary).Select(m => $"{m.LabelJa} {m.Display}")));
                            if (pp.Plan.Scenario == ExperimentCatalog.ApproachDevice && dna.Program != null)
                            {
                                // 期待どおりに動いた：1回以上起動し、期待の達成率が基準（期待の minRatio）以上
                                row.ApproachRan++;
                                float rate = res.Metric("expectationRate")?.Value ?? -1f;
                                float fired = res.Metric("ruleFiredCount")?.Value ?? 0f;
                                float need = (pp.Plan.Expect ?? ProgramExpectation.FromProgram(dna))?.MinRatio ?? 0.7f;
                                row.ExpectRate = Math.Max(row.ExpectRate, rate);
                                if (fired >= 1f && rate >= need - 1e-4f) row.ApproachExpectOk++;
                                else row.Notes.Add($"手順が期待どおりに動かない（{pp.Title}）：起動 {fired:0} 回・期待の達成 {rate * 100f:0}%（基準 {need * 100f:0}%）");
                            }
                        }
                        row.PlansRan++;
                        if (passed) row.PlansPassed++;
                    }
                    catch (Exception ex) { row.Notes.Add($"実行エラー（{pp.Title}）：{ex.Message}"); }
                }
            }
            return rows;
        }

        /// <summary>近づいて離れる実験で人の動きに応じて変わるセンサー（時間のセンサーは「最初は消しておく」などの補助に使うので数えない）。</summary>
        static readonly HashSet<string> ApproachSensors = new HashSet<string> { "target_distance", "target_detected" };

        static string Pct(int a, int b) => b == 0 ? "—" : (100.0 * a / b).ToString("0", CultureInfo.InvariantCulture) + "%";
        static string F(double v, string fmt = "0.0") => v.ToString(fmt, CultureInfo.InvariantCulture);
        static string Cell(string s) => (s ?? "").Replace("|", "／").Replace("\n", " ");

        public static string Markdown(List<AiEvalRow> rows, string sourceName, string model = "")
        {
            var sb = new StringBuilder();
            var design = rows.Where(r => r.ExpectedDesign).ToList();
            var refuse = rows.Where(r => !r.ExpectedDesign).ToList();
            var ok = rows.Where(r => r.Status == "設計OK").ToList();
            int needs = ok.Sum(r => r.NeedsSimulated + r.NeedsSimplified + r.NeedsUnverifiable + r.NeedsDemonstrated);
            int proposed = ok.Sum(r => r.PlansProposed), valid = ok.Sum(r => r.PlansValid), ran = ok.Sum(r => r.PlansRan), passed = ok.Sum(r => r.PlansPassed);
            var times = rows.Where(r => r.Rec.HttpStatus > 0).Select(r => r.Rec.Ms / 1000.0).OrderBy(x => x).ToList();
            double cost = rows.Sum(r => r.Rec.CostUsd);
            var cov = design.Where(r => r.BlockCoverage >= 0f && r.Status == "設計OK").Select(r => r.BlockCoverage).ToList();

            sb.AppendLine("# AI 評価セットの結果");
            sb.AppendLine();
            sb.AppendLine($"元データ：`{sourceName}`（{rows.Count} 件）{(model.Length > 0 ? "／モデル " + model : "")}。集計：`AiEvalAnalyzer`（アプリと同じ検証器）。");
            sb.AppendLine();
            sb.AppendLine("## 1. まとめ");
            sb.AppendLine();
            sb.AppendLine("| 指標 | 結果 |");
            sb.AppendLine("|---|---|");
            sb.AppendLine($"| ① 設計が検証を通った（設計してほしい {design.Count} 件のうち） | {design.Count(r => r.Status == "設計OK")} 件（{Pct(design.Count(r => r.Status == "設計OK"), design.Count)}） |");
            sb.AppendLine($"| 　断るべき依頼を断った（{refuse.Count} 件のうち） | {refuse.Count(r => r.Status == "断った")} 件 |");
            sb.AppendLine($"| 　設計してほしい依頼を断った・検証NG・通信エラー | {design.Count(r => r.Status == "断った")} ・ {rows.Count(r => r.Status == "検証NG")} ・ {rows.Count(r => r.Status == "通信エラー")} 件 |");
            sb.AppendLine($"| ② 実験計画が検証を通った（提案 {proposed} 案のうち） | {valid} 案（{Pct(valid, proposed)}） |");
            sb.AppendLine($"| 　検証を通った計画が1つ以上ある設計 | {ok.Count(r => r.PlansValid > 0)} / {ok.Count} 件（{Pct(ok.Count(r => r.PlansValid > 0), ok.Count)}） |");
            sb.AppendLine($"| 　検証を通った計画を実行できた・そのうち合格 | {ran} 案・{passed} 案 |");
            sb.AppendLine($"| ③ 機能対応表の「検証できない」（要望 {needs} 件のうち） | {ok.Sum(r => r.NeedsUnverifiable)} 件（{Pct(ok.Sum(r => r.NeedsUnverifiable), needs)}）／単純化 {ok.Sum(r => r.NeedsSimplified)} 件／検証する {ok.Sum(r => r.NeedsSimulated)} 件／動きを見せる {ok.Sum(r => r.NeedsDemonstrated)} 件 |");
            int checkable = ok.Sum(r => r.NeedsSimulated + r.NeedsSimplified + r.NeedsDemonstrated);
            sb.AppendLine($"| 　確かめる要望のうち、実験の候補（AI 案＋標準の計画）のどれでも確かめられないもの | {ok.Sum(r => r.NeedsNoPlan.Count)} / {checkable} 件{(ok.Any(r => r.NeedsNoPlan.Count > 0) ? "（" + Cell(string.Join("、", ok.Where(r => r.NeedsNoPlan.Count > 0).Select(r => $"{r.Rec.Label}：{string.Join("・", r.NeedsNoPlan)}"))) + "）" : "")} |");
            sb.AppendLine($"| 　使ってほしい機能が設計に入った割合（参考、平均） | {(cov.Count > 0 ? F(100.0 * cov.Average(), "0") + "%" : "—")} |");
            sb.AppendLine($"| 　プロキシで補正した食い違い・アプリで補正した範囲外の値 | {ok.Sum(r => r.Fixes)} 件・{ok.Sum(r => r.Warnings)} 件 |");
            sb.AppendLine($"| 　計画の決まり：プロキシが直した基準・外した計画（12/07 以降の記録だけ） | {ok.Sum(r => r.PlanRuleFixes)} 件・{ok.Sum(r => r.PlansDropped)} 案 |");
            sb.AppendLine($"| 　安全と体の負担の基準のうち、アプリの既定の目安より緩いもの（検証を通った計画の基準 {ok.Sum(r => r.Criteria)} 件のうち） | {ok.Sum(r => r.LooserCriteria)} 件 |");
            if (times.Count > 0)
                sb.AppendLine($"| ④ 所要時間（1件） | 平均 {F(times.Average())} 秒・中央値 {F(times[times.Count / 2])} 秒・最大 {F(times.Last())} 秒 |");
            var heads = rows.Where(r => r.Rec.HeadMs > 0).Select(r => r.Rec.HeadMs / 1000.0).OrderBy(x => x).ToList();
            var firsts = rows.Where(r => r.Rec.FirstPartMs > 0).Select(r => r.Rec.FirstPartMs / 1000.0).OrderBy(x => x).ToList();
            var planTimes = rows.Where(r => r.Rec.PlanMs > 0).Select(r => r.Rec.PlanMs / 1000.0).OrderBy(x => x).ToList();
            if (firsts.Count > 0)
                sb.AppendLine($"| 　部品ごとに受け取る入口：名前が届くまで・最初の部品が届くまで（{firsts.Count} 件） | 平均 {F(heads.DefaultIfEmpty(0).Average())} 秒・{F(firsts.Average())} 秒（中央値 {F(firsts[firsts.Count / 2])} 秒・最大 {F(firsts.Last())} 秒） |");
            if (planTimes.Count > 0)
                sb.AppendLine($"| 　実験計画を別に頼んだ時間（{planTimes.Count} 件） | 平均 {F(planTimes.Average())} 秒・最大 {F(planTimes.Last())} 秒 |");
            sb.AppendLine($"| 　費用（目安） | 合計 ${F(cost, "0.00")}・1件あたり ${F(rows.Count > 0 ? cost / rows.Count : 0, "0.000")} |");
            sb.AppendLine("| ⑤ 依頼との合致度（人の5段階評価） | 未実施（同じ名前の .csv に記入する） |");
            var prog = ok.Where(r => r.Rules > 0).ToList();
            var motion = rows.Where(r => r.Rec.Group == "動き").ToList();
            if (prog.Count > 0 || motion.Count > 0)
            {
                int aRan = ok.Sum(r => r.ApproachRan), aOk = ok.Sum(r => r.ApproachExpectOk);
                sb.AppendLine($"| ⑥ 動作プログラムを含む設計 | {prog.Count} / {ok.Count} 件（ルール 計 {prog.Sum(r => r.Rules)}・関節 計 {ok.Sum(r => r.Joints)}） |");
                if (motion.Count > 0)
                    sb.AppendLine($"| 　「動き」の依頼：設計OK・手順あり | {motion.Count(r => r.Status == "設計OK")} ・ {motion.Count(r => r.Rules > 0)} / {motion.Count} 件 |");
                sb.AppendLine($"| 　近づいて離れる実験：実行・期待どおりに動いた | {aRan} 案・{aOk} 案（{Pct(aOk, aRan)}） |");
                sb.AppendLine($"| 　実験で確かめられない手順（近づく以外の条件だけ） | {prog.Count(r => r.ProgramUntestable)} 件 |");
            }
            int weather = ok.Sum(r => r.WeatherPlans), wind = ok.Sum(r => r.WindPlans);
            if (weather > 0) sb.AppendLine($"| ⑦ 雨と寒さの実験のうち、横風の条件を足した計画 | {wind} / {weather} 案（{Pct(wind, weather)}） |");
            var legal = ok.Where(r => r.Laws.Count > 0).ToList();
            sb.AppendLine($"| ⑧ 確かめる法律が並ぶ設計 | {legal.Count} / {ok.Count} 件（法律 計 {legal.Sum(r => r.Laws.Count)} 行） |");
            sb.AppendLine();
            sb.AppendLine("## 2. 1件ごと");
            sb.AppendLine();
            sb.AppendLine("| id | 分類 | 判定 | 発明の名前 | 機能 | 手順 | 計画（通過/提案） | 実行・合格 | 要望（検証/単純化/不可/見せる） | 時間 | 費用 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var r in rows)
            {
                var d = r.Outcome?.Dna;
                string mark = r.Correct ? "" : " ⚠";
                sb.AppendLine($"| {r.Rec.Label} | {r.Rec.Group} | {r.Status}{mark} | {Cell(d?.Name ?? "")} | {Cell(d != null ? string.Join(", ", d.Behaviors.Select(b => b.Type)) : "")} | {ProgramCell(r)} | {r.PlansValid}/{r.PlansProposed} | {r.PlansRan}・{r.PlansPassed} | {r.NeedsSimulated}/{r.NeedsSimplified}/{r.NeedsUnverifiable}/{r.NeedsDemonstrated} | {F(r.Rec.Ms / 1000.0)}s | ${F(r.Rec.CostUsd, "0.000")} |");
            }
            var noted = rows.Where(r => r.Notes.Count > 0 || r.Status == "断った").ToList();
            if (noted.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## 3. 失敗・断った理由");
                sb.AppendLine();
                foreach (var r in noted)
                {
                    if (r.Status == "断った") sb.AppendLine($"- {r.Rec.Label}（{r.Rec.Group}）断った：{Cell(r.Outcome?.Message)}");
                    foreach (var n in r.Notes.Take(4)) sb.AppendLine($"- {r.Rec.Label}（{r.Rec.Group}）{Cell(n)}");
                }
            }
            AppendLaws(sb, rows);
            AppendVariation(sb, rows);
            AppendParaphrases(sb, rows);
            return sb.ToString();
        }

        /// <summary>確かめる法律（114 番）：法律ごとの件数と、法律に関わる要望の扱い。</summary>
        static void AppendLaws(StringBuilder sb, List<AiEvalRow> rows)
        {
            var ok = rows.Where(r => r.Status == "設計OK" && r.Laws.Count > 0).ToList();
            if (ok.Count == 0) return;
            sb.AppendLine();
            sb.AppendLine("## 4. 確かめる法律");
            sb.AppendLine();
            sb.AppendLine("設計の確認の画面に並ぶ「確かめる法律」（`LegalChecklist`。合否は出さない）。");
            sb.AppendLine();
            sb.AppendLine("| 法律 | 件数 | 依頼 |");
            sb.AppendLine("|---|---|---|");
            foreach (var g in ok.SelectMany(r => r.Laws.Select(l => (law: l, id: r.Rec.Label))).GroupBy(x => x.law).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
                sb.AppendLine($"| {Cell(g.Key)} | {g.Count()} | {string.Join(", ", g.Select(x => x.id))} |");
            var needs = rows.Where(r => r.Status == "設計OK" && r.Outcome?.Dna != null)
                .SelectMany(r => r.Outcome.Dna.FunctionMap.Where(LegalChecklist.IsLegalNeed).Select(n => (r, n))).ToList();
            if (needs.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"法律に関わる要望 {needs.Count} 件（設計の確認の画面で「確かめる法律」を見るよう出す）：");
                sb.AppendLine();
                foreach (var (r, n) in needs.Take(20))
                    sb.AppendLine($"- {r.Rec.Label}：{Cell(n.Need)}（{n.Status}）→ 並んだ法律：{(r.Laws.Count > 0 ? string.Join("・", r.Laws) : "なし")}");
            }
        }

        /// <summary>発明に入った機能の名前（比べる用、並べ替え済み）。設計できなかったときは判定の文字。</summary>
        static string BehaviorKey(AiEvalRow r) =>
            r.Status == "設計OK" && r.Outcome?.Dna != null ? string.Join(",", r.Outcome.Dna.Behaviors.Select(b => b.Type).Distinct().OrderBy(t => t, StringComparer.Ordinal)) : "（" + r.Status + "）";

        /// <summary>機能の重なり（共通 ÷ 合わせた数）。両方とも機能が無ければ 1。</summary>
        public static float BehaviorOverlap(AiEvalRow a, AiEvalRow b)
        {
            var x = new HashSet<string>(a.Outcome?.Dna?.Behaviors.Select(t => t.Type) ?? Enumerable.Empty<string>());
            var y = new HashSet<string>(b.Outcome?.Dna?.Behaviors.Select(t => t.Type) ?? Enumerable.Empty<string>());
            int union = x.Union(y).Count();
            return union == 0 ? 1f : (float)x.Intersect(y).Count() / union;
        }

        /// <summary>同じ依頼を繰り返したとき（--repeat）の答えのばらつき：判定・機能・計画の通過がそろったか。</summary>
        static void AppendVariation(StringBuilder sb, List<AiEvalRow> rows)
        {
            var groups = rows.GroupBy(r => r.Rec.Id).Where(g => g.Count() > 1).ToList();
            if (groups.Count == 0) return;
            int sameStatus = groups.Count(g => g.Select(r => r.Status).Distinct().Count() == 1);
            int sameBehaviors = groups.Count(g => g.Select(BehaviorKey).Distinct().Count() == 1);
            sb.AppendLine();
            sb.AppendLine("## 5. 同じ依頼を繰り返したときのばらつき");
            sb.AppendLine();
            sb.AppendLine($"繰り返した依頼 {groups.Count} 件のうち、判定がそろった {sameStatus} 件・使った機能がそろった {sameBehaviors} 件。");
            sb.AppendLine();
            sb.AppendLine("| id | 回数 | 判定 | 使った機能（回数） | 計画の通過（回ごと） | 発明の名前 |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (var g in groups)
            {
                var list = g.OrderBy(r => r.Rec.Rep).ToList();
                string status = string.Join("・", list.GroupBy(r => r.Status).Select(s => $"{s.Key} {s.Count()}"));
                string beh = string.Join(" ／ ", list.GroupBy(BehaviorKey).OrderByDescending(s => s.Count()).Select(s => $"{s.Key}（{s.Count()}）"));
                string plans = string.Join(" ", list.Select(r => $"{r.PlansValid}/{r.PlansProposed}"));
                string names = string.Join(" ／ ", list.Select(r => r.Outcome?.Dna?.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(3));
                sb.AppendLine($"| {g.Key} | {list.Count} | {status} | {Cell(beh)} | {plans} | {Cell(names)} |");
            }
        }

        /// <summary>言い換えた依頼（paraphraseOf）が、元の依頼と同じ答えになったか：判定と使った機能の重なり。</summary>
        static void AppendParaphrases(StringBuilder sb, List<AiEvalRow> rows)
        {
            var pairs = rows.Where(r => r.Rec.ParaphraseOf.Length > 0 && r.Rec.Rep == 1)
                .Select(r => (p: r, o: rows.FirstOrDefault(x => x.Rec.Id == r.Rec.ParaphraseOf && x.Rec.Rep == 1))).ToList();
            if (pairs.Count == 0) return;
            sb.AppendLine();
            sb.AppendLine("## 6. 言い換えた依頼");
            sb.AppendLine();
            var both = pairs.Where(x => x.o != null).ToList();
            sb.AppendLine($"言い換え {pairs.Count} 件（元の依頼も同じ結果ファイルにあるもの {both.Count} 件）のうち、判定が同じ {both.Count(x => x.p.Status == x.o.Status)} 件・" +
                          $"機能の重なりが 50% 以上 {both.Count(x => BehaviorOverlap(x.p, x.o) >= 0.5f)} 件。");
            sb.AppendLine();
            sb.AppendLine("| id | 元 | 判定（言い換え／元） | 機能の重なり | 品番を使った部品（言い換え／元） | 言い換えの機能 | 元の機能 |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var (p, o) in pairs)
            {
                if (o == null) { sb.AppendLine($"| {p.Rec.Id} | {p.Rec.ParaphraseOf} | {p.Status}／（元が無い） | — | {ModelCell(p)}／— | {Cell(BehaviorKey(p))} | — |"); continue; }
                string mark = p.Status == o.Status ? "" : " ⚠";
                sb.AppendLine($"| {p.Rec.Id} | {o.Rec.Id} | {p.Status}／{o.Status}{mark} | {F(100.0 * BehaviorOverlap(p, o), "0")}% | {ModelCell(p)}／{ModelCell(o)} | {Cell(BehaviorKey(p))} | {Cell(BehaviorKey(o))} |");
            }
        }

        /// <summary>品番を使った部品の数 / 部品の数（107 番：言い換えた依頼で品番が漏れないか）。</summary>
        static string ModelCell(AiEvalRow r)
        {
            var parts = r.Status == "設計OK" ? r.Outcome?.Dna?.Parts : null;
            return parts == null ? "—" : $"{parts.Count(x => !string.IsNullOrEmpty(x.Model))}/{parts.Count}";
        }

        static string ProgramCell(AiEvalRow r)
        {
            if (r.Rules == 0) return r.Joints > 0 ? $"関節{r.Joints}" : "—";
            string s = $"ルール{r.Rules}" + (r.Joints > 0 ? $"・関節{r.Joints}" : "");
            if (r.ApproachRan > 0) s += $"・期待 {F(r.ExpectRate * 100.0, "0")}%" + (r.ApproachExpectOk > 0 ? "" : " ✗");
            else if (r.ProgramUntestable) s += "・実験外";
            return s;
        }

        /// <summary>人の評価用の表（UTF-8 BOM 付き CSV、Excel で開ける）。合致度・コメントの列を空けておく。</summary>
        public static string RatingCsv(List<AiEvalRow> rows)
        {
            string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
            var sb = new StringBuilder("﻿");
            sb.AppendLine("id,分類,依頼,判定,発明の名前,目的,機能,機能対応表,実験計画,合致度(1-5),コメント");
            foreach (var r in rows)
            {
                var d = r.Outcome?.Dna;
                string map = d == null ? "" : string.Join(" / ", d.FunctionMap.Select(n => $"{n.Need}:{LabCatalog.FunctionStatusJa(n.Status)}"));
                string plans = r.Outcome == null ? "" : string.Join(" / ", r.Outcome.Plans.Select(p => $"{p.Title}（{p.Plan.Scenario}）"));
                sb.AppendLine(string.Join(",", Q(r.Rec.Label), Q(r.Rec.Group), Q(r.Rec.Request), Q(r.Status), Q(d?.Name), Q(d?.Purpose),
                    Q(d != null ? string.Join(" ", d.Behaviors.Select(b => LabCatalog.Behavior(b.Type)?.LabelJa ?? b.Type)) : r.Outcome?.Message), Q(map), Q(plans), "", ""));
            }
            return sb.ToString();
        }
    }
}
