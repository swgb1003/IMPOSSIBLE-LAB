using System.IO;
using System.Linq;
using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>2026-11-29：頭上追従の2つの形（頭に付ける・浮かぶ）。AI が頭にかぶる傘を設計したのに、実験では浮かぶ機械として計算・表示していた。</summary>
    public class HeadFormTests
    {
        static InventionDna Worn()
        {
            var r = DnaJson.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "_ImpossibleLab/Tests/EditMode/Fixtures/head_worn_umbrella.json")));
            Assert.IsTrue(r.IsValid, r.Summary);
            return r.Dna;
        }
        static InventionDna Sample(string name) => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + name).text).Dna;
        static RainExperimentConfig Cfg() => new RainExperimentConfig { Mode = LabModes.Reality, RainIntensity = 30, WindSpeed = 4, WindDirectionDeg = 90, Seed = 2026, DurationSec = 10 };

        [Test] public void Form_BandAndPoleIsWorn_FloatingSamplesFloat()
        {
            Assert.IsTrue(HeadForm.Worn(Worn()), "バンドと支柱で頭にかぶる傘");
            Assert.IsFalse(MassModel.FloatsOverHead(Worn()));
            Assert.IsNotNull(MassModel.BodyLoadLimitKg(Worn()), "頭に付ける形は、頭に載せる重さの目安が当てはまる");
            Assert.IsTrue(HeadForm.Floats(Sample("handsfree_rain")), "見本の雨よけは浮かぶ形");
            Assert.IsTrue(HeadForm.Floats(Sample("sun_canopy")), "推進ユニットのある日よけは浮かぶ形");
            var air = Worn(); air.Mount = "air";
            Assert.IsTrue(HeadForm.Floats(air), "取り付け位置が空中なら浮かぶ形");
        }

        [Test] public void Worn_HeightComesFromTheShape()
        {
            var dna = Worn();
            float h = HeadForm.CanopyHeight(dna);
            Assert.AreEqual(0.375f, h, 0.01f, "バンドの下端から傘の下面まで");
            Assert.AreEqual(h, dna.GetParameter("follow_head", "heightOffset", 0f), 0.001f, "読み込みで値を形に合わせる");
        }

        [Test] public void Worn_RealityHasNoFlightPowerAndNoDrift()
        {
            var r = new RainSimulator(Worn(), Cfg()).RunToEnd();
            Assert.AreEqual(0f, r.DriftM, 1e-5f, "支柱で頭に固定され、流されない");
            Assert.IsFalse(r.EnergyWh.HasValue, "飛ばないので電力はかからない");
            Assert.IsTrue(r.MassKg.HasValue && r.MassKg > 0f);
            Assert.IsTrue(r.Assumptions.Any(a => a.Contains("頭に付ける形")), string.Join(" / ", r.Assumptions));
            var floating = new RainSimulator(Sample("handsfree_rain"), Cfg()).RunToEnd();
            Assert.IsTrue(floating.EnergyWh.HasValue && floating.DriftM > 0f, "浮かぶ形は今までどおり");
        }

        [Test] public void Worn_LoweringMovesTheCanopyAndShortensThePole()
        {
            var dna = Worn();
            var canopy = HeadForm.Canopy(dna);
            float y0 = canopy.Position.y, pole0 = dna.FindPart("pole").Scale.y, h0 = HeadForm.CanopyHeight(dna);
            var p = OfflineRevisionRules.Propose(dna, "もう少し低くして");
            var res = RevisionEngine.Apply(dna, p);
            Assert.IsTrue(res.Success, string.Join(" / ", res.Errors));
            var next = res.NewDna;
            Assert.AreEqual(y0 - 0.1f, HeadForm.Canopy(next).Position.y, 0.001f);
            Assert.AreEqual(pole0 - 0.1f, next.FindPart("pole").Scale.y, 0.001f);
            Assert.AreEqual(h0 - 0.1f, HeadForm.CanopyHeight(next), 0.001f);
            Assert.AreEqual(h0 - 0.1f, next.GetParameter("follow_head", "heightOffset", 0f), 0.001f);
        }

        [Test] public void Worn_WindLeadTiltsTheUmbrellaTowardTheRain()
        {
            var dna = Worn();
            var dev = ModeRules.Evaluate(dna, Cfg());
            float rainDeg = Mathf.Atan(4f * RainSimulator.WindFactor / RainSimulator.FallSpeed) * Mathf.Rad2Deg;
            Assert.Greater(dev.TiltDeg, 0f);
            Assert.LessOrEqual(dev.TiltDeg, rainDeg + 0.01f, "雨の傾きより大きくは傾けない");
            float with = new RainSimulator(dna, Cfg()).RunToEnd().CoverageRatio;
            dna.FindBehavior("follow_head").Parameters["windLead"] = 0f;
            float without = new RainSimulator(dna, Cfg()).RunToEnd().CoverageRatio;
            Assert.Greater(with, without, $"傾けると防げる雨が増える（{without:0.000} → {with:0.000}）");
        }

        [Test] public void Worn_WideningCanPass()
        {
            // 頭に付ける形は流されないので、覆いを広げると効く（風 3 m/s、風上に寄せたうえで半径 0.55 → 0.75 m で 84 %）
            var dna = Worn();
            dna.FindBehavior("follow_head").Parameters["windLead"] = 1f;
            dna = RevisionEngine.Apply(dna, OfflineRevisionRules.Propose(dna, "防ぐ範囲を広げて")).NewDna;
            var cfg = Cfg(); cfg.WindSpeed = 3f;
            Assert.GreaterOrEqual(new RainSimulator(dna, cfg).RunToEnd().CoverageRatio, RainExperimentResult.SuccessCoverage);
        }

        [Test] public void FloatingDesign_DropsBodyStraps()
        {
            var dna = Worn();
            dna.Mount = "air";
            Assert.AreEqual(1, HeadForm.FixParts(dna), "浮かぶ形に付いたあごひもを外す");
            Assert.IsNull(dna.FindPart("chin"));
            Assert.AreEqual(0, HeadForm.FixParts(Worn()), "頭に付ける形のベルトは外さない");
        }
    }
}
