// サイトのログインと権限（登録・ログイン・ログアウト・パスワード・メールの確認・知らせ・通報・運営・退会・画面の入口）のテスト。 npm test
import { test } from "node:test";
import assert from "node:assert/strict";
import { createServer, request, type IncomingMessage, type Server } from "node:http";
import type { AddressInfo } from "node:net";
import { mkdtempSync, readFileSync } from "node:fs";
import { createHash } from "node:crypto";
import { tmpdir } from "node:os";
import path from "node:path";
import { LibraryStore } from "../src/library/store.ts";
import { createLibraryRoutes, sendJson, sessionReader } from "../src/library/routes.ts";
import { hostAllowed } from "../src/library/auth.ts";
import { createSite } from "../src/site.ts";
import { HttpError } from "../src/http-util.ts";

const KEY_A = "questA-0123456789abcdef";
const here = import.meta.dirname;

function tinyGlb(): Buffer {
  let json = Buffer.from(JSON.stringify({ asset: { version: "2.0" }, scene: 0, scenes: [{ nodes: [] }] }), "utf8");
  json = Buffer.concat([json, Buffer.alloc((4 - (json.length % 4)) % 4, 0x20)]);
  const head = Buffer.alloc(20);
  head.writeUInt32LE(0x46546c67, 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(20 + json.length, 8);
  head.writeUInt32LE(json.length, 12); head.writeUInt32LE(0x4e4f534a, 16);
  return Buffer.concat([head, json]);
}
const publication = () => JSON.parse(readFileSync(path.join(here, "fixtures", "publication-rain.json"), "utf8"));

/** 本番と同じ順（宛先名の確認 → ライブラリ → 画面）で受ける。devMail は送ったメールの画面（既定はデモと同じく出す）。 */
async function withServer(fn: (base: string, store: LibraryStore) => Promise<void>, { devMail = true } = {}) {
  const dir = mkdtempSync(path.join(tmpdir(), "ilab-auth-"));
  const store = new LibraryStore({ dir });
  const handle = createLibraryRoutes(store, { devMail });
  const site = createSite(path.join(here, "..", "site"), path.join(here, "..", "node_modules", "three"), sessionReader(store), {
    inventionState: (id) => store.pubState(id), inventionMeta: (id) => store.pageMeta(id), sitemap: () => store.sitemap(), devMail,
  });
  const server: Server = createServer((req, res) => {
    const url = new URL(req.url ?? "/", "http://localhost");
    (async () => {
      if (!hostAllowed(req)) throw new HttpError(421, "bad_host", "bad host");
      if (await handle(req, res, url)) return;
      if (site(req, res, url)) return;
      sendJson(res, 404, { status: "error", code: "not_found" });
    })().catch((e: unknown) => {
      if (e instanceof HttpError) sendJson(res, e.status, { status: "error", code: e.code, message: e.message });
      else { console.error(e); sendJson(res, 500, { status: "error", code: "internal" }); }
    });
  });
  await new Promise<void>((r) => server.listen(0, "127.0.0.1", r));
  const base = `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
  try { await fn(base, store); } finally { server.close(); }
}

const sid = (r: Response) => /ilab_sid=[^;]+/.exec(r.headers.get("set-cookie") ?? "")?.[0] ?? "";
const post = (base: string, p: string, body: unknown, headers: Record<string, string> = {}) =>
  fetch(base + p, { method: "POST", headers: { "content-type": "application/json", ...headers }, body: JSON.stringify(body) });
const get = (base: string, p: string, cookie = "") => fetch(base + p, { headers: cookie ? { cookie } : {}, redirect: "manual" });
const SIGNUP = { name: "山田 花", affiliation: "北の大学", field: "流体", intro: "雨の研究", email: "hana@example.jp", password: "rain-research", agreed: true };
/** 採用の本文（目的と 30 字以上の理由）。 */
const ADOPT = { purpose: "research", reason: "雨粒の当たり方の研究に使えると考えました。横風の条件で試作を比べたいです。" };

async function publishOne(base: string) {
  const r = await post(base, "/library", { publication: publication(), glbBase64: tinyGlb().toString("base64") }, { "x-ilab-creator": KEY_A });
  return (await r.json() as { id: string }).id;
}
async function creatorCookie(base: string) {
  const { code } = await (await post(base, "/library/pair", {}, { "x-ilab-creator": KEY_A })).json() as { code: string };
  return sid(await post(base, "/api/pair", { code }));
}
/** 登録して、届いた確認のメールのリンクを開く（メールアドレスを確認した開発者。確認するまで詳しい内容と採用は使えない。SERVICE_READINESS 19）。 */
async function signupVerified(base: string, body: Record<string, unknown> = SIGNUP) {
  const cookie = sid(await post(base, "/api/signup", body));
  assert.equal((await post(base, "/api/verify-email", { token: await lastMailToken(base) })).status, 200);
  return cookie;
}
/** 送ったメールの一覧から、いちばん新しいメールのリンクの札を取り出す。 */
async function lastMailToken(base: string) {
  const { items } = await (await get(base, "/api/mail")).json() as { items: { link: string; to: string }[] };
  return /#token=([A-Za-z0-9_-]+)/.exec(items[0].link)![1];
}

test("signup: checks the email, password and agreement; one email per person", async () => {
  await withServer(async (base) => {
    assert.equal((await post(base, "/api/signup", { ...SIGNUP, password: "short" })).status, 400);
    assert.equal((await post(base, "/api/signup", { ...SIGNUP, email: "not-an-email" })).status, 400);
    assert.equal((await post(base, "/api/signup", { ...SIGNUP, agreed: false })).status, 400);
    const r = await post(base, "/api/signup", SIGNUP);
    assert.equal(r.status, 201);
    assert.match(r.headers.get("set-cookie") ?? "", /HttpOnly; SameSite=Strict/);
    const s = await (await get(base, "/api/session", sid(r))).json() as { user: { name: string; email: string; emailVerified: boolean } };
    assert.equal(s.user.name, "山田 花");
    assert.equal(s.user.email, "hana@example.jp");
    assert.equal(s.user.emailVerified, false);
    assert.equal((await post(base, "/api/signup", { ...SIGNUP, email: "HANA@example.jp" })).status, 409, "大文字でも同じアドレス");
  });
});

test("login: one message for any mistake, a pause after repeated failures, logout ends the session", async () => {
  await withServer(async (base) => {
    await post(base, "/api/signup", SIGNUP);
    const wrong = await (await post(base, "/api/login", { email: SIGNUP.email, password: "wrong-pass" })).json() as { message: string };
    const nobody = await (await post(base, "/api/login", { email: "nobody@example.jp", password: "wrong-pass" })).json() as { message: string };
    assert.equal(wrong.message, nobody.message, "登録があるかどうかを言わない");
    const r = await post(base, "/api/login", { email: " Hana@Example.jp ", password: SIGNUP.password });
    assert.equal(r.status, 200);
    const cookie = sid(r);
    assert.equal((await get(base, "/api/me", cookie)).status, 200);
    await post(base, "/api/logout", {}, { cookie });
    assert.equal((await get(base, "/api/me", cookie)).status, 401, "ログアウトした記録は使えない");
    for (let i = 0; i < 5; i++) await post(base, "/api/login", { email: SIGNUP.email, password: "wrong-pass" });
    assert.equal((await post(base, "/api/login", { email: SIGNUP.email, password: SIGNUP.password })).status, 429, "失敗が続いたら待たせる");
  });
});

test("privacy: developers are shown only to the creator they adopted from and to operators", async () => {
  await withServer(async (base, store) => {
    const cookie = await signupVerified(base);
    // 開発者の一覧と個人のページは無い
    assert.equal((await get(base, "/api/accounts")).status, 404);
    assert.equal((await get(base, "/people")).status, 404);
    const pubId = await publishOne(base);
    const { threadId } = await (await post(base, `/api/library/${pubId}/adopt`, ADOPT, { cookie })).json() as { threadId: string };
    const open = JSON.stringify([store.get(pubId), store.list()]) + await (await get(base, `/library/${pubId}`)).text();
    assert.ok(!open.includes("山田") && !open.includes("北の大学") && !open.includes("hana@example.jp"), "だれでも見られる所に、採用した人は出ない");
    // 発案者には、やりとりの相手として名前・所属・紹介が見える（メールアドレスとパスワードは見えない）
    const creator = await creatorCookie(base);
    const t = await (await get(base, `/api/threads/${threadId}`, creator)).text();
    assert.ok(t.includes("北の大学") && t.includes("雨の研究"));
    assert.ok(!t.includes("hana@example.jp") && !t.includes("passwordHash") && !t.includes("scrypt"));
    // 自分のページでは全部見える
    const me = await (await get(base, "/api/me", cookie)).json() as { affiliation: string; adopted: unknown[] };
    assert.equal(me.affiliation, "北の大学");
    assert.equal(me.adopted.length, 1);
  });
});

test("password: change ends other sessions; forgot sends a reset mail; reset links work once", async () => {
  await withServer(async (base) => {
    const a = sid(await post(base, "/api/signup", SIGNUP));
    const b = sid(await post(base, "/api/login", { email: SIGNUP.email, password: SIGNUP.password }));
    assert.equal((await post(base, "/api/me/password", { current: "nope-nope", next: "new-password-1" }, { cookie: a })).status, 403);
    assert.equal((await post(base, "/api/me/password", { current: SIGNUP.password, next: "new-password-1" }, { cookie: a })).status, 200);
    assert.equal((await get(base, "/api/me", a)).status, 200, "変えた端末は続く");
    assert.equal((await get(base, "/api/me", b)).status, 401, "ほかの端末は終わる");

    assert.equal((await post(base, "/api/password/forgot", { email: "nobody@example.jp" })).status, 200, "登録が無くても同じ答え");
    await post(base, "/api/password/forgot", { email: SIGNUP.email });
    const token = await lastMailToken(base);
    assert.equal((await post(base, "/api/password/reset", { token, password: "reset-password-2" })).status, 200);
    assert.equal((await post(base, "/api/password/reset", { token, password: "reset-password-3" })).status, 400, "1回だけ");
    assert.equal((await get(base, "/api/me", a)).status, 401, "再設定したら、すべての端末のログインが終わる");
    assert.equal((await post(base, "/api/login", { email: SIGNUP.email, password: "new-password-1" })).status, 401);
    assert.equal((await post(base, "/api/login", { email: SIGNUP.email, password: "reset-password-2" })).status, 200);
  });
});

test("email: the verification link marks the address as confirmed; mails never carry the token in a server URL", async () => {
  await withServer(async (base) => {
    const cookie = sid(await post(base, "/api/signup", SIGNUP));
    const { items } = await (await get(base, "/api/mail")).json() as { items: { to: string; subject: string; link: string }[] };
    assert.equal(items[0].to, "hana@example.jp");
    assert.match(items[0].link, /^\/verify#token=/, "札は # の後ろ（サーバーに送られない）");
    assert.equal((await post(base, "/api/verify-email", { token: await lastMailToken(base) })).status, 200);
    const s = await (await get(base, "/api/session", cookie)).json() as { user: { emailVerified: boolean } };
    assert.equal(s.user.emailVerified, true);
  });
});

test("notices: adoption and replies reach the other side; reading the thread clears them", async () => {
  await withServer(async (base) => {
    const pubId = await publishOne(base);
    const adopter = await signupVerified(base);
    const creator = await creatorCookie(base);
    const { threadId } = await (await post(base, `/api/library/${pubId}/adopt`, ADOPT, { cookie: adopter })).json() as { threadId: string };
    let n = await (await get(base, "/api/notifications", creator)).json() as { unread: number; items: { kind: string; fromName: string }[] };
    assert.equal(n.unread, 1);
    assert.deepEqual([n.items[0].kind, n.items[0].fromName], ["adopted", "山田 花"]);
    await post(base, `/api/threads/${threadId}/messages`, { text: "ありがとうございます" }, { cookie: creator });
    const list = await (await get(base, "/api/threads", adopter)).json() as { items: { unread: number }[] };
    assert.equal(list.items[0].unread, 1);
    await get(base, `/api/threads/${threadId}`, adopter);
    n = await (await get(base, "/api/notifications", adopter)).json() as typeof n;
    assert.equal(n.unread, 0, "読んだら消える");
    assert.equal((await get(base, `/api/threads/${threadId}`, sid(await post(base, "/api/signup", { ...SIGNUP, email: "other@example.jp" })))).status, 404, "当事者でない人には見せない");
  });
});

test("operator: only operators open the admin API; a report can be dismissed or taken down", async () => {
  await withServer(async (base, store) => {
    const pubId = await publishOne(base);
    store.members.createOperator({ name: "運営", email: "ops@example.jp", password: "operator-pass" });
    const user = sid(await post(base, "/api/signup", SIGNUP));
    assert.equal((await get(base, "/api/admin/library")).status, 401);
    assert.equal((await get(base, "/api/admin/library", user)).status, 403);
    const op = sid(await post(base, "/api/login", { email: "ops@example.jp", password: "operator-pass" }));
    assert.equal((await post(base, `/api/library/${pubId}/report`, { reason: "rights", detail: "既存の製品の写真に見える" })).status, 201, "通報はログインしなくてもできる");
    const reports = await (await get(base, "/api/admin/reports", op)).json() as { items: { id: string; reason: string; status: string }[] };
    assert.equal(reports.items[0].status, "open");
    const accounts = await (await get(base, "/api/admin/accounts", op)).json() as { items: { email: string }[] };
    assert.equal(accounts.items[0].email, "hana@example.jp", "運営にはメールアドレスが見える");
    assert.equal((await post(base, `/api/admin/reports/${reports.items[0].id}/resolve`, { action: "takedown", note: "権利の確認ができない" }, { cookie: op })).status, 200);
    assert.equal((await get(base, `/library/${pubId}`)).status, 410);
    const n = await (await get(base, "/api/notifications", await creatorCookie(base))).json() as { items: { kind: string; note: string }[] };
    assert.deepEqual([n.items[0].kind, n.items[0].note], ["takedown", "権利の確認ができない"]);
    assert.equal((await post(base, `/api/library/${pubId}/adopt`, { reason: "x" }, { cookie: op })).status, 403, "運営は採用できない");
  });
});

test("sent mail: the list and its page exist only with the dev setting (the reset links would let anyone take over accounts)", async () => {
  await withServer(async (base) => {
    await post(base, "/api/signup", SIGNUP);
    await post(base, "/api/password/forgot", { email: SIGNUP.email });
    assert.equal((await get(base, "/api/mail")).status, 404);
    assert.equal((await get(base, "/mail")).status, 404);
    assert.equal((await (await get(base, "/api/session")).json() as { devMail: boolean }).devMail, false);
  }, { devMail: false });
  await withServer(async (base) => {
    assert.equal((await get(base, "/api/mail")).status, 200);
    assert.equal((await get(base, "/mail")).status, 200);
    assert.equal((await (await get(base, "/api/session")).json() as { devMail: boolean }).devMail, true);
  });
});

test("delete account: needs the password; adoptions stay as a left member and the thread is closed", async () => {
  await withServer(async (base, store) => {
    const pubId = await publishOne(base);
    const cookie = await signupVerified(base);
    const { threadId } = await (await post(base, `/api/library/${pubId}/adopt`, ADOPT, { cookie })).json() as { threadId: string };
    await post(base, `/api/library/${pubId}/want`, {}, { cookie });
    await post(base, `/api/threads/${threadId}/consult`, { text: "製品化の条件を相談したい" }, { cookie });
    const creatorSide = await creatorCookie(base);
    await post(base, `/api/threads/${threadId}/consult`, { text: "発案者からの相談" }, { cookie: creatorSide });
    assert.equal(((await (await get(base, `/library/${pubId}`)).json()) as { wants: number }).wants, 1);
    assert.equal((await post(base, "/api/me/delete", { password: "wrong-pass" }, { cookie })).status, 403);
    assert.equal((await post(base, "/api/me/delete", { password: SIGNUP.password }, { cookie })).status, 200);
    assert.equal((await get(base, "/api/me", cookie)).status, 401);
    // ほしいと、退会した人が送った契約の相談は消える（発案者が送った相談は残る）
    assert.equal(((await (await get(base, `/library/${pubId}`)).json()) as { wants: number }).wants, 0);
    assert.deepEqual(store.consults().map((c) => c.text), ["発案者からの相談"]);
    assert.equal(store.mine(KEY_A)[0].adoptions[0].adopter.name, "退会した人");
    const creator = await creatorCookie(base);
    assert.equal((await post(base, `/api/threads/${threadId}/messages`, { text: "まだいますか" }, { cookie: creator })).status, 410);
    assert.equal((await post(base, "/api/login", { email: SIGNUP.email, password: SIGNUP.password })).status, 401);
  });
});

test("host and origin: other host names and other sites' pages are refused", async () => {
  const req = (host: string, addr = "127.0.0.1") => ({ headers: { host }, socket: { remoteAddress: addr } }) as unknown as IncomingMessage;
  assert.equal(hostAllowed(req("127.0.0.1:8787")), true);
  assert.equal(hostAllowed(req("localhost:8787")), true);
  assert.equal(hostAllowed(req("evil.example:8787")), false);
  assert.equal(hostAllowed(req("evil.example:8787", "192.168.1.20")), true, "LAN からはトークンで確かめる");
  await withServer(async (base) => {
    // fetch は宛先名を書き換えられないので、http で送る
    const status = await new Promise<number>((resolve, reject) => {
      const u = new URL(base);
      request({ host: u.hostname, port: u.port, path: "/api/session", headers: { host: "evil.example" } }, (res) => { res.resume(); resolve(res.statusCode ?? 0); }).on("error", reject).end();
    });
    assert.equal(status, 421);
    assert.equal((await post(base, "/api/signup", SIGNUP, { origin: "http://evil.example" })).status, 403);
    assert.equal((await post(base, "/api/signup", SIGNUP, { origin: base })).status, 201);
  });
});

test("pages: clean addresses, login gates, old addresses move, unknown pages say not found", async () => {
  await withServer(async (base, store) => {
    const pubId = await publishOne(base);
    let r = await get(base, `/inventions/${pubId}`);
    assert.equal(r.status, 200);
    assert.match(r.headers.get("content-security-policy") ?? "", /script-src 'self' 'sha256-/);
    // 中に書いた台本（importmap など）は、ブラウザと同じく改行を LF にして計算したハッシュで許されている（Windows の CRLF で 3D が止まった）
    const csp = r.headers.get("content-security-policy") ?? "";
    const body = await r.text();
    assert.ok(!body.includes("\r"), "改行は LF にそろえて出す");
    for (const m of body.matchAll(/<script(?![^>]*\bsrc=)[^>]*>([\s\S]*?)<\/script>/g)) {
      const h = createHash("sha256").update(m[1].replace(/\r\n?/g, "\n")).digest("base64");
      assert.ok(csp.includes(`'sha256-${h}'`), `中の台本のハッシュが CSP にある：${m[1].slice(0, 30)}`);
    }
    assert.equal(r.headers.get("x-frame-options"), "DENY");
    r = await get(base, "/me");
    assert.deepEqual([r.status, r.headers.get("location")], [302, "/login?next=%2Fme"]);
    r = await get(base, `/site/invention.html?id=${pubId}`);
    assert.deepEqual([r.status, r.headers.get("location")], [301, `/inventions/${pubId}`]);
    const user = sid(await post(base, "/api/signup", SIGNUP));
    assert.equal((await get(base, "/me", user)).status, 200);
    assert.equal((await get(base, "/login", user)).headers.get("location"), "/me", "ログイン済みなら自分のページへ");
    assert.equal((await get(base, "/admin", user)).status, 403);
    store.members.createOperator({ name: "運営", email: "ops@example.jp", password: "operator-pass" });
    const op = sid(await post(base, "/api/login", { email: "ops@example.jp", password: "operator-pass" }));
    assert.equal((await get(base, "/admin", op)).status, 200);
    assert.equal((await get(base, "/messages", op)).status, 403, "運営はやりとりに加わらない");
    r = await fetch(base + "/no-such-page", { headers: { accept: "text/html" } });
    assert.equal(r.status, 404);
    assert.match(r.headers.get("content-type") ?? "", /text\/html/);
  });
});

test("invention pages: missing is 404, withdrawn is 410, a live page carries its title, summary and share card in the HTML", async () => {
  await withServer(async (base) => {
    const pubId = await publishOne(base);
    const r = await get(base, `/inventions/${pubId}`);
    assert.equal(r.status, 200);
    const html = await r.text();
    const name = publication().invention.name as string;
    assert.match(html, new RegExp(`<title>${name} \| IMPOSSIBLE LIBRARY</title>`));
    assert.match(html, new RegExp(`<h1 id="inv-name" data-slot="name">${name}</h1>`), "見出しは HTML に入っている");
    assert.match(html, new RegExp(`<meta property="og:title" content="${name}">`));
    assert.match(html, new RegExp(`<meta property="og:image" content="${base}/`), "共有の写真は完全なアドレス");
    assert.match(html, new RegExp(`<link rel="canonical" href="${base}/inventions/${pubId}">`));
    const missing = await get(base, "/inventions/p-nothing-here");
    assert.equal(missing.status, 404);
    assert.match(await missing.text(), /見つかりません/);
    await post(base, `/library/${pubId}/withdraw`, {}, { "x-ilab-creator": KEY_A });
    const gone = await get(base, `/inventions/${pubId}`);
    assert.equal(gone.status, 410);
    assert.match(await gone.text(), /取り下げ/);
    assert.doesNotMatch(await (await get(base, "/sitemap.xml")).text(), new RegExp(pubId), "取り下げた発明はサイトマップに載せない");
  });
});

