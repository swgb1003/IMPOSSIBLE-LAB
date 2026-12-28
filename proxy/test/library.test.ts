// 発明ライブラリ（公開・一覧・ほしい・採用・登録・やりとり・取り下げ）のテスト。API は呼ばない。 npm test
import { consistencyProblems } from "../src/library/consistency.ts";
import { test } from "node:test";
import assert from "node:assert/strict";
import { createServer, type Server } from "node:http";
import type { AddressInfo } from "node:net";
import { mkdtempSync, readFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { LibraryStore, SAFETY_METRICS, checkGlb, creatorHashOf, isSafetyExperiment, passWords, publicCreatorId, resultSummary } from "../src/library/store.ts";
import { createLibraryRoutes, sendJson } from "../src/library/routes.ts";
import { Publication, CONSENT_VERSION } from "../src/library/schema.ts";
import { HttpError } from "../src/http-util.ts";
import { loadCatalog } from "../src/catalog.ts";
import { fileURLToPath } from "node:url";
import { findWorkerDll, recheckPublication, sameValue, workerRecomputer } from "../src/library/recompute.ts";

const KEY_A = "questA-0123456789abcdef";
const KEY_B = "questB-0123456789abcdef";

/** 最小の GLB（JSON の区切りだけ）。 */
function tinyGlb(): Buffer {
  let json = Buffer.from(JSON.stringify({ asset: { version: "2.0", generator: "test" }, scene: 0, scenes: [{ nodes: [] }] }), "utf8");
  const pad = (4 - (json.length % 4)) % 4;
  json = Buffer.concat([json, Buffer.alloc(pad, 0x20)]);
  const head = Buffer.alloc(20);
  head.writeUInt32LE(0x46546c67, 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(20 + json.length, 8);
  head.writeUInt32LE(json.length, 12); head.writeUInt32LE(0x4e4f534a, 16);
  return Buffer.concat([head, json]);
}

function publication(over: { id?: string; name?: string; displayName?: string; anonymous?: boolean; tag?: string; request?: string } = {}) {
  return {
    format: 1,
    creator: { displayName: over.displayName ?? "あおい", anonymous: over.anonymous ?? false },
    consent: { version: CONSENT_VERSION, agreed: true, agreedAt: "2026-11-25T20:00:00" },
    invention: {
      id: over.id ?? "rain-1", revision: 3, name: over.name ?? "ハンズフリー雨よけ装置",
      summary: "通学中に両手がふさがっていても、頭の上で雨を防ぐ。", purpose: "手を使わずに雨を防ぐ",
      tags: [{ id: over.tag ?? "protection", label: "防護・安全" }], sceneTags: [],
      mount: { id: "head", label: "頭" },
      request: over.request ?? "手を使わず雨を防ぐ装置を作って", designSource: "offline",
      needs: [{ need: "手を使わない", status: "simulated", blocks: [{ id: "follow_head", label: "頭上に追従" }], how: "頭の上に浮いてついてくる", note: "" },
        { need: "濡れない", status: "simplified", blocks: [{ id: "rain_shield", label: "雨よけ" }], how: "", note: "雨粒の数で概算" }],
      parts: [
        { id: "core", type: "body", label: "本体", role: "中心の部品", shape: "cylinder", material: "plastic", sizeM: [0.12, 0.05, 0.12], massKg: 0.28 },
        { id: "shield", type: "canopy", label: "キャノピー", role: "雨を受ける", shape: "cylinder", material: "fabric", sizeM: [1.6, 0.02, 1.6], massKg: null },
      ],
      experiments: [{
        revision: 1, title: "横風の雨", mode: "reality", conditions: [{ label: "雨量", value: "30 mm/h" }],
        metrics: [{ key: "coverageRatio", label: "防護率", value: 0.409, unit: "%", display: "40.9%", lowerIsBetter: false, primary: true }],
        passed: false, criteria: "防護率 70% 以上", seed: 2026, notes: [], at: "2026-11-25T19:00:00",
      }],
      revisions: [{ revision: 2, parent: 1, source: "offline", request: "横からの雨も防いで", summary: "側面カバーを足す",
        changes: [{ label: "側面カバーの長さ", before: "0.00", after: "0.25" }], resultChanged: true }],
      research: { unverifiable: [], assumptions: ["雨粒はまっすぐ落ちる"], simplified: ["風は一定"] },
      developer: { totalMassKg: 0.52, tipAngleDeg: null, powerW: 12, runtimeMin: 45, challenges: ["浮かぶしくみは現実には無い"] },
    },
  };
}

function freshStore() {
  const dir = mkdtempSync(path.join(tmpdir(), "ilab-lib-"));
  let n = 0, t = 0;
  const store = new LibraryStore({
    dir,
    now: () => new Date(Date.UTC(2026, 10, 25, 12, 0, t++)).toISOString(),
    newId: (p) => `${p}-${String(++n).padStart(4, "0")}`,
  });
  return { dir, store };
}

const pub = (over?: Parameters<typeof publication>[0]) => Publication.parse(publication(over));
/** 採用の理由（30 字以上）。 */
const ADOPT_REASON = "雨粒の当たり方の研究に使えると考えました。横風の条件で試作を比べたいです。";

function code(fn: () => unknown): string {
  try { fn(); } catch (e) { if (e instanceof HttpError) return `${e.status} ${e.code}`; throw e; }
  return "ok";
}

// ---------------- 要望ごとに確かめたか（2026-12-09） ----------------
test("detail marks each need checked or untested from the published experiments when the store has the catalog", () => {
  const dir = mkdtempSync(path.join(tmpdir(), "ilab-lib-"));
  const catalog = loadCatalog(path.join(path.dirname(fileURLToPath(import.meta.url)), "..", "catalog.json"));
  const store = new LibraryStore({ dir, catalog });
  const p = pub();
  p.invention.needs.push({ need: "倒れない", status: "simplified", blocks: [], metrics: ["standTipDeg"], how: "脚を広げて付ける", note: "" });
  const { id } = store.publish(KEY_A, p, tinyGlb());
  // 発案者本人は詳しい内容を読める
  type Detailed = { needs: { check?: { state: string } }[] };
  const inv = store.detail(id, { kind: "creator", hash: creatorHashOf(KEY_A) }).invention as unknown as Detailed;
  const checks = inv.needs.map((n) => n.check?.state);
  assert.equal(checks.at(-1), "untested", "安全を確かめる実験はしていない");
  // カタログが無いときは付けない
  const plain = freshStore().store;
  const { id: id2 } = plain.publish(KEY_A, pub(), tinyGlb());
  assert.equal((plain.detail(id2, { kind: "creator", hash: creatorHashOf(KEY_A) }).invention as unknown as Detailed).needs[0].check, undefined);
});

// ---------------- 形の検証 ----------------
test("publication: the sample passes and unknown fields are dropped", () => {
  const raw = publication() as Record<string, unknown>;
  (raw.invention as Record<string, unknown>).script = "rm -rf /";
  const p = Publication.parse(raw);
  assert.equal((p.invention as Record<string, unknown>).script, undefined);
});

test("publication: rejects missing consent, wrong consent version, long text, bad ids, too many parts", () => {
  const bad = (f: (p: ReturnType<typeof publication>) => void) => { const p = publication(); f(p); return Publication.safeParse(p).success; };
  assert.equal(bad((p) => { (p.consent as { agreed: boolean }).agreed = false; }), false);
  assert.equal(bad((p) => { p.consent.version = "old"; }), false);
  assert.equal(bad((p) => { p.invention.request = "あ".repeat(401); }), false);
  assert.equal(bad((p) => { p.invention.parts[0].id = "../core"; }), false);
  assert.equal(bad((p) => { p.invention.name = "  "; }), false);
  // 部品表は 27 行まで（設計の部品 24＋側面カバー＋計算で仮定した推進と電池。アプリの MassBudget.MaxItems と同じ）
  assert.equal(bad((p) => { p.invention.parts = Array.from({ length: 27 }, (_, i) => ({ ...p.invention.parts[0], id: "p" + i })); }), true);
  assert.equal(bad((p) => { p.invention.parts = Array.from({ length: 28 }, (_, i) => ({ ...p.invention.parts[0], id: "p" + i })); }), false);
  assert.equal(bad((p) => { p.invention.experiments[0].metrics[0].value = Number.NaN; }), false);
  assert.equal(bad((p) => { p.invention.name = "改行\nあり"; }), false);
  assert.equal(bad(() => {}), true);
});

test("checkGlb: accepts a GLB and rejects other files", () => {
  assert.equal(checkGlb(tinyGlb()), null);
  assert.match(checkGlb(Buffer.from("not a glb at all, just some text here"))!, /glTF/);
  const cut = tinyGlb().subarray(0, 30);
  assert.ok(checkGlb(Buffer.from(cut)));
  assert.match(checkGlb(Buffer.alloc(2 * 1024 * 1024))!, /大きすぎ/);
});

// ---------------- 公開・更新・取り下げ ----------------
test("publish: creates once per device and invention, republish updates and keeps counts", () => {
  const { store } = freshStore();
  const a = store.publish(KEY_A, pub(), tinyGlb());
  assert.deepEqual(a, { id: "p-0001", created: true });
  store.wantSite(a.id, { kind: "creator", hash: creatorHashOf(KEY_B) });
  const again = store.publish(KEY_A, pub({ name: "雨よけ 改" }), tinyGlb());
  assert.deepEqual(again, { id: "p-0001", created: false });
  assert.equal(store.get(a.id).invention.name, "雨よけ 改");
  assert.equal(store.get(a.id).wants, 1, "更新してもほしいの数は残る");
  // 別の端末の同じ発明 ID は別の公開
  assert.equal(store.publish(KEY_B, pub(), tinyGlb()).created, true);
  assert.equal(store.list().items.length, 2);
});

test("publish: rejects a broken GLB and duplicate part ids", () => {
  const { store } = freshStore();
  assert.equal(code(() => store.publish(KEY_A, pub(), Buffer.from("x".repeat(40)))), "400 bad_glb");
  const p = pub();
  p.invention.parts[1].id = "core";
  assert.equal(code(() => store.publish(KEY_A, p, tinyGlb())), "400 bad_publication");
});

test("withdraw: only the same device; withdrawn pages disappear and return 410; republish restores", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  assert.equal(code(() => store.withdraw(id, KEY_B)), "403 not_owner");
  store.withdraw(id, KEY_A);
  assert.equal(store.list().items.length, 0);
  assert.equal(code(() => store.get(id)), "410 withdrawn");
  assert.equal(store.mine(KEY_A)[0].status, "withdrawn");
  store.publish(KEY_A, pub(), tinyGlb());
  assert.equal(store.list().items.length, 1);
});

test("takedown by the operator cannot be undone by republishing", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  store.takedown(id, "規約9に当たる");
  assert.equal(code(() => store.publish(KEY_A, pub(), tinyGlb())), "403 taken_down");
  assert.equal(store.adminList()[0].withdrawnBy, "admin");
});

