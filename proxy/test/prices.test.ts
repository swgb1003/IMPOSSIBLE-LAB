// 部品表の Yahoo!ショッピングの価格（prices.ts）のテスト。Yahoo にはつながず、応答を作って確かめる。 npm test
import { test } from "node:test";
import assert from "node:assert/strict";
import path from "node:path";
import { readFileSync } from "node:fs";
import { createPriceService, queryFromLabel, shownQuery, YAHOO_ENDPOINT, MIN_INTERVAL_MS, MAX_WAITING, DAILY_LIMIT, PER_USER_WINDOW_MS, FETCH_TIMEOUT_MS } from "../src/prices.ts";
import { HttpError } from "../src/http-util.ts";

const root = path.resolve(import.meta.dirname, "..", "..");
const dataDir = path.join(root, "proxy", "data");
const queryFile: Record<string, string> = JSON.parse(readFileSync(path.join(dataDir, "part_price_queries.json"), "utf8")).queries;
const hit = (name: string, price: number, url = "https://store.shopping.yahoo.co.jp/shop/x.html") => ({ name, price, url, seller: { name: "テスト店" } });

function fake(responses: { status: number; body: unknown }[]) {
  const calls: string[] = [];
  const fetchImpl = (async (url: string) => {
    calls.push(String(url));
    const r = responses[Math.min(calls.length - 1, responses.length - 1)];
    return new Response(JSON.stringify(r.body), { status: r.status, headers: { "content-type": "application/json" } });
  }) as unknown as typeof fetch;
  return { calls, fetchImpl };
}

function clock() {
  let t = 1_000_000;
  const waits: number[] = [];
  return { now: () => t, sleep: async (ms: number) => { waits.push(ms); t += ms; }, waits };
}

test("Client ID が無ければ 503、知らない品番は 404", async () => {
  const off = createPriceService({ dataDir });
  assert.equal(off.enabled, false);
  await assert.rejects(off.lookup("9V 角形電池"), (e: HttpError) => e.status === 503);
  const { fetchImpl } = fake([{ status: 200, body: { hits: [] } }]);
  const on = createPriceService({ dataDir, clientId: "cid", fetchImpl });
  await assert.rejects(on.lookup("ない品番"), (e: HttpError) => e.status === 404);
});

test("推定価格の 1/4〜4 倍の商品だけを 3 件まで、Yahoo!ショッピングの商品ページへのリンクと取得日時つきで返す", async () => {
  const c = clock();
  const { calls, fetchImpl } = fake([{ status: 200, body: { hits: [
    hit("安すぎる付属品", 50), hit("9V 電池 1 本", 380), hit("9V 電池 2 本", 700), hit("まとめ売り 20 本", 6000),
    hit("別のサイト", 400, "https://example.com/x"), hit("にせのサイト", 400, "https://yahoo.co.jp.example.com/x"),
    hit("9V 電池 アルカリ", 420, "https://paypaymall.yahoo.co.jp/store/a/item/b/"), hit("9V 電池 充電式", 1500),
  ] } }]);
  const s = createPriceService({ dataDir, clientId: "cid", fetchImpl, now: c.now, sleep: c.sleep });
  const r = await s.lookup("9V 角形電池");
  assert.equal(r.estimateJpy, 400);
  assert.deepEqual(r.items.map((x) => x.priceJpy), [380, 700, 420]);
  assert.equal(r.items[0].shop, "テスト店");
  assert.equal(r.fetchedAt, new Date(c.now()).toISOString());
  assert.equal(r.searchUrl, `https://shopping.yahoo.co.jp/search?p=${encodeURIComponent(r.query)}`);
  // 検索の言葉は part_price_queries.json の値（除く語ごと送る）。画面とリンクには除く語を出さない
  // Client ID はクエリで送り、価格の幅も Yahoo 側で絞る
  const u = new URL(calls[0]);
  assert.equal(u.origin + u.pathname, YAHOO_ENDPOINT);
  assert.equal(u.searchParams.get("appid"), "cid");
  assert.equal(u.searchParams.get("query"), queryFile["bat-9v"]);
  assert.match(queryFile["bat-9v"], / -/);
  assert.equal(r.query, shownQuery(queryFile["bat-9v"]));
  assert.ok(!r.query.includes("-") && !decodeURIComponent(r.searchUrl).includes(" -"));
  assert.equal(u.searchParams.get("price_from"), "100");
  assert.equal(u.searchParams.get("price_to"), "1600");
  assert.equal(u.searchParams.get("in_stock"), "true");
});

test("結果はためずに押されるたびに引き、1.1 秒あける。同時に押された同じ品番は 1 回にまとめる", async () => {
  const c = clock();
  const { calls, fetchImpl } = fake([{ status: 200, body: { hits: [hit("x", 400), hit("y", 1200)] } }]);
  const s = createPriceService({ dataDir, clientId: "cid", fetchImpl, now: c.now, sleep: c.sleep });
  await s.lookup("9V 角形電池");
  await s.lookup("9V 角形電池");
  assert.equal(calls.length, 2);
  assert.ok(c.waits.some((w) => w >= MIN_INTERVAL_MS - 1), `waits=${c.waits}`);
  const [a, b] = await Promise.all([s.lookup("9V 角形電池"), s.lookup("9V 角形電池")]);
  assert.equal(calls.length, 3);
  assert.equal(a, b);
  // 検索の言葉の無い品番は、名前の（ ）を外して使う
  await s.lookup("フロアモップ（幅 30 cm）");
  assert.equal(new URL(calls[3]).searchParams.get("query"), queryFromLabel("フロアモップ（幅 30 cm）"));
  assert.equal(shownQuery("9V 角形 -充電器  -チェッカー"), "9V 角形");
});

