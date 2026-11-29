using System;
using System.IO;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>読み上げ（音声フィードバック）：読み上げる文と、PC から届く WAV の読み込み。</summary>
    public class SpeechLinesTests
    {
        [Test] public void Lines_AreShortAndSayTheResult()
        {
            var dna = DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/carrier_robot").text).Dna;
            Assert.AreEqual("設計ができました。追従運搬ロボットです。よければ承認してください。", SpeechLines.Design(dna));
            Assert.AreEqual("追従運搬ロボットを保存しました。", SpeechLines.Saved(dna));
            var plan = PlanCandidates.Build(dna, null).First(c => c.Plan.Scenario == ExperimentCatalog.StepOver).Plan;
            var r = ScenarioRunner.RunPlan(dna, plan).Result;
            Assert.IsTrue(r.Passed == false);
            Assert.AreEqual("段差を越える実験は、不合格です。段差を越えられたかが目標に届きませんでした。", SpeechLines.Result(r));
            var climb = ScenarioRunner.RunPlan(dna, PlanCandidates.Build(dna, null).First(c => c.Plan.Scenario == ExperimentCatalog.ClimbSlope).Plan).Result;
            Assert.AreEqual("坂を上る実験は、合格です。", SpeechLines.Result(climb));
            foreach (var s in new[] { SpeechLines.Design(dna), SpeechLines.Result(r), SpeechLines.Saved(dna) }) Assert.LessOrEqual(s.Length, SpeechLines.MaxChars);
            Assert.IsNull(SpeechLines.Design(null));
        }

        [Test] public void WavReader_ReadsPcm16_AndRejectsOthers()
        {
            // 22.05 kHz・モノラル・3 サンプル（0、0.5、−1）
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            short[] pcm = { 0, 16384, -32768 };
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + pcm.Length * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            w.Write(System.Text.Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(22050); w.Write(22050 * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(pcm.Length * 2); foreach (var v in pcm) w.Write(v);
            var bytes = ms.ToArray();
            Assert.IsTrue(WavReader.TryRead(bytes, out var samples, out int rate, out int ch));
            Assert.AreEqual(22050, rate); Assert.AreEqual(1, ch);
            CollectionAssert.AreEqual(new[] { 0f, 0.5f, -1f }, samples);
            Assert.IsFalse(WavReader.TryRead(new byte[10], out _, out _, out _));
            bytes[20] = 3; // PCM 以外（浮動小数）
            Assert.IsFalse(WavReader.TryRead(bytes, out _, out _, out _));
        }
    }
}
