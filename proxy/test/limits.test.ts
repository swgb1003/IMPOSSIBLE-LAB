// 回数の上限を、人・端末・送り元ごとに数える（SERVICE_READINESS 15。2026-12-09）。1 人の乱用で、ほかの人が使えなくならないこと。
import { test } from "node:test";
import assert from "node:assert/strict";
import { createServer, type IncomingMessage, type Server } from "node:http";
import type { AddressInfo } from "node:net";
import { mkdtempSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { clientIp, HttpError, KeyedLimiter } from "../src/http-util.ts";
import { LibraryStore } from "../src/library/store.ts";
import { createLibraryRoutes, sendJson } from "../src/library/routes.ts";
import { SESSIONS_PER_PERSON } from "../src/library/members.ts";

const code = (f: () => unknown) => { try { f(); return null; } catch (e) { return e instanceof HttpError ? `${e.status} ${e.code}` : String(e); } };
const SIGNUP = { name: "山田 花", affiliation: "北の大学", field: "流体", intro: "雨の研究", email: "hana@example.jp", password: "rain-research" };

test("keyed limiter: each key has its own count; old keys are forgotten when there are too many", () => {
  const l = new KeyedLimiter(2, 1000, 3);
  assert.ok(l.take("a", 0) && l.take("a", 1));
  assert.equal(l.take("a", 2), false, "a は上限");
  assert.ok(l.take("b", 2), "b は数えられていない");
  assert.ok(l.take("a", 1001), "時間がたてば戻る");
  for (const k of ["c", "d", "e"]) l.take(k, 1002);
  assert.ok(l.size <= 3, "覚える鍵の数を区切る");
});

test("client address: X-Forwarded-For is used only behind a trusted proxy, from the right", () => {
  const req = (xff?: string) => ({ headers: xff ? { "x-forwarded-for": xff } : {}, socket: { remoteAddress: "10.0.0.9" } }) as unknown as IncomingMessage;
  assert.equal(clientIp(req("1.1.1.1"), 0), "10.0.0.9", "中継を信頼しないときは送り手が書いた値を使わない");
  assert.equal(clientIp(req("6.6.6.6, 1.1.1.1"), 1), "1.1.1.1", "左は送り手が書き換えられる");
  assert.equal(clientIp(req("6.6.6.6, 1.1.1.1, 10.0.0.2"), 2), "1.1.1.1");
  assert.equal(clientIp(req(), 1), "10.0.0.9");
});

test("login: failures from one place do not lock the owner out elsewhere; too many failures from one place are stopped", () => {
  const store = new LibraryStore({ dir: mkdtempSync(path.join(tmpdir(), "ilab-limits-")) });
  store.signup(SIGNUP);
  const m = store.members;
  for (let i = 0; i < 5; i++) assert.equal(code(() => m.login(SIGNUP.email, "wrong-pass", "6.6.6.6")), "401 bad_login");
  assert.equal(code(() => m.login(SIGNUP.email, SIGNUP.password, "6.6.6.6")), "429 login_locked", "失敗が続いた送り元からは待たせる");
  assert.equal(code(() => m.login(SIGNUP.email, SIGNUP.password, "1.1.1.1")), null, "本人はほかの場所から入れる");
  // 1 つの送り元から、いろいろなメールアドレスで試し続けるのも止める
  for (let i = 0; i < 30; i++) code(() => m.login(`x${i}@example.jp`, "wrong-pass", "7.7.7.7"));
  assert.equal(code(() => m.login(SIGNUP.email, SIGNUP.password, "7.7.7.7")), "429 login_locked");
});

test("pairing: wrong codes from one place do not stop pairing for others", () => {
  const store = new LibraryStore({ dir: mkdtempSync(path.join(tmpdir(), "ilab-limits-")) });
  const m = store.members;
  for (let i = 0; i < 10; i++) code(() => m.pairRedeem("000000", "6.6.6.6"));
  const { code: good } = m.pairStart("hash-of-creator-a");
  assert.equal(code(() => m.pairRedeem(good, "6.6.6.6")), "429 pair_locked");
  assert.equal(code(() => m.pairRedeem(good, "1.1.1.1")), null, "ほかの送り元は入れる");
});

test("sessions: one person keeps at most SESSIONS_PER_PERSON; others' sessions stay", () => {
  const store = new LibraryStore({ dir: mkdtempSync(path.join(tmpdir(), "ilab-limits-")) });
  const m = store.members;
  const a = store.signup(SIGNUP), b = store.signup({ ...SIGNUP, email: "sora@example.jp" });
  const other = m.startSession(b);
  const first = m.startSession(a);
  const second = m.startSession(a);
  for (let i = 0; i < SESSIONS_PER_PERSON - 1; i++) m.startSession(a);
  assert.equal(m.whoOf(first), null, "その人の古い記録から消える");
  assert.deepEqual(m.whoOf(second), a, "その人の新しい 10 件は残る");
  assert.deepEqual(m.whoOf(other), b, "ほかの人の記録は消えない");
});

async function withRoutes(opts: Parameters<typeof createLibraryRoutes>[1], fn: (base: string, store: LibraryStore) => Promise<void>) {
  const store = new LibraryStore({ dir: mkdtempSync(path.join(tmpdir(), "ilab-limits-")) });
  const handle = createLibraryRoutes(store, opts);
  const server: Server = createServer((req, res) => {
    handle(req, res, new URL(req.url ?? "/", "http://localhost"))
      .then((done) => { if (!done) sendJson(res, 404, { status: "error", code: "not_found" }); })
      .catch((e: unknown) => sendJson(res, e instanceof HttpError ? e.status : 500, { status: "error", code: e instanceof HttpError ? e.code : "internal" }));
  });
  await new Promise<void>((r) => server.listen(0, "127.0.0.1", r));
  try { await fn(`http://127.0.0.1:${(server.address() as AddressInfo).port}`, store); } finally { server.close(); }
}
const post = (base: string, p: string, body: unknown, headers: Record<string, string> = {}) =>
  fetch(base + p, { method: "POST", headers: { "content-type": "application/json", ...headers }, body: JSON.stringify(body) });

test("library writes are counted per device, so one device using them up does not stop another", async () => {
  await withRoutes({ writesPerClientPer10Min: 3 }, async (base) => {
    const A = { "x-ilab-creator": "questA-0123456789abcdef" }, B = { "x-ilab-creator": "questB-0123456789abcdef" };
    for (let i = 0; i < 3; i++) assert.equal((await post(base, "/library/pair", {}, A)).status, 200);
    assert.equal((await post(base, "/library/pair", {}, A)).status, 429, "A は上限");
    assert.equal((await post(base, "/library/pair", {}, B)).status, 200, "B は使える");
  });
});

test("reports are limited per person per day", async () => {
  await withRoutes({ reportsPerDay: 2 }, async (base) => {
    // 発明が無いので 404 になるが、回数は数える（上限を超えると 429）
    const r1 = await post(base, "/api/library/abc/report", { reason: "other", detail: "" }, { origin: base });
    const r2 = await post(base, "/api/library/abc/report", { reason: "other", detail: "" }, { origin: base });
    const r3 = await post(base, "/api/library/abc/report", { reason: "other", detail: "" }, { origin: base });
    assert.deepEqual([r1.status, r2.status, r3.status].map((s) => s === 429), [false, false, true]);
  });
});
