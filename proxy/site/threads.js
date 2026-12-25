// やりとり（/messages と /messages/<ID>）：ログインした人（開発者か発案者）が加わっている連絡の一覧（左）と、読んでいる1件（右）。
// ・一覧には「あなたの返事待ち」「相手の返事待ち」を分けて出す（サーバーが turn で返す）。
// ・自分の言葉の下に、相手が開いた日時を出す（発案者が Quest で開いたときは、そう書く）。
// ・製品化の条件などは、やりとりの画面から運営に相談できる（運営だけが読む。採用の前の質問ではできない）。
// ・採用の前の質問も、ここでやりとりする。採用すると、同じやりとりのまま続く（採用の理由は、採用した時刻の位置に出す）。
// ・採用した人は採用を取り消す・終える、発案者は採用を断る・終える、質問はどちらからでも終えられる（相手に知らせる。2026-12-14）。
// 発案者は Quest からも返事を送るので、開いている間は数秒ごとに読み直す。
import { $, el, date, phraseBreaks } from "./text.js";
import { api, errLine, failBox, idOf, loadError, markInvalid, mountAccount, OFFLINE, stamp } from "./session.js";

const MAX = 500;
const PURPOSE = { research: "研究のテーマにする", product: "製品化を検討する" };
const NOTE_MAX = 400;
/** やりとりを終える操作の名前と、確かめる画面の説明。 */
const END = {
  cancel: { label: "採用を取り消す", title: "採用を取り消しますか", text: "この発明の採用の数から外れ、発案者に知らせます。やりとりは読めるまま残り、あとで採用し直すこともできます。" },
  decline: { label: "採用を断る", title: "採用を断りますか", text: "相手に知らせ、この発明の採用の数から外れます。相手は、この発明をもう採用も質問もできません。やりとりは読めるまま残ります。" },
  finish: { label: "採用を終える", title: "採用を終えますか", text: "取り組みが済んだときに選びます。採用の数には残り、相手に知らせます。やりとりは読めるまま残ります。" },
  end: { label: "質問を終える", title: "質問のやりとりを終えますか", text: "相手に知らせ、このやりとりには書けなくなります。やりとりは読めるまま残ります。" },
};
const phone = () => matchMedia("(max-width: 760px)").matches;
let state, items = [], open = null;
const pathId = () => /^\/messages\/([a-z0-9-]{3,40})$/.exec(location.pathname)?.[1] ?? null;
let selected = pathId();

const mine = (m) => (state.me.kind === "account" ? m.from === "adopter" : m.from === "creator");
const other = (t) => (state.me.kind === "creator" ? [t.adopter.name, t.adopter.affiliation].filter(Boolean).join("・") : `発案者　${t.creator.name}`);
const partnerName = (t) => (state.me.kind === "creator" ? t.adopter.name : t.creator.name);

function go(id) {
  history.pushState(null, "", id ? `/messages/${id}` : "/messages");
  selected = id;
  draw();
}
addEventListener("popstate", () => { selected = pathId(); draw(); });

/** 一覧の右下の状態：新しい返事・あなたの返事待ち・相手の返事待ち・終わった。 */
function stateOf(t) {
  if (t.closed) return el("span", "state turn-partner", "終わったやりとり");
  if (t.unread > 0) return el("span", "state turn-you", `新しい返事 ${t.unread} 通`);
  if (t.turn === "you") return el("span", "state turn-you", "あなたの返事待ち");
  if (t.turn === "partner") return el("span", "state turn-partner", "相手の返事待ち");
  return el("span", "state turn-partner", `${t.messageCount} 通`);
}

function drawList() {
  const you = items.filter((t) => t.turn === "you" && !t.closed).length;
  const them = items.filter((t) => t.turn === "partner" && !t.closed).length;
  $("lead").textContent = items.length === 0 ? "まだやりとりはありません。"
    : !you && !them ? "返事を待っているやりとりはありません。"
    : [you ? `あなたの返事待ちが ${you} 件あります。` : "", them ? `相手の返事待ちが ${them} 件あります。` : ""].join("");
  $("count").textContent = `${items.length} 件`;
  const ul = $("threads");
  ul.replaceChildren();
  if (items.length === 0) {
    ul.append(el("li", "note", state.me.kind === "creator"
      ? "まだ採用されていません。開発者が採用するか、採用の前に質問すると、ここでやりとりできます。"
      : "まだ発明を採用していません。発明のページで採用するか、採用の前に質問すると、ここで発案者とやりとりできます。"));
    return;
  }
  for (const t of items) {
    const a = el("a", "th-item");
    a.href = `/messages/${t.id}`;
    if (t.id === selected) a.setAttribute("aria-current", "true");
    a.append(el("b", null, t.pubName), el("span", "when", stamp(t.lastAt ?? t.createdAt)), el("span", "who2", (t.kind === "question" ? "採用の前の質問・" : "") + other(t)), stateOf(t));
    a.addEventListener("click", (e) => { if (e.metaKey || e.ctrlKey) return; e.preventDefault(); go(t.id); });
    const li = el("li");
    li.append(a);
    ul.append(li);
  }
}

