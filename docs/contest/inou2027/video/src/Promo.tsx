// 紹介動画：はじめ（題と2つのサービス）→ LAB の録画 → LIBRARY の録画 → おわり。
// 画面は上の帯（サービスの名前と工程の並び）・録画（1920×772）・下の帯（字幕）に分ける。
import React from "react";
import { AbsoluteFill, Audio, Img, interpolate, OffthreadVideo, Sequence, staticFile, useCurrentFrame } from "remotion";
import { f, FPS, lineById, pieces, Service, STEPS, timed, TOP, VIDEO_H, W } from "./timeline";
import { NUM, SANS, SERIF } from "./fonts";
import { Subtitles } from "./Subtitles";

const C = { bg: "#0e1012", paper: "#f5f3ed", sub: "#9a9ea4", dim: "#4a4e54", done: "#b9bcc1", or: "#ff6a26" };
const SERVICE: Record<Service, { name: string; cap: string }> = {
  lab: { name: "IMPOSSIBLE LAB", cap: "VRで発明を試作するアプリ" },
  lib: { name: "IMPOSSIBLE LIBRARY", cap: "発明を開発者に公開するWebサイト" },
};

const fade = (frame: number, at: number, len = 12) => interpolate(frame, [f(at), f(at) + len], [0, 1], { extrapolateLeft: "clamp", extrapolateRight: "clamp" });

/** 今いる工程（重なっている所は、後から始まった方）。 */
function current(t: number) {
  let p = null;
  for (const x of pieces) if (x.start <= t + 1e-6 && (x.kind === "video" || x.kind === "hold")) p = x;
  return p;
}

const TopBand: React.FC = () => {
  const frame = useCurrentFrame();
  const t = frame / FPS;
  const p = current(t);
  const vids = pieces.filter((x) => x.kind === "video");
  const first = vids[0].start, last = pieces.find((x) => x.kind === "outro")!.start;
  if (!p || t < first || t >= last + 0.6) return null;
  const o = Math.min(fade(frame, first), interpolate(frame, [f(last), f(last) + 12], [1, 0], { extrapolateLeft: "clamp", extrapolateRight: "clamp" }));
  const service = p.service!;
  // サービスが変わる所は、名前も重ねて切り替える
  const libStart = vids.find((x) => x.service === "lib")!.start;
  const so = service === "lib" ? fade(frame, libStart, f(0.6)) : 1;
  const steps = STEPS[service];
  const idx = steps.findIndex((s) => s.keys.includes(p.key!));
  return (
    <div style={{ position: "absolute", left: 0, top: 0, width: W, height: TOP, opacity: o * so, display: "flex", alignItems: "center", justifyContent: "space-between", padding: "0 48px", boxSizing: "border-box" }}>
      <div style={{ display: "flex", alignItems: "baseline", gap: 20 }}>
        <span style={{ fontFamily: NUM, fontWeight: 600, fontSize: 28, letterSpacing: "0.08em", color: C.paper }}>{SERVICE[service].name}</span>
        <span style={{ fontFamily: SANS, fontWeight: 500, fontSize: 19, color: C.sub }}>{SERVICE[service].cap}</span>
      </div>
      <div style={{ display: "flex", alignItems: "baseline", gap: 30 }}>
        {steps.map((s, i) => {
          const color = i === idx ? C.or : i < idx ? C.done : C.dim;
          return (
            <span key={s.label} style={{ display: "inline-flex", alignItems: "baseline", gap: 8, color }}>
              <span style={{ fontFamily: NUM, fontWeight: 600, fontSize: 21 }}>{i + 1}</span>
              <span style={{ fontFamily: SANS, fontWeight: i === idx ? 700 : 500, fontSize: 22 }}>{s.label}</span>
            </span>
          );
        })}
      </div>
    </div>
  );
};

