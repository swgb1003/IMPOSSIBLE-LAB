using System;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 読み上げる短い文（音声フィードバック。仕様 SHOULD）。画面に出ている内容の要点だけを、ひと息で言える長さにする。
    /// 読み上げは PC のプロキシ（/v1/speak）が Windows の日本語の声で作る。PC とつながっていなければ読み上げない。
    /// </summary>
    public static class SpeechLines
    {
        public const int MaxChars = 120;

        static string Clip(string s, int n) => string.IsNullOrEmpty(s) ? "" : new string(s.Take(n).ToArray());

        public static string Design(InventionDna dna) =>
            dna == null ? null : $"設計ができました。{Clip(dna.Name, 30)}です。よければ承認してください。";

        public static string Result(RainExperimentResult r)
        {
            if (r == null) return null;
            string label = r.IsScenarioLab ? Clip(PlanCandidates.ScenarioLabel(r.Scenario), 20) : ""; // 雨・運搬・移動の実験場は、実験は合格です のように言う
            if (r.Verdict == true) return $"{label}実験は、合格です。";
            if (r.Verdict == null) return $"{label}実験の結果が出ました。合否の基準はありません。";
            var fail = ResultCriteria.Evaluate(r).FirstOrDefault(c => !c.Passed);
            string what = fail != null ? ExperimentCatalog.Metric(fail.Metric)?.LabelJa ?? r.Metrics.FirstOrDefault(m => m.Key == fail.Metric)?.LabelJa : null;
            // 読み上げでは、かっこの中（単位・補足）を言わない
            if (what != null) what = System.Text.RegularExpressions.Regex.Replace(what, "（[^）]*）", "");
            return what != null ? $"{label}実験は、不合格です。{Clip(what, 30)}が目標に届きませんでした。" : $"{label}実験は、不合格です。";
        }

        public static string Saved(InventionDna dna) => dna == null ? null : $"{Clip(dna.Name, 30)}を保存しました。";
    }

    /// <summary>WAV（PCM 16 bit）を読む。読み上げの声を Unity の音にするため。</summary>
    public static class WavReader
    {
        public static bool TryRead(byte[] wav, out float[] samples, out int rate, out int channels)
        {
            samples = null; rate = 0; channels = 0;
            if (wav == null || wav.Length < 44 || Ascii(wav, 0) != "RIFF" || Ascii(wav, 8) != "WAVE") return false;
            int pos = 12, bits = 0;
            while (pos + 8 <= wav.Length)
            {
                string id = Ascii(wav, pos);
                int size = BitConverter.ToInt32(wav, pos + 4);
                int body = pos + 8;
                if (size < 0 || body + size > wav.Length) size = wav.Length - body;
                if (id == "fmt ")
                {
                    if (size < 16 || BitConverter.ToInt16(wav, body) != 1) return false; // PCM だけ
                    channels = BitConverter.ToInt16(wav, body + 2);
                    rate = BitConverter.ToInt32(wav, body + 4);
                    bits = BitConverter.ToInt16(wav, body + 14);
                }
                else if (id == "data")
                {
                    if (bits != 16 || channels < 1 || rate <= 0) return false;
                    int n = size / 2;
                    samples = new float[n];
                    for (int i = 0; i < n; i++) samples[i] = BitConverter.ToInt16(wav, body + i * 2) / 32768f;
                    return true;
                }
                pos = body + size + (size & 1);
            }
            return false;
        }

        static string Ascii(byte[] b, int at) => at + 4 <= b.Length ? System.Text.Encoding.ASCII.GetString(b, at, 4) : "";
    }
}
