// 発明の1件のページ（/inventions/<公開 ID>）。
// ・ライブラリーから読む。ライブラリーに無い ID で見本のファイル（sample/pages）があるときだけ、見本と書いて出す。
//   つながらないときは見本へ切り替えず、その場所に理由と「もう一度読む」を出す（見つからない・取り下げはサーバーが 404・410 の画面にする）。
// ・だれでも見られるのは、名前・何をするものか・3D と写真・実験の結果の要点・ほしいと採用の数。
//   依頼の原文・部品表・しくみ・実験の条件・改良の履歴・前提と課題は、ログインした開発者（と公開した発案者・運営）だけに出す。
// ・詳しい内容の構成は写真の数によらず決まっている：実験の記録 → まだ確かめていないこと → 部品表としくみ → 改良の履歴 → 前提と課題。
// ・しくみには製品のしくみだけを書く。実験で確かめていない要望（未実験）と、研究所では確かめられない要望は「まだ確かめていないこと」に分ける。
// ・実験の結果は REALITY（重さと電力を入れた計算）だけを出す。見本のファイルに残る DREAM の記録は読んだときに除く。
// ・数値の板は1枚：数値のすぐ下に目安を満たしたかと目安、その下に何をどの版で測ったか、最後に数値の注記を1つ。
//   安全に関わる計測は合否を出さない。結果が無ければ、数値の板は出さずに「実験の結果はまだありません」とだけ書く。
// 文字はすべて textContent で入れる（公開データをそのまま HTML にしない）。
import { $, el, date, isShownRun, NO_RESULT, phraseBreaks, runName, shownImages, VALUE_NOTE } from "./text.js";
import { api, failBox, idOf, loadError, markInvalid, mountAccount, stamp } from "./session.js";

// 要望の確かめ方（アプリの設計の確認の画面と同じ言い方）
const SOURCE = { ai: "AI の改良案", offline: "用意した改良案", manual: "手で直した", unknown: "記録なし" };
const SAFETY_NOTE = "安全に関わる計測のため合否なし";
// 製品にするときの発案者の希望（Quest の公開の画面で選ぶ。許諾ではない）
const TERMS = { free: "無償で使ってほしい", royalty: "使用料を相談したい", codevelop: "一緒に開発したい", undecided: "まだ決めていない" };

const id = /^\/inventions\/([a-z0-9-]{3,40})$/.exec(location.pathname)?.[1] ?? "";
const enc = encodeURIComponent;
/** 図面（STEP）と閉じた形（STL）をサーバーで作れる発明の入口（詳しい内容を読める人で、部品の形と位置の記録がある版だけ）。 */
let cadApi = null;
const PHONE = matchMedia("(max-width: 760px)");
const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;

/** 目安を満たしたかの言葉（合格・不合格とは言わない）。 */
const verdict = (e) => (e.safety ? SAFETY_NOTE : e.passed === true ? "目安を満たした" : e.passed === false ? "目安に届かない" : "合否なし");
const primaries = (e) => e.metrics.filter((m) => m.primary);
/** 計算し直した数の見せ方（100 以上は整数、10 以上は小数 1 桁、ほかは 2 桁まで）。 */
const short = (v) => String(Number(v.toFixed(Math.abs(v) >= 100 ? 0 : Math.abs(v) >= 10 ? 1 : 2)));
/**
 * 合否の確かさ（アプリの結果の画面の「この実験の条件」と同じ文。2026-12-07）：偶然で決まる所を変えた計算し直しと、係数の幅（悲観の値）。
 * 安全に関わる計測は合否を出さないので、何も出さない。計算していない実験も出さない。
 */
function recheckLines(e) {
  // サーバーで同じ計算をし直した照合（プロキシが付けたもの。2026-12-07）。安全に関わる実験にも出す（合否は出さず、値がそろったかだけ）
  const v = e.serverCheck;
  const server = !v ? [] : v.status === "match" ? ["サーバーで同じ計算をし直して、値が一致"]
    : v.status === "error" ? ["サーバーで計算し直せなかった"]
    : [`サーバーで計算し直すと値が違う（${v.keys.map((k) => (k === "passed" ? "合否" : e.metrics.find((m) => m.key === k)?.label ?? k)).join("・")}）`];
  if (e.safety) return server;
  const out = [...server];
  const s = e.sweep;
  if (s) out.push(`偶然で決まる所を変えた ${s.runs} 回のうち ${s.passed} 回合格${s.metric ? `（${s.metric} ${short(s.min)}〜${short(s.max)}${s.unit ? ` ${s.unit}` : ""}）` : ""}`);
  const c = e.coefRange;
  if (c?.level === "robust") out.push(c.varied === 0 ? "係数の幅：係数の幅で結果が変わらず、合格" : "係数の幅：悲観の値でも合格"); // taste-skill-ignore robust はアプリの段の名前（画面には出さない）
  else if (c?.level === "nominal") out.push(`係数の幅：悲観の値では不合格（${c.failedMetric}：${c.pessimistic}）`);
  return out;
}
const metricText = (m) => `${m.label} ${m.display} ${m.unit}`.trim();
/** 部品の ID（core など）を文から外す。 */
const noIds = (s) => s.replace(/（[a-z0-9_-]+(?:・[a-z0-9_-]+)*）/gi, "").replace(/\s{2,}/g, " ").trim();

// ---------------- 読む ----------------
/**
 * ログインしていれば詳しい内容つきの入口、していなければだれでも見られる入口から読む。
 * ライブラリーに無い（404・410）ときだけ見本のファイルを探す。つながらないときは Error を投げる（見本にしない）。
 */
async function load(user) {
  try {
    if (user) {
      // 詳しい内容を読める人は、部品の名前が入った 3D（部品を押すと光る）。ほかの人には名前を外した 3D（2026-12-09）
      try {
        const page = await api(`/api/library/${enc(id)}`);
        return { page, model: page.detail ? `/api/library/${enc(id)}/model.glb` : `/library/${enc(id)}/model.glb`, live: true };
      }
      catch (x) { if (x.status !== 401) throw x; } // ログインが切れていたら、だれでも見られる形で読む
    }
    return { page: await api(`/library/${enc(id)}`), model: `/library/${enc(id)}/model.glb`, live: true };
  } catch (x) {
    if (x.status !== 404 && x.status !== 410) throw x;
    const r = await fetch(`/site/sample/pages/${enc(id)}.json`).catch(() => null);
    if (!r?.ok) throw x;
    return { page: await r.json(), model: `/site/sample/models/${enc(id)}.glb`, live: false };
  }
}

/** 見本のファイルに残る DREAM の実験と、その版だけの実験と結果の写真を除く（ライブラリーから読んだものは、もう除いてある）。 */
function onlyShown(page) {
  const inv = page.invention;
  inv.experiments = (inv.experiments ?? []).filter(isShownRun);
  page.images = shownImages(page.images, inv.experiments);
  return page;
}

// ---------------- 最初の盤 ----------------
function render(page, me, live) {
  const inv = page.invention;
  document.title = `${inv.name} | IMPOSSIBLE LIBRARY`;
  $("name").textContent = inv.name;
  $("name").classList.toggle("long", [...inv.name].length > 15);
  $("summary").textContent = inv.summary;
  $("rev").textContent = `Rev.${inv.revision}`;

  // 名前の下の1行：見本の印と、発案者・分類・付ける所・版・部品と実験の数・公開日
  const meta = $("meta");
  meta.replaceChildren();
  if (page.sample) meta.append(el("span", "sample", "見本"));
  if (page.creator.publicId && live) {
    const a = el("a", null, `発案者 ${page.creator.name}`);
    a.href = `/creators/${enc(page.creator.publicId)}`;
    meta.append(a);
  } else meta.append(page.creator.publicId ? `発案者 ${page.creator.name}` : "発案者は匿名");
  // 項目ごとに折り返さない（「実験 3 回」が行をまたがないように）
  const scenes = (inv.sceneTags ?? []).map((x) => x.label).join("・");
  for (const t of [inv.tags.map((x) => x.label).join("・"), scenes ? `${scenes}で使う` : "", `${inv.mount.label}に付ける`, `Rev.${inv.revision}`,
    `部品 ${inv.partCount} 点`, `実験 ${inv.experiments.length} 回`, `${date(page.publishedAt)} 公開`].filter(Boolean)) meta.append("　", el("span", "nw", t));

  figures(page, inv);
  demand(page, me, live);
  actions(page, me, live);
  experiments(page, inv);
  cadApi = live && page.detail && page.cad ? `/api/library/${enc(page.id)}` : null;
  if (page.detail) details(inv);
  else locked(page, me, live);
  $("sample-note").textContent = page.sample
    ? "このページは見本です。IMPOSSIBLE LAB の動作確認で作った記録で、実在の発案者はいません。"
    : `${date(page.updatedAt)} 更新。公開を取り下げると、このページは見られなくなります。`;
  if (live) reportLink(page);
}

