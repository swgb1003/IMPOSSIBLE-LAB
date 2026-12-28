// JIDF学生文化デザイン賞2027 プロジェクトシート（A4横・3枚）
// 使い方：NODE_PATH=<pptxgenjs のある node_modules> node build_project_sheet.js [出力先.pptx]
// 画像は images/（最新の録画 lab.mp4・lib.mp4 と発表資料の場面から切り出したもの。2枚目の画像は見せたい所に寄せて切り抜き、暗い所を少し明るくしてある）
// 改行は語の途中で折り返さないよう、すべて手で決めている（\n の位置）
const path = require("path");
const pptxgen = require("pptxgenjs");
const { applyTheme } = require("C:/Users/swgb1/.claude/skills/synced/58e40682-bfb1-4810-82e6-80ba910860fc_f8baa330-debc-49ca-b355-65c307d64ca1/pptx/scripts/apply_theme.js");

const DIR = __dirname;
const IMG = (n, ext = "jpg") => path.join(DIR, "images", `${n}.${ext}`);
const OUT = process.argv[2] || path.join(DIR, "IMPOSSIBLE_LAB_project_sheet.pptx");

// 発表資料（docs/presentation/web/src/deck.css）と同じ色：黒い舞台、発明台の橙、測った値だけ水色
const THEME = {
  name: "IMPOSSIBLE LAB",
  headFontFace: "Noto Sans JP",
  bodyFontFace: "Noto Sans JP",
  colors: {
    dk1: "000000", lt1: "F5F5F7", dk2: "0D0F11", lt2: "A8ACB1",
    accent1: "FF6A26", accent2: "2FE3E6", accent3: "5B6066", accent4: "CDD0D4",
    accent5: "1C1F23", accent6: "FFFFFF", hlink: "2FE3E6", folHlink: "A8ACB1",
  },
};
const HEX = THEME.colors;
const LANG = "ja-JP";

const W = 11.69, H = 8.27, X0 = 0.6, X1 = 11.1, CW = X1 - X0;

// 文字を ja-JP にすると、PowerPoint はテーマの日本語用の書体（既定は游ゴシック）を使う。
// テーマの ea と Jpan の書体も Noto Sans JP にそろえる。
async function setJapaneseFont(file, face) {
  const fs = require("fs");
  const JSZip = require("jszip");
  const zip = await JSZip.loadAsync(fs.readFileSync(file));
  const name = "ppt/theme/theme1.xml";
  let xml = await zip.file(name).async("string");
  xml = xml.replace(/<a:ea typeface="[^"]*"\/>/g, `<a:ea typeface="${face}"/>`)
           .replace(/<a:font script="Jpan" typeface="[^"]*"\/>/g, `<a:font script="Jpan" typeface="${face}"/>`);
  zip.file(name, xml);
  // フォルダの項目を作らずに書き直す（フォルダの項目があるとクラウドで開けないことがある）
  const out = new JSZip();
  for (const k of Object.keys(zip.files)) {
    if (zip.files[k].dir) continue;
    out.file(k, await zip.files[k].async("nodebuffer"), { createFolders: false });
  }
  fs.writeFileSync(file, await out.generateAsync({ type: "nodebuffer", compression: "DEFLATE" }));
}

