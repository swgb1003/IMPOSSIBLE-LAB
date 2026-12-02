// 編集モード：スライドの文字はその場で、話す言葉は下の欄で直す。E で入る・出る（?edit で開いたときは初めから）。
// 左のスライド一覧で、並べ替え（ドラッグ、または Alt+↑↓）・複製（Ctrl+D）・削除（Delete）ができ、Ctrl+Z で 1 つずつ戻せる。
// 直したもの（文字と並び）は、ブラウザの中に下書きとして自動で残し（同じ PC・同じブラウザなら開き直しても戻る）、
// 「保存」で index.html そのものに書き戻す（Chrome のファイル保存。使えないときは index.html をダウンロード）。
// 書き戻すのは、読み込んだときの元の HTML を、今の並びに組み直して、直した所だけを差し替えたもの（動きで足した飾りは入れない）。
const EDITABLE_SKIP = "svg, script, style, video, img, .folio, .flow, .pkt, aside.notes";
const PANEL_W = 256;

/** 下書きの鍵：読み込んだときの HTML（番号を振る前）から作る。発表者の窓も同じ鍵で並びを読む。 */
function draftKey() { return `ilab-deck-draft-${hash(document.documentElement.outerHTML)}`; }

/** 下書きを読む（{ e: 直した文字, o: 並びの操作 }。前の形の下書き＝文字だけ にも対応）。 */
function readDraft(KEY) {
  try {
    let raw = localStorage.getItem(KEY);
    if (!raw) {
      // index.html が新しくなって鍵が変わったときは、前の版の下書きを引き継ぐ
      const old = Object.keys(localStorage).find((k) => k.startsWith("ilab-deck-draft-") && k !== KEY);
      if (!old) return { e: {}, o: [] };
      raw = localStorage.getItem(old);
      localStorage.setItem(KEY, raw);
      localStorage.removeItem(old);
    }
    const d = JSON.parse(raw || "{}");
    return d && d.e && Array.isArray(d.o) ? d : { e: d || {}, o: [] };
  } catch { return { e: {}, o: [] }; }
}

/** 発表者の窓：下書きの並び（移す・消す・写す）を、スライドの配列にだけ当てる。 */
export function replayOrder(slides) {
  const { o } = readDraft(draftKey());
  for (const op of o) {
    if (op.t === "m") { const [s] = slides.splice(op.f, 1); slides.splice(op.to, 0, s); }
    else if (op.t === "d") slides.splice(op.i, 1);
    else if (op.t === "c") slides.splice(op.i + 1, 0, slides[op.i].cloneNode(true));
  }
}

