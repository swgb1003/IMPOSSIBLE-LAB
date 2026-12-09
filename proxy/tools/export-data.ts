// サーバーが使う表を、Unity の Assets と ArtSource からサーバー側の proxy/data/ へ書き出す（2026-12-09、SERVICE_READINESS 116）。
// サーバーは proxy/data/ だけを読むので、サーバーだけを別の場所に出せる。元の表を変えたら、これを回して一緒に入れる。
//   npm run export-data           書き出す
//   npm run export-data -- --check  書き出したものが元と同じか確かめる（違えば終了コード 1）
// 書き出すのは中身をそのまま写したもの（元が唯一の出典。ここで手で直さない）。
import { copyFileSync, existsSync, mkdirSync, readFileSync } from "node:fs";
import path from "node:path";

const here = import.meta.dirname;
const ROOT = path.join(here, "..", "..");
export const DATA_DIR = path.join(here, "..", "data");

/** [元（リポジトリの根から）, 書き出し先（proxy/data から）]。resources/ の下はワーカーが Unity の Resources と同じ名前で読む。 */
export const DATA_FILES: [string, string][] = [
  ["Assets/_ImpossibleLab/Data/Catalog/Resources/ImpossibleLabCatalog/part_models.json", "resources/ImpossibleLabCatalog/part_models.json"],
  ["Assets/_ImpossibleLab/Data/Reality/Resources/ImpossibleLabData/reality_model.json", "resources/ImpossibleLabData/reality_model.json"],
  ["ArtSource/data/part_price_queries.json", "part_price_queries.json"],
];

/** 元と書き出したものが違うファイル（書き出し先の名前）。元が無いものは数えない。 */
export function staleFiles(root = ROOT, dataDir = DATA_DIR): string[] {
  return DATA_FILES.filter(([src, dst]) => {
    const s = path.join(root, src), d = path.join(dataDir, dst);
    return existsSync(s) && (!existsSync(d) || !readFileSync(s).equals(readFileSync(d)));
  }).map(([, dst]) => dst);
}

if (import.meta.main) {
  if (process.argv.includes("--check")) {
    const stale = staleFiles();
    if (stale.length) {
      console.error(`proxy/data が元の表と違います（npm run export-data で書き出し直す）：${stale.join("、")}`);
      process.exit(1);
    }
    console.log("proxy/data は元の表と同じです");
  } else {
    for (const [src, dst] of DATA_FILES) {
      const d = path.join(DATA_DIR, dst);
      mkdirSync(path.dirname(d), { recursive: true });
      copyFileSync(path.join(ROOT, src), d);
      console.log(`${src} → proxy/data/${dst}`);
    }
  }
}
