// 改良の評価セット（eval/revise-requests.json）を、起動中のプロキシ（/v1/revise）に順に送り、応答をそのまま JSONL に保存する（SERVICE_READINESS 108。2026-12-07）。
// 送る本文は、アプリが送るのと同じもの（見本の発明＋頼む前の実験の結果＋指示）。Unity の AiEvalReport.PrepareRevise が eval/revise-bodies.jsonl に作る。
// 使い方（別ターミナルで npm start しておく）： node eval/run-revise.ts [--only v01,v02] [--concurrency 2] [--repeat 3]
// 集計・検証はアプリ側（Unity）の AiEvalReport.RunRevise が行う（改良案を当てて検証し、同じ実験を前後で実行して比べる）。
// 実行すると Claude API の料金がかかる（1件あたりの目安は結果の cost）。
import { readFileSync, writeFileSync, mkdirSync, existsSync } from "node:fs";
import { fileURLToPath } from "node:url";
import path from "node:path";

const here = path.dirname(fileURLToPath(import.meta.url));
const BASE = process.env.ILAB_PROXY_URL ?? "http://127.0.0.1:8787";

interface ReviseCase { id: string; group: string; sample: string; metric?: string; instruction: string; expect: { kind: "revise" | "unsupported"; checks: string[] } }

const args = process.argv.slice(2);
const opt = (name: string) => { const i = args.indexOf(name); return i >= 0 ? args[i + 1] : undefined; };
const only = opt("--only")?.split(",").map((s) => s.trim()).filter(Boolean);
const concurrency = Math.max(1, Math.min(4, Number(opt("--concurrency") ?? 2)));
const repeat = Math.max(1, Math.min(5, Number(opt("--repeat") ?? 1)));

const set = JSON.parse(readFileSync(path.join(here, "revise-requests.json"), "utf8")) as { requests: ReviseCase[] };
const bodiesPath = path.join(here, "revise-bodies.jsonl");
if (!existsSync(bodiesPath)) {
  console.error("eval/revise-bodies.jsonl がありません。Unity で AiEvalReport.PrepareRevise を実行してください（メニュー：IMPOSSIBLE LAB/5. AI評価セット：改良の本文を準備）");
  process.exit(1);
}
const bodies = new Map<string, unknown>();
for (const line of readFileSync(bodiesPath, "utf8").split("\n").filter(Boolean)) {
  const r = JSON.parse(line) as { id: string; body: unknown };
  bodies.set(r.id, r.body);
}
const missing = set.requests.filter((r) => (!only || only.includes(r.id)) && !bodies.has(r.id)).map((r) => r.id);
if (missing.length) {
  console.error(`本文が無い件があります（${missing.join(", ")}）。Unity で AiEvalReport.PrepareRevise を実行し直してください`);
  process.exit(1);
}
const items = set.requests.filter((r) => !only || only.includes(r.id)).flatMap((r) => Array.from({ length: repeat }, (_, i) => ({ ...r, rep: i + 1 })));

const stamp = new Date().toISOString().replace(/[-:]/g, "").replace("T", "-").slice(0, 13);
const outDir = path.join(here, "results");
mkdirSync(outDir, { recursive: true });
const outPath = path.join(outDir, `revise-${stamp}.jsonl`);

async function runOne(item: ReviseCase & { rep: number }) {
  const started = Date.now();
  let httpStatus = 0, body = "", transportError = "";
  try {
    const res = await fetch(`${BASE}/v1/revise`, {
      method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(bodies.get(item.id)),
      signal: AbortSignal.timeout(400_000),
    });
    httpStatus = res.status;
    body = await res.text();
  } catch (e) {
    transportError = e instanceof Error ? e.message : String(e);
  }
  const ms = Date.now() - started;
  let cost = 0, status = "";
  try { const o = JSON.parse(body); cost = o?.usage?.costUsd ?? 0; status = o?.status ?? ""; } catch { /* 集計はアプリ側 */ }
  console.log(`${item.id}${repeat > 1 ? "#" + item.rep : ""} ${httpStatus} ${status || transportError} ${(ms / 1000).toFixed(1)}s $${cost.toFixed(4)}`);
  return { ...item, httpStatus, ms, transportError, body, cost };
}

const results: Awaited<ReturnType<typeof runOne>>[] = [];
let next = 0;
async function worker() {
  while (next < items.length) {
    const item = items[next++];
    results.push(await runOne(item));
    writeFileSync(outPath, results.sort((a, b) => a.id.localeCompare(b.id) || a.rep - b.rep).map((r) => JSON.stringify(r)).join("\n") + "\n");
  }
}
await Promise.all(Array.from({ length: concurrency }, worker));
const total = results.reduce((s, r) => s + r.cost, 0);
console.log(`done ${results.length} requests, estimated cost $${total.toFixed(3)} -> ${outPath}`);
