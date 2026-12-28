// 時刻表を out/timeline.json に書き出す（点検用）。 node_modules/.bin/esbuild tools/dump_timeline.mts --bundle --platform=node --format=esm --outfile=out/dump.mjs && node out/dump.mjs
import { writeFileSync, mkdirSync } from "node:fs";
import { pieces, timed, TOTAL_SECONDS } from "../src/timeline";
mkdirSync("out", { recursive: true });
writeFileSync("out/timeline.json", JSON.stringify({ pieces, timed, total: TOTAL_SECONDS }, null, 1));
for (const p of pieces) console.log(p.kind.padEnd(6), (p.key ?? "").padEnd(8), p.start.toFixed(2), p.dur.toFixed(2), p.from?.toFixed(2) ?? "");
console.log("total", TOTAL_SECONDS.toFixed(1));
