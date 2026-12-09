// 運営の 2 段階認証と、本番での見本の人の拒否（SERVICE_READINESS 13。2026-12-09）
import { test } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { HttpError } from "../src/http-util.ts";
import { LibraryStore } from "../src/library/store.ts";
import { base32Decode, base32Encode, otpauthUri, stepOf, totpAt, verifyTotp } from "../src/library/totp.ts";
import { loadSampleAccounts, loadSampleLogins, SAMPLE_OPERATOR, SAMPLE_PASSWORD } from "../tools/load-samples.ts";

const code = (f: () => unknown) => { try { f(); return null; } catch (e) { return e instanceof HttpError ? `${e.status} ${e.code}` : String(e); } };
const dir = () => mkdtempSync(path.join(tmpdir(), "ilab-op-"));

test("TOTP matches the RFC 6238 test vectors (SHA-1)", () => {
  const secret = base32Encode(Buffer.from("12345678901234567890", "ascii"));
  assert.equal(base32Decode(secret).toString("ascii"), "12345678901234567890");
  // RFC 6238 付録 B（8 桁）の下 6 桁
  assert.equal(totpAt(secret, stepOf(59_000), 8), "94287082");
  assert.equal(totpAt(secret, stepOf(1111111109_000), 8), "07081804");
  assert.equal(totpAt(secret, stepOf(20000000000_000), 8), "65353130");
  assert.equal(totpAt(secret, stepOf(59_000)), "287082");
});

test("TOTP allows one step of clock drift and refuses a code that was already used", () => {
  const secret = base32Encode(Buffer.from("12345678901234567890", "ascii"));
  const t = 1111111109_000, s = stepOf(t);
  assert.equal(verifyTotp(secret, totpAt(secret, s), t), s);
  assert.equal(verifyTotp(secret, totpAt(secret, s - 1), t), s - 1, "30 秒前まで");
  assert.equal(verifyTotp(secret, totpAt(secret, s - 2), t), null, "60 秒前は使えない");
  assert.equal(verifyTotp(secret, totpAt(secret, s), t, s), null, "使ったコードは 2 回使えない");
  assert.equal(verifyTotp(secret, "12345", t), null);
  assert.match(otpauthUri(secret, "ops@example.jp"), /^otpauth:\/\/totp\/IMPOSSIBLE%20LIBRARY%3Aops%40example\.jp\?secret=[A-Z2-7]+&issuer=/);
});

test("operators with a code need it to sign in; in production every operator needs one", () => {
  let now = Date.parse("2026-12-09T03:00:00Z");
  const store = new LibraryStore({ dir: dir(), now: () => new Date(now).toISOString(), production: true });
  const m = store.members;
  const o = m.createOperator({ name: "運営", email: "ops@example.jp", password: "operator-pass", totp: true });
  assert.ok(o.totpSecret && o.otpauth);
  assert.equal(code(() => m.login("ops@example.jp", "operator-pass", "1.1.1.1")), "401 otp_required");
  assert.equal(code(() => m.login("ops@example.jp", "operator-pass", "1.1.1.1", "000000")), "401 bad_otp");
  const good = totpAt(o.totpSecret!, stepOf(now));
  assert.deepEqual(m.login("ops@example.jp", "operator-pass", "1.1.1.1", good), { kind: "operator", id: o.id });
  assert.equal(code(() => m.login("ops@example.jp", "operator-pass", "1.1.1.1", good)), "401 bad_otp", "同じコードの使い回し");
  now += 30_000;
  assert.equal(code(() => m.login("ops@example.jp", "operator-pass", "1.1.1.1", totpAt(o.totpSecret!, stepOf(now)))), null);
  // 確認コードの無い運営は、本番では入れない
  m.createOperator({ name: "古い運営", email: "old@example.jp", password: "operator-pass" });
  assert.equal(code(() => m.login("old@example.jp", "operator-pass", "1.1.1.1")), "403 otp_setup_required");
  // 本番でないとき（PC の中のデモ）は、確認コードの無い運営も入れる
  const dev = new LibraryStore({ dir: dir() });
  dev.members.createOperator({ name: "運営", email: "ops@example.jp", password: "operator-pass" });
  assert.equal(code(() => dev.members.login("ops@example.jp", "operator-pass", "1.1.1.1")), null);
});

test("sample people (shared password) can sign in only outside production", () => {
  const d = dir();
  const demo = new LibraryStore({ dir: d });
  loadSampleAccounts(demo);
  loadSampleLogins(demo);
  assert.equal(code(() => demo.members.login(SAMPLE_OPERATOR.email, SAMPLE_PASSWORD, "1.1.1.1")), null);
  assert.equal(code(() => demo.members.login("takase@sample.invalid", SAMPLE_PASSWORD, "1.1.1.1")), null);
  // 同じ中身を本番で開く（デモの保存をそのまま本番に持ち込んだとき）
  const prod = new LibraryStore({ dir: d, production: true });
  for (const email of [SAMPLE_OPERATOR.email, "takase@sample.invalid", "creator@sample.invalid"])
    assert.equal(code(() => prod.members.login(email, SAMPLE_PASSWORD, "2.2.2.2")), "401 bad_login", email);
});