/**
 * 主な結果（一覧の結果の欄と同じ選び方）：いちばん多くの版で測った実験の、いちばん新しい版。
 * 前の版でも測っていれば、値が変わった主な計測を出し、前の値を添える（0 → 0 のような変わらない比べは並べない）。
 */
function mainResult(inv) {
  const runs = inv.experiments.filter((e) => primaries(e).length);
  if (!runs.length) return null;
  const groups = new Map();
  for (const e of runs) groups.set(e.title, [...(groups.get(e.title) ?? []), e]);
  const revs = (g) => new Set(g.map((x) => x.revision)).size, top = (g) => Math.max(...g.map((x) => x.revision));
  const group = [...groups.values()].sort((a, b) => revs(b) - revs(a) || top(b) - top(a))[0].sort((a, b) => a.revision - b.revision);
  const last = group[group.length - 1];
  const first = group.find((e) => e.revision < last.revision) ?? null;
  const prev = (key) => first?.metrics.find((x) => x.key === key);
  const m = primaries(last).find((x) => { const p = prev(x.key); return p && p.value !== x.value; }) ?? primaries(last)[0];
  const fm = prev(m.key);
  return { e: last, m, before: fm && fm.value !== m.value ? { e: first, m: fm } : null };
}

/** 数値の板（1枚）。結果が無ければ、数値は出さずに短い文だけにする。 */
function figures(page, inv) {
  const fig = $("fig");
  const r = mainResult(inv);
  if (!r) { fig.classList.add("none"); fig.replaceChildren(el("p", "fig-none", NO_RESULT)); return; }
  const { e, m, before } = r;
  const v = $("fig-value");
  v.replaceChildren();
  if (before) v.append(el("span", "was", before.m.display), el("span", "arrow", "→"));
  v.append(m.display, el("small", null, m.unit));
  // 項目の途中で折り返さないよう、1項目ずつまとめて置く（「目安 雨を／防いだ割合」と切れないように）
  const state = $("fig-state");
  state.replaceChildren(el("span", "nw", verdict(e)));
  // 目安は「・」で区切った条件ごとにまとめ、条件と条件の間でだけ折り返す
  if (!e.safety && e.criteria) {
    state.append("　");
    e.criteria.split("・").forEach((c, i) => state.append(...(i ? ["・"] : []), el("span", "nw", i ? c : `目安 ${c}`)));
  }
  $("fig-label").textContent = `${m.label}。`;
  const where = [`${runName(e.title)}で測った ${before ? `Rev.${before.e.revision} と ` : ""}Rev.${e.revision} の値。`];
  // 主な計測が2つ以上あれば残りも書く（ほかの計測は実験の記録の表にある）
  const rest = primaries(e).filter((x) => x.key !== m.key);
  if (rest.length) where.push(`${rest.map(metricText).join("・")}。`);
  $("fig-where").textContent = where.join("");
  $("fig-note").textContent = VALUE_NOTE;
}

/** ほしいの行（名前のすぐ下）：ほしい人の数（サイトと VR の合計）を大きく、採用の数を横に。ログインした人は1回押せる。 */
function demand(page, me, live) {
  const box = $("wants");
  const big = el("p", "w-big");
  big.append(el("span", "w-l", "ほしい"), el("span", "v num", String(page.wants ?? 0)), el("span", "w-u", "人"));
  const small = el("p", "w-sub");
  const n = (x, u) => { const s = el("span", "num", String(x)); s.append(el("small", null, u)); return s; };
  small.append("採用 ", n(page.adoptions, "件"));
  const act = el("div", "w-act");
  const note = el("p", "w-note");
  note.setAttribute("role", "status");
  box.replaceChildren(big, small, act);
  if (!live) { act.append(el("p", "w-note", "見本の発明には、ほしいを押せません。")); return; }
  if (!me) {
    const a = el("a", "btn s sm", "ログインして、ほしいを押す");
    a.href = `/login?next=${enc(location.pathname)}`;
    act.append(a);
    return;
  }
  if (me.kind === "operator") return;
  if (page.own) { act.append(el("p", "w-note", "自分の発明のほしいは数えません。")); return; }
  const b = el("button", `btn s sm want${page.wanted ? " on" : ""}`);
  b.append(heart(), el("span", null, page.wanted ? "ほしいを押しました" : "ほしい"));
  b.type = "button";
  b.disabled = Boolean(page.wanted);
  // 押したあとは取り消せる（2026-12-14）
  const undo = el("button", "txt", "取り消す");
  undo.type = "button";
  undo.setAttribute("aria-label", "ほしいを取り消す");
  undo.addEventListener("click", async () => {
    undo.disabled = true; note.textContent = "";
    try {
      const r = await api(`/api/library/${enc(page.id)}/want/cancel`, { method: "POST", body: {} });
      Object.assign(page, { wants: r.wants, wanted: false });
      demand(page, me, live);
      phraseBreaks($("wants"));
      $("wants").querySelector("button.want")?.focus();
    } catch (x) { note.textContent = x.message; undo.disabled = false; }
  });
  b.addEventListener("click", async () => {
    b.disabled = true; note.textContent = "";
    b.classList.add("on");
    burst(b.querySelector("svg"));
    try {
      const r = await api(`/api/library/${enc(page.id)}/want`, { method: "POST", body: {} });
      Object.assign(page, { wants: r.wants, wanted: !r.own });
      const v = $("wants").querySelector(".w-big .v");
      v.textContent = String(page.wants ?? 0);
      // 粒が消えてから「押しました」に描き直す（先に描き直すとボタンの幅が変わり、ハートが粒から離れる）
      const redraw = () => { demand(page, me, live); phraseBreaks($("wants")); };
      if (calm()) { redraw(); return; }
      v.animate([{ transform: "scale(1.3)" }, { transform: "scale(1)" }], { duration: 420, easing: "cubic-bezier(.2,.9,.3,1.4)" });
      setTimeout(redraw, 800);
    } catch (x) { note.textContent = x.message; b.classList.remove("on"); b.disabled = false; }
  });
  act.append(b);
  if (page.wanted) act.append(undo);
  act.append(note);
}

const calm = () => matchMedia("(prefers-reduced-motion: reduce)").matches;

/** ほしいのハート。押す前は線だけ、押したら水色で塗る（.want.on）。 */
function heart() {
  const s = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  s.setAttribute("viewBox", "0 0 20 20");
  s.setAttribute("aria-hidden", "true");
  const p = document.createElementNS("http://www.w3.org/2000/svg", "path");
  p.setAttribute("d", "M10 17s-6.5-4.1-6.5-8.6A3.6 3.6 0 0 1 10 6.2a3.6 3.6 0 0 1 6.5 2.2C16.5 12.9 10 17 10 17Z");
  s.append(p);
  return s;
}

/** ハートから粒がはじける。粒はボタンの中に置き、ハートの中心から飛ばす。 */
function burst(at) {
  if (!at || calm()) return;
  at.animate([{ transform: "scale(1)" }, { transform: "scale(.6)" }, { transform: "scale(1.35)" }, { transform: "scale(1)" }],
    { duration: 520, easing: "ease-out" });
  const host = at.parentElement, r = at.getBoundingClientRect(), h = host.getBoundingClientRect();
  const layer = el("span", "burst");
  layer.setAttribute("aria-hidden", "true");
  layer.style.left = `${r.left - h.left + r.width / 2}px`;
  layer.style.top = `${r.top - h.top + r.height / 2}px`;
  const ring = el("span", "burst-ring");
  layer.append(ring);
  ring.animate([{ transform: "scale(.2)", opacity: 0.9 }, { transform: "scale(1.6)", opacity: 0 }], { duration: 480, easing: "ease-out", fill: "forwards" });
  const n = 12;
  for (let i = 0; i < n; i++) {
    const a = (i / n) * Math.PI * 2 + (Math.random() - 0.5) * 0.35;
    const d = 30 + Math.random() * 20, size = i % 3 === 0 ? 8 : 6;
    const dot = el("span", `burst-dot${i % 2 ? " ink" : ""}`);
    dot.style.width = dot.style.height = `${size}px`;
    layer.append(dot);
    const x = Math.cos(a) * d, y = Math.sin(a) * d;
    dot.animate([
      { transform: "translate(-50%,-50%) translate(0,0) scale(1)", opacity: 1 },
      { transform: `translate(-50%,-50%) translate(${x * 0.8}px,${y * 0.8}px) scale(.9)`, opacity: 1, offset: 0.6 },
      { transform: `translate(-50%,-50%) translate(${x}px,${y + 6}px) scale(0)`, opacity: 0 },
    ], { duration: 620 + Math.random() * 160, easing: "cubic-bezier(.15,.7,.3,1)", fill: "forwards" });
  }
  host.append(layer);
  setTimeout(() => layer.remove(), 900);
}

