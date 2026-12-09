// 発明の一覧。ライブラリの入口（/library）から読む。
// ・読み込み中は行の形を先に出す。読めないとき（つながらない）は、その場所に理由と「もう一度読む」を出す（見本へ黙って切り替えない）。
// ・公開が本当に 0 件のときだけ、見本（sample/list.json）を見本と書いて出す。
// ・結果は REALITY（重さと電力を入れた計算）だけ（サーバーが選ぶ）。数値のすぐ下に、目安を満たしたかと目安を1行で出す。
//   結果が無ければ「実験の結果はまだありません」。見本のファイルに残る DREAM の結果も出さない。
// ・ほしいは、サイトと VR の合計だけを出す。
// 並べ替えと絞り込みはこの画面の中で行い、板は新しい位置へ滑って動く。スマホでは絞り込みを1つのボタンに畳み、押すと下から開く。
import { $, el, date, NO_RESULT, phraseBreaks, runName, shownResult } from "./text.js";
import { api, failBox, loadError, mountAccount } from "./session.js";

mountAccount(); // 上の帯の右（ライブラリにつながらないときは出さない）

const SORTS = [
  { id: "wants", label: "ほしい人の数" },
  { id: "new", label: "新しい順" },
  { id: "adoptions", label: "発案者の採用実績" },
  { id: "name", label: "名前" },
];
const STATUS = [
  { id: "", label: "すべて" },
  { id: "open", label: "公開中" },
  { id: "considering", label: "検討中" },
  { id: "adopted", label: "採用" },
];
const STATUS_TEXT = { open: "公開中", considering: "検討中", adopted: "採用" };
const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
const PHONE = matchMedia("(max-width: 760px)");

const view = { sort: "new", tag: "", status: "" };
let items = [];
let sample = false;
let tags = [];

/** 一覧を読む。公開が0件のときだけ見本。読めなければ Error を投げる（見本にしない）。 */
async function load() {
  const data = await api("/library?sort=new");
  if (Array.isArray(data.items) && data.items.length > 0) {
    return { sample: false, items: data.items.map((x) => ({ ...x, page: `/inventions/${encodeURIComponent(x.id)}`, model: `/library/${encodeURIComponent(x.id)}/model.glb`, key: null })) };
  }
  const res = await fetch("/site/sample/list.json").catch(() => null);
  if (!res?.ok) return { sample: false, items: [] };
  return { sample: true, items: (await res.json()).items.map((x) => ({ ...x, model: `/site/sample/models/${x.id}.glb`, key: x.id })) };
}

const wants = (x) => x.wants;
const newer = (a, b) => b.publishedAt.localeCompare(a.publishedAt);
function ordered() {
  const list = items.filter((x) => (!view.tag || x.tags.some((t) => t.id === view.tag)) && (!view.status || x.status === view.status));
  const by = {
    new: newer,
    wants: (a, b) => wants(b) - wants(a) || newer(a, b),
    // 匿名の発明は発案者の採用実績が null（後ろに回す）
    adoptions: (a, b) => (b.creatorAdoptions ?? -1) - (a.creatorAdoptions ?? -1) || newer(a, b),
    name: (a, b) => a.name.localeCompare(b.name, "ja") || newer(a, b),
  }[view.sort];
  return list.sort(by);
}

/** 目安を満たしたかの言葉（合格・不合格とは言わない。安全に関わる計測は合否を出さない）。 */
const verdict = (r, p) => (r.safety ? "安全に関わる計測のため合否なし" : p === true ? "目安を満たした" : p === false ? "目安に届かない" : "合否なし");

