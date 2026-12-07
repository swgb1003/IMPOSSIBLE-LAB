// AI 評価セットを、起動中のプロキシ（/v1/design）に順に送り、応答をそのまま JSONL に保存する。
// 使い方（別ターミナルで npm start しておく）： node eval/run-eval.ts [--only r01,r02] [--concurrency 2] [--repeat 3] [--dna-from results/前の結果.jsonl]
// --repeat N：同じ依頼を N 回ずつ送る（答えのばらつきを見る。行の rep が 1〜N。2026-12-07）
// 集計・検証はアプリ側（Unity）の AiEvalReport が行う（DNA・実験計画の検証はアプリの検証器が唯一の基準）。
// 実行すると Claude API の料金がかかる（1件あたりの目安はプロキシのログと結果の usage.costUsd）。
import { readFileSync, writeFileSync, mkdirSync } from "node:fs";
import { fileURLToPath } from "node:url";
import path from "node:path";

const here = path.dirname(fileURLToPath(import.meta.url));
const BASE = process.env.ILAB_PROXY_URL ?? "http://127.0.0.1:8787";

interface EvalRequest { id: string; group: string; request: string; paraphraseOf?: string; expect: { kind: "design" | "unsupported"; blocks: string[] } }

const args = process.argv.slice(2);
const opt = (name: string) => { const i = args.indexOf(name); return i >= 0 ? args[i + 1] : undefined; };
const only = opt("--only")?.split(",").map((s) => s.trim()).filter(Boolean);
const concurrency = Math.max(1, Math.min(4, Number(opt("--concurrency") ?? 2)));

const set = JSON.parse(readFileSync(path.join(here, "requests.json"), "utf8")) as { requests: EvalRequest[] };
const repeat = Math.max(1, Math.min(5, Number(opt("--repeat") ?? 1)));
const items = set.requests.filter((r) => !only || only.includes(r.id)).flatMap((r) => Array.from({ length: repeat }, (_, i) => ({ ...r, rep: i + 1 })));

const stamp = new Date().toISOString().replace(/[-:]/g, "").replace("T", "-").slice(0, 13);
const outDir = path.join(here, "results");
mkdirSync(outDir, { recursive: true });
const outPath = path.join(outDir, `design-${stamp}.jsonl`);

// --dna-from <前の結果の jsonl>：設計はやり直さず、保存した設計（dna）で実験計画だけを頼み直す（計画の指示だけを変えたときの比べ。2026-12-03）
const dnaFrom = opt("--dna-from");
const savedDesigns = new Map<string, { httpStatus: number; ms: number; body: string; designCost: number }>();
if (dnaFrom) for (const line of readFileSync(path.resolve(dnaFrom), "utf8").split("\n").filter(Boolean)) {
  const r = JSON.parse(line);
  const o = JSON.parse(r.body);
  delete o.plans; o.plansLater = true;
  savedDesigns.set(r.id, { httpStatus: r.httpStatus, ms: r.ms, body: JSON.stringify(o), designCost: r.designCost ?? o?.usage?.costUsd ?? 0 });
}

async function runOne(item: EvalRequest & { rep: number }) {
  const started = Date.now();
  let httpStatus = 0, body = "", transportError = "";
  const saved = savedDesigns.get(item.id);
  if (saved) { httpStatus = saved.httpStatus; body = saved.body; }
  else try {
    const res = await fetch(`${BASE}/v1/design`, {
      method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ request: item.request }),
      signal: AbortSignal.timeout(400_000),
    });
    httpStatus = res.status;
    body = await res.text();
  } catch (e) {
    transportError = e instanceof Error ? e.message : String(e);
  }
  // 保存した設計を使うときは、そのときの設計の時間のまま
  const ms = saved ? saved.ms : Date.now() - started;
  let cost = 0, status = "";
  try { const o = JSON.parse(body); cost = o?.usage?.costUsd ?? 0; status = o?.status ?? ""; } catch { /* 集計はアプリ側 */ }
  // 設計の答えに実験計画が無いとき（plansLater）は、アプリと同じく /v1/plan で頼み、答えの plans に入れて保存する（集計はこれまでどおり）。
  // ms は設計だけの時間（試作品が見えるまで）、planMs は計画の時間（アプリでは承認を待つ間に作る）
  let planMs = 0, planCost = 0, planStatus = "";
  try {
    const o = JSON.parse(body);
    if (o?.status === "ok" && o.plansLater && o.dna) {
      const t0 = Date.now();
      const pr = await fetch(`${BASE}/v1/plan`, {
        method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ dna: o.dna }), signal: AbortSignal.timeout(400_000),
      });
      const po = await pr.json() as { status?: string; plans?: unknown[]; usage?: { costUsd?: number }; fixes?: string[]; dropped?: string[]; retried?: boolean };
      planMs = Date.now() - t0; planCost = po?.usage?.costUsd ?? 0; planStatus = po?.status ?? String(pr.status);
      o.plans = Array.isArray(po?.plans) ? po.plans : [];
      o.planUsage = po?.usage ?? null;
      // 指示文の決まりでプロキシが直した基準・外した計画（106 番。集計はアプリの AiEvalReport）
      o.planFixes = po?.fixes ?? []; o.planDropped = po?.dropped ?? []; o.planRetried = po?.retried ?? false;
      body = JSON.stringify(o);
    }
  } catch (e) { planStatus = e instanceof Error ? e.message : String(e); }
  console.log(`${item.id}${repeat > 1 ? "#" + item.rep : ""} ${httpStatus} ${status || transportError} ${(ms / 1000).toFixed(1)}s $${cost.toFixed(4)}` +
    (planStatus ? ` | plan ${planStatus} ${(planMs / 1000).toFixed(1)}s $${planCost.toFixed(4)}` : ""));
  return { id: item.id, rep: item.rep, paraphraseOf: item.paraphraseOf, group: item.group, request: item.request, expect: item.expect, httpStatus, ms, planMs, transportError, body, cost: cost + planCost, designCost: cost, planCost };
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
