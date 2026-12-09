// 要望ごとに、公開した実験の記録で確かめたかを決める（発明のページの「まだ確かめていないこと」。2026-12-09）。API を呼ばない。 npm test
import { test } from "node:test";
import assert from "node:assert/strict";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { loadCatalog } from "../src/catalog.ts";
import { needChecks } from "../src/library/needcheck.ts";
import type { Invention } from "../src/library/schema.ts";

const here = path.dirname(fileURLToPath(import.meta.url));
const catalog = loadCatalog(path.join(here, "..", "catalog.json"));

type Need = Invention["needs"][number];
type Exp = Invention["experiments"][number];
const need = (n: string, status: Need["status"], blocks: string[], metrics?: string[]): Need =>
  ({ need: n, status, blocks: blocks.map((id) => ({ id, label: id })), ...(metrics ? { metrics } : {}), how: "", note: "" });
const exp = (title: string, keys: string[], o: { revision?: number; passed?: boolean | null; criteria?: string } = {}): Exp =>
  ({ title, metrics: keys.map((key) => ({ key })), revision: o.revision ?? 1, passed: o.passed === undefined ? true : o.passed, criteria: o.criteria ?? "" }) as unknown as Exp;

test("a need is checked only when a published experiment measured a metric it links to", () => {
  const needs = [
    need("雨を防ぐ", "simulated", ["rain_shield"]),
    need("倒れない", "simplified", [], ["standTipDeg"]),
    need("一日もつ", "simulated", [], ["batteryHours"]),
    need("何年も使える", "unverifiable", []),
  ];
  const [rain, tip, battery, years] = needChecks(needs, [exp("その場に立つ（雨）", ["coverageRatio", "totalMassKg"])], catalog);
  assert.deepEqual([rain.state, rain.by], ["checked", ["その場に立つ（雨）"]]);
  // 安全を確かめる実験はまだしていない：未実験で、確かめられる実験の名前を付ける
  assert.equal(tip.state, "untested");
  assert.deepEqual(tip.plans, ["安全を確かめる"]);
  assert.deepEqual([battery.state, battery.plans], ["untested", ["1日使う"]]);
  assert.equal(years.state, "unverifiable");
});

test("a need with no linked metric is untested without a plan; parts cost is measured in any experiment", () => {
  const [old, cost] = needChecks([need("家で置いても倒れない", "simplified", []), need("安く作れる", "simplified", [], ["partsCostJpy"])], [], catalog);
  assert.deepEqual([old.state, old.plans, old.anyExperiment], ["untested", [], false]);
  assert.deepEqual([cost.state, cost.plans, cost.anyExperiment], ["untested", [], true]);
});

test("the rain field exercises following and stabilizing, as in the app's legacy experiments", () => {
  const needs = [need("頭上追従", "simulated", ["follow_head"]), need("姿勢安定", "simulated", ["stabilize"]), need("ついてくる", "simulated", ["follow_user"])];
  const [head, stab, follow] = needChecks(needs, [exp("雨と風の実験場", ["coverageRatio", "wetnessScore", "energyWh"])], catalog);
  assert.deepEqual([head.state, stab.state, follow.state], ["checked", "checked", "untested"]);
  assert.ok(follow.plans.length > 0, "ついてくる機能は、道の実験で確かめられる");
});

test("only a passing experiment of the current revision checks a need; failing, old and unrelated runs do not", () => {
  const needs = [
    need("軽くて持ち運べる", "simplified", [], ["totalMassKg"]),
    need("一日中使える", "simulated", [], ["batteryHours"]),
    need("風を当てる", "simulated", ["blow_air"]),
  ];
  const runs = [
    exp("1日使う", ["batteryHours", "totalMassKg"], { revision: 1, passed: false }), // 前の版の不合格の電池の実験
    exp("音を確かめる", ["operatingNoiseDb", "totalMassKg"], { revision: 2, passed: true, criteria: "1 m 先の動く音 ≤ 40 dB" }), // 関係のない実験（総質量 9.5 kg）
    exp("その場に立つ（風）", ["breezeAtTargetMs", "totalMassKg"], { revision: 2, passed: false }), // 不合格の風の実験
  ];
  const [light, allDay, wind] = needChecks(needs, runs, catalog, 2);
  // 総質量はどの実験にも付く。目安を決めていない実験で測っただけ
  assert.deepEqual([light.state, light.anyExperiment], ["measured", true]);
  // 電池の実験は前の版だけ：今の版では未実験
  assert.deepEqual([allDay.state, allDay.plans], ["untested", ["1日使う"]]);
  // 風の実験は今の版で目安に届かなかった
  assert.deepEqual([wind.state, wind.by], ["short", ["その場に立つ（風）"]]);
  // 版を渡さないとき（前の呼び方）も、不合格の実験では確かめたにしない
  assert.equal(needChecks([needs[2]], runs, catalog)[0].state, "short");
});

test("a metric measured in every experiment checks a need only when its criterion was set and met", () => {
  const n = [need("軽くて持ち運べる", "simplified", [], ["totalMassKg"])];
  const run = (criteria: string, passed: boolean) => needChecks(n, [exp("音を確かめる", ["operatingNoiseDb", "totalMassKg"], { revision: 3, passed, criteria })], catalog, 3)[0].state;
  assert.equal(run("1 m 先の動く音 ≤ 40 dB・総質量 ≤ 1.5 kg", true), "checked");
  assert.equal(run("1 m 先の動く音 ≤ 40 dB・総質量 ≤ 1.5 kg", false), "short");
  assert.equal(run("1 m 先の動く音 ≤ 40 dB", true), "measured");
});
