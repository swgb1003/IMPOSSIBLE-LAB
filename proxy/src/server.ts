// IMPOSSIBLE LAB AI設計プロキシ。APIキーはこのサーバーの環境変数だけに置き、アプリ（Quest）には渡さない。
// 起動: npm start（proxy/.env の ANTHROPIC_API_KEY を読む）
import { createServer, type IncomingMessage, type ServerResponse } from "node:http";
import { spawn, execFile, type ChildProcess } from "node:child_process";
import { existsSync } from "node:fs";
import { fileURLToPath } from "node:url";
import path from "node:path";
import Anthropic from "@anthropic-ai/sdk";
import { betaZodOutputFormat } from "@anthropic-ai/sdk/helpers/beta/zod";
import { loadCatalog } from "./catalog.ts";
import { buildSchemas, designPoints, sanitizeId, toDna, toPlans, toProposal } from "./schemas.ts";
import { line, previewPart, scanJson } from "./stream.ts";
import { planWithRules } from "./planrules.ts";
import { modelsTextFor, requestModelsText } from "./models.ts";
import type { DesignOutput, PlanOutput, ReviseOutput } from "./schemas.ts";
import { designSystemPrompt, planSystemPrompt, reviseSystemPrompt } from "./prompts.ts";
import { checkRequestText, clientIp, KeyedLimiter, pickExperiment, RateLimiter, readJsonBody, readWavBody, HttpError } from "./http-util.ts";
import { estimateCostUsd, type Usage } from "./cost.ts";
import { LibraryStore } from "./library/store.ts";
import { createLibraryRoutes, sessionReader } from "./library/routes.ts";
import { findWorkerDll, workerRecomputer } from "./library/recompute.ts";
import { createPriceService } from "./prices.ts";
import { hostAllowed } from "./library/auth.ts";
import { createSite } from "./site.ts";
import { cleanSpeech, synthesize, TtsError } from "./tts.ts";
import { checkAppProtocol, MIN_APP_PROTOCOL, PROTOCOL_HEADER, PROTOCOL_VERSION } from "./version.ts";

const here = path.dirname(fileURLToPath(import.meta.url));
const HOST = process.env.ILAB_HOST ?? "127.0.0.1";
const PORT = Number(process.env.ILAB_PORT ?? 8787);
const MODEL = process.env.ILAB_MODEL ?? "claude-opus-5-5";
const EFFORT = (process.env.ILAB_EFFORT ?? "medium") as "low" | "medium" | "high";
const TOKEN = process.env.ILAB_PROXY_TOKEN ?? ""; // 設定時のみ x-ilab-token を要求（LAN公開時用）
const CATALOG_PATH = process.env.ILAB_CATALOG ?? path.join(here, "..", "catalog.json");

