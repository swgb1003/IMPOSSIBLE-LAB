// 3D 以外のページの動き。ページ（または段）が変わるたびに activate(slide, step) を呼ぶ。
//   ・操作の録画のページ：上に操作の流れ（今の工程をオレンジ）と、今の工程の見出し。段 k で工程 k（段 0 は工程 1 の前）
//   ・数字（[data-count]）：0 から数え上げる
//   ・15 技術スタック：ロゴを入れ、下の層から順に積み上がる時間差を付ける（動き自体は deck.css）
//   ・16 システム構成図：区画の間に線を引き、段ごとに1つの依頼がたどる道を点が行き来する
//   ・17 決めた形：今の確かめごとに当たる設計の行を水色に
//   ・20 流れ：アイデアの点が LAB で確かめられて水色に、技術者に届いた点だけオレンジに
//   ・21 マネタイズ：道の上に段階を置く
import { STACK_ICONS } from "./stack-icons.js";

const SVGNS = "http://www.w3.org/2000/svg";
const ease = (x) => 1 - Math.pow(1 - Math.min(1, Math.max(0, x)), 3);
const FLOWS = { lab: ["頼む", "組み立てる", "編集する", "試用する", "実験する", "直す", "公開する"], library: ["見つける", "確かめる", "価格を調べる", "採用する"] };

