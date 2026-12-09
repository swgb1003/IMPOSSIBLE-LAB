// AI の実験計画が、指示文の決まりを守っているかを点検する（SERVICE_READINESS 106。2026-12-07）。
// ・決まった直し方がある違反は、ここで直して fixes に書く（基準を外す・規格の上限にそろえる）。
// ・直せない違反（測れない計画）は、計画ごと外して dropped に理由を書く。全部外れたときは、呼び出し側が理由を添えて AI に 1 回だけ頼み直す。
// 計画の形の検証（計測が測れるか・範囲など）は、これまでどおりアプリの検証器が唯一の基準。ここでは指示文の決まりだけを見る。
import type { Catalog, MetricInfo } from "./catalog.ts";

export interface AppCriterion { metric: string; op: string; value: number; reason: string }
export interface AppPlan {
  title: string; aim: string;
  plan: { scenario: string; metrics: string[]; criteria: AppCriterion[]; modules: { type: string }[]; [k: string]: unknown };
}
interface DnaPart { id?: string; type?: string; shape?: string; position?: number[]; scale?: number[] }
interface DnaLike {
  mount?: string;
  parts?: DnaPart[];
  behaviors?: { type?: string; targetPart?: string }[];
  functionMap?: { need?: string; blocks?: string[]; metrics?: string[]; status?: string }[];
  program?: unknown;
}

/** 使い方で良い向きが変わる計測（保温と保冷の最後の温度）。アプリの ExperimentPlanJson.TwoSidedMetrics と同じ。 */
const TWO_SIDED = new Set(["endTempC"]);

/**
 * 計測の良い向きと逆の基準・どんな結果でも満たす基準なら、その理由（使えるなら null）。
 * アプリの ExperimentPlanJson.CriterionDirectionError と同じ決まり（SERVICE_READINESS 127）。
 */
export function directionProblem(m: MetricInfo, k: { op: string; value: number }): string | null {
  if (k.op !== ">=" && k.op !== "<=") return null;
  const good = m.lowerIsBetter ? "<=" : ">=";
  if (!TWO_SIDED.has(m.key) && k.op !== good) return `${m.lowerIsBetter ? "小さい" : "大きい"}ほど良い計測なのに逆向き`;
  if ((k.op === ">=" && k.value <= m.min) || (k.op === "<=" && k.value >= m.max)) return "どんな結果でも満たす";
  return null;
}

/** 動作プログラムの基準を 1 つ選ぶ順（期待どおりに動いたかが本題）。 */
const PROGRAM_ORDER = ["expectationRate", "reactionTime", "ruleFiredCount"];

export interface PlanRuleResult { plans: AppPlan[]; fixes: string[]; dropped: string[] }

/** ヘルメットか（アプリの SafetyCriteria.IsHelmet と同じ見分け方）。 */
export function isHelmet(dna: DnaLike): boolean {
  return (dna.parts ?? []).some((p) => p.type === "helmet_shell")
    || (dna.mount === "head" && (dna.behaviors ?? []).some((b) => b.type === "impact_cushion"));
}

/** 部品の半分の大きさ（アプリの LayoutFixer.Half と同じ。車輪・ローラーの円柱は横倒し）。 */
function half(p: DnaPart): [number, number, number] {
  const s = (p.scale ?? [0.1, 0.1, 0.1]).map((v) => Math.abs(Number(v) || 0) / 2);
  const sideways = (p.type === "wheel" || p.type === "roller") && (p.shape ?? "box") === "cylinder";
  return sideways ? [s[1], s[0], s[2]] : [s[0], s[1], s[2]];
}

/** a の箱が b の箱の中に入っているか（アプリの CheckModels.Inside と同じ）。 */
function inside(a: DnaPart, b: DnaPart): boolean {
  const ha = half(a), hb = half(b), pa = a.position ?? [0, 0, 0], pb = b.position ?? [0, 0, 0];
  for (let k = 0; k < 3; k++) if (Math.abs((pa[k] ?? 0) - (pb[k] ?? 0)) + ha[k] > hb[k] + 1e-4) return false;
  return true;
}