/** 相手がその時刻のあとに初めて開いた記録（無ければ null）。 */
function openedAfter(t, at) {
  const o = (t.partnerOpens ?? []).find((x) => x.at >= at);
  if (o) return o;
  // 開いた記録を残す前のやりとり：最後に開いた時刻だけが分かる
  if (t.partnerReadAt && t.partnerReadAt >= at) return { at: t.partnerReadAt, via: null, lastOnly: true };
  return null;
}
/** 自分の言葉の下の1行：相手が開いた日時（Quest で開いたか）。 */
function seenLine(t, at) {
  const o = openedAfter(t, at);
  const who = partnerName(t);
  if (!o) return el("p", "seen", `${who}はまだ開いていません`);
  if (o.lastOnly) return el("p", "seen", `${who}が最後に開いたのは ${stamp(o.at)}`);
  return el("p", "seen", `${who}が ${stamp(o.at)} に${o.via === "quest" ? " Quest で" : ""}開きました`);
}

function msgBlock(t, m) {
  const b = el("div", "msg" + (mine(m) ? " mine" : ""));
  const from = el("div", "from");
  const name = m.from === "adopter" ? t.adopter.name : t.creator.name;
  from.append(el("b", null, mine(m) ? `${name}（あなた）` : name), el("span", null, stamp(m.at)));
  b.append(from, el("p", null, m.text));
  if (mine(m)) b.append(seenLine(t, m.at));
  return b;
}

/** 採用した版と今の公開（取り下げ・公開し直しで変わったとき）。2026-12-09 より前の採用は版が分からないので、取り下げだけ出す。 */
function versionLine(t) {
  const parts = [];
  if (t.adoptedRevision != null) {
    const renamed = t.adoptedName && t.adoptedName !== t.pubName ? `（当時の名前は「${t.adoptedName}」）` : "";
    parts.push(`採用したのは Rev.${t.adoptedRevision}${renamed}`);
    if (!t.withdrawnBy && t.currentRevision != null && t.currentRevision !== t.adoptedRevision) parts.push(`いまの公開は Rev.${t.currentRevision}`);
  }
  if (t.withdrawnBy) parts.push(t.withdrawnBy === "admin" ? "運営が公開を取り下げました" : "発案者が公開を取り下げました");
  return parts.length ? el("p", "sub", parts.join("。") + "。") : null;
}

/** 採用の理由（と目的）。採用した人には、発案者が開いたかを出す。 */
function reasonBlock(t) {
  const at = t.adoptedAt ?? t.createdAt;
  const r = el("div", "reason");
  r.append(el("h3", null, `${t.adopter.name}が${date(at)}に採用した理由`));
  if (t.purpose) r.append(el("p", "purpose", `目的：${PURPOSE[t.purpose] ?? t.purpose}`));
  r.append(el("p", null, t.reason));
  if (state.me.kind === "account") r.append(seenLine(t, at));
  return r;
}

/** 言葉の並び。採用の理由は、採用した時刻の位置に置く（ふつうは最初。質問から採用したときは、質問の言葉のあと）。 */
function timeline(t) {
  const out = [];
  const at = t.adoptedAt ?? t.createdAt;
  let placed = t.kind === "question";
  for (const m of t.messages) {
    if (!placed && m.at >= at) { out.push(reasonBlock(t)); placed = true; }
    out.push(msgBlock(t, m));
  }
  if (!placed) out.push(reasonBlock(t));
  if (t.kind !== "question" && !t.closed && !t.messages.some((m) => m.at >= at)) {
    out.push(el("p", "note msg", state.me.kind === "creator" ? "採用の理由への返事を、下の欄に書いてください。" : "まだ返事はありません。発案者が Quest かこのサイトで書くと、ここに出ます。"));
  }
  return out;
}

