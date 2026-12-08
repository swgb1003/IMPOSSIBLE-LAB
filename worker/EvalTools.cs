// AI 評価の集計を、Unity を開かずに .NET で行う入口（2026-12-07）。中身は Unity の AiEvalReport と同じ Core の関数を呼ぶ。
// Unity（Mono）と .NET では小数の丸めがわずかに違うことがあるので、集計の先頭に「.NET で集計」と書く。
//   --eval-report [file]   設計の評価（proxy/eval/results/design-*.jsonl の最新か file）→ docs/eval/<name>.md と -rating.csv
//   --revise-prepare       改良の評価の本文（proxy/eval/revise-bodies.jsonl）を作り直す
//   --revise-report [file] 改良の評価（revise-*.jsonl の最新か file）→ docs/eval/<name>.md と -rating.csv
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;

namespace ImpossibleLab.Worker
{
    public static class EvalTools
    {
        const string Note = "> この集計は、Unity を開かずに `worker/`（.NET）で同じ Core の関数を使って作った。Unity（Mono）と小数の丸めがわずかに違うことがある。\n\n";

        static string Root => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));

        static string Latest(string prefix)
        {
            var dir = Path.Combine(Root, "proxy", "eval", "results");
            return Directory.Exists(dir) ? Directory.GetFiles(dir, prefix + "-*.jsonl").OrderBy(f => f, StringComparer.Ordinal).LastOrDefault() : null;
        }

        static string ModelOf(IEnumerable<string> bodies)
        {
            foreach (var b in bodies)
                try { var m = JObject.Parse(b).Value<string>("model") ?? ""; if (m.Length > 0) return m; }
                catch (Newtonsoft.Json.JsonException) { }
            return "";
        }

        static void Write(string name, string md, string csv)
        {
            string outDir = Path.Combine(Root, "docs", "eval");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, name + ".md"), md, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, name + "-rating.csv"), csv, new UTF8Encoding(false));
        }

        static string WithNote(string md)
        {
            int i = md.IndexOf('\n');
            return i < 0 ? md + "\n\n" + Note : md.Substring(0, i + 1) + "\n" + Note + md.Substring(i + 1).TrimStart('\n');
        }

        public static int DesignReport(string file)
        {
            file ??= Latest("design");
            if (file == null || !File.Exists(file)) { Console.Error.WriteLine("結果ファイルがありません"); return 1; }
            var records = File.ReadAllLines(file, Encoding.UTF8).Where(l => l.Trim().Length > 0).Select(AiEvalRecord.FromJsonLine).ToList();
            var rows = AiEvalAnalyzer.Analyze(records);
            string name = Path.GetFileNameWithoutExtension(file);
            Write(name, WithNote(AiEvalAnalyzer.Markdown(rows, "proxy/eval/results/" + Path.GetFileName(file), ModelOf(records.Select(r => r.Body)))), AiEvalAnalyzer.RatingCsv(rows));
            Console.Out.WriteLine($"{rows.Count} 件、設計OK {rows.Count(r => r.Status == "設計OK")}、計画 {rows.Sum(r => r.PlansValid)}/{rows.Sum(r => r.PlansProposed)} → docs/eval/{name}.md");
            return 0;
        }

        public static int RevisePrepare()
        {
            var cases = ReviseEvalCase.ParseSet(File.ReadAllText(Path.Combine(Root, "proxy", "eval", "revise-requests.json"), Encoding.UTF8));
            var notes = new List<string>();
            var lines = new List<string>();
            foreach (var c in cases)
            {
                var dna = Sample(c.Sample);
                if (dna == null) { Console.Error.WriteLine("見本が読めません " + c.Sample); continue; }
                var body = JObject.Parse(AiReviseEval.RequestBody(c, dna, notes));
                lines.Add(new JObject { ["id"] = c.Id, ["body"] = body }.ToString(Newtonsoft.Json.Formatting.None));
            }
            File.WriteAllText(Path.Combine(Root, "proxy", "eval", "revise-bodies.jsonl"), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            foreach (var n in notes) Console.Error.WriteLine("注意：" + n);
            Console.Out.WriteLine($"{lines.Count}/{cases.Count} 件の本文 → proxy/eval/revise-bodies.jsonl");
            return lines.Count == cases.Count ? 0 : 1;
        }

        public static int ReviseReport(string file)
        {
            file ??= Latest("revise");
            if (file == null || !File.Exists(file)) { Console.Error.WriteLine("結果ファイルがありません"); return 1; }
            var records = File.ReadAllLines(file, Encoding.UTF8).Where(l => l.Trim().Length > 0).Select(ReviseEvalRecord.FromJsonLine).ToList();
            var rows = AiReviseEval.Analyze(records, Sample);
            string name = Path.GetFileNameWithoutExtension(file);
            Write(name, WithNote(AiReviseEval.Markdown(rows, "proxy/eval/results/" + Path.GetFileName(file), ModelOf(records.Select(r => r.Body)))), AiReviseEval.RatingCsv(rows));
            Console.Out.WriteLine($"{rows.Count} 件、改良案OK {rows.Count(r => r.Status == "改良案OK")}、確かめ全部OK {rows.Count(r => r.Correct)} → docs/eval/{name}.md");
            return 0;
        }

        /// <summary>見本の発明（Resources の ImpossibleLabSamples）。Unity の AiEvalReport.Sample と同じ。</summary>
        static InventionDna Sample(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            var ta = UnityEngine.Resources.Load<UnityEngine.TextAsset>("ImpossibleLabSamples/" + name);
            if (ta == null) return null;
            var report = DnaJson.Parse(ta.text);
            return report.IsValid ? report.Dna : null;
        }
    }
}
