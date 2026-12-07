using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>設計を部品ごとに受け取る（2026-12-07。SERVICE_READINESS 105）。プロキシの /v1/design/stream の 1 行 1 件の JSON を読む。</summary>
    public class DesignStreamTests
    {
        static string Lines(JObject sample) =>
            "{\"event\":\"head\",\"name\":\"卓上の扇風機\",\"mount\":\"ground\"}\n"
            + "{\"event\":\"part\",\"index\":0,\"part\":{\"id\":\"base\",\"type\":\"body\",\"shape\":\"cylinder\",\"material\":\"plastic\",\"position\":[0,0.03,0],\"scale\":[0.2,0.06,0.2]}}\n"
            + "{\"event\":\"part\",\"index\":1,\"part\":{\"id\":\"x\",\"type\":\"no_such_type\",\"position\":[0,0,0],\"scale\":[1,1,1]}}\n"
            + "{\"event\":\"part\",\"index\":2,\"part\":{\"id\":\"fan\",\"type\":\"fan\",\"shape\":\"cylinder\",\"material\":\"plastic\",\"position\":[0,0.3,0],\"scale\":[0.25,0.05,0.25]}}\n"
            + new JObject { ["event"] = "done", ["status"] = "ok", ["dna"] = sample, ["designPoints"] = new JArray(), ["plans"] = new JArray(), ["plansLater"] = true, ["fixes"] = new JArray(), ["message"] = "ok" }.ToString(Newtonsoft.Json.Formatting.None) + "\n";

        [Test] public void Stream_PartsArriveInPieces_AndTheFinalDesignIsReadAsBefore()
        {
            var sample = JObject.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/desk_fan").text);
            string all = Lines(sample);
            var r = new DesignStreamReader();
            int changes = 0, lastCount = 0;
            // 1 文字ずつ届いても、書き終わった行だけを読む
            foreach (char ch in all)
            {
                if (r.Push(ch.ToString())) changes++;
                Assert.GreaterOrEqual(r.PartCount, lastCount);
                lastCount = r.PartCount;
            }
            Assert.AreEqual(2, r.PartCount, "知らない種類の部品は見せない");
            Assert.AreEqual(3, changes, "名前と、部品 2 つ");
            var preview = r.Preview();
            Assert.AreEqual("卓上の扇風機", preview.Name);
            Assert.AreEqual("ground", preview.Mount);
            Assert.AreEqual("fan", preview.Parts[1].Type);
            Assert.AreEqual(0.3f, preview.Parts[1].Position.y, 1e-6f);
            Assert.IsTrue(r.Finished);
            var outcome = ProxyProtocol.ParseDesign(200, r.DoneBody, null);
            Assert.AreEqual(DesignStatus.Success, outcome.Status, outcome.Message);
            Assert.IsTrue(outcome.PlansLater);
            Assert.AreEqual(sample.Value<string>("name"), outcome.Dna.Name);
        }

        [Test] public void Stream_ErrorAndBrokenLines()
        {
            var r = new DesignStreamReader();
            Assert.IsFalse(r.Push("{broken\n{\"event\":\"part\",\"part\":{\"type\":\"body\",\"position\":[0,0],\"scale\":[1,1,1]}}\n"), "壊れた行・座標の足りない部品は読み飛ばす");
            Assert.IsNull(r.Preview());
            r.Push("{\"event\":\"error\",\"status\":429,\"code\":\"upstream_rate_limited\",\"message\":\"AIサービスが混み合っています\"}");
            Assert.IsFalse(r.Finished, "改行が来るまでは読まない");
            r.Flush();
            Assert.IsTrue(r.Finished);
            Assert.AreEqual(429, r.ErrorStatus);
            var outcome = ProxyProtocol.ParseDesign(r.ErrorStatus, r.ErrorBody, null);
            Assert.AreNotEqual(DesignStatus.Success, outcome.Status);
            StringAssert.Contains("混み合", outcome.Message);
        }
    }
}
