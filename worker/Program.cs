// サーバーで実験を計算し直す入口（試作。2026-12-07、SERVICE_READINESS 46）。
// 使い方：ilab-core-worker < 依頼.json   依頼 = { "dna", "experiments": [{ "at", "plan" か "rain" }] }（公開の recompute）か、前の形 { "dna", "plans": [実験計画…] }
// 答え  = { "results": [{ "scenario", "seed", "passed", "metrics": { key: value } }] } を標準出力へ。
using System;
using System.IO;
using ImpossibleLab.Core;

namespace ImpossibleLab.Worker
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            Console.InputEncoding = new System.Text.UTF8Encoding(false);
            // --catalog：プロキシの catalog.json と同じ内容（LabCatalog.ToProxyJson）を標準出力へ（Unity を開かずに確かめる用）
            if (args.Length > 0 && args[0] == "--catalog") { Console.Out.Write(LabCatalog.ToProxyJson()); return 0; }
            // AI 評価の集計（EvalTools.cs。Unity の AiEvalReport と同じ関数）
            string file = args.Length > 1 ? Path.GetFullPath(args[1]) : null;
            if (args.Length > 0 && args[0] == "--eval-report") return EvalTools.DesignReport(file);
            if (args.Length > 0 && args[0] == "--revise-prepare") return EvalTools.RevisePrepare();
            if (args.Length > 0 && args[0] == "--revise-report") return EvalTools.ReviseReport(file);
            var input = Console.In.ReadToEnd();
            try
            {
                // 公開の計算し直しの元 { dna, experiments }（PublicationBuilder.RecomputeSource。プロキシが公開を受け取るときに呼ぶ）。前の形 { dna, plans } も読む
                var o = Newtonsoft.Json.Linq.JObject.Parse(input);
                if (o["experiments"] != null) { Console.Out.Write(PublicationBuilder.Recompute(o).ToString(Newtonsoft.Json.Formatting.None)); return 0; }
                Console.Out.Write(Recompute.Run(input));
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[error] " + e.Message);
                return 1;
            }
        }
    }
}