// ---------------- 採用（登録した開発者が、目的と理由を書いて採用する） ----------------
function actions(page, me, live) {
  const text = $("act-text"), acts = $("act-acts"), note = $("act-note");
  const adopt = el("button", "btn", "採用する");
  adopt.type = "button";
  acts.replaceChildren();
  note.textContent = "";
  text.textContent = "採用は、発案者との連絡を始める宣言です。製品にしてよいという許諾ではありません。";
  const terms = $("terms");
  terms.hidden = !TERMS[page.terms];
  if (TERMS[page.terms]) { terms.replaceChildren(el("span", "terms-l", "発案者の希望"), el("b", null, TERMS[page.terms])); }
  if (!live) { text.textContent = "見本の発明は採用できません。採用は、公開された発明のページでできます。"; return; }
  if (!me) {
    const login = el("a", "btn", "ログインして採用する");
    login.href = `/login?next=${enc(location.pathname)}`;
    const join = el("a", "txt", "開発者の新規登録");
    join.href = `/signup?next=${enc(location.pathname)}`;
    acts.append(login, join);
    return;
  }
  if (me.kind === "creator") { text.textContent = page.own ? "あなたが公開した発明です。採用されると、お知らせが届き、相手とやりとりできます。" : "採用できるのは、登録した開発者です。"; return; }
  if (me.kind === "operator") { text.textContent = "運営のアカウントでは採用できません。"; return; }
  // メールアドレスを確認するまでは、検討中と採用はできない（SERVICE_READINESS 19）
  if (!me.emailVerified) {
    text.textContent = "メールアドレスを確認すると、検討中と採用ができます。登録したアドレスに届いたメールのリンクを開いてください。";
    acts.append(verifyLink());
    return;
  }
  if (page.mine?.adopted) {
    text.textContent = `${me.name}として採用しました。発案者とのやりとりが始まっています。採用の取り消しと終えるのは、やりとりの画面からできます。`;
    const a = el("a", "btn", "やりとりを開く");
    a.href = page.mine.threadId ? `/messages/${page.mine.threadId}` : "/messages";
    acts.append(a);
    return;
  }
  // 発案者に断られたら、もう採用も質問もできない（2026-12-14）
  const ended = page.mine?.lastEnd;
  if (page.mine?.declined) {
    text.textContent = "発案者が、この発明の採用を断りました。この発明は、もう採用も質問もできません。";
    if (ended?.threadId) { const a = el("a", "txt", "終わったやりとりを開く"); a.href = `/messages/${ended.threadId}`; acts.append(a); }
    return;
  }
  if (ended) {
    const by = ended.by === "creator" ? "発案者が" : "";
    text.textContent = `${ended.at ? date(ended.at) + "に" : ""}${by}${ended.end === "cancelled" ? "採用を取り消しました" : "採用を終えました"}。もう一度採用できます。`;
  }
  adopt.addEventListener("click", () => adoptDialog(page, me));
  // 採用の前の質問：開いていれば、そのやりとりへ。無ければ質問を書く
  let ask;
  if (page.mine?.questionThreadId) {
    ask = el("a", "txt", "質問のやりとりを開く");
    ask.href = `/messages/${page.mine.questionThreadId}`;
  } else {
    ask = el("button", "txt", "採用の前に質問する");
    ask.type = "button";
    ask.addEventListener("click", () => askDialog(page, me, live));
  }
  const considering = Boolean(page.mine?.considering);
  const c = el("button", "txt", considering ? "検討中を取り消す" : "検討中にする");
  c.type = "button";
  c.setAttribute("aria-pressed", String(considering));
  note.textContent = considering ? "検討中です。発案者には、だれかを伏せて知らせています。" : "検討中にすると、だれかを伏せて発案者に知らせます。あとで取り消せます。";
  c.addEventListener("click", async () => {
    c.disabled = true;
    try {
      const r = await api(`/api/library/${enc(page.id)}/consider${considering ? "/cancel" : ""}`, { method: "POST", body: {} });
      page.mine = { ...(page.mine ?? {}), considering: r.considering };
      actions(page, me, live);
      phraseBreaks($("act"));
      $("act").querySelector("button[aria-pressed]")?.focus();
    } catch (x) { note.textContent = x.message; c.disabled = false; }
  });
  acts.append(adopt, ask, c);
}

const MAX_ASK = 500;

/** 採用の前に発案者へ質問する（名前と紹介が伝わる。採用の数には入らない。2026-12-14）。 */
function askDialog(page, me, live) {
  const dlg = el("dialog", "dlg");
  dlg.setAttribute("aria-labelledby", "dlg-h");
  const form = el("form", "form");
  form.noValidate = true;
  const h = el("h2", null, "採用の前に質問する");
  h.id = "dlg-h";
  const lead = el("p", "dlg-lead", `${page.invention.name}の発案者に、採用する前に聞きたいことを送れます。採用ではないので、採用の数には入りません。`);
  const who = el("p", "note", `${me.name}として送ります。名前・所属・専門・紹介が発案者に伝わり、2人だけのやりとりになります。採用すると、同じやりとりのまま続けられます。`);
  const label = el("label", "field");
  const s = el("span", null, "聞きたいこと");
  s.append(el("small", "req", "必須"), el("small", null, `${MAX_ASK} 字まで`));
  const ta = el("textarea");
  ta.rows = 5; ta.maxLength = MAX_ASK; ta.required = true;
  ta.setAttribute("aria-required", "true");
  label.append(s, ta);
  const err = el("p", "err");
  err.setAttribute("role", "alert");
  idOf(err, "err");
  const ok = el("button", "btn p sm", "送る");
  ok.type = "submit";
  const no = el("button", "btn s sm", "やめる");
  no.type = "button";
  no.addEventListener("click", () => dlg.close());
  const acts = el("div", "acts");
  acts.append(ok, no);
  form.append(h, lead, who, label, err, acts);
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const text = ta.value.trim();
    if (!text) { err.textContent = "聞きたいことを書いてください。"; markInvalid(ta, err); ta.focus(); return; }
    ok.disabled = true; err.textContent = "";
    try {
      const r = await api(`/api/library/${enc(page.id)}/ask`, { method: "POST", body: { text } });
      dlg.close();
      page.mine = { ...(page.mine ?? {}), questionThreadId: r.threadId };
      actions(page, me, live);
      $("act-note").textContent = "質問を送りました。発案者の返事は、やりとりの画面に届きます。";
      phraseBreaks($("act"));
      $("act").querySelector("a.txt")?.focus();
    } catch (x) { err.textContent = x.message; ok.disabled = false; }
  });
  dlg.append(form);
  dlg.addEventListener("close", () => dlg.remove());
  document.body.append(dlg);
  dlg.showModal();
  phraseBreaks(dlg);
  ta.focus();
  idOf(ta, "ask");
}

const MIN_REASON = 30, MAX_REASON = 200;

function adoptDialog(page, me) {
  const dlg = el("dialog", "dlg");
  dlg.setAttribute("aria-labelledby", "dlg-h");
  const form = el("form", "form");
  form.noValidate = true;
  const h = el("h2", null, `${page.invention.name}を採用する`);
  h.id = "dlg-h";
  const promise = el("p", "dlg-lead", "採用は、発案者との連絡を始める宣言で、製品にする許諾ではありません。製品化の条件は、このあと発案者と話し合って決めます。");
  const who = el("p", "note", `${me.name}として採用します。名前・所属・専門・紹介が発案者に伝わり、2人だけのやりとりができます。`);
  // 目的
  const fs = el("fieldset", "field");
  const lg = el("legend", null, "目的");
  lg.append(el("small", "req", "必須"));
  fs.append(lg);
  const seg = el("div", "seg-r");
  for (const [v, t] of [["research", "研究のテーマにする"], ["product", "製品化を検討する"]]) {
    const l = el("label"), i = el("input");
    i.type = "radio"; i.name = "purpose"; i.value = v; i.required = true;
    l.append(i, el("span", null, t));
    seg.append(l);
  }
  fs.append(seg);
  // 理由
  const label = el("label", "field");
  const s = el("span", null, "採用する理由");
  s.append(el("small", "req", "必須"), el("small", null, `${MIN_REASON}〜${MAX_REASON} 字。発案者に伝わります`));
  const ta = el("textarea");
  ta.rows = 5; ta.maxLength = MAX_REASON; ta.required = true; ta.name = "reason";
  ta.setAttribute("aria-required", "true");
  const hint = el("p", "note", "書くこと：この発明のどこに惹かれたか、何に使いたいか、次にしたいこと。");
  hint.id = idOf(hint, "hint");
  ta.setAttribute("aria-describedby", hint.id);
  label.append(s, ta);
  const count = el("span", "count", `0 / ${MAX_REASON}`);
  const err = el("p", "err");
  err.setAttribute("role", "alert");
  idOf(err, "err");
  const ok = el("button", "btn p sm", "採用する");
  ok.type = "submit";
  const no = el("button", "btn s sm", "やめる");
  no.type = "button";
  no.addEventListener("click", () => dlg.close());
  const acts = el("div", "acts");
  acts.append(ok, no, count);
  form.append(h, promise, who, fs, label, hint, err, acts);
  const len = () => [...ta.value.trim()].length;
  ta.addEventListener("input", () => {
    const n = len();
    count.textContent = n < MIN_REASON ? `${n} / ${MAX_REASON}　あと ${MIN_REASON - n} 字` : `${n} / ${MAX_REASON}`;
    if (n >= MIN_REASON) err.textContent = "";
  });
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const purpose = new FormData(form).get("purpose");
    const reason = ta.value.trim();
    if (!purpose) { err.textContent = "目的を選んでください。"; markInvalid(seg.querySelector("input"), err); seg.querySelector("input").focus(); return; }
    if (len() < MIN_REASON) { err.textContent = `採用する理由を ${MIN_REASON} 字以上で書いてください。`; markInvalid(ta, err); ta.focus(); return; }
    ok.disabled = true; err.textContent = "";
    try {
      await api(`/api/library/${enc(page.id)}/adopt`, { method: "POST", body: { purpose, reason } });
      dlg.close();
      const fresh = await api(`/api/library/${enc(page.id)}`);
      Object.assign(page, fresh);
      demand(page, me, true);
      actions(page, me, true);
      phraseBreaks($("board-first"));
    } catch (x) { err.textContent = x.message; ok.disabled = false; }
  });
  dlg.append(form);
  dlg.addEventListener("close", () => dlg.remove());
  document.body.append(dlg);
  dlg.showModal();
  phraseBreaks(dlg);
  seg.querySelector("input").focus();
}