export function setupExtras({ still = false, hold = null } = {}) {
  const raf = new Map();      // ページごとの動き（止めるため）
  const time0 = performance.now();
  const clock = () => (hold != null ? hold : (performance.now() - time0) / 1000);

  // ---- 操作の流れ ----
  for (const s of document.querySelectorAll(".s-video")) {
    const list = FLOWS[s.dataset.flow] ?? [];
    const ol = s.querySelector(".flow");
    list.forEach((name, i) => { const li = document.createElement("li"); li.textContent = name; if (i === 0) li.className = "on"; ol.append(li); });
  }

  // ---- 15 技術スタック：ロゴと時間差 ----
  // 層は下から 0.11 秒おきに着地し、層の中の項目は左から 0.045 秒おき
  const stack = document.querySelector(".s-stack");
  if (stack) {
    const layers = [...stack.querySelectorAll(".layer")];
    layers.forEach((layer, k) => {
      const base = 280 + (layers.length - 1 - k) * 110;
      layer.style.setProperty("--d", `${base}ms`);
      [...layer.querySelectorAll("li[data-icon]")].forEach((li, j) => {
        li.style.setProperty("--d", `${base + 80 + j * 45}ms`);
        mountIcon(li, li.classList.contains("mark") ? 38 : 40);
      });
    });
  }

  // ---- 16 システム構成図：区画・線・1つの依頼がたどる道 ----
  // 線は部品の置き場所から引く（字形が読み込まれたら引き直す）。段ごとに、通る道を点が行き来する
  const sys = document.querySelector(".s-sys");
  if (sys) {
    [...sys.querySelectorAll(".zone, .make")].forEach((z, i) => {
      const base = 150 + i * 140;
      z.style.setProperty("--d", `${base}ms`);
      [...z.querySelectorAll("[data-icon]")].forEach((el, j) => {
        el.style.setProperty("--d", `${base + 220 + j * 55}ms`);
        const h = el.matches(".z-h") ? 36 : el.closest(".mod, .make") ? 26 : 30;
        mountIcon(el, el.classList.contains("mark") ? h - 4 : h);
      });
    });
    const svg = sys.querySelector(".wires"), gw = svg.querySelector(".w"), gl = svg.querySelector(".legs");
    const dot = svg.querySelector(".dot"), pkt = sys.querySelector(".pkt");
    const el = (tag, attrs, parent) => { const n = document.createElementNS(SVGNS, tag); for (const [k, v] of Object.entries(attrs)) n.setAttribute(k, v); parent.append(n); return n; };
    // 線（id・明るくする段・描き始めの時間）
    const W = {};
    for (const [id, on, d] of [["usb", "123", 900], ["bus", "123", 1000], ["s-stt", "1", 1080], ["s-ai", "2", 1110], ["s-tts", "2", 1140], ["s-lib", "3", 1170],
      ["claude", "2", 1250], ["yahoo", "3", 1300], ["web", "3", 1340], ["make", "", 1150]]) {
      W[id] = el("path", { class: "wire", pathLength: "1", "data-on": on, style: `--d:${d}ms` }, gw);
    }
    const T = { usb: el("text", { class: "wl", "data-on": "123" }, gw), https: el("text", { class: "wl", "data-on": "2" }, gw) };
    T.usb.textContent = "USB"; T.https.textContent = "HTTPS";
    const legs = {};
    for (const id of ["q-stt", "q-ai", "q-tts", "q-lib", "ai-claude", "lib-yahoo", "lib-web"]) legs[id] = { p: el("path", {}, gl), L: 1 };

    const box = (n0) => {
      let x = 0, y = 0;
      for (let n = n0; n && n !== sys; n = n.offsetParent) { x += n.offsetLeft; y += n.offsetTop; }
      return { x, y, r: x + n0.offsetWidth, cy: y + n0.offsetHeight / 2 };
    };
    const build = () => {
      const Q = box(sys.querySelector(".z-quest")), P = box(sys.querySelector(".z-pc")), Nz = box(sys.querySelector(".z-net"));
      const M = {};
      for (const m of sys.querySelectorAll(".mod")) M[m.dataset.mod] = box(m);
      const C = box(sys.querySelector('[data-node="claude"] .z-n')), Y = box(sys.querySelector('[data-node="yahoo"] .z-n')), B = box(sys.querySelector('[data-node="web"]'));
      const ys = Object.values(M).map((m) => m.cy), top = Math.min(...ys), bot = Math.max(...ys);
      const busX = M.ai.x - 26, trunkY = Math.round((top + bot) / 2);
      const gap = Nz.x - P.r, xA = P.r + gap * 0.33, xL = P.r + gap * 0.6, end = (n) => n.x - 14;
      const pts = {
        usb: [[Q.r, trunkY], [busX, trunkY]],
        bus: [[busX, top], [busX, bot]],
        claude: [[M.ai.r, M.ai.cy], [xA, M.ai.cy], [xA, C.cy], [end(C), C.cy]],
        yahoo: [[M.lib.r, M.lib.cy], [xL, M.lib.cy], [xL, Y.cy], [end(Y), Y.cy]],
        web: [[M.lib.r, M.lib.cy], [xL, M.lib.cy], [xL, B.cy], [end(B), B.cy]],
      };
      for (const [k, m] of Object.entries(M)) pts[`s-${k}`] = [[busX, m.cy], [m.x, m.cy]];
      for (const [id, p] of Object.entries(pts)) W[id].setAttribute("d", route(p));
      const A = box(sys.querySelector(".make-a"));
      W.make.setAttribute("d", `M ${A.x + 4} ${A.cy} L ${A.r - 4} ${A.cy} M ${A.r - 16} ${A.cy - 9} L ${A.r - 4} ${A.cy} L ${A.r - 16} ${A.cy + 9}`);
      const q = (k) => [[Q.r, trunkY], [busX, trunkY], [busX, M[k].cy], [M[k].x, M[k].cy]];
      const lp = { "q-stt": q("stt"), "q-ai": q("ai"), "q-tts": q("tts"), "q-lib": q("lib"), "ai-claude": pts.claude, "lib-yahoo": pts.yahoo, "lib-web": pts.web };
      for (const [id, p] of Object.entries(lp)) { legs[id].p.setAttribute("d", route(p)); legs[id].L = legs[id].p.getTotalLength(); }
      // 点に添える言葉の置き場所（道ごとに決めた空き地。点を追いかけると部品の名前に重なるため）
      //   Quest と PC の間：USB の線の上／AI と Claude：縦の線の左（PC の右上の空き）／ライブラリーから右：線の下
      const lab = (id, x, y, tf) => Object.assign(legs[id], { lx: x, ly: y, tf });
      for (const id of ["q-stt", "q-ai", "q-tts", "q-lib"]) lab(id, (Q.r + P.x) / 2, trunkY - 14, "translate(-50%, -100%)");
      lab("ai-claude", xA - 16, C.cy + 22, "translate(-100%, -50%)");
      for (const id of ["lib-yahoo", "lib-web"]) lab(id, (M.lib.r + xL) / 2, M.lib.cy + 46, "translate(-50%, 0)");
      T.usb.setAttribute("x", (Q.r + P.x) / 2); T.usb.setAttribute("y", trunkY + 34);
      T.https.setAttribute("x", (P.r + Nz.x) / 2); T.https.setAttribute("y", C.cy - 18);
    };
    build();
    document.fonts?.ready.then(build);

    // 段ごとの道（道・向き・点に添える言葉）。1 声を文字にする、2 設計を作る、3 サイトに並べる
    const PLANS = {
      1: [["q-stt", 1, "声（WAV）"], ["q-stt", -1, "文字"]],
      2: [["q-ai", 1, "依頼の言葉"], ["ai-claude", 1, "依頼と部品の一覧"], ["ai-claude", -1, "設計（決めた形の JSON）"], ["q-ai", -1, "設計"], ["q-tts", 1, "読み上げる文"], ["q-tts", -1, "声（WAV）"]],
      3: [["q-lib", 1, "公開する発明"], ["lib-web", 1, "3D と部品表"], ["lib-web", -1, "価格を見る"], ["lib-yahoo", 1, "品番"], ["lib-yahoo", -1, "今の価格"], ["lib-web", 1, "今の価格"]],
    };
    const GAP = 0.25, END = 0.8, LEAD = 0.4;
    const inout = (x) => (x < 0.5 ? 4 * x * x * x : 1 - Math.pow(-2 * x + 2, 3) / 2);
    const hide = () => { dot.style.opacity = 0; pkt.style.opacity = 0; };
    sys._step = 0; sys._t0 = performance.now();
    sys._tick = () => {
      const plan = PLANS[sys._step];
      if (!plan) return hide();
      const durs = plan.map(([id]) => 0.5 + legs[id].L / 700);
      const total = durs.reduce((a, d) => a + d + GAP, 0) + END;
      let t = hold != null ? hold : still ? durs[0] * 0.55 : (performance.now() - sys._t0) / 1000 - LEAD;
      if (t < 0) return hide();
      t %= total;
      for (let i = 0; i < plan.length; i++) {
        if (t > durs[i] + GAP) { t -= durs[i] + GAP; continue; }
        if (t > durs[i]) { dot.style.opacity = 0; pkt.style.opacity = Math.max(0, 1 - (t - durs[i]) / 0.15); return; }
        const [id, dir, text] = plan[i], g = legs[id];
        const k = inout(t / durs[i]), a = g.p.getPointAtLength(g.L * (dir > 0 ? k : 1 - k));
        dot.setAttribute("cx", a.x.toFixed(1)); dot.setAttribute("cy", a.y.toFixed(1)); dot.style.opacity = 1;
        if (pkt.textContent !== text) pkt.textContent = text;
        pkt.style.left = `${g.lx.toFixed(1)}px`; pkt.style.top = `${g.ly.toFixed(1)}px`; pkt.style.transform = g.tf;
        pkt.style.opacity = Math.min(1, t / 0.15, (durs[i] - t) / 0.15 + 1);
        return;
      }
      hide();
    };
  }

  // ---- 20 流れ：アイデアの点 ----
  const ap = document.querySelector(".s-approach");
  if (ap) {
    const svg = ap.querySelector("svg");
    const X = { cloud: 90, lab: 610, lib: 1050, eng: 1470 }, Y = 200;
    for (const x of [X.lab, X.lib]) svg.querySelector(".rings").append(ring(x, Y, 92));
    const g = svg.querySelector(".flow-dots");
    const rnd = mulberry(11);
    const dots = Array.from({ length: 70 }, (_, i) => {
      const c = document.createElementNS(SVGNS, "circle");
      c.setAttribute("r", "6");
      g.append(c);
      const a = rnd() * Math.PI * 2, r = Math.sqrt(rnd()) * 95;
      return { c, x0: X.cloud + Math.cos(a) * r, y0: Y + Math.sin(a) * r * 0.9, ph: rnd(), pass1: i % 2 === 0, pass2: i % 6 === 0, jy: (rnd() - 0.5) * 60 };
    });
    // 点の旅：雲 → LAB（確かめる。半分はここで止まる）→ LIBRARY（並ぶ。一部だけ先へ）→ 技術者
    ap._tick = () => {
      const T = 7.5, tt = clock();
      for (const d of dots) {
        const u = ((tt / T + d.ph) % 1);
        let x, y, color = "#f5f5f7", op = 1;
        if (u < 0.3) { const k = ease(u / 0.3); x = d.x0 + (X.lab - d.x0) * k; y = d.y0 + (Y + d.jy * 0.3 - d.y0) * k; }
        else if (u < 0.62) {
          if (!d.pass1) { x = X.lab + d.jy * 0.4; y = Y + d.jy * 0.5; op = Math.max(0, 1 - (u - 0.3) / 0.1); }
          else { const k = ease((u - 0.3) / 0.32); x = X.lab + (X.lib - X.lab) * k; y = Y + d.jy * 0.3; color = "#2fe3e6"; }
        } else {
          if (!d.pass1) { op = 0; x = X.lab; y = Y; }
          else if (!d.pass2) { x = X.lib + d.jy * 0.6; y = Y + d.jy * 0.45; color = "#2fe3e6"; op = Math.max(0, 1 - (u - 0.62) / 0.3); }
          else { const k = ease((u - 0.62) / 0.3); x = X.lib + (X.eng - X.lib) * k; y = Y + d.jy * 0.2 * (1 - k); color = k > 0.9 ? "#ff6a26" : "#2fe3e6"; }
        }
        d.c.setAttribute("cx", x.toFixed(1)); d.c.setAttribute("cy", y.toFixed(1));
        d.c.setAttribute("fill", color); d.c.style.opacity = op;
      }
    };
  }

  // ---- 15 マネタイズ 1：板の間の流れ ----
  // 流れ 1 テーマ（企業→発案者）、2 発明（発案者→企業）、3 お金（企業→発案者）。段 k で流れ k を足し、足した流れは流れ続ける。
  // 線は板と板の間だけに引き（矢印つき）、点は板の中心から中心へ動かす（板の下をくぐって向こう側に出る）
  const money = document.querySelector(".s-money");
  if (money) {
    const svg = money.querySelector(".lanes"), lbls = money.querySelector(".lbls");
    const el = (tag, attrs, parent) => { const n = document.createElementNS(SVGNS, tag); for (const [k, v] of Object.entries(attrs)) n.setAttribute(k, v); parent.append(n); return n; };
    // 板と板の間に線を引く。運営は丸（中心 960,600・半径 180）なので、線の内側の端は丸のふちに合わせる（12px あける）
    const HUB = { x: 960, y: 600, r: 180 };
    const gapsAt = (y) => { const h = Math.sqrt(HUB.r ** 2 - (y - HUB.y) ** 2) + 12; return [[496, HUB.x - h], [HUB.x + h, 1424]]; };
    const FROM = 300, TO = 1620;                        // 発案者の板の中心、企業の板の中心
    const LANES = [
      { y: 460, dir: -1, dot: "#2fe3e6", lb: [[640, "テーマ"], [1280, "テーマ"]] },
      { y: 600, dir: 1, dot: "#2fe3e6", lb: [[640, "VR で試した発明"], [1280, "発明と試した人の反応"]] },
      { y: 740, dir: -1, dot: "#ff6a26", below: true,
        lb: [[640, "採用の報酬"], [640, "売上の取り分"], [1280, "テーマごとの料金", "pil"], [1280, "月額の閲覧料", "pil"], [1280, "製品の売上の一部"]] },
    ];
    const gw = el("g", {}, svg), gd = el("g", { class: "dots" }, svg);
    // 運営の板の真ん中に発明台の輪（オレンジの円と細かい目盛り）
    const hr = money.querySelector(".hub-ring");
    el("circle", { class: "rc", cx: 160, cy: 160, r: 118, pathLength: "1", transform: "rotate(-90 160 160)" }, hr);
    let td = "";
    for (let i = 0; i < 72; i++) {
      const a = (i / 72) * Math.PI * 2, r0 = 127, r1 = i % 6 === 0 ? 142 : 135;
      td += `M ${(160 + Math.cos(a) * r0).toFixed(1)} ${(160 + Math.sin(a) * r0).toFixed(1)} L ${(160 + Math.cos(a) * r1).toFixed(1)} ${(160 + Math.sin(a) * r1).toFixed(1)} `;
    }
    el("path", { class: "rt", d: td }, hr);
    money._lanes = LANES.map((ln, i) => {
      const wires = gapsAt(ln.y).map(([a, b]) => {
        const [s, e] = ln.dir > 0 ? [a, b] : [b, a], hx = e - 14 * ln.dir;
        return el("path", { class: "wire", pathLength: "1", d: `M ${s} ${ln.y} L ${e} ${ln.y} M ${hx} ${ln.y - 10} L ${e} ${ln.y} L ${hx} ${ln.y + 10}` }, gw);
      });
      const n = {};
      const labels = ln.lb.map(([x, text, cls]) => {
        n[x] = (n[x] ?? -1) + 1;
        const p = document.createElement("p");
        p.className = `lb${ln.below ? " below" : ""}${cls ? ` ${cls}` : ""}`;
        p.textContent = text;
        p.style.left = `${x}px`;
        p.style.top = `${ln.below ? ln.y + 18 + n[x] * 38 : ln.y - 16}px`;
        lbls.append(p);
        return p;
      });
      const dots = Array.from({ length: 4 }, () => el("circle", { r: 9, cy: ln.y, fill: ln.dot }, gd));
      return { ...ln, id: i + 1, wires, labels, dots, t0: 0 };
    });
    // 点：線が描き終わる頃に出し、一定の速さで流し続ける
    const SPEED = 300, SPAN = TO - FROM, WAIT = 0.7;
    money._tick = () => {
      const now = performance.now();
      for (const ln of money._lanes) {
        const live = ln.id <= money._step;
        const t = hold != null ? hold : still ? 1.3 : (now - ln.t0) / 1000 - WAIT;
        ln.dots.forEach((c, j) => {
          if (!live || t < 0) { c.style.opacity = 0; return; }
          const u = ((t * SPEED) / SPAN + j / ln.dots.length) % 1;
          c.setAttribute("cx", (ln.dir > 0 ? FROM + SPAN * u : TO - SPAN * u).toFixed(1));
          c.style.opacity = Math.min(1, t / 0.3);
        });
      }
    };
    money._step = 0;
  }

  // ---- 16 マネタイズ 2：帯の中を右へ流れる点（入り続ける収入）----
  for (const bar of document.querySelectorAll(".s-road .bar")) {
    const s = el2("svg", { class: "drift", width: 1400, height: 76, viewBox: "0 0 1400 76", "aria-hidden": "true" });
    for (let x = 36; x < 1400; x += 72) el2("circle", { cx: x, cy: 38, r: 6 }, s);
    bar.prepend(s);
  }

  // ---- 毎こま ----
  let active = null;
  const loop = () => {
    requestAnimationFrame(loop);
    if (active?._tick) active._tick();
  };
  requestAnimationFrame(loop);

  return {
    activate(slide, step, changed) {
      active = slide;
      // 数字を数え上げる（ページが変わったときだけ）
      if (changed) for (const n of slide.querySelectorAll("[data-count]")) countUp(n, still);
      // 操作の録画：今の工程の見出しと、上の流れの今の工程（段 0 は工程 1）
      if (slide.classList.contains("s-video")) {
        const ch = Math.max(1, step);
        for (const h of slide.querySelectorAll(".say .rise[data-ch]")) h.classList.toggle("on", Number(h.dataset.ch) === ch);
        [...slide.querySelectorAll(".flow li")].forEach((li, i) => { li.classList.toggle("on", i === ch - 1); li.classList.toggle("done", i < ch - 1); });
      }
      // 17：今の確かめごとの行を水色に
      if (slide.classList.contains("s-guard")) for (const l of slide.querySelectorAll(".c-l")) l.classList.toggle("hit", step > 0 && Number(l.dataset.k) === step);
      // 16：段ごとに、通る部品と線だけ明るく、ほかは沈める。上の流れは今の段をオレンジに
      if (slide.classList.contains("s-sys")) {
        slide.classList.toggle("stepped", !changed);
        for (const n of slide.querySelectorAll("[data-on]")) {
          const on = n.dataset.on.includes(String(step));
          n.classList.toggle("dim", step > 0 && !on); n.classList.toggle("hot", step > 0 && on);
        }
        [...slide.querySelectorAll(".flow li")].forEach((li, i) => { li.classList.toggle("on", i === step - 1); li.classList.toggle("done", i < step - 1); });
        slide._step = step; slide._t0 = performance.now();
      }
      // 15 マネタイズ 1：段 k までの流れを出す。いま足した流れの線と言葉だけ明るく。上の流れは今の段をオレンジに
      if (slide.classList.contains("s-money")) {
        const was = changed ? 0 : slide._step;
        for (const ln of slide._lanes) {
          const on = ln.id <= step, hot = ln.id === step;
          if (on && ln.id > was) ln.t0 = performance.now();
          for (const w of ln.wires) { w.classList.toggle("on", on); w.classList.toggle("hot", hot); }
          for (const p of ln.labels) { p.classList.toggle("on", on); p.classList.toggle("hot", hot); }
        }
        [...slide.querySelectorAll(".flow li")].forEach((li, i) => { li.classList.toggle("on", i === step - 1); li.classList.toggle("done", i < step - 1); });
        slide._step = step;
      }
    },
  };

  function countUp(n, now) {
    const to = Number(n.dataset.count), dec = Number(n.dataset.fixed || 0);
    const t0 = performance.now(), dur = 1500;
    const fmt = (v) => v.toFixed(dec);
    if (now) { n.textContent = fmt(to); return; }
    const step = () => {
      const k = ease((performance.now() - t0 - 250) / dur);
      n.textContent = fmt(to * k);
      if (k < 1) requestAnimationFrame(step);
    };
    n.textContent = fmt(0);
    requestAnimationFrame(step);
  }
}

