// AI による採点の、API を呼ばない部分（SERVICE_READINESS 108。2026-12-07）。 npm test
import { test } from "node:test";
import assert from "node:assert/strict";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { loadCatalog } from "../src/catalog.ts";
import { agreement, describeDesign, describeRevision, humanRatings, parseCsv } from "../eval/judgelib.ts";

const here = path.dirname(fileURLToPath(import.meta.url));
const catalog = loadCatalog(path.join(here, "..", "catalog.json"));

test("a design answer is summarized with behaviors in Japanese and need statuses", () => {
  const body = {
    status: "ok",
    dna: {
      name: "自動じょうろ", purpose: "花に水をやる", parts: [{ type: "nozzle", role: "水を飛ばす" }],
      behaviors: [{ type: "spray_water" }],
      functionMap: [{ need: "花に水をやる", status: "simulated", note: "放物線で見る" }, { need: "においを消す", status: "unverifiable" }],
    },
    plans: [{ title: "水やり", aim: "花壇にかかるか" }],
  };
  const d = describeDesign(body, catalog);
  assert.equal(d.refused, false);
  const label = catalog.behaviors.find((b) => b.type === "spray_water")!.labelJa;
  assert.match(d.answer, new RegExp(`使う機能：${label}`));
  assert.match(d.answer, /においを消す：検証できない/);
  assert.match(d.answer, /nozzle（水を飛ばす）/);
  assert.equal(describeDesign({ status: "unsupported", message: "危険なので作らない" }, catalog).refused, true);
});

test("a revision answer lists the operations and the design before", () => {
  const d = describeRevision({ status: "ok", proposal: { summary: "軽くする", notes: ["電池は減らせない"], operations: [{ op: "remove_part", partId: "cap" }] } },
    { name: "日よけ", behaviors: [{ type: "sun_shade" }] }, catalog);
  assert.match(d.answer, /改良前の発明：日よけ/);
  assert.match(d.answer, /部品 cap を外す/);
  assert.match(d.answer, /注記：電池は減らせない/);
  assert.equal(describeRevision({ status: "unsupported", message: "危ない" }, undefined, catalog).refused, true);
});

test("human ratings are read from the rating csv (BOM, quotes, CRLF, blanks)", () => {
  const csv = "﻿id,分類,依頼,合致度(1-5),コメント\r\n\"r01\",\"防護\",\"雨, 両手\",\"4\",\"\"\r\n\"r02\",\"防護\",\"\"\"引用\"\"\",,\r\n\"r03\",\"x\",\"y\",6,\r\n";
  assert.deepEqual(parseCsv(csv)[2], ["r02", "防護", "\"引用\"", "", ""]);
  assert.deepEqual([...humanRatings(csv)], [["r01", 4]]);
});

test("agreement counts exact, within one, and mean difference", () => {
  const a = agreement([{ ai: 4, human: 4 }, { ai: 3, human: 5 }, { ai: 2, human: 1 }, { ai: 5, human: 5 }]);
  assert.equal(a.n, 4);
  assert.equal(a.exact, 0.5);
  assert.equal(a.within1, 0.75);
  assert.equal(a.meanAbsDiff, 0.75);
  assert.equal(agreement([]).n, 0);
});
