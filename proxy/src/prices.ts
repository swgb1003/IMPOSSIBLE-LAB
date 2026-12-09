// 部品の品番の、Yahoo!ショッピングでの今の価格（2026-12-01）。サイトの部品表で「今の価格を見る」を押したときに、その場で引く。
// Yahoo!デベロッパーネットワークの決まり（docs/PUBLISH_LIBRARY.md 13章）に合わせる：
//  ・商品検索（v3）の利用約款 第10条：受け取った情報は保持しない。結果はためずに、押されるたびに引く
//    （同じ品番が同時に押されたときだけ 1 回にまとめる）。品番データ（推定価格）にも残さない。
//  ・第4条：Yahoo!ショッピングで買えるようにする目的に限る。商品ページへのリンクと一緒に出す。
//  ・1 秒に 1 回まで、1 つの Client ID につき 1 日 5 万回まで。押した順に並べて間を 1.1 秒あけ、待ちが多いときは断る。
//    1 日に Yahoo へ問い合わせる回数を数えて上限の手前で止め、1 人が押せる回数も区切る（1 人が使い切って全員が使えなくなるのを防ぐ）。
//    Yahoo が答えないときは時間を区切ってやめる（待ち行列の全員が止まらないように）。2026-12-03
//  ・画面には決まった HTML のクレジット（Webサービス by Yahoo! JAPAN）を出す（site/invention.js）。
// つなぎ方：Yahoo!デベロッパーネットワークでアプリケーションを登録し、Client ID を proxy/.env の YAHOO_CLIENT_ID に書く。
// Client ID は URL ごとログに出さない。
import { existsSync, readFileSync } from "node:fs";
import path from "node:path";
import { HttpError } from "./http-util.ts";

export const YAHOO_ENDPOINT = "https://shopping.yahooapis.jp/ShoppingWebService/V3/itemSearch";
/** Yahoo の制限（1 秒に 1 回）に余裕を見た間隔。 */
export const MIN_INTERVAL_MS = 1100;
/** 順番を待たせておく数の上限。これより多く押されたら、混み合っていると返す。 */
export const MAX_WAITING = 10;
/** 1 日（日本時間）に Yahoo へ問い合わせる回数の上限。Yahoo の上限 5 万回に余裕を見た値。 */
export const DAILY_LIMIT = 40000;
/** 1 人が 10 分に調べられる回数。 */
export const PER_USER_LIMIT = 30;
export const PER_USER_WINDOW_MS = 10 * 60 * 1000;
/** Yahoo の答えを待つ時間の上限。 */
export const FETCH_TIMEOUT_MS = 8000;
/** 見せる商品の数と、その中から選ぶ検索の件数。今の推定価格の 1/BAND〜BAND 倍の商品だけを見せる（付属品・まとめ売りを除く）。 */
const SHOW = 3, HITS = 30, BAND = 4;

export interface PriceItem { name: string; priceJpy: number; shop: string; url: string }
export interface PriceResult {
  /** 品番の名前（サイトの部品表の「品番」）と、検索に使った言葉。 */
  label: string;
  query: string;
  /** アプリの推定価格（比べる目安）。 */
  estimateJpy: number;
  /** Yahoo!ショッピングから取った時刻（ISO）。 */
  fetchedAt: string;
  items: PriceItem[];
  /** Yahoo!ショッピングでこの言葉を検索したページ。 */
  searchUrl: string;
}

export interface PriceOptions {
  /** Yahoo!デベロッパーネットワークの Client ID（アプリケーション ID）。 */
  clientId?: string;
  /** サーバーの表のフォルダー（proxy/data。resources/ImpossibleLabCatalog/part_models.json と part_price_queries.json を読む。
   *  tools/export-data.ts が Unity の Assets と ArtSource から書き出す。SERVICE_READINESS 116）。 */
  dataDir: string;
  fetchImpl?: typeof fetch;
  now?: () => number;
  sleep?: (ms: number) => Promise<void>;
  /** 上限の値（テスト用。既定は DAILY_LIMIT・PER_USER_LIMIT・FETCH_TIMEOUT_MS）。 */
  dailyLimit?: number;
  perUserLimit?: number;
  fetchTimeoutMs?: number;
}