const catalog = loadCatalog(CATALOG_PATH);
const schemas = buildSchemas(catalog);
const DESIGN_SYSTEM = designSystemPrompt(catalog);
const PLAN_SYSTEM = planSystemPrompt(catalog);
const REVISE_SYSTEM = reviseSystemPrompt(catalog);
const METRIC_KEYS = catalog.experiments.metrics.map((m) => m.key);
const SCENARIO_IDS = catalog.experiments.scenarios.map((s) => s.id);
// 音声入力の文字起こし（stt/stt_server.py、PC 上の Whisper）。音声は外部へ送らない
const STT_PORT = Number(process.env.ILAB_STT_PORT ?? 8788);
const STT_URL = `http://127.0.0.1:${STT_PORT}/transcribe`;
let stt: ChildProcess | null = null;
function startStt() {
  if (process.env.ILAB_STT === "off") return;
  const py = path.join(here, "..", "stt", ".venv", process.platform === "win32" ? "Scripts/python.exe" : "bin/python");
  if (!existsSync(py)) { console.log("  音声入力：stt/.venv がないため使えません（proxy/README.md の「音声入力」を参照）"); return; }
  stt = spawn(py, [path.join(here, "..", "stt", "stt_server.py")], { stdio: ["ignore", "inherit", "inherit"], env: { ...process.env, ILAB_STT_PORT: String(STT_PORT), PYTHONIOENCODING: "utf-8" } });
  stt.on("exit", (code) => { console.log(`[stt] stopped (${code})`); stt = null; });
}
// USB でつないだ Quest から 127.0.0.1:PORT でプロキシに届くよう、adb reverse を15秒ごとに張り直す（抜き差し・再起動で消えるため）
const ADB_CANDIDATES = [process.env.ADB, "C:/Program Files/Unity/Hub/Editor/6000.0.61f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe", "adb"].filter(Boolean) as string[];
let questLinked: boolean | null = null;
function keepAdbReverse() {
  if (process.env.ILAB_ADB_REVERSE === "off") return;
  const adb = ADB_CANDIDATES.find((p) => p === "adb" || existsSync(p));
  if (!adb) { console.log("  Quest の中継：adb が見つかりません（環境変数 ADB で指定できます）"); return; }
  const tick = () => execFile(adb, ["reverse", `tcp:${PORT}`, `tcp:${PORT}`], { timeout: 8000 }, (err) => {
    const ok = !err;
    if (ok !== questLinked) console.log(ok ? "[adb] Quest とつながりました（USB 中継 OK）" : "[adb] Quest が見つかりません（USB でつなぐと自動で中継します）");
    questLinked = ok;
  });
  tick();
  setInterval(tick, 15_000).unref();
}

for (const sig of ["SIGINT", "SIGTERM"] as const) process.on(sig, () => { stt?.kill(); process.exit(0); });
process.on("exit", () => stt?.kill());

async function handleTranscribe(req: IncomingMessage) {
  const wav = await readWavBody(req, 2_000_000);
  let res: Response;
  try {
    res = await fetch(STT_URL, { method: "POST", headers: { "content-type": "audio/wav" }, body: new Uint8Array(wav), signal: AbortSignal.timeout(60_000) });
  } catch {
    throw new HttpError(503, "stt_unavailable", "音声入力（文字起こし）が起動していません");
  }
  const o = (await res.json().catch(() => ({}))) as { text?: string; error?: string; ms?: number };
  if (!res.ok) throw new HttpError(res.status === 413 ? 413 : 400, "bad_audio", o.error || "音声を文字にできませんでした");
  const text = (o.text ?? "").trim();
  return { status: "ok", text: [...text].slice(0, catalog.limits.maxRequestLength).join(""), ms: o.ms ?? 0 };
}

// AI の回数は送り元ごとに数え（1 人の乱用で全員が止まらないように）、全体の上限は料金の安全弁にする（SERVICE_READINESS 15）。
// 利用者ごとに数えるのは、Quest の利用者を確かめる仕組み（11 番）ができてから
const limiter = new KeyedLimiter(Number(process.env.ILAB_RATE_PER_10MIN ?? 40), 10 * 60 * 1000);
const totalLimiter = new RateLimiter(Number(process.env.ILAB_RATE_TOTAL_PER_10MIN ?? 400), 10 * 60 * 1000);
// 読み上げは AI を呼ばないので、AI の回数制限とは別に数える（同時に動かす数は tts.ts で区切る）
const speechLimiter = new KeyedLimiter(200, 10 * 60 * 1000);

/** 読み上げ（/v1/speak、{ "text": "…" } → audio/wav）。文は記録に残さない。 */
async function handleSpeak(req: IncomingMessage, res: ServerResponse) {
  const body = (await readJsonBody(req, 4 * 1024)) as { text?: unknown };
  const text = cleanSpeech(body?.text);
  if (!text) throw new HttpError(400, "bad_text", "読み上げる文がありません");
  let wav: Buffer;
  try { wav = await synthesize(text); }
  catch (e) { if (e instanceof TtsError) throw new HttpError(503, e.code, e.message); throw e; }
  res.writeHead(200, { "content-type": "audio/wav", "content-length": wav.length, "cache-control": "no-store" });
  res.end(wav);
}

