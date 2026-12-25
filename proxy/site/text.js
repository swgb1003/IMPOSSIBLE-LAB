// サイトの画面で共通に使う小さな道具：要素の作成・日付・日本語の折り返し。
// 文字はすべて textContent で入れる（公開データをそのまま HTML にしない）。

export const $ = (s) => document.querySelector(`[data-slot="${s}"]`);
export const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };

export function date(iso) {
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? "" : `${d.getFullYear()}年${d.getMonth() + 1}月${d.getDate()}日`;
}

// ---------------- 実験の結果 ----------------
// サイトに出す実験は REALITY（部品の重さと電力を入れた計算）だけ。
// ライブラリーは DREAM の記録を除いて返すが、見本のファイル（sample/）には前の版の DREAM の記録が残っているので、ここでも除く。
export const isShownRun = (e) => (e?.mode ?? "reality") === "reality";
/** ページに出す写真：発明台の写真と、REALITY の実験がある版の写真だけ。前の版の説明に残る「REALITY で」は外す。 */
export function shownImages(images, experiments) {
  const revs = new Set(experiments.map((e) => e.revision));
  return (images ?? []).filter((m) => m.kind === "stage" || revs.has(m.revision))
    .map((m) => ({ ...m, caption: (m.caption ?? "").replace(/ ?(?:REALITY|DREAM) ?で/g, "") }));
}
/** 一覧の結果の欄（サーバーの要約）。REALITY の要約でなければ null。 */
export const shownResult = (x) => (x?.result && isShownRun(x.result) ? x.result : null);
/** 数値の近くに1つだけ置く注記。 */
export const VALUE_NOTE = "簡易モデルの参考値";
export const NO_RESULT = "未実験";
/** 実験の題名から、うしろに付けた主な条件を外す（持ち上げて置く・積荷 → 持ち上げて置く。前の版のアプリは（積荷）と書いた）。 */
export const sceneOf = (title) => title.replace(/（[^）]*）/g, "").replace(/・.*$/, "");
/** 実験の短い呼び名：「実験」で終える（持ち上げて置く → 持ち上げて置く実験）。 */
export function runName(title) {
  const n = sceneOf(title);
  return /実験(場)?$/.test(n) ? n : `${n}実験`;
}

// 数値と単位のあいだは折り返さない（間を折り返さない空白にする）
const UNIT = /(\d) (?=(%|m\/s|mm\/h|mm\b|cm\b|m\b|kg\b|Wh\b|W\b|N\b|G\b|dB\b|lx\b|°|分|秒|時間|日|点|回|件|人|円|粒|通|字|版目))/g;
// 英数字のあとの助詞（Rev.3 の・Quest に）も、行の頭に来ないように折り返さない空白にする
const LATIN_PARTICLE = /([A-Za-z0-9.%°）)]) (?=[のをにがはでとへもや])/g;
// 日本語の語とそのあとの数（風向 90°・約 1258 G・調整用 3 件）、不等号と矢印の前後（≤ 0.012 m）も離さない
const WORD_NUMBER = /([ぁ-ゟァ-ヺー一-鿿]) (?=\d)/g, SIGN_SPACE = / ?([≥≤→]) /g;
export const tie = (t) => t.replace(UNIT, "$1 ").replace(LATIN_PARTICLE, "$1 ").replace(WORD_NUMBER, "$1 ").replace(SIGN_SPACE, " $1 ");

