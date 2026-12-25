using System.Globalization;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 計測値と合格の目安の書き方をそろえる。0〜1 の割合は「70 %」、はい・いいえの計測は「越えた／越えられない」と書く
    /// （同じ値が 0.70 と 70% で混ざらないように）。
    /// </summary>
    public static class MetricText
    {
        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        /// <summary>単位がなく 0〜1 の値（割合）か。はい・いいえの計測は除く。</summary>
        public static bool IsRatio(MetricInfo i) => i != null && !i.YesNo && string.IsNullOrWhiteSpace(i.Unit) && i.Min >= 0f && i.Max <= 1f + 1e-6f;

        public static string Value(MetricInfo i, float v, string format = "0.00", string unit = "")
        {
            if (i == null) return v.ToString(format, Ci) + unit;
            if (i.YesNo) return v >= 0.5f ? i.YesText : i.NoText;
            if (IsRatio(i)) return (v * 100f).ToString("0.#", Ci) + " %";
            return v.ToString(i.Format, Ci) + i.Unit;
        }

        public static string Value(string metricKey, float v, string format = "0.00", string unit = "") =>
            Value(ExperimentCatalog.Metric(metricKey), v, format, unit);

        /// <summary>計測値と並べて出すときの目安。できたかどうかの計測は、値と判定が横にあるので名前だけ（「段差を越えられたか」）。</summary>
        public static string Goal(PlanCriterion c)
        {
            var i = c != null ? ExperimentCatalog.Metric(c.Metric) : null;
            if (i == null) return "";
            return i.YesNo && c.Op == ">=" ? i.LabelJa : Criterion(i, c.Op, c.Value);
        }

        /// <summary>合格の目安（例：「日陰率 ≥ 70 %」「段差を越えられたか：越えた」）。</summary>
        public static string Criterion(MetricInfo i, string op, float value)
        {
            if (i == null) return "";
            if (i.YesNo) return $"{i.LabelJa}：{(op == ">=" ? i.YesText : i.NoText)}";
            return $"{i.LabelJa} {(op == ">=" ? "≥" : "≤")} {Value(i, value).Trim()}";
        }
    }
}