export interface PriceService {
  enabled: boolean;
  /** who：押した人を見分ける文字（ログインした人ごとの回数を数える）。 */
  lookup(label: string, who?: string): Promise<PriceResult>;
}

/** 品番の名前の（ ）を外して検索の言葉にする（例：ゴム車輪（直径 10 cm） → ゴム車輪 直径 10 cm）。 */
export function queryFromLabel(label: string): string {
  return label.replace(/[（(]/g, " ").replace(/[）)]/g, " ").replace(/\s+/g, " ").trim();
}

/** 検索の言葉から、- で始まる除く語（例：-充電器）を外す。画面と検索のリンクにはこちらを出す。 */
export function shownQuery(query: string): string {
  return query.split(/\s+/).filter((w) => w && !w.startsWith("-")).join(" ");
}

export function createPriceService(opts: PriceOptions): PriceService {
  const id = opts.clientId?.trim() ?? "";
  const doFetch = opts.fetchImpl ?? fetch;
  const now = opts.now ?? Date.now;
  const sleep = opts.sleep ?? ((ms: number) => new Promise<void>((r) => setTimeout(r, ms)));
  const dailyLimit = opts.dailyLimit ?? DAILY_LIMIT, perUserLimit = opts.perUserLimit ?? PER_USER_LIMIT, fetchTimeoutMs = opts.fetchTimeoutMs ?? FETCH_TIMEOUT_MS;
  const modelsPath = path.join(opts.dataDir, "resources", "ImpossibleLabCatalog", "part_models.json");
  const queriesPath = path.join(opts.dataDir, "part_price_queries.json");
  let byLabel: Map<string, { id: string; estimate: number }> | null = null;
  let queries: Record<string, string> = {};
  const load = () => {
    if (byLabel) return byLabel;
    const models: { id: string; labelJa: string; priceJpy: number; estimateJpy?: number }[] = JSON.parse(readFileSync(modelsPath, "utf8")).models;
    byLabel = new Map(models.map((m) => [m.labelJa, { id: m.id, estimate: m.estimateJpy ?? m.priceJpy }]));
    queries = existsSync(queriesPath) ? JSON.parse(readFileSync(queriesPath, "utf8")).queries ?? {} : {};
    return byLabel;
  };
  // 引いている最中の品番（終わったら消す。結果はためない）
  const pending = new Map<string, Promise<PriceResult>>();
  let queue: Promise<unknown> = Promise.resolve();
  let last = 0, waiting = 0;
  const busy = () => new HttpError(503, "shop_busy", "Yahoo!ショッピングが混み合っています。時間をおいて試してください");
  // 1 日の問い合わせの回数（日本時間の日付ごと）と、人ごとの押した時刻
  let day = "", dayCount = 0;
  const perUser = new Map<string, number[]>();
  const today = () => new Date(now() + 9 * 3600 * 1000).toISOString().slice(0, 10);
  /** 人ごとの回数を数える。上限なら false。古い記録は捨てる。 */
  const takeUser = (who: string): boolean => {
    const t = now();
    for (const [k, v] of perUser) { const kept = v.filter((x) => t - x < PER_USER_WINDOW_MS); if (kept.length) perUser.set(k, kept); else perUser.delete(k); }
    const list = perUser.get(who) ?? [];
    if (list.length >= perUserLimit) return false;
    list.push(t);
    perUser.set(who, list);
    return true;
  };

  async function call(keyword: string, estimate: number): Promise<PriceItem[]> {
    const q = new URLSearchParams({
      appid: id, query: keyword, results: String(HITS), in_stock: "true", condition: "new", sort: "-score",
      price_from: String(Math.ceil(estimate / BAND)), price_to: String(Math.floor(estimate * BAND)),
    });
    const wait = last + MIN_INTERVAL_MS - now();
    if (wait > 0) await sleep(wait);
    // 1 日の上限（待っている間に日付が変わることがあるので、問い合わせる直前に数える）
    if (day !== today()) { day = today(); dayCount = 0; }
    if (dayCount >= dailyLimit) throw new HttpError(503, "shop_daily_limit", "今日は今の価格を調べられる回数を使い切りました。明日また試してください");
    dayCount++;
    last = now();
    let r: Response, text: string;
    try {
      // 答えを待つ時間を区切る（本文を読み終えるまで）
      const signal = AbortSignal.timeout(fetchTimeoutMs);
      r = await doFetch(`${YAHOO_ENDPOINT}?${q}`, { headers: { accept: "application/json" }, signal });
      text = await r.text();
    } catch (e) {
      if ((e as Error)?.name === "TimeoutError" || (e as Error)?.name === "AbortError")
        throw new HttpError(504, "shop_timeout", "Yahoo!ショッピングから答えが来ません。時間をおいて試してください");
      throw new HttpError(502, "shop_unreachable", "Yahoo!ショッピングにつながりません。時間をおいて試してください");
    }
    let body: any = null;
    try { body = JSON.parse(text); } catch { /* 下で扱う */ }
    // 短い時間に引きすぎると 429 か 500 になる（しばらく待てば戻る）
    if (r.status === 429 || r.status >= 500) throw busy();
    if (!r.ok) {
      const msg = String(body?.Error?.Message ?? "応答なし").split(id).join("…").slice(0, 80);
      const why = r.status === 401 || r.status === 403 ? "Client ID と、1 日 5 万回の上限を超えていないかを確かめてください" : "時間をおいて試してください";
      throw new HttpError(502, "shop_error", `価格を取れませんでした（${r.status}：${msg}）。${why}`);
    }
    const hits: any[] = Array.isArray(body?.hits) ? body.hits : [];
    return hits.map((x) => ({
      name: String(x?.name ?? "").slice(0, 120), priceJpy: Number(x?.price), shop: String(x?.seller?.name ?? "").slice(0, 60), url: String(x?.url ?? ""),
    })).filter((x) => Number.isFinite(x.priceJpy) && x.priceJpy > 0 && /^https:\/\/([a-z0-9-]+\.)*yahoo\.co\.jp\//.test(x.url));
  }

  async function lookup(label: string, who = ""): Promise<PriceResult> {
    if (!id) throw new HttpError(503, "prices_off", "今の価格は、運営が Yahoo!デベロッパーネットワークの Client ID を設定すると見られます");
    const m = load().get(label);
    if (!m) throw new HttpError(404, "no_model", "この品番は価格を調べられません");
    if (who && !takeUser(who)) throw new HttpError(429, "rate_limited", "今の価格を調べる回数が多すぎます。少し待ってから試してください");
    const same = pending.get(m.id);
    if (same) return same;
    if (waiting >= MAX_WAITING) throw busy();
    // Yahoo へは除く語（-充電器 など）ごと送り、画面と検索のリンクには除く語を外した言葉を出す
    const query = queries[m.id] ?? queryFromLabel(label);
    const shown = shownQuery(query);
    waiting++;
    // 押した順に 1 つずつ
    const run = queue.then(async (): Promise<PriceResult> => {
      const items = (await call(query, m.estimate)).filter((x) => x.priceJpy >= m.estimate / BAND && x.priceJpy <= m.estimate * BAND).slice(0, SHOW);
      return {
        label, query: shown, estimateJpy: m.estimate, fetchedAt: new Date(now()).toISOString(), items,
        searchUrl: `https://shopping.yahoo.co.jp/search?p=${encodeURIComponent(shown)}`,
      };
    }).finally(() => { waiting--; pending.delete(m.id); });
    pending.set(m.id, run);
    queue = run.catch(() => undefined);
    return run;
  }

  return { enabled: Boolean(id), lookup };
}
