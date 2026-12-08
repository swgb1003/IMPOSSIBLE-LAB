// AI 評価セットを、起動中のプロキシ（/v1/design）に順に送り、応答をそのまま JSONL に保存する。
// 使い方（別ターミナルで npm start しておく）： node eval/run-eval.ts [--only r01,r02] [--concurrency 2] [--repeat 3] [--dna-from results/前の結果.jsonl] [--no-plan]
// --repeat N：同じ依頼を N 回ずつ送る（答えのばらつきを見る。行の rep が 1〜N。2026-12-07）
// --stream：部品ごとに受け取る入口（/v1/design/stream）で送り、名前と最初の部品が届くまでの時間（headMs・firstPartMs）と部品の数を記録する（105 番。2026-12-07）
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
const stream = args.includes("--stream");
// --no-plan：設計だけを頼み、実験計画は頼まない（形だけを見比べるとき。料金を抑える。2026-12-07）
const noPlan = args.includes("--no-plan");

/** /v1/design/stream の 1 行 1 件の JSON（head → part … → done か error）を読む。アプリの DesignStreamReader と同じ読み方。 */
async function designByStream(request: string, started: number) {
  const out = { httpStatus: 0, body: "", headMs: 0, firstPartMs: 0, parts: 0, error: "" };
  const res = await fetch(`${BASE}/v1/design/stream`, {
    method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ request }),
    signal: AbortSignal.timeout(400_000),
  });
  out.httpStatus = res.status;
  if (res.status !== 200 || !res.body) { out.body = await res.text(); return out; }
  const decoder = new TextDecoder();
  let pending = "";
  const read = (line: string) => {
    if (!line.trim()) return;
    let o: Record<string, unknown>;
    try { o = JSON.parse(line); } catch { return; }
    const { event, ...rest } = o;
    if (event === "head" && !out.headMs) out.headMs = Date.now() - started;
    else if (event === "part") { out.parts++; if (!out.firstPartMs) out.firstPartMs = Date.now() - started; }
    else if (event === "done") out.body = JSON.stringify(rest);
    else if (event === "error") { out.httpStatus = Number(rest.status) || 502; out.body = JSON.stringify({ ...rest, status: "error" }); }
  };
  for await (const chunk of res.body as unknown as AsyncIterable<Uint8Array>) {
    pending += decoder.decode(chunk, { stream: true });
    let nl: number;
    while ((nl = pending.indexOf("\n")) >= 0) { read(pending.slice(0, nl)); pending = pending.slice(nl + 1); }
  }
  read(pending + decoder.decode());
  if (!out.body) out.error = "stream ended without done";
  return out;
}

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
  let headMs = 0, firstPartMs = 0, streamParts = 0;
  const saved = savedDesigns.get(item.id);
  if (saved) { httpStatus = saved.httpStatus; body = saved.body; }
  else if (stream) try {
    const s = await designByStream(item.request, started);
    ({ httpStatus, body, headMs, firstPartMs } = s);
    streamParts = s.parts; transportError = s.error;
  } catch (e) {
    transportError = e instanceof Error ? e.message : String(e);
  }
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
    if (!noPlan && o?.status === "ok" && o.plansLater && o.dna) {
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
    (stream ? ` | head ${(headMs / 1000).toFixed(1)}s first part ${(firstPartMs / 1000).toFixed(1)}s parts ${streamParts}` : "") +
    (planStatus ? ` | plan ${planStatus} ${(planMs / 1000).toFixed(1)}s $${planCost.toFixed(4)}` : ""));
  return { id: item.id, rep: item.rep, paraphraseOf: item.paraphraseOf, group: item.group, request: item.request, expect: item.expect, httpStatus, ms, planMs, headMs, firstPartMs, streamParts, transportError, body, cost: cost + planCost, designCost: cost, planCost };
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