// 発明ライブラリ（IMPOSSIBLE LIBRARY）：公開データは proxy/library/ に保存する（git に入れない。PC の外へは出さない）
const LIBRARY_DIR = process.env.ILAB_LIBRARY_DIR ?? path.join(here, "..", "library");
// 本番（ILAB_ENV=production）：見本の人（共通のパスワード）では入れず、運営には確認コードを求め、送ったメールの画面は出さない（SERVICE_READINESS 13）
const PRODUCTION = process.env.ILAB_ENV === "production";
const libraryStore = new LibraryStore({ dir: LIBRARY_DIR, catalog, production: PRODUCTION });
// 部品表の品番の、Yahoo!ショッピングの今の価格（proxy/.env の YAHOO_CLIENT_ID）
// サーバーが読む表（品番・検索の言葉・現実モデル）は proxy/data だけ。Unity の Assets から npm run export-data で書き出す（SERVICE_READINESS 116）
const DATA_DIR = process.env.ILAB_DATA_DIR ?? path.join(here, "..", "data");
const prices = createPriceService({ clientId: process.env.YAHOO_CLIENT_ID, dataDir: DATA_DIR });
// 送ったメールの一覧と画面は、メールを外へ送らない開発とデモのときだけ（ILAB_DEV_MAIL=on。start_lab.cmd が付ける）
if (PRODUCTION && process.env.ILAB_DEV_MAIL === "on") console.warn("[library] 本番では ILAB_DEV_MAIL を使えないので、送ったメールの画面は出さない");
const DEV_MAIL = process.env.ILAB_DEV_MAIL === "on" && !PRODUCTION;
// 公開を受け取るときに、実験を .NET のワーカー（worker/ilab-core-worker.dll。dotnet build で作る）で計算し直して照合する。
// ワーカーが無ければ照合しない。止めるときは ILAB_RECOMPUTE=off（SERVICE_READINESS 46）
const REPO_ROOT = path.join(here, "..", "..");
const workerDll = process.env.ILAB_RECOMPUTE === "off" ? null : findWorkerDll(REPO_ROOT);
const library = createLibraryRoutes(libraryStore, { token: TOKEN, prices, devMail: DEV_MAIL, recompute: workerDll ? workerRecomputer({ resources: path.join(DATA_DIR, "resources"), dll: workerDll }) : null });
console.log(workerDll ? `[library] 公開の実験をサーバーで計算し直す：${path.relative(REPO_ROOT, workerDll)}` : "[library] ワーカーが無いので、公開の実験は計算し直さない");
// サイトの画面（http://127.0.0.1:8787/ を PC のブラウザで開く）。ログインが要る画面は、ログインの記録を確かめてから出す。
// 発明のページは、見つからなければ 404、取り下げなら 410。共有の札（OGP）のアドレスの元は ILAB_PUBLIC_URL（無ければ開いたアドレス）
const site = createSite(path.join(here, "..", "site"), path.join(here, "..", "node_modules", "three"), sessionReader(libraryStore), {
  inventionState: (id) => libraryStore.pubState(id),
  inventionMeta: (id) => libraryStore.pageMeta(id),
  sitemap: () => libraryStore.sitemap(),
  publicUrl: process.env.ILAB_PUBLIC_URL,
  devMail: DEV_MAIL,
});

const hasKey = Boolean(process.env.ANTHROPIC_API_KEY || process.env.ANTHROPIC_AUTH_TOKEN);
// 1回あたり120秒、SDK既定の再試行2回（429/5xx/接続エラー）
const client = hasKey ? new Anthropic({ timeout: 120_000, maxRetries: 2 }) : null;

// 拒否（refusal）時は推奨モデルへサーバー側で自動切替
const FALLBACK = { betas: ["server-side-fallback-2026-07-01"], fallbacks: "default" as const };

/**
 * Claude に頼む。onText を渡すと、答えを少しずつ受け取り、届いたところまでの文字列で呼ぶ（設計の部品を順に送るため。2026-12-07）。
 */
