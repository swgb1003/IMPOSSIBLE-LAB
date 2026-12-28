using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>合格に届く案が無いときの説明（届かない理由と、別の仕組みで新しく設計を頼む文）。</summary>
    public sealed class FixLimit
    {
        /// <summary>届かなかった基準（計測のキー）。</summary>
        public string Metric = "";
        /// <summary>なぜ届かないか（いちばん良くした値と基準）。</summary>
        public string Reason = "";
        /// <summary>別の仕組み（短く。例：浮かべずに、頭に付けて支える）と、設計を頼む文。</summary>
        public string Alternative = "", Request = "";
    }

    /// <summary>
    /// 不合格の実験を合格にする案を探す（2026-12-27、D-120）。基準は変えない。
    /// 1. 1 つの変更で、すべての基準に届くものを探す。
    /// 2. 無ければ、基準からの外れを小さくする変更を残して、その上にもう 1 つ重ねる（最大 6 段）。届いたら、要らない変更を抜く。
    /// 3. それでも届かなければ案は出さず、いちばん良くした値と理由、別の仕組みに変える依頼の文を出す（Limit）。
    /// 前に合格した実験（guards）を不合格にする案は後ろに回し、案の説明に書く。
    /// 画面では 1 フレームに決めた時間だけ Step する（1 回の Step で計算する実験は 1 回まで。雨の実験は 1 回の計算が長いので、雨粒を分けて何回かの Step で計算する）。
    /// </summary>
    public sealed class FixSearch
    {
        /// <summary>重ねる変更の数・残す設計の数・計算の回数の上限（雨の実験は 1 回の計算が長いので少なくする）。</summary>
        public const int MaxDepth = 6, Width = 3, MaxRuns = 900, MaxRunsSlow = 240;
        /// <summary>雨の実験で、1 回の Step で計算する雨粒の数。</summary>
        public const int DropsPerStep = 1000;

        sealed class Node
        {
            public InventionDna Dna;
            public RainExperimentResult Result;
            public float Gap;
            public readonly List<(string title, RevisionProposal p)> Steps = new List<(string, RevisionProposal)>();
        }

        readonly InventionDna _dna;
        readonly RainExperimentResult _before;
        readonly ExperimentPlan _plan;
        readonly int _max, _budget;
        readonly List<RainExperimentResult> _guards;
        readonly List<string> _failed = new List<string>();
        /// <summary>元の実験で測れていた基準。</summary>
        readonly List<string> _measured = new List<string>();
        /// <summary>計算した設計の中で、いちばん良かった値（計測ごと）。</summary>
        readonly Dictionary<string, float> _bestValue = new Dictionary<string, float>();
        /// <summary>その基準を合格にした設計で、代わりに不合格になった基準。</summary>
        readonly Dictionary<string, string> _against = new Dictionary<string, string>();
        IEnumerator<bool> _work;
        /// <summary>いま計算した設計と、実験の結果（計算できないときは null）。</summary>
        Node _node;
        RainExperimentResult _result;

        public bool Done { get; private set; }
        public List<FixSuggestion> Found { get; } = new List<FixSuggestion>();
        /// <summary>合格に届く案が無かったときの説明（案があるとき・合否の無い実験では null）。</summary>
        public FixLimit Limit { get; private set; }
        public int Runs { get; private set; }
        public RainExperimentResult Shown => _before;

        /// <summary>guards：この設計で前に合格した実験の結果。</summary>
        public FixSearch(InventionDna dna, RainExperimentResult before, int max = FixSuggestions.MaxShown, IEnumerable<RainExperimentResult> guards = null)
        {
            _dna = dna; _before = before; _max = Math.Max(1, max);
            if (dna == null || before == null || before.Verdict != false) { Done = true; return; }
            _plan = ResultCriteria.PlanOf(before);
            if (_plan == null) { Done = true; return; }
            _budget = before.IsRain ? MaxRunsSlow : MaxRuns;
            _guards = new List<RainExperimentResult>();
            foreach (var g in guards ?? Enumerable.Empty<RainExperimentResult>())
                if (_guards.Count < 8 && g != null && !ReferenceEquals(g, before) && g.Verdict == true && g.Revision == before.Revision
                    && !g.SameConditionsAs(before, compareMode: false) && !_guards.Any(x => x.SameConditionsAs(g, compareMode: false))) _guards.Add(g);
            _failed.AddRange(ResultCriteria.Evaluate(before).Where(c => !c.Passed).Select(c => c.Metric));
            _measured.AddRange(ResultCriteria.Evaluate(before).Where(c => c.Measured).Select(c => c.Metric));
            _work = Work().GetEnumerator();
        }

        /// <summary>少し進める（実験の計算は 1 回まで）。</summary>
        public void Step()
        {
            if (Done) return;
            if (!_work.MoveNext()) { Done = true; _work = null; }
        }

        public FixSearch Finish() { while (!Done) Step(); return this; }

        /// <summary>計算をやめる（計算できなかったとき）。</summary>
        public void Cancel() { Done = true; _work = null; Found.Clear(); }

        // ---------------- 計算 ----------------

        /// <summary>同じ条件の実験を計算して _result に入れる。雨の実験は途中で区切る。</summary>
        IEnumerable<bool> RunLike(InventionDna dna, RainExperimentResult like)
        {
            _result = null; Runs++;
            RainSimulator rain = null;
            try
            {
                if (like.IsScenarioLab) _result = ScenarioRunner.RunPlan(dna, PlanEditor.Clone(ResultCriteria.PlanOf(like))).Result;
                else
                {
                    var cfg = like.Config.Copy();
                    if (LabEnvironments.IsValid(like.Environment)) cfg.Environment = like.Environment;
                    if (like.IsRain) rain = new RainSimulator(dna, cfg);
                    else _result = CourseSimulator.Run(dna, cfg).Result;
                }
            }
            catch (ArgumentException) { yield break; }
            if (rain == null) yield break;
            while (!rain.Finished)
            {
                rain.Step(DropsPerStep);
                if (!rain.Finished) yield return true;
            }
            _result = rain.Result;
        }

        /// <summary>基準からの外れの合計（0 なら合格）。外れは、基準の値に対する割合。</summary>
        float GapOf(RainExperimentResult r)
        {
            // 元の実験で測れていた基準が、変更のあとで測れなくなった設計は、合格にしない（計測が消えて合格になるのを防ぐ）
            float g = 4f * _measured.Count(m => !ResultCriteria.ValueOf(r, m).HasValue);
            if (r.Verdict == true) return g;
            if (r.Verdict == null) return g + 4f;
            foreach (var c in ResultCriteria.Evaluate(r).Where(c => !c.Passed))
            {
                float? v = ResultCriteria.ValueOf(r, c.Metric);
                if (!v.HasValue) { if (!_measured.Contains(c.Metric)) g += 4f; continue; }
                float miss = c.Criterion.Op == ">=" ? c.Criterion.Value - v.Value : v.Value - c.Criterion.Value;
                g += 0.1f + Math.Min(3f, Math.Max(0f, miss) / Math.Max(Math.Abs(c.Criterion.Value), 1f));
            }
            return g > 0f ? g : 1f; // 基準は満たしたのに不合格（積荷を運べない・電池切れなど）
        }

        /// <summary>変更を当てた設計で実験を計算して _node に入れる。</summary>
        IEnumerable<bool> Eval(List<(string title, RevisionProposal p)> steps)
        {
            _node = null;
            var applied = RevisionEngine.Apply(_dna, Merge(steps.Select(s => s.p)));
            if (!applied.Success) yield break;
            foreach (var _ in RunLike(applied.NewDna, _before)) yield return true;
            var r = _result;
            if (r == null) yield break;
            var n = new Node { Dna = applied.NewDna, Result = r, Gap = GapOf(r) };
            n.Steps.AddRange(steps);
            var checks = ResultCriteria.Evaluate(r);
            string missed = checks.FirstOrDefault(c => c.Measured && !c.Passed)?.Metric;
            foreach (var c in checks)
            {
                float? v = ResultCriteria.ValueOf(r, c.Metric);
                if (c.Passed && missed != null && _failed.Contains(c.Metric) && !_against.ContainsKey(c.Metric)) _against[c.Metric] = missed;
                if (!v.HasValue) continue;
                if (!_bestValue.TryGetValue(c.Metric, out float b) || (c.Criterion.Op == ">=" ? v.Value > b : v.Value < b)) _bestValue[c.Metric] = v.Value;
            }
            _node = n;
        }

        // ---------------- 探す ----------------

        IEnumerable<bool> Work()
        {
            var root = new Node { Dna = _dna, Result = _before, Gap = GapOf(_before) };
            var beam = new List<Node> { root };
            var passed = new List<Node>();
            int want = _guards.Count > 0 ? _max + 2 : _max; // 前に合格した実験を壊さない案を選べるように、少し多めに集める
            for (int depth = 0; depth < MaxDepth && beam.Count > 0 && passed.Count == 0 && Runs < _budget; depth++)
            {
                var next = new List<Node>(); var flat = new List<Node>();
                foreach (var node in beam)
                {
                    var tried = new HashSet<string>();
                    foreach (var metric in FailedMetrics(node.Result))
                        foreach (var (title, p) in FixSuggestions.Moves(node.Dna, node.Result, _plan, metric))
                        {
                            if (passed.Count >= want || Runs >= _budget) break;
                            if (p == null || p.Operations.Count == 0 || !tried.Add(title) || node.Steps.Any(s => s.title == title)) continue;
                            int before = Runs;
                            foreach (var _ in Eval(node.Steps.Concat(new[] { (title, p) }).ToList())) yield return true;
                            var n = _node;
                            if (n != null && n.Gap <= 0f) passed.Add(n);
                            else if (n != null && n.Gap < node.Gap - 1e-3f) next.Add(n);
                            else if (n != null && n.Gap < node.Gap + 0.15f) flat.Add(n);
                            if (Runs > before) yield return true;
                        }
                }
                // 外れの小さい順。同じ値の設計は 1 つだけ残す。良くなる変更が無ければ、ほとんど変わらない変更の上に重ねてみる（音は下がるが重くなる、など）
                if (next.Count == 0) next = flat;
                beam = next.OrderBy(n => n.Gap).ThenBy(n => n.Steps.Count).GroupBy(n => (int)(n.Gap * 2000f)).Select(g => g.First()).Take(Width).ToList();
            }
            foreach (var n in passed.ToList())
            {
                // 要らない変更を抜く
                var steps = n.Steps.ToList(); var keep = n;
                for (int i = 0; i < steps.Count && steps.Count > 1; i++)
                {
                    var less = steps.Where((_, k) => k != i).ToList();
                    foreach (var _ in Eval(less)) yield return true;
                    var t = _node;
                    if (t != null && t.Gap <= 0f) { steps = less; keep = t; i--; }
                    yield return true;
                }
                var broken = new List<string>();
                foreach (var g in _guards)
                {
                    foreach (var _ in RunLike(keep.Dna, g)) yield return true;
                    if (_result != null && _result.Verdict == false) broken.Add(GuardName(g));
                    yield return true;
                }
                var s = Suggest(keep, broken);
                if (!Found.Any(x => x.Title == s.Title)) Found.Add(s);
            }
            var ordered = Found.OrderBy(f => f.Breaks.Count).Take(_max).ToList();
            // 前に合格した実験を壊さない案があれば、壊す案は出さない
            if (ordered.Count > 0 && ordered[0].Breaks.Count == 0) ordered.RemoveAll(f => f.Breaks.Count > 0);
            Found.Clear(); Found.AddRange(ordered);
            if (Found.Count == 0) Limit = FixSuggestions.WhyNot(_dna, _before, _plan, Unreached(), _bestValue, _against);
        }

        static IEnumerable<string> FailedMetrics(RainExperimentResult r)
        {
            var failed = ResultCriteria.Evaluate(r).Where(c => !c.Passed).Select(c => c.Metric).ToList();
            return failed.Count > 0 ? failed : new List<string> { "" };
        }

        /// <summary>どの設計でも届かなかった基準（どれも 1 つずつなら届くときは、最初に外れていた基準）。</summary>
        List<CriterionCheck> Unreached()
        {
            var checks = ResultCriteria.Evaluate(_before);
            var never = checks.Where(c => !c.Passed && (!_bestValue.TryGetValue(c.Metric, out float b) || !c.Criterion.Check(b))).ToList();
            return never.Count > 0 ? never : checks.Where(c => !c.Passed).ToList();
        }

        static string GuardName(RainExperimentResult g) => PublicationBuilder.Title(g);

        FixSuggestion Suggest(Node n, List<string> broken)
        {
            var titles = FixSuggestions.Compact(n.Steps.Select(s => s.title).ToList()).Select(FixSuggestions.Spaced).ToList();
            var p = Merge(n.Steps.Select(s => s.p));
            p.Summary = FixSuggestions.JoinTitles(titles);
            var lines = _failed.Take(3).Select(m => FixSuggestions.BeforeAfter(m, _before, n.Result)).Where(x => x != null).ToList();
            return new FixSuggestion
            {
                Title = p.Summary, Metric = _failed.FirstOrDefault() ?? "", Proposal = p, PassesAll = true, Steps = titles, Breaks = broken,
                Detail = string.Join("、", lines) + (lines.Count > 0 ? "、" : "") + "計算では合格" + (broken.Count > 0 ? $"。{broken[0]}は不合格になる" : ""),
            };
        }

        /// <summary>続けて当てる変更を 1 つの提案にまとめる。同じ部品・同じ値の変更は、あとの値にまとめる。</summary>
        static RevisionProposal Merge(IEnumerable<RevisionProposal> chain)
        {
            var m = new RevisionProposal { Source = RevisionEngine.FixSource };
            foreach (var src in chain.SelectMany(p => p.Operations))
            {
                var op = src.Clone();
                if (op.Op == RevisionOps.UpdatePart)
                {
                    var added = m.Operations.Find(o => o.Op == RevisionOps.AddPart && o.Part?.Id == op.PartId);
                    if (added != null)
                    {
                        if (op.Scale.HasValue) added.Part.Scale = op.Scale.Value;
                        if (op.Position.HasValue) added.Part.Position = op.Position.Value;
                        if (op.Material != null) added.Part.Material = op.Material;
                        if (op.Model != null) added.Part.Model = op.Model;
                        if (op.Shape != null) added.Part.Shape = op.Shape;
                        continue;
                    }
                    var same = m.Operations.Find(o => o.Op == RevisionOps.UpdatePart && o.PartId == op.PartId);
                    if (same != null)
                    {
                        same.Scale = op.Scale ?? same.Scale; same.Position = op.Position ?? same.Position;
                        same.Material = op.Material ?? same.Material; same.Model = op.Model ?? same.Model; same.Shape = op.Shape ?? same.Shape;
                        continue;
                    }
                }
                else if (op.Op == RevisionOps.UpdateParameter)
                {
                    var same = m.Operations.Find(o => o.Op == RevisionOps.UpdateParameter && o.BehaviorType == op.BehaviorType && o.Parameter == op.Parameter);
                    if (same != null) { same.Value = op.Value; continue; }
                }
                m.Operations.Add(op);
            }
            return m;
        }
    }
}