(async () => {
  const pres = new pptxgen();
  pres.defineLayout({ name: "A4L", width: W, height: H });
  pres.layout = "A4L";
  pres.theme = { headFontFace: THEME.headFontFace, bodyFontFace: THEME.bodyFontFace };
  pres.title = "IMPOSSIBLE LAB / IMPOSSIBLE LIBRARY プロジェクトシート";
  pres.subject = "JIDF学生文化デザイン賞2027";
  const C = pres.SchemeColor;

  // ページ下の名前（発表資料の表紙と同じ印：橙の輪に水色のひし形）
  const brand = [
    { image: { x: X0, y: 7.85, w: 0.15, h: 0.15, path: IMG("mark", "png"), altText: "IMPOSSIBLE LAB の印" } },
    { text: { text: "IMPOSSIBLE LAB ／ IMPOSSIBLE LIBRARY", options: { x: X0 + 0.24, y: 7.825, w: 5, h: 0.2, fontSize: 8, color: C.background2, margin: 0, valign: "middle", lang: LANG } } },
  ];
  const pageNo = { x: X1 - 0.6, y: 7.825, w: 0.6, h: 0.2, fontSize: 8, color: HEX.accent3, align: "right" };

  pres.defineSlideMaster({
    title: "COVER",
    background: { color: HEX.dk1 },
    objects: [
      ...brand,
      { placeholder: { options: { name: "title", type: "title", x: X0, y: 0.6, w: 6.0, h: 1.2, fontSize: 34, bold: true, color: C.background1, margin: 0, valign: "top", align: "left", lineSpacingMultiple: 1.1, lang: LANG }, text: "" } },
    ],
    slideNumber: pageNo,
  });
  pres.defineSlideMaster({
    title: "SHEET",
    background: { color: HEX.dk1 },
    objects: [
      ...brand,
      { placeholder: { options: { name: "title", type: "title", x: X0, y: 0.6, w: CW, h: 0.45, fontSize: 22, bold: true, color: C.background1, margin: 0, valign: "middle", align: "left", lang: LANG }, text: "" } },
    ],
    slideNumber: pageNo,
  });

  const T = (slide, name, text, opts) =>
    slide.addText(text, Object.assign({ objectName: name, isTextBox: true, margin: 0, valign: "top", color: C.accent4, fontSize: 10.5, lineSpacingMultiple: 1.35, lang: LANG }, opts));
  const label = (slide, name, main, sub, x, y, w) =>
    T(slide, name, [
      { text: main, options: { fontSize: 12, bold: true, color: C.background1 } },
      { text: "　" + sub, options: { fontSize: 9, color: C.background2 } },
    ], { x, y, w, h: 0.26, valign: "bottom", lineSpacingMultiple: 1 });

  // ================= 1枚目：なぜ作ったか =================
  pres.addSection({ title: "きっかけと2つのサービス" });
  let s = pres.addSlide({ masterName: "COVER", sectionTitle: "きっかけと2つのサービス" });
  s.addText("誰もが発明に\n携われる未来へ", { placeholder: "title" });

  // 1行ずつ段落にし、段落の終わりの行だけ後ろを空ける
  const story = [
    ["雨をしのぐ道具は、数百年前から傘のままだ。頭の上に浮かんで", 0],
    ["歩くとついてくる傘があれば、両手がふさがっていても濡れない。", 0],
    ["でも私には、回路を組むことも設計することもできない。", 0],
    ["アイデアはあるのに、形にする手段がない。", 8],
    ["思いついても作れないアイデアを持つ人は、ほかにもたくさんいると思う。", 0],
    ["そこで、技術がなくても発明に携われる仕組みとして2つのサービスを作った。", 0],
  ];
  T(s, "story", story.map(([t, after], i) => ({ text: t, options: { breakLine: i < story.length - 1, paraSpaceAfter: after } })),
    { x: X0, y: 2.2, w: 5.9, h: 1.6, fontSize: 11, color: C.background1, lineSpacingMultiple: 1.55 });

  const service = (name, lead, body, y, h) => {
    T(s, "svc-" + name, name, { x: X0, y, w: 5.9, h: 0.32, fontSize: 15, bold: true, color: C.background1, valign: "middle", lineSpacingMultiple: 1 });
    T(s, "svc-body-" + name, [
      { text: lead, options: { bold: true, color: C.background1 } },
      { text: body },
    ], { x: X0, y: y + 0.4, w: 5.9, h, fontSize: 10.5, lineSpacingMultiple: 1.5 });
  };
  service("IMPOSSIBLE LAB", "VRの実験室で、アイデアをAIと形にする。",
    "作りたいものを話しかけると、\nAIが用意された部品と機能を組み合わせて設計し、発明台の上に試作品が\n組み上がる。重さや電力も計算に入れた仮想の実験場で、\n本当に使えるかを数字で確かめながら直していく。",
    4.4, 0.95);
  service("IMPOSSIBLE LIBRARY", "発明を開発者に公開し、製品化の窓口になる。",
    "LABで確かめた発明を、\n3Dの模型・部品表・実験の結果と一緒にWebサイトで公開する。\n開発者が採用すると、発案者とのやりとりが始まる。",
    6.12, 0.75);

  const ideaH = 7.3, ideaW = ideaH * (1100 / 1810), ideaX = X1 + 0.12 - ideaW;
  s.addImage({ path: IMG("p1_idea"), x: ideaX, y: 0.45, w: ideaW, h: ideaH, altText: "雨の中、頭の上に浮かぶ雨よけの下に立つ人" });
  T(s, "idea-cap", "思いついた発明：頭の上に浮かんで、歩くとついてくる傘", { x: ideaX + 0.45, y: 7.42, w: ideaW - 0.45, h: 0.22, fontSize: 9, color: C.background2, lineSpacingMultiple: 1 });

  // ================= 2枚目：実際に動くもの =================
  pres.addSection({ title: "体験の流れ" });
  s = pres.addSlide({ masterName: "SHEET", sectionTitle: "体験の流れ" });
  s.addText("言葉で頼むだけで、試作から公開まで", { placeholder: "title" });

  label(s, "lab-label", "IMPOSSIBLE LAB", "アプリの画面（PCで録画）", X0, 1.2, 6);
  T(s, "lab-facts", "Meta Quest 3S の実機で動作　部品 90 種類・機能 40", { x: X1 - 5, y: 1.2, w: 5, h: 0.26, fontSize: 9, color: C.background2, align: "right", valign: "bottom", lineSpacingMultiple: 1 });

  // 4列の格子。LAB は2段（画像 16:9）、LIBRARY は1段（画像 2.2:1）。列は上下でそろえる
  const gx = 0.15, cw = (CW - gx * 3) / 4, colX = (i) => X0 + i * (cw + gx);
  const caption = (name, verb, desc, x, y) => T(s, name, [
    { text: verb, options: { fontSize: 10, bold: true, color: C.background1, breakLine: true, paraSpaceAfter: 1 } },
    { text: desc, options: { fontSize: 9 } },
  ], { x, y, w: cw + 0.05, h: 0.4, lineSpacingMultiple: 1.25 });

  // 直したあとの結果は「直す」の次の枠に置く（試す→直す→結果→公開の順に読める）
  const result = (x, y) => {
    T(s, "rate-label", "雨を防いだ割合", { x, y, w: cw, h: 0.2, fontSize: 9, color: C.background2, lineSpacingMultiple: 1 });
    T(s, "rate", [
      { text: "55.4", options: { fontSize: 18, color: C.background2 } },
      { text: "%", options: { fontSize: 10, color: C.background2 } },
      { text: " → ", options: { fontSize: 14, color: C.background2 } },
      { text: "90.6", options: { fontSize: 36, bold: true, color: C.accent2 } },
      { text: "%", options: { fontSize: 16, bold: true, color: C.accent2 } },
    ], { x, y: y + 0.17, w: cw + 0.1, h: 0.6, valign: "bottom", lineSpacingMultiple: 1 });
    T(s, "rate-text", "1回目の試作は目安の80%に届かなかった。\n風上に寄せるようAIに頼んで直し、\n同じ条件で試すと90.6%まで上がった。",
      { x, y: y + 0.86, w: cw + 0.1, h: 0.55, fontSize: 9, lineSpacingMultiple: 1.35 });
    T(s, "rate-cond", "雨と風の実験場\n雨量 20 mm/h・風速 3.0 m/s・20 秒",
      { x, y: y + 1.47, w: cw + 0.1, h: 0.34, fontSize: 8, color: C.background2, lineSpacingMultiple: 1.3 });
  };

  const steps = [
    ["lab1_ask", "頼む", "作りたいものを声か文字でAIに伝える"],
    ["lab2_build", "組み立てる", "AIの設計を承認すると発明台で組み上がる"],
    ["lab3_edit", "編集する", "部品ごとに形・素材・品番を変える"],
    ["lab4_trial", "試用する", "頭の上に浮かぶ様子を見上げて確かめる"],
    ["lab5_test", "試す", "雨と風の実験場で雨を防げるか測る"],
    ["lab6_fix", "直す", "結果を見てAIに改良を頼み、また試す"],
    null,
    ["lab7_pub", "公開する", "公開する内容と製品化の希望を選ぶ"],
  ];
  const labH = cw * 9 / 16, rowY = [1.56, 3.6];
  steps.forEach((st, i) => {
    const x = colX(i % 4), y = rowY[Math.floor(i / 4)];
    if (!st) return result(x, y);
    const [img, verb, desc] = st;
    s.addImage({ path: IMG(img), x, y, w: cw, h: labH, altText: verb + "の画面" });
    caption(`step-${i + 1}`, verb, desc, x, y + labH + 0.06);
  });

  label(s, "lib-label", "IMPOSSIBLE LIBRARY", "Webサイトの画面", X0, 5.7, 6);
  const libs = [
    ["lib1_find", "見つける", "公開された発明が新着に並ぶ"],
    ["lib2_check", "確かめる", "開発者は依頼文や実験の条件も読める"],
    ["lib3_price", "価格を調べる", "部品の今の価格をYahoo!ショッピングで見る"],
    ["lib4_adopt", "採用する", "発案者とのやりとりが始まる"],
  ];
  const libH = cw / 2.2, libY = 6.06;
  libs.forEach(([img, verb, desc], i) => {
    const x = colX(i);
    s.addImage({ path: IMG(img), x, y: libY, w: cw, h: libH, altText: verb + "の画面" });
    caption(`lib-${i + 1}`, verb, desc, x, libY + libH + 0.06);
  });

  // ================= 3枚目：社会の中でどう続けるか =================
  pres.addSection({ title: "社会にとっての意味と続け方" });
  s = pres.addSlide({ masterName: "SHEET", sectionTitle: "社会にとっての意味と続け方" });
  s.addText("技術者でない人の発想を、開発の力にする", { placeholder: "title" });

  const lw3 = 3.6;
  T(s, "stat-pre", "2040年、理系人材が", { x: X0, y: 1.3, w: lw3, h: 0.28, fontSize: 12, bold: true, color: C.background1, lineSpacingMultiple: 1 });
  T(s, "stat", [
    { text: "約", options: { fontSize: 16, bold: true } },
    { text: "120", options: { fontSize: 60, bold: true } },
    { text: "万人", options: { fontSize: 20, bold: true } },
  ], { x: X0, y: 1.55, w: lw3, h: 0.95, color: C.accent2, valign: "bottom", lineSpacingMultiple: 1 });  // 発表資料の数字のページと同じ水色
  T(s, "stat-post", "足りなくなる", { x: X0, y: 2.53, w: lw3, h: 0.28, fontSize: 12, bold: true, color: C.background1, lineSpacingMultiple: 1 });
  T(s, "stat-src", "出典：経済産業省「2040年の就業構造推計（改訂版）」2026年3月", { x: X0, y: 2.85, w: lw3 + 0.2, h: 0.22, fontSize: 8, color: C.background2, lineSpacingMultiple: 1 });

  const effect = (name, head, body, y) => {
    T(s, name, [
      { text: head, options: { fontSize: 12, bold: true, color: C.background1, breakLine: true, paraSpaceAfter: 4 } },
      { text: body, options: { fontSize: 10 } },
    ], { x: X0, y, w: lw3, h: 0.97, lineSpacingMultiple: 1.3 });
  };
  effect("effect-1", "技術者は開発に専念できる", "試作と実験までは、発案者が自分で進める。\n技術者は確かめ終わった発明を受け取り、\n限られた時間を製品づくりに使える。", 3.23);
  effect("effect-2", "技術者でない人の発想が加わる", "子どもから年配の人まで、いろいろな人の\nアイデアが試作と実験を経て集まれば、\n日本の技術力の底上げにつながる。", 4.35);

  const px = X0 + lw3 + 0.35, pw = X1 - px, ph = pw / 1.73;
  s.addImage({ path: IMG("p3_people"), x: px, y: 1.3, w: pw, h: ph, altText: "机に向かう技術者のまわりで、子どもや年配の人を含む5人がVRで発明している" });

  // 下段左：お金の流れ
  const by = 5.52;
  T(s, "biz-head", "企業がテーマを出し、発案者が発明で応える", { x: X0, y: by, w: 5.6, h: 0.3, fontSize: 12, bold: true, color: C.background1, valign: "middle", lineSpacingMultiple: 1 });
  const flow = [
    ["企業", "テーマを出す。例：傘のメーカーが\n「両手が使えて、雨にぬれない道具がほしい」", 0.46],
    ["発案者", "LABで発明し、実験で確かめてライブラリーに公開する", 0.3],
    ["企業", "設計とほしいの数を受け取り、市場調査の手間を省く。\nテーマの料金と月額の閲覧料を運営に払う", 0.46],
  ];
  let fy = by + 0.42;
  flow.forEach(([who, what, adv], i) => {
    T(s, `flow-who-${i + 1}`, who, { x: X0, y: fy, w: 0.72, h: 0.22, fontSize: 10, bold: true, color: C.background1, lineSpacingMultiple: 1.3 });
    T(s, `flow-what-${i + 1}`, what, { x: X0 + 0.75, y: fy, w: 4.85, h: adv - 0.04, fontSize: 9.5, lineSpacingMultiple: 1.3 });
    fy += adv;
  });
  T(s, "flow-after", "採用された発案者には報酬が入る。製品になって売れたら、\n売上の一部を発案者と運営で分ける。", { x: X0, y: fy + 0.04, w: 5.6, h: 0.36, fontSize: 9.5, lineSpacingMultiple: 1.3 });

  // 下段右：収益の柱を増やす順番（下から始まり、右へ遅れて始まる帯）
  const rx = 6.55;
  T(s, "road-head", "まずはワークショップで発案者を増やす", { x: rx, y: by, w: X1 - rx, h: 0.3, fontSize: 12, bold: true, color: C.background1, valign: "middle", lineSpacingMultiple: 1 });
  const bands = [
    // [始まる位置(0〜3), 帯の名前, 始まるきっかけ, 種類]
    [3, "成功報酬", "製品が売れたら", "future"],
    [2, "月額の閲覧料", "発明がたまったら", "pillar"],
    [1, "テーマごとの料金", "発案者が増えたら", "pillar"],
    [0, "ワークショップの実施料　学校・科学館・自治体で発案者を集める", "", "entry"],
  ];
  const step = 1.05, bh = 0.34, bgap = 0.08;
  bands.forEach(([k, name, when, kind], i) => {
    const y = by + 0.45 + i * (bh + bgap), x = rx + k * step;
    const fill = kind === "pillar" ? { color: HEX.accent1 } : kind === "entry" ? { color: HEX.accent5 } : { type: "none" };
    const line = kind === "future" ? { color: HEX.accent1, width: 1, dashType: "dash" } : { type: "none" };
    s.addShape(pres.shapes.RECTANGLE, { objectName: `band-${i + 1}`, x, y, w: X1 - x, h: bh, fill, line });
    T(s, `band-name-${i + 1}`, name, { x: x + 0.1, y, w: X1 - x - 0.15, h: bh, fontSize: 9.5, bold: true, color: kind === "pillar" ? C.text1 : C.background1, valign: "middle", lineSpacingMultiple: 1 });
    if (when) T(s, `band-when-${i + 1}`, when, { x: rx, y, w: x - rx - 0.1, h: bh, fontSize: 8.5, color: C.background2, align: "right", valign: "middle", lineSpacingMultiple: 1 });
  });

  await pres.writeFile({ fileName: OUT });
  await applyTheme(OUT, THEME);
  await setJapaneseFont(OUT, THEME.bodyFontFace);
  console.log("wrote", OUT);
})().catch((e) => { console.error(e); process.exit(1); });
