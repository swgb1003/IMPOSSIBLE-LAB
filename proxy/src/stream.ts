// 設計の答えを、届いた部品から順にアプリへ送る（2026-12-07。SERVICE_READINESS 105）。
// AI の答え（構造化出力の JSON）は書かれた順に少しずつ届く。部品は名前と取り付け位置のすぐ後に書かれるので、
// 書き終わった部品から取り出して送ると、説明などの残りを書いている間に、アプリが形を見せられる。

/** 途中まで届いた JSON から取り出したもの。 */
export interface JsonScan {
  /** path の配列の、書き終わった要素（JSON の文字列のまま）。 */
  items: string[];
  /** scalars で頼んだ位置の、書き終わった文字列の値（キーは "design.name" の形）。 */
  scalars: Record<string, string>;
}

interface Frame { kind: "obj" | "arr"; keyInParent: string | null; key: string | null; expectKey: boolean }

/**
 * 途中まで届いた JSON の文字列を先頭から読み、配列 arrayPath（例：["design", "parts"]）の書き終わった要素と、
 * scalarPaths の位置の文字列の値を返す。JSON として壊れた所があれば、そこまでの分を返す。
 */
export function scanJson(text: string, arrayPath: string[], scalarPaths: string[][] = []): JsonScan {
  const out: JsonScan = { items: [], scalars: {} };
  const stack: Frame[] = [];
  const want = new Set(scalarPaths.map((p) => p.join(".")));
  let inStr = false, esc = false, strStart = -1, itemStart = -1;
  // 今の位置までのキーの並び（ルートは空）。配列の中は null
  const keys = () => stack.slice(1).map((f) => f.keyInParent);
  const atArray = () => {
    if (stack.length !== arrayPath.length + 1) return false;
    const top = stack[stack.length - 1];
    return top.kind === "arr" && keys().every((k, i) => k === arrayPath[i]);
  };
  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (inStr) {
      if (esc) esc = false;
      else if (ch === "\\") esc = true;
      else if (ch === '"') {
        inStr = false;
        const top = stack[stack.length - 1];
        let value: string;
        try { value = JSON.parse(text.slice(strStart, i + 1)); } catch { return out; }
        if (top?.kind === "obj" && top.expectKey) top.key = value;
        else if (top?.kind === "obj" && top.key != null) {
          const path = [...keys(), top.key].join(".");
          if (want.has(path)) out.scalars[path] = value;
        }
      }
      continue;
    }
    switch (ch) {
      case '"': inStr = true; strStart = i; break;
      case "{": case "[": {
        const parent = stack[stack.length - 1];
        if (parent && parent.kind === "arr" && atArray() && ch === "{") itemStart = i;
        stack.push({ kind: ch === "{" ? "obj" : "arr", keyInParent: parent?.kind === "obj" ? parent.key : null, key: null, expectKey: ch === "{" });
        break;
      }
      case "}": case "]": {
        stack.pop();
        if (ch === "}" && itemStart >= 0 && atArray()) { out.items.push(text.slice(itemStart, i + 1)); itemStart = -1; }
        const top = stack[stack.length - 1];
        if (top?.kind === "obj") top.expectKey = false;
        break;
      }
      case ":": { const top = stack[stack.length - 1]; if (top?.kind === "obj") top.expectKey = false; break; }
      case ",": { const top = stack[stack.length - 1]; if (top?.kind === "obj") { top.expectKey = true; top.key = null; } break; }
      default: break;
    }
  }
  return out;
}

/**
 * 書き終わった部品を、アプリの発明データの部品の形にする（形を見せるだけ。設計が終わったら toDna の結果で置き換える）。
 * 形が合わない要素は null（送らない）。
 */
export function previewPart(raw: string, index: number, opts: { sanitizeId: (raw: string, fallback: string) => string; modelShape: (type: string, model: string) => string | null }) {
  let p: Record<string, unknown>;
  try { p = JSON.parse(raw); } catch { return null; }
  const num3 = (v: unknown) => Array.isArray(v) && v.length >= 3 && v.slice(0, 3).every((x) => typeof x === "number" && Number.isFinite(x)) ? (v.slice(0, 3) as number[]) : null;
  const position = num3(p.position), scale = num3(p.scale);
  if (typeof p.type !== "string" || !position || !scale) return null;
  const id = opts.sanitizeId(typeof p.id === "string" ? p.id : "", `part-${index + 1}`);
  const model = typeof p.model === "string" ? p.model : "";
  const shape = (model && opts.modelShape(p.type, model)) || (typeof p.shape === "string" ? p.shape : "box");
  return {
    id, type: p.type, shape, material: typeof p.material === "string" ? p.material : "plastic",
    position, scale: scale.map((x) => (x > 0 ? x : 0.1)), ...(model && opts.modelShape(p.type, model) ? { model } : {}),
  };
}

/** 送る行（NDJSON の 1 行）。 */
export function line(event: Record<string, unknown>): string {
  return JSON.stringify(event) + "\n";
}
