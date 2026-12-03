using System;
using System.Collections.Generic;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>乱数を変えて同じ実験を計算し直した結果（何回中何回合格したか、主な計測の幅）。</summary>
    public sealed class SeedSweepResult
    {
        public int Runs, Passed;
        /// <summary>主な計測の名前と、計算し直した結果（画面で見せた 1 回を含む）の最小・最大。</summary>
        public string MetricLabel = "", Unit = "", Format = "0.##";
        public float Min, Max;
        public bool Ratio;
    }

    /// <summary>
    /// 乱数を変えて何度も計算し、合格した割合を出す（2026-12-03）。雨粒の位置・障害物の置き方・風の揺れは乱数で決まるので、
    /// 目安の境目にある結果は、乱数の元（シード）が 1 つだと合否がたまたま決まる。画面で見せる 1 回はそのままにして、裏で計算し直す。
    /// 乱数で結果が変わらない実験（重さ・防水など計算だけの実験）は、1 回試して同じなら計算しない（null）。
    /// </summary>
    public static class SeedSweep
    {
        /// <summary>計算し直す回数（画面で見せた 1 回を含めた数）。</summary>
        public const int Runs = 20;

        /// <summary>シードの並び：見せた 1 回のシードから一定の間隔で離す（同じ発明なら何度開いても同じ結果）。</summary>
        public static int SeedAt(int baseSeed, int i) => unchecked(baseSeed + i * 7919) & 0x3fffffff;

        /// <summary>まとめて計算する（テスト・評価用）。画面では Start で始めて、1 フレームに 1 回ずつ Step する。</summary>
        public static SeedSweepResult For(InventionDna dna, RainExperimentResult shown, int runs = Runs)
        {
            var s = Start(dna, shown, runs);
            while (!s.Done) s.Step();
            return s.Result;
        }

        public static SeedSweepRun Start(InventionDna dna, RainExperimentResult shown, int runs = Runs) => new SeedSweepRun(dna, shown, runs);

        /// <summary>計算し直しの途中の状態。Step 1 回で 1 回分を計算する（Quest で画面が止まらないよう、1 フレームに 1 回ずつ）。</summary>
        public sealed class SeedSweepRun
        {
            readonly InventionDna _dna;
            readonly RainExperimentResult _shown;
            readonly int _runs, _baseSeed;
            readonly List<float> _values = new List<float>();
            int _i = 1, _passed;
            public bool Done { get; private set; }
            /// <summary>終わったときの結果（乱数で変わらない・目安が無い・計算できない実験は null）。</summary>
            public SeedSweepResult Result { get; private set; }
            public RainExperimentResult Shown => _shown;

            internal SeedSweepRun(InventionDna dna, RainExperimentResult shown, int runs)
            {
                _dna = dna; _shown = shown; _runs = runs;
                bool? first = dna == null || shown == null || runs < 2 ? null : PassedOf(shown);
                if (first == null) { Done = true; return; }
                _baseSeed = shown.IsScenarioLab && shown.Plan != null ? shown.Plan.Seed : shown.Config?.Seed ?? 0;
                _passed = first.Value ? 1 : 0;
                float? v0 = PrimaryOf(shown);
                if (v0.HasValue) _values.Add(v0.Value);
            }

            public void Step()
            {
                if (Done) return;
                RainExperimentResult r;
                // 計算できなかったら、そこで終える（画面が「計算しています」のまま残らないように）
                try { r = RunOnce(_dna, _shown, SeedAt(_baseSeed, _i)); }
                catch (Exception) { r = null; }
                // 計算できない・1 回目が同じ（乱数で結果が変わらない実験）なら、計算し直さない
                if (r == null || (_i == 1 && SameResult(_shown, r))) { Done = true; return; }
                if (PassedOf(r) == true) _passed++;
                float? v = PrimaryOf(r);
                if (v.HasValue) _values.Add(v.Value);
                _i++;
                if (_i < _runs) return;
                var info = PrimaryInfo(_shown);
                Result = new SeedSweepResult
                {
                    Runs = _runs, Passed = _passed,
                    MetricLabel = info.label, Unit = info.unit, Format = info.format, Ratio = info.ratio,
                    Min = _values.Count > 0 ? _values.Min() : 0f, Max = _values.Count > 0 ? _values.Max() : 0f,
                };
                Done = true;
            }
        }

        /// <summary>同じ条件でシードだけを変えて 1 回計算する（画面の実験と同じ 3 つの入口）。</summary>
        static RainExperimentResult RunOnce(InventionDna dna, RainExperimentResult shown, int seed)
        {
            if (shown.IsScenarioLab)
            {
                if (shown.Plan == null) return null;
                var plan = PlanEditor.Clone(shown.Plan);
                plan.Seed = seed;
                return ScenarioRunner.RunPlan(dna, plan).Result;
            }
            if (shown.Config == null) return null;
            var cfg = shown.Config.Copy();
            cfg.Seed = seed;
            if (LabEnvironments.IsValid(shown.Environment)) cfg.Environment = shown.Environment;
            if (shown.IsRain) return new RainSimulator(dna, cfg).RunToEnd();
            return CourseSimulator.Run(dna, cfg).Result;
        }

        /// <summary>合否（目安の無い実験は null）。雨の実験場は防いだ割合で決める。</summary>
        static bool? PassedOf(RainExperimentResult r) => r.IsRain ? r.Success : r.Passed;

        static float? PrimaryOf(RainExperimentResult r) =>
            r.IsRain ? r.CoverageRatio : r.Metrics.FirstOrDefault(m => m.Primary)?.Value ?? r.Metrics.FirstOrDefault()?.Value;

        static (string label, string unit, string format, bool ratio) PrimaryInfo(RainExperimentResult r)
        {
            // 雨の実験場の結果の画面と同じ名前
            if (r.IsRain) return ("防護率", "%", "0", true);
            var m = r.Metrics.FirstOrDefault(x => x.Primary) ?? r.Metrics.FirstOrDefault();
            if (m == null) return ("", "", "0.##", false);
            var info = ExperimentCatalog.Metric(m.Key);
            bool ratio = info != null && info.Min == 0f && info.Max == 1f && string.IsNullOrWhiteSpace(m.Unit) && !info.YesNo;
            return (m.LabelJa, ratio ? "%" : (m.Unit ?? "").Trim(), ratio ? "0" : string.IsNullOrEmpty(m.Format) ? "0.##" : m.Format, ratio);
        }

        static bool SameResult(RainExperimentResult a, RainExperimentResult b)
        {
            if (a.IsRain) return Math.Abs(a.CoverageRatio - b.CoverageRatio) < 1e-6f && Math.Abs(a.WetnessScore - b.WetnessScore) < 1e-6f;
            if (a.Metrics.Count != b.Metrics.Count) return false;
            for (int i = 0; i < a.Metrics.Count; i++)
                if (a.Metrics[i].Key != b.Metrics[i].Key || Math.Abs(a.Metrics[i].Value - b.Metrics[i].Value) > 1e-6f) return false;
            return a.Passed == b.Passed;
        }
    }
}
