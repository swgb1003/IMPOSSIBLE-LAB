using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace ImpossibleLab
{
    /// <summary>
    /// AI設計プロキシの接続先。既定は http://127.0.0.1:8787（PC側で `adb reverse tcp:8787 tcp:8787` を実行して USB 経由で接続）。
    /// persistentDataPath/proxy.json（{"url": "...", "token": "...", "enabled": true}）で上書きできる。APIキーはここに置かない。
    /// </summary>
    public sealed class ProxyConfig
    {
        public string Url = "http://127.0.0.1:8787";
        public string Token = "";
        public bool Enabled = true;
        public float TimeoutSec = 100f;

        public static ProxyConfig Load(string persistentDataPath)
        {
            var c = new ProxyConfig();
            try
            {
                string path = Path.Combine(persistentDataPath, "proxy.json");
                if (!File.Exists(path)) return c;
                var o = JObject.Parse(File.ReadAllText(path));
                string url = o.Value<string>("url");
                if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https"))
                    c.Url = u.ToString().TrimEnd('/');
                c.Token = o.Value<string>("token") ?? "";
                c.Enabled = o.Value<bool?>("enabled") ?? true;
            }
            catch (Exception e) { Debug.LogWarning("[ImpossibleLab] proxy.json を読めません: " + e.Message); }
            return c;
        }

        /// <summary>サーバーへの要求に、トークンと通信の取り決めの版・アプリの版を付ける（SERVICE_READINESS 17）。</summary>
        public void Sign(UnityWebRequest req)
        {
            if (!string.IsNullOrEmpty(Token)) req.SetRequestHeader("x-ilab-token", Token);
            req.SetRequestHeader(ProxyProtocol.VersionHeader, ProxyProtocol.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
            req.SetRequestHeader(ProxyProtocol.AppVersionHeader, Application.version);
        }
    }

    /// <summary>Claude（プロキシ経由）で設計・改良する。AIの出力は必ず DnaJson / RevisionEngine で検証してから使う。</summary>
    public sealed class ProxyDesignService : IInventionDesignService
    {
        readonly ProxyConfig _cfg;
        public ProxyDesignService(ProxyConfig cfg) { _cfg = cfg; }

        public string DisplayName => "AI（Claude）";

        /// <summary>設計中に、届いた部品で作った形を受け取る（設計中の画面に見せる。2026-12-07。SERVICE_READINESS 105）。</summary>
        public Action<InventionDna> OnPartial;

        public async Task<DesignOutcome> GenerateAsync(string requestText, IProgress<DesignStage> progress, CancellationToken ct)
        {
            var err = RequestRules.Check(requestText);
            if (err != null) return new DesignOutcome { Status = DesignStatus.InvalidInput, Message = err };
            progress?.Report(DesignStage.IntentAnalysis);
            // 部品ごとに受け取る入口を先に使う。古いプロキシ（入口が無い）やつながらないときは、今までの入口で頼む
            var streamed = await StreamDesignAsync(requestText, progress, ct);
            if (streamed != null)
            {
                if (streamed.Status == DesignStatus.Success) { progress?.Report(DesignStage.PartDesign); progress?.Report(DesignStage.Assembly); }
                return streamed;
            }
            var (code, body, transport) = await PostAsync("/v1/design", ProxyProtocol.DesignRequestJson(requestText), ct,
                onSent: () => progress?.Report(DesignStage.FeatureSelection));
            progress?.Report(DesignStage.PartDesign);
            var outcome = ProxyProtocol.ParseDesign(code, body, transport);
            if (outcome.Status == DesignStatus.Success) progress?.Report(DesignStage.Assembly);
            return outcome;
        }

        /// <summary>
        /// POST /v1/design/stream：届いた部品から順に OnPartial に渡し、最後の答えを今までと同じく読む。
        /// 入口が無い（404）・つながらないときは null（呼び出し側が今までの入口で頼む）。途中で切れたときは失敗として返す
        /// （頼み直すと、AI にもう一度料金がかかるため）。
        /// </summary>
        async Task<DesignOutcome> StreamDesignAsync(string requestText, IProgress<DesignStage> progress, CancellationToken ct)
        {
            if (!_cfg.Enabled) return null;
            var reader = new DesignStreamReader();
            var handler = new StreamHandler(text =>
            {
                if (!reader.Push(text)) return;
                if (reader.PartCount == 1) progress?.Report(DesignStage.PartDesign);
                var preview = reader.Preview();
                if (preview != null) OnPartial?.Invoke(preview);
            });
            using (var req = new UnityWebRequest(_cfg.Url + "/v1/design/stream", UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(ProxyProtocol.DesignRequestJson(requestText))) { contentType = "application/json" };
                req.downloadHandler = handler;
                req.SetRequestHeader("Content-Type", "application/json");
                _cfg.Sign(req);
                req.timeout = Mathf.CeilToInt(_cfg.TimeoutSec);
                var tcs = new TaskCompletionSource<bool>();
                var op = req.SendWebRequest();
                progress?.Report(DesignStage.FeatureSelection);
                op.completed += _ => tcs.TrySetResult(true);
                using (ct.Register(() => { req.Abort(); tcs.TrySetCanceled(); }))
                    await tcs.Task;
                handler.Finish();
                if (reader.Flush()) { var p = reader.Preview(); if (p != null) OnPartial?.Invoke(p); }
                long code = req.responseCode;
                if (req.result == UnityWebRequest.Result.ConnectionError && !reader.Finished && reader.PartCount == 0)
                {
                    // 時間切れは、AI が考えている途中のことがあるので頼み直さない（料金が二重にかかる）。つながらないときだけ今までの入口へ
                    if (req.error != null && req.error.Contains("timed out")) return new DesignOutcome { Status = DesignStatus.Offline, Message = "AIの応答がタイムアウトしました" };
                    return null;
                }
                if (code == 404) return null;
                if (code != 200) return ProxyProtocol.ParseDesign(code, handler.Text, null);
                Debug.Log($"[ILAB] design stream: {reader.PartCount} parts before the full design");
                if (reader.DoneBody != null) return ProxyProtocol.ParseDesign(200, reader.DoneBody, null);
                if (reader.ErrorBody != null) return ProxyProtocol.ParseDesign(reader.ErrorStatus, reader.ErrorBody, null);
                return new DesignOutcome { Status = DesignStatus.Failed, Message = "AI の応答が途中で切れました。もう一度試してください" };
            }
        }

        /// <summary>届いた分から順に文字にして渡す（UTF-8 の 1 文字が 2 回に分かれて届いても崩れない）。全体の文字も残す（エラーの答えを読むため）。</summary>
        sealed class StreamHandler : DownloadHandlerScript
        {
            readonly Action<string> _onText;
            readonly Decoder _decoder = new UTF8Encoding(false).GetDecoder();
            readonly StringBuilder _all = new StringBuilder();
            public StreamHandler(Action<string> onText) : base(new byte[16 * 1024]) { _onText = onText; }
            public string Text => _all.ToString();

            protected override bool ReceiveData(byte[] data, int length)
            {
                if (data == null || length <= 0) return true;
                var chars = new char[_decoder.GetCharCount(data, 0, length)];
                int n = _decoder.GetChars(data, 0, length, chars, 0);
                if (n > 0)
                {
                    var s = new string(chars, 0, n);
                    if (_all.Length < 256 * 1024) _all.Append(s);
                    try { _onText(s); } catch (Exception e) { Debug.LogWarning("[ILAB] design stream read failed: " + e.Message); }
                }
                return true;
            }

            public void Finish()
            {
                var chars = new char[_decoder.GetCharCount(new byte[0], 0, 0, true)];
                int n = _decoder.GetChars(new byte[0], 0, 0, chars, 0, true);
                if (n > 0) { var s = new string(chars, 0, n); _all.Append(s); try { _onText(s); } catch (Exception) { } }
            }
        }

        /// <summary>設計のあとに、実験計画だけを頼む（POST /v1/plan）。検証を通った案と、使えなかった理由と、HTTP の状態（つながらなければ 0）を返す。</summary>
        public async Task<(List<ProposedPlan> plans, List<string> errors, long code)> PlanAsync(InventionDna dna, CancellationToken ct)
        {
            var plans = new List<ProposedPlan>(); var errors = new List<string>();
            var (code, body, transport) = await PostAsync("/v1/plan", ProxyProtocol.PlanRequestJson(dna), ct);
            var notes = new List<string>();
            ProxyProtocol.ParsePlanResponse(code, body, transport, dna, plans, errors, notes);
            // プロキシが指示文の決まりで直した・外した内容は記録に残す（画面には出さない）
            foreach (var n in notes) Debug.Log("[ILAB] plan rule: " + n);
            return (plans, errors, code);
        }

        public async Task<RevisionOutcome> ReviseAsync(InventionDna current, RainExperimentResult lastExperiment, string requestText, CancellationToken ct)
        {
            var err = RequestRules.Check(requestText);
            if (err != null) return new RevisionOutcome { Status = DesignStatus.InvalidInput, Message = err };
            var (code, body, transport) = await PostAsync("/v1/revise", ProxyProtocol.ReviseRequestJson(current, lastExperiment, requestText), ct);
            return ProxyProtocol.ParseRevision(code, body, transport);
        }

        /// <summary>プロキシが動いているか（GET /health、3 秒で打ち切り）。</summary>
        public async Task<bool> PingAsync()
        {
            if (!_cfg.Enabled) return false;
            using (var req = UnityWebRequest.Get(_cfg.Url + "/health"))
            {
                req.timeout = 3;
                var tcs = new TaskCompletionSource<bool>();
                req.SendWebRequest().completed += _ => tcs.TrySetResult(true);
                await tcs.Task;
                return req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
            }
        }

        /// <summary>音声（WAV）を文字にする（/v1/transcribe）。成功なら text、失敗なら error。</summary>
        public async Task<(string text, string error)> TranscribeAsync(byte[] wav, CancellationToken ct)
        {
            if (!_cfg.Enabled) return (null, "AI 接続が無効のため、声の入力は使えません");
            using (var req = new UnityWebRequest(_cfg.Url + "/v1/transcribe", UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(wav) { contentType = "audio/wav" };
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "audio/wav");
                _cfg.Sign(req);
                req.timeout = 60;
                var tcs = new TaskCompletionSource<bool>();
                req.SendWebRequest().completed += _ => tcs.TrySetResult(true);
                using (ct.Register(() => { req.Abort(); tcs.TrySetCanceled(); }))
                    await tcs.Task;
                if (req.result == UnityWebRequest.Result.ConnectionError) return (null, "声の入力はオンラインのときだけ使えます");
                try
                {
                    var o = JObject.Parse(req.downloadHandler?.text ?? "");
                    if (req.responseCode == 200 && o.Value<string>("status") == "ok") return (o.Value<string>("text") ?? "", null);
                    return (null, o.Value<string>("message") ?? $"声を文字にできませんでした：HTTP {req.responseCode}");
                }
                catch (Newtonsoft.Json.JsonException) { return (null, $"声を文字にできませんでした：HTTP {req.responseCode}"); }
            }
        }

        /// <summary>接続できないときだけ1回再試行する（AIへの再試行2回はプロキシ側SDKが行う）。</summary>
        async Task<(long code, string body, string transportError)> PostAsync(string path, string json, CancellationToken ct, Action onSent = null)
        {
            if (!_cfg.Enabled) return (0, null, "AI接続は無効に設定されています");
            (long, string, string) last = (0, null, null);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                last = await SendOnce(path, json, ct, attempt == 0 ? onSent : null);
                if (last.Item1 != 0) return last; // HTTP 応答があれば再試行しない
                // 少し待って送り直す（Unity のフレームで待つ）
                if (attempt == 0) await WaitSeconds(0.8f, ct);
            }
            return last;
        }

        /// <summary>Unity のフレームを進めながら待つ（続きは Unity の主スレッドで動く）。</summary>
        public static async Task WaitSeconds(float seconds, CancellationToken ct)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) { ct.ThrowIfCancellationRequested(); await Task.Yield(); }
        }

        async Task<(long, string, string)> SendOnce(string path, string json, CancellationToken ct, Action onSent)
        {
            using (var req = new UnityWebRequest(_cfg.Url + path, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)) { contentType = "application/json" };
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                _cfg.Sign(req);
                req.timeout = Mathf.CeilToInt(_cfg.TimeoutSec);
                var tcs = new TaskCompletionSource<bool>();
                var op = req.SendWebRequest();
                onSent?.Invoke();
                op.completed += _ => tcs.TrySetResult(true);
                using (ct.Register(() => { req.Abort(); tcs.TrySetCanceled(); }))
                    await tcs.Task;
                if (req.result == UnityWebRequest.Result.ConnectionError)
                    return (0, null, req.error != null && req.error.Contains("timed out") ? "AIの応答がタイムアウトしました" : "AIプロキシに接続できません");
                string body = req.downloadHandler?.text;
                return (req.responseCode, body, null);
            }
        }
    }
}
