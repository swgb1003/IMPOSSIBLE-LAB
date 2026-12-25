// IMPOSSIBLE LIBRARY の入口。
// 最初の画面で試作品が部品キットの部品から組み上がり、スクロールすると画面に残ったまま
// 分かれて部品の名前を見せ（分解）、戻って回りながら実験の記録の横に立つ（実験）。
// 最初の画面のすぐ下に、新しく公開された発明を最大6件、黒い板を1枚ずつ送って見せる（今の板の試作品だけが回る）。
// その下は公開中の発明品の行（選んだ行の試作品が左に立つ）と、
// 採用するまで・自分の発明を公開するまでの案内。
// 3D が使えないときは研究所で撮った写真を出す（文とリンクは 3D がなくても読める）。
// 一覧が読めないときは見本へ切り替えず、その場所に理由と「もう一度読む」を出す。見本は、公開が本当に 0 件のときだけ見本と書いて出す。
// しくみの紹介（分解と実験の場面）は、運営が作った見本1件（showcase.json）で見せる。
// 実験の結果は REALITY（重さと電力を入れた計算）だけを出す。見本のファイルに残る DREAM の記録は出さない。
import { $, el, isShownRun, NO_RESULT, phrases, phraseBreaks, runName, shownImages, shownResult, VALUE_NOTE } from "./text.js";
import { api, failBox, loadError, mountAccount } from "./session.js";

mountAccount();

const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
// スマホとタブレットの縦向きは、試作品を上・文を下に並べる（title.css と同じ条件）
const NARROW = matchMedia("(max-width: 760px), (max-width: 1100px) and (orientation: portrait)");
const enc = encodeURIComponent;
const story = $("story");
const hero = $("hero");
const heroH = $("hero-h");
const FEATURED = /アゲルくん/; // 入口に立てる試作品（部品が多く、形が分かりやすい）

// 上の帯の高さ（スマホでは折り返して高くなる）を最初の画面の高さから引く
const bar = $("bar");
new ResizeObserver(() => document.documentElement.style.setProperty("--barh", `${bar.offsetHeight}px`)).observe(bar);
requestAnimationFrame(() => hero.classList.add("in"));

// 各場面の文と写真は、画面に入った時に一度だけ下から上がる
const enter = new IntersectionObserver((entries) => {
  for (const e of entries) if (e.isIntersecting) { e.target.classList.add("in"); enter.unobserve(e.target); }
}, { rootMargin: "0px 0px -12% 0px" });
for (const n of document.querySelectorAll("[data-enter], .adopt-pic, .board > .t")) enter.observe(n);

const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
/** 描く場所の大きさを合わせる。変わった時だけ作り直す（同じ大きさでも作り直すと描き直しが重くなり、スクロールが引っかかる）。 */
const fit = (renderer, w, h) => {
  const r = Math.min(devicePixelRatio, 2), key = `${w}x${h}@${r}`;
  if (renderer.__fit === key) return;
  renderer.__fit = key;
  renderer.setPixelRatio(r);
  renderer.setSize(w, h, false);
};
const ease = (t) => 1 - Math.pow(1 - clamp(t), 3);
const smooth = (v, a, b) => { const t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t); };
const lerp = (a, b, t) => a + (b - a) * t;

// ---------------- データ ----------------
// 入口の紹介（依頼文・部品・実験・改良の依頼）は、運営が作った見本1件の詳しい内容（showcase.json）で見せる。
// 公開された発明の依頼の原文と設計は、ログインした開発者だけが読めるため、入口には出さない。
async function loadShowcase() {
  try {
    const r = await fetch("/site/sample/showcase.json");
    if (!r.ok) return null;
    const page = await r.json();
    // 見本のファイルに残る DREAM の実験と、その版だけの写真は出さない
    const inv = page.invention ?? {};
    inv.experiments = (inv.experiments ?? []).filter(isShownRun);
    page.images = shownImages(page.images, inv.experiments);
    return page;
  } catch { return null; }
}

/** 公開中の発明（新しい順）。0 件のときだけ見本。読めなければ Error を投げる。 */
async function loadItems() {
  const d = await api("/library?sort=new");
  if (d.items?.length) return { sample: false, items: d.items.map((x) => ({ ...x, model: `/library/${enc(x.id)}/model.glb`, key: null, page: `/inventions/${enc(x.id)}` })) };
  const r = await fetch("/site/sample/list.json").catch(() => null);
  if (!r?.ok) return { sample: false, items: [] };
  return { sample: true, items: (await r.json()).items.map((x) => ({ ...x, model: `/site/sample/models/${enc(x.id)}.glb`, key: x.id })) };
}

/** 最初の画面に立てる試作品：紹介の見本と同じ発明（無ければ一覧の最初）。一覧が読めないときは紹介の見本そのもの。 */
function pickFeature(items, page) {
  const feat = items?.find((x) => x.id === page?.id) ?? items?.find((x) => FEATURED.test(x.name)) ?? items?.[0] ?? null;
  if (feat) return feat;
  if (!page) return null;
  // 一覧が読めないときの代わり（結果の欄は無いので、見本とだけ書く）
  return { id: page.id, name: page.invention.name, revision: page.invention.revision, mount: page.invention.mount, sample: true, fallback: true,
    model: `/site/sample/models/${enc(page.id)}.glb`, key: null, page: `/inventions/${enc(page.id)}` };
}