// ---------------- 取り下げと公開し直しを、採用した人と検討中の人に伝える（2026-12-09、SERVICE_READINESS 140・141） ----------------
function followers() {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const adopter = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  const thinker = store.createAccount({ name: "佐藤", affiliation: "メーカー", field: "", intro: "" });
  const both = store.createAccount({ name: "鈴木", affiliation: "", field: "", intro: "" });
  store.consider(id, thinker.id);
  store.consider(id, both.id);
  const a = store.adopt(id, adopter.id, ADOPT_REASON);
  const b = store.adopt(id, both.id, ADOPT_REASON);
  const who = (x: { id: string }) => ({ kind: "account", id: x.id }) as const;
  const notes = (x: { id: string }) => store.members.notices(who(x)).filter((n) => ["withdrawn", "republished", "updated"].includes(n.kind));
  return { store, id, adopter, thinker, both, a, b, who, notes };
}

test("withdraw by the creator: adopters and considering developers are told; the conversation goes on and stays on the adopter's page", () => {
  const { store, id, adopter, thinker, both, a, who, notes } = followers();
  store.withdraw(id, KEY_A);
  const n = notes(adopter);
  assert.equal(n.length, 1);
  assert.deepEqual([n[0].kind, n[0].by, n[0].threadId, n[0].pubName], ["withdrawn", "creator", a.threadId, "ハンズフリー雨よけ装置"]);
  assert.equal(notes(thinker).length, 1, "検討中の人にも伝える");
  assert.equal(notes(thinker)[0].threadId, undefined);
  assert.equal(notes(both).length, 1, "検討中で採用もした人には 1 回だけ");
  // やりとりは続けられ、自分のページの採用した発明から消えない
  store.postMessage(a.threadId, who(adopter), "取り下げのあとも続けたいです");
  const act = store.accountActivity(adopter.id).adopted[0];
  assert.deepEqual([act.id, act.withdrawnBy, act.revision], [id, "creator", 3]);
  const view = store.thread(a.threadId, who(adopter));
  assert.deepEqual([view.withdrawnBy, view.closed, view.closedBy], ["creator", false, null]);
  // 2 回取り下げても、もう一度は知らせない
  store.withdraw(id, KEY_A);
  assert.equal(notes(adopter).length, 1);
});

test("takedown by the operator: adopters and considering developers are told without the reason, and the conversations end", () => {
  const { store, id, adopter, thinker, a, b, who, notes } = followers();
  store.takedown(id, "他人の権利を侵す内容");
  const n = notes(adopter)[0];
  assert.deepEqual([n.kind, n.by, n.note], ["withdrawn", "admin", undefined], "理由は発案者にだけ");
  assert.equal(notes(thinker).length, 1);
  for (const t of [a.threadId, b.threadId]) assert.equal(store.thread(t, { kind: "creator", hash: creatorHashOf(KEY_A) }).closedBy, "takedown");
  assert.equal(code(() => store.postMessage(a.threadId, who(adopter), "続けられますか")), "410 closed");
  assert.equal(code(() => store.postMessage(a.threadId, { kind: "creator", hash: creatorHashOf(KEY_A) }, "はい")), "410 closed");
  // 発案者への知らせ（理由つき）は今までどおり
  assert.equal(store.members.notices({ kind: "creator", hash: creatorHashOf(KEY_A) }).find((x) => x.kind === "takedown")?.note, "他人の権利を侵す内容");
});

test("republish: the adoption keeps its version, and adopters are told what changed", () => {
  const { store, id, adopter, thinker, a, who, notes } = followers();
  // 同じ版・同じ名前で送り直しただけなら知らせない
  store.publish(KEY_A, pub(), tinyGlb());
  assert.equal(notes(adopter).length, 0);
  const next = pub({ name: "雨よけ 改", anonymous: true });
  next.invention.revision = 5;
  store.publish(KEY_A, next, tinyGlb());
  const n = notes(adopter)[0];
  assert.equal(n.kind, "updated");
  assert.equal(n.note, "Rev.3 → Rev.5・名前「ハンズフリー雨よけ装置」→「雨よけ 改」・発案者の名前を出さない公開になりました");
  assert.equal(notes(thinker)[0].kind, "updated");
  const view = store.thread(a.threadId, who(adopter));
  assert.deepEqual([view.adoptedRevision, view.adoptedName, view.currentRevision], [3, "ハンズフリー雨よけ装置", 5]);
  assert.equal(store.mine(KEY_A)[0].adoptions[0].revision, 3, "発案者にも、どの版が採用されたかが分かる");
  // 取り下げてから公開し直すと、公開し直したと伝える
  store.withdraw(id, KEY_A);
  store.publish(KEY_A, next, tinyGlb());
  assert.deepEqual(notes(adopter).map((x) => x.kind), ["republished", "withdrawn", "updated"]);
  assert.equal(store.accountActivity(adopter.id).adopted[0].withdrawnBy, null);
});

test("follower notices skip people who left", () => {
  const { store, id, adopter, notes } = followers();
  const leaver = store.createAccount({ name: "退会する人", affiliation: "", field: "", intro: "", email: "leave@example.com", password: "leave-pass-1234" });
  store.adopt(id, leaver.id, ADOPT_REASON); // 採用の記録は「退会した人」として残る
  store.deleteAccount(leaver.id, "leave-pass-1234");
  store.withdraw(id, KEY_A);
  assert.equal(notes(adopter).length, 1);
  assert.equal(store.members.notices({ kind: "account", id: leaver.id }).length, 0);
});

// ---------------- ほしい・試した ----------------
test("wants: site once per signed-in person, VR only after trying and once per device", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const dev = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  const devWho = { kind: "account", id: dev.id } as const;
  assert.equal(store.wantSite(id, devWho).added, true);
  assert.equal(store.wantSite(id, devWho).added, false, "同じ人は1回");
  assert.equal(code(() => store.wantVr(id, KEY_B)), "409 not_tried");
  store.tried(id, KEY_B);
  store.tried(id, KEY_B);
  assert.equal(store.wantVr(id, KEY_B).wants, 2, "ほしいは VR とサイトを合わせた人数");
  assert.equal(store.wantVr(id, KEY_B).added, false);
  const page = store.get(id);
  assert.deepEqual([page.wants, page.wantsVr, page.wantsSite], [2, 1, 1], "VR で試した人とサイトの人を分けて返す");
  assert.equal(store.mine(KEY_A)[0].tried, 1, "試した数は発案者にだけ返す");
  assert.deepEqual(store.mine(KEY_A)[0].wants, { vr: 1, site: 1, total: 2 });
});

test("wants: the creator's own presses do not count, operators cannot press, old browser counts are not counted", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const owner = { kind: "creator", hash: creatorHashOf(KEY_A) } as const;
  // VR：試してから自分の発明にほしいを押しても数えない
  store.tried(id, KEY_A);
  assert.deepEqual([store.wantVr(id, KEY_A).added, store.wantVr(id, KEY_A).own], [false, true]);
  // サイト：発案者としてログインして、自分の発明に押しても数えない
  assert.deepEqual([store.wantSite(id, owner).added, store.wantSite(id, owner).own], [false, true]);
  assert.equal(store.get(id).wants, 0);
  assert.equal(code(() => store.wantSite(id, { kind: "operator", id: "o-1" })), "403 forbidden");
  // ほかの発案者は押せる
  assert.equal(store.wantSite(id, { kind: "creator", hash: creatorHashOf(KEY_B) }).wants, 1);
  // 前の版のブラウザごとの記録は、だれか確かめられないので数えない
  (store as unknown as { db: { pubs: { wantsSite: string[] }[] } }).db.pubs[0].wantsSite.push("legacy-hash");
  assert.equal(store.get(id).wants, 1);
  // 詳しい内容に、自分が押したかと自分の発明かを返す
  assert.deepEqual([store.detail(id, owner).own, store.detail(id, owner).wanted], [true, false]);
  assert.equal(store.detail(id, { kind: "creator", hash: creatorHashOf(KEY_B) }).wanted, true);
});

test("wants: the site shows one number, and the list sorts by that total (a VR press counts the same as a site press)", () => {
  const { store } = freshStore();
  const older = store.publish(KEY_A, pub({ id: "old" }), tinyGlb()).id;
  const newer = store.publish(KEY_A, pub({ id: "new" }), tinyGlb()).id;
  // 古い発明は VR で1人、新しい発明はサイトで1人：同じ数なので新しい順
  store.tried(older, KEY_B);
  store.wantVr(older, KEY_B);
  const dev = store.createAccount({ name: "山田", affiliation: "", field: "", intro: "" });
  store.wantSite(newer, { kind: "account", id: dev.id });
  assert.deepEqual(store.list({ sort: "wants" }).items.map((x) => [x.id, x.wants]), [[newer, 1], [older, 1]]);
  // 古い発明にサイトでも1人増えると、合計 2 人で先になる
  const dev2 = store.createAccount({ name: "佐藤", affiliation: "", field: "", intro: "" });
  store.wantSite(older, { kind: "account", id: dev2.id });
  assert.deepEqual(store.list({ sort: "wants" }).items.map((x) => [x.id, x.wants]), [[older, 2], [newer, 1]]);
  assert.equal(store.get(older).wants, 2, "1件のページも合計");
});

test("wants: a creator who presses in VR and on the site counts as one person", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const b = { kind: "creator", hash: creatorHashOf(KEY_B) } as const;
  store.tried(id, KEY_B);
  store.wantVr(id, KEY_B);
  assert.equal(store.detail(id, b).wanted, true, "VR で押した人には、サイトでも押した印を出す");
  store.wantSite(id, b);
  assert.equal(store.get(id).wants, 1, "VR とサイトの両方で押しても1人");
  assert.equal(store.list({ sort: "wants" }).items[0].wants, 1);
});

// ---------------- 一覧の並びと絞り込み ----------------
test("list: sorts by wants, new, name and creator adoptions, and filters by tag and status", () => {
  const { store } = freshStore();
  const r1 = store.publish(KEY_A, pub({ id: "a", name: "うちわ", tag: "comfort" }), tinyGlb()).id;
  const r2 = store.publish(KEY_A, pub({ id: "b", name: "あまがさ", tag: "protection" }), tinyGlb()).id;
  const r3 = store.publish(KEY_B, pub({ id: "c", name: "かばん", tag: "carrier" }), tinyGlb()).id;
  const u = store.createAccount({ name: "山田", affiliation: "大学", field: "材料", intro: "" });
  const u2 = store.createAccount({ name: "佐藤", affiliation: "", field: "", intro: "" });
  const w1 = { kind: "account", id: u.id } as const, w2 = { kind: "account", id: u2.id } as const;
  store.wantSite(r2, w1); store.wantSite(r2, w2); store.wantSite(r3, w1);
  store.adopt(r3, u.id, "研究テーマに近い");
  const ids = (sort: string) => store.list({ sort }).items.map((x) => x.id);
  assert.deepEqual(ids("wants"), [r2, r3, r1]);
  assert.deepEqual(ids("new"), [r3, r2, r1]);
  assert.deepEqual(ids("name"), [r2, r1, r3], "名前順（あ・う・か）");
  assert.equal(ids("adoptions")[0], r3, "採用された発案者が先");
  assert.deepEqual(store.list({ tag: "protection" }).items.map((x) => x.id), [r2]);
  assert.deepEqual(store.list({ status: "adopted" }).items.map((x) => x.id), [r3]);
  assert.equal(store.list({ sort: "drop table" }).sort, "wants");
  // 取り付け位置（頭の上のものは、サイトの 3D で床に置かずに見上げる）
  assert.deepEqual(store.list().items[0].mount, { id: "head", label: "頭" });
});

