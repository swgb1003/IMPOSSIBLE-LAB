// 発表スライドの IMPOSSIBLE LIBRARY の動画（1 本）：録画用の写しのサイト 8798 をヘッドレス Chrome で操作して、1 コマずつ撮る。
// 工程は 見つける（find）→ 確かめる（check）→ 今の価格を調べる（price：Yahoo!ショッピングの商品ページまで）→ 採用する（adopt）。
// 場面が飛ぶ所（ログイン・別のサイトへ移る所）で区切り lib/00, lib/01, … を変え、動画にするときに重ねてつなぐ。工程の終わりは lib-chapters.json。
// ページの時間（performance.now・Date・requestAnimationFrame・タイマー・CSS の動き）をこちらで 1/30 秒ずつ進めてから撮るので、
// 撮るのが遅くても、動画の動きはなめらか。マウスの矢印はページに重ねて描く（ヘッドレスでは矢印が写らないため）。
// --talk を付けると、採用のあとに やりとり（talk：開発者が発案者に書いて送る）→ 返事（reply：発案者がお知らせから開いて返事を送る）も撮る
// （発案者のログインは、写しに入れるときに import-pub.ts の --creator-login で付けておく。既定は aoi@sample.invalid）。
//   node siterec.mjs <出力フォルダ> <発明のID> [--every N] [--only find,price] [--base http://127.0.0.1:8798] [--model 品番の名前] [--talk] [--creator メール]
import { Browser, sleep } from "file:///C:/Users/swgb1/.claude/skills/design-taste-frontend/scripts/lib/cdp.mjs";
import { mkdirSync, rmSync, writeFileSync } from "node:fs";

const [OUT, PUB] = process.argv.slice(2);
const EVERY = process.argv.includes("--every") ? Number(process.argv[process.argv.indexOf("--every") + 1]) : 1;
const opt = (k) => (process.argv.includes(k) ? process.argv[process.argv.indexOf(k) + 1] : null);
const ONLY = opt("--only")?.split(",") ?? null;
/** 編集の場面で選んだ品番（この品番の今の価格を調べる）。 */
const MODEL = opt("--model") ?? "小型カメラ";
const BASE = opt("--base") ?? "http://127.0.0.1:8798";
const TALK = process.argv.includes("--talk");
const CREATOR = opt("--creator") ?? "aoi@sample.invalid";
// どれも 2100×844 の動画にする。見つける・採用の場面は画面の幅 1920 px（試作品の 3D と名前、採用の画面が一度に入る）、
// 字を読ませる 確かめる・価格 の場面は 1440 px（ノートパソコンの大きさ。字が 3 割大きく写る）。切り替えは場面が変わる所
let W = 1920, H = 772, DSF = 2100 / 1920;
const FPS = 30, DT = 1000 / FPS;
async function setWidth(w) {
  W = w; H = Math.round(w * 844 / 2100); DSF = 2100 / w;
  await p.setViewport({ width: W, height: H, dsf: DSF, mobile: false });
  mouse.x = W + 40; mouse.y = H * 0.7;
}

