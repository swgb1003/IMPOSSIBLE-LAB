using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;

namespace ImpossibleLab.Tests
{
    /// <summary>パネルの日本語の折り返し：語の途中で折り返さない・行の頭に句読点を置かない・幅に収める。</summary>
    public class JaWrapTests
    {
        static string[] Lines(string s, float em) => JaWrap.Wrap(s, em).Split((char)10);
        static float Width(string line) => line.Sum(c => c < 0x2E80 ? 0.55f : 1f);

        [Test] public void Consent_BreaksBetweenWords_AndFits()
        {
            const string s = "この発明を発明ライブラリーに公開します。名前と3D、実験の結果はだれでも見られます。依頼の言葉と設計の詳しい内容は、ログインした開発者だけが読めます。";
            var lines = Lines(s, 23.7f);
            Assert.Greater(lines.Length, 1);
            Assert.AreEqual(s, string.Concat(lines), "字は増えも減りもしない");
            foreach (var l in lines) Assert.LessOrEqual(Width(l), 24.7f, l);
            for (int i = 1; i < lines.Length; i++)
            {
                StringAssert.DoesNotStartWith("。", lines[i]);
                StringAssert.DoesNotStartWith("、", lines[i]);
                Assert.IsFalse(lines[i - 1].EndsWith("開") && lines[i].StartsWith("発"), "開発者の途中で切らない：" + JaWrap.Wrap(s, 23.7f));
            }
        }

        [Test] public void KatakanaWordsAndAddresses_StayWhole()
        {
            var lines = Lines("開発者　北辰工科大学 人間支援ロボティクス研究室の高瀬 真央　所属は運営が確かめています", 23.7f);
            Assert.IsTrue(lines.Any(l => l.Contains("ロボティクス")), string.Join(" / ", lines));
            lines = Lines("PC のブラウザで http://127.0.0.1:8787/ を開くと見られます", 23.7f);
            Assert.IsTrue(lines.Any(l => l.Contains("http://127.0.0.1:8787/")), string.Join(" / ", lines));
        }

        [Test] public void LineStarts_KeepNumberWithUnit()
        {
            // 「3 件」「0.05 m」の数と単位の間（空白の前でも後ろでも）では行を始めない。全角の空白の後ろでは始めてよい
            foreach (bool any in new[] { false, true })
            {
                const string s = "設計上の仮定 3 件　推定 2 件、段差 0.05 m";
                var ok = JaWrap.LineStarts(s, any);
                Assert.IsFalse(ok[s.IndexOf("3 件") + 1] || ok[s.IndexOf("3 件") + 2], "3 と件の間");
                Assert.IsFalse(ok[s.IndexOf("0.05 m") + 4] || ok[s.IndexOf("0.05 m") + 5], "0.05 と m の間");
                if (!any) Assert.IsTrue(ok[s.IndexOf("推定")], "全角の空白の後ろ");
            }
        }

        static string Marked(string s)
        {
            var ok = JaWrap.LineStarts(s, false);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0 && ok[i]) sb.Append('|'); sb.Append(s[i]); }
            return sb.ToString();
        }

        [TestCase("いちばん近づく距離", "いちばん|近づく|距離")]
        [TestCase("設計の確認から、もう一度組み立てられます", "設計の|確認から、|もう一度組み立てられます")]
        [TestCase("両手を空けたまま使える", "両手を|空けたまま|使える")]
        [TestCase("取り組み方と使い方を決めた後の見た目", "取り組み方と|使い方を|決めた|後の|見た目")]
        [TestCase("雨には強い", "雨には|強い")]
        [TestCase("ものを運ぶ", "ものを|運ぶ")]
        [TestCase("注意：もう一度", "注意：|もう一度")]
        [TestCase("囲み、落としたときに画面へ伝わる", "囲み、|落としたときに|画面へ|伝わる")]
        [TestCase("坂を上がるときだけ速度を落とす", "坂を|上がるときだけ|速度を|落とす")]
        [TestCase("体感温度はモデル化されていないため確かめられません", "体感温度は|モデル化されていないため|確かめられません")]
        [TestCase("見やすい画面で設定できます", "見やすい|画面で|設定できます")]
        public void LineStarts_AreBetweenPhrases(string s, string want) => Assert.AreEqual(want, Marked(s));

        [Test] public void ShortTextAndEmpty_AreUnchanged()
        {
            Assert.AreEqual("公開はいつでも取り下げられます。", JaWrap.Wrap("公開はいつでも取り下げられます。", 23.7f));
            Assert.AreEqual("", JaWrap.Wrap("", 10f));
            Assert.IsNull(JaWrap.Wrap(null, 10f));
        }
    }
}
