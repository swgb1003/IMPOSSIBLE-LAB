// 動画の時刻表：録画の工程（chapters.json）とナレーション（lines.json）から、各部分の始まりと長さを決める。
// ・工程の映像はそのまま流す。ナレーションが工程の映像より長いときは、工程の終わりの絵（public/freeze/<工程>.jpg）で止めて待つ。
// ・行の at は、その工程の映像が始まってから話し始める秒（前の行が終わっていなければ、終わってから）。
import rawLines from "./lines.json";
import chapters from "./chapters.json";

export const FPS = 30;
export const W = 1920;
export const H = 1080;
/** 上の帯・映像・下の字幕の帯（映像は 2100×844 の録画を幅 1920 に縮めたもの）。 */
export const TOP = 96;
export const VIDEO_H = 772;
export const SUB_TOP = TOP + VIDEO_H;

export type Line = { id: string; scene: number; key: string; speaker: string; text: string; duration: number; at?: number };
export type TimedLine = Line & { start: number; end: number };
export type Service = "lab" | "lib";
export type Piece = {
  kind: "intro" | "video" | "hold" | "outro";
  start: number;
  dur: number;
  key?: string;
  service?: Service;
  /** 録画の動画の中の秒（video のとき） */
  from?: number;
  /** この部分の頭を前の部分に重ねる秒（サービスが変わる所） */
  fadeIn?: number;
};

export const STEPS: Record<Service, { keys: string[]; label: string }[]> = {
  lab: [
    { keys: ["ask"], label: "頼む" },
    { keys: ["build"], label: "組み立てる" },
    { keys: ["edit"], label: "編集する" },
    { keys: ["trial"], label: "試用する" },
    { keys: ["test"], label: "実験する" },
    { keys: ["fix"], label: "直す" },
    { keys: ["publish"], label: "公開する" },
  ],
  lib: [
    { keys: ["find"], label: "見つける" },
    { keys: ["check"], label: "確かめる" },
    { keys: ["price"], label: "価格を調べる" },
    { keys: ["adopt"], label: "採用する" },
    { keys: ["talk", "reply"], label: "やりとりする" },
  ],
};

const GAP = 0.45; // 行と行の間
const TAIL = 0.6; // 工程の最後の行のあと、次の工程へ移るまで
const INTRO_LEAD = 1.0;
const INTRO_TAIL = 1.4;
const OUTRO_LEAD = 0.8;
const OUTRO_TAIL = 3.0;
const XF = 0.6; // LAB から LIBRARY へ重ねて移る秒

const lines = rawLines as Line[];
const ch = chapters as Record<Service, { duration: number; chapters: { key: string; end: number }[] }>;

export const timed: TimedLine[] = [];
export const pieces: Piece[] = [];

(() => {
  let t = 0;
  let prevEnd = -Infinity;
  const place = (key: string, base: number) => {
    for (const l of lines.filter((x) => x.key === key)) {
      const start = Math.max(l.at !== undefined ? base + l.at : prevEnd + GAP, prevEnd + GAP);
      const tl = { ...l, start, end: start + l.duration };
      timed.push(tl);
      prevEnd = tl.end;
    }
  };
  // はじめ
  prevEnd = INTRO_LEAD - GAP;
  place("intro", 0);
  t = prevEnd + INTRO_TAIL;
  pieces.push({ kind: "intro", start: 0, dur: t });
  // LAB → LIBRARY
  for (const service of ["lab", "lib"] as Service[]) {
    let from = 0;
    ch[service].chapters.forEach((c, i) => {
      const start = t;
      const vdur = c.end - from;
      place(c.key, start);
      const keyLines = timed.filter((x) => x.key === c.key);
      const need = keyLines.length ? keyLines[keyLines.length - 1].end + TAIL : start + vdur;
      const hold = Math.max(0, need - (start + vdur));
      const first = service === "lib" && i === 0;
      pieces.push({ kind: "video", start, dur: vdur, key: c.key, service, from, fadeIn: first ? XF : undefined });
      t = start + vdur;
      if (hold > 0.04) {
        pieces.push({ kind: "hold", start: t, dur: hold, key: c.key, service });
        t += hold;
      }
      from = c.end;
    });
    if (service === "lab") {
      // 最後の絵を少し長く残し、その上に LIBRARY を重ねて出す
      const last = pieces[pieces.length - 1];
      if (last.kind === "hold") last.dur += XF;
      else pieces.push({ kind: "hold", start: t, dur: XF, key: last.key, service: "lab" });
    }
  }
  // おわり
  const os = t;
  prevEnd = os + OUTRO_LEAD - GAP;
  place("outro", os);
  t = prevEnd + OUTRO_TAIL;
  pieces.push({ kind: "outro", start: os, dur: t - os, fadeIn: 0.6 });
})();

export const TOTAL_SECONDS = pieces[pieces.length - 1].start + pieces[pieces.length - 1].dur;
export const TOTAL_FRAMES = Math.ceil(TOTAL_SECONDS * FPS);
export const f = (sec: number) => Math.round(sec * FPS);
export const lineById = (id: string) => {
  const l = timed.find((x) => x.id === id);
  if (!l) throw new Error("line not found: " + id);
  return l;
};