// ---------------- 検討中・採用・やりとり ----------------
test("adopt: needs a registered account and a reason; creates a private thread for the two", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const res = store.createAccount({ name: "山田", affiliation: "大学", field: "流体", intro: "雨の研究" });
  const dev = store.createAccount({ name: "佐藤", affiliation: "メーカー", field: "雨具", intro: "" });
  assert.equal(code(() => store.adopt(id, "u-9999", "理由")), "404 no_account");
  store.consider(id, dev.id);
  assert.equal(store.get(id).status, "considering");
  const a = store.adopt(id, res.id, "雨粒の当たり方の研究に使える");
  assert.equal(a.status, "adopted");
  assert.equal(code(() => store.adopt(id, res.id, "もう一度")), "409 already_adopted");
  const b = store.adopt(id, dev.id, "製品化を検討したい");
  assert.notEqual(a.threadId, b.threadId, "採用した人ごとに別のやりとり");

  const creator = { kind: "creator", hash: creatorHashOf(KEY_A) } as const;
  const researcher = { kind: "account", id: res.id } as const;
  const developer = { kind: "account", id: dev.id } as const;
  store.postMessage(a.threadId, researcher, "はじめまして");
  store.postMessage(a.threadId, creator, "ありがとうございます");
  assert.deepEqual(store.thread(a.threadId, creator).messages.map((m) => m.from), ["adopter", "creator"]);
  assert.equal(store.threads(creator).length, 2);
  assert.equal(store.threads(developer).length, 1);
  // 相手でない人には見えない（あることも分からない）
  assert.equal(code(() => store.thread(a.threadId, developer)), "404 not_found");
  assert.equal(code(() => store.postMessage(a.threadId, { kind: "creator", hash: creatorHashOf(KEY_B) }, "割り込み")), "404 not_found");
  // Quest の自分の公開：採用の知らせ・やりとりの数
  const mine = store.mine(KEY_A)[0];
  assert.equal(mine.status, "adopted");
  assert.equal(mine.adoptions.length, 2);
  assert.equal(mine.adoptions[0].reason, "雨粒の当たり方の研究に使える");
  assert.equal(mine.adoptions[0].messageCount, 2);
  assert.equal(mine.adoptions[0].lastFrom, "creator");
  // 採用した人の所属と紹介は、発案者（やりとりの相手）には見える
  assert.equal(mine.adoptions[0].adopter.affiliation, "大学");
  assert.equal(store.thread(a.threadId, creator).adopter.intro, "雨の研究");
  assert.deepEqual(store.accountActivity(res.id).adopted.map((x) => x.id), [id]);
});

test("considering can be undone; an adoption keeps its purpose for the creator", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const dev = store.createAccount({ name: "佐藤", affiliation: "メーカー", field: "", intro: "" });
  store.consider(id, dev.id);
  assert.equal(store.get(id).considering, 1);
  assert.deepEqual(store.unconsider(id, dev.id), { status: "open", considering: false });
  assert.equal(store.get(id).considering, 0);
  assert.equal(store.detail(id, { kind: "account", id: dev.id }).mine?.considering, false);
  const a = store.adopt(id, dev.id, ADOPT_REASON, "product");
  assert.equal(store.mine(KEY_A)[0].adoptions[0].purpose, "product");
  assert.equal(store.thread(a.threadId, { kind: "creator", hash: creatorHashOf(KEY_A) }).purpose, "product");
});

test("adoption end: the adopter cancels, the creator declines, either side finishes; cancelled and declined adoptions are not counted", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const creator = { kind: "creator", hash: creatorHashOf(KEY_A) } as const;
  const res = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  const dev = store.createAccount({ name: "佐藤", affiliation: "メーカー", field: "", intro: "" });
  const researcher = { kind: "account", id: res.id } as const;
  const developer = { kind: "account", id: dev.id } as const;
  const ended = (who: typeof creator | typeof researcher) => store.members.notices(who).filter((n) => n.kind === "ended");

  // 採用した人が取り消す → 採用の数に入れない・発案者に知らせる・言葉は送れない・やりとりは読める
  const a = store.adopt(id, res.id, ADOPT_REASON, "research");
  assert.equal(code(() => store.endThread(a.threadId, researcher, "decline", "")), "400 bad_action", "断るのは発案者だけ");
  assert.equal(code(() => store.endThread(a.threadId, researcher, "end", "")), "400 bad_action", "end は質問だけ");
  const v = store.endThread(a.threadId, researcher, "cancel", "  予算が付きませんでした  ");
  assert.deepEqual([v.closed, v.closedBy, v.closedSide, v.closedNote, v.turn], [true, "cancelled", "adopter", "予算が付きませんでした", null]);
  assert.equal(store.get(id).adoptions, 0);
  assert.equal(store.get(id).status, "open");
  assert.equal(store.mine(KEY_A)[0].adoptions.length, 0, "取り消した採用は、発案者の公開の採用に出さない");
  assert.equal(store.threads(creator).length, 1, "やりとりは終わったやりとりとして残る");
  assert.deepEqual(ended(creator).map((n) => [n.end, n.note, n.fromName, n.threadId]), [["cancelled", "予算が付きませんでした", "山田", a.threadId]]);
  assert.equal(code(() => store.postMessage(a.threadId, creator, "残念です")), "410 closed");
  assert.equal(code(() => store.endThread(a.threadId, researcher, "cancel", "")), "409 closed", "2回は終えられない");
  assert.equal(store.thread(a.threadId, researcher).messages.length, 0);
  assert.equal(store.detail(id, researcher).mine?.adopted, false);
  assert.equal(store.detail(id, researcher).mine?.lastEnd?.end, "cancelled");
  assert.deepEqual(store.accountActivity(res.id).adopted.map((x) => [x.id, x.end, x.endedBy]), [[id, "cancelled", "adopter"]]);

  // 取り消したあとは採用し直せる（新しいやりとり）
  const a2 = store.adopt(id, res.id, ADOPT_REASON, "research");
  assert.notEqual(a2.threadId, a.threadId);
  assert.equal(store.get(id).adoptions, 1);
  assert.equal(store.accountActivity(res.id).adopted[0].end, null, "進行中の採用を出す");

  // 発案者が断る → 採用の数に入れない・もう採用も質問もできない
  const b = store.adopt(id, dev.id, ADOPT_REASON, "product");
  assert.equal(code(() => store.endThread(b.threadId, creator, "cancel", "")), "400 bad_action", "取り消すのは採用した人だけ");
  store.endThread(b.threadId, creator, "decline", "製品化はまだ考えていません");
  assert.equal(store.get(id).adoptions, 1);
  assert.deepEqual(ended(developer).map((n) => [n.end, n.note, n.fromName]), [["declined", "製品化はまだ考えていません", "あおい"]]);
  assert.equal(code(() => store.adopt(id, dev.id, ADOPT_REASON, "product")), "409 declined");
  assert.equal(code(() => store.ask(id, dev.id, "もう一度考えてもらえますか")), "409 declined");
  assert.equal(store.detail(id, developer).mine?.declined, true);

  // どちらかが採用を終える → 実績として数え、発案者の公開に end を付けて出す
  store.endThread(a2.threadId, creator, "finish", "");
  assert.equal(store.get(id).adoptions, 1, "終えた採用は数える");
  assert.equal(store.get(id).status, "adopted");
  assert.equal(store.mine(KEY_A)[0].adoptions[0].end, "finished");
  assert.equal(ended(researcher).at(-1)?.end, "finished");
  assert.equal(ended(researcher).at(-1)?.note, undefined, "言葉が無ければ付けない");
  assert.equal(store.creator(publicCreatorId(creatorHashOf(KEY_A))).adopted, 1);

  // 取り下げたら知らせるのは、進行中の採用の人と検討中の人だけ
  store.consider(id, res.id);
  const before = store.members.notices(researcher).filter((n) => n.kind === "withdrawn").length;
  store.withdraw(id, KEY_A);
  const after = store.members.notices(researcher).filter((n) => n.kind === "withdrawn");
  assert.equal(after.length, before + 1, "検討中として1回だけ");
  assert.equal(after[0].threadId, undefined, "終わったやりとりは付けない");
});

test("questions before adopting: one open question per invention, the creator is told, adopting continues in the same place", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const creator = { kind: "creator", hash: creatorHashOf(KEY_A) } as const;
  const dev = store.createAccount({ name: "山田", affiliation: "大学", field: "流体", intro: "雨の研究" });
  const adopter = { kind: "account", id: dev.id } as const;
  const q = store.ask(id, dev.id, "  横風の強さはどこまで試しましたか  ");
  assert.equal(code(() => store.ask(id, dev.id, "もう一つ")), "409 already_asked");
  assert.deepEqual(store.members.notices(creator).filter((n) => n.kind === "question").map((n) => [n.fromName, n.threadId]), [["山田", q.threadId]]);
  let t = store.thread(q.threadId, creator);
  assert.deepEqual([t.kind, t.adoptedAt, t.reason, t.turn, t.adopter.intro], ["question", null, "", "you", "雨の研究"], "質問でも名前と紹介は発案者に伝わる");
  assert.deepEqual(t.messages.map((m) => [m.from, m.text]), [["adopter", "横風の強さはどこまで試しましたか"]]);
  assert.equal(store.get(id).adoptions, 0, "質問は採用に数えない");
  assert.equal(store.get(id).status, "open");
  assert.equal(store.mine(KEY_A)[0].adoptions.length, 0);
  assert.equal(store.detail(id, adopter).mine?.questionThreadId, q.threadId);
  assert.equal(code(() => store.consult(q.threadId, adopter, "契約したい")), "409 not_adopted");
  assert.equal(code(() => store.endThread(q.threadId, adopter, "cancel", "")), "400 bad_action", "質問は end だけ");
  store.postMessage(q.threadId, creator, "風速 8 m/s までです");
  assert.equal(store.threads(adopter)[0].turn, "you");

  // 採用すると、同じ場が採用のやりとりになり、発案者の返事待ちになる
  const a = store.adopt(id, dev.id, ADOPT_REASON, "research");
  assert.equal(a.threadId, q.threadId);
  assert.equal(store.threads(adopter).length, 1);
  t = store.thread(q.threadId, creator);
  assert.deepEqual([t.kind, t.reason, t.turn, t.messages.length], ["adoption", ADOPT_REASON, "you", 2]);
  assert.ok(t.adoptedAt);
  assert.equal(store.detail(id, adopter).mine?.questionThreadId, null);
  assert.equal(code(() => store.ask(id, dev.id, "採用したあと")), "409 already_adopted");
  assert.ok(store.consult(q.threadId, adopter, "製品化の条件を相談したい").id, "採用したら相談できる");

  // 質問はどちらからでも終えられ、終えたらもう一度聞ける。開いている質問は 10 まで、同じ発明とのやりとりは 5 まで
  const { id: id2 } = store.publish(KEY_B, pub({ id: "rain-2", name: "傘ロボ" }), tinyGlb());
  const q2 = store.ask(id2, dev.id, "どこで使いますか");
  const v = store.endThread(q2.threadId, { kind: "creator", hash: creatorHashOf(KEY_B) }, "end", "");
  assert.deepEqual([v.closedBy, v.closedSide], ["ended", "creator"]);
  assert.equal(code(() => store.postMessage(q2.threadId, adopter, "まだ聞きたい")), "410 closed");
  for (let i = 0; i < 4; i++) { const x = store.ask(id2, dev.id, `質問 ${i}`); if (i < 3) store.endThread(x.threadId, adopter, "end", ""); }
  assert.equal(code(() => store.adopt(id2, dev.id, ADOPT_REASON, "research")), "ok", "開いている質問から採用するので、新しい場は作らない");
  assert.equal(code(() => store.ask(id2, dev.id, "採用したあと")), "409 already_adopted");
  store.endThread(store.detail(id2, adopter).mine!.threadId!, adopter, "cancel", "");
  assert.equal(code(() => store.adopt(id2, dev.id, ADOPT_REASON, "research")), "429 too_many", "同じ発明とのやりとりは 5 まで");
  const others = Array.from({ length: 10 }, (_, i) => store.publish(KEY_B, pub({ id: `inv-${i}`, name: `発明${i}` }), tinyGlb()).id);
  for (const p of others.slice(0, 10)) store.ask(p, dev.id, "質問です");
  const { id: id3 } = store.publish(KEY_A, pub({ id: "rain-3", name: "雨よけ3" }), tinyGlb());
  assert.equal(code(() => store.ask(id3, dev.id, "11 個目")), "429 too_many");
});