export function setupEditor(slides, { onNotesChange, onToggle, onLayout, onStructure, onGo } = {}) {
  const KEY = draftKey();
  const stageEl = slides[0]?.parentElement;
  // ---- 直せる所に番号を振り、スライドに名札（sid）を付けて、元の HTML を写しておく（動きで DOM が変わる前に） ----
  let n = 0, copyN = 0;
  const targets = [];
  slides.forEach((s, i) => {
    s.dataset.sid = `s${i + 1}`;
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
  });
  let pristine = document.documentElement.cloneNode(true);
  // 元の HTML のスライド（sid ごと）と、その前に書いてある説明の書き込み（<!-- -->）
  let pmap = new Map(), pnote = new Map();
  function readPristine() {
    pmap = new Map(); pnote = new Map();
    for (const s of pristine.querySelectorAll("section.slide")) {
      pmap.set(s.dataset.sid, s);
      let p = s.previousSibling;
      while (p && p.nodeType === 3 && !p.textContent.trim()) p = p.previousSibling;
      if (p && p.nodeType === 8) pnote.set(s.dataset.sid, p.textContent);
    }
  }
  readPristine();

  let active = false, current = 0, fileHandle = null, dragFrom = -1, dropAt = -1;
  const draft = readDraft(KEY);
  const edits = draft.e;
  const ops = [];               // 並びの操作（下書きに残す）
  const undo = [];              // 戻すための記録（ops と同じ順）

  // ---------------- 並びの操作 ----------------
  function placeDom(s, i) {
    const ref = slides[i + 1] ?? null;
    if (ref) stageEl.insertBefore(s, ref); else stageEl.append(s);
  }
  function moveSlide(f, to) {
    const [s] = slides.splice(f, 1);
    slides.splice(to, 0, s);
    placeDom(s, to);
    return { t: "m", f: to, to: f, show: to };
  }
  function deleteSlide(i) {
    const [s] = slides.splice(i, 1);
    s.classList.remove("active");
    s.querySelectorAll("video").forEach((v) => v.pause());
    s.remove();
    return { t: "ins", i, s, show: Math.min(i, slides.length - 1) };
  }
  function copySlide(i) {
    const src = slides[i];
    const p = pmap.get(src.dataset.sid);
    const n0 = n, c0 = copyN;
    // 元の HTML の写しと、画面の写しに、同じ新しい番号を振る
    const pc = p.cloneNode(true), lc = src.cloneNode(true);
    const remap = new Map();
    for (const el of pc.querySelectorAll("[data-eid]")) { const nu = String(++n); remap.set(el.dataset.eid, nu); el.dataset.eid = nu; }
    for (const el of lc.querySelectorAll("[data-eid]")) { el.dataset.eid = remap.get(el.dataset.eid) ?? String(++n); }
    const sid = `c${++copyN}`;
    pc.dataset.sid = sid; lc.dataset.sid = sid;
    pmap.set(sid, pc);
    pnote.set(sid, `${(pnote.get(src.dataset.sid) || "").trim()}（複製）`);
    lc.classList.remove("active");
    lc.querySelectorAll("[data-step].on").forEach((e) => e.classList.remove("on"));
    lc.querySelectorAll("video").forEach((v) => { v.pause(); try { v.currentTime = 0; } catch {} });
    for (const el of lc.querySelectorAll("[data-eid]")) if (!el.matches("aside.notes")) { targets.push(el); el.contentEditable = active ? "plaintext-only" : "false"; }
    slides.splice(i + 1, 0, lc);
    placeDom(lc, i + 1);
    return { t: "uncopy", i: i + 1, n0, c0, show: i + 1 };
  }
  function inverse(r) {
    if (r.t === "m") return moveSlide(r.f, r.to).show;
    if (r.t === "ins") { slides.splice(r.i, 0, r.s); placeDom(r.s, r.i); return r.i; }
    if (r.t === "uncopy") {
      const [s] = slides.splice(r.i, 1);
      s.classList.remove("active"); s.remove();
      pmap.delete(s.dataset.sid); pnote.delete(s.dataset.sid);
      for (const el of s.querySelectorAll("[data-eid]")) { const k = targets.indexOf(el); if (k >= 0) targets.splice(k, 1); }
      n = r.n0; copyN = r.c0;                  // 番号を戻す（下書きから並びを組み直すとき、同じ番号になるように）
      return Math.min(r.i - 1, slides.length - 1);
    }
    return current;
  }
  function apply(op) {
    if (op.t === "m") return moveSlide(op.f, op.to);
    if (op.t === "d") return deleteSlide(op.i);
    return copySlide(op.i);
  }
  function run(op, say) {
    const r = apply(op);
    ops.push(op); undo.push(r);
    store();
    refreshList();
    onStructure?.(r.show);
    note(say);
  }
  function undoLast() {
    if (!undo.length) { note("戻すものはありません"); return; }
    const r = undo.pop(); ops.pop();
    const show = inverse(r);
    store();
    refreshList();
    onStructure?.(show);
    note("1 つ前に戻しました");
  }
  // 下書きの並びを組み直す（文字の下書きより先に。複製したスライドの文字も戻せるように）
  for (const op of draft.o) {
    if (!validOp(op)) break;
    const r = apply(op); ops.push(op); undo.push(r);
  }
  function validOp(op) {
    const len = slides.length;
    if (op.t === "m") return op.f >= 0 && op.f < len && op.to >= 0 && op.to < len;
    if (op.t === "d") return op.i >= 0 && op.i < len && len > 1;
    if (op.t === "c") return op.i >= 0 && op.i < len;
    return false;
  }

  // ---- 文字の下書きを戻す ----
  for (const [eid, html] of Object.entries(edits)) {
    const el = stageEl.querySelector(`[data-eid="${eid}"]`);
    if (el) el.innerHTML = html;
  }

  // ---------------- 道具の帯と話す言葉の欄 ----------------
  const bar = document.createElement("div");
  bar.className = "ed-bar";
  bar.hidden = true;
  const state = document.createElement("span");
  state.className = "ed-state";
  const bNotes = button("話す言葉", () => { notesBox.hidden = !notesBox.hidden; fillNotes(); onLayout?.(); });
  const bBack = button("元に戻す", undoLast);
  bBack.title = "並べ替え・複製・削除を 1 つずつ戻す（Ctrl+Z）";
  const bSave = button("保存", save, "go");
  const bUndo = button("直したのを全部戻す", revertAll);
  const bExit = button("終わる (E)", () => toggle(false));
  bar.append(state, bNotes, bBack, bUndo, bSave, bExit);
  const notesBox = document.createElement("div");
  notesBox.className = "ed-notes";
  notesBox.hidden = true;
  const notesLabel = document.createElement("p");
  const ta = document.createElement("textarea");
  ta.spellcheck = false;
  notesBox.append(notesLabel, ta);

  // ---------------- スライド一覧（左） ----------------
  const panel = document.createElement("aside");
  panel.className = "ed-panel";
  panel.hidden = true;
  panel.setAttribute("aria-label", "スライド一覧");
  const head = document.createElement("div");
  head.className = "ed-head";
  const title = document.createElement("h2");
  title.textContent = "スライド";
  const count = document.createElement("p");
  count.className = "ed-count";
  head.append(title, count);
  const help = document.createElement("p");
  help.className = "ed-help";
  for (const t of ["ドラッグで並べ替え", "Ctrl+D 複製　Delete 削除", "Ctrl+Z 1 つ戻す"]) { const sp = document.createElement("span"); sp.textContent = t; help.append(sp); }
  const list = document.createElement("ol");
  list.className = "ed-list";
  const drop = document.createElement("div");
  drop.className = "ed-drop";
  drop.hidden = true;
  list.append(drop);
  panel.append(head, help, list);
  document.body.append(panel, bar, notesBox);
  // 欄の高さを引っぱって変えたときも、スライドをその上に収め直す
  new ResizeObserver(() => onLayout?.()).observe(notesBox);


  /** 一覧の小さな絵：スライドの写しを 1/10 にして、最後の姿（文字・図）で止めて見せる。3D と動画は描かず、動画は止めた絵にする。 */
  function thumbOf(s) {
    const c = s.cloneNode(true);
    c.classList.add("active");
    c.querySelectorAll("[data-step]").forEach((e) => e.classList.add("on"));
    // 工程ごとに入れ替わる見出し（同じ場所に重ねてある）は、最初の 1 つだけ残す
    c.querySelectorAll(".rise[data-ch]").forEach((e, k) => { if (k) e.remove(); else e.classList.add("on"); });
    c.querySelectorAll("[data-eid]").forEach((e) => e.removeAttribute("data-eid"));
    c.querySelectorAll("[contenteditable]").forEach((e) => e.removeAttribute("contenteditable"));
    c.querySelectorAll("[id]").forEach((e) => e.removeAttribute("id"));
    c.querySelectorAll(".folio, aside.notes, script").forEach((e) => e.remove());
    c.querySelectorAll("video").forEach((v) => {
      const img = document.createElement("img");
      if (v.poster) img.src = v.poster;
      img.className = v.className; img.alt = "";
      v.replaceWith(img);
    });
    c.querySelectorAll("img").forEach((i) => { i.loading = "lazy"; i.decoding = "async"; });
    c.removeAttribute("data-sid");
    const mini = document.createElement("div");
    mini.className = "ed-mini still";
    mini.setAttribute("aria-hidden", "true");
    mini.append(c);
    return mini;
  }
  function headOf(s) {
    const h = s.dataset.title || s.querySelector("h1, h2, .say, .brand")?.textContent || "";
    return h.replace(/\s+/g, " ").trim().slice(0, 40);
  }
  function refreshList() {
    if (!active) return;
    for (const li of [...list.querySelectorAll(".ed-item")]) li.remove();
    slides.forEach((s, i) => {
      const li = document.createElement("li");
      li.className = "ed-item";
      li.draggable = true;
      li.dataset.i = String(i);
      const no = document.createElement("span");
      no.className = "ed-no";
      no.textContent = String(i + 1);
      const go = document.createElement("button");
      go.type = "button";
      go.className = "ed-thumb";
      go.setAttribute("aria-label", `${i + 1} 枚目 ${headOf(s)}`);
      go.append(thumbOf(s));
      go.addEventListener("click", () => onGo?.(i));
      const acts = document.createElement("span");
      acts.className = "ed-acts";
      const bc = button("複製", (e) => { e.stopPropagation(); run({ t: "c", i }, `${i + 1} 枚目を複製しました`); });
      const bd = button("削除", (e) => { e.stopPropagation(); removeAt(i); }, "del");
      acts.append(bc, bd);
      li.append(no, go, acts);
      list.insertBefore(li, drop);
    });
    count.textContent = `${slides.length} 枚`;
    mark();
  }
  function removeAt(i) {
    if (slides.length <= 1) { note("最後の 1 枚は消せません"); return; }
    run({ t: "d", i }, `${i + 1} 枚目を削除しました。Ctrl+Z で戻せます`);
  }
  function mark() {
    list.querySelectorAll(".ed-item").forEach((li) => li.classList.toggle("cur", Number(li.dataset.i) === current));
    const cur = list.querySelector(".ed-item.cur");
    if (cur) {
      const r = cur.getBoundingClientRect(), pr = list.getBoundingClientRect();
      if (r.top < pr.top || r.bottom > pr.bottom) cur.scrollIntoView({ block: "nearest" });
    }
  }
  // 文字を直したら、そのスライドの小さな絵も少しあとで描き直す
  let redrawT = 0;
  function redrawCurrent() {
    clearTimeout(redrawT);
    redrawT = setTimeout(() => {
      const li = list.querySelector(`.ed-item[data-i="${current}"] .ed-thumb`);
      const s = slides[current];
      if (li && s) li.replaceChildren(thumbOf(s));
    }, 500);
  }

  // ---- ドラッグで並べ替え（間に水色の線を出す） ----
  list.addEventListener("dragstart", (e) => {
    const li = e.target.closest(".ed-item");
    if (!li) return;
    dragFrom = Number(li.dataset.i);
    li.classList.add("drag");
    e.dataTransfer.effectAllowed = "move";
    e.dataTransfer.setData("text/plain", String(dragFrom));
  });
  list.addEventListener("dragover", (e) => {
    if (dragFrom < 0) return;
    e.preventDefault();
    const items = [...list.querySelectorAll(".ed-item")];
    let at = items.length;
    for (const [k, li] of items.entries()) {
      const r = li.getBoundingClientRect();
      if (e.clientY < r.top + r.height / 2) { at = k; break; }
    }
    dropAt = at;
    const ref = items[at] ?? items[items.length - 1];
    const y = at < items.length ? ref.offsetTop - 7 : ref.offsetTop + ref.offsetHeight + 5;
    drop.style.top = `${y}px`;
    drop.hidden = false;
  });
  list.addEventListener("drop", (e) => {
    e.preventDefault();
    if (dragFrom < 0 || dropAt < 0) return;
    const to = dropAt > dragFrom ? dropAt - 1 : dropAt;
    const from = dragFrom;
    endDrag();
    if (to !== from) run({ t: "m", f: from, to }, `${from + 1} 枚目を ${to + 1} 枚目へ移しました`);
  });
  list.addEventListener("dragend", endDrag);
  function endDrag() {
    dragFrom = -1; dropAt = -1; drop.hidden = true;
    list.querySelectorAll(".ed-item.drag").forEach((li) => li.classList.remove("drag"));
  }

  // ---- キー：一覧の中では ↑↓ で移り、Alt+↑↓ で動かす。Delete で削除、Ctrl+D で複製。編集中はどこでも Ctrl+Z で戻す ----
  document.addEventListener("keydown", (e) => {
    if (!active) return;
    const typing = e.target.isContentEditable || e.target.tagName === "TEXTAREA";
    const mod = e.ctrlKey || e.metaKey;
    if (mod && !e.shiftKey && (e.key === "z" || e.key === "Z") && !typing) { e.preventDefault(); e.stopPropagation(); undoLast(); return; }
    if (!panel.contains(e.target)) return;
    const i = current;
    let done = true;
    if (e.altKey && e.key === "ArrowUp") { if (i > 0) run({ t: "m", f: i, to: i - 1 }, `${i + 1} 枚目を 1 つ上へ移しました`); }
    else if (e.altKey && e.key === "ArrowDown") { if (i < slides.length - 1) run({ t: "m", f: i, to: i + 1 }, `${i + 1} 枚目を 1 つ下へ移しました`); }
    else if (e.key === "ArrowUp") onGo?.(Math.max(0, i - 1));
    else if (e.key === "ArrowDown") onGo?.(Math.min(slides.length - 1, i + 1));
    else if (e.key === "Delete" || e.key === "Backspace") removeAt(i);
    else if (mod && (e.key === "d" || e.key === "D")) run({ t: "c", i }, `${i + 1} 枚目を複製しました`);
    else done = false;
    if (done) {
      e.preventDefault(); e.stopPropagation();
      requestAnimationFrame(() => list.querySelector(".ed-item.cur .ed-thumb")?.focus({ preventScroll: true }));
    }
  }, true);

  function toggle(on = !active) {
    active = on;
    document.body.classList.toggle("editing", on);
    bar.hidden = !on;
    panel.hidden = !on;
    if (!on) notesBox.hidden = true;
    if (on) refreshList();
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
    redrawCurrent();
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

  // ---- 保存：元の HTML を今の並びに組み直し、直した所を差し替えて、index.html に書く ----
  function buildDoc() {
    const doc = pristine.cloneNode(true);
    const st = doc.querySelector("#stage");
    const gl = st.querySelector("#gl");
    while (gl.nextSibling) gl.nextSibling.remove();
    for (const s of slides) {
      const src = pmap.get(s.dataset.sid);
      if (!src) continue;
      st.append(document.createTextNode("\n\n  "));
      const c = pnote.get(s.dataset.sid);
      if (c) { st.append(document.createComment(c)); st.append(document.createTextNode("\n  ")); }
      st.append(src.cloneNode(true));
    }
    st.append(document.createTextNode("\n"));
    for (const [eid, html] of Object.entries(edits)) {
      const el = doc.querySelector(`[data-eid="${eid}"]`);
      if (!el) continue;
      el.innerHTML = html;
      const live = stageEl.querySelector(`[data-eid="${eid}"]`);
      if (live?.dataset.count != null) el.dataset.count = live.dataset.count;
    }
    return doc;
  }
  async function save() {
    const full = buildDoc();
    const out = full.cloneNode(true);
    for (const el of out.querySelectorAll("[data-eid]")) el.removeAttribute("data-eid");
    for (const el of out.querySelectorAll("[data-sid]")) el.removeAttribute("data-sid");
    for (const el of out.querySelectorAll("[contenteditable]")) el.removeAttribute("contenteditable");
    const html = "<!doctype html>\n" + out.outerHTML + "\n";
    if (window.__deckSaveProbe) { window.__deckSaveProbe(html); saved(full); note("確かめ用に書き出しました"); return; }   // 自動の確認だけで使う
    try {
      if (window.showSaveFilePicker) {
        fileHandle ??= await window.showSaveFilePicker({ suggestedName: "index.html", types: [{ description: "スライド（HTML）", accept: { "text/html": [".html"] } }] });
        const w = await fileHandle.createWritable();
        await w.write(html);
        await w.close();
        saved(full);
        note("index.html に保存しました");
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
    note("ダウンロードしました。このフォルダの index.html と入れ替えてください");
  }
  // 保存した中身を新しい元にする（続けて直して保存しても、前に保存した所が消えないように）
  function saved(full) {
    pristine = full;
    readPristine();
    clearDraft();
    ops.length = 0; undo.length = 0;
  }

  function revertAll() {
    if (!Object.keys(edits).length && !ops.length) return;
    if (!confirm("直した文字・話す言葉・スライドの並びを、すべて元に戻しますか？")) return;
    clearDraft();
    location.reload();
  }

  let noteT = 0;
  function note(text) {
    clearTimeout(noteT);
    state.textContent = text;
    noteT = setTimeout(status, 4000);
  }
  function status() {
    const k = Object.keys(edits).length, m = ops.length;
    const parts = [];
    if (k) parts.push(`${k} か所を直しています`);
    if (m) parts.push(`並びを ${m} 回変えています`);
    state.textContent = parts.length ? `${parts.join("、")}（保存すると index.html に入ります）` : "直したい文字をクリックしてください";
    bBack.disabled = !undo.length;
  }
  function store() { try { localStorage.setItem(KEY, JSON.stringify({ e: edits, o: ops })); } catch {} status(); }
  function clearDraft() { try { localStorage.removeItem(KEY); } catch {} for (const k of Object.keys(edits)) delete edits[k]; }
  function button(text, on, cls) { const b = document.createElement("button"); b.type = "button"; b.textContent = text; if (cls) b.className = cls; b.addEventListener("click", on); return b; }

  return {
    get active() { return active; },
    /** 画面の下で話す言葉の欄が使う高さ（スライドはその上に縮めて置く）。 */
    reserve() { return active && !notesBox.hidden ? notesBox.offsetHeight + 32 : 0; },
    /** 左のスライド一覧が使う幅。 */
    reserveLeft() { return active ? PANEL_W : 0; },
    toggle,
    setSlide(i) { current = i; if (!notesBox.hidden) fillNotes(); if (active) mark(); },
    /** 下書きで直した話す言葉（発表者の窓に渡す）。 */
    notesOf(i) { return slides[i]?.querySelector("aside.notes")?.textContent.trim() ?? ""; },
  };
}

function hash(s) { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return (h >>> 0).toString(36); }
function escapeHtml(t) { return t.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;"); }
