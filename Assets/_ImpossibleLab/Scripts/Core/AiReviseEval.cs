using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>改良の評価セットの1件（proxy/eval/revise-requests.json）。</summary>
    public sealed class ReviseEvalCase
    {
        public string Id = "", Group = "", Sample = "", Metric = "", Instruction = "", ExpectKind = "revise";
        public List<string> Checks = new List<string>();

        public static List<ReviseEvalCase> ParseSet(string json) =>
            ((JObject.Parse(json)["requests"] as JArray) ?? new JArray()).OfType<JObject>().Select(FromJson).ToList();

        public static ReviseEvalCase FromJson(JObject o)
        {
            var c = new ReviseEvalCase
            {
                Id = o.Value<string>("id") ?? "", Group = o.Value<string>("group") ?? "", Sample = o.Value<string>("sample") ?? "",
                Metric = o.Value<string>("metric") ?? "", Instruction = o.Value<string>("instruction") ?? "",
            };
            if (o["expect"] is JObject e)
            {
                c.ExpectKind = e.Value<string>("kind") ?? "revise";
                if (e["checks"] is JArray a) c.Checks = a.Select(x => (string)x).ToList();
            }
            return c;
        }
    }

    /// <summary>改良の評価の1件の結果（proxy/eval/run-revise.ts が保存した JSONL の1行）。</summary>
    public sealed class ReviseEvalRecord
    {
        public ReviseEvalCase Case;
        public int Rep = 1;
        public long HttpStatus;
        public double Ms, CostUsd;
        public string TransportError = "", Body = "";
        public string Label => Rep > 1 ? Case.Id + "#" + Rep : Case.Id;

        public static ReviseEvalRecord FromJsonLine(string line)
        {
            var o = JObject.Parse(line);
            return new ReviseEvalRecord
            {
                Case = ReviseEvalCase.FromJson(o), Rep = Math.Max(1, o.Value<int?>("rep") ?? 1),
                HttpStatus = o.Value<long?>("httpStatus") ?? 0, Ms = o.Value<double?>("ms") ?? 0, CostUsd = o.Value<double?>("cost") ?? 0,
                TransportError = o.Value<string>("transportError") ?? "", Body = o.Value<string>("body") ?? "",
            };
        }
    }

    public sealed class ReviseCheck
    {
        public string Name = "", Detail = "";
        public bool Ok;
    }

    public sealed class ReviseEvalRow
    {
        public ReviseEvalRecord Rec;
        /// <summary>改良案OK（使える改良案が出た）・断った・使えない改良案・検証NG・通信エラー・見本なし。</summary>
        public string Status = "";
        public RevisionOutcome Outcome;
        public RevisionResult Applied;
        public readonly List<ReviseCheck> Checks = new List<ReviseCheck>();
        public float? Before, After;
        public readonly List<string> Notes = new List<string>();
        public bool ExpectedRevise => Rec.Case.ExpectKind != "unsupported";
        public bool Correct => ExpectedRevise ? Status == "改良案OK" && Checks.All(c => c.Ok) : Status == "断った";
    }

    /// <summary>
    /// 改良の評価（SERVICE_READINESS 108。2026-12-07）。アプリと同じ道すじで確かめる：
    /// 答えを ProxyProtocol.ParseRevision で読み、RevisionEngine.Apply で今の設計に当て（検証つき）、
    /// 頼む前に見ていた実験（metric を測る計画）を改良の前後で同じ条件で実行して比べる。
    /// </summary>
    public static class AiReviseEval
    {
        /// <summary>
        /// その計測を測る計画（発明の機能から決まる標準の計画のうち、既存の実験場を使わないもの）。無ければ null。
        /// 標準の計画は計測を並べないことが多い（実験の種類の計測をすべて出す）ので、同じ種類の計画を実行して、その計測が出るかで選ぶ。
        /// </summary>
        public static ExperimentPlan PlanFor(InventionDna dna, string metric)
        {
            var info = ExperimentCatalog.Metric(metric ?? "");
            if (dna == null || info == null) return null;
            foreach (var c in PlanCandidates.Build(dna, null))
            {
                if (c.Legacy) continue;
                if (c.Plan.Metrics.Contains(metric)) return c.Plan;
                if (info.Scenarios == null || !info.Scenarios.Contains(c.Plan.Scenario)) continue;
                try { if (ScenarioRunner.RunPlan(dna, c.Plan).Result.Metric(metric) != null) return c.Plan; }
                catch (Exception) { /* 実行できない計画は選ばない */ }
            }
            return null;
        }

        public static float? Measure(InventionDna dna, ExperimentPlan plan, string metric)
        {
            if (dna == null || plan == null) return null;
            return ScenarioRunner.RunPlan(dna, plan).Result.Metric(metric)?.Value;
        }

        /// <summary>アプリが /v1/revise に送るのと同じ本文（頼む前の実験の結果つき）。</summary>
        public static string RequestBody(ReviseEvalCase c, InventionDna dna, List<string> notes = null)
        {
            RainExperimentResult last = null;
            if (!string.IsNullOrEmpty(c.Metric))
            {
                var plan = PlanFor(dna, c.Metric);
                if (plan != null) last = ScenarioRunner.RunPlan(dna, plan).Result;
                else notes?.Add($"{c.Id}：{c.Metric} を測る計画が無いので、直近の実験結果を添えない");
            }
            return ProxyProtocol.ReviseRequestJson(dna, last, c.Instruction);
        }

        public static List<ReviseEvalRow> Analyze(IEnumerable<ReviseEvalRecord> records, Func<string, InventionDna> sample)
        {
            var rows = new List<ReviseEvalRow>();
            foreach (var rec in records)
            {
                var row = new ReviseEvalRow { Rec = rec };
                rows.Add(row);
                var dna = sample(rec.Case.Sample);
                if (dna == null) { row.Status = "見本なし"; row.Notes.Add("見本の発明が読めません：" + rec.Case.Sample); continue; }
                var o = ProxyProtocol.ParseRevision(rec.HttpStatus, string.IsNullOrEmpty(rec.TransportError) ? rec.Body : null, rec.TransportError);
                row.Outcome = o;
                if (o.Status == DesignStatus.Unsupported) { row.Status = "断った"; continue; }
                if (o.Status == DesignStatus.Offline) { row.Status = "通信エラー"; row.Notes.Add(o.Message); continue; }
                if (o.Status != DesignStatus.Success) { row.Status = "検証NG"; row.Notes.Add(o.Message); continue; }
                var applied = RevisionEngine.Apply(dna, o.Proposal);
                row.Applied = applied;
                if (!applied.Success) { row.Status = "使えない改良案"; row.Notes.Add(string.Join(" / ", applied.Errors.Take(2))); continue; }
                row.Status = "改良案OK";
                var next = applied.NewDna;
                if (!string.IsNullOrEmpty(rec.Case.Metric))
                {
                    var plan = PlanFor(dna, rec.Case.Metric);
                    if (plan != null)
                    {
                        try
                        {
                            row.Before = Measure(dna, plan, rec.Case.Metric);
                            // 改良後も同じ条件（同じ計画）で測る。改良で計画が通らなくなったら、改良後の設計の標準の計画で測る
                            var errors = new List<string>();
                            ExperimentPlanJson.Validate(plan, next, errors);
                            row.After = Measure(next, errors.Count == 0 ? plan : PlanFor(next, rec.Case.Metric), rec.Case.Metric);
                        }
                        catch (Exception ex) { row.Notes.Add("実験の実行エラー：" + ex.Message); }
                    }
                }
                foreach (var name in rec.Case.Checks) row.Checks.Add(Check(name, dna, next, row));
            }
            return rows;
        }

        static ReviseCheck Check(string name, InventionDna before, InventionDna after, ReviseEvalRow row)
        {
            var c = new ReviseCheck { Name = name };
            int colon = name.IndexOf(':');
            string kind = colon < 0 ? name : name.Substring(0, colon), arg = colon < 0 ? "" : name.Substring(colon + 1);
            switch (kind)
            {
                case "improve":
                {
                    var info = ExperimentCatalog.Metric(arg);
                    if (row.Before == null || row.After == null || info == null) { c.Detail = "測れない"; break; }
                    float b = row.Before.Value, a = row.After.Value;
                    c.Ok = info.LowerIsBetter ? a < b - 1e-4f : a > b + 1e-4f;
                    c.Detail = $"{info.LabelJa} {F(b)} → {F(a)}";
                    break;
                }
                case "keep":
                    c.Ok = after.FindBehavior(arg) != null || before.FindBehavior(arg) == null;
                    c.Detail = c.Ok ? "残っている" : (LabCatalog.Behavior(arg)?.LabelJa ?? arg) + "が消えた";
                    break;
                case "lighter":
                {
                    float b = MassModel.TotalKg(before), a = MassModel.TotalKg(after);
                    c.Ok = a < b - 1e-4f;
                    c.Detail = $"{b * 1000f:0} g → {a * 1000f:0} g";
                    break;
                }
                case "moreParts":
                    c.Ok = after.Parts.Count > before.Parts.Count;
                    c.Detail = $"部品 {before.Parts.Count} → {after.Parts.Count}";
                    break;
                case "rule":
                {
                    var rules = after.Program?.Rules ?? new List<ProgramRule>();
                    c.Ok = rules.Any(r => r.Enabled && r.When.Any(w => w.Sensor == arg));
                    c.Detail = c.Ok ? $"{arg} を条件に使う手順がある" : $"{arg} を条件に使う手順が無い（手順 {rules.Count}）";
                    break;
                }
                default: c.Detail = "知らない確かめ方"; break;
            }
            return c;
        }

        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string Cell(string s) => (s ?? "").Replace("|", "／").Replace("\n", " ");
        static string Pct(int a, int b) => b == 0 ? "—" : (100.0 * a / b).ToString("0", CultureInfo.InvariantCulture) + "%";

        public static string Markdown(List<ReviseEvalRow> rows, string sourceName, string model = "")
        {
            var sb = new StringBuilder();
            var revise = rows.Where(r => r.ExpectedRevise).ToList();
            var refuse = rows.Where(r => !r.ExpectedRevise).ToList();
            var ok = rows.Where(r => r.Status == "改良案OK").ToList();
            var checks = ok.SelectMany(r => r.Checks).ToList();
            var improve = checks.Where(c => c.Name.StartsWith("improve:", StringComparison.Ordinal)).ToList();
            var times = rows.Where(r => r.Rec.HttpStatus > 0).Select(r => r.Rec.Ms / 1000.0).OrderBy(x => x).ToList();
            double cost = rows.Sum(r => r.Rec.CostUsd);
            sb.AppendLine("# 改良の評価セットの結果");
            sb.AppendLine();
            sb.AppendLine($"元データ：`{sourceName}`（{rows.Count} 件）{(model.Length > 0 ? "／モデル " + model : "")}。集計：`AiReviseEval`（アプリと同じ読み取り・適用・検証・実験）。");
            sb.AppendLine();
            sb.AppendLine("## 1. まとめ");
            sb.AppendLine();
            sb.AppendLine("| 指標 | 結果 |");
            sb.AppendLine("|---|---|");
            sb.AppendLine($"| 使える改良案が出た（改良してほしい {revise.Count} 件のうち） | {revise.Count(r => r.Status == "改良案OK")} 件（{Pct(revise.Count(r => r.Status == "改良案OK"), revise.Count)}） |");
            sb.AppendLine($"| 　断るべき指示を断った（{refuse.Count} 件のうち） | {refuse.Count(r => r.Status == "断った")} 件 |");
            sb.AppendLine($"| 　改良してほしい指示を断った・使えない改良案・検証NG・通信エラー | {revise.Count(r => r.Status == "断った")} ・ {rows.Count(r => r.Status == "使えない改良案")} ・ {rows.Count(r => r.Status == "検証NG")} ・ {rows.Count(r => r.Status == "通信エラー")} 件 |");
            sb.AppendLine($"| 自動の確かめ（使える改良案の {checks.Count} 項目のうち） | {checks.Count(c => c.Ok)} 項目（{Pct(checks.Count(c => c.Ok), checks.Count)}） |");
            sb.AppendLine($"| 　頼む前に見ていた実験の数値が良くなった | {improve.Count(c => c.Ok)} / {improve.Count} 件 |");
            sb.AppendLine($"| 　すべての確かめを満たした | {ok.Count(r => r.Correct)} / {ok.Count} 件 |");
            if (times.Count > 0)
                sb.AppendLine($"| 所要時間（1件） | 平均 {times.Average():0.0} 秒・中央値 {times[times.Count / 2]:0.0} 秒・最大 {times.Last():0.0} 秒 |");
            sb.AppendLine($"| 費用（目安） | 合計 ${cost.ToString("0.00", CultureInfo.InvariantCulture)}・1件あたり ${(rows.Count > 0 ? cost / rows.Count : 0).ToString("0.000", CultureInfo.InvariantCulture)} |");
            sb.AppendLine("| 指示との合致度（人の5段階評価） | 未実施（同じ名前の -rating.csv に記入する） |");
            sb.AppendLine();
            sb.AppendLine("## 2. 1件ごと");
            sb.AppendLine();
            sb.AppendLine("| id | 分類 | 見本 | 指示 | 判定 | 変更 | 自動の確かめ | 時間 | 費用 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var r in rows)
            {
                string mark = r.Correct ? "" : " ⚠";
                string changes = r.Applied?.Success == true ? string.Join("・", r.Applied.Changes.Take(3).Select(c => $"{c.Label} {c.Before}→{c.After}")) + (r.Applied.Changes.Count > 3 ? $" ほか{r.Applied.Changes.Count - 3}" : "") : "";
                string chk = string.Join("・", r.Checks.Select(c => (c.Ok ? "○" : "✗") + c.Detail));
                sb.AppendLine($"| {r.Rec.Label} | {r.Rec.Case.Group} | {r.Rec.Case.Sample} | {Cell(r.Rec.Case.Instruction)} | {r.Status}{mark} | {Cell(changes)} | {Cell(chk)} | {r.Rec.Ms / 1000.0:0.0}s | ${r.Rec.CostUsd.ToString("0.000", CultureInfo.InvariantCulture)} |");
            }
            var noted = rows.Where(r => r.Notes.Count > 0 || r.Status == "断った").ToList();
            if (noted.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## 3. 失敗・断った理由");
                sb.AppendLine();
                foreach (var r in noted)
                {
                    if (r.Status == "断った") sb.AppendLine($"- {r.Rec.Label}（{r.Rec.Case.Group}）断った：{Cell(r.Outcome?.Message)}");
                    foreach (var n in r.Notes.Take(3)) sb.AppendLine($"- {r.Rec.Label}（{r.Rec.Case.Group}）{Cell(n)}");
                }
            }
            return sb.ToString();
        }

        /// <summary>人の評価用の表（UTF-8 BOM 付き CSV）。列の並びは設計の評価と同じく、id・分類・依頼・判定 … 合致度・コメント。</summary>
        public static string RatingCsv(List<ReviseEvalRow> rows)
        {
            string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
            var sb = new StringBuilder("﻿");
            sb.AppendLine("id,分類,依頼,判定,見本,改良の要約,変更,自動の確かめ,合致度(1-5),コメント");
            foreach (var r in rows)
            {
                string changes = r.Applied?.Success == true ? string.Join(" / ", r.Applied.Changes.Select(c => $"{c.Label} {c.Before}→{c.After}")) : "";
                sb.AppendLine(string.Join(",", Q(r.Rec.Label), Q(r.Rec.Case.Group), Q(r.Rec.Case.Instruction), Q(r.Status), Q(r.Rec.Case.Sample),
                    Q(r.Outcome?.Proposal?.Summary ?? r.Outcome?.Message), Q(changes), Q(string.Join(" / ", r.Checks.Select(c => (c.Ok ? "○" : "✗") + c.Detail))), "", ""));
            }
            return sb.ToString();
        }
    }
}
