using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ImpossibleLab.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace ImpossibleLab
{
    /// <summary>
    /// 写真のような研究所（D-104。形と光は ArtSource/blender/lab_photo/、組み立ては LabPhotoBuilder）の、実行中の切り替え。
    /// 部屋の光は画像に焼いてあるので、ここで変えるのは動く物（試作品・人など）を照らす灯とまわりの光だけ。
    /// 研究所と雨の実験場では光が違うので、場所を移るとき（画面が暗い間）に入れ替える。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PhotoLab : MonoBehaviour
    {
        [Serializable]
        public struct Sun
        {
            public Vector3 Euler;
            public Color Color;
            public float Intensity;
            [Range(0, 1)] public float Shadow;
        }

        public GameObject Room;             // 研究所の見た目（実験場にいる間は描かない）
        public GameObject RainRoom;         // 実験場の見た目（研究所にいる間は描かない。無ければ従来の簡単な実験場）
        public PhotoEnvAsset HubEnv, RainEnv;
        public Renderer[] Upstairs;         // 2 階からだけ見える面
        public Renderer[] BehindGate;       // 実験ゲートの奥（扉が開いている間だけ描く）
        public Transform GateDoor;
        public Renderer Ring, Beam;         // 天井の装置の光の輪と、青い光の柱
        public Light KeyLight;
        public Camera Eye;
        public Transform Origin;
        public Sun Hub, Rain;
        [Range(0, 1)] public float Foveation = 0.33f;   // 視界の外側を粗く描く強さ。0.67 はアームのふちに段が見えた

        const float UpstairsEye = 2.3f, RingIdle = 2.6f, BeamIdle = 0.35f, BeamQuiet = 0.12f;
        static readonly int PowerId = Shader.PropertyToID("_Power"), StrengthId = Shader.PropertyToID("_Strength");
        SphericalHarmonicsL2 _rainProbe;
        AmbientMode _rainMode;
        CameraClearFlags _rainClear;
        MaterialPropertyBlock _mpb;
        bool _ready, _up, _open, _inRain;
        float _pulse = -1f, _beam = -1f;

        void Awake() { Enter(false); }

        IEnumerator Start()
        {
            // 視界の外側を粗く描く（Quest だけ。映す準備ができてから入れる）
            var displays = new List<XRDisplaySubsystem>();
            for (int i = 0; i < 100 && displays.Count == 0; i++) { yield return new WaitForSeconds(0.1f); SubsystemManager.GetSubsystems(displays); }
            foreach (var d in displays) d.foveatedRenderingLevel = Foveation;
        }

        void Keep()
        {
            if (_ready) return;
            _ready = true;
            _rainProbe = RenderSettings.ambientProbe; _rainMode = RenderSettings.ambientMode;
            _rainClear = Eye != null ? Eye.clearFlags : CameraClearFlags.Skybox;
            _mpb = new MaterialPropertyBlock();
            _up = _open = true;
            Show(ref _up, false, Upstairs); Show(ref _open, false, BehindGate);
        }

        /// <summary>場所を移る（true：雨の実験場、false：研究所）。</summary>
        public void Enter(bool rain)
        {
            Keep();
            _inRain = rain;
            if (Room != null) Room.SetActive(!rain);
            if (RainRoom != null) RainRoom.SetActive(rain);
            var s = rain ? Rain : Hub;
            if (KeyLight != null)
            {
                KeyLight.transform.rotation = Quaternion.Euler(s.Euler);
                KeyLight.color = s.Color; KeyLight.intensity = s.Intensity; KeyLight.shadowStrength = s.Shadow;
            }
            var env = rain ? RainEnv : HubEnv;
            if (env != null) env.Apply();
            else { PhotoEnvAsset.Clear(); RenderSettings.ambientMode = _rainMode; RenderSettings.ambientProbe = _rainProbe; }
            // 写真版の部屋は窓の外まで面で埋まっているので、背景の空は描かない
            if (Eye != null) Eye.clearFlags = rain && RainRoom == null ? _rainClear : CameraClearFlags.SolidColor;
        }

        /// <summary>天井の輪と光の柱の明るさ。pulse：設計・組み立ての間 0→1。empty：発明台が空か（光の柱は、試作品があるときは弱くする）。</summary>
        public void Glow(float pulse, bool empty)
        {
            Keep();
            float beam = Mathf.MoveTowards(_beam < 0 ? BeamIdle : _beam, empty ? BeamIdle : BeamQuiet, Time.deltaTime * 0.4f);
            if (Mathf.Approximately(pulse, _pulse) && Mathf.Approximately(beam, _beam)) return;
            _pulse = pulse; _beam = beam;
            Set(Ring, PowerId, RingIdle * (1f + 1.6f * pulse));
            Set(Beam, StrengthId, beam * (1f + 1.5f * pulse));
        }

        void Set(Renderer r, int id, float v) { if (r == null) return; _mpb.Clear(); _mpb.SetFloat(id, v); r.SetPropertyBlock(_mpb); }

        static void Show(ref bool now, bool want, Renderer[] list)
        {
            if (now == want) return;
            now = want;
            if (list != null) foreach (var r in list) if (r != null) r.enabled = want;
        }

        /// <summary>目の高さに合わせて、2 階からだけ見える面を出し入れする（編集画面で撮るときも使う）。</summary>
        public void SeeFrom(Vector3 eye) { Keep(); Show(ref _up, eye.y > UpstairsEye, Upstairs); }

        void LateUpdate()
        {
            Dev();
            if (_inRain) return;
            if (Eye != null) SeeFrom(Eye.transform.position);
            if (GateDoor != null) Show(ref _open, Mathf.Abs(GateDoor.localPosition.x) > 0.002f, BehindGate);
        }

        // ---------------- 開発用のビルドだけ：決めた場所からの画面と速さを測る ----------------
        // persistentDataPath の cmd.txt に 1 行ずつ書くと実行する（adb から書く）：view x y z 見る所x y z ｜ view off ｜ place rain・lab（部屋だけを入れ替える） ｜ hide 名前の頭 ｜ show 名前の頭 ｜ gate 0〜1 ｜ flow request・approve・test・improve（雨具の見本を作る流れを進める。発明の一覧に残るので、試作用のアプリで使う） ｜ flow play 見本の名前,…（見本を順に開き、測れる実験を 3 つまで通す。これも一覧に残る） ｜ draw all・save（描く準備の記録。DrawReady）
        float _next;
        Vector3 _eyeAt, _lookAt;
        bool _hold;

        void Dev()
        {
            if (!Debug.isDebugBuild || Application.isEditor || Origin == null || Eye == null) return;
            if (Time.realtimeSinceStartup > _next)
            {
                _next = Time.realtimeSinceStartup + 0.3f;
                string cmd = Path.Combine(Application.persistentDataPath, "cmd.txt");
                if (File.Exists(cmd))
                {
                    var lines = File.ReadAllLines(cmd);
                    File.Delete(cmd);
                    foreach (var line in lines) { try { Run(line.Trim().Split(' ')); Debug.Log("[ILAB_VIEW] " + line); } catch (Exception e) { Debug.Log("[ILAB_VIEW] " + line + " → " + e.Message); } }
                }
            }
            if (!_hold) return;
            var cam = Eye.transform;
            var local = Matrix4x4.TRS(Origin.InverseTransformPoint(cam.position), Quaternion.Inverse(Origin.rotation) * cam.rotation, Vector3.one);
            var want = Matrix4x4.TRS(_eyeAt, Quaternion.LookRotation(_lookAt - _eyeAt), Vector3.one) * local.inverse;
            Origin.SetPositionAndRotation(want.GetColumn(3), want.rotation);
        }

        void Run(string[] a)
        {
            float N(int i) => float.Parse(a[i], CultureInfo.InvariantCulture);
            if (a[0] == "view") { _hold = a.Length > 6; if (_hold) { _eyeAt = new Vector3(N(1), N(2), N(3)); _lookAt = new Vector3(N(4), N(5), N(6)); } }
            else if (a[0] == "place") Enter(a[1] == "rain");
            else if (a[0] == "draw") { if (a[1] == "save") DrawReady.SaveTrace(); else StartCoroutine(DrawReady.DrawEverything(FindFirstObjectByType<LabApp>())); }
            else if (a[0] == "gate") GateDoor.localPosition = new Vector3(1.42f * N(1), 0, 0);
            else if (a[0] == "flow")
            {
                var app = FindFirstObjectByType<LabApp>();
                app.SetDesignServiceForVerify(app.OfflineDesign); // 確かめ用の命令では、PC の AI サーバーが動いていても見本で設計する（利用料をかけない）
                if (a[1] == "request") { app.SetRequestText(LabAppText.RainRequest); app.SubmitRequest(); }
                else if (a[1] == "approve") app.ApprovePreview();
                else if (a[1] == "test") { app.GoToTestSetup(); app.StartExperiment(); }
                else if (a[1] == "improve") app.ImproveAndRetest();
                else if (a[1] == "play") StartCoroutine(Play(app, a[2].Split(',')));
                else if (a[1] == "trial") StartCoroutine(Trial(app, a[2]));
                else if (a[1] == "near") app.StepTrialPerson(-1);
            }
            else if (a[0] == "hide" || a[0] == "show")
                foreach (var r in (_inRain && RainRoom != null ? RainRoom : Room).GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith(a[1], StringComparison.Ordinal)) r.enabled = a[0] == "show";
        }

        /// <summary>見本の発明（無ければ、その番号の保存した発明）を開いて、試用を始める（実機で、目の前に出るかを確かめる）。</summary>
        IEnumerator Trial(LabApp app, string name)
        {
            IEnumerator Wait(LabState s) { float t = 0; while ((app.Sm.State != s || app.Transitioning) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; } }
            if (app.DeviceRunning) app.ToggleDevice();
            string id = name;
            var text = Resources.Load<TextAsset>("ImpossibleLabSamples/" + name);
            if (text != null)
            {
                var rep = DnaJson.Parse(text.text);
                rep.Dna.Id = id = "play-" + name.Replace('_', '-');
                app.Repo.Save(new SavedInvention { Current = rep.Dna });
            }
            app.OpenGallery(); yield return Wait(LabState.Gallery);
            app.LoadFromGallery(id); if (app.LeavePrompt != null) app.LeaveDiscardAndGo();
            yield return Wait(LabState.Editing);
            yield return new WaitForSeconds(1f);
            app.ToggleDevice(); yield return null;
            var cam = app.Origin.Camera.transform.position; var at = app.View != null ? app.View.transform.position : Vector3.zero;
            Debug.Log($"[ILAB_PLAY] 試用 {name} 動作中={app.DeviceRunning} 目={cam} 発明={at} 知らせ={app.Toast}");
        }

        /// <summary>見本の発明を順に開いて、測れる実験を通す（実機で速さと見え方を確かめる）。</summary>
        IEnumerator Play(LabApp app, string[] names)
        {
            IEnumerator Wait(LabState s, float limit) { float t = 0; while ((app.Sm.State != s || app.Transitioning) && t < limit) { t += Time.unscaledDeltaTime; yield return null; } }
            foreach (string name in names)
            {
                var text = Resources.Load<TextAsset>("ImpossibleLabSamples/" + name);
                var rep = text != null ? DnaJson.Parse(text.text) : null;
                if (rep == null || !rep.IsValid) { Debug.Log("[ILAB_PLAY] 開けません " + name); continue; }
                rep.Dna.Id = "play-" + name.Replace('_', '-');
                app.Repo.Save(new SavedInvention { Current = rep.Dna });
                app.OpenGallery(); yield return Wait(LabState.Gallery, 10f);
                app.LoadFromGallery(rep.Dna.Id); if (app.LeavePrompt != null) app.LeaveDiscardAndGo();
                yield return Wait(LabState.Editing, 20f);
                for (int i = 0; i < 3; i++)
                {
                    app.GoToTestSetup(); yield return Wait(LabState.ConfiguringTest, 10f);
                    if (i >= app.PlanOptions.Count) { app.BackToEditing(); yield return Wait(LabState.Editing, 10f); break; }
                    app.SelectPlan(i); yield return null;
                    string what = name + " " + (app.ActivePlan()?.Scenario ?? "?");
                    app.StartExperiment(); yield return Wait(LabState.RunningTest, 20f);
                    Debug.Log("[ILAB_PLAY] 始め " + what);
                    yield return Wait(LabState.ReviewingResult, 90f);
                    Debug.Log($"[ILAB_PLAY] 終わり {what} {(app.LastResult?.Verdict == true ? "合格" : app.LastResult?.Verdict == false ? "不合格" : "合否なし")}");
                    yield return new WaitForSeconds(1f);
                    app.BackToEditing(); yield return Wait(LabState.Editing, 20f);
                }
            }
            Debug.Log("[ILAB_PLAY] 全部終わり");
        }
    }
}