// 区切りは全角の空白でなく余白で取る（行末の全角空白が枠の外へはみ出さないように）
const sub = (x) => { const s = el("span", "shelf-sub"); s.append(el("span", "sep", `Rev.${x.revision}`), resultText(x)); return s; };
/** 結果の短い言い方：「持ち上げて置く実験で目安を満たした」。合格・不合格とは言わない。安全に関わる計測は合否を出さない。 */
const resultText = (x) => {
  const r = shownResult(x);
  if (!r) return NO_RESULT;
  const what = runName(r.title);
  if (r.safety) return `${what}は安全に関わるため合否なし`;
  return `${what}で${r.after.passed === true ? "目安を満たした" : r.after.passed === false ? "目安に届かない" : "合否なし"}`;
};
const metricNodes = (e) => e.metrics.filter((m) => m.primary).flatMap((m, i) => [...(i ? ["・"] : []), el("span", "nw", `${m.label} ${m.display} ${m.unit}`)]);

/** 分解・実験の場面の文（紹介の見本から）。 */
function fillStory(feat, page) {
  const inv = page?.invention;
  if (inv) {
    if (inv.designSource !== "ai") $("parts-h").textContent = "依頼文から部品を組み立てる";
    if (inv.request) quoteLines($("request"), `「${inv.request}」`);
    if (inv.parts) $("part-list").textContent = `使った部品は${[...new Set(inv.parts.map((p) => p.label))].join("・")}です。`;
    facts(inv);
  }

  phraseBreaks(document.querySelector("main"));
}

// ---------------- 新しく公開された発明：板を1枚ずつ送る ----------------
const GAL_MAX = 6, GAL_MS = 6000;

/** 新しく公開された発明の板（新しい順に最大6件）。出した発明の並びを返す。 */
function fillNewest(items, sample) {
  const ul = $("newest");
  ul.removeAttribute("aria-busy");
  const list = [...items].sort((a, b) => b.publishedAt.localeCompare(a.publishedAt)).slice(0, GAL_MAX);
  $("newest-meta").textContent = items.length === 0 ? "まだ公開された発明はありません。"
    : sample ? "まだ公開された発明がないため、見本を出しています。" : `公開中 ${items.length} 件のうち新しい ${list.length} 件`;
  ul.replaceChildren(...list.map((x, i) => slide(x, i, list.length)));
  phraseBreaks(ul);
  return list;
}

/** 板1枚：左に名前・何をするものか・最新の実験の数値・版と使う場面・詳しく見る、右に試作品。 */
function slide(x, i, n) {
  const li = el("li", "gal-slide");
  li.setAttribute("role", "group");
  li.setAttribute("aria-roledescription", "スライド");
  li.setAttribute("aria-label", `${i + 1} / ${n}：${x.name}`);
  const t = el("div", "gal-text");
  const sub = el("p", "gal-sub");
  if (x.sample) sub.append(el("span", "sample", "見本"));
  const scenes = (x.sceneTags ?? []).map((s) => s.label).join("・");
  sub.append(el("span", "sep", `Rev.${x.revision}`), scenes ? `${scenes}で使う` : "");
  t.append(el("h3", "gal-name", x.name), el("p", "gal-sum", x.summary));
  const r = shownResult(x);
  if (r) {
    const fig = el("p", "gal-fig");
    fig.append(el("span", "v", r.after.display), el("span", "u", r.unit));
    const label = el("p", "gal-fig-l");
    const verdict = r.safety ? "安全に関わるため合否なし" : r.after.passed === true ? "目安を満たした" : r.after.passed === false ? "目安に届かない" : "合否なし";
    const from = r.before && r.before.revision !== r.after.revision ? `。Rev.${r.before.revision} では ${r.before.display} ${r.unit}` : "";
    label.append(`${r.label}（${runName(r.title)}、Rev.${r.after.revision}）`, el("br"), el(r.after.passed === true && !r.safety ? "b" : "span", null, verdict), from);
    t.append(fig, label);
  } else t.append(el("p", "gal-none", NO_RESULT));
  t.append(sub);
  const go = el("a", "btn gal-go", "詳しく見る");
  go.href = x.page;
  go.setAttribute("aria-label", `${x.name}を詳しく見る`);
  t.append(go);
  const pic = el("div", "gal-pic");
  const img = el("img");
  img.alt = `IMPOSSIBLE LAB で作った、${x.name}の試作品`;
  img.decoding = "async";
  pic.append(img);
  li.append(t, pic);
  return li;
}

/** 写真だけで見せる（3D が使えないとき）：研究所で撮った写真。無ければ板の右は空けておく。 */
function slidePhotos(list) {
  [...$("newest").children].forEach((li, i) => {
    const img = li.querySelector(".gal-pic img"), x = list[i];
    if (!img || !x?.thumb) return;
    img.classList.add("photo");
    img.onload = () => img.classList.add("ready");
    img.src = x.thumb;
  });
}

/**
 * 送り：今の板を真ん中に置き、両隣の端を見せる。今の板の点が棒に伸び、GAL_MS かけて満ちたら次の板へ（最後の次は最初）。
 * 点を押すとその板へ、丸いボタンで止める・再開する。指で横に払う、隣の板を押す、点の上で左右の矢印でも送れる。
 * 画面の外に出たときと、タブが隠れたときは満ちるのを止める。動きを減らす設定では自動で送らない。
 */
