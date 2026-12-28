// 発表スライドの動き：舞台の大きさ合わせ、ページ送り（段ごとの表示）、話す言葉、3D の場面の切り替え、発表者用の画面。
// 操作：→・スペース・クリックで次、←で前、N で話す言葉、F で全画面、P で発表者用の画面（別の窓）を開く、E で編集モード（左のスライド一覧で並べ替え・複製・削除）、
// K（または動画をクリック）で動画の一時停止と再開。動画のページは、→ 1 回目で動画が始まる。
// 操作の録画（video[data-ends]）は 1 本の動画を工程に分け、→ 1 回ごとに 1 工程ずつ流して、工程の終わりで止める。
// 確認用の指定：?p=3（3枚目）&s=1（段）&t=5（3D の時刻を 5 秒に止める）&still（文字の動きを最後の姿で止める）&edit（編集モードで開く）
import "./deck.css";
import { folioOf } from "./folio.js";
import { World } from "./world.js";
import { runPresenter } from "./presenter.js";
import { setupExtras } from "./extras.js";
import { setupEditor, replayOrder } from "./editor.js";

const q = new URLSearchParams(location.search);
const slides = [...document.querySelectorAll(".slide")];
const stepsOf = (s) => Math.max(0, ...[...s.querySelectorAll("[data-step]")].map((n) => Number(n.dataset.step)));

if (q.has("presenter")) { replayOrder(slides); runPresenter(slides, stepsOf); }
else runDeck();

