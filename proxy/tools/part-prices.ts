// 品番の推定価格を、楽天市場の販売価格の中央値に置き換えるためのデータを集める（2026-11-30。楽天のアプリ登録待ち）。
// 実行：npm run part-prices（proxy/.env の RAKUTEN_APP_ID と RAKUTEN_ACCESS_KEY を使う。環境変数でもよい）
//   --only bat-9v,mot-dc130  その品番だけ集め直す（ほかの品番の値は残す）
//   --limit 10               先頭の 10 品番だけ（試すとき）
//   --report <file>          品番ごとの上位の商品名と値段を書き出す（確かめる用。商品名はデータに残さない）
// 入力：ArtSource/data/part_price_queries.json（品番ごとの検索語）と part_models.json（今の推定価格）
// 出力：ArtSource/data/part_prices.json（品番ごとの中央値・使った件数・範囲・検索語・取得日）。part_models.py が読み、品番の値段にする。
// 決まり：検索の上位 30 件から、今の推定価格の 1/4〜4 倍に入る商品だけを使う（付属品や、まとめ売りを除く）。
//   5 件以上あれば中央値を取る。足りなければその品番は今の推定価格のまま。楽天の制限に合わせて 1 秒に 1 回だけ呼ぶ。
// 鍵は URL ごとログに出さない。
import { existsSync, readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "..", "..");
const QUERIES = path.join(root, "ArtSource", "data", "part_price_queries.json");
const MODELS = path.join(root, "Assets", "_ImpossibleLab", "Data", "Catalog", "Resources", "ImpossibleLabCatalog", "part_models.json");
const OUT = path.join(root, "ArtSource", "data", "part_prices.json");
const ENDPOINTS = [
  "https://openapi.rakuten.co.jp/ichibams/api/IchibaItem/Search/20260701",
  "https://openapi.rakuten.co.jp/ichibams/api/IchibaItem/Search/20220601",
];
const HITS = 30, MIN_ITEMS = 5, BAND = 4, WAIT_MS = 1100;

const arg = (name: string) => { const i = process.argv.indexOf(name); return i > 0 ? process.argv[i + 1] : undefined; };
const APP = process.env.RAKUTEN_APP_ID?.trim(), KEY = process.env.RAKUTEN_ACCESS_KEY?.trim();
if (!APP || !KEY) {
  console.error("RAKUTEN_APP_ID と RAKUTEN_ACCESS_KEY がありません（proxy/.env に書くか、環境変数で渡してください）");
  process.exit(2);
}

type Item = { name: string; price: number };
type Entry = { priceJpy: number; n: number; low: number; high: number; query: string; fetchedAt: string };
type Out = { source: string; rule: string; endpoint: string; prices: Record<string, Entry>; skipped: Record<string, string> };

const queries: Record<string, string> = JSON.parse(readFileSync(QUERIES, "utf8")).queries;
const models: { id: string; priceJpy: number }[] = JSON.parse(readFileSync(MODELS, "utf8")).models;
const prev: Out | null = existsSync(OUT) ? JSON.parse(readFileSync(OUT, "utf8")) : null;
// 今の推定価格は、前に楽天の値で置き換えた品番でも、置き換える前の値（estimateJpy）を使う
const estimates: Record<string, number> = Object.fromEntries(models.map((m) => [m.id, (m as { estimateJpy?: number }).estimateJpy ?? m.priceJpy]));

const only = arg("--only")?.split(",").map((s) => s.trim()).filter(Boolean);
const limit = Number(arg("--limit") ?? 0);
let ids = models.map((m) => m.id).filter((id) => queries[id]);
if (only) ids = ids.filter((id) => only.includes(id));
if (limit > 0) ids = ids.slice(0, limit);

const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));
let endpoint = prev?.endpoint && ENDPOINTS.includes(prev.endpoint) ? prev.endpoint : ENDPOINTS[0];

class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) { super(message); this.status = status; }
}

