// 編集モード：スライドの文字はその場で、話す言葉は下の欄で直す。E で入る・出る。
// 直したものは、ブラウザの中に下書きとして自動で残し（同じ PC・同じブラウザなら開き直しても戻る）、
// 「保存」で index.html そのものに書き戻す（Chrome のファイル保存。使えないときは index.html をダウンロード）。
// 書き戻すのは、読み込んだときの元の HTML に、直した所だけを差し替えたもの（動きで足した飾りは入れない）。
const EDITABLE_SKIP = "svg, script, style, video, img, .folio, .flow, .pkt, aside.notes";

export function setupEditor(slides, { onNotesChange, onToggle, onLayout } = {}) {
  // ---- 直せる所に番号を振り、元の HTML を写しておく（動きで DOM が変わる前に） ----
  let n = 0;
  const targets = [];
  for (const s of slides) {
    for (const el of s.querySelectorAll("*")) {
      if (el.closest(EDITABLE_SKIP)) continue;
      const own = [...el.childNodes].some((c) => c.nodeType === 3 && c.textContent.trim());
      if (!own) continue;
      // 文字を持つ要素の中にさらに文字を持つ要素がある（札の「本体<b>5.0 kg</b>」など）ときは、外側だけを直す対象にする
      if (el.parentElement?.dataset.eid) continue;
      el.dataset.eid = String(++n);
      targets.push(el);
    }
    const notes = s.querySelector("aside.notes");
    if (notes) notes.dataset.eid = String(++n);
  }
  const pristine = document.documentElement.cloneNode(true);
  const KEY = `ilab-deck-draft-${hash(pristine.outerHTML)}`;

  // ---- 下書きを戻す ----
  const edits = load();
  for (const [eid, html] of Object.entries(edits)) {
    const el = document.querySelector(`[data-eid="${eid}"]`);
    if (el) apply(el, html);
  }

  // ---- 道具の帯と話す言葉の欄 ----
  const bar = document.createElement("div");
  bar.className = "ed-bar";
  bar.hidden = true;
  const state = document.createElement("span");
  state.className = "ed-state";
  const bNotes = button("話す言葉", () => { notesBox.hidden = !notesBox.hidden; fillNotes(); onLayout?.(); });
  const bSave = button("保存", save, "go");
  const bUndo = button("直したのを全部戻す", revertAll);
  const bExit = button("終わる (E)", () => toggle(false));
  bar.append(state, bNotes, bUndo, bSave, bExit);
  const notesBox = document.createElement("div");
  notesBox.className = "ed-notes";
  notesBox.hidden = true;
  const notesLabel = document.createElement("p");
  const ta = document.createElement("textarea");
  ta.spellcheck = false;
  notesBox.append(notesLabel, ta);
  document.body.append(bar, notesBox);
  // 欄の高さを引っぱって変えたときも、スライドをその上に収め直す
  new ResizeObserver(() => onLayout?.()).observe(notesBox);

  let active = false, current = 0, fileHandle = null;
  function toggle(on = !active) {
    active = on;
    document.body.classList.toggle("editing", on);
    bar.hidden = !on;
    if (!on) notesBox.hidden = true;
    onLayout?.();
    for (const el of targets) el.contentEditable = on ? "plaintext-only" : "false";
    if (!on) document.activeElement?.blur?.();
    status();
    onToggle?.(on);
  }

  // 文字を直したら：下書きに残す。数え上げの数字は data-count も合わせる
  document.addEventListener("input", (e) => {
    const el = e.target.closest?.("[data-eid]");
    if (!el || el === ta) return;
    if (el.dataset.count != null) { const v = parseFloat(el.textContent.replace(/[^0-9.]/g, "")); if (Number.isFinite(v)) el.dataset.count = String(v); }
    edits[el.dataset.eid] = el.innerHTML;
    store();
  });
  // 改行は入れない（行は span ごとに分かれているので、行ごとに直す）。貼り付けは文字だけ
  document.addEventListener("keydown", (e) => { if (active && e.key === "Enter" && e.target.isContentEditable) e.preventDefault(); }, true);

  ta.addEventListener("input", () => {
    const notes = slides[current]?.querySelector("aside.notes");
    if (!notes) return;
    notes.textContent = ta.value;
    edits[notes.dataset.eid] = escapeHtml(ta.value);
    store();
    onNotesChange?.(current, ta.value);
  });

  function fillNotes() {
    const notes = slides[current]?.querySelector("aside.notes");
    notesLabel.textContent = `${current + 1} 枚目の話す言葉（クリックで送る所に「（クリック）」と書く）`;
    ta.value = notes ? notes.textContent.trim() : "";
    ta.disabled = !notes;
  }

  // ---- 保存：元の HTML に直した所を差し替えて、index.html に書く ----
  async function save() {
    const doc = pristine.cloneNode(true);
    for (const [eid, html] of Object.entries(edits)) {
      const el = doc.querySelector(`[data-eid="${eid}"]`);
      if (!el) continue;
      el.innerHTML = html;
      const live = document.querySelector(`[data-eid="${eid}"]`);
      if (live?.dataset.count != null) el.dataset.count = live.dataset.count;
    }
    for (const el of doc.querySelectorAll("[data-eid]")) el.removeAttribute("data-eid");
    for (const el of doc.querySelectorAll("[contenteditable]")) el.removeAttribute("contenteditable");
    const html = "<!doctype html>\n" + doc.outerHTML + "\n";
    try {
      if (window.showSaveFilePicker) {
        fileHandle ??= await window.showSaveFilePicker({ suggestedName: "index.html", types: [{ description: "スライド（HTML）", accept: { "text/html": [".html"] } }] });
        const w = await fileHandle.createWritable();
        await w.write(html);
        await w.close();
        clearDraft();
        state.textContent = "index.html に保存しました";
        return;
      }
    } catch (x) {
      if (x?.name === "AbortError") return;      // 保存の窓を閉じた
    }
    // 使えないとき：ダウンロードする（ダウンロードした index.html を、このフォルダの index.html と入れ替える）
    const a = document.createElement("a");
    a.href = URL.createObjectURL(new Blob([html], { type: "text/html" }));
    a.download = "index.html";
    a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 2000);
    state.textContent = "ダウンロードしました。このフォルダの index.html と入れ替えてください";
  }

  function revertAll() {
    if (!Object.keys(edits).length) return;
    if (!confirm("直した文字と話す言葉を、すべて元に戻しますか？")) return;
    clearDraft();
    location.reload();
  }

  function status() {
    const k = Object.keys(edits).length;
    state.textContent = k ? `${k} か所を直しています（保存すると index.html に入ります）` : "直したい文字をクリックしてください";
  }
  function store() { try { localStorage.setItem(KEY, JSON.stringify(edits)); } catch {} status(); }
  // 下書きを読む。index.html が新しくなって鍵が変わったときは、前の版の下書きを引き継ぐ（直せる所の番号は同じ順で振り直すため）
  function load() {
    try {
      const now = localStorage.getItem(KEY);
      if (now) return JSON.parse(now);
      const old = Object.keys(localStorage).find((k) => k.startsWith("ilab-deck-draft-") && k !== KEY);
      if (!old) return {};
      const edits = JSON.parse(localStorage.getItem(old) || "{}");
      localStorage.setItem(KEY, JSON.stringify(edits));
      localStorage.removeItem(old);
      return edits;
    } catch { return {}; }
  }
  function clearDraft() { try { localStorage.removeItem(KEY); } catch {} for (const k of Object.keys(edits)) delete edits[k]; }
  function apply(el, html) { if (el.matches("aside.notes")) el.innerHTML = html; else el.innerHTML = html; }
  function button(text, on, cls) { const b = document.createElement("button"); b.type = "button"; b.textContent = text; if (cls) b.className = cls; b.addEventListener("click", on); return b; }

  return {
    get active() { return active; },
    /** 画面の下で話す言葉の欄が使う高さ（スライドはその上に縮めて置く）。 */
    reserve() { return active && !notesBox.hidden ? notesBox.offsetHeight + 32 : 0; },
    toggle,
    setSlide(i) { current = i; if (!notesBox.hidden) fillNotes(); },
    /** 下書きで直した話す言葉（発表者の窓に渡す）。 */
    notesOf(i) { return slides[i]?.querySelector("aside.notes")?.textContent.trim() ?? ""; },
  };
}

function hash(s) { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return (h >>> 0).toString(36); }
function escapeHtml(t) { return t.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;"); }
