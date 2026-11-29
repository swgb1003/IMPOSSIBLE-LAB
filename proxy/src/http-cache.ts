// 応答の大きさと読み直しを減らす道具：中身から作る ETag（変わっていなければ 304）、brotli・gzip の圧縮（作った圧縮はメモリに残す）。
// サイトの画面・CSS・JS・three.js と、試作品の 3D（GLB）に使う。写真（JPEG）は圧縮しない。
import type { IncomingMessage, ServerResponse } from "node:http";
import { createHash } from "node:crypto";
import { brotliCompressSync, gzipSync, constants as zlib } from "node:zlib";

/** 中身の ETag（強い ETag。同じ中身なら同じ値）。 */
export const etagOf = (body: Buffer | string) => `"${createHash("sha1").update(body).digest("base64url").slice(0, 22)}"`;

type Encoding = "br" | "gzip";

/** 作った圧縮を覚えておく（古いものから捨てる。合計 64 MB まで）。 */
const packed = new Map<string, Buffer>();
let packedBytes = 0;
const PACKED_MAX = 64 * 1024 * 1024;
function remember(key: string, b: Buffer) {
  packed.set(key, b);
  packedBytes += b.length;
  for (const [k, v] of packed) {
    if (packedBytes <= PACKED_MAX) break;
    packed.delete(k);
    packedBytes -= v.length;
  }
}

function pack(body: Buffer, enc: Encoding, etag: string, binary: boolean): Buffer {
  const key = `${etag}:${enc}`;
  const hit = packed.get(key);
  if (hit) return hit;
  const out = enc === "br"
    ? brotliCompressSync(body, { params: {
      [zlib.BROTLI_PARAM_MODE]: binary ? zlib.BROTLI_MODE_GENERIC : zlib.BROTLI_MODE_TEXT,
      // 1回だけ作って使い回すので、文字はよく縮む強さにする（3D は大きいので軽い強さ）
      [zlib.BROTLI_PARAM_QUALITY]: binary ? 5 : 9,
      [zlib.BROTLI_PARAM_SIZE_HINT]: body.length,
    } })
    : gzipSync(body, { level: binary ? 6 : 9 });
  remember(key, out);
  return out;
}

/** 受け取れる圧縮のうち、いちばん縮むもの（br → gzip）。 */
export function pickEncoding(req: IncomingMessage): Encoding | null {
  const accepted = new Set<string>();
  for (const part of String(req.headers["accept-encoding"] ?? "").toLowerCase().split(",")) {
    const [name, ...params] = part.split(";").map((s) => s.trim());
    const q = params.find((p) => p.startsWith("q="));
    if (name && !(q && Number(q.slice(2)) === 0)) accepted.add(name);
  }
  return accepted.has("br") ? "br" : accepted.has("gzip") ? "gzip" : null;
}

/** 相手が持っている版（If-None-Match）が今の ETag と同じか。 */
export function fresh(req: IncomingMessage, etag: string): boolean {
  const inm = String(req.headers["if-none-match"] ?? "");
  if (!inm) return false;
  return inm.split(",").map((s) => s.trim().replace(/^W\//, "")).some((t) => t === etag || t === "*");
}

export interface SendOptions {
  type: string;
  /** 例：no-cache（使う前に毎回確かめる）・public, max-age=31536000, immutable（名前に版の付いたもの）。 */
  cacheControl: string;
  /** 圧縮するか（文字と 3D）。 */
  compress?: boolean;
  /** 3D のような文字でないもの（圧縮の強さを変える）。 */
  binary?: boolean;
  etag?: string;
  headers?: Record<string, string | number>;
  status?: number;
}

/**
 * 本文を送る。ETag が相手の持つ版と同じなら 304 だけを返す。圧縮できて 1 KB より大きければ、br か gzip で送る。
 * 圧縮したときは、元の大きさを X-File-Size に入れる（three.js の読み込みの進み具合に使う）。
 */
export function sendBody(req: IncomingMessage, res: ServerResponse, body: Buffer, o: SendOptions) {
  const etag = o.etag ?? etagOf(body);
  const base: Record<string, string | number> = {
    "content-type": o.type, "cache-control": o.cacheControl, etag, "x-content-type-options": "nosniff", ...(o.headers ?? {}),
  };
  if (o.compress) base.vary = "accept-encoding";
  if ((o.status ?? 200) === 200 && fresh(req, etag)) {
    res.writeHead(304, base);
    res.end();
    return;
  }
  const enc = o.compress && body.length > 1024 ? pickEncoding(req) : null;
  const out = enc ? pack(body, enc, etag, o.binary ?? false) : body;
  const headers = { ...base, "content-length": out.length, ...(enc ? { "content-encoding": enc, "x-file-size": body.length } : {}) };
  res.writeHead(o.status ?? 200, headers);
  res.end(req.method === "HEAD" ? undefined : out);
}
