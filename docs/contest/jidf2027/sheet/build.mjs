// プロジェクトシート（index.html・sheet.css）を、ヘッドレス Chrome で A4 横 3 ページの PDF にする。
//   node build.mjs [出力先.pdf]
// 書体は fonts/ のファイルを読む（Noto Serif JP・Noto Sans JP・Oxanium。先に python make_fonts.py で用意する）。読み終わってから PDF にする。
import { Browser, sleep } from "file:///C:/Users/swgb1/.claude/skills/design-taste-frontend/scripts/lib/cdp.mjs";
import { writeFileSync } from "node:fs";
import { fileURLToPath, pathToFileURL } from "node:url";
import { dirname, join, resolve } from "node:path";

const DIR = dirname(fileURLToPath(import.meta.url));
const OUT = resolve(process.argv[2] ?? join(DIR, "..", "IMPOSSIBLE_LAB_project_sheet_new.pdf"));
const b = await Browser.launch({ width: 1123, height: 794 });
const p = await b.newPage({ width: 1123, height: 794, dsf: 1 });
try {
  await p.goto(pathToFileURL(join(DIR, "index.html")).href, { settleMs: 800 });
  await p.eval("document.fonts.ready.then(() => true)");
  await sleep(1200);
  const fonts = await p.eval(`[...document.fonts].filter((f) => f.status === "loaded").map((f) => f.family + " " + f.weight).filter((v, i, a) => a.indexOf(v) === i)`);
  for (const need of ["Noto Serif JP 500", "Noto Serif JP 700", "Noto Sans JP 400", "Noto Sans JP 500", "Oxanium 600"]) {
    if (!fonts.some((f) => f.replace(/"/g, "") === need)) throw new Error("書体が読めていません：" + need + "（読めたもの：" + fonts.join(", ") + "）");
  }
  const broken = await p.eval(`[...document.images].filter((i) => !i.complete || !i.naturalWidth).map((i) => i.getAttribute("src"))`);
  if (broken.length) throw new Error("画像が読めていません：" + broken.join(", "));
  // ページからはみ出した文字や図が無いか（あれば PDF に出ないので、ここで止める）
  const over = await p.eval(`(() => { const out = []; for (const pg of document.querySelectorAll(".page")) { const r = pg.getBoundingClientRect(); for (const e of pg.querySelectorAll("*")) { const b = e.getBoundingClientRect(); if (!b.width || !b.height) continue; if (b.right > r.right + 0.5 || b.bottom > r.bottom + 0.5 || b.left < r.left - 0.5 || b.top < r.top - 0.5) out.push(e.tagName + "." + e.className + " " + (e.textContent || "").slice(0, 16)); } } return out; })()`);
  if (over.length) throw new Error("ページからはみ出しています：" + over.join(" / "));
  const { data } = await p.send("Page.printToPDF", { printBackground: true, preferCSSPageSize: true, marginTop: 0, marginBottom: 0, marginLeft: 0, marginRight: 0 }, 120000);
  writeFileSync(OUT, Buffer.from(data, "base64"));
  console.log("書き出しました：" + OUT);
} finally {
  await b.close();
}
