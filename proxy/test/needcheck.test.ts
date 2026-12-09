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
const exp = (title: string, keys: string[]): Exp => ({ title, metrics: keys.map((key) => ({ key })) }) as unknown as Exp;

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