/** 検知する機能の部品が、ほかの部品の箱の中にあるか（郵便受けの中の手紙を見るセンサーなど）。 */
function detectorEnclosed(dna: DnaLike): string | null {
  const det = (dna.behaviors ?? []).find((b) => b.type === "detect");
  const parts = dna.parts ?? [];
  const sensor = det?.targetPart ? parts.find((p) => p.id === det.targetPart) : undefined;
  if (!sensor) return null;
  const box = parts.find((p) => p !== sensor && inside(sensor, p));
  return box ? (box.id ?? box.type ?? "箱") : null;
}

/**
 * 計画を点検する。wish（利用者が確かめたいことを書いた）ときは、要望に無い計測の基準も外さない。
 */
export function checkPlanRules(plans: AppPlan[], dnaIn: unknown, c: Catalog, opts: { wish?: boolean } = {}): PlanRuleResult {
  const dna = (dnaIn ?? {}) as DnaLike;
  const fixes: string[] = [], dropped: string[] = [];
  const info = new Map<string, MetricInfo>(c.experiments.metrics.map((m) => [m.key, m]));
  const byBlock = new Map<string, string[]>();
  // 要望の機能で測れる計測：その機能が要る計測と、その機能の値を使う計測（くっつく → 取り付けの余裕など。アプリの PlanCandidates.BlocksExercised と同じ）
  for (const m of c.experiments.metrics) for (const b of [...(m.anyBlocks ?? []), ...(m.usesBlocks ?? [])]) byBlock.set(b, [...(byBlock.get(b) ?? []), m.key]);
  // 確かめられる要望ごとの計測（要望の metrics と、要望の機能で測れる計測）
  const needs = (dna.functionMap ?? []).filter((n) => n.status !== "unverifiable")
    .map((n) => new Set([...(n.metrics ?? []), ...(n.blocks ?? []).flatMap((b) => byBlock.get(b) ?? [])]));
  // 動作プログラムがあるときの、近づいて離れる実験の計測（プログラムの期待で確かめる。指示文で計画を作るよう求めている）
  const hasProgram = dna.program != null && typeof dna.program === "object";
  const programMetric = (k: string) => hasProgram && (info.get(k)?.scenarios ?? []).every((s) => s === "approach_device") && (info.get(k)?.scenarios ?? []).length > 0;
  const helmet = isHelmet(dna);
  const enclosed = detectorEnclosed(dna);
  const label = (k: string) => info.get(k)?.labelJa ?? k;

  const out: AppPlan[] = [];
  for (const p of plans) {
    const title = p.title || p.plan.scenario;
    // 箱の中を見るセンサーは、周りに置いた人や物の検知では測れない（指示文：郵便受けの中の手紙など）
    if (enclosed && (p.plan.metrics.includes("detectionRate") || p.plan.modules.some((m) => m.type === "targets"))) {
      dropped.push(`「${title}」：検知のセンサーが部品「${enclosed}」の中にあり、周りに置いた人や物の検知では測れない（箱の中を見る要望は unverifiable にする）`);
      continue;
    }
    const kept: AppCriterion[] = [];
    const usedNeeds = new Set<number>();
    // 動作プログラムの基準は 1 つ：期待の達成率 → 反応時間 → 動作の回数の順に選ぶ
    const programPick = PROGRAM_ORDER.find((key) => p.plan.criteria.some((k) => k.metric === key && programMetric(key) && !needs.some((s) => s.has(key))));
    for (const k0 of p.plan.criteria) {
      const k = { ...k0 };
      const m = info.get(k.metric);
      // 規格で確かめた上限より緩い基準は、上限にそろえる（アプリの検証器はこの計画を断るので、外れないように直す）
      const v = m?.verifiedLimit;
      if (v && (v.appliesTo === "" || (v.appliesTo === "helmet" && helmet)) && (k.op !== v.op || (v.op === "<=" ? k.value > v.value : k.value < v.value))) {
        fixes.push(`「${title}」：${label(k.metric)}の基準 ${k.op} ${k.value} を${v.sourceJa} ${v.op} ${v.value} にした`);
        k.op = v.op; k.value = v.value;
      }
      // 逆向きの基準と、どんな結果でも満たす基準は、既定の基準に置き換えるか外す（アプリの検証器が断る。SERVICE_READINESS 127）
      const bad = m ? directionProblem(m, k) : null;
      if (m && bad) {
        const d = m.defaultCriterion;
        if (d && !directionProblem(m, d)) {
          fixes.push(`「${title}」：${label(k.metric)}の基準 ${k.op} ${k.value} は${bad}なので、既定の ${d.op} ${d.value} にした`);
          k.op = d.op; k.value = d.value; k.reason = "アプリの既定の目安";
        } else {
          fixes.push(`「${title}」：${label(k.metric)}の基準 ${k.op} ${k.value} は${bad}なので外した（計測は残す）`);
          continue;
        }
      }
      // 安全と体の負担の基準は、要望に無くても外さない（厳しくする方向なので）
      if (m?.bodyOrSafety || opts.wish) { kept.push(k); continue; }
      const of = needs.map((s, i) => (s.has(k.metric) ? i : -1)).filter((i) => i >= 0);
      if (of.length === 0 && programMetric(k.metric)) {
        if (k.metric !== programPick) { fixes.push(`「${title}」：動作プログラムの基準は 1 つまでなので、${label(k.metric)}の基準を外した`); continue; }
        kept.push(k); continue;
      }
      if (of.length === 0) { fixes.push(`「${title}」：要望に無い${label(k.metric)}の基準を外した（計測は残す）`); continue; }
      if (of.every((i) => usedNeeds.has(i))) { fixes.push(`「${title}」：基準は要望ごとに 1 つまでなので、${label(k.metric)}の基準を外した（計測は残す）`); continue; }
      of.forEach((i) => usedNeeds.add(i));
      kept.push(k);
    }
    out.push({ ...p, plan: { ...p.plan, criteria: kept } });
  }
  return { plans: out, fixes, dropped };
}