function gallery(list, onShow) {
  const gal = $("gal"), track = $("newest"), dots = $("gal-dots"), play = $("gal-play"), ctl = $("gal-ctl");
  const slides = [...track.children];
  let cur = -1;
  const links = (s) => [...s.querySelectorAll("a, button")];
  const place = () => {
    const s = slides[cur];
    if (!s) return;
    const off = s.offsetLeft + s.offsetWidth / 2 - track.clientWidth / 2;
    track.style.transform = `translateX(${-off}px)`;
  };
  const dotEls = list.map((x, i) => {
    const b = el("button", "gal-dot");
    b.type = "button";
    b.setAttribute("aria-label", `${i + 1} 件目：${x.name}`);
    b.append(el("i"));
    b.addEventListener("click", () => go(i));
    dots.append(b);
    return b;
  });
  function go(i) {
    i = (i + slides.length) % slides.length;
    if (i === cur) return;
    cur = i;
    slides.forEach((s, j) => {
      const on = j === i;
      s.classList.toggle("on", on);
      s.setAttribute("aria-hidden", on ? "false" : "true");
      for (const a of links(s)) a.tabIndex = on ? 0 : -1;
    });
    dotEls.forEach((d, j) => {
      d.setAttribute("aria-current", j === i ? "true" : "false");
      d.classList.remove("run");
    });
    // 満ちる棒を最初から（クラスを付け直して動きをやり直す）
    if (dotEls[i]) { void dotEls[i].offsetWidth; dotEls[i].classList.add("run"); }
    place();
    onShow?.(i);
  }
  if (slides.length < 2) { ctl.hidden = true; go(0); return; }
  ctl.hidden = false;
  gal.style.setProperty("--dur", `${GAL_MS}ms`);
  if (reduced) { gal.classList.add("still"); play.hidden = true; }
  dots.addEventListener("animationend", (e) => { if (e.animationName === "gal-fill") go(cur + 1); });
  play.addEventListener("click", () => {
    const paused = gal.classList.toggle("paused");
    play.setAttribute("aria-label", paused ? "自動で送るのを再開する" : "自動で送るのを止める");
  });
  dots.addEventListener("keydown", (e) => {
    if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
    e.preventDefault();
    go(cur + (e.key === "ArrowRight" ? 1 : -1));
    dotEls[cur].focus();
  });
  // 隣の板を押すとその板へ（今の板の中のリンクはそのまま）。横に払うと隣へ
  let x0 = null, moved = false;
  track.addEventListener("pointerdown", (e) => { x0 = e.clientX; moved = false; });
  track.addEventListener("pointermove", (e) => { if (x0 != null && Math.abs(e.clientX - x0) > 10) moved = true; });
  track.addEventListener("pointerup", (e) => {
    if (x0 == null) return;
    const dx = e.clientX - x0;
    x0 = null;
    if (Math.abs(dx) > 48) go(cur + (dx < 0 ? 1 : -1));
  });
  track.addEventListener("pointercancel", () => { x0 = null; });
  track.addEventListener("click", (e) => {
    const s = e.target.closest(".gal-slide");
    if (moved) { e.preventDefault(); moved = false; return; }
    if (s && !s.classList.contains("on")) { e.preventDefault(); go(slides.indexOf(s)); }
  });
  // 見えている間だけ満ちる
  gal.classList.add("hold");
  let seen = false;
  const sync = () => gal.classList.toggle("hold", !seen || document.hidden);
  new IntersectionObserver(([e]) => { seen = e.isIntersecting; sync(); }, { threshold: 0.35 }).observe(gal);
  document.addEventListener("visibilitychange", sync);
  new ResizeObserver(place).observe(track);
  go(0);
}

/**
 * 板の試作品：描く場所（キャンバス）は1つだけ。今の板の右へ動かし、その試作品をゆっくり回す。
 * ほかの板には、同じ描き方で止めた絵を置く（板が見え始めてから、順に作る）。
 */
async function galleryStage(list) {
  const { THREE, createRenderer, createScene, loadModel, measure, stageRing, dress, aim } = await import("./stage3d.js");
  const canvas = el("canvas", "gal-3d");
  canvas.setAttribute("aria-hidden", "true");
  const renderer = createRenderer({ canvas });
  const cam = new THREE.PerspectiveCamera(26, 1, 0.01, 100);
  const pics = [...$("newest").children].map((li) => li.querySelector(".gal-pic"));
  const cache = new Map();
  let cur = null, want = -1, yaw = 0.6, last = null;
  const STILL_YAW = 0.6;

  const prepare = (i) => {
    if (!cache.has(i)) {
      cache.set(i, loadModel(list[i].model, list[i].key).then(async (root) => {
        const sc = createScene(renderer);
        sc.add(root);
        const m = measure(root);
        const floating = list[i].mount?.id === "head";
        // 床の灰色の板は置かない（黒い板の上で四角く切れて見えるため）。床に置くものは、影だけを受ける面と発明台の輪
        const lights = await dress(sc, root, m, { floating: true });
        if (!floating) {
          sc.add(stageRing(m.center, m.floor, m.halfWidth));
          const ground = new THREE.Mesh(new THREE.PlaneGeometry(m.radius * 10, m.radius * 10), new THREE.ShadowMaterial({ opacity: 0.55 }));
          ground.rotation.x = -Math.PI / 2;
          ground.position.set(m.center.x, m.floor - 0.002, m.center.z);
          ground.receiveShadow = true;
          sc.add(ground);
        }
        return { sc, m, lights, floating };
      }));
    }
    return cache.get(i);
  };

  function draw(s, y, w, h) {
    fit(renderer, w, h);
    cam.aspect = w / h;
    aim(cam, s.m.center, s.m.fit * 1.05, y, s.floating ? -0.12 : 0.3);
    cam.updateProjectionMatrix();
    s.lights.light(y);
    renderer.render(s.sc, cam);
  }

  // 止めた絵：板の右と同じ大きさで描いて画像にし、今の板の絵に描き戻す
  async function still(i) {
    const s = await prepare(i);
    const img = pics[i]?.querySelector("img");
    const w = pics[i].clientWidth, h = pics[i].clientHeight;
    if (!img || !w || !h || img.classList.contains("ready")) return;
    draw(s, STILL_YAW, w, h);
    img.onload = () => img.classList.add("ready");
    img.src = canvas.toDataURL("image/webp", 0.9);
    last = null;
    frame(performance.now());
  }

  async function show(i) {
    want = i;
    pics[i].prepend(canvas);
    const s = await prepare(i);
    if (want !== i) return;
    cur = s;
    wake();
  }

  function frame(now) {
    const dt = last == null ? 0 : Math.min(0.1, (now - last) / 1000);
    last = now;
    if (!cur) return;
    const w = canvas.clientWidth, h = canvas.clientHeight;
    if (!w || !h) return;
    if (!reduced) yaw += dt * 0.3;
    draw(cur, yaw, w, h);
  }

  let visible = false, raf = 0, stills = false;
  const loop = (now) => {
    raf = 0;
    frame(now);
    if (visible && !document.hidden && !reduced) raf = requestAnimationFrame(loop);
  };
  const wake = () => { if (!raf) raf = requestAnimationFrame(loop); };
  new IntersectionObserver(([e]) => {
    visible = e.isIntersecting;
    if (!visible) return;
    wake();
    if (stills) return;
    stills = true;
    (async () => { for (let i = 0; i < list.length; i++) { try { await still(i); } catch { /* その板の右は空けておく */ } } })();
  }, { rootMargin: "200px 0px" }).observe($("gal"));
  document.addEventListener("visibilitychange", () => { if (!document.hidden) wake(); });
  new ResizeObserver(wake).observe(canvas);
  return { show };
}

