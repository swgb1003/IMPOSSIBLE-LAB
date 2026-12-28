// 3 ページ目の絵（p3_people）を、発表スライドの 13 枚目（いろいろな人が発明に加わる場面）から撮る。文字は消して、人の並ぶ範囲を切り出す。
//   node people.mjs <出力.png> [時刻（秒）]
import { Browser, sleep } from "file:///C:/Users/swgb1/.claude/skills/design-taste-frontend/scripts/lib/cdp.mjs";
import { fileURLToPath, pathToFileURL } from "node:url";
import { dirname, join } from "node:path";
import { writeFileSync } from "node:fs";
const DECK = join(dirname(fileURLToPath(import.meta.url)), "..", "..", "..", "..", "presentation", "web", "index.html");
const [out, t = "8"] = process.argv.slice(2);
const b = await Browser.launch({ width: 1920, height: 1080 });
const p = await b.newPage({ width: 1920, height: 1080, dsf: 2 });
try {
  await p.goto(`${pathToFileURL(DECK).href}?p=13&s=1&t=${t}&still`, { settleMs: 5000 });
  await p.eval(`document.querySelectorAll(".slide.active > *").forEach((e) => { e.style.visibility = "hidden"; });1`);
  await sleep(2500);
  const { data } = await p.send("Page.captureScreenshot", { format: "png", clip: { x: 291, y: 308, width: 1333, height: 771, scale: 1 } }, 60000);
  writeFileSync(out, Buffer.from(data, "base64"));
} finally { await b.close(); }
