using System.IO;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>2026-11-28：実サービス化の調査（docs/SERVICE_READINESS.md）で見つかった不具合の修正。</summary>
    public class ReadinessFixTests
    {
        string _root;

        [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "ilab-ready-" + System.Guid.NewGuid().ToString("N")); }
        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static InventionDna Sample() => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/handsfree_rain").text).Dna;

        [Test] public void UniqueId_SecondUseOfASampleGetsANewId()
        {
            var repo = new InventionRepository(_root);
            var a = Sample();
            a.Id = repo.UniqueIdFor(a.Id);
            repo.Save(new SavedInvention { Current = a });
            var b = Sample();
            b.Id = repo.UniqueIdFor(b.Id);
            Assert.AreNotEqual(a.Id, b.Id, "同じ見本から2回作っても、前の発明を上書きしない");
            Assert.IsTrue(DnaJson.IsSafeId(b.Id));
            repo.Save(new SavedInvention { Current = b });
            Assert.AreEqual(2, repo.List().Count);
        }

        [Test] public void UniqueId_StaysWithinTheIdLength()
        {
            var repo = new InventionRepository(_root);
            var dna = Sample();
            dna.Id = new string('a', 48);
            repo.Save(new SavedInvention { Current = dna });
            string next = repo.UniqueIdFor(dna.Id);
            Assert.IsTrue(DnaJson.IsSafeId(next), next);
        }

        [Test] public void Recover_RestoresAFileLeftHalfwayThroughASave()
        {
            var repo = new InventionRepository(_root);
            var dna = Sample();
            repo.Save(new SavedInvention { Current = dna });
            string path = Path.Combine(_root, "inventions", dna.Id + ".json");
            // 元を .bak に移したところで止まった状態
            File.Move(path, path + ".bak");
            var again = new InventionRepository(_root);
            Assert.IsNotNull(again.Load(dna.Id, out var err), err);
            Assert.IsFalse(File.Exists(path + ".bak"));
        }

        [Test] public void Recover_DropsLeftoversWhenTheFileExists()
        {
            var repo = new InventionRepository(_root);
            var dna = Sample();
            repo.Save(new SavedInvention { Current = dna });
            string path = Path.Combine(_root, "inventions", dna.Id + ".json");
            File.WriteAllText(path + ".tmp", "{ broken");
            new InventionRepository(_root);
            Assert.IsFalse(File.Exists(path + ".tmp"));
            Assert.IsTrue(File.Exists(path));
        }

        [Test] public void Delete_MovesToTrash()
        {
            var repo = new InventionRepository(_root);
            var dna = Sample();
            repo.Save(new SavedInvention { Current = dna });
            Assert.IsTrue(repo.Delete(dna.Id));
            Assert.AreEqual(0, repo.List().Count);
            Assert.AreEqual(1, Directory.GetFiles(Path.Combine(_root, "inventions", "trash")).Length);
        }

        [Test] public void PlainText_NeutralizesRichTextTagsAndControlChars()
        {
            Assert.AreEqual("＜size=300＞大きい＜/size＞", PlainText.Of("<size=300>大きい</size>"));
            Assert.AreEqual("a b\nc", PlainText.Of("a\tb\nc"));
            Assert.AreEqual("ふつうの文", PlainText.Of("ふつうの文"));
            Assert.IsNull(PlainText.Of(null));
        }

        [Test] public void MetricText_RatioIsPercentAndYesNoIsWords()
        {
            var ratio = ExperimentCatalog.Metric("coverageRatio");
            Assert.AreEqual("70 %", MetricText.Value(ratio, 0.7f));
            var step = ExperimentCatalog.Metric("stepCleared");
            Assert.AreEqual("越えた", MetricText.Value(step, 1f));
            Assert.AreEqual("越えられない", MetricText.Value(step, 0f));
            StringAssert.Contains("70 %", MetricText.Criterion(ratio, ">=", 0.7f));
            Assert.AreEqual("段差を越えられたか：越えた", MetricText.Criterion(step, ">=", 1f));
            // 値と判定が横に並ぶ所では、できたかどうかの目安は名前だけ
            Assert.AreEqual("段差を越えられたか", MetricText.Goal(new PlanCriterion { Metric = "stepCleared", Op = ">=", Value = 1f }));
            Assert.AreEqual("段差を越えられたか：越えられない", MetricText.Goal(new PlanCriterion { Metric = "stepCleared", Op = "<=", Value = 0f }));
        }

        [Test] public void JaWrap_DoesNotBreakInsideTagsOrNobr()
        {
            string s = "<nobr>風速 4.0 m/s</nobr> / <nobr>風向 90°</nobr> / <nobr>雨量 30 mm/h</nobr> / <nobr>10 秒</nobr>";
            foreach (var line in JaWrap.Wrap(s, 8f).Split('\n'))
            {
                Assert.AreEqual(line.Split('<').Length, line.Split('>').Length, "タグの途中で切らない：" + line);
                Assert.AreEqual(Count(line, "<nobr>"), Count(line, "</nobr>"), "<nobr> の中で切らない：" + line);
            }
        }

        static int Count(string s, string w) { int n = 0, i = 0; while ((i = s.IndexOf(w, i, System.StringComparison.Ordinal)) >= 0) { n++; i += w.Length; } return n; }

        [Test] public void PartNames_LabelIsJapaneseOnlyAndNumbersDuplicates()
        {
            var dna = Sample();
            foreach (var p in dna.Parts)
            {
                string label = PartNames.Label(dna, p);
                Assert.IsFalse(label.Contains(p.Id) && System.Text.RegularExpressions.Regex.IsMatch(p.Id, "[a-z]"), "内部の id を出さない：" + label);
            }
            var two = Sample();
            var copy = two.Parts[0].Clone();
            copy.Id = two.Parts[0].Id + "-b";
            two.Parts.Add(copy);
            Assert.AreNotEqual(PartNames.Label(two, two.Parts[0]), PartNames.Label(two, copy), "同じ名前の部品には番号を付ける");
        }
    }
}
