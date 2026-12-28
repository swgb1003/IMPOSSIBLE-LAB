using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>部品表の1行（設計の部品・機能が足す部品・計算で仮定した部品）。</summary>
    public sealed class BudgetItem
    {
        /// <summary>design：設計の部品 / function：機能の値から形が決まる部品（雨よけの側面カバー）/ assumed：設計に無いが計算で仮定した部品。</summary>
        public string Origin = "design";
        public string Id = "", Type = "", LabelJa = "", RoleJa = "", Shape = "", Material = "";
        /// <summary>素材の id（推定価格に使う）。大きさを決めていない仮定の部品は空。</summary>
        public string MaterialId = "";
        /// <summary>幅×高さ×奥行（m）。大きさを決めていない仮定の部品は 0。</summary>
        public Vector3 SizeM;
        public float Kg;
        /// <summary>重さの出し方（仮定の部品と機能が足す部品だけ）。</summary>
        public string BasisJa = "";
        /// <summary>設計の部品（それ以外は null）。</summary>
        public PartSpec Part;
        public bool Assumed => Origin == "assumed";
    }

    public sealed class MassBudgetResult
    {
        public readonly List<BudgetItem> Items = new List<BudgetItem>();
        public float TotalKg => Items.Sum(i => i.Kg);
        /// <summary>電池の重さ（設計の電池、無ければ計算で仮定した電池）。電池が要らない発明は 0。</summary>
        public float BatteryKg;
        public IEnumerable<BudgetItem> Assumed => Items.Where(i => i.Assumed);
    }

    /// <summary>
    /// 発明の重さの内訳（2026-11-29、D-61）。部品表・実験・サイトの重さは、すべてここから取る。
    /// 設計の部品は MassModel.Part。雨よけの側面カバーは機能の値（半径・長さ）から足す。
    /// 頭の上に浮かぶ形（HeadForm.Floats）は浮かぶための推進と電池が要るので、設計に無ければ計算で仮定した部品として足し、
    /// 部品表にも「計算で仮定」と載せる（計算に使った部品が部品表に無い、を起こさない）。
    /// </summary>
    public static class MassBudget
    {
        public const string PropulsionId = "assumed-propulsion", BatteryId = "assumed-battery", SkirtId = "function-skirt";

        /// <summary>
        /// 部品表の行の上限：設計の部品（上限 24）＋側面カバー＋計算で仮定した推進と電池。
        /// PC 側の proxy/src/library/schema.ts の parts の上限と同じ（切ると重さの合計が合わず公開できなくなる）。
        /// </summary>
        public const int MaxItems = InventionConstraints.HardMaxParts + 3;

        public static MassBudgetResult Of(InventionDna dna, RealityCase c = RealityCase.Nominal)
        {
            var r = new MassBudgetResult();
            if (dna == null) return r;
            foreach (var p in dna.Parts)
            {
                r.Items.Add(new BudgetItem
                {
                    Origin = "design", Id = p.Id, Type = p.Type, Part = p,
                    LabelJa = LabCatalog.Part(p.Type)?.LabelJa ?? p.Type,
                    Shape = LabCatalog.Shape(p.ShapeOrDefault)?.LabelJa ?? p.ShapeOrDefault,
                    Material = LabCatalog.Material(p.MaterialOrDefault)?.LabelJa ?? p.MaterialOrDefault, MaterialId = p.MaterialOrDefault,
                    SizeM = new Vector3(Mathf.Abs(p.Scale.x), Mathf.Abs(p.Scale.y), Mathf.Abs(p.Scale.z)),
                    Kg = MassModel.Part(p, c).Kg,
                });
                if (p.Type == "battery") r.BatteryKg += MassModel.Part(p, c).Kg;
            }

            // 雨よけの側面カバー：覆いの縁から下がる膜（実験場で見えている形）
            var shield = dna.FindBehavior("rain_shield");
            if (shield != null)
            {
                float radius = dna.GetParameter("rain_shield", "radius", 0f), skirt = dna.GetParameter("rain_shield", "skirtLength", 0f);
                if (radius > 0f && skirt > 0.005f)
                {
                    float density = Reality("skirtArealDensity", 0.12f, c);
                    r.Items.Add(new BudgetItem
                    {
                        Origin = "function", Id = SkirtId, Type = "canopy", LabelJa = "側面カバー", RoleJa = "覆いの縁から下がり、横から吹き込む雨を防ぐ",
                        Shape = LabCatalog.Shape("cylinder")?.LabelJa ?? "円柱", Material = LabCatalog.Material("fabric")?.LabelJa ?? "布", MaterialId = "fabric",
                        SizeM = new Vector3(radius * 2f, skirt, radius * 2f),
                        Kg = 2f * Mathf.PI * radius * skirt * density,
                        BasisJa = $"周りの面積 × 面密度 {density:0.##} kg/m²",
                    });
                }
            }

            if (HeadForm.Floats(dna))
            {
                if (!dna.Parts.Any(p => p.Type == "thruster"))
                {
                    float kg = Reality("baseMassKg", 0.9f, c);
                    r.Items.Add(new BudgetItem
                    {
                        Origin = "assumed", Id = PropulsionId, Type = "thruster", LabelJa = "推進と制御",
                        RoleJa = "浮かぶためのローター・モーター・制御基板",
                        Kg = kg, BasisJa = "同じ大きさの小型ドローンの目安",
                    });
                }
                if (!dna.Parts.Any(p => p.Type == "battery"))
                {
                    float kg = Reality("batteryMassKg", 0.35f, c);
                    r.BatteryKg = kg;
                    r.Items.Add(new BudgetItem
                    {
                        Origin = "assumed", Id = BatteryId, Type = "battery", LabelJa = "電池",
                        RoleJa = "浮かぶための電力をためる",
                        Kg = kg, BasisJa = "リチウムイオン電池パックの目安",
                    });
                }
            }
            return r;
        }

        /// <summary>上から見た面積（m²）。丸い形は楕円、箱と板は長方形。</summary>
        public static float Footprint(PartSpec p)
        {
            float x = Mathf.Abs(p.Scale.x), z = Mathf.Abs(p.Scale.z);
            var shape = p.ShapeOrDefault;
            return shape == "box" ? x * z : Mathf.PI / 4f * x * z;
        }

        /// <summary>REALITY の係数（読めなければ既定値）。</summary>
        public static float Reality(string id, float fallback, RealityCase c)
        {
            var coef = RealityModel.Default?.Get(id);
            return coef == null ? fallback : coef.Pick(c);
        }

        /// <summary>
        /// 雨よけの覆いの大きさを、機能の値（防護半径）にそろえる（読み込みのとき）。実験場の見た目と雨の計算は半径を使うので、
        /// 部品表の大きさと重さもそれに合わせる。
        /// </summary>
        public static void SyncCanopy(InventionDna dna)
        {
            var b = dna?.FindBehavior("rain_shield");
            if (b == null || !b.Parameters.TryGetValue("radius", out var radius) || radius <= 0f) return;
            var p = dna.FindPart(b.TargetPart);
            if (p == null || p.Type != "canopy") return;
            float d = Mathf.Min(radius * 2f, LabCatalog.Part("canopy")?.MaxScale ?? 3f);
            p.Scale = new Vector3(d * Mathf.Sign(p.Scale.x == 0f ? 1f : p.Scale.x), p.Scale.y, d * Mathf.Sign(p.Scale.z == 0f ? 1f : p.Scale.z));
        }

        /// <summary>覆いの半径を ratio 倍にしたときに、日よけの部品と傘の骨の横の大きさも ratio 倍にする（雨よけの覆いは SyncCanopy がそろえる）。</summary>
        public static void ScaleCanopy(InventionDna dna, BehaviorSpec b, float ratio)
        {
            foreach (var p in dna.Parts)
            {
                bool cover = b.Type == "sun_shade" && p.Id == b.TargetPart;
                if (!cover && p.Type != "umbrella_frame") continue;
                var info = LabCatalog.Part(p.Type);
                float Fit(float v) => info == null ? v : Mathf.Sign(v) * Mathf.Clamp(Mathf.Abs(v), info.MinScale, info.MaxScale);
                p.Scale = new Vector3(Fit(p.Scale.x * ratio), p.Scale.y, Fit(p.Scale.z * ratio));
            }
        }
    }
}