async function search(keyword: string): Promise<Item[]> {
  const q = new URLSearchParams({
    applicationId: APP!, accessKey: KEY!, format: "json", formatVersion: "2", keyword, hits: String(HITS),
    sort: "standard", availability: "1", NGKeyword: "中古 ジャンク",
  });
  for (let tries = 0; tries < 3; tries++) {
    const r = await fetch(`${endpoint}?${q}`, { headers: { accept: "application/json" } });
    const text = await r.text();
    let body: any = null;
    try { body = JSON.parse(text); } catch { /* 下で扱う */ }
    if (r.status === 404 && endpoint === ENDPOINTS[0]) { endpoint = ENDPOINTS[1]; continue; }
    if (r.status === 429) { await sleep(3000); continue; }
    // エラーの形は2通りある（{ error, error_description } と { errors: { errorCode, errorMessage } }）
    const err = body?.errors?.errorMessage ?? body?.error_description ?? body?.error;
    if (!r.ok || err) throw new ApiError(r.status, String(err ?? text.slice(0, 200)));
    const items: any[] = body?.Items ?? [];
    return items.map((x) => x?.Item ?? x).map((x) => ({ name: String(x?.itemName ?? ""), price: Number(x?.itemPrice) }))
      .filter((x) => Number.isFinite(x.price) && x.price > 0);
  }
  throw new ApiError(0, "楽天の API が答えません");
}

function median(v: number[]) {
  const s = [...v].sort((a, b) => a - b), n = s.length;
  return n % 2 ? s[(n - 1) / 2] : (s[n / 2 - 1] + s[n / 2]) / 2;
}

const today = new Date().toISOString().slice(0, 10);
const out: Out = {
  source: "楽天市場 商品検索 API（楽天ウェブサービス）",
  rule: `上位 ${HITS} 件のうち、推定価格の 1/${BAND}〜${BAND} 倍に入る商品が ${MIN_ITEMS} 件以上あれば、その販売価格（税込）の中央値`,
  endpoint,
  prices: only || limit ? { ...(prev?.prices ?? {}) } : {},
  skipped: only || limit ? { ...(prev?.skipped ?? {}) } : {},
};
const report: string[] = [];
let done = 0, fatal = false;
for (const id of ids) {
  const est = estimates[id], query = queries[id];
  let items: Item[];
  try { items = await search(query); }
  catch (e) {
    const x = e as ApiError;
    if (x.status === 400 || x.status === 401 || x.status === 403 || x.status === 503) {
      console.error(`楽天の API に入れません（${x.status}：${x.message}）。アプリ ID・アクセスキー・登録した IP アドレスを確かめてください。`);
      fatal = true;
      break;
    }
    out.skipped[id] = `検索できない（${x.message}）`; delete out.prices[id];
    await sleep(WAIT_MS); continue;
  }
  const ok = items.filter((x) => x.price >= est / BAND && x.price <= est * BAND);
  report.push(`## ${id}（${query}）推定 ${est} 円 → 範囲内 ${ok.length}/${items.length} 件`, ...items.slice(0, 8).map((x) => `${ok.includes(x) ? "○" : "×"} ${x.price} 円  ${x.name.slice(0, 60)}`), "");
  if (ok.length >= MIN_ITEMS) {
    const prices = ok.map((x) => x.price);
    out.prices[id] = { priceJpy: Math.round(median(prices)), n: ok.length, low: Math.min(...prices), high: Math.max(...prices), query, fetchedAt: today };
    delete out.skipped[id];
  } else {
    out.skipped[id] = `推定価格の 1/${BAND}〜${BAND} 倍の商品が ${ok.length} 件（${items.length} 件中）`;
    delete out.prices[id];
  }
  done++;
  if (done % 20 === 0) console.log(`${done}/${ids.length}`);
  await sleep(WAIT_MS);
}
out.endpoint = endpoint;
// Windows では fetch のあとに process.exit で抜けると落ちるので、終わりの値だけ決めて最後まで進む
const rep = arg("--report");
if (fatal) process.exitCode = 1;
else {
  writeFileSync(OUT, JSON.stringify(out, null, 1) + "\n", "utf8");
  if (rep) writeFileSync(rep, report.join("\n"), "utf8");
}
if (!fatal) console.log(`品番 ${ids.length} 件を検索：中央値を取れた ${Object.keys(out.prices).length} 件・取れなかった ${Object.keys(out.skipped).length} 件 → ${path.relative(root, OUT)}`);
