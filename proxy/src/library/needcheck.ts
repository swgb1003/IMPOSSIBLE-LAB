// 要望ごとに、公開した実験の記録で確かめたかを決める（発明のページの「まだ確かめていないこと」。2026-12-09）。
// 要望の機能（blocks）と計測項目（metrics）から、その要望を確かめられる計測を出し、
// 公開した実験（REALITY）にその計測が 1 つでもあれば「確かめた」とする。
// 考え方はプロキシの計画の点検（planrules.ts）とアプリの FunctionMapView と同じ：
// 機能が要る計測（anyBlocks）と、機能の値を使う計測（usesBlocks）は、その機能の要望を確かめる。
import type { Catalog, MetricInfo } from "../catalog.ts";
import type { Invention } from "./schema.ts";

/** checked：実験で確かめた。untested：実験で確かめられるが、まだしていない。unverifiable：研究所では確かめられない。 */
export type NeedCheckState = "checked" | "untested" | "unverifiable";
export interface NeedCheck {
  state: NeedCheckState;
  /** untested のとき、確かめられる実験の名前（カタログの実験の名前。最大 2 つ）。結び付く計測が無ければ空。 */
  plans: string[];
  /** untested のとき、どの実験でも測れる計測（部品代など）で確かめられる。 */
  anyExperiment: boolean;
  /** checked のとき、確かめた実験の題名（公開した記録の題名。最大 3 つ）。 */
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

/** 要望ごとの確かめた状態（inv.needs と同じ順）。experiments は、サイトに出す実験（REALITY）だけを渡す。 */
export function needChecks(needs: Need[], experiments: Exp[], c: Catalog): NeedCheck[] {
  const info = new Map<string, MetricInfo>(c.experiments.metrics.map((m) => [m.key, m]));
  const runs = experiments.map((e) => ({ title: e.title, blocks: exercised(e, info), keys: new Set(e.metrics.map((m) => m.key)) }));
  return needs.map((n) => {
    if (n.status === "unverifiable") return { state: "unverifiable", plans: [], anyExperiment: false, by: [] };
    const keys = linkedMetrics(n, c);
    // 確かめた：要望の機能が実験で動いたか、要望の計測（動きで見せる要望は近づいて離れる実験の計測）を測った
    const hit = (r: (typeof runs)[number]) => n.blocks.some((b) => r.blocks.has(b.id)) || [...keys].some((k) => r.keys.has(k));
    const by = [...new Set(runs.filter(hit).map((r) => r.title))].slice(0, 3);
    if (by.length) return { state: "checked", plans: [], anyExperiment: false, by };
    return { state: "untested", ...plansFor(keys, c), by: [] };
  });
}
