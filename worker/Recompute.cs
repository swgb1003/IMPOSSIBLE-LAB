// サーバーでの実験の計算し直し（2026-12-07、SERVICE_READINESS 46）。アプリと同じ Core のソースで、DNA と実験計画から同じ実験を計算する。
// DNA と計画は、アプリの検証器（DnaJson・ExperimentPlanJson）で検証してから使う（AI や端末から来た値をそのまま信じない）。
using System;
using ImpossibleLab.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ImpossibleLab.Worker
{
    public static class Recompute
    {
        /// <summary>依頼 { dna, plans: [計画…] } → { results: [{ scenario, seed, passed, metrics } か { error }] }。</summary>
        public static string Run(string json)
        {
            var o = JObject.Parse(json);
            var dnaToken = o["dna"] ?? throw new ArgumentException("dna がありません");
            var rep = DnaJson.Parse(dnaToken.ToString(Formatting.None));
            if (!rep.IsValid) throw new ArgumentException("DNA を読めません：" + rep.Summary);
            var results = new JArray();
            foreach (var p in (o["plans"] as JArray) ?? new JArray())
            {
                var pr = ExperimentPlanJson.Parse(p.ToString(Formatting.None), rep.Dna);
                if (!pr.IsValid) { results.Add(new JObject { ["error"] = pr.Summary }); continue; }
                var r = ScenarioRunner.RunPlan(rep.Dna, pr.Plan).Result;
                var metrics = new JObject();
                foreach (var m in r.Metrics) metrics[m.Key] = m.Value;
                results.Add(new JObject
                {
                    ["scenario"] = pr.Plan.Scenario, ["seed"] = pr.Plan.Seed, ["modelVersion"] = r.ModelVersion,
                    ["passed"] = r.Passed.HasValue ? (JToken)r.Passed.Value : JValue.CreateNull(), ["metrics"] = metrics,
                });
            }
            return new JObject { ["results"] = results }.ToString(Formatting.None);
        }
    }
}