// ---- ページの時間をこちらで進める ----
const VCLOCK = `(() => {
  const realRaf = window.requestAnimationFrame.bind(window), realNow = performance.now.bind(performance);
  let vt = realNow();
  const dateOffset = Date.now() - vt;
  let rafQ = new Map(), rafId = 0, timers = new Map(), tid = 100000;
  performance.now = () => vt;
  const RD = Date;
  function VDate(...a) { if (!new.target) return new RD(dateOffset + vt).toString(); return a.length ? new RD(...a) : new RD(dateOffset + vt); }
  VDate.prototype = RD.prototype; VDate.now = () => dateOffset + vt; VDate.parse = RD.parse; VDate.UTC = RD.UTC;
  window.Date = VDate;
  window.requestAnimationFrame = (cb) => { const id = ++rafId; rafQ.set(id, cb); return id; };
  window.cancelAnimationFrame = (id) => { rafQ.delete(id); };
  window.setTimeout = (f, ms = 0, ...a) => { const id = ++tid; timers.set(id, { at: vt + Math.max(0, +ms || 0), f, a, iv: 0 }); return id; };
  window.setInterval = (f, ms = 0, ...a) => { const id = ++tid; const iv = Math.max(4, +ms || 0); timers.set(id, { at: vt + iv, f, a, iv }); return id; };
  window.clearTimeout = window.clearInterval = (id) => { timers.delete(id); };
  const anim = new WeakMap();
  window.__vstep = (dt) => {
    const end = vt + dt;
    for (let guard = 0; guard < 2000; guard++) {
      let next = null, nid = 0;
      for (const [id, t] of timers) if (t.at <= end && (!next || t.at < next.at)) { next = t; nid = id; }
      if (!next) break;
      vt = Math.max(vt, next.at);
      if (next.iv) next.at += next.iv; else timers.delete(nid);
      try { typeof next.f === "function" ? next.f(...next.a) : (0, eval)(next.f); } catch (e) { console.error(e); }
    }
    vt = end;
    for (const a of document.getAnimations()) {
      let s = anim.get(a);
      const css = typeof CSSAnimation !== "undefined" && a instanceof CSSAnimation;
      const tr = typeof CSSTransition !== "undefined" && a instanceof CSSTransition;
      if (!s) {
        // ページが自分で止めている動き（スクリプトの動き）は、ページに任せる。動き出したら引き取る
        if (!css && !tr && a.playState !== "running") continue;
        s = { t: a.currentTime ?? 0 }; anim.set(a, s);
      }
      if (a.playState === "running") { try { a.pause(); } catch {} }
      // CSS の animation-play-state: paused のものは進めない（見えていないあいだ止めるカルーセルなど）
      if (css && a.effect && a.effect.target) {
        const cs = getComputedStyle(a.effect.target, a.effect.pseudoElement || null);
        const names = cs.animationName.split(",").map((x) => x.trim()), states = cs.animationPlayState.split(",").map((x) => x.trim());
        const i = Math.max(0, names.indexOf(a.animationName));
        if ((states[i % states.length] || "running") === "paused") continue;
      }
      s.t += dt;
      try { a.currentTime = s.t; } catch {}
    }
    const q = rafQ; rafQ = new Map();
    for (const cb of q.values()) { try { cb(vt); } catch (e) { console.error(e); } }
    return new Promise((r) => realRaf(() => realRaf(() => r(true))));
  };
})();`;

// ---- マウスの矢印と、押したときの輪（いちばん上の層に置く。ダイアログが開いたら上に出し直す） ----
const CURSOR = `(() => {
  const place = (c, x, y) => { c.style.transform = "translate(" + (x - 3) + "px," + (y - 2) + "px)"; };
  const mk = () => {
    if (document.getElementById("__rc")) return;
    const c = document.createElement("div");
    c.id = "__rc"; c.setAttribute("popover", "manual");
    c.style.cssText = "position:fixed;inset:auto;left:0;top:0;margin:0;padding:0;border:0;background:transparent;overflow:visible;pointer-events:none;width:24px;height:30px";
    c.innerHTML = '<span id="__rr" style="position:absolute;left:-15px;top:-16px;width:36px;height:36px;border-radius:50%;border:2px solid rgba(255,255,255,.9);opacity:0;box-sizing:border-box"></span>'
      + '<svg width="24" height="30" viewBox="0 0 24 30" style="display:block;position:relative;filter:drop-shadow(0 1px 1.5px rgba(0,0,0,.5))"><path d="M3 2.5 L3 23.5 L8.6 18.3 L12.4 26.6 L16.2 24.9 L12.5 16.8 L20 16.8 Z" fill="#fff" stroke="#111" stroke-width="1.5" stroke-linejoin="round"/></svg>';
    document.documentElement.appendChild(c);
    try { c.showPopover(); } catch {}
    place(c, +(sessionStorage.getItem("__rx") ?? -60), +(sessionStorage.getItem("__ry") ?? -60));
  };
  addEventListener("mousemove", (e) => { sessionStorage.setItem("__rx", e.clientX); sessionStorage.setItem("__ry", e.clientY); const c = document.getElementById("__rc"); if (c) place(c, e.clientX, e.clientY); }, true);
  addEventListener("mousedown", () => { const r = document.getElementById("__rr"); if (r) r.animate([{ opacity: 0.95, transform: "scale(.45)" }, { opacity: 0, transform: "scale(1.15)" }], { duration: 420, easing: "cubic-bezier(.2,.7,.3,1)" }); }, true);
  new MutationObserver(() => { const c = document.getElementById("__rc"); if (c) { try { c.hidePopover(); c.showPopover(); } catch {} } }).observe(document, { subtree: true, attributes: true, attributeFilter: ["open"] });
  if (document.readyState === "loading") addEventListener("DOMContentLoaded", mk); else mk();
})();`;