// ---------------- 運営に知らせる（規約に反する内容を見つけたとき。ログインしなくてもよい） ----------------
const REPORT = [["rights", "他人の権利を侵している"], ["personal", "個人を特定できる情報が載っている"], ["danger", "危険な使い方を勧めている"], ["other", "そのほか"]];

function reportLink(page) {
  const b = el("button", "txt meta-btn", "運営に知らせる");
  b.type = "button";
  b.addEventListener("click", () => reportDialog(page, b));
  $("meta").append("　", b);
}

function reportDialog(page, opener) {
  const MAX = 400;
  const dlg = el("dialog", "dlg");
  dlg.setAttribute("aria-labelledby", "dlg-h");
  const form = el("form", "form");
  form.noValidate = true;
  const h = el("h2", null, "運営に知らせる");
  h.id = "dlg-h";
  const what = el("p", "note", `${page.invention.name}について、規約に反すると思う所を運営に知らせます。`);
  const fs = el("fieldset", "field");
  fs.append(el("legend", null, "知らせる理由"));
  const seg = el("div", "seg-r col");
  for (const [v, t] of REPORT) {
    const l = el("label"), i = el("input");
    i.type = "radio"; i.name = "reason"; i.value = v; i.checked = v === "rights";
    l.append(i, el("span", null, t));
    seg.append(l);
  }
  fs.append(seg);
  const label = el("label", "field");
  const s = el("span", null, "くわしく");
  s.append(el("small", null, `${MAX} 字まで。運営だけが読みます`));
  const ta = el("textarea");
  ta.rows = 3; ta.maxLength = MAX; ta.name = "detail";
  label.append(s, ta);
  const err = el("p", "err");
  err.setAttribute("role", "alert");
  const ok = el("button", "btn p sm", "知らせる");
  ok.type = "submit";
  const no = el("button", "btn s sm", "やめる");
  no.type = "button";
  no.addEventListener("click", () => dlg.close());
  const acts = el("div", "acts");
  acts.append(ok, no);
  form.append(h, what, fs, label, err, acts);
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    ok.disabled = true; err.textContent = "";
    try {
      const d = new FormData(form);
      await api(`/api/library/${enc(page.id)}/report`, { method: "POST", body: { reason: d.get("reason"), detail: String(d.get("detail") ?? "").trim() } });
      form.replaceChildren(h, el("p", null, "運営に知らせました。運営が確かめて、規約に反していれば公開を取り下げます。"));
      phraseBreaks(form);
      const close = el("button", "btn s sm", "閉じる");
      close.type = "button";
      close.addEventListener("click", () => dlg.close());
      const a2 = el("div", "acts");
      a2.append(close);
      form.append(a2);
      close.focus();
      opener.replaceWith(el("span", null, "運営に知らせました"));
    } catch (x) { err.textContent = x.message; ok.disabled = false; }
  });
  dlg.append(form);
  dlg.addEventListener("close", () => dlg.remove());
  document.body.append(dlg);
  dlg.showModal();
  phraseBreaks(dlg);
}

// ---------------- 表と「すべて表示」 ----------------
/** 表を作る。cols は [見出し, 数の列か]。rows は td の配列（文字か要素）。 */
function table(cols, rows) {
  const t = el("table", "tbl dtbl");
  const hr = el("tr");
  for (const [label, num] of cols) hr.append(el("th", num ? "num" : null, label));
  const head = el("thead");
  head.append(hr);
  const body = el("tbody");
  for (const r of rows) body.append(r);
  t.append(head, body);
  return t;
}
const cell = (content, { cls = null, label = "" } = {}) => {
  // 値の無い所は灰色のダッシュ（0 とは分ける）
  const td = el("td", content === "—" ? [cls, "none"].filter(Boolean).join(" ") : cls);
  if (content instanceof Node) td.append(content); else if (content != null) td.textContent = String(content);
  if (label) td.dataset.l = label; // 電話では列の見出しの代わりに出す
  return td;
};

/** 長い表・一覧は最初の limit 件だけ出し、「すべて表示」で残りを開く。1件が2行（行と注記の行）のときは配列で渡す。 */
function collapse(container, items, limit, what) {
  const groups = items.map((g) => (Array.isArray(g) ? g : [g]));
  if (groups.length <= limit) return;
  const rest = groups.slice(limit).flat();
  for (const x of rest) x.hidden = true;
  const all = `${what} ${groups.length} 件をすべて表示`;
  const b = el("button", "txt more", all);
  b.type = "button";
  b.setAttribute("aria-expanded", "false");
  b.addEventListener("click", () => {
    const open = b.getAttribute("aria-expanded") !== "true";
    for (const x of rest) x.hidden = !open;
    b.setAttribute("aria-expanded", String(open));
    b.textContent = open ? `最初の ${limit} 件だけ表示` : all;
  });
  container.append(b);
}

/** 結果の欄：合否と、その下に合否の確かさ（計算し直した結果）。 */
function verdictCell(e) {
  const lines = recheckLines(e);
  if (!lines.length) return verdict(e);
  const d = el("div");
  d.append(el("span", "line", verdict(e)));
  for (const t of lines) {
    // 括弧の中（計測の名前と幅）は途中で折り返さない
    const s = el("span", "line recheck");
    const i = t.indexOf("（");
    if (i > 0) s.append(t.slice(0, i), el("span", "nw", t.slice(i))); else s.textContent = t;
    d.append(s);
  }
  return d;
}

// ---------------- 実験の記録（REALITY の全件）と写真 ----------------
function experiments(page, inv) {
  const list = [...inv.experiments].sort((a, b) => b.revision - a.revision);
  $("exp-count").textContent = `${list.length} 回`;
  const box = $("exp-table");
  if (list.length === 0) box.append(el("p", "note", `${NO_RESULT}。`));
  else {
    const detail = page.detail;
    const cols = [["版", false], ["実験", false], ["主な計測", false], ["結果", false], ["目安", false], ...(detail ? [["条件", false], ["条件の番号", true]] : [])];
    const rows = [], groups = [];
    for (const e of list) {
      const tr = el("tr");
      const what = el("b", null, e.title.replace(/（[^）]*）/g, "")); // 主な条件は条件の欄にある
      const ms = el("div");
      for (const m of primaries(e)) ms.append(el("span", "line nw", metricText(m)));
      tr.append(
        cell(`Rev.${e.revision}`, { cls: "nw" }), cell(what), cell(ms, { label: "主な計測" }),
        cell(verdictCell(e), { cls: e.safety ? "safety" : null, label: "結果" }),
        cell(e.safety && !detail ? "—" : e.criteria || "—", { label: "目安" }),
      );
      if (detail) {
        tr.append(cell(e.conditions.map((c) => `${c.label} ${c.value}`).join("・") || "—", { label: "条件" }), cell(String(e.seed), { cls: "num", label: "条件の番号" }));
      }
      rows.push(tr);
      groups.push([tr]);
      // ほかの計測と計算の注記（詳しい内容だけ）
      const others = detail ? e.metrics.filter((m) => !m.primary) : [];
      if (detail && (others.length || e.notes.length)) {
        const sub = el("tr", "sub-row");
        const td = el("td");
        td.colSpan = cols.length;
        const d = el("details");
        d.append(el("summary", null, `Rev.${e.revision} のほかの計測と計算の注記`));
        if (others.length) d.append(el("p", null, `ほかの計測：${others.map(metricText).join("・")}`));
        if (e.notes.length) { const ul = el("ul"); for (const n of e.notes) ul.append(el("li", null, n)); d.append(ul); }
        if (e.at) d.append(el("p", "sub", `${stamp(e.at)} に測った`));
        td.append(d);
        sub.append(td);
        rows.push(sub);
        groups[groups.length - 1].push(sub);
      }
    }
    box.append(table(cols, rows));
    collapse(box, groups, 6, "実験");
    if (!detail) box.append(el("p", "note", "条件・ほかの計測・計算の注記は、ログインした開発者が読めます。"));
  }
  // 写真：実験の様子 → 結果の画面の順。発明台の写真は上の回せる試作品と同じ物なので並べない
  // （3D を出せない時の代わりとして、上の試作品の場所でだけ使う。2026-12-08）
  const order = ["experiment", "result"];
  const images = (page.images ?? []).filter((m) => m.kind !== "stage").sort((a, b) => order.indexOf(a.kind) - order.indexOf(b.kind)).slice(0, 4);
  const w = { 1: "w6", 2: "w6", 3: "w4", 4: "w3" }[images.length];
  images.forEach((img, i) => {
    const fig = el("figure", `t ${w} h2 pic${i === 0 ? " shutter" : ""}`);
    const im = el("img");
    im.src = img.url; im.width = 720; im.height = 400; im.loading = "lazy"; im.alt = img.caption; im.decoding = "async";
    fig.append(im, el("figcaption", null, img.caption));
    $("board-exp").append(fig);
  });
}

