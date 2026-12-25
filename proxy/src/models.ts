// 部品の品番（711 件）を AI に渡す一覧にする。基本の部品の分は 2026-12-03 から全部を設計の指示文に入れ、分野の部品の分は依頼の文に添える（fields.ts）
// （それまでは依頼の文と言葉が一致する品番を 28 件だけ選んでいたが、言い換えた依頼で合う品番が漏れた）。
import type { Catalog, PartModelInfo } from "./catalog.ts";
import { isFieldType, pickFields } from "./fields.ts";

const SPEC_TEXT: [string, (v: number) => string][] = [
  ["capacityWh", (v) => `${v} Wh`], ["voltageV", (v) => `${v} V`], ["powerW", (v) => `${v} W`], ["lumens", (v) => `${v} lm`],
  ["rangeM", (v) => `range ${v} m`], ["fovDeg", (v) => `view ${v}°`], ["db", (v) => `${v} dB at 1 m`], ["thrustN", (v) => `thrust ${v} N`],
  ["torqueNm", (v) => `${v} N·m`], ["forceN", (v) => `${v} N`], ["loadKg", (v) => `load ${v} kg`], ["strokeM", (v) => `stroke ${v} m`],
  ["flowLpm", (v) => `${v} L/min`], ["airflowM3h", (v) => `${v} m³/h`], ["volumeL", (v) => `${v} L`], ["inch", (v) => `${v} inch`],
  // 分野の部品（2026-12-25）
  ["lifeCycles", (v) => `lasts ${v} cycles`], ["energyJ", (v) => `stores ${v} J`], ["turns", (v) => `up to ${v} turns`], ["friction", (v) => `wet friction ${v}`],
  ["areaM2", (v) => `area ${v} m²`], ["removePct", (v) => `removes ${v}%`], ["lifeL", (v) => `filters ${v} L`], ["tempC", (v) => `${v} °C`], ["currentA", (v) => `${v} A`],
  ["heatWh", (v) => `stores ${v} Wh of heat`], ["magnify", (v) => `${v}x`], ["transmission", (v) => `lets ${Math.round(v * 100)}% of light through`], ["slots", (v) => `${v} slots`],
  ["digits", (v) => `${v} digits`], ["crushM", (v) => `crushes ${v} m`], ["reductionDb", (v) => `lowers sound by ${v} dB`], ["waterL", (v) => `holds ${v} L of water`],
  ["frequencyHz", (v) => `${v} Hz`], ["delayMs", (v) => `delay ${v} ms`], ["efficiency", (v) => `efficiency ${v}`], ["rpm", (v) => `${v} rpm`],
];

/** 品番の 1 行（ID・種類・名前・形と大きさ・重さ・価格・主な性能）。 */
function modelLine(m: PartModelInfo): string {
  const specs = SPEC_TEXT.filter(([k]) => m.specs[k] != null && (m.specs[k] > 0 || (k === "tempC" && m.specs[k] !== 0))).map(([k, f]) => f(m.specs[k]));
  if (m.ip >= 0) specs.push(`waterproof IPX${m.ip}`);
  return `- ${m.id} | ${m.type} | ${m.labelJa} | ${m.shape} [${m.size.join(", ")}] m | ${m.massKg} kg | about ${m.priceJpy} yen${specs.length ? " | " + specs.join(", ") : ""}`;
}

/** 部品の種類の順 → 安い順に並べる。 */
function sortModels(c: Catalog, models: PartModelInfo[]): PartModelInfo[] {
  const order = new Map(c.partTypes.map((t, i) => [t.type, i]));
  return [...models].sort((a, b) => (order.get(a.type) ?? 999) - (order.get(b.type) ?? 999) || a.priceJpy - b.priceJpy || a.id.localeCompare(b.id));
}

/**
 * 基本の部品の品番の一覧（設計の指示文に入れる。2026-12-03）。依頼の言葉で選ぶと、言い換えた依頼で合う品番が漏れるため、
 * 基本の部品（本体・動き・電気・流体など 91 種類）は全部を部品の種類の順に並べて渡す。指示文はキャッシュするので、2 回目からは読み込みの単価で済む。
 * 分野の部品（12 分野・110 種類）の品番は入れず、依頼に関係する分野の分を requestModelsText で依頼の文に添える（2026-12-25）。
 */
export function allModelsText(c: Catalog): string {
  const models = (c.partModels ?? []).filter((m) => !isFieldType(c, m.type));
  if (!models.length) return "";
  return `## Part models (one per line: id | part type | name | shape [scale] | weight | price | specs)
This list has every model of the basic part types. The models of the field part types (mechanism, assist, water, air, cooking, optics, control, opening, guard, laundry, garden, play) are given in the request, only for the fields that seem related to it. You may still use a field part type whose models are not given: leave its model empty.
${sortModels(c, models).map(modelLine).join("\n")}`;
}

/** 依頼に関係する分野の品番（設計の依頼の文に添える。関係する分野が無ければ空）。 */
export function requestModelsText(c: Catalog, request: string): string {
  const fields = new Set(pickFields(c, request));
  if (!fields.size) return "";
  const group = new Map(c.partTypes.map((t) => [t.type, t.group ?? ""]));
  const models = (c.partModels ?? []).filter((m) => fields.has(group.get(m.type) ?? ""));
  if (!models.length) return "";
  const names = (c.partGroups ?? []).filter((g) => fields.has(g.id)).map((g) => g.labelJa).join("・");
  return `この依頼に関係しそうな分野（${names}）の品番（id | 種類 | 名前 | 形 [大きさ] | 重さ | 価格 | 性能）。合うものだけを使う：\n${sortModels(c, models).map(modelLine).join("\n")}`;
}

/**
 * 改良の依頼に添える品番の一覧（2026-12-07。SERVICE_READINESS 107）。今の発明にある部品の種類の品番だけを、依頼の文に入れる。
 * 改良の指示文（キャッシュする）に全部を入れると、改良の最初の 1 回の書き込みが約 5 万トークン増えるため、要る分だけにする。
 */
export function modelsTextFor(c: Catalog, types: Iterable<string>): string {
  const want = new Set(types);
  const models = (c.partModels ?? []).filter((m) => want.has(m.type));
  if (!models.length) return "";
  return `使える品番（今の部品の種類のもの。id | 種類 | 名前 | 形 [大きさ] | 重さ | 価格 | 性能）：\n${sortModels(c, models).map(modelLine).join("\n")}`;
}