const ease = (x) => x * x * x * (x * (x * 6 - 15) + 10);

const b = await Browser.launch({ width: W, height: H });
const p = await b.newPage({ width: W, height: H, dsf: DSF });
await p.send("Page.addScriptToEvaluateOnNewDocument", { source: VCLOCK + CURSOR });
// ヘッドレスの印（HeadlessChrome）を外す（Yahoo!ショッピングの商品ページを、ふつうの Chrome と同じに出すため）
{
  const ua = await p.eval("navigator.userAgent");
  await p.send("Network.enable", {});
  await p.send("Network.setUserAgentOverride", { userAgent: ua.replace("HeadlessChrome", "Chrome"), acceptLanguage: "ja-JP,ja" });
}
const errors = [];
b.on(p.sessionId, "Runtime.consoleAPICalled", (e) => { if (e.type === "error") errors.push(e.args?.map((x) => x.value ?? x.description).join(" ").slice(0, 200)); });

let recording = false, frame = 0, tick = 0, seg = -1, dir = null;
const marks = [];
const mouse = { x: W + 40, y: H * 0.7 };

async function step(n = 1) {
  for (let i = 0; i < n; i++) {
    try { await p.eval(`window.__vstep ? window.__vstep(${DT}) : true`); } catch { await sleep(100); } // ページの切り替わりの途中
    if (!recording) continue;
    if (tick++ % EVERY !== 0) continue;
    const { data } = await p.send("Page.captureScreenshot", { format: "jpeg", quality: 93, captureBeyondViewport: false }, 60000);
    writeFileSync(`${dir}/f_${String(frame++).padStart(5, "0")}.jpg`, Buffer.from(data, "base64"));
  }
}
const sec = (s) => step(Math.round(s * FPS));

async function nav(url, { settle = 0 } = {}) {
  let off;
  const loaded = new Promise((r) => { off = b.on(p.sessionId, "Page.loadEventFired", () => r()); });
  await p.send("Page.navigate", { url });
  await Promise.race([loaded, sleep(20000)]);
  off();
  await sleep(300);
  await p.send("Input.dispatchMouseEvent", { type: "mouseMoved", x: mouse.x, y: mouse.y });
  if (settle) await sec(settle);
}

async function moveTo(x, y, s = 0.7) {
  const x0 = mouse.x, y0 = mouse.y, n = Math.max(1, Math.round(s * FPS));
  // 少しだけ弧を描いて動かす（まっすぐだと機械的に見える）
  const bend = Math.min(40, Math.hypot(x - x0, y - y0) * 0.08);
  for (let i = 1; i <= n; i++) {
    const u = ease(i / n);
    mouse.x = x0 + (x - x0) * u + Math.sin(Math.PI * u) * bend * 0.5;
    mouse.y = y0 + (y - y0) * u - Math.sin(Math.PI * u) * bend;
    await p.send("Input.dispatchMouseEvent", { type: "mouseMoved", x: mouse.x, y: mouse.y });
    await step();
  }
}

async function click({ hold = 0.12 } = {}) {
  await p.send("Input.dispatchMouseEvent", { type: "mousePressed", x: mouse.x, y: mouse.y, button: "left", buttons: 1, clickCount: 1 });
  await sec(hold);
  await p.send("Input.dispatchMouseEvent", { type: "mouseReleased", x: mouse.x, y: mouse.y, button: "left", buttons: 0, clickCount: 1 });
  await step();
}

async function drag(dx, dy, s) {
  await p.send("Input.dispatchMouseEvent", { type: "mousePressed", x: mouse.x, y: mouse.y, button: "left", buttons: 1, clickCount: 1 });
  const x0 = mouse.x, y0 = mouse.y, n = Math.round(s * FPS);
  for (let i = 1; i <= n; i++) {
    const u = ease(i / n);
    mouse.x = x0 + dx * u; mouse.y = y0 + dy * u;
    await p.send("Input.dispatchMouseEvent", { type: "mouseMoved", x: mouse.x, y: mouse.y, button: "left", buttons: 1 });
    await step();
  }
  await p.send("Input.dispatchMouseEvent", { type: "mouseReleased", x: mouse.x, y: mouse.y, button: "left", buttons: 0, clickCount: 1 });
  await step();
}

