using System;
using System.Collections.Generic;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>規格で確かめた、安全に関わる計測の上限（これより緩い合格の基準は、検証で断る）。</summary>
    public sealed class VerifiedLimit
    {
        public string Metric = "", Op = "<=", SourceJa = "";
        public float Value;
        /// <summary>この上限を当てはめる発明か。</summary>
        public Func<InventionDna, bool> Applies = _ => true;
        /// <summary>当てはめる発明の種類（"" はすべて、"helmet" はヘルメット）。AI 用のカタログに書き出し、サーバーも同じ見分け方で使う。</summary>
        public string AppliesTo = "";
    }

    /// <summary>
    /// 合格の基準を、AI が緩めにできないようにする（2026-12-03）。
    /// ・規格で確かめた上限（Verified）より緩い基準は、検証で断る。AI への指示にも同じ値を書いている（proxy/src/prompts.ts）。
    /// ・出典を確かめていないアプリの既定の目安（ExperimentCatalog.DefaultCriteria）より緩い基準は断らず、結果の画面に既定の目安を並べて見せる。
    /// 衝撃の既定の 100 G は「中身が壊れにくい目安」で、ヘルメットには当てはめない（ヘルメットは規格の 300 g で断る）。
    /// </summary>
    public static class SafetyCriteria
    {
        public static readonly VerifiedLimit[] Verified =
        {
            // ISO/TS 15066:2016 A.3.2 の手・指（指先・手のひら・手の甲）の準静的な接触の上限。規格の表を写した製品の資料で確かめた
            new VerifiedLimit { Metric = "pinchForceN", Op = "<=", Value = 140f, SourceJa = "ISO/TS 15066 の手・指の上限" },
            // 米国の自転車用ヘルメットの規格 16 CFR 1203.12：どの衝撃でも最大の加速度は 300 g を超えない
            new VerifiedLimit { Metric = "peakImpactG", Op = "<=", Value = 300f, SourceJa = "自転車用ヘルメットの規格 16 CFR 1203.12 の上限", Applies = IsHelmet, AppliesTo = "helmet" },
            // IEC 62368-1 の TS1：1 分を超えて触れる場合は金属も樹脂も 48 °C（UL の技術資料の表の抜粋で確かめた。2026-12-07）。
            // 倒れかかって離れられない場合も含むので、身に付けない物にも当てはめる。身に付ける物は、既定の目安（長く触れる 43 °C）を結果の画面に並べる
            new VerifiedLimit { Metric = "surfaceTempC", Op = "<=", Value = 48f, SourceJa = "IEC 62368-1 の、1 分を超えて触れる場合の上限" },
        };

        /// <summary>安全と体の負担に関わる計測（既定の目安より緩い基準なら、結果の画面に既定の目安を並べる）。</summary>
        public static readonly HashSet<string> BodyAndSafetyMetrics = new HashSet<string>
        {
            "pinchForceN", "peakImpactG", "surfaceTempC", "operatingNoiseDb", "neckMomentNm", "walkLoadRatio", "mountLoadRatio",
            "viewBlockedRatio", "painRatio", "standTipDeg", "ropeSafetyRatio", "seatLoadRatio", "backTipRatio", "slopeHoldRatio", "liftIndex", "burnMarginC", "handleOffMm", "bodyWeightRatio",
            // 2026-12-25：分野の実験
            "slamSpeedMps", "lowBackLoadRatio", "shoulderKPa", "buoyancyRatio", "tiltMarginDeg", "landingSpeedMps", "landingG", "openBladeCount", "scorchMarginC",
            "currentMargin", "fuseSec", "emergencyStopSec", "slipMargin", "leanMargin", "fallForceKN", "insideDb", "petHoldRatio", "swingLoadRatio",
        };

        /// <summary>頭を守るヘルメットか（ヘルメットの殻の部品がある、または頭に付けて衝撃を和らげる機能がある）。</summary>
        public static bool IsHelmet(InventionDna dna) =>
            dna != null && (dna.Parts.Any(p => p.Type == "helmet_shell") || (dna.Mount == "head" && dna.FindBehavior("impact_cushion") != null));

        /// <summary>規格で確かめた上限より緩い基準なら、検証の誤りを足す。</summary>
        public static void Check(PlanCriterion c, InventionDna dna, List<string> errors)
        {
            if (c == null) return;
            foreach (var v in Verified.Where(v => v.Metric == c.Metric && v.Applies(dna)))
            {
                var info = ExperimentCatalog.Metric(c.Metric);
                string limit = info != null ? MetricText.Criterion(info, v.Op, v.Value) : $"{c.Metric} {v.Op} {v.Value}";
                if (c.Op != v.Op || Looser(c, v.Op, v.Value))
                    errors.Add($"合格条件が{v.SourceJa}より緩いので使えません（{limit} にしてください）");
            }
        }

        /// <summary>
        /// 出典を確かめていない既定の目安より緩い基準なら、その既定の目安（無ければ null）。
        /// 規格で確かめた上限がある計測は検証で断るので、ここでは出さない。
        /// </summary>
        public static PlanCriterion LooserDefault(PlanCriterion c, InventionDna dna)
        {
            if (c == null || !BodyAndSafetyMetrics.Contains(c.Metric)) return null;
            // 身に付けるやけどの目安（長く触れる 43 °C）は、確かめた上限（1 分を超える 48 °C）より厳しいので、上限があっても並べる
            bool wornBurn = c.Metric == "surfaceTempC" && CheckModels.WornOnBody(dna);
            if (!wornBurn && Verified.Any(v => v.Metric == c.Metric && v.Applies(dna))) return null;
            if (c.Metric == "peakImpactG" && IsHelmet(dna)) return null;
            // 表面温度の既定の条件は「やけどの目安までの余裕」に移した（D-81）。身に付ける物は、長く触れる目安と比べる
            if (wornBurn)
            {
                var longTerm = new PlanCriterion { Metric = "surfaceTempC", Op = "<=", Value = BlockCoefficients.V("burnLimitC"), Reason = "長く触れても低温やけどしにくい温度" };
                return c.Op != longTerm.Op || Looser(c, longTerm.Op, longTerm.Value) ? longTerm : null;
            }
            var def = ExperimentCatalog.DefaultCriteria.FirstOrDefault(d => d.Metric == c.Metric);
            if (def == null) return null;
            return c.Op != def.Op || Looser(c, def.Op, def.Value) ? def : null;
        }

        static bool Looser(PlanCriterion c, string op, float value) =>
            op == "<=" ? c.Value > value + 1e-4f : c.Value < value - 1e-4f;
    }
}