/** ロゴ（STACK_ICONS の白一色の SVG）を要素の頭に入れる。線で描いてから塗る動きは deck.css の .lg。
 *  文字のロゴ（.mark、OpenXR）は高さ h で横に伸ばし、名前を兼ねる。線の太さは画面で 1.5px。 */
function mountIcon(el, h) {
  const src = STACK_ICONS[el.dataset.icon];
  if (!src) return;
  const svg = document.importNode(new DOMParser().parseFromString(src, "image/svg+xml").documentElement, true);
  const [, , vw, vh] = svg.getAttribute("viewBox").split(/\s+/).map(Number);
  const w = el.classList.contains("mark") ? Math.round((h * vw) / vh) : h;
  svg.removeAttribute("fill");
  svg.setAttribute("class", "lg");
  svg.setAttribute("width", w); svg.setAttribute("height", h);
  svg.setAttribute("aria-hidden", "true");
  svg.style.setProperty("--sw", ((1.5 * vw) / w).toFixed(3));
  for (const p of svg.querySelectorAll("path")) p.setAttribute("pathLength", "1");
  el.prepend(svg);
}

function el2(tag, attrs, parent) {
  const n = document.createElementNS(SVGNS, tag);
  for (const [k, v] of Object.entries(attrs)) n.setAttribute(k, v);
  parent?.append(n);
  return n;
}

