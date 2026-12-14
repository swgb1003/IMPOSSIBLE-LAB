using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace ImpossibleLab
{
    /// <summary>輪の計器コンソール：S01 指示、S02 設計の確認、エラー、S06 保存。</summary>
    public sealed partial class LabUI
    {
        TextMeshProUGUI _echoText, _countText, _echoState;
        string _galleryPick;

        // ---------------- S01 指示 ----------------
        void BuildC01()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            bool rec = App.VoiceTarget == "request" && App.Voice == LabApp.VoiceState.Recording;
            bool conv = App.VoiceTarget == "request" && App.Voice == LabApp.VoiceState.Transcribing;

            c.Dial(rings: false, dirs: false);
            // 外周：声を聞いている間だけ光る
            for (int k = 0; k < 60; k++)
            {
                float a = 150f + 240f / 59f * k;
                var g = rec ? c.Ghost : c.G;
                g.Line(ConsoleLayer.Pol(262f, a), ConsoleLayer.Pol(rec ? 284f : 270f, a), 5f, rec ? LabTheme.ConCy : LabTheme.ConCyDeep);
            }
            c.G.DashedCircle(ConsoleLayer.C, 150f, 2f, LabTheme.ConCyDim, 1.6f, 3.2f);
            _echoText = c.TBox(660f, 312f, 280f, 120f, "", 26f, LabTheme.ConCy, bold: true);
            _echoText.alignment = TextAlignmentOptions.Center;
            _echoState = c.T(ConsoleLayer.C.x, 690f, "", 34f, LabTheme.ConMut, bold: true, anchor: 0, halo: true);
            _countText = c.T(ConsoleLayer.C.x, 716f, "", 16f, LabTheme.ConMut, anchor: 0);

            c.Plate(LX, 78f, PW, 264f, "作りたい道具");
            // 全文が見えるよう、3 行で折り返す（入りきらない分は上下に送る）
            // 文字数の上限は計器の中に「n / 200 文字」と出しているので、入力欄には書かない
            _requestInput = c.Input(48f, 124f, 414f, 96f, "ここに入力する", RequestRules.MaxRequestLength, App.SetRequestText, strong: true, multiLine: true);
            _requestInput.SetTextWithoutNotify(App.RequestText);
            _requestInput.onSelect.AddListener(_ => App.CancelVoice()); // 録音中はシステムキーボードが開かないため、入力欄を選んだら録音をやめる
            _requestInput.onValueChanged.AddListener(_ => UpdateEcho());
            c.Button(48f, 228f, 136f, 50f, rec ? "止める" : conv ? "変換中" : "話す", () => App.ToggleVoice("request"), rec ? ConKind.On : ConKind.Normal, 20f,
                (App.Voice == LabApp.VoiceState.Idle && App.ProxyOnline != false) || rec);
            c.Button(190f, 228f, 130f, 50f, "消す", () => { App.SetRequestText(""); if (_requestInput != null) _requestInput.SetTextWithoutNotify(""); UpdateEcho(); }, ConKind.Quiet);

            if (App.InputWarning != null) ConParas(48f, 290f, 414f, 338f, new[] { (App.InputWarning, LabTheme.ConRed) });
            else if (rec) ConParas(48f, 290f, 414f, 338f, new[] { ($"録音中：{VoiceInput.MaxSeconds} 秒まで。話し終えたら止めるを押す", LabTheme.ConCy) });
            else if (conv) ConParas(48f, 290f, 414f, 338f, new[] { ("声を文字にしています", LabTheme.ConCy) });
            else if (App.ProxyOnline == false)
            {
                c.T(48f, 306f, "オフラインです。声の入力は使えません", 16f, LabTheme.ConMut);
                c.T(48f, 328f, "入力した言葉から、見本の設計を選びます", 16f, LabTheme.ConMut);
            }
            else
            {
                c.T(48f, 306f, "声は文字にするためだけに使います", 16f, LabTheme.ConMut);
                c.T(48f, 328f, "声そのものは保存しません", 16f, LabTheme.ConMut);
            }

            // 採用の知らせがあれば、今日の課題の代わりに一度だけ出す
            if (!ConAdoptionNotice())
            {
                c.Plate(LX, 354f, PW, 394f, "今日の課題");
                // 行の切れ目を決めて置く（語の途中で折り返さないように）
                var task = new[]
                {
                    ("両手がふさがっていても雨を防げる道具を発明し、", LabTheme.ConInk), ("雨と風の実験で性能を確かめよう。", LabTheme.ConInk),
                    ("荷物や杖で両手がふさがる人の雨対策です。", LabTheme.ConMut), (null, LabTheme.ConMut),
                    ("ほかの道具も作れます。", LabTheme.ConInk), ("言葉で伝えると、AI が設計します。", LabTheme.ConInk),
                    ("使うのは、登録済みの部品と機能だけです。", LabTheme.ConInk), ("できた設計は、発明台の上に組み立てます。", LabTheme.ConInk),
                    (null, LabTheme.ConMut), ("設計元：" + App.Design.DisplayName, LabTheme.ConMut),
                };
                for (int i = 0; i < task.Length; i++) if (task[i].Item1 != null) c.TLine(48f, 420f + i * 28f, 414f, task[i].Item1, 17f, task[i].Item2);
            }

            c.Plate(RX, 78f, PW, 670f, "例から選ぶ", "発明 ／ 確かめる実験");
            for (int i = 0; i < Mathf.Min(9, QuickInventions.All.Length); i++)
            {
                var item = QuickInventions.All[i];
                c.Row(RX, 124f + i * 68f, PW, 64f, item.Title, $"{item.Kind}・{item.Experiment}", sel: App.RequestText == item.Request,
                    onClick: () => { App.PickQuickInvention(item.Request); if (_requestInput != null) _requestInput.SetTextWithoutNotify(item.Request); UpdateEcho(); }, name: "Quick" + i);
            }
            // 承認を待っている設計があれば戻れる（設計の確認の画面で「指示に戻る」を押した・アプリを起動し直した。132）
            var back = App.HasPendingDesign ? new List<ConBtn> { new ConBtn("設計の確認に戻る", App.ResumePendingDesign, ConKind.Normal, 230f) } : new List<ConBtn>();
            ConFrame(back, App.ProxyOnline == false
                ? new ConBtn("見本から作る", AskSubmit, ConKind.Primary, 300f)
                : new ConBtn("AI に設計させる", AskSubmit, ConKind.Primary, 300f));
            UpdateEcho();
        }

        /// <summary>計器の中の文字を、入力に合わせて書き換える（入力のたびに画面を作り直さない）。</summary>
        void UpdateEcho()
        {
            if (_echoText == null) return;
            string s = App.RequestText ?? "";
            bool rec = App.VoiceTarget == "request" && App.Voice == LabApp.VoiceState.Recording;
            // 短い依頼は、助詞の後ろで2行に分ける（語の途中で折り返さない）。長い依頼は小さい字で流し込む
            string shown = rec ? "聞いています" : s.Length > 24 ? BreakJaLong(s) : s.Length > 0 ? BreakJa(s) : "何を発明しますか";
            int longest = shown.Split('\n').Max(x => x.Length);
            _echoText.fontSize = s.Length > 24 && !rec ? 18f : Mathf.Clamp(Mathf.Floor(270f / Mathf.Max(1, longest)), 18f, 28f);
            _echoText.text = shown;
            _echoText.color = rec || s.Length > 0 ? LabTheme.ConCy : LabTheme.ConInk;
            if (_echoState != null) { _echoState.text = rec ? "録音中" : s.Length > 0 ? "送信できます" : "入力待ち"; _echoState.color = rec || s.Length > 0 ? LabTheme.ConCy : LabTheme.ConMut; }
            if (_countText != null) _countText.text = $"{s.Length} / {RequestRules.MaxRequestLength} 文字";
        }

        /// <summary>日本語の短い文を、助詞や読点の後ろで2行に分ける（真ん中にいちばん近い切れ目）。</summary>
        public static string BreakJa(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= 10 || s.Length > 24 || s.Contains("\n")) return s ?? "";
            const string after = "をにでがはもとへ、。";
            int mid = s.Length / 2, best = -1;
            for (int i = 2; i < s.Length - 1; i++)
                if (after.IndexOf(s[i - 1]) >= 0 && (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid))) best = i;
            return best > 0 ? s.Substring(0, best) + "\n" + s.Substring(best) : s;
        }

        /// <summary>
        /// 長い依頼（計器の中では小さい字で流し込む）を、語の途中で折り返さないよう、文の切れ目で行に分ける。
        /// 1 行 perLine 字まで、行の長さがそろう切れ目を選ぶ。maxLines 行に収まらないときは、そのまま返す（文字の流し込みに任せる）。
        /// </summary>
        public static string BreakJaLong(string s, int perLine = 15, int maxLines = 5)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= perLine || s.Contains("\n")) return s ?? "";
            var cut = new List<int>();
            for (int i = 1; i < s.Length; i++) if (CanBreakAfter(s, i - 1)) cut.Add(i);
            cut.Add(s.Length);
            int n = cut.Count;
            for (int k = (s.Length + perLine - 1) / perLine; k <= maxLines; k++)
            {
                float ideal = s.Length / (float)k;
                var cost = new float[n, k + 1];
                var prev = new int[n, k + 1];
                for (int j = 0; j < n; j++) for (int m = 0; m <= k; m++) { cost[j, m] = float.MaxValue; prev[j, m] = -1; }
                for (int j = 0; j < n; j++) if (cut[j] <= perLine) cost[j, 1] = (cut[j] - ideal) * (cut[j] - ideal);
                for (int m = 2; m <= k; m++)
                    for (int j = 0; j < n; j++)
                        for (int i = 0; i < j; i++)
                        {
                            if (cost[i, m - 1] == float.MaxValue) continue;
                            int len = cut[j] - cut[i];
                            if (len > perLine) continue;
                            float c = cost[i, m - 1] + (len - ideal) * (len - ideal);
                            if (c < cost[j, m]) { cost[j, m] = c; prev[j, m] = i; }
                        }
                if (cost[n - 1, k] == float.MaxValue) continue;
                var at = new List<int>();
                for (int j = n - 1, m = k; m > 1; m--) { j = prev[j, m]; at.Add(cut[j]); }
                at.Reverse();
                var sb = new System.Text.StringBuilder();
                int from = 0;
                foreach (var a in at) { sb.Append(s, from, a - from).Append('\n'); from = a; }
                return sb.Append(s, from, s.Length - from).ToString();
            }
            return s;
        }

        /// <summary>
        /// s[i] の後ろで行を分けてよいか。読点・句点の後ろと、漢字・カタカナに付いた助詞の後ろ（「両手が」「雨を」）、
        /// 「ので」「ずに」の後ろだけ。ひらがなの中の同じ字（「ふさがる」の「が」）では分けない。
        /// </summary>
        static bool CanBreakAfter(string s, int i)
        {
            char c = s[i];
            if (i + 1 < s.Length && "、。，．）」』！？ぁぃぅぇぉっゃゅょー".IndexOf(s[i + 1]) >= 0) return false;
            if ("、。！？）」』".IndexOf(c) >= 0) return true;
            if ("をにがはでともへや".IndexOf(c) < 0 || i == 0) return false;
            char p = s[i - 1];
            bool kanjiOrKatakana = (p >= '\u4E00' && p <= '\u9FFF') || (p >= '\u30A0' && p <= '\u30FF') || (p < '\u3000' && char.IsLetterOrDigit(p));
            if (kanjiOrKatakana) return true;
            string two = s.Substring(i - 1, 2);
            return two == "ので" || two == "ずに" || two == "には" || two == "では";
        }

        // ---------------- S02 設計の確認 ----------------
        void BuildC02()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            var s = App.Sm.State;
            var dna = s == LabState.AwaitingApproval ? App.Preview : App.Current?.Current ?? App.Preview;
            if (s == LabState.GeneratingDesign) dna = null;
            if (s == LabState.AwaitingApproval && _explain && dna != null) { BuildC02Explain(dna); return; }

            c.Dial();
            // 外周：設計の進み（段階ごとの区画）
            var stages = DesignStageText.All;
            float span = 240f / stages.Length;
            for (int i = 0; i < stages.Length; i++)
            {
                var st = App.Stages[stages[i]];
                float a0 = 150f + i * span + 1.5f, a1 = 150f + (i + 1) * span - 1.5f;
                if (st == StageStatus.Done) c.G.Arc(ConsoleLayer.C, 270f, 16f, a0, a1, LabTheme.ConCy);
                else if (st == StageStatus.Running) c.Ghost.Arc(ConsoleLayer.C, 270f, 16f, a0, a1, LabTheme.ConCy);
                else c.G.Arc(ConsoleLayer.C, 270f, 16f, a0, a1, st == StageStatus.Failed ? LabTheme.ConRedDim : LabTheme.ConCyDeep);
            }
            // 設計中は、AI から届いた部品で作った形を見せる（部品ごとに受け取るとき。2026-12-07）
            var partial = s == LabState.GeneratingDesign ? App.StreamingDna : null;
            var shown = dna ?? partial;
            if (shown != null) ConTopView(shown, -1);
            if (s == LabState.GeneratingDesign)
            {
                c.BigWord("設計中", null, LabTheme.ConCy);
                _waitText = c.T(ConsoleLayer.C.x, 718f, "", 17f, LabTheme.ConMut, anchor: 0);
                _waitShownSec = -1;
                if (!App.GeneratingWithAi || App.Sm.State != LabState.GeneratingDesign) _waitLong = false;
            }
            else if (s == LabState.AwaitingApproval) c.BigWord("確認を待っています", "承認すると、発明台の上に組み立てます", LabTheme.ConInk);
            else c.BigWord("組み立て中", null, LabTheme.ConCy);

            // 左上：部品（設計ができるまでは依頼の内容。設計中に部品が届いたら、届いた部品）
            if (shown != null)
            {
                c.Plate(LX, 78f, PW, 468f, partial != null ? "届いた部品" : "部品",
                    partial != null ? $"{shown.Parts.Count} 点・設計の途中" : $"{shown.Parts.Count} 点・推定 {MassModel.TotalKg(shown):0.00} kg");
                // 設計中は新しく届いた部品が見えるように、後ろの 3 点を出す
                int show = shown.Parts.Count <= 4 ? shown.Parts.Count : 3;
                int first = partial != null ? shown.Parts.Count - show : 0;
                for (int i = 0; i < show; i++)
                {
                    var p = shown.Parts[first + i];
                    string type = PartTypeIfDifferent(shown, p);
                    c.Row(LX, 124f + i * 70f, PW, 66f, PartNames.Label(shown, p), p.Joint == null ? type : type != null ? type + "・関節つき" : "関節つき",
                        $"{LabCatalog.Shape(p.ShapeOrDefault)?.LabelJa ?? p.ShapeOrDefault}・{LabCatalog.Material(p.MaterialOrDefault)?.LabelJa ?? p.MaterialOrDefault}");
                }
                if (show < shown.Parts.Count) c.T(52f, 124f + show * 70f + 34f, partial != null ? $"前に届いた {shown.Parts.Count - show} 点" : $"ほか {shown.Parts.Count - show} 点", 16f, LabTheme.ConMut);
                c.T(48f, 432f, "依頼", 16f, LabTheme.ConMut);
                ConParas(48f, 444f, 414f, 540f, new[] { (App.RequestText, LabTheme.ConInk) }, 17f);
            }
            else
            {
                c.Plate(LX, 78f, PW, 468f, "依頼");
                ConParas(48f, 130f, 414f, 540f, new[]
                {
                    (App.RequestText, LabTheme.ConInk),
                    ("AI の出力はデータとして検証し、登録済みの部品と機能だけで組み立てます。", LabTheme.ConMut),
                    ("現実の製品としての安全性や実現性は保証しません。", LabTheme.ConMut),
                }, 18f);
            }

            // 左下：設計の進み（実際の処理の段階。進み具合の％は出さない）
            c.Plate(LX, 558f, PW, 190f, "設計の進み");
            for (int i = 0; i < stages.Length; i++)
            {
                var st = App.Stages[stages[i]];
                float y = 624f + i * 27f;
                bool done = st == StageStatus.Done, now = st == StageStatus.Running, failed = st == StageStatus.Failed;
                if (done) c.G.Rect(50f, y - 13f, 14f, 14f, LabTheme.ConCy);
                c.G.PolyLine(2f, failed ? LabTheme.ConRed : now || done ? LabTheme.ConCy : LabTheme.ConCyDim, true,
                    new Vector2(50f, y - 13f), new Vector2(64f, y - 13f), new Vector2(64f, y + 1f), new Vector2(50f, y + 1f));
                c.T(76f, y, DesignStageText.Label(stages[i]), 17f, failed ? LabTheme.ConRed : now ? LabTheme.ConCy : done ? LabTheme.ConInk : LabTheme.ConMut, bold: now);
                c.T(462f, y, done ? "済み" : now ? "処理中" : failed ? "失敗" : "", 16f, LabTheme.ConMut, anchor: 1);
            }

            // 右上：要望をどう確かめるか ／ 動きの手順
            c.Plate(RX, 78f, PW, 468f);
            if (dna == null)
            {
                c.T(RX + 20f, 112f, "要望の確かめ方", 20f, bold: true);
                c.T(RX + 20f, 160f, "設計ができると、ここに出ます", 17f, LabTheme.ConMut);
            }
            else
            {
                bool hasProgram = dna.Program != null;
                if (hasProgram) ConTabs(RX, 78f, new[] { "要望の確かめ方", "動きの手順" }, _tabR, i => { _tabR = i; Refresh(); }, "TabR");
                else c.T(RX + 20f, 112f, "要望の確かめ方", 20f, bold: true);
                if (hasProgram && _tabR == 1)
                {
                    // 動きの手順：文は AI ではなく、プログラムからアプリが定型文で作る（仕様 28.9）
                    var items = ProgramText.Rules(dna).Select(t => (t, LabTheme.ConInk)).ToList();
                    foreach (var w in (App.LastOutcome?.Report?.Warnings ?? new List<string>()).Where(w => w.Contains("ルール") || w.Contains("フラグ")).Take(2)) items.Add(("注意：" + w, LabTheme.ConRed));
                    ConParas(RX + 20f, 136f, 414f, 540f, items);
                }
                else ConNeeds(dna);
            }

            // 右下：検証
            c.Plate(RX, 558f, PW, 190f, "検証");
            var lines = new List<(string, Color)>();
            if (s == LabState.GeneratingDesign) lines.Add(("設計の完了を待っています", LabTheme.ConMut));
            else if (App.LastOutcome != null)
            {
                // 1行目は設計元（AI か見本か。つながらずに見本へ切り替えたときは、その理由も）。同じことを2行に書かない
                string madeBy = App.LastOutcome.Message;
                if (string.IsNullOrEmpty(madeBy)) madeBy = App.LastOutcome.Source == "ai" ? "AI が設計しました" : "見本の設計図を使いました";
                lines.Add((madeBy, LabTheme.ConInk));
                if (App.LastOutcome.Report != null) lines.Add((App.LastOutcome.Report.Summary, LabTheme.ConCy));
                foreach (var pnt in (App.LastOutcome.DesignPoints ?? new List<string>()).Take(2)) lines.Add((pnt, LabTheme.ConInk));
            }
            ConParas(RX + 20f, 606f, 414f, 742f, lines);

            var left = new List<ConBtn>(); ConBtn? primary = null;
            if (s == LabState.GeneratingDesign)
            {
                left.Add(new ConBtn("キャンセル", App.CancelGeneration, ConKind.Normal, 170f));
                // 60 秒を過ぎたら、待つか、見本の設計図に切り替えるかを選べる
                if (_waitLong) left.Add(new ConBtn("見本の設計図にする", App.UseOfflineInstead, ConKind.Normal, 230f));
            }
            else if (s == LabState.AwaitingApproval)
            {
                left.Add(new ConBtn("指示に戻る", App.BackToDraft, ConKind.Quiet, 170f));
                left.Add(new ConBtn("作り直す", AskRegenerate, ConKind.Normal, 150f));
                primary = new ConBtn("承認して組み立てる", App.ApprovePreview, ConKind.Primary, 330f);
            }
            ConFrame(left, primary, right: s == LabState.AwaitingApproval ? new List<ConBtn> { new ConBtn("製品の説明", () => ShowExplain(true), ConKind.Quiet, 170f) } : null);
        }

        /// <summary>
        /// 製品の説明：左に概要としくみ（要望ごとに、どの部品が何をするか）、右に部品の役割。部品を選ぶと上から見た図でオレンジに光る。
        /// 設計に説明が無い（見本・古い保存データ・AI を使わない設計）ときは、部品と機能の対応から作った文であることを示す。
        /// </summary>
        void BuildC02Explain(InventionDna dna)
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            int n = dna.Parts.Count;
            _explainPart = Mathf.Clamp(_explainPart, 0, Mathf.Max(0, n - 1));

            ConProduct(dna, _explainPart);
            c.BigWord(ConsoleLayer.Fit(dna.Name, 14), _zoom ? "オレンジの枠が、右で選んでいる部品" : "右で部品を選ぶと、その部品に寄ります", LabTheme.ConInk);

            // しくみ（要望ごとに、どの部品が何をするか）。設計に対応表が無いときは機能ごとの行から作る
            var rows = App.FunctionRows(dna, out bool rowsDerived);
            var needs = rows.Select((r, i) => !rowsDerived && i < dna.FunctionMap.Count ? dna.FunctionMap[i]
                : new FunctionNeed { Need = r.Need, Blocks = new List<string>(r.Blocks), Status = r.Status, Note = r.Note }).ToList();
            // 左上：製品の概要（しくみが定型文なら、そのことを下に書く）
            var ov = ProductExplain.Overview(dna);
            bool howDerived = needs.Any(nd => ProductExplain.How(dna, nd).Derived);
            c.Plate(LX, 78f, PW, 214f, "製品の概要");
            ConParas(48f, 128f, 414f, howDerived ? 258f : 280f, new[] { (ov.Derived ? "説明がありません" : ov.Value, ov.Derived ? LabTheme.ConMut : LabTheme.ConInk) }, 18f);

            // 左下：しくみ
            int pages = Mathf.Max(1, (needs.Count + ExplainNeedsPerPage - 1) / ExplainNeedsPerPage);
            _explainNeedPage = Mathf.Clamp(_explainNeedPage, 0, pages - 1);
            c.Plate(LX, 304f, PW, 444f, "しくみ");
            ConPager(LX, _explainNeedPage, pages, () => StepExplainNeedPage(-1), () => StepExplainNeedPage(+1), PW, 304f);
            float y = 356f;
            if (needs.Count == 0) c.T(48f, y + 24f, "要望の対応表がありません", 17f, LabTheme.ConMut);
            foreach (var need in needs.Skip(_explainNeedPage * ExplainNeedsPerPage).Take(ExplainNeedsPerPage))
            {
                var how = ProductExplain.How(dna, need);
                Color col = need.Status == "simulated" ? LabTheme.ConCy : need.Status == "unverifiable" ? LabTheme.ConMut : LabTheme.ConInk;
                c.G.Rect(LX + 8f, y, PW - 16f, 124f, VecGraphic.Soft(LabTheme.ConCy, 0.05f));
                c.TLine(LX + 24f, y + 28f, 280f, need.Need, 18f, bold: true);
                c.T(LX + PW - 24f, y + 28f, ProductExplain.StatusLabel(need.Status), 16f, col, bold: true, anchor: 1);
                c.TBox(LX + 24f, y + 42f, 406f, 78f, how.Value, 16f, LabTheme.ConMut);
                y += 128f;
            }

            // 右：部品の役割（選ぶと上から見た図で光る）
            c.Plate(RX, 78f, PW, 670f, "部品の役割", n > 0 ? $"{_explainPart + 1} / {n} 点" : "0 点");
            if (n > ExplainPartWindow)
            {
                c.Tri(RX + 232f, 86f, -1, () => SelectExplainPart(_explainPart - 1), enabled: _explainPart > 0, name: "Part");
                c.Tri(RX + 282f, 86f, +1, () => SelectExplainPart(_explainPart + 1), enabled: _explainPart < n - 1, name: "Part");
            }
            int start = Mathf.Clamp(_explainPart - 1, 0, Mathf.Max(0, n - ExplainPartWindow));
            for (int i = start; i < Mathf.Min(n, start + ExplainPartWindow); i++)
            {
                var p = dna.Parts[i]; int idx = i;
                c.Row(RX, 128f + (i - start) * 58f, PW, 56f, PartNames.Label(dna, p), PartTypeIfDifferent(dna, p),
                    null, sel: i == _explainPart, onClick: () => SelectExplainPart(idx), name: "ExplainPart");
            }
            if (n > 0)
            {
                var sel = dna.Parts[_explainPart];
                var role = ProductExplain.Role(dna, sel);
                float ry = 128f + Mathf.Min(n, ExplainPartWindow) * 58f + 20f;
                c.T(RX + 24f, ry + 8f, "この部品の役割", 16f, LabTheme.ConMut);
                float ey = ConParas(RX + 24f, ry + 20f, 406f, ry + 130f, new[] { (role.Value, LabTheme.ConInk) }, 19f);
                var blocks = ProductExplain.BehaviorsOf(dna, sel);
                var mat = LabCatalog.Material(sel.MaterialOrDefault);
                var facts = new List<(string, Color)>
                {
                    ("受け持つ機能：" + (blocks.Count > 0 ? string.Join("・", blocks) : "なし。形を支え、まとめる部品"), LabTheme.ConMut),
                    ($"{LabCatalog.Shape(sel.ShapeOrDefault)?.LabelJa ?? sel.ShapeOrDefault}・{mat?.LabelJa ?? sel.MaterialOrDefault}　{sel.Scale.x:0.00}×{sel.Scale.y:0.00}×{sel.Scale.z:0.00} m　{MassModel.Part(sel).Kg:0.00} kg", LabTheme.ConMut),
                };
                if (sel.Joint != null) facts.Add(("動作プログラムが関節を動かす", LabTheme.ConMut));
                ConParas(RX + 24f, Mathf.Max(ey + 4f, ry + 100f), 406f, 740f, facts, 16f);
            }

            var st = App.Sm.State;
            // 承認は説明のページからもできる（設計の確認のページは、くわしく見たい人だけ開く）
            if (st == LabState.AwaitingApproval)
                ConFrame(new List<ConBtn> { new ConBtn("指示に戻る", App.BackToDraft, ConKind.Quiet, 170f), new ConBtn("作り直す", AskRegenerate, ConKind.Normal, 150f) },
                    new ConBtn("承認して組み立てる", App.ApprovePreview, ConKind.Primary, 330f),
                    right: new List<ConBtn> { new ConBtn("設計の確認", () => ShowExplain(false), ConKind.Quiet, 170f) });
            else
                ConFrame(new List<ConBtn>(), new ConBtn(st == LabState.Editing ? "編集に戻る" : st == LabState.ReviewingResult ? "結果に戻る" : "保存の画面に戻る",
                    () => ShowExplain(false), ConKind.Primary, 330f));
        }

        /// <summary>要望ごとの確かめ方（検証する／単純化／動きで見せる／検証できない）。</summary>
        void ConNeeds(InventionDna dna)
        {
            var c = _con;
            const float RX = ConsoleLayer.RX, PW = ConsoleLayer.PW;
            var rows = App.FunctionRows(dna, out bool derived);
            // 確かめるべき法律（2026-12-07。SERVICE_READINESS 114）：要望の後ろに並べる。合否は出さない
            var laws = LegalChecklist.For(dna);
            rows.AddRange(laws.Select(l => new FunctionRow { Need = l.Law, Status = "law", Note = l.Why }));
            if (_needPageFor != dna.Id + "#" + dna.Revision) { _needPageFor = dna.Id + "#" + dna.Revision; _needPage = 0; }
            int pages = Mathf.Max(1, (rows.Count + NeedsPerPage - 1) / NeedsPerPage);
            _needPage = Mathf.Clamp(_needPage, 0, pages - 1);
            ConPager(RX, _needPage, pages, () => StepNeedPage(-1), () => StepNeedPage(+1));
            float y = 132f;
            if (rows.Count == 0) { c.T(RX + 20f, y + 30f, "機能がありません", 17f, LabTheme.ConMut); return; }
            foreach (var r in rows.Skip(_needPage * NeedsPerPage).Take(NeedsPerPage))
            {
                bool law = r.Status == "law";
                string label = law ? "確かめる法律" : r.Status == "simulated" ? "実験で測る" : r.Status == "simplified" ? "単純化して測る" : r.Status == "demonstrated" ? "動きで見せる" : "確かめられない";
                Color col = law ? LabTheme.ConOr : r.Status == "simulated" ? LabTheme.ConCy : r.Verifiable ? LabTheme.ConInk : LabTheme.ConMut;
                string detail;
                if (law) detail = r.Note;
                else if (!r.Verifiable && laws.Count > 0 && LegalChecklist.IsLegalNeed(new FunctionNeed { Need = r.Need, Note = r.Note })) detail = "法律の要望：後ろの「確かめる法律」を見る";
                else if (!r.Verifiable) detail = "理由：" + (r.Note.Length > 0 ? r.Note : "記載なし");
                else if (r.Status == "simplified" && r.Note.Length > 0) detail = (r.PlanTitle != null ? $"実験：{r.PlanTitle}　" : "") + "単純化：" + r.Note;
                else detail = (r.BlocksJa.Length > 0 ? "機能：" + r.BlocksJa + "　" : r.MetricsJa.Length > 0 ? "計測：" + r.MetricsJa + "　" : "") + (r.PlanTitle != null ? $"実験：{r.PlanTitle}" : "この版の実験の候補では動きません");
                c.G.Rect(RX + 8f, y, PW - 16f, 88f, VecGraphic.Soft(LabTheme.ConCy, 0.05f));
                c.TLine(RX + 24f, y + 28f, 406f, r.Need, 18f);
                c.TLine(RX + 24f, y + 54f, 406f, detail, 16f, LabTheme.ConMut);
                c.T(RX + 24f, y + 78f, label, 16f, col, bold: true);
                y += 96f;
            }
        }

        string _galleryDnaFor;
        InventionDna _galleryDna;
        InventionDna GalleryDna(string id)
        {
            if (id == null) return null;
            if (id != _galleryDnaFor) { _galleryDnaFor = id; _galleryDna = App.Repo.Load(id, out _)?.Current; }
            return _galleryDna;
        }

        // ---------------- エラー ----------------
        void BuildCError()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            c.Dial(rings: false, dirs: false, orbit: false);
            c.Gauge(null, 100f);
            bool offline = App.ProxyOnline == false || App.ErrorKind == DesignStatus.Offline;
            string head = App.ErrorInBuild ? "組み立てられませんでした" : App.ErrorKind == DesignStatus.Unsupported ? "今の部品では作れません" : offline ? "AI につながりません" : "設計できませんでした";
            // 失敗は赤と × で示す（色だけに頼らない）
            c.BigWord("× " + head, null, LabTheme.ConRed);
            c.Plate(LX, 78f, PW, 670f, "起きたこと");
            var items = new List<(string, Color)> { (App.ErrorMessage ?? "原因が分かりません", LabTheme.ConInk) };
            foreach (var s in App.ErrorSuggestions) items.Add((s, LabTheme.ConMut));
            ConParasJa(48f, 130f, 414f, 740f, items, 18f); // 語の切れ目で折り返す（「もう一度」が「も／う一度」に割れないように）
            // 見本から選ぶ（AI が使えなくても、検証済みの見本の設計図で続けられる）
            c.Plate(RX, 78f, PW, 670f, "見本から選ぶ", "AI を使わずに作る");
            for (int i = 0; i < Mathf.Min(9, QuickInventions.All.Length); i++)
            {
                var item = QuickInventions.All[i];
                c.Row(RX, 124f + i * 68f, PW, 64f, item.Title, $"{item.Kind}・{item.Experiment}",
                    onClick: () => App.BuildQuickOffline(item.Request), name: "ErrQuick" + i);
            }
            var left = new List<ConBtn> { new ConBtn("指示に戻る", App.DismissError, ConKind.Quiet, 170f) };
            // つながらないときと、今の部品では作れないときは、同じ依頼でもう一度試しても変わらないので出さない
            // 組み立ての失敗も、設計からやり直すと AI の料金がかかるので出さない（設計は指示の画面から戻れる）
            if (!offline && !App.ErrorInBuild && App.ErrorKind != DesignStatus.Unsupported) left.Add(new ConBtn("もう一度", App.SubmitRequest, ConKind.Normal, 150f));
            ConFrame(left, null);
        }

        // ---------------- S06 保存 ----------------
        void BuildC06()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            var dataNote = new[]
            {
                ("発明の設計：部品・機能・値", LabTheme.ConInk), ("改良の履歴：30 版まで", LabTheme.ConInk),
                ("実験の記録：条件・計測値", LabTheme.ConInk), ("依頼の言葉：声そのものは保存しません", LabTheme.ConInk),
            };
            if (App.Sm.State == LabState.Saved)
            {
                var inv = App.Current; var dna = inv?.Current;
                if (inv != null && App.Publish != PublishStep.None && App.Publish != PublishStep.ConfirmWithdraw) { BuildPublish(inv); return; }
                c.Dial();
                if (dna != null) { ConTopView(dna, -1); ConLastResult("最後の実験の"); }
                c.Plate(LX, 78f, PW, 468f, "保存しました");
                ConParasJa(48f, 130f, 414f, 540f, new[]
                {
                    ($"{dna?.Name} Rev.{dna?.Revision}", LabTheme.ConCy),
                    ($"実験の記録 {inv?.Experiments.Count ?? 0} 件も含みます", LabTheme.ConInk),
                    ("保存先はこの端末です", LabTheme.ConMut),
                }, 18f);
                c.Plate(LX, 558f, PW, 190f, "保存される内容");
                ConParas(48f, 606f, 414f, 742f, dataNote);
                c.Plate(RX, 78f, PW, 468f, "次にすること");
                // 編集を続けるは下の帯にあるので、ここには置かない
                c.Button(RX + 20f, 130f, 414f, 56f, "保存した発明を見る", App.OpenGallery);
                ConLibrarySection(inv);
                ConPairSection();
                ConFrame(new List<ConBtn> { new ConBtn("編集を続ける", App.ContinueEditing, ConKind.Normal, 180f) }, new ConBtn("新しい発明を始める", App.NewInvention, ConKind.Primary, 320f),
                    right: new List<ConBtn> { new ConBtn("製品の説明", OpenExplain, ConKind.Quiet, 170f, dna != null) });
                return;
            }

            // 一覧（新しい順に 6 件ずつ）
            if (_galleryShownFor != App.GalleryOpenCount) { _galleryShownFor = App.GalleryOpenCount; _galleryPage = 0; _galleryTag = null; _galleryDnaFor = null; }
            if (App.GalleryTrash) { BuildTrash(); return; }
            _trashPage = 0; _trashPick = null;
            if (_galleryTag != null && !App.GalleryEntries.Any(x => x.Tags.Contains(_galleryTag))) _galleryTag = null;
            var entries = GalleryFilter.Apply(App.GalleryEntries, _galleryTag);
            int gPages = GalleryPages(entries.Count);
            _galleryPage = Mathf.Clamp(_galleryPage, 0, gPages - 1);
            var page = entries.Skip(_galleryPage * GalleryPerPage).Take(GalleryPerPage).ToList();
            var pick = page.FirstOrDefault(e => e.Id == _galleryPick) ?? page.FirstOrDefault();

            // 真ん中：選んだ発明の立体（見分けやすいように）と、最後の実験
            var pickDna = GalleryDna(pick?.Id);
            if (pickDna != null) ConProduct(pickDna, -1);
            else { c.Dial(rings: false, dirs: false); c.Gauge(null, 100f); }
            if (pick != null)
            {
                c.T(ConsoleLayer.C.x, 650f, ConsoleLayer.Fit(pick.Name, 22), 24f, LabTheme.ConInk, bold: true, anchor: 0, halo: true);
                c.BigWord(pick.Tested ? "実験済み" : "未実験", pick.Tested ? "開くと、最後の実験の結果が見られます" : "開いて、実験で確かめましょう", pick.Tested ? LabTheme.ConCy : LabTheme.ConMut);
            }
            else c.BigWord("まだありません", "発明して保存すると、ここに並びます");

            c.Plate(LX, 78f, PW, 670f, "分類で絞り込む");
            var counts = GalleryFilter.Counts(App.GalleryEntries);
            c.Row(LX, 124f, PW, 54f, "すべて", right: $"{App.GalleryEntries.Count} 件", sel: _galleryTag == null, onClick: _galleryTag == null ? (UnityAction)null : () => SetGalleryTag(null), name: "TagAll");
            int ti = 1;
            foreach (var (tag, n) in counts.Take(9))
            {
                string id = tag.Id; bool on = _galleryTag == id;
                c.Row(LX, 124f + ti++ * 58f, PW, 54f, tag.LabelJa, right: $"{n} 件", sel: on, onClick: on ? (UnityAction)null : () => SetGalleryTag(id), name: "Tag");
            }
            c.Plate(RX, 78f, PW, 468f, "保存した発明");
            ConPager(RX, _galleryPage, gPages, () => StepGalleryPage(-1), () => StepGalleryPage(+1));
            for (int i = 0; i < page.Count; i++)
            {
                var e = page[i]; string id = e.Id; bool on = e == pick;
                c.Row(RX, 124f + i * 68f, PW, 64f, ConsoleLayer.Fit(e.Name, 20), $"{(e.HasProgram ? "動きつき・" : "")}{ConsoleLayer.Fit(e.TagsJa, 10)}・{(e.Tested ? "実験済み" : "未実験")}{GalleryPublishState(e.Id)}", $"Rev.{e.Revision}",
                    sel: on, onClick: on ? (UnityAction)null : () => { _galleryPick = id; Refresh(); }, name: "Card_" + e.Id);
            }
            if (entries.Count == 0) ConParas(RX + 20f, 130f, 414f, 540f, new[] { ("保存した発明はまだありません", LabTheme.ConMut) }, 17f);

            if (App.PendingDeleteId != null)
            {
                // 削除の確認（同じ板の中で確かめる）。削除した発明はごみ箱に 30 日残る。公開中なら、先に公開をやめる（2026-12-14、131）
                var del = App.GalleryEntries.FirstOrDefault(x => x.Id == App.PendingDeleteId);
                string pub = App.PublicationToWithdraw(App.PendingDeleteId, out bool unsure);
                bool online = App.ProxyOnline == true;
                string head = unsure ? "公開したことがある発明です。" : "公開中です。";
                string note = pub == null ? $"ごみ箱に移します。{InventionRepository.TrashDays} 日のうちは戻せます"
                    : !online ? head + "公開をやめるには PC とのつながりが要ります"
                    : head + (unsure ? "公開中なら、公開をやめてからごみ箱に移します" : "公開をやめてから、ごみ箱に移します");
                c.Plate(RX, 558f, PW, 190f, "削除しますか");
                ConParasJa(RX + 20f, 606f, 414f, 690f, new[]
                {
                    (ConsoleLayer.Fit(del?.Name ?? App.PendingDeleteId, 22), LabTheme.ConInk),
                    (note, pub == null ? LabTheme.ConMut : online ? LabTheme.ConOr : LabTheme.ConRed),
                });
                c.Button(RX + 20f, 696f, 200f, 46f, "やめる", App.CancelDelete, ConKind.Normal, 18f, !App.DeleteBusy);
                c.Button(RX + 228f, 696f, 206f, 46f, App.DeleteBusy ? "公開をやめています" : pub != null ? "公開をやめて削除" : "削除する", App.ConfirmDelete, ConKind.Danger, 18f,
                    !App.DeleteBusy && (pub == null || online));
            }
            else
            {
                c.Plate(RX, 558f, PW, 190f, "選んだ発明");
                if (pick != null)
                {
                    string when = pick.UpdatedAt != null && pick.UpdatedAt.Length >= 16 ? pick.UpdatedAt.Substring(5) : pick.UpdatedAt;
                    var info = new[] { ("分類", pick.TagsJa), ("版", $"Rev.{pick.Revision}"), ("更新", when) };
                    for (int i = 0; i < info.Length; i++) { c.T(RX + 20f, 622f + i * 26f, info[i].Item1, 16f, LabTheme.ConMut); c.TLine(RX + 100f, 622f + i * 26f, 334f, info[i].Item2, 17f); }
                    string pid = pick.Id;
                    c.Button(RX + 20f, 696f, 200f, 46f, "複製", () => App.Duplicate(pid), ConKind.Normal, 18f);
                    c.Button(RX + 228f, 696f, 206f, 46f, "削除", () => App.AskDelete(pid), ConKind.Quiet, 18f);
                }
            }
            string openId = pick?.Id;
            ConFrame(new List<ConBtn> { new ConBtn("戻る", App.CloseGallery, ConKind.Quiet, 140f), new ConBtn("新しい発明", App.NewInvention, ConKind.Normal, 170f) },
                new ConBtn("開く", () => { if (openId != null) App.LoadFromGallery(openId); }, ConKind.Primary, 240f, openId != null),
                right: new List<ConBtn> { new ConBtn("ごみ箱", App.OpenTrash, ConKind.Quiet, 150f, !App.DeleteBusy) });
        }

        int _trashPage;
        string _trashPick;

        /// <summary>
        /// 保存した発明の一覧の「ごみ箱」：削除した発明を 30 日のうちは戻せる（2026-12-14、SERVICE_READINESS 131。
        /// 前は削除の確認に「元に戻せません」と出ていたが、実際はごみ箱に残り、戻す画面が無かった）。
        /// </summary>
        void BuildTrash()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            int days = InventionRepository.TrashDays;
            var entries = App.TrashEntries;
            int pages = GalleryPages(entries.Count);
            _trashPage = Mathf.Clamp(_trashPage, 0, pages - 1);
            var page = entries.Skip(_trashPage * GalleryPerPage).Take(GalleryPerPage).ToList();
            var pick = page.FirstOrDefault(e => e.Id == _trashPick) ?? page.FirstOrDefault();
            var now = System.DateTime.UtcNow;
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            // 真ん中：選んだ発明の立体と、残りの日数
            if (pick?.Dna != null) ConProduct(pick.Dna, -1);
            else { c.Dial(rings: false, dirs: false); c.Gauge(null, 100f); }
            if (pick != null)
            {
                c.T(ConsoleLayer.C.x, 650f, ConsoleLayer.Fit(pick.Name, 22), 24f, LabTheme.ConInk, bold: true, anchor: 0, halo: true);
                c.BigWord($"あと {pick.DaysLeft(now)} 日", "戻すと、保存した発明の一覧に入ります", LabTheme.ConMut);
            }
            else c.BigWord("空です", $"削除した発明は、ここに {days} 日残ります");

            c.Plate(LX, 78f, PW, 670f, "ごみ箱");
            ConParasJa(48f, 130f, 414f, 740f, new[]
            {
                ($"削除した発明は、ここに {days} 日残ります", LabTheme.ConInk),
                ("戻すと、改良の履歴と実験の記録も一緒に戻ります", LabTheme.ConInk),
                ($"{days} 日を過ぎると、次にアプリを開いたときに消えます", LabTheme.ConMut),
                ("公開をやめた発明も、戻せば保存の画面から公開し直せます", LabTheme.ConMut),
            }, 17f);

            c.Plate(RX, 78f, PW, 468f, "ごみ箱の発明");
            ConPager(RX, _trashPage, pages, () => { _trashPage--; Refresh(); }, () => { _trashPage++; Refresh(); });
            for (int i = 0; i < page.Count; i++)
            {
                var e = page[i]; string id = e.Id; bool on = e == pick;
                c.Row(RX, 124f + i * 68f, PW, 64f, ConsoleLayer.Fit(e.Name, 20), $"{ConsoleLayer.Fit(e.TagsJa, 10)}・あと {e.DaysLeft(now)} 日{GalleryPublishState(e.Id)}", $"Rev.{e.Revision}",
                    sel: on, onClick: on ? (UnityAction)null : () => { _trashPick = id; Refresh(); }, name: "Trash_" + e.Id);
            }
            if (entries.Count == 0) ConParas(RX + 20f, 130f, 414f, 540f, new[] { ("ごみ箱は空です", LabTheme.ConMut) }, 17f);

            c.Plate(RX, 558f, PW, 190f, "選んだ発明");
            if (pick != null)
            {
                var info = new[]
                {
                    ("削除", pick.DeletedAtUtc.ToLocalTime().ToString("MM-dd HH:mm", inv)),
                    ("期限", pick.KeepUntilUtc.ToLocalTime().ToString("MM-dd HH:mm", inv) + " まで"),
                    ("版", $"Rev.{pick.Revision}"),
                };
                for (int i = 0; i < info.Length; i++) { c.T(RX + 20f, 622f + i * 26f, info[i].Item1, 16f, LabTheme.ConMut); c.TLine(RX + 100f, 622f + i * 26f, 334f, info[i].Item2, 17f); }
            }
            string restoreId = pick?.Id;
            ConFrame(new List<ConBtn> { new ConBtn("保存した発明に戻る", App.CloseTrash, ConKind.Quiet, 240f) },
                new ConBtn("戻す", () => { if (restoreId != null) App.RestoreFromTrash(restoreId); }, ConKind.Primary, 240f, restoreId != null));
        }
    }
}
