// 一度だけ組み立てて、たくさんのコマを書き出す（remotion still を何度も呼ぶより速い）
// 使い方: node tools/stills.mjs <出力フォルダ> Comp:frame[,frame...] [Comp:frame ...] [--scale=0.5] [--bundle=<既存の組み立て>]
import path from "node:path";
import fs from "node:fs";
import { bundle } from "@remotion/bundler";
import { getCompositions, renderStill } from "@remotion/renderer";

const args = process.argv.slice(2);
const opt = Object.fromEntries(args.filter((a) => a.startsWith("--")).map((a) => a.slice(2).split("=")));
const [outDir, ...jobs] = args.filter((a) => !a.startsWith("--"));
const scale = Number(opt.scale ?? 1);
fs.mkdirSync(outDir, { recursive: true });

const t0 = Date.now();
const serveUrl = opt.bundle ?? (await bundle({ entryPoint: path.resolve("src/index.ts"), outDir: path.resolve("out/bundle") }));
console.log(`bundle ${((Date.now() - t0) / 1000).toFixed(1)}s ${serveUrl}`);
const comps = await getCompositions(serveUrl);
for (const job of jobs) {
  const [id, frames] = job.split(":");
  const composition = comps.find((c) => c.id === id);
  if (!composition) throw new Error(`no composition ${id}`);
  for (const fr of frames.split(",").map(Number)) {
    const t = Date.now();
    const output = path.join(outDir, `${id}_${String(fr).padStart(3, "0")}.png`);
    await renderStill({ serveUrl, composition, frame: fr, output, scale, overwrite: true });
    console.log(`${id} ${fr} ${((Date.now() - t) / 1000).toFixed(1)}s`);
  }
}
