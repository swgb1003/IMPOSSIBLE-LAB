// 要望ごとに、公開した実験の記録で確かめたかを決める（発明のページの「まだ確かめていないこと」。2026-12-09）。
// 要望の機能（blocks）と計測項目（metrics）から、その要望を確かめられる計測を出し、
// 今の版の公開した実験（REALITY）が目安を満たし、その計測を測っていれば「確かめた」とする。
// 前の版の実験・目安に届かなかった実験・どの実験にも付く計測（総質量・部品代）を測っただけの実験では「確かめた」にしない
// （それまでは、不合格の実験や関係のない音の実験でも「すべて実験で確かめました」と出ていた。2026-12-09）。
// 考え方はプロキシの計画の点検（planrules.ts）とアプリの FunctionMapView と同じ：
// 機能が要る計測（anyBlocks）と、機能の値を使う計測（usesBlocks）は、その機能の要望を確かめる。
import type { Catalog, MetricInfo } from "../catalog.ts";
import type { Invention } from "./schema.ts";

/**
 * checked：今の版の実験で目安を満たした。short：今の版で測ったが、その実験は目安に届かなかった。
 * measured：今の版で測ったが、目安を決めていない（どの実験にも付く計測だけ、または合否の無い実験）。
 * untested：実験で確かめられるが、まだしていない。unverifiable：研究所では確かめられない。
 */
export type NeedCheckState = "checked" | "short" | "measured" | "untested" | "unverifiable";
export interface NeedCheck {
  state: NeedCheckState;
  /** untested のとき、確かめられる実験の名前（カタログの実験の名前。最大 2 つ）。結び付く計測が無ければ空。 */
  plans: string[];
  /** untested のとき、どの実験でも測れる計測（部品代など）で確かめられる。 */
  anyExperiment: boolean;
  /** checked・short・measured のとき、その実験の題名（公開した記録の題名。最大 3 つ）。 */
  by: string[];
}

type Need = Invention["needs"][number];
type Exp = Invention["experiments"][number];

/**
 * 前からある実験場（雨と風・ついてくる道・飛んで向かう）は、その実験場のモデルが使う機能を確かめる
 * （アプリの PlanCandidates.LegacyBlocks と同じ。その実験場だけの計測があれば、その実験場の記録とみなす）。
 */
const LEGACY: { scenario: string; module?: string; blocks: string[] }[] = [
  { scenario: "stand", module: "rain", blocks: ["rain_shield", "follow_head", "stabilize"] },
  { scenario: "walk_route", blocks: ["follow_user", "avoid_obstacle", "carry_load"] },
  { scenario: "fly_to_target", blocks: ["hover", "move_forward", "stabilize"] },
];

/** 実験で動いて結果に効いた機能：測った計測が要る機能と、その値を使う機能（アプリの BlocksExercised と同じ）。 */
function exercised(e: Exp, info: Map<string, MetricInfo>): Set<string> {
  const set = new Set<string>();
  for (const { key } of e.metrics) {
    const m = info.get(key);
    if (!m) continue;
    for (const b of [...(m.anyBlocks ?? []), ...(m.usesBlocks ?? [])]) set.add(b);
    for (const l of LEGACY) {
      const only = m.scenarios.length === 1 && m.scenarios[0] === l.scenario;
      if (only && (l.module ? (m.modules ?? []).includes(l.module) : true)) for (const b of l.blocks) set.add(b);
    }
  }
  return set;
}

/** 要望を確かめられる計測のキー（まだ実験していない要望の、確かめられる実験の名前に使う）。 */
function linkedMetrics(n: Need, c: Catalog): Set<string> {
  const blocks = new Set(n.blocks.map((b) => b.id));
  const keys = new Set<string>(n.metrics ?? []);
  for (const m of c.experiments.metrics) {
    if ([...(m.anyBlocks ?? []), ...(m.usesBlocks ?? [])].some((b) => blocks.has(b))) keys.add(m.key);
    if (n.status === "demonstrated" && m.scenarios.length > 0 && m.scenarios.every((s) => s === "approach_device")) keys.add(m.key);
    // 前からある実験場の機能は、その実験場だけの計測で確かめる
    for (const l of LEGACY) {
      const only = m.scenarios.length === 1 && m.scenarios[0] === l.scenario && (l.module ? (m.modules ?? []).includes(l.module) : true);
      if (only && l.blocks.some((b) => blocks.has(b))) keys.add(m.key);
    }
  }
  return keys;
}