// ---------------- 詳しい内容（ログインした開発者・公開した発案者・運営） ----------------
let partGroups = [];

// ---- 部品表：Yahoo!ショッピングの今の価格（Yahoo!デベロッパーネットワークの決まりに合わせ、取得日時とクレジットを添える） ----

function priceRow() {
  const tr = el("tr", "price-row closed");
  const td = el("td");
  td.colSpan = 6;
  td.dataset.l = "今の価格";
  tr.append(td);
  return tr;
}

async function togglePrice(btn, row, model) {
  const open = btn.getAttribute("aria-expanded") !== "true";
  btn.setAttribute("aria-expanded", String(open));
  btn.textContent = open ? "今の価格を閉じる" : "今の価格を見る";
  row.classList.toggle("closed", !open);
  if (!open || row.dataset.loaded === "1") return;
  const td = row.firstChild;
  td.replaceChildren(el("p", "note", "Yahoo!ショッピングから今の価格を取っています…"));
  try {
    const r = await api(`/api/prices?model=${encodeURIComponent(model)}`);
    row.dataset.loaded = "1";
    td.replaceChildren(pricePanel(r));
  } catch (x) {
    td.replaceChildren(el("p", "note", x.message));
  }
}

function pricePanel(r) {
  const yen = (n) => `${Math.round(n).toLocaleString("ja-JP")} 円`;
  const box = el("div", "prices");
  box.append(el("p", "sub", `Yahoo!ショッピングの今の価格（${stamp(r.fetchedAt)} に取得）。推定価格 ${yen(r.estimateJpy)} の 1/4〜4 倍の商品から、検索の上位 ${r.items.length} 件`));
  if (r.items.length) {
    const ul = el("ul", "price-list");
    for (const it of r.items) {
      const li = el("li");
      const a = el("a", null, it.name);
      a.href = it.url; a.target = "_blank"; a.rel = "noopener";
      li.append(el("span", "num", yen(it.priceJpy)), a, el("span", "sub", it.shop));
      ul.append(li);
    }
    box.append(ul);
  } else box.append(el("p", "note", "推定価格に近い商品が見つかりませんでした。"));
  const more = el("a", "txt", `Yahoo!ショッピングで「${r.query}」を探す`);
  more.href = r.searchUrl; more.target = "_blank"; more.rel = "noopener";
  box.append(more);
  box.append(el("p", "note", "価格と在庫は変わることがあります。買う前に、商品ページの価格を確かめてください。"));
  // クレジット：Yahoo!デベロッパーネットワークが決めた HTML をそのまま、価格の下に出す（https://developer.yahoo.co.jp/attribution/）
  const credit = el("p", "credit");
  credit.innerHTML = `<!-- Begin Yahoo! JAPAN Web Services Attribution Snippet -->
<span style="margin:15px 15px 15px 15px"><a href="https://developer.yahoo.co.jp/sitemap/">Webサービス by Yahoo! JAPAN</a></span>
<!-- End Yahoo! JAPAN Web Services Attribution Snippet -->`;
  box.append(credit);
  return box;
}