// ---------------- 1件の板 ----------------
let entered = false;
function row(x) {
  const li = el("li", entered ? "t row in" : "t row");
  li.dataset.id = x.id;

  // 発明台で撮った写真を先に出し、広い画面では試作品の 3D がゆっくり回る（スマホは写真だけ。読み込みを軽くする）
  const fig = el("figure", "thumb");
  // スマホで写真が無いか真っ黒なときは、同じ撮影台で止めた 3D の絵を1枚だけ描く（2026-12-08）
  const still = () => {
    if (fig.querySelector("canvas")) return;
    const canvas = el("canvas", "spin");
    canvas.setAttribute("role", "img");
    canvas.setAttribute("aria-label", `IMPOSSIBLE LAB の発明台に置いた${x.name}の試作品`);
    fig.append(canvas);
    spinner.add(fig, canvas, x, () => canvas.remove(), { still: true });
  };
  if (x.thumb) {
    const img = el("img");
    img.src = x.thumb; img.width = 640; img.height = 480; img.loading = "lazy"; img.decoding = "async";
    img.alt = `IMPOSSIBLE LAB の発明台に置いた${x.name}の試作品`;
    if (PHONE.matches) {
      img.addEventListener("load", () => { if (blank(img)) still(); }, { once: true });
      img.addEventListener("error", still, { once: true });
    }
    fig.append(img);
  }
  li.append(fig);
  if (!PHONE.matches) {
    const canvas = el("canvas", "spin");
    canvas.setAttribute("role", "img");
    canvas.setAttribute("aria-label", `${x.name}の試作品の立体。ゆっくり回っています`);
    fig.append(canvas);
    spinner.add(fig, canvas, x, () => canvas.remove());
  } else if (!x.thumb) still();

  const body = el("div", "body");
  const h = el("h2", "row-name");
  if (x.page) { const a = el("a", null, x.name); a.href = x.page; h.append(a); } else h.textContent = x.name;
  const meta = el("p", "meta");
  if (x.sample) meta.append(el("span", "sample", "見本"));
  meta.append(el("span", `st ${x.status}`, STATUS_TEXT[x.status] ?? ""));
  // 項目の途中で折り返さない（「採用／0 件」と切れないように）
  for (const t of [x.tags.map((t) => t.label).join("・"), `Rev.${x.revision}`, `${date(x.publishedAt)} 公開`, `ほしい ${x.wants} 人`, `採用 ${x.adoptions} 件`].filter(Boolean)) {
    meta.append("　", el("span", "nw", t));
  }
  body.append(h, el("p", "row-sum", x.summary), meta);
  li.append(body);

  const r = shownResult(x);
  const res = el("div", "result");
  if (r) {
    const big = el("p", "res-v num");
    if (r.before) big.append(el("span", "res-was", r.before.display), el("span", "res-arrow", "→"));
    big.append(el("span", "res-now", r.after.display), el("small", null, r.unit));
    res.append(big);
    // 数値のすぐ下の1行：目安を満たしたか・目安（条件の途中では折り返さない）
    const s = el("p", "res-s");
    s.append(el("span", "nw", verdict(r, r.after.passed)));
    // 偶然で決まる所を変えて計算し直した回数（1 回の値だけで見出しを決めない。2026-12-09）
    if (!r.safety && r.sweep) s.append("　", el("span", "nw", `偶然を変えた ${r.sweep.runs} 回中 ${r.sweep.passed} 回で満たす`));
    if (!r.safety && r.criteria) {
      s.append("　");
      // 区切りの「・」は前の目安の終わりに付ける（「・」だけが行に残ったり、行の頭に来たりしないように）
      const cs = r.criteria.split("・");
      cs.forEach((c, i) => s.append(el("span", "nw", `${i ? "" : "目安 "}${c}${i < cs.length - 1 ? "・" : ""}`)));
    }
    res.append(s);
    // その下に、何の計測か。どの実験の、どの版の値か
    res.append(el("p", "res-l", r.label));
    res.append(el("p", "res-n", `${runName(r.title)}　${r.before ? `Rev.${r.before.revision} → ` : ""}Rev.${r.after.revision}`));
  } else res.append(el("p", "res-n", NO_RESULT));
  li.append(res);
  return li;
}

/** 写真がほとんど真っ黒か（研究所で撮り損ねた写真）。小さく縮めた明るさの平均で見る。 */
function blank(img) {
  try {
    const c = document.createElement("canvas");
    c.width = 16; c.height = 12;
    const g = c.getContext("2d", { willReadFrequently: true });
    g.drawImage(img, 0, 0, 16, 12);
    const d = g.getImageData(0, 0, 16, 12).data;
    let sum = 0;
    for (let i = 0; i < d.length; i += 4) sum += 0.2126 * d[i] + 0.7152 * d[i + 1] + 0.0722 * d[i + 2];
    return sum / (d.length / 4) < 10;
  } catch { return false; }
}