test("wants can be taken back on the site; a creator's VR press goes too", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const dev = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  const devWho = { kind: "account", id: dev.id } as const;
  const other = { kind: "creator", hash: creatorHashOf(KEY_B) } as const;
  store.wantSite(id, devWho);
  store.tried(id, KEY_B); store.wantVr(id, KEY_B); store.wantSite(id, other);
  assert.equal(store.get(id).wants, 2, "VR とサイトで押した発案者は1人");
  assert.deepEqual(store.unwantSite(id, devWho), { removed: true, wants: 1, wantsVr: 1, wantsSite: 1 });
  assert.equal(store.unwantSite(id, devWho).removed, false, "押していなければ何もしない");
  assert.equal(store.detail(id, devWho).wanted, false);
  assert.deepEqual(store.unwantSite(id, other), { removed: true, wants: 0, wantsVr: 0, wantsSite: 0 });
  assert.equal(store.detail(id, other).wanted, false);
  assert.equal(code(() => store.unwantSite(id, { kind: "operator", id: "o-1" })), "403 forbidden");
});

test("threads: whose turn it is, when the other side opened (site or Quest), and a contract question for the operator", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const dev = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  const adopter = { kind: "account", id: dev.id } as const;
  const creator = { kind: "creator", hash: creatorHashOf(KEY_A) } as const;
  const { threadId } = store.adopt(id, dev.id, ADOPT_REASON, "research");
  // 言葉がまだ無いときは、採用の理由への発案者の返事を待つ
  assert.equal(store.threads(creator)[0].turn, "you");
  assert.equal(store.threads(adopter)[0].turn, "partner");
  assert.deepEqual(store.threads(adopter)[0].partnerOpens, [], "発案者はまだ開いていない");
  // 発案者が Quest で開く → 採用した人に、開いた時刻と Quest が見える
  store.thread(threadId, creator, "quest");
  store.thread(threadId, creator, "quest");
  const opens = store.thread(threadId, adopter).partnerOpens;
  assert.equal(opens.length, 1, "読み直しても増えない");
  assert.equal(opens[0].via, "quest");
  store.postMessage(threadId, creator, "ありがとうございます", "quest");
  assert.equal(store.threads(adopter)[0].turn, "you", "相手が書いたら、あなたの返事待ち");
  assert.equal(store.threads(creator)[0].turn, "partner");
  // 採用した人が新しい言葉を開くと、発案者に開いた記録が見える（サイトで）
  store.thread(threadId, adopter);
  assert.equal(store.thread(threadId, creator).partnerOpens.at(-1)?.via, "site");
  // 契約の相談：運営だけが読む。送った人には最後に送った時刻を返す
  store.consult(threadId, adopter, "製品化の条件を相談したい");
  assert.equal(store.consults()[0].fromName, "山田");
  assert.equal(store.consults()[0].pubName, "ハンズフリー雨よけ装置");
  assert.ok(store.thread(threadId, adopter).consultedAt);
  assert.equal(store.thread(threadId, creator).consultedAt, null, "相手には見せない");
  assert.equal(code(() => store.consult(threadId, { kind: "creator", hash: creatorHashOf(KEY_B) }, "割り込み")), "404 not_found");
  // 相談の上限は、運営がまだ対応していない数（対応した相談は数えない）
  for (let i = 1; i < 500; i++) store.consult(threadId, adopter, `相談 ${i}`);
  assert.equal(code(() => store.consult(threadId, adopter, "501 件目")), "507 too_many");
  store.handleConsult(store.consults()[0].id, true);
  assert.ok(store.consult(threadId, adopter, "対応した分だけ送れる").id);
  assert.equal(code(() => store.handleConsult("k-none", true)), "404 not_found");
});

/** 詳しい内容つきの発明（だれでも見られる形には無い欄を読む）。 */
const full = (page: { invention: unknown }) => page.invention as { request: string; parts: unknown[] };

test("privacy: the public page has no adopter names; details are for developers, the owner and operators", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const res = store.createAccount({ name: "山田", affiliation: "北辰大学", field: "流体", intro: "雨の研究" });
  const dev = store.createAccount({ name: "佐藤", affiliation: "メーカー", field: "雨具", intro: "" });
  store.consider(id, dev.id);
  store.adopt(id, res.id, "研究に使える");
  // だれでも見られるページ：採用と検討中は数だけ。依頼の原文・部品・改良の履歴は載らない
  const pub1 = store.get(id);
  assert.equal(pub1.adoptions, 1);
  assert.equal(pub1.considering, 1);
  const open = JSON.stringify([pub1, store.list()]);
  for (const secret of ["山田", "北辰大学", "佐藤", "手を使わず雨を防ぐ装置を作って", '"parts"', '"revisions"', '"conditions"']) {
    assert.ok(!open.includes(secret), `だれでも見られる所に ${secret} が出ない`);
  }
  assert.equal(pub1.invention.partCount, 2);
  assert.ok(pub1.invention.experiments.every((e) => e.metrics.every((m) => m.primary)), "実験は主な計測と合否だけ");
  // 検討中の知らせには、だれかを書かない
  const notes = store.members.notices({ kind: "creator", hash: creatorHashOf(KEY_A) });
  assert.equal(notes.find((n) => n.kind === "considering")?.fromName, undefined);
  assert.equal(notes.find((n) => n.kind === "adopted")?.fromName, "山田");
  // 詳しい内容：開発者・公開した発案者・運営は読める。ほかの発案者は読めない
  const d = store.detail(id, { kind: "account", id: dev.id });
  assert.equal(full(d).request, "手を使わず雨を防ぐ装置を作って");
  assert.deepEqual(d.mine, { adopted: false, threadId: null, considering: true, questionThreadId: null, declined: false, lastEnd: null });
  assert.equal(store.detail(id, { kind: "account", id: res.id }).mine?.adopted, true);
  assert.equal(full(store.detail(id, { kind: "creator", hash: creatorHashOf(KEY_A) })).parts.length, 2);
  const other = store.detail(id, { kind: "creator", hash: creatorHashOf(KEY_B) });
  assert.equal(other.detail, false, "ほかの発案者には詳しい内容を見せない");
  assert.ok(!JSON.stringify(other).includes("手を使わず雨を防ぐ装置を作って"));
  // 読んだ記録は、運営の一覧に残る（同じ人は1回）
  store.detail(id, { kind: "account", id: dev.id });
  const viewers = store.adminList()[0].viewers;
  assert.deepEqual(viewers.map((v) => v.name), ["佐藤", "山田"]);
  assert.equal(store.adminAccounts().find((a) => a.id === dev.id)?.viewed, 1);
});

test("anonymous creators are shown as 発案者 and have no public page", () => {
  const { store } = freshStore();
  const anon = store.publish(KEY_A, pub({ id: "x", anonymous: true }), tinyGlb()).id;
  assert.deepEqual(store.get(anon).creator, { name: "発案者", publicId: null });
  assert.equal(code(() => store.creator(publicCreatorId(creatorHashOf(KEY_A)))), "404 not_found");
  // 表示名で公開した分だけで発案者のページを作る
  store.publish(KEY_A, pub({ id: "y", displayName: "あおい" }), tinyGlb());
  const page = store.creator(publicCreatorId(creatorHashOf(KEY_A)));
  assert.equal(page.published, 1);
  assert.equal(page.displayName, "あおい");
  // 発案者のハッシュや鍵は外に出ない
  const all = JSON.stringify([store.list(), store.get(anon), page]);
  assert.ok(!all.includes(creatorHashOf(KEY_A)) && !all.includes(KEY_A));
});

test("verify mark and persistence across restarts", () => {
  const { dir, store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb());
  const u = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  store.verifyAccount(u.id, true);
  store.adopt(id, u.id, "研究に使う");
  const again = new LibraryStore({ dir });
  assert.equal(again.mine(KEY_A)[0].adoptions[0].adopter.verified, true);
  assert.equal(full(again.detail(id, { kind: "account", id: u.id })).request, "手を使わず雨を防ぐ装置を作って");
  assert.ok(checkGlb(again.model(id)) === null);
  // 鍵はファイルにも残さない
  assert.ok(!readFileSync(path.join(dir, "db.json"), "utf8").includes(KEY_A));
});

