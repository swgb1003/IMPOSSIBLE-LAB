// 設計を部品ごとに送る（SERVICE_READINESS 105。2026-12-07）。途中まで届いた JSON の読み取り。API を呼ばない。 npm test
import { test } from "node:test";
import assert from "node:assert/strict";
import { scanJson, previewPart, line } from "../src/stream.ts";
import { sanitizeId } from "../src/schemas.ts";

// 設計の答えの形（構造化出力と同じ並び）。文の中の "parts" や括弧で取り違えないか、名前の中の引用符も確かめる
const answer = JSON.stringify({
  status: "ok",
  message: "parts: [ { } ] と書いた文",
  suggestions: [],
  design: {
    name: "傘 \"ハンズフリー\"",
    tags: ["protection"],
    mount: "head",
    appearance: "standard",
    purpose: "手を使わずに雨をよける。{parts} の配列",
    parts: [
      { id: "canopy", type: "canopy", shape: "dome", material: "fabric", position: [0, 0.3, 0], scale: [1, 0.2, 1], model: "" },
      { id: "pole", type: "arm", shape: "cylinder", material: "aluminum", position: [0, 0.1, 0], scale: [0.02, 0.3, 0.02], model: "" },
      { id: "band", type: "strap", shape: "torus", material: "rubber", position: [0, 0, 0], scale: [0.2, 0.03, 0.2], model: "" },
    ],
    behaviors: [{ type: "rain_shield", targetPart: "canopy", parameters: [{ name: "radius", value: 0.5 }] }],
    functionMap: [],
    program: "",
    explain: "{\"overview\": \"parts\"}",
  },
});

test("design stream: parts come out one by one, only when finished", () => {
  let seen = 0;
  const order: string[] = [];
  for (let n = 1; n <= answer.length; n++) {
    const scan = scanJson(answer.slice(0, n), ["design", "parts"], [["design", "name"], ["design", "mount"]]);
    assert.ok(scan.items.length >= seen, "一度出た部品は消えない");
    for (const it of scan.items.slice(seen)) {
      const p = JSON.parse(it); // 途中で切れた部品は出ない
      order.push(p.id);
    }
    seen = scan.items.length;
    if (scan.items.length > 0) assert.equal(scan.scalars["design.mount"], "head", "部品より前の取り付け位置は、最初の部品までに読める");
  }
  assert.deepEqual(order, ["canopy", "pole", "band"]);
  const full = scanJson(answer, ["design", "parts"], [["design", "name"], ["design", "mount"]]);
  assert.equal(full.scalars["design.name"], "傘 \"ハンズフリー\"");
  // behaviors の parameters の name は design.name と取り違えない
  assert.equal(Object.keys(full.scalars).length, 2);
});

test("design stream: broken or unrelated JSON gives nothing", () => {
  assert.deepEqual(scanJson("", ["design", "parts"]).items, []);
  assert.deepEqual(scanJson('{"design":{"partsX":[{"a":1}]}}', ["design", "parts"]).items, []);
  assert.deepEqual(scanJson('{"other":{"parts":[{"a":1}]}}', ["design", "parts"]).items, []);
  assert.deepEqual(scanJson('{"design":{"parts":[{"a":1},', ["design", "parts"]).items, ['{"a":1}']);
});

test("design stream: a finished part becomes the app's part (shape from the part model)", () => {
  const modelShape = (type: string, id: string) => (type === "battery" && id === "bat-1" ? "cylinder" : null);
  const p = previewPart('{"id":"電池 1","type":"battery","shape":"box","material":"plastic","position":[0,0,0],"scale":[0.05,0,0.05],"model":"bat-1"}', 0, { sanitizeId, modelShape });
  assert.ok(p);
  assert.equal(p.shape, "cylinder");
  assert.equal(p.model, "bat-1");
  assert.deepEqual(p.scale, [0.05, 0.1, 0.05], "大きさ 0 は見える大きさにする");
  assert.match(String(p.id), /^[a-z0-9_-]+$/i);
  assert.equal(previewPart('{"type":"arm","position":[0,0],"scale":[1,1,1]}', 1, { sanitizeId, modelShape }), null, "座標が足りない部品は送らない");
  assert.equal(previewPart("{broken", 2, { sanitizeId, modelShape }), null);
  assert.ok(line({ event: "part" }).endsWith("\n"));
});
