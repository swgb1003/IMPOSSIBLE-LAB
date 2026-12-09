// お知らせ：採用・検討中・やりとりの返事・所属の確認・取り下げ。開くと、すべて読んだことにする（この画面では、まだ読んでいなかったものを太字にする）。
import { $, el, phraseBreaks } from "./text.js";
import { api, failBox, loadError, mountAccount, OFFLINE, stamp } from "./session.js";

/** お知らせの文と行き先。 */
function say(n) {
  switch (n.kind) {
    case "adopted": return [`${n.fromName}が${n.pubName}を採用しました。採用の理由への返事を書けます。`, `/messages/${n.threadId}`];
    case "considering": return [`開発者が1人、${n.pubName}を検討中にしました。`, `/inventions/${n.pubId}`];
    case "message": return [`${n.fromName}から、${n.pubName}のやりとりに返事が届きました。`, `/messages/${n.threadId}`];
    // 前に届いた知らせだけ（2026-12-09 から送らない。運営の印は形だけで、所属を確かめてはいない）
    case "verified": return ["運営が、あなたの登録に所属の印を付けました（形だけの印で、所属を確かめたものではありません）。", "/me"];
    case "takedown": return [`運営が${n.pubName}の公開を取り下げました。${n.note ? `理由：${n.note}` : ""}`, "/me"];
    default: return ["お知らせが届きました。", "/me"];
  }
}

const s = await mountAccount();
if (!s.live) {
  $("lead").textContent = OFFLINE;
} else {
  let got = null;
  try { got = await api("/api/notifications"); } catch (x) { $("list").append(failBox(loadError("お知らせ", x), () => location.reload())); }
  const { items = [], unread = 0 } = got ?? {};
  $("lead").textContent = !got ? "" : unread ? `新しいお知らせが ${unread} 件あります。` : "新しいお知らせはありません。";
  $("count").textContent = `${items.length} 件`;
  const ul = $("list");
  if (got && items.length === 0) ul.append(el("li", "note", "お知らせはまだありません。採用や返事があると、ここに出ます。"));
  for (const n of items) {
    const [text, href] = say(n);
    const a = el("a", "th-item" + (n.read ? "" : " fresh"));
    a.href = href;
    // まだ読んでいなかったものは太字だけで示す（読み上げでは「未読」と言う）
    const b = el("b", null, text);
    if (!n.read) b.prepend(el("span", "vh", "未読："));
    a.append(b, el("span", "when", stamp(n.at)));
    const li = el("li");
    li.append(a);
    ul.append(li);
  }
  if (unread) { await api("/api/notifications/read", { method: "POST", body: {} }).catch(() => {}); await mountAccount(); }
}
phraseBreaks(document.querySelector("main"));