// ---------------- HTTP ----------------
async function withServer(fn: (base: string) => Promise<void>, token = "") {
  const { store } = freshStore();
  // devMail：登録の確認のメール（送ったメールの一覧）からリンクを開けるように
  const handle = createLibraryRoutes(store, { token, devMail: true });
  const server: Server = createServer((req, res) => {
    const url = new URL(req.url ?? "/", "http://localhost");
    handle(req, res, url)
      .then((ok) => { if (!ok) sendJson(res, 404, { status: "error", code: "not_found" }); })
      .catch((e: unknown) => {
        if (e instanceof HttpError) sendJson(res, e.status, { status: "error", code: e.code, message: e.message });
        else { sendJson(res, 500, { status: "error", code: "internal" }); }
      });
  });
  await new Promise<void>((r) => server.listen(0, "127.0.0.1", r));
  const base = `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
  try { await fn(base); } finally { server.close(); }
}

/** ログインの記録（cookie）を、次の要求に付ける形で取り出す。 */
const sid = (r: Response) => /ilab_sid=[^;]+/.exec(r.headers.get("set-cookie") ?? "")?.[0] ?? "";

const post = (base: string, p: string, body: unknown, headers: Record<string, string> = {}) =>
  fetch(base + p, { method: "POST", headers: { "content-type": "application/json", ...headers }, body: JSON.stringify(body) });

test("http: publish → list → page → model → want → register → adopt → messages → Quest status", async () => {
  await withServer(async (base) => {
    const glbBase64 = tinyGlb().toString("base64");
    let r = await post(base, "/library", { publication: publication(), glbBase64 });
    assert.equal(r.status, 401, "端末の鍵が要る");
    r = await post(base, "/library", { publication: publication(), glbBase64 }, { "x-ilab-creator": KEY_A });
    assert.equal(r.status, 201);
    const { id } = await r.json() as { id: string };

    const list = await (await fetch(base + "/library?sort=new")).json() as { items: { id: string; creator: { name: string } }[] };
    assert.equal(list.items[0].id, id);
    assert.equal(list.items[0].creator.name, "あおい");
    const page = await (await fetch(`${base}/library/${id}`)).json() as { detail: boolean; invention: { name: string; request?: string } };
    assert.equal(page.detail, false);
    assert.equal(page.invention.request, undefined, "依頼の原文は、だれでも見られるページに載せない");
    assert.equal((await fetch(`${base}/api/library/${id}`)).status, 401, "詳しい内容はログインが要る");
    const model = await fetch(`${base}/library/${id}/model.glb`);
    assert.equal(model.headers.get("content-type"), "model/gltf-binary");
    assert.equal(checkGlb(Buffer.from(await model.arrayBuffer())), null);

    r = await post(base, `/library/${id}/want`, { voter: "browser-aaaaaaaa" });
    assert.equal(r.status, 401, "サイトのほしいは、ログインした人だけ");
    r = await post(base, `/api/library/${id}/want`, {});
    assert.equal(r.status, 401);
    r = await post(base, `/library/${id}/want`, {}, { "x-ilab-creator": KEY_B });
    assert.equal(r.status, 409, "VR は試してから");
    await post(base, `/library/${id}/tried`, {}, { "x-ilab-creator": KEY_B });
    r = await post(base, `/library/${id}/want`, {}, { "x-ilab-creator": KEY_B });
    assert.equal(((await r.json()) as { wants: unknown }).wants, 1);

    r = await post(base, `/api/library/${id}/adopt`, { purpose: "research", reason: ADOPT_REASON });
    assert.equal(r.status, 401, "採用はログインが要る");
    r = await post(base, "/api/signup", { name: "山田", affiliation: "大学", field: "流体", intro: "雨の研究", email: "Yamada@Example.jp", password: "rain-research", agreed: true });
    assert.equal(r.status, 201);
    const cookie = sid(r);
    // メールアドレスを確認するまでは、詳しい内容・図面・検討中・採用を使えない（SERVICE_READINESS 19）
    const locked = await (await fetch(`${base}/api/library/${id}`, { headers: { cookie } })).json() as { detail?: boolean; needVerify?: boolean; invention: { request?: string } };
    assert.equal(locked.detail, false);
    assert.equal(locked.needVerify, true);
    assert.equal(locked.invention.request, undefined, "依頼の原文は見せない");
    r = await post(base, `/api/library/${id}/adopt`, { purpose: "research", reason: ADOPT_REASON }, { cookie });
    assert.equal(r.status, 403);
    assert.equal(((await r.json()) as { code: string }).code, "verify_email");
    assert.equal((await post(base, `/api/library/${id}/consider`, {}, { cookie })).status, 403);
    assert.equal((await fetch(`${base}/api/library/${id}/model.stl`, { headers: { cookie } })).status, 403);
    const mails = await (await fetch(`${base}/api/mail`)).json() as { items: { link: string }[] };
    const token = /#token=([A-Za-z0-9_-]+)/.exec(mails.items[0].link)![1];
    assert.equal((await post(base, "/api/verify-email", { token })).status, 200);
    r = await post(base, `/api/library/${id}/want`, {}, { cookie });
    assert.deepEqual(await r.json(), { added: true, own: false, wants: 2, wantsVr: 1, wantsSite: 1 });
    const full = await (await fetch(`${base}/api/library/${id}`, { headers: { cookie } })).json() as { detail: boolean; wanted: boolean; invention: { request: string } };
    assert.equal(full.detail, true);
    assert.equal(full.wanted, true);
    assert.equal(full.invention.request, "手を使わず雨を防ぐ装置を作って");
    r = await post(base, `/api/library/${id}/adopt`, { purpose: "research", reason: " " }, { cookie });
    assert.equal(r.status, 400, "理由は必須");
    r = await post(base, `/api/library/${id}/adopt`, { purpose: "research", reason: "研究テーマにしたい" }, { cookie });
    assert.equal(r.status, 400, "理由は 30 字以上");
    assert.match(((await r.json()) as { message: string }).message, /^理由：/, "欄の名前は日本語");
    r = await post(base, `/api/library/${id}/adopt`, { reason: ADOPT_REASON }, { cookie });
    assert.equal(r.status, 400, "目的は必須");
    r = await post(base, `/api/library/${id}/adopt`, { purpose: "research", reason: ADOPT_REASON }, { cookie });
    const { threadId } = await r.json() as { threadId: string };

    r = await post(base, `/api/threads/${threadId}/messages`, { text: "はじめまして" }, { cookie });
    assert.equal(r.status, 201);
    r = await post(base, `/threads/${threadId}/messages`, { text: "よろしくお願いします" }, { "x-ilab-creator": KEY_A });
    assert.equal(r.status, 201);
    r = await post(base, `/threads/${threadId}/messages`, { text: "のぞき見" }, { "x-ilab-creator": KEY_B });
    assert.equal(r.status, 404);
    // サイトでは、Quest が出した番号で発案者として入る
    const { code: pairCode } = await (await post(base, "/library/pair", {}, { "x-ilab-creator": KEY_A })).json() as { code: string };
    assert.match(pairCode, /^\d{6}$/);
    const asCreatorCookie = sid(await post(base, "/api/pair", { code: pairCode }));
    const asCreator = await (await fetch(`${base}/api/threads/${threadId}`, { headers: { cookie: asCreatorCookie } })).json() as { messages: { from: string }[] };
    assert.deepEqual(asCreator.messages.map((m) => m.from), ["adopter", "creator"]);
    assert.equal((await post(base, "/api/pair", { code: pairCode })).status, 401, "番号は1回だけ");

    const mine = await (await fetch(base + "/library/mine", { headers: { "x-ilab-creator": KEY_A } })).json() as { items: { status: string; adoptions: { messageCount: number }[] }[] };
    assert.equal(mine.items[0].status, "adopted");
    assert.equal(mine.items[0].adoptions[0].messageCount, 2);

    r = await post(base, `/library/${id}/withdraw`, {}, { "x-ilab-creator": KEY_A });
    assert.equal(r.status, 200);
    assert.equal((await fetch(`${base}/library/${id}`)).status, 410);
  });
});

test("http: ask before adopting, take back a want, and end a conversation", async () => {
  await withServer(async (base) => {
    let r = await post(base, "/library", { publication: publication(), glbBase64: tinyGlb().toString("base64") }, { "x-ilab-creator": KEY_A });
    const { id } = await r.json() as { id: string };
    r = await post(base, `/api/library/${id}/ask`, { text: "質問です" });
    assert.equal(r.status, 401, "質問はログインが要る");
    r = await post(base, "/api/signup", { name: "山田", affiliation: "大学", field: "流体", intro: "", email: "yamada@example.jp", password: "rain-research", agreed: true });
    const cookie = sid(r);
    r = await post(base, `/api/library/${id}/ask`, { text: "質問です" }, { cookie });
    assert.equal(r.status, 403, "メールアドレスを確認してから");
    const mails = await (await fetch(`${base}/api/mail`)).json() as { items: { link: string }[] };
    await post(base, "/api/verify-email", { token: /#token=([A-Za-z0-9_-]+)/.exec(mails.items[0].link)![1] });
    r = await post(base, `/api/library/${id}/ask`, { text: " " }, { cookie });
    assert.equal(r.status, 400, "空の質問は送れない");
    r = await post(base, `/api/library/${id}/ask`, { text: "横風はどこまで試しましたか" }, { cookie });
    assert.equal(r.status, 201);
    const { threadId } = await r.json() as { threadId: string };
    const page = await (await fetch(`${base}/api/library/${id}`, { headers: { cookie } })).json() as { mine: { questionThreadId: string | null } };
    assert.equal(page.mine.questionThreadId, threadId);

    // ほしいを押して取り消す
    await post(base, `/api/library/${id}/want`, {}, { cookie });
    r = await post(base, `/api/library/${id}/want/cancel`, {}, { cookie });
    assert.deepEqual(await r.json(), { removed: true, wants: 0, wantsVr: 0, wantsSite: 0 });

    // 発案者として入り、質問を終える
    const { code: pairCode } = await (await post(base, "/library/pair", {}, { "x-ilab-creator": KEY_A })).json() as { code: string };
    const creatorCookie = sid(await post(base, "/api/pair", { code: pairCode }));
    r = await post(base, `/api/threads/${threadId}/end`, { action: "decline" }, { cookie: creatorCookie });
    assert.equal(r.status, 400, "質問は断れない（終えるだけ）");
    r = await post(base, `/api/threads/${threadId}/end`, { action: "stop" }, { cookie: creatorCookie });
    assert.equal(r.status, 400);
    r = await post(base, `/api/threads/${threadId}/end`, { action: "end", note: "x".repeat(401) }, { cookie: creatorCookie });
    assert.equal(r.status, 400, "添える言葉は 400 字まで");
    r = await post(base, `/api/threads/${threadId}/end`, { action: "end", note: "お答えしたので終えます" }, { cookie: creatorCookie });
    assert.equal(r.status, 200);
    assert.equal(((await r.json()) as { closedBy: string }).closedBy, "ended");
    const notes = await (await fetch(`${base}/api/notifications`, { headers: { cookie } })).json() as { items: { kind: string; end?: string; note?: string }[] };
    assert.deepEqual(notes.items.filter((n) => n.kind === "ended").map((n) => [n.end, n.note]), [["ended", "お答えしたので終えます"]]);

    // 採用して取り消す
    r = await post(base, `/api/library/${id}/adopt`, { purpose: "research", reason: ADOPT_REASON }, { cookie });
    const adopted = await r.json() as { threadId: string };
    assert.notEqual(adopted.threadId, threadId, "終えた質問とは別の場");
    r = await post(base, `/api/threads/${adopted.threadId}/end`, { action: "cancel" }, { cookie });
    assert.equal(r.status, 200);
    const list = await (await fetch(`${base}/library?sort=new`)).json() as { items: { adoptions: number; status: string }[] };
    assert.deepEqual([list.items[0].adoptions, list.items[0].status], [0, "open"]);
    r = await post(base, `/api/threads/${adopted.threadId}/messages`, { text: "まだ話したい" }, { cookie });
    assert.equal(r.status, 410);
    assert.match(((await r.json()) as { message: string }).message, /取り消された/);
  });
});

test("http: bad input gets a short reason; unknown paths and methods are refused", async () => {
  await withServer(async (base) => {
    const p = publication();
    p.invention.request = "あ".repeat(500);
    let r = await post(base, "/library", { publication: p, glbBase64: tinyGlb().toString("base64") }, { "x-ilab-creator": KEY_A });
    assert.equal(r.status, 400);
    assert.match(((await r.json()) as { message: string }).message, /^発明の依頼の文：/);
    r = await fetch(base + "/library", { method: "POST", headers: { "content-type": "text/plain", "x-ilab-creator": KEY_A }, body: "x" });
    assert.equal(r.status, 415);
    assert.equal((await fetch(base + "/library/p-9999")).status, 404);
    assert.equal((await fetch(base + "/library/P_bad!")).status, 404);
    assert.equal((await fetch(base + "/api/session", { method: "DELETE" })).status, 405);
    assert.equal((await fetch(base + "/threads")).status, 401, "端末の鍵が要る");
    assert.equal((await fetch(base + "/api/threads")).status, 401, "ログインが要る");
  });
});

test("http: with a token set, Quest calls need it", async () => {
  await withServer(async (base) => {
    const body = { publication: publication(), glbBase64: tinyGlb().toString("base64") };
    assert.equal((await post(base, "/library", body, { "x-ilab-creator": KEY_A })).status, 401);
    assert.equal((await post(base, "/library", body, { "x-ilab-creator": KEY_A, "x-ilab-token": "secret" })).status, 201);
    // サイトの読み出し（この PC の中から）はトークン無しでよい
    assert.equal((await fetch(base + "/library")).status, 200);
  }, "secret");
});

test("list: each item carries the first and last REALITY revision of its main experiment; DREAM is never used", () => {
  const { store } = freshStore();
  const p = publication();
  const base = p.invention.experiments[0];
  // 前の版のアプリが公開した DREAM の記録（Rev.1・Rev.3）と、REALITY の Rev.3
  p.invention.experiments = [
    { ...base, revision: 1, mode: "dream" },
    { ...base, revision: 3, mode: "dream", passed: true, metrics: [{ ...base.metrics[0], value: 0.664, display: "66.4" }] },
    { ...base, revision: 3, mode: "reality", metrics: [{ ...base.metrics[0], value: 0.307, display: "30.7" }] },
  ];
  const { id } = store.publish(KEY_A, Publication.parse(p), tinyGlb());
  const r = store.list().items.find((x) => x.id === id)!.result!;
  assert.equal(r.mode, "reality");
  assert.equal(r.before, null, "REALITY は Rev.3 だけ（DREAM の Rev.1 とは比べない）");
  assert.deepEqual(r.after, { revision: 3, display: "30.7", passed: false });
  assert.equal(r.criteria, "防護率 70% 以上");
  // REALITY を2つの版で測っていれば、最初の版と最後の版を比べる
  const twice = Publication.parse(p);
  twice.invention.experiments[0].mode = "reality";
  const t = resultSummary(twice.invention)!;
  assert.deepEqual(t.before, { revision: 1, display: "40.9%", passed: false });
  assert.deepEqual(t.after, { revision: 3, display: "30.7", passed: false });
  assert.equal(t.label, "防護率");
  // DREAM だけなら、結果の欄は無い（サイトは「実験の結果はまだありません」と出す）
  const dreamOnly = Publication.parse(p);
  dreamOnly.invention.experiments = dreamOnly.invention.experiments.filter((e) => e.mode === "dream");
  assert.equal(resultSummary(dreamOnly.invention), null);
  // 実験が1回だけなら、前は無い
  const one = Publication.parse(publication());
  assert.equal(resultSummary(one.invention)!.before, null);
  // 実験が無ければ要約も無い
  const none = Publication.parse(publication()); none.invention.experiments = [];
  assert.equal(resultSummary(none.invention), null);
});

test("list: with two main measurements, the one that changed is shown; an unchanged one has no before", () => {
  const p = publication();
  const base = p.invention.experiments[0];
  const metric = (key: string, value: number) => ({ key, label: key, value, unit: "回", display: String(value), lowerIsBetter: true, primary: true });
  p.invention.experiments = [
    { ...base, revision: 1, title: "持ち上げて置く（積荷）", metrics: [metric("dropCount", 0), metric("liftTime", 8)] },
    { ...base, revision: 2, title: "持ち上げて置く（積荷）", metrics: [metric("dropCount", 0), metric("liftTime", 6)] },
  ];
  const s = resultSummary(Publication.parse(p).invention)!;
  assert.equal(s.label, "liftTime", "変わった計測を出す");
  assert.equal(s.before?.display, "8");
  p.invention.experiments[1].metrics = [metric("dropCount", 0), metric("liftTime", 8)];
  const same = resultSummary(Publication.parse(p).invention)!;
  assert.equal(same.label, "dropCount");
  assert.equal(same.before, null, "0 → 0 のような変わらない比べは出さない");
});

test("safety measurements: no pass or criteria on public pages, developers keep the data", () => {
  const { store } = freshStore();
  const p = publication();
  p.invention.experiments.push({ ...p.invention.experiments[0], revision: 3, title: "落とす（落下）", passed: true, criteria: "最大の衝撃≤100G",
    metrics: [{ key: "peakImpactG", label: "最大の衝撃", value: 94, unit: "G", display: "94", lowerIsBetter: true, primary: true }] });
  const { id } = store.publish(KEY_A, Publication.parse(p), tinyGlb());
  const pubExp = store.get(id).invention.experiments.find((e) => e.title === "落とす（落下）")!;
  assert.deepEqual([pubExp.safety, pubExp.passed, pubExp.criteria], [true, null, ""]);
  assert.equal(store.get(id).invention.experiments[0].safety, false);
  const s = store.list().items[0].result!;
  assert.deepEqual([s.safety, s.after.passed, s.criteria], [true, null, ""], "一覧も合否と目安を出さない");
  const dev = store.createAccount({ name: "山田", affiliation: "", field: "", intro: "" });
  const full = store.detail(id, { kind: "account", id: dev.id }).invention as { experiments: { title: string; passed: boolean | null; safety: boolean }[] };
  const e = full.experiments.find((x) => x.title === "落とす（落下）")!;
  assert.deepEqual([e.safety, e.passed], [true, true], "詳しい内容には元の値と印");
});

// ---------------- 写真 ----------------
const tinyJpeg = () => Buffer.concat([Buffer.from([0xff, 0xd8, 0xff, 0xe0]), Buffer.alloc(60, 1), Buffer.from([0xff, 0xd9])]);

test("images: stored with the publication, listed with urls, replaced on republish, and checked", () => {
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub(), tinyGlb(), [
    { kind: "stage", caption: "発明台に置いた Rev.3", revision: 3, jpg: tinyJpeg() },
    { kind: "experiment", caption: "Rev.1 の実験", revision: 1, jpg: tinyJpeg() },
  ]);
  const page = store.get(id);
  assert.deepEqual(page.images.map((m) => [m.kind, m.url]), [["stage", `/library/${id}/images/0.jpg`], ["experiment", `/library/${id}/images/1.jpg`]]);
  assert.equal(store.list().items[0].thumb, `/library/${id}/images/0.jpg`, "一覧には発明台の写真");
  assert.equal(store.image(id, 1)[0], 0xff);
  store.publish(KEY_A, pub(), tinyGlb(), []);
  assert.equal(store.get(id).images.length, 0, "公開し直すと入れ替わる");
  assert.equal(code(() => store.image(id, 0)), "404 not_found");
  assert.equal(code(() => store.publish(KEY_A, pub(), tinyGlb(), [{ kind: "stage", caption: "", revision: 1, jpg: Buffer.from("PNG.....") }])), "400 bad_image");
  assert.equal(code(() => store.publish(KEY_A, pub(), tinyGlb(), [{ kind: "stage", caption: "", revision: 1, jpg: Buffer.concat([tinyJpeg(), Buffer.alloc(400 * 1024)]) }])), "400 bad_image");
});

test("http: photos come with the publish request and are served as JPEG", async () => {
  await withServer(async (base) => {
    const r = await post(base, "/library", {
      publication: publication(), glbBase64: tinyGlb().toString("base64"),
      images: [{ kind: "stage", caption: "発明台", revision: 3, jpgBase64: tinyJpeg().toString("base64") }],
    }, { "x-ilab-creator": KEY_A });
    assert.equal(r.status, 201);
    const { id } = await r.json() as { id: string };
    const img = await fetch(`${base}/library/${id}/images/0.jpg`);
    assert.equal(img.headers.get("content-type"), "image/jpeg");
    assert.equal((await fetch(`${base}/library/${id}/images/3.jpg`)).status, 404);
    const bad = await post(base, "/library", {
      publication: publication(), glbBase64: tinyGlb().toString("base64"),
      images: [{ kind: "selfie", caption: "", revision: 1, jpgBase64: "" }],
    }, { "x-ilab-creator": KEY_A });
    assert.equal(bad.status, 400, "知らない種類の写真は受け付けない");
  });
});

test("site view: DREAM records stay in the stored data but never reach the pages", () => {
  const { dir, store } = freshStore();
  // アプリが前の版で作った雨よけの公開データ（DREAM の Rev.1・Rev.3、REALITY の Rev.3）
  const raw = Publication.parse(JSON.parse(readFileSync(path.join(import.meta.dirname, "fixtures", "publication-rain-legacy.json"), "utf8")));
  // 前の版のアプリの公開は重さが食い違う（部品表と実験。D-61）ので、重さの欄を外して DREAM の扱いだけを確かめる
  raw.invention.developer.totalMassKg = null;
  raw.invention.parts.push({ id: "legacy-battery", type: "battery", label: "電池", role: "", shape: "", material: "", sizeM: [0, 0, 0], massKg: null, origin: "assumed", basis: "前の版の計算" });
  const { id } = store.publish(KEY_A, raw, tinyGlb(), [
    { kind: "stage", caption: "発明台に置いた Rev.3", revision: 3, jpg: tinyJpeg() },
    { kind: "experiment", caption: "Rev.1 の実験", revision: 1, jpg: tinyJpeg() },
    { kind: "experiment", caption: "Rev.3 を REALITY で測ると、覆いが外れた", revision: 3, jpg: tinyJpeg() },
    { kind: "result", caption: "Rev.1 の結果", revision: 1, jpg: tinyJpeg() },
  ]);
  // だれでも見られる1件：実験は REALITY だけ、写真は発明台と REALITY のある版だけ（URL の番号は元のまま）
  const page = store.get(id);
  assert.deepEqual(page.invention.experiments.map((e) => [e.mode, e.revision]), [["reality", 3]]);
  assert.equal(page.invention.experimentCount, 1);
  assert.deepEqual(page.images.map((m) => m.url), [`/library/${id}/images/0.jpg`, `/library/${id}/images/2.jpg`]);
  assert.equal(page.images[1].caption, "Rev.3 を測ると、覆いが外れた", "写真の説明からもモードの名前を外す");
  assert.ok(!JSON.stringify(store.list()).includes('"dream"'), "一覧にも DREAM は出ない");
  // 詳しい内容：DREAM の実験と、DREAM の注記にしか無い前提を外し、課題の文からモードの名前を外す
  const dev = store.createAccount({ name: "山田", affiliation: "", field: "", intro: "" });
  const d = full(store.detail(id, { kind: "account", id: dev.id })) as unknown as {
    experiments: { mode: string }[]; research: { assumptions: string[] }; developer: { challenges: string[] }; revisions: { revision: number; resultChanged: boolean }[];
  };
  assert.deepEqual(d.experiments.map((e) => e.mode), ["reality"]);
  assert.ok(!d.research.assumptions.some((a) => a.startsWith("空想シミュレーション")), "空想の条件の説明は出さない");
  assert.ok(d.research.assumptions.includes("簡易モデルによる参考値。現実の性能・安全性は保証しない"), "REALITY の前提は残す");
  assert.deepEqual(d.developer.challenges, ["雨を防いだ割合が 30.7 % で不合格"]);
  // 改良で結果が変わったかは REALITY だけで比べ直す（Rev.3 の前に REALITY が無いので、変わらない）
  assert.deepEqual(d.revisions.map((r) => [r.revision, r.resultChanged]), [[2, false], [3, false]]);
  // 入口の紹介に使う見本も同じ形
  store.markSample(id);
  assert.deepEqual(store.showcase(id).invention.experiments.map((e) => e.mode), ["reality"]);
  // 保存したデータは変えない
  assert.equal(JSON.parse(readFileSync(path.join(dir, "pubs", `${id}.json`), "utf8")).invention.experiments.length, 3);
});

// ---------------- 合否の確かさ（偶然と係数の幅で計算し直した結果。2026-12-07、SERVICE_READINESS 109・47） ----------------
test("recheck: sweep and coefficient range are kept and shown, but not for safety experiments", () => {
  const { store } = freshStore();
  const raw = publication();
  const rain = raw.invention.experiments[0] as Record<string, unknown>;
  rain.sweep = { runs: 20, passed: 8, metric: "防護率", unit: "%", min: 75.6, max: 82 };
  rain.coefRange = { level: "nominal", varied: 2, failedMetric: "防護率", pessimistic: "68.0 %" };
  raw.invention.experiments.push({
    revision: 1, title: "やけどの確認", mode: "reality", conditions: [],
    metrics: [{ key: "surfaceTempC", label: "加熱部の表面温度", value: 41, unit: "°C", display: "41.0", lowerIsBetter: true, primary: true }],
    passed: true, criteria: "加熱部の表面温度 43 °C 以下", seed: 1, notes: [], at: "2026-11-25T19:00:00",
    sweep: { runs: 20, passed: 20, metric: "", unit: "", min: 0, max: 0 }, coefRange: { level: "robust", varied: 1, failedMetric: "", pessimistic: "" },
  } as never);
  const { id } = store.publish(KEY_A, Publication.parse(raw), tinyGlb()) as { id: string };
  const shown = store.get(id).invention.experiments;
  const r = shown.find((e) => e.title === "横風の雨")! as Record<string, unknown>;
  assert.deepEqual(r.sweep, rain.sweep);
  assert.deepEqual(r.coefRange, rain.coefRange);
  const burn = shown.find((e) => e.title === "やけどの確認")! as Record<string, unknown>;
  assert.equal(burn.safety, true);
  assert.equal(burn.sweep, undefined, "安全に関わる計測は、合格した回数も出さない");
  assert.equal(burn.coefRange, undefined);
  // 前の公開（計算し直した結果が無い）もそのまま通る。回数と幅が合わないものは断る
  assert.ok(Publication.safeParse(publication()).success);
  const bad = publication();
  (bad.invention.experiments[0] as Record<string, unknown>).sweep = { runs: 5, passed: 8, metric: "", unit: "", min: 0, max: 1 };
  assert.equal(Publication.safeParse(bad).success, false);
});

test("model basis: the basis of a part model is kept for the parts list", () => {
  const raw = publication();
  const part = raw.invention.parts[0] as Record<string, unknown>;
  part.model = "単3 充電池 ×4 の電池ケース";
  part.modelBasis = "品番の大きさ・重さ・仕様・価格は、市販の汎用部品のよくある値に近い目安です。品番ごとの出典はありません。";
  const parsed = Publication.parse(raw);
  assert.equal(parsed.invention.parts[0].modelBasis, part.modelBasis);
  assert.equal(parsed.invention.parts[1].modelBasis, undefined, "前の公開（根拠の欄が無い）もそのまま通る");
  (raw.invention.parts[0] as Record<string, unknown>).modelBasis = "あ".repeat(201);
  assert.equal(Publication.safeParse(raw).success, false);
});

// ---------------- サーバーでの計算し直し（SERVICE_READINESS 46） ----------------
test("server check: recomputed values are compared, the source is not stored and a sent check is ignored", async () => {
  const raw = publication();
  const e0 = raw.invention.experiments[0] as Record<string, unknown>;
  e0.serverCheck = { status: "match", keys: [] }; // 端末が送った照合の結果は使わない
  raw.invention.experiments.push({ ...raw.invention.experiments[0], title: "強い風の雨", passed: false } as never);
  raw.invention.experiments.push({ ...raw.invention.experiments[0], title: "やけどの確認" } as never);
  (raw.invention as Record<string, unknown>).recompute = { dna: { id: "rain-1" }, experiments: [{ at: 0, rain: { seed: 2026 } }, { at: 1, rain: {} }, { at: 2, plan: {} }] };
  const pub = Publication.parse(raw);
  let seen: unknown = null;
  await recheckPublication(pub.invention, async (src) => {
    seen = src;
    return { results: [
      { at: 0, passed: false, metrics: { coverageRatio: 0.40905 } }, // 丸めの差はそろったとみなす
      { at: 1, passed: true, metrics: { coverageRatio: 0.5 } },
      { at: 2, error: "計画を読めません" },
      { at: 9, passed: true, metrics: {} as Record<string, number> },
    ] };
  });
  assert.deepEqual((seen as { experiments: unknown[] }).experiments.length, 3);
  assert.equal(pub.invention.recompute, undefined, "元は保存しない");
  assert.deepEqual(pub.invention.experiments.map((e) => e.serverCheck), [
    { status: "match", keys: [] },
    { status: "mismatch", keys: ["passed", "coverageRatio"] },
    { status: "error", keys: [] },
  ]);
  // 保存して、だれでも見られる形にも出る
  const { store } = freshStore();
  const { id } = store.publish(KEY_A, pub, tinyGlb()) as { id: string };
  assert.deepEqual(store.get(id).invention.experiments.map((e) => (e as { serverCheck?: { status: string } }).serverCheck?.status), ["match", "mismatch", "error"]);
  // ワーカーが無い（照合しない）ときは、送られた結果も消える
  const raw2 = publication();
  (raw2.invention.experiments[0] as Record<string, unknown>).serverCheck = { status: "match", keys: [] };
  const pub2 = Publication.parse(raw2);
  await recheckPublication(pub2.invention, null);
  assert.equal(pub2.invention.experiments[0].serverCheck, undefined);
  assert.ok(sameValue(100, 100.4) && !sameValue(100, 101) && sameValue(0, 0.0009));
});

test("server check: the .NET worker recomputes a rain experiment (skipped without the worker)", async (t) => {
  const root = path.join(import.meta.dirname, "..", "..");
  const dll = findWorkerDll(root);
  if (!dll) { t.skip("worker/bin にワーカーが無い（dotnet build worker/ImpossibleLab.Core.Worker.csproj で作る）"); return; }
  const dna = JSON.parse(readFileSync(path.join(root, "Assets", "_ImpossibleLab", "Data", "Samples", "Resources", "ImpossibleLabSamples", "handsfree_rain.json"), "utf8"));
  // 表はサーバー側の proxy/data/resources だけから読む（SERVICE_READINESS 116）
  const run = workerRecomputer({ resources: path.join(root, "proxy", "data", "resources"), dll, timeoutMs: 60_000 });
  const rain = { mode: "reality", rainIntensity: 30, windSpeed: 3, windDirectionDeg: 90, seed: 2026, durationSec: 10 };
  const out = await run({ dna, experiments: [{ at: 0, rain }, { at: 1, plan: { scenario: "no_such" } }] });
  assert.ok(out, "ワーカーが答える");
  const [a, b] = out!.results;
  assert.equal(a.at, 0);
  assert.equal(a.error, undefined, a.error);
  assert.equal(typeof a.metrics?.coverageRatio, "number");
  assert.equal(typeof a.passed, "boolean");
  assert.ok(b.error, "読めない計画は error");
  // 同じ元をもう一度：同じ値（シードで再現できる）
  const again = await run({ dna, experiments: [{ at: 0, rain }] });
  assert.deepEqual(again!.results[0].metrics, a.metrics);
});

// ---------------- Unity（C# の PublicationBuilder）が作った公開データ ----------------
test("contract: a publication built by the app passes the library schema", () => {
  const raw = JSON.parse(readFileSync(path.join(import.meta.dirname, "fixtures", "publication-rain.json"), "utf8"));
  const r = Publication.safeParse(raw);
  assert.ok(r.success, r.success ? "" : JSON.stringify(r.error.issues.slice(0, 3)));
  const inv = r.data!.invention;
  assert.equal(inv.request, "手を使わず雨を防ぐ装置を作って");
  assert.ok(inv.experiments.some((e) => e.mode === "reality"));
  assert.ok(inv.revisions.every((x) => x.revision > x.parent));
  // 一覧の要約も作れる（REALITY の Rev.3。目安は Quest が送った文のまま）
  const s = resultSummary(inv)!;
  assert.equal(s.mode, "reality");
  assert.equal(s.after.revision, 3);
  assert.equal(s.after.display, "81.0");
  assert.ok(s.criteria.length > 0);
  // 数値が食い違わない（部品表の合計＝全体の重さ＝今の版の実験の重さ、仮定の部品も載る。D-61）
  assert.deepEqual(consistencyProblems(inv), []);
  assert.ok(inv.parts.some((p) => p.origin === "assumed" && p.type === "battery" && p.basis.length > 0));
  // 推定価格は品番の無い部品・仮定の部品にもある（CostModel。2026-11-30）
  assert.ok(inv.parts.every((p) => p.priceJpy != null && p.priceJpy > 0));
  assert.ok(inv.developer.spec.some((r) => r.label === "重さ" && r.range.includes("〜")));
  assert.ok(inv.developer.challenges.some((c) => c.includes("航空法")));
  assert.equal(r.data!.creator.terms, "royalty");
  assert.ok(inv.sceneTags.length > 0 && inv.users.length > 0);
});

test("consistency: the app and the server agree on the shared cases", () => {
  // アプリの PublicationCheck も同じ例を回す（Assets/_ImpossibleLab/Tests/EditMode/ReadinessFix2Tests.cs）
  const file = path.join(import.meta.dirname, "..", "..", "Assets", "_ImpossibleLab", "Tests", "EditMode", "Fixtures", "consistency_cases.json");
  const { cases } = JSON.parse(readFileSync(file, "utf8")) as { cases: { name: string; expect: string[]; invention: unknown }[] };
  assert.ok(cases.length >= 10);
  for (const c of cases) {
    const problems = consistencyProblems(c.invention as Parameters<typeof consistencyProblems>[0]);
    assert.equal(problems.length, c.expect.length, `${c.name}：${problems.join(" / ")}`);
    for (const word of c.expect) assert.equal(problems.filter((p) => p.includes(word)).length, 1, `${c.name}：${word}`);
  }
});

test("consistency: contradicting numbers are refused when publishing", () => {
  const { store } = freshStore();
  const raw = Publication.parse(JSON.parse(readFileSync(path.join(import.meta.dirname, "fixtures", "publication-rain.json"), "utf8")));
  raw.invention.developer.totalMassKg = 13.17;
  assert.throws(() => store.publish(KEY_A, raw, tinyGlb()), /部品表の重さの合計/);
  const dup = Publication.parse(JSON.parse(readFileSync(path.join(import.meta.dirname, "fixtures", "publication-rain.json"), "utf8")));
  dup.invention.research.assumptions.push("風上への寄せ：風上へ 0.29 m 寄る", "風上への寄せ：風上へ 0.44 m 寄る");
  assert.throws(() => store.publish(KEY_A, dup, tinyGlb()), /数字だけ違う/);
  const empty = Publication.parse(JSON.parse(readFileSync(path.join(import.meta.dirname, "fixtures", "publication-rain.json"), "utf8")));
  empty.invention.developer.challenges = [];
  assert.throws(() => store.publish(KEY_A, empty, tinyGlb()), /課題が空/);
  const cost = Publication.parse(JSON.parse(readFileSync(path.join(import.meta.dirname, "fixtures", "publication-rain.json"), "utf8")));
  const cur = cost.invention.experiments.find((e) => e.revision === cost.invention.revision)!;
  const sum = cost.invention.parts.reduce((t, p) => t + (p.priceJpy ?? 0), 0);
  cur.metrics.push({ ...cur.metrics[0], key: "partsCostJpy", label: "部品代", value: sum + 5000 });
  assert.throws(() => store.publish(KEY_A, cost, tinyGlb()), /部品代/);
});

test("operator's account list carries adoption counts; creators list only named, live creators", () => {
  const { store } = freshStore();
  const named = store.publish(KEY_A, pub({ id: "n1", displayName: "あおい" }), tinyGlb()).id;
  store.publish(KEY_B, pub({ id: "a1", anonymous: true }), tinyGlb());
  const res = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  assert.equal(store.adminAccounts()[0].adoptions, 0);
  store.adopt(named, res.id, "研究に使える");
  assert.equal(store.adminAccounts()[0].adoptions, 1);
  assert.deepEqual(store.listCreators(), [{ publicId: publicCreatorId(creatorHashOf(KEY_A)), name: "あおい", published: 1 }]);
  // 取り下げた発明は、採用の数にも発案者の一覧にも入らない
  store.withdraw(named, KEY_A);
  assert.equal(store.adminAccounts()[0].adoptions, 0);
  assert.deepEqual(store.listCreators(), []);
});

test("samples: loaded under a named sample creator, sample accounts are added once", async () => {
  const { loadSamples, loadSampleAccounts, SAMPLE_ACCOUNTS, SAMPLE_CREATOR_NAME } = await import("../tools/load-samples.ts");
  const { mkdirSync, writeFileSync } = await import("node:fs");
  const from = mkdtempSync(path.join(tmpdir(), "ilab-samples-"));
  const dir = path.join(from, "inv-handsfree-rain");
  mkdirSync(dir);
  writeFileSync(path.join(dir, "publication.json"), readFileSync(path.join(import.meta.dirname, "fixtures", "publication-rain.json")));
  writeFileSync(path.join(dir, "model.glb"), tinyGlb());
  const { store } = freshStore();
  const [id] = loadSamples(from, store);
  assert.equal(store.get(id).creator.name, SAMPLE_CREATOR_NAME);
  assert.equal(store.get(id).sample, true);
  assert.equal(loadSamples(from, store)[0], id, "入れ直しても増えない");
  loadSampleAccounts(store);
  loadSampleAccounts(store);
  const accounts = store.adminAccounts();
  assert.equal(accounts.length, SAMPLE_ACCOUNTS.length, "何度入れても増えない");
  assert.ok(accounts.every((a) => a.sample));
  assert.deepEqual(accounts.map((a) => a.verified), SAMPLE_ACCOUNTS.map((a) => a.verified));
});

test("http: a named creator has a public page", async () => {
  await withServer(async (base) => {
    await post(base, "/library", { publication: publication(), glbBase64: tinyGlb().toString("base64") }, { "x-ilab-creator": KEY_A });
    const page = await (await fetch(`${base}/api/creators/${publicCreatorId(creatorHashOf(KEY_A))}`)).json() as { displayName: string };
    assert.equal(page.displayName, "あおい");
  });
});

// ---------------- 2026-12-09 の点検で直したもの ----------------
test("creator adoptions count only named, live publications; anonymous items carry none", () => {
  const { store } = freshStore();
  const named = store.publish(KEY_A, pub({ id: "n1", displayName: "あおい" }), tinyGlb()).id;
  const anon = store.publish(KEY_A, pub({ id: "a1", anonymous: true }), tinyGlb()).id;
  const res = store.createAccount({ name: "山田", affiliation: "大学", field: "", intro: "" });
  store.adopt(anon, res.id, "研究に使える");
  const items = store.list({ sort: "adoptions" }).items;
  // 匿名の発明の採用を同じ人の表示名の発明に足すと、匿名の公開と発案者を結び付けられる
  assert.equal(items.find((x) => x.id === named)!.creatorAdoptions, 0);
  assert.equal(items.find((x) => x.id === anon)!.creatorAdoptions, null);
  assert.equal(items.at(-1)!.id, anon, "匿名の発明は採用実績の並びで後ろ");
  store.adopt(named, res.id, "研究に使える");
  assert.equal(store.list().items.find((x) => x.id === named)!.creatorAdoptions, 1);
  // 取り下げた発明の採用も数えない（発案者のページと同じ）
  const other = store.publish(KEY_A, pub({ id: "n2", displayName: "あおい" }), tinyGlb()).id;
  store.withdraw(named, KEY_A);
  assert.equal(store.list().items.find((x) => x.id === other)!.creatorAdoptions, 0);
});

test("list: before and after compare only runs with the same conditions; the sweep count comes along", () => {
  const p = publication();
  const base = p.invention.experiments[0];
  const run = (revision: number, value: number, rain: string, passed: boolean, sweep?: { runs: number; passed: number }) => ({
    ...base, revision, passed, conditions: [{ label: "雨量", value: rain }],
    metrics: [{ ...base.metrics[0], value, display: String(value) }],
    ...(sweep ? { sweep: { ...sweep, metric: "防護率", unit: "%", min: 60, max: 75 } } : {}),
  });
  // Rev.3 で雨を弱くした実験だけが合格した。同じ条件（50 mm/h）の Rev.3 は不合格
  p.invention.experiments = [run(1, 62, "50 mm/h", false), run(3, 70, "50 mm/h", false, { runs: 20, passed: 3 }), run(3, 86, "5 mm/h", true)];
  const s = resultSummary(Publication.parse(p).invention)!;
  assert.deepEqual([s.before?.display, s.after.display, s.after.passed], ["62", "70", false]);
  assert.deepEqual(s.sweep, { runs: 20, passed: 3 });
});

test("safety: every measurement the app treats as safety or body load hides the verdict, except the common mass ratio", () => {
  const catalog = JSON.parse(readFileSync(path.join(import.meta.dirname, "..", "catalog.json"), "utf8")) as { experiments: { metrics: { key: string; bodyOrSafety?: boolean }[] } };
  const app = catalog.experiments.metrics.filter((m) => m.bodyOrSafety).map((m) => m.key);
  assert.ok(app.length >= 18);
  assert.deepEqual(app.filter((k) => k !== "mountLoadRatio" && !SAFETY_METRICS.has(k)), [], "アプリの安全と体の負担の計測が、サイトの一覧から抜けている");
  const m = (key: string) => ({ key });
  assert.equal(isSafetyExperiment({ metrics: [m("ropeSafetyRatio"), m("totalMassKg")] }), true, "吊り上げのロープの余裕");
  assert.equal(isSafetyExperiment({ metrics: [m("slopeHoldRatio")] }), true, "坂で止まる余裕");
  // 体に付ける発明の実験には、どれにも体に付ける重さの比が付く。雨よけの実験の合否まで消さない
  assert.equal(isSafetyExperiment({ metrics: [m("coverageRatio"), m("totalMassKg"), m("mountLoadRatio")] }), false);
});

test("3D: the public model carries no part names or kinds; the full one is for those who can read the details", () => {
  const { store } = freshStore();
  const sample = path.join(import.meta.dirname, "..", "site", "sample");
  const shown = JSON.parse(readFileSync(path.join(sample, "showcase.json"), "utf8")).id;
  const src = readFileSync(path.join(sample, "models", `${shown}.glb`)); // 入口の紹介の見本だけは、部品の名前の入った 3D
  const jsonOf = (b: Buffer) => b.subarray(20, 20 + b.readUInt32LE(12)).toString("utf8");
  assert.ok(/"partId":"[^"]+"/.test(jsonOf(src)) && /"type":"[^"]+"/.test(jsonOf(src)), "紹介の見本の 3D には部品の ID と種類が入っている");
  const { id } = store.publish(KEY_A, pub(), src);
  const pub3d = store.model(id);
  assert.equal(checkGlb(pub3d), null);
  assert.ok(!/"name"|"extras"/.test(jsonOf(pub3d)), "だれでも取れる 3D に名前と種類を残さない");
  // 形（BIN）はそのまま
  const binOf = (b: Buffer) => b.subarray(20 + b.readUInt32LE(12));
  assert.ok(binOf(pub3d).equals(binOf(src)));
  assert.equal(JSON.parse(jsonOf(pub3d)).nodes.length, JSON.parse(jsonOf(src)).nodes.length);
  // 詳しい内容を読める人には元の 3D。ほかの発案者には出さない
  const dev = store.createAccount({ name: "山田", affiliation: "", field: "", intro: "" });
  assert.ok(store.fullModel(id, { kind: "account", id: dev.id }).equals(src));
  assert.ok(store.fullModel(id, { kind: "creator", hash: creatorHashOf(KEY_A) }).equals(src));
  assert.equal(code(() => store.fullModel(id, { kind: "creator", hash: creatorHashOf(KEY_B) })), "403 detail_only");
});

test("the pass wording: older app texts are shown as 合格 / 不合格", () => {
  assert.equal(passWords("目安を満たした：雨量 30 mm/h・風速 4.0 m/s"), "合格：雨量 30 mm/h・風速 4.0 m/s");
  assert.equal(passWords("目安に届かない：雨量 30 mm/h"), "不合格：雨量 30 mm/h");
  assert.equal(passWords("雨と風の実験で、雨を防いだ割合が 30.7 % と目安に届かない"), "雨と風の実験で、雨を防いだ割合が 30.7 % で不合格");
  assert.equal(passWords("雨と風の実験で目安に届かない"), "雨と風の実験で不合格");
  assert.equal(passWords("風上へ寄せ、目安の 80 % に届いた"), "風上へ寄せ、合格の基準の 80 % に届いた");
  assert.equal(passWords("体に付ける重さの目安は 1.5 kg"), "体に付ける重さの目安は 1.5 kg");
});
