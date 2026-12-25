using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace ImpossibleLab
{
    /// <summary>輪の計器コンソール：上下の帯（全画面で共通）、計器の中の図、S03 編集。</summary>
    public sealed partial class LabUI
    {
        ConsoleLayer _con;
        string _selParam;   // S03 で選んでいる性能の値（"機能/キー"）。オレンジで示す

        /// <summary>S04 から開く、REALITY の前提係数の一覧を出しているか。</summary>
        bool ShowingCoefficients =>
            App.Sm.State == LabState.ConfiguringTest && App.TestConfig.Mode == LabModes.Reality && App.CoefficientPage >= 0 && RealityModel.Default != null;

        struct ConBtn
        {
            public string Label; public UnityAction OnClick; public ConKind Kind; public float W, Size; public bool Disabled;
            public ConBtn(string label, UnityAction onClick, ConKind kind = ConKind.Normal, float w = 132f, bool enabled = true, float size = 0f)
            { Label = label; OnClick = onClick; Kind = kind; W = w; Disabled = !enabled; Size = size; }
        }

        static readonly string[] ConStages = { "指示", "設計", "編集", "実験", "結果", "保存" };

        // ---------------- 枠（上の帯・下の帯） ----------------
        // 上の帯：名前、今どの段階か（押せない表示）、保存した発明・設定、つながり。
        // 下の帯：左に操作（3つまで。編集の画面だけ、版の操作を足して4つ）、真ん中に主役のボタン、右に補助の操作。ボタンの間は 20 mm あける。
        // nav は前の形（段階を押して移る）の名残で、使わない。
        void ConFrame(IList<ConBtn> left, ConBtn? primary, Dictionary<int, UnityAction> nav = null, IList<ConBtn> right = null)
        {
            var c = _con;
            int cur = StepIndex();
            // 名前の前に、LAB と LIBRARY で共通のマーク（発明台の橙の輪と水色のひし形。docs/design/logo/mark.svg と同じ比率）。
            // 中心の高さは、大文字の真ん中（基準線 46 から字の高さの半分ほど上）
            var mk = new Vector2(53f, 38f);
            c.G.Circle(mk, 11.5f, 2.5f, LabTheme.ConOr);
            c.G.Poly(LabTheme.ConCy, mk + new Vector2(0f, -5.5f), mk + new Vector2(5.5f, 0f), mk + new Vector2(0f, 5.5f), mk + new Vector2(-5.5f, 0f));
            var title = c.T(76f, 46f, "IMPOSSIBLE LAB", 22f, bold: true);
            // 段階の表示の幅（名前が長いときは、この分だけ右へ寄せる）
            float stagesW = -26f;
            for (int i = 0; i < ConStages.Length; i++) stagesW += c.Width(ConStages[i], i == cur ? 19f : 17f, i == cur) + 26f;
            float sx = 664f;
            if (App.Current != null && cur > 0 && cur < 5)
            {
                var dna = App.Current.Current;
                float nx = Mathf.Max(248f, 76f + title.preferredWidth + 24f);
                sx = Mathf.Max(sx, ConHeaderName(nx, dna.Name, "Rev." + dna.Revision, stagesW) + 26f);
            }
            // 今の段階（押せない）。済んだ段階は白、今は太字と下線、まだの段階は灰
            for (int i = 0; i < ConStages.Length; i++)
            {
                bool now = i == cur, done = i < cur;
                var t = c.T(sx, 46f, ConStages[i], now ? 19f : 17f, now ? LabTheme.ConInk : done ? LabTheme.ConInk : LabTheme.ConMut, bold: now);
                if (now) c.G.Rect(sx, 56f, t.preferredWidth, 3f, LabTheme.ConCy);
                sx += t.preferredWidth + 26f;
            }
            // 保存した発明・設定（どの画面からでも同じ場所）
            if (cur != 5 || App.Sm.State == LabState.Saved)
                c.Button(1104f, 17f, 186f, 46f, "保存した発明", App.OpenGallery, ConKind.Quiet, 17f, App.CanOpenGallery);
            c.Button(1300f, 17f, 96f, 46f, "設定", ToggleSettings, _settings ? ConKind.On : ConKind.Quiet, 17f, App.Sm.State != LabState.Building);
            // つながり（点は、つながっているときだけ光る）
            bool busy = App.RevisionBusy || App.Sm.State == LabState.GeneratingDesign;
            var dot = new Vector2(1424f, 39f);
            if (App.ProxyOnline == true) c.G.Disc(dot, 6f, LabTheme.ConCy);
            else c.G.Disc(dot, 6f, App.ProxyOnline == false ? LabTheme.ConMut : LabTheme.ConCyDim);
            c.T(1560f, 46f, busy ? "AI 作成中" : App.ProxyOnline == true ? "オンライン" : App.ProxyOnline == false ? "オフライン" : "確認中", 17f,
                busy ? LabTheme.ConCy : LabTheme.ConMut, anchor: 1);

            const float gap = 20f, by = 794f, bh = 64f;
            float bx = 40f;
            foreach (var b in left)
            {
                c.Button(bx, by, b.W, bh, b.Label, b.OnClick, b.Kind, b.Size > 0f ? b.Size : 20f, !b.Disabled);
                bx += b.W + gap;
            }
            if (right != null)
            {
                float rx = 1560f;
                foreach (var b in right)
                {
                    rx -= b.W;
                    c.Button(rx, by, b.W, bh, b.Label, b.OnClick, b.Kind, b.Size > 0f ? b.Size : 20f, !b.Disabled);
                    rx -= gap;
                }
            }
            _primaryRect = null;
            if (primary.HasValue)
            {
                var p = primary.Value;
                c.Button(800f - p.W * 0.5f, by - 4f, p.W, bh + 8f, p.Label, p.OnClick, p.Kind, p.Size > 0f ? p.Size : 24f, !p.Disabled);
                if (!p.Disabled) _primaryRect = new Rect(800f - p.W * 0.5f, by - 4f, p.W, bh + 8f);
            }
            _toast = c.T(800f, 772f, App.Toast ?? StatusLine(), 17f, App.ToastIsError ? LabTheme.ConRed : App.Toast != null ? LabTheme.ConInk : LabTheme.ConMut, anchor: 0);
        }

        /// <summary>
        /// 上の帯の発明の名前と版（段階の表示の手前）。名前は切らない：1行に入らなければ字を 3 px まで小さくし、
        /// それでも入らなければ 17〜16 px の 2 行にする（名前は 40 字まで）。まず段階の表示の手前（x 640 まで）に収め、
        /// 入らなければ段階の表示を右へ寄せて場所を広げる。版は最後の行の後ろに付ける。戻り値は名前と版の右の端（2026-12-20）。
        /// </summary>
        float ConHeaderName(float x, string name, string rev, float stagesW)
        {
            var c = _con;
            name = name ?? "";
            float[] rooms = { 640f - x, 1104f - 24f - stagesW - 26f - x };
            foreach (float room in rooms)
                for (float k = 20f; k >= 17f; k -= 1f)
                    if (c.Width(name, k) + 14f + c.Width(rev, k, true) <= room)
                    {
                        c.T(x, 46f, name, k);
                        float rx = x + c.Width(name, k) + 14f;
                        c.T(rx, 46f, rev, k, LabTheme.ConCy, bold: true);
                        return rx + c.Width(rev, k, true);
                    }
            List<string> lines = null; float s = LabTheme.ConMinFont;
            bool Two(float room, float size, bool any)
            {
                float revW = 12f + c.Width(rev, size, true);
                lines = c.Lines(name, room, size, false, any, 0f);
                if (lines.Count <= 2 && c.Width(lines[lines.Count - 1], size) + revW <= room) return true;
                lines = c.Lines(name, room - revW, size, false, any, 0f);
                return lines.Count <= 2;
            }
            bool done = false;
            foreach (bool any in new[] { false, true })
            {
                foreach (float room in rooms)
                {
                    for (s = 17f; s >= LabTheme.ConMinFont && !done; s -= 1f) done = Two(room, s, any);
                    if (done) { s += 1f; break; }
                }
                if (done) break;
            }
            if (!done) { s = LabTheme.ConMinFont; Two(rooms[1], s, true); c.Overfull.Add(name); }
            c.PutLines(x, 46f - (lines.Count - 1) * s * ConsoleLayer.Lead * 0.5f, lines, s, null, false);
            float revX = x + c.Width(lines[lines.Count - 1], s) + 12f;
            c.T(revX, c.LastBaseline, rev, s, LabTheme.ConCy, bold: true);
            float right = revX + c.Width(rev, s, true);
            foreach (var l in lines) right = Mathf.Max(right, x + c.Width(l, s));
            return right;
        }

        // ---------------- 計器の中：発明を上から見た図 ----------------
        /// <summary>部品を上から見た形（前が上）。選んでいる部品はオレンジ。戻り値は防ぐ範囲の半径（px。なければ 0）。</summary>
        float ConTopView(InventionDna dna, int selected)
        {
            var c = _con;
            const float M = ConsoleLayer.M, Limit = 205f;
            Vector2 At(Vector3 p) => new Vector2(ConsoleLayer.C.x + p.x * M, ConsoleLayer.C.y - p.z * M);
            if (MassModel.MountLimitKg(dna.Mount).HasValue) c.Person();
            var shield = dna.FindBehavior("rain_shield");
            float shieldR = 0f;
            if (shield != null)
            {
                var info = LabCatalog.Behavior("rain_shield")?.Param("radius");
                if (info != null) { shieldR = dna.GetParameter("rain_shield", "radius", info.Default) * M; c.Canopy(shieldR); }
            }
            var marks = new List<TopMark>();
            for (int i = 0; i < dna.Parts.Count; i++)
            {
                var part = dna.Parts[i];
                var at = At(part.Position);
                float hw = Mathf.Abs(part.Scale.x) * 0.5f * M, hd = Mathf.Abs(part.Scale.z) * 0.5f * M;
                if ((at - ConsoleLayer.C).magnitude + Mathf.Max(hw, hd) > Limit) continue; // 計器の外には描かない
                bool sel = i == selected;
                marks.Add(new TopMark { At = at - ConsoleLayer.C, Hw = hw, Hd = hd, Box = part.ShapeOrDefault == "box", Sel = sel });
                Color col = sel ? LabTheme.ConOr : LabTheme.ConCyDim;
                float lw = sel ? 2.5f : 1.5f;
                if (part.ShapeOrDefault == "box")
                    c.G.PolyLine(lw, col, true, new Vector2(at.x - hw, at.y - hd), new Vector2(at.x + hw, at.y - hd), new Vector2(at.x + hw, at.y + hd), new Vector2(at.x - hw, at.y + hd));
                else
                {
                    // 円柱・球・カプセルは上から見ると円（幅と奥行きが違えばだ円）
                    int steps = 36; var pts = new Vector2[steps];
                    for (int k = 0; k < steps; k++) { float a = 2f * Mathf.PI * k / steps; pts[k] = new Vector2(at.x + hw * Mathf.Cos(a), at.y + hd * Mathf.Sin(a)); }
                    c.G.PolyLine(lw, col, true, pts);
                }
                if (sel)
                {
                    float pr = Mathf.Min(Mathf.Sqrt(hw * hw + hd * hd) + 10f, Limit);
                    foreach (float a in new[] { 45f, 135f, 225f, 315f }) c.G.Arc(at, pr, 3f, a - 9f, a + 9f, LabTheme.ConOr);
                }
            }
            if (shieldR > 0f)
            {
                var e = ConsoleLayer.Pol(shieldR, -138f); var t = ConsoleLayer.Pol(shieldR + 16f, -138f);
                c.G.Line(ConsoleLayer.C, e, 1.5f, LabTheme.ConCy);
                c.G.Disc(e, 4f, LabTheme.ConCy);
                c.T(t.x - 4f, t.y, (shieldR / M).ToString("0.00") + " m", 20f, LabTheme.ConCy, bold: true, anchor: 1, halo: true);
            }
            // 前後左右は、上から見た形が左右か前後で違うときだけ置く（どちらも同じ形なら、文字を読んでも分かることがない）
            if (!TopMirrored(marks, true) || !TopMirrored(marks, false)) c.Dirs();
            return shieldR;
        }

        /// <summary>上から見た図の部品1つ（At は輪の中心からの位置。px・下が前の逆）。</summary>
        struct TopMark { public Vector2 At; public float Hw, Hd; public bool Box, Sel; }

        /// <summary>
        /// 上から見た図が、左右（leftRight）または前後に折り返しても見た目が同じか。位置と大きさの差が 6 px 以内なら同じと見る。
        /// 真ん中の近くにある小さい部品（幅 12 px 未満・中心から 24 px 未満）は、人や本体に隠れて見分けられないので数えない。
        /// 選んでいる部品（オレンジ）は、折り返しの線の上にあるときだけ同じと見る。
        /// </summary>
        static bool TopMirrored(List<TopMark> marks, bool leftRight)
        {
            const float Tol = 6f;
            foreach (var m in marks)
            {
                if (Mathf.Max(m.Hw, m.Hd) * 2f < 12f && m.At.magnitude < 24f) continue;
                if (Mathf.Abs(leftRight ? m.At.x : m.At.y) <= Tol) continue; // 折り返しの線の上
                if (m.Sel) return false;
                var want = leftRight ? new Vector2(-m.At.x, m.At.y) : new Vector2(m.At.x, -m.At.y);
                if (!marks.Exists(o => !o.Sel && o.Box == m.Box && (o.At - want).magnitude <= Tol && Mathf.Abs(o.Hw - m.Hw) <= Tol && Mathf.Abs(o.Hd - m.Hd) <= Tol))
                    return false;
            }
            return true;
        }

        /// <summary>外周のゲージと大きい数字：この発明の直近の実験（同じ条件の前の版があれば、その値も）。</summary>
        void ConLastResult(string labelPrefix, bool gauge = true)
        {
            var c = _con;
            var exps = App.Current.Experiments;
            var last = exps.LastOrDefault(LabApp.IsRealityResult);
            var g = ResultCriteria.Headline(last);
            if (g == null)
            {
                if (gauge) c.Gauge(null, 100f);
                c.BigWord("未実験", null);
                return;
            }
            float? prev = null; string prevLabel = null;
            for (int i = exps.Count - 1; i >= 0; i--)
            {
                var e = exps[i];
                if (e == last || e.Revision == last.Revision || !e.SameConditionsAs(last, true)) continue;
                var pg = ResultCriteria.Headline(e);
                if (pg == null || pg.Key != g.Key) continue;
                prev = pg.Value; prevLabel = $"Rev.{e.Revision} {pg.ValueText}";
                break;
            }
            // 結果の画面と同じ言い方（目安 80 %）
            string pass = g.Pass.HasValue ? $"目安 {g.Pass.Value:0.##}{(g.Unit == "%" ? " %" : g.Unit)}{(g.LowerIsBetter ? " 以下" : "")}" : null;
            // できたかどうかの計測は輪の目盛りがないので、目安も前の版も輪に書かない（結果の画面と同じ）
            if (gauge) { if (g.YesNo) c.Gauge(null, g.Max); else c.Gauge(g.Value, g.Max, g.Pass, pass, prev, prevLabel); }
            // 今の版をまだ実験していないときは、どの版の値かを書き、色を落とす（今の版の値に見えないように。2026-12-09）
            int rev = App.Current.Current != null ? App.Current.Current.Revision : last.Revision;
            float size = g.YesNo ? 52f : 76f; // 言葉の結果は結果の画面と同じ大きさ
            if (last.Revision != rev)
                c.BigNumber(g.ValueText, g.Unit, $"Rev.{last.Revision} の{g.LabelJa}・Rev.{rev} は未実験", LabTheme.ConMut, size);
            else
                c.BigNumber(g.ValueText, g.Unit, g.YesNo ? g.LabelJa : labelPrefix + g.LabelJa, size: size); // 「最後の段差を越えられたか」と読めないように
        }

        // ---------------- S03 編集 ----------------
        const int ConRowsPerPage = 5;

        void BuildC03()
        {
            if (App.VersionsOpen) { BuildVersions(); return; }
            _versionsShown = false;
            var c = _con;
            var dna = App.Current.Current;
            // 真ん中は試作品の立体（計器の輪は出さない。前回の実験の結果は下に数字で出す）
            ConProduct(dna, App.SelectedPartIndex);
            ConLastResult("前回の", gauge: false);

            // 左上：性能の値 ／ 動きの手順
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW;
            c.Plate(LX, 78f, PW, 468f);
            bool hasProgram = dna.Program != null && Features.MotionProgram;
            bool programTab = hasProgram && _s03Program;
            c.T(48f, 112f, "性能の値", programTab ? 18f : 20f, programTab ? LabTheme.ConMut : LabTheme.ConInk, bold: !programTab);
            if (hasProgram)
            {
                c.T(158f, 112f, "動きの手順", programTab ? 20f : 18f, programTab ? LabTheme.ConInk : LabTheme.ConMut, bold: programTab);
                c.G.Rect(programTab ? 158f : 48f, 122f, programTab ? 100f : 80f, 3f, LabTheme.ConCy);
                c.Hit(40f, 84f, 108f, 46f, () => { _s03Program = false; Refresh(); }, "Tab_Values");
                c.Hit(150f, 84f, 120f, 46f, () => { _s03Program = true; Refresh(); }, "Tab_Program");
            }
            if (programTab) ConProgramRows(dna);
            else ConValueRows(dna);

            ConReviseBox(dna);
            ConPartsBox(dna);
            ConMassBox(dna);

            var left = new List<ConBtn>();
            var right = new List<ConBtn>();
            if (App.TrialHasProgram || App.TrialCanMove)
            {
                left.Add(new ConBtn("停止", App.ToggleDevice, ConKind.On, 120f));
                // 頭上へ追う・ついてくる発明：目の前で眺めてから、動きを始める（もう一度押すと目の前に戻る。D-115）
                if (App.TrialCanMove) left.Add(new ConBtn(App.TrialMoveLabel, App.ToggleTrialMove, ConKind.Normal, 200f));
            }
            if (App.TrialHasProgram && !App.TrialMoving)
            {
                // 試用中：人型モデルを動かして、座ったままでも距離の条件を試す
                left.Add(new ConBtn("人を近づける", () => App.StepTrialPerson(-1), ConKind.Normal, 190f, App.TrialPersonDistance > LabApp.TrialPersonMin + 1e-3f));
                left.Add(new ConBtn("遠ざける", () => App.StepTrialPerson(+1), ConKind.Normal, 150f, App.TrialPersonDistance < LabApp.TrialPersonMax - 1e-3f));
            }
            if (left.Count == 0)
            {
                // 版の操作（1 段戻す・版の一覧）を並べる。4 つでも主役のボタンとの間を 70 px あける
                left.Add(new ConBtn("元に戻す", App.Undo, ConKind.Quiet, 130f, App.CanUndo));
                left.Add(new ConBtn("版の一覧", App.OpenVersions, ConKind.Quiet, 130f, App.CanOpenVersions)); // 版が 1 つのときと改良案を待っている間は押せない
                left.Add(new ConBtn(App.DeviceRunning ? "停止" : "試用する", App.ToggleDevice, App.DeviceRunning ? ConKind.On : ConKind.Normal, 130f));
                left.Add(new ConBtn("保存", App.Save, ConKind.Normal, 110f));
                right.Add(new ConBtn("製品の説明", OpenExplain, ConKind.Quiet, 170f));
                right.Add(new ConBtn("指示に戻る", App.BackToRequest, ConKind.Quiet, 170f)); // 保存していなければ確認を出す
                right.Add(new ConBtn("名前を変える", App.OpenRename, ConKind.Quiet, 170f, App.CanRename)); // 改良案を待っている間は押せない
            }
            ConFrame(left, new ConBtn("実験へ進む", App.GoToTestSetup, App.PendingRevision != null ? ConKind.Normal : ConKind.Primary, 260f), right: right);
        }

        /// <summary>板の見出しの右に置くページ送り。</summary>
        void ConPager(float plateX, int page, int pages, UnityAction prev, UnityAction next, float plateW = ConsoleLayer.PW, float plateY = 78f)
        {
            if (pages <= 1) return;
            var head = _con.HeadOf(plateX, plateY);
            if (head != null) head.Pager = true;
            float r = plateX + plateW, dy = plateY - 78f;
            _con.Tri(r - 196f, 86f + dy, -1, prev, enabled: page > 0, name: "Page");
            _con.T(r - 110f, 118f + dy, $"{page + 1} / {pages}", 17f, LabTheme.ConMut, anchor: 0);
            _con.Tri(r - 72f, 86f + dy, +1, next, enabled: page < pages - 1, name: "Page");
        }

        /// <summary>
        /// 板の見出しの右に頁送り（◀ n/N ▶）を置けるか。右の文字があれば、見出しの文字のすぐ後ろへ寄せて場所を空ける。
        /// 見出しの文字・切り替えと重なるときは置けない（そのときは呼ぶ側が板の右下に置く。2026-12-20）。
        /// </summary>
        bool FreeHeader(Rect plate)
        {
            var h = _con.HeadOf(plate.x, plate.y);
            if (h == null || h.Pager) return false;
            float pagerLeft = plate.xMax - 196f - 8f;
            if (h.TitleRight > pagerLeft) return false;
            if (h.Right != null)
            {
                float x = h.TitleRight + 16f, w = h.Right.preferredWidth;
                if (x + w > pagerLeft) return false;
                var rt = h.Right.rectTransform;
                rt.pivot = new Vector2(0f, rt.pivot.y);
                rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
                h.Right.alignment = TextAlignmentOptions.BaselineLeft;
                h.TitleRight = x + w;
                h.Right = null;
            }
            return true;
        }

        /// <summary>
        /// 高さの違う行を、高さ room に入るだけずつ頁に分ける（名前が 2 行になった行は高くなる）。戻り値は各頁の最初の行の番号。
        /// 1 行だけで room を超える行も、その頁に 1 行だけ置く。
        /// </summary>
        public static List<int> PageStarts(IList<float> heights, float room)
        {
            var starts = new List<int> { 0 };
            float used = 0f;
            for (int i = 0; i < heights.Count; i++)
            {
                if (used > 0f && used + heights[i] > room + 0.5f) { starts.Add(i); used = 0f; }
                used += heights[i];
            }
            return starts;
        }

        /// <summary>頁 page に置く行の範囲（最初の行の番号と、その次の頁の最初の行の番号）。</summary>
        static (int from, int to) PageRange(List<int> starts, int page, int count) =>
            (starts[page], page + 1 < starts.Count ? starts[page + 1] : count);

        void ConValueRows(InventionDna dna)
        {
            var c = _con;
            var rows = new List<(BehaviorInfo info, ParameterInfo p, float v)>();
            foreach (var b in dna.Behaviors)
            {
                var info = LabCatalog.Behavior(b.Type);
                foreach (var p in info.Parameters) rows.Add((info, p, b.Parameters[p.Key]));
            }
            if (_paramPageFor != dna.Id) { _paramPageFor = dna.Id; _paramPage = 0; }
            int pages = Mathf.Max(1, (rows.Count + ConRowsPerPage - 1) / ConRowsPerPage);
            _paramPage = Mathf.Clamp(_paramPage, 0, pages - 1);
            ConPager(ConsoleLayer.LX, _paramPage, pages, () => StepParamPage(-1), () => StepParamPage(+1));

            // 改良案が変える値（あれば、その行をオレンジにして、案の値までを点滅する枠で示す）
            var proposed = new Dictionary<string, float>();
            if (App.PendingProposal != null && App.PendingRevision != null)
                foreach (var op in App.PendingProposal.Operations)
                    // 案の値ではなく、適用したあとの値（部品の能力で切られた値。SERVICE_READINESS 126）
                    if (op.Op == RevisionOps.UpdateParameter) proposed[op.BehaviorType + "/" + op.Parameter] = App.PendingRevision.NewDna?.GetParameter(op.BehaviorType, op.Parameter, op.Value) ?? op.Value;

            int shown = 0;
            foreach (var (info, p, v) in rows.Skip(_paramPage * ConRowsPerPage).Take(ConRowsPerPage))
            {
                float y = 136f + shown++ * 80f;
                string key = info.Type + "/" + p.Key;
                bool hasProp = proposed.TryGetValue(key, out float to);
                bool sel = hasProp || (proposed.Count == 0 && key == _selParam);
                Color col = sel ? LabTheme.ConOr : LabTheme.ConCy;
                if (sel) c.SelBox(36f, y, 438f, 76f);
                c.Hit(36f, y, 438f, 76f, () => { _selParam = key; Refresh(); }, "P_" + p.Key);
                string now = LabCatalog.FormatValue(p, v);
                var valueText = c.T(460f, y + 28f, hasProp ? $"{v.ToString(p.Format, System.Globalization.CultureInfo.InvariantCulture)} → {LabCatalog.FormatValue(p, to)}" : now, 24f, col, bold: true, anchor: 1);
                // 名前は値の手前まで。入らなければ字を小さくする（切らない）
                c.Name(52f, y + 27f, 460f - valueText.preferredWidth - 16f - 52f, p.LabelJa, 18f, sel ? LabTheme.ConOr : LabTheme.ConInk, bold: sel, maxLines: 1);
                float span = Mathf.Max(1e-6f, p.Max - p.Min);
                int on = Mathf.RoundToInt(Mathf.Clamp01((v - p.Min) / span) * 20f);
                int pOn = hasProp ? Mathf.RoundToInt(Mathf.Clamp01((to - p.Min) / span) * 20f) : on;
                // 案が値を下げるときは、減る区画を点滅する枠にする
                c.SegBar(100f, y + 40f, 310f, 22f, 20, Mathf.Min(on, pOn), col, Mathf.Max(on, pOn), glow: sel);
                string bt = info.Type, pk = p.Key;
                c.Tri(44f, y + 27f, -1, () => { _selParam = key; App.StepParameter(bt, pk, -1); }, sel, name: "Step_" + pk);
                c.Tri(418f, y + 27f, +1, () => { _selParam = key; App.StepParameter(bt, pk, +1); }, sel, name: "Step_" + pk);
                // 防ぐ範囲を決める値は、計器の円のふちへ線でつなぐ
                if (sel && info.Type == "rain_shield" && (p.Key == "radius" || p.Key == "skirtLength"))
                {
                    var rInfo = info.Param("radius");
                    float r = rInfo != null ? dna.GetParameter("rain_shield", "radius", rInfo.Default) * ConsoleLayer.M : 0f;
                    var t = new Vector2(ConsoleLayer.C.x - r, ConsoleLayer.C.y);
                    c.G.PolyLine(1.5f, LabTheme.ConOr, false, new Vector2(474f, y + 38f), new Vector2(520f, y + 38f), new Vector2(t.x - 40f, t.y), t);
                    c.G.Disc(t, 5f, LabTheme.ConOr);
                }
            }
            if (rows.Count == 0) c.T(48f, 170f, "調整できる値はありません", 17f, LabTheme.ConMut);
        }

        /// <summary>動きの手順（仕様 28.9）：ルールのオン・オフ、数値の増減、「動かしてみる」。</summary>
        void ConProgramRows(InventionDna dna)
        {
            var c = _con;
            // 行の高さは名前の行数で変わる（名前は切らずに 2 行まで折り返す）。頁は高さで分ける
            var rows = new List<(float h, System.Action<float> draw)>();
            for (int i = 0; i < dna.Program.Rules.Count; i++)
            {
                var rule = dna.Program.Rules[i];
                int ri = i; string id = rule.Id;
                string head = RuleHeadText(rule, ri);
                rows.Add((80f + c.NameHeight(head, RuleNameW, 18f, true), y => ConRuleHead(y, rule, ri)));
                for (int k = 0; k < rule.When.Count; k++)
                {
                    var cond = rule.When[k];
                    var s = ProgramCatalog.Sensor(cond.Sensor);
                    if (cond.IsFlag || s == null || s.IsBool) continue;
                    int ck = k;
                    string val = cond.Sensor == "joint_position" ? ProgramText.JointValue(dna, cond.Joint, cond.Value) : $"{cond.Value:0.##}{s.Unit}";
                    string label = "条件：" + ProgramText.Condition(cond, dna);
                    rows.Add((80f + c.NameHeight(label, StepLabelW, 17f), y => ConStepRow(y, label, val, () => App.StepRule(id, "when", ck, -1), () => App.StepRule(id, "when", ck, +1))));
                }
                for (int k = 0; k < rule.Do.Count; k++)
                {
                    var a = rule.Do[k]; int ak = k;
                    if (a.Action == ProgramAction.MoveJoint)
                    {
                        string label = $"{ProgramText.PartName(dna, a.Joint)}の目標";
                        rows.Add((80f + c.NameHeight(label, StepLabelW, 17f), y => ConStepRow(y, label, ProgramText.JointValue(dna, a.Joint, a.Target),
                            () => App.StepRule(id, "target", ak, -1), () => App.StepRule(id, "target", ak, +1))));
                    }
                    else if (a.Action == ProgramAction.Wait)
                        rows.Add((80f, y => ConStepRow(y, "待つ時間", $"{a.Seconds:0.#} 秒", () => App.StepRule(id, "seconds", ak, -1), () => App.StepRule(id, "seconds", ak, +1))));
                }
            }
            if (_programPageFor != dna.Id) { _programPageFor = dna.Id; _programPage = 0; }
            var starts = PageStarts(rows.Select(r => r.h).ToList(), ConRowsPerPage * 80f);
            int pages = starts.Count;
            _programPage = Mathf.Clamp(_programPage, 0, pages - 1);
            ConPager(ConsoleLayer.LX, _programPage, pages, () => { _programPage--; Refresh(); }, () => { _programPage++; Refresh(); });
            var (from, to) = PageRange(starts, _programPage, rows.Count);
            float y0 = 136f;
            for (int i = from; i < to; i++) { rows[i].draw(y0); y0 += rows[i].h; }
        }

        const float RuleNameW = 414f, StepLabelW = 400f;
        static string RuleHeadText(ProgramRule rule, int index) => $"{ProgramText.Number(index)} {(string.IsNullOrEmpty(rule.Label) ? rule.Id : rule.Label)}";

        void ConRuleHead(float y, ProgramRule rule, int index)
        {
            var c = _con;
            string head = RuleHeadText(rule, index);
            float extra = c.NameHeight(head, RuleNameW, 18f, true);
            c.G.Rect(36f, y, 438f, 76f + extra, VecGraphic.Soft(LabTheme.ConCy, 0.06f));
            // ルールの名前はボタンの上に横いっぱい。入らなければ字を小さくし、2 行にする（切らない。下の部品はその分下げる）
            c.Name(52f, y + 26f, RuleNameW, head, 18f, rule.Enabled ? LabTheme.ConInk : LabTheme.ConMut, bold: true);
            y += extra;
            c.T(52f, y + 58f, rule.Trigger == ProgramRule.While ? "成り立つ間ずっと" : $"1回ずつ・間隔 {rule.Cooldown:0.#} 秒", 16f, LabTheme.ConMut);
            string id = rule.Id;
            c.Button(262f, y + 30f, 70f, 44f, rule.Enabled ? "オン" : "オフ", () => App.ToggleRule(id), rule.Enabled ? ConKind.On : ConKind.Quiet, 17f);
            c.Button(336f, y + 30f, 138f, 44f, "動かしてみる", () => App.PreviewRule(id), ConKind.Normal, 16f,
                rule.Enabled && rule.Trigger == ProgramRule.Rise && rule.Do.Any(a => a.Action == ProgramAction.MoveJoint));
        }

        void ConStepRow(float y, string label, string value, UnityAction minus, UnityAction plus)
        {
            var c = _con;
            // 1行目に名前を全部出し（入らなければ 2 行）、その下に増減と値を置く
            c.Name(64f, y + 24f, StepLabelW, label, 17f);
            y += c.LastBaseline - (y + 24f);
            c.Tri(254f, y + 30f, -1, minus, name: "PV");
            c.T(364f, y + 62f, value, 22f, LabTheme.ConCy, bold: true, anchor: 0);
            c.Tri(426f, y + 30f, +1, plus, name: "PV");
        }

        /// <summary>左下：AI に改良を頼む（頼む → 案を見る → 使うか決める）。</summary>
        void ConReviseBox(InventionDna dna)
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW;
            if (App.RevisionBusy)
            {
                c.Plate(LX, 558f, PW, 190f, "AI に改良を頼む");
                c.T(48f, 646f, "改良案を作っています", 19f, LabTheme.ConCy);
                return;
            }
            if (App.PendingRevision != null)
            {
                // 案の説明・変える値・注意は切らない（前は 2 行で切り、残りを「ほか N 件」にしていた）。入りきらなければ見出しの右の ◀ ▶ で送る。
                // そのため、どこから来た案かは見出しに入れる（2026-12-20）
                c.Plate(LX, 558f, PW, 190f, App.PendingProposal.Source == "offline" ? "見本の改良案" : "AI の改良案");
                var blocks = new List<(float h, System.Action<float> draw)>();
                blocks.AddRange(ParaBlocks(48f, 414f, App.PendingProposal.Summary, LabTheme.ConOr, 16f, 88f, 2f));
                foreach (var ch in App.PendingRevision.Changes)
                {
                    string line = $"{ch.Label}：{ch.Before} → {ch.After}";
                    float extra = c.NameHeight(line, 414f, 16f, false, 3);
                    blocks.Add((22f + extra, yy => c.Name(48f, yy + 17f, 414f, line, 16f, maxLines: 3)));
                }
                foreach (var w in App.PendingProposal.Notes.Concat(App.PendingRevision.Warnings))
                    blocks.AddRange(ParaBlocks(48f, 414f, "注意：" + w, LabTheme.ConMut, 16f, 88f, 2f));
                ConBlocks("revision", 606f, 694f, blocks, new Rect(LX, 558f, PW, 190f), LX + 434f);
                c.Button(48f, 696f, 120f, 48f, "やめる", App.RejectRevision, ConKind.Quiet, 18f);
                c.Button(176f, 696f, 294f, 48f, "この案を使う", App.ApproveRevision, ConKind.Warm, 19f);
                return;
            }
            c.Plate(LX, 558f, PW, 190f, "AI に改良を頼む");
            var sugs = OfflineRevisionRules.SuggestedRequestsFor(dna).ToList();
            // 全文が見えるよう、横いっぱい・2 行で折り返す（入りきらない分は上下に送る）
            _revisionInput = c.Input(48f, 602f, 414f, 68f, sugs.Count > 1 ? "例：" + sugs[1] : "どう変えたいか", RequestRules.MaxRequestLength, s => App.RevisionText = s, multiLine: true);
            _revisionInput.SetTextWithoutNotify(App.RevisionText);
            _revisionInput.onSelect.AddListener(_ => App.CancelVoice());
            bool mine = App.VoiceTarget == "revision";
            bool rec = mine && App.Voice == LabApp.VoiceState.Recording, conv = mine && App.Voice == LabApp.VoiceState.Transcribing;
            c.Button(48f, 678f, 76f, 44f, rec ? "止める" : conv ? "変換中" : "話す", () => App.ToggleVoice("revision"), rec ? ConKind.On : ConKind.Normal, 17f,
                App.Voice == LabApp.VoiceState.Idle || rec);
            c.Button(130f, 678f, 76f, 44f, "頼む", App.RequestRevision, ConKind.Normal, 18f);
            if (sugs.Count > 0)
            {
                string text = sugs[0];
                c.Button(212f, 678f, 250f, 44f, text, () => { App.PickRevision(text); if (_revisionInput != null) _revisionInput.SetTextWithoutNotify(text); }, ConKind.Quiet, 16f);
            }
            if (rec) c.TLine(48f, 740f, 414f, $"録音中　{VoiceInput.MaxSeconds} 秒まで", 16f, LabTheme.ConCy);
            else if (conv) c.TLine(48f, 740f, 414f, "声を文字にしています", 16f, LabTheme.ConCy);
            else if (App.RevisionMessage != null) c.TLine(48f, 740f, 414f, App.RevisionMessage, 16f, LabTheme.ConMut);
        }

        /// <summary>右上：部品（選ぶ → 形・素材・外観・向き）。</summary>
        void ConPartsBox(InventionDna dna)
        {
            var c = _con;
            const float RX = ConsoleLayer.RX, PW = ConsoleLayer.PW;
            int n = dna.Parts.Count, selIndex = App.SelectedPartIndex;
            c.Plate(RX, 78f, PW, 468f, "部品", n > 0 ? $"{selIndex + 1} / {n} 点" : "0 点");
            var sel = App.SelectedPart;
            const int Window = 2;
            if (n > Window)
            {
                c.Tri(RX + 232f, 86f, -1, ZoomThen(() => App.StepSelectedPart(-1)), name: "Part");
                c.Tri(RX + 282f, 86f, +1, ZoomThen(() => App.StepSelectedPart(+1)), name: "Part");
            }
            int start = Mathf.Clamp(selIndex - 1, 0, Mathf.Max(0, n - Window));
            for (int i = start; i < Mathf.Min(n, start + Window); i++)
            {
                var p = dna.Parts[i]; int delta = i - selIndex;
                var mat = LabCatalog.Material(p.MaterialOrDefault);
                c.Row(RX, 128f + (i - start) * 58f, PW, 56f, PartNames.Label(dna, p), PartTypeIfDifferent(dna, p),
                    $"{LabCatalog.Shape(p.ShapeOrDefault)?.LabelJa ?? p.ShapeOrDefault}・{mat?.LabelJa ?? p.MaterialOrDefault}",
                    sel: i == selIndex, onClick: ZoomThen(() => App.StepSelectedPart(delta)), name: "PartRow");
            }
            float y0 = 280f;
            if (sel != null)
            {
                var model = sel.ModelInfo;
                string price = model != null ? $" ／ 約 {model.PriceJpy:#,0} 円" : "";
                c.T(RX + 24f, 268f, $"{sel.Scale.x:0.00}×{sel.Scale.y:0.00}×{sel.Scale.z:0.00} m ／ {MassModel.Part(sel).Kg:0.00} kg{price}", 16f, LabTheme.ConMut);
                var mat = LabCatalog.Material(sel.MaterialOrDefault);
                ConOption(y0, "形", LabCatalog.Shape(sel.ShapeOrDefault)?.LabelJa ?? sel.ShapeOrDefault, ZoomThen(() => App.StepPartShape(-1)), ZoomThen(() => App.StepPartShape(+1)), "PartShape");
                ConOption(y0 + 50f, "素材", $"{mat?.LabelJa ?? sel.MaterialOrDefault}<size=80%>　{mat?.DensityKgM3:0} kg/m³</size>", ZoomThen(() => App.StepPartMaterial(-1)), ZoomThen(() => App.StepPartMaterial(+1)), "PartMaterial");
                ConOption(y0 + 100f, "品番", ModelLabel(model), ZoomThen(() => App.StepPartModel(-1)), ZoomThen(() => App.StepPartModel(+1)), "PartModel");
            }
            ConOption(y0 + 150f, "外観", LabCatalog.Appearance(dna.Appearance)?.LabelJa ?? dna.Appearance, () => App.StepAppearance(-1), () => App.StepAppearance(+1), "Appearance");
            // 発明台の上で回して眺める（右スティックでも回せる。角度は出さない：回すたびに画面を作り直さないため）
            ConOption(y0 + 200f, "向き", "45°ずつ", () => App.TurnDisplay(-45f), () => App.TurnDisplay(45f), "Turn");
        }

        /// <summary>品番の表示。長い品番も省かない（三角の間に入らなければ、行の部品が字を小さくして 2 行にする。2026-12-20）。</summary>
        static string ModelLabel(PartModelInfo m) => m == null ? "標準" : m.LabelJa;

        /// <summary>右の板の「名前 ◀ 値 ▶」の行。</summary>
        void ConOption(float y, string label, string value, UnityAction prev, UnityAction next, string name)
        {
            var c = _con;
            const float RX = ConsoleLayer.RX;
            c.T(RX + 24f, y + 32f, label, 17f, LabTheme.ConMut);
            c.Tri(RX + 104f, y + 1f, -1, prev, name: name);
            // 値は三角の間（230 px）に置く。入らなければ字を小さくし、2 行にして上下の真ん中に置く（切らない）
            c.Name(RX + 272f, y + 32f, 230f, value, 19f, maxLines: 2, anchor: 0, grow: 0);
            c.Tri(RX + 394f, y + 1f, +1, next, name: name);
        }

        /// <summary>右下：総質量と、体に付けるときの目安。</summary>
        void ConMassBox(InventionDna dna)
        {
            var c = _con;
            const float RX = ConsoleLayer.RX, PW = ConsoleLayer.PW;
            c.Plate(RX, 558f, PW, 190f, "総質量");
            float kg = MassModel.TotalKg(dna);
            var limit = MassModel.BodyLoadLimitKg(dna);
            bool over = limit.HasValue && kg > limit.Value;
            Color col = over ? LabTheme.ConRed : LabTheme.ConCy;
            c.T(1518f, 606f, kg.ToString("0.00"), 44f, col, bold: true, anchor: 1);
            c.T(1524f, 606f, "kg", 20f, col, bold: true);
            if (limit.HasValue)
            {
                const float x0 = 1138f, mw = 414f;
                float scale = limit.Value * 1.5f;
                float X(float v) => x0 + Mathf.Clamp01(v / scale) * mw;
                c.G.Rect(x0, 624f, mw, 14f, LabTheme.ConCyDeep);
                c.G.Rect(x0, 624f, X(Mathf.Min(kg, limit.Value)) - x0, 14f, LabTheme.ConCy);
                if (over)
                {
                    float ox = X(limit.Value), ow = X(kg) - ox;
                    c.G.Rect(ox, 624f, ow, 14f, LabTheme.ConRed);
                }
                c.G.Line(new Vector2(X(limit.Value), 616f), new Vector2(X(limit.Value), 648f), 3f, LabTheme.ConInk);
                c.T(X(limit.Value), 672f, $"体に付ける目安 {limit.Value:0.00} kg", 16f, LabTheme.ConMut, anchor: 0);
                if (over) c.T(1138f, 718f, $"× 目安を {kg - limit.Value:0.00} kg 超えています", 17f, LabTheme.ConRed);
            }
            else
            {
                float ly = 652f;
                var st = StabilityModel.Evaluate(dna);
                if (st.Valid)
                {
                    // 地面を走る・置く道具：重さの目安の代わりに、重心から計算した倒れる角度を出す
                    bool falls = st.TipBackDeg < 0.5f;
                    c.T(1138f, ly, falls ? "× 平らな床でも後ろに倒れます" : $"{(StabilityModel.Moves(dna) ? "上れる坂" : "後ろに倒れない傾き")}　{st.TipBackDeg:0}°まで", 17f, falls ? LabTheme.ConRed : LabTheme.ConInk);
                    ly = 700f;
                }
                var heavy = dna.Parts.OrderByDescending(p => MassModel.Part(p).Kg).FirstOrDefault();
                if (heavy != null) c.T(1138f, ly, $"いちばん重い部品　{LabCatalog.Part(heavy.Type)?.LabelJa ?? heavy.Type} {MassModel.Part(heavy).Kg:0.00} kg", 17f);
            }
        }
    }
}