async function callClaude<T>(system: string, user: string, format: ReturnType<typeof betaZodOutputFormat>, onText?: (snapshot: string) => void) {
  if (!client) throw new HttpError(503, "no_api_key", "プロキシに APIキーが設定されていません");
  const started = Date.now();
  const params = {
    model: MODEL,
    max_tokens: 16000,
    ...FALLBACK,
    // システムプロンプト（カタログ込み）は起動中は固定なのでキャッシュする。
    // 1 時間ためる（2026-12-03）：利用者は設計 → 実験 → 改良の間に 5 分以上あくことが多く、5 分では切れて毎回書き込みになる。
    // 書き込みは 5 分の 1.6 倍（入力の 2 倍）だが、5〜60 分あいた依頼が読み込みの単価（入力の 0.05 倍）で済む
    system: [{ type: "text" as const, text: system, cache_control: { type: "ephemeral" as const, ttl: "1h" as const } }],
    output_config: { effort: EFFORT, format },
    messages: [{ role: "user" as const, content: user }],
  };
  let res;
  try {
    if (onText) {
      const stream = client.beta.messages.stream(params);
      stream.on("text", (_delta, snapshot) => onText(snapshot));
      res = await stream.finalMessage();
    } else res = await client.beta.messages.parse(params);
  }
  catch (e) {
    // 答えが出力の形に合わないこと（カタログに無いタグなど）がまれにある。1 回だけ頼み直す（2026-12-03 の評価で 10 件中 1 件）
    if (!(e instanceof Anthropic.AnthropicError) || !/Failed to parse structured output/.test(e.message)) throw e;
    console.warn("[claude] the answer did not match the output format; asking once more:", e.message.split("\n")[0].slice(0, 120));
    res = await client.beta.messages.parse(params);
  }
  const ms = Date.now() - started;
  const u = res.usage;
  // 書き込みは 5 分と 1 時間で単価が違う。内訳が無い応答は、頼んだ 1 時間の書き込みとして数える
  const created = u.cache_creation_input_tokens ?? 0;
  const write5m = u.cache_creation?.ephemeral_5m_input_tokens ?? 0;
  const write1h = u.cache_creation ? (u.cache_creation.ephemeral_1h_input_tokens ?? 0) : created;
  const usage: Usage = {
    input: u.input_tokens, output: u.output_tokens,
    cacheRead: u.cache_read_input_tokens ?? 0, cacheWrite: write5m, cacheWrite1h: write1h,
  };
  const costUsd = estimateCostUsd(usage);
  console.log(`[claude] model=${res.model} stop=${res.stop_reason} in=${usage.input} cacheR=${usage.cacheRead} cacheW5m=${write5m} cacheW1h=${write1h} out=${usage.output} $${costUsd.toFixed(4)} ${ms}ms`);
  if (res.stop_reason === "refusal") throw new HttpError(422, "refused", "AIがこの指示への回答を控えました。別の言い方で試してください");
  if (res.stop_reason === "max_tokens") throw new HttpError(502, "truncated", "AIの出力が途中で切れました");
  if (res.parsed_output == null) throw new HttpError(502, "unparsable", "AIの出力を読み取れませんでした");
  return { output: res.parsed_output as T, model: res.model, ms, usage: { ...usage, ms, costUsd } };
}

function readDna(b: Record<string, unknown>) {
  if (typeof b.dna !== "object" || b.dna === null || Array.isArray(b.dna)) throw new HttpError(400, "bad_dna", "dna がありません");
  const dnaJson = JSON.stringify(b.dna);
  if (dnaJson.length > 16_000) throw new HttpError(413, "dna_too_large", "dna が大きすぎます");
  return dnaJson;
}