// ---------------- ゆっくり回る試作品（広い画面だけ。スマホは写真が使えない板の止めた絵だけ） ----------------
const spinner = (() => {
  let renderer = null, failed = false, running = false, last = 0, acc = 0;
  const all = [];
  const seen = new IntersectionObserver((entries) => {
    for (const e of entries) {
      const it = all.find((x) => x.fig === e.target);
      if (!it) continue;
      it.visible = e.isIntersecting;
      if (it.visible && !it.loading) start(it);
    }
    if (!running) { running = true; requestAnimationFrame(loop); }
  }, { rootMargin: "200px 0px" });

  // 3D の部品は後から読む（読めなくても一覧と写真は出す）
  let L = null;
  const lib = () => (L ??= import("./stage3d.js"));
  let THREE, createRenderer, createScene, loadModel, measure, stageRing, dress, aim;

  async function start(it) {
    it.loading = true;
    try { ({ THREE, createRenderer, createScene, loadModel, measure, stageRing, dress, aim } = await lib()); } catch { failed = true; }
    if (!renderer && !failed) { try { renderer = createRenderer(); renderer.setPixelRatio(1); } catch { failed = true; } }
    if (failed) { it.fail(); return; }
    loadModel(it.model, it.key).then(async (root) => {
      it.scene = createScene(renderer);
      it.scene.add(root);
      const m = measure(root);
      it.root = root; it.center = m.center; it.radius = m.fit; it.baseY = root.position.y;
      // 撮影台（床・影・光）。頭の上に付けるものは床に置かず、少し下から見上げる
      if (!it.floating) it.scene.add(stageRing(m.center, m.floor, m.halfWidth));
      it.lights = await dress(it.scene, root, m, { floating: it.floating });
      it.cam = new THREE.PerspectiveCamera(28, 4 / 3, 0.01, 100);
      it.ready = true;
      draw(it, 0);
      it.fig.classList.add("ready");
    }, () => it.fail());
  }

  function draw(it, t) {
    const dpr = Math.min(devicePixelRatio, 2);
    const w = Math.max(1, Math.round(it.canvas.clientWidth * dpr)), h = Math.max(1, Math.round(it.canvas.clientHeight * dpr));
    if (it.canvas.width !== w || it.canvas.height !== h) { it.canvas.width = w; it.canvas.height = h; }
    const size = renderer.getSize(new THREE.Vector2());
    if (size.x !== w || size.y !== h) renderer.setSize(w, h, false);
    it.cam.aspect = w / h; it.cam.updateProjectionMatrix();
    // 頭の上に付けるものは、ゆっくり回りながらわずかに上下する（床に置いたものは床から離れない）
    it.root.position.y = it.baseY + (reduced || !it.floating ? 0 : Math.sin(t * 1.3 + it.phase) * it.radius * 0.025);
    aim(it.cam, it.center, it.radius * 1.06, it.yaw, it.floating ? -0.2 : 0.34);
    it.lights.light(it.yaw);
    renderer.render(it.scene, it.cam);
    const ctx = it.canvas.getContext("2d");
    ctx.clearRect(0, 0, w, h);
    ctx.drawImage(renderer.domElement, 0, 0, w, h);
  }

  function loop(now) {
    const dt = Math.min(0.1, (now - last) / 1000 || 0); last = now; acc += dt;
    const live = all.filter((it) => it.ready && it.visible && it.canvas.isConnected && !it.still);
    if (!reduced && acc >= 1 / 30) {
      for (const it of live) { it.yaw += acc * (it.fast ? 1.1 : 0.35); draw(it, now / 1000); }
      acc = 0;
    }
    if (!reduced && (live.length || all.some((it) => it.loading && !it.ready))) requestAnimationFrame(loop);
    else running = false;
  }

  return {
    add(fig, canvas, x, fail, { still = false } = {}) {
      const it = { fig, canvas, fail: () => { if (!it.failed) { it.failed = true; fail(); } }, model: x.model, key: x.key, floating: x.mount?.id === "head",
        yaw: still ? 0.6 : all.length * 0.9 + 0.5, phase: all.length * 1.7, visible: false, loading: false, ready: false, fast: false, still };
      all.push(it);
      // 板にのせると少し速く回る
      fig.parentElement?.addEventListener("pointerenter", () => { it.fast = true; });
      fig.parentElement?.addEventListener("pointerleave", () => { it.fast = false; });
      seen.observe(fig);
    },
  };
})();

// ---------------- 並べ替え（板は新しい位置へ滑る） ----------------
function draw() {
  const list = $("rows");
  const before = new Map([...list.children].map((c) => [c.dataset.id, c.getBoundingClientRect().top]));
  const next = ordered();
  const keep = new Map([...list.children].filter((c) => c.dataset.id).map((c) => [c.dataset.id, c]));
  list.replaceChildren(...next.map((x) => keep.get(x.id) ?? row(x)));
  list.removeAttribute("aria-busy");
  phraseBreaks(list);
  $("empty").hidden = next.length > 0;
  const total = items.length;
  $("count").textContent = (view.tag || view.status ? `${total} 件のうち ${next.length} 件` : `${total} 件`) + (sample ? "・すべて見本" : "");
  filterSummary(next.length);
  if (reduced) return;
  for (const c of list.children) {
    const was = before.get(c.dataset.id);
    if (was == null) continue;
    const dy = was - c.getBoundingClientRect().top;
    if (Math.abs(dy) < 1) continue;
    c.animate([{ transform: `translateY(${dy}px)` }, { transform: "none" }], { duration: 420, easing: "cubic-bezier(.2,.7,.2,1)" });
  }
}

