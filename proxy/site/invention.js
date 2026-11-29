// 発明の1件のページ（/inventions/<公開 ID>）。
// ・ライブラリーから読む。ライブラリーに無い ID で見本のファイル（sample/pages）があるときだけ、見本と書いて出す。
//   つながらないときは見本へ切り替えず、その場所に理由と「もう一度読む」を出す（見つからない・取り下げはサーバーが 404・410 の画面にする）。
// ・だれでも見られるのは、名前・何をするものか・3D と写真・実験の結果の要点・ほしいと採用の数。
//   依頼の原文・部品表・しくみ・実験の条件・改良の履歴・前提と課題は、ログインした開発者（と公開した発案者・運営）だけに出す。
// ・詳しい内容の構成は写真の数によらず決まっている：実験の記録 → 部品表としくみ → 改良の履歴 → 前提と課題。
// ・実験の結果は REALITY（重さと電力を入れた計算）だけを出す。見本のファイルに残る DREAM の記録は読んだときに除く。
// ・数値の板は1枚：数値のすぐ下に目安を満たしたかと目安、その下に何をどの版で測ったか、最後に数値の注記を1つ。
//   安全に関わる計測は合否を出さない。結果が無ければ、数値の板は出さずに「実験の結果はまだありません」とだけ書く。
// 文字はすべて textContent で入れる（公開データをそのまま HTML にしない）。
import { $, el, date, isShownRun, NO_RESULT, phraseBreaks, runName, shownImages, VALUE_NOTE } from "./text.js";
import { api, failBox, idOf, loadError, markInvalid, mountAccount, stamp } from "./session.js";

// 要望の確かめ方（アプリの設計の確認の画面と同じ言い方）
const STATE = { simulated: "実験で測る", simplified: "単純化して測る", demonstrated: "動きで見せる", unverifiable: "確かめられない" };
const SOURCE = { ai: "AI の改良案", offline: "用意した改良案", manual: "手で直した", unknown: "記録なし" };
const SAFETY_NOTE = "安全に関わる計測のため合否なし";

const id = /^\/inventions\/([a-z0-9-]{3,40})$/.exec(location.pathname)?.[1] ?? "";
const enc = encodeURIComponent;
const PHONE = matchMedia("(max-width: 760px)");
const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;

/** 目安を満たしたかの言葉（合格・不合格とは言わない）。 */
const verdict = (e) => (e.safety ? SAFETY_NOTE : e.passed === true ? "目安を満たした" : e.passed === false ? "目安に届かない" : "合否なし");
const primaries = (e) => e.metrics.filter((m) => m.primary);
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
      try { return { page: await api(`/api/library/${enc(id)}`), model: `/library/${enc(id)}/model.glb`, live: true }; }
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
  for (const t of [inv.tags.map((x) => x.label).join("・"), `${inv.mount.label}に付ける`, `Rev.${inv.revision}`,
    `部品 ${inv.partCount} 点`, `実験 ${inv.experiments.length} 回`, `${date(page.publishedAt)} 公開`].filter(Boolean)) meta.append("　", el("span", "nw", t));

  figures(page, inv);
  demand(page, me, live);
  actions(page, me, live);
  experiments(page, inv);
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
  const b = el("button", "btn s sm", page.wanted ? "ほしいを押しました" : "ほしい");
  b.type = "button";
  b.disabled = Boolean(page.wanted);
  b.addEventListener("click", async () => {
    b.disabled = true; note.textContent = "";
    try {
      const r = await api(`/api/library/${enc(page.id)}/want`, { method: "POST", body: {} });
      Object.assign(page, { wants: r.wants, wanted: !r.own });
      demand(page, me, live);
      phraseBreaks($("wants"));
    } catch (x) { note.textContent = x.message; b.disabled = false; }
  });
  act.append(b, note);
}

