// 料金の目安（Claude API の公開価格、claude-opus-5-5：入力 $4・出力 $20 / 100万トークン、
// キャッシュ書き込みは入力の 1.25 倍（5 分）か 2 倍（1 時間）、キャッシュ読み込み $0.20）。2026-12 時点。請求額そのものではない。
// cacheWrite は 5 分の書き込み、cacheWrite1h は 1 時間の書き込み（2026-12-03 から指示文は 1 時間でためる）。
export interface Usage { input: number; output: number; cacheRead: number; cacheWrite: number; cacheWrite1h?: number }

const PRICE_PER_MTOK = { input: 4, output: 20, cacheWrite: 5, cacheWrite1h: 8, cacheRead: 0.2 };

export function estimateCostUsd(u: Usage): number {
  return (u.input * PRICE_PER_MTOK.input + u.output * PRICE_PER_MTOK.output +
    u.cacheWrite * PRICE_PER_MTOK.cacheWrite + (u.cacheWrite1h ?? 0) * PRICE_PER_MTOK.cacheWrite1h +
    u.cacheRead * PRICE_PER_MTOK.cacheRead) / 1_000_000;
}