async function handleDesign(body: unknown, onText?: (snapshot: string) => void) {
  const b = (body ?? {}) as Record<string, unknown>;
  const text = checkRequestText(b.request, catalog.limits.maxRequestLength);
  // 基本の部品の品番はすべて設計の指示文（キャッシュする）に入れてある。分野の部品の品番は、依頼に関係する分野の分だけをここで添える（2026-12-25）
  const models = requestModelsText(catalog, text);
  const r = await callClaude<DesignOutput>(
    DESIGN_SYSTEM, (models ? models + "\n\n" : "") + `設計してほしい道具：\n<request>\n${text}\n</request>`, betaZodOutputFormat(schemas.design), onText);
  const o = r.output;
  if (o.status !== "ok" || !o.design) {
    return { status: "unsupported", message: o.message || "この指示はこの版では設計できません", suggestions: o.suggestions.slice(0, 3), model: r.model, usage: r.usage };
  }
  const { dna, fixes } = toDna(o.design, catalog);
  // 実験計画は設計の答えに入れない（plansLater）。アプリは承認を待つ間に /v1/plan で頼む（設計の待ち時間を短くするため。2026-12-03）
  return {
    status: "ok", dna, designPoints: designPoints(o.design), plans: [], plansLater: true,
    fixes, message: o.message, model: r.model, usage: r.usage,
  };
}

async function handlePlan(body: unknown) {
  const b = (body ?? {}) as Record<string, unknown>;
  const dnaJson = readDna(b);
  const wish = b.wish == null ? "" : checkRequestText(b.wish, catalog.limits.maxRequestLength);
  const user = `発明DNA：\n<dna>\n${dnaJson}\n</dna>\n` + (wish ? `確かめたいこと：\n<wish>\n${wish}\n</wish>` : "確かめたいこと：指定なし");
  const r = await callClaude<PlanOutput>(PLAN_SYSTEM, user, betaZodOutputFormat(schemas.planOnly));
  const o = r.output;
  if (o.status !== "ok" || o.plans.length === 0) return { status: "unsupported", message: o.message || "この発明に合う実験を作れませんでした", model: r.model, usage: r.usage };
  // 指示文の決まりを点検する（106 番。2026-12-07）。直せるものは直し、測れない計画は外す。全部が外れたときだけ 1 回だけ頼み直す
  let usage = r.usage;
  const run = await planWithRules({ ok: true, plans: toPlans(o.plans, catalog), message: o.message }, async (note) => {
    console.warn("[plan] all plans broke the rules; asking once more");
    const again = await callClaude<PlanOutput>(PLAN_SYSTEM, user + note, betaZodOutputFormat(schemas.planOnly));
    usage = sumUsage(usage, again.usage);
    const ok = again.output.status === "ok";
    return { ok, plans: ok ? toPlans(again.output.plans, catalog) : [], message: again.output.message };
  }, b.dna, catalog, { wish: Boolean(wish) });
  const { fixes, dropped, retried } = run;
  if (fixes.length || dropped.length) console.log(`[plan] rules: ${fixes.length} fixed, ${dropped.length} dropped${retried ? ", retried once" : ""}`);
  if (run.plans.length === 0) return { status: "unsupported", message: "この発明に合う実験を作れませんでした", fixes, dropped, retried, model: r.model, usage };
  return { status: "ok", plans: run.plans, fixes, dropped, retried, message: run.message, model: r.model, usage };
}

/** 2 回分の料金の目安を足す（頼み直したとき）。 */
function sumUsage<U extends Record<string, number>>(a: U, b: U): U {
  const out = { ...a } as Record<string, number>;
  for (const [k, v] of Object.entries(b)) out[k] = (out[k] ?? 0) + v;
  return out as U;
}

async function handleRevise(body: unknown) {
  const b = (body ?? {}) as Record<string, unknown>;
  const text = checkRequestText(b.instruction, catalog.limits.maxRequestLength);
  const dnaJson = readDna(b);
  const exp = pickExperiment(b.lastResult, METRIC_KEYS, SCENARIO_IDS);
  // 今の部品の種類の品番だけを添える（品番を取り替える改良のため。2026-12-07、SERVICE_READINESS 107）
  const types = Array.isArray((b.dna as { parts?: unknown }).parts) ? ((b.dna as { parts: { type?: unknown }[] }).parts).map((p) => String(p?.type ?? "")) : [];
  const models = modelsTextFor(catalog, types);
  const user = `現在の発明DNA：\n<dna>\n${dnaJson}\n</dna>\n` +
    (exp ? `直近の実験結果：\n<experiment>\n${JSON.stringify(exp)}\n</experiment>\n` : "直近の実験結果：なし\n") +
    (models ? models + "\n" : "") +
    `改良の指示：\n<instruction>\n${text}\n</instruction>`;
  const r = await callClaude<ReviseOutput>(REVISE_SYSTEM, user, betaZodOutputFormat(schemas.revise));
  const o = r.output;
  if (o.status !== "ok" || o.operations.length === 0) return { status: "unsupported", message: o.summary || "この指示では改良案を作れませんでした", model: r.model, usage: r.usage };
  return { status: "ok", proposal: toProposal(o, catalog), model: r.model, usage: r.usage };
}