/** 公開中の発明品の行。 */
function fillShelf(items, sample) {
  $("others-count").textContent = `${items.length} 件${sample ? "・すべて見本" : ""}`;
  $("rows").replaceChildren(...items.map((x, i) => {
    const li = el("li", "shelf-row");
    li.dataset.i = i;
    const a = el("a");
    a.href = x.page;
    // 絵は 3D から止めた絵を後で入れる。3D が使えない時だけ研究所の写真（rowPhoto）
    const img = el("img");
    Object.assign(img, { alt: `IMPOSSIBLE LAB の発明台に置いた、${x.name}`, width: 160, height: 120 });
    img.dataset.photo = x.thumb ?? "";
    // 絵ができるまでは、左の台と同じ黒い枠だけを見せる（壊れた画像の印と代わりの文字を出さない）
    const pic = el("span", "shelf-pic");
    pic.append(img);
    a.append(pic);
    // 行は製品名と、何回直してどうだったかだけ（説明の文は発明のページで読む）
    const txt = el("span", "shelf-txt");
    txt.append(el("span", "shelf-name", x.name), sub(x));
    a.append(txt);
    li.append(a);
    return li;
  }));
  $("sample-note").textContent = sample ? "載っている発明は見本です。IMPOSSIBLE LAB の動作確認で作った記録で、実在の発案者はいません。" : "";
  phraseBreaks($("rows").parentElement);
  phraseBreaks(document.querySelector("footer"));
}

/** 行の絵を研究所の写真に戻す。写真も無い行は文字だけにする。 */
function rowPhoto(row) {
  const img = row?.querySelector("img");
  if (!img || img.getAttribute("src")) return;
  if (img.dataset.photo) { img.loading = "lazy"; img.src = img.dataset.photo; return; }
  img.parentElement.remove();
  row.classList.add("nopic");
}

/** 一覧が読めなかったとき：新しい発明と公開中の発明品の場所に、理由と「もう一度読む」を出す。 */
function fillFailed(x, retry) {
  const msg = loadError("発明", x);
  const ul = $("newest");
  ul.removeAttribute("aria-busy");
  $("newest-meta").textContent = "読み込めませんでした";
  const li = el("li", "fail");
  li.append(failBox(msg, retry));
  ul.replaceChildren(li);
  $("others-count").textContent = "読み込めませんでした";
  const li2 = el("li");
  li2.append(failBox(msg, retry));
  $("rows").replaceChildren(li2);
  phraseBreaks(ul);
  phraseBreaks($("rows"));
}

// 依頼の原文：2行に分かれるとき、助詞や読点の後のうち真ん中に近い所で分ける（スマホでは自然に折り返す）
function quoteLines(node, text) {
  const ps = phrases(text);
  let at = -1, best = Infinity, len = 0;
  const total = [...text].length;
  ps.forEach((p, i) => {
    len += [...p].length;
    if (i < ps.length - 1 && /[をにでがは、]$/.test(p) && Math.abs(len - total / 2) < best) { best = Math.abs(len - total / 2); at = i; }
  });
  if (at < 0) { node.textContent = text; return; }
  node.replaceChildren(ps.slice(0, at + 1).join(""), el("br", "br-wide"), ps.slice(at + 1).join(""));
}

// 実験の場面：最初の実験、改良の依頼と変えた値、その後の実験を順に（多いときは最後の5つ）
function facts(inv) {
  const ex = [...(inv.experiments ?? [])].sort((a, b) => a.revision - b.revision);
  const revs = (inv.revisions ?? []).filter((r) => r.parent != null);
  const first = ex[0];
  // 実験の結果がまだ無ければ、そう書いて改良の依頼だけを並べる。数値を出したときだけ、その下に数値の注記を1つ置く
  $("test-note").hidden = !first;
  $("test-note").textContent = first ? VALUE_NOTE : "";
  if (!first) {
    $("test-title").textContent = NO_RESULT;
    $("facts").replaceChildren(...revs.slice(-5).map(revisionFact));
    return;
  }
  $("test-title").replaceChildren(el("span", "sep", runName(first.title)), `${first.conditions.map((c) => `${c.label} ${c.value}`).join("、")}`);
  const events = [];
  for (const e of ex) {
    const rev = revs.find((r) => r.revision === e.revision);
    if (rev) events.push({ rev });
    events.push({ e });
  }
  $("facts").replaceChildren(...events.slice(-5).map(({ e, rev }) => {
    if (!e) return revisionFact(rev);
    const li = el("li");
    li.append(el("span", "who-said", `Rev.${e.revision} の実験`),
      el("span", e.passed && !e.safety ? "pass sep" : "sep", e.safety ? "安全に関わる計測" : e.passed ? "目安を満たした" : "目安に届かない"), ...metricNodes(e));
    return li;
  }));
}

