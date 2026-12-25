using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ImpossibleLab.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ImpossibleLab
{
    /// <summary>
    /// 6画面（S01〜S06）の World Space UI。輪の計器コンソール（2026-11-23 に決めた形。docs/design/console6.html）：
    /// 1枚のパネルの中央に発明台を上から見た計器、左右に金属の板、下に6段階と操作。固定HUDは使わない（仕様21.3）。
    /// 画面ごとの中身は LabUI.Console*.cs、部品は ConsoleKit.cs・ConsoleGfx.cs。
    /// </summary>
    public sealed partial class LabUI : MonoBehaviour
    {
        public LabApp App;
        public Transform ConsoleRoot;

        Canvas _main;
        TextMeshProUGUI _toast, _liveText;
        TMP_InputField _requestInput, _revisionInput;
        string _signature;
        InputAction _menuAction, _lowerAction, _raiseAction;

        public const float MainW = ConsoleLayer.W, MainH = ConsoleLayer.H;

        void Start()
        {
            var cam = App.Origin != null ? App.Origin.Camera : Camera.main;
            _main = UiKit.CreateCanvas("MainConsole", ConsoleRoot, new Vector2(MainW, MainH), cam);
            _main.transform.localPosition = Vector3.zero;
            _main.transform.localRotation = Quaternion.Euler(22f, 0, 0); // 机のようにやや上向き
            _con = new ConsoleLayer(_main.transform);
            CreateGrabHandle(cam);

            // 片手でメニュー（コンソール）を呼び出す：左コントローラーのメニューボタン / PCは M キー
            _menuAction = new InputAction("CallConsole", InputActionType.Button);
            _menuAction.AddBinding("<XRController>{LeftHand}/{MenuButton}");
            _menuAction.AddBinding("<Keyboard>/m");
            _menuAction.performed += _ => App.RecenterToHead();
            _menuAction.Enable();

            // パネルが手の届かない位置にあっても高さを直せるよう、右コントローラーの A＝下げる / B＝上げる（PCは PageDown / PageUp）
            _lowerAction = new InputAction("LowerConsole", InputActionType.Button);
            _lowerAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            _lowerAction.AddBinding("<Keyboard>/pageDown");
            _lowerAction.performed += _ => App.NudgeConsoleHeight(-1);
            _lowerAction.Enable();
            _raiseAction = new InputAction("RaiseConsole", InputActionType.Button);
            _raiseAction.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            _raiseAction.AddBinding("<Keyboard>/pageUp");
            _raiseAction.performed += _ => App.NudgeConsoleHeight(+1);
            _raiseAction.Enable();

            App.Changed += Refresh;
            App.CaptureProduct = CaptureProductJpg; // 公開するときに真ん中の試作品を撮る
            Refresh();
        }

        void OnDestroy()
        {
            if (App != null) App.Changed -= Refresh;
            _menuAction?.Dispose();
            _lowerAction?.Dispose();
            _raiseAction?.Dispose();
        }

        // ------------------------------------------------------------
        string Signature()
        {
            var s = App.Sm.State;
            string screen = s == LabState.Idle || s == LabState.Drafting ? "S01" : s.ToString();
            SyncExplain();
            SyncZoom();
            SyncSettings();
            var sb = new StringBuilder(screen);
            sb.Append('|').Append(App.InputWarning).Append('|').Append(App.Current?.Current.Revision).Append('|').Append(App.Current?.Current.Id).Append(App.Current?.Current.Appearance)
              .Append('|').Append(App.PendingRevision != null).Append(App.RevisionBusy).Append(App.RevisionMessage)
              .Append('|').Append(App.TestConfig.Describe()).Append(App.TestConfig.Seed).Append(App.TestConfig.Mode).Append('|').Append(App.PendingDeleteId).Append('|').Append(App.GalleryEntries.Count)
              .Append('|').Append(App.DeviceRunning).Append(App.InRainLab).Append(App.Seated).Append('|').Append(App.LastResult?.ExperimentId)
              .Append('|').Append(string.Join(",", App.Stages.Values)).Append('|').Append(App.Current?.History.Count).Append('|').Append(App.CoefficientPage).Append('|').Append(_paramPage).Append('|').Append(App.PlanSignature).Append(_modulePage).Append('|').Append(_needPage).Append('|').Append(_galleryPage).Append('|').Append(App.SelectedPartIndex).Append(_galleryTag).Append(_s03Program).Append(_programPage).Append('|').Append(App.Voice).Append(App.SpeechOn).Append(App.VoiceTarget).Append(App.ProxyOnline).Append(App.TrialPersonDistance).Append(App.TrialMoving).Append('|').Append(_selParam).Append(_tabL).Append(_tabR).Append(_planPage).Append(_galleryPick)
              .Append('|').Append(_explain).Append(_explainPart).Append(_explainNeedPage).Append(_zoom)
              .Append('|').Append(App.LibrarySignature).Append('|').Append(App.SweepSignature).Append('|').Append(App.StreamingDna?.Parts.Count).Append('|').Append(App.LeavePrompt).Append(App.ConfirmTitle).Append(App.GuideStep).Append(_settings).Append(App.PanelScale).Append(App.SoundOn).Append(App.ReduceMotion).Append(App.CanOpenGallery)
              .Append('|').Append(App.HasPendingDesign).Append(App.AiPlansComing).Append(App.CanAskAiPlans)
              .Append('|').Append(App.Current?.Current.Name).Append(App.RenameOpen).Append(App.RenameWarning).Append(App.CanRename)
              .Append('|').Append(App.GalleryTrash).Append(App.TrashEntries.Count).Append(App.DeleteBusy).Append(_trashPage).Append(_trashPick)
              .Append('|').Append(App.VersionsOpen).Append(App.VersionPick).Append(App.VersionBase).Append(App.CanOpenVersions).Append(_verPage).Append(_diffPage)
              .Append('|').Append(_pageNonce); // 段落の頁送りなど、ここに並べていない頁を変えたとき
            return sb.ToString();
        }

        /// <summary>段落の頁送りなど、作り直しの判定の文字列に並べていない頁を変えたときに増やす（2026-12-20）。</summary>
        int _pageNonce;

        void Refresh()
        {
            if (_main == null) return;
            string sig = Signature();
            if (sig != _signature)
            {
                _signature = sig;
                Rebuild();
            }
            if (_toast != null)
            {
                _toast.text = App.Toast ?? StatusLine();
                _toast.color = App.Toast == null ? LabTheme.ConMut : App.ToastIsError ? LabTheme.ConRed : LabTheme.ConInk;
            }
            // 例の選択など、UI以外から変わった入力内容を反映（入力中は上書きしない）
            if (_requestInput != null && !_requestInput.isFocused && _requestInput.text != App.RequestText) _requestInput.SetTextWithoutNotify(App.RequestText);
            if (_revisionInput != null && !_revisionInput.isFocused && _revisionInput.text != App.RevisionText) _revisionInput.SetTextWithoutNotify(App.RevisionText);
            if (_publishInput != null && !_publishInput.isFocused && _publishInput.text != App.PublishName) _publishInput.SetTextWithoutNotify(App.PublishName);
            if (_renameInput != null && !_renameInput.isFocused && _renameInput.text != App.RenameDraft) { _renameInput.SetTextWithoutNotify(App.RenameDraft); UpdateRenameCount(); }
            UpdateEcho();
        }

        string StatusLine()
        {
            switch (App.Sm.State)
            {
                case LabState.GeneratingDesign: return "設計中：キャンセルのほかは操作できません";
                case LabState.Building: return "組み立て中…";
                case LabState.RunningTest: return "実験中：停止すると記録は残りません";
                default: return App.TrialStatus() ?? (App.ShowControlHint ? "パネルの高さ：右手の A で下げる・B で上げる ／ 移動：パネルの下のバーを握る" : "");
            }
        }

        static string StateJa(LabState s)
        {
            switch (s)
            {
                case LabState.Idle: return "待機";
                case LabState.Drafting: return "指示入力";
                case LabState.GeneratingDesign: return "設計中";
                case LabState.AwaitingApproval: return "承認待ち";
                case LabState.Building: return "組み立て";
                case LabState.Editing: return "編集";
                case LabState.ConfiguringTest: return "実験設定";
                case LabState.RunningTest: return "実験中";
                case LabState.ReviewingResult: return "結果確認";
                case LabState.Saved: return "保存完了";
                case LabState.Gallery: return "ギャラリー";
                case LabState.Error: return "エラー";
                default: return "キャンセル";
            }
        }

        void Rebuild()
        {
            // 計測：作り直しにかかった時間と、フォントに実行中に追加された文字数（実機の引っかかりの原因を切り分ける）
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int glyphs0 = GlyphCount();
            RebuildScreens();
            sw.Stop();
            int added = GlyphCount() - glyphs0;
            if (sw.Elapsed.TotalMilliseconds > 20.0 || added > 0)
                Debug.Log($"[ILAB] ui rebuild state={App.Sm.State} ms={sw.Elapsed.TotalMilliseconds:F0} glyphsAdded={added} glyphs={GlyphCount()}");
            _rebuildFrame = Time.frameCount; _rebuildMs = sw.Elapsed.TotalMilliseconds;
        }

        // 計測：作り直したフレームの全体の時間（文字のメッシュ・キャンバスのまとめ直しを含む。次のフレームで分かる）
        int _rebuildFrame = -10; double _rebuildMs;

        static int GlyphCount() =>
            (LabTheme.Font != null ? LabTheme.Font.characterTable.Count : 0) + (LabTheme.FontBold != null ? LabTheme.FontBold.characterTable.Count : 0);

        void RebuildScreens()
        {
            _requestInput = null; _revisionInput = null; _publishInput = null; _renameInput = null; _renameCount = null; _liveText = null; _waitText = null; _echoText = null; _countText = null; _echoState = null; _liveArc = null;
            string tabKey = StepIndex().ToString();
            if (tabKey != _tabFor) { _tabFor = tabKey; _tabL = 0; _tabR = 0; }
            _con.Clear();
            _productShown = false;
            try
            {
                if (App.LeavePrompt != null) { BuildCLeave(); return; }
                if (App.ConfirmTitle != null) { BuildCConfirm(); return; }
                if (_settings) { BuildCSettings(); return; }
                if (App.RenameOpen && App.Sm.State == LabState.Editing) { BuildCRename(); return; }
                if (ExplainOverlay) { BuildC02Explain(App.Current.Current); return; }
                switch (App.Sm.State)
                {
                    case LabState.Idle: case LabState.Drafting: case LabState.Cancelled: BuildC01(); break;
                    case LabState.GeneratingDesign: case LabState.AwaitingApproval: case LabState.Building: BuildC02(); break;
                    case LabState.Error: BuildCError(); break;
                    case LabState.Editing: BuildC03(); break;
                    case LabState.ConfiguringTest: if (ShowingCoefficients) BuildCCoefficients(); else BuildC04(); break;
                    case LabState.RunningTest: case LabState.ReviewingResult: BuildC05(); break;
                    case LabState.Saved: case LabState.Gallery: BuildC06(); break;
                }
                if (App.GuideActive) ConGuide();
            }
            finally
            {
                _con.Finish();
                if (!_productShown && _product != null) _product.Hide();
            }
        }

        // ---- 真ん中の列の試作品（編集の画面と製品の説明のページ）。部品を選ぶとその部品に寄る。押したまま動かすと回る ----
        ProductPreview _product;
        bool _productShown, _zoom;
        string _zoomFor;
        // 真ん中の列（左右の板のあいだ）。下は名前・実験の結果の大きい文字
        const float ProductX = 500f, ProductY = 84f, ProductW = 600f, ProductH = 525f;
        /// <summary>真ん中の試作品が、選んだ部品に寄っているか。</summary>
        public bool ProductZoomed => _zoom;
        /// <summary>真ん中の試作品（自動の確認で、撮る前に描かせるため）。</summary>
        public ProductPreview Product => _product;
        public void ShowWholeProduct() { _zoom = false; Refresh(); }
        /// <summary>編集の画面の部品の矢印と同じ：選ぶ部品を dir だけ動かし、その部品に寄る。</summary>
        public void StepPartAndZoom(int dir) => ZoomThen(() => App.StepSelectedPart(dir))();

        /// <summary>画面か発明が変わったら、全体の表示に戻す。</summary>
        void SyncZoom()
        {
            var s = App.Sm.State;
            string key = s + "|" + _explain + "|" + App.Current?.Current.Id + "|" + (s == LabState.AwaitingApproval ? App.Preview?.Id : null);
            if (key == _zoomFor) return;
            _zoomFor = key;
            _zoom = false;
        }

        /// <summary>部品を選ぶ・変える操作：その部品に寄ってから実行する。</summary>
        UnityEngine.Events.UnityAction ZoomThen(UnityEngine.Events.UnityAction a) => () => { _zoom = true; a(); };

        /// <summary>
        /// 真ん中の列いっぱいに試作品の立体を出す（ゆっくり回る。押したまま動かすと手で回せる）。
        /// 寄っているときは part 番の部品に寄り、「全体を見る」で戻す。写しを作れないときは真上からの図にする。
        /// </summary>
        void ConProduct(InventionDna dna, int part)
        {
            if (dna == null) return;
            if (_product == null) _product = ProductPreview.Create(App.Assets);
            _product.Show(dna, _zoom ? part : -1);
            var c = _con;
            if (!_product.Shown) { c.Dial(); ConTopView(dna, part); return; }
            _productShown = true;
            var p = _product;
            c.Window(p.Texture, ProductX, ProductY, ProductW, ProductH, d => p.Orbit(d));
            c.T(ProductX + 8f, ProductY + ProductH - 14f, "トリガーを押したまま動かすと回せます", 15f, LabTheme.ConMut, halo: true);
            if (_zoom && part >= 0)
                c.Button(ProductX + ProductW - 168f, ProductY + ProductH - 52f, 160f, 44f, "全体を見る", ShowWholeProduct, ConKind.Quiet, 16f);
        }


        int StepIndex()
        {
            switch (App.Sm.State)
            {
                case LabState.GeneratingDesign: case LabState.AwaitingApproval: case LabState.Building: return 1;
                case LabState.Editing: return 2;
                case LabState.ConfiguringTest: return 3;
                case LabState.RunningTest: case LabState.ReviewingResult: return 4;
                case LabState.Saved: case LabState.Gallery: return 5;
                default: return 0;
            }
        }

        /// <summary>メイン画面の下に「パネルを移動」バーを置く。グリップで掴んで3枚まとめて動かせる。</summary>
        void CreateGrabHandle(Camera cam)
        {
            const float w = 420f, h = 46f; // px（1px = 1mm）
            var mainT = _main.transform;
            var go = new GameObject("PanelGrabHandle");
            go.transform.SetParent(ConsoleRoot, false);
            go.transform.position = mainT.TransformPoint(new Vector3(0, -MainH * 0.5f, 0)) - mainT.up * 0.045f;
            go.transform.rotation = mainT.rotation;
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(w * UiKit.MetersPerPixel + 0.04f, h * UiKit.MetersPerPixel + 0.03f, 0.03f);

            // 見た目（レーザーのUI判定を受けないよう GraphicRaycaster なしのキャンバス）
            var cgo = new GameObject("Visual", typeof(RectTransform), typeof(Canvas));
            cgo.transform.SetParent(go.transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            var crt = (RectTransform)cgo.transform;
            crt.sizeDelta = new Vector2(w, h);
            crt.localScale = Vector3.one * UiKit.MetersPerPixel;
            var img = new GameObject("Bar", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            img.transform.SetParent(cgo.transform, false);
            UiKit.Stretch((RectTransform)img.transform);
            img.raycastTarget = false;
            var label = UiKit.Text(cgo.transform, "パネルを移動", LabTheme.FontSmall, LabTheme.BgDeep, bold: true, align: TextAlignmentOptions.Center);
            UiKit.Stretch(label.rectTransform);
            label.raycastTarget = false;

            var handle = go.AddComponent<ConsoleGrabHandle>();
            handle.Init(ConsoleRoot, cam != null ? cam.transform : null, img, label);
            handle.Released += App.RememberConsoleHeight;
        }

        // ---- 機能対応表（S02）：要望ごとに ✓ 検証する／△ 単純化して検証／× 検証できない。記号・色・文字の3つで区別する ----
        // （✕ U+2715 は日本語フォントに無く□になるため × U+00D7 を使う）
        int _needPage;
        string _needPageFor;
        const int NeedsPerPage = 4;
        public int NeedPage => _needPage;
        public void StepNeedPage(int dir) { _needPage = Mathf.Max(0, _needPage + dir); Refresh(); }

        // ---- 製品の説明（設計ができてから承認するまでの最初のページ）：概要・しくみ・部品の役割 ----
        bool _explain;
        InventionDna _explainDna;
        int _explainPart, _explainNeedPage;
        const int ExplainNeedsPerPage = 3, ExplainPartWindow = 4;
        /// <summary>製品の説明のページを出しているか（設計の確認の前のページ）。</summary>
        public bool ExplainPage => _explain;
        /// <summary>検証用：メインのコンソール（通し検証が文字の切れと重なりを調べるため）。</summary>
        public ConsoleLayer ConsoleForVerify => _con;
        public int ExplainPart => _explainPart;
        public void ShowExplain(bool on) { _explain = on; Refresh(); }
        public void SelectExplainPart(int index) { _explainPart = Mathf.Max(0, index); _zoom = true; Refresh(); }
        public void StepExplainNeedPage(int dir) { _explainNeedPage = Mathf.Max(0, _explainNeedPage + dir); Refresh(); }

        // 承認したあとの画面（編集・結果・保存）からも開ける。開いた画面から移ったら閉じる
        LabState _explainFrom;
        static bool ExplainAfterApproval(LabState s) => s == LabState.Editing || s == LabState.ReviewingResult || s == LabState.Saved;
        bool ExplainOverlay => _explain && ExplainAfterApproval(App.Sm.State) && App.Current != null;

        /// <summary>今の画面（編集・結果・保存）から製品の説明を開く。編集で選んでいる部品から見せる。</summary>
        public void OpenExplain()
        {
            if (!ExplainAfterApproval(App.Sm.State) || App.Current == null) return;
            _explainFrom = App.Sm.State;
            _explainPart = Mathf.Max(0, App.SelectedPartIndex); _explainNeedPage = 0;
            _explain = true;
            Refresh();
        }

        /// <summary>新しい設計が届いたら、製品の説明のページから見せる。</summary>
        void SyncExplain()
        {
            var s = App.Sm.State;
            if (s != LabState.AwaitingApproval)
            {
                if (_explain && s != _explainFrom) _explain = false;
                _explainDna = null;
                return;
            }
            _explainFrom = s;
            var dna = App.Preview;
            if (ReferenceEquals(dna, _explainDna)) return;
            _explainDna = dna;
            _explain = dna != null;
            _explainPart = 0; _explainNeedPage = 0;
        }

        // ---------------- S03 発明品編集 ----------------
        // 性能パラメータの表示ページ（AI設計ではパラメータが多く、1画面に収まらないため）
        int _paramPage;
        string _paramPageFor;
        public int ParamPage => _paramPage;
        public void StepParamPage(int dir) { _paramPage = Mathf.Max(0, _paramPage + dir); Refresh(); }

        // ---- S03 動きの手順（仕様 28.9）：ルールごとのオン・オフ、数値の増減、「動かしてみる」。編集は版の履歴に残す ----
        bool _s03Program;
        int _programPage;
        string _programPageFor;
        public bool ProgramTab { get => _s03Program; set { _s03Program = value; Refresh(); } }

        // ---------------- S04 実験環境設定 ----------------
        // S04 は「実験計画」を選んで編集する画面（6週目）。上から：モード → 計画の候補 → ねらい → 環境条件（値の増減・追加・削除）→ シード → 開始。
        // 計測項目と合格条件は右パネル、計算の前提は左パネル（実行前に同じ計算を走らせて表示）。
        int _modulePage;

        /// <summary>
        /// 組み立て式の実験の側面：左＝シナリオと計算の前提、右＝計測項目と合格条件・事前に分かる制限。
        /// 実行前に同じ計算（ScenarioRunner）を走らせて表示する（計算は一括・数ミリ秒）。
        /// </summary>
        string _previewKey;
        CourseRun _preview;

        static string DirJa(float deg)
        {
            string[] n = { "前へ", "右前へ", "右へ", "右後ろへ", "後ろへ", "左後ろへ", "左へ", "左前へ" };
            return $"{n[Mathf.RoundToInt(deg / 45f) % 8]} {deg:0}°";
        }

        void Update()
        {
            if (_liveText != null) UpdateLive();
            if (_waitText != null) UpdateWait();
        }

        // ---- AI 設計の待ち時間（作り直さずに 1 秒ごとに書き換える。60 秒を過ぎたら見本に切り替えるボタンを出す） ----
        TextMeshProUGUI _waitText;
        int _waitShownSec = -1;
        bool _waitLong;

        void UpdateWait()
        {
            if (App.Sm.State != LabState.GeneratingDesign) return;
            int sec = Mathf.FloorToInt(Time.realtimeSinceStartup - App.GenerationStartedAt);
            if (sec == _waitShownSec) return;
            _waitShownSec = sec;
            _waitText.text = App.GeneratingWithAi ? $"{sec} 秒　ふつうは 30〜50 秒" : $"{sec} 秒";
            bool longWait = App.GeneratingWithAi && sec >= LongWaitSec;
            if (longWait != _waitLong) { _waitLong = longWait; _signature = null; Refresh(); }
        }

        public const int LongWaitSec = 60;
        public bool WaitingLong => _waitLong;

        // 計測：フォントへの文字の追加は作り直しの後（描画の直前）に起きるため、フレームごとに数の変化と前のフレームの時間を記録する
        int _lastGlyphs = -1;
        void LateUpdate()
        {
            if (Time.frameCount == _rebuildFrame + 1 && Time.unscaledDeltaTime * 1000f > 30f)
                Debug.Log($"[ILAB] ui frame state={App.Sm.State} ms={Time.unscaledDeltaTime * 1000f:F0} build={_rebuildMs:F0}");
            int g = GlyphCount();
            if (_lastGlyphs >= 0 && g != _lastGlyphs)
                Debug.Log($"[ILAB] glyphs added={g - _lastGlyphs} total={g} prevFrameMs={Time.unscaledDeltaTime * 1000f:F0} state={App.Sm.State}");
            _lastGlyphs = g;
        }

        void UpdateLive()
        {
            if (App.TestConfig.Environment != LabEnvironments.RainLab || App.RunningPlan != null)
            {
                var c = App.Course;
                if (c == null || c.Run == null || _liveText == null) return;
                var f = c.CurrentFrame;
                string body = string.Format(CultureInfo.InvariantCulture, "経過 {0:0.0} / {1:0.0} 秒", c.Elapsed, c.Run.Duration);
                var res = c.Run.Result;
                if (f.HasValue && res.IsScenarioLab)
                {
                    var ci = CultureInfo.InvariantCulture;
                    switch (res.Scenario)
                    {
                        case ExperimentCatalog.SitStill: body += string.Format(ci, "\n{0:0} 分を早送り\n装着部の温度 {1:0.0} °C", res.Plan?.Get("temperature", "minutes") ?? 0f, f.Value.Aux); break;
                        case ExperimentCatalog.DropTest: body += string.Format(ci, "\n高さ {0:0.00} m", f.Value.Device.y) + (f.Value.Aux > 0f ? string.Format(ci, "\n床に当たった：最大の衝撃 <color=#{1}>{0:0} G</color>", f.Value.Aux, LabTheme.ToHex(LabTheme.ConRed)) : ""); break;
                        case ExperimentCatalog.DailyUse:
                            {
                                float hour = c.Elapsed / DailyUseScenario.PlaybackSec * 24f;
                                string pct = string.Format(ci, "{0:0} %", f.Value.Aux);
                                if (f.Value.Aux <= 0.5f) pct = $"<color=#{LabTheme.ToHex(LabTheme.ConRed)}>{pct}　電池切れ</color>";
                                body += string.Format(ci, "\n1日を早送り\n{0}　電池の残り {1}", DailyUseScenario.Clock(Mathf.Min(hour, 24f)), pct);
                                break;
                            }
                        case ExperimentCatalog.ClimbSlope: body += string.Format(ci, "\n坂を進んだ距離 {0:0.0} / {1:0.0} m", f.Value.Aux, res.Plan?.Get("slope", "lengthM") ?? 0f); break;
                        case ExperimentCatalog.KeepTemp:
                            body += string.Format(ci, "\n{0:0.#} 時間を早送り\n中身の温度 {1:0.0} °C\n境目の温度 {2:0} °C", res.Plan?.Get("keep", "hours") ?? 0f, f.Value.Aux, res.Plan?.Get("keep", "limitC") ?? 0f); break;
                        case ExperimentCatalog.StepOver:
                            body += f.Value.Aux < 0f ? string.Format(ci, "\n段差まで {0:0.00} m", -f.Value.Aux)
                                : f.Value.Device.y > 1e-4f ? "\n段差に乗り上げた" : $"\n<color=#{LabTheme.ToHex(LabTheme.ConRed)}>段差に当たって進めない</color>";
                            break;
                        case ExperimentCatalog.LiftTask: body += string.Format(ci, "\n荷物の高さ {0:0.00} m", f.Value.Device.y) + (f.Value.Aux > 0f ? $"\n<color=#{LabTheme.ToHex(LabTheme.ConRed)}>持ち上げられない・落とした</color>" : ""); break;
                        default: body += "\n計算済み：" + string.Join("　", res.Metrics.Where(m => m.Primary).Take(2).Select(m => m.LabelJa + " " + m.Display)); break;
                    }
                }
                else if (f.HasValue && res.Environment == LabEnvironments.ObstacleCourse)
                {
                    float gap = new Vector2(f.Value.Leader.x - f.Value.Device.x, f.Value.Leader.z - f.Value.Device.z).magnitude;
                    body += string.Format(CultureInfo.InvariantCulture, "\n案内役との距離 {0:0.00} m\n衝突 <color=#{2}>{1}</color> 回", gap, c.CollisionsSoFar, LabTheme.ToHex(LabTheme.ConRed));
                }
                else if (f.HasValue)
                {
                    float dev = f.Value.Device.z - c.Run.Layout.Start.y;
                    body += string.Format(CultureInfo.InvariantCulture, "\n高度 {0:0.00} m　横の揺れ {1:+0.00;-0.00;0.00} m\n目標まで {2:0.0} m", f.Value.Device.y, dev, Mathf.Abs(c.Run.Layout.Goal.x - f.Value.Device.x));
                }
                _liveText.text = body;
                ConsoleLayer.SetLive(_liveArc, c.Run.Duration > 0f ? c.Elapsed / c.Run.Duration : 0f);
                return;
            }
            var sim = App.RainLab != null ? App.RainLab.Simulator : null;
            if (sim == null || _liveText == null) return;
            var r = sim.Result;
            float cov = r.BaselineHits == 0 ? 1f : 1f - (float)r.DeviceHits / r.BaselineHits;
            _liveText.text = string.Format(CultureInfo.InvariantCulture,
                "経過 {0:0.0} / {1:0} 秒\n処理した雨粒 {2} / {3}\n身体への命中 <color=#{6}>{4}</color>　キャノピーで遮った {5}\n途中の防護率 {7:0.0}%",
                App.RainLab.Elapsed, sim.Result.Config.DurationSec, r.DropsTotal, sim.TotalDrops, r.DeviceHits, r.Blocked, LabTheme.ToHex(LabTheme.ConRed), cov * 100f);
            ConsoleLayer.SetLive(_liveArc, sim.Result.Config.DurationSec > 0f ? App.RainLab.Elapsed / sim.Result.Config.DurationSec : 0f);
        }

        // ---- ギャラリーのページ（新しい順に6件ずつ）----
        public const int GalleryPerPage = 6;
        int _galleryPage, _galleryShownFor = -1;
        public int GalleryPage => _galleryPage;
        // 頁の数は、名前の行数で変わる行の高さから決める（最後に一覧を描いたときの数。2026-12-20）
        int _galleryPageCount = 1;
        public void StepGalleryPage(int dir)
        {
            _galleryPage = Mathf.Clamp(_galleryPage + dir, 0, Mathf.Max(1, _galleryPageCount) - 1);
            Refresh();
        }

        /// <summary>保存した発明の一覧の行の下の段（動きつき・分類・実験済みか・公開の状態）。</summary>
        string GallerySub(GalleryEntry e) => $"{(e.HasProgram ? "動きつき・" : "")}{e.TagsJa}・{(e.Tested ? "実験済み" : "未実験")}{GalleryPublishState(e.Id)}";

        // ---- タグ絞り込み（null＝すべて）。ギャラリーを開き直すと「すべて」に戻る ----
        string _galleryTag;
        public string GalleryTag => _galleryTag;
        public void SetGalleryTag(string tag)
        {
            _galleryTag = string.IsNullOrEmpty(tag) ? null : tag;
            _galleryPage = 0;
            Refresh();
        }

    }

    public static class LabAppText
    {
        public const string RainRequest = "手を使わず雨を防ぐ装置を作って";
    }
}