// ---------------- 採用（登録した開発者が、目的と理由を書いて採用する） ----------------
function actions(page, me, live) {
  const text = $("act-text"), acts = $("act-acts"), note = $("act-note");
  const adopt = el("button", "btn", "採用する");
  adopt.type = "button";
  acts.replaceChildren();
  note.textContent = "";
  text.textContent = "採用は、発案者との連絡を始める宣言です。製品にしてよいという許諾ではありません。";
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
  if (page.mine?.adopted) {
    text.textContent = `${me.name}として採用しました。発案者とのやりとりが始まっています。`;
    const a = el("a", "btn", "やりとりを開く");
    a.href = page.mine.threadId ? `/messages/${page.mine.threadId}` : "/messages";
    acts.append(a);
    return;
  }
  adopt.addEventListener("click", () => adoptDialog(page, me));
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
      $("act").querySelector("button.txt")?.focus();
    } catch (x) { note.textContent = x.message; c.disabled = false; }
  });
  acts.append(adopt, c);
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
        cell(verdict(e), { cls: e.safety ? "safety" : null, label: "結果" }),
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
  // 写真：実験の様子 → 結果の画面 → 発明台の順
  const order = ["experiment", "result", "stage"];
  const images = [...(page.images ?? [])].sort((a, b) => order.indexOf(a.kind) - order.indexOf(b.kind)).slice(0, 4);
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
  const rows = partGroups.map((g) => {
    const p = g.parts[0];
    const tr = el("tr");
    const b = el("button", "part-btn");
    b.type = "button";
    b.dataset.parts = g.parts.map((x) => x.id).join(",");
    b.setAttribute("aria-pressed", "false");
    b.append(el("b", null, g.parts.length > 1 ? `${g.label} ×${g.parts.length}` : g.label));
    if (g.role) b.append(el("span", "sub", g.role));
    b.addEventListener("click", () => select(b.getAttribute("aria-pressed") === "true" ? null : g.parts.map((x) => x.id)));
    tr.append(
      cell(b), cell(g.model || "—", { label: "品番" }), cell(`${p.shape}・${p.material}`, { label: "形と素材" }),
      cell(`${p.sizeM.map(cm).join(" × ")} cm`, { cls: "num nw", label: "幅×高さ×奥行" }),
      cell(p.massKg != null ? `${p.massKg.toFixed(2)} kg` : "—", { cls: "num nw", label: "1点の重さ" }),
      cell(p.priceJpy != null ? yen(p.priceJpy) : "—", { cls: "num nw", label: "1点の価格の目安" }),
    );
    return tr;
  });
  const mass = inv.parts.filter((p) => p.massKg != null), price = inv.parts.filter((p) => p.priceJpy != null);
  const total = el("tr", "total");
  total.append(
    cell(`合計 ${inv.parts.length} 点`), cell(""), cell(""), cell(""),
    cell(mass.length ? `${mass.reduce((s, p) => s + p.massKg, 0).toFixed(2)} kg` : "—", { cls: "num nw", label: `分かる ${mass.length} 点の重さ` }),
    cell(price.length ? yen(price.reduce((s, p) => s + p.priceJpy, 0)) : "—", { cls: "num nw", label: `分かる ${price.length} 点の価格の目安` }),
  );
  $("part-count").textContent = `${inv.parts.length} 点`;
  const pt = table([["部品", false], ["品番", false], ["形と素材", false], ["幅×高さ×奥行", true], ["1点の重さ", true], ["1点の価格の目安", true]], [...rows, total]);
  $("parts").append(pt);
  const gaps = [mass.length < inv.parts.length ? `重さの分からない部品 ${inv.parts.length - mass.length} 点` : "", price.length < inv.parts.length ? `価格の目安の無い部品 ${inv.parts.length - price.length} 点` : ""].filter(Boolean);
  if (gaps.length) $("parts").append(el("p", "note", `合計に入れていないもの：${gaps.join("・")}。`));
  collapse($("parts"), rows, 8, "部品");

  // しくみ（要望ごと）。部品の ID は出さない
  const needs = $("needs");
  for (const n of inv.needs) {
    const li = el("li");
    li.append(el("p", "need", n.need), el("p", "state", STATE[n.status] ?? ""));
    const what = el("p", "what", noIds(n.how) || "しくみの記録なし");
    if (n.note) what.append(el("span", null, noIds(n.note)));
    li.append(what);
    needs.append(li);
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
  const aItems = [...inv.research.assumptions, ...inv.research.simplified].map((a) => el("li", null, noIds(a)));
  if (aItems.length === 0) aItems.push(el("li", "note", "記録なし"));
  assumptions.append(...aItems);
  collapse(assumptions.parentElement, aItems, 8, "前提");
  const lines = [...inv.developer.challenges];
  for (const u of inv.research.unverifiable) if (!lines.some((l) => l.includes(u.reason))) lines.push(`${u.need}：${u.reason}`);
  const cItems = lines.map((c) => el("li", null, noIds(c)));
  if (cItems.length === 0) cItems.push(el("li", "note", "記録なし"));
  $("challenges").append(...cItems);
  const d = inv.developer, kv = $("estimates");
  const row = (k, v) => { const x = el("div"); x.append(el("dt", null, k), el("dd", "num", v)); kv.append(x); };
  if (d.totalMassKg != null) row("全体の重さの推定", `${d.totalMassKg.toFixed(2)} kg`);
  if (d.powerW != null) row("必要な電力の推定", `${Math.round(d.powerW)} W`);
  if (d.runtimeMin != null) row("電池で使える時間の推定", `${Math.round(d.runtimeMin)} 分`);
  if (d.tipAngleDeg != null) row("後ろに倒れずに上れる坂", `${d.tipAngleDeg.toFixed(1)}°`);
  if (!kv.children.length) kv.remove();
  for (const k of ["board-parts", "board-revs", "board-notes"]) $(k).hidden = false;
}

/** だれでも見られる形：依頼の原文の板を、詳しい内容はログインした開発者が読めるという板に替える。 */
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
  $("request").closest(".t").replaceWith(tile);
  for (const k of ["board-parts", "board-revs", "board-notes"]) $(k).remove();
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
  for (const k of ["board-exp", "board-parts", "board-revs", "board-notes"]) $(k)?.remove();
  $("wants").replaceChildren();
  $("meta").replaceChildren(failBox(loadError("この発明", x), () => location.reload()));
}

document.querySelector("main").classList.add("is-loading");
const { user } = await mountAccount();
try {
  const src = await load(user);
  onlyShown(src.page);
  document.querySelector("main").classList.remove("is-loading");
  render(src.page, user, src.live);
  stage(src, src.page.invention);
} catch (x) {
  failed(x);
}
phraseBreaks(document.querySelector("main"));
entrance();
