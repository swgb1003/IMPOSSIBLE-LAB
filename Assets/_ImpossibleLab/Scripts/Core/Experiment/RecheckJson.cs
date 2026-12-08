using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 結果の画面で計算し直した結果（偶然で決まる所を変えた 20 回・係数の幅の 3 段）を、実験の記録に保存し、公開に載せる形
    /// （2026-12-07。SERVICE_READINESS 109・47）。読むときは、壊れた値や長すぎる文字を捨てる（端末のファイルは書き換えられる）。
    /// </summary>
    public static class RecheckJson
    {
        /// <summary>保存の形：{ sweep: {...} か null（乱数で変わらない実験）, coef: {...} か null }。計算していなければ null。</summary>
        public static JToken ToJson(RainExperimentResult r)
        {
            if (r == null || !r.Rechecked) return JValue.CreateNull();
            var s = r.Sweep;
            var c = r.CoefRange;
            return new JObject
            {
                ["sweep"] = s == null ? JValue.CreateNull() : new JObject
                {
                    ["runs"] = s.Runs, ["passed"] = s.Passed, ["metric"] = s.MetricLabel, ["unit"] = s.Unit, ["format"] = s.Format,
                    ["min"] = Math.Round(s.Min, 5), ["max"] = Math.Round(s.Max, 5), ["ratio"] = s.Ratio,
                },
                ["coef"] = c == null ? JValue.CreateNull() : new JObject
                {
                    ["level"] = c.Level, ["varied"] = c.Varied, ["top"] = c.TopCoefficient,
                    ["failedCriterion"] = c.FailedCriterion, ["failedMetric"] = c.FailedMetric, ["pessimistic"] = c.PessimisticValue,
                },
            };
        }

        /// <summary>保存の形を読んで r に入れる。形が違うときは計算していない扱いにする（結果の画面を開くと計算し直す）。</summary>
        public static void Read(JToken t, RainExperimentResult r)
        {
            if (r == null || !(t is JObject o)) return;
            SeedSweepResult sweep = null;
            CoefficientRangeResult coef = null;
            if (o["sweep"] is JObject s)
            {
                int runs = s.Value<int?>("runs") ?? 0, passed = s.Value<int?>("passed") ?? -1;
                float min = s.Value<float?>("min") ?? float.NaN, max = s.Value<float?>("max") ?? float.NaN;
                string fmt = s.Value<string>("format") ?? "0.##";
                if (runs < 1 || runs > 1000 || passed < 0 || passed > runs || !Finite(min) || !Finite(max) || min > max
                    || fmt.Length > 8 || fmt.Any(ch => ch != '0' && ch != '.' && ch != '#')) return;
                sweep = new SeedSweepResult
                {
                    Runs = runs, Passed = passed, Min = min, Max = max, Format = fmt, Ratio = s.Value<bool?>("ratio") ?? false,
                    MetricLabel = Trunc(s.Value<string>("metric"), 40), Unit = Trunc(s.Value<string>("unit"), 12),
                };
            }
            else if (o["sweep"] != null && o["sweep"].Type != JTokenType.Null) return;
            if (o["coef"] is JObject c)
            {
                string level = c.Value<string>("level") ?? "";
                if (level != CoefficientRangeResult.Robust && level != CoefficientRangeResult.NominalOnly && level != CoefficientRangeResult.Failed) return;
                coef = new CoefficientRangeResult
                {
                    Level = level, Varied = Math.Max(0, Math.Min(1000, c.Value<int?>("varied") ?? 0)), TopCoefficient = Trunc(c.Value<string>("top"), 60),
                    FailedCriterion = Trunc(c.Value<string>("failedCriterion"), 120), FailedMetric = Trunc(c.Value<string>("failedMetric"), 40),
                    PessimisticValue = Trunc(c.Value<string>("pessimistic"), 40),
                };
            }
            else if (o["coef"] != null && o["coef"].Type != JTokenType.Null) return;
            r.Sweep = sweep;
            r.CoefRange = coef;
            r.Rechecked = true;
        }

        /// <summary>
        /// 公開に載せる形（サイトがそのまま文にする）。sweep：{ runs, passed, metric, unit, min, max }（割合は % にした値）、
        /// coefRange：{ level, varied, failedMetric, pessimistic }。計算していない・乱数で変わらない実験は載せない（null）。
        /// </summary>
        public static JToken SweepForPublication(RainExperimentResult r)
        {
            var s = r?.Rechecked == true ? r.Sweep : null;
            if (s == null) return null;
            double Scaled(float v) => Math.Round(s.Ratio ? v * 100.0 : v, 4);
            return new JObject
            {
                ["runs"] = s.Runs, ["passed"] = s.Passed, ["metric"] = Trunc(s.MetricLabel, 40),
                ["unit"] = Trunc(s.Ratio && string.IsNullOrEmpty(s.Unit) ? "%" : s.Unit, 12),
                ["min"] = Scaled(s.Min), ["max"] = Scaled(s.Max),
            };
        }

        public static JToken CoefForPublication(RainExperimentResult r)
        {
            var c = r?.Rechecked == true ? r.CoefRange : null;
            if (c == null) return null;
            return new JObject
            {
                ["level"] = c.Level, ["varied"] = c.Varied, ["failedMetric"] = Trunc(c.FailedMetric, 40), ["pessimistic"] = Trunc(c.PessimisticValue, 40),
            };
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static string Trunc(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > max ? s.Substring(0, max) : s;
        }
    }
}
