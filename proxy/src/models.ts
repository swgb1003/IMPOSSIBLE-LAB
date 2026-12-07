// 部品の品番（数百件）を AI に渡す一覧にする。2026-12-03 から全部を設計の指示文に入れる
// （それまでは依頼の文と言葉が一致する品番を 28 件だけ選んでいたが、言い換えた依頼で合う品番が漏れた）。
import type { Catalog, PartModelInfo } from "./catalog.ts";

const SPEC_TEXT: [string, (v: number) => string][] = [
  ["capacityWh", (v) => `${v} Wh`], ["voltageV", (v) => `${v} V`], ["powerW", (v) => `${v} W`], ["lumens", (v) => `${v} lm`],
  ["rangeM", (v) => `range ${v} m`], ["fovDeg", (v) => `view ${v}°`], ["db", (v) => `${v} dB at 1 m`], ["thrustN", (v) => `thrust ${v} N`],
  ["torqueNm", (v) => `${v} N·m`], ["forceN", (v) => `${v} N`], ["loadKg", (v) => `load ${v} kg`], ["strokeM", (v) => `stroke ${v} m`],
  ["flowLpm", (v) => `${v} L/min`], ["airflowM3h", (v) => `${v} m³/h`], ["volumeL", (v) => `${v} L`], ["inch", (v) => `${v} inch`],
];

/** 品番の 1 行（ID・種類・名前・形と大きさ・重さ・価格・主な性能）。 */
function modelLine(m: PartModelInfo): string {
  const specs = SPEC_TEXT.filter(([k]) => m.specs[k] != null && m.specs[k] > 0).map(([k, f]) => f(m.specs[k]));
  if (m.ip >= 0) specs.push(`waterproof IPX${m.ip}`);
  return `- ${m.id} | ${m.type} | ${m.labelJa} | ${m.shape} [${m.size.join(", ")}] m | ${m.massKg} kg | about ${m.priceJpy} yen${specs.length ? " | " + specs.join(", ") : ""}`;
}

/**
 * すべての品番の一覧（設計の指示文に入れる。2026-12-03）。依頼の言葉で選ぶと、言い換えた依頼で合う品番が漏れるため、
 * 全部を部品の種類の順に並べて渡す。指示文はキャッシュするので、2 回目からは読み込みの単価で済む。
 */
export function allModelsText(c: Catalog): string {
  const models = c.partModels ?? [];
  if (!models.length) return "";
  const order = new Map(c.partTypes.map((t, i) => [t.type, i]));
  const sorted = [...models].sort((a, b) => (order.get(a.type) ?? 999) - (order.get(b.type) ?? 999) || a.priceJpy - b.priceJpy || a.id.localeCompare(b.id));
  return `## Part models (all of them; one per line: id | part type | name | shape [scale] | weight | price | specs)\n${sorted.map(modelLine).join("\n")}`;
}

/**
 * 改良の依頼に添える品番の一覧（2026-12-07。SERVICE_READINESS 107）。今の発明にある部品の種類の品番だけを、依頼の文に入れる。
 * 改良の指示文（キャッシュする）に全部を入れると、改良の最初の 1 回の書き込みが約 5 万トークン増えるため、要る分だけにする。
 */
export function modelsTextFor(c: Catalog, types: Iterable<string>): string {
  const want = new Set(types);
  const models = (c.partModels ?? []).filter((m) => want.has(m.type));
  if (!models.length) return "";
  const order = new Map(c.partTypes.map((t, i) => [t.type, i]));
  const sorted = [...models].sort((a, b) => (order.get(a.type) ?? 999) - (order.get(b.type) ?? 999) || a.priceJpy - b.priceJpy || a.id.localeCompare(b.id));
  return `使える品番（今の部品の種類のもの。id | 種類 | 名前 | 形 [大きさ] | 重さ | 価格 | 性能）：\n${sorted.map(modelLine).join("\n")}`;
}