/** AI の計画の答え（アプリの形に直したもの）。ok は status が "ok" か。 */
export interface PlanAnswer { ok: boolean; plans: AppPlan[]; message: string }
export interface PlanRun extends PlanRuleResult { retried: boolean; message: string }

/**
 * 計画を点検し、全部が外れたときだけ、外した理由を添えて AI に 1 回だけ頼み直す（106 番）。
 * ask は頼み直しの添え書きを受け取り、AI の答えを返す（サーバーは Claude を呼ぶ。試験は作り物を渡す）。
 */
export async function planWithRules(first: PlanAnswer, ask: (note: string) => Promise<PlanAnswer>, dna: unknown, c: Catalog, opts: { wish?: boolean } = {}): Promise<PlanRun> {
  let checked = checkPlanRules(first.plans, dna, c, opts);
  const fixes = [...checked.fixes], dropped = [...checked.dropped];
  let message = first.message, retried = false;
  if (checked.plans.length === 0 && dropped.length > 0) {
    retried = true;
    const again = await ask("\n前の答えの実験計画は、次の理由で使えなかった。指示の決まりを守って作り直す（合う実験が無ければ status を unsupported にする）：\n"
      + dropped.map((d) => `- ${d}`).join("\n"));
    if (again.ok && again.plans.length > 0) {
      checked = checkPlanRules(again.plans, dna, c, opts);
      fixes.push(...checked.fixes); dropped.push(...checked.dropped);
      message = again.message;
    }
  }
  return { plans: checked.plans, fixes, dropped, retried, message };
}
