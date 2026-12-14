using System.Collections.Generic;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>画面の上に重ねる確認（保存していない変更）。</summary>
    public sealed partial class LabUI
    {
        /// <summary>保存していない発明を捨てる前の確認。真ん中の列に重ね、下の帯の操作は出さない（答えるまで進ませない）。</summary>
        void BuildCLeave()
        {
            var c = _con;
            var dna = App.Current?.Current;
            const float x = 470f, y = 180f, w = 660f, h = 420f;
            c.Plate(x, y, w, h, "保存していない変更があります");
            string name = dna != null ? $"{ConsoleLayer.Fit(dna.Name, 18)} Rev.{dna.Revision} " : "今の発明";
            ConParas(x + 28f, y + 66f, w - 56f, y + 262f, new[]
            {
                ($"{name}を、まだ保存していません。", LabTheme.ConInk),
                ($"保存せずに{App.LeavePrompt}と、この設計と改良の記録は消え、元に戻せません。", LabTheme.ConMut),
            }, 20f);
            // 3つまで・間を 20 mm 以上あける。消える操作は赤い枠
            const float bw = 188f, gap = 22f, by = y + h - 104f;
            float bx = x + (w - (bw * 3f + gap * 2f)) * 0.5f;
            c.Button(bx, by, bw, 68f, "保存して進む", App.LeaveSaveAndGo, ConKind.Primary, 21f);
            c.Button(bx + bw + gap, by, bw, 68f, "保存せずに進む", App.LeaveDiscardAndGo, ConKind.Danger, 21f);
            c.Button(bx + (bw + gap) * 2f, by, bw, 68f, "やめる", App.LeaveCancel, ConKind.Normal, 21f);
            ConFrame(new List<ConBtn>(), null);
        }

        // ---------------- 設定 ----------------
        bool _settings;
        LabState _settingsFrom;
        public bool SettingsOpen => _settings;
        public void ToggleSettings() { _settings = !_settings; _settingsFrom = App.Sm.State; Refresh(); }

        /// <summary>画面が変わったら設定を閉じる（実験が終わった・設計ができたなど）。</summary>
        void SyncSettings() { if (_settings && App.Sm.State != _settingsFrom) _settings = false; }

        /// <summary>設定：表示の大きさ、パネルの高さ・位置、座位と立位、効果音、読み上げ、明滅。</summary>
        void BuildCSettings()
        {
            var c = _con;
            const float x = 400f, y = 84f, w = 800f, h = 668f, lx = x + 32f, bx0 = x + 300f, bw = 150f, bh = 56f, gap = 20f;
            c.Plate(x, y, w, h, "設定");
            float ry = y + 76f;
            void Label(string text, string sub)
            {
                c.T(lx, ry + 36f, text, 20f, bold: true);
                if (sub != null) c.T(lx, ry + 60f, sub, 16f, LabTheme.ConMut);
            }
            void Choice(int i, string label, bool on, UnityEngine.Events.UnityAction act) =>
                c.Button(bx0 + i * (bw + gap), ry, bw, bh, label, act, on ? ConKind.On : ConKind.Normal, 19f);

            Label("表示の大きさ", "文字も図も大きくなる");
            for (int i = 0; i < LabApp.PanelScaleNames.Length; i++) { int k = i; Choice(i, LabApp.PanelScaleNames[i], App.PanelScaleIndex == i, () => App.SetPanelScale(k)); }
            ry += 96f;
            Label("パネルの位置", "右手の A・B でも変えられる");
            c.Button(bx0, ry, bw, bh, "下げる", () => App.NudgeConsoleHeight(-1), ConKind.Normal, 19f);
            c.Button(bx0 + bw + gap, ry, bw, bh, "上げる", () => App.NudgeConsoleHeight(+1), ConKind.Normal, 19f);
            c.Button(bx0 + (bw + gap) * 2f, ry, bw, bh, "位置を戻す", App.RecenterToHead, ConKind.Normal, 18f);
            ry += 96f;
            Label("姿勢", "座ると視点を 40 cm 上げる");
            Choice(0, "立って使う", !App.Seated, () => { if (App.Seated) App.ToggleSeated(); });
            Choice(1, "座って使う", App.Seated, () => { if (!App.Seated) App.ToggleSeated(); });
            ry += 96f;
            Label("効果音", null);
            Choice(0, "鳴らす", App.SoundOn, () => { if (!App.SoundOn) App.ToggleSound(); });
            Choice(1, "鳴らさない", !App.SoundOn, () => { if (App.SoundOn) App.ToggleSound(); });
            ry += 96f;
            Label("読み上げ", "設計・結果・保存を声で知らせる");
            Choice(0, "読み上げる", App.SpeechOn, () => { if (!App.SpeechOn) App.ToggleSpeech(); });
            Choice(1, "読み上げない", !App.SpeechOn, () => { if (App.SpeechOn) App.ToggleSpeech(); });
            ry += 96f;
            Label("明滅", "改良案などの点滅");
            Choice(0, "点滅させる", !App.ReduceMotion, () => { if (App.ReduceMotion) App.ToggleReduceMotion(); });
            Choice(1, "止める", App.ReduceMotion, () => { if (!App.ReduceMotion) App.ToggleReduceMotion(); });
            ConFrame(new List<ConBtn>(), new ConBtn("閉じる", ToggleSettings, ConKind.Primary, 240f),
                right: new List<ConBtn> { new ConBtn("案内をもう一度見る", () => { _settings = false; App.RestartGuide(); }, ConKind.Normal, 240f) });
        }

        /// <summary>取り返しのつかない操作の確認（真ん中に重ねる）。</summary>
        void BuildCConfirm()
        {
            var c = _con;
            const float x = 470f, y = 220f, w = 660f, h = 340f;
            c.Plate(x, y, w, h, App.ConfirmTitle);
            ConParas(x + 28f, y + 66f, w - 56f, y + h - 120f, new[] { (App.ConfirmBody, LabTheme.ConInk) }, 20f);
            const float bw = 220f, gap = 22f, by = y + h - 100f;
            float bx = x + (w - (bw * 2f + gap)) * 0.5f;
            c.Button(bx, by, bw, 68f, App.ConfirmOk, App.ConfirmYes, ConKind.Danger, 21f);
            c.Button(bx + bw + gap, by, bw, 68f, "やめる", App.ConfirmNo, ConKind.Normal, 21f);
            ConFrame(new List<ConBtn>(), null);
        }

        // ---------------- 名前を変える ----------------
        TMPro.TMP_InputField _renameInput;
        TMPro.TextMeshProUGUI _renameCount;

        /// <summary>編集の画面の「名前を変える」：今の名前が入った入力欄を真ん中に重ねる（Quest のキーボードか「話す」で入れる）。</summary>
        void BuildCRename()
        {
            var c = _con;
            var inv = App.Current;
            const float x = 470f, y = 180f, w = 660f, h = 460f; // 知らせと注意 2 つが並んでも収まる高さ
            c.Plate(x, y, w, h, "名前を変える");
            _renameInput = c.Input(x + 28f, y + 76f, w - 56f, 64f, $"{LabCatalog.MaxNameLength} 字までの名前", LabCatalog.MaxNameLength, App.SetRenameDraft, strong: true);
            _renameInput.SetTextWithoutNotify(App.RenameDraft);
            _renameInput.onSelect.AddListener(_ => App.CancelVoice()); // 録音中はシステムキーボードが開かないため、入力欄を選んだら録音をやめる
            _renameInput.onValueChanged.AddListener(_ => UpdateRenameCount());
            bool mine = App.VoiceTarget == "name";
            bool rec = mine && App.Voice == LabApp.VoiceState.Recording, conv = mine && App.Voice == LabApp.VoiceState.Transcribing;
            c.Button(x + 28f, y + 152f, 120f, 52f, rec ? "止める" : conv ? "変換中" : "話す", () => App.ToggleVoice("name"), rec ? ConKind.On : ConKind.Normal, 19f,
                (App.Voice == LabApp.VoiceState.Idle && App.ProxyOnline != false) || rec);
            _renameCount = c.T(x + w - 28f, y + 186f, "", 17f, LabTheme.ConMut, anchor: 1);
            UpdateRenameCount();

            var items = new List<(string, Color)>();
            if (App.RenameWarning != null) items.Add((App.RenameWarning, LabTheme.ConRed));
            else if (rec) items.Add(($"録音中：{VoiceInput.MaxSeconds} 秒まで。話し終えたら止めるを押す", LabTheme.ConCy));
            else if (conv) items.Add(("声を文字にしています", LabTheme.ConCy));
            items.Add(("版の番号は変わりません。前の版にも同じ名前が付きます", LabTheme.ConMut));
            if (inv != null && App.MineFor(inv.Current.Id) != null) items.Add(("公開中のページは「公開を更新する」まで前の名前のままです", LabTheme.ConMut));
            ConParasJa(x + 28f, y + 222f, w - 56f, y + h - 112f, items, 17f);

            const float bw = 220f, gap = 22f, by = y + h - 100f;
            float bx = x + (w - (bw * 2f + gap)) * 0.5f;
            c.Button(bx, by, bw, 68f, "変える", App.ApplyRename, ConKind.Primary, 21f, App.Voice == LabApp.VoiceState.Idle || !mine);
            c.Button(bx + bw + gap, by, bw, 68f, "やめる", App.CancelRename, ConKind.Normal, 21f);
            ConFrame(new List<ConBtn>(), null);
        }

        void UpdateRenameCount()
        {
            if (_renameCount == null) return;
            int n = (_renameInput != null ? _renameInput.text : App.RenameDraft ?? "").Trim().Length;
            _renameCount.text = $"{n} / {LabCatalog.MaxNameLength} 字";
            _renameCount.color = n > LabCatalog.MaxNameLength ? LabTheme.ConRed : LabTheme.ConMut;
        }

        void AskRegenerate() => App.AskConfirm("作り直しますか",
            App.ProxyOnline == true ? "今の設計は消え、AI にもう一度設計を頼みます。30〜50 秒ほどかかり、AI の利用料もかかります。"
                                    : "今の設計は消え、もう一度設計します。",
            "作り直す", App.Regenerate);

        /// <summary>
        /// 指示の画面の「AI に設計させる」：承認を待っている設計があれば、消えることを先に伝える（2026-12-09、132）。
        /// 依頼の文に問題があるときは、確認を出さずにその知らせを出す。
        /// </summary>
        void AskSubmit()
        {
            if (!App.HasPendingDesign || RequestRules.Check(App.RequestText) != null) { App.SubmitRequest(); return; }
            App.AskConfirm("新しく設計しますか",
                $"承認を待っている設計「{ConsoleLayer.Fit(App.Preview.Name, 16)}」は消えます。"
                + (App.ProxyOnline == true ? "AI の設計には 30〜50 秒ほどかかり、AI の利用料もかかります。" : ""),
                "設計する", App.SubmitRequest);
        }

        // ---------------- 初めての人への案内 ----------------
        Rect? _primaryRect;

        /// <summary>案内の板（真ん中の上）と、次に押す所のオレンジの枠。</summary>
        void ConGuide()
        {
            var c = _con;
            var st = App.Sm.State;
            int step = App.GuideStep;
            string title = "案内", body = null;
            Rect? target = null;
            var buttons = new List<ConBtn>();
            if (step < LabApp.GuideDraftSteps && (st == LabState.Drafting || st == LabState.Idle))
            {
                switch (step)
                {
                    case 0:
                        title = "ようこそ";
                        body = "言葉で頼むと AI が道具を設計し、実験で確かめて直せます。雨具を例に、2〜3 分で一通り試しましょう。";
                        buttons.Add(new ConBtn("始める", App.GuideNext, ConKind.Primary, 150f, size: 19f));
                        break;
                    case 1:
                        body = "コントローラーのトリガーを引くと、レイの先のボタンを押せます。練習に「押してみる」を押してください。";
                        buttons.Add(new ConBtn("押してみる", App.GuideNext, ConKind.Primary, 150f, size: 19f));
                        break;
                    case 2:
                        body = "右の「例から選ぶ」で、いちばん上の雨具を選んでください。";
                        target = new Rect(ConsoleLayer.RX + 4f, 120f, ConsoleLayer.PW - 8f, 72f);
                        break;
                    default:
                        body = "下の真ん中のボタンを押すと、設計が始まります。";
                        target = _primaryRect;
                        break;
                }
            }
            else
            {
                switch (st)
                {
                    case LabState.GeneratingDesign: case LabState.Building: body = "設計を待っています。AI はふつう 30〜50 秒かかります。"; break;
                    case LabState.AwaitingApproval: body = "設計ができました。中身を確かめたら「承認して組み立てる」を押してください。"; target = _primaryRect; break;
                    case LabState.Editing: body = "発明台に試作品ができました。左の値を変えて直すこともできます。「実験へ進む」で確かめましょう。"; target = _primaryRect; break;
                    case LabState.ConfiguringTest: body = "実験の条件を確かめて「実験を始める」を押してください。"; target = _primaryRect; break;
                    case LabState.RunningTest: body = "実験中です。正面の実験場を見てください。"; break;
                    case LabState.ReviewingResult:
                        body = "結果は ✓ 合格 か × 不合格 で示します。届かなければ「編集して改良する」で直して、もう一度確かめます。";
                        buttons.Add(new ConBtn("案内を終える", App.EndGuide, ConKind.Primary, 170f, size: 18f));
                        break;
                    case LabState.Error: body = "うまくいかないときは、右の見本から選んでも続けられます。"; break;
                }
            }
            if (body == null) return;
            if (target.HasValue) { var t = target.Value; c.SelBox(t.x - 6f, t.y - 6f, t.width + 12f, t.height + 12f); }
            const float x = 470f, y = 76f, w = 660f, h = 156f;
            c.Plate(x, y, w, h, title);
            float tw = buttons.Count > 0 ? w - 56f - 190f : w - 56f - 120f;
            ConParas(x + 24f, y + 52f, tw, y + h - 8f, new[] { (body, LabTheme.ConInk) }, 18f);
            float by = y + 20f;
            foreach (var b in buttons) { c.Button(x + w - 20f - b.W, by, b.W, 52f, b.Label, b.OnClick, b.Kind, b.Size > 0f ? b.Size : 19f); by += 60f; }
            c.Button(x + w - 20f - 100f, y + h - 54f, 100f, 44f, "飛ばす", App.EndGuide, ConKind.Quiet, 17f);
        }

        /// <summary>部品の行の2行目：部品の種類（名前と同じなら出さない）。</summary>
        static string PartTypeIfDifferent(InventionDna dna, PartSpec p)
        {
            string type = LabCatalog.Part(p.Type)?.LabelJa ?? p.Type;
            string name = PartNames.Label(dna, p);
            return name.StartsWith(type) ? null : type;
        }
    }
}
