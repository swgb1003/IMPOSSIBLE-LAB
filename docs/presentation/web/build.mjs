// 発表スライドを1つの JS と CSS にまとめる（file:// で開けるように、three.js も 3D の模型もこの中に入れる）。
// 使い方：npm run build（書き直すたびに作り直すなら npm run watch）
import * as esbuild from "esbuild";
import { readFileSync, readdirSync, writeFileSync, mkdirSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
mkdirSync(path.join(here, "dist"), { recursive: true });

// 模型（GLB）は文字にして window.ILAB_GLBS に入れる（stage3d.js の loadModel が読む）
const models = {};
for (const f of readdirSync(path.join(here, "media", "models"))) {
  if (f.endsWith(".glb")) models[f.replace(/\.glb$/, "")] = readFileSync(path.join(here, "media", "models", f)).toString("base64");
}
writeFileSync(path.join(here, "dist", "models.js"), `window.ILAB_GLBS=${JSON.stringify(models)};\n`);

const options = {
  entryPoints: [path.join(here, "src", "main.js")],
  bundle: true,
  format: "iife",
  outfile: path.join(here, "dist", "deck.js"),
  loader: { ".woff2": "file", ".woff": "file", ".svg": "text" },
  assetNames: "fonts/[name]-[hash]",
  minify: true,
  sourcemap: false,
  target: ["chrome120", "edge120", "safari17"],
  logLevel: "info",
};
// 中身が変わったファイルだけを書く（ブラウザでスライドを開いたままだと、読み込み中の字形のファイルは上書きできないため）
async function buildOnce() {
  const r = await esbuild.build({ ...options, write: false });
  let wrote = 0;
  for (const f of r.outputFiles) {
    let same = false;
    try { same = Buffer.compare(readFileSync(f.path), Buffer.from(f.contents)) === 0; } catch {}
    if (same) continue;
    mkdirSync(path.dirname(f.path), { recursive: true });
    writeFileSync(f.path, f.contents);
    wrote++;
  }
  console.log(`built: ${wrote} file(s) changed / ${r.outputFiles.length}`);
}
if (process.argv.includes("--watch")) {
  const ctx = await esbuild.context({ ...options, write: false, plugins: [{ name: "write-changed", setup(b) { b.onEnd(() => buildOnce()); } }] });
  await ctx.watch();
} else {
  await buildOnce();
}