test("403 は Client ID と上限を確かめる案内（Client ID は出さない）。429・500 と待ちすぎは混み合いとして断る", async () => {
  const c = clock();
  const ng = fake([{ status: 403, body: { Error: { Message: "Your Request was Forbidden (cid)" } } }]);
  const s = createPriceService({ dataDir, clientId: "cid", fetchImpl: ng.fetchImpl, now: c.now, sleep: c.sleep });
  await assert.rejects(s.lookup("9V 角形電池"), (e: HttpError) => e.status === 502 && /403/.test(e.message) && /Client ID/.test(e.message) && !/cid/.test(e.message));
  for (const status of [429, 500]) {
    const f = fake([{ status, body: {} }]);
    const s2 = createPriceService({ dataDir, clientId: "cid", fetchImpl: f.fetchImpl, now: c.now, sleep: c.sleep });
    await assert.rejects(s2.lookup("9V 角形電池"), (e: HttpError) => e.status === 503 && e.code === "shop_busy");
  }
  // 待ちが MAX_WAITING を超えたら断る（止めたままの応答で順番を詰まらせる）
  let release!: () => void;
  const gate = new Promise<void>((r) => { release = r; });
  const slow = (async () => { await gate; return new Response(JSON.stringify({ hits: [] }), { status: 200 }); }) as unknown as typeof fetch;
  const s3 = createPriceService({ dataDir, clientId: "cid", fetchImpl: slow, now: c.now, sleep: c.sleep });
  const labels = ["9V 角形電池", "回転式スプリンクラー（3 本腕）"];
  const models: string[] = JSON.parse((await import("node:fs")).readFileSync(path.join(dataDir, "resources", "ImpossibleLabCatalog", "part_models.json"), "utf8")).models.map((m: { labelJa: string }) => m.labelJa);
  for (const l of models) { if (labels.length > MAX_WAITING) break; if (!labels.includes(l)) labels.push(l); }
  const runs = labels.slice(0, MAX_WAITING).map((l) => s3.lookup(l));
  await assert.rejects(s3.lookup(labels[MAX_WAITING]), (e: HttpError) => e.status === 503);
  release();
  await Promise.all(runs);
});

test("1 人が 10 分に調べられる回数を区切る（ほかの人は使える）。時間がたてばまた使える", async () => {
  const c = clock();
  const { calls, fetchImpl } = fake([{ status: 200, body: { hits: [hit("x", 400)] } }]);
  const s = createPriceService({ dataDir, clientId: "cid", fetchImpl, now: c.now, sleep: c.sleep, perUserLimit: 3 });
  for (let i = 0; i < 3; i++) await s.lookup("9V 角形電池", "account:a");
  await assert.rejects(s.lookup("9V 角形電池", "account:a"), (e: HttpError) => e.status === 429 && e.code === "rate_limited");
  assert.equal(calls.length, 3, "断った分は Yahoo に問い合わせない");
  await s.lookup("9V 角形電池", "account:b");
  c.sleep(PER_USER_WINDOW_MS);
  await s.lookup("9V 角形電池", "account:a");
  assert.equal(calls.length, 5);
});

test("1 日（日本時間）に Yahoo へ問い合わせる回数の上限の手前で止め、日付が変わったら戻す", async () => {
  assert.ok(DAILY_LIMIT < 50000, "Yahoo の上限 5 万回より少ない");
  const c = clock();
  const { calls, fetchImpl } = fake([{ status: 200, body: { hits: [hit("x", 400)] } }]);
  const s = createPriceService({ dataDir, clientId: "cid", fetchImpl, now: c.now, sleep: c.sleep, dailyLimit: 2 });
  await s.lookup("9V 角形電池", "account:a");
  await s.lookup("9V 角形電池", "account:b");
  await assert.rejects(s.lookup("9V 角形電池", "account:c"), (e: HttpError) => e.status === 503 && e.code === "shop_daily_limit");
  assert.equal(calls.length, 2);
  c.sleep(24 * 3600 * 1000);
  await s.lookup("9V 角形電池", "account:c");
  assert.equal(calls.length, 3);
});

test("Yahoo が答えないときは時間を区切ってやめ、次の人の順番を止めない", async () => {
  assert.ok(FETCH_TIMEOUT_MS > 0 && FETCH_TIMEOUT_MS <= 10000);
  let n = 0;
  const fetchImpl = ((_url: string, init?: RequestInit) => {
    n++;
    if (n === 1) return new Promise<Response>((_, reject) => init?.signal?.addEventListener("abort", () => reject(init.signal!.reason)));
    return Promise.resolve(new Response(JSON.stringify({ hits: [hit("x", 400)] }), { status: 200 }));
  }) as unknown as typeof fetch;
  const c = clock();
  const s = createPriceService({ dataDir, clientId: "cid", fetchImpl, now: c.now, sleep: c.sleep, fetchTimeoutMs: 30 });
  const first = s.lookup("9V 角形電池");
  const second = s.lookup("回転式スプリンクラー（3 本腕）");
  await assert.rejects(first, (e: HttpError) => e.status === 504 && e.code === "shop_timeout");
  assert.equal((await second).label, "回転式スプリンクラー（3 本腕）");
});
