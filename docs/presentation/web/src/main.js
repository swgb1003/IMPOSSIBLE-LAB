// 発表スライドの動き：舞台の大きさ合わせ、ページ送り（段ごとの表示）、話す言葉、3D の場面の切り替え、発表者用の画面。
// 操作：→・スペース・クリックで次、←で前、N で話す言葉、F で全画面、P で発表者用の画面（別の窓）を開く、E で編集モード、
// K（または動画をクリック）で動画の一時停止と再開。動画のページは、→ 1 回目で動画が始まる。
// 確認用の指定：?p=3（3枚目）&s=1（段）&t=5（3D の時刻を 5 秒に止める）&still（文字の動きを最後の姿で止める）
import "./deck.css";
import { World } from "./world.js";
import { runPresenter } from "./presenter.js";
import { setupExtras } from "./extras.js";
import { setupEditor } from "./editor.js";

const q = new URLSearchParams(location.search);
const slides = [...document.querySelectorAll(".slide")];
const stepsOf = (s) => Math.max(0, ...[...s.querySelectorAll("[data-step]")].map((n) => Number(n.dataset.step)));

if (q.has("presenter")) runPresenter(slides, stepsOf);
else runDeck();

function runDeck() {
  // 編集：動きで DOM が変わる前に、直せる所に番号を振って元の HTML を写す
  let presenter = null;
  const editor = setupEditor(slides, {
    onNotesChange: (i, text) => { if (presenter && !presenter.closed) presenter.postMessage({ type: "notes", idx: i, text }, "*"); },
    onLayout: () => fit(),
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
    const avail = innerHeight - editor.reserve();
    const scale = Math.min(innerWidth / 1920, avail / 1080);
    stage.style.top = `${avail / 2}px`;
    stage.style.transform = `translate(-50%, -50%) scale(${scale})`;
    world?.resize(scale);
  }
  addEventListener("resize", fit);
  fit();

  // ---------- ページの番号 ----------
  slides.forEach((s, i) => {
    if (s.dataset.folio === "off") return;
    const f = document.createElement("div");
    f.className = "folio";
    f.textContent = `${i + 1} / ${slides.length}`;
    s.append(f);
  });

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
    history.replaceState(null, "", `?p=${idx + 1}${step ? `&s=${step}` : ""}${q.has("still") ? "&still" : ""}${hold != null ? `&t=${hold}` : ""}`);
  }
  // ---------- 動画：段（data-play）に来たら始め、戻ったら止めて最初の絵に戻す ----------
  // 動画の頭は黒から明けるので、止めた絵（ポスター）と同じ 0.4 秒の所から始める
  const VIDEO_START = 0.4;
  function resetVideo(v) {
    v.pause();
    if (v.played.length) v.load(); // 一度でも再生したら読み直して、ポスターを出す
  }
  function syncVideos(slide, oldStep, newStep, entering) {
    slide.querySelectorAll("video[data-play]").forEach((v) => {
      const at = Number(v.dataset.play);
      const on = newStep >= at, was = !entering && oldStep >= at;
      if (on && !was) { try { v.currentTime = VIDEO_START; } catch {} v.play().catch(() => {}); }
      else if (!on && (was || entering)) resetVideo(v);
    });
  }
  function toggleVideo() {
    const v = slides[idx]?.querySelector("video[data-play]");
    if (!v) return;
    if (step < Number(v.dataset.play)) { next(); return; } // まだ始めていなければ始める
    if (v.paused) v.play().catch(() => {}); else v.pause();
  }
  document.querySelectorAll("video").forEach((v) => { v.addEventListener("play", tellPresenter); v.addEventListener("pause", tellPresenter); });

  const next = () => { if (step < stepsOf(slides[idx])) show(idx, step + 1); else if (idx < slides.length - 1) show(idx + 1, 0); };
  const prev = () => { if (step > 0) show(idx, step - 1); else if (idx > 0) show(idx - 1, stepsOf(slides[idx - 1])); };

  // ---------- 発表者用の画面（別の窓。同じ index.html を ?presenter で開く） ----------
  function openPresenter() {
    if (presenter && !presenter.closed) { presenter.focus(); return; }
    presenter = window.open(`${location.pathname}?presenter`, "ilab-presenter", "width=1280,height=800");
  }
  function tellPresenter() {
    const v = slides[idx]?.querySelector("video[data-play]");
    const video = !v ? null : step < Number(v.dataset.play) ? "ready" : v.paused ? "paused" : "playing";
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
    b.textContent = `${idx + 1} / ${slides.length}`;
    const p = document.createElement("div");
    p.textContent = n ? n.textContent.trim() : "";
    notesPanel.append(b, p);
  }

  world.ready.then(() => {
    extras = setupExtras({ still: q.has("still"), hold });
    world.lift.bindTags([...document.querySelectorAll(".s-weights [data-part]")]);
    show(Number(q.get("p") || 1) - 1, Number(q.get("s") || 0));
  });
}