/** 改良の依頼の1行：依頼の言葉と、変えた値。 */
function revisionFact(rev) {
  const li = el("li");
  const change = rev.changes.map((c) => `${c.label.split("：").pop()} ${c.before} → ${c.after}`).join("、");
  li.append(el("span", "who-said", `Rev.${rev.revision} への改良の依頼`), document.createTextNode(`「${rev.request}」`), el("span", "change", change));
  return li;
}

// ---------------- 最初の画面から実験まで残る試作品 ----------------
const SETTLE = 2.6; // 組み上がって落ち着くまでの秒
const CYAN = 0x2fe3e6;

async function storyStage(item, inv) {
  const { THREE, createRenderer, createScene, loadModel, measure, stageRing } = await import("./stage3d.js");
  const canvas = $("stage");
  const renderer = createRenderer({ canvas });
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  const scene = createScene(renderer);
  // 部品の名前の入った 3D（紹介の見本）が読めないときは、だれでも取れる 3D で立てる（部品の名前が無いので、組み上げと分解は無し）
  const root = await loadModel(item.model, item.key).catch((e) => (item.plainModel ? loadModel(item.plainModel, null) : Promise.reject(e)));

  const m = measure(root);
  const c = m.center, H = m.size.y;
  // 試作品は中心の縦の軸で回す
  const pivot = new THREE.Group();
  pivot.position.set(c.x, 0, c.z);
  root.position.x -= c.x; root.position.z -= c.z;
  pivot.add(root);
  scene.add(pivot);
  scene.updateMatrixWorld(true);
  root.traverse((o) => { if (o.isMesh) { o.castShadow = true; o.receiveShadow = true; } });

  // 部品（名前の付いた節）ごと：組み上がる前の位置と、分解したときの位置（親の座標で持つ）
  const labels = new Map((inv?.parts ?? []).map((p) => [p.id, p.label]));
  const types = new Map((inv?.parts ?? []).map((p) => [p.id, p.type]));
  const lit = changedPartTypes(inv);
  const top = root.getObjectByName("invention") ?? root;
  const box = new THREE.Box3();
  const parts = top.children.filter((o) => o.name).map((o) => {
    box.setFromObject(o);
    const pc = box.getCenter(new THREE.Vector3());
    const d = pc.clone().sub(c);
    const flat = new THREE.Vector3(d.x, 0, d.z);
    if (flat.lengthSq() > 1e-6) flat.normalize();
    const away = new THREE.Vector3(d.x * 0.9, d.y * 0.55, d.z * 0.9).addScaledVector(flat, H * 0.1);
    const local = o.parent.worldToLocal(pc.clone().add(away)).sub(o.parent.worldToLocal(pc.clone()));
    const mats = [];
    o.traverse((n) => {
      if (n.isMesh) mats.push({ m: n.material, opacity: n.material.opacity, transparent: n.material.transparent, depthWrite: n.material.depthWrite, color: n.material.color?.clone() });
    });
    // 組み上がる前は、試作品の外側から寄ってくる
    const from = o.parent.worldToLocal(pc.clone().addScaledVector(flat, H * 0.18)).sub(o.parent.worldToLocal(pc.clone()));
    return { o, rest: o.position.clone(), restRot: o.rotation.z, low: box.min.y, from, away: local, mats, label: labels.get(o.name), lit: lit.has(types.get(o.name)) };
  }).sort((a, b) => a.low - b.low);
  parts.forEach((p, i) => {
    p.start = 0.25 + i * 0.09;
    p.lift = H * (0.5 + i * 0.035);
    p.spin = (i % 2 ? 1 : -1) * 0.35;
  });

  // 分解の場面の部品の名前（同じ名前の部品は1つだけに付ける）
  const tagsBox = $("tags");
  const tags = [];
  for (const p of parts) {
    if (!p.label || tags.some((t) => t.label === p.label)) continue;
    const t = el("span", "tag", p.label);
    tagsBox.append(t);
    tags.push({ label: p.label, part: p, node: t });
  }

  // 床：影だけを受ける面と、研究所の発明台の輪
  const floor = new THREE.Mesh(new THREE.PlaneGeometry(m.radius * 10, m.radius * 10), new THREE.ShadowMaterial({ opacity: 0.6 }));
  floor.rotation.x = -Math.PI / 2; floor.position.set(c.x, m.floor - 0.001, c.z); floor.receiveShadow = true;
  scene.add(floor);
  const ring = stageRing(c, m.floor, m.halfWidth);
  ring.traverse((n) => { if (n.material) { n.material.transparent = true; n.material.opacity = 0; } });
  scene.add(ring);

  // 光：右上からの主な光で影を落とし、後ろからの光で形の縁を浮かせる
  const key = scene.children.find((o) => o.isDirectionalLight);
  key.position.copy(c).add(new THREE.Vector3(1.1, 2.6, 1.5).multiplyScalar(m.radius * 2.2));
  key.target.position.copy(c); scene.add(key.target);
  key.castShadow = true;
  key.shadow.mapSize.set(2048, 2048);
  key.shadow.bias = -0.0004; key.shadow.normalBias = 0.01;
  Object.assign(key.shadow.camera, { left: -m.radius * 2, right: m.radius * 2, top: m.radius * 2, bottom: -m.radius * 2, near: 0.01, far: m.radius * 14 });
  const rim = new THREE.DirectionalLight(0xd8f6ff, 1.5);
  rim.position.copy(c).add(new THREE.Vector3(-1.4, 1.8, -2.4).multiplyScalar(m.radius * 2));
  rim.target.position.copy(c); scene.add(rim, rim.target);

  const cam = new THREE.PerspectiveCamera(22, 1, 0.01, 200);
  const partsText = $("parts-text");
  const cyan = new THREE.Color(CYAN);
  const v = new THREE.Vector3();

  // スクロールの位置から、分解の量・左右の位置・実験の場面への移り具合を出す
  function scrollState() {
    const vh = innerHeight;
    const u = (vh - $("parts").getBoundingClientRect().top) / vh;  // 分解の場面の上端が画面の下 → 0、上 → 1
    const w = (vh - $("test").getBoundingClientRect().top) / vh;   // 実験の場面について同じ
    if (reduced) {
      // 動きを減らす設定：途中の動きは見せず、場面ごとの姿に切り替える
      const inTest = w > 0.5, inParts = !inTest && u > 0.5;
      return { toScene: u > 0.5 ? 1 : 0, explode: inParts ? 1 : 0, test: inTest ? 1 : 0, leave: 0 };
    }
    return {
      toScene: smooth(u, 0, 1),
      explode: smooth(u, 0.35, 1) * (1 - smooth(w, -0.05, 0.4)),
      test: smooth(w, 0.1, 0.6),
      leave: smooth(w, 0, 0.3),
    };
  }

  function pose(t, s) {
    const lift = s.explode * H * 0.12;
    for (const p of parts) {
      const k = ease((t - p.start) / 0.8);
      p.o.position.copy(p.rest).addScaledVector(p.away, s.explode).addScaledVector(p.from, 1 - k);
      p.o.position.y += (1 - k) * p.lift;
      p.o.rotation.z = p.restRot + (1 - k) * p.spin;
      const a = clamp((t - p.start) / 0.3);
      for (const s2 of p.mats) {
        s2.m.transparent = a < 1 || s2.transparent;
        s2.m.depthWrite = a < 1 ? false : s2.depthWrite;
        s2.m.opacity = s2.opacity * a;
        // 実験の場面では、改良で値を変えた部品を水色（データの色）に寄せる
        if (s2.color && p.lit) s2.m.color.copy(s2.color).lerp(cyan, s.test * 0.55);
      }
      p.o.visible = a > 0;
    }
    pivot.position.y = lift;
    const r = ease(t / 0.7), sc = 0.75 + 0.25 * r;
    ring.scale.setScalar(sc);
    ring.position.set(c.x * (1 - sc), m.floor * (1 - sc), c.z * (1 - sc));
    ring.traverse((n) => { if (n.material) n.material.opacity = r; });
  }

  // 画面の中で試作品の中心を置く位置（画面の左上を 0,0 とした割合）と、画面の高さに占める割合。
  // 最初の画面は高さいっぱいで真ん中（見出しは左下、ボタンは右下）。スマホは見出しより上の真ん中。
  // 分解は見出しの下の真ん中、実験は左寄り（文は真ん中から右）
  function layout(s, w, vh) {
    const phone = NARROW.matches;
    const barh = bar.offsetHeight;
    const a = barh + 16, b = phone ? barh + heroH.offsetTop - 12 : barh + hero.offsetHeight - 16;
    const room = Math.max(140, b - a);
    const heroY = a + room / 2;
    const heroShare = room * 0.92 / vh;
    const sceneY = phone ? 0.25 * vh : lerp(0.7, 0.56, s.test) * vh;
    const sceneShare = phone ? 0.36 : lerp(0.48, 0.66, s.test);
    return {
      x: phone ? 0.5 : lerp(0.5, 0.3, s.test),
      y: lerp(heroY, sceneY, s.toScene) / vh,
      share: lerp(heroShare, sceneShare, s.toScene) / (1 + 0.45 * s.explode),
      pitch: 0.2 + 0.12 * s.explode,
      side: phone ? 0.8 : lerp(0.6, 0.42, s.test),
    };
  }

  let yaw = reduced ? 0.3 : -0.9, last = null;
  const held = Number.parseFloat(new URLSearchParams(location.search).get("t")); // ?t=秒：その時刻の姿に止める（画面の確認用）
  const still = Number.isFinite(held) ? held : reduced ? SETTLE + 4.6 : null;

  function frame(now) {
    const t = still ?? (now - t0) / 1000;
    const dt = last == null ? 0 : Math.min(0.1, (now - last) / 1000);
    last = now;
    const w = canvas.clientWidth, h = canvas.clientHeight;
    if (!w || !h) return;
    const s = scrollState();
    fit(renderer, w, h);
    if (partsText) partsText.style.opacity = !NARROW.matches && !reduced ? String(1 - s.leave) : "";
    // 組み上がる間に正面へ回り込み、その後はゆっくり回る。分解の間は止め、実験の場面では少し速く回る
    if (still == null) yaw += dt * (t < SETTLE ? 0.9 / SETTLE : 0.08 + 0.2 * s.test) * (1 - s.explode);
    pivot.rotation.y = still != null && !reduced ? -0.9 + 0.9 * ease(t / SETTLE) + 0.08 * Math.max(0, t - SETTLE) : yaw;

    cam.aspect = w / h;
    const vh = innerHeight;
    const L = layout(s, w, vh);
    const view = Math.max(H / L.share, Math.hypot(m.size.x, m.size.z) / (L.side * cam.aspect));
    const d = view / (2 * Math.tan(THREE.MathUtils.degToRad(cam.fov / 2)));
    const dolly = 1 + 0.12 * (1 - ease(t / SETTLE));
    const aimAt = v.set(c.x, c.y + s.explode * H * 0.12, c.z);
    cam.position.set(aimAt.x, aimAt.y + Math.sin(L.pitch) * d * dolly, aimAt.z + Math.cos(L.pitch) * d * dolly);
    cam.lookAt(aimAt);
    // 舞台（キャンバス）は画面の上端に止まるまでは下にずれているので、その分を引いて置く
    const top = canvas.getBoundingClientRect().top;
    cam.setViewOffset(w, h, (0.5 - L.x) * w, (0.5 * h) - (L.y * vh - top), w, h);
    cam.updateProjectionMatrix();
    pose(t, s);
    renderer.render(scene, cam);
    placeTags(s, w, h);
  }

  // 部品の名前：分解しきった頃に出す。試作品の右にある部品は右へ、左は左へ。重なれば下へずらす
  function placeTags(s, w, h) {
    const show = clamp((s.explode - 0.55) / 0.35);
    if (!tags.length) return;
    const cx = (() => { v.set(c.x, c.y, c.z).project(cam); return (v.x + 1) / 2 * w; })();
    const sides = { l: [], r: [] };
    for (const t of tags) {
      box.setFromObject(t.part.o).getCenter(v).project(cam);
      const x = (v.x + 1) / 2 * w, y = (1 - v.y) / 2 * h;
      const right = x >= cx;
      (right ? sides.r : sides.l).push({ t, x, y, right });
    }
    for (const list of [sides.l, sides.r]) {
      list.sort((a, b) => a.y - b.y);
      let floorY = -Infinity;
      for (const q of list) { q.y = Math.max(q.y, floorY + 38); floorY = q.y; }
      for (const q of list) {
        const n = q.t.node, tw = (q.t.w ??= n.offsetWidth);
        const gap = 34;
        const x = q.right ? Math.min(w - tw - 16, q.x + gap) : Math.max(16, q.x - gap - tw);
        n.style.transform = `translate(${Math.round(x)}px, ${Math.round(q.y - 16)}px)`;
        n.style.opacity = show;
      }
    }
  }

  // 見えている間だけ描く
  let visible = true, t0 = null, raf = 0;
  const loop = (now) => {
    raf = 0;
    if (t0 == null) t0 = now;
    frame(now);
    if (visible && !document.hidden && (still == null || moving)) raf = requestAnimationFrame(loop);
    moving = false;
  };
  let moving = false;
  const wake = () => { moving = true; if (!raf) raf = requestAnimationFrame(loop); };
  new IntersectionObserver(([e]) => { visible = e.isIntersecting; if (visible) wake(); }).observe(story);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) wake(); });
  addEventListener("scroll", wake, { passive: true });
  new ResizeObserver(wake).observe(canvas);
  wake();
}