async function scrollTo(y, s = 1.4) {
  const y0 = await p.eval("scrollY"), n = Math.max(1, Math.round(s * FPS));
  for (let i = 1; i <= n; i++) {
    await p.eval(`window.scrollTo({ top: ${Math.round(y0 + (y - y0) * ease(i / n))}, behavior: "instant" })`);
    await step();
  }
}

/** 要素の画面上の四角（CSS の px）。sel は CSS セレクター、text があればその文字を持つ要素。 */
async function rect(sel, text) {
  const r = await p.eval(`(() => { const els = [...document.querySelectorAll(${JSON.stringify(sel)})].filter((e) => e.offsetParent !== null || e.getClientRects().length);
    const e = ${text ? `els.find((x) => x.textContent.trim().includes(${JSON.stringify(text)}))` : "els[0]"};
    if (!e) return null; const b = e.getBoundingClientRect(); return { x: b.left + b.width / 2, y: b.top + b.height / 2, top: b.top + scrollY, left: b.left, w: b.width, h: b.height }; })()`);
  if (!r) throw new Error(`not found: ${sel} ${text ?? ""}`);
  return r;
}

async function typeText(t, perChar = 2) {
  for (const ch of t) { await p.send("Input.insertText", { text: ch }); await step(perChar); }
}

async function login(email = "nonomura@sample.invalid") {
  const st = await p.eval(`fetch("/api/login", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ email: ${JSON.stringify(email)}, password: "mihon-2026" }) }).then((r) => r.status)`);
  if (st !== 200) throw new Error("login " + st);
}

/** やりとりの画面で、書く欄の下が画面の下に来るまで下げ、書いて「送る」を押し、送った言葉が出るまで待つ。 */
async function writeAndSend(text) {
  const form = await rect("form.compose");
  await scrollTo(Math.max(0, Math.round(form.top + form.h - H + 16)), 1.2);
  await sec(0.6);
  const ta = await rect("form.compose textarea");
  await moveTo(ta.x - ta.w * 0.25, ta.y, 0.7);
  await click();
  await sec(0.3);
  await typeText(text, 2);
  await sec(0.6);
  const send = await rect("form.compose button", "送る");
  await moveTo(send.x, send.y, 0.6);
  await sec(0.25);
  await click();
  await until(`(document.querySelector('[data-slot="msgs"]')?.textContent || "").includes(${JSON.stringify(text.slice(0, 12))})`, 10, "message sent");
  // 送った言葉が書く欄の上に見えるように、もう一度下げる
  const f2 = await rect("form.compose");
  await scrollTo(Math.max(0, Math.round(f2.top + f2.h - H + 16)), 0.6);
}

/** 新しい区切りを始める（chapter はこの区切りが属する工程。--only で選ぶ名前）。 */
function begin(chapter) {
  seg++;
  frame = 0; tick = 0;
  if (ONLY && !ONLY.includes(chapter)) { recording = false; console.log("skip", chapter, seg); return; }
  dir = `${OUT}/lib/${String(seg).padStart(2, "0")}`;
  rmSync(dir, { recursive: true, force: true }); mkdirSync(dir, { recursive: true }); recording = true;
  console.log("begin", chapter, seg);
}
function end() { if (recording) console.log("end", seg, "frames", frame); recording = false; }
/** 工程の終わり（スライドで、ここで動画を止める）。 */
function mark(key) { if (recording) { marks.push({ key, seg, frame }); console.log("mark", key, seg, frame); } }

/** cond が満ちるまで、ページの時間を進めながら待つ（実際のネットのやりとりを待つ間も、撮るなら撮る）。 */
async function until(cond, sec, what) {
  for (let i = 0; i < sec * FPS; i++) { if (await p.eval(cond)) return; await step(); await sleep(15); }
  throw new Error("timeout: " + what);
}