function send(res: ServerResponse, status: number, obj: unknown) {
  const body = JSON.stringify(obj);
  res.writeHead(status, { "content-type": "application/json; charset=utf-8", "cache-control": "no-store" });
  res.end(body);
}

/**
 * 設計を、届いた部品から順に送る（POST /v1/design/stream、2026-12-07。SERVICE_READINESS 105）。答えは 1 行 1 件の JSON（NDJSON）：
 * {"event":"head","name","mount"} → {"event":"part","index","part"} を部品ごとに → 最後に {"event":"done", ...（/v1/design と同じ答え）}。
 * 失敗したときは最後に {"event":"error","status","code","message"}（送り始めた後は HTTP の状態を変えられないため）。
 * 部品は形を見せるためだけのもので、アプリは done の設計（検証を通したもの）で置き換える。
 */
async function handleDesignStream(req: IncomingMessage, res: ServerResponse) {
  const body = await readJsonBody(req, 32 * 1024);
  res.writeHead(200, { "Content-Type": "application/x-ndjson; charset=utf-8", "Cache-Control": "no-cache", "X-Accel-Buffering": "no" });
  let sent = 0, head = false;
  const modelShape = (type: string, id: string) => catalog.partModels?.find((m) => m.id === id && m.type === type)?.shape ?? null;
  const onText = (snapshot: string) => {
    const scan = scanJson(snapshot, ["design", "parts"], [["design", "name"], ["design", "mount"]]);
    if (!head && scan.scalars["design.mount"] != null) {
      head = true;
      res.write(line({ event: "head", name: scan.scalars["design.name"] ?? "", mount: scan.scalars["design.mount"] }));
    }
    for (; sent < scan.items.length && sent < catalog.limits.maxParts; sent++) {
      const part = previewPart(scan.items[sent], sent, { sanitizeId, modelShape });
      if (part) res.write(line({ event: "part", index: sent, part }));
    }
  };
  try {
    const result = await handleDesign(body, onText);
    res.end(line({ event: "done", ...(result as Record<string, unknown>) }));
    console.log(`[design-stream] ${sent} parts streamed before the full design`);
  } catch (e) {
    const [status, code, message] = toHttpError(e);
    res.end(line({ event: "error", status, code, message }));
  }
}

const ROUTES: Record<string, (body: unknown) => Promise<unknown>> = {
  "/v1/design": handleDesign,
  "/v1/plan": handlePlan,
  "/v1/revise": handleRevise,
};

