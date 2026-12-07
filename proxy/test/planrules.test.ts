// 実験計画の決まりの点検（SERVICE_READINESS 106。2026-12-07）。API を呼ばない。 npm test
import { test } from "node:test";
import assert from "node:assert/strict";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { loadCatalog } from "../src/catalog.ts";
import { checkPlanRules, isHelmet, type AppPlan } from "../src/planrules.ts";

const here = path.dirname(fileURLToPath(import.meta.url));
const catalog = loadCatalog(path.join(here, "..", "catalog.json"));

const plan = (title: string, scenario: string, metrics: string[], criteria: [string, string, number][], modules: string[] = []): AppPlan => ({
  title, aim: "",
  plan: { scenario, metrics, modules: modules.map((type) => ({ type })), criteria: criteria.map(([metric, op, value]) => ({ metric, op, value, reason: "" })) },
});

test("catalog exports safety flags and verified limits", () => {
  const m = new Map(catalog.experiments.metrics.map((x) => [x.key, x]));
  assert.equal(m.get("pinchForceN")?.bodyOrSafety, true);
  assert.deepEqual({ op: m.get("pinchForceN")?.verifiedLimit?.op, value: m.get("pinchForceN")?.verifiedLimit?.value }, { op: "<=", value: 140 });
  assert.equal(m.get("peakImpactG")?.verifiedLimit?.appliesTo, "helmet");
  assert.equal(m.get("partsCostJpy")?.bodyOrSafety, false);
});

test("criteria for metrics no need lists are dropped; safety criteria stay", () => {
  const dna = {
    mount: "ground", parts: [{ id: "b", type: "body", position: [0, 0, 0], scale: [0.3, 0.3, 0.3] }],
    behaviors: [{ type: "spray_water", targetPart: "b" }],
    functionMap: [{ need: "花に水をやる", blocks: ["spray_water"], status: "simulated" }, { need: "においを消す", blocks: [], status: "unverifiable" }],
  };
  const r = checkPlanRules([plan("水やり", "stand", ["gardenCoverRatio", "partsCostJpy", "pinchForceN"],
    [["gardenCoverRatio", ">=", 0.8], ["partsCostJpy", "<=", 5000], ["pinchForceN", "<=", 100]], ["garden"])], dna, catalog);
  assert.deepEqual(r.plans[0].plan.criteria.map((c) => c.metric), ["gardenCoverRatio", "pinchForceN"]);
  assert.deepEqual(r.plans[0].plan.metrics, ["gardenCoverRatio", "partsCostJpy", "pinchForceN"], "計測は残す");
  assert.equal(r.fixes.length, 1);
  assert.match(r.fixes[0], /要望に無い/);
  // 利用者が確かめたいことを書いたときは外さない
  const w = checkPlanRules([plan("水やり", "stand", ["gardenCoverRatio", "partsCostJpy"], [["partsCostJpy", "<=", 5000]], ["garden"])], dna, catalog, { wish: true });
  assert.equal(w.plans[0].plan.criteria.length, 1);
});

test("at most one criterion per need (the first one stays)", () => {
  const dna = {
    mount: "ground", parts: [{ id: "n", type: "nozzle", position: [0, 0, 0], scale: [0.05, 0.05, 0.05] }],
    behaviors: [{ type: "spray_water", targetPart: "n" }],
    functionMap: [{ need: "花に水をやる", blocks: ["spray_water"], status: "simulated" }],
  };
  const r = checkPlanRules([plan("水やり", "stand", ["gardenCoverRatio", "waterReachM"], [["gardenCoverRatio", ">=", 0.8], ["waterReachM", ">=", 2]], ["garden"])], dna, catalog);
  assert.deepEqual(r.plans[0].plan.criteria.map((c) => c.metric), ["gardenCoverRatio"]);
  assert.match(r.fixes[0], /要望ごとに 1 つまで/);
});

test("a criterion looser than a verified limit is tightened to the limit", () => {
  const dna = { mount: "fixed", parts: [], behaviors: [], functionMap: [] };
  const r = checkPlanRules([plan("はさみ込み", "safety_check", ["pinchForceN"], [["pinchForceN", "<=", 200]])], dna, catalog);
  assert.deepEqual([r.plans[0].plan.criteria[0].op, r.plans[0].plan.criteria[0].value], ["<=", 140]);
  // ヘルメットの衝撃は、ヘルメットのときだけ
  const helmet = { mount: "head", parts: [{ id: "s", type: "helmet_shell" }], behaviors: [], functionMap: [] };
  assert.ok(isHelmet(helmet));
  const h = checkPlanRules([plan("落下", "drop_test", ["peakImpactG"], [["peakImpactG", "<=", 400]])], helmet, catalog);
  assert.equal(h.plans[0].plan.criteria[0].value, 300);
  const box = checkPlanRules([plan("落下", "drop_test", ["peakImpactG"], [["peakImpactG", "<=", 400]])], { mount: "ground", parts: [], behaviors: [], functionMap: [] }, catalog);
  assert.equal(box.plans[0].plan.criteria[0].value, 400);
  assert.equal(box.fixes.length, 0);
});

test("a detection plan is dropped when the sensor sits inside a box (letter in a mailbox)", () => {
  const dna = {
    mount: "fixed",
    parts: [{ id: "box", type: "container", position: [0, 0, 0], scale: [0.34, 0.4, 0.16] }, { id: "eye", type: "sensor", position: [0, 0.19, 0.03], scale: [0.013, 0.004, 0.018] }],
    behaviors: [{ type: "detect", targetPart: "eye" }, { type: "notify_phone", targetPart: "" }],
    functionMap: [{ need: "スマホに知らせる", blocks: ["notify_phone"], status: "simulated" }],
  };
  const r = checkPlanRules([
    plan("検知", "stand", ["detectionRate"], [["detectionRate", ">=", 0.8]], ["targets"]),
    plan("スマホ", "stand", ["phoneMarginDb"], [["phoneMarginDb", ">=", 0]], ["phone"]),
  ], dna, catalog);
  assert.deepEqual(r.plans.map((p) => p.title), ["スマホ"]);
  assert.equal(r.dropped.length, 1);
  assert.match(r.dropped[0], /box/);
  // センサーが箱の外にあれば外さない
  dna.parts[1].position = [0, 0.3, 0.1];
  assert.equal(checkPlanRules([plan("検知", "stand", ["detectionRate"], [], ["targets"])], dna, catalog).plans.length, 1);
});

test("program plans keep one program criterion", () => {
  const dna = {
    mount: "fixed", parts: [{ id: "lid", type: "panel", position: [0, 0, 0], scale: [0.3, 0.02, 0.3] }],
    behaviors: [{ type: "open_close", targetPart: "lid" }], program: { rules: [] },
    functionMap: [{ need: "近づくと開く", blocks: ["open_close"], status: "simulated" }],
  };
  const r = checkPlanRules([plan("近づく", "approach_device", ["expectationRate", "reactionTime", "ruleFiredCount", "openWaitSec"],
    [["ruleFiredCount", ">=", 1], ["reactionTime", "<=", 1], ["expectationRate", ">=", 0.8], ["openWaitSec", "<=", 2]])], dna, catalog);
  // 期待の達成率を残し、開く機能の要望の計測（待つ時間）も残す
  assert.deepEqual(r.plans[0].plan.criteria.map((c) => c.metric), ["expectationRate", "openWaitSec"]);
});