function details(inv) {
  $("request").textContent = inv.request || "依頼文の記録なし";
  // 部品表：同じ品番（無ければ同じ名前と役割）をまとめ、重さと価格の合計を出す（分かるものだけを足す）
  partGroups = [];
  for (const p of inv.parts) {
    const key = `${p.model || p.label}|${p.role}|${p.material}`;
    let g = partGroups.find((x) => x.key === key);
    if (!g) { g = { key, label: p.label, model: p.model ?? "", role: noIds(p.role || ""), parts: [] }; partGroups.push(g); }
    g.parts.push(p);
  }
  const cm = (m) => (m * 100 >= 10 ? Math.round(m * 100) : Math.round(m * 1000) / 10);
  const yen = (n) => `${Math.round(n).toLocaleString("ja-JP")} 円`;
  const priceRows = new Map();
  const rows = partGroups.map((g) => {
    const p = g.parts[0];
    const tr = el("tr");
    const b = el("button", "part-btn");
    b.type = "button";
    b.dataset.parts = g.parts.map((x) => x.id).join(",");
    b.setAttribute("aria-pressed", "false");
    b.append(el("b", null, g.parts.length > 1 ? `${g.label} ×${g.parts.length}` : g.label));
    if (g.role) b.append(el("span", "sub", g.role));
    if (p.origin === "assumed") b.append(el("span", "sub assumed", `計算で仮定した部品${p.basis ? `。重さは${p.basis}` : ""}`));
    else if (p.origin === "function") b.append(el("span", "sub", `機能の値から決まる部品${p.basis ? `。重さは${p.basis}` : ""}`));
    b.addEventListener("click", () => select(b.getAttribute("aria-pressed") === "true" ? null : g.parts.map((x) => x.id)));
    // 品番のある部品は、Yahoo!ショッピングの今の価格を押したときだけ引く（prices.ts。ためない）
    let modelCell = g.model || "—";
    if (g.model) {
      const box = el("span");
      box.append(el("span", "line", g.model));
      // 出典のある品番だけ、品番の下に出典を出す（出典の無い品番は表の下にまとめて 1 文。2026-12-07）
      if (p.modelBasis?.startsWith("出典：")) box.append(el("span", "line src", p.modelBasis));
      const pb = el("button", "txt price-tg", "今の価格を見る");
      pb.type = "button";
      pb.setAttribute("aria-expanded", "false");
      const row = priceRow();
      priceRows.set(tr, row);
      pb.setAttribute("aria-controls", idOf(row, "price"));
      pb.addEventListener("click", () => togglePrice(pb, row, g.model));
      box.append(pb);
      modelCell = box;
    }
    tr.append(
      cell(b), cell(modelCell, { label: "品番" }), cell([p.shape, p.material].filter(Boolean).join("・") || "—", { cls: "nw", label: "形と素材" }),
      cell(p.sizeM.some((v) => v > 0) ? `${p.sizeM.map(cm).join(" × ")} cm` : "—", { cls: "num nw", label: "幅×高さ×奥行" }),
      cell(p.massKg != null ? `${p.massKg.toFixed(2)} kg` : "—", { cls: "num nw", label: "1点の重さ" }),
      cell(p.priceJpy != null ? yen(p.priceJpy) : "—", { cls: "num nw", label: "1点の推定価格" }),
    );
    return tr;
  });
  const mass = inv.parts.filter((p) => p.massKg != null), price = inv.parts.filter((p) => p.priceJpy != null);
  const total = el("tr", "total");
  total.append(
    cell(`合計 ${inv.parts.length} 点`), cell(""), cell(""), cell(""),
    cell(mass.length ? `${mass.reduce((s, p) => s + p.massKg, 0).toFixed(2)} kg` : "—", { cls: "num nw", label: `分かる ${mass.length} 点の重さ` }),
    cell(price.length ? yen(price.reduce((s, p) => s + p.priceJpy, 0)) : "—", { cls: "num nw", label: `分かる ${price.length} 点の推定価格` }),
  );
  $("part-count").textContent = `${inv.parts.length} 点`;
  // 部品の行のすぐ下に、今の価格の行（押すまで閉じている）。「すべて表示」では行と一緒に出し入れする
  const pt = table([["部品", false], ["品番", false], ["形と素材", false], ["幅×高さ×奥行", true], ["1点の重さ", true], ["1点の推定価格", true]],
    [...rows.flatMap((r) => (priceRows.has(r) ? [r, priceRows.get(r)] : [r])), total]);
  $("parts").append(pt);
  const gaps = [mass.length < inv.parts.length ? `重さの分からない部品 ${inv.parts.length - mass.length} 点` : "", price.length < inv.parts.length ? `推定価格の無い部品 ${inv.parts.length - price.length} 点` : ""].filter(Boolean);
  if (gaps.length) $("parts").append(el("p", "note", `合計に入れていないもの：${gaps.join("・")}。`));
  const assumed = inv.parts.filter((p) => p.origin === "assumed");
  if (assumed.length) $("parts").append(el("p", "note", `${assumed.map((p) => p.label).join("・")}は設計に無く、実験の計算のために仮定した部品です。重さと推定価格の合計、実験の値には入っています。`));
  for (const basis of new Set(inv.parts.filter((p) => p.model && p.modelBasis && !p.modelBasis.startsWith("出典：")).map((p) => p.modelBasis))) $("parts").append(el("p", "note", basis));
  collapse($("parts"), rows.map((r) => (priceRows.has(r) ? [r, priceRows.get(r)] : r)), 8, "部品");

  // しくみ（要望ごと）。製品のしくみだけ。確かめ方は実験の記録と「まだ確かめていないこと」に出す。部品の ID は出さない（2026-12-09）
  const needs = $("needs");
  for (const n of inv.needs) {
    const li = el("li");
    li.append(el("p", "need", n.need), el("p", "what", noIds(n.how) || "しくみの記録なし"));
    needs.append(li);
  }

  // まだ確かめていないこと：実験で確かめられるのに、まだ実験していない要望（未実験）、今の版で測ったが目安に届かない・
  // 目安を決めていない要望と、研究所では確かめられない要望。
  // 確かめたかはサーバーが今の版の実験の記録から決める（check）。無い時は、確かめられない要望だけを出す
  const judged = inv.needs.some((n) => n.check);
  const todo = inv.needs.filter((n) => (n.check ? n.check.state !== "checked" : n.status === "unverifiable"));
  $("todo-count").textContent = `${todo.length} 件`;
  if (todo.length === 0) $("todo").append(el("p", "note", judged ? "設計の要望は、すべて今の版の実験で目安を満たしました。" : "記録なし"));
  else {
    const trows = todo.map((n) => {
      const tr = el("tr");
      const state = n.check?.state ?? "unverifiable";
      const open = state !== "unverifiable";
      const plans = n.check?.plans ?? [];
      const by = `「${(n.check?.by ?? []).join("」「")}」`;
      const how = !open ? noIds(n.note) || "この研究所の実験では確かめられない"
        : state === "short" ? `今の版の${by}の実験で測ったが、目安に届かなかった`
        : state === "measured" ? `今の版の${by}の実験で測ったが、この要望の目安を決めていない`
        : plans.length ? `「${plans.join("」か「")}」の実験で確かめられる`
        : n.check.anyExperiment ? "目安を決めれば、どの実験でも確かめられる" : "確かめる実験がまだ決まっていない";
      const label = { untested: "未実験", short: "目安に届かない", measured: "測っただけ", unverifiable: "確かめられない" }[state] ?? "未実験";
      tr.append(cell(n.need, { label: "要望" }), cell(label, { cls: "nw", label: "状態" }), cell(how, { label: open ? "確かめるには" : "理由" }));
      return tr;
    });
    $("todo").append(table([["要望", false], ["状態", false], ["確かめるには・理由", false]], trows));
  }

  // 改良の履歴（全件。新しい順）
  const revs = [...inv.revisions].sort((a, b) => b.revision - a.revision);
  $("rev-count").textContent = `${revs.length} 回`;
  if (revs.length === 0) $("revisions").append(el("p", "note", "まだ改良していません。"));
  else {
    const rrows = revs.map((r) => {
      const tr = el("tr");
      const ch = el("div");
      for (const c of r.changes) { const p = el("span", "line"); p.append(`${c.label} `, el("span", "nw", `${c.before} → ${c.after}`)); ch.append(p); }
      if (!r.changes.length) ch.append("—");
      tr.append(
        cell(`Rev.${r.revision}`, { cls: "nw" }), cell(r.request || r.summary || "記録なし", { label: "改良の依頼" }),
        cell(ch, { label: "変えた値" }), cell(SOURCE[r.source] ?? "", { label: "作り方" }),
        cell(r.resultChanged ? "変わった" : "変わらない", { label: "実験の結果" }),
      );
      return tr;
    });
    $("revisions").append(table([["版", false], ["改良の依頼", false], ["変えた値", false], ["作り方", false], ["実験の結果", false]], rrows));
    collapse($("revisions"), rrows, 6, "改良");
  }

  // 前提と課題（全件。長ければ畳む）
  const assumptions = $("assumptions");
  // 単純化した計算の説明は、実験で確かめた要望の分だけ（まだ実験していない要望の計算はしていない）
  const untested = inv.needs.filter((n) => n.check?.state === "untested").map((n) => `${n.need}：`);
  const simplified = inv.research.simplified.filter((a) => !untested.some((u) => a.startsWith(u)));
  const aItems = [...inv.research.assumptions, ...simplified].map((a) => el("li", null, noIds(a)));
  if (aItems.length === 0) aItems.push(el("li", "note", "記録なし"));
  assumptions.append(...aItems);
  collapse(assumptions.parentElement, aItems, 8, "前提");
  // 確かめられない要望は「まだ確かめていないこと」に出すので、ここには並べない
  const lines = [...inv.developer.challenges];
  const cItems = lines.map((c) => el("li", null, noIds(c)));
  if (cItems.length === 0) cItems.push(el("li", "note", "記録なし"));
  $("challenges").append(...cItems);
  spec(inv);
  if (inv.users) { const u = $("users"); u.hidden = false; u.textContent = `使う人：${inv.users}`; }
  for (const k of ["board-spec", "board-todo", "board-parts", "board-revs", "board-notes"]) $(k).hidden = false;
}

/** 読んだ発明（3D の場所を、図面の書き出しで使う）。 */
let source = { model: "" };

// ---------------- 仕様の目安と、図面・3D の保存（ログインした開発者など） ----------------
/**
 * 仕様の目安：大きさ・付け方・重さ・電力・使える時間と、実験ごとの主な結果。幅は係数の良い場合〜悪い場合。
 * 前の版のアプリの公開には無いので、そのときは分かる数だけを並べる。
 */
function spec(inv) {
  const d = inv.developer;
  let rows = d.spec ?? [];
  if (!rows.length) {
    rows = [
      d.totalMassKg != null ? { label: "重さ", value: `${d.totalMassKg.toFixed(2)} kg` } : null,
      d.powerW != null ? { label: "使う電力", value: `${Math.round(d.powerW)} W` } : null,
      d.runtimeMin != null ? { label: "電池で使える時間", value: `${Math.round(d.runtimeMin)} 分` } : null,
      d.tipAngleDeg != null ? { label: "後ろに倒れずに上れる坂", value: `${d.tipAngleDeg.toFixed(1)}°` } : null,
    ].filter(Boolean);
  }
  $("spec-rev").textContent = `Rev.${inv.revision}`;
  const box = $("spec");
  if (!rows.length) box.append(el("p", "note", "記録なし"));
  else {
    const trs = rows.map((r) => {
      const tr = el("tr");
      tr.append(cell(el("b", null, r.label)), cell(r.value, { cls: "nw", label: "値" }), cell(r.range || "—", { cls: "num nw", label: "幅" }), cell(r.note || "—", { label: "補足" }));
      return tr;
    });
    box.append(table([["項目", false], ["値", false], ["幅（良い場合〜悪い場合）", true], ["補足", false]], trs));
    box.append(el("p", "note", "今の版を測った実験と部品表から出した参考値です。"));
  }
  cad(inv);
}

/** 仕様の目安の大きさ：試作品の 3D から測った外形（三面図の寸法と同じ）。3D を読んだときに先頭に足す。 */
function specSize(size) {
  const body = $("spec")?.querySelector("tbody");
  if (!body || body.querySelector("[data-size]")) return;
  const tr = el("tr");
  tr.dataset.size = "";
  tr.append(cell(el("b", null, "大きさ")), cell(`幅 ${size.x.toFixed(2)} × 高さ ${size.y.toFixed(2)} × 奥行 ${size.z.toFixed(2)} m`, { cls: "nw", label: "値" }),
    cell("—", { cls: "num nw", label: "幅" }), cell("試作品の 3D から測った外形", { label: "補足" }));
  body.prepend(tr);
}

/**
 * 図面と 3D の保存：三面図（DXF）はこのブラウザで GLB から作る。図面（STEP）と形（STL）は、部品の形と位置の記録がある版なら
 * サーバーが部品ごとの閉じた立体で作る（2026-12-07）。記録の無い前の版は、形（STL）だけをこのブラウザで GLB から作る。
 */
