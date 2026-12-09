// 運営のログインの 2 段階目：認証アプリ（Google Authenticator・Microsoft Authenticator など）の 6 桁の確認コード（2026-12-09、SERVICE_READINESS 13）。
// RFC 6238（TOTP。HMAC-SHA1・30 秒・6 桁）を node:crypto で計算する。外のサービスは使わない。
// 時計のずれに前後 1 つ（±30 秒）まで合わせ、同じコードを 2 回は使わせない（使った時間の区切りを覚える）。
import { createHmac, randomBytes, timingSafeEqual } from "node:crypto";

const B32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
export const TOTP_STEP_SEC = 30;
export const TOTP_DIGITS = 6;

export function base32Encode(buf: Buffer): string {
  let bits = 0, value = 0, out = "";
  for (const b of buf) {
    value = (value << 8) | b; bits += 8;
    while (bits >= 5) { out += B32[(value >>> (bits - 5)) & 31]; bits -= 5; }
  }
  if (bits > 0) out += B32[(value << (5 - bits)) & 31];
  return out;
}

export function base32Decode(s: string): Buffer {
  const clean = s.toUpperCase().replace(/[\s=-]/g, "");
  let bits = 0, value = 0;
  const out: number[] = [];
  for (const ch of clean) {
    const i = B32.indexOf(ch);
    if (i < 0) throw new Error("bad base32");
    value = (value << 5) | i; bits += 5;
    if (bits >= 8) { out.push((value >>> (bits - 8)) & 255); bits -= 8; }
  }
  return Buffer.from(out);
}

/** 新しい秘密の値（160 bit を base32 で）。 */
export function newTotpSecret(): string { return base32Encode(randomBytes(20)); }

/** その時間の区切り（30 秒ごとの番号）の確認コード。 */
export function totpAt(secret: string, step: number, digits = TOTP_DIGITS): string {
  const msg = Buffer.alloc(8);
  msg.writeBigUInt64BE(BigInt(step));
  const h = createHmac("sha1", base32Decode(secret)).update(msg).digest();
  const off = h[h.length - 1] & 15;
  const n = ((h[off] & 0x7f) << 24) | (h[off + 1] << 16) | (h[off + 2] << 8) | h[off + 3];
  return String(n % 10 ** digits).padStart(digits, "0");
}

export const stepOf = (nowMs: number) => Math.floor(nowMs / 1000 / TOTP_STEP_SEC);

/**
 * 確認コードを確かめる。合えばその時間の区切りの番号、違えば null。
 * lastStep（前に使った区切り）以前のコードは、合っていても使わせない（盗み見たコードの使い回しを防ぐ）。
 */
export function verifyTotp(secret: string, code: string, nowMs: number, lastStep = -1): number | null {
  const c = String(code ?? "").replace(/\s/g, "");
  if (!/^\d{6}$/.test(c)) return null;
  const now = stepOf(nowMs);
  for (const s of [now, now - 1, now + 1]) {
    if (s <= lastStep) continue;
    if (timingSafeEqual(Buffer.from(totpAt(secret, s)), Buffer.from(c))) return s;
  }
  return null;
}

/** 認証アプリに読み込ませる otpauth のアドレス（QR コードにするか、秘密の値を手で入れる）。 */
export function otpauthUri(secret: string, account: string, issuer = "IMPOSSIBLE LIBRARY"): string {
  const label = encodeURIComponent(`${issuer}:${account}`);
  return `otpauth://totp/${label}?secret=${secret}&issuer=${encodeURIComponent(issuer)}&algorithm=SHA1&digits=${TOTP_DIGITS}&period=${TOTP_STEP_SEC}`;
}
