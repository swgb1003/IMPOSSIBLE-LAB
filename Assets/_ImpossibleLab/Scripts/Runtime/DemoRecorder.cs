using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ImpossibleLab
{
    /// <summary>
    /// 開発用：発表スライドの動画を撮る（-ilabRecord）。PC の Unity でアプリを人が操作する速さで自動で動かし、
    /// カメラをなめらかに動かして、1 コマずつ JPEG に書き出す（動画にするのは ffmpeg）。Quest の中の映像ではない。
    /// ボタンは画面の本物のボタンを、ポインターで指してから押す（押した見た目もアプリのまま）。
    /// AI の設計は、同じ依頼で以前に AI（Claude）から返ってきた応答を読み直して使う（AI は呼ばない）。
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class DemoRecorder : MonoBehaviour
    {
        public static bool Finished;
        public static int ExitCode;
        public string OutputDir;
        /// <summary>記録した AI の設計の応答（/design の本文）。</summary>
        public string DesignJson;
        /// <summary>
        /// 記録した AI の改良の応答（/v1/revise の本文）を置いたフォルダ（revise1_response.json, revise2_response.json, …）。
        /// 空なら改良はオフラインの改良ルールで作り、画面にも「見本の決まりの改良案」と出る。
        /// 録画のときの依頼を出力フォルダの revise1_request.json に書き、記録したときの依頼（同じ名前のファイル）と違えば失敗にする。
        /// </summary>
        public string RevisionDir;
        public string RequestText = "傘をさすと両手がふさがるので、手を使わずに雨を防げる道具がほしい";
        /// <summary>編集の場面で、センサーに選ぶ品番（ライブラリーの動画で、この品番の今の価格を調べる）。</summary>
        public string EditModel = "sen-cam";
        public int Width = 2100, Height = 844, Fps = 30;
        /// <summary>0 より大きいと、そのコマおきにだけ書き出す（構図の確かめ用）。</summary>
        public int PreviewEvery;

        LabApp _app;
        LabUI _ui;
        Camera _cam;
        RenderTexture _rt;
        Texture2D _tex;
        readonly StringBuilder _log = new StringBuilder();
        bool _failed;

        // ---------------- 書き出し ----------------
        // 1 本の動画（lab）を、切れ目（場所やカメラが飛ぶ所）ごとの区切り lab/00, lab/01, … に書く。動画にするときは区切りを重ねてつなぐ。
        // 工程の終わり（スライドで動画を止める所）は Mark で chapters.json に書く。
        const string Clip = "lab";
        string _clipDir;
        int _frame, _tick, _seg = -1;
        readonly List<(string key, int seg, int frame)> _marks = new List<(string, int, int)>();

        /// <summary>書き出す工程（空なら全部）。ほかの工程も流れは同じに進めるが、コマは書かない（撮り直しを速くする）。</summary>
        public string[] Only;

        /// <summary>新しい区切りを始める。chapter はこの区切りが属する工程（Only で選ぶ名前）。</summary>
        void Begin(string chapter)
        {
            _seg++;
            if (Only != null && Only.Length > 0 && Array.IndexOf(Only, chapter) < 0) { _clipDir = null; Log($"SKIP {chapter} seg={_seg}"); return; }
            _clipDir = Path.Combine(OutputDir, Clip, _seg.ToString("00"));
            if (Directory.Exists(_clipDir)) Directory.Delete(_clipDir, true);
            Directory.CreateDirectory(_clipDir);
            _frame = 0; _tick = 0;
            Log($"BEGIN {chapter} seg={_seg} t={Time.time:0.00}");
        }

        void End()
        {
            if (_clipDir == null) return;
            Log($"END {_clipDir} frames={_frame} t={Time.time:0.00}");
            _clipDir = null;
        }

        /// <summary>工程の終わり（スライドで、ここで動画を止める）。</summary>
        void Mark(string chapter)
        {
            if (_clipDir == null) { Log($"MARK {chapter} (not written)"); return; }
            _marks.Add((chapter, _seg, _frame));
            Log($"MARK {chapter} seg={_seg} frame={_frame} t={Time.time:0.00}");
        }

        void WriteChapters()
        {
            var arr = new JArray(_marks.Select(m => new JObject { ["key"] = m.key, ["seg"] = m.seg, ["frame"] = m.frame }));
            File.WriteAllText(Path.Combine(OutputDir, Clip + "-chapters.json"), new JObject { ["fps"] = Fps, ["preview"] = PreviewEvery, ["marks"] = arr }.ToString(), new UTF8Encoding(false));
        }

        // ---------------- カメラ ----------------
        /// <summary>カメラの位置・向き・縦の画角（度）。</summary>
        struct Pose { public Vector3 P; public Quaternion R; public float F; public Pose(Vector3 p, Quaternion r, float f = BaseFov) { P = p; R = r; F = f; } }
        const float BaseFov = 34f;
        Func<float, Pose> _shot;
        Pose _from;
        float _shotT0, _blend;
        /// <summary>暗転のいちばん暗いところで切り替える構図（条件が満ちたコマで、描く前に切り替える）。</summary>
        Func<bool> _cutWhen;
        Func<float, Pose> _cutTo;

        /// <summary>カメラを次の構図へ移す。blend 秒かけてなめらかに（0 ならその場で切り替え）。</summary>
        void Shot(Func<float, Pose> f, float blend)
        {
            _from = new Pose(_cam.transform.position, _cam.transform.rotation, _cam.fieldOfView);
            _shot = f; _shotT0 = Time.time; _blend = blend;
            if (blend <= 0f) ApplyCamera();
        }

        /// <summary>cond が満ちたコマで（暗転の中で場所が切り替わった瞬間に）、構図を f へ切り替える。</summary>
        void CutWhen(Func<bool> cond, Func<float, Pose> f) { _cutWhen = cond; _cutTo = f; }

        void ApplyCamera()
        {
            if (_cutWhen != null && _cutWhen()) { var f = _cutTo; _cutWhen = null; _cutTo = null; _shot = f; _shotT0 = Time.time; _blend = 0f; Log($"CUT t={Time.time:0.00} fade={(_app.Fader != null ? _app.Fader.Alpha : 0f):0.00}"); }
            if (_shot == null) return;
            float t = Time.time - _shotT0;
            var to = _shot(t);
            float u = _blend <= 0f ? 1f : Ease(Mathf.Clamp01(t / _blend));
            _cam.transform.SetPositionAndRotation(Vector3.Lerp(_from.P, to.P, u), Quaternion.Slerp(_from.R, to.R, u));
            _cam.fieldOfView = Mathf.Lerp(_from.F, to.F, u);
        }

        static float Ease(float x) => x * x * x * (x * (x * 6f - 15f) + 10f); // 始めと終わりで速さが 0（smootherstep）

        static Pose Look(Vector3 eye, Vector3 at, float fov = BaseFov) => new Pose(eye, Quaternion.LookRotation(at - eye, Vector3.up), fov);

        /// <summary>この構図に、パネルが少しでも写るか（パネルの面を 5×5 の点で調べる）。</summary>
        bool PanelInView(Pose p)
        {
            var inv = Quaternion.Inverse(p.R);
            float tanV = Mathf.Tan(p.F * 0.5f * Mathf.Deg2Rad), tanH = tanV * Width / Height;
            for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 4; j++)
                {
                    var l = inv * (PanelPoint(i * 400f, j * 240f) - p.P);
                    if (l.z > 0.05f && Mathf.Abs(l.x / (l.z * tanH)) < 1.06f && Mathf.Abs(l.y / (l.z * tanV)) < 1.06f) return true;
                }
            return false;
        }

        /// <summary>発明台を、パネルが写らない向きから撮る（左前から順に探す）。</summary>
        Pose PedestalPose()
        {
            var at = _app.DisplayPoint.position + Vector3.up * 0.2f;
            var back = -Vector3.ProjectOnPlane(_app.WorkshopPlayerSpot.forward, Vector3.up).normalized; // 発明台から利用者の側へ
            foreach (float az in new[] { 8f, 0f, 16f, 24f, 32f, 40f })
                foreach (float r in new[] { 4.2f, 3.8f, 4.6f })
                    foreach (float h in new[] { 0.9f, 1.1f, 1.3f, 0.7f })
                    {
                        var pose = Look(at + Quaternion.Euler(0f, az, 0f) * back * r + Vector3.up * h, at);
                        if (!PanelInView(pose)) { Log($"pedestal pose az={az} r={r} h={h}"); return pose; }
                    }
            Fail("no pedestal pose without the panel");
            return Look(at + back * 3.6f + Vector3.up * 0.6f, at);
        }

        Transform Panel => _app.ConsoleRoot != null ? _app.ConsoleRoot.Find("MainConsole") : null;
        RectTransform PanelRect => Panel != null ? Panel.GetComponentsInChildren<Canvas>(true).Select(c => (RectTransform)c.transform).FirstOrDefault(r => r.rect.width > 1000f) : null;

        /// <summary>パネルの上の点（設計図の座標 1600×900、左上が原点）を、世界の位置にする。</summary>
        Vector3 PanelPoint(float x, float y)
        {
            var rt = PanelRect;
            if (rt == null) return Panel.position;
            var r = rt.rect;
            return rt.TransformPoint(new Vector3(r.xMin + x / 1600f * r.width, r.yMax - y / 900f * r.height, 0f));
        }

        /// <summary>
        /// パネルの一部（設計図の座標の四角）が、画面の真ん中に margin の余白で収まる構図。yaw は正面から左右へ回り込む角度（度）。
        /// 斜めから見ると近い側が大きく写るので、四隅を実際に画面へ写して、距離と向ける先を合わせ直す。
        /// </summary>
        Pose PanelRegion(float x, float y, float w, float h, float yaw = 0f, float margin = 1.1f)
        {
            var corners = new[] { PanelPoint(x, y), PanelPoint(x + w, y), PanelPoint(x, y + h), PanelPoint(x + w, y + h) };
            var target = PanelPoint(x + w * 0.5f, y + h * 0.5f);
            var dir = Quaternion.AngleAxis(yaw, Vector3.up) * Panel.forward; // 利用者からパネルへ向かう向き
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var inv = Quaternion.Inverse(rot);
            float tanV = Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad), tanH = tanV * Width / Height;
            float d = 1.5f;
            for (int it = 0; it < 16; it++)
            {
                var pos = target - dir * d;
                float minX = 9f, maxX = -9f, minY = 9f, maxY = -9f;
                foreach (var p in corners)
                {
                    var l = inv * (p - pos);
                    float vx = l.x / (l.z * tanH), vy = l.y / (l.z * tanV);
                    minX = Mathf.Min(minX, vx); maxX = Mathf.Max(maxX, vx); minY = Mathf.Min(minY, vy); maxY = Mathf.Max(maxY, vy);
                }
                target += rot * new Vector3((minX + maxX) * 0.5f * d * tanH, (minY + maxY) * 0.5f * d * tanV, 0f);
                d *= Mathf.Max((maxX - minX) * 0.5f, (maxY - minY) * 0.5f) * margin;
            }
            return new Pose(target - dir * d, rot);
        }

        Pose PanelWhole(float yaw = 0f, float margin = 1.1f) => PanelRegion(-6f, -6f, 1612f, 960f, yaw, margin); // 下の「パネルを移動」の帯まで入れる

        // ---------------- ポインター（コントローラーの光線） ----------------
        LineRenderer _ray;
        Transform _dot;
        Material _dotMat;
        Func<Vector3> _ptrTo;
        Vector3 _ptrFrom, _ptrLast;
        float _ptrT0, _ptrDur, _ptrAlpha, _ptrAlphaTo, _press;

        void BuildPointer()
        {
            var mat = new Material(Shader.Find("Sprites/Default"));
            var go = new GameObject("RecPointerRay");
            _ray = go.AddComponent<LineRenderer>();
            _ray.material = mat;
            _ray.positionCount = 2;
            _ray.useWorldSpace = true;
            _ray.widthMultiplier = 0.0032f;
            _ray.numCapVertices = 2;
            _ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ray.receiveShadows = false;
            var dot = GameObject.CreatePrimitive(PrimitiveType.Quad);
            dot.name = "RecPointerDot";
            Destroy(dot.GetComponent<Collider>());
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                    float core = Mathf.Clamp01((0.62f - d) / 0.08f);      // 白い芯
                    float ring = Mathf.Clamp01((1f - d) / 0.1f) * 0.35f;   // うすい縁
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(core, ring)));
                }
            tex.Apply();
            _dotMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            dot.GetComponent<MeshRenderer>().sharedMaterial = _dotMat;
            dot.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _dot = dot.transform;
            SetPointerVisible(0f);
        }

        void SetPointerVisible(float a)
        {
            _ray.enabled = a > 0.01f;
            _dot.gameObject.SetActive(a > 0.01f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f * a, 0.55f), new GradientAlphaKey(0.9f * a, 1f) });
            _ray.colorGradient = g;
            _dotMat.color = new Color(1f, 1f, 1f, a);
        }

        void UpdatePointer()
        {
            _ptrAlpha = Mathf.MoveTowards(_ptrAlpha, _ptrAlphaTo, Time.deltaTime / 0.25f);
            Vector3 hit = _ptrLast;
            if (_ptrTo != null)
            {
                float u = _ptrDur <= 0f ? 1f : Ease(Mathf.Clamp01((Time.time - _ptrT0) / _ptrDur));
                hit = Vector3.Lerp(_ptrFrom, _ptrTo(), u);
                _ptrLast = hit;
            }
            SetPointerVisible(_ptrAlpha);
            if (_ptrAlpha <= 0.01f) return;
            var cam = _cam.transform;
            var hand = cam.position + cam.right * 0.34f - cam.up * 0.36f + cam.forward * 0.12f; // 右手（画面の右下の外）
            var toCam = (cam.position - hit).normalized;
            var tip = hit + toCam * 0.004f; // パネルの面より少し手前
            _ray.SetPosition(0, hand);
            _ray.SetPosition(1, tip);
            _dot.position = tip + toCam * 0.001f;
            _dot.rotation = Quaternion.LookRotation(-toCam, cam.up);
            float s = 0.016f * Mathf.Lerp(1f, 0.72f, _press);
            _dot.localScale = new Vector3(s, s, s);
        }

        /// <summary>ポインターを to へ動かす（出ていなければ、少し手前から現れる）。</summary>
        IEnumerator PointTo(Func<Vector3> to, float sec)
        {
            if (_ptrAlpha < 0.05f)
            {
                var t0 = to();
                _ptrLast = t0 + (_cam.transform.right * 0.16f - _cam.transform.up * 0.12f);
            }
            _ptrFrom = _ptrLast; _ptrTo = to; _ptrT0 = Time.time; _ptrDur = sec; _ptrAlphaTo = 1f;
            yield return Wait(sec);
        }

        void HidePointer() { _ptrAlphaTo = 0f; }

        // ---------------- ボタンを押す ----------------
        Button FindButton(string label)
        {
            foreach (var b in _app.ConsoleRoot.GetComponentsInChildren<Button>(false))
            {
                if (!b.isActiveAndEnabled || !b.interactable) continue;
                var t = b.GetComponentInChildren<TMPro.TMP_Text>(false);
                if (t != null && t.text == label) return b;
            }
            return null;
        }

        Button FindButtonByName(string name, int index = 0)
        {
            return _app.ConsoleRoot.GetComponentsInChildren<Button>(false).Where(b => b.isActiveAndEnabled && b.name == name).Skip(index).FirstOrDefault();
        }

        static Vector3 Center(Button b)
        {
            var rt = (RectTransform)b.transform;
            return rt.TransformPoint(rt.rect.center);
        }

        PointerEventData Ped() => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

        /// <summary>ポインターで指して（光る）、押す。instead があれば、ボタンの代わりにそれを行う（声の入力など、PC では動かないもの）。</summary>
        IEnumerator Press(Button b, string what, Action instead = null, float move = 0.6f, float hover = 0.4f)
        {
            if (b == null) { Fail("button not found: " + what); instead?.Invoke(); yield break; }
            var last = Center(b);
            yield return PointTo(() => b != null && b.isActiveAndEnabled ? (last = Center(b)) : last, move);
            if (b == null) { Fail("button vanished: " + what); yield break; }
            ExecuteEvents.Execute(b.gameObject, Ped(), ExecuteEvents.pointerEnterHandler);
            yield return Wait(hover);
            ExecuteEvents.Execute(b.gameObject, Ped(), ExecuteEvents.pointerDownHandler);
            for (float t = 0; t < 0.12f; t += Time.deltaTime) { _press = Mathf.Clamp01(t / 0.06f); yield return null; }
            var go = b.gameObject;
            ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerUpHandler);
            Log($"CLICK {what} t={Time.time:0.00}");
            _ptrTo = null; // 押したら止める（ボタンは使い回されるので、画面が変わると別のボタンになって位置が変わる）
            if (instead != null) instead(); else ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerClickHandler);
            if (go != null) ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerExitHandler);
            for (float t = 0; t < 0.12f; t += Time.deltaTime) { _press = 1f - Mathf.Clamp01(t / 0.12f); yield return null; }
            _press = 0f;
        }

        IEnumerator Click(string label, Action instead = null, float move = 0.6f, float hover = 0.4f) => Press(FindButton(label), label, instead, move, hover);

        // ---------------- 時間 ----------------
        static IEnumerator Wait(float sec) { for (float t = 0; t < sec; t += Time.deltaTime) yield return null; }

        IEnumerator Until(Func<bool> cond, float timeout, string what)
        {
            float t = 0;
            while (!cond() && t < timeout) { t += Time.deltaTime; yield return null; }
            if (!cond()) Fail("timeout: " + what);
        }

        IEnumerator UntilState(LabState s, float timeout = 40f)
        {
            yield return Until(() => _app.Sm.State == s && !_app.Transitioning, timeout, "state " + s + " (now " + _app.Sm.State + ")");
        }

        readonly List<(float at, TaskCompletionSource<bool> tcs)> _timers = new List<(float, TaskCompletionSource<bool>)>();

        /// <summary>ゲームの時間で待つ Task（録画では 1 コマ = 1/30 秒なので、実時間の Task.Delay は使わない）。</summary>
        Task GameDelay(float sec)
        {
            var tcs = new TaskCompletionSource<bool>();
            _timers.Add((Time.time + sec, tcs));
            return tcs.Task;
        }

        // ---------------- 本体 ----------------
        IEnumerator Start()
        {
            _app = FindFirstObjectByType<LabApp>();
            _ui = FindFirstObjectByType<LabUI>();
            Directory.CreateDirectory(OutputDir);
            Time.captureFramerate = Fps;
            LabTime.Recording = true;
            var go = new GameObject("RecordCamera");
            _cam = go.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.fieldOfView = BaseFov;
            _cam.nearClipPlane = 0.03f;
            _cam.farClipPlane = 200f;
            _cam.aspect = (float)Width / Height;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.62f, 0.70f, 0.78f);
            var main = _app.Origin != null ? _app.Origin.Camera : null;
            if (main != null) { _cam.clearFlags = main.clearFlags; _cam.backgroundColor = main.backgroundColor; _cam.cullingMask = main.cullingMask; }
            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            _tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            BuildPointer();
            BuildFade();
            yield return null;
            yield return null;
            Log($"time: captureFramerate={Time.captureFramerate} dt={Time.deltaTime:0.0000} unscaledDt={Time.unscaledDeltaTime:0.0000}");
            bool ok = true;
            var run = Run();
            while (true)
            {
                object cur;
                try { if (!run.MoveNext()) break; cur = run.Current; }
                catch (Exception e) { Log("EXCEPTION " + e); ok = false; break; }
                yield return cur;
            }
            if (_clipDir != null) End();
            WriteChapters();
            Log(ok && !_failed ? "RECORD_OK" : "RECORD_FAILED");
            File.WriteAllText(Path.Combine(OutputDir, "record_log.txt"), _log.ToString(), Encoding.UTF8);
            ExitCode = ok && !_failed ? 0 : 1;
            Finished = true;
        }

        void Update()
        {
            for (int i = _timers.Count - 1; i >= 0; i--)
                if (Time.time >= _timers[i].at) { var t = _timers[i].tcs; _timers.RemoveAt(i); t.TrySetResult(true); }
        }

        void LateUpdate()
        {
            ApplyCamera();
            UpdatePointer();
            UpdateFade();
            if (_clipDir == null) return;
            _tick++;
            if (PreviewEvery > 0 && (_tick - 1) % PreviewEvery != 0) return;
            Canvas.ForceUpdateCanvases();
            var preview = _ui != null ? _ui.Product : null;
            if (preview != null) preview.RenderNow();
            _cam.targetTexture = _rt;
            _cam.Render();
            _cam.targetTexture = null;
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_clipDir, $"f_{_frame++:00000}.jpg"), _tex.EncodeToJPG(94));
        }

        // ---------------- 暗転（アプリの暗転は利用者の目の前の板なので、録画のカメラにも同じ暗さを重ねる） ----------------
        Material _fadeMat;
        GameObject _fadeQuad;

        void BuildFade()
        {
            _fadeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _fadeQuad.name = "RecFade";
            Destroy(_fadeQuad.GetComponent<Collider>());
            _fadeMat = new Material(Shader.Find("Sprites/Default")) { color = new Color(0, 0, 0, 0) };
            _fadeQuad.GetComponent<MeshRenderer>().sharedMaterial = _fadeMat;
            _fadeQuad.transform.SetParent(_cam.transform, false);
            _fadeQuad.transform.localPosition = new Vector3(0, 0, 0.05f);
            _fadeQuad.transform.localScale = new Vector3(1f, 1f, 1f);
            _fadeQuad.SetActive(false);
        }

        void UpdateFade()
        {
            float a = _app.Fader != null ? _app.Fader.Alpha : 0f;
            // 組み立ての仕上げの青白い光は、Quest の板と同じ色と不透明度で写す
            var flash = _app.Fader != null ? _app.Fader.FlashColor : default;
            if (a <= 0.001f && flash.a > 0.001f) { _fadeQuad.SetActive(true); _fadeMat.color = flash; return; }
            _fadeQuad.SetActive(a > 0.001f);
            // 色の混ぜ合わせは明るさの直線の空間で行われるので、見た目の暗さが時間に比例するよう 2.2 乗で直す
            _fadeMat.color = new Color(0, 0, 0, 1f - Mathf.Pow(1f - Mathf.Clamp01(a), 2.2f));
        }

        /// <summary>空でなければ、実験場の場面を向きを変えて大きな静止画で書き出し、そこで終わる（-ilabRecordStills。動画は撮らない）。</summary>
        public string StillDir;

        /// <summary>保存した発明（.json）の 3D を書き出す先の組。応募資料の「その他の発明品」を今の部品の形で作るため（-ilabRecordGlb 入力.json,出力.glb;…）。</summary>
        public string GlbJobs;

        void WriteGlbs()
        {
            foreach (var job in (GlbJobs ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = job.Split(',');
                var o = JObject.Parse(File.ReadAllText(p[0]));
                var report = DnaJson.Parse((o["current"] ?? o).ToString());
                if (report.Dna == null) { Fail("glb: cannot read " + p[0] + " " + string.Join(" / ", report.Errors)); continue; }
                var r = ProductExport.Export(report.Dna, _app.Assets);
                if (r.Glb == null) { Fail("glb: " + report.Dna.Name + " " + string.Join(" / ", r.Warnings)); continue; }
                File.WriteAllBytes(p[1], r.Glb);
                Log($"GLB {report.Dna.Name} {r.Glb.Length / 1024} KB -> {p[1]}");
            }
        }

        /// <summary>研究室の全景を、いくつかの向きから大きな静止画（2560×1440）にする（スライドの IMPOSSIBLE LAB のページの背景）。操作パネルは隠す。</summary>
        void WriteRoomStills()
        {
            Directory.CreateDirectory(StillDir);
            var c = _app.DisplayPoint.position; c.y = 0f;
            var shots = new (string name, Vector3 eye, Vector3 at, float fov)[]
            {
                ("room_a", new Vector3(-3.4f, 1.55f, -6.6f), new Vector3(1.1f, 1.75f, 0f), 58f),
                ("room_b", new Vector3(-2.2f, 1.5f, -5.6f), new Vector3(-1.6f, 1.7f, 0f), 62f),
                ("room_c", new Vector3(-4.8f, 1.6f, -5.0f), new Vector3(-0.6f, 1.7f, 0.6f), 62f),
                ("room_d", new Vector3(3.6f, 1.6f, -6.2f), new Vector3(-1.4f, 1.8f, 0f), 58f),
                ("room_e", new Vector3(0f, 1.6f, -6.8f), new Vector3(-1.6f, 1.9f, 0f), 60f),
                ("room_f", new Vector3(-5.6f, 3.6f, -5.6f), new Vector3(-0.8f, 1.0f, 0.4f), 58f),
                // 発明台を右の 3 分の 1 に寄せた向き（左下に大きな文字を載せるため）
                ("room_g", new Vector3(-2.2f, 1.5f, -6.4f), new Vector3(-2.6f, 1.75f, 0f), 60f),
                ("room_h", new Vector3(-2.6f, 1.5f, -6.2f), new Vector3(-3.4f, 1.75f, 0f), 62f),
                ("room_i", new Vector3(1.4f, 1.55f, -6.6f), new Vector3(-2.4f, 1.8f, 0f), 60f),
                ("room_j", new Vector3(-0.6f, 1.55f, -7.0f), new Vector3(-2.6f, 1.8f, 0f), 58f),
            };
            float aspect = _cam.aspect, fov0 = _cam.fieldOfView;
            bool consoleOn = _app.ConsoleRoot != null && _app.ConsoleRoot.gameObject.activeSelf;
            if (consoleOn) _app.ConsoleRoot.gameObject.SetActive(false);
            foreach (var s in shots)
            {
                var pose = Look(c + s.eye, c + s.at, s.fov);
                SaveStill(s.name, pose, 2560, 1440);
            }
            if (consoleOn) _app.ConsoleRoot.gameObject.SetActive(true);
            _cam.aspect = aspect; _cam.fieldOfView = fov0;
        }

        void SaveStill(string name, Pose pose, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            _cam.aspect = (float)w / h;
            _cam.transform.SetPositionAndRotation(pose.P, pose.R);
            _cam.fieldOfView = pose.F;
            _cam.targetTexture = rt;
            _cam.Render();
            _cam.targetTexture = null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(StillDir, name + ".png"), tex.EncodeToPNG());
            Log($"STILL {name} eye={pose.P:F2} fov={pose.F:0}");
            Destroy(rt); Destroy(tex);
        }

        /// <summary>実験場の人と発明を、いくつかの向きから大きな静止画にする。head は人の頭のてっぺん。</summary>
        void WriteStills(Vector3 head, string prefix = "")
        {
            Directory.CreateDirectory(StillDir);
            var foot = head - new Vector3(0f, RainSimulator.BodyHeight, 0f);
            // 目の位置と見る先（人の足元からの位置）、縦の画角、画像の大きさ
            var shots = new (string name, Vector3 eye, Vector3 at, float fov, int w, int h)[]
            {
                // 応募資料の表紙用の縦長（幅 169.6mm・高さ 210mm）。人の左の真横から見上げ、傘と人を中央に置く。下の端に地平線と床が入る高さ
                ("p37", new Vector3(3.4f, 0.7f, 0f), new Vector3(0f, 1.443f, -0.03f), 37f, 2400, 2972),
                ("p39", new Vector3(3.4f, 0.7f, 0f), new Vector3(0f, 1.443f, -0.03f), 39f, 2400, 2972),
                ("p41", new Vector3(3.4f, 0.7f, 0f), new Vector3(0f, 1.443f, -0.03f), 41f, 2400, 2972),
                ("p39r", new Vector3(3.4f, 0.7f, 0f), new Vector3(0f, 1.443f, -0.12f), 39f, 2400, 2972),
                // 実験場の出口（空と木）を後ろに置く向き。人の前から見上げる
                ("a39", new Vector3(-0.9f, 0.7f, -3.4f), new Vector3(0f, 1.443f, 0f), 39f, 2400, 2972),
                ("b39", new Vector3(-0.3f, 0.6f, -3.4f), new Vector3(0f, 1.443f, 0f), 39f, 2400, 2972),
                ("c39", new Vector3(0.4f, 0.6f, -3.4f), new Vector3(0f, 1.443f, 0f), 39f, 2400, 2972),
                ("d39", new Vector3(1.2f, 0.65f, -3.2f), new Vector3(0f, 1.443f, 0f), 39f, 2400, 2972),
                ("e39", new Vector3(2.1f, 0.7f, -2.7f), new Vector3(0f, 1.443f, 0f), 39f, 2400, 2972),
            };
            float aspect = _cam.aspect, fov0 = _cam.fieldOfView;
            var p0 = _cam.transform.position; var r0 = _cam.transform.rotation;
            // 操作パネルは利用者の手元の板なので、静止画では隠す（撮ったら戻す）
            bool consoleOn = _app.ConsoleRoot != null && _app.ConsoleRoot.gameObject.activeSelf;
            if (consoleOn) _app.ConsoleRoot.gameObject.SetActive(false);
            // 人の横の説明の札も隠す（真横からは薄い板に見えるため）
            var zoneLabel = _app.RainLab.MannequinHeadTop != null && _app.RainLab.MannequinHeadTop.parent != null ? _app.RainLab.MannequinHeadTop.parent.Find("ZoneLabel") : null;
            bool labelOn = zoneLabel != null && zoneLabel.gameObject.activeSelf;
            if (labelOn) zoneLabel.gameObject.SetActive(false);
            // 濡れを数える筒（うすい橙）も隠す
            var zone = _app.RainLab.WetZone;
            bool zoneOn = zone != null && zone.enabled;
            if (zoneOn) zone.enabled = false;
            foreach (var s in shots) SaveStill(prefix + s.name, Look(foot + s.eye, foot + s.at, s.fov), s.w, s.h);
            if (consoleOn) _app.ConsoleRoot.gameObject.SetActive(true);
            if (labelOn) zoneLabel.gameObject.SetActive(true);
            if (zoneOn) zone.enabled = true;
            _cam.aspect = aspect; _cam.fieldOfView = fov0;
            _cam.transform.SetPositionAndRotation(p0, r0);
        }

        void Log(string s) { _log.AppendLine(s); Debug.Log("[ILAB_RECORD] " + s); }
        void Fail(string s) { _failed = true; Log("FAIL " + s); }

        // ================= 撮る流れ =================
        IEnumerator Run()
        {
            yield return Wait(1f);
            if (_app.GuideActive) _app.EndGuide();
            _app.SetDesignServiceForVerify(new ReplayDesignService(DesignJson, this));
            _app.ProxyOnline = true;
            _app.VerifyHoldsPc = true;
            var library = new StubLibrary { Saved = body => File.WriteAllText(Path.Combine(OutputDir, "publish-body.json"), body, new UTF8Encoding(false)) };
            _app.SetLibraryTransportForVerify(library);
            _app.Notify();
            yield return Wait(0.5f);
            var spot = _app.WorkshopPlayerSpot;
            Log($"layout spot={spot.position:F2} fwd={spot.forward:F2} display={_app.DisplayPoint.position:F2} console={_app.ConsoleRoot.position:F2} panel={Panel.position:F2} fwd={Panel.forward:F2} rect={PanelRect?.rect} scale={PanelRect?.lossyScale:F4}");
            Log($"layout rainSpot={_app.RainLab.PlayerSpot.position:F2} fwd={_app.RainLab.PlayerSpot.forward:F2} head={(_app.RainLab.MannequinHeadTop != null ? _app.RainLab.MannequinHeadTop.position : Vector3.zero):F2}");

            Log("echo: " + LabUI.BreakJaLong(RequestText).Replace('\n', '/'));
            Log($"head eye={HeadPos:F2} fwd={_app.Origin.Camera.transform.forward:F2}");

            WriteGlbs();
            if (!string.IsNullOrEmpty(StillDir)) WriteRoomStills();

            // ========== 1 話しかけて頼む ==========
            Shot(t => PanelWhole(), 0f);
            yield return Wait(0.3f);
            Begin("ask");
            yield return Wait(0.9f);
            // 左の入力欄と、真ん中の計器に寄る
            Shot(t => PanelRegion(30f, 40f, 980f, 700f, 0f, 1.08f), 1.4f);
            yield return Click("話す", () => { _app.VoiceTarget = "request"; _app.Voice = LabApp.VoiceState.Recording; _app.Notify(); });
            HidePointer();
            yield return Wait(2.4f);
            yield return Click("止める", () => { _app.Voice = LabApp.VoiceState.Transcribing; _app.Notify(); }, move: 0.35f, hover: 0.25f);
            HidePointer();
            yield return Wait(1.0f);
            _app.Voice = LabApp.VoiceState.Idle;
            _app.SetRequestText(RequestText);
            _app.Notify();
            yield return Wait(1.6f);
            Shot(t => PanelWhole(), 1.3f);
            yield return Wait(1.4f);
            Mark("ask");

            // ========== 2 AI が部品から組み立てる ==========
            yield return Click("AI に設計させる");
            HidePointer();
            yield return UntilState(LabState.AwaitingApproval, 30f);
            yield return Wait(1.4f);
            // 部品の役割：2つ目の部品を選ぶと、輪の中の試作品がその部品に寄る
            var part = FindButtonByName("ExplainPart", 1);
            if (part != null) yield return Press(part, "explain part 2");
            HidePointer();
            yield return Wait(2.0f);
            yield return Click("承認して組み立てる");
            HidePointer();
            yield return Wait(0.5f);
            End();
            // 発明台：ロボットの腕と発明台の全体が入り、パネルは写らない向きから。ゆっくり寄る（動画では、ここを重ねてつなぐ）
            var ped = PedestalPose();
            var pedAt = _app.DisplayPoint.position + Vector3.up * 0.2f;
            Shot(t => Look(ped.P + (pedAt - ped.P).normalized * Mathf.Min(t, 10f) * 0.05f, pedAt), 0f);
            Begin("build");
            yield return UntilState(LabState.Editing, 40f);
            yield return Wait(2.2f);
            Mark("build");
            End();

            // ========== 3 部品を選んで編集する：部品を選ぶと、真ん中の試作品がその部品に寄る ==========
            LogParts("before edit");
            Shot(t => PanelWhole(), 0f);
            yield return Wait(0.3f);
            Begin("edit");
            yield return Wait(0.9f);
            // 真ん中の試作品と、右の「部品」に寄る
            Shot(t => PanelRegion(486f, 64f, 1100f, 560f, 0f, 1.06f), 1.3f);
            yield return Wait(0.3f);
            yield return Press(FindButtonByName("PartRow", 1), "part row 2"); // キャノピーに寄る
            HidePointer();
            yield return Wait(1.9f);
            yield return Press(FindButtonByName("Part_Prev"), "prev part"); // 本体
            yield return Wait(1.5f);
            yield return Press(FindButtonByName("Part_Prev"), "prev part", move: 0.25f, hover: 0.25f); // センサー（いちばん後ろの部品）
            yield return Wait(1.6f);
            // センサー（頭を追う目）の品番を、小型カメラにする（ライブラリーで、この品番の今の価格を Yahoo!ショッピングで調べる）
            var sel = _app.SelectedPart;
            var models = new List<string> { "" };
            if (sel != null) models.AddRange(PartModels.OfType(sel.Type).Select(m => m.Id));
            int from = sel != null ? models.IndexOf(sel.Model ?? "") : -1, to = models.IndexOf(EditModel);
            Log($"edit target {sel?.Id} {sel?.Type} model={sel?.Model} -> {EditModel} ({from} -> {to} of {models.Count})");
            if (from < 0 || to < 0) Fail("edit model not found: " + EditModel);
            else
            {
                int n = models.Count, fwd = (to - from + n) % n, back = (from - to + n) % n;
                string btn = fwd <= back ? "PartModel_Next" : "PartModel_Prev";
                int presses = Mathf.Min(fwd, back);
                for (int k = 0; k < presses; k++)
                {
                    yield return Press(FindButtonByName(btn), "model step " + (k + 1), move: k == 0 ? 0.6f : 0.12f, hover: k == 0 ? 0.35f : 0.1f);
                    yield return Wait(k == presses - 1 ? 0f : 0.06f);
                }
            }
            HidePointer();
            yield return Wait(2.6f);
            LogParts("after edit");
            Mark("edit");

            // ========== 4 試用して眺める：頭上に飛んでくるのを見上げ、光線でつかんで目の前で回す ==========
            yield return Click("全体を見る", move: 0.7f);
            HidePointer();
            Shot(t => PanelWhole(), 1.2f);
            yield return Wait(1.3f);
            var bench = Vector3.ProjectOnPlane(_app.DisplayPoint.position - HeadPos, Vector3.up).normalized; // 頭から発明台へ
            yield return Click("試用する");
            HidePointer();
            // 目の位置へ移り、発明台から浮き上がって頭上へ来る試作品を目で追う。頭上に来たら、覆いの前の縁と部屋が入る 40° ほど上を見る
            Func<float, Pose> lookUp = t =>
            {
                var c = ViewCenter();
                var flat = Vector3.ProjectOnPlane(c - HeadPos, Vector3.up);
                float ahead = Mathf.Max(0.55f, Vector3.Dot(flat, bench));
                return Look(HeadPos - bench * 0.04f, new Vector3(HeadPos.x, c.y, HeadPos.z) + bench * ahead, 64f);
            };
            // まず目の前に出る（アプリと同じ）。目の位置から試作品の全体を眺めて、パネルへ目を移し「頭の上で使う」を押す
            Shot(t => Look(HeadPos, Vector3.Lerp(ViewCenter(), Panel.position, 0.16f), 56f), 1.2f);
            yield return Wait(3.0f);
            Shot(t => PanelWhole(), 1.1f);
            yield return Wait(0.8f);
            Log($"trial front center={ViewCenter():F2} head={HeadPos:F2} panel={Panel.position:F2}");
            yield return Click("頭の上で使う");
            HidePointer();
            Shot(lookUp, 1.2f);
            yield return Wait(3.6f);
            Log($"trial overhead center={ViewCenter():F2} head={HeadPos:F2}");
            // 光線で覆いの下を指して、つかむ（アプリでは、指してグリップでつかむ）
            var vt = _app.View.transform;
            var grabLocal = vt.InverseTransformPoint(GrabPoint());
            yield return PointTo(() => vt != null ? vt.TransformPoint(grabLocal) : _ptrLast, 0.8f);
            yield return Wait(0.3f);
            for (float t = 0; t < 0.12f; t += Time.deltaTime) { _press = Mathf.Clamp01(t / 0.06f); yield return null; }
            _app.View.Held = true;
            Log($"GRAB t={Time.time:0.00}");
            // 目の前へ下ろす（全体が見える 1.6 m 先。右前のパネルと重ならないよう、少し左に）
            Vector3 c0 = ViewCenter(), p0 = vt.position;
            Quaternion r0 = vt.rotation;
            var right = Vector3.Cross(Vector3.up, bench).normalized;
            var hold = HeadPos + bench * 1.6f - right * 0.45f + Vector3.up * 0.02f;
            Shot(t => Look(HeadPos, ViewCenter(), 50f), 1.4f);
            for (float t = 0; t < 1.8f; t += Time.deltaTime)
            {
                float u = Ease(Mathf.Clamp01(t / 1.8f));
                vt.position = p0 + (Vector3.Lerp(c0, hold, u) - c0);
                yield return null;
            }
            // 回しながら眺める（横に 1 周弱、上から覗くように傾ける）
            var centerLocal = vt.InverseTransformPoint(ViewCenter());
            Shot(t => Look(HeadPos, hold, 50f), 0.6f);
            for (float t = 0; t < 5.4f; t += Time.deltaTime)
            {
                float u = Ease(Mathf.Clamp01(t / 5.4f));
                float yaw = 300f * u, tilt = 38f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 4.6f));
                vt.rotation = Quaternion.AngleAxis(-tilt, right) * Quaternion.AngleAxis(yaw, Vector3.up) * r0;
                vt.position += hold - vt.TransformPoint(centerLocal);
                yield return null;
            }
            yield return Wait(0.4f);
            // 放すと、頭上へ戻る
            _app.View.Held = false;
            for (float t = 0; t < 0.12f; t += Time.deltaTime) { _press = 1f - Mathf.Clamp01(t / 0.12f); yield return null; }
            _press = 0f;
            _ptrTo = null;
            HidePointer();
            Log($"RELEASE t={Time.time:0.00}");
            Shot(lookUp, 1.0f);
            yield return Wait(2.6f);
            // パネルに戻って止める（発明台に戻る）
            Shot(t => PanelWhole(), 1.4f);
            yield return Wait(1.6f);
            yield return Click("停止");
            HidePointer();
            yield return Wait(1.8f);
            Mark("trial");

            // ========== 5 仮想の実験場で試す：AI が出した実験の計画のまま、雨と風を強くする（強さは計算で選ぶ） ==========
            _app.TestConfig.Mode = LabModes.Reality;
            yield return Click("実験へ進む");
            HidePointer();
            yield return UntilState(LabState.ConfiguringTest, 20f);
            var (steps, rounds) = PickConditions();
            if (!string.IsNullOrEmpty(RevisionDir)) { rounds = Mathf.Max(1, RecordedRevisions); Log($"rounds={rounds} (recorded AI answers)"); }
            if (!string.IsNullOrEmpty(StillDir)) steps.Insert(0, ("intensity", 8)); // 表紙の静止画は、雨粒が見えるよう雨量を上げる（60 mm/h）
            yield return Wait(1.0f);
            // 右の「環境」で、雨と風を強くする
            Shot(t => PanelRegion(800f, 60f, 800f, 560f, 0f, 1.25f), 1.2f);
            yield return Wait(0.4f);
            bool first = true;
            foreach (var (key, n) in steps)
            {
                for (int k = 0; k < Mathf.Abs(n); k++)
                {
                    yield return Press(FindButtonByName("St_" + key + (n > 0 ? "_Next" : "_Prev")), key + (n > 0 ? " +1" : " -1"), move: first ? 0.6f : k == 0 ? 0.4f : 0.2f, hover: first ? 0.35f : 0.18f);
                    first = false;
                    yield return Wait(0.25f);
                }
            }
            Log($"plan {PlanText(_app.ActivePlan())}");
            yield return Wait(0.5f);
            Shot(t => PanelWhole(), 1.1f);
            yield return Wait(0.3f);
            // 人と覆いに雨が当たる様子（全身と覆いが入り、パネルは写らない）。暗転の中で場所が変わったコマで切り替え、少しずつ寄る
            var mHead = _app.RainLab.MannequinHeadTop != null ? _app.RainLab.MannequinHeadTop.position : _app.RainLab.PlayerSpot.position + new Vector3(0f, 1.75f, 4.5f);
            Func<float, Pose> rainShot = t =>
            {
                var at = mHead + new Vector3(0f, -0.5f, 0f);
                var eye = mHead + new Vector3(-0.9f, -0.3f, -3.5f);
                eye += (at - eye).normalized * Mathf.Min(t, 12f) * 0.04f;
                return Look(eye, at, 50f);
            };
            CutWhen(() => _app.InRainLab, rainShot);
            yield return Click("実験を始める");
            HidePointer();
            yield return Until(() => _app.InRainLab, 15f, "moved to rain lab");
            if (PanelInView(rainShot(0f))) Fail("rain shot shows the panel");
            yield return Until(() => !_app.Transitioning, 10f, "fade in");
            if (!string.IsNullOrEmpty(StillDir))
            {
                // 応募資料の表紙用：実験の途中で、向きを変えた大きな静止画を書き出して終わる
                // 雨粒の位置と人の動きが違う瞬間をいくつか撮って、選べるようにする
                float last = 0f;
                foreach (float at in new[] { 1.4f, 1.8f, 2.2f })
                {
                    yield return Wait(at - last);
                    last = at;
                    WriteStills(mHead, "t" + Mathf.RoundToInt(at * 10f) + "_");
                }
                yield break;
            }
            yield return Wait(4.6f);
            // パネルで、いまの計測を見る
            Shot(t => PanelWhole(), 1.4f);
            yield return Wait(3.2f);
            Mark("test");
            End();
            yield return UntilState(LabState.ReviewingResult, 60f);
            var r1 = _app.LastResult;
            Log($"RESULT rev{r1.Revision} passed={r1.Passed} coverage={r1.CoverageRatio:0.000}");

            // ========== 6 結果を見て直す ==========
            Shot(t => PanelWhole(), 0f);
            yield return Wait(0.4f);
            Begin("fix");
            yield return Wait(1.8f);
            { bool busy = true; for (float tf = 0f; busy && tf < 30f; tf += Time.deltaTime) { _app.FixesFor(r1, out busy, out _); if (busy) yield return null; } }
            var fixes = _app.FixesFor(r1);
            Log("fixes: " + string.Join(" / ", fixes.Select(f => f.Title + "（" + f.Detail + "）")));
            Log("hints: " + string.Join(" / ", _app.ImprovementHints(r1)));
            // 右の「次に変えるところ」に寄る
            Shot(t => PanelRegion(1040f, 60f, 560f, 560f, 0f, 1.3f), 1.3f);
            yield return Wait(1.6f);
            if (fixes.Count > 0)
            {
                int fi = Mathf.Max(0, fixes.FindIndex(f => f.PassesAll));
                yield return Press(FindButtonByName("Btn_この案で再実験", fi), "fix " + fixes[fi].Title);
                HidePointer();
                yield return Until(() => _app.Sm.State == LabState.RunningTest, 10f, "rerun");
                Shot(rainShot, 1.2f);
                yield return Wait(4.0f);
                End();
            }
            else
            {
                var hints = _app.ImprovementHints(r1).Where(h => h.Contains("「")).Take(2).ToList();
                int hi = Mathf.Max(0, hints.FindIndex(h => h.Contains("風上")));
                CutWhen(() => !_app.InRainLab, t => PanelWhole()); // 研究室に戻った（暗転の中の）コマで、パネル全体の構図に切り替える
                yield return Press(FindButtonByName("Btn_この依頼で改良", hi), "improve with request " + (hints.Count > hi ? hints[hi] : "?"));
                HidePointer();
                yield return UntilState(LabState.Editing, 20f);
                yield return Wait(0.8f);
                // 左下の「AI に改良を頼む」に寄る
                Shot(t => PanelRegion(30f, 330f, 1000f, 540f, 0f, 1.1f), 1.3f);
                yield return Wait(1.0f);
                yield return Click("頼む");
                HidePointer();
                yield return Until(() => _app.PendingRevision != null, 10f, "revision proposal");
                yield return Wait(2.2f);
                yield return Click("この案を使う");
                HidePointer();
                yield return Wait(1.4f);
                // 2 回目：同じ依頼をもう一度（下の「風上に寄せて」を押して頼む）
                for (int round = 2; round <= rounds; round++)
                {
                    yield return Click("風上に寄せて", move: 0.5f, hover: 0.3f);
                    yield return Wait(0.4f);
                    yield return Click("頼む", move: 0.4f, hover: 0.3f);
                    HidePointer();
                    yield return Until(() => _app.PendingRevision != null, 10f, "revision proposal " + round);
                    yield return Wait(1.6f);
                    yield return Click("この案を使う");
                    HidePointer();
                    yield return Wait(1.4f);
                }
                Log($"revision now Rev.{_app.Current.Current.Revision} windLead={_app.Current.Current.GetParameter("follow_head", "windLead", -1f):0.00}");
                // 直した版を、同じ条件でもう一度実験する（実験場で雨を防ぐところまで見せる）
                Shot(t => PanelWhole(), 1.2f);
                yield return Wait(0.4f);
                yield return Click("実験へ進む");
                HidePointer();
                yield return UntilState(LabState.ConfiguringTest, 20f);
                Log($"plan {PlanText(_app.ActivePlan())}");
                yield return Wait(1.0f);
                CutWhen(() => _app.InRainLab, rainShot);
                yield return Click("実験を始める");
                HidePointer();
                yield return Until(() => _app.InRainLab, 15f, "moved to rain lab (rerun)");
                yield return Until(() => !_app.Transitioning, 10f, "fade in (rerun)");
                yield return Wait(4.5f);
                End();
            }
            yield return UntilState(LabState.ReviewingResult, 60f);
            var r2 = _app.LastResult;
            Log($"RESULT rev{r2.Revision} passed={r2.Passed} coverage={r2.CoverageRatio:0.000}");
            if (r2.CoverageRatio < RainExperimentResult.SuccessCoverage) Fail("the fixed revision did not pass");
            Shot(t => PanelWhole(), 0f);
            yield return Wait(0.3f);
            Begin("fix");
            yield return Wait(3.4f);
            Mark("fix");

            // ========== 7 ライブラリーに公開する ==========
            yield return Click("保存する");
            HidePointer();
            yield return UntilState(LabState.Saved, 20f);
            library.InventionId = _app.Current.Current.Id; library.Name = _app.Current.Current.Name; library.Revision = _app.Current.Current.Revision;
            yield return Wait(1.2f);
            yield return Click("発明ライブラリーに公開する");
            HidePointer();
            yield return Until(() => _app.Publish == PublishStep.Confirm, 5f, "publish confirm");
            _app.SetPublishAnonymous(false);
            _app.SetPublishName("あおい");
            _app.Notify();
            yield return Wait(1.6f);
            yield return Click("同意の確認へ進む");
            HidePointer();
            yield return Until(() => _app.Publish == PublishStep.Consent, 5f, "publish consent");
            // 右の「公開する内容」と「製品にするときの希望」に寄る
            Shot(t => PanelRegion(1040f, 60f, 560f, 640f, 0f, 1.12f), 1.3f);
            yield return Wait(1.6f);
            var royalty = FindButtonByName("PubTerms_" + PublishTerms.Royalty);
            if (royalty != null) yield return Press(royalty, "terms royalty");
            yield return Wait(0.9f);
            Shot(t => PanelWhole(), 1.2f);
            yield return Wait(0.5f);
            yield return Click("同意して公開する");
            HidePointer();
            yield return Until(() => _app.Publish == PublishStep.None && _app.MineFor(library.InventionId) != null, 20f, "published");
            // 右の「発明ライブラリー 公開中」に寄る
            Shot(t => PanelRegion(1040f, 60f, 560f, 560f, 0f, 1.15f), 1.3f);
            yield return Wait(2.8f);
            Mark("publish");
            yield return Wait(0.6f);
            End();
        }

        Vector3 HeadPos => _app.Origin.Camera.transform.position;

        /// <summary>試作品の見た目の真ん中（世界）。</summary>
        Vector3 ViewCenter()
        {
            var b = ViewBounds();
            return b.HasValue ? b.Value.center : (_app.View != null ? _app.View.transform.position : HeadPos);
        }

        Bounds? ViewBounds()
        {
            if (_app.View == null) return null;
            Bounds? all = null;
            foreach (var r in _app.View.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (all.HasValue) { var x = all.Value; x.Encapsulate(r.bounds); all = x; } else all = r.bounds;
            }
            return all;
        }

        /// <summary>つかむ点：覆いの下面の真ん中（頭の側に少し寄せる）。</summary>
        Vector3 GrabPoint()
        {
            var b = ViewBounds();
            if (!b.HasValue) return ViewCenter();
            var c = b.Value.center;
            return new Vector3(c.x, b.Value.min.y + 0.02f, c.z);
        }

        void LogParts(string when)
        {
            var dna = _app.Current?.Current;
            if (dna == null) return;
            Log($"parts {when} Rev.{dna.Revision}: " + string.Join(" / ", dna.Parts.Select(p => $"{p.Id}:{p.Type}:{p.ShapeOrDefault}:{p.MaterialOrDefault}:{p.Model}")));
        }

        static string PlanText(ExperimentPlan p) => p == null ? "-" : string.Join(",", p.Modules.Select(m => m.Type + "(" + string.Join(" ", m.Params.Select(kv => kv.Key + "=" + kv.Value)) + ")"));

        /// <summary>
        /// AI が出した実験の計画（雨と風）の値を、画面の ◀ ▶ で変えられる幅で変えたとき、Rev.1 は目安（80 %）に届かず、
        /// 「風上に寄せて」を頼むと余裕をもって届く条件を、アプリと同じ計算（RainSimulator）で探す。
        /// 1 回の直しで届く条件を先に、なければ 2 回で届く条件を選ぶ（同じ回数なら、押す回数の少ないもの）。
        /// </summary>
        (List<(string key, int n)> steps, int rounds) PickConditions()
        {
            var dna = _app.Current.Current;
            InventionDna Revise(InventionDna d) { var pr = OfflineRevisionRules.Propose(d, "風上に寄せて"); var r = pr.Operations.Count > 0 ? RevisionEngine.Apply(d, pr) : null; return r != null && r.Success ? r.NewDna : null; }
            var rev2 = Revise(dna);
            var rev3 = rev2 != null ? Revise(rev2) : null;
            var basePlan = _app.ActivePlan();
            Log($"PLAN scenario={basePlan?.Scenario} {PlanText(basePlan)}");
            var rain0 = basePlan?.Modules.FirstOrDefault(m => m.Type == "rain");
            var wind0 = basePlan?.Modules.FirstOrDefault(m => m.Type == "wind");
            if (rain0 == null || wind0 == null || rev2 == null) { Fail("the plan has no rain or wind, or no revision"); return (new List<(string, int)>(), 1); }
            float r0 = rain0.Get("intensity"), w0 = wind0.Get("speed"), d0 = wind0.Get("directionDeg");
            (int kr, int kw, int kd, int rounds, float a, float b) best = default;
            int bestCost = int.MaxValue;
            for (int kr = 0; kr <= 4; kr++)
                for (int kw = 0; kw <= 5; kw++)
                    for (int kd = -1; kd <= 1; kd++)
                    {
                        var plan = PlanEditor.Clone(basePlan);
                        plan.Modules.First(m => m.Type == "rain").Params["intensity"] = r0 + 5f * kr;
                        var wm = plan.Modules.First(m => m.Type == "wind");
                        wm.Params["speed"] = w0 + kw;
                        wm.Params["directionDeg"] = Mathf.Repeat(d0 + 45f * kd, 360f);
                        float a = new RainSimulator(dna, plan.ToConfig()).RunToEnd().CoverageRatio;
                        if (a > RainExperimentResult.SuccessCoverage - 0.08f) continue;
                        float b = new RainSimulator(rev2, plan.ToConfig()).RunToEnd().CoverageRatio;
                        float c = rev3 != null ? new RainSimulator(rev3, plan.ToConfig()).RunToEnd().CoverageRatio : -1f;
                        Log($"PROBE rain={r0 + 5f * kr} wind={w0 + kw} dir={Mathf.Repeat(d0 + 45f * kd, 360f)} rev1={a:0.000} rev2={b:0.000} rev3={c:0.000}");
                        int rounds = b >= RainExperimentResult.SuccessCoverage + 0.03f ? 1 : c >= RainExperimentResult.SuccessCoverage + 0.03f ? 2 : 0;
                        if (rounds == 0) continue;
                        int cost = rounds * 100 + kr + kw + Mathf.Abs(kd) * 2;
                        float gain = (rounds == 1 ? b : c) - a;
                        if (cost < bestCost || (cost == bestCost && gain > (best.rounds == 1 ? best.b : best.b) - best.a)) { bestCost = cost; best = (kr, kw, kd, rounds, a, rounds == 1 ? b : c); }
                    }
            if (bestCost == int.MaxValue) { Fail("no conditions where the revisions reach the target"); return (new List<(string, int)> { ("speed", 2) }, 2); }
            Log($"CONDITIONS rain+{best.kr} wind+{best.kw} dir{best.kd:+0;-0;0} rounds={best.rounds} rev1={best.a:0.000} after={best.b:0.000}");
            var list = new List<(string, int)>();
            if (best.kr != 0) list.Add(("intensity", best.kr));
            if (best.kw != 0) list.Add(("speed", best.kw));
            if (best.kd != 0) list.Add(("directionDeg", best.kd));
            return (list, best.rounds);
        }

        /// <summary>記録した AI の改良の応答の数（頼む回数）。記録を使わないときは 0。</summary>
        int RecordedRevisions
        {
            get
            {
                int n = 0;
                if (!string.IsNullOrEmpty(RevisionDir)) while (File.Exists(Path.Combine(RevisionDir, $"revise{n + 1}_response.json"))) n++;
                return n;
            }
        }

        /// <summary>記録した AI の応答を、段階ごとに少し待ちながら返す（AI は呼ばない）。改良は、記録があればそれ、なければオフラインの改良ルール。</summary>
        sealed class ReplayDesignService : IInventionDesignService
        {
            readonly string _json;
            readonly DemoRecorder _rec;
            int _revisions;
            public ReplayDesignService(string json, DemoRecorder rec) { _json = json; _rec = rec; }
            public string DisplayName => "AI（Claude）";
            public async Task<DesignOutcome> GenerateAsync(string requestText, IProgress<DesignStage> progress, CancellationToken ct)
            {
                progress?.Report(DesignStage.IntentAnalysis);
                await _rec.GameDelay(1.0f);
                progress?.Report(DesignStage.FeatureSelection);
                await _rec.GameDelay(1.0f);
                progress?.Report(DesignStage.PartDesign);
                await _rec.GameDelay(1.2f);
                var o = ProxyProtocol.ParseDesign(200, _json, null);
                if (o.Status == DesignStatus.Success) { progress?.Report(DesignStage.Assembly); await _rec.GameDelay(0.6f); }
                return o;
            }
            public async Task<RevisionOutcome> ReviseAsync(InventionDna current, RainExperimentResult lastExperiment, string requestText, CancellationToken ct)
            {
                await _rec.GameDelay(1.2f);
                if (!string.IsNullOrEmpty(_rec.RevisionDir))
                {
                    _revisions++;
                    string request = ProxyProtocol.ReviseRequestJson(current, lastExperiment, requestText);
                    File.WriteAllText(Path.Combine(_rec.OutputDir, $"revise{_revisions}_request.json"), request, new UTF8Encoding(false));
                    string answer = Path.Combine(_rec.RevisionDir, $"revise{_revisions}_response.json"), asked = Path.Combine(_rec.RevisionDir, $"revise{_revisions}_request.json");
                    if (!File.Exists(answer)) { _rec.Fail($"no recorded AI answer for revision {_revisions}"); return new RevisionOutcome { Status = DesignStatus.Unsupported, Message = "記録した応答がありません" }; }
                    if (!File.Exists(asked) || File.ReadAllText(asked) != request) _rec.Fail($"revision {_revisions}: the request differs from the recorded one");
                    var recorded = ProxyProtocol.ParseRevision(200, File.ReadAllText(answer), null);
                    _rec.Log($"AI REVISION {_revisions}: {recorded.Status} {recorded.Message} / " + (recorded.Proposal == null ? "" : string.Join(" / ", recorded.Proposal.Notes)));
                    return recorded;
                }
                var proposal = OfflineRevisionRules.Propose(current, requestText ?? "");
                return proposal.Operations.Count == 0
                    ? new RevisionOutcome { Status = DesignStatus.Unsupported, Proposal = proposal, Message = "対応できません" }
                    : new RevisionOutcome { Status = DesignStatus.Success, Proposal = proposal, Message = proposal.Summary };
            }
        }

        /// <summary>発明ライブラリーの PC の代わり：公開を受け取って、公開中として返す。</summary>
        sealed class StubLibrary : ILibraryTransport
        {
            public string InventionId, Name, LastBody;
            public int Revision = 1;
            /// <summary>送られた公開データ（サイトの録画で、同じ発明をライブラリーに並べるために書き出す）。</summary>
            public Action<string> Saved;
            const string Id = "p-record00001";
            public Task<(long code, string body, string transportError)> SendAsync(string method, string path, string json, int timeoutSec)
            {
                (long, string, string) r;
                if (method == "POST" && path == "/library") { LastBody = json; Saved?.Invoke(json); r = (201, new JObject { ["status"] = "ok", ["id"] = Id, ["created"] = true }.ToString(Newtonsoft.Json.Formatting.None), null); }
                else if (method == "GET" && path == "/library/mine") r = (200, Mine(), null);
                else r = (404, new JObject { ["status"] = "error", ["message"] = "not found" }.ToString(), null);
                return Task.FromResult(r);
            }
            string Mine()
            {
                if (LastBody == null) return new JObject { ["items"] = new JArray() }.ToString();
                var item = new JObject
                {
                    ["id"] = Id, ["inventionId"] = InventionId, ["revision"] = Revision, ["name"] = Name, ["status"] = "open",
                    ["withdrawnBy"] = null, ["wants"] = new JObject { ["vr"] = 0, ["site"] = 0 }, ["tried"] = 0, ["considering"] = 0, ["adoptions"] = new JArray(),
                };
                return new JObject { ["items"] = new JArray(item) }.ToString(Newtonsoft.Json.Formatting.None);
            }
        }
    }
}