function cad(inv) {
  const base = `${inv.id}-rev${inv.revision}`;
  const glb = $("cad-glb");
  glb.href = source.model;
  glb.setAttribute("download", `${base}.glb`);
  const note = $("cad-note");
  $("cad-step").hidden = !cadApi;
  note.textContent = cadApi
    ? "図面（STEP）と形（STL）は、部品ごとの閉じた立体です。単位は mm です。"
    : "この版には部品の位置の記録が無いので、図面（STEP）は書き出せません。";
  const run = (btn, kind) => btn.addEventListener("click", async () => {
    btn.disabled = true;
    const was = note.textContent;
    note.textContent = kind === "step" ? "書き出しています。最初の 1 回は 10 秒ほどかかります" : "書き出しています";
    try {
      let blob, ext;
      if (cadApi && kind !== "dxf") {
        const r = await fetch(`${cadApi}/model.${kind}`);
        if (!r.ok) throw new Error((await r.json().catch(() => null))?.message ?? `HTTP ${r.status}`);
        blob = await r.blob(); ext = kind;
      } else {
        const m = await import("./cad.js");
        ({ blob, ext } = kind === "dxf" ? await m.dxfOf(source.model, `${inv.id} Rev.${inv.revision}`) : await m.stlOf(source.model));
      }
      const a = el("a");
      a.href = URL.createObjectURL(blob);
      a.download = `${base}.${ext}`;
      document.body.append(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(a.href), 4000);
      note.textContent = was;
    } catch (x) { note.textContent = `書き出せませんでした：${x.message}`; }
    btn.disabled = false;
  });
  run($("cad-step"), "step");
  run($("cad-dxf"), "dxf");
  run($("cad-stl"), "stl");
  cadPreview();
}

/**
 * 見本の図：板が見えたら GLB から三面図・形・3D の図を作り、ボタンにカーソルを当てる（フォーカスする）と切り替える。
 * 離れると三面図に戻る。立体が描けない画面では三面図だけ。
 */
function cadPreview() {
  const tile = $("cad-pic").closest(".t"), img = $("cad-img"), cap = $("cad-cap");
  const CAP = {
    dxf: "三面図：正面・平面・右側面と、幅・高さ・奥行の寸法",
    // 英字の後ろの空白で折り返さない（keep-all では空白だけが折り返し位置になる）
    step: "図面：部品ごとの立体。CAD で寸法を測り、形を直せます",
    stl: "形：色の無い立体。3D プリンタや CAD で読めます",
    glb: "3D：色と質感のある立体。このページの試作品と同じです",
  };
  let thumbs = null;
  const show = (kind) => {
    // STEP の図は、形（STL）と同じ色の無い立体で見せる
    const pic = kind === "step" ? "stl" : kind;
    const k = thumbs?.[pic] ? kind : "dxf";
    const src = thumbs?.[k === "step" ? "stl" : k];
    if (!src) return;
    img.src = src; img.alt = CAP[k]; img.hidden = false;
    cap.textContent = CAP[k];
  };
  for (const [slot, kind] of [["cad-step", "step"], ["cad-dxf", "dxf"], ["cad-stl", "stl"], ["cad-glb", "glb"]]) {
    const b = $(slot);
    b.addEventListener("pointerenter", () => show(kind));
    b.addEventListener("focus", () => show(kind));
  }
  const acts = tile.querySelector(".cad-acts");
  acts.addEventListener("pointerleave", () => show("dxf"));
  acts.addEventListener("focusout", (e) => { if (!acts.contains(e.relatedTarget)) show("dxf"); });
  const css = getComputedStyle(document.documentElement);
  const io = new IntersectionObserver(async ([e]) => {
    if (!e.isIntersecting) return;
    io.disconnect();
    try {
      const m = await import("./cad.js");
      thumbs = await m.thumbsOf(source.model, { ink: css.getPropertyValue("--ink").trim() || "#e7eef0", dim: css.getPropertyValue("--mut").trim() || "#8b989d" });
      show("dxf");
    } catch { $("cad-pic").hidden = true; }
  }, { rootMargin: "200px" });
  io.observe(tile);
}

/** だれでも見られる形：依頼の原文の板を、詳しい内容はログインした開発者が読めるという板に替える。 */
/** メールアドレスの確認へ（自分のページに、確認のメールを送り直すボタンがある）。 */
function verifyLink() {
  const a = el("a", "btn s sm", "確認のメールを送り直す");
  a.href = "/me";
  return a;
}

function locked(page, me, live) {
  const tile = el("div", "t w6 h2 lock");
  // 見出しの右にログインのボタン、その下に読める人と中身
  const head = el("div", "lock-h");
  head.append(el("h2", null, "詳しい内容は開発者だけが読めます"));
  if (live && !me) {
    const login = el("a", "btn s sm", "ログインして読む");
    login.href = `/login?next=${enc(location.pathname)}`;
    head.append(login);
  }
  tile.append(head, el("p", null, "依頼文、部品表としくみ、実験の条件、改良の履歴です。"));
  if (me?.kind === "creator") tile.append(el("p", "note", "発案者のアカウントでは、ほかの人の発明の詳しい内容は読めません。"));
  if (page.needVerify) tile.append(el("p", "note", "メールアドレスを確認すると読めます。登録したアドレスに届いたメールのリンクを開いてください。"));
  $("request").closest(".t").replaceWith(tile);
  for (const k of ["board-spec", "board-todo", "board-parts", "board-revs", "board-notes"]) $(k).remove();
}

// ---------------- 回せる試作品 ----------------
let select = () => {};

/** 3D の代わりの文：名前・版・部品の構成（詳しい内容が無ければ部品の数）。 */
function altText(inv) {
  const parts = partGroups.length
    ? `部品は${partGroups.map((g) => (g.parts.length > 1 ? `${g.label} ${g.parts.length} 点` : g.label)).join("・")}。`
    : `部品 ${inv.partCount} 点。`;
  return `${inv.name} Rev.${inv.revision} の試作品の立体。${parts}`;
}

/** 試作品：スマホでは先に発明台の写真を出し、押したら 3D にする。広い画面ではすぐ 3D を読む。 */
function stage(src, inv) {
  const canvas = $("canvas");
  canvas.setAttribute("aria-label", altText(inv));
  const photo = (src.page.images ?? []).find((m) => m.kind === "stage") ?? src.page.images?.[0];
  if (PHONE.matches) {
    const go = $("go3d");
    if (photo) {
      const im = $("stage-photo");
      im.src = photo.url; im.alt = photo.caption; im.hidden = false;
    }
    $("stage-hint").textContent = "";
    go.hidden = false;
    go.addEventListener("click", () => { go.hidden = true; $("stage-photo").hidden = true; start3d(src, inv, true); }, { once: true });
    return;
  }
  start3d(src, inv, matchMedia("(pointer: coarse)").matches);
}

