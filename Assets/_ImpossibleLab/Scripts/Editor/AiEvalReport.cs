using System;
using System.IO;
using System.Linq;
using System.Text;
using ImpossibleLab.Core;
using UnityEditor;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// AI 評価セットの集計（proxy/eval/results の最新の JSONL → docs/eval/ に .md と人の評価用 .csv）。API は呼ばない。
    /// Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.AiEvalReport.Run [-ilabEvalFile path]
    /// </summary>
    public static class AiEvalReport
    {
        [MenuItem("IMPOSSIBLE LAB/5. AI評価セットを集計")]
        public static void Run()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string file = ArgValue("-ilabEvalFile");
            if (string.IsNullOrEmpty(file))
            {
                var dir = Path.Combine(root, "proxy", "eval", "results");
                file = Directory.Exists(dir) ? Directory.GetFiles(dir, "design-*.jsonl").OrderBy(f => f, StringComparer.Ordinal).LastOrDefault() : null;
            }
            if (file == null || !File.Exists(file)) { Debug.LogError("[ILAB] eval: 結果ファイルがありません（proxy で npm run eval を実行してください）"); return; }
            var records = File.ReadAllLines(file, Encoding.UTF8).Where(l => l.Trim().Length > 0).Select(AiEvalRecord.FromJsonLine).ToList();
            var rows = AiEvalAnalyzer.Analyze(records);
            string model = "";
            foreach (var r in records)
                try { model = Newtonsoft.Json.Linq.JObject.Parse(r.Body).Value<string>("model") ?? ""; if (model.Length > 0) break; }
                catch (Newtonsoft.Json.JsonException) { }
            string outDir = Path.Combine(root, "docs", "eval");
            Directory.CreateDirectory(outDir);
            string name = Path.GetFileNameWithoutExtension(file);
            File.WriteAllText(Path.Combine(outDir, name + ".md"), AiEvalAnalyzer.Markdown(rows, "proxy/eval/results/" + Path.GetFileName(file), model), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, name + "-rating.csv"), AiEvalAnalyzer.RatingCsv(rows), new UTF8Encoding(false));
            int ok = rows.Count(r => r.Status == "設計OK");
            Debug.Log($"[ILAB] eval: {rows.Count} records, design ok {ok}, plans valid {rows.Sum(r => r.PlansValid)}/{rows.Sum(r => r.PlansProposed)} -> docs/eval/{name}.md");
        }

        /// <summary>
        /// 改良の評価の準備：revise-requests.json の各件について、アプリが送るのと同じ本文（見本の発明＋頼む前の実験の結果＋指示）を
        /// proxy/eval/revise-bodies.jsonl に書く。API は呼ばない。見本や実験を変えたら作り直す。
        /// Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.AiEvalReport.PrepareRevise
        /// </summary>
        [MenuItem("IMPOSSIBLE LAB/5. AI評価セット：改良の本文を準備")]
        public static void PrepareRevise()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var cases = ReviseEvalCase.ParseSet(File.ReadAllText(Path.Combine(root, "proxy", "eval", "revise-requests.json"), Encoding.UTF8));
            var notes = new System.Collections.Generic.List<string>();
            var lines = new System.Collections.Generic.List<string>();
            foreach (var c in cases)
            {
                var dna = Sample(c.Sample);
                if (dna == null) { Debug.LogError($"[ILAB] eval revise: 見本が読めません {c.Sample}"); continue; }
                var body = Newtonsoft.Json.Linq.JObject.Parse(AiReviseEval.RequestBody(c, dna, notes));
                lines.Add(new Newtonsoft.Json.Linq.JObject { ["id"] = c.Id, ["body"] = body }.ToString(Newtonsoft.Json.Formatting.None));
            }
            File.WriteAllText(Path.Combine(root, "proxy", "eval", "revise-bodies.jsonl"), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            foreach (var n in notes) Debug.LogWarning("[ILAB] eval revise: " + n);
            Debug.Log($"[ILAB] eval revise: {lines.Count}/{cases.Count} bodies -> proxy/eval/revise-bodies.jsonl");
        }

        /// <summary>
        /// 改良の評価の集計（proxy/eval/results の最新の revise-*.jsonl → docs/eval/ に .md と人の評価用 .csv）。API は呼ばない。
        /// Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.AiEvalReport.RunRevise [-ilabEvalFile path]
        /// </summary>
        [MenuItem("IMPOSSIBLE LAB/5. AI評価セット：改良を集計")]
        public static void RunRevise()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string file = ArgValue("-ilabEvalFile");
            if (string.IsNullOrEmpty(file))
            {
                var dir = Path.Combine(root, "proxy", "eval", "results");
                file = Directory.Exists(dir) ? Directory.GetFiles(dir, "revise-*.jsonl").OrderBy(f => f, StringComparer.Ordinal).LastOrDefault() : null;
            }
            if (file == null || !File.Exists(file)) { Debug.LogError("[ILAB] eval revise: 結果ファイルがありません（proxy で node eval/run-revise.ts を実行してください）"); return; }
            var records = File.ReadAllLines(file, Encoding.UTF8).Where(l => l.Trim().Length > 0).Select(ReviseEvalRecord.FromJsonLine).ToList();
            var rows = AiReviseEval.Analyze(records, Sample);
            string model = "";
            foreach (var r in records)
                try { model = Newtonsoft.Json.Linq.JObject.Parse(r.Body).Value<string>("model") ?? ""; if (model.Length > 0) break; }
                catch (Newtonsoft.Json.JsonException) { }
            string outDir = Path.Combine(root, "docs", "eval");
            Directory.CreateDirectory(outDir);
            string name = Path.GetFileNameWithoutExtension(file);
            File.WriteAllText(Path.Combine(outDir, name + ".md"), AiReviseEval.Markdown(rows, "proxy/eval/results/" + Path.GetFileName(file), model), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, name + "-rating.csv"), AiReviseEval.RatingCsv(rows), new UTF8Encoding(false));
            Debug.Log($"[ILAB] eval revise: {rows.Count} records, usable {rows.Count(r => r.Status == "改良案OK")}, all checks ok {rows.Count(r => r.Correct)} -> docs/eval/{name}.md");
        }

        /// <summary>見本の発明（Resources の ImpossibleLabSamples）。読めなければ null。</summary>
        static InventionDna Sample(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            var ta = Resources.Load<TextAsset>("ImpossibleLabSamples/" + name);
            if (ta == null) return null;
            var report = DnaJson.Parse(ta.text);
            return report.IsValid ? report.Dna : null;
        }

        static string ArgValue(string key)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
