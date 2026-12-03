// IMPOSSIBLE LIBRARY のサイトの画面（proxy/site/）と three.js を出す。この PC の中（127.0.0.1）からだけ。
// 画面はきれいなアドレス（/inventions/<ID> など）で出し、部品（CSS・JS・見本）は /site/ の下から出す。
// ログインが要る画面は、ログインしていなければログインの画面へ送る。パスは決めた置き場の中だけを読み、外へ出る指定（..）は受け付けない。
// 発明のページは、見つからなければ 404、取り下げなら 410 の画面を返し、公開中なら題名・説明・写真を HTML に入れて返す（検索と SNS 向け）。
// 読み込みを軽くする：中身から作る ETag（変わっていなければ 304）、brotli・gzip の圧縮、
// 画面が読む CSS・JS には中身の版（?v=）を付けて長く覚えさせ、three.js は版の入ったアドレス（/vendor/three@0.170.0/）で出す。
import type { IncomingMessage, ServerResponse } from "node:http";
import { createHash } from "node:crypto";
import { existsSync, readFileSync, statSync } from "node:fs";
import path from "node:path";
import { isLoopback } from "./library/auth.ts";
import type { Who } from "./library/members.ts";
import { etagOf, sendBody } from "./http-cache.ts";

const TYPES: Record<string, string> = {
  ".html": "text/html; charset=utf-8", ".css": "text/css; charset=utf-8", ".js": "text/javascript; charset=utf-8",
  ".json": "application/json; charset=utf-8", ".glb": "model/gltf-binary", ".jpg": "image/jpeg", ".png": "image/png",
  ".svg": "image/svg+xml", ".woff2": "font/woff2",
};
/** 圧縮して送る種類（写真とフォントはもう縮んでいる）。 */
const COMPRESS = new Set([".html", ".css", ".js", ".json", ".svg", ".glb"]);

/** 画面を開ける人：guest（ログインしていない人。ログイン済みなら自分のページへ）・any・member（開発者か発案者）・operator。 */
type Gate = "guest" | "any" | "member" | "operator";
const PID = "[a-z0-9-]{3,40}";
const PAGES: [RegExp, string, Gate?][] = [
  [/^\/$/, "index.html"],
  [/^\/inventions$/, "list.html"],
  [new RegExp(`^/inventions/${PID}$`), "invention.html"],
  [new RegExp(`^/creators/${PID}$`), "creator.html"],
  [new RegExp(`^/messages(/${PID})?$`), "threads.html", "member"],
  [/^\/login$/, "login.html", "guest"],
  [/^\/signup$/, "signup.html", "guest"],
  [/^\/pair$/, "pair.html", "guest"],
  [/^\/forgot$/, "forgot.html"],
  [/^\/reset$/, "reset.html"],
  [/^\/verify$/, "verify.html"],
  [/^\/me$/, "me.html", "any"],
  [/^\/settings$/, "settings.html", "any"],
  [/^\/notifications$/, "notifications.html", "any"],
  [/^\/admin$/, "admin.html", "operator"],
  [/^\/terms$/, "terms.html"],
  [/^\/privacy$/, "privacy.html"],
  [/^\/mail$/, "mail.html"],
];
/** 検索エンジンに載せる画面（サイトマップ）。 */
const PUBLIC_PAGES = ["/", "/inventions", "/terms", "/privacy"];
/** 検索エンジンに読ませない画面（ログインとその先）。 */
const PRIVATE_PAGES = ["/api/", "/me", "/settings", "/notifications", "/messages", "/admin", "/mail", "/login", "/signup", "/pair", "/forgot", "/reset", "/verify"];

/** 前のアドレス（/site/〇〇.html?id=…）から、今のアドレスへ。 */
function legacy(file: string, q: URLSearchParams): string | null {
  const id = q.get("id") ?? "";
  const ok = new RegExp(`^${PID}$`).test(id);
  switch (file) {
    case "index.html": case "title.html": return "/";
    case "list.html": return "/inventions";
    case "invention.html": return ok ? `/inventions/${id}` : "/inventions";
    case "creator.html": return ok ? `/creators/${id}` : "/";
    case "threads.html": return ok ? `/messages/${id}` : "/messages";
    case "terms.html": return "/terms";
    case "admin.html": return "/admin";
    default: return null;
  }
}