/** 終わったやりとりの説明（だれが、いつ、何をしたか。添えた言葉があれば出す）。 */
function closedBox(t) {
  const box = el("div", "note compose ended-box");
  const you = (side) => side === (state.me.kind === "creator" ? "creator" : "adopter");
  const who = you(t.closedSide) ? "あなた" : t.closedSide === "creator" ? `発案者（${t.creator.name}）` : t.adopter.name;
  const when = t.closedAt ? `${date(t.closedAt)}に` : "";
  const text = {
    left: `${t.kind === "question" ? "質問した人" : "採用した人"}が退会したため、このやりとりは終わりました。`,
    takedown: "運営が発明の公開を取り下げたため、このやりとりは終わりました。",
    cancelled: `${who}が${when}採用を取り消しました。このやりとりは終わりました。`,
    declined: `${who}が${when}採用を断りました。このやりとりは終わりました。${you("adopter") ? "この発明は、もう採用も質問もできません。" : ""}`,
    finished: `${who}が${when}採用を終えました。このやりとりは終わりました。`,
    ended: `${who}が${when}質問のやりとりを終えました。`,
  }[t.closedBy] ?? "このやりとりは終わりました。";
  box.append(el("p", null, text));
  if (t.closedNote) box.append(el("p", "ended-note", `添えた言葉：${t.closedNote}`));
  if (t.closedBy === "ended" && state.me.kind === "account") box.append(el("p", null, "聞きたいことがあれば、発明のページからもう一度質問できます。"));
  return box;
}

/** やりとりを終える入口（採用した人：取り消す・終える。発案者：断る・終える。質問：終える）。 */
function endBlock(t) {
  const acts = t.kind === "question" ? ["end"] : state.me.kind === "creator" ? ["decline", "finish"] : ["cancel", "finish"];
  const box = el("div", "consult end-box");
  box.append(el("h3", null, "やりとりを終える"));
  box.append(el("p", null, t.kind === "question" ? "質問が済んだら終えてください。相手に知らせます。"
    : state.me.kind === "creator" ? "採用を断ると、相手はこの発明をもう採用できず、採用の数からも外れます。取り組みが済んだときは「採用を終える」を選んでください。採用の数に残ります。"
    : "採用を取り消すと、この発明の採用の数から外れます。取り組みが済んだときは「採用を終える」を選んでください。採用の数に残ります。"));
  const row = el("div", "acts");
  for (const a of acts) {
    const b = el("button", "btn s sm", END[a].label);
    b.type = "button";
    b.addEventListener("click", () => endDialog(t, a));
    row.append(b);
  }
  box.append(row);
  return box;
}

function endDialog(t, action) {
  const e0 = END[action];
  const dlg = el("dialog", "dlg");
  dlg.setAttribute("aria-labelledby", "dlg-h");
  const form = el("form", "form");
  form.noValidate = true;
  const h = el("h2", null, e0.title);
  h.id = "dlg-h";
  const label = el("label", "field");
  const s = el("span", null, `${partnerName(t)}に添える言葉`);
  s.append(el("small", null, `書かなくてもかまいません。${NOTE_MAX} 字まで`));
  const ta = el("textarea");
  ta.rows = 3; ta.maxLength = NOTE_MAX;
  label.append(s, ta);
  const err = errLine();
  const ok = el("button", `btn sm ${action === "finish" || action === "end" ? "p" : "neg"}`, e0.label);
  ok.type = "submit";
  const no = el("button", "btn s sm", "やめる");
  no.type = "button";
  no.addEventListener("click", () => dlg.close());
  const acts = el("div", "acts");
  acts.append(ok, no);
  form.append(h, el("p", "dlg-lead", e0.text), el("p", "note", `${t.pubName}の、${partnerName(t)}とのやりとりです。`), label, err, acts);
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    ok.disabled = true; err.textContent = "";
    try {
      await api(`/api/threads/${t.id}/end`, { method: "POST", body: { action, note: ta.value.trim() } });
      dlg.close();
      items = sortItems((await api("/api/threads")).items);
      await draw();
    } catch (x) { err.textContent = x.message; ok.disabled = false; }
  });
  dlg.append(form);
  dlg.addEventListener("close", () => dlg.remove());
  document.body.append(dlg);
  dlg.showModal();
  phraseBreaks(dlg);
  no.focus();
  idOf(ta, "end-note");
}

