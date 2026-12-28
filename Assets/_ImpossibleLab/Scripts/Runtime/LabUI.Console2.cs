using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace ImpossibleLab
{
    /// <summary>輪の計器コンソール：S04 実験の条件、S05 結果・実験中。</summary>
    public sealed partial class LabUI
    {
        int _tabL, _tabR, _planPage, _planShownIndex = -1, _addPage;
        VecGraphic _liveArc;
        string _tabFor;

        /// <summary>板の切り替えを選ぶ（検証用）。</summary>
        public void SetConsoleTabs(int left, int right) { _tabL = left; _tabR = right; Refresh(); }
        /// <summary>実験の画面の環境の欄のページ（確かめ用）。</summary>
        public void SetEnvPage(int page) { _modulePage = page; Refresh(); }

        /// <summary>板の見出しに並べる切り替え（選んでいる方に下線）。</summary>
        void ConTabs(float plateX, float plateY, string[] labels, int index, System.Action<int> set, string name)
        {
            var c = _con; float tx = plateX + 20f;
            for (int i = 0; i < labels.Length; i++)
            {
                bool on = i == index; int k = i;
                var t = c.T(tx, plateY + 34f, labels[i], on ? 20f : 18f, on ? LabTheme.ConInk : LabTheme.ConMut, bold: on);
                float w = t.preferredWidth;
                if (on) c.G.Rect(tx, plateY + 44f, w, 3f, LabTheme.ConCy);
                else c.Hit(tx - 8f, plateY + 6f, w + 16f, 46f, () => set(k), name + i);
                tx += w + 28f;
            }
            var head = c.HeadOf(plateX, plateY);
            if (head != null) head.TitleRight = Mathf.Max(head.TitleRight, tx - 28f);
        }

        // 段落の頁（置く場所ごと）。中身が変わったら最初の頁に戻す
        readonly Dictionary<string, int> _paraPage = new Dictionary<string, int>();
        readonly Dictionary<string, string> _paraSig = new Dictionary<string, string>();

        /// <summary>
        /// 折り返す文を上から積む（… で切らない。語の切れ目で、実際の幅で測って折り返す）。
        /// yMax までに入りきらないときは頁に分けて ◀ n/N ▶ で送る。送りは板の見出しの右に置き、
        /// 見出しの右がふさがっている板では文の場所の右下に置く（2026-12-20）。戻り値は置いた文の下の端。
        /// </summary>
        float ConParas(float x, float y, float w, float yMax, IEnumerable<(string text, Color col)> items, float size = 16f)
        {
            var c = _con;
            size = Mathf.Max(size, LabTheme.ConMinFont);
            float pad = size * 0.4f, gap = 8f;
            // 文ごとに行へ分ける
            var paras = new List<(List<string> lines, Color col)>();
            foreach (var (text, col) in items)
                if (!string.IsNullOrEmpty(text)) paras.Add((c.Lines(text, w, size), col));
            float H(List<string> ls) => c.BoxHeight(string.Join("\n", ls), size) + pad;
            float total = 0f;
            foreach (var p in paras) total += H(p.lines) + gap;
            // 最後の文の下の余白と間は、入るかどうかに数えない
            if (total - gap - pad <= yMax - y + 0.5f)
            {
                foreach (var (lines, col) in paras) y = ConPara(x, y, w, lines, col, size) + gap;
                return y;
            }

            // 入りきらない：頁に分ける。送りの場所を先に決め、文の場所をその分狭める
            Rect? plate = null;
            foreach (var r in c.Plates)
                if (r.Contains(new Vector2(x, y)) && (plate == null || r.width * r.height < plate.Value.width * plate.Value.height)) plate = r;
            bool header = plate.HasValue && plate.Value.y + 44f <= y && FreeHeader(plate.Value);
            float room = (header ? yMax : yMax - 54f) - y + pad;
            // 1 頁に入らない長い文は、入るだけの行ずつに分ける
            var blocks = new List<(List<string> lines, Color col)>();
            foreach (var (lines, col) in paras)
            {
                var cur = new List<string>();
                foreach (var l in lines)
                {
                    cur.Add(l);
                    if (cur.Count > 1 && H(cur) > room) { cur.RemoveAt(cur.Count - 1); blocks.Add((cur, col)); cur = new List<string> { l }; }
                }
                if (cur.Count > 0) blocks.Add((cur, col));
            }
            var starts = PageStarts(blocks.Select(bk => H(bk.lines) + gap).ToList(), room + gap);
            string key = StepIndex() + "|" + (plate.HasValue ? plate.Value.ToString() : x + "," + y);
            string sig = string.Join("\u0001", paras.SelectMany(p => p.lines));
            if (!_paraSig.TryGetValue(key, out var old) || old != sig) { _paraSig[key] = sig; _paraPage[key] = 0; }
            int page = Mathf.Clamp(_paraPage.TryGetValue(key, out int pg) ? pg : 0, 0, starts.Count - 1);
            _paraPage[key] = page;
            UnityAction prev = () => { _paraPage[key] = page - 1; _pageNonce++; Refresh(); }, next = () => { _paraPage[key] = page + 1; _pageNonce++; Refresh(); };
            if (header) ConPager(plate.Value.x, page, starts.Count, prev, next, plate.Value.width, plate.Value.y);
            else
            {
                float r = x + w, by = yMax - 50f;
                c.Tri(r - 172f, by, -1, prev, enabled: page > 0, name: "ParaPage");
                c.T(r - 86f, by + 32f, $"{page + 1} / {starts.Count}", 17f, LabTheme.ConMut, anchor: 0);
                c.Tri(r - 48f, by, +1, next, enabled: page < starts.Count - 1, name: "ParaPage");
            }
            var (from, to) = PageRange(starts, page, blocks.Count);
            for (int i = 0; i < blocks.Count; i++) if (i < from || i >= to) c.Paged.Add(string.Concat(blocks[i].lines));
            for (int i = from; i < to; i++) y = ConPara(x, y, w, blocks[i].lines, blocks[i].col, size) + gap;
            return y;
        }

        /// <summary>
        /// 高さの違うまとまり（案のカード・計測の行・段落）を y から積む。yMax までに入りきらなければ頁に分けて ◀ n/N ▶ で送る。
        /// 送りは headerPlate があればその板の見出しの右、なければ (pagerRight, yMax) の右下に置き、その分だけ場所を狭める（2026-12-20）。
        /// </summary>
        void ConBlocks(string key, float y, float yMax, List<(float h, System.Action<float> draw)> blocks, Rect plate, float pagerRight, bool toEnd = false)
        {
            var c = _con;
            float total = blocks.Sum(b => b.h);
            if (total <= yMax - y + 0.5f) { foreach (var b in blocks) { b.draw(y); y += b.h; } return; }
            Rect? headerPlate = plate.y + 44f <= y && FreeHeader(plate) ? plate : (Rect?)null;
            float room = (headerPlate.HasValue ? yMax : yMax - 54f) - y;
            var starts = PageStarts(blocks.Select(b => b.h).ToList(), room);
            key = StepIndex() + "|" + key;
            string sig = blocks.Count + ":" + string.Join(",", blocks.Select(b => Mathf.RoundToInt(b.h)));
            if (!_paraSig.TryGetValue(key, out var old) || old != sig) { _paraSig[key] = sig; _paraPage[key] = toEnd ? starts.Count - 1 : 0; }
            int page = Mathf.Clamp(_paraPage.TryGetValue(key, out int pg) ? pg : 0, 0, starts.Count - 1);
            _paraPage[key] = page;
            UnityAction prev = () => { _paraPage[key] = page - 1; _pageNonce++; Refresh(); }, next = () => { _paraPage[key] = page + 1; _pageNonce++; Refresh(); };
            if (headerPlate.HasValue) ConPager(headerPlate.Value.x, page, starts.Count, prev, next, headerPlate.Value.width, headerPlate.Value.y);
            else
            {
                float by = yMax - 50f;
                c.Tri(pagerRight - 172f, by, -1, prev, enabled: page > 0, name: "BlockPage");
                c.T(pagerRight - 86f, by + 32f, $"{page + 1} / {starts.Count}", 17f, LabTheme.ConMut, anchor: 0);
                c.Tri(pagerRight - 48f, by, +1, next, enabled: page < starts.Count - 1, name: "BlockPage");
            }
            var (from, to) = PageRange(starts, page, blocks.Count);
            for (int i = from; i < to; i++) { blocks[i].draw(y); y += blocks[i].h; }
        }

        /// <summary>段落を、高さ room に入る行ずつのまとまりにする（<see cref="ConBlocks"/> に渡す）。</summary>
        List<(float h, System.Action<float> draw)> ParaBlocks(float x, float w, string text, Color col, float size, float room, float gap = 8f)
        {
            var list = new List<(float h, System.Action<float> draw)>();
            if (string.IsNullOrEmpty(text)) return list;
            size = Mathf.Max(size, LabTheme.ConMinFont);
            float H(List<string> ls) => _con.BoxHeight(string.Join("\n", ls), size) + size * 0.4f + gap;
            var cur = new List<string>();
            void Flush() { var ls = cur; list.Add((H(ls), yy => ConPara(x, yy, w, ls, col, size))); cur = new List<string>(); }
            foreach (var l in _con.Lines(text, w, size))
            {
                cur.Add(l);
                if (cur.Count > 1 && H(cur) > room) { cur.RemoveAt(cur.Count - 1); Flush(); cur.Add(l); }
            }
            if (cur.Count > 0) Flush();
            return list;
        }

        /// <summary>折り返した行を、枠の左上 (x, y) から置く。戻り値は下の端。</summary>
        float ConPara(float x, float y, float w, List<string> lines, Color col, float size)
        {
            string text = string.Join("\n", lines);
            float h = _con.BoxHeight(text, size) + size * 0.4f;
            var t = _con.TBox(x, y, w, h, text, size, col);
            t.textWrappingMode = TMPro.TextWrappingModes.NoWrap; // 行は測って分けてあるので、ここでは折り返さない
            return y + h;
        }

        static readonly System.Text.RegularExpressions.Regex ValueWithUnit = new System.Text.RegularExpressions.Regex(@"(\d+(?:\.\d+)?) ([^\s／/・]+)");

        /// <summary>条件の文で、数と単位（「2 時間」など）の間で折り返さないようにする（TextMeshPro の nobr）。</summary>
        static string NoBreakValues(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string sep = s.Contains(" ／ ") ? " ／ " : " / ";
            return string.Join(sep, s.Split(new[] { sep }, System.StringSplitOptions.None).Select(p => p.Length <= 18 ? "<nobr>" + p + "</nobr>" : ValueWithUnit.Replace(p, "<nobr>$1 $2</nobr>")));
        }

        // ---------------- 計算の前提（S04・S05 共通） ----------------
        List<(string, Color)> ConMethodLines(RainExperimentConfig cfg, RainExperimentResult r, ExperimentPlan plan = null)
        {
            var ink = LabTheme.ConInk; var mut = LabTheme.ConMut;
            var list = new List<(string, Color)>();
            if (r != null && r.IsScenarioLab)
            {
                foreach (var a in r.Assumptions) list.Add((a, ink));
                foreach (var k in ResultCriteria.Evaluate(r))
                    if (!string.IsNullOrEmpty(k.Reason)) list.Add(($"基準 {k.Target}：{ProductExplain.Plain(k.Reason)}", mut));
            }
            else if (plan != null && !PlanCandidates.IsLegacy(plan))
            {
                // 組み立て式の実験の実行中（結果ができる前）は、シナリオの説明を出す（雨の実験の説明を出さない）
                list.Add((ExperimentCatalog.Scenario(plan.Scenario)?.Description ?? "", ink));
            }
            else if (cfg.Environment == LabEnvironments.ObstacleCourse)
            {
                list.Add(("衝突：障害物に触れた回数", ink));
                list.Add(("到着の遅れ：案内役の到着から、ロボットが追いつくまでの秒数", ink));
            }
            else if (cfg.Environment == LabEnvironments.FlightDeck)
            {
                list.Add(("安定度 = 100 × (1 − 横揺れの RMS ÷ 0.4 m)", ink));
                list.Add(("着地点のずれ：目標地点の中心からの距離", ink));
            }
            else
            {
                list.Add(("防護率 = 1 − 装置ありで当たった数 ÷ 装置なしで当たった数", ink));
                list.Add(("人は半径 0.22 m・高さ 1.75 m の円筒、雨粒は直線で計算", mut));
            }
            if (r != null) foreach (var l in r.Limits) list.Add(("注意：" + l, LabTheme.ConRed));
            return list;
        }

        /// <summary>要望をどこまで確かめたか／現実にするときの課題（仕様：根拠と不確実性を示す）。</summary>
        void ConRequests(float x, float y, float yMax, ExperimentPlan plan, bool done)
        {
            var dna = App.Current?.Current;
            var items = new List<(string, Color)>();
            if (dna != null)
            {
                var rows = App.RequestRows(dna, plan, out bool derived);
                string Names(IEnumerable<FunctionRow> xs) => string.Join("、", xs.Select(v => v.Need));
                var here = rows.Where(v => v.CoveredHere).ToList();
                var elsewhere = rows.Where(v => v.Verifiable && !v.CoveredHere && v.PlanTitle != null).ToList();
                var none = rows.Where(v => v.Verifiable && !v.CoveredHere && v.PlanTitle == null).ToList();
                var unv = rows.Where(v => !v.Verifiable).ToList();
                if (here.Count > 0) items.Add(($"この実験で{(done ? "確かめた" : "確かめる")}：" + Names(here), LabTheme.ConCy));
                if (elsewhere.Count > 0) items.Add(("別の実験で確かめる：" + Names(elsewhere), LabTheme.ConInk));
                if (none.Count > 0) items.Add(("実験の候補なし：" + Names(none), LabTheme.ConMut));
                if (unv.Count > 0) items.Add(("確かめられない：" + Names(unv), LabTheme.ConMut));
            }
            if (done)
            {
                string cat = dna?.Category;
                string todo = cat == "carrier" ? "人混みや段差での安全、歩道のルール"
                    : cat == "mobility" ? "人を浮かせる電力、転落の安全、法律"
                    : cat == "protection" ? "電池、プロペラの安全、騒音、強風" : null;
                items.Add(("作るときの課題：" + (todo != null ? todo + "、" : "") + "専門家による検証", LabTheme.ConInk));
            }
            ConParas(x, y, 414f, yMax, items);
        }

        // ---------------- S04 実験の条件 ----------------
        const int ConEnvRowsPerPage = 5;

        void BuildC04()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            var cfg = App.TestConfig;
            var dna = App.Current.Current;
            var removed = new List<string>();
            var plan = App.ActivePlan(removed);
            bool legacy = App.PlanIsLegacy;
            var errors = new List<string>();
            if (plan != null) ExperimentPlanJson.Validate(plan, dna, errors);
            // 条件を外して測れなくなった合格条件があれば実行しない（外した基準を除いて合格にしない。2026-12-09）
            if (!legacy && errors.Count == 0)
            {
                var lost = PlanEditor.LostCriteria(App.EditPlan, dna);
                if (lost.Count > 0) errors.Add(LabApp.LostCriteriaText(lost));
            }
            var mods = plan?.Modules ?? new List<PlanModule>();

            c.Dial();
            ConEnvironment(mods, ConTopView(dna, -1));

            // 左上：実験を選ぶ ／ 計算の前提
            c.Plate(LX, 78f, PW, 670f);
            ConTabs(LX, 78f, new[] { "実験を選ぶ", "計算の前提" }, _tabL, i => { _tabL = i; Refresh(); }, "TabL");
            CourseRun preview = null; string fail = null;
            if (!legacy && plan != null)
            {
                // 実行前に同じ計算を走らせる。発明の版と計画が同じなら使い回す
                string key = dna.Id + "#" + dna.Revision + "#" + ExperimentPlanJson.ToJson(plan);
                if (errors.Count == 0 && key == _previewKey) preview = _preview;
                else if (errors.Count == 0)
                {
                    try { preview = ScenarioRunner.RunPlan(dna, plan); _preview = preview; _previewKey = key; }
                    catch (System.ArgumentException e) { fail = e.Message; }
                }
                else fail = errors[0];
            }
            if (_tabL == 0)
            {
                int n = App.PlanOptions.Count;
                // 名前・確かめること・測る項目は切らない（名前は 2 行、ほかは 3 行まで折り返す）。行の高さが変わるので、頁は高さで分ける
                var texts = new List<(string title, string aim, string ms)>();
                for (int i = 0; i < n; i++)
                {
                    var o = App.PlanOptions[i];
                    string aim = o.Aim.Length > 0 ? o.Aim : ExperimentCatalog.Scenario(o.Plan?.Scenario)?.Description ?? "";
                    var ms = o.Plan != null ? PlanEditor.ExpectedMetrics(o.Plan, dna).Where(m => m.Primary).Select(m => m.LabelJa).ToList() : new List<string>();
                    texts.Add((o.Title, aim, ms.Count > 0 ? string.Join("、", ms) : "測れる項目がありません"));
                }
                float Extra((string title, string aim, string ms) t) =>
                    c.NameHeight(t.title, 330f, 21f, true) + c.NameHeight(t.aim, 336f, 16f, false, 3) + c.NameHeight(t.ms, 336f, 16f, false, 3);
                var starts = PageStarts(texts.Select(t => 138f + Extra(t)).ToList(), 612f);
                int pages = starts.Count;
                // 選んだ計画が変わったら、その計画が見える頁にする
                if (App.PlanIndex != _planShownIndex) { _planShownIndex = App.PlanIndex; _planPage = Mathf.Max(0, starts.FindLastIndex(st => st <= App.PlanIndex)); }
                _planPage = Mathf.Clamp(_planPage, 0, pages - 1);
                ConPager(LX, _planPage, pages, () => { _planPage--; Refresh(); }, () => { _planPage++; Refresh(); });
                var (from, to) = PageRange(starts, _planPage, n);
                float y = 132f;
                for (int i = from; i < to; i++)
                {
                    var o = App.PlanOptions[i]; int idx = i; bool sel = i == App.PlanIndex;
                    var t = texts[i];
                    float h = 130f + Extra(t);
                    if (sel) c.SelBox(36f, y, 438f, h); else c.Hit(36f, y, 438f, h, () => App.SelectPlan(idx), "Plan" + i);
                    // 名前の折り返しは太字で決める（選んで太字になっても行の切れ目が変わらないように）
                    var tl = c.NameLayout(t.title, 330f, 21f, true, 2, out float ts);
                    c.PutLines(52f, y + 36f, tl, ts, sel ? LabTheme.ConOr : LabTheme.ConInk, sel);
                    c.T(460f, y + 36f, o.FromAi ? "AI の案" : "標準", 16f, LabTheme.ConMut, anchor: 1);
                    float ry = c.LastBaseline + 38f;
                    c.T(52f, ry, "確かめる", 16f, LabTheme.ConMut); c.Name(128f, ry, 336f, t.aim, 16f, maxLines: 3);
                    ry = c.LastBaseline + 30f;
                    c.T(52f, ry, "測る", 16f, LabTheme.ConMut); c.Name(128f, ry, 336f, t.ms, 16f, maxLines: 3);
                    y += h + 8f;
                }
                if (n == 0) c.T(48f, 170f, "実験の候補がありません", 17f, LabTheme.ConMut);
            }
            else
            {
                var items = new List<(string, Color)>();
                if (legacy && cfg.Environment == LabEnvironments.RainLab)
                    foreach (var s in ModeRules.Evaluate(dna, cfg.Clamped()).Assumptions) items.Add((s, LabTheme.ConInk));
                else if (legacy)
                    foreach (var s in CourseSimulator.Run(dna, cfg).Result.Assumptions) items.Add((s, LabTheme.ConInk));
                else
                {
                    items.Add((ExperimentCatalog.Scenario(plan?.Scenario)?.Description ?? plan?.Scenario, LabTheme.ConInk));
                    if (preview != null) foreach (var s in preview.Result.Assumptions) items.Add((s, LabTheme.ConInk));
                    else if (fail != null) items.Add(("実行できません：" + fail, LabTheme.ConRed));
                }
                ConParas(48f, 136f, 414f, legacy ? 680f : 740f, items);
                if (legacy) c.Button(48f, 690f, 220f, 48f, "使っている数値", App.ShowCoefficients, ConKind.Quiet, 17f);
            }

            ConEnvBox(plan, mods, dna, legacy, cfg);

            // 右下：合格の基準
            var crit = legacy ? (plan != null ? plan.Criteria : new List<PlanCriterion>()) : PlanEditor.EffectiveCriteria(plan, dna);
            string src = legacy ? null : plan.Criteria.Count == 0 ? "出典未確認" : App.SelectedPlan?.FromAi == true ? "AI の案" : null;
            c.Plate(RX, 558f, PW, 190f, "合格の基準", src);
            var lines = new List<(string, Color)>();
            // 実行できない理由は、合格の基準の先頭に全文を出す（前は右下に 30 字で切っていた。2026-12-20）
            if (errors.Count > 0) lines.Add(("実行できません：" + errors[0], LabTheme.ConRed));
            if (!legacy && plan.Scenario == ExperimentCatalog.ApproachDevice)
            {
                var ex = plan.Expect ?? ProgramExpectation.FromProgram(dna);
                lines.Add(("期待：" + (ex != null ? ex.Describe(dna) : "決められません"), LabTheme.ConInk));
            }
            if (crit.Count == 0) lines.Add(("なし", LabTheme.ConMut));
            // 基準の理由は、結果の画面の条件のカードに出す（ここには書かない）
            foreach (var k in crit) lines.Add((PlanText.Criterion(k), LabTheme.ConInk));
            foreach (var s in removed) lines.Add(("外した計測：" + s, LabTheme.ConMut));
            if (preview != null) foreach (var l in preview.Result.Limits.Where(l => !l.StartsWith("合格条件", System.StringComparison.Ordinal) && !IsScopeNote(l))) lines.Add(("注意：" + l, LabTheme.ConRed));
            if (App.PlanRejected.Count > 0) lines.Add(($"使えなかった AI の案 {App.PlanRejected.Count} 件：{App.PlanRejected[0]}", LabTheme.ConMut));
            ConParas(RX + 20f, 606f, 414f, 742f, lines);

            // AI の実験の案が 1 件も無ければ頼み直せる（届かなかった・使えなかった・案を保存する前の発明。135）
            var askAi = App.AiPlansComing ? new List<ConBtn> { new ConBtn("AI の案を作成中", App.AskAiPlans, ConKind.Quiet, 230f, false) }
                : App.CanAskAiPlans ? new List<ConBtn> { new ConBtn("AI に案を頼む", App.AskAiPlans, ConKind.Quiet, 230f) } : null;
            ConFrame(new List<ConBtn> { new ConBtn("編集に戻る", App.BackToEditing, ConKind.Quiet, 170f) },
                new ConBtn("実験を始める", App.StartExperiment, ConKind.Primary, 280f, errors.Count == 0), right: askAi);
        }

        /// <summary>計算で扱わないことの断り書きか（性能を下げる注意ではないので、「計算の前提」だけに出す）。</summary>
        static bool IsScopeNote(string limit) => CourseSimulator.IsScopeNote(limit);

        /// <summary>計器の中に環境を描く：雨（粒の数＝雨量）、風（向きと強さ）。外周のゲージは先頭の条件の値。</summary>
        void ConEnvironment(List<PlanModule> mods, float shieldR)
        {
            var c = _con;
            var rain = mods.FirstOrDefault(m => m.Type == "rain");
            if (rain != null && rain.Params.TryGetValue("intensity", out float mm))
            {
                uint seed = 7u;
                float Rnd() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
                int n = Mathf.RoundToInt(mm * 5f);
                for (int i = 0; i < n; i++)
                {
                    float r = Mathf.Sqrt(Rnd()) * 205f, a = Rnd() * 360f;
                    if (r < shieldR + 4f) continue; // 防ぐ範囲の中には描かない
                    c.G.Disc(ConsoleLayer.Pol(r, a), 2.4f, VecGraphic.Soft(LabTheme.ConCy, 0.7f));
                }
            }
            var wind = mods.FirstOrDefault(m => m.Type == "wind");
            if (wind != null && wind.Params.TryGetValue("speed", out float speed) && wind.Params.TryGetValue("directionDeg", out float deg) && speed > 0f)
            {
                // 風は deg の向きへ吹く（0°＝前＝上）。風上の側に三角を置き、中心へ向ける
                float rad = deg * Mathf.Deg2Rad;
                var u = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)); var v = new Vector2(-u.y, u.x);
                var tip = ConsoleLayer.C - u * 150f;
                c.G.Poly(LabTheme.ConOr, tip, tip - u * 34f + v * 20f, tip - u * 34f - v * 20f);
                foreach (float off in new[] { -64f, 64f })
                {
                    var s = ConsoleLayer.C - u * 204f + v * off; var e = s + u * (24f + speed * 9f);
                    c.G.Dashed(s, e, 2.5f, LabTheme.ConOr, 14f, 8f);
                    c.G.Poly(LabTheme.ConOr, e + u * 4f, e - u * 12f + v * 8f, e - u * 12f - v * 8f);
                }
                c.Dirs(); // 風の向きを前後左右で読めるように
            }
            var first = mods.FirstOrDefault(m => ExperimentCatalog.Module(m.Type) != null && m.Params.Count > 0);
            if (first == null) { c.Gauge(null, 100f); c.BigWord("条件なし", null); return; }
            var info = ExperimentCatalog.Module(first.Type);
            var p = info.Params.First(x => first.Params.ContainsKey(x.Key));
            float val = first.Params[p.Key];
            c.Gauge(val - p.Min, Mathf.Max(1e-6f, p.Max - p.Min));
            c.BigNumber(val.ToString(p.Integer ? "0" : "0.##", System.Globalization.CultureInfo.InvariantCulture), p.Unit, p.LabelJa);
        }

        /// <summary>右上：環境（条件ごとの値、足す・外す、シード）。</summary>
        void ConEnvBox(ExperimentPlan plan, List<PlanModule> mods, InventionDna dna, bool legacy, RainExperimentConfig cfg)
        {
            var c = _con;
            const float RX = ConsoleLayer.RX, PW = ConsoleLayer.PW;
            c.Plate(RX, 78f, PW, 468f, "環境");
            // 行：環境モジュールの値と、動きの手順の実験では期待の値（距離・開き・時間の割合）
            var rows = new List<(string group, string label, string value, string key, System.Action<int> step, string removeMod)>();
            foreach (var m in mods)
            {
                var info = ExperimentCatalog.Module(m.Type);
                if (info == null) continue;
                bool first = true;
                foreach (var p in info.Params.Where(x => m.Params.ContainsKey(x.Key)))
                {
                    float v = m.Params[p.Key];
                    string value = m.Type == "wind" && p.Key == "directionDeg" ? DirJa(v) : PlanText.FormatParam(p, v);
                    string mod = m.Type, key = p.Key;
                    rows.Add((first ? info.LabelJa : null, p.LabelJa, value, key, d => App.StepPlanParam(mod, key, d), first && !legacy ? mod : null));
                    first = false;
                }
            }
            if (!legacy)
            {
                bool firstExpect = true;
                foreach (var (key, label, value) in PlanEditor.ExpectRows(plan, dna))
                {
                    string k = key;
                    rows.Add((firstExpect ? "期待" : null, label, value, "Ex_" + key, d => App.StepExpect(k, d), null));
                    firstExpect = false;
                }
            }
            // 条件の名前は切らない：左の列（136 px）に入らなければ 2 行にし、その行は高くする。頁は高さで分ける
            const float NameW = 136f;
            float RowH((string group, string label, string value, string key, System.Action<int> step, string removeMod) r) =>
                64f + (r.group != null ? c.NameHeight(r.group, NameW, 17f, true) : 0f) + c.NameHeight(r.label, NameW, 16f);
            var starts = PageStarts(rows.Select(RowH).ToList(), ConEnvRowsPerPage * 64f);
            int pages = starts.Count;
            _modulePage = Mathf.Clamp(_modulePage, 0, pages - 1);
            ConPager(RX, _modulePage, pages, () => { _modulePage--; Refresh(); }, () => { _modulePage++; Refresh(); });
            if (rows.Count == 0) c.T(RX + 20f, 160f, "条件なし", 16f, LabTheme.ConMut);
            var (from, to) = PageRange(starts, _modulePage, rows.Count);
            float y = 124f;
            for (int ri = from; ri < to; ri++)
            {
                var row = rows[ri];
                bool first = row.group != null;
                var step = row.step;
                float ly = y + 38f;
                if (first) { c.Name(RX + 20f, y + 24f, NameW, row.group, 17f, bold: true); ly = c.LastBaseline + 24f; }
                c.Name(RX + 20f, ly, NameW, row.label, 16f, LabTheme.ConMut);
                c.Tri(RX + 156f, y + 8f, -1, () => step(-1), name: "St_" + row.key);
                c.Name(RX + 262f, y + 40f, 112f, row.value, row.value.Length > 7 ? 17f : 22f, LabTheme.ConCy, bold: true, anchor: 0);
                c.Tri(RX + 320f, y + 8f, +1, () => step(+1), name: "St_" + row.key);
                if (row.removeMod != null)
                {
                    string mod = row.removeMod;
                    bool can = PlanEditor.CanRemove(App.EditPlan, mod);
                    c.Button(RX + 374f, y + 10f, 66f, 44f, can ? "外す" : "必須", () => App.RemovePlanModule(mod), ConKind.Quiet, 16f, can);
                }
                y += RowH(row);
            }
            // 下の帯：条件を足す、シード、初期値
            if (!legacy)
            {
                var addable = PlanEditor.Addable(App.EditPlan, dna);
                if (addable.Count > 0) c.T(RX + 20f, 482f, "足す", 16f, LabTheme.ConMut);
                if (addable.Count <= 3)
                {
                    int i = 0;
                    foreach (var type in addable)
                    {
                        string t = type;
                        c.Button(RX + 66f + i++ * 126f, 452f, 120f, 44f, ExperimentCatalog.Module(type).LabelJa, () => App.AddPlanModule(t), ConKind.Quiet, 16f);
                    }
                }
                else
                {
                    // 4 つ以上あるときは 2 つずつ ◀ ▶ で送る（前は 3 つまでで、残りは出していなかった。2026-12-20）
                    int addPages = (addable.Count + 1) / 2;
                    _addPage = Mathf.Clamp(_addPage, 0, addPages - 1);
                    c.Tri(RX + 58f, 450f, -1, () => { _addPage--; _pageNonce++; Refresh(); }, enabled: _addPage > 0, name: "AddPage");
                    int i = 0;
                    foreach (var type in addable.Skip(_addPage * 2).Take(2))
                    {
                        string t = type;
                        c.Button(RX + 110f + i++ * 146f, 452f, 140f, 44f, ExperimentCatalog.Module(type).LabelJa, () => App.AddPlanModule(t), ConKind.Quiet, 16f);
                    }
                    c.Tri(RX + 400f, 450f, +1, () => { _addPage++; _pageNonce++; Refresh(); }, enabled: _addPage < addPages - 1, name: "AddPage");
                }
            }
            c.T(RX + 20f, 530f, $"条件の番号 {cfg.Seed}", 16f, LabTheme.ConMut);
            c.Button(RX + 150f, 500f, 100f, 44f, "変える", App.NewSeed, ConKind.Quiet, 16f);
            if (!legacy) c.Button(RX + 290f, 500f, 150f, 44f, "初期値に戻す", App.ResetPlan, ConKind.Quiet, 16f);
        }

        /// <summary>REALITY の前提係数と出典（値・幅・確度）。S04 から開く。</summary>
        void BuildCCoefficients()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, RX = ConsoleLayer.RX, PW = ConsoleLayer.PW, TW = 1062f;
            var model = RealityModel.Default;
            int pages = Mathf.Max(1, App.CoefficientPageCount);
            int page = Mathf.Clamp(App.CoefficientPage, 0, pages - 1);
            c.Plate(LX, 78f, TW, 670f, "数値と出典");
            ConPager(LX, page, pages, () => App.StepCoefficientPage(-1), () => App.StepCoefficientPage(+1), TW);
            // 行の高さは出典の行数で変わる（出典は切らずに折り返す）。板の下の端（740）までに収める（2026-12-20）
            var rows = model.Coefficients.Skip(page * LabApp.CoefficientsPerPage).Take(LabApp.CoefficientsPerPage).ToList();
            var extra = rows.Select(k => c.ParaHeight(k.Source, TW - 48f, 16f)).ToList();
            float baseH = Mathf.Min(82f, (610f - extra.Sum()) / Mathf.Max(1, rows.Count));
            float y = 130f;
            for (int i = 0; i < rows.Count; i++)
            {
                var k = rows[i]; float rowH = baseH + extra[i];
                c.G.Rect(LX + 8f, y, TW - 16f, rowH - 6f, VecGraphic.Soft(LabTheme.ConCy, 0.05f));
                string range = Mathf.Approximately(k.Min, k.Max) ? "固定" : k.FormatValue(k.Min) + "〜" + k.FormatValue(k.Max);
                c.Name(LX + 24f, y + 27f, 430f, k.LabelJa, 18f, bold: true, maxLines: 1);
                c.T(LX + 470f, y + 27f, k.FormatValue(k.Value), 19f, LabTheme.ConCy, bold: true);
                c.T(LX + 640f, y + 27f, range, 16f, LabTheme.ConMut);
                // 出典は板の幅いっぱいに置き、入らなければ折り返す（切らない）
                c.Para(LX + 24f, y + 52f, TW - 48f, k.Source, 16f, LabTheme.ConMut);
                bool sure = k.Status == "standard", soft = k.Status == "tuning" || k.Status == "design";
                c.T(LX + TW - 24f, y + 27f, model.StatusLabel(k.Status), 16f, sure ? LabTheme.ConCy : soft ? LabTheme.ConMut : LabTheme.ConInk, bold: true, anchor: 1);
                y += rowH;
            }
            c.Plate(RX, 78f, PW, 400f, "計算式");
            ConParas(RX + 20f, 130f, 414f, 470f, new[]
            {
                ("総重量 = 本体 + 覆いの面積 × 面密度 + 電池", LabTheme.ConInk),
                ("風荷重 F = ½ρ Cd A v²", LabTheme.ConInk),
                ("必要推力 T = √(重さ² + F²)", LabTheme.ConInk),
                ("電力 = T^1.5 ÷ √(2ρA) ÷ (FM × 駆動効率) + 制御電力", LabTheme.ConInk),
                ("稼働時間 = 電池容量 ÷ 電力", LabTheme.ConInk),
            });
            c.Plate(RX, 490f, PW, 258f, "確度の内訳");
            var st = new List<(string, Color)>();
            st.Add((string.Join("　", new[] { "standard", "literature", "design", "estimate", "tuning" }.Select(x => $"{model.StatusLabel(x)} {model.CountStatus(x)} 件")), LabTheme.ConInk));
            ConParas(RX + 20f, 540f, 414f, 742f, st);
            ConFrame(new List<ConBtn> { new ConBtn("条件に戻る", App.HideCoefficients, ConKind.Quiet, 170f) }, null);
        }

        static readonly System.Text.RegularExpressions.Regex HintRequest = new System.Text.RegularExpressions.Regex(@"→\s*「([^」]{1,60})」");

        // ---------------- S05 結果・実験中 ----------------
        void BuildC05()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            var cfg = App.TestConfig.Clamped();
            var dna = App.Current.Current;
            if (App.Sm.State == LabState.RunningTest) { BuildC05Running(cfg, dna); return; }
            var r = App.LastResult;
            if (r == null) { ConFrame(new List<ConBtn>(), new ConBtn("編集して改良する", App.ImproveAndRetest, ConKind.Primary, 300f)); return; }
            // 合格・不合格・合否なし（合格の基準が無い実験。2026-12-27、D-120）
            bool ok = r.Verdict == true, ng = r.Verdict == false;
            Color vc = ok ? LabTheme.ConCy : ng ? LabTheme.ConRed : LabTheme.ConInk;
            string verdictText = ok ? "✓ 合格" : ng ? "× 不合格" : "合否なし";

            c.Dial();
            ConTopView(dna, -1);
            var g = ResultCriteria.Headline(r);
            if (g != null)
            {
                float? prev = null; string prevLabel = null;
                var pg = ResultCriteria.Headline(App.BaselineResult);
                if (!g.YesNo && pg != null && pg.Key == g.Key) { prev = pg.Value; prevLabel = $"Rev.{App.BaselineResult.Revision} {pg.ValueText}"; }
                string pass = g.Pass.HasValue && !g.YesNo ? $"目安 {g.Pass.Value:0.##}{(g.Unit == "%" ? " %" : g.Unit)}{(g.LowerIsBetter ? " 以下" : "")}" : null;
                // 合否は、色（水色・赤）・形（✓ ×）・言葉の3つで示す
                c.Gauge(g.YesNo ? (float?)null : g.Value, g.Max, g.YesNo ? null : g.Pass, pass, prev, prevLabel, vc);
                var num = c.T(ConsoleLayer.C.x, 684f, g.YesNo || string.IsNullOrEmpty(g.Unit) ? g.ValueText : $"{g.ValueText}<size=40%> {g.Unit}</size>", g.YesNo ? 52f : 72f, vc, bold: true, anchor: 0, halo: true);
                num.characterSpacing = -2f;
                string gap = ng && g.HasCriterion && !g.Passed && !g.YesNo && g.Pass.HasValue ? $"　あと {Mathf.Abs(g.Pass.Value - g.Value):0.#} {g.Unit}" : "";
                c.T(ConsoleLayer.C.x, 738f, verdictText + $"<size=70%>　{g.LabelJa}{gap}</size>", 28f, vc, bold: true, anchor: 0, halo: true);
            }
            else { c.Gauge(null, 100f); c.T(ConsoleLayer.C.x, 700f, verdictText, 34f, vc, bold: true, anchor: 0, halo: true); }

            // 左上：結果 ／ 計算の前提
            c.Plate(LX, 78f, PW, 468f);
            ConTabs(LX, 78f, new[] { "結果", "計算の前提" }, _tabL, i => { _tabL = i; Refresh(); }, "TabL");
            if (_tabL == 1) ConParas(48f, 136f, 414f, 540f, ConMethodLines(r.Config ?? cfg, r));
            else if (r.IsRain) ConRainHits(r);
            else ConCriteria(r, ok);

            // 左下：この実験の条件
            var plan = ResultCriteria.PlanOf(r);
            // 「簡易モデルの参考値」は、結果の画面でここだけに出す（仕様 8 章）
            c.Plate(LX, 558f, PW, 190f, "この実験の条件", $"簡易モデルの参考値　Rev.{r.Revision}");
            // 偶然で決まる所（雨粒の位置・障害物の置き方・風の揺れ）を変えて計算し直した結果（2026-12-03。乱数で変わらない実験は出さない）
            var sweep = App.SweepFor(r, out bool sweeping);
            var condLines = new List<(string, Color)> { (NoBreakValues(r.DescribeConditions()), LabTheme.ConInk) };
            // 係数の幅（悲観の値）で計算し直した 3 段の合否（2026-12-07。入り切らないときは、偶然の幅の行より先に残す）
            var coef = App.CoefRangeFor(r, out bool coefBusy);
            string coefLine = coefBusy ? null : coef?.Line();
            Color coefCol = coef?.Level != CoefficientRangeResult.Robust ? LabTheme.ConMut : LabTheme.ConInk;
            if (!sweeping && sweep != null) condLines.Add(($"くり返し {sweep.Runs} 回のうち {sweep.Passed} 回合格", LabTheme.ConInk));
            if (coefLine != null) condLines.Add((coefLine, coefCol));
            if (!sweeping && sweep != null && !string.IsNullOrEmpty(sweep.MetricLabel))
            {
                string Val(float v) => (sweep.Ratio ? v * 100f : v).ToString(sweep.Format, System.Globalization.CultureInfo.InvariantCulture);
                condLines.Add(($"{sweep.MetricLabel} {Val(sweep.Min)}〜{Val(sweep.Max)}{(string.IsNullOrEmpty(sweep.Unit) ? "" : " " + sweep.Unit)}", LabTheme.ConMut));
            }
            ConParas(48f, 606f, 414f, 742f, condLines, 17f);

            // 右上：次の一手 ／ 要望の確認
            c.Plate(RX, 78f, PW, 468f);
            ConTabs(RX, 78f, new[] { "次に変えるところ", "要望の確認" }, _tabR, i => { _tabR = i; Refresh(); }, "TabR");
            if (_tabR == 1) ConRequests(RX + 20f, 136f, 540f, plan, true);
            else
            {
                bool hasTimeline = r.Timeline.Count > 0;
                // 案のカード（案の文は 262 px に折り返し、右に押すボタン、下に計算し直した結果）と段落を積む。
                // 変更をいくつも重ねた長い案は、文を横いっぱいに置き、その下に結果の文とボタンを並べる（2026-12-27）。
                // 文は切らない。入りきらなければ右下の ◀ ▶ で送る（前は依頼の文や動きの記録を 1 行で切り、「ほか」でまとめていた。2026-12-20）
                var blocks = new List<(float h, System.Action<float> draw)>();
                void Card(string title, bool bold, string button, UnityAction act, string detail, Color detailCol)
                {
                    var tl = c.Lines(title, 262f, 17f, bold);
                    if (string.IsNullOrEmpty(detail))
                    {
                        blocks.Add((Mathf.Max(18f + (tl.Count - 1) * 17f * ConsoleLayer.Lead + 8f, 46f) + 18f, yy =>
                        {
                            c.PutLines(RX + 20f, yy + 18f, tl, 17f, LabTheme.ConInk, bold);
                            c.Button(RX + 290f, yy, 144f, 46f, button, act, ConKind.Warm, 16f);
                        }));
                        return;
                    }
                    if (tl.Count > 2)
                    {
                        tl = c.Lines(title, 414f, 17f, bold);
                        float by = 18f + (tl.Count - 1) * 17f * ConsoleLayer.Lead + 14f;
                        blocks.Add((by + Mathf.Max(46f, 20f + c.NameHeight(detail, 254f, 16f, false, 5) + 8f) + 18f, yy =>
                        {
                            c.PutLines(RX + 20f, yy + 18f, tl, 17f, LabTheme.ConInk, bold);
                            c.Button(RX + 290f, yy + by, 144f, 46f, button, act, ConKind.Warm, 16f);
                            c.Name(RX + 20f, yy + by + 20f, 254f, detail, 16f, detailCol, maxLines: 5);
                        }));
                        return;
                    }
                    float titleBottom = 18f + (Mathf.Max(1, tl.Count) - 1) * 17f * ConsoleLayer.Lead;
                    float dy = Mathf.Max(titleBottom, 40f) + 30f;
                    float h = dy + c.NameHeight(detail, 414f, 16f, false, 4) + 18f;
                    blocks.Add((h, yy =>
                    {
                        c.PutLines(RX + 20f, yy + 18f, tl, 17f, LabTheme.ConInk, bold);
                        c.Button(RX + 290f, yy, 144f, 46f, button, act, ConKind.Warm, 16f);
                        c.Name(RX + 20f, yy + dy, 414f, detail, 16f, detailCol, maxLines: 4);
                    }));
                }
                // 失敗したとき：計算し直して合格すると確かめた改良の案（押すと新しい版にして、同じ条件でもう一度実験する）
                var fixes = App.FixesFor(r, out bool fixing, out var limit);
                for (int i = 0; i < fixes.Count && i < FixSuggestions.MaxShown; i++)
                {
                    int idx = i;
                    Card(fixes[i].Title, true, "この案で再実験", () => App.ApplyFixAndRetest(idx), fixes[i].Detail, fixes[i].PassesAll ? LabTheme.ConCy : LabTheme.ConMut);
                }
                // 依頼の文（→「…」）が付いた案は、押すと編集の画面の改良の欄に入る
                bool anyHint = fixing || limit != null;
                if (fixing) blocks.AddRange(ParaBlocks(RX + 20f, 414f, "改良の案を計算しています", LabTheme.ConMut, 17f, 178f));
                else if (limit != null)
                {
                    // どう変えても合格に届かないとき：理由と、別の仕組みで設計を頼む文
                    blocks.AddRange(ParaBlocks(RX + 20f, 414f, "この仕組みでは合格に届きません", LabTheme.ConRed, 17f, 178f, 2f));
                    blocks.AddRange(ParaBlocks(RX + 20f, 414f, limit.Reason, LabTheme.ConInk, 17f, 178f, 14f));
                    string ask = limit.Request;
                    Card("別の仕組み：" + limit.Alternative, true, "この案で設計", () => App.DesignAnotherWay(ask), null, LabTheme.ConMut);
                }
                else if (fixes.Count == 0)
                foreach (var h in App.ImprovementHints(r).Take(hasTimeline ? 1 : 2))
                {
                    anyHint = true;
                    var m = HintRequest.Match(h);
                    if (!m.Success) { blocks.AddRange(ParaBlocks(RX + 20f, 414f, h, LabTheme.ConInk, 17f, 178f)); continue; }
                    string req = m.Groups[1].Value;
                    Card(h.Substring(0, m.Index).Trim(), false, "この依頼で改良", () => App.ImproveWithRequest(req), "依頼：" + req, LabTheme.ConMut);
                }
                if (fixes.Count == 0 && !fixing && hasTimeline)
                {
                    // 動作プログラムが動いた順（仕様 28.9）。全部の段を出す
                    var tl = r.Timeline.Where(t => !t.Contains(" set_flag ")).Select(t => ProgramText.TimelineLine(t, dna)).ToList();
                    blocks.AddRange(ParaBlocks(RX + 20f, 414f, $"動作 {r.Timeline.Count(t => t.Contains(" start "))} 回：" + string.Join(" → ", tl), LabTheme.ConMut, 17f, 178f));
                }
                if (fixes.Count == 0 && !anyHint && !hasTimeline) blocks.AddRange(ParaBlocks(RX + 20f, 414f, "改善案はありません", LabTheme.ConMut, 17f, 178f));
                ConBlocks("nextstep", 140f, 398f, blocks, new Rect(RX, 78f, PW, 468f), RX + 20f + 414f);
                c.Button(RX + 20f, 406f, 203f, 56f, "同じ条件でもう一度", App.RerunSameConditions, ConKind.Normal, 18f);
                c.Button(RX + 231f, 406f, 203f, 56f, "条件を変える", App.ChangeConditions, ConKind.Normal, 18f);
                if (!ng) c.Button(RX + 20f, 474f, 414f, 56f, "編集して改良する", App.ImproveAndRetest);
                else c.Button(RX + 20f, 474f, 414f, 56f, "保存して終わる", App.Save);
            }

            // 右下：前の版と比べる
            RainExperimentResult a = null, b = null; string head = "前の版と比べる", pair = null;
            if (App.BaselineResult != null) { a = App.BaselineResult; b = r; pair = $"Rev.{a.Revision} → Rev.{r.Revision}"; }
            bool modelChanged = a != null && a.ModelVersion != b.ModelVersion;
            var rows = new List<(float h, System.Action<float> draw)>();
            if (a != null)
            {
                // 計測の名前は切らずに折り返す。入りきらなければ見出しの右の ◀ ▶ で送る（前は 4 件までで、名前も切っていた。2026-12-20）
                foreach (var m in ExperimentComparer.Compare(a, b))
                {
                    string ba = $"{m.Before} → {m.After}", label = m.Label, verdict = m.Verdict;
                    float lw = 356f - c.Width(ba, 16f) - 12f - 20f;
                    float extra = c.NameHeight(label, lw, 16f);
                    rows.Add((30f + extra, yy =>
                    {
                        c.Name(RX + 20f, yy + 22f, lw, label, 16f, LabTheme.ConMut);
                        c.T(RX + 356f, yy + 22f, ba, 16f, anchor: 1);
                        c.T(RX + 434f, yy + 22f, verdict, 16f, verdict == "改善" ? LabTheme.ConCy : verdict == "悪化" ? LabTheme.ConRed : LabTheme.ConMut, bold: true, anchor: 1);
                    }));
                }
            }
            float cmpMax = modelChanged ? 724f : 744f, cmpY = 604f;
            // 頁に分けるときは、送りを見出しの右に置き、版の組（Rev.1 → Rev.3）は板の中の1行目に移す
            bool cmpPaged = rows.Sum(rw => rw.h) > cmpMax - cmpY + 0.5f;
            c.Plate(RX, 558f, PW, 190f, head, cmpPaged ? null : pair);
            if (modelChanged) c.T(RX + 20f, 742f, "計算方法が変わる前後の比較です", 16f, LabTheme.ConMut);
            if (a != null)
            {
                if (cmpPaged) { c.T(RX + 20f, cmpY + 22f, pair, 16f, LabTheme.ConMut); cmpY += 30f; }
                ConBlocks("compare", cmpY, cmpMax, rows, new Rect(RX, 558f, PW, 190f), RX + 434f);
            }
            else ConParas(RX + 20f, 610f, 414f, 742f, new[] { ("まだありません", LabTheme.ConMut) });

            // 不合格なら改良を主役に、それ以外は保存を主役にする
            ConFrame(new List<ConBtn>(), !ng ? new ConBtn("保存する", App.Save, ConKind.Primary, 300f) : new ConBtn("編集して改良する", App.ImproveAndRetest, ConKind.Primary, 300f),
                right: new List<ConBtn> { new ConBtn("製品の説明", OpenExplain, ConKind.Quiet, 170f) });
        }

        void BuildC05Running(RainExperimentConfig cfg, InventionDna dna)
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            var rp = App.RunningPlan; bool lab = rp != null;
            c.Dial(orbit: false);
            ConTopView(dna, -1);
            c.Gauge(null, 100f);
            _liveArc = c.LiveArc();
            c.BigWord("実験中", lab ? PlanCandidates.ScenarioLabel(rp.Scenario) : LabEnvironments.LabelJa(cfg.Environment), LabTheme.ConCy);

            c.Plate(LX, 78f, PW, 468f, "いまの計測");
            _liveText = c.TBox(48f, 136f, 414f, 400f, "", 22f);
            _liveText.overflowMode = TextOverflowModes.Overflow;
            c.Plate(LX, 558f, PW, 190f, "この実験の条件");
            ConParas(48f, 606f, 414f, 742f, new[] { (NoBreakValues(lab ? PlanText.Describe(rp) : cfg.Describe()), LabTheme.ConInk) }, 17f);
            c.Plate(RX, 78f, PW, 468f, "要望の確認");
            ConRequests(RX + 20f, 136f, 540f, rp ?? ExperimentPlan.FromConfig(App.TestConfig), false);
            ConFrame(new List<ConBtn> { new ConBtn("記録せずに停止", App.StopExperiment, ConKind.Normal, 260f) }, null);
            UpdateLive();
        }

        /// <summary>雨の実験：当たった場所ごとの粒の数と割合。</summary>
        void ConRainHits(RainExperimentResult r)
        {
            var c = _con;
            int total = r.HeadHits + r.UpperHits + r.LowerHits;
            c.T(462f, 112f, $"{r.Config.DurationSec:0} 秒で {total} 粒", 17f, LabTheme.ConMut, anchor: 1);
            var parts = new[] { ("頭", r.HeadHits), ("上半身", r.UpperHits), ("下半身", r.LowerHits) };
            for (int i = 0; i < parts.Length; i++)
            {
                var (name, n) = parts[i];
                float y = 136f + i * 100f;
                float share = total > 0 ? (float)n / total : 0f;
                Color col = n == 0 ? LabTheme.ConMut : LabTheme.ConCy;
                c.T(52f, y + 24f, name, 19f);
                var num = c.T(52f, y + 70f, n.ToString(), 44f, col, bold: true);
                c.T(52f + num.preferredWidth + 8f, y + 70f, "粒", 17f, LabTheme.ConMut);
                c.T(460f, y + 70f, $"{Mathf.RoundToInt(share * 100f)}%", 26f, col, bold: true, anchor: 1);
                c.SegBar(52f, y + 78f, 408f, 14f, 40, Mathf.RoundToInt(share * 40f), LabTheme.ConCy);
            }
            var lines = new[]
            {
                ("装置なしで当たる数", $"{r.BaselineHits} 粒"),
                ("キャノピーで遮った数", $"{r.Blocked} 粒"),
                ("風による装置のずれ", $"{r.DriftM:0.00} m" + (r.CanHoldPosition ? "" : "　位置を保てない")),
                ("消費エネルギー", r.EnergyWh.HasValue ? $"{r.EnergyWh.Value:0.000} Wh ／ 約 {r.RuntimeMinutes ?? 0:0} 分" : "—"),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                c.T(52f, 458f + i * 25f, lines[i].Item1, 16f, LabTheme.ConMut);
                c.T(460f, 458f + i * 25f, lines[i].Item2, 16f, anchor: 1);
            }
        }

        /// <summary>合格条件ごとの判定と、そのほかの計測値。</summary>
        void ConCriteria(RainExperimentResult r, bool ok)
        {
            var c = _con;
            var checks = ResultCriteria.Evaluate(r);
            int passedN = checks.Count(k => k.Passed);
            // 条件はすべて満たしたのに不合格（積荷を運べない・電池切れなど）のときは、その理由を出す
            string why = checks.Count == 0 ? "合格の基準なし" : ok || passedN < checks.Count ? null
                : r.Limits.FirstOrDefault(l => !IsScopeNote(l)) ?? "ほかの条件を満たしません";
            float y = 136f;
            if (why != null) { c.Name(48f, 152f, 414f, why, 16f, checks.Count == 0 ? LabTheme.ConMut : LabTheme.ConRed); y = c.LastBaseline + 14f; }
            var dnaNow = App.Current?.Current;
            // 条件ごとのカード（目標・理由は切らずに折り返す）と、そのほかの計測値。入りきらなければ頁で送る（前は 4 件までで、残りは出していなかった）
            var blocks = new List<(float h, System.Action<float> draw)>();
            foreach (var k in checks)
            {
                var guide = SafetyCriteria.LooserDefault(k.Criterion, dnaNow);
                float? measured = guide != null ? ResultCriteria.ValueOf(r, k.Metric) : null;
                string sub = ""; Color subCol = LabTheme.ConMut;
                if (guide != null)
                {
                    // 安全と体の負担の計測で、AI の基準がアプリの既定の目安より緩いときは、理由の代わりに既定の目安と、それを満たすかを出す（2026-12-03）
                    var gi = ExperimentCatalog.Metric(guide.Metric);
                    string gv = $"{(guide.Op == ">=" ? "≥" : "≤")} {MetricText.Value(gi, guide.Value).Trim()}";
                    bool meets = measured.HasValue && guide.Check(measured.Value);
                    sub = $"アプリの目安 {gv}：{(!measured.HasValue ? "測れず" : meets ? "達成" : "未達")}";
                    subCol = measured.HasValue && !meets ? LabTheme.ConRed : LabTheme.ConMut;
                }
                string goal = MetricText.Goal(k.Criterion);
                string status = !k.Measured ? "測れず" : k.Passed ? "✓ 達成" : "× 未達";
                float tw = 460f - c.Width(k.Actual, 20f, true) - 16f - 52f, sw = 460f - c.Width(status, 16f, true) - 16f - 52f;
                float extra = c.NameHeight(goal, tw, 17f) + c.NameHeight(sub, sw, 16f, false, 3);
                var kk = k;
                if (sub.Length == 0)
                {
                    // 目標・計測した値・判定を 1 行に並べる
                    Color statusCol = !kk.Measured ? LabTheme.ConMut : kk.Passed ? LabTheme.ConCy : LabTheme.ConRed;
                    float statusW = c.Width(status, 16f, true) + 14f, targetW = 460f - statusW - c.Width(k.Actual, 20f, true) - 16f - 52f;
                    float more = c.NameHeight(goal, targetW, 17f);
                    blocks.Add((46f + more, yy =>
                    {
                        c.G.Rect(36f, yy, 438f, 42f + more, VecGraphic.Soft(LabTheme.ConCy, 0.05f));
                        c.Name(52f, yy + 28f, targetW, goal, 17f);
                        c.T(460f - statusW, yy + 28f, kk.Actual, 20f, kk.Measured ? LabTheme.ConCy : LabTheme.ConMut, bold: true, anchor: 1);
                        c.T(460f, yy + 28f, status, 16f, statusCol, bold: true, anchor: 1);
                    }));
                    continue;
                }
                blocks.Add((62f + extra, yy =>
                {
                    c.G.Rect(36f, yy, 438f, 58f + extra, VecGraphic.Soft(LabTheme.ConCy, 0.05f));
                    c.Name(52f, yy + 25f, tw, goal, 17f);
                    float sy = c.LastBaseline + 23f;
                    c.Name(52f, sy, sw, sub, 16f, subCol, maxLines: 3);
                    c.T(460f, yy + 25f, kk.Actual, 20f, kk.Measured ? LabTheme.ConCy : LabTheme.ConMut, bold: true, anchor: 1);
                    c.T(460f, sy, status, 16f, !kk.Measured ? LabTheme.ConMut : kk.Passed ? LabTheme.ConCy : LabTheme.ConRed, bold: true, anchor: 1);
                }));
            }
            var judged = new HashSet<string>(checks.Select(k => k.Metric));
            var others = r.Metrics.Where(m => !judged.Contains(m.Key)).OrderBy(m => m.Primary ? 0 : 1).ToList();
            if (others.Count > 0)
            {
                blocks.Add((30f, yy => c.T(52f, yy + 22f, "そのほかの計測値", 16f, LabTheme.ConMut)));
                foreach (var m in others)
                {
                    string label = m.LabelJa, disp = m.Display;
                    float lw = 460f - c.Width(disp, 16f) - 16f - 52f;
                    float extra = c.NameHeight(label, lw, 16f);
                    blocks.Add((26f + extra, yy => { c.Name(52f, yy + 20f, lw, label, 16f); c.T(460f, yy + 20f, disp, 16f, LabTheme.ConCy, anchor: 1); }));
                }
            }
            ConBlocks("criteria", y, 540f, blocks, new Rect(ConsoleLayer.LX, 78f, ConsoleLayer.PW, 468f), ConsoleLayer.LX + 434f);
        }
    }
}