function runDeck() {
  // 編集：動きで DOM が変わる前に、直せる所に番号を振って元の HTML を写す
  let presenter = null;
  const editor = setupEditor(slides, {
    onNotesChange: (i, text) => { if (presenter && !presenter.closed) presenter.postMessage({ type: "notes", idx: i, text }, "*"); },
    onLayout: () => fit(),
    // 一覧で並びを変えたら：ページの番号を振り直し、指定のスライドを出し直す
    onStructure: (i) => { numberFolios(); reshow(i); },
    onGo: (i) => show(i, 0),
  });
  const stage = document.getElementById("stage");
  const notesPanel = document.getElementById("notes");
  const gl = document.getElementById("gl");
  const hold = q.has("t") ? Number(q.get("t")) : null;
  if (q.has("still")) document.body.classList.add("still");

  // ---------- 3D と舞台の大きさ ----------
  var world = new World(gl, { hold });
  // 話す言葉の欄を開いているときは、その上の残りの高さに収める
  function fit() {
    const left = editor.reserveLeft();
    const availW = innerWidth - left;
    const avail = innerHeight - editor.reserve();
    const scale = Math.min(availW / 1920, avail / 1080);
    stage.style.left = `${left + availW / 2}px`;
    stage.style.top = `${avail / 2}px`;
    stage.style.transform = `translate(-50%, -50%) scale(${scale})`;
    world?.resize(scale);
  }
  addEventListener("resize", fit);
  fit();

  // ---------- ページの番号 ----------
  function numberFolios() {
    slides.forEach((s, i) => {
      if (s.dataset.folio === "off") return;
      let f = s.querySelector(":scope > .folio");
      if (!f) { f = document.createElement("div"); f.className = "folio"; s.append(f); }
      f.textContent = folioOf(slides, i);
    });
  }
  numberFolios();

  // ---------- ページ送り ----------
  let idx = -1, step = 0, extras = null;

  function show(i, st = 0) {
    i = Math.max(0, Math.min(slides.length - 1, i));
    const same = i === idx;
    const prev = slides[idx];
    const next = slides[i];
    const oldStep = step;
    if (!same) {
      prev?.classList.remove("active");
      prev?.querySelectorAll("video").forEach(resetVideo);
      next.classList.add("active");
      idx = i;
    }
    step = Math.max(0, Math.min(stepsOf(next), st));
    syncVideos(next, oldStep, step, !same);
    next.querySelectorAll("[data-step]").forEach((n) => n.classList.toggle("on", Number(n.dataset.step) <= step));
    const scene = next.dataset.scene || null;
    gl.classList.toggle("off", !scene);
    world.show(scene, step, same);
    extras?.activate(next, step, !same);
    editor.setSlide(idx);
    updateNotes();
    tellPresenter();
    history.replaceState(null, "", `?p=${idx + 1}${step ? `&s=${step}` : ""}${q.has("still") ? "&still" : ""}${hold != null ? `&t=${hold}` : ""}${q.has("edit") ? "&edit" : ""}`);
  }
  // ---------- 動画：段（data-play）に来たら始め、戻ったら止めて最初の絵に戻す ----------
  // 動画の頭は黒から明けるので、止めた絵（ポスター）と同じ 0.4 秒の所から始める
  const VIDEO_START = 0.4;
  function resetVideo(v) {
    v.pause();
    if (v.played.length) v.load(); // 一度でも再生したら読み直して、ポスターを出す
  }
  // 工程ごとに止める動画：段 k で工程 k を、前の工程の終わりから流し、工程の終わり（data-ends の k 番目）で止める。
  // 前の工程を流し終えて止まっている所から次へ進むときは、そのまま続けて流す（飛ばない）
  const FRAME = 1 / 30;
  const endsOf = (v) => v.dataset.ends.split(",").map(Number);
  function syncChapters(v, oldStep, newStep, entering) {
    v._stopAt = null;
    if (newStep <= 0) { resetVideo(v); return; }
    const ends = endsOf(v);
    const from = newStep <= 1 ? 0 : ends[newStep - 2] - FRAME / 2;
    if (entering || newStep !== oldStep + 1 || Math.abs(v.currentTime - from) > 0.25) { try { v.currentTime = from; } catch {} }
    v._stopAt = ends[Math.min(newStep, ends.length) - 1] - FRAME / 2;
    v.play().catch(() => {});
    watchStop(v);
  }
  function watchStop(v) {
    if (v._watching) return;
    v._watching = true;
    const tick = () => {
      if (v._stopAt != null && v.currentTime >= v._stopAt) {
        v.pause();
        if (v.currentTime - v._stopAt > FRAME / 2) { try { v.currentTime = v._stopAt; } catch {} }
      }
      if (!v.paused) requestAnimationFrame(tick); else v._watching = false;
    };
    requestAnimationFrame(tick);
  }
  function syncVideos(slide, oldStep, newStep, entering) {
    slide.querySelectorAll("video[data-ends]").forEach((v) => syncChapters(v, oldStep, newStep, entering));
    slide.querySelectorAll("video[data-play]").forEach((v) => {
      const at = Number(v.dataset.play);
      const on = newStep >= at, was = !entering && oldStep >= at;
      if (on && !was) { try { v.currentTime = VIDEO_START; } catch {} v.play().catch(() => {}); }
      else if (!on && (was || entering)) resetVideo(v);
    });
  }
  function toggleVideo() {
    const v = slides[idx]?.querySelector("video[data-play], video[data-ends]");
    if (!v) return;
    if (step < playStep(v)) { next(); return; } // まだ始めていなければ始める
    if (v.dataset.ends != null && v.paused && v._stopAt != null && v.currentTime >= v._stopAt - 0.05) { next(); return; } // 工程の終わりで止まっていれば、次の工程へ
    if (v.paused) { v.play().catch(() => {}); if (v.dataset.ends != null) watchStop(v); } else v.pause();
  }
  const playStep = (v) => (v.dataset.ends != null ? 1 : Number(v.dataset.play));
  document.querySelectorAll("video").forEach((v) => { v.addEventListener("play", tellPresenter); v.addEventListener("pause", tellPresenter); });

  // 並びが変わったあと：出ているスライドをすべて下げてから、指定のスライドを初めから出す
  function reshow(i) {
    document.querySelectorAll(".slide.active").forEach((s) => { s.classList.remove("active"); s.querySelectorAll("video").forEach(resetVideo); });
    idx = -1; step = 0;
    show(i, 0);
  }
  const next = () => { if (step < stepsOf(slides[idx])) show(idx, step + 1); else if (idx < slides.length - 1) show(idx + 1, 0); };
  const prev = () => { if (step > 0) show(idx, step - 1); else if (idx > 0) show(idx - 1, stepsOf(slides[idx - 1])); };

  // ---------- 発表者用の画面（別の窓。同じ index.html を ?presenter で開く） ----------
  function openPresenter() {
    if (presenter && !presenter.closed) { presenter.focus(); return; }
    presenter = window.open(`${location.pathname}?presenter`, "ilab-presenter", "width=1280,height=800");
  }
  function tellPresenter() {
    const v = slides[idx]?.querySelector("video[data-play], video[data-ends]");
    const video = !v ? null : step < playStep(v) ? "ready" : v.paused ? "paused" : "playing";
    if (presenter && !presenter.closed) presenter.postMessage({ type: "state", idx, step, video }, "*");
  }
  addEventListener("message", (e) => {
    const d = e.data || {};
    if (d.type === "hello") {
      presenter = e.source;
      presenter.postMessage({ type: "allNotes", list: slides.map((_, i) => editor.notesOf(i)) }, "*");
      tellPresenter();
    }
    else if (d.type === "cmd") {
      if (d.cmd === "next") next();
      else if (d.cmd === "prev") prev();
      else if (d.cmd === "go") show(d.idx, d.step ?? 0);
      else if (d.cmd === "video") toggleVideo();
    }
  });

  addEventListener("keydown", (e) => {
    // 文字を直しているあいだは、キーをページ送りに使わない
    if (e.target.isContentEditable || e.target.tagName === "TEXTAREA") { if (e.key === "Escape") e.target.blur(); return; }
    if (e.key === "e" || e.key === "E") { editor.toggle(); return; }
    if (e.key === "ArrowRight" || e.key === " " || e.key === "PageDown" || e.key === "Enter") { e.preventDefault(); next(); }
    else if (e.key === "ArrowLeft" || e.key === "PageUp" || e.key === "Backspace") { e.preventDefault(); prev(); }
    else if (e.key === "Home") show(0);
    else if (e.key === "End") show(slides.length - 1);
    else if (e.key === "k" || e.key === "K") toggleVideo();
    else if (e.key === "n" || e.key === "N") { notesPanel.hidden = !notesPanel.hidden; updateNotes(); }
    else if (e.key === "p" || e.key === "P") openPresenter();
    else if (e.key === "f" || e.key === "F") { if (!document.fullscreenElement) document.documentElement.requestFullscreen?.(); else document.exitFullscreen?.(); }
  });
  stage.addEventListener("click", (e) => {
    if (editor.active || e.target.closest("a, button")) return;
    if (e.target.closest("video")) toggleVideo(); else next();
  });

  function updateNotes() {
    if (notesPanel.hidden) return;
    const n = slides[idx]?.querySelector(".notes");
    notesPanel.innerHTML = "";
    const b = document.createElement("b");
    b.textContent = folioOf(slides, idx);
    const p = document.createElement("div");
    p.textContent = n ? n.textContent.trim() : "";
    notesPanel.append(b, p);
  }

  world.ready.then(() => {
    extras = setupExtras({ still: q.has("still"), hold });
    world.lift.bindTags([...document.querySelectorAll(".s-weights [data-part]")]);
    show(Number(q.get("p") || 1) - 1, Number(q.get("s") || 0));
    if (q.has("edit")) editor.toggle(true);
  });
}