test("loading: pages and parts are compressed, carry an ETag (304 when unchanged), and versioned parts are kept long", async () => {
  await withServer(async (base) => {
    const page = await get(base, "/inventions");
    const html = await page.text();
    assert.ok(page.headers.get("etag"));
    // 画面は部品に中身の版を付ける。three.js は圧縮した版を、版の入ったアドレスで読む
    const css = /href="(\/site\/site\.css\?v=[A-Za-z0-9_-]+)"/.exec(html)?.[1];
    assert.ok(css, "CSS に版が付く");
    assert.match(html, /"three": "\/vendor\/three@[\d.]+\/build\/three\.module\.min\.js"/);
    const r = await fetch(base + css, { headers: { "accept-encoding": "br, gzip" } });
    assert.equal(r.headers.get("content-encoding"), "br");
    assert.match(r.headers.get("cache-control") ?? "", /immutable/);
    const etag = r.headers.get("etag")!;
    assert.equal((await fetch(base + "/site/site.css", { headers: { "if-none-match": etag } })).status, 304);
    assert.equal((await fetch(base + "/site/site.css")).headers.get("cache-control"), "no-cache", "版の無いアドレスは毎回確かめる");
    const three = /"three": "([^"]+)"/.exec(html)![1];
    const t = await fetch(base + three, { headers: { "accept-encoding": "gzip" } });
    assert.equal(t.status, 200);
    assert.equal(t.headers.get("content-encoding"), "gzip");
    assert.match(t.headers.get("cache-control") ?? "", /immutable/);
    // 3D は圧縮し、ETag で読み直しを省く
    const pubId = await publishOne(base);
    const m = await fetch(`${base}/library/${pubId}/model.glb`, { headers: { "accept-encoding": "gzip" } });
    assert.equal(m.headers.get("cache-control"), "no-cache");
    assert.equal((await fetch(`${base}/library/${pubId}/model.glb`, { headers: { "if-none-match": m.headers.get("etag")! } })).status, 304);
  });
});

