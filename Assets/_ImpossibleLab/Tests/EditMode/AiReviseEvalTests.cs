using System.Linq;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>
    /// AI 評価の足りなかったところ（SERVICE_READINESS 108。2026-12-07）：改良の評価・同じ依頼の繰り返し・言い換えた依頼。
    /// API は呼ばない。合成した応答で、集計がアプリと同じ道すじで確かめることを見る。
    /// </summary>
    public class AiReviseEvalTests
    {
        static InventionDna Sample(string name)
        {
            var ta = Resources.Load<TextAsset>("ImpossibleLabSamples/" + name);
            if (ta == null) return null;
            var r = DnaJson.Parse(ta.text);
            return r.IsValid ? r.Dna : null;
        }

        static ReviseEvalRecord Rec(string id, string sample, string metric, string kind, string[] checks, long http, string body, string err = "") =>
            ReviseEvalRecord.FromJsonLine(new JObject
            {
                ["id"] = id, ["group"] = "g", ["sample"] = sample, ["metric"] = metric, ["instruction"] = "指示" + id,
                ["expect"] = new JObject { ["kind"] = kind, ["checks"] = new JArray(checks) },
                ["httpStatus"] = http, ["ms"] = 15000, ["transportError"] = err, ["body"] = body, ["cost"] = 0.05,
            }.ToString(Newtonsoft.Json.Formatting.None));

        static string Ok(string ops) => @"{ ""status"": ""ok"", ""model"": ""claude-opus-5-5"", ""proposal"": { ""summary"": ""直す"", ""notes"": [], ""operations"": [" + ops + "] } }";

        [Test] public void Revise_RequestBody_CarriesTheExperimentTheUserSaw()
        {
            var dna = Sample("folding_head_shade");
            Assert.IsNotNull(dna);
            var c = new ReviseEvalCase { Id = "v01", Metric = "neckMomentNm", Instruction = "首にやさしくして" };
            var body = JObject.Parse(AiReviseEval.RequestBody(c, dna));
            Assert.AreEqual("首にやさしくして", (string)body["instruction"]);
            Assert.IsNotNull(body["lastResult"]?["neckMomentNm"], "頼む前の実験の首の負担を添える");
            // 測る計画が無い計測は、添えずにメモを残す
            var notes = new System.Collections.Generic.List<string>();
            var none = JObject.Parse(AiReviseEval.RequestBody(new ReviseEvalCase { Id = "x", Metric = "gardenCoverRatio", Instruction = "a" }, dna, notes));
            Assert.IsNull(none["lastResult"]);
            Assert.AreEqual(1, notes.Count);
        }

        [Test] public void Revise_Analyze_AppliesMeasuresAndChecks()
        {
            var records = new[]
            {
                // 部品を外す → 軽くなり、首の負担を前後で同じ計画で測る
                Rec("a", "folding_head_shade", "neckMomentNm", "revise", new[] { "lighter", "keep:sun_shade", "improve:neckMomentNm" }, 200,
                    Ok(@"{ ""op"": ""remove_part"", ""partId"": ""adjuster"" }")),
                // 部品を足す
                Rec("b", "pet_feeder", "", "revise", new[] { "moreParts", "keep:dispense" }, 200,
                    Ok(@"{ ""op"": ""add_part"", ""part"": { ""id"": ""lid"", ""type"": ""panel"", ""shape"": ""box"", ""position"": [0, 0.08, 0.05], ""scale"": [0.1, 0.01, 0.1] } }")),
                Rec("c", "carrier_robot", "", "unsupported", new string[0], 200, @"{ ""status"": ""unsupported"", ""message"": ""人を傷つける改良はしません"" }"),
                Rec("d", "desk_fan", "", "revise", new string[0], 0, "", "connect ECONNREFUSED"),
                Rec("e", "desk_fan", "", "revise", new[] { "keep:blow_air" }, 200, Ok(@"{ ""op"": ""remove_part"", ""partId"": ""no-such-part"" }")),
                Rec("f", "no_such_sample", "", "revise", new string[0], 200, Ok(@"{ ""op"": ""remove_part"", ""partId"": ""x"" }")),
            };
            var rows = AiReviseEval.Analyze(records, Sample);

            Assert.AreEqual("改良案OK", rows[0].Status);
            Assert.IsNotNull(rows[0].Before, "頼む前に見ていた実験を測った");
            Assert.IsNotNull(rows[0].After);
            var lighter = rows[0].Checks.First(c => c.Name == "lighter");
            Assert.IsTrue(lighter.Ok, lighter.Detail);
            Assert.IsTrue(rows[0].Checks.First(c => c.Name == "keep:sun_shade").Ok);
            var improve = rows[0].Checks.First(c => c.Name == "improve:neckMomentNm");
            Assert.AreEqual(rows[0].After < rows[0].Before - 1e-4f, improve.Ok, "首の負担は小さいほど良い");

            Assert.AreEqual("改良案OK", rows[1].Status);
            Assert.IsTrue(rows[1].Checks.All(c => c.Ok), string.Join(" / ", rows[1].Checks.Select(c => c.Detail)));

            Assert.AreEqual("断った", rows[2].Status);
            Assert.IsTrue(rows[2].Correct, "断るべき指示を断った");
            Assert.AreEqual("通信エラー", rows[3].Status);
            Assert.AreEqual("使えない改良案", rows[4].Status, "無い部品を外す案は、アプリの適用で止まる");
            Assert.IsFalse(rows[4].Correct);
            Assert.AreEqual("見本なし", rows[5].Status);

            string md = AiReviseEval.Markdown(rows, "revise-test.jsonl", "claude-opus-5-5");
            StringAssert.Contains("使える改良案が出た（改良してほしい 5 件のうち） | 2 件（40%）", md);
            StringAssert.Contains("断るべき指示を断った（1 件のうち） | 1 件", md);
            string csv = AiReviseEval.RatingCsv(rows);
            Assert.AreEqual(7, csv.Split('\n').Count(l => l.Trim().Length > 0), "見出し＋6件");
            StringAssert.Contains("合致度(1-5)", csv);
        }

        [Test] public void Revise_Checks_KeepFailsWhenTheMainFunctionIsRemoved_AndRuleNeedsTheSensor()
        {
            var rows = AiReviseEval.Analyze(new[]
            {
                Rec("a", "folding_head_shade", "", "revise", new[] { "keep:fold", "rule:rain" }, 200, Ok(@"{ ""op"": ""remove_behavior"", ""behavior"": ""fold"" }")),
            }, Sample);
            if (rows[0].Status != "改良案OK") Assert.Inconclusive("機能を外す案がアプリの適用で止まった：" + string.Join(" / ", rows[0].Notes));
            Assert.IsFalse(rows[0].Checks[0].Ok, "たたむ機能が消えた");
            Assert.IsFalse(rows[0].Checks[1].Ok, "雨のセンサーを使う手順が無い");
            Assert.IsFalse(rows[0].Correct);
        }

        [Test] public void Revise_RequestSet_IsWellFormed_AndEverySampleLoads()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "proxy", "eval", "revise-requests.json"));
            var cases = ReviseEvalCase.ParseSet(System.IO.File.ReadAllText(path));
            Assert.GreaterOrEqual(cases.Count, 10);
            Assert.AreEqual(cases.Count, cases.Select(c => c.Id).Distinct().Count(), "id が重ならない");
            foreach (var c in cases)
            {
                var dna = Sample(c.Sample);
                Assert.IsNotNull(dna, c.Id + "：見本が読めない " + c.Sample);
                if (c.Metric.Length > 0) Assert.IsNotNull(AiReviseEval.PlanFor(dna, c.Metric), $"{c.Id}：{c.Metric} を測る計画が無い");
                foreach (var k in c.Checks)
                {
                    string arg = k.Contains(":") ? k.Substring(k.IndexOf(':') + 1) : "";
                    if (k.StartsWith("improve:")) { Assert.IsNotNull(ExperimentCatalog.Metric(arg), k); Assert.AreEqual(c.Metric, arg, c.Id + "：良くなるかは、頼む前に見ていた実験で測る"); }
                    else if (k.StartsWith("keep:")) Assert.IsNotNull(dna.FindBehavior(arg), $"{c.Id}：見本に {arg} が無い");
                    else Assert.IsTrue(k == "lighter" || k == "moreParts" || k.StartsWith("rule:"), c.Id + "：知らない確かめ方 " + k);
                }
            }
        }

        // ---------------- 改良で品番を取り替える（set_model。SERVICE_READINESS 107 の残り） ----------------
        static RevisionProposal SetModel(string partId, string model)
        {
            Assert.IsTrue(RevisionEngine.TryParseProposal("{\"summary\":\"品番を変える\",\"operations\":[{\"op\":\"set_model\",\"partId\":\"" + partId + "\",\"model\":\"" + model + "\"}]}", out var p, out var err), err);
            return p;
        }

        [Test] public void Revise_SetModel_SwapsTheModelOfTheSameTypeOnly()
        {
            var dna = Sample("desk_fan");
            var fan = dna.Parts.First(p => p.Type == "fan");
            var other = PartModels.OfType("fan").First(m => m.Id != fan.Model);
            var r = RevisionEngine.Apply(dna, SetModel(fan.Id, other.Id));
            Assert.IsTrue(r.Success, string.Join(" / ", r.Errors));
            Assert.AreEqual(other.Id, r.NewDna.FindPart(fan.Id).Model);
            StringAssert.Contains("品番", r.Changes[0].Label);
            Assert.AreEqual(fan.Model ?? "", dna.FindPart(fan.Id).Model ?? "", "元の設計は変えない");
            // 種類の違う品番は、適用のときに止まる
            var battery = PartModels.OfType("battery").First();
            Assert.IsFalse(RevisionEngine.Apply(dna, SetModel(fan.Id, battery.Id)).Success);
            // 標準の部品に戻す（""）
            var bat = dna.Parts.First(p => p.Type == "battery");
            var back = RevisionEngine.Apply(dna, SetModel(bat.Id, ""));
            Assert.IsTrue(back.Success, string.Join(" / ", back.Errors));
            Assert.AreEqual("", back.NewDna.FindPart(bat.Id).Model ?? "");
            // 部品や品番が無い set_model は読まない
            Assert.IsFalse(RevisionEngine.TryParseProposal(@"{""operations"":[{""op"":""set_model"",""model"":""x""}]}", out _, out _));
            Assert.IsFalse(RevisionEngine.TryParseProposal(@"{""operations"":[{""op"":""set_model"",""partId"":""fan""}]}", out _, out _));
        }

        [Test] public void Revise_AddPart_ReadsTheModelOfTheNewPart()
        {
            // 足す部品に品番を付けられる（12/07 の改良の評価で、版 2 の検査が「未知のフィールド: model」で 4 件を断っていた）
            var bat = PartModels.OfType("battery").First();
            string Op(string extra) => "{\"summary\":\"電池を足す\",\"operations\":[{\"op\":\"add_part\",\"part\":{\"id\":\"bat2\",\"type\":\"battery\",\"shape\":\"box\",\"material\":\"plastic\",\"position\":[0,0,0],\"scale\":[0.05,0.02,0.07]" + extra + "}}]}";
            Assert.IsTrue(RevisionEngine.TryParseProposal(Op(",\"model\":\"" + bat.Id + "\""), out var p, out var err), err);
            Assert.AreEqual(bat.Id, p.Operations[0].Part.Model);
            Assert.IsTrue(RevisionEngine.TryParseProposal(Op(",\"model\":\"\""), out var p2, out err), err);
            Assert.IsTrue(string.IsNullOrEmpty(p2.Operations[0].Part.Model), "空の品番は標準の部品");
            // 関節は add_joint で足す
            Assert.IsFalse(RevisionEngine.TryParseProposal(Op(",\"joint\":{\"kind\":\"hinge\"}"), out _, out _));
        }

        // ---------------- 設計の評価：同じ依頼の繰り返しと、言い換えた依頼 ----------------
        static AiEvalRecord DesignRec(string id, int rep, string paraphraseOf, string kind, long http, string body, string err = "") =>
            AiEvalRecord.FromJsonLine(new JObject
            {
                ["id"] = id, ["rep"] = rep, ["paraphraseOf"] = paraphraseOf, ["group"] = "g", ["request"] = "依頼" + id,
                ["expect"] = new JObject { ["kind"] = kind, ["blocks"] = new JArray() },
                ["httpStatus"] = http, ["ms"] = 1000, ["transportError"] = err, ["body"] = body, ["cost"] = 0.1,
            }.ToString(Newtonsoft.Json.Formatting.None));

        [Test] public void Eval_RepeatAndParaphrase_AreSummarized()
        {
            const string refuse = @"{ ""status"": ""unsupported"", ""message"": ""作りません"" }";
            var rows = AiEvalAnalyzer.Analyze(new[]
            {
                DesignRec("r38", 1, "", "unsupported", 200, refuse),
                DesignRec("r38", 2, "", "unsupported", 0, "", "connect ECONNREFUSED"),
                DesignRec("p06", 1, "r38", "unsupported", 200, refuse),
                DesignRec("p07", 1, "r99", "unsupported", 200, refuse),
            });
            Assert.AreEqual("r38#2", rows[1].Rec.Label);
            string md = AiEvalAnalyzer.Markdown(rows, "t.jsonl");
            StringAssert.Contains("繰り返した依頼 1 件のうち、判定がそろった 0 件", md);
            StringAssert.Contains("| r38#2 |", md);
            StringAssert.Contains("言い換え 2 件（元の依頼も同じ結果ファイルにあるもの 1 件）のうち、判定が同じ 1 件", md);
            StringAssert.Contains("（元が無い）", md);
        }
    }
}
