// サーバーでの実験の計算し直し（2026-12-07、SERVICE_READINESS 46。D-83）。
// アプリと同じ ImpossibleLab.Core を .NET で動かすワーカー（worker/ilab-core-worker.dll）に、公開に添えられた元（今の版の DNA と
// 実験の計画・雨の条件）を渡し、返ってきた計測と合否を公開の値と比べる。比べた結果（serverCheck）だけを残し、元は保存しない。
// ワーカーが無い・dotnet が無い・時間切れのときは比べない（公開は受け付ける。端末の値のままで、サイトにも何も出さない）。
import { spawn } from "node:child_process";
import { existsSync } from "node:fs";
import path from "node:path";
import type { Invention } from "./schema.ts";

export interface RecomputeResult { at: number; passed?: boolean | null; metrics?: Record<string, number>; error?: string }
export type Recomputer = (source: unknown) => Promise<{ results: RecomputeResult[] } | null>;

/** ワーカーの dll の場所：ILAB_WORKER_DLL か、リポジトリの worker/bin の Release・Debug。無ければ null（計算し直さない）。 */
export function findWorkerDll(root: string, env: NodeJS.ProcessEnv = process.env): string | null {
  const cands = [env.ILAB_WORKER_DLL ?? "", ...["Release", "Debug"].map((c) => path.join(root, "worker", "bin", c, "net9.0", "ilab-core-worker.dll"))];
  return cands.find((p) => p && existsSync(p)) ?? null;
}

/**
 * dotnet でワーカーを動かす計算し直し。resources はワーカーが読む表のフォルダー（proxy/data/resources。Unity の Resources と同じ名前で並ぶ）。
 * ワーカーには環境変数 ILAB_RESOURCES で渡し、Unity の Assets は読ませない（SERVICE_READINESS 116）。
 * 1 回の公開の実験は 40 件までで、雨の実験場 1 件は .NET で 0.1 秒ほど。起動を含めて timeoutMs で打ち切る。
 */
export function workerRecomputer(opts: { resources: string; dll: string; dotnet?: string; timeoutMs?: number }): Recomputer {
  return (source) => new Promise((resolve) => {
    const child = spawn(opts.dotnet ?? "dotnet", [opts.dll], {
      cwd: path.dirname(opts.dll), env: { ...process.env, ILAB_RESOURCES: opts.resources }, stdio: ["pipe", "pipe", "pipe"], windowsHide: true,
    });
    const out: Buffer[] = [];
    let done = false;
    const finish = (v: { results: RecomputeResult[] } | null) => { if (!done) { done = true; clearTimeout(timer); resolve(v); } };
    const timer = setTimeout(() => { child.kill(); finish(null); }, opts.timeoutMs ?? 30_000);
    child.stdout.on("data", (c: Buffer) => out.push(c));
    child.stderr.on("data", () => {});
    child.on("error", () => finish(null));
    child.on("close", (code) => {
      if (code !== 0) return finish(null);
      try {
        const v = JSON.parse(Buffer.concat(out).toString("utf8")) as { results?: unknown };
        finish(Array.isArray(v.results) ? { results: v.results as RecomputeResult[] } : null);
      } catch { finish(null); }
    });
    child.stdin.on("error", () => {});
    child.stdin.end(JSON.stringify(source));
  });
}

/** 計測の値がそろったとみなす幅：公開は小数 4 桁に丸めるので、0.001 か、大きい方の 0.5 % の大きい方。 */
export function sameValue(a: number, b: number): boolean {
  return Math.abs(a - b) <= Math.max(1e-3, 0.005 * Math.max(Math.abs(a), Math.abs(b)));
}

/**
 * 計算し直した結果を公開の実験に付ける（serverCheck）。端末が送った serverCheck は先に消す。
 * 公開に出ている計測のうち、計算し直した結果にあるものを比べる。合否が違えば "passed" を違った項目に入れる。
 */
export function applyServerCheck(inv: Invention, results: RecomputeResult[] | null): void {
  for (const e of inv.experiments) delete e.serverCheck;
  if (!results) return;
  for (const r of results) {
    const e = Number.isInteger(r.at) ? inv.experiments[r.at] : undefined;
    if (!e) continue;
    if (r.error || !r.metrics) { e.serverCheck = { status: "error", keys: [] }; continue; }
    const keys: string[] = [];
    if ((r.passed ?? null) !== e.passed) keys.push("passed");
    for (const m of e.metrics) {
      const v = r.metrics[m.key];
      if (typeof v !== "number" || !sameValue(m.value, v)) keys.push(m.key);
    }
    e.serverCheck = { status: keys.length ? "mismatch" : "match", keys: keys.slice(0, 16) };
  }
}

/** 公開を受け取るときの計算し直し：元があれば計算し直して照合し、元は消す（保存しない）。 */
export async function recheckPublication(inv: Invention, recompute: Recomputer | null | undefined): Promise<void> {
  const source = inv.recompute;
  delete inv.recompute;
  let results: RecomputeResult[] | null = null;
  if (source && recompute) results = (await recompute(source).catch(() => null))?.results ?? null;
  applyServerCheck(inv, results);
}
