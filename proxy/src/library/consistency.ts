// 公開データの食い違いの検査（2026-11-29、D-61）。アプリの PublicationCheck と同じ決まりで、受け取るときにも確かめる。
// 部品表の重さの合計と全体の重さ、今の版の実験の重さと部品表、実験の部品代と部品表の推定価格の合計、電力を計算したのに電源が無い、計算の前提の値違いの重なり、課題が空。
// 2 つの検査がずれないように、同じ例（Assets/_ImpossibleLab/Tests/EditMode/Fixtures/consistency_cases.json）を両方のテストで回す。
import type { Invention } from "./schema.ts";

const POWER_SOURCES = new Set(["battery", "solar", "charger", "capacitor"]);

/** 数字を除いた形（同じ前提の、版ごとの値違いを見つける）。アプリの PublicationCheck.Shape と同じ。 */
export const shapeOf = (s: string) => s.replace(/[0-9０-９]+([.,][0-9]+)?/g, "#");

export function consistencyProblems(inv: Invention): string[] {
  const out: string[] = [];
  const total = inv.developer.totalMassKg;
  const masses = inv.parts.map((p) => p.massKg).filter((m): m is number => m != null);
  if (total != null && masses.length === inv.parts.length && masses.length > 0) {
    const sum = masses.reduce((a, b) => a + b, 0);
    if (Math.abs(sum - total) > Math.max(0.01, total * 0.01)) out.push(`部品表の重さの合計 ${sum.toFixed(2)} kg と、全体の重さ ${total.toFixed(2)} kg が違う`);
  }
  const prices = inv.parts.map((p) => p.priceJpy).filter((x): x is number => x != null);
  for (const e of inv.experiments.filter((x) => x.revision === inv.revision)) {
    // 部品代（推定価格の合計）は、部品表の推定価格を足したものと同じ（アプリの CostModel。2026-11-30）
    if (prices.length === inv.parts.length && prices.length > 0)
      for (const m of e.metrics.filter((x) => x.key === "partsCostJpy")) {
        const sum = prices.reduce((a, b) => a + b, 0);
        if (Math.abs(m.value - sum) > Math.max(1, inv.parts.length))
          out.push(`${e.title}の部品代 ${Math.round(m.value).toLocaleString("ja-JP")} 円と、部品表の推定価格の合計 ${Math.round(sum).toLocaleString("ja-JP")} 円が違う`);
      }
    if (total != null)
      for (const m of e.metrics.filter((x) => x.key === "massKg" || x.key === "totalMassKg"))
        if (Math.abs(m.value - total) > Math.max(0.02, total * 0.02)) out.push(`${e.title}の重さ ${m.value.toFixed(2)} kg と、部品表の重さ ${total.toFixed(2)} kg が違う`);
    if (e.metrics.some((m) => m.key === "powerW") && !inv.parts.some((p) => POWER_SOURCES.has(p.type)))
      out.push(`${e.title}で電力を計算したのに、部品表に電池や電源が無い`);
  }
  for (const p of inv.parts.filter((x) => x.origin === "assumed" && !x.basis.trim())) out.push(`計算で仮定した部品（${p.label}）に、重さの出し方が書かれていない`);
  const seen = new Set<string>();
  for (const a of inv.research.assumptions) {
    const k = shapeOf(a);
    if (seen.has(k)) out.push(`計算の前提に、数字だけ違う同じ前提が重なっている（${a.length <= 24 ? a : a.slice(0, 24) + "…"}）`);
    seen.add(k);
  }
  if (inv.developer.challenges.length === 0) out.push("現実にするための課題が空");
  return [...new Set(out)];
}