/** はじめとおわりの画面：左に名前・見出し・2つのサービス、右に実験場の絵（応募資料の表紙と同じ絵）。 */
const Card: React.FC<{ start: number; dur: number; outro?: boolean }> = ({ start, dur, outro }) => {
  const frame = useCurrentFrame(); // Sequence の中の時間
  const svcAt = outro ? start : lineById("s01_1").start;
  const o = outro ? fade(frame, 0, f(0.6)) : 1;
  return (
    <AbsoluteFill style={{ background: C.bg, opacity: o }}>
      {/* 絵はゆっくり寄せる（はじめは 20 秒ほど続くので、止まった絵に見えないように） */}
      <div style={{ position: "absolute", left: 1000, top: 0, width: 920, height: TOP + VIDEO_H, overflow: "hidden" }}>
      <Img src={staticFile("img/cover_hero.jpg")} style={{ position: "absolute", left: 0, top: 0, width: 920, height: TOP + VIDEO_H, objectFit: "cover", objectPosition: "50% 24%", opacity: outro ? 1 : fade(frame, 0.2, 20), transform: `scale(${interpolate(frame, [0, f(dur)], [1, 1.06])})`, transformOrigin: "50% 30%" }} />
      </div>
      <div style={{ position: "absolute", left: 120, top: 120, width: 820 }}>
        <div style={{ fontFamily: NUM, fontWeight: 600, fontSize: 26, letterSpacing: "0.1em", color: C.paper, opacity: outro ? 1 : fade(frame, 0.3) }}>
          IMPOSSIBLE LAB<span style={{ color: C.sub, margin: "0 0.5em" }}>/</span>IMPOSSIBLE LIBRARY
        </div>
        <div style={{ marginTop: 92, fontFamily: SERIF, fontWeight: 700, fontSize: 80, lineHeight: 1.28, letterSpacing: "0.05em", color: C.paper, fontFeatureSettings: '"palt"', opacity: outro ? 1 : fade(frame, 0.5, 18) }}>
          誰もが発明に
          <br />
          携われる未来へ
        </div>
      </div>
      <div style={{ position: "absolute", left: 120, top: 640, display: "grid", gridTemplateColumns: "auto auto", columnGap: 24, rowGap: 14, alignItems: "baseline" }}>
        {(["lab", "lib"] as Service[]).map((s, i) => {
          const at = outro ? 0 : svcAt - start + (i === 0 ? 0.3 : 4.8);
          const so = outro ? 1 : fade(frame, at, 14);
          return (
            <React.Fragment key={s}>
              <span style={{ fontFamily: NUM, fontWeight: 600, fontSize: 26, letterSpacing: "0.06em", color: C.paper, opacity: so }}>{SERVICE[s].name}</span>
              <span style={{ fontFamily: SANS, fontWeight: 500, fontSize: 24, color: C.sub, opacity: so }}>{SERVICE[s].cap}</span>
            </React.Fragment>
          );
        })}
      </div>
      {outro && (
        <div style={{ position: "absolute", left: 120, top: TOP + VIDEO_H - 44, fontFamily: SANS, fontWeight: 500, fontSize: 18, color: C.sub, opacity: fade(frame, 0.6, 14) }}>
          ナレーション　VOICEVOX:青山龍星
        </div>
      )}
    </AbsoluteFill>
  );
};

const Footage: React.FC = () => (
  <>
    {pieces.map((p, i) => {
      if (p.kind !== "video" && p.kind !== "hold") return null;
      return (
        <Sequence key={i} from={f(p.start)} durationInFrames={Math.max(1, f(p.start + p.dur) - f(p.start))} layout="none">
          <Clip p={p} />
        </Sequence>
      );
    })}
  </>
);

const Clip: React.FC<{ p: (typeof pieces)[number] }> = ({ p }) => {
  const frame = useCurrentFrame();
  const o = p.fadeIn ? interpolate(frame, [0, f(p.fadeIn)], [0, 1], { extrapolateRight: "clamp" }) : 1;
  const style: React.CSSProperties = { position: "absolute", left: 0, top: TOP, width: W, height: VIDEO_H, opacity: o };
  if (p.kind === "hold") return <Img src={staticFile(`freeze/${p.key}.jpg`)} style={style} />;
  return <OffthreadVideo src={staticFile(`${p.service}.mp4`)} startFrom={f(p.from!)} muted style={style} />;
};

export const Promo: React.FC = () => {
  const intro = pieces.find((p) => p.kind === "intro")!;
  const outro = pieces.find((p) => p.kind === "outro")!;
  return (
    <AbsoluteFill style={{ background: C.bg }}>
      <Sequence from={0} durationInFrames={f(intro.dur)} layout="none">
        <Card start={0} dur={intro.dur} />
      </Sequence>
      <Footage />
      <TopBand />
      <Sequence from={f(outro.start)} durationInFrames={f(outro.dur)} layout="none">
        <Card start={outro.start} dur={outro.dur} outro />
      </Sequence>
      <Subtitles />
      {timed.map((l) => (
        <Sequence key={l.id} from={f(l.start)} durationInFrames={Math.ceil((l.duration + 0.2) * FPS)} layout="none">
          <Audio src={staticFile(`voice_n/${l.id}.wav`)} />
        </Sequence>
      ))}
    </AbsoluteFill>
  );
};
