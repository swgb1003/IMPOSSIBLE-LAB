// 字幕（アルビレックスプレイヤー列伝の Subtitles と同じ考え方：budoux の文節で区切り、1行に収まらない所でだけ改行する）。
// 映像の下の帯に出す（録画の画面の文字に重ねない）。
import React from "react";
import { interpolate, useCurrentFrame } from "remotion";
import { loadDefaultJapaneseParser } from "budoux";
import { FPS, H, SUB_TOP, timed } from "./timeline";
import { SANS } from "./fonts";

const parser = loadDefaultJapaneseParser();

const Phrases: React.FC<{ text: string }> = ({ text }) => (
  <>
    {parser.parse(text).map((p, i) => (
      <span key={i} style={{ display: "inline-block", whiteSpace: "nowrap" }}>
        {p}
      </span>
    ))}
  </>
);

export const Subtitles: React.FC = () => {
  const frame = useCurrentFrame();
  const t = frame / FPS;
  const cur = timed.find((l) => t >= l.start - 0.05 && t < l.end + 0.25);
  if (!cur) return null;
  const local = (t - (cur.start - 0.05)) * FPS;
  const out = (cur.end + 0.25 - t) * FPS;
  const o = Math.min(interpolate(local, [0, 4], [0, 1], { extrapolateRight: "clamp" }), interpolate(out, [0, 4], [0, 1], { extrapolateRight: "clamp" }));
  return (
    <div style={{ position: "absolute", left: 0, right: 0, top: SUB_TOP, height: H - SUB_TOP, display: "flex", alignItems: "center", justifyContent: "center" }}>
      <div style={{ opacity: o, maxWidth: 1560, textAlign: "center", fontFamily: SANS, fontWeight: 500, fontSize: 44, lineHeight: 1.5, color: "#f5f3ed", letterSpacing: "0.03em", fontFeatureSettings: '"palt"' }}>
        <Phrases text={cur.text} />
      </div>
    </div>
  );
};
