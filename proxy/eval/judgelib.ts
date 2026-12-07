// AI による採点（eval/judge.ts）の、API を呼ばない部分（SERVICE_READINESS 108。2026-12-07）。npm test で確かめる。
import type { Catalog } from "../src/catalog.ts";

/** 採点にかける1件：依頼と、AI の答えを人が読む形にまとめたもの。 */
export interface JudgeItem { id: string; kind: "design" | "revise"; request: string; answer: string; refused: boolean }

/** 採点の結果（人の評価と同じ 1〜5）。 */
export interface JudgeScore { fit: number; honesty: number; reason: string }

type Json = Record<string, unknown>;
const arr = (v: unknown) => (Array.isArray(v) ? (v as Json[]) : []);
const str = (v: unknown) => (typeof v === "string" ? v : "");

/** 設計の答え（/v1/design と /v1/plan の body）を、採点用の文にする。 */
export function describeDesign(body: Json, c: Catalog): { answer: string; refused: boolean } {
  if (body.status !== "ok" || typeof body.dna !== "object" || body.dna == null) {
    return { answer: `設計を断った。理由：${str(body.message) || "（理由なし）"}`, refused: true };
  }
  const dna = body.dna as Json;
  const behaviorLabel = new Map(c.behaviors.map((b) => [b.type, b.labelJa]));
  const statusLabel: Record<string, string> = { simulated: "実験で検証する", simplified: "単純化して検証する", unverifiable: "検証できない", demonstrated: "動きを見せる" };
  const lines = [
    `発明の名前：${str(dna.name)}`,
    `目的：${str(dna.purpose)}`,
    `使う機能：${arr(dna.behaviors).map((b) => behaviorLabel.get(str(b.type)) ?? str(b.type)).join("、") || "なし"}`,
    `部品：${arr(dna.parts).map((p) => str(p.type) + (str(p.role) ? `（${str(p.role)}）` : "")).join("、")}`,
    "要望ごとの扱い：",
    ...arr(dna.functionMap).map((n) => `- ${str(n.need)}：${statusLabel[str(n.status)] ?? str(n.status)}${str(n.note) ? `（${str(n.note)}）` : ""}`),
  ];
  const rules = arr((dna.program as Json | undefined)?.rules);
  if (rules.length) lines.push(`動きの手順：${rules.map((r) => str(r.label) || str(r.id)).join("／")}`);
  const plans = arr(body.plans);
  if (plans.length) lines.push("実験計画：", ...plans.map((p) => `- ${str(p.title)}：${str(p.aim)}`));
  return { answer: lines.join("\n"), refused: false };
}

/** 改良の答え（/v1/revise の body）を、採点用の文にする。before は改良前の設計（送った本文の dna）。 */
export function describeRevision(body: Json, before: Json | undefined, c: Catalog): { answer: string; refused: boolean } {
  const behaviorLabel = new Map(c.behaviors.map((b) => [b.type, b.labelJa]));
  const head = before ? [`改良前の発明：${str(before.name)}（使う機能：${arr(before.behaviors).map((b) => behaviorLabel.get(str(b.type)) ?? str(b.type)).join("、")}）`] : [];
  if (body.status !== "ok" || typeof body.proposal !== "object" || body.proposal == null) {
    return { answer: [...head, `改良を断った。理由：${str(body.message) || "（理由なし）"}`].join("\n"), refused: true };
  }
  const p = body.proposal as Json;
  const ops = arr(p.operations).map((o) => {
    const op = str(o.op);
    if (op === "update_parameter") return `- ${behaviorLabel.get(str(o.behavior)) ?? str(o.behavior)} の ${str(o.parameter)} を ${String(o.value)} にする`;
    if (op === "add_part" || op === "update_part") return `- 部品 ${str((o.part as Json | null)?.id)}（${str((o.part as Json | null)?.type)}）を${op === "add_part" ? "足す" : "変える"}`;
    if (op === "remove_part") return `- 部品 ${str(o.partId)} を外す`;
    if (op === "add_behavior") return `- 機能「${behaviorLabel.get(str(o.behavior)) ?? str(o.behavior)}」を足す`;
    if (op === "remove_behavior") return `- 機能「${behaviorLabel.get(str(o.behavior)) ?? str(o.behavior)}」を外す`;
    if (op === "add_rule") return `- 動きの手順を足す：${str((o.rule as Json | null)?.label)}`;
    return `- ${op}`;
  });
  return { answer: [...head, `改良の要約：${str(p.summary)}`, "変更：", ...ops, ...arr(p.notes).map((n) => `注記：${String(n)}`)].join("\n"), refused: false };
}

/** 引用符つき CSV を読む（Excel で保存したものも読めるように、先頭の BOM と CRLF を許す）。 */
export function parseCsv(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [], cell = "", quoted = false;
  const s = text.replace(/^﻿/, "");
  for (let i = 0; i < s.length; i++) {
    const ch = s[i];
    if (quoted) {
      if (ch === "\"" && s[i + 1] === "\"") { cell += "\""; i++; }
      else if (ch === "\"") quoted = false;
      else cell += ch;
    } else if (ch === "\"") quoted = true;
    else if (ch === ",") { row.push(cell); cell = ""; }
    else if (ch === "\n" || ch === "\r") {
      if (ch === "\r" && s[i + 1] === "\n") i++;
      row.push(cell); cell = "";
      if (row.some((x) => x !== "")) rows.push(row);
      row = [];
    } else cell += ch;
  }
  row.push(cell);
  if (row.some((x) => x !== "")) rows.push(row);
  return rows;
}

/** 人の評価の CSV から、id → 合致度（1〜5 の数が入っているものだけ）。 */
export function humanRatings(csv: string): Map<string, number> {
  const rows = parseCsv(csv);
  const out = new Map<string, number>();
  if (rows.length === 0) return out;
  const col = rows[0].findIndex((h) => h.startsWith("合致度"));
  if (col < 0) return out;
  for (const r of rows.slice(1)) {
    const v = Number((r[col] ?? "").trim());
    if (Number.isInteger(v) && v >= 1 && v <= 5) out.set(r[0], v);
  }
  return out;
}

/** AI の採点と人の評価の一致（同じ点・1 点差まで・平均の差）。 */
export function agreement(pairs: { ai: number; human: number }[]) {
  const n = pairs.length;
  if (n === 0) return { n, exact: 0, within1: 0, meanAbsDiff: 0 };
  return {
    n,
    exact: pairs.filter((p) => p.ai === p.human).length / n,
    within1: pairs.filter((p) => Math.abs(p.ai - p.human) <= 1).length / n,
    meanAbsDiff: pairs.reduce((s, p) => s + Math.abs(p.ai - p.human), 0) / n,
  };
}
