// お知らせ：採用・検討中・やりとりの返事・所属の確認・取り下げ・採用した発明と検討中の発明の取り下げと公開し直し・
// 採用の前の質問・相手が採用を取り消した／断った／終えた、質問を終えた（2026-12-14）。開くと、すべて読んだことにする（この画面では、まだ読んでいなかったものを太字にする）。
import { $, el, phraseBreaks } from "./text.js";
import { api, failBox, loadError, mountAccount, OFFLINE, stamp } from "./session.js";

/** お知らせの文と行き先。 */
function say(n) {
  switch (n.kind) {
    case "adopted": return [`${n.fromName}が${n.pubName}を採用しました。`, `/messages/${n.threadId}`];
    case "considering": return [`開発者が1人、${n.pubName}を検討中にしました。`, `/inventions/${n.pubId}`];
    case "message": return [`${n.fromName}から、${n.pubName}のやりとりに返事が届きました。`, `/messages/${n.threadId}`];
    // 前に届いた知らせだけ（2026-12-09 から送らない。運営の印は形だけで、所属を確かめてはいない）
    case "verified": return ["運営が、あなたの登録に印を付けました。", "/me"];
    case "takedown": return [`運営が${n.pubName}の公開を取り下げました。${n.note ? `理由：${n.note}` : ""}`, "/me"];
    // 採用した人（やりとりつき）と検討中の人への知らせ（2026-12-09）
    case "withdrawn":
      if (n.by === "admin") return [`運営が${n.pubName}の公開を取り下げました。${n.threadId ? "やりとりは終わりました。" : ""}`, n.threadId ? `/messages/${n.threadId}` : "/me"];
      return [`発案者が${n.pubName}の公開を取り下げました。`, n.threadId ? `/messages/${n.threadId}` : "/me"];
    case "republished": return [`${n.pubName}が、もう一度公開されました。${n.note ?? ""}`, `/inventions/${n.pubId}`];
    case "updated": return [`${n.pubName}の公開が変わりました。${n.note ?? ""}`, `/inventions/${n.pubId}`];
    case "question": return [`${n.fromName}から、${n.pubName}への質問が届きました。`, `/messages/${n.threadId}`];
    case "ended": {
      const what = { cancelled: "の採用を取り消しました", declined: "の採用を断りました", finished: "の採用を終えました", ended: "についての質問のやりとりを終えました" }[n.end] ?? "のやりとりを終えました";
      return [`${n.fromName}が${n.pubName}${what}。${n.note ? `添えた言葉：${n.note}` : ""}`, `/messages/${n.threadId}`];
    }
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
  $("lead").textContent = !got ? "" : unread ? `新しいお知らせ ${unread} 件` : "";
  $("count").textContent = `${items.length} 件`;
  const ul = $("list");
  if (got && items.length === 0) ul.append(el("li", "note", "まだありません"));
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