// 日本語を文節に近いまとまりに分け、その切れ目にだけ折り返し位置（<wbr>）を入れる。
// 文字（U+200B など）は足さないので、コピーと検索に余計な字が混ざらない。
// ひらがなだけの語（助詞・活用の語尾）と句読点は前の語に付け、開きかっこは次の語に付ける。
const seg = "Segmenter" in Intl ? new Intl.Segmenter("ja", { granularity: "word" }) : null;
const ATTACH = /^[ぁ-ゟー、。，．）」』！？：・]+$/;
export function phrases(text) {
  if (!seg) return [text];
  const out = [];
  for (const { segment } of seg.segment(text)) {
    const prev = out[out.length - 1];
    // 日付と数（2026年11月25日・0 件）は切らない：数字のあとの単位の字と、年・月のあとの数字は前に付ける
    const unitAfterNumber = /\d$/.test(prev ?? "") && /^[年月日時分秒件人回点個]/.test(segment);
    // 漢字1字の接尾の語（〇〇中・〇〇化・表示名など）は前の語に付ける
    const numberAfterDate = (/[年月]$/.test(prev ?? "") && /^\d/.test(segment)) || /^[中化的性品者員家用式型製場率量度部台案表面所費代名材]$/.test(segment);
    // 複合動詞（持ち＋上げる、話し＋合う）は1つにする：漢字＋い段・え段の送りがなのすぐ後に、漢字で始まる語が続くとき
    const compoundVerb = /^[一-鿿]{1,2}[いきしちひみりぎじびえけせねめれげべ]$/.test(prev ?? "") && /^[一-鿿]/.test(segment);
    // 接頭の漢字1字（再設定・未確認・全員）と「もう」（もう一度・もう片端）は次の語に付ける
    const prefixKanji = /^(?:[再未非不無全各新旧超準副最]|もう)$/.test(prev ?? "") && /^[一-鿿]/.test(segment);
    // 助詞で終わったあとの3字以上のひらがなの語（しっかり・ください・つかむ）と、読点・句点のあとのひらがなの語は、新しい文節にする
    const afterParticle = (/[はがをにでとへや]$/.test(prev ?? "") && /^[ぁ-ゟ]{3,}$/.test(segment)) || (/[、。]$/.test(prev ?? "") && /^[ぁ-ゟ]/.test(segment)) || (segment === "もう" && /[はがをにでとへや]$/.test(prev ?? ""));
    // 英数字どうし（Rev.1・30.7%・Quest3S）は切らない
    const ascii = /[A-Za-z0-9.%°/]$/.test(prev ?? "") && /^[A-Za-z0-9.%°/]/.test(segment);
    // 漢字の前の助詞（に対する・の割合）は前の語に付ける（行の頭に助詞を置かない）
    // カタカナの語どうし（スマホ＋ガード）は1つにする（中黒「・」の後では切ってよい）
    const katakana = /[ァ-ヺー]$/.test(prev ?? "") && /^[ァ-ヺー]/.test(segment);
    // 漢字1字の語のあとの漢字（見＋守り）と、ひらがな2字までのあとのカタカナ（だん＋ボール）は1つにする
    const shortHead = (/^[一-鿿]$/.test(prev ?? "") && /^[一-鿿]/.test(segment)) || (/^[ぁ-ゟ]{1,2}$/.test(prev ?? "") && /^[ァ-ヺ]/.test(segment)) || (/目の$/.test(prev ?? "") && /^前/.test(segment));
    // 不等号と記号（≥・≤・→）は前後の語から離さない
    const sign = /^[≥≤＝=<>〜~→×)]/.test(segment) || /[≥≤＝=<>〜~→×(]$/.test(prev ?? "");
    const particleKanji = /^[のをにがはでとへも][一-鿿]/.test(segment) && /[一-鿿ァ-ヿ]$/.test(prev ?? "");
    if (prev != null && ((ATTACH.test(segment) && !afterParticle) || unitAfterNumber || numberAfterDate || compoundVerb || prefixKanji || ascii || sign || katakana || shortHead || particleKanji || /[（「『]$/.test(prev) || /^ /.test(segment) || / $/.test(prev))) out[out.length - 1] = prev + segment;
    else out.push(segment);
  }
  return out;
}

/** 折り返しの印を入れ終えた文（同じ文に何度も入れない）。 */
const broken = new WeakSet();

/**
 * root の中の日本語の文を文節ごとの文に分け、そのあいだに <wbr> を置く（CSS の keep-all と合わせて、文節の切れ目だけで折り返す）。
 * 数値の欄 .num・折り返さない欄 .nw・入力の欄は除く。
 */
export function phraseBreaks(root) {
  if (!root) return;
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, {
    acceptNode: (n) => (broken.has(n) || n.parentElement?.closest(".num, .nw, script, style, canvas, textarea, option, title") || !/[぀-ヿ一-鿿]/.test(n.data))
      ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT,
  });
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);
  for (const n of nodes) {
    const parts = phrases(tie(n.data));
    if (parts.length < 2) { n.data = tie(n.data); broken.add(n); continue; }
    const frag = document.createDocumentFragment();
    parts.forEach((p, i) => {
      if (i) frag.append(document.createElement("wbr"));
      const t = document.createTextNode(p);
      broken.add(t);
      frag.append(t);
    });
    n.replaceWith(frag);
  }
}
