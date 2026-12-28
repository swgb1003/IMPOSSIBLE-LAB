import { folioOf } from "./folio.js";
// 発表者用の画面：話す言葉（今の段を明るく）、次のページ、経った時間と時刻。
// スライドの窓（プロジェクターに映す方）から P で開く。ここで押したキーとボタンは、スライドの窓を送る。
// 話す言葉の「（クリック）」で段を分け、今の段だけを白、言い終えた段を暗くする。
export function runPresenter(slides, stepsOf) {
  document.body.classList.add("presenter");
  document.title = "発表者用の画面（共有しない）";
  document.querySelector(".viewport")?.remove();
  document.getElementById("notes")?.remove();

  const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
  const root = el("div", "pv");
  const top = el("header", "pv-top");
  const page = el("p", "pv-page");
  const title = el("p", "pv-title");
  const timer = el("button", "pv-timer");
  timer.type = "button";
  timer.title = "押すと 0:00 に戻す（T キーでも）";
  const clock = el("p", "pv-clock");
  top.append(page, title, timer, clock);
  const body = el("main", "pv-body");
  const notes = el("div", "pv-notes");
  const side = el("aside", "pv-side");
  const nextLabel = el("p", "pv-label", "次");
  const nextTitle = el("p", "pv-next");
  const stepInfo = el("p", "pv-step");
  // いま映っている画面：スライドの窓をブラウザーの画面共有で取り込む（押したときだけ。選ぶ窓はスライドの窓）
  const liveLabel = el("p", "pv-label", "いま映っている画面");
  const live = el("div", "pv-live");
  const liveVideo = document.createElement("video");
  liveVideo.muted = true; liveVideo.autoplay = true; liveVideo.playsInline = true;
  liveVideo.title = "押すと、映す窓を選び直す";
  const LIVE_HINT = "ここを押して、スライドの窓を選ぶと、いま映っている画面がここに出ます";
  const liveBtn = el("button", "pv-live-btn", LIVE_HINT);
  liveBtn.type = "button";
  live.append(liveVideo, liveBtn);
  side.append(liveLabel, live, nextLabel, nextTitle, stepInfo);
  const stopLive = () => {
    liveVideo.srcObject?.getTracks().forEach((t) => t.stop());
    liveVideo.srcObject = null;
    live.classList.remove("on");
  };
  const startLive = async () => {
    if (!navigator.mediaDevices?.getDisplayMedia) { liveBtn.textContent = "このブラウザーでは使えません（Chrome か Edge で開いてください）"; return; }
    try {
      const stream = await navigator.mediaDevices.getDisplayMedia({
        video: { displaySurface: "window", frameRate: { ideal: 15, max: 30 } }, audio: false, selfBrowserSurface: "exclude",
      });
      stopLive();
      liveVideo.srcObject = stream;
      live.classList.add("on");
      liveBtn.textContent = LIVE_HINT;
      stream.getVideoTracks()[0]?.addEventListener("ended", stopLive); // ブラウザーの「共有を停止」を押したとき
    } catch {
      if (!live.classList.contains("on")) liveBtn.textContent = "窓が選ばれませんでした。もう一度押して、スライドの窓を選んでください";
    }
  };
  liveBtn.addEventListener("click", startLive);
  liveVideo.addEventListener("click", startLive);
  body.append(notes, side);
  const foot = el("footer", "pv-foot");
  const bPrev = el("button", "pv-btn", "← 前");
  const bNext = el("button", "pv-btn go", "次 →");
  bPrev.type = bNext.type = "button";
  const wait = el("p", "pv-wait", "スライドの窓で P を押して、この画面を開いてください。");
  const bVideo = el("button", "pv-btn", "動画を止める (K)");
  bVideo.type = "button";
  bVideo.hidden = true;
  foot.append(bPrev, wait, bVideo, bNext);
  root.append(top, body, foot);
  document.body.append(root);

  // スライドの見出し（言葉）を短く取り出す
  const headOf = (s) => {
    if (!s) return "おわり";
    if (s.dataset.title) return s.dataset.title; // 見出しが工程ごとに変わるページ（操作の録画）
    const h = s.querySelector("h1, h2, .brand") ?? s.querySelector("img[alt]");
    // 行ごとの span のあいだの改行は詰める（英字どうしのときだけ空白を残す）
    const pieces = h ? (h.textContent || h.getAttribute("alt") || "").split(/\s*\n\s*/).map((x) => x.trim()).filter(Boolean) : [];
    const t = pieces.reduce((a, b) => (a && /[A-Za-z0-9]$/.test(a) && /^[A-Za-z0-9]/.test(b) ? `${a} ${b}` : a + b), "");
    return t || "（画像のみ）";
  };

  let state = { idx: 0, step: 0 };
  function render() {
    const s = slides[state.idx];
    page.textContent = folioOf(slides, state.idx);
    title.textContent = headOf(s);
    const text = s?.querySelector(".notes")?.textContent.trim() ?? "";
    const parts = text ? text.split("（クリック）") : ["（話す言葉はありません）"];
    notes.replaceChildren(...parts.map((p, i) => {
      const seg = el("p", i < state.step ? "done" : i === state.step ? "now" : "later");
      if (i > 0) seg.append(el("span", "click", "クリック"));
      seg.append(p.trim());
      return seg;
    }));
    notes.querySelector(".now")?.scrollIntoView({ block: "nearest" });
    const steps = stepsOf(s);
    stepInfo.textContent = steps > 0 ? `このページはクリック ${steps} 回（今 ${state.step} 回目まで）` : "";
    nextTitle.textContent = state.step < steps ? (state.video === "ready" ? "動画を始める" : `同じページの続き（クリック ${state.step + 1} 回目）`) : headOf(slides[state.idx + 1]);
    bVideo.hidden = !state.video || state.video === "ready";
    bVideo.textContent = state.video === "paused" ? "動画を続ける (K)" : "動画を止める (K)";
  }

  // 時間：最初にページを送ったときから数える。押すと 0 に戻す
  let start = null;
  const pad = (n) => String(n).padStart(2, "0");
  setInterval(() => {
    const now = new Date();
    clock.textContent = `${pad(now.getHours())}:${pad(now.getMinutes())}`;
    const sec = start ? Math.floor((Date.now() - start) / 1000) : 0;
    timer.textContent = `${Math.floor(sec / 60)}:${pad(sec % 60)}`;
  }, 250);
  const resetTimer = () => { start = Date.now(); };
  timer.addEventListener("click", resetTimer);

  const deck = window.opener;
  const send = (m) => { if (deck && !deck.closed) deck.postMessage(m, "*"); };
  if (deck) { wait.remove(); send({ type: "hello" }); }
  addEventListener("message", (e) => {
    // 編集モードで直した話す言葉を受け取る
    if (e.data?.type === "notes" || e.data?.type === "allNotes") {
      const set = (i, t) => { const n = slides[i]?.querySelector(".notes"); if (n && t) n.textContent = t; };
      if (e.data.type === "notes") set(e.data.idx, e.data.text); else e.data.list.forEach((t, i) => set(i, t));
      render();
      return;
    }
    if (e.data?.type !== "state") return;
    if (start == null && (e.data.idx > 0 || e.data.step > 0)) start = Date.now();
    state = { idx: e.data.idx ?? 0, step: e.data.step ?? 0, video: e.data.video ?? null };
    render();
  });
  bNext.addEventListener("click", () => send({ type: "cmd", cmd: "next" }));
  bPrev.addEventListener("click", () => send({ type: "cmd", cmd: "prev" }));
  bVideo.addEventListener("click", () => send({ type: "cmd", cmd: "video" }));
  addEventListener("keydown", (e) => {
    if (e.key === "ArrowRight" || e.key === " " || e.key === "PageDown" || e.key === "Enter") { e.preventDefault(); send({ type: "cmd", cmd: "next" }); }
    else if (e.key === "ArrowLeft" || e.key === "PageUp" || e.key === "Backspace") { e.preventDefault(); send({ type: "cmd", cmd: "prev" }); }
    else if (e.key === "Home") send({ type: "cmd", cmd: "go", idx: 0 });
    else if (e.key === "t" || e.key === "T") resetTimer();
    else if (e.key === "k" || e.key === "K") send({ type: "cmd", cmd: "video" });
  });
  render();
}
