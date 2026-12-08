// 入力の検証とレート制限（Claude を呼ぶ前に弾く）。
import type { IncomingMessage } from "node:http";

export class HttpError extends Error {
  status: number;
  code: string;
  constructor(status: number, code: string, message: string) {
    super(message);
    this.status = status;
    this.code = code;
  }
}

export function checkRequestText(v: unknown, maxLength: number): string {
  if (typeof v !== "string" || v.trim().length === 0) throw new HttpError(400, "empty_request", "指示が空です");
  const t = v.trim();
  if ([...t].length > maxLength) throw new HttpError(400, "request_too_long", `指示が長すぎます（${maxLength}文字以内）`);
  return t;
}

const LEGACY_FIELDS = ["coverageRatio", "wetnessScore", "headHits", "upperHits", "lowerHits", "baselineHits", "deviceHits",
  "driftM", "rainIntensity", "windSpeed", "windDirectionDeg", "runtimeMinutes",
  // 運搬（ObstacleCourse）
  "collisionCount", "arrivalDelay", "followError", "averageFollowDistance", "maxGap", "energyWh", "obstacleCount", "payloadKg",
  // 移動（FlightDeck）
  "completionTime", "stabilityScore", "maxDeviation", "landingError", "maxAltitude", "requiredPowerKW", "availableFlightSec", "targetDistance"];
const ENVIRONMENTS = ["RainLab", "ObstacleCourse", "FlightDeck", "ScenarioLab"];

/**
 * 実験結果は既知の項目だけを Claude に渡す。数値は従来の項目と実験カタログの計測項目（metricKeys）、
 * 文字列はモード・実験場・シナリオ（scenarioIds にあるもの）だけ。
 */
export function pickExperiment(v: unknown, metricKeys: string[] = [], scenarioIds: string[] = []): Record<string, number | string | boolean | string[]> | null {
  if (typeof v !== "object" || v === null) return null;
  const src = v as Record<string, unknown>;
  const out: Record<string, number | string | boolean | string[]> = {};
  for (const k of new Set([...LEGACY_FIELDS, ...metricKeys])) {
    const x = src[k];
    if (typeof x === "number" && Number.isFinite(x)) out[k] = Math.round(x * 1000) / 1000;
  }
  if (src.mode === "dream" || src.mode === "reality") out.mode = src.mode;
  if (typeof src.environment === "string" && ENVIRONMENTS.includes(src.environment)) out.environment = src.environment;
  if (typeof src.scenario === "string" && scenarioIds.includes(src.scenario)) out.scenario = src.scenario;
  if (typeof src.passed === "boolean") out.passed = src.passed;
  // 計算の前提の文（アプリの実験が書いた文。2026-12-07）：6 件・1 件 160 字まで。改行と山かっこは空白にする（指示文のタグと混ざらないように）
  if (Array.isArray(src.notes)) {
    const notes = src.notes.filter((x): x is string => typeof x === "string").slice(0, 6).map((x) => x.replace(/[\r\n<>]/g, " ").slice(0, 160));
    if (notes.length && Object.keys(out).length) out.notes = notes;
  }
  return Object.keys(out).length ? out : null;
}

export function readJsonBody(req: IncomingMessage, maxBytes: number): Promise<unknown> {
  return new Promise((resolve, reject) => {
    const type = String(req.headers["content-type"] ?? "");
    if (!type.startsWith("application/json")) return reject(new HttpError(415, "unsupported_media_type", "JSON で送ってください"));
    let size = 0;
    const chunks: Buffer[] = [];
    req.on("data", (c: Buffer) => {
      size += c.length;
      if (size > maxBytes) { reject(new HttpError(413, "too_large", "リクエストが大きすぎます")); req.destroy(); return; }
      chunks.push(c);
    });
    req.on("end", () => {
      try { resolve(JSON.parse(Buffer.concat(chunks).toString("utf8"))); }
      catch { reject(new HttpError(400, "bad_json", "JSON が不正です")); }
    });
    req.on("error", reject);
  });
}

/** 音声（WAV）の本体を読む。content-type と大きさを確かめる。 */
export function readWavBody(req: IncomingMessage, maxBytes: number): Promise<Buffer> {
  return new Promise((resolve, reject) => {
    const type = String(req.headers["content-type"] ?? "");
    if (!type.startsWith("audio/wav")) return reject(new HttpError(415, "unsupported_media_type", "WAV で送ってください"));
    let size = 0;
    const chunks: Buffer[] = [];
    req.on("data", (c: Buffer) => {
      size += c.length;
      if (size > maxBytes) { reject(new HttpError(413, "too_large", "音声が長すぎます")); req.destroy(); return; }
      chunks.push(c);
    });
    req.on("end", () => {
      const b = Buffer.concat(chunks);
      if (!isWav(b)) return reject(new HttpError(400, "bad_audio", "WAV の形式が不正です"));
      resolve(b);
    });
    req.on("error", reject);
  });
}

/** RIFF/WAVE の見出しがあるか（中身の確認は文字起こしのサーバーが行う）。 */
export function isWav(b: Buffer): boolean {
  return b.length > 44 && b.toString("ascii", 0, 4) === "RIFF" && b.toString("ascii", 8, 12) === "WAVE";
}

/** 固定時間窓の簡易レート制限（プロキシ全体）。 */
export class RateLimiter {
  private stamps: number[] = [];
  private limit: number;
  private windowMs: number;
  constructor(limit: number, windowMs: number) { this.limit = limit; this.windowMs = windowMs; }
  take(now = Date.now()): boolean {
    this.stamps = this.stamps.filter((t) => now - t < this.windowMs);
    if (this.stamps.length >= this.limit) return false;
    this.stamps.push(now);
    return true;
  }
}