async function route(req: IncomingMessage, res: ServerResponse) {
  const url = new URL(req.url ?? "/", "http://localhost");
  // この PC の中からの要求は、宛先名がこの PC の名前のときだけ（ほかの名前を向けて外のサイトから読む手口を防ぐ）
  if (!hostAllowed(req)) throw new HttpError(421, "bad_host", "この宛先名では受け付けません");
  if (req.method === "GET" && url.pathname === "/health") {
    return send(res, 200, { ok: true, model: MODEL, effort: EFFORT, apiKey: hasKey, schemaVersion: catalog.schemaVersion ?? 1, behaviors: catalog.behaviors.length, protocol: PROTOCOL_VERSION, minAppProtocol: MIN_APP_PROTOCOL });
  }
  // アプリから来た要求は、通信の取り決めの版を確かめる（古いアプリには更新を促す。SERVICE_READINESS 17）
  res.setHeader(PROTOCOL_HEADER, String(PROTOCOL_VERSION));
  checkAppProtocol(req, url.pathname);
  // 発明ライブラリの入口（AI を呼ばないので、AI の回数制限とは別に数える）
  if (await library(req, res, url)) return;
  if (site(req, res, url)) return;
  const handler = ROUTES[url.pathname];
  const isStt = url.pathname === "/v1/transcribe", isSpeak = url.pathname === "/v1/speak", isStream = url.pathname === "/v1/design/stream";
  if (req.method !== "POST" || (!handler && !isStt && !isSpeak && !isStream)) throw new HttpError(404, "not_found", "not found");
  if (TOKEN && req.headers["x-ilab-token"] !== TOKEN) throw new HttpError(401, "unauthorized", "認証に失敗しました");
  if (isSpeak) {
    if (!speechLimiter.take(clientIp(req))) throw new HttpError(429, "rate_limited", "読み上げが多すぎます。少し待ってから試してください");
    return handleSpeak(req, res);
  }
  if (!limiter.take(clientIp(req))) throw new HttpError(429, "rate_limited", "リクエストが多すぎます。少し待ってから試してください");
  if (!totalLimiter.take()) throw new HttpError(429, "rate_limited", "AI が混み合っています。少し待ってから試してください");
  if (isStt) return send(res, 200, await handleTranscribe(req));
  if (isStream) return handleDesignStream(req, res);
  const body = await readJsonBody(req, 32 * 1024);
  send(res, 200, await handler(body));
}

const server = createServer((req, res) => {
  const started = Date.now();
  route(req, res)
    .catch((e: unknown) => {
      const [status, code, message] = toHttpError(e);
      send(res, status, { status: "error", code, message });
    })
    .finally(() => console.log(`${req.method} ${req.url} -> ${res.statusCode} ${Date.now() - started}ms`));
});

function toHttpError(e: unknown): [number, string, string] {
  if (e instanceof HttpError) return [e.status, e.code, e.message];
  if (e instanceof Anthropic.AuthenticationError) return [502, "upstream_auth", "プロキシのAPIキーが無効です"];
  if (e instanceof Anthropic.RateLimitError) return [429, "upstream_rate_limited", "AIサービスが混み合っています"];
  if (e instanceof Anthropic.BadRequestError) {
    console.error("[claude] bad request:", e.message);
    // API の利用残高の不足は「AIが使えない」扱い（アプリはオフラインのサンプル設計に切り替える）
    if (/credit balance/i.test(e.message)) return [503, "upstream_billing", "AIサービスの利用残高が不足しています"];
    return [502, "upstream_bad_request", "AIへのリクエストが不正でした"];
  }
  if (e instanceof Anthropic.APIConnectionTimeoutError) return [504, "upstream_timeout", "AIの応答がタイムアウトしました"];
  if (e instanceof Anthropic.APIConnectionError) return [504, "upstream_unreachable", "AIサービスに接続できません"];
  if (e instanceof Anthropic.APIError) { console.error("[claude] api error:", e.status, e.message); return [502, "upstream_error", "AIサービスでエラーが発生しました"]; }
  console.error("[proxy] unexpected:", e);
  return [500, "internal", "プロキシ内部エラー"];
}

server.listen(PORT, HOST, () => {
  console.log(`IMPOSSIBLE LAB proxy listening on http://${HOST}:${PORT} model=${MODEL} effort=${EFFORT} apiKey=${hasKey ? "set" : "MISSING"}`);
  if (!hasKey) console.log("  proxy/.env に ANTHROPIC_API_KEY=... を書いてから再起動してください");
  console.log(`  部品表の今の価格（Yahoo!ショッピング）：${prices.enabled ? "使える" : "proxy/.env に YAHOO_CLIENT_ID が無いため使えません"}`);
  console.log(`  送ったメールの画面（/mail）：${DEV_MAIL ? "出す（開発用。外から使えるサーバーでは ILAB_DEV_MAIL を外す）" : "出さない（ILAB_DEV_MAIL=on のときだけ）"}`);
  startStt();
  keepAdbReverse();
});
