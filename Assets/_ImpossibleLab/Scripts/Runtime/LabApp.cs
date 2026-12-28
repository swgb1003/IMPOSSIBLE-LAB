using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ImpossibleLab.Core;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ImpossibleLab
{
    public enum StageStatus { Waiting, Running, Done, Failed }

    /// <summary>
    /// 縦切りの統括。状態遷移（AppStateMachine）を唯一の画面状態とし、UIはここを読むだけ。
    /// 発明指示 → 設計 → 承認 → 組み立て → 編集/改良 → 実験 → 結果 → 保存/ギャラリー。
    /// </summary>
    public sealed partial class LabApp : MonoBehaviour
    {
        [Header("Assets")] public LabAssets Assets;
        [Header("Workshop")] public Transform DisplayPoint;
        public Transform WorkshopPlayerSpot, WorkshopConsoleSpot;
        public Transform[] RobotArmJoints;
        public Renderer RingLight;
        public GameObject Hologram;
        public Transform GateDoorLeft, GateDoorRight;
        public float GateClosed = 0.6f, GateSlide = 0.9f; // 扉の閉じた位置（中央から左右へ）と、開くときに動く長さ
        public PhotoLab Photo;                            // 写真のような研究所の切り替え（無ければ従来の部屋）
        [Header("Test Zone")] public RainLabController RainLab;
        /// <summary>ObstacleCourse / FlightDeck（RainLab と同じ実験場に実行時に組み立てる）。</summary>
        [NonSerialized] public CourseLabController Course;
        [NonSerialized] public LabFx Fx;
        /// <summary>組み立ての演出（アームの振り下ろし・稲妻・火花。BuildShow.cs）。</summary>
        [NonSerialized] public BuildShow Show;
        public bool ExperimentRunning => (RainLab != null && RainLab.Running) || (Course != null && Course.Running);
        [Header("XR")] public XROrigin Origin;
        public ScreenFader Fader;
        public Transform ConsoleRoot;

        public readonly AppStateMachine Sm = new AppStateMachine();
        public IInventionDesignService Design { get; private set; }
        /// <summary>Editor 検証（DemoAutopilot）専用：記録したAI応答で画面を確かめるために設計元を差し替える。</summary>
        internal void SetDesignServiceForVerify(IInventionDesignService s) { if (s != null) Design = s; }
        /// <summary>サンプル設計図を明示的に選んだときに使うオフライン設計（AIは呼ばない）。</summary>
        public IInventionDesignService OfflineDesign { get; private set; }
        public ProxyConfig Proxy { get; private set; }
        bool _forceOfflineOnce;
        public InventionRepository Repo { get; private set; }
        /// <summary>保存した発明と発案者の鍵を置くフォルダ。通し検証（-ilabVerify）では専用のフォルダを毎回空にして使う。</summary>
        public string DataRoot { get; private set; }
        InventionBuilder _builder;

        // ---- 画面が参照するデータ（実行時状態。Unityのシリアライズで null が "" に化けないよう NonSerialized） ----
        [NonSerialized] public string RequestText = "";
        [NonSerialized] public string InputWarning;
        public readonly Dictionary<DesignStage, StageStatus> Stages = new Dictionary<DesignStage, StageStatus>();
        [NonSerialized] public DesignOutcome LastOutcome;
        [NonSerialized] public InventionDna Preview;              // 承認待ちの設計
        [NonSerialized] public SavedInvention Current;            // 承認・組み立て済みの発明
        [NonSerialized] public InventionView View;
        [NonSerialized] public RevisionProposal PendingProposal;
        [NonSerialized] public RevisionResult PendingRevision;
        [NonSerialized] public string RevisionText = "";
        [NonSerialized] public bool RevisionBusy;
        [NonSerialized] public string RevisionMessage;
        /// <summary>実験の条件。実験はいつも重さと電力を入れて計算する（2026-11-28 に空想の条件をなくした。DECISIONS D-55）。</summary>
        [NonSerialized] public RainExperimentConfig TestConfig = new RainExperimentConfig { Mode = LabModes.Reality };
        [NonSerialized] public RainExperimentResult LastResult;
        [NonSerialized] public RainExperimentResult BaselineResult;   // 同一条件の前回（改良前）結果
        [NonSerialized] public string ErrorMessage;
        [NonSerialized] public List<string> ErrorSuggestions = new List<string>();
        [NonSerialized] public string Toast;
        [NonSerialized] public List<GalleryEntry> GalleryEntries = new List<GalleryEntry>();
        [NonSerialized] public string PendingDeleteId;
        /// <summary>保存した発明の一覧で、ごみ箱を出しているか（2026-12-14、SERVICE_READINESS 131）。</summary>
        [NonSerialized] public bool GalleryTrash;
        [NonSerialized] public List<TrashEntry> TrashEntries = new List<TrashEntry>();
        /// <summary>削除の前に公開をやめている間（ボタンを押せなくする）。</summary>
        public bool DeleteBusy { get; private set; }
        /// <summary>ギャラリーを開いた回数（開き直したら1ページ目に戻すため）。</summary>
        [NonSerialized] public int GalleryOpenCount;
        public bool InRainLab { get; private set; }
        public bool DeviceRunning => View != null && View.Active;
        public bool Seated { get; private set; }
        [NonSerialized] public string LastSavedPath;
        /// <summary>REALITY 前提係数一覧のページ（-1＝非表示）。</summary>
        [NonSerialized] public int CoefficientPage = -1;

        public event Action Changed;
        CancellationTokenSource _cts;
        float _ringPulse;
        bool _transitioning;

        public static readonly string DefaultRainRequest = "手を使わず雨を防ぐ装置を作って";

        /// <summary>前の版の道具で作ったシーンに残る英字・番号のサインを、日本語だけにする（シーンを作り直さなくても直るように）。</summary>
        static void FixSigns()
        {
            foreach (var t in FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string s = t.text ?? "";
                if (s.Contains("INVENTION GALLERY")) t.text = "発明品展示室";
                else if (s.StartsWith("TEST ZONE ｜ ")) t.text = s.Contains("RainLab") ? "雨と風の実験場" : s.Substring("TEST ZONE ｜ ".Length);
                else if (s.StartsWith("AI INVENTOR")) t.text = "<size=60%>どんな発明をしますか？</size>";
            }
        }

        void Awake()
        {
            FixSigns();
            if (Assets != null) { LabTheme.Font = Assets.Font; LabTheme.FontBold = Assets.FontBold; }
            _builder = new InventionBuilder(Assets);
            var samples = new Dictionary<string, string>();
            if (Assets != null && Assets.RainSample != null) samples["protection"] = Assets.RainSample.text;
            // 機能ブロックの例は代表6件の AI 設計（評価セットで検証済み）をオフラインの設計図として使う（OfflineDesignService.Kinds）
            foreach (var (cat, file) in new[] { ("carrier", "carrier_robot"), ("mobility", "flying_shoes"),
                         ("sun_shade", "sun_canopy"), ("lighting", "foot_light"), ("heating", "back_heater"),
                         ("lifting", "box_lifter"), ("sensing", "rear_watch_pack"), ("impact", "phone_bumper"), ("motion_bin", "auto_bin"), ("motion_light", "motion_light"),
                         ("spray", "garden_sprinkler"), ("breeze", "desk_fan"), ("display", "door_board"), ("attach", "fridge_holder"),
                         ("voice", "recipe_speaker"), ("phone", "mail_notifier"), ("guide", "nav_band"),
                         ("vacuum", "desk_vacuum"), ("scrub", "mop_robot"), ("purify", "air_purifier"), ("humidify", "aroma_humidifier"),
                         ("dispense", "pet_feeder"), ("massage", "shoulder_massager"), ("seat", "kitchen_stool"), ("projector", "ceiling_clock"),
                         ("hoist", "ceiling_bike_hoist"), ("conveyor", "kitchen_conveyor"), ("turntable", "photo_turntable"), ("airbag", "airbag_phone_case"),
                         ("generator", "crank_lantern"), ("folding", "folding_head_shade"), ("brake", "brake_cart"),
                         // 分野の実験 15 種類（2026-12-25）
                         ("wind_up", "windup_box"), ("body_assist", "back_assist"), ("boat", "pond_boat"), ("water_filter", "water_cleaner"), ("parachute", "cargo_chute"),
                         ("windmill", "camp_windmill"), ("cooking", "porridge_pot"), ("magnifier", "reading_lens"), ("circuit", "safe_motor_bench"), ("medicine", "pill_box"),
                         ("handrail", "bath_rail"), ("quiet", "quiet_ears"), ("laundry", "camp_laundry"), ("away", "veranda_garden"), ("music", "big_key_piano") })
            {
                var ta = Resources.Load<TextAsset>("ImpossibleLabSamples/" + file);
                if (ta != null) samples[cat] = ta.text; else Debug.LogWarning("[ILAB] sample missing: " + file);
            }
            // 段階表示は実処理に紐づける。オフライン処理は一瞬で終わるため、各段階を読める最小時間だけ表示する。
            OfflineDesign = new OfflineDesignService(samples, stageDelayMs: 450);
            Proxy = ProxyConfig.Load(Application.persistentDataPath);
            // 自動検証（-ilabVerify）と発表用の録画（-ilabRecord）は決定的なオフライン設計で通す
            bool verify = IsAutoRun;
            // 設計中に届いた部品は、設計中の画面に形として出す（2026-12-07。SERVICE_READINESS 105）
            // 自動の確認で本物の AI を使うとき（-ilabLiveAi）は、指定したプロキシだけを使い、見本の設計図に切り替えない（失敗が見えるように）
            string live = verify ? LiveAiUrl : null;
            if (live != null) Proxy = new ProxyConfig { Url = live, Enabled = true };
            var proxyDesign = new ProxyDesignService(Proxy) { OnPartial = ShowStreamingParts };
            Design = live != null ? proxyDesign : Proxy.Enabled && !verify ? new FallbackDesignService(proxyDesign, OfflineDesign) : OfflineDesign;
            Debug.Log($"[ILAB] design service = {Design.DisplayName} url={Proxy.Url}");
            DataRoot = Application.persistentDataPath;
            if (verify)
            {
                DataRoot = System.IO.Path.Combine(Application.persistentDataPath, "verify");
                try { if (System.IO.Directory.Exists(DataRoot)) System.IO.Directory.Delete(DataRoot, true); }
                catch (Exception e) { Debug.LogWarning("[ILAB] verify data reset failed: " + e.Message); }
            }
            Repo = new InventionRepository(DataRoot);
            RestorePendingDesign();
            InitLibrary();
            InitSpeech();
            // 保存した発明の一覧を起動中（読み込みの間）に一度読んでおく。初めて一覧を開いたときに 0.17 秒止まらないように
            try { Repo.List(); } catch (Exception e) { Debug.LogWarning("[ILAB] gallery warmup failed: " + e.Message); }
            Sm.Changed += (a, b) => { if (b != LabState.Editing) { RenameOpen = false; RenameWarning = null; } if (b != LabState.Gallery) GalleryTrash = false; if (b != LabState.Editing) VersionsOpen = false; GuideOnState(b); Notify(); };
            InitGuide(verify);
            ResetStages();
            if (RainLab != null)
            {
                RainLab.Completed += OnExperimentCompleted;
                Course = RainLab.gameObject.AddComponent<CourseLabController>();
                Course.Init(Assets, RainLab);
                Course.Completed += OnExperimentCompleted;
            }
            if (GetComponent<PerfMonitor>() == null) gameObject.AddComponent<PerfMonitor>();
            Fx = gameObject.AddComponent<LabFx>();
            Fx.Init(this);
            Show = gameObject.AddComponent<BuildShow>();
            Show.Init(this);
            InitSettings();
            if (Course != null) Course.Collided += Fx.Bump;
            if (HandMenuEnabled) gameObject.AddComponent<HandMenu>().Init(this);
        }

        /// <summary>
        /// 左手の手元メニュー（仕様外の追加機能）。Quest 実機でボタンが効かず、中身はほかの操作で代わりがあるため止めている（2026-11-09）。
        /// 戻すときは true にする（実機でのボタン操作の確認が必要）。
        /// </summary>
        public static bool HandMenuEnabled = false;

        void Start()
        {
            if (RainLab != null) RainLab.SetupHuman(Assets); // 判定用マネキンの見た目を、実験に出る人に（2026-12-01）
            PartKitLibrary.Keys(Assets); // 部品の形の一覧を先に作っておく（初めて設計ができた瞬間に止まらないように。2026-12-24）
            if (Origin != null && Origin.CameraFloorOffsetObject != null) _offsetBaseFallback = Origin.CameraFloorOffsetObject.transform.localPosition.y;
            // 座って使う設定は次の起動でも使う（134）。自動の確認では使わない
            if (!IsAutoRun) { try { Seated = PlayerPrefs.GetInt(SeatedPrefKey, 0) == 1; } catch (Exception) { Seated = false; } }
            if (Seated) ApplySeatedLift();
            RecenterConsole(WorkshopPlayerSpot);
            StartCoroutine(AlignViewOnStartup());
            var subsystems = new List<UnityEngine.XR.XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var s in subsystems) s.trackingOriginUpdated += OnTrackingOriginUpdated;
            Notify();
        }

        void OnDestroy()
        {
            var subsystems = new List<UnityEngine.XR.XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var s in subsystems) s.trackingOriginUpdated -= OnTrackingOriginUpdated;
            CancelPending();
        }

        /// <summary>起動時、頭の向きに関係なくメイン画面の正面に立つよう視点を合わせる（頭部トラッキングが始まるまで待つ）。</summary>
        IEnumerator AlignViewOnStartup()
        {
            if (Origin == null) yield break;
            var cam = Origin.Camera.transform;
            // ヘッドセットを装着して頭の姿勢が届くまで待つ（未装着で起動すると数秒〜数分来ないことがある）
            while (cam.localPosition.sqrMagnitude < 1e-6f) yield return null;
            for (int i = 0; i < 10; i++) yield return null; // 最初の姿勢が安定するまで数フレーム待つ
            AlignToCurrentArea();
            _consolePlaced = true;
            _settleUntil = Time.realtimeSinceStartup + 6f; // 直後に頭の高さが落ち着くまでは小さなずれも直す
        }

        /// <summary>Quest の再センタリング（メタボタン長押し）後も正面に合わせ直す。</summary>
        float _lastOriginAlign = -999f;
        void OnTrackingOriginUpdated(UnityEngine.XR.XRInputSubsystem _)
        {
            Debug.Log($"[ILAB] trackingOriginUpdated t={Time.realtimeSinceStartup:F1}");
            // 移動バーで操作中や直後は合わせ直さない（連続で届いてもパネルを引き戻さない）
            if (_transitioning || ConsoleBeingDragged()) return;
            if (Time.realtimeSinceStartup - _lastOriginAlign < 3f) return;
            _lastOriginAlign = Time.realtimeSinceStartup;
            StartCoroutine(AlignNextFrame());
        }

        IEnumerator AlignNextFrame() { yield return null; AlignToCurrentArea(); }

        void AlignToCurrentArea()
        {
            if (_transitioning) return;
            TeleportRig(InRainLab ? RainLab.PlayerSpot : WorkshopPlayerSpot, matchHead: true);
            RecenterConsole(CurrentPlayerSpot);
            if (Origin != null && Origin.Camera != null)
                Debug.Log($"[ILAB] align mode={Origin.CurrentTrackingOriginMode} eye={Origin.Camera.transform.position:F2} camLocal={Origin.Camera.transform.localPosition:F2} offset={Origin.CameraYOffset:F2} console={(ConsoleRoot != null ? ConsoleRoot.position : Vector3.zero):F2}");
        }

        public void Notify() { SyncPartHighlight(); Changed?.Invoke(); }

        /// <summary>Editor の自動実行（通しの検証 -ilabVerify、発表用の録画 -ilabRecord）。データは専用のフォルダを使い、案内は出さない。</summary>
        public static bool IsAutoRun
        {
            get { var a = Environment.GetCommandLineArgs(); return Array.IndexOf(a, "-ilabVerify") >= 0 || Array.IndexOf(a, "-ilabRecord") >= 0; }
        }

        /// <summary>
        /// 自動の確認で本物の AI を使うときのプロキシ（-ilabVerify と一緒に -ilabLiveAi http://127.0.0.1:8797。2026-12-09）。
        /// AI に頼まないと確かめられない流れ（-ilabVerifyOnly ai）のため。AI の利用料がかかる。指定が無ければ null。
        /// </summary>
        public static string LiveAiUrl
        {
            get
            {
                var a = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(a, "-ilabLiveAi");
                if (i < 0 || i + 1 >= a.Length || !Uri.TryCreate(a[i + 1], UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) return null;
                return u.ToString().TrimEnd('/');
            }
        }

        void ResetStages() { foreach (var s in DesignStageText.All) Stages[s] = StageStatus.Waiting; }

        // ================= 音声入力（S01 の発明の依頼・S03 の改良の依頼） =================
        public enum VoiceState { Idle, Recording, Transcribing }
        [NonSerialized] public VoiceState Voice = VoiceState.Idle;
        /// <summary>どの入力欄へ入れるか（"request" / "revision"）。</summary>
        [NonSerialized] public string VoiceTarget;
        readonly VoiceInput _voice = new VoiceInput();

        // ---------------- 読み上げ（音声フィードバック） ----------------
        [NonSerialized] public VoiceFeedback Speech;
        /// <summary>読み上げるか（指示の画面のボタンで切り替え。既定はオン）。</summary>
        public bool SpeechOn { get; private set; } = true;
        /// <summary>最後に読み上げようとした文（PC とつながっていなくても入る。確かめ用）。</summary>
        [NonSerialized] public string SpeechWanted;

        void InitSpeech()
        {
            Speech = gameObject.AddComponent<VoiceFeedback>();
            Speech.Init(Proxy);
            try { SpeechOn = PlayerPrefs.GetInt("ilab_speech", 1) == 1; } catch (Exception) { SpeechOn = true; }
            Sm.Changed += (from, to) =>
            {
                if (to == LabState.AwaitingApproval) Say(SpeechLines.Design(Preview));
                else if (to == LabState.ReviewingResult) Say(SpeechLines.Result(LastResult));
                else if (to == LabState.Saved) Say(SpeechLines.Saved(Current?.Current));
            };
        }

        public void ToggleSpeech()
        {
            SpeechOn = !SpeechOn;
            try { PlayerPrefs.SetInt("ilab_speech", SpeechOn ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { }
            if (!SpeechOn) Speech?.Stop();
            ShowToast(SpeechOn ? "読み上げをオンにしました" : "読み上げをオフにしました");
            Notify();
        }

        void Say(string text)
        {
            if (!SpeechOn || string.IsNullOrEmpty(text)) return;
            SpeechWanted = text;
            if (ProxyOnline == true && !VerifyHoldsPc) Speech?.Say(text);
        }

        /// <summary>「話す」→ 録音開始、もう一度押すと止めて文字にする。</summary>
        public void ToggleVoice(string target)
        {
            if (Voice == VoiceState.Transcribing) return;
            if (Voice == VoiceState.Recording) { StopVoice(); return; }
            if (!Proxy.Enabled) { ShowToast("AI 接続が無効のため、声の入力は使えません"); return; }
            if (!VoiceInput.HasPermission())
            {
                VoiceInput.RequestPermission();
                ShowToast("マイクの使用を許可してから、もう一度「話す」を押してください");
                return;
            }
            var err = _voice.Start();
            if (err != null) { ShowToast(err); return; }
            Voice = VoiceState.Recording; VoiceTarget = target;
            Debug.Log("[ILAB] voice start target=" + target);
            Notify();
        }

        /// <summary>録音をやめる（文字にしない）。入力欄を選んだときなど。</summary>
        public void CancelVoice()
        {
            if (Voice != VoiceState.Recording) return;
            _voice.Cancel();
            Voice = VoiceState.Idle;
            Debug.Log("[ILAB] voice cancel");
            Notify();
        }

        async void StopVoice()
        {
            var wav = _voice.Stop();
            // 音の大きさだけを記録する（内容は残さない）。無音に近いときの原因調べに使う
            Debug.Log($"[ILAB] voice level peak={_voice.LastPeak:0.000} rms={_voice.LastRms:0.0000} gain={_voice.LastGain:0.0} rate={_voice.LastRate} sec={_voice.LastSeconds:0.0}");
            if (wav == null) { Voice = VoiceState.Idle; ShowToast("声が短すぎるか、聞き取れませんでした"); return; }
            Voice = VoiceState.Transcribing; Notify();
            float t0 = Time.realtimeSinceStartup;
            var (text, error) = await new ProxyDesignService(Proxy).TranscribeAsync(wav, CancellationToken.None);
            Voice = VoiceState.Idle;
            // 文字の内容はログに残さない（長さと時間だけ）
            Debug.Log($"[ILAB] voice done bytes={wav.Length} chars={(text ?? "").Length} sec={Time.realtimeSinceStartup - t0:0.0} err={(error != null)}");
            if (error != null) { ShowToast(error); return; }
            if (string.IsNullOrWhiteSpace(text)) { ShowToast("声を聞き取れませんでした。もう一度話してください"); return; }
            if (VoiceTarget == "revision") RevisionText = text;
            else if (VoiceTarget == "name") { RenameDraft = NameRules.FromSpeech(text); RenameWarning = null; }
            else SetRequestText(text);
            Notify();
        }

        // ================= S01 発明指示 =================
        public void SetRequestText(string text)
        {
            RequestText = text ?? "";
            InputWarning = null;
            if (Sm.State == LabState.Idle) Sm.Transition(LabState.Drafting);
        }

        /// <summary>クイック発明は入力欄へ反映するだけ（即時に設計処理しない, 仕様23 S01）。</summary>
        public void PickQuickInvention(string text)
        {
            SetRequestText(text);
            GuideOnPick();
            Notify();
        }

        public void SubmitRequest()
        {
            if (Sm.Busy || _transitioning) return; // 二重送信防止
            InputWarning = RequestRules.Check(RequestText);
            if (InputWarning != null) { if (Sm.State == LabState.Idle) Sm.Transition(LabState.Drafting); Notify(); return; }
            if (Sm.State == LabState.Idle) Sm.Transition(LabState.Drafting);
            if (Sm.State == LabState.Error || Sm.State == LabState.Cancelled) Sm.Transition(LabState.Drafting);
            if (!Sm.Transition(LabState.GeneratingDesign)) return;
            GuideOnSubmit();
            _ = GenerateAsync(RequestText);
        }

        /// <summary>設計を頼んだ時刻（待ち時間の表示用）。</summary>
        [NonSerialized] public float GenerationStartedAt;
        /// <summary>今の設計を AI に頼んでいるか（見本の設計図なら false）。</summary>
        [NonSerialized] public bool GeneratingWithAi;
        bool _offlineAfterCancel;

        /// <summary>AI の設計を待たずに、同じ依頼から見本の設計図で作る（時間がかかっているとき）。</summary>
        public void UseOfflineInstead()
        {
            if (Sm.State != LabState.GeneratingDesign) return;
            _offlineAfterCancel = true;
            _cts?.Cancel();
        }

        /// <summary>設計中に届いた部品で作った形（AI の設計を部品ごとに受け取るとき。設計が終わると null）。画面に見せるだけで検証していない。</summary>
        [NonSerialized] public InventionDna StreamingDna;

        void ShowStreamingParts(InventionDna partial)
        {
            if (this == null || Sm.State != LabState.GeneratingDesign || partial == null) return;
            StreamingDna = partial;
            SetHologram(true, $"AI が設計しています…\n届いた部品 {partial.Parts.Count} 点");
            Notify();
        }

        async Task GenerateAsync(string text)
        {
            GenerationStartedAt = Time.realtimeSinceStartup;
            StreamingDna = null;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            ResetStages();
            LastOutcome = null; Preview = null; AiPlansPending = false;
            PendingDesignStore.Clear(DataRoot); // 新しく頼んだので、承認を待っていた設計は使わない
            var progress = new Progress<DesignStage>(stage =>
            {
                // 進み具合の通知は非同期に届くため、設計が終わった後に届いた分は無視する（承認待ちでホログラムが再表示されていた）
                if (Sm.State != LabState.GeneratingDesign) return;
                foreach (var s in DesignStageText.All)
                {
                    if (s == stage) { Stages[s] = StageStatus.Running; break; }
                    Stages[s] = StageStatus.Done;
                }
                SetHologram(true, "AI が設計しています…\n" + DesignStageText.Label(stage));
                Notify();
            });
            DesignOutcome outcome;
            try
            {
                var service = _forceOfflineOnce ? OfflineDesign : Design;
                _forceOfflineOnce = false;
                GeneratingWithAi = service != OfflineDesign && ProxyOnline != false;
                var task = service.GenerateAsync(text, progress, _cts.Token);
                // AI は1回あたり最大約100秒（プロキシ側の再試行込み）。全体の上限はその少し上
                var timeout = Task.Delay(TimeSpan.FromSeconds(service == OfflineDesign ? 20 : 130));
                if (await Task.WhenAny(task, timeout) == timeout)
                {
                    _cts.Cancel();
                    outcome = new DesignOutcome { Status = DesignStatus.Offline, Message = "設計サービスが時間内に応答しませんでした" };
                }
                else outcome = await task;
            }
            catch (OperationCanceledException) { outcome = new DesignOutcome { Status = DesignStatus.Cancelled, Message = "設計をキャンセルしました" }; }
            catch (Exception e)
            {
                Debug.LogWarning("[ImpossibleLab] design failed: " + e.Message);
                outcome = new DesignOutcome { Status = DesignStatus.Failed, Message = "設計中にエラーが起きました" };
            }
            if (this == null) return;
            LastOutcome = outcome;
            GeneratingWithAi = false;
            StreamingDna = null;
            if (outcome.Status == DesignStatus.Cancelled)
            {
                Sm.Transition(LabState.Cancelled); Sm.Transition(LabState.Drafting); SetHologram(true, null);
                if (_offlineAfterCancel) { _offlineAfterCancel = false; _forceOfflineOnce = true; SubmitRequest(); }
                return;
            }
            if (outcome.Status != DesignStatus.Success)
            {
                foreach (var s in DesignStageText.All) if (Stages[s] == StageStatus.Running) Stages[s] = StageStatus.Failed;
                ShowError(outcome.Message, outcome.Suggestions.Count > 0 ? outcome.Suggestions
                    : outcome.Status == DesignStatus.Unsupported ? new List<string> { "言い方を変えるか、右の見本から選んでください" }
                    : new List<string> { "もう一度試すか、右の見本から選んでください" }, outcome.Status);
                SetHologram(true, null);
                return;
            }
            // 設計が終わった時点で、組み立てより前の段階はすべて完了（遅れて届く進み具合の通知は無視するため、ここで揃える）
            foreach (var st in DesignStageText.All) if (st < DesignStage.Assembly) Stages[st] = StageStatus.Done;
            Preview = outcome.Dna;
            // 承認したら発明の記録に残す（その後に入力欄を書き換えても、設計を作った文が残るように）
            _previewRequest = (text ?? "").Trim();
            _previewSource = outcome.Source;
            SetHologram(false, null);
            // AI の設計は、実験計画を別に頼む（設計の待ち時間を短くするため。承認を待つ間に作る。2026-12-03）。
            // 画面の切り替え（読み上げなど）より先に頼む（切り替えの途中で何か失敗しても、頼み忘れないように）
            if (outcome.PlansLater && outcome.Plans.Count == 0 && Proxy != null && Proxy.Enabled) _ = FetchPlansAsync(outcome);
            SavePending(outcome);
            Sm.Transition(LabState.AwaitingApproval);
        }

        /// <summary>AI の実験計画を頼んでいる途中か。</summary>
        [NonSerialized] public bool AiPlansPending;

        async Task FetchPlansAsync(DesignOutcome outcome)
        {
            AiPlansPending = true;
            var (plans, errors) = await RequestPlansAsync(outcome.Dna);
            if (this == null) return;
            // 待つ間に別の設計に移っていたら使わない
            if (!ReferenceEquals(LastOutcome, outcome)) { Debug.Log("[ILAB] plans later: dropped (another design)"); return; }
            AiPlansPending = false;
            outcome.Plans.AddRange(plans);
            outcome.PlanErrors.AddRange(errors);
            outcome.PlansLater = false; // 待ち終わった（承認待ちの設計を開き直しても、もう頼まない）
            // 承認を待っている設計なら、届いた案ごと残す。承認したあとなら、発明の案（同じ一覧）を保存する（135）
            if (ReferenceEquals(Preview, outcome.Dna)) SavePending(outcome);
            if (Current != null && ReferenceEquals(Current.AiPlans, outcome.Plans)) SavePlansQuietly();
            if (Sm.State == LabState.ConfiguringTest) EnsurePlanOptions();
            ShowToast(plans.Count > 0 ? $"AI の実験の案が {plans.Count} 件届きました" : "AI の実験の案を作れませんでした。標準の実験から選べます");
            Notify();
        }

        /// <summary>AI に実験の案を頼む（POST /v1/plan）。つながらない・サーバーの一時的な失敗のときは、少し待って 3 回まで頼み直す。</summary>
        async Task<(List<ProposedPlan> plans, List<string> errors)> RequestPlansAsync(InventionDna dna)
        {
            float started = Time.realtimeSinceStartup;
            Debug.Log("[ILAB] plans: requesting");
            var plans = new List<ProposedPlan>(); var errors = new List<string>();
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                plans.Clear(); errors.Clear();
                long code = 0;
                try
                {
                    var r = await new ProxyDesignService(Proxy).PlanAsync(dna, CancellationToken.None);
                    plans.AddRange(r.plans); errors.AddRange(r.errors); code = r.code;
                }
                catch (Exception e) { errors.Add("実験の案を頼めませんでした"); Debug.LogWarning("[ILAB] plan request failed: " + e); }
                if (this == null) return (plans, errors);
                Debug.Log($"[ILAB] plans: attempt {attempt} code={code} ok={plans.Count} rejected={errors.Count} {(Time.realtimeSinceStartup - started):0.0}s");
                if (plans.Count > 0 || (code != 0 && code < 500) || attempt == 3) break;
                try { await ProxyDesignService.WaitSeconds(2f * attempt, CancellationToken.None); } catch (OperationCanceledException) { }
                if (this == null) return (plans, errors);
            }
            return (plans, errors);
        }

        /// <summary>この設計の AI の実験の案：今の発明なら発明に保存した案、承認待ちの設計なら設計と一緒に届いた案（135）。</summary>
        List<ProposedPlan> AiPlansFor(InventionDna dna)
        {
            if (dna == null) return new List<ProposedPlan>();
            if (LastOutcome?.Dna != null && ReferenceEquals(LastOutcome.Dna, dna)) return LastOutcome.Plans;
            return Current?.Current != null && Current.Current.Id == dna.Id ? Current.AiPlans : new List<ProposedPlan>();
        }

        /// <summary>頼み直した AI の実験の案を待っている発明（135）。</summary>
        SavedInvention _askPlansFor;

        /// <summary>今の発明の AI の実験の案を待っているか（設計と一緒に頼んだ案か、頼み直した案）。</summary>
        public bool AiPlansComing => Current != null && (_askPlansFor == Current || (AiPlansPending && LastOutcome != null && ReferenceEquals(Current.AiPlans, LastOutcome.Plans)));

        /// <summary>
        /// 今の発明に AI の実験の案を頼み直せるか（2026-12-09、135）：案が 1 件も無く、AI の設計を使う設定で、つながらないと分かっていないとき。
        /// 届かなかった・使えなかった・保存する前の版で作った発明でも、実験の設定の画面から頼める。
        /// </summary>
        public bool CanAskAiPlans => Current != null && Current.AiPlans.Count == 0 && !AiPlansComing && Design != OfflineDesign
            && Proxy != null && Proxy.Enabled && ProxyOnline != false;

        /// <summary>実験の設定の画面の「AI に実験の案を頼む」。</summary>
        public void AskAiPlans()
        {
            if (!CanAskAiPlans || Sm.State != LabState.ConfiguringTest) return;
            _ = AskAiPlansAsync(Current, Current.Current);
        }

        async Task AskAiPlansAsync(SavedInvention inv, InventionDna dna)
        {
            _askPlansFor = inv;
            Notify();
            var (plans, errors) = await RequestPlansAsync(dna);
            if (this == null) return;
            if (_askPlansFor == inv) _askPlansFor = null;
            // 待つ間に別の発明に移っていたら、その発明には当てない（前の発明は開き直したときに頼み直せる）
            if (Current != inv) { Notify(); return; }
            if (inv.AiPlans.Count == 0) inv.AiPlans.AddRange(plans);
            SavePlansQuietly();
            if (Sm.State == LabState.ConfiguringTest) EnsurePlanOptions();
            ShowToast(plans.Count > 0 ? $"AI の実験の案が {plans.Count} 件届きました" : "AI の実験の案を作れませんでした：" + (errors.FirstOrDefault() ?? "理由は分かりません"));
            Notify();
        }

        /// <summary>
        /// 届いた AI の実験の案を、保存してある発明に書き足す（135）。保存していない変更があるときは書かない
        /// （案のために、手で変えた値まで黙って保存しない。案は次に保存するときに一緒に残る）。
        /// </summary>
        void SavePlansQuietly()
        {
            if (Current == null || !Repo.Exists(Current.Current.Id) || HasUnsavedChanges) return;
            try { SaveCurrent(); }
            catch (Exception e) { Debug.LogWarning("[ImpossibleLab] saving the plans failed: " + e.Message); }
        }

        /// <summary>承認を待っている設計をファイルに残す（アプリが止まっても、指示の画面から戻れるように。132）。</summary>
        void SavePending(DesignOutcome outcome)
        {
            try { PendingDesignStore.Save(DataRoot, outcome, _previewRequest); }
            catch (Exception e) { Debug.LogWarning("[ILAB] saving the pending design failed: " + e.Message); }
        }

        /// <summary>起動したとき、前に承認を待っていた設計を読む（指示の画面に「設計の確認に戻る」を出す）。</summary>
        internal void RestorePendingDesign()
        {
            DesignOutcome o;
            try { o = PendingDesignStore.Load(DataRoot, out var request); _previewRequest = request; }
            catch (Exception e) { Debug.LogWarning("[ILAB] reading the pending design failed: " + e.Message); return; }
            if (o == null) { _previewRequest = null; return; }
            LastOutcome = o; Preview = o.Dna; _previewSource = o.Source;
            Debug.Log($"[ILAB] pending design restored {o.Dna.Id} plans={o.Plans.Count} plansLater={o.PlansLater}");
        }

        /// <summary>承認を待っている設計があるか（設計の確認の画面で「指示に戻る」を押した・アプリを起動し直した）。</summary>
        public bool HasPendingDesign => Preview != null && LastOutcome != null && ReferenceEquals(LastOutcome.Dna, Preview);

        /// <summary>指示の画面の「設計の確認に戻る」：承認を待っている設計の画面へ戻る（132）。</summary>
        public void ResumePendingDesign()
        {
            if (Sm.Busy || _transitioning || !HasPendingDesign) return;
            if (Sm.State != LabState.Drafting && Sm.State != LabState.Idle) return;
            // 作り直すときは、この設計を作った依頼の文で頼む
            if (!string.IsNullOrEmpty(_previewRequest)) RequestText = _previewRequest;
            InputWarning = null;
            if (!Sm.Transition(LabState.AwaitingApproval)) return;
            if (Stages[DesignStage.Assembly] == StageStatus.Failed) Stages[DesignStage.Assembly] = StageStatus.Waiting; // 組み立てに失敗したあと（133）
            SetHologram(false, null);
            // 実験の案を頼んでいる途中で止まった設計は、もう一度頼む
            if (LastOutcome.PlansLater && LastOutcome.Plans.Count == 0 && !AiPlansPending && Proxy != null && Proxy.Enabled && Design != OfflineDesign)
                _ = FetchPlansAsync(LastOutcome);
        }

        /// <summary>承認待ちの設計を作った依頼の文と、作ったところ（ai / offline）。</summary>
        string _previewRequest, _previewSource;

        public void CancelGeneration() { if (Sm.State == LabState.GeneratingDesign) _cts?.Cancel(); }

        /// <summary>見本の設計図から作る（AI は使わない）。エラーの画面の「見本から選ぶ」。</summary>
        public void BuildQuickOffline(string request)
        {
            if (string.IsNullOrEmpty(request)) return;
            RequestText = request;
            if (Sm.State != LabState.Drafting) Sm.Transition(LabState.Drafting);
            _forceOfflineOnce = true;
            SubmitRequest();
        }

        public void UseOfflineSample()
        {
            RequestText = DefaultRainRequest;
            if (Sm.State != LabState.Drafting) Sm.Transition(LabState.Drafting);
            _forceOfflineOnce = true;
            SubmitRequest();
        }

        /// <summary>
        /// 設計の確認の画面の「指示に戻る」。設計は捨てずに残し、指示の画面の「設計の確認に戻る」で戻れる（2026-12-09、132：
        /// 前は確認なしで AI の設計を捨てていた）。消えるのは、新しく設計を頼んだときだけ（画面で確認を出す）。
        /// </summary>
        public void BackToDraft()
        {
            if (Sm.Busy) return;
            if (Sm.Transition(LabState.Drafting)) SetHologram(true, null);
        }

        public void Regenerate()
        {
            if (Sm.State != LabState.AwaitingApproval) return;
            if (Sm.Transition(LabState.GeneratingDesign)) _ = GenerateAsync(RequestText);
        }

        // ================= S02 承認 → 組み立て =================
        public void ApprovePreview()
        {
            if (Sm.State != LabState.AwaitingApproval || Preview == null) return;
            if (!Sm.Transition(LabState.Building)) return;
            var dna = Preview; var before = Current;
            // 組み立ての途中で例外が出ても「組み立て中」のまま止まらないように、エラーの画面へ移す（133）
            StartCoroutine(Guarded(BuildRoutine(dna, animate: true), e => OnBuildFailed(dna, before, e)));
        }

        /// <summary>コルーチンを1歩ずつ進め、例外が出たら onError を呼んで止める（Unity は例外を記録するだけで、状態を戻さないため）。</summary>
        static IEnumerator Guarded(IEnumerator inner, Action<Exception> onError)
        {
            while (true)
            {
                object cur;
                try
                {
                    if (!inner.MoveNext()) yield break;
                    cur = inner.Current;
                }
                catch (Exception e) { onError(e); yield break; }
                yield return cur;
            }
        }

        /// <summary>組み立てに失敗した：承認を待っている設計を残したまま、エラーの画面へ移す（133）。</summary>
        void OnBuildFailed(InventionDna dna, SavedInvention before, Exception e)
        {
            Debug.LogException(e);
            if (Show != null) Show.End(); // 演出の途中で止まっても、アームと稲妻を残さない
            if (Sm.State != LabState.Building) return; // 組み立ては終わっていた
            FailBuild(dna, before, "組み立ての途中でエラーが起きました");
        }

        void FailBuild(InventionDna dna, SavedInvention before, string message)
        {
            Stages[DesignStage.Assembly] = StageStatus.Failed;
            ClearView();
            // 組み立ての途中で入れ替えたものを元に戻し、承認を待っている設計として残す
            Current = before;
            if (dna != null && LastOutcome != null && ReferenceEquals(LastOutcome.Dna, dna))
            {
                Preview = dna;
                SavePending(LastOutcome);
            }
            if (Current != null)
            {
                try { RebuildView(Current.Current); }
                catch (Exception e2) { Debug.LogException(e2); ClearView(); }
            }
            var tips = new List<string>();
            if (HasPendingDesign && Current == null) tips.Add("設計は残っています。指示に戻ると、もう一度組み立てられます");
            ShowError(message, tips, inBuild: true);
        }

        /// <summary>テスト用：次の組み立てを途中で失敗させる（133 の確認）。</summary>
        [NonSerialized] internal bool FailNextBuildForVerify;

        IEnumerator BuildRoutine(InventionDna dna, bool animate)
        {
            Stages[DesignStage.Assembly] = StageStatus.Running;
            Notify();
            ClearView();
            DisplayYaw = 0f;
            var result = _builder.Build(dna, DisplayPoint);
            if (result.View == null)
            {
                Stages[DesignStage.Assembly] = StageStatus.Failed;
                ShowError("組み立てに失敗しました：" + string.Join(" / ", result.Warnings.Take(2)), new List<string>(), inBuild: true);
                yield break;
            }
            View = result.View;
            SetupGrab(View);
            if (animate)
            {
                _ringPulse = 1f;
                var parts = View.Parts.Values.ToList();
                // 派手な演出（アーム・稲妻・火花）。設定の「明滅：止める」のときは、前の控えめな組み立てにする
                bool show = Show != null && Show.Ready && !ReduceMotion;
                // 派手な演出では試作品を最後まで隠し、仕上げの光と同時に出す。現れる範囲は隠す前に測る
                if (show) Show.Measure(View.transform);
                View.SetVisiblePartCount(0);
                if (show) Show.Conceal(View.transform);
                _skipBuildShow = false;
                Fx.BuildScan(DisplayPoint, 0.45f * parts.Count + (show ? 1.0f : 0.3f), Assets != null ? Assets.Canopy : null);
                if (show) yield return Show.Charge(1.0f, BuildShowSkipped);
                for (int i = 1; i <= parts.Count; i++)
                {
                    if (show)
                    {
                        Show.WindUp(i);
                        yield return ShowWait(0.12f);
                    }
                    else yield return new WaitForSeconds(0.45f);
                    if (FailNextBuildForVerify && i == 2) { FailNextBuildForVerify = false; throw new InvalidOperationException("verify: build failure"); }
                    if (show)
                    {
                        if (!_skipBuildShow) Show.Strike(i, parts.Count);
                        yield return ShowWait(0.33f);
                    }
                    else
                    {
                        View.SetVisiblePartCount(i);
                        Fx.PartPlaced(parts[i - 1]);
                        PulseArms(i);
                    }
                }
                if (show)
                {
                    // 飛ばしたときは光らせずに、すぐ出す
                    if (!_skipBuildShow) yield return Show.Finale(View.transform, BuildShowSkipped, () => View.SetVisiblePartCount(int.MaxValue));
                    Show.End();
                    View.SetVisiblePartCount(int.MaxValue);
                    View.transform.rotation = DisplayRotation;
                }
                else yield return new WaitForSeconds(0.3f);
            }
            View.SetVisiblePartCount(int.MaxValue);
            Stages[DesignStage.Assembly] = StageStatus.Done;
            Stages[DesignStage.Complete] = StageStatus.Done;
            dna.Id = Repo.UniqueIdFor(dna.Id, UsedForPublication);
            DropRevision(); // 前の発明の改良案を、新しい発明に持ち込まない
            Current = new SavedInvention { Current = dna, RequestText = _previewRequest ?? "", DesignSource = _previewSource == "ai" || _previewSource == "offline" ? _previewSource : "" };
            // AI の実験の案は発明に持たせて保存する（135）。同じ一覧を使うので、承認のあとに届いた案もここに入る
            if (LastOutcome?.Dna != null && ReferenceEquals(LastOutcome.Dna, dna)) Current.AiPlans = LastOutcome.Plans;
            PendingDesignStore.Clear(DataRoot); // 承認して組み立てたので、承認待ちではない
            _savedSig = null; // まだ保存していない
            _planKey = null; // 新しい発明では実験計画の候補を作り直す
            Preview = null;
            LastResult = BaselineResult = null;
            TestConfig.Mode = LabModes.Reality;
            Sm.Transition(LabState.Editing);
            if (result.Warnings.Count > 0) ShowToast(string.Join(" / ", result.Warnings.Take(2)));
        }

        // ================= 座ったまま試用：人型モデルを近づける =================
        public const float TrialPersonMin = 0.3f, TrialPersonMax = 3.0f, TrialPersonStep = 0.5f;
        /// <summary>試作品から人型モデルまでの距離（m）。人型モデルがいなければ負。</summary>
        [NonSerialized] public float TrialPersonDistance = -1f;
        Transform _trialPerson;
        float _trialStatusAt;

        public bool TrialHasProgram => DeviceRunning && View != null && View.Get<ProgramRunner>() != null;

        /// <summary>人型モデルを近づける（−1）／遠ざける（+1）。</summary>
        public void StepTrialPerson(int dir)
        {
            if (!TrialHasProgram) return;
            float d = TrialPersonDistance < 0f ? TrialPersonMax : TrialPersonDistance;
            TrialPersonDistance = Mathf.Clamp(d + dir * TrialPersonStep, TrialPersonMin, TrialPersonMax);
            PlaceTrialPerson();
            Notify();
        }

        void PlaceTrialPerson()
        {
            if (View == null) return;
            if (_trialPerson == null)
            {
                _trialPerson = new GameObject("TrialPerson").transform;
                var m = Assets != null ? Assets.Mannequin : null;
                void Prim(PrimitiveType t, Vector3 p, Vector3 s)
                {
                    var g = GameObject.CreatePrimitive(t);
                    Destroy(g.GetComponent<Collider>());
                    g.transform.SetParent(_trialPerson, false);
                    g.transform.localPosition = p; g.transform.localScale = s;
                    if (m != null) g.GetComponent<Renderer>().sharedMaterial = m;
                }
                Prim(PrimitiveType.Capsule, new Vector3(0, 1.0f, 0), new Vector3(0.34f, 0.42f, 0.22f));
                Prim(PrimitiveType.Sphere, new Vector3(0, 1.52f, 0), Vector3.one * 0.2f);
                Prim(PrimitiveType.Capsule, new Vector3(0, 0.42f, 0), new Vector3(0.28f, 0.4f, 0.18f));
            }
            // 目の前の試作品の、左奥（あなたから見て。塞がっていれば空いている方）から近づく。試作品の方を向き、足元は床
            var dev = View.transform.position;
            if (_trialPersonDir.sqrMagnitude < 0.5f) _trialPersonDir = TrialPersonLine(dev);
            var pos = new Vector3(dev.x, TrialFloorY, dev.z) + _trialPersonDir * TrialPersonDistance;
            _trialPerson.SetPositionAndRotation(pos, Quaternion.LookRotation(-_trialPersonDir));
            var runner = View.Get<ProgramRunner>();
            if (runner != null) runner.ExtraTarget = _trialPerson;
        }

        Vector3 _trialPersonDir;

        /// <summary>人型モデルが歩いてくる線の向き（試作品から見た水平の向き）。3 m 先まで壁・発明台に当たらず、あなたの視界に入り、パネルに隠れない向きを選ぶ。</summary>
        Vector3 TrialPersonLine(Vector3 dev)
        {
            var eye = Origin != null && Origin.Camera != null ? Origin.Camera.transform.position : dev - DisplayPoint.forward * 1.2f;
            eye.y = dev.y;
            var away = Flat(dev - eye);
            var bench = DisplayPoint.position; bench.y = dev.y;
            var panel = ConsoleRoot != null ? ConsoleRoot.position : eye; panel.y = dev.y;
            float best = float.MaxValue; var line = away;
            foreach (float turn in new[] { -65f, -50f, -80f, -95f, 65f, 50f, 80f, 95f, -35f, 35f, -120f, 120f })
            {
                var dir = Quaternion.Euler(0f, turn, 0f) * away;
                float cost = 0.2f * Mathf.Abs(turn + 65f) + 60f * Mathf.Max(0f, TrialPersonMax + 0.3f - FreeDistance(dev, dir, TrialPersonMax + 0.3f));
                for (float d = 0.5f; d <= TrialPersonMax; d += 0.5f)
                {
                    var at = dev + dir * d;
                    cost += 20f * Mathf.Max(0f, BenchRadius + 0.2f - (at - bench).magnitude) + 20f * Mathf.Max(0f, 0.8f - (at - eye).magnitude)
                        + 0.3f * Mathf.Max(0f, Vector3.Angle(at - eye, away) - 45f)
                        + 0.3f * Mathf.Max(0f, 35f - Vector3.Angle(at - eye, panel - eye));
                }
                if (cost < best - 1e-3f) { best = cost; line = dir; }
            }
            return line;
        }

        void ClearTrialPerson()
        {
            if (_trialPerson != null) Destroy(_trialPerson.gameObject);
            _trialPerson = null;
            TrialPersonDistance = -1f;
            var runner = View != null ? View.Get<ProgramRunner>() : null;
            if (runner != null) runner.ExtraTarget = null;
        }

        /// <summary>試用中の状態の行：「近づくと動きます（1m 以内）／人型 2.5m・あなた 3.3m」。</summary>
        public string TrialStatus()
        {
            if (!TrialHasProgram) return null;
            var dna = View.Dna;
            var cond = dna.Program.Rules.Where(r => r.Enabled).SelectMany(r => r.When)
                .FirstOrDefault(c => c.Sensor == "target_distance" && (c.Op == "<" || c.Op == "<="));
            string need = cond != null ? $"{cond.Value:0.#}m 以内に近づくと動きます" : "条件がそろうと動きます";
            var dev = View.transform.position;
            var cam = Origin != null && Origin.Camera != null ? Origin.Camera.transform.position : dev;
            float you = new Vector2(cam.x - dev.x, cam.z - dev.z).magnitude;
            // いまの場所のあなたを数えないとき（CountMeWhenCloser）は、あなたの距離は出さない
            var parts = new List<string>();
            if (TrialPersonDistance >= 0f) parts.Add($"人型 {TrialPersonDistance:0.0}m");
            var runner = View.Get<ProgramRunner>();
            if (runner == null || you < runner.CameraCountsWithin) parts.Add($"あなた {you:0.0}m");
            return $"試用中：{need}" + (parts.Count > 0 ? " ｜ " + string.Join(" ／ ", parts) : "");
        }

        // ================= PC（AI プロキシ）とのつながり =================
        /// <summary>null は未確認。AI 設計・音声入力が使えるかを画面に出す。</summary>
        [NonSerialized] public bool? ProxyOnline;
        float _pingAt;
        bool _pinging;

        async void PingProxy()
        {
            if (_pinging || VerifyHoldsPc || Proxy == null || !Proxy.Enabled) return;
            _pinging = true;
            bool ok = await new ProxyDesignService(Proxy).PingAsync();
            _pinging = false;
            if (this == null || VerifyHoldsPc) return; // 確かめている間に自動の確認が始まっていたら、その答えは使わない
            if (ProxyOnline != ok) { ProxyOnline = ok; Debug.Log("[ILAB] proxy online=" + ok); Notify(); }
            if (ok && !MineLoaded) RefreshMine(); // PC とつながったら、公開の状態と採用の知らせを一度読む
        }

        // ================= 発明台の上で試作品を回して眺める =================
        /// <summary>発明台での向き（度）。作り直しても保ち、新しい発明・ギャラリーから開いたときは 0（正面）に戻す。</summary>
        [NonSerialized] public float DisplayYaw;
        UnityEngine.InputSystem.InputAction _turnAction;
        public const float StickTurnDegPerSec = 120f;

        Quaternion DisplayRotation => DisplayPoint.rotation * Quaternion.Euler(0f, DisplayYaw, 0f);

        /// <summary>発明台の上の試作品を回す。実験中・試用中・掴んでいる間は回さない。</summary>
        public void TurnDisplay(float deg)
        {
            DisplayYaw = Mathf.Repeat(DisplayYaw + deg, 360f);
            if (!CanTurnDisplay) return;
            View.transform.rotation = DisplayRotation;
        }

        bool CanTurnDisplay => View != null && !View.Active && !InRainLab && Sm.State != LabState.RunningTest
            && !(View.GetComponent<XRGrabInteractable>()?.isSelected ?? false);

        /// <summary>右スティックの左右で回す（PC は Q / E）。</summary>
        void UpdateStickTurn()
        {
            if (_turnAction == null)
            {
                _turnAction = new UnityEngine.InputSystem.InputAction("TurnDisplay", UnityEngine.InputSystem.InputActionType.Value);
                _turnAction.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
                _turnAction.AddCompositeBinding("2DVector").With("Left", "<Keyboard>/q").With("Right", "<Keyboard>/e");
                _turnAction.Enable();
            }
            float x = _turnAction.ReadValue<Vector2>().x;
            bool canTurn = CanTurnDisplay;
            // 右スティックの左右は、試作品を回せる間は試作品だけに使う（体のスナップターンと同時に効かないように）
            if (_snapTurn == null && !_snapTurnLooked) { _snapTurnLooked = true; _snapTurn = FindFirstObjectByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>(FindObjectsInactive.Include); }
            if (_snapTurn != null && _snapTurn.enabled == canTurn) _snapTurn.enabled = !canTurn;
            if (Mathf.Abs(x) > 0.35f && canTurn) TurnDisplay(-x * StickTurnDegPerSec * Time.deltaTime);
        }

        UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider _snapTurn;
        bool _snapTurnLooked;

        void SetupGrab(InventionView view)
        {
            var rb = view.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            var grab = view.gameObject.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.useDynamicAttach = true;
            // 掴んだままトリガー → 起動/停止（仕様 MUST-5）
            grab.activated.AddListener(_ => ToggleDevice());
            // 掴んでいる間は、試用中の頭上へ追う・ついてくる・浮く動きを止める（手に持って眺められるように。放すと元の動きに戻る）
            grab.selectEntered.AddListener(_ => view.Held = true);
            grab.selectExited.AddListener(_ => view.Held = false);
        }

        void RebuildView(InventionDna dna)
        {
            bool wasRunning = DeviceRunning, wasMoving = TrialMoving;
            Vector3 pos = View != null ? View.transform.position : DisplayPoint.position;
            ClearView();
            var r = _builder.Build(dna, DisplayPoint);
            View = r.View;
            if (View == null) return;
            View.transform.position = pos;
            if (!wasRunning) View.transform.rotation = DisplayRotation;
            SetupGrab(View);
            if (wasRunning) { ToggleDevice(); if (wasMoving && TrialCanMove) ToggleTrialMove(); }
        }

        void ClearView()
        {
            if (View != null) { View.SetActive(false); _builder.Clear(View); View = null; }
            TrialMoving = false;
            ClearTrialStand();
        }

        // ================= S03 編集・改良 =================
        public void ToggleDevice()
        {
            if (View == null || InRainLab) return;
            bool on = !View.Active;
            var program = View.Get<ProgramRunner>();
            if (program != null) { program.Fired -= OnProgramFired; if (on) program.Fired += OnProgramFired; }
            if (!on) SetTrialMoves(false);
            // どの発明も、まずあなたの前に出して眺められるようにする（2026-12-25 利用者の決定、D-115。
            // 前は、動きの手順がある発明が発明台に残り、頭上へ追う・ついてくる発明は見る前に動き出していた）
            if (on)
            {
                _trialStartedAt = Time.time;
                _frameOffFor = SelectedPart?.Id;
                if (_partHighlight != null) _partHighlight.gameObject.SetActive(false); // 大きさを測る前に外す（すぐ後の Notify で消える）
                PlaceTrialInFront();
            }
            View.SetActive(on); // 浮かぶ発明は、置いた場所から浮き上がる
            if (!on) View.transform.SetPositionAndRotation(DisplayPoint.position, DisplayRotation);
            // 動きの手順がある発明は、座ったままでも試せるよう人型モデルを 3m 先に立たせる（近づける／遠ざけるで動かす）
            if (on && program != null) { TrialPersonDistance = TrialPersonMax; _trialPersonDir = Vector3.zero; PlaceTrialPerson(); CountMeWhenCloser(program); }
            if (!on) { ClearTrialPerson(); ClearTrialStand(); }
            ShowToast(!on ? "発明台に戻しました" : $"{_trialWhere}に出しました");
        }

        // ---- 頭上へ追う・ついてくる発明：眺めてから、ボタンで動きを始める ----
        /// <summary>頭上へ追う・あなたについてくる動きを始めているか（始める前は目の前に置いてある）。</summary>
        [NonSerialized] public bool TrialMoving;
        /// <summary>試用中で、目の前と「頭の上で使う／ついてこさせる」を切り替えられる発明か。</summary>
        public bool TrialCanMove => DeviceRunning && (View.Get<FollowHeadBehavior>() != null || View.Get<FollowUserBehavior>() != null);
        /// <summary>切り替えのボタンの文字。</summary>
        public string TrialMoveLabel => TrialMoving ? "前に出す" : View != null && View.Get<FollowHeadBehavior>() != null ? "頭の上で使う" : "ついてこさせる";

        public void ToggleTrialMove()
        {
            if (!TrialCanMove) return;
            bool head = View.Get<FollowHeadBehavior>() != null;
            SetTrialMoves(!TrialMoving);
            if (TrialMoving) { ClearTrialStand(); ClearTrialPerson(); }
            else
            {
                PlaceTrialInFront();
                View.Get<HoverBehavior>()?.Activate(); // 浮き上がる元の高さを、置き直した所にする
                if (View.Get<ProgramRunner>() is ProgramRunner p) { TrialPersonDistance = TrialPersonMax; _trialPersonDir = Vector3.zero; PlaceTrialPerson(); CountMeWhenCloser(p); }
            }
            ShowToast(!TrialMoving ? $"{_trialWhere}に戻しました" : head ? "頭上に追従します" : "後ろをついてきます");
            Notify();
        }

        void SetTrialMoves(bool on)
        {
            TrialMoving = on;
            var follow = View.Get<FollowHeadBehavior>();
            if (follow != null) { follow.Target = on ? Origin.Camera.transform : null; follow.TargetHeadTop = 0.1f; }
            var followUser = View.Get<FollowUserBehavior>();
            if (followUser != null) { followUser.Target = on ? Origin.Camera.transform : null; followUser.FloorY = TrialFloorY; }
        }

        float TrialFloorY => WorkshopPlayerSpot != null ? WorkshopPlayerSpot.position.y : 0f;

        /// <summary>
        /// 試用：発明を、あなたの前に実物の大きさで置き、前（+Z）をあなたに向ける。場所は、ふだんは発明台との間（右前のパネルを避けた正面）で、
        /// 発明台・壁・パネルに当たるとき、あなたが別の方を向いているときは空いている方へずらす（TrialSpot）。必ずどこかに置く。
        /// 床に置く・足に付ける・浮かぶ・ついてくる発明はいちばん下を床に（背の低いものは足もとでは眺めにくいので机の上に。TrialLowOnDesk）、部品を実際の高さに置いた設置する発明（玄関の板など）は原点を床に、
        /// 天井から吊る発明（巻き上げる）は上の端を 2.4 m に、頭上に浮かぶ発明は目の高さの少し下に浮かべ、ほかの設置する発明（卓上の扇風機・郵便受けなど）と
        /// 手に持つ・体に付ける発明は机の高さ 0.75 m に置く（下に机を出す。PlaceTrialStand）。
        /// </summary>
        string _trialWhere = "目の前";
        float _trialStartedAt = -10f;

        void PlaceTrialInFront()
        {
            ClearTrialStand();
            var cam = Origin != null && Origin.Camera != null ? Origin.Camera.transform : null;
            float floorY = TrialFloorY;
            Vector3 eye = cam != null ? cam.position : (WorkshopPlayerSpot != null ? WorkshopPlayerSpot.position : DisplayPoint.position - DisplayPoint.forward * 3f) + Vector3.up * 1.4f;
            Vector3 look = Flat(cam != null ? cam.forward : DisplayPoint.position - eye);
            // 大きさは、向きをそろえて測る（原点を目の位置に仮に置き、そこからの差で置き場所を決める）
            View.transform.SetPositionAndRotation(eye, Quaternion.identity);
            var bounds = RendererBounds(View);
            var b = bounds ?? new Bounds(eye, Vector3.one * 0.2f);
            float reach = Mathf.Max(b.extents.x, b.extents.z);
            string mount = View.Dna.Mount ?? "";
            var follow = View.Get<FollowHeadBehavior>();
            bool floats = follow != null && !follow.Worn; // 頭上に浮かぶ発明は、浮いたまま見せる
            bool overhead = !floats && TrialHangsFromCeiling(View.Dna);
            bool moves = View.Get<FollowUserBehavior>() != null || mount == "" && View.Get<HoverBehavior>() != null;
            bool real = !floats && !overhead && !moves && (mount == "fixed" || mount == "") && CourseLabController.PartsAtRealHeight(View.Dna);
            bool lowItem = !floats && !overhead && !real && TrialLowOnDesk(View.Dna, b.size);
            bool floor = !floats && !lowItem && (real || moves || mount == "ground" || mount == "foot" || mount == "air");
            bool desk = !floats && !floor && !overhead && !lowItem && (mount == "fixed" || mount == "");
            bool carried = !floats && !floor && !overhead && !desk; // 手に持つ・体に付ける発明（2026-12-07）と、背の低い発明も、机の上に置く
            float near = overhead ? 1.2f : floor || floats ? 1.0f : desk ? 0.7f : 0.6f;
            float want = Mathf.Max(near, (floor || overhead || floats ? 0.75f : 0.45f) + reach);
            // 近づくと動く発明は、反応する距離の少し外に置けるなら外に置く（置いたとたんに動きっぱなしにならないように）。遠くなりすぎるときは近いまま
            float trigger = TriggerDistance();
            if (trigger >= want && trigger + 0.15f <= want + 0.3f) want = trigger + 0.15f;
            // 下に机を出す発明は机、天井から吊る発明は左右の柱の大きさで場所を選ぶ（パネルを机や柱で隠さない。大きさは PlaceTrialStand と同じ）
            var room = overhead ? new Vector3(FrameWidth(b.size.x) * 0.5f + 0.09f, b.extents.y, 0.25f) : desk || carried ? new Vector3(DeskWidth(b.size.x) * 0.5f, b.extents.y, DeskDepth(b.size.z) * 0.5f) : b.extents;
            var at = TrialSpot(eye, look, reach, room, near, want);
            var dir = Flat(at - eye);
            float turn = Vector3.SignedAngle(look, dir, Vector3.up);
            _trialWhere = Mathf.Abs(turn) < 80f ? "目の前" : Mathf.Abs(turn) > 135f ? "後ろ" : turn < 0f ? "左側" : "右側"; // 発明台のすぐ前などで、正面が空いていないとき
            View.transform.rotation = Quaternion.LookRotation(-dir);
            b = RendererBounds(View) ?? b;
            Vector3 c = b.center - eye;
            float low = b.min.y - eye.y, top = b.max.y - eye.y; // 原点から、いちばん下・いちばん上の見た目まで
            float y = overhead ? floorY + BodyGeometry.MountHeight("fixed") - top // 天井から吊る：上の端を設置の高さ 2.4 m に
                : floats ? Mathf.Max(floorY + 0.5f - low, Mathf.Clamp(eye.y - 0.2f, floorY + 1.0f, floorY + 1.5f) - c.y) // 頭上に浮かぶ：真ん中を目の少し下に
                : real ? Mathf.Max(floorY, floorY - low) // 原点を床に（部品はその高さ）。床より下にはみ出す分だけ上げる
                : floor ? floorY - low
                : floorY + TrialDeskHeight - low; // 机の高さ（設置する発明・手に持つ発明）
            View.transform.position = new Vector3(at.x - c.x, y, at.z - c.z);
            PlaceTrialStand(desk, carried, real, overhead); // 机・壁の板・天井の枠（使う場所を見せる）
        }

        /// <summary>発明台の半径（m。写真のような研究所の発明台。LabPhotoBuilder.Colliders と同じ）。</summary>
        const float BenchRadius = 1.58f;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        /// <summary>動きの手順の「○ m 以内に近づくと」のうち、いちばん遠い距離（無ければ 0）。</summary>
        float TriggerDistance()
        {
            var p = View != null && View.Dna != null ? View.Dna.Program : null;
            if (p == null) return 0f;
            return p.Rules.Where(r => r.Enabled).SelectMany(r => r.When).Where(w => w.Sensor == "target_distance" && (w.Op == "<" || w.Op == "<="))
                .Select(w => w.Value).DefaultIfEmpty(0f).Max();
        }

        /// <summary>
        /// あなたの立つ所が、もう反応する距離の中なら、いまの場所のあなたは数えず、0.25 m より近づいたら数える
        /// （人型モデルを近づける・遠ざけるで、動く前と後を見比べられるように）。
        /// </summary>
        void CountMeWhenCloser(ProgramRunner runner)
        {
            runner.CameraCountsWithin = float.MaxValue;
            float you = runner.CameraDistance();
            if (you < TriggerDistance() + 0.05f) runner.CameraCountsWithin = Mathf.Max(0.3f, you - 0.25f);
        }

        /// <summary>発明を置く場所（目の高さの水平の位置）。向き 10° ごとと距離の候補から、いちばん無理のない所を選ぶ。</summary>
        Vector3 TrialSpot(Vector3 eye, Vector3 look, float reach, Vector3 half, float near, float want)
        {
            Vector3 bench = DisplayPoint.position; bench.y = eye.y;
            Vector3 toBench = bench - eye;
            var ahead = toBench.magnitude > 0.3f ? Flat(toBench) : look;
            bool panelOn = ConsoleRoot != null && ConsoleRoot.gameObject.activeInHierarchy;
            Vector3 toPanel = panelOn ? ConsoleRoot.position - eye : Vector3.zero; toPanel.y = 0f;
            float panelHalf = Mathf.Atan2(0.8f * PanelScale, Mathf.Max(toPanel.magnitude, 0.3f)) * Mathf.Rad2Deg;
            float best = float.MaxValue; var spot = eye + ahead * want;
            for (int k = 0; k < 36; k++)
            {
                float turn = (k + 1) / 2 * 10f * (k % 2 == 1 ? -1f : 1f); // 0・−10・+10・−20…（左を先に。右前にはパネルがある）
                var dir = Quaternion.Euler(0f, turn, 0f) * ahead;
                var side = Vector3.Cross(Vector3.up, dir);
                float wall = FreeDistance(eye, dir, want + reach + 0.3f);
                for (float d = want; d > near - 0.05f; d -= 0.1f)
                {
                    var at = eye + dir * d;
                    // 発明の置く形（奥行き・幅の長方形）のうち、発明台の真ん中にいちばん近い点
                    var to = bench - at;
                    var edge = at + dir * Mathf.Clamp(Vector3.Dot(to, dir), -half.z, half.z) + side * Mathf.Clamp(Vector3.Dot(to, side), -half.x, half.x);
                    float cost = 0.3f * Mathf.Abs(turn) + 8f * (want - d)
                        + 150f * Mathf.Max(0f, reach + 0.4f - d)                                   // 体に重なる
                        + 200f * Mathf.Max(0f, BenchRadius + 0.05f - (edge - bench).magnitude)     // 発明台に重なる
                        + 300f * Mathf.Max(0f, d + reach + 0.05f - wall)                           // 壁に当たる
                        + 1.5f * Mathf.Max(0f, Vector3.Angle(dir, look) - 50f);                    // 見ている方から外れる
                    if (panelOn && toPanel.sqrMagnitude > 0.01f)                                   // パネルと重なる（ボタンを隠す・パネルの後ろに隠れる）
                        cost += 2.5f * Mathf.Max(0f, panelHalf + Mathf.Atan2(half.x, Mathf.Max(d - half.z, 0.1f)) * Mathf.Rad2Deg - Vector3.Angle(dir, toPanel)); // 手前の角までの幅で見る
                    if (cost < best - 1e-3f) { best = cost; spot = at; }
                }
            }
            return spot;
        }

        /// <summary>from から dir へ、床から 1 m の高さで、壁や設備に当たるまでの距離（発明・パネル・あなた自身は数えない）。</summary>
        float FreeDistance(Vector3 from, Vector3 dir, float max)
        {
            float free = max;
            foreach (var h in Physics.RaycastAll(new Vector3(from.x, TrialFloorY + 1.0f, from.z), dir, max, ~0, QueryTriggerInteraction.Ignore))
            {
                var t = h.collider.transform;
                if (View != null && t.IsChildOf(View.transform) || ConsoleRoot != null && t.IsChildOf(ConsoleRoot) || Origin != null && t.IsChildOf(Origin.transform)) continue;
                free = Mathf.Min(free, h.distance);
            }
            return free;
        }

        /// <summary>試用で、設置する発明を置く机の高さ（m）。</summary>
        public const float TrialDeskHeight = 0.75f;

        /// <summary>
        /// 床に置く・足に付ける発明のうち、背が低くて足もとでは眺めにくく、机の上に出すものか（高さ 0.45 m まで・幅 1 m まで。2026-12-25）。
        /// 床の上を走る・床をふく・水をまく発明は、使う場所の床に置いたままにする。
        /// </summary>
        public static bool TrialLowOnDesk(InventionDna dna, Vector3 size) =>
            dna != null && (dna.Mount == "ground" || dna.Mount == "foot") && size.y <= 0.45f && Mathf.Max(size.x, size.z) <= 1.0f
            && !new[] { "follow_user", "drive", "scrub", "spray_water", "brake_stop" }.Any(t => dna.FindBehavior(t) != null);

        /// <summary>試用で天井から吊って見せる発明か（設置する、巻き上げる機能のある発明。実験場の天井のウインチと同じ見分け方）。</summary>
        public static bool TrialHangsFromCeiling(InventionDna dna) => dna != null && dna.Mount == "fixed" && dna.FindBehavior("hoist") != null;

        static Bounds? RendererBounds(Component root)
        {
            Bounds? all = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (all.HasValue) { var x = all.Value; x.Encapsulate(r.bounds); all = x; }
                else all = r.bounds;
            }
            return all;
        }

        // ---- S03：動作プログラムの手順の編集（版の履歴に残す）と「動かしてみる」 ----
        public void ToggleRule(string ruleId)
        {
            var rule = Current?.Current.Program?.Rules.Find(r => r.Id == ruleId);
            if (rule == null) return;
            ApplyRuleChange(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = ruleId, RuleField = "enabled", Value = rule.Enabled ? 0f : 1f });
        }

        /// <summary>条件の値・関節の目標・待つ時間を1段ずつ増減する。</summary>
        public void StepRule(string ruleId, string field, int index, int dir)
        {
            var dna = Current?.Current;
            var rule = dna?.Program?.Rules.Find(r => r.Id == ruleId);
            if (rule == null) return;
            float now, step;
            switch (field)
            {
                case "when":
                {
                    var c = rule.When[index]; var s = ProgramCatalog.Sensor(c.Sensor);
                    now = c.Value;
                    float range = c.Sensor == "target_distance" ? dna.GetParameter("detect", "rangeM", s.Max) - s.Min : s.Max - s.Min;
                    step = range <= 10f ? 0.1f : range <= 100f ? 1f : Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(range / 20f)));
                    break;
                }
                case "target":
                {
                    var a = rule.Do[index]; var j = dna.FindPart(a.Joint)?.Joint;
                    now = a.Target; step = j != null && !j.IsHinge ? 0.05f : 10f;
                    break;
                }
                case "seconds": now = rule.Do[index].Seconds; step = 0.5f; break;
                default: return;
            }
            ApplyRuleChange(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = ruleId, RuleField = field, Index = index, Value = Mathf.Round((now + step * dir) / step) * step });
        }

        void ApplyRuleChange(RevisionOperation op)
        {
            if (Current == null || Sm.State != LabState.Editing || RevisionBusy) return;
            var proposal = new RevisionProposal { Source = "manual", Summary = "動きの手順の変更" };
            proposal.Operations.Add(op);
            var res = RevisionEngine.Apply(Current.Current, proposal);
            if (!res.Success) { ShowToast(string.Join(" / ", res.Errors.Concat(res.Warnings).Take(1).DefaultIfEmpty("変更できません"))); return; }
            Commit(res, proposal, null);
            var c = res.Changes[0];
            ShowToast($"Rev.{res.NewDna.Revision}　{c.Label}：{c.Before} → {c.After}");
        }

        public void PreviewRule(string ruleId)
        {
            if (View == null || Sm.State != LabState.Editing) return;
            var runner = View.Get<ProgramRunner>();
            if (runner == null) return;
            if (View.Active) { ShowToast("試用を停止してから使えます"); return; }
            if (runner.Preview(ruleId)) ShowToast("この手順を1回動かします");
        }

        /// <summary>試用中に動作プログラムのルールが動いたら知らせる。</summary>
        void OnProgramFired(ProgramEvent e)
        {
            // 試用を始めた直後の「最初は消しておく」などの手順は知らせない（目の前に出したという案内が、すぐ消えてしまうため）
            if (e.Kind != "stopped" && Time.time - _trialStartedAt < 0.4f) return;
            if (e.Kind == "stopped") { ShowToast("動作プログラムを止めました：" + e.Detail); return; }
            var rule = Current?.Current.Program?.Rules.Find(r => r.Id == e.RuleId);
            ShowToast("動きの手順：" + (rule != null && !string.IsNullOrEmpty(rule.Label) ? rule.Label : e.RuleId));
        }

        public void StepParameter(string behavior, string param, int direction)
        {
            if (Current == null || Sm.State != LabState.Editing || RevisionBusy) return;
            var info = LabCatalog.Behavior(behavior)?.Param(param);
            if (info == null) return;
            float step = (info.Max - info.Min) / 20f;
            float now = Current.Current.GetParameter(behavior, param, info.Default);
            var proposal = new RevisionProposal { Source = "manual", Summary = "手動調整" };
            proposal.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = behavior, Parameter = param, Value = now + step * direction });
            var res = RevisionEngine.Apply(Current.Current, proposal);
            if (!res.Success) { ShowToast(string.Join(" / ", res.Errors.Take(1))); return; }
            Commit(res, proposal, null);
            ShowToast($"{info.LabelJa}：{res.Changes[0].Before} → {res.Changes[0].After}");
        }

        public void RequestRevision()
        {
            if (Current == null || RevisionBusy || Sm.State != LabState.Editing) return;
            _ = ReviseAsync(RevisionText);
        }

        public void PickRevision(string text) { RevisionText = text; RevisionMessage = null; Notify(); }

        async Task ReviseAsync(string text)
        {
            RevisionBusy = true; RevisionMessage = "改良案を作っています…"; PendingProposal = null; PendingRevision = null;
            // 頼んだときの発明と版。届いた案は、この発明のこの版にだけ当てる（2026-12-09）
            var inv = Current; var baseDna = Current.Current;
            _reviseCts?.Cancel();
            var cts = _reviseCts = new CancellationTokenSource();
            Notify();
            RevisionOutcome outcome;
            // 直す版そのもので測った結果だけを渡す（別の版の古い結果を、今の設計の結果として送らない。136）
            try { outcome = await Design.ReviseAsync(baseDna, inv.ResultForRevision(baseDna, LastResult), text, cts.Token); }
            catch (Exception) { outcome = new RevisionOutcome { Status = DesignStatus.Failed, Message = "改良案の作成に失敗しました" }; }
            if (this == null) return;
            if (_reviseCts != cts) return; // 取り消したか、次の頼みに置き換わった（その頼みの表示は変えない）
            _reviseCts = null; cts.Dispose();
            RevisionBusy = false;
            if (Current != inv || Current?.Current != baseDna)
            {
                // 待っている間に別の発明を開いたか、設計を変えた。前の発明の案を今の発明に当てない
                RevisionMessage = Current == inv ? "設計が変わりました。もう一度頼んでください" : null;
                Notify();
                return;
            }
            if (outcome.Status != DesignStatus.Success)
            {
                RevisionMessage = outcome.Message + (outcome.Proposal != null && outcome.Proposal.Notes.Count > 0 ? "\n" + string.Join("\n", outcome.Proposal.Notes) : "");
                Notify();
                return;
            }
            var res = RevisionEngine.Apply(Current.Current, outcome.Proposal);
            if (!res.Success) { RevisionMessage = "改良案を使えません：" + string.Join(" / ", res.Errors.Take(2)); Notify(); return; }
            PendingProposal = outcome.Proposal;
            PendingRevision = res;
            _pendingRevisionRequest = text;
            _pendingRevisionFor = inv; _pendingRevisionBase = baseDna;
            RevisionMessage = null;
            Notify();
        }

        /// <summary>承認待ちの改良案を作った発明と、元にした版（承認するときに、今の発明と版と照らし合わせる）。</summary>
        SavedInvention _pendingRevisionFor;
        InventionDna _pendingRevisionBase;
        /// <summary>作っている途中の改良の頼み（別の発明に移ったら取り消す）。</summary>
        CancellationTokenSource _reviseCts;

        /// <summary>承認待ちの改良案と、作っている途中の改良の頼みを捨てる（発明を切り替える・新しく組み立てるとき）。</summary>
        void DropRevision()
        {
            _reviseCts?.Cancel(); _reviseCts = null;
            RevisionBusy = false;
            PendingRevision = null; PendingProposal = null; _pendingRevisionRequest = null;
            _pendingRevisionFor = null; _pendingRevisionBase = null;
            RevisionMessage = null; RevisionText = "";
        }

        public void ApproveRevision()
        {
            if (PendingRevision == null || !PendingRevision.Success) return;
            // 別の発明の案か、案を作ったあとに設計を変えた：当てると前の発明のファイルや手で直した値を上書きするので使わない（2026-12-09）
            if (Current == null || Current != _pendingRevisionFor || Current.Current != _pendingRevisionBase)
            {
                DropRevision();
                RevisionMessage = "設計が変わりました。もう一度頼んでください";
                Notify();
                return;
            }
            var res = PendingRevision;
            var proposal = PendingProposal;
            var request = _pendingRevisionRequest;
            PendingRevision = null; PendingProposal = null; _pendingRevisionRequest = null; RevisionText = "";
            _pendingRevisionFor = null; _pendingRevisionBase = null;
            Commit(res, proposal, request);
            // AI の改良は時間と料金がかかるので、承認したらすぐ保存する（次の実験の前に落ちても消えないように。2026-12-03）。
            // 手で値を変えた版は、実験の終わり・一時停止・終了のときの保存と、保存していない変更の確認で守る（押すたびに書くと重い）
            bool saved = false;
            try { SaveCurrent(); saved = true; }
            catch (Exception e) { Debug.LogWarning("[ImpossibleLab] save after revision failed: " + e.Message); }
            ShowToast("Rev." + res.NewDna.Revision + " に改良しました：" + proposal?.Summary + (saved ? "" : "。保存できませんでした"));
        }

        public void RejectRevision() { PendingRevision = null; PendingProposal = null; _pendingRevisionRequest = null; RevisionMessage = "改良案をやめました"; Notify(); }

        /// <summary>承認待ちの改良案を頼んだ文（承認したら版の記録に残す）。</summary>
        string _pendingRevisionRequest;

        /// <summary>新しい版にする。何を頼み、何を変えたかを版の記録に残す（request は手動の調整では null）。</summary>
        void Commit(RevisionResult res, RevisionProposal proposal, string request)
        {
            // 元に戻して捨てた版の番号は使わない（捨てた版の実験を、今の版の実験として扱わないように。2026-12-09）
            Current.Renumber(res.NewDna);
            Current.History.Add(Current.Current);
            Current.Current = res.NewDna;
            Current.RecordRevision(res, proposal, request, LabClock.NowIso());
            RebuildView(res.NewDna);
            Notify();
        }

        /// <summary>外観プリセットを切り替える（性能に影響しないため改良の版は増やさない）。</summary>
        public void StepAppearance(int dir)
        {
            if (Current == null || Sm.State != LabState.Editing || RevisionBusy) return;
            var list = LabCatalog.Appearances;
            int i = Array.FindIndex(list, a => a.Id == Current.Current.Appearance);
            var next = list[((i < 0 ? 0 : i) + dir + list.Length) % list.Length];
            Current.Current.Appearance = next.Id;
            RebuildView(Current.Current);
            ShowToast($"外観：{next.LabelJa}");
        }

        // ---- 部品の形・素材の切り替え（S03 の左パネル）。素材は REALITY の総質量を変えるので、改良の版（Rev.）として記録する ----
        int _selectedPart;
        string _selectedFor;
        /// <summary>S03 で選んでいる部品（Current の Parts の番号）。別の発明を開くと先頭に戻る。</summary>
        public int SelectedPartIndex
        {
            get
            {
                if (Current == null || Current.Current.Parts.Count == 0) return -1;
                if (_selectedFor != Current.Current.Id) { _selectedFor = Current.Current.Id; _selectedPart = 0; }
                return Mathf.Clamp(_selectedPart, 0, Current.Current.Parts.Count - 1);
            }
        }
        public PartSpec SelectedPart => SelectedPartIndex < 0 ? null : Current.Current.Parts[SelectedPartIndex];

        public void StepSelectedPart(int dir)
        {
            if (Current == null || Sm.State != LabState.Editing) return;
            int n = Current.Current.Parts.Count;
            if (n == 0) return;
            _selectedPart = (SelectedPartIndex + dir + n) % n;
            Notify();
        }

        public void StepPartShape(int dir)
        {
            var part = SelectedPart;
            if (part == null) return;
            var list = LabCatalog.Shapes;
            int i = Array.FindIndex(list, x => x.Id == part.ShapeOrDefault);
            ApplyPartChange(new RevisionOperation { Op = RevisionOps.UpdatePart, PartId = part.Id, Shape = list[((i < 0 ? 0 : i) + dir + list.Length) % list.Length].Id });
        }

        public void StepPartMaterial(int dir)
        {
            var part = SelectedPart;
            if (part == null) return;
            var list = LabCatalog.Materials;
            int i = Array.FindIndex(list, x => x.Id == part.MaterialOrDefault);
            ApplyPartChange(new RevisionOperation { Op = RevisionOps.UpdatePart, PartId = part.Id, Material = list[((i < 0 ? 0 : i) + dir + list.Length) % list.Length].Id });
        }

        /// <summary>品番を切り替える（標準 → この種類の品番の順）。</summary>
        public void StepPartModel(int dir)
        {
            var part = SelectedPart;
            if (part == null) return;
            var list = new List<string> { "" };
            list.AddRange(PartModels.OfType(part.Type).Select(m => m.Id));
            if (list.Count <= 1) return;
            int i = list.IndexOf(part.Model ?? "");
            ApplyPartChange(new RevisionOperation { Op = RevisionOps.UpdatePart, PartId = part.Id, Model = list[((i < 0 ? 0 : i) + dir + list.Count) % list.Count] });
        }

        void ApplyPartChange(RevisionOperation op)
        {
            if (Current == null || Sm.State != LabState.Editing || RevisionBusy) return;
            var proposal = new RevisionProposal { Source = "manual", Summary = "部品の形・素材の変更" };
            proposal.Operations.Add(op);
            float kgBefore = MassModel.TotalKg(Current.Current);
            var res = RevisionEngine.Apply(Current.Current, proposal);
            if (!res.Success) { ShowToast(string.Join(" / ", res.Errors.Take(1))); return; }
            Commit(res, proposal, null);
            var c = res.Changes[0];
            ShowToast($"Rev.{res.NewDna.Revision}　{c.Label} {c.Before} → {c.After}　総質量 {kgBefore:0.00} → {MassModel.TotalKg(res.NewDna):0.00} kg");
        }

        // 選んでいる部品を橙の枠で示す（S03 のときだけ。枠は View の子なので組み直しで消える）
        Transform _partHighlight;
        string _partHighlightKey, _frameOffFor;
        public bool PartHighlightVisible => _partHighlight != null;

        void SyncPartHighlight()
        {
            var part = Sm != null && Sm.State == LabState.Editing && View != null ? SelectedPart : null;
            // 試用を始めたら枠を消して、発明そのものを見せる。試用中に部品を選び直したら、また枠を出す
            if (part != null && View.Active && part.Id == _frameOffFor) part = null; else _frameOffFor = null;
            Transform target = null;
            if (part != null) View.Parts.TryGetValue(part.Id, out target);
            string key = target == null ? null : View.GetInstanceID() + "/" + part.Id;
            if (key == _partHighlightKey && (key == null || _partHighlight != null)) return;
            if (_partHighlight != null) Destroy(_partHighlight.gameObject);
            _partHighlight = null; _partHighlightKey = key;
            if (target == null) return;
            _partHighlight = PartHighlight.Create(View.transform, target, Assets != null ? Assets.AccentOrange : null).transform;
        }

        public bool CanUndo => Current != null && Current.History.Count > 0 && Sm.State == LabState.Editing;

        public void Undo()
        {
            if (!CanUndo) return;
            var prev = Current.History[Current.History.Count - 1];
            Current.History.RemoveAt(Current.History.Count - 1);
            Current.ForgetRevision(Current.Current.Revision);
            Current.Current = prev;
            PendingRevision = null; PendingProposal = null; _pendingRevisionRequest = null;
            RebuildView(prev);
            ShowToast("Rev." + prev.Revision + " に戻しました");
        }

        // ================= 版の一覧（2026-12-14、SERVICE_READINESS 137） =================
        /// <summary>編集の画面の代わりに、版の一覧を出しているか。</summary>
        [NonSerialized] public bool VersionsOpen;
        /// <summary>版の一覧で選んでいる版と、比べる相手の版の番号。</summary>
        [NonSerialized] public int VersionPick, VersionBase;

        /// <summary>
        /// 版が 2 つ以上あり、改良案を待っていない・作っていないとき。改良案は今の版から作るので、
        /// 別の版に戻すと案が使えなくなる（承認のときに捨てられる）。
        /// </summary>
        public bool CanOpenVersions => Current != null && Current.History.Count > 0 && Sm.State == LabState.Editing && !_transitioning
            && PendingRevision == null && !RevisionBusy && !RenameOpen;

        /// <summary>開いた直後は、今の版を比べる相手にし、1 つ前の版を選ぶ。</summary>
        public void OpenVersions()
        {
            if (!CanOpenVersions) return;
            VersionBase = Current.Current.Revision;
            VersionPick = Current.History[Current.History.Count - 1].Revision;
            VersionsOpen = true;
            Notify();
        }

        public void CloseVersions()
        {
            if (!VersionsOpen) return;
            VersionsOpen = false;
            Notify();
        }

        public void PickVersion(int revision)
        {
            if (!VersionsOpen || VersionPick == revision) return;
            VersionPick = revision;
            Notify();
        }

        /// <summary>選んでいる版を比べる相手にする（そのあと選んだ版と比べる）。</summary>
        public void UseVersionAsBase()
        {
            if (!VersionsOpen || VersionBase == VersionPick) return;
            VersionBase = VersionPick;
            Notify();
        }

        /// <summary>
        /// 選んだ版の中身で、今の版の次の版を作る（<see cref="SavedInvention.BuildRestore"/>）。後の版と実験の記録は消さない。
        /// 手で値を変えたときと同じく、すぐには保存しない（保存していない変更の確認で守る）。
        /// </summary>
        public void RestoreVersion(int revision)
        {
            if (Current == null || Sm.State != LabState.Editing || _transitioning || RevisionBusy || PendingRevision != null) return;
            var res = Current.BuildRestore(revision, out string error);
            if (res == null) { ShowToast("この版に戻すことができません：" + error); return; }
            Commit(res, new RevisionProposal { Source = "manual", Summary = $"Rev.{revision} の中身に戻した" }, null);
            VersionsOpen = false;
            ShowToast($"Rev.{revision} の中身で Rev.{res.NewDna.Revision} を作りました");
        }

        // ================= 名前を変える（2026-12-09、D-97） =================
        /// <summary>名前を変える入力を開いているか（編集の画面に重ねる）。</summary>
        [NonSerialized] public bool RenameOpen;
        /// <summary>入力中の名前（声で入れたときもここに入る）。</summary>
        [NonSerialized] public string RenameDraft = "";
        /// <summary>名前に問題があるときの知らせ。</summary>
        [NonSerialized] public string RenameWarning;

        /// <summary>
        /// 編集の画面で、改良案を待っていないとき。改良案は名前を変える前の設計から作るので、承認すると古い名前に戻ってしまう。
        /// </summary>
        public bool CanRename => Current != null && Sm.State == LabState.Editing && !_transitioning && PendingRevision == null && !RevisionBusy;

        public void OpenRename()
        {
            if (!CanRename) return;
            RenameDraft = Current.Current.Name ?? "";
            RenameWarning = null;
            RenameOpen = true;
            Notify();
        }

        public void SetRenameDraft(string text)
        {
            RenameDraft = text ?? "";
            if (RenameWarning != null) { RenameWarning = null; Notify(); }
        }

        public void CancelRename()
        {
            if (!RenameOpen) return;
            if (VoiceTarget == "name") CancelVoice();
            RenameOpen = false; RenameWarning = null;
            Notify();
        }

        /// <summary>
        /// 「変える」：版の番号は上げず、前の版にも同じ名前を入れる（<see cref="SavedInvention.Rename"/>）。
        /// 保存は手で値を変えたときと同じ（保存するまで残らず、保存せずに離れようとすると確認が出る）。公開中のページは、公開を更新するまで変わらない。
        /// </summary>
        public void ApplyRename()
        {
            if (!RenameOpen || Current == null) return;
            var err = NameRules.Check(RenameDraft, out var name);
            if (err != null) { RenameWarning = err; Notify(); return; }
            if (VoiceTarget == "name") CancelVoice();
            RenameOpen = false; RenameWarning = null;
            if (name == Current.Current.Name) { Notify(); return; }
            Current.Rename(name);
            Debug.Log($"[ILAB] renamed {Current.Current.Id} chars={name.Length}");
            ShowToast("名前を変えました");
            Notify();
        }

        // ================= S04 実験設定 =================
        /// <summary>移動の実験の風速の初期値。改良前（安定度 46 点）が不合格、改良後が合格になる強さ。</summary>
        public const float FlightDefaultWind = 4f;

        // ---- 実験計画（6週目）：AI の提案と、発明の機能から決まる標準の計画から選び、値・環境モジュールを編集する ----
        /// <summary>S04 の候補（AI 案 → 標準の計画）。</summary>
        [NonSerialized] public List<PlanCandidate> PlanOptions = new List<PlanCandidate>();
        /// <summary>今の設計では使えなかった AI 案と理由。</summary>
        [NonSerialized] public List<string> PlanRejected = new List<string>();
        [NonSerialized] public int PlanIndex;
        /// <summary>組み立て式の実験で編集中の計画（既存の実験場の計画では null。条件は TestConfig にある）。</summary>
        [NonSerialized] public ExperimentPlan EditPlan;
        string _planKey;

        public PlanCandidate SelectedPlan => PlanIndex >= 0 && PlanIndex < PlanOptions.Count ? PlanOptions[PlanIndex] : null;
        /// <summary>既存の実験場（雨・障害物コース・飛行デッキ）の計画か。</summary>
        public bool PlanIsLegacy => SelectedPlan == null || SelectedPlan.Legacy;

        /// <summary>測れなくなった合格条件の知らせ（実験の画面と、実行を止めたときの表示）。</summary>
        public static string LostCriteriaText(List<string> lost) =>
            $"「{lost[0]}」が測れません。外した条件を戻してください";

        /// <summary>
        /// 実行する計画（モード・シード込み）。既存の実験場は TestConfig から作る。組み立て式は、今のモード・発明で測れない計測項目と合格条件を外す
        /// （外したものは removed へ）。
        /// </summary>
        public ExperimentPlan ActivePlan(List<string> removed = null)
        {
            if (Current == null) return null;
            if (PlanIsLegacy || EditPlan == null) return ExperimentPlan.FromConfig(TestConfig);
            return PlanEditor.Effective(EditPlan, TestConfig.Mode, TestConfig.Seed, Current.Current, removed);
        }

        /// <summary>
        /// S02 の機能対応表（要望ごとの検証の状態・使う機能・確かめる実験計画）。実験計画の候補は S04 と同じ作り方
        /// （この設計に付いてきた AI 案 → 標準の計画）。derived = AI の対応表がなく、機能から作った表。
        /// </summary>
        public List<FunctionRow> FunctionRows(InventionDna dna, out bool derived)
        {
            return FunctionMapView.Build(dna, PlanCandidates.Build(dna, AiPlansFor(dna)), out derived);
        }

        /// <summary>
        /// S05 の「要望の検証状況」：要望ごとに、表示中の実験（plan）で機能が動いたか・別の候補で確かめるか・検証できないか。
        /// </summary>
        public List<FunctionRow> RequestRows(InventionDna dna, ExperimentPlan plan, out bool derived)
        {
            return FunctionMapView.ForResult(dna, PlanCandidates.Build(dna, AiPlansFor(dna)), plan, out derived);
        }

        /// <summary>画面の作り直しの判定用。</summary>
        public string PlanSignature => $"{PlanIndex}/{PlanOptions.Count}/{(EditPlan != null ? PlanCandidates.ConditionKey(EditPlan) : "")}";

        public void GoToTestSetup()
        {
            if (Current == null) return;
            EnsurePlanOptions();
            if (PlanOptions.Count == 0) { ShowToast("この発明を測れる実験がまだありません"); return; }
            if (DeviceRunning) ToggleDevice();
            CoefficientPage = -1;
            Sm.Transition(LabState.ConfiguringTest);
        }

        /// <summary>
        /// 発明・版が変わったときだけ候補を作り直す（同じ発明に戻ったときは選択と編集を残す）。
        /// 版が変わっても同じ候補があれば選択を引き継ぎ、編集中の計画が今の設計でも通るならそのまま使う。
        /// </summary>
        void EnsurePlanOptions()
        {
            var dna = Current.Current;
            var ai = AiPlansFor(dna);
            string key = $"{dna.Id}#{dna.Revision}#{ai.Count}";
            if (key == _planKey && PlanOptions.Count > 0) return;
            bool sameInvention = _planKey != null && _planKey.StartsWith(dna.Id + "#", StringComparison.Ordinal);
            _planKey = key;
            var prev = sameInvention ? SelectedPlan : null;
            var prevEdit = EditPlan;
            PlanRejected = new List<string>();
            PlanOptions = PlanCandidates.Build(dna, ai, PlanRejected);
            if (PlanOptions.Count == 0) { EditPlan = null; return; }
            int keep = prev == null ? -1 : PlanOptions.FindIndex(c => c.Title == prev.Title && c.FromAi == prev.FromAi && PlanCandidates.SameShape(c.Plan, prev.Plan));
            if (keep < 0) { SelectPlan(0, notify: false); return; }
            PlanIndex = keep;
            if (PlanOptions[keep].Legacy) { EditPlan = null; return; }
            var errors = new List<string>();
            if (prevEdit != null) ExperimentPlanJson.Validate(PlanEditor.Effective(prevEdit, TestConfig.Mode, TestConfig.Seed, dna), dna, errors);
            // 設計を変えて測れなくなった合格条件がある計画は引き継がない（選んだ候補の計画に戻す）
            if (prevEdit != null && errors.Count == 0 && PlanEditor.LostCriteria(prevEdit, dna).Count > 0) errors.Add("lost");
            EditPlan = prevEdit != null && errors.Count == 0 ? prevEdit : PlanEditor.Clone(PlanOptions[keep].Plan);
        }

        public void SelectPlan(int index) => SelectPlan(index, notify: true);

        void SelectPlan(int index, bool notify)
        {
            if (index < 0 || index >= PlanOptions.Count) return;
            if (Sm.State != LabState.ConfiguringTest && notify) return;
            var c = PlanOptions[index];
            PlanIndex = index;
            CoefficientPage = -1;
            if (c.Legacy)
            {
                EditPlan = null;
                SetLegacyEnvironment(PlanCandidates.LegacyEnvironment(c.Plan));
                if (c.FromAi)
                {
                    // AI 案の条件を設定へ（モード・シードは利用者の選択を残す）
                    var cfg = c.Plan.ToConfig();
                    TestConfig.RainIntensity = cfg.RainIntensity; TestConfig.WindSpeed = cfg.WindSpeed; TestConfig.WindDirectionDeg = cfg.WindDirectionDeg;
                    TestConfig.ObstacleCount = cfg.ObstacleCount; TestConfig.PayloadKg = cfg.PayloadKg; TestConfig.TargetDistance = cfg.TargetDistance;
                    TestConfig.DurationSec = cfg.DurationSec;
                }
            }
            else EditPlan = PlanEditor.Clone(c.Plan);
            if (notify) Notify();
        }

        /// <summary>実験場が変わったら風を初期値に戻す。移動（FlightDeck）は横風（0°・4 m/s）、ほかは設定の初期値（90°・3 m/s）。</summary>
        void SetLegacyEnvironment(string env)
        {
            if (env != TestConfig.Environment)
            {
                var defaults = new RainExperimentConfig();
                if (env == LabEnvironments.FlightDeck) { TestConfig.WindDirectionDeg = 0f; TestConfig.WindSpeed = FlightDefaultWind; }
                else if (TestConfig.Environment == LabEnvironments.FlightDeck) { TestConfig.WindDirectionDeg = defaults.WindDirectionDeg; TestConfig.WindSpeed = defaults.WindSpeed; }
            }
            TestConfig.Environment = env;
        }

        /// <summary>計画の値を1段階変える。既存の実験場は従来の設定（StepCondition）と同じ幅で変える。</summary>
        public void StepPlanParam(string module, string key, int dir)
        {
            if (Sm.State != LabState.ConfiguringTest) return;
            if (PlanIsLegacy)
            {
                string legacy = module == "rain" ? "rain" : module == "wind" ? (key == "directionDeg" ? "dir" : TestConfig.Environment == LabEnvironments.FlightDeck ? "flightwind" : "wind")
                    : module == "obstacles" ? "obstacles" : module == "payload" ? "payload" : module == "target" ? "distance" : null;
                if (legacy != null) StepCondition(legacy, dir);
                return;
            }
            if (PlanEditor.StepParam(EditPlan, module, key, dir)) Notify();
        }

        /// <summary>動きの手順の実験の期待の値を1段階変える（key は value・atLeast・minRatio）。</summary>
        public void StepExpect(string key, int dir)
        {
            if (Sm.State != LabState.ConfiguringTest || PlanIsLegacy) return;
            // 時間の割合は、選んだ計画の元の値より下げない
            var original = PlanIndex >= 0 && PlanIndex < PlanOptions.Count ? PlanOptions[PlanIndex].Plan : null;
            float floor = (original?.Expect ?? ProgramExpectation.FromProgram(Current?.Current))?.MinRatio ?? 0.05f;
            if (PlanEditor.StepExpect(EditPlan, Current?.Current, key, dir, floor)) Notify();
        }

        public void AddPlanModule(string module)
        {
            if (Sm.State != LabState.ConfiguringTest || PlanIsLegacy || EditPlan == null) return;
            if (PlanEditor.AddModule(EditPlan, module, Current.Current)) ShowToast("条件を追加しました：" + ExperimentCatalog.Module(module)?.LabelJa);
        }

        public void RemovePlanModule(string module)
        {
            if (Sm.State != LabState.ConfiguringTest || PlanIsLegacy || EditPlan == null) return;
            if (PlanEditor.RemoveModule(EditPlan, module)) ShowToast("条件を外しました：" + ExperimentCatalog.Module(module)?.LabelJa);
        }

        /// <summary>選んだ候補の初期値に戻す。</summary>
        public void ResetPlan()
        {
            if (Sm.State != LabState.ConfiguringTest || PlanIsLegacy || SelectedPlan == null) return;
            EditPlan = PlanEditor.Clone(SelectedPlan.Plan);
            ShowToast("候補の初期値に戻しました");
        }


        public void StepCondition(string key, int dir)
        {
            switch (key)
            {
                case "rain": TestConfig.RainIntensity = Mathf.Clamp(TestConfig.RainIntensity + 5f * dir, RainExperimentConfig.MinIntensity, RainExperimentConfig.MaxIntensity); break;
                case "wind": TestConfig.WindSpeed = Mathf.Clamp(TestConfig.WindSpeed + 1f * dir, 0f, RainExperimentConfig.MaxWind); break;
                case "dir": TestConfig.WindDirectionDeg = Mathf.Repeat(TestConfig.WindDirectionDeg + 45f * dir, 360f); break;
                case "flightwind": TestConfig.WindSpeed = Mathf.Clamp(TestConfig.WindSpeed + 1f * dir, 0f, RainExperimentConfig.MaxFlightWind); break;
                case "obstacles": TestConfig.ObstacleCount = Mathf.Clamp(TestConfig.ObstacleCount + dir, 0, RainExperimentConfig.MaxObstacles); break;
                case "payload": TestConfig.PayloadKg = Mathf.Clamp(TestConfig.PayloadKg + 5f * dir, 0f, RainExperimentConfig.MaxPayload); break;
                case "distance": TestConfig.TargetDistance = Mathf.Clamp(TestConfig.TargetDistance + 1f * dir, RainExperimentConfig.MinTargetDistance, RainExperimentConfig.MaxTargetDistance); break;
            }
            Notify();
        }

        public const int CoefficientsPerPage = 6;
        public int CoefficientPageCount => RealityModel.Default == null ? 0 : (RealityModel.Default.Coefficients.Count + CoefficientsPerPage - 1) / CoefficientsPerPage;
        public void ShowCoefficients() { if (RealityModel.Default == null) { ShowToast(RealityModel.DefaultError); return; } CoefficientPage = 0; Notify(); }
        public void StepCoefficientPage(int dir) { if (CoefficientPage < 0) return; CoefficientPage = Mathf.Clamp(CoefficientPage + dir, 0, Mathf.Max(0, CoefficientPageCount - 1)); Notify(); }
        public void HideCoefficients() { CoefficientPage = -1; Notify(); }

        public void NewSeed() { TestConfig.Seed = UnityEngine.Random.Range(1, 99999); Notify(); }

        public void BackToEditing()
        {
            // 実験場へ移る暗転の途中に戻ると、実験場で編集の画面になり、実験も始まらない（138）
            if (_transitioning) return;
            if (Sm.State == LabState.ConfiguringTest || Sm.State == LabState.ReviewingResult)
            {
                if (InRainLab) { ResetDeviceInRainLab(); StartCoroutine(MoveArea(toRainLab: false, then: () => Sm.Transition(LabState.Editing))); }
                else Sm.Transition(LabState.Editing);
            }
        }

        // ================= S05 実験実行・結果 =================
        /// <summary>実験場との移動（フェード・ゲート）の最中か。この間は実験開始などを受け付けない。</summary>
        public bool Transitioning => _transitioning;

        public void StartExperiment()
        {
            if (_transitioning || Current == null) { Debug.Log($"[ILAB] start ignored transitioning={_transitioning} current={Current != null}"); return; }
            if (Sm.State == LabState.ReviewingResult) Sm.Transition(LabState.ConfiguringTest);
            if (Sm.State != LabState.ConfiguringTest) return;
            CoefficientPage = -1;
            var snapshot = TestConfig.Clamped(); // 設定スナップショット
            var dna = Current.Current;
            ExperimentPlan custom = null;
            if (!PlanIsLegacy)
            {
                custom = ActivePlan();
                var errors = new List<string>();
                ExperimentPlanJson.Validate(custom, dna, errors);
                if (errors.Count > 0) { ShowToast("この実験計画は実行できません：" + errors[0]); return; }
                // 条件を外して測れなくなった合格条件があれば、残りの基準だけで合否を決めない（2026-12-09）
                var lost = PlanEditor.LostCriteria(EditPlan, dna);
                if (lost.Count > 0) { ShowToast(LostCriteriaText(lost)); return; }
                string key = PlanCandidates.ConditionKey(custom);
                BaselineResult = Current.Experiments.LastOrDefault(e => e.IsScenarioLab && e.Revision != dna.Revision && Current.InLineage(e.Revision) && e.Plan != null
                    && e.Plan.Mode == custom.Mode && PlanCandidates.ConditionKey(e.Plan) == key);
            }
            else BaselineResult = FindComparable(snapshot, dna.Revision, sameRevision: false);
            if (!InRainLab) StartCoroutine(MoveArea(toRainLab: true, then: () => BeginRun(dna, snapshot, custom)));
            else BeginRun(dna, snapshot, custom);
        }

        /// <summary>実行中の組み立て式の実験の計画（既存の実験場なら null）。画面は状態が変わった時点でこれを見る（再生の開始より先に作り直されるため）。</summary>
        [NonSerialized] public ExperimentPlan RunningPlan;

        void BeginRun(InventionDna dna, RainExperimentConfig cfg, ExperimentPlan custom = null)
        {
            RunningPlan = custom;
            if (!Sm.Transition(LabState.RunningTest)) return;
            string expId = "exp-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            if (custom != null)
            {
                // 組み立て式の実験：計算は開始時に一括で行い、実験場では記録した動きを再生する
                CourseRun run;
                try { run = ScenarioRunner.RunPlan(dna, custom, expId, LabClock.NowIso()); }
                catch (ArgumentException e)
                {
                    Debug.LogWarning("[ILAB] plan run failed: " + e.Message);
                    Sm.Transition(LabState.Cancelled); Sm.Transition(LabState.ConfiguringTest);
                    ShowToast("実験を実行できませんでした：" + e.Message);
                    return;
                }
                LastResult = null;
                Course.Begin(run, View, dna.Mount);
                Fx.StartPulse(RainLab.transform.position, Assets != null ? Assets.Canopy : null);
                Debug.Log($"[ILAB] plan run scenario={custom.Scenario} modules={string.Join(",", custom.Modules.Select(m => m.Type))} mode={custom.Mode} seed={custom.Seed} frames={run.Frames.Count} passed={run.Result.Passed} metrics={string.Join(",", run.Result.Metrics.Select(m => m.Key + "=" + m.Display))}");
                Notify();
                return;
            }
            // 既存の実験場も「実験計画」として扱う（画面の設定 → 計画 → 実行）
            var plan = ExperimentPlan.FromConfig(cfg);
            Debug.Log($"[ILAB] experiment plan scenario={plan.Scenario} modules={string.Join(",", plan.Modules.Select(m => m.Type))} mode={plan.Mode} seed={plan.Seed}");
            if (plan.Scenario != ExperimentCatalog.Stand)
            {
                LastResult = null;
                CourseRun run;
                try { run = CourseSimulator.Run(dna, cfg, expId, LabClock.NowIso()); }
                catch (ArgumentException e)
                {
                    // 実行できない組み合わせ：実験中のまま止まらないよう、設定の画面へ戻す
                    Debug.LogWarning("[ILAB] course run failed: " + e.Message);
                    Sm.Transition(LabState.Cancelled); Sm.Transition(LabState.ConfiguringTest);
                    ShowToast("実験を実行できませんでした：" + e.Message);
                    return;
                }
                Course.Begin(run, View, dna.Mount);
                Fx.StartPulse(RainLab.transform.position, Assets != null ? Assets.Canopy : null);
                Debug.Log($"[ILAB] course run env={cfg.Environment} mode={cfg.Mode} frames={run.Frames.Count} dur={run.Duration:F1}s passed={run.Result.Passed}");
                Notify();
                return;
            }
            var sim = new RainSimulator(dna, plan.ToConfig(), expId, LabClock.NowIso());
            // 発明品を判定用マネキンの頭上へ（風で流された位置と、風上への寄せを足す）
            View.SetActive(false);
            var follow = View.Get<FollowHeadBehavior>();
            View.ExtraOffset = new Vector3(sim.Device.Center.x, 0, sim.Device.Center.y); // 風で流された分と、風上への寄せ
            if (follow != null) { follow.Target = RainLab.MannequinHeadTop; follow.TargetHeadTop = 0f; }
            // 浮かぶ形は頭上の高さに浮かせて流された分と寄せた分を足す。頭に付ける形は本体を頭に載せ、寄せた分は傾きで見せる
            View.transform.position = RainLab.MannequinHeadTop.position + Vector3.up * (follow != null ? follow.RootAboveHead : dna.GetParameter("follow_head", "heightOffset", 0.35f)) + (follow != null && follow.Worn ? Vector3.zero : View.ExtraOffset);
            if (follow != null && follow.Worn) View.transform.rotation = follow.Lean * View.transform.rotation;
            View.SetActive(true);
            // 実験に出る人：両手がふさがった状態（左手でスマホ、右手に紙袋）で雨の中に立つ。顔とスマホが見えるよう、あなたの方へ少し斜めに向く
            RainLab.PoseHuman(LabHuman.Act.HandsBusy, 160f, headSteady: follow != null && follow.Worn);
            LastResult = null;
            RainLab.Begin(sim, cfg);
            Fx.StartPulse(RainLab.transform.position, Assets != null ? Assets.Canopy : null);
            Notify();
        }

        public void StopExperiment()
        {
            if (Sm.State != LabState.RunningTest) return;
            RainLab.Abort();
            if (Course != null) Course.Abort();
            ResetDeviceInRainLab();
            Sm.Transition(LabState.Cancelled);
            Sm.Transition(LabState.ConfiguringTest);
            ShowToast("記録せずに実験を停止しました");
        }

        void OnExperimentCompleted(RainExperimentResult r)
        {
            if (Sm.State != LabState.RunningTest) return;
            LastResult = r;
            Current.Experiments.Add(r);
            try { SaveCurrent(); }
            catch (Exception e) { Debug.LogWarning("[ImpossibleLab] auto save failed: " + e.Message); ShowToast("実験記録の自動保存に失敗しました"); }
            Sm.Transition(LabState.ReviewingResult);
        }

        /// <summary>重さと電力を入れた計算の記録か（前の版で残っている空想の条件の記録は除く）。</summary>
        public static bool IsRealityResult(RainExperimentResult e) => e != null && e.IsReality;

        RainExperimentResult FindComparable(RainExperimentConfig cfg, int revision, bool sameRevision) =>
            Current.Experiments.LastOrDefault(e => cfg.SameConditions(e.Config) && (sameRevision ? e.Revision == revision : e.Revision != revision && Current.InLineage(e.Revision)));


        /// <summary>
        /// 結果の画面のボタンを受け付けるか（2026-12-09、SERVICE_READINESS 138）。研究室へ戻る暗転の途中は、画面はまだ結果のままでも受け付けない
        /// （「この案で再実験」を押すと、改良だけして実験が始まらなかった。「編集して改良する」を 2 回押すと、移動が 2 回走った）。
        /// </summary>
        public bool ResultButtonsOpen => Sm.State == LabState.ReviewingResult && !_transitioning;

        public void RerunSameConditions() { if (ResultButtonsOpen) StartExperiment(); }

        public void ImproveAndRetest()
        {
            if (!ResultButtonsOpen) return;
            ResetDeviceInRainLab();
            StartCoroutine(MoveArea(toRainLab: false, then: () => Sm.Transition(LabState.Editing)));
        }

        /// <summary>結果の画面の改善案を押したとき：編集の画面に戻り、その依頼文を AI への改良の欄に入れる。</summary>
        public void ImproveWithRequest(string request)
        {
            if (!ResultButtonsOpen) return;
            ResetDeviceInRainLab();
            StartCoroutine(MoveArea(toRainLab: false, then: () => { Sm.Transition(LabState.Editing); PickRevision(request ?? ""); }));
        }

        /// <summary>結果の画面から、実験の条件を変える画面へ（いったん研究室に戻ってから）。</summary>
        public void ChangeConditions()
        {
            if (!ResultButtonsOpen) return;
            ResetDeviceInRainLab();
            StartCoroutine(MoveArea(toRainLab: false, then: () => { Sm.Transition(LabState.Editing); GoToTestSetup(); }));
        }

        void ResetDeviceInRainLab()
        {
            if (Course != null) Course.Cleanup();
            if (View == null) return;
            View.SetActive(false);
            View.ExtraOffset = Vector3.zero;
            var follow = View.Get<FollowHeadBehavior>();
            if (follow != null) follow.Target = null;
        }

        /// <summary>実験からの改善案（実測値に基づく単純な規則。AIではない）。</summary>
        // ---------------- 失敗したときの改良の案（D-53） ----------------
        static readonly List<FixSuggestion> NoFixes = new List<FixSuggestion>();
        /// <summary>案の計算に、1 フレームで使う時間（秒）。</summary>
        const double FixFrameSec = 0.005;
        FixSearch _fix;
        Coroutine _fixCo;
        int _fixRev = -1;

        /// <summary>結果に合わせた改良の案（計算し直して合格すると確かめた案。結果と版が同じあいだは覚えておく）。</summary>
        public List<FixSuggestion> FixesFor(RainExperimentResult r) => FixesFor(r, out _, out _);

        /// <summary>
        /// 結果に合わせた改良の案。初めて聞かれたときに計算を始め、画面が止まらないよう少しずつ進める（2026-12-27、D-120）。
        /// 計算中は busy。合格に届く案が無ければ limit に、届かない理由と別の仕組みが入る。終わったら画面を作り直す。
        /// </summary>
        public List<FixSuggestion> FixesFor(RainExperimentResult r, out bool busy, out FixLimit limit)
        {
            busy = false; limit = null;
            var dna = Current?.Current;
            if (r == null || dna == null || r.Revision != dna.Revision) return NoFixes;
            if (_fix == null || !ReferenceEquals(r, _fix.Shown) || _fixRev != dna.Revision)
            {
                if (_fixCo != null) StopCoroutine(_fixCo);
                _fixRev = dna.Revision;
                _fix = new FixSearch(dna, r, guards: Current.Experiments.Where(IsRealityResult));
                _fixCo = _fix.Done ? null : StartCoroutine(RunFix(_fix));
            }
            busy = !_fix.Done;
            limit = _fix.Done ? _fix.Limit : null;
            return _fix.Done ? _fix.Found : NoFixes;
        }

        IEnumerator RunFix(FixSearch search)
        {
            float started = Time.realtimeSinceStartup;
            while (!search.Done)
            {
                yield return null;
                if (!ReferenceEquals(search, _fix)) yield break;
                if (Sm.State != LabState.ReviewingResult) continue; // 画面を離れているあいだは進めない
                double until = Time.realtimeSinceStartupAsDouble + FixFrameSec;
                try { do search.Step(); while (!search.Done && Time.realtimeSinceStartupAsDouble < until); }
                catch (Exception e) { Debug.LogWarning("[ILAB] fix suggestions failed: " + e.Message); search.Cancel(); }
            }
            _fixCo = null;
            Debug.Log($"[ILAB] fix search {search.Found.Count} found, runs={search.Runs}, limit={search.Limit?.Metric}, {(Time.realtimeSinceStartup - started):0.0}s");
            if (Sm.State == LabState.ReviewingResult) Notify();
        }

        /// <summary>この仕組みでは合格に届かないとき：今の発明を保存してから、別の仕組みの依頼の文を入れて指示の画面へ戻る。設計を頼むのは利用者（料金がかかるため）。</summary>
        public void DesignAnotherWay(string request)
        {
            if (!ResultButtonsOpen) return;
            try { SaveCurrent(); }
            catch (Exception e)
            {
                Debug.LogWarning("[ImpossibleLab] save failed: " + e.Message);
                ShowToast("保存に失敗しました。ストレージの空き容量を確認してください");
                return;
            }
            string name = Current.Current.Name;
            ResetDeviceInRainLab();
            StartCoroutine(MoveArea(toRainLab: false, then: () =>
            {
                Sm.Transition(LabState.Editing);
                NewInventionNow();
                SetRequestText(request);
                ShowToast($"{name}を保存しました");
            }));
        }

        // ---------------- 偶然で決まる所を変えた計算し直し（2026-12-03） ----------------
        SeedSweep.SeedSweepRun _sweep;
        Coroutine _sweepCo;

        /// <summary>
        /// 画面の作り直しの判定に使う（計算し直しが終わったら描き直す）。実験の ID も入れる：入れないと、前の実験の「済み」のまま
        /// 次の実験の計算し直しが終わっても印が変わらず、画面が「計算し直しています」のまま残る。
        /// </summary>
        public string SweepSignature => (_fix == null ? "" : (_fix.Shown?.ExperimentId ?? "") + (_fix.Done ? ":fdone" : ":fbusy")) +
            (_sweep == null ? "" : (_sweep.Shown?.ExperimentId ?? "") + (_sweep.Done ? ":done" : ":busy") + (_coef == null || _coef.Done ? ":cdone" : ":cbusy"));

        // 係数の幅で計算し直した 3 段の合否（2026-12-07。SERVICE_READINESS 47）。偶然の計算し直しのあとに、同じく 1 フレームに 1 回ずつ計算する
        CoefficientRange.Run _coef;

        /// <summary>結果の実験を、係数の幅（悲観の値）で計算し直した合否。まだ計算中なら busy。SweepFor と同じときに始まる。</summary>
        public CoefficientRangeResult CoefRangeFor(RainExperimentResult r, out bool busy)
        {
            busy = false;
            // 保存してある計算し直しの結果（2026-12-07）。計算中の同じ実験が無ければ、それを使う
            if ((_coef == null || !SameExperiment(_coef.Shown, r)) && r != null && r.Rechecked) return r.CoefRange;
            if (_coef == null || r == null || !SameExperiment(_coef.Shown, r)) return null;
            busy = !_coef.Done;
            return _coef.Result;
        }

        /// <summary>
        /// 結果の実験を、乱数（雨粒の位置・障害物の置き方・風の揺れ）だけ変えて計算し直した結果。まだ計算中なら busy。
        /// 初めて聞かれたときに計算を始め、Quest で画面が止まらないよう 1 フレームに 1 回ずつ計算する。終わったら画面を作り直す。
        /// </summary>
        public SeedSweepResult SweepFor(RainExperimentResult r, out bool busy)
        {
            busy = false;
            // 前に計算して保存した結果があれば、計算し直さない（2026-12-07。保存と公開に載せる。SERVICE_READINESS 109）
            if (r != null && r.Rechecked && (_sweep == null || !SameExperiment(_sweep.Shown, r))) return r.Sweep;
            var dna = Current?.Current;
            if (r == null || dna == null || r.Revision != dna.Revision) return null;
            // 同じ実験（記録の ID と版が同じ）なら、読み直した写しでも計算し直さない
            if (_sweep == null || !SameExperiment(_sweep.Shown, r))
            {
                if (_sweepCo != null) StopCoroutine(_sweepCo);
                _sweep = SeedSweep.Start(dna, r);
                _coef = CoefficientRange.Start(dna, r);
                _sweepCo = _sweep.Done && _coef.Done ? null : StartCoroutine(RunSweep(_sweep));
                if (_sweepCo == null) KeepRecheck(_sweep, _coef); // 乱数でも係数でも変わらない実験は、すぐに済む
                Debug.Log($"[ILAB] seed sweep start {r.ExperimentId} rev={r.Revision} state={Sm.State} done={_sweep.Done}");
            }
            busy = !_sweep.Done;
            return _sweep.Result;
        }

        static bool SameExperiment(RainExperimentResult a, RainExperimentResult b) =>
            ReferenceEquals(a, b) || (a != null && b != null && !string.IsNullOrEmpty(a.ExperimentId) && a.ExperimentId == b.ExperimentId && a.Revision == b.Revision);

        IEnumerator RunSweep(SeedSweep.SeedSweepRun run)
        {
            float started = Time.realtimeSinceStartup;
            while (!run.Done)
            {
                yield return null;
                if (!ReferenceEquals(run, _sweep)) yield break;
                if (_fix != null && !_fix.Done && Sm.State == LabState.ReviewingResult) continue; // 改良の案を先に計算する
                try { run.Step(); }
                catch (Exception e) { Debug.LogWarning("[ILAB] seed sweep failed: " + e.Message); yield break; }
            }
            if (run.Result != null)
                Debug.Log($"[ILAB] seed sweep {run.Result.Passed}/{run.Result.Runs} passed, {run.Result.MetricLabel} {run.Result.Min:0.###}..{run.Result.Max:0.###}, {(Time.realtimeSinceStartup - started):0.0}s");
            if (Sm.State == LabState.ReviewingResult) Notify();
            // 続けて、係数の幅で計算し直す
            var coef = _coef;
            started = Time.realtimeSinceStartup;
            while (coef != null && !coef.Done)
            {
                yield return null;
                if (!ReferenceEquals(run, _sweep) || !ReferenceEquals(coef, _coef)) yield break;
                try { coef.Step(); }
                catch (Exception e) { Debug.LogWarning("[ILAB] coefficient range failed: " + e.Message); yield break; }
            }
            _sweepCo = null;
            if (coef != null && coef.Done) KeepRecheck(run, coef);
            if (coef?.Result != null)
                Debug.Log($"[ILAB] coefficient range {coef.Result.Level} varied={coef.Result.Varied} top={coef.Result.TopCoefficient} failed={coef.Result.FailedCriterion} value={coef.Result.PessimisticValue}, {(Time.realtimeSinceStartup - started):0.0}s");
            if (Sm.State == LabState.ReviewingResult) Notify();
        }

        /// <summary>
        /// 計算し直した偶然の幅と係数の幅を、実験の記録に入れて保存する（2026-12-07。SERVICE_READINESS 109・47）。
        /// 結果の画面の記録が読み直した写しでも、保存している記録（同じ ID と版）に入れる。合否そのものは変えない。
        /// </summary>
        void KeepRecheck(SeedSweep.SeedSweepRun run, CoefficientRange.Run coef)
        {
            var shown = run.Shown;
            if (shown == null || Current == null) return;
            void Put(RainExperimentResult x) { x.Sweep = run.Result; x.CoefRange = coef.Result; x.Rechecked = true; }
            Put(shown);
            var stored = Current.Experiments.Find(e => SameExperiment(e, shown));
            if (stored == null) return;
            if (!ReferenceEquals(stored, shown)) Put(stored);
            try { SaveCurrent(); }
            catch (Exception e) { Debug.LogWarning("[ILAB] saving the recheck failed: " + e.Message); }
        }

        /// <summary>改良の案を新しい版にして、同じ条件でもう一度実験する。</summary>
        public void ApplyFixAndRetest(int index)
        {
            if (!ResultButtonsOpen) return;
            var list = FixesFor(LastResult, out _, out _);
            if (index < 0 || index >= list.Count) return;
            var fix = list[index];
            var res = RevisionEngine.Apply(Current.Current, fix.Proposal);
            if (!res.Success) { ShowToast("改良できません：" + string.Join(" / ", res.Errors.Take(1))); return; }
            Commit(res, fix.Proposal, fix.Title);
            ShowToast($"Rev.{res.NewDna.Revision} に改良しました：{fix.Title}");
            StartExperiment();
        }

        public List<string> ImprovementHints(RainExperimentResult r)
        {
            var hints = new List<string>();
            if (r == null) return hints;
            if (!r.IsRain) return CourseSimulator.Hints(r, Current?.Current);
            int total = Mathf.Max(1, r.DeviceHits);
            // 浮かぶ形は、覆いを広げたり側面を足したりすると重くなって風で流され、かえって濡れる。形ごとに効く依頼だけを出す
            if (r.DriftM > 0.05f) hints.Add($"風で {r.DriftM:0.00} m 流されています →「風に流されないようにして」");
            if (r.HeadHits > total * 0.3f) hints.Add("頭に雨が当たっています →「もう少し低くして」");
            float lead = Current?.Current != null ? Current.Current.GetParameter("follow_head", "windLead", 0f) : 1f;
            // 横からの雨には、覆いを雨の傾きの分だけ風上へ寄せるのが効く（大きくする・側面を足すと重くなって流される）
            if (r.LowerHits + r.UpperHits > total * 0.5f && r.Config.WindSpeed > 1f && lead < 0.99f) hints.Insert(0, "横からの雨が多い →「風上に寄せて」");
            // 頭に付ける形は風で流されないので、覆いを広げると効く（浮かぶ形は重くなって流される）
            var dnaNow = Current?.Current;
            var radiusInfo = LabCatalog.Behavior("rain_shield")?.Param("radius");
            if (dnaNow != null && HeadForm.Worn(dnaNow) && radiusInfo?.RealityMax != null && dnaNow.GetParameter("rain_shield", "radius", 0f) < radiusInfo.RealityMax.Value - 0.01f && !r.Success)
                hints.Add("覆いが小さめです →「防ぐ範囲を広げて」");
            if (r.Limits.Count > 0) hints.Add("重さや電力の制約で、性能が下がっています");
            if (hints.Count == 0) hints.Add("風や雨を強くして試せます");
            return hints;
        }

        // ================= S06 保存・ギャラリー =================
        public void Save()
        {
            if (Current == null || _transitioning) return;
            if (Sm.State != LabState.Editing && Sm.State != LabState.ReviewingResult) return;
            // 承認待ちの改良案があるまま保存すると、改良が反映されていないことに気づきにくい（実機で発生）
            if (PendingRevision != null)
            {
                ShowToast("未適用の改良案があります。先に、使うかやめるかを選んでください");
                Notify();
                return;
            }
            try
            {
                SaveCurrent();
                // 実験場の流れや頭の上へのずれを残したまま研究室へ戻らない（139）
                if (InRainLab) { ResetDeviceInRainLab(); StartCoroutine(MoveArea(false, () => Sm.Transition(LabState.Saved))); }
                else Sm.Transition(LabState.Saved);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ImpossibleLab] save failed: " + e.Message);
                ShowToast("保存に失敗しました。ストレージの空き容量を確認してください");
            }
        }

        public void OpenGallery()
        {
            if (Sm.Busy) return;
            if (DeviceRunning) ToggleDevice();
            if (Sm.State == LabState.Editing || Sm.State == LabState.Saved || Sm.State == LabState.Drafting || Sm.State == LabState.Idle || Sm.State == LabState.Error)
            {
                GalleryOpenCount++; // 画面はこの値が変わったら1ページ目を出す
                GalleryTrash = false;
                RefreshGallery();
                Sm.Transition(LabState.Gallery);
            }
        }

        public void RefreshGallery()
        {
            var skipped = new List<string>();
            try
            {
                GalleryEntries = Repo.List(skipped);
                // 検証を通らない記録は出さずに理由を知らせる（AT-14：アプリは止めない）
                if (skipped.Count > 0) ShowToast($"読み込めない記録 {skipped.Count} 件は一覧に出していません：" + skipped[0]);
            }
            catch (Exception e) { GalleryEntries = new List<GalleryEntry>(); ShowToast("保存した発明の一覧を読み込めません：" + e.Message); }
            Notify();
        }

        public void LoadFromGallery(string id)
        {
            if (GuardLeave("別の発明を開く", () => LoadFromGalleryNow(id))) return;
            LoadFromGalleryNow(id);
        }

        void LoadFromGalleryNow(string id)
        {
            var inv = Repo.Load(id, out var err);
            if (inv == null) { ShowToast("読み込めません：" + err); return; }
            // 前に保存した設計にも、床に当たる部品を持ち上げる補正を当てる（次に保存したときに残る）
            int lifted = LayoutFixer.LiftAboveFloor(inv.Current);
            Current = inv;
            _savedSig = lifted > 0 ? null : SigOf(inv);
            _planKey = null;
            LastResult = inv.Experiments.LastOrDefault(IsRealityResult);
            BaselineResult = null;
            DropRevision();
            ClearView();
            DisplayYaw = 0f;
            var r = _builder.Build(inv.Current, DisplayPoint);
            View = r.View;
            if (View != null) SetupGrab(View);
            SetHologram(false, null);
            Sm.Transition(LabState.Editing);
            ShowToast($"{inv.Current.Name} Rev.{inv.Current.Revision} を読み込みました" + (lifted > 0 ? $"。床に当たる部品 {lifted} 個を持ち上げました" : ""));
        }

        public void Duplicate(string id)
        {
            var inv = Repo.Load(id, out var err);
            if (inv == null) { ShowToast("複製できません：" + err); return; }
            var copy = inv.Current.Clone();
            copy.Id = Repo.NewCopyId(inv.Current.Id, UsedForPublication);
            copy.Name = (inv.Current.Name.Length > 34 ? inv.Current.Name.Substring(0, 34) : inv.Current.Name) + " の複製";
            Repo.Save(new SavedInvention { Current = copy, RequestText = inv.RequestText, DesignSource = inv.DesignSource, AiPlans = inv.AiPlans });
            RefreshGallery();
            ShowToast("複製しました");
        }

        // ---- 保存していない変更 ----
        string _savedSig;
        static string SigOf(SavedInvention inv) =>
            inv == null ? null : DnaJson.ToJObject(inv.Current).ToString(Newtonsoft.Json.Formatting.None) + "|" + inv.Experiments.Count + "|" + inv.RevisionNotes.Count;
        /// <summary>今の発明に、保存していない変更があるか（作ったばかりで一度も保存していない発明を含む）。</summary>
        public bool HasUnsavedChanges => Current != null && SigOf(Current) != _savedSig;

        /// <summary>今の発明を保存する（画面は動かさない）。</summary>
        void SaveCurrent()
        {
            Repo.Save(Current);
            LastSavedPath = Repo.DirectoryPath;
            _savedSig = SigOf(Current);
        }

        /// <summary>保存していない変更があるときの確認（「新しい発明を始める」など、何をしようとしたか）。null なら出していない。</summary>
        [NonSerialized] public string LeavePrompt;
        Action _leaveThen;

        /// <summary>保存していない変更があれば確認を出して true を返す（then は選んだあとに実行する）。</summary>
        bool GuardLeave(string what, Action then)
        {
            if (!HasUnsavedChanges) return false;
            LeavePrompt = what; _leaveThen = then;
            Notify();
            return true;
        }

        /// <summary>確認：保存してから進む。</summary>
        public void LeaveSaveAndGo()
        {
            var then = _leaveThen;
            if (then == null) return;
            try { SaveCurrent(); }
            catch (Exception e)
            {
                Debug.LogWarning("[ImpossibleLab] save failed: " + e.Message);
                ShowToast("保存に失敗しました。ストレージの空き容量を確認してください");
                return;
            }
            LeavePrompt = null; _leaveThen = null;
            then();
        }

        /// <summary>確認：保存せずに進む（今の変更は消える）。</summary>
        public void LeaveDiscardAndGo()
        {
            var then = _leaveThen;
            if (then == null) return;
            LeavePrompt = null; _leaveThen = null;
            then();
        }

        /// <summary>確認：やめる（今の発明のまま）。</summary>
        public void LeaveCancel() { LeavePrompt = null; _leaveThen = null; Notify(); }

        // ---- 取り返しのつかない操作の確認（作り直すなど） ----
        [NonSerialized] public string ConfirmTitle, ConfirmBody, ConfirmOk;
        Action _confirmThen;
        public void AskConfirm(string title, string body, string okLabel, Action then)
        {
            ConfirmTitle = title; ConfirmBody = body; ConfirmOk = okLabel; _confirmThen = then;
            Notify();
        }
        public void ConfirmYes()
        {
            var then = _confirmThen;
            ConfirmTitle = ConfirmBody = ConfirmOk = null; _confirmThen = null;
            then?.Invoke();
            Notify();
        }
        public void ConfirmNo() { ConfirmTitle = ConfirmBody = ConfirmOk = null; _confirmThen = null; Notify(); }

        public void AskDelete(string id) { PendingDeleteId = id; Notify(); }
        public void CancelDelete() { PendingDeleteId = null; Notify(); }
        /// <summary>
        /// 削除する。削除した発明はごみ箱に TrashDays 日残る。公開中なら、先に公開をやめる（2026-12-14、SERVICE_READINESS 131：
        /// 公開をやめるのは保存の画面だけなので、前は公開中のまま削除すると、公開をやめる手段が無くなった）。
        /// </summary>
        public void ConfirmDelete()
        {
            if (PendingDeleteId == null || DeleteBusy) return;
            string id = PendingDeleteId;
            string pub = PublicationToWithdraw(id, out _);
            if (pub == null) { DeleteNow(id, "ごみ箱に移しました"); return; }
            if (ProxyOnline != true || _library == null) { ShowToast("PC とつながってから削除してください"); return; }
            WithdrawThenDelete(id, pub);
        }

        /// <summary>
        /// 削除の前に公開をやめる必要がある公開の ID。サーバーから読んだ自分の公開で公開中ならその ID。
        /// まだ読めていなければ、この端末で公開した記録（library.json）の ID を返して unsure を立てる
        /// （もう公開をやめているかもしれない。サーバーは、やめた公開をもう一度やめても同じ答えを返す）。
        /// </summary>
        public string PublicationToWithdraw(string inventionId, out bool unsure)
        {
            unsure = false;
            if (inventionId == null) return null;
            var m = MineFor(inventionId);
            if (m != null) return m.Id;
            if (MineLoaded) return null;
            if (Library != null && Library.Published.TryGetValue(inventionId, out var pid) && !string.IsNullOrEmpty(pid)) { unsure = true; return pid; }
            return null;
        }

        void DeleteNow(string id, string done)
        {
            bool ok = Repo.Delete(id);
            if (Current != null && Current.Current.Id == id) { Current = null; ClearView(); }
            if (PendingDeleteId == id) PendingDeleteId = null;
            RefreshGallery();
            ShowToast(ok ? done : "削除できませんでした");
        }

        /// <summary>公開をやめてから削除する。やめられなければ削除しない（削除したあとは、公開をやめる手段が無いため）。</summary>
        async void WithdrawThenDelete(string id, string pubId)
        {
            DeleteBusy = true;
            Notify();
            long code = 0; string err = null;
            try { (code, _, err) = await _library.SendAsync("POST", $"/library/{pubId}/withdraw", "{}", 20); }
            catch (Exception e) { err = e.Message; }
            finally { DeleteBusy = false; }
            // 404：サーバーにこの公開が無い（ページが無いので、公開をやめなくてよい）
            if (err != null || (code != 200 && code != 404))
            {
                ShowToast("公開をやめられず、削除していません：" + (err ?? LibraryProtocol.ErrorMessage(code, null)));
                Notify();
                return;
            }
            var m = Mine.FirstOrDefault(x => x.Id == pubId);
            if (m != null) m.Status = "withdrawn";
            RefreshMine();
            // 待つ間に一覧を離れたときは、削除まではしない
            if (Sm.State != LabState.Gallery || PendingDeleteId != id) { ShowToast("公開をやめました。削除はしていません"); Notify(); return; }
            DeleteNow(id, "公開をやめて、ごみ箱に移しました");
        }

        // ---------------- ごみ箱（2026-12-14、SERVICE_READINESS 131） ----------------
        public void OpenTrash()
        {
            if (Sm.State != LabState.Gallery || DeleteBusy) return;
            PendingDeleteId = null;
            RefreshTrash();
            GalleryTrash = true;
            Notify();
        }

        public void CloseTrash()
        {
            if (!GalleryTrash) return;
            GalleryTrash = false;
            RefreshGallery();
        }

        void RefreshTrash()
        {
            try { TrashEntries = Repo.ListTrash(); }
            catch (Exception e) { TrashEntries = new List<TrashEntry>(); ShowToast("ごみ箱を読み込めません：" + e.Message); }
        }

        /// <summary>ごみ箱の発明を、保存した発明の一覧に戻す（改良の履歴と実験の記録も戻る）。</summary>
        public void RestoreFromTrash(string id)
        {
            if (!GalleryTrash || id == null) return;
            bool ok = Repo.Restore(id, out var err);
            RefreshTrash();
            RefreshGallery();
            ShowToast(ok ? "保存した発明に戻しました" : "戻せませんでした：" + err);
        }

        public void CloseGallery()
        {
            if (Sm.State != LabState.Gallery) return;
            PendingDeleteId = null;
            if (Current != null) Sm.Transition(LabState.Editing);
            else { Sm.Transition(LabState.Drafting); SetHologram(true, null); }
        }

        public void ContinueEditing() { if (Sm.State == LabState.Saved) Sm.Transition(LabState.Editing); }

        public void NewInvention()
        {
            if (Sm.Busy) return;
            if (Sm.State != LabState.Saved && Sm.State != LabState.Editing && Sm.State != LabState.Gallery) return;
            if (GuardLeave("新しい発明を始める", NewInventionNow)) return;
            NewInventionNow();
        }

        /// <summary>編集の画面の「指示に戻る」：今の発明をやめて指示の画面へ。保存していなければ確認を出す（2026-12-01 実機の要望：保存しないと戻れなかった）。</summary>
        public void BackToRequest()
        {
            if (Sm.Busy || Sm.State != LabState.Editing) return;
            if (GuardLeave("指示に戻る", NewInventionNow)) return;
            NewInventionNow();
        }

        void NewInventionNow()
        {
            if (Sm.Busy) return;
            if (Sm.State != LabState.Saved && Sm.State != LabState.Editing && Sm.State != LabState.Gallery) return;
            if (DeviceRunning) ToggleDevice(); // 試用中の人型モデルも片付ける
            ClearView();
            DropRevision(); // 承認待ちの改良案と作っている途中の頼みを捨てる（前の発明に当てないように。2026-12-09）
            Current = null; LastResult = null; RequestText = "";
            ResetStages();
            Sm.Transition(LabState.Drafting);
            SetHologram(true, null);
        }

        // ================= エラー =================
        /// <summary>エラーの種類（今の部品では作れない・AI の出力が使えない・つながらない）。画面の見出しを分ける。</summary>
        [NonSerialized] public DesignStatus ErrorKind = DesignStatus.Failed;

        /// <summary>組み立てで失敗したか（見出しを「組み立てられませんでした」にし、「もう一度」は出さない。もう一度頼むと AI の料金がかかるため）。</summary>
        [NonSerialized] public bool ErrorInBuild;

        void ShowError(string message, List<string> suggestions, DesignStatus kind = DesignStatus.Failed, bool inBuild = false)
        {
            ErrorInBuild = inBuild; // 画面は状態が変わった時に作り直すので、移る前に決めておく
            ErrorKind = kind;
            ErrorMessage = message;
            ErrorSuggestions = suggestions ?? new List<string>();
            Sm.Transition(LabState.Error);
        }

        public void DismissError()
        {
            if (Sm.State != LabState.Error) return;
            bool toDraft = Current == null;
            Sm.Transition(toDraft ? LabState.Drafting : LabState.Editing);
            if (toDraft && ErrorInBuild) SetHologram(true, null); // 組み立ての失敗で消した台の上の表示を戻す
        }

        /// <summary>下の帯の上に出す知らせ。長い文ほど長く出す。失敗の知らせは赤にする。</summary>
        public void ShowToast(string msg)
        {
            Toast = msg;
            ToastIsError = msg != null && (msg.Contains("失敗") || msg.Contains("できません") || msg.Contains("読み込めません"));
            _toastUntil = Time.time + Mathf.Clamp(3f + (msg?.Length ?? 0) * 0.12f, 4f, 10f);
            Notify();
        }

        /// <summary>今の知らせが失敗を伝えるものか（赤で出す）。</summary>
        [NonSerialized] public bool ToastIsError;
        float _toastUntil;

        // ================= 空間・演出 =================
        IEnumerator MoveArea(bool toRainLab, Action then)
        {
            _transitioning = true;
            if (toRainLab) yield return AnimateGate(1f);
            if (Fader != null) yield return Fader.FadeTo(1f);
            var spot = toRainLab ? RainLab.PlayerSpot : WorkshopPlayerSpot;
            TeleportRig(spot);
            if (!toRainLab) ResetDeviceInRainLab(); // 実験で動かした試作品を止め、流れによるずれ・頭について行く先を外す（139）
            if (!toRainLab && View != null) View.transform.SetPositionAndRotation(DisplayPoint.position, DisplayRotation);
            InRainLab = toRainLab;
            if (Photo != null) Photo.Enter(toRainLab);
            RecenterConsole(toRainLab ? RainLab.PlayerSpot : WorkshopPlayerSpot);
            then?.Invoke();
            if (Fader != null) yield return Fader.FadeTo(0f);
            if (!toRainLab) yield return AnimateGate(0f);
            _transitioning = false;
            Notify();
        }

        IEnumerator AnimateGate(float open)
        {
            if (GateDoorLeft == null || GateDoorRight == null) yield break;
            float t = 0f;
            var l0 = GateDoorLeft.localPosition; var r0 = GateDoorRight.localPosition;
            float x = GateClosed + GateSlide * open;
            var l1 = new Vector3(-x, l0.y, l0.z); var r1 = new Vector3(x, r0.y, r0.z);
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0, 1, t / 0.6f);
                GateDoorLeft.localPosition = Vector3.Lerp(l0, l1, k);
                GateDoorRight.localPosition = Vector3.Lerp(r0, r1, k);
                yield return null;
            }
        }

        /// <param name="matchHead">true：今の頭の向きを場所の正面に合わせる（利用者が正面を向き直したとき）。
        /// false：体の正面（追跡の正面）を合わせる。パネルを見ながら押すと頭が右を向いているので、頭に合わせると移るたびに部屋が右へずれていた（2026-11-28 実機）</param>
        void TeleportRig(Transform spot, bool matchHead = false)
        {
            if (Origin == null || spot == null) return;
            if (matchHead) Origin.MatchOriginUpCameraForward(Vector3.up, spot.forward);
            else
            {
                var fwd = Vector3.ProjectOnPlane(spot.forward, Vector3.up);
                if (fwd.sqrMagnitude > 1e-4f) Origin.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            }
            var cam = Origin.Camera.transform.position;
            Origin.MoveCameraToWorldLocation(new Vector3(spot.position.x, cam.y, spot.position.z));
        }

        /// <summary>
        /// メイン画面中心の高さは常に「今の目の高さ − ConsoleBelowEye + 利用者の好み」。床の高さ・座位・身長に依存しない。
        /// 好みは上げても画面中心が目より下に残る範囲に制限する（頭上に出ない）。
        /// </summary>
        public const float ConsoleBelowEye = 0.5f, HeightStep = 0.1f;
        public const float MaxRaise = 0.35f, MaxLower = 0.7f;
        const string HeightPrefKey = "ilab.consoleHeightOffset.v2"; // 旧キーの値（頭上の原因になり得る）は使わない

        /// <summary>利用者が調整した高さ（目の高さ基準からの差, m）。PlayerPrefs に保存して次回も使う。</summary>
        public float ConsoleHeightOffset
        {
            get { try { return Mathf.Clamp(PlayerPrefs.GetFloat(HeightPrefKey, 0f), -MaxLower, MaxRaise); } catch { return 0f; } }
            private set { try { PlayerPrefs.SetFloat(HeightPrefKey, Mathf.Clamp(value, -MaxLower, MaxRaise)); PlayerPrefs.Save(); } catch { } }
        }

        float ConsoleYForEye(float eyeY) => eyeY - ConsoleBelowEye + ConsoleHeightOffset;



        /// <summary>フッターの「下げる／上げる」、右コントローラーの A／B。</summary>
        public void NudgeConsoleHeight(int dir)
        {
            if (ConsoleRoot == null) return;
            var p = ConsoleRoot.position;
            if (HeadTracked(out float eyeY))
            {
                float before = ConsoleHeightOffset;
                ConsoleHeightOffset = before + HeightStep * dir;
                ConsoleRoot.position = new Vector3(p.x, ConsoleYForEye(eyeY), p.z);
                bool atLimit = Mathf.Approximately(before, ConsoleHeightOffset);
                ShowToast(atLimit ? (dir < 0 ? "これ以上は下げられません" : "これ以上は上げられません") : dir < 0 ? "パネルを下げました" : "パネルを上げました");
            }
            else
            {
                ConsoleRoot.position = p + Vector3.up * (HeightStep * dir);
                ShowToast(dir < 0 ? "パネルを下げました" : "パネルを上げました");
            }
            Debug.Log($"[ILAB] nudge dir={dir} console={ConsoleRoot.position.y:F2} offset={ConsoleHeightOffset:F2}");
        }

        /// <summary>移動バーを離したとき：その高さを好みとして保存（上限を超えていたら上限の高さに直す）。</summary>
        public void RememberConsoleHeight()
        {
            if (ConsoleRoot == null || !HeadTracked(out float eyeY)) return;
            ConsoleHeightOffset = ConsoleRoot.position.y - (eyeY - ConsoleBelowEye);
            var p = ConsoleRoot.position;
            ConsoleRoot.position = new Vector3(p.x, ConsoleYForEye(eyeY), p.z);
            Debug.Log($"[ILAB] console height saved eye={eyeY:F2} console={ConsoleRoot.position.y:F2} offset={ConsoleHeightOffset:F2}");
        }

        /// <summary>パネルまでの距離（m）。</summary>
        public const float ConsoleDistance = 1.2f;

        /// <summary>
        /// パネルを置く向き：正面から右へこの角度（度）。正面の発明台と実験場を、パネルで隠さないようにする。
        /// パネルの左の端が正面より 12° 右に来る角度（表示を大きくしたら、そのぶん右へ）。
        /// </summary>
        public float ConsoleSideYaw => Mathf.Atan2(0.8f * PanelScale, ConsoleDistance) * Mathf.Rad2Deg + 12f;

        /// <summary>立ち位置の右前にパネルを置き、利用者の方へ向ける。</summary>
        void RecenterConsole(Transform playerSpot)
        {
            if (ConsoleRoot == null || playerSpot == null) return;
            var fwd = Vector3.ProjectOnPlane(playerSpot.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            var dir = Quaternion.Euler(0f, ConsoleSideYaw, 0f) * fwd;
            var pos = playerSpot.position + dir * ConsoleDistance;
            if (HeadTracked(out float eyeY)) pos.y = ConsoleYForEye(eyeY);
            else pos.y = playerSpot.position.y + (Seated ? 0.65f : 1.0f);
            ConsoleRoot.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
        }

        Transform CurrentPlayerSpot => InRainLab && RainLab != null ? RainLab.PlayerSpot : WorkshopPlayerSpot;

        // ---- 高さの見張り：起動直後・ヘッドセットを付け直した直後・座る/立つで目の高さが変わったとき、画面の高さを目に合わせ直す ----
        bool _consolePlaced;
        float _settleUntil, _offFor, _nextHeartbeat;

        bool ConsoleBeingDragged()
        {
            var grab = ConsoleRoot != null ? ConsoleRoot.GetComponentInChildren<ConsoleGrabHandle>() : null;
            return grab != null && grab.Dragging;
        }

        void KeepConsoleAtEyeLevel()
        {
            if (!_consolePlaced || ConsoleRoot == null || _transitioning || ConsoleBeingDragged() || !HeadTracked(out float eyeY)) return;
            float now = Time.realtimeSinceStartup;
            float diff = ConsoleRoot.position.y - ConsoleYForEye(eyeY);
            bool settling = now < _settleUntil;
            // 直後はすぐ直す。普段は頭の上下動では動かさず、座る・立つなどで大きくずれたままのときだけ直す
            if (Mathf.Abs(diff) > (settling ? 0.12f : 0.3f)) _offFor += Time.unscaledDeltaTime; else _offFor = 0f;
            if (_offFor > (settling ? 0.2f : 1.5f))
            {
                _offFor = 0f;
                var p = ConsoleRoot.position;
                ConsoleRoot.position = new Vector3(p.x, ConsoleYForEye(eyeY), p.z);
                Debug.Log($"[ILAB] height fix eye={eyeY:F2} from={p.y:F2} to={ConsoleRoot.position.y:F2} settling={settling}");
            }
            if (now > _nextHeartbeat && now < 60f)
            {
                _nextHeartbeat = now + 5f;
                Debug.Log($"[ILAB] heartbeat eye={eyeY:F2} camLocal={Origin.Camera.transform.localPosition:F2} console={ConsoleRoot.position:F2} offset={ConsoleHeightOffset:F2} mode={Origin.CurrentTrackingOriginMode}");
            }
        }

        // ヘッドセットを外して付け直したとき（アプリが一時停止→再開）も、もう一度合わせる
        void OnApplicationPause(bool paused)
        {
            if (!paused) { _settleUntil = Time.realtimeSinceStartup + 5f; return; }
            SaveOnSuspend();
        }

        void OnApplicationQuit() => SaveOnSuspend();

        /// <summary>アプリが止まる前に、保存していない発明を残す（ヘッドセットを外したまま終了されても、作った設計が消えないように）。</summary>
        void SaveOnSuspend()
        {
            if (Repo == null || !HasUnsavedChanges) return;
            try { SaveCurrent(); Debug.Log("[ILAB] saved on suspend " + Current.Current.Id); }
            catch (Exception e) { Debug.LogWarning("[ILAB] save on suspend failed: " + e.Message); }
        }
        void OnApplicationFocus(bool focus) { if (focus) _settleUntil = Time.realtimeSinceStartup + 5f; }

        // [ILAB] ログを persistentDataPath/ilab_log.txt にも残す（logcat が流れても後から確認できるように）
        string _logPath;
        void OnEnable()
        {
            try
            {
                _logPath = System.IO.Path.Combine(Application.persistentDataPath, "ilab_log.txt");
                if (System.IO.File.Exists(_logPath)) System.IO.File.Copy(_logPath, _logPath + ".prev", true);
                System.IO.File.WriteAllText(_logPath, $"start {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
            }
            catch { _logPath = null; }
            Application.logMessageReceived += WriteIlabLog;
        }
        void OnDisable() { Application.logMessageReceived -= WriteIlabLog; }
        void WriteIlabLog(string msg, string stack, LogType type)
        {
            if (_logPath == null || msg == null || !msg.StartsWith("[ILAB]")) return;
            try { System.IO.File.AppendAllText(_logPath, $"{Time.realtimeSinceStartup:F1} {msg}\n"); } catch { }
        }

        bool HeadTracked(out float eyeY)
        {
            eyeY = 0f;
            if (Origin == null || Origin.Camera == null) return false;
            var cam = Origin.Camera.transform;
            if (cam.localPosition.sqrMagnitude < 1e-6f) return false; // まだ頭の姿勢が来ていない
            eyeY = cam.position.y;
            return true;
        }

        /// <summary>現在の頭の位置に合わせてパネルを正面約1.2mへ再配置（身長・座位対応, 仕様21.3）。</summary>
        public void RecenterToHead()
        {
            if (Origin == null || ConsoleRoot == null) return;
            var head = Origin.Camera.transform;
            var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            var dir = Quaternion.Euler(0f, ConsoleSideYaw, 0f) * fwd;
            var pos = head.position + dir * ConsoleDistance;
            pos.y = ConsoleYForEye(head.position.y);
            ConsoleRoot.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
            Debug.Log($"[ILAB] recenter to head eye={head.position:F2} console={pos:F2}");
            ShowToast("パネルを右前に戻しました");
        }

        public void ToggleSeated()
        {
            Seated = !Seated;
            if (!IsAutoRun) { try { PlayerPrefs.SetInt(SeatedPrefKey, Seated ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { } }
            ApplySeatedLift();
            RecenterConsole(CurrentPlayerSpot);
            ShowToast(Seated ? "視点を 40 cm 上げました" : "視点を元の高さに戻しました");
        }

        /// <summary>座って使うときに視点を上げる高さ（m）。</summary>
        public const float SeatedLift = 0.4f;
        const string SeatedPrefKey = "ilab_seated";
        /// <summary>追跡の基準が分からないとき（XR が動いていない Editor など）の、視点の土台の高さ。起動時の値。</summary>
        float _offsetBaseFallback;

        /// <summary>
        /// 視点の土台（CameraFloorOffsetObject）の高さを「XR Origin が決める高さ ＋ 座っているなら 40 cm」に合わせる（134）。
        /// 前は今の高さに 40 cm を足していたので、Quest の正面の合わせ直しで XR Origin が高さを戻すと、座ったままなのに 40 cm が消えていた。
        /// XR Origin は追跡の基準が床なら 0、頭なら CameraYOffset にする（com.unity.xr.core-utils の XROrigin.MoveOffsetHeight）。
        /// </summary>
        void ApplySeatedLift()
        {
            if (Origin == null || Origin.CameraFloorOffsetObject == null) return;
            float baseY;
            switch (Origin.CurrentTrackingOriginMode)
            {
                case UnityEngine.XR.TrackingOriginModeFlags.Floor: baseY = 0f; break;
                case UnityEngine.XR.TrackingOriginModeFlags.Device:
                case UnityEngine.XR.TrackingOriginModeFlags.Unbounded: baseY = Origin.CameraYOffset; break;
                default: baseY = _offsetBaseFallback; break;
            }
            var t = Origin.CameraFloorOffsetObject.transform;
            var p = t.localPosition;
            float want = baseY + (Seated ? SeatedLift : 0f);
            if (Mathf.Abs(p.y - want) < 0.001f) return;
            p.y = want;
            t.localPosition = p;
        }

        void SetHologram(bool on, string text)
        {
            if (Hologram == null) return;
            Hologram.SetActive(on);
            var t = Hologram.GetComponentInChildren<TMPro.TMP_Text>();
            if (t != null) t.text = text ?? "<size=60%>どんな発明をしますか？</size>";
        }

        // ---- 組み立ての演出を飛ばす（どちらかの手のトリガー） ----
        bool _skipBuildShow;
        UnityEngine.InputSystem.InputAction _skipBuildAction;

        bool BuildShowSkipped()
        {
            if (_skipBuildAction == null)
            {
                _skipBuildAction = new UnityEngine.InputSystem.InputAction("SkipBuildShow", UnityEngine.InputSystem.InputActionType.Button);
                _skipBuildAction.AddBinding("<XRController>{RightHand}/{TriggerButton}");
                _skipBuildAction.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
                _skipBuildAction.Enable();
            }
            if (_skipBuildAction.WasPressedThisFrame()) _skipBuildShow = true;
            return _skipBuildShow;
        }

        /// <summary>演出の間を待つ。飛ばしたら、残りの部品は待たずに付ける。</summary>
        IEnumerator ShowWait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end && !BuildShowSkipped()) yield return null;
        }

        void PulseArms(int i)
        {
            if (RobotArmJoints == null) return;
            foreach (var j in RobotArmJoints) if (j != null) j.localRotation = Quaternion.Euler(-25f + 12f * (i % 3), 0, 0);
        }

        MaterialPropertyBlock _ringMpb; // 毎フレーム作らずに使い回す

        void Update()
        {
            if (Toast != null && Time.time > _toastUntil) { Toast = null; Notify(); }
            if (Voice == VoiceState.Recording && _voice.Elapsed >= VoiceInput.MaxSeconds) StopVoice();
            UpdateStickTurn();
            // 試用中は距離の表示を 0.5 秒ごとに更新する（画面の作り直しはしない）
            if (TrialHasProgram && Time.time > _trialStatusAt) { _trialStatusAt = Time.time + 0.5f; Changed?.Invoke(); }
            if (Time.time > _pingAt) { _pingAt = Time.time + (ProxyOnline == true ? 15f : 5f); PingProxy(); }
            if (Seated) ApplySeatedLift(); // 正面の合わせ直しで XR Origin が高さを戻しても、座った高さを保つ（134）
            KeepConsoleAtEyeLevel();
            // 円環照明はイベント時（生成・組み立て・実験）だけ明るくする
            bool evt = Sm.State == LabState.GeneratingDesign || Sm.State == LabState.Building;
            _ringPulse = Mathf.MoveTowards(_ringPulse, evt ? 1f : 0f, Time.deltaTime * 1.5f);
            if (Photo != null) Photo.Glow(_ringPulse, View == null || Hologram != null && Hologram.activeSelf);
            else if (RingLight != null && RingLight.sharedMaterial != null)
            {
                if (_ringMpb == null) _ringMpb = new MaterialPropertyBlock();
                _ringMpb.SetColor("_EmissionColor", LabTheme.AccentPrimary * Mathf.Lerp(0.25f, 2.2f, _ringPulse));
                RingLight.SetPropertyBlock(_ringMpb);
            }
            if (RobotArmJoints != null && !evt)
                foreach (var j in RobotArmJoints) if (j != null) j.localRotation = Quaternion.Slerp(j.localRotation, Quaternion.identity, Time.deltaTime * 2f);
        }

        void CancelPending() { _cts?.Cancel(); _cts?.Dispose(); _reviseCts?.Cancel(); }
    }
}