try {
  await nav(`${BASE}/`);
  // ========== 見つける：新しく公開された発明から開いて、3D を回す（ログインしていない人） ==========
  {
    await p.eval(`fetch("/api/logout", { method: "POST" }).then((r) => r.status)`);
    await nav(`${BASE}/`, { settle: 1.2 });
    begin("find");
    await sec(1.1);
    const cardBox = await p.eval(`(() => { const a = [...document.querySelectorAll("section.newest a")].find((x) => x.textContent.includes("詳しく見る")); let e = a; while (e && e.parentElement && e.getBoundingClientRect().height < 300) e = e.parentElement; const b = e.getBoundingClientRect(); return { top: b.top + scrollY, h: b.height }; })()`);
    await scrollTo(Math.round(cardBox.top - Math.max(12, (H - cardBox.h) / 2)), 1.7);
    await sec(0.7);
    const more = await rect("section.newest a", "詳しく見る");
    await moveTo(more.x, more.y, 0.8);
    await sec(0.35);
    const navDone = new Promise((r) => { const off = b.on(p.sessionId, "Page.loadEventFired", () => { off(); r(); }); setTimeout(r, 15000); });
    await click();
    await navDone;
    await sleep(300);
    const path = await p.eval("location.pathname");
    if (!path.endsWith(PUB)) { console.log("clicked into", path, "-> going to", PUB); await nav(`${BASE}/inventions/${PUB}`); }
    else await p.send("Input.dispatchMouseEvent", { type: "mouseMoved", x: mouse.x, y: mouse.y });
    await sec(1.0);
    const v = await rect("canvas");
    console.log("canvas", JSON.stringify(v));
    await moveTo(v.x + v.w * 0.05, v.y, 0.7);
    await sec(0.2);
    await drag(Math.round(v.w * 0.32), -20, 1.8);
    await sec(1.2);
    mark("find");
    await sec(0.6);
    end();
  }
  // ========== 確かめる：開発者として登録してログインすると、実験の数字・図面・部品表と推定価格まで見られる ==========
  await setWidth(1440);
  await login();
  await nav(`${BASE}/inventions/${PUB}`, { settle: 3 });
  for (let i = 0; i < 20 && await p.eval(`document.body.textContent.includes("図を作っています")`); i++) { await sleep(400); await sec(0.2); }
  // 動画の画面は低い（1440×579）ので、ページの上のままだと、縦に長い 3D の欄の真ん中にある試作品の下が切れる。
  // 名前と試作品の全体が入るところまで少し下げてから撮り始める（試作品は欄の真ん中に立つ。下に 40 px ほどの余白）
  const stageY = await p.eval(`(() => { const s = document.querySelector("[data-slot=board-first] .stage").getBoundingClientRect(); return Math.max(0, Math.round(s.top + scrollY + s.height / 2 + 125 - innerHeight)); })()`);
  await p.eval(`window.scrollTo({ top: ${stageY}, behavior: "instant" })`);
  console.log("check scroll", stageY);
  await sec(0.5);
  begin("check");
  await sec(1.8); // 試作品の全体を見せてから下へ（重ねてつなぐ 0.5 秒のあと、1 秒ほど止めて見せる）
  const spec = await rect("[data-slot=board-spec]");
  await scrollTo(spec.top - 70, 1.4);
  await sec(1.6);
  const dxf = await rect("button", "三面図");
  await moveTo(dxf.x, dxf.y, 0.8);
  await sec(0.9);
  const exp = await rect("[data-slot=board-exp]");
  await scrollTo(exp.top - 70, 1.2);
  await sec(1.5);
  const parts = await rect("[data-slot=board-parts]");
  await scrollTo(parts.top - 70, 1.2);
  await sec(1.0);
  const price = await rect("[data-slot=board-parts] th, [data-slot=board-parts] td, [data-slot=board-parts] span", "推定価格");
  await moveTo(price.x, price.y + 40, 0.8);
  await sec(1.4);
  mark("check");
  // ========== 今の価格を調べる：選んだ品番の Yahoo!ショッピングの今の価格を出し、商品ページで価格を見る ==========
  {
    // 品番の行の「今の価格を見る」へ（行が画面の上から 3 割あたりに来るように）
    const rowOf = `[...document.querySelectorAll("[data-slot=board-parts] tr")].find((r) => r.textContent.includes(${JSON.stringify(MODEL)}))`;
    const row = await p.eval(`(() => { const s = ${rowOf}; if (!s) return null; const b = s.getBoundingClientRect(); return { top: b.top + scrollY }; })()`);
    if (!row) throw new Error("no part row with model " + MODEL);
    await scrollTo(Math.round(row.top - H * 0.3), 1.0);
    await sec(0.4);
    const pb = await p.eval(`(() => { const e = (${rowOf})?.querySelector("button.txt"); if (!e) return null; const b = e.getBoundingClientRect(); return { x: b.left + b.width / 2, y: b.top + b.height / 2 }; })()`);
    if (!pb) throw new Error("no price button");
    await moveTo(pb.x, pb.y, 0.8);
    await sec(0.35);
    await click();
    // Yahoo!ショッピングから引くあいだ（実際のやりとり）も撮る
    await until(`!!document.querySelector(".price-list li a") || /取れません|混み合|設定すると/.test(document.querySelector(".price-row:not(.closed)")?.textContent || "")`, 20, "prices");
    if (!(await p.eval(`!!document.querySelector(".price-list li a")`))) throw new Error("prices failed: " + await p.eval(`document.querySelector(".price-row:not(.closed)")?.textContent`));
    await sec(0.8);
    const box = await rect(".prices");
    if (box.y + box.h / 2 > H * 0.72) await scrollTo(Math.round(box.top - H * 0.28), 0.9);
    await sec(0.4);
    const first = await rect(".price-list li .num");
    await moveTo(first.x + 30, first.y + 14, 0.8);
    await sec(1.2);
    const link = await rect(".price-list li a");
    await moveTo(link.x - link.w * 0.25, link.y, 0.7);
    await sec(0.4);
    console.log("item", await p.eval(`document.querySelector(".price-list li a").href`));
    // 新しいタブではなく同じ画面で開く（録画は 1 つの画面だけ撮るため。見た目は変わらない）
    await p.eval(`document.querySelectorAll(".price-list a").forEach((a) => a.removeAttribute("target"))`);
    const loaded = new Promise((r) => { const off = b.on(p.sessionId, "Page.loadEventFired", () => { off(); r(); }); setTimeout(r, 30000); });
    await click();
    end();
    await loaded;
    await sleep(500);
    await p.send("Input.dispatchMouseEvent", { type: "mouseMoved", x: mouse.x, y: mouse.y });
    const host = await p.eval("location.hostname");
    if (!host.endsWith("yahoo.co.jp")) throw new Error("not on yahoo: " + host);
    await sec(1.5); // 撮らずに、ページの動きを落ち着かせる
    begin("price");
    await sec(1.0);
    // 右下に出るクーポンの案内を閉じる（出ていなければそのまま）
    const close = await p.eval(`(() => { const e = [...document.querySelectorAll("button[aria-label='閉じる']")].find((x) => x.getBoundingClientRect().width > 0); if (!e) return null; const r = e.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 }; })()`);
    if (close) { await moveTo(close.x, close.y, 0.9); await sec(0.3); await click(); await sec(0.6); }
    // いちばん大きく出ている価格（商品の価格）を、画面の真ん中あたりに出して指す
    const findYen = `(() => {
      let best = null;
      for (const e of document.querySelectorAll("body *")) {
        if (e.children.length > 2) continue;
        const t = (e.textContent || "").replace(/\s/g, "");
        if (!/^[0-9,]+円$/.test(t)) continue;
        const r = e.getBoundingClientRect();
        if (!r.width || r.top + scrollY > 2000) continue;
        const fs = parseFloat(getComputedStyle(e).fontSize);
        if (!best || fs > best.fs) best = { fs, t, x: r.left, y: r.top, top: r.top + scrollY, w: r.width, h: r.height };
      }
      return best;
    })()`;
    let yen = await p.eval(findYen);
    console.log("yahoo price", JSON.stringify(yen));
    if (yen) {
      if (yen.y < H * 0.25 || yen.y > H * 0.7) { await scrollTo(Math.max(0, Math.round(yen.top - H * 0.45)), 1.2); await sec(0.3); yen = await p.eval(findYen); }
      await moveTo(yen.x + yen.w + 24, yen.y + yen.h * 0.6, 1.0);
      await sec(2.6);
    } else await sec(3.0);
    mark("price");
    await sec(0.6);
    end();
  }
  // ========== 採用する：目的と理由を書いて採用し、発案者とのやりとりを開く ==========
  {
    await setWidth(1920);
    await nav(`${BASE}/inventions/${PUB}`, { settle: 2.5 });
    const act = await rect("button", "採用する");
    await p.eval(`window.scrollTo({ top: ${Math.max(0, Math.round(act.top - H * 0.62))}, behavior: "instant" })`);
    await sec(0.3);
    begin("adopt");
    await sec(0.9);
    const a = await rect("button", "採用する");
    await moveTo(a.x, a.y, 0.8);
    await sec(0.3);
    await click();
    await sec(0.9);
    const radio = await rect("dialog label", "製品化を検討する");
    await moveTo(radio.x, radio.y, 0.7);
    await click();
    await sec(0.3);
    const ta = await rect("dialog textarea");
    await moveTo(ta.x - ta.w * 0.2, ta.y, 0.6);
    await click();
    await sec(0.2);
    await typeText("雨具を作って売っています。頭上に浮かぶ形は試したことがないので、製品にできるか一緒に考えたいです。", 2);
    await sec(0.6);
    const ok = await rect("dialog button", "採用する");
    await moveTo(ok.x, ok.y, 0.7);
    await sec(0.25);
    await click();
    await sec(1.4);
    const open = await rect("a", "やりとりを開く");
    await moveTo(open.x, open.y, 0.8);
    await sec(0.3);
    await click();
    await nav(await p.eval("location.href"));
    await sec(2.0);
    mark("adopt");
    await sec(0.4);
    end();
  }
  if (TALK) {
    const thread = await p.eval("location.pathname");
    if (!thread.startsWith("/messages/")) throw new Error("not on the thread page: " + thread);
    // ========== やりとり：開発者が、採用の理由の下に続けて発案者に書いて送る ==========
    await setWidth(1440);
    await nav(`${BASE}${thread}`, { settle: 1.5 });
    {
      const form = await rect("form.compose");
      await p.eval(`window.scrollTo({ top: ${Math.max(0, Math.round(form.top + form.h - H + 16 - H * 0.35))}, behavior: "instant" })`);
    }
    await sec(0.3);
    begin("talk");
    await sec(0.9);
    await writeAndSend("実験の数字を見ました。まず試作品を1つ作ってみたいので、打ち合わせの日を相談させてください。");
    await sec(1.8);
    mark("talk");
    await sec(0.4);
    end();
    // ========== 返事：発案者がログインし、お知らせから開いて返事を送る ==========
    await p.eval(`fetch("/api/logout", { method: "POST" }).then((r) => r.status)`);
    await nav(`${BASE}/`);
    await login(CREATOR);
    await nav(`${BASE}/notifications`, { settle: 1.5 });
    await until(`!!document.querySelector("[data-slot=list] a.th-item")`, 10, "notifications");
    begin("reply");
    await sec(1.2);
    const item = await p.eval(`(() => { const a = [...document.querySelectorAll("[data-slot=list] a.th-item")]; const e = a.find((x) => x.textContent.includes("返事が届きました")) || a.find((x) => x.textContent.includes("採用しました")); if (!e) return null; const b = e.querySelector("b").getBoundingClientRect(); return { x: b.left + Math.min(b.width * 0.4, 260), y: b.top + b.height / 2 }; })()`);
    if (!item) throw new Error("no notification");
    await moveTo(item.x, item.y, 0.9);
    await sec(0.4);
    const navDone = new Promise((r) => { const off = b.on(p.sessionId, "Page.loadEventFired", () => { off(); r(); }); setTimeout(r, 15000); });
    await click();
    await navDone;
    await sleep(300);
    await p.send("Input.dispatchMouseEvent", { type: "mouseMoved", x: mouse.x, y: mouse.y });
    await until(`!!document.querySelector("form.compose")`, 10, "thread page");
    await sec(1.2);
    await writeAndSend("ありがとうございます。ぜひお願いします。来週の平日の夕方なら、いつでも大丈夫です。");
    await sec(2.0);
    mark("reply");
    await sec(0.4);
    end();
  }
  writeFileSync(`${OUT}/lib-chapters.json`, JSON.stringify({ fps: FPS, preview: EVERY, marks }, null, 1));
  recording = false;
  console.log("done", "errors", JSON.stringify(errors.slice(0, 5)), "console", JSON.stringify(p.consoleErrors.slice(0, 5)));
} finally {
  await b.close();
}