/** 点を結ぶ縦横の線。角は半径 r で丸める。 */
function route(pts, r = 18) {
  const f = (v) => +v.toFixed(1);
  let d = `M ${f(pts[0][0])} ${f(pts[0][1])}`;
  for (let i = 1; i < pts.length - 1; i++) {
    const [x0, y0] = pts[i - 1], [x1, y1] = pts[i], [x2, y2] = pts[i + 1];
    const l1 = Math.hypot(x1 - x0, y1 - y0), l2 = Math.hypot(x2 - x1, y2 - y1);
    if (!l1 || !l2) continue;
    const a = Math.min(r, l1 / 2), b = Math.min(r, l2 / 2);
    d += ` L ${f(x1 - ((x1 - x0) / l1) * a)} ${f(y1 - ((y1 - y0) / l1) * a)} Q ${f(x1)} ${f(y1)} ${f(x1 + ((x2 - x1) / l2) * b)} ${f(y1 + ((y2 - y1) / l2) * b)}`;
  }
  const [xn, yn] = pts[pts.length - 1];
  return `${d} L ${f(xn)} ${f(yn)}`;
}

/** 発明台の輪（オレンジの円と細かい目盛り）。 */
function ring(x, y, r) {
  const g = document.createElementNS(SVGNS, "g");
  const c = document.createElementNS(SVGNS, "circle");
  c.setAttribute("cx", x); c.setAttribute("cy", y); c.setAttribute("r", r);
  c.setAttribute("fill", "none"); c.setAttribute("stroke", "#ff6a26"); c.setAttribute("stroke-width", "3");
  g.append(c);
  let d = "";
  for (let i = 0; i < 72; i++) {
    const a = (i / 72) * Math.PI * 2, long = i % 6 === 0;
    const r0 = r + 9, r1 = r + (long ? 22 : 15);
    d += `M ${(x + Math.cos(a) * r0).toFixed(1)} ${(y + Math.sin(a) * r0).toFixed(1)} L ${(x + Math.cos(a) * r1).toFixed(1)} ${(y + Math.sin(a) * r1).toFixed(1)} `;
  }
  const ticks = document.createElementNS(SVGNS, "path");
  ticks.setAttribute("d", d); ticks.setAttribute("stroke", "#116168"); ticks.setAttribute("stroke-width", "2");
  g.append(ticks);
  return g;
}

function mulberry(a) { return () => { a |= 0; a = (a + 0x6d2b79f5) | 0; let t = Math.imul(a ^ (a >>> 15), 1 | a); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }
