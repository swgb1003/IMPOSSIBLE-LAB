// 応募資料（docs/contest/jidf2027/sheet）と同じ書体を読み込む。読み込み終わるまで描画を待たせる。
import { continueRender, delayRender, staticFile } from "remotion";

export const SANS = "'NSJP', sans-serif";
export const SERIF = "'NSerifJP', serif";
export const NUM = "'Oxa', 'NSJP', sans-serif";

const faces: [string, string, string][] = [
  ["NSJP", "NotoSansJP-Medium.ttf", "500"],
  ["NSJP", "NotoSansJP-Bold.ttf", "700"],
  ["NSerifJP", "NotoSerifJP-Bold.ttf", "700"],
  ["Oxa", "Oxanium-Medium.ttf", "500"],
  ["Oxa", "Oxanium-SemiBold.ttf", "600"],
];

if (typeof document !== "undefined") {
  const handle = delayRender("fonts");
  Promise.all(
    faces.map(([family, file, weight]) => {
      const ff = new FontFace(family, `url('${staticFile("fonts/" + file)}') format('truetype')`, { weight });
      return ff.load().then((f) => document.fonts.add(f));
    }),
  )
    .then(() => continueRender(handle))
    .catch((e) => { console.error(e); continueRender(handle); });
}
