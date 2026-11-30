// 3D 以外のページの動き。ページ（または段）が変わるたびに activate(slide, step) を呼ぶ。
//   ・操作の録画のページ：上に操作の流れ（今のところをオレンジ）
//   ・数字（[data-count]）：0 から数え上げる
//   ・15 4つの機器：線の上をデータが流れる（依頼の言葉 → 設計 → 公開する発明）
//   ・16 決めた形：今の確かめごとに当たる設計の行を水色に
//   ・19 流れ：アイデアの点が LAB で確かめられて水色に、技術者に届いた点だけオレンジに
//   ・20 マネタイズ：道の上に段階を置く
const SVGNS = "http://www.w3.org/2000/svg";
const ease = (x) => 1 - Math.pow(1 - Math.min(1, Math.max(0, x)), 3);
const FLOWS = { lab: ["頼む", "組み立てる", "試す", "直す", "公開する"], library: ["見つける", "確かめる", "採用する"] };

export function setupExtras({ still = false, hold = null } = {}) {
  const raf = new Map();      // ページごとの動き（止めるため）
  const time0 = performance.now();
  const clock = () => (hold != null ? hold : (performance.now() - time0) / 1000);

  // ---- 操作の流れ ----
  for (const s of document.querySelectorAll(".s-video")) {
    const list = FLOWS[s.dataset.flow] ?? [];
    const at = Number(s.dataset.at || 0);
    const ol = s.querySelector(".flow");
    list.forEach((name, i) => { const li = document.createElement("li"); li.textContent = name; if (i === at) li.className = "on"; else if (i < at) li.className = "done"; ol.append(li); });
  }

  // ---- 15 4つの機器：輪・線・流れる点 ----
  const arch = document.querySelector(".s-arch");
  const N = { quest: [210, 400], pc: [760, 400], claude: [1380, 110], site: [1380, 560] };
  const R = 78;
  if (arch) {
    const svg = arch.querySelector("svg");
    const nodes = svg.querySelector(".nodes");
    for (const [x, y] of Object.values(N)) nodes.append(ring(x, y, R));
    const set = (id, d) => svg.querySelector(`#${id}`).setAttribute("d", d);
    set("l-qp", `M ${N.quest[0] + R + 8} ${N.quest[1]} L ${N.pc[0] - R - 8} ${N.pc[1]}`);
    set("l-pc", `M ${N.pc[0] + R * 0.8} ${N.pc[1] - R * 0.6} C ${N.pc[0] + 260} ${N.pc[1] - 230} ${N.claude[0] - 330} ${N.claude[1]} ${N.claude[0] - R - 8} ${N.claude[1]}`);
    set("l-ps", `M ${N.pc[0] + R * 0.8} ${N.pc[1] + R * 0.6} C ${N.pc[0] + 260} ${N.pc[1] + 200} ${N.site[0] - 330} ${N.site[1]} ${N.site[0] - R - 8} ${N.site[1]}`);
    // 名前は輪の下、線の名前は線の真ん中の上（舞台の座標：svg は left 120・top 220）
    const OX = 120, OY = 220;
    const names = [...arch.querySelectorAll(".node-l")];
    Object.values(N).forEach(([x, y], i) => { names[i].style.left = `${OX + x}px`; names[i].style.top = `${OY + y + R + 22}px`; });
    const linkNames = [...arch.querySelectorAll(".link-l")];
    ["l-qp", "l-pc", "l-ps"].forEach((id, i) => {
      const p = svg.querySelector(`#${id}`), L = p.getTotalLength(), m = p.getPointAtLength(L / 2);
      linkNames[i].style.left = `${OX + m.x + (i === 2 ? 70 : 0)}px`; linkNames[i].style.top = `${OY + m.y + (i === 0 ? -56 : i === 1 ? -60 : 26)}px`;
    });
    const dot = document.createElementNS(SVGNS, "circle");
    dot.setAttribute("r", "10");
    svg.querySelector(".dots").append(dot);
    const label = document.createElement("div");
    label.className = "pkt";
    arch.append(label);
    // 流れの順番（線・向き・秒・言葉）
    const legs = [["l-qp", 1, 1.6, "依頼の言葉"], ["l-pc", 1, 1.4, "依頼の言葉"], ["l-pc", -1, 1.4, "設計（決めた形の JSON）"], ["l-qp", -1, 1.6, "設計（決めた形の JSON）"], ["l-qp", 1, 1.4, "公開する発明・3D"], ["l-ps", 1, 1.6, "公開する発明・3D"]];
    const total = legs.reduce((a, l) => a + l[2] + 0.35, 0);
    arch._tick = () => {
      let t = (clock() + (still ? 0.9 : 0)) % total;
      for (const [id, dir, dur, text] of legs) {
        if (t > dur + 0.35) { t -= dur + 0.35; continue; }
        const p = svg.querySelector(`#${id}`), L = p.getTotalLength();
        const k = ease(Math.min(1, t / dur));
        const pt = p.getPointAtLength(dir > 0 ? L * k : L * (1 - k));
        dot.setAttribute("cx", pt.x); dot.setAttribute("cy", pt.y);
        dot.style.opacity = t > dur ? 0 : 1;
        label.textContent = text;
        label.style.left = `${OX + pt.x}px`; label.style.top = `${OY + pt.y}px`;
        label.style.opacity = t > dur ? 0 : 1;
        break;
      }
    };
  }

  // ---- 19 流れ：アイデアの点 ----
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

  // ---- 20 マネタイズ：道の上の段階 ----
  const money = document.querySelector(".s-money");
  if (money) {
    const p = money.querySelector(".road-l"), L = p.getTotalLength();
    const at = [0.04, 0.33, 0.62, 0.97];
    [...money.querySelectorAll(".stages li")].forEach((li, i) => {
      const pt = p.getPointAtLength(L * at[i]);
      li.style.left = `${120 + pt.x}px`; li.style.top = `${470 + pt.y}px`;
    });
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
      // 16：今の確かめごとの行を水色に
      if (slide.classList.contains("s-guard")) for (const l of slide.querySelectorAll(".c-l")) l.classList.toggle("hit", step > 0 && Number(l.dataset.k) === step);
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