/** root の中のファイルだけを返す（無ければ null）。 */
function resolveInside(root: string, rel: string): string | null {
  let decoded: string;
  try { decoded = decodeURIComponent(rel); } catch { return null; }
  if (decoded.includes("\0")) return null;
  const file = path.resolve(root, "." + path.posix.normalize("/" + decoded));
  if (file !== root && !file.startsWith(root + path.sep)) return null;
  return existsSync(file) && statSync(file).isFile() ? file : null;
}

const sha = (s: string) => `'sha256-${createHash("sha256").update(s, "utf8").digest("base64")}'`;
const esc = (s: string) => s.replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]!));
const oneLine = (s: string, max: number) => { const t = s.replace(/\s+/g, " ").trim(); return [...t].length > max ? [...t].slice(0, max - 1).join("") + "…" : t; };

/** ファイルの中身と ETag（変わったときだけ読み直す）。 */
interface Asset { mtime: number; size: number; body: Buffer; etag: string; ver: string }
const assets = new Map<string, Asset>();
function asset(file: string): Asset {
  const st = statSync(file);
  const hit = assets.get(file);
  if (hit && hit.mtime === st.mtimeMs && hit.size === st.size) return hit;
  const body = readFileSync(file);
  const etag = etagOf(body);
  const a = { mtime: st.mtimeMs, size: st.size, body, etag, ver: etag.slice(1, 11) };
  assets.set(file, a);
  return a;
}

const SECURITY = {
  "x-frame-options": "DENY", "referrer-policy": "same-origin",
  "cross-origin-opener-policy": "same-origin", "permissions-policy": "camera=(), microphone=(), geolocation=()",
};

/** 1件のページの HTML に入れる中身。 */
export interface PageMeta { name: string; summary: string; image: string | null; imageAlt?: string; sample?: boolean }

export interface SiteOptions {
  /** 発明の公開の状態（見つからない発明は 404、取り下げた発明は 410 の画面）。 */
  inventionState?: (id: string) => "live" | "withdrawn" | "missing";
  /** 1件のページの題名・説明・写真（公開中だけ）。 */
  inventionMeta?: (id: string) => PageMeta | null;
  /** サイトマップに載せる発明。 */
  sitemap?: () => { id: string; updatedAt: string }[];
  /** 共有するアドレスの元（例 https://library.example.jp）。無ければ要求の宛先名から作る。 */
  publicUrl?: string;
  /** 送ったメールの画面（/mail）を出す。開発用の設定のときだけ（routes.ts の devMail と同じ）。 */
  devMail?: boolean;
}

