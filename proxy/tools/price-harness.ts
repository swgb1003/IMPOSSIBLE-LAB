// 部品表の「今の価格を見る」と図面の保存の見た目を確かめる、確認用のサーバー（Yahoo!ショッピングにはつながない。作り物の価格を返す）。
// 実行：node tools/price-harness.ts [port]（既定 8799）。見本の発明を 1 件公開し、開発者としてログインした状態で開く。
//   ?open=1 を付けると、最初の品番の価格を開いた状態にする（画面の確認用）。本番のサーバー（server.ts）とは別で、データは一時フォルダ。
import { createServer, type Server } from "node:http";
import { mkdtempSync, readFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { LibraryStore } from "../src/library/store.ts";
import { createLibraryRoutes, sendJson, sessionReader } from "../src/library/routes.ts";
import { hostAllowed, SESSION_COOKIE } from "../src/library/auth.ts";
import { createSite } from "../src/site.ts";
import { HttpError } from "../src/http-util.ts";
import type { PriceService } from "../src/prices.ts";

const here = import.meta.dirname;
const port = Number(process.argv[2] ?? 8799);
const store = new LibraryStore({ dir: mkdtempSync(path.join(tmpdir(), "ilab-price-")) });

// 見本の発明（テストと同じ）に、品番を 3 つ付けて公開する
const pub = JSON.parse(readFileSync(path.join(here, "..", "test", "fixtures", "publication-rain.json"), "utf8"));
const models: Record<string, [string, number]> = {
  "センサー": ["傾き・向きのセンサー（9 軸）", 2000], "電池": ["単3 充電池 ×4 の電池ケース", 500], "推進と制御": ["プロペラ推進ユニット（7 インチ）", 3000],
};
const modelBasis = JSON.parse(readFileSync(path.join(here, "..", "..", "Assets", "_ImpossibleLab", "Data", "Catalog", "Resources", "ImpossibleLabCatalog", "part_models.json"), "utf8")).basis;
for (const p of pub.invention.parts) if (models[p.label]) { p.model = models[p.label][0]; p.priceJpy = models[p.label][1]; p.modelBasis = modelBasis; }
// 図面（STEP）のボタンも見られるよう、設計の部品に形と位置を付ける（アプリの PublicationBuilder と同じ欄。2026-12-07）
const place: Record<string, [string, number[]]> = {
  core: ["cylinder", [0, 1.9, 0]], shield: ["dome", [0, 2.0, 0]], eye: ["sphere", [0.1, 1.9, 0.1]], gyro: ["box", [0, 1.85, -0.1]],
};
for (const p of pub.invention.parts) if (place[p.id]) { p.shapeId = place[p.id][0]; p.positionM = place[p.id][1]; }
// 合否の確かさの行も見られるよう、Rev.3 の雨の実験に偶然を変えた計算し直しを付ける（通し検証で出た値：20 回のうち 8 回合格・75.6〜82.0 %。
// 雨の実験場は係数の幅の対象外なので coefRange は付けない。2026-12-07）
pub.invention.experiments[1].sweep = { runs: 20, passed: 8, metric: "雨を防いだ割合", unit: "%", min: 75.6, max: 82.0 };
// サーバーで計算し直した照合（プロキシが付ける欄。見た目の確認用。2026-12-07）
pub.invention.experiments[1].serverCheck = { status: "match", keys: [] };
if (pub.invention.experiments[0]) pub.invention.experiments[0].serverCheck = { status: "mismatch", keys: [pub.invention.experiments[0].metrics[0]?.key ?? "passed"] };
const glb = (() => {
  let json = Buffer.from(JSON.stringify({ asset: { version: "2.0" }, scene: 0, scenes: [{ nodes: [] }] }), "utf8");
  json = Buffer.concat([json, Buffer.alloc((4 - (json.length % 4)) % 4, 0x20)]);
  const head = Buffer.alloc(20);
  head.writeUInt32LE(0x46546c67, 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(20 + json.length, 8);
  head.writeUInt32LE(json.length, 12); head.writeUInt32LE(0x4e4f534a, 16);
  return Buffer.concat([head, json]);
})();
const { id } = store.publish("harnessKey-0123456789abcdef", pub, glb, []) as { id: string };
const who = store.signup({ name: "確認 用", affiliation: "研究室", field: "機械", intro: "確認用", email: "check@example.jp", password: "check-password-1" });
const sid = store.members.startSession(who);

// 作り物の価格（prices.ts が返す形と同じ）
const prices: PriceService = {
  enabled: true,
  async lookup(label) {
    const est = Object.values(models).find(([l]) => l === label)?.[1] ?? 1000;
    return {
      label, query: label.replace(/[（）]/g, " ").trim(), estimateJpy: est, fetchedAt: new Date().toISOString(),
      items: [
        { name: `${label} 互換品 送料無料 あすつく 国内発送`, priceJpy: Math.round(est * 0.86), shop: "部品のお店 本店", url: "https://store.shopping.yahoo.co.jp/example/a.html" },
        { name: `${label}（2 個セット）`, priceJpy: Math.round(est * 1.7), shop: "電子パーツ倉庫", url: "https://store.shopping.yahoo.co.jp/example/b.html" },
        { name: `${label} 純正`, priceJpy: Math.round(est * 1.15), shop: "工具と部品の店", url: "https://store.shopping.yahoo.co.jp/example/c.html" },
      ],
      searchUrl: `https://shopping.yahoo.co.jp/search?p=${encodeURIComponent(label)}`,
    };
  },
};
const handle = createLibraryRoutes(store, { prices });
const site = createSite(path.join(here, "..", "site"), path.join(here, "..", "node_modules", "three"), sessionReader(store), {
  inventionState: (x) => store.pubState(x), inventionMeta: (x) => store.pageMeta(x), sitemap: () => store.sitemap(),
});
const server: Server = createServer((req, res) => {
  const url = new URL(req.url ?? "/", "http://localhost");
  // ログインした状態で開く（確認用）
  if (!req.headers.cookie?.includes(SESSION_COOKIE)) req.headers.cookie = `${SESSION_COOKIE}=${sid}`;
  (async () => {
    if (!hostAllowed(req)) throw new HttpError(421, "bad_host", "bad host");
    if (await handle(req, res, url)) return;
    // ?open=1：画面の最後に、最初の品番の価格を開く 1 行を足す（確認用）
    if (url.searchParams.get("open") === "1" && url.pathname.startsWith("/inventions/")) {
      const end = res.end.bind(res), writeHead = res.writeHead.bind(res);
      res.writeHead = ((status: number, headers?: Record<string, unknown>) => {
        const h = { ...(headers ?? {}) };
        for (const k of Object.keys(h)) if (/^(content-length|etag|content-encoding|content-security-policy)$/i.test(k)) delete h[k];
        return writeHead(status, h as never);
      }) as typeof res.writeHead;
      res.end = ((chunk?: unknown, ...rest: unknown[]) => {
        if (typeof chunk === "string" || Buffer.isBuffer(chunk)) {
          const html = String(chunk).replace("</body>", `<script>setTimeout(() => document.querySelector('[aria-controls^="price"]')?.click(), 1200)</script></body>`);
          return end(html, ...(rest as []));
        }
        return end(chunk as never, ...(rest as []));
      }) as typeof res.end;
      req.headers["accept-encoding"] = "identity";
    }
    if (site(req, res, url)) return;
    sendJson(res, 404, { status: "error", code: "not_found" });
  })().catch((e: unknown) => {
    if (e instanceof HttpError) sendJson(res, e.status, { status: "error", code: e.code, message: e.message });
    else { console.error(e); sendJson(res, 500, { status: "error", code: "internal" }); }
  });
});
server.listen(port, "127.0.0.1", () => console.log(`price harness http://127.0.0.1:${port}/inventions/${id}`));