async function start3d(src, inv, lite) {
  const stageEl = $("stage"), canvas = $("canvas"), load = $("load");
  const hint = $("stage-hint");
  hint.textContent = PHONE.matches ? "横に動かすと回せます。部品を押すと光ります" : "押したまま動かすと回せます。部品を押すと光ります";
  load.hidden = false;
  load.textContent = "3D を読み込んでいます";
  let lib;
  try { lib = await import("./stage3d.js"); } catch { load.hidden = true; $("fallback").hidden = false; return; }
  const { THREE, createRenderer, createScene, loadModel, measure, stageRing, dress, createAO, aim } = lib;
  let renderer;
  try { renderer = createRenderer({ canvas }); } catch { load.hidden = true; $("fallback").hidden = false; return; }
  const scene = createScene(renderer);
  const cam = new THREE.PerspectiveCamera(28, 1, 0.01, 100);

  const meshes = [];
  // 頭の上に付けるものは、床に置かずに少し下から見上げる
  const floating = inv.mount?.id === "head";
  const HOME = { yaw: 0.5, pitch: floating ? -0.2 : 0.32, zoom: 1 };
  const now = { ...HOME }, goal = { ...HOME };
  let center = new THREE.Vector3(), radius = 0.5, picked = null, visible = true, auto = !reduced, spun = 0;
  // 影と光（読み込んだあと）と、すき間の陰り（スマホでは使わない）
  let lights = null, ao = null;
  const aoReady = lite ? Promise.resolve() : createAO(renderer, scene, cam).then((x) => { ao = x; }, () => {});
  const partNames = new Set((inv.parts ?? []).map((p) => p.id));
  const ownerOf = (o) => { for (let x = o; x; x = x.parent) if (partNames.has(x.name)) return x.name; return null; };

  loadModel(src.model, null, (f) => { load.textContent = `3D を読み込んでいます ${Math.round(f * 100)}%`; }).then((root) => {
    load.hidden = true;
    scene.add(root);
    root.traverse((o) => { if (o.isMesh) meshes.push({ mesh: o, part: ownerOf(o), color: o.material.color.clone(), emissive: o.material.emissive.clone() }); });
    const m = measure(root);
    center = m.center; radius = m.fit;
    $("size").textContent = `幅 ${(m.halfWidth * 2).toFixed(2)} m　高さ ${m.size.y.toFixed(2)} m`;
    specSize(m.size);
    canvas.setAttribute("aria-label", `${altText(inv)}幅 ${(m.halfWidth * 2).toFixed(2)} m、高さ ${m.size.y.toFixed(2)} m。`);
    if (!floating) scene.add(stageRing(m.center, m.floor, m.halfWidth));
    dress(scene, root, m, { floating, lite }).then((l) => { lights = l; invalidate(); });
    aoReady.then(() => { ao?.setRadius(m.radius); ao?.setSize(canvas.clientWidth, canvas.clientHeight); invalidate(); });
    tools();
    invalidate();
  }, () => { load.hidden = true; $("fallback").hidden = false; });

  function frame() {
    const w = canvas.clientWidth, h = canvas.clientHeight;
    if (!w || !h) return;
    if (canvas.width !== Math.round(w * renderer.getPixelRatio()) || canvas.height !== Math.round(h * renderer.getPixelRatio())) {
      renderer.setSize(w, h, false); cam.aspect = w / h; cam.updateProjectionMatrix();
      ao?.setSize(w, h);
    }
    aim(cam, center, radius * now.zoom, now.yaw, now.pitch);
    lights?.light(now.yaw);
    if (ao) ao.render(); else renderer.render(scene, cam);
  }

  // 描くのは動いている間だけ：最初の1回転と、回す・傾ける・拡大の途中。止まっている間は描かない
  let raf = 0, last = 0, dirty = true;
  function invalidate() { dirty = true; if (!raf) { last = performance.now(); raf = requestAnimationFrame(tick); } }
  function tick(t) {
    raf = 0;
    const dt = Math.min(0.05, (t - last) / 1000); last = t;
    if (!visible) return;
    let moving = false;
    if (auto) { const d = dt * 0.22; goal.yaw += d; now.yaw += d; spun += d; if (spun > Math.PI * 2) auto = false; moving = true; }
    for (const k of ["yaw", "pitch", "zoom"]) {
      const diff = goal[k] - now[k];
      if (Math.abs(diff) > 1e-4) { now[k] += diff * Math.min(1, dt * 10); moving = true; } else now[k] = goal[k];
    }
    if (moving || dirty) { frame(); dirty = false; }
    if (moving) raf = requestAnimationFrame(tick);
  }
  new IntersectionObserver(([e]) => { visible = e.isIntersecting; if (visible) invalidate(); }).observe(canvas);
  new ResizeObserver(() => invalidate()).observe(canvas);
  const stop = () => { auto = false; };
  const turn = (dy) => { stop(); goal.yaw += dy; invalidate(); };
  const tilt = (dp) => { stop(); goal.pitch = THREE.MathUtils.clamp(goal.pitch + dp, -0.35, 1.3); invalidate(); };
  const zoomTo = (z) => {
    stop(); goal.zoom = z; invalidate();
    const zb = stageEl.querySelector('[data-tool="zoom"]');
    if (zb) { const on = z < 1; zb.setAttribute("aria-pressed", String(on)); zb.setAttribute("aria-label", on ? "元の大きさに戻す" : "拡大する"); zb.title = zb.getAttribute("aria-label"); }
  };

  // 押したまま動かすと回る（指では横の動きだけで回し、縦はページを動かす）。動かさずに離したら、その部品を選ぶ
  let down = null;
  canvas.addEventListener("pointerdown", (e) => { down = { x: e.clientX, y: e.clientY, moved: 0, touch: e.pointerType === "touch" }; });
  canvas.addEventListener("pointermove", (e) => {
    if (!down) return;
    const dx = e.clientX - down.x, dy = e.clientY - down.y;
    down.moved += Math.abs(dx) + Math.abs(dy); down.x = e.clientX; down.y = e.clientY;
    if (down.moved > 4) {
      stop();
      goal.yaw -= dx * 0.008; now.yaw = goal.yaw;
      if (!down.touch) { goal.pitch = THREE.MathUtils.clamp(goal.pitch + dy * 0.006, -0.35, 1.3); now.pitch = goal.pitch; }
      invalidate();
    }
  });
  canvas.addEventListener("pointercancel", () => { down = null; });
  canvas.addEventListener("pointerup", (e) => {
    if (down && down.moved <= 4) {
      const r = canvas.getBoundingClientRect();
      const ray = new THREE.Raycaster();
      ray.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1), cam);
      const hit = ray.intersectObjects(meshes.map((m) => m.mesh), false)[0];
      const part = hit ? ownerOf(hit.object) : null;
      const g = part ? partGroups.find((x) => x.parts.some((p) => p.id === part)) : null;
      const ids = g?.parts.map((p) => p.id);
      select(ids && ids.join(",") !== picked ? ids : null);
    }
    down = null;
  });

  // キーボード：矢印で回す・傾ける、＋−で拡大、0 で元に戻す
  stageEl.addEventListener("keydown", (e) => {
    const k = e.key;
    if (k === "ArrowLeft") turn(-Math.PI / 12); else if (k === "ArrowRight") turn(Math.PI / 12);
    else if (k === "ArrowUp") tilt(-0.12); else if (k === "ArrowDown") tilt(0.12);
    else if (k === "+" || k === "=") zoomTo(0.62); else if (k === "-") zoomTo(1);
    else if (k === "0" || k === "Home") { stop(); Object.assign(goal, HOME); zoomTo(1); }
    else return;
    e.preventDefault();
  });

  // 右下の操作：左へ・右へ・元に戻す・拡大・全画面
  function tools() {
    const bar = $("tools");
    bar.hidden = false;
    const fullOk = document.fullscreenEnabled && stageEl.requestFullscreen;
    for (const b of bar.querySelectorAll("button")) {
      const t = b.dataset.tool;
      if (t === "full" && !fullOk) { b.remove(); continue; }
      b.addEventListener("click", () => {
        if (t === "left") turn(-Math.PI / 6);
        else if (t === "right") turn(Math.PI / 6);
        else if (t === "reset") { stop(); Object.assign(goal, HOME); zoomTo(1); }
        else if (t === "zoom") zoomTo(goal.zoom < 1 ? 1 : 0.62);
        else if (t === "full") { if (document.fullscreenElement) document.exitFullscreen(); else stageEl.requestFullscreen().catch(() => {}); }
      });
    }
    document.addEventListener("fullscreenchange", () => {
      const fb = bar.querySelector('[data-tool="full"]');
      const on = document.fullscreenElement === stageEl;
      if (fb) { fb.setAttribute("aria-label", on ? "全画面をやめる" : "全画面で見る"); fb.title = fb.getAttribute("aria-label"); }
      invalidate();
    });
  }

  select = (ids) => {
    picked = ids ? ids.join(",") : null;
    const set = new Set(ids ?? []);
    for (const m of meshes) {
      const mat = m.mesh.material;
      if (!ids) { mat.color.copy(m.color); mat.emissive.copy(m.emissive); }
      else if (set.has(m.part)) { mat.color.copy(m.color); mat.emissive.setHex(0xff6a26).multiplyScalar(0.45); }
      else { mat.color.copy(m.color).multiplyScalar(0.22); mat.emissive.setHex(0x000000); }
    }
    for (const b of document.querySelectorAll("[data-parts]")) b.setAttribute("aria-pressed", String(b.dataset.parts === picked));
    const g = partGroups.find((x) => x.parts.map((p) => p.id).join(",") === picked);
    $("pick").textContent = g ? `${g.label}${g.parts.length > 1 ? ` ×${g.parts.length}` : ""}　${g.role}` : "";
    invalidate();
  };
}

// ---------------- 板が順に入る（読み込んだときに一度だけ。スクロールは待たない） ----------------
function entrance() {
  let i = 0;
  for (const board of document.querySelectorAll(".board:not([hidden])")) {
    for (const t of board.children) { t.style.setProperty("--d", `${Math.min(i++, 14) * 60}ms`); }
  }
  requestAnimationFrame(() => requestAnimationFrame(() => { for (const t of document.querySelectorAll(".board > .t")) t.classList.add("in"); }));
}

/** 読めなかったとき：名前の板に理由と「もう一度読む」を出し、ほかの板は出さない。 */
function failed(x) {
  const main = document.querySelector("main");
  main.classList.remove("is-loading");
  for (const t of document.querySelectorAll('[data-slot="board-first"] > .t:not(.name)')) t.remove();
  for (const k of ["board-spec", "board-exp", "board-parts", "board-revs", "board-notes"]) $(k)?.remove();
  $("wants").replaceChildren();
  $("meta").replaceChildren(failBox(loadError("この発明", x), () => location.reload()));
}

document.querySelector("main").classList.add("is-loading");
const { user } = await mountAccount();
try {
  const src = await load(user);
  onlyShown(src.page);
  source = src;
  document.querySelector("main").classList.remove("is-loading");
  render(src.page, user, src.live);
  stage(src, src.page.invention);
} catch (x) {
  failed(x);
}
phraseBreaks(document.querySelector("main"));
entrance();