function seg(slot, options, key) {
  const box = $(slot);
  box.replaceChildren(...options.map((o) => {
    const b = el("button", null, o.count != null ? `${o.label} ${o.count}` : o.label);
    b.type = "button";
    b.setAttribute("aria-pressed", String(view[key] === o.id));
    b.addEventListener("click", () => {
      view[key] = key !== "sort" && view[key] === o.id ? "" : o.id;
      for (const x of box.children) x.setAttribute("aria-pressed", "false");
      if (view[key] === o.id) b.setAttribute("aria-pressed", "true");
      else box.firstElementChild?.setAttribute("aria-pressed", String(key !== "sort" && view[key] === ""));
      draw();
    });
    return b;
  }));
}

// ---------------- スマホ：絞り込みを1つのボタンに畳み、押すと下から開く ----------------
const sheet = el("dialog", "sheet");
sheet.setAttribute("aria-labelledby", "sheet-h");
const sheetH = el("h2", null, "並べ方と絞り込み");
sheetH.id = "sheet-h";
const sheetActs = el("div", "sheet-acts");
const sheetDone = el("button", "btn p sm", "結果を見る");
sheetDone.type = "button";
sheetDone.addEventListener("click", () => sheet.close());
sheetActs.append(sheetDone);
sheet.append(sheetH, sheetActs);
document.body.append(sheet);
const controls = $("controls");
const home = { parent: controls.parentElement, next: controls.nextElementSibling };
/** スマホでは絞り込みの板を下から開く窓に入れ、広い画面では一覧の上の盤に戻す。 */
function placeControls() {
  if (PHONE.matches) { if (controls.parentElement !== sheet) sheet.insertBefore(controls, sheetActs); }
  else { if (sheet.open) sheet.close(); if (controls.parentElement !== home.parent) home.parent.insertBefore(controls, home.next); }
}
placeControls();
PHONE.addEventListener("change", placeControls);
$("filter-btn").addEventListener("click", () => { placeControls(); sheet.showModal(); phraseBreaks(sheet); });

/** 畳んだボタンに、いま選んでいる条件と件数を書く。 */
function filterSummary(n) {
  const sort = SORTS.find((s) => s.id === view.sort)?.label ?? "";
  const picked = [tags.find((t) => t.id === view.tag && t.id)?.label, STATUS.find((s) => s.id === view.status && s.id)?.label].filter(Boolean);
  $("filter-text").textContent = `${sort}・${picked.length ? picked.join("・") : "絞り込みなし"}`;
  $("filter-count").textContent = `${n} 件`;
  sheetDone.textContent = `${n} 件を見る`;
}

// ---------------- はじめる ----------------
async function run() {
  const rows = $("rows");
  try {
    ({ items, sample } = await load());
  } catch (x) {
    rows.removeAttribute("aria-busy");
    const li = el("li", "t in");
    li.append(failBox(loadError("一覧", x), () => {
      rows.replaceChildren(...[0, 1, 2].map(() => { const s = el("li", "t row skel in"); s.append(el("div", "thumb")); return s; }));
      run();
    }));
    rows.replaceChildren(li);
    $("count").textContent = "読み込めませんでした";
    // 並べ替えと絞り込みは、読めてから出す
    controls.hidden = true;
    $("filter-btn").hidden = true;
    phraseBreaks(rows);
    return;
  }
  controls.hidden = false;
  $("filter-btn").hidden = false;
  // 機能のタグは、一覧に出てくるものだけを件数つきで出す（多い順）
  const counts = new Map();
  for (const x of items) for (const t of x.tags) counts.set(t.id, { label: t.label, n: (counts.get(t.id)?.n ?? 0) + 1 });
  tags = [{ id: "", label: "すべて" }, ...[...counts].sort((a, b) => b[1].n - a[1].n).map(([id, v]) => ({ id, label: v.label, count: v.n }))];
  seg("sort", SORTS, "sort");
  seg("tags", tags, "tag");
  seg("status", STATUS.map((s) => ({ ...s, count: s.id ? items.filter((x) => x.status === s.id).length : undefined })), "status");
  const banner = $("sample-banner");
  banner.hidden = !sample;
  banner.textContent = sample ? "まだ公開された発明がないため、見本を出しています。見本は IMPOSSIBLE LAB の動作確認で作った記録で、実在の発案者はいません。" : "";
  draw();
  // 見本のときは上の知らせと同じことを繰り返さない
  $("sample-note").textContent = sample ? "この一覧は見本です。" : "公開を取り下げた発明は、この一覧から消えます。";
  phraseBreaks(document.querySelector("main"));
}

await run();
// 板は読み込んだときに順に入る（スクロールは待たない）
requestAnimationFrame(() => requestAnimationFrame(() => {
  let i = 0;
  for (const t of document.querySelectorAll(".board > .t, .rows > .t")) { t.style.setProperty("--d", `${Math.min(i++, 12) * 60}ms`); t.classList.add("in"); }
  entered = true;
}));
