using ImpossibleLab.Core;
using NUnit.Framework;
using UnityEngine;

namespace ImpossibleLab.Tests
{
    /// <summary>ファンの前のメッシュの覆いを丸いガードにする見分け方（InventionBuilder.CoversFan、見た目のみ。2026-12-07）。</summary>
    public class FanGuardTests
    {
        static InventionDna Sample(string id) => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + id).text).Dna;

        [Test] public void DeskFan_GuardInFrontOfFan_IsRound()
        {
            var dna = Sample("desk_fan");
            Assert.IsTrue(InventionBuilder.CoversFan(dna.Parts.Find(p => p.Id == "guard"), dna));
        }

        [Test] public void Cover_WithoutFan_OrNotCovering_StaysGrid()
        {
            var dna = Sample("desk_fan");
            var guard = dna.Parts.Find(p => p.Id == "guard");
            var fan = dna.Parts.Find(p => p.Id == "fan");
            // ファンが覆いの面の外（横へ 10 cm）にあれば、ふつうの格子のまま
            fan.Position += new Vector3(0.1f, 0f, 0f);
            Assert.IsFalse(InventionBuilder.CoversFan(guard, dna));
            fan.Position -= new Vector3(0.1f, 0f, 0f);
            // 細長い覆い（ファンの横の通気口など）は丸くしない
            guard.Scale = new Vector3(0.2f, 0.09f, 0.006f);
            Assert.IsFalse(InventionBuilder.CoversFan(guard, dna));
            // ファンが無ければ格子のまま
            guard.Scale = new Vector3(0.09f, 0.09f, 0.006f);
            dna.Parts.Remove(fan);
            Assert.IsFalse(InventionBuilder.CoversFan(guard, dna));
        }

        [Test] public void OtherParts_AreNeverGuards()
        {
            var dna = Sample("desk_fan");
            foreach (var p in dna.Parts)
                if (p.Type != "mesh_cover") Assert.IsFalse(InventionBuilder.CoversFan(p, dna), p.Id);
        }
    }
}
