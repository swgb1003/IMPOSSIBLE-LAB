using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>不合格の実験を合格にする案・届かないときの理由・合否なし・合わない実験（D-120）。</summary>
    public class FixSearchTests
    {
        static List<InventionDna> AllSamples() => Resources.LoadAll<TextAsset>("ImpossibleLabSamples").Select(t => DnaJson.Parse(t.text)).Where(r => r.IsValid).Select(r => r.Dna).ToList();
        static InventionDna Named(string part) => AllSamples().First(d => d.Name.Contains(part));

        static RainExperimentResult Run(InventionDna dna, PlanCandidate c)
        {
            if (!c.Legacy) return ScenarioRunner.RunPlan(dna, PlanEditor.Effective(c.Plan, "reality", 2026, dna)).Result;
            var cfg = c.Plan.ToConfig(); cfg.Mode = "reality";
            return c.Plan.Has("rain") ? new RainSimulator(dna, cfg).RunToEnd() : CourseSimulator.Run(dna, cfg).Result;
        }

        static PlanCandidate Candidate(InventionDna dna, string title) => PlanCandidates.Build(dna, null).Single(c => c.Title == title);

        // ---------------- 合否なし・合わない実験 ----------------

        [Test] public void NoCriteria_IsNeitherPassNorFail_AndHasNoFixes()
        {
            var dna = Named("ハンズフリー雨よけ装置");
            var r = Run(dna, Candidate(dna, "安全を確かめる"));
            Assert.IsEmpty(ResultCriteria.Evaluate(r));
            Assert.IsNull(r.Verdict, "合格条件が 1 つも測れない実験は、不合格にしない");
            var s = new FixSearch(dna, r).Finish();
            Assert.IsEmpty(s.Found); Assert.IsNull(s.Limit);
        }

        [Test] public void Candidates_LeaveOutExperimentsThatDoNotFit()
        {
            var floats = Named("ハンズフリー雨よけ装置");
            Assert.IsFalse(PlanCandidates.Build(floats, null).Any(c => c.Title == "目標まで飛ぶ"), "頭の上に浮くだけの物は、目標へ飛ばない");
            Assert.IsTrue(PlanCandidates.Build(floats, null).Any(c => c.Title == "雨と風の中に立つ"));

            floats.Behaviors.Add(new BehaviorSpec { Type = "follow_user", Parameters = new Dictionary<string, float> { ["speed"] = 1.2f, ["followDistance"] = 0.5f } });
            Assert.IsFalse(PlanCandidates.Build(floats, null).Any(c => c.Title == "障害物コースを歩く"), "浮いてついてくる物は、床を走る実験に出さない");
        }

        [Test] public void Follower_WithoutCarryLoad_IsTestedWithoutPayload()
        {
            var dna = Named("追従運搬ロボット");
            dna.Behaviors.RemoveAll(b => b.Type == "carry_load");
            var c = Candidate(dna, "障害物コースを歩く");
            Assert.AreEqual(0f, c.Plan.Get("payload", "kg"));
            Assert.IsFalse(Run(dna, c).Limits.Any(l => l.Contains("運べない")));
        }

        // ---------------- 案 ----------------

        [Test] public void EveryFix_PassesTheSameCriteria_AndKeepsEveryMeasurement()
        {
            int fixes = 0, limits = 0;
            foreach (var dna in AllSamples())
                foreach (var c in PlanCandidates.Build(dna, null))
                {
                    var before = Run(dna, c);
                    if (before.Verdict != false) continue;
                    var search = new FixSearch(dna, before).Finish();
                    string at = dna.Name + "・" + c.Title;
                    if (search.Found.Count == 0)
                    {
                        limits++;
                        Assert.IsNotNull(search.Limit, at);
                        StringAssert.DoesNotContain("  ", search.Limit.Reason, at);
                        Assert.IsNotEmpty(search.Limit.Reason, at); Assert.IsNotEmpty(search.Limit.Alternative, at);
                        Assert.IsTrue(search.Limit.Request.Contains("して") && search.Limit.Request.Length <= 200, at + "：" + search.Limit.Request);
                        continue;
                    }
                    foreach (var f in search.Found)
                    {
                        fixes++;
                        var applied = RevisionEngine.Apply(dna, f.Proposal);
                        Assert.IsTrue(applied.Success, at + "：" + f.Title + "：" + string.Join(" / ", applied.Errors));
                        var after = Run(applied.NewDna, c);
                        Assert.AreEqual(true, after.Verdict, at + "：" + f.Title);
                        var was = ResultCriteria.Evaluate(before); var now = ResultCriteria.Evaluate(after);
                        foreach (var k in was.Where(k => k.Measured))
                        {
                            var same = now.SingleOrDefault(n => n.Metric == k.Metric);
                            Assert.IsNotNull(same, at + "：" + f.Title + "：" + k.Metric + " の合格条件が残っている");
                            Assert.IsTrue(same.Measured, at + "：" + f.Title + "：" + k.Metric + " を測れなくして合格にしない");
                            Assert.AreEqual(k.Criterion.Value, same.Criterion.Value, 1e-5f, at + "：合格の基準は変えない");
                            Assert.AreEqual(k.Criterion.Op, same.Criterion.Op);
                        }
                    }
                }
            Assert.Greater(fixes, 40);
            Assert.Greater(limits, 0);
        }

        [Test] public void Combines_WhenOneChangeIsNotEnough()
        {
            var dna = Named("たためる頭上パラソル");
            var r = Run(dna, Candidate(dna, "身に付けて歩く"));
            Assert.AreEqual(false, r.Verdict);
            var f = new FixSearch(dna, r).Finish().Found[0];
            Assert.Greater(f.Steps.Count, 1);
            Assert.IsTrue(f.PassesAll);
            // どれか 1 つを抜くと届かない（要らない変更を入れない）
            foreach (var op in f.Proposal.Operations)
            {
                var less = new RevisionProposal { Source = RevisionEngine.FixSource };
                less.Operations.AddRange(f.Proposal.Operations.Where(o => o != op));
                var a = RevisionEngine.Apply(dna, less);
                Assert.IsTrue(!a.Success || Run(a.NewDna, Candidate(dna, "身に付けて歩く")).Verdict == false, op.Op);
            }
        }

        [Test] public void Unreachable_SaysWhy_AndAsksForAnotherWay()
        {
            var dna = Named("空飛ぶ靴");
            var s = new FixSearch(dna, Run(dna, Candidate(dna, "音を確かめる"))).Finish();
            Assert.IsEmpty(s.Found);
            StringAssert.Contains("推進ユニット", s.Limit.Reason);
            StringAssert.Contains("ばね", s.Limit.Alternative);
            StringAssert.Contains("推進ユニットで浮かべず", s.Limit.Request);
        }

        [Test] public void Step_RunsAtMostOneExperimentAtATime()
        {
            var dna = Named("空飛ぶ靴");
            var s = new FixSearch(dna, Run(dna, Candidate(dna, "身に付けて歩く")));
            int steps = 0;
            while (!s.Done)
            {
                int before = s.Runs;
                s.Step(); steps++;
                Assert.LessOrEqual(s.Runs - before, 1, "画面が止まらないように、1 回ずつ計算する");
                Assert.Less(steps, 2000);
            }
            Assert.IsNotEmpty(s.Found);
        }

        [Test] public void Guards_FixesThatBreakAPassedExperimentGoLast()
        {
            var dna = Named("床ふきモップロボ");
            var passed = PlanCandidates.Build(dna, null).Where(c => !c.Legacy).Select(c => Run(dna, c)).Where(r => r.Verdict == true).ToList();
            Assert.IsNotEmpty(passed);
            var s = new FixSearch(dna, Run(dna, Candidate(dna, "安全を確かめる")), guards: passed).Finish();
            Assert.IsNotEmpty(s.Found);
            foreach (var f in s.Found.Where(f => f.Breaks.Count == 0))
            {
                var next = RevisionEngine.Apply(dna, f.Proposal).NewDna;
                foreach (var g in passed.Take(8)) Assert.AreNotEqual(false, ScenarioRunner.RunPlan(next, PlanEditor.Clone(ResultCriteria.PlanOf(g))).Result.Verdict, f.Title);
            }
            Assert.IsTrue(s.Found.All(f => f.Breaks.Count == 0) || s.Found.All(f => f.Breaks.Count > 0), "壊さない案があれば、壊す案は出さない");
        }

        // ---------------- 部品と値 ----------------

        [Test] public void Radius_ChangesTheCanopyPart_SoTheWeightFollows()
        {
            var dna = Named("たためる頭上パラソル");
            var cover = dna.FindBehavior("sun_shade").TargetPart;
            var p = new RevisionProposal();
            p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = "sun_shade", Parameter = "radius", Value = 0.8f });
            var r = RevisionEngine.Apply(dna, p);
            Assert.IsTrue(r.Success, string.Join(" / ", r.Errors));
            Assert.AreEqual(dna.FindPart(cover).Scale.x * 2f, r.NewDna.FindPart(cover).Scale.x, 1e-3f, "半径 0.4 → 0.8 m で、日よけの部品も 2 倍");
            Assert.Greater(MassModel.TotalKg(r.NewDna), MassModel.TotalKg(dna) * 1.5f);
        }

        [Test] public void Models_AreNotSwappedForAnotherRole()
        {
            PartSpec Part(string type, string model) => new PartSpec { Id = "p", Type = type, Model = model, Scale = PartModels.Find(model).Size };
            bool Same(string type, string a, string b) => FixSuggestions.SameRole(Part(type, a), PartModels.Find(b));
            Assert.IsFalse(Same("radio", "rf-wifi", "rf-ir"), "無線を赤外線リモコンにしない");
            Assert.IsFalse(Same("sensor", "sen-cam-thermal", "sen-cam"), "熱を見るカメラをふつうのカメラにしない");
            Assert.IsFalse(Same("sensor", "sen-climate", "sen-temp-probe"));
            Assert.IsFalse(Same("valve", "valve-sol", "valve-ball"), "電磁弁を手で回す弁にしない");
            Assert.IsTrue(Same("sensor", "sen-ultra", "sen-ultra-wp"));
            Assert.IsTrue(Same("motor", "mot-dc280", "mot-gear-25mm"));
        }

        [Test] public void ASpeakerForVoice_IsNotSwappedForABuzzer()
        {
            var dna = new InventionDna { Name = "読み上げ" };
            dna.Parts.Add(new PartSpec { Id = "s", Type = "speaker", Model = "spk-28mm", Scale = PartModels.Find("spk-28mm").Size });
            var voice = new BehaviorSpec { Type = "play_audio", TargetPart = "s" };
            voice.Parameters["loudnessDb"] = 80f;
            dna.Behaviors.Add(voice);
            var up = PartModels.StrongerModels(dna, voice, "loudnessDb");
            Assert.Greater(up.Count, 0, "もっと大きな声の出るスピーカーはある");
            Assert.IsFalse(up.Any(x => x.model.Variant == "buzzer"), string.Join("・", up.Select(x => x.model.LabelJa)));
        }

        [Test] public void LouderRequest_OnASilentDesign_StartsAtAnAudibleLevel()
        {
            var dna = Named("うしろ見守りリュック");
            var alert = dna.FindBehavior("alert") ?? new BehaviorSpec { Type = "alert", TargetPart = dna.Parts[0].Id };
            if (dna.FindBehavior("alert") == null) dna.Behaviors.Add(alert);
            alert.Parameters["loudnessDb"] = 0f;
            var p = OfflineRevisionRules.Propose(dna, "もっと聞こえるようにして");
            var op = p.Operations.Find(o => o.Op == RevisionOps.UpdateParameter && o.Parameter == "loudnessDb");
            Assert.IsNotNull(op, p.Summary);
            Assert.GreaterOrEqual(op.Value, 60f);
        }

        [Test] public void CoinCell_CannotDriveALight()
        {
            var dna = Named("近づくと点く足元灯");
            Assert.IsFalse(FixSuggestions.CanDrive(dna, null, PartModels.Find("bat-cr2032")));
            Assert.IsTrue(FixSuggestions.CanDrive(dna, null, PartModels.Find("bat-18650x4")));
        }

        [Test] public void AiProposals_StayWithinSixOperations()
        {
            var dna = Named("追従運搬ロボット");
            RevisionProposal Many(string source)
            {
                var p = new RevisionProposal { Source = source };
                for (int i = 0; i < 7; i++)
                    p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdatePart, PartId = dna.Parts[0].Id, Material = i % 2 == 0 ? "aluminum" : "plastic" });
                return p;
            }
            Assert.IsFalse(RevisionEngine.Apply(dna, Many("ai")).Success);
            var fix = RevisionEngine.Apply(dna, Many(RevisionEngine.FixSource));
            Assert.IsTrue(fix.Success, string.Join(" / ", fix.Errors));
        }

        // ---------------- 題 ----------------

        [Test] public void Titles_ReadAsOneSentence()
        {
            Assert.AreEqual("屋根を直径 72 cm にし、本体の素材を布にする", FixSuggestions.JoinTitles(new[] { "屋根を直径 72 cm にする", "本体の素材を布にする" }));
            Assert.AreEqual("靴 1 と靴 2 の素材を発泡材にする", FixSuggestions.JoinTitles(new[] { "靴 1の素材を発泡材にする", "靴 2の素材を発泡材にする" }));
            Assert.AreEqual("ファンを防水ファン 80 mm にする", FixSuggestions.Spaced("ファンを 防水ファン 80 mmにする"));
        }
    }
}