test("search engines: robots.txt keeps private pages out, the sitemap lists live inventions", async () => {
  await withServer(async (base) => {
    const pubId = await publishOne(base);
    const robots = await (await get(base, "/robots.txt")).text();
    assert.match(robots, /Disallow: \/api\//);
    assert.match(robots, /Disallow: \/me/);
    assert.match(robots, new RegExp(`Sitemap: ${base}/sitemap.xml`));
    const map = await (await get(base, "/sitemap.xml")).text();
    assert.match(map, new RegExp(`<loc>${base}/inventions/${pubId}</loc>`));
    assert.match(map, new RegExp(`<loc>${base}/inventions</loc>`));
  });
});

test("wants and contract questions: only signed-in people press want; the creator's own press is not counted; operators see questions", async () => {
  await withServer(async (base, store) => {
    const pubId = await publishOne(base);
    const creator = await creatorCookie(base);
    let r = await post(base, `/api/library/${pubId}/want`, {}, { cookie: creator });
    assert.deepEqual(await r.json(), { added: false, own: true, wants: 0, wantsVr: 0, wantsSite: 0 }, "自分の発明は数えない");
    const dev = await signupVerified(base);
    r = await post(base, `/api/library/${pubId}/want`, {}, { cookie: dev });
    assert.equal((await r.json() as { wantsSite: number }).wantsSite, 1);
    assert.equal(((await (await get(base, `/library/${pubId}`)).json()) as { wantsSite: number }).wantsSite, 1);
    // 検討中は取り消せる
    await post(base, `/api/library/${pubId}/consider`, {}, { cookie: dev });
    r = await post(base, `/api/library/${pubId}/consider/cancel`, {}, { cookie: dev });
    assert.deepEqual(await r.json(), { status: "open", considering: false });
    // 契約の相談：当事者だけが送れ、運営が読む
    const { threadId } = await (await post(base, `/api/library/${pubId}/adopt`, ADOPT, { cookie: dev })).json() as { threadId: string };
    assert.equal((await post(base, `/api/threads/${threadId}/consult`, { text: "" }, { cookie: dev })).status, 400);
    assert.equal((await post(base, `/api/threads/${threadId}/consult`, { text: "製品化の条件を相談したい" }, { cookie: dev })).status, 201);
    store.members.createOperator({ name: "運営", email: "ops@example.jp", password: "operator-pass" });
    const op = sid(await post(base, "/api/login", { email: "ops@example.jp", password: "operator-pass" }));
    const c = await (await get(base, "/api/admin/consults", op)).json() as { items: { fromName: string; text: string }[] };
    assert.deepEqual([c.items[0].fromName, c.items[0].text], ["山田 花", "製品化の条件を相談したい"]);
    assert.equal((await get(base, "/api/admin/consults", dev)).status, 403);
    // 運営が対応した印を付ける・外す（開発者は付けられない）
    const cid = (c.items[0] as unknown as { id: string }).id;
    assert.equal((await post(base, `/api/admin/consults/${cid}/handled`, { done: true }, { cookie: dev })).status, 403);
    assert.ok(((await (await post(base, `/api/admin/consults/${cid}/handled`, { done: true }, { cookie: op })).json()) as { handledAt: string | null }).handledAt);
    assert.ok(store.consults()[0].handledAt);
    assert.equal(((await (await post(base, `/api/admin/consults/${cid}/handled`, { done: false }, { cookie: op })).json()) as { handledAt: string | null }).handledAt, null);
    // やりとりの相手から見た「返事待ち」
    const t = await (await get(base, `/api/threads/${threadId}`, dev)).json() as { turn: string; purpose: string };
    assert.deepEqual([t.turn, t.purpose], ["partner", "research"]);
  });
});

test("cad: STEP and closed STL are for the same people as the details; versions without positions say so", { timeout: 120_000 }, async () => {
  await withServer(async (base) => {
    const old = await publishOne(base);
    assert.equal((await get(base, `/api/library/${old}/model.step`)).status, 401, "ログインしていない人は取り出せない");
    const dev = await signupVerified(base);
    const page = await (await get(base, `/api/library/${old}`, dev)).json() as { cad: boolean };
    assert.equal(page.cad, false, "前の公開（形と位置の記録が無い）");
    assert.equal((await (await get(base, `/api/library/${old}/model.stl`, dev)).json() as { code: string }).code, "no_cad");

    // 形と位置のある公開（アプリの PublicationBuilder と同じ欄）
    const pub = publication();
    pub.invention.id = "rain-cad";
    const place: Record<string, [string, number[], string?]> = {
      core: ["cylinder", [0, 1.9, 0]], shield: ["dome", [0, 2.0, 0]], eye: ["sphere", [0.1, 1.9, 0.1]], gyro: ["box", [0, 1.85, -0.1]],
    };
    for (const p of pub.invention.parts) if (place[p.id]) { p.shapeId = place[p.id][0]; p.positionM = place[p.id][1]; }
    const id = (await (await post(base, "/library", { publication: pub, glbBase64: tinyGlb().toString("base64") }, { "x-ilab-creator": KEY_A })).json() as { id: string }).id;
    assert.equal((await (await get(base, `/api/library/${id}`, dev)).json() as { cad: boolean }).cad, true);
    const stl = await get(base, `/api/library/${id}/model.stl`, dev);
    assert.equal(stl.status, 200);
    assert.match(stl.headers.get("content-disposition") ?? "", /attachment; filename="p-[a-z0-9]+-rev\d+\.stl"/);
    const buf = Buffer.from(await stl.arrayBuffer());
    assert.equal(buf.length, 84 + buf.readUInt32LE(80) * 50);
    const step = await get(base, `/api/library/${id}/model.step`, dev);
    assert.equal(step.status, 200);
    const text = await step.text();
    assert.equal((text.match(/MANIFOLD_SOLID_BREP/g) ?? []).length, 4, "仮定の部品は入れず、設計の 4 部品");
    // ほかの発案者は、詳しい内容と同じく取り出せない
    const KEY_B = "questB-0123456789abcdef";
    await post(base, "/library", { publication: publication(), glbBase64: tinyGlb().toString("base64") }, { "x-ilab-creator": KEY_B });
    const { code } = await (await post(base, "/library/pair", {}, { "x-ilab-creator": KEY_B })).json() as { code: string };
    const other = sid(await post(base, "/api/pair", { code }));
    assert.equal((await get(base, `/api/library/${id}/model.step`, other)).status, 403);
    // 公開した発案者は取り出せる
    assert.equal((await get(base, `/api/library/${id}/model.stl`, await creatorCookie(base))).status, 200);
  });
});