// 改良で値を変えた部品の種類（変えた値の名前 → それを受け持つ機能 → 部品）
function changedPartTypes(inv) {
  const out = new Set();
  if (!inv) return out;
  for (const r of inv.revisions ?? []) {
    for (const ch of r.changes ?? []) {
      const block = ch.label.split("：")[0];
      for (const n of inv.needs ?? []) {
        if (!n.blocks?.some((b) => b.label === block)) continue;
        const id = /（([a-z0-9-]+)）/.exec(n.how ?? "")?.[1];
        const part = inv.parts.find((p) => p.id === id);
        if (part) out.add(part.type);
      }
    }
  }
  return out;
}

// ---------------- 公開中の発明品：選んだ行の試作品を左に立てる ----------------
async function shelf(items) {
  const { THREE, createRenderer, createScene, loadModel, measure, stageRing, dress, aim } = await import("./stage3d.js");
  const canvas = $("shelf");
  const renderer = createRenderer({ canvas });
  const cam = new THREE.PerspectiveCamera(26, 1, 0.01, 100);
  const cache = new Map();
  let cur = null, want = -1, yaw = 0.5, last = null, since = 0;
  const STILL_YAW = 0.6;
  const rows = [...document.querySelectorAll(".shelf-row")];

  const prepare = (i) => {
    if (!cache.has(i)) {
      cache.set(i, loadModel(items[i].model, items[i].key).then(async (root) => {
        const sc = createScene(renderer);
        sc.add(root);
        const m = measure(root);
        // 撮影台（床・影・光）。頭の上に付けるものは床に置かず、少し下から見上げる
        const floating = items[i].mount?.id === "head";
        if (!floating) sc.add(stageRing(m.center, m.floor, m.halfWidth));
        const lights = await dress(sc, root, m, { floating });
        return { sc, m, root, baseY: root.position.y, lights, floating };
      }));
    }
    return cache.get(i);
  };

  function draw(s, y, w, h) {
    fit(renderer, w, h);
    cam.aspect = w / h;
    cam.updateProjectionMatrix();
    aim(cam, s.m.center, s.m.fit * 1.02, y, s.floating ? -0.2 : 0.32);
    s.lights.light(y);
    renderer.render(s.sc, cam);
  }

  async function show(i) {
    want = i;
    const ready = await prepare(i);
    if (want === i) { cur = ready; since = performance.now(); wake(); }
  }

  // 行の絵：左の台と同じ撮影台・同じ向きで止めた絵にする（研究所の写真は撮る向きや明るさがまちまちなため。2026-12-08）
  async function still(i) {
    const img = rows[i]?.querySelector("img");
    if (!img || img.getAttribute("src")) return;
    const s = await prepare(i);
    const w = img.clientWidth, h = img.clientHeight;
    if (!w || !h) throw new Error("no size");
    s.root.position.y = s.baseY;
    draw(s, STILL_YAW, w, h);
    img.src = canvas.toDataURL("image/webp", 0.9);
    // 左の台を描き戻す（まだ何も選んでいなければ空にする）
    last = null;
    if (cur) frame(performance.now()); else renderer.clear();
  }

  function frame(now) {
    const dt = last == null ? 0 : Math.min(0.1, (now - last) / 1000);
    last = now;
    if (!cur) return;
    const w = canvas.clientWidth, h = canvas.clientHeight;
    if (!w || !h) return;
    if (!reduced) yaw += dt * 0.35;
    // 入れ替わった頭の上の試作品は、少し下から上がって止まる（床に置いたものは床から動かさない）
    const k = reduced || !cur.floating ? 1 : ease((now - since) / 450);
    cur.root.position.y = cur.baseY - (1 - k) * cur.m.radius * 0.15;
    draw(cur, yaw, w, h);
  }

  let visible = false, raf = 0;
  const loop = (now) => {
    raf = 0;
    frame(now);
    if (visible && !document.hidden && !reduced) raf = requestAnimationFrame(loop);
  };
  const wake = () => { if (!raf) raf = requestAnimationFrame(loop); };
  new IntersectionObserver(([e]) => { visible = e.isIntersecting; if (visible) wake(); }).observe(canvas);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) wake(); });
  new ResizeObserver(wake).observe(canvas);

  // 行が見え始めたら、上から順に1枚ずつ作る。作れなかった行は研究所の写真に戻す
  const queue = [];
  let busy = false;
  const drain = async () => {
    if (busy) return;
    busy = true;
    while (queue.length) {
      const i = queue.shift();
      try { await still(i); } catch { rowPhoto(rows[i]); }
    }
    busy = false;
  };
  const near = new IntersectionObserver((entries) => {
    for (const e of entries) {
      if (!e.isIntersecting) continue;
      near.unobserve(e.target);
      queue.push(rows.indexOf(e.target));
    }
    queue.sort((a, b) => a - b);
    drain();
  }, { rootMargin: "300px 0px" });
  rows.forEach((r) => near.observe(r));
  return { show };
}