function drawThread(pane, t) {
  const h = el("h2");
  // 取り下げた発明のページは開けないので、名前だけ
  if (t.withdrawnBy) h.textContent = t.pubName;
  else {
    const link = el("a", null, t.pubName);
    link.href = `/inventions/${t.pubId}`;
    h.append(link);
  }
  // 発案者には、下に採用した人の登録の内容を並べるので、見出しの下は名前だけ
  const q = t.kind === "question";
  pane.append(h, el("p", "sub", state.me.kind === "creator" ? `${q ? "質問した開発者" : "採用した開発者"}　${t.adopter.name}` : other(t)));
  if (q) pane.append(el("p", "kind-q", state.me.kind === "creator" ? "採用の前の質問です。まだ採用されていません。" : "採用の前の質問です。採用すると、このやりとりのまま続けられます。"));
  const v = versionLine(t);
  if (v) pane.append(v);
  // 発案者には、採用した人の登録の内容を見せる（ほかの人には見せない）
  if (state.me.kind === "creator" && !t.adopter.gone) {
    const kv = el("dl", "kv partner");
    const row = (k, v) => { if (!v) return; const d = el("div"); d.append(el("dt", null, k), el("dd", null, v)); kv.append(d); };
    row("所属", t.adopter.affiliation);
    row("専門の分野", t.adopter.field);
    row("紹介", t.adopter.intro);
    // 所属を確かめる仕組みはまだ無い（運営の画面の印は形だけ）。発案者には、本人の申告であることだけを伝える（SERVICE_READINESS 19）
    row("所属の確認", "本人が書いた内容です。運営は確かめていません");
    pane.append(kv);
  }
  // 採用の理由（と目的）は、採用した時刻の位置に置く（採用のやりとりでは最初の言葉になる）
  const list = el("div", "msgs");
  list.dataset.slot = "msgs";
  list.append(...timeline(t));
  pane.append(list);
  if (t.closed) { pane.append(closedBox(t)); return; }

  const form = el("form", "compose");
  const label = el("label", "field");
  const ta = el("textarea");
  ta.rows = 4; ta.maxLength = MAX; ta.name = "text";
  label.append(el("span", null, state.me.kind === "creator" ? "返事を書く" : "発案者に書く"), ta);
  const count = el("span", "count", `0 / ${MAX}`);
  const err = errLine();
  const send = el("button", "btn p sm", "送る");
  send.type = "submit";
  const acts = el("div", "acts");
  acts.append(count, send);
  form.append(label, err, acts);
  ta.addEventListener("input", () => { count.textContent = `${ta.value.length} / ${MAX}`; });
  ta.addEventListener("keydown", (e) => { if (e.key === "Enter" && (e.ctrlKey || e.metaKey)) form.requestSubmit(); });
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const text = ta.value.trim();
    if (!text) { err.textContent = "本文を書いてください。"; markInvalid(ta, err); return; }
    send.disabled = true; err.textContent = "";
    try {
      await api(`/api/threads/${t.id}/messages`, { method: "POST", body: { text } });
      ta.value = ""; count.textContent = `0 / ${MAX}`;
      await refresh(true);
    } catch (x) { err.textContent = x.message; }
    send.disabled = false;
    ta.focus();
  });
  pane.append(form);
  if (!q) pane.append(consultBlock(t));
  pane.append(endBlock(t));
}

/** 運営に契約の相談をする入口（製品化の条件など。運営だけが読み、相手には見せない）。 */
function consultBlock(t) {
  const box = el("div", "consult");
  box.append(el("h3", null, "運営に契約の相談をする"),
    el("p", null, "対価や名前の表示など、製品化の条件を決めるときに運営に相談できます。相談は運営だけが読み、相手には見せません。"));
  const status = el("p", "note");
  status.setAttribute("role", "status");
  if (t.consultedAt) status.textContent = `${stamp(t.consultedAt)} に運営に相談を送りました。`;
  const b = el("button", "btn s sm", "相談を書く");
  b.type = "button";
  b.addEventListener("click", () => consultDialog(t, status));
  box.append(b, status);
  return box;
}

