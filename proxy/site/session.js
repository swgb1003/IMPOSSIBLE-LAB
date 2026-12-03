// ログインと、ライブラリの入口を呼ぶ道具。上の帯の右（ログイン・お知らせ・自分のメニュー）もここで作る。
// スマホでは上の帯を1段にし、行き先とログインの操作は「メニュー」のボタンで開く。
// ログインの記録は cookie（ページのプログラムからは読めない）。本人はサーバーが決める。
import { el } from "./text.js";

export const enc = encodeURIComponent;

/** つながらないときの文（だれにでも通じる言い方）。 */
export const OFFLINE = "つながりません。時間をおいて再読み込みしてください。";

/** 読めなかった所に出す文（「もう一度読む」のボタンと一緒に出す）：何を読めなかったかと、その理由。 */
export const loadError = (what, x) => (x.status === 0 || !x.message || x.message === OFFLINE
  ? `つながらないため、${what}を読み込めませんでした。` : `${what}を読み込めませんでした。${x.message}`);

/** ライブラリの入口を呼ぶ。失敗したら、入口が返した文（無ければ一般の文）を持つ Error を投げる。 */
export async function api(path, { method = "GET", body } = {}) {
  const headers = {};
  if (body !== undefined) headers["content-type"] = "application/json";
  let res;
  try {
    res = await fetch(path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body), credentials: "same-origin" });
  } catch { throw Object.assign(new Error(OFFLINE), { status: 0 }); }
  const isJson = (res.headers.get("content-type") ?? "").includes("json");
  const data = isJson ? await res.json().catch(() => null) : null;
  if (!res.ok || !isJson) {
    const msg = data?.message ?? (res.status >= 500 || !isJson ? OFFLINE : "うまくいきませんでした。もう一度試してください。");
    throw Object.assign(new Error(msg), { status: isJson ? res.status : 0, code: data?.code });
  }
  return data;
}

/** 今のページへ戻るための next（このサイトの中のアドレスだけ）。 */
export function hereNext() { return enc(location.pathname + location.search); }
export function safeNext(raw, fallback = "/me") {
  return typeof raw === "string" && /^\/(?!\/)[A-Za-z0-9/_?=&%.-]*$/.test(raw) ? raw : fallback;
}

/** ログインしている人の短い説明（上の帯と画面の文に使う）。 */
export function userSub(u) {
  if (!u) return "";
  if (u.kind === "account") return [u.affiliation, "開発者"].filter(Boolean).join("・");
  if (u.kind === "creator") return "発案者";
  return "運営";
}

// ---------------- 上の帯（スマホでは1段とメニュー） ----------------
const NARROW = matchMedia("(max-width: 760px)");

/** スマホの上の帯：名前と「メニュー」のボタンだけを並べ、押すと行き先とログインの操作を下に開く。 */
function setupBar() {
  const bar = document.querySelector(".bar");
  const panel = bar?.querySelector(".bar-r");
  if (!bar || !panel || bar.querySelector(".bar-menu")) return;
  panel.id ||= "bar-panel";
  const b = el("button", "bar-menu", "メニュー");
  b.type = "button";
  b.setAttribute("aria-expanded", "false");
  b.setAttribute("aria-controls", panel.id);
  const set = (open) => { bar.classList.toggle("open", open); b.setAttribute("aria-expanded", String(open)); };
  b.addEventListener("click", () => set(!bar.classList.contains("open")));
  document.addEventListener("keydown", (e) => { if (e.key === "Escape" && bar.classList.contains("open")) { set(false); b.focus(); } });
  document.addEventListener("click", (e) => { if (bar.classList.contains("open") && !bar.contains(e.target)) set(false); });
  NARROW.addEventListener("change", () => set(false));
  bar.classList.add("has-menu");
  panel.before(b);
}
setupBar();

/**
 * ログインの状態を読み、上の帯の右を作る。返す値：{ live, user, unread }。
 * live はライブラリにつながったか（つながらないときは、帯の右は出さない）。
 */
export async function mountAccount() {
  const slot = document.querySelector('[data-slot="acct"]');
  let s;
  try { s = await api("/api/session"); } catch {
    slot?.remove();
    return { live: false, user: null, unread: 0, devMail: false };
  }
  if (slot) drawAccount(slot, s);
  return { live: true, user: s.user, unread: s.unread, devMail: s.devMail === true };
}