/** どの実験でも測れるとみなす、実験の種類の数（部品代・総質量は 15 種類で測れる）。 */
const ANY_EXPERIMENT = 5;

/** 計測が測れる実験の名前（カタログの順）。どの実験でも測れる計測があれば any。 */
function plansFor(keys: Set<string>, c: Catalog): { plans: string[]; anyExperiment: boolean } {
  const info = new Map<string, MetricInfo>(c.experiments.metrics.map((m) => [m.key, m]));
  const metrics = [...keys].map((k) => info.get(k)).filter((m): m is MetricInfo => !!m);
  const ids = new Set(metrics.filter((m) => m.scenarios.length < ANY_EXPERIMENT).flatMap((m) => m.scenarios));
  const plans = c.experiments.scenarios.filter((s) => ids.has(s.id)).map((s) => s.labelJa).slice(0, 2);
  return { plans, anyExperiment: plans.length === 0 && metrics.some((m) => m.scenarios.length >= ANY_EXPERIMENT) };
}

/** 合格の目安の文（「総質量 ≤ 1.5 kg・…」。アプリの MetricText.Criterion）に、その計測の目安が入っているか。 */
const inCriteria = (criteria: string, m: MetricInfo | undefined) =>
  !!m && criteria.split("・").some((t) => t.startsWith(m.labelJa + " ") || t.startsWith(m.labelJa + "："));

/**
 * 要望ごとの確かめた状態（inv.needs と同じ順）。experiments は、サイトに出す実験（REALITY）だけを渡す。
 * revision を渡すと、その版（今の版）の実験だけで決める。
 */
export function needChecks(needs: Need[], experiments: Exp[], c: Catalog, revision?: number): NeedCheck[] {
  const info = new Map<string, MetricInfo>(c.experiments.metrics.map((m) => [m.key, m]));
  const current = revision == null ? experiments : experiments.filter((e) => e.revision === revision);
  const runs = current.map((e) => ({
    title: e.title, passed: e.passed, criteria: e.criteria ?? "",
    blocks: exercised(e, info), keys: new Set(e.metrics.map((m) => m.key)),
  }));
  // どの実験にも付く計測（総質量・部品代など）。測っただけでは、その要望を確かめたことにしない
  const common = (k: string) => (info.get(k)?.scenarios.length ?? 0) >= ANY_EXPERIMENT;
  return needs.map((n) => {
    if (n.status === "unverifiable") return { state: "unverifiable", plans: [], anyExperiment: false, by: [] };
    const keys = linkedMetrics(n, c);
    type Run = (typeof runs)[number];
    // 要望の機能が実験で動いたか、要望に結び付く実験ごとの計測（どの実験にも付く計測は除く）を測った
    const specific = (r: Run) => n.blocks.some((b) => r.blocks.has(b.id)) || [...keys].some((k) => !common(k) && r.keys.has(k));
    // どの実験にも付く計測は、その計測の目安を決めた実験だけで確かめる
    const judged = (r: Run) => specific(r) || [...keys].some((k) => common(k) && r.keys.has(k) && inCriteria(r.criteria, info.get(k)));
    const measured = (r: Run) => judged(r) || [...keys].some((k) => r.keys.has(k));
    const titles = (rs: Run[]) => [...new Set(rs.map((r) => r.title))].slice(0, 3);
    const met = runs.filter((r) => judged(r) && r.passed === true);
    if (met.length) return { state: "checked", plans: [], anyExperiment: false, by: titles(met) };
    const short = runs.filter((r) => judged(r) && r.passed === false);
    if (short.length) return { state: "short", plans: [], anyExperiment: false, by: titles(short) };
    const seen = runs.filter(measured);
    if (seen.length) return { state: "measured", ...plansFor(keys, c), by: titles(seen) };
    return { state: "untested", ...plansFor(keys, c), by: [] };
  });
}
