using System.Threading;
using System.Threading.Tasks;
using ImpossibleLab.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace ImpossibleLab
{
    /// <summary>
    /// 音声フィードバック（読み上げ）：設計ができた・実験の結果・保存したときに、短い文を読み上げる（SpeechLines）。
    /// 声は PC のプロキシ（/v1/speak）が Windows の日本語の声で作る。PC とつながっていない・読み上げを切っているときは何もしない。
    /// 新しい文が来たら、読んでいる途中の文は止める。文は記録に残さない。
    /// </summary>
    public sealed class VoiceFeedback : MonoBehaviour
    {
        AudioSource _source;
        CancellationTokenSource _cts;
        ProxyConfig _cfg;
        /// <summary>最後に読み上げを頼んだ文（確かめ用）。</summary>
        public string LastText { get; private set; }

        public void Init(ProxyConfig cfg)
        {
            _cfg = cfg;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.9f;
        }

        public void Say(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || _cfg == null || !_cfg.Enabled) return;
            LastText = text;
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            _ = SpeakAsync(text, _cts.Token);
        }

        public void Stop()
        {
            _cts?.Cancel();
            if (_source != null) _source.Stop();
        }

        async Task SpeakAsync(string text, CancellationToken ct)
        {
            byte[] wav = null;
            using (var req = new UnityWebRequest(_cfg.Url + "/v1/speak", UnityWebRequest.kHttpVerbPOST))
            {
                var body = new Newtonsoft.Json.Linq.JObject { ["text"] = text }.ToString(Newtonsoft.Json.Formatting.None);
                req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body)) { contentType = "application/json" };
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(_cfg.Token)) req.SetRequestHeader("x-ilab-token", _cfg.Token);
                req.timeout = 25;
                var tcs = new TaskCompletionSource<bool>();
                req.SendWebRequest().completed += _ => tcs.TrySetResult(true);
                using (ct.Register(() => { req.Abort(); tcs.TrySetCanceled(); }))
                {
                    try { await tcs.Task; } catch (TaskCanceledException) { return; }
                }
                if (ct.IsCancellationRequested || this == null) return;
                if (req.result != UnityWebRequest.Result.Success || req.responseCode != 200)
                {
                    Debug.Log($"[ILAB] speech unavailable ({req.responseCode})"); // 文そのものは記録しない
                    return;
                }
                wav = req.downloadHandler.data;
            }
            if (!WavReader.TryRead(wav, out var samples, out int rate, out int channels)) { Debug.Log("[ILAB] speech: unreadable audio"); return; }
            var clip = AudioClip.Create("speech", samples.Length / channels, channels, rate, false);
            clip.SetData(samples, 0);
            if (_source.clip != null) Destroy(_source.clip);
            _source.clip = clip;
            _source.Play();
        }

        void OnDestroy() { _cts?.Cancel(); }
    }
}