function consultDialog(t, status) {
  const dlg = el("dialog", "dlg");
  dlg.setAttribute("aria-labelledby", "dlg-h");
  const form = el("form", "form");
  form.noValidate = true;
  const h = el("h2", null, "運営に契約の相談をする");
  h.id = "dlg-h";
  const label = el("label", "field");
  const s = el("span", null, "相談したいこと");
  s.append(el("small", "req", "必須"), el("small", null, `${MAX} 字まで。運営だけが読みます`));
  const ta = el("textarea");
  ta.rows = 5; ta.maxLength = MAX; ta.required = true;
  ta.setAttribute("aria-required", "true");
  label.append(s, ta);
  const err = errLine();
  const ok = el("button", "btn p sm", "運営に送る");
  ok.type = "submit";
  const no = el("button", "btn s sm", "やめる");
  no.type = "button";
  no.addEventListener("click", () => dlg.close());
  const acts = el("div", "acts");
  acts.append(ok, no);
  form.append(h, el("p", "note", `${t.pubName}の、${partnerName(t)}とのやりとりについての相談です。`), label, err, acts);
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const text = ta.value.trim();
    if (!text) { err.textContent = "相談したいことを書いてください。"; markInvalid(ta, err); ta.focus(); return; }
    ok.disabled = true; err.textContent = "";
    try {
      const r = await api(`/api/threads/${t.id}/consult`, { method: "POST", body: { text } });
      status.textContent = `${stamp(r.at)} に運営に相談を送りました。`;
      dlg.close();
    } catch (x) { err.textContent = x.message; ok.disabled = false; }
  });
  dlg.append(form);
  dlg.addEventListener("close", () => dlg.remove());
  document.body.append(dlg);
  dlg.showModal();
  phraseBreaks(dlg);
  ta.focus();
  idOf(ta, "consult");
}

async function draw() {
  const pane = $("pane");
  if (!selected && !phone()) selected = items[0]?.id ?? null;
  document.body.classList.toggle("picked", Boolean(selected));
  drawList();
  pane.replaceChildren();
  // まだ1件も無いときは、一覧の板だけを全幅で出す（右の板に同じことを書かない）
  const empty = items.length === 0 && !selected;
  document.querySelector(".list-col")?.classList.toggle("span12", empty);
  pane.style.display = empty ? "none" : "";
  if (phone()) {
    const b = el("button", "txt phone-only", "一覧に戻る");
    b.type = "button";
    b.addEventListener("click", () => go(null));
    pane.append(b);
  }
  if (!selected) {
    open = null;
  } else {
    try {
      open = await api(`/api/threads/${encodeURIComponent(selected)}`);
      mountAccount(); // 読んだので、上の帯のお知らせの数を直す
      drawThread(pane, open);
    } catch (x) {
      open = null;
      pane.append(el("h2", null, "このやりとりは読めません"));
      pane.append(x.status === 404 ? el("p", "note", "このアカウントが加わっていないやりとりか、アドレスが違います。") : failBox(x.message, () => draw()));
    }
  }
  phraseBreaks(document.querySelector("main"));
}

/** 読み直す。新しい言葉や、相手が開いた記録があれば、書きかけの文を残したまま、言葉の欄だけ入れ替える。 */
async function refresh(force = false) {
  try {
    items = sortItems((await api("/api/threads")).items);
    drawList();
    if (open) {
      const t = await api(`/api/threads/${encodeURIComponent(open.id)}`);
      // 相手が終えた・質問から採用したときは、画面ごと描き直す（書く欄と終える入口が変わる）
      if (t.closed !== open.closed || t.kind !== open.kind) { await draw(); return; }
      const seenChanged = JSON.stringify(t.partnerOpens) !== JSON.stringify(open.partnerOpens);
      if (force || seenChanged || t.messages.length !== open.messages.length) {
        open = t;
        const list = document.querySelector('[data-slot="msgs"]');
        list.replaceChildren(...timeline(t));
        if (force) list.lastElementChild?.scrollIntoView({ block: "nearest" });
      }
    }
    phraseBreaks(document.querySelector("main"));
  } catch { /* 次に読み直すときにもう一度 */ }
}

const sortItems = (xs) => [...xs].sort((a, b) => (b.lastAt ?? b.createdAt).localeCompare(a.lastAt ?? a.createdAt));

const session = await mountAccount();
state = { ...session, me: session.user };
if (!state.live) {
  $("lead").textContent = OFFLINE;
  $("pane").remove();
  $("list-note").remove();
} else if (!state.me) {
  location.replace(`/login?next=${encodeURIComponent(location.pathname)}`);
} else {
  try {
    items = sortItems((await api("/api/threads")).items);
    await draw();
  } catch (x) {
    $("threads").replaceChildren(failBox(loadError("やりとり", x), () => location.reload()));
  }
  setInterval(() => { if (document.visibilityState === "visible") refresh(); }, 8000);
}