// 行を選ぶ：のせる・フォーカスする・画面の真ん中を通る
function rowsControl(items, onPick) {
  const rows = [...document.querySelectorAll(".shelf-row")];
  let on = -1;
  const pick = (i) => {
    if (i === on) return;
    on = i;
    rows.forEach((r, j) => r.classList.toggle("on", j === i));
    onPick(i);
  };
  rows.forEach((r, i) => {
    r.addEventListener("pointerenter", () => pick(i));
    r.addEventListener("focusin", () => pick(i));
  });
  // 3D の帯を上に止めて行を下に積むのはスマホだけ（title.css の公開中の発明の条件と同じ）
  const phone = matchMedia("(max-width: 760px)");
  let seen = null;
  const watch = () => {
    seen?.disconnect();
    // スマホでは上に止まる試作品の帯のすぐ下、広い画面では画面の真ん中を通った行
    seen = new IntersectionObserver((entries) => {
      for (const e of entries) if (e.isIntersecting) pick(rows.indexOf(e.target));
    }, { rootMargin: phone.matches ? "-40% 0px -50% 0px" : "-45% 0px -45% 0px" });
    rows.forEach((r) => seen.observe(r));
  };
  watch();
  phone.addEventListener("change", watch);
  pick(0);
}

// ---------------- はじめる ----------------
const page = await loadShowcase();

