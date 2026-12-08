using System;
using System.Collections.Generic;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>係数の幅で計算し直した合否（3 段）。</summary>
    public sealed class CoefficientRangeResult
    {
        public const string Robust = "robust", NominalOnly = "nominal", Failed = "fail";
        /// <summary>robust：悲観の値でも合格 ／ nominal：真ん中の値なら合格 ／ fail：真ん中の値で不合格。</summary>
        public string Level = "";
        /// <summary>結果を動かした係数の数（幅のある係数のうち、合格条件の計測を変えたもの）。</summary>
        public int Varied;
        /// <summary>結果をいちばん大きく悪くする係数の名前（無ければ空）。</summary>
        public string TopCoefficient = "";
        /// <summary>nominal のとき：悲観の値で満たさない合格条件（例：「首にかかる力のモーメント ≤ 1.02 N·m」）と、そのときの値。</summary>
        public string FailedCriterion = "", PessimisticValue = "";
        /// <summary>nominal のとき：満たさない合格条件の計測の名前（画面の 1 行に使う。例：「首にかかる力のモーメント」）。</summary>
        public string FailedMetric = "";

        /// <summary>結果の画面の 1 行（不合格のときは null。合否は見出しに出ている）。</summary>
        public string Line()
        {
            if (Level == Robust)
                return Varied == 0 ? "係数の幅：係数の幅で結果が変わらず、合格" : $"係数の幅：悲観の値でも合格（結果を動かす係数 {Varied} 個）";
            if (Level == NominalOnly)
                return $"係数の幅：悲観の値では不合格（{FailedMetric}：{PessimisticValue}）";
            return null;
        }
    }

    /// <summary>
    /// 合否を、根拠の弱い係数の真ん中の値 1 つで決めない（2026-12-07。SERVICE_READINESS 47）。実験と同じ条件で、計算に使った係数
    /// （BlockCoefficients。合格の線になる「目安」の係数は除く）を 1 つずつ幅の下限・上限にして計算し直し、合格条件ごとに
    /// 悪くなる側をそろえて、まとめてもう 1 回計算する（悲観の値）。悲観の値でも合格 ／ 真ん中の値なら合格 ／ 不合格 の 3 段にする。
    /// 雨の実験場（重さと電力を入れた計算）は、雨具の係数（reality_model.json）の悲観の値で流される距離を出し、同じ雨粒で防いだ割合を
    /// 計算し直す（2026-12-07）。頭に付ける形は流されないので、係数で結果は変わらない。
    /// 乱数のシードは見せた 1 回と同じ。画面では 1 フレームに 1 回ずつ計算する。
    /// </summary>
    public static class CoefficientRange
    {
        public static CoefficientRangeResult For(InventionDna dna, RainExperimentResult shown)
        {
            var s = Start(dna, shown);
            while (!s.Done) s.Step();
            return s.Result;
        }

        public static Run Start(InventionDna dna, RainExperimentResult shown) => new Run(dna, shown);

        /// <summary>見せた結果の合格条件（ScenarioRunner.Judge と同じ選び方：計画の条件、無ければ測れた既定の条件）。</summary>
        public static List<PlanCriterion> CriteriaOf(RainExperimentResult r)
        {
            if (r?.Plan == null) return new List<PlanCriterion>();
            return r.Plan.Criteria.Count > 0 ? r.Plan.Criteria.ToList()
                : ExperimentCatalog.DefaultCriteriaFor(r.Plan).Where(c => r.Metric(c.Metric) != null).ToList();
        }

        public sealed class Run
        {
            readonly InventionDna _dna;
            readonly RainExperimentResult _shown;
            readonly List<PlanCriterion> _criteria;
            readonly List<RealityCoefficient> _coefs = new List<RealityCoefficient>();
            // 係数ごとの、下限・上限で計算した合格条件の計測（null は測れなかった）
            readonly List<float?[]> _atMin = new List<float?[]>(), _atMax = new List<float?[]>();
            readonly Dictionary<string, float?[]> _combined = new Dictionary<string, float?[]>();
            int _phase, _i;
            readonly bool _rain;
            public bool Done { get; private set; }
            public CoefficientRangeResult Result { get; private set; }
            public RainExperimentResult Shown => _shown;

            internal Run(InventionDna dna, RainExperimentResult shown)
            {
                _dna = dna; _shown = shown;
                _criteria = CriteriaOf(shown);
                if (dna != null && shown != null && shown.IsRain && shown.IsReality && shown.Config != null) { _rain = true; return; }
                if (dna == null || shown == null || !shown.IsScenarioLab || shown.Plan == null || _criteria.Count == 0) { Done = true; return; }
                if (shown.Passed != true) { Result = new CoefficientRangeResult { Level = CoefficientRangeResult.Failed }; Done = true; }
            }

            /// <summary>1 回分を計算する。0：使う係数を調べる ／ 1：係数ごとに下限・上限 ／ 2：合格条件ごとに悲観の値をまとめて計算。</summary>
            public void Step()
            {
                if (Done) return;
                try
                {
                    if (_rain) { FinishRain(); return; }
                    if (_phase == 0)
                    {
                        var used = new HashSet<string>();
                        using (BlockCoefficients.Track(used)) RunWith(null);
                        _coefs.AddRange(used.Select(BlockCoefficients.Get).Where(c => c != null && c.Max > c.Min && !BlockCoefficients.IsTarget(c)).OrderBy(c => c.Id));
                        _phase = 1; _i = 0;
                        if (_coefs.Count == 0) Finish();
                        return;
                    }
                    if (_phase == 1)
                    {
                        // 1 回の Step で、1 つの係数の下限か上限を計算する
                        var k = _coefs[_i / 2];
                        var values = RunWith(new Dictionary<string, float> { [k.Id] = _i % 2 == 0 ? k.Min : k.Max });
                        (_i % 2 == 0 ? _atMin : _atMax).Add(values);
                        _i++;
                        if (_i >= _coefs.Count * 2) { _phase = 2; _i = 0; }
                        return;
                    }
                    // 合格条件ごとに、悪くなる側をそろえた悲観の値で計算する（同じそろえ方は 1 回だけ）
                    var set = Pessimistic(_i, out string key);
                    if (set.Count > 0 && !_combined.ContainsKey(key)) _combined[key] = RunWith(set);
                    _i++;
                    if (_i >= _criteria.Count) Finish();
                }
                catch (Exception) { Result = null; Done = true; }
            }

            /// <summary>係数を置き換えて同じ計画を計算し、合格条件の計測を返す。</summary>
            float?[] RunWith(Dictionary<string, float> values)
            {
                var plan = PlanEditor.Clone(_shown.Plan);
                RainExperimentResult r;
                using (BlockCoefficients.With(values)) r = ScenarioRunner.RunPlan(_dna, plan).Result;
                return _criteria.Select(c => r.Metric(c.Metric)?.Value).ToArray();
            }

            float? ShownValue(int ci) => _shown.Metric(_criteria[ci].Metric)?.Value;

            /// <summary>その合格条件で悪くなる量（測れなかったら無限）。</summary>
            float Worse(int ci, float? v)
            {
                var s = ShownValue(ci);
                if (!v.HasValue) return float.PositiveInfinity;
                if (!s.HasValue) return 0f;
                return _criteria[ci].Op == "<=" ? v.Value - s.Value : s.Value - v.Value;
            }

            /// <summary>合格条件 ci で悪くなる側にそろえた係数の値と、そのそろえ方のキー。</summary>
            Dictionary<string, float> Pessimistic(int ci, out string key)
            {
                var set = new Dictionary<string, float>();
                for (int k = 0; k < _coefs.Count; k++)
                {
                    float lo = Worse(ci, _atMin[k][ci]), hi = Worse(ci, _atMax[k][ci]);
                    if (Math.Max(lo, hi) <= 1e-6f) continue;
                    set[_coefs[k].Id] = lo >= hi ? _coefs[k].Min : _coefs[k].Max;
                }
                key = string.Join(",", set.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
                return set;
            }

            /// <summary>雨の実験場：悲観の係数で流される距離にして、同じ雨粒で防いだ割合を計算し直す（1 回）。</summary>
            void FinishRain()
            {
                Done = true;
                if (!_shown.Success) { Result = new CoefficientRangeResult { Level = CoefficientRangeResult.Failed }; return; }
                var dev = ModeRules.Evaluate(_dna, _shown.Config.Clamped(), RealityCase.Pessimistic);
                // 頭に付ける形・見積もりの無い形は流されない：係数で結果は変わらない
                if (!dev.Pessimistic.HasValue) { Result = new CoefficientRangeResult { Level = CoefficientRangeResult.Robust }; return; }
                var r = new RainSimulator(_dna, _shown.Config, driftCase: RealityCase.Pessimistic).RunToEnd();
                var model = RealityModel.Default;
                int ranged = model?.Coefficients.Count(c => c.Max > c.Min) ?? 0;
                bool moved = Math.Abs(r.CoverageRatio - _shown.CoverageRatio) > 1e-6f;
                var res = new CoefficientRangeResult { Level = CoefficientRangeResult.Robust, Varied = moved ? ranged : 0 };
                if (!r.Success)
                {
                    res.Level = CoefficientRangeResult.NominalOnly;
                    res.FailedCriterion = $"雨を防いだ割合 {RainExperimentResult.SuccessCoverage * 100f:0} % 以上";
                    res.FailedMetric = "雨を防いだ割合";
                    res.PessimisticValue = (r.CoverageRatio * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %";
                }
                Result = res;
            }

            void Finish()
            {
                var res = new CoefficientRangeResult { Level = CoefficientRangeResult.Robust };
                // 結果を動かした係数（どれかの合格条件の計測を変えたもの）と、いちばん悪くしたもの
                float top = 0f;
                for (int k = 0; k < _coefs.Count; k++)
                {
                    bool moved = false;
                    for (int ci = 0; ci < _criteria.Count; ci++)
                    {
                        var s = ShownValue(ci);
                        foreach (var v in new[] { _atMin[k][ci], _atMax[k][ci] })
                            if (!v.HasValue || !s.HasValue || Math.Abs(v.Value - s.Value) > 1e-6f) moved = true;
                        float w = Math.Max(Worse(ci, _atMin[k][ci]), Worse(ci, _atMax[k][ci]));
                        float rel = float.IsInfinity(w) ? float.MaxValue : w / Math.Max(1e-6f, Math.Abs(_criteria[ci].Value));
                        if (rel > top) { top = rel; res.TopCoefficient = _coefs[k].LabelJa; }
                    }
                    if (moved) res.Varied++;
                }
                for (int ci = 0; ci < _criteria.Count && res.Level == CoefficientRangeResult.Robust; ci++)
                {
                    var set = Pessimistic(ci, out string key);
                    if (set.Count == 0) continue;
                    var v = _combined[key][ci];
                    var c = _criteria[ci];
                    if (v.HasValue && c.Check(v.Value)) continue;
                    var info = ExperimentCatalog.Metric(c.Metric);
                    res.Level = CoefficientRangeResult.NominalOnly;
                    res.FailedCriterion = MetricText.Criterion(info, c.Op, c.Value);
                    res.FailedMetric = info?.LabelJa ?? c.Metric;
                    // 届くまでの時間の「届かなかった」（ExperimentCatalog.NotReached）は、数字でなく言葉で出す
                    res.PessimisticValue = !v.HasValue ? "測れない"
                        : info != null && info.Max >= ExperimentCatalog.NotReached && v.Value >= ExperimentCatalog.NotReached - 0.01f ? "時間内に届かない"
                        : MetricText.Value(info, v.Value).Trim();
                }
                Result = res;
                Done = true;
            }
        }
    }
}
