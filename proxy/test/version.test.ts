import { test } from "node:test";
import assert from "node:assert/strict";
import type { IncomingMessage } from "node:http";
import { HttpError } from "../src/http-util.ts";
import { appProtocol, checkAppProtocol, PROTOCOL_VERSION } from "../src/version.ts";

const req = (headers: Record<string, string>) => ({ headers }) as unknown as IncomingMessage;
const code = (f: () => void) => { try { f(); return null; } catch (e) { return e instanceof HttpError ? `${e.status} ${e.code}` : String(e); } };

// SERVICE_READINESS 17（2026-12-09）：アプリは取り決めの版を付け、サーバーは古すぎる・新しすぎるアプリを分かる言葉で断る
test("the app's protocol version: 0 when missing, null for the browser site", () => {
  assert.equal(appProtocol(req({}), "/v1/design"), 0, "版を付けていない今までのアプリ");
  assert.equal(appProtocol(req({ "x-ilab-protocol": "1" }), "/v1/plan"), 1);
  assert.equal(appProtocol(req({ "x-ilab-creator": "k" }), "/api/publications"), 0, "発案者の鍵が付いた要求はアプリ");
  assert.equal(appProtocol(req({}), "/library"), null, "ブラウザーのサイトは版を見ない");
  assert.equal(appProtocol(req({ "x-ilab-protocol": "x" }), "/v1/design"), -1);
});

test("too old apps are asked to update, apps newer than the server are told to wait", () => {
  assert.equal(code(() => checkAppProtocol(req({}), "/v1/design")), null, "今は版の無いアプリも受け付ける");
  assert.equal(code(() => checkAppProtocol(req({ "x-ilab-protocol": String(PROTOCOL_VERSION) }), "/v1/design")), null);
  assert.equal(code(() => checkAppProtocol(req({}), "/v1/design", 1)), "426 app_outdated");
  assert.equal(code(() => checkAppProtocol(req({ "x-ilab-protocol": "1" }), "/v1/design", 2, 2)), "426 app_outdated");
  assert.equal(code(() => checkAppProtocol(req({ "x-ilab-protocol": String(PROTOCOL_VERSION + 1) }), "/v1/design")), "409 server_outdated");
  assert.equal(code(() => checkAppProtocol(req({ "x-ilab-protocol": "-3" }), "/v1/design")), "400 bad_protocol");
  assert.equal(code(() => checkAppProtocol(req({}), "/library", 5)), null, "サイトは断らない");
});

test("the C# app and the server speak the same protocol version", async () => {
  const { readFileSync } = await import("node:fs");
  const path = await import("node:path");
  const cs = readFileSync(path.join(import.meta.dirname, "..", "..", "Assets", "_ImpossibleLab", "Scripts", "Core", "ProxyProtocol.cs"), "utf8");
  const m = /public const int Version = (\d+);/.exec(cs);
  assert.ok(m, "ProxyProtocol.Version が見つかる");
  assert.equal(Number(m![1]), PROTOCOL_VERSION, "ProxyProtocol.Version と version.ts の PROTOCOL_VERSION をそろえる");
});