/** 一覧を読み、新しい発明と公開中の発明品の行を出す。読めなければ、その場所に理由と「もう一度読む」。 */
async function loadLists() {
  let got;
  try { got = await loadItems(); } catch (x) { fillFailed(x, () => loadLists()); return null; }
  const newest = fillNewest(got.items, got.sample);
  fillShelf(got.items, got.sample);
  // 板の試作品は 3D、使えなければ研究所の写真
  if (newest.length) {
    let stage = null;
    try { stage = await galleryStage(newest); } catch { stage = null; slidePhotos(newest); }
    gallery(newest, (i) => stage?.show(i).catch(() => {}));
  } else document.querySelector(".gal")?.remove();
  if (got.items.length === 0) { document.querySelector(".others")?.remove(); return got; }
  // 3D が使えないときは、行の写真をそのまま左に出す
  let picker = null;
  try { picker = await shelf(got.items); } catch { picker = null; document.querySelectorAll(".shelf-row").forEach(rowPhoto); }
  const stageBox = document.querySelector(".others-stage");
  rowsControl(got.items, (i) => {
    if (picker) { picker.show(i); return; }
    const x = got.items[i];
    if (!x.thumb) return;
    let img = stageBox.querySelector("img");
    if (!img) { img = el("img"); img.alt = ""; stageBox.append(img); stageBox.classList.add("photo"); }
    img.src = x.thumb;
  });
  return got;
}

const got = await loadLists();
const feat = pickFeature(got?.items, page);
if (feat) {
  const shown = page && page.id === feat.id ? page : null; // 立てる試作品と紹介の記録は同じ発明に限る
  fillStory(feat, shown);
  // だれでも取れる 3D からは部品の名前と種類を外している（D-92）。組み上げと分解は部品の名前で動かすので、
  // 紹介の見本は、運営が作った見本の 3D（部品の名前入り。部品の名前は紹介の文にも出している）で立てる
  const item = shown ? { ...feat, model: `/site/sample/models/${enc(shown.id)}.glb`, key: shown.id, plainModel: feat.model } : feat;
  try {
    await storyStage(item, shown?.invention);
  } catch {
    story.classList.add("no3d");
  }
} else {
  story.classList.add("no3d");
}