function drawAccount(slot, { user, unread }) {
  slot.replaceChildren();
  if (!user) {
    const login = el("a", "acct-link", "ログイン");
    login.href = `/login?next=${hereNext()}`;
    const join = el("a", "btn s sm", "新規登録");
    join.href = "/signup";
    slot.append(login, join);
    return;
  }
  const here = location.pathname;
  const link = (href, text) => { const a = el("a", "acct-link", text); a.href = href; if (here === href || here.startsWith(href + "/")) a.setAttribute("aria-current", "page"); return a; };
  if (user.kind === "operator") slot.append(link("/admin", "運営"));
  else {
    slot.append(link("/messages", "やりとり"));
    const n = link("/notifications", "お知らせ");
    if (unread > 0) { n.append(el("span", "badge num", String(unread))); n.setAttribute("aria-label", `お知らせ（新しいもの ${unread} 件）`); }
    slot.append(n);
  }
  const menu = el("details", "menu");
  const sum = el("summary", null, user.name);
  sum.setAttribute("aria-label", `${user.name}のメニュー`);
  const list = el("div", "menu-list");
  list.append(el("p", "menu-who", user.name));
  if (user.kind !== "operator") list.append(link("/me", "自分のページ"));
  list.append(link("/settings", "設定"));
  const out = el("button", "acct-link", "ログアウト");
  out.type = "button";
  out.addEventListener("click", async () => {
    out.disabled = true;
    try { await api("/api/logout", { method: "POST", body: {} }); } catch { /* 画面は入口へ戻す */ }
    location.href = "/";
  });
  list.append(out);
  menu.append(sum, list);
  slot.append(menu);
  // スマホでは、開いたメニューの中に並べたまま見せる（広い画面では名前を押して開く）
  const sync = () => { menu.open = NARROW.matches; };
  sync();
  NARROW.addEventListener("change", sync);
  // 広い画面：メニューの外を押したら閉じる
  document.addEventListener("click", (e) => { if (!NARROW.matches && menu.open && !menu.contains(e.target)) menu.open = false; });
  document.addEventListener("keydown", (e) => { if (!NARROW.matches && e.key === "Escape" && menu.open) { menu.open = false; sum.focus(); } });
}

/** 日時を「11月25日 21:04」の形にする（同じ年なら年を省く）。 */
export function stamp(iso) {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return "";
  const hm = `${d.getHours()}:${String(d.getMinutes()).padStart(2, "0")}`; // taste-skill-ignore 時刻の分
  const md = `${d.getMonth() + 1}月${d.getDate()}日`;
  return d.getFullYear() === new Date().getFullYear() ? `${md} ${hm}` : `${d.getFullYear()}年${md} ${hm}`;
}

// ---------------- 入力の欄 ----------------
let uid = 0;
/** 要素に、まだ無ければ ID を付けて返す。 */
export const idOf = (node, prefix = "f") => (node.id ||= `${prefix}-${++uid}`);

/** パスワードの欄の横に、文字を見せる・隠すボタンを付ける。 */
export function passwordToggle(input) {
  if (!input || input.dataset.toggle) return;
  input.dataset.toggle = "1";
  const wrap = el("span", "pw");
  input.replaceWith(wrap);
  const b = el("button", "pw-btn", "表示");
  b.type = "button";
  b.setAttribute("aria-pressed", "false");
  b.setAttribute("aria-label", "パスワードを表示する");
  b.setAttribute("aria-controls", idOf(input, "pw"));
  b.addEventListener("click", () => {
    const show = input.type === "password";
    input.type = show ? "text" : "password";
    b.textContent = show ? "隠す" : "表示";
    b.setAttribute("aria-pressed", String(show));
    b.setAttribute("aria-label", show ? "パスワードを隠す" : "パスワードを表示する");
  });
  wrap.append(input, b);
}

/** 入力の欄（ラベル・必須の印・注記・入力）を作る。 */
export function field(label, name, { type = "text", max = 60, area = false, hint = "", auto = "", value = "", required = false } = {}) {
  const f = el("label", "field");
  const s = el("span", null, label);
  if (required) s.append(el("small", "req", "必須"));
  if (hint) s.append(el("small", null, hint));
  const input = el(area ? "textarea" : "input");
  input.name = name;
  if (max) input.maxLength = max;
  if (area) input.rows = 3; else input.type = type;
  if (auto) input.autocomplete = auto;
  if (required) { input.required = true; input.setAttribute("aria-required", "true"); }
  input.value = value;
  f.append(s, input);
  if (type === "password") passwordToggle(input);
  return f;
}

/** 欄を「直してほしい」と印を付け、理由の文と結びつける（直し始めたら外す）。 */
export function markInvalid(input, err) {
  if (!input) return;
  input.setAttribute("aria-invalid", "true");
  input.setAttribute("aria-describedby", idOf(err, "err"));
  input.addEventListener("input", () => { input.removeAttribute("aria-invalid"); input.removeAttribute("aria-describedby"); }, { once: true });
}

/** 送る間はボタンを止め、失敗したら理由を出す。 */
export function submitting(form, btn, err, run) {
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    err.textContent = "";
    btn.disabled = true;
    try { await run(new FormData(form)); } catch (x) { err.textContent = x.message; }
    btn.disabled = false;
  });
}

export function errLine() {
  const p = el("p", "err");
  p.setAttribute("role", "alert");
  idOf(p, "err");
  return p;
}

/** 読めなかった所に、理由と「もう一度読む」を出す（画面全体ではなく、その場所に）。 */
export function failBox(message, retry) {
  const box = el("div", "fail");
  box.setAttribute("role", "alert");
  box.append(el("p", null, message));
  if (retry) {
    const b = el("button", "btn s sm", "もう一度読む");
    b.type = "button";
    b.addEventListener("click", () => { b.disabled = true; retry(); });
    box.append(b);
  }
  return box;
}
