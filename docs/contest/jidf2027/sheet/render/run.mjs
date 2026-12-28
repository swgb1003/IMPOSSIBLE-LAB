// 「その他の発明品」の切り抜き画像を作る：GLB → 透明の PNG（影つき）。切り取りは ../make_inv.py。
//   node run.mjs '[{"glb":"…","out":"….png","opts":{…}}]'
import { Browser } from "file:///C:/Users/swgb1/.claude/skills/design-taste-frontend/scripts/lib/cdp.mjs";
import { readFileSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import { fileURLToPath, pathToFileURL } from "node:url";
import { dirname, join } from "node:path";
const DIR = dirname(fileURLToPath(import.meta.url));
const DECK = join(DIR, "..", "..", "..", "..", "presentation", "web");            // three.js と esbuild はスライドの物を使う
const esbuild = createRequire(pathToFileURL(join(DECK, "package.json")))("esbuild");
const js = (await esbuild.build({ entryPoints: [join(DIR, "entry.js")], bundle: true, format: "iife", write: false, nodePaths: [join(DECK, "node_modules")], logLevel: "warning" })).outputFiles[0].text;
const b = await Browser.launch({ width: 800, height: 600 });
const p = await b.newPage({ width: 800, height: 600, dsf: 1 });
try {
  await p.goto("about:blank", { settleMs: 200 });
  await p.eval(js + ";true");
  for (const j of JSON.parse(process.argv[2])) {
    const b64 = readFileSync(j.glb).toString("base64");
    const r = await p.eval(`renderGLB(${JSON.stringify(b64)}, ${JSON.stringify(j.opts ?? {})}).then((r) => r, (e) => ({ err: String(e && e.stack || e) }))`, 120000);
    if (r.err) throw new Error(j.out + " " + r.err);
    writeFileSync(j.out, Buffer.from(r.url.split(",")[1], "base64"));
    console.log(j.out, r.size.map((v) => v.toFixed(2)).join("x"));
  }
} finally { await b.close(); }