export function createSite(siteDir: string, threeDir: string, sessionOf: (req: IncomingMessage) => Who | null = () => null, opts: SiteOptions = {}) {
  const site = path.resolve(siteDir);
  const three = path.resolve(threeDir);
  const threeVer = (() => { try { return String(JSON.parse(readFileSync(path.join(three, "package.json"), "utf8")).version); } catch { return "0"; } })();
  const vendorRe = /\/vendor\/three\//g;

  /**
   * 画面のファイルを読み、部品のアドレスに版（?v=）を付け、three.js を版の入ったアドレスにして、
   * 中に書いた台本（importmap など）のハッシュを許す CSP を作る。画面か部品が変わったときだけ作り直す。
   */
  const pageCache = new Map<string, { deps: [string, number][]; html: string; csp: string }>();
  function page(file: string) {
    const hit = pageCache.get(file);
    if (hit && hit.deps.every(([f, m]) => { try { return statSync(f).mtimeMs === m; } catch { return false; } })) return hit;
    const src = asset(file);
    const deps: [string, number][] = [[file, src.mtime]];
    // 改行は LF にそろえる：ブラウザは CSP のハッシュを改行を LF にしてから計算するので、Windows で取り出した CRLF のままだと
    // 中に書いた台本（importmap）が止められ、three.js を読めない（3D と図面の書き出しが動かない）
    const html = src.body.toString("utf8").replace(/\r\n?/g, "\n")
      .replace(/(href|src)="(\/site\/[A-Za-z0-9_./-]+\.(?:css|js|svg|jpg|png))"/g, (all, attr: string, url: string) => {
        const f = resolveInside(site, url.slice("/site/".length));
        if (!f) return all;
        const a = asset(f);
        deps.push([f, a.mtime]);
        return `${attr}="${url}?v=${a.ver}"`;
      })
      .replace(vendorRe, `/vendor/three@${threeVer}/`);
    const inline = [...html.matchAll(/<script(?![^>]*\bsrc=)[^>]*>([\s\S]*?)<\/script>/g)].map((x) => sha(x[1]));
    const csp = [
      "default-src 'self'",
      `script-src 'self' ${inline.join(" ")}`.trim(),
      "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
      "font-src https://fonts.gstatic.com",
      "img-src 'self' data: blob:",
      "connect-src 'self' blob: data:",
      "object-src 'none'", "base-uri 'none'", "form-action 'self'", "frame-ancestors 'none'",
    ].join("; ");
    const v = { deps, html, csp };
    pageCache.set(file, v);
    return v;
  }

  const originOf = (req: IncomingMessage) => (opts.publicUrl || `http://${req.headers.host ?? "127.0.0.1"}`).replace(/\/+$/, "");

  /** 見本のファイル（ライブラリーに発明が1件も無いときに出す）の1件。 */
  function sampleMeta(id: string): PageMeta | null {
    const f = resolveInside(site, `sample/pages/${id}.json`);
    if (!f) return null;
    try {
      const p = JSON.parse(asset(f).body.toString("utf8")) as { invention?: { name?: string; summary?: string }; images?: { url: string; kind: string; caption: string }[] };
      const im = p.images?.find((m) => m.kind === "stage") ?? p.images?.[0];
      return { name: p.invention?.name ?? "発明", summary: p.invention?.summary ?? "", image: im?.url ?? null, imageAlt: im?.caption ?? "", sample: true };
    } catch { return null; }
  }

  /** 1件のページ：題名・説明・共有の札（OGP）・見出し・概要を HTML に入れる（中身は文字として入れ、タグにしない）。 */
  function withMeta(html: string, m: PageMeta, origin: string) {
    const title = `${m.name} | IMPOSSIBLE LIBRARY`;
    const desc = oneLine(m.summary || `${m.name}。Meta Quest の VR アプリ IMPOSSIBLE LAB で作り、仮想の実験場で試した発明です。`, 120);
    const image = m.image ? origin + m.image : `${origin}/site/mark.svg`;
    return html
      .replace(/<title>[^<]*<\/title>/, `<title>${esc(title)}</title>`)
      .replace(/(<meta name="description" content=")[^"]*(")/, `$1${esc(desc)}$2`)
      .replace(/(<meta property="og:title" content=")[^"]*(")/, `$1${esc(m.name)}$2`)
      .replace(/(<meta property="og:description" content=")[^"]*(")/, `$1${esc(desc)}$2`)
      .replace(/(<meta property="og:image" content=")[^"]*(")/, `$1${esc(image)}$2`)
      .replace(/(<meta property="og:image:alt" content=")[^"]*(")/, `$1${esc(m.imageAlt || m.name)}$2`)
      .replace(/(<h1 id="inv-name" data-slot="name">)[^<]*(<\/h1>)/, `$1${esc(m.name)}$2`)
      .replace(/(<p class="lead" data-slot="summary">)[^<]*(<\/p>)/, `$1${esc(m.summary)}$2`)
      // 見本のファイルから出すページは検索に載せない
      .replace('<meta charset="utf-8">', m.sample ? '<meta charset="utf-8">\n<meta name="robots" content="noindex">' : '<meta charset="utf-8">');
  }

  const sendPage = (req: IncomingMessage, res: ServerResponse, name: string, status = 200, o: { meta?: PageMeta | null; gated?: boolean; url?: URL } = {}) => {
    const file = resolveInside(site, name);
    if (!file) { res.writeHead(404, { "content-type": "text/plain; charset=utf-8" }); res.end("not found"); return; }
    const p = page(file);
    const origin = originOf(req);
    let html = p.html.replaceAll("{{origin}}", origin).replaceAll("{{url}}", origin + (o.url?.pathname ?? "/"));
    if (o.meta) html = withMeta(html, o.meta, origin);
    const body = Buffer.from(html, "utf8");
    sendBody(req, res, body, {
      type: TYPES[".html"], status, compress: true,
      // ログインで中身の変わる画面は残さない。ほかは使う前に毎回確かめる
      cacheControl: o.gated ? "no-store" : "no-cache",
      headers: { ...SECURITY, "content-security-policy": p.csp },
    });
  };
  const redirect = (res: ServerResponse, to: string, status = 302) => { res.writeHead(status, { location: to, "cache-control": "no-store" }); res.end(); };
  const text = (req: IncomingMessage, res: ServerResponse, type: string, s: string) =>
    sendBody(req, res, Buffer.from(s, "utf8"), { type, cacheControl: "no-cache", compress: true });

  /** サイトの入口なら返して true。 */
  return function serve(req: IncomingMessage, res: ServerResponse, url: URL): boolean {
    if (req.method !== "GET" && req.method !== "HEAD") return false;
    const p = url.pathname;
    if (!isLoopback(req)) { res.writeHead(403, { "content-type": "text/plain; charset=utf-8" }); res.end("このアドレスからは開けません"); return true; }

    // 検索エンジン向け
    if (p === "/robots.txt") {
      text(req, res, "text/plain; charset=utf-8",
        ["User-agent: *", ...PRIVATE_PAGES.map((x) => `Disallow: ${x}`), "", `Sitemap: ${originOf(req)}/sitemap.xml`, ""].join("\n"));
      return true;
    }
    if (p === "/sitemap.xml") {
      const origin = originOf(req);
      const urls = [
        ...PUBLIC_PAGES.map((x) => `  <url><loc>${esc(origin + x)}</loc></url>`),
        ...(opts.sitemap?.() ?? []).map((x) => `  <url><loc>${esc(`${origin}/inventions/${x.id}`)}</loc><lastmod>${esc(x.updatedAt.slice(0, 10))}</lastmod></url>`),
      ];
      text(req, res, "application/xml; charset=utf-8",
        `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${urls.join("\n")}\n</urlset>\n`);
      return true;
    }

    // 画面（きれいなアドレス）
    const hit = PAGES.find(([re]) => re.test(p));
    if (hit?.[1] === "mail.html" && !opts.devMail) { sendPage(req, res, "404.html", 404); return true; }
    if (hit) {
      const [, name, gate] = hit;
      const who = gate ? sessionOf(req) : null;
      const back = encodeURIComponent(p + url.search);
      if (gate === "guest" && who) { redirect(res, who.kind === "operator" ? "/admin" : "/me"); return true; }
      if ((gate === "any" || gate === "member" || gate === "operator") && !who) { redirect(res, `/login?next=${back}`); return true; }
      if (gate === "member" && who?.kind === "operator") { sendPage(req, res, "403.html", 403); return true; }
      if (gate === "operator" && who?.kind !== "operator") { sendPage(req, res, "403.html", 403); return true; }
      if (name === "invention.html") {
        // 見つからない発明は 404、取り下げた発明は 410。ライブラリーに無くても、見本のファイルがあれば見本として出す
        const id = p.split("/")[2];
        const state = opts.inventionState?.(id) ?? "live";
        if (state === "withdrawn") { sendPage(req, res, "gone.html", 410); return true; }
        const meta = state === "live" ? opts.inventionMeta?.(id) ?? null : sampleMeta(id);
        if (state === "missing" && !meta) { sendPage(req, res, "404.html", 404); return true; }
        sendPage(req, res, name, 200, { meta, url });
        return true;
      }
      sendPage(req, res, name, 200, { gated: Boolean(gate), url });
      return true;
    }

    // 部品
    let file: string | null = null;
    let immutable = false;
    if (p.startsWith("/site/")) {
      const rel = p.slice("/site/".length);
      if (rel === "" || rel.endsWith(".html")) {
        const to = legacy(rel || "index.html", url.searchParams);
        if (to) { redirect(res, to, 301); return true; }
        sendPage(req, res, "404.html", 404);
        return true;
      }
      file = resolveInside(site, rel);
      // 画面が付けた版（?v=）が今の中身と同じなら、長く覚えてよい
      if (file && url.searchParams.get("v") === asset(file).ver) immutable = true;
    } else if (p.startsWith(`/vendor/three@${threeVer}/build/`) || p.startsWith(`/vendor/three@${threeVer}/examples/jsm/`)) {
      file = resolveInside(three, p.slice(`/vendor/three@${threeVer}/`.length));
      immutable = true;
    } else if (p.startsWith("/vendor/three/build/") || p.startsWith("/vendor/three/examples/jsm/")) {
      file = resolveInside(three, p.slice("/vendor/three/".length));
    } else {
      // どれでもないアドレス：画面として読みに来たなら「見つかりません」の画面
      if (String(req.headers.accept ?? "").includes("text/html")) { sendPage(req, res, "404.html", 404); return true; }
      return false;
    }
    const ext = file ? path.extname(file).toLowerCase() : "";
    const type = TYPES[ext];
    if (!file || !type) { res.writeHead(404, { "content-type": "text/plain; charset=utf-8" }); res.end("not found"); return true; }
    const a = asset(file);
    sendBody(req, res, a.body, {
      type, etag: a.etag, compress: COMPRESS.has(ext), binary: ext === ".glb",
      cacheControl: immutable ? "public, max-age=31536000, immutable" : "no-cache",
    });
    return true;
  };
}
