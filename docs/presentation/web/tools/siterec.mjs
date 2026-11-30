// 発表スライド 12〜14 枚目の動画：IMPOSSIBLE LIBRARY（録画用の写しのサイト 8798）をヘッドレス Chrome で操作して、1 コマずつ撮る。
// ページの時間（performance.now・Date・requestAnimationFrame・タイマー・CSS の動き）をこちらで 1/30 秒ずつ進めてから撮るので、
// 撮るのが遅くても、動画の動きはなめらか。マウスの矢印はページに重ねて描く（ヘッドレスでは矢印が写らないため）。
//   node siterec.mjs <出力フォルダ> <lib-find|lib-check|lib-adopt> <発明のID> [--every N]
import { Browser, sleep } from "file:///C:/Users/swgb1/.claude/skills/design-taste-frontend/scripts/lib/cdp.mjs";
import { mkdirSync, rmSync, writeFileSync } from "node:fs";

const [OUT, CLIP, PUB] = process.argv.slice(2);
const EVERY = process.argv.includes("--every") ? Number(process.argv[process.argv.indexOf("--every") + 1]) : 1;
const BASE = "http://127.0.0.1:8798";
const W = 1920, H = 772, DSF = 2100 / 1920, FPS = 30, DT = 1000 / FPS;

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
const errors = [];
b.on(p.sessionId, "Runtime.consoleAPICalled", (e) => { if (e.type === "error") errors.push(e.args?.map((x) => x.value ?? x.description).join(" ").slice(0, 200)); });

let recording = false, frame = 0, tick = 0;
const dir = `${OUT}/${CLIP}/0`;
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

async function login() {
  const st = await p.eval(`fetch("/api/login", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ email: "nonomura@sample.invalid", password: "mihon-2026" }) }).then((r) => r.status)`);
  if (st !== 200) throw new Error("login " + st);
}

function begin() { rmSync(dir, { recursive: true, force: true }); mkdirSync(dir, { recursive: true }); recording = true; frame = 0; tick = 0; }

try {
  await nav(`${BASE}/`);
  if (CLIP === "lib-find") {
    await p.eval(`fetch("/api/logout", { method: "POST" }).then((r) => r.status)`);
    await nav(`${BASE}/`, { settle: 1.2 });
    begin();
    await sec(1.1);
    // 新しく公開された発明へ
    const card = await rect("section.newest a", "詳しく見る");
    const top = await p.eval(`document.querySelector("section.newest").getBoundingClientRect().top + scrollY`);
    const cardBox = await p.eval(`(() => { const a = [...document.querySelectorAll("section.newest a")].find((x) => x.textContent.includes("詳しく見る")); let e = a; while (e && e.parentElement && e.getBoundingClientRect().height < 300) e = e.parentElement; const b = e.getBoundingClientRect(); return { top: b.top + scrollY, h: b.height }; })()`);
    const target = Math.round(cardBox.top - Math.max(12, (H - cardBox.h) / 2));
    console.log("newest top", top, "card", JSON.stringify(cardBox), "scroll to", target);
    await scrollTo(target, 1.7);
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
    await sec(1.4);
    const v = await rect("canvas");
    await moveTo(v.x + v.w * 0.05, v.y, 0.7);
    await sec(0.2);
    await drag(Math.round(v.w * 0.32), -20, 1.8);
    await sec(1.2);
  } else if (CLIP === "lib-check") {
    await login();
    await nav(`${BASE}/inventions/${PUB}`, { settle: 3 });
    for (let i = 0; i < 20 && await p.eval(`document.body.textContent.includes("図を作っています")`); i++) { await sleep(400); await sec(0.2); }
    begin();
    await sec(1.0);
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
  } else if (CLIP === "lib-adopt") {
    await login();
    await nav(`${BASE}/inventions/${PUB}`, { settle: 2.5 });
    const act = await rect("button", "採用する");
    await p.eval(`window.scrollTo({ top: ${Math.max(0, Math.round(act.top - H * 0.62))}, behavior: "instant" })`);
    await sec(0.3);
    begin();
    await sec(0.9);
    let a = await rect("button", "採用する");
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
  }
  recording = false;
  console.log("frames", frame, "errors", JSON.stringify(errors.slice(0, 5)), "console", JSON.stringify(p.consoleErrors.slice(0, 5)));
} finally {
  await b.close();
}
