import { test } from "node:test";
import assert from "node:assert/strict";
import { mkdirSync, mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { DATA_FILES, staleFiles } from "../tools/export-data.ts";

// サーバーが読む表（proxy/data）は、Unity の Assets と ArtSource の元を写したもの（SERVICE_READINESS 116）。
// 元を変えて npm run export-data を忘れると、ここで落ちる。
test("proxy/data matches the source tables (npm run export-data)", () => {
  assert.deepEqual(staleFiles(), [], "npm run export-data で書き出し直す");
});

test("a changed or missing copy is reported as stale", () => {
  const root = mkdtempSync(path.join(tmpdir(), "ilab-data-"));
  const data = path.join(root, "data");
  for (const [src, dst] of DATA_FILES) {
    mkdirSync(path.dirname(path.join(root, src)), { recursive: true });
    writeFileSync(path.join(root, src), "{}");
    mkdirSync(path.dirname(path.join(data, dst)), { recursive: true });
    writeFileSync(path.join(data, dst), "{}");
  }
  assert.deepEqual(staleFiles(root, data), []);
  writeFileSync(path.join(data, DATA_FILES[0][1]), "{ }");
  assert.deepEqual(staleFiles(root, data), [DATA_FILES[0][1]]);
});

// SERVICE_READINESS 17：proxy/catalog.json が C#（ImpossibleLab.Core.LabCatalog）からの書き出しと同じか。Unity が無くても .NET のワーカーで比べる
test("proxy/catalog.json matches the C# catalog (skipped without the worker)", async (t) => {
  const { execFileSync } = await import("node:child_process");
  const { readFileSync } = await import("node:fs");
  const { findWorkerDll } = await import("../src/library/recompute.ts");
  const root = path.join(import.meta.dirname, "..", "..");
  const dll = findWorkerDll(root);
  if (!dll) { t.skip("worker/bin にワーカーが無い（dotnet build worker/ImpossibleLab.Core.Worker.csproj で作る）"); return; }
  const now = JSON.parse(execFileSync("dotnet", [dll, "--catalog"], { cwd: root, encoding: "utf8", maxBuffer: 64 * 1024 * 1024, windowsHide: true }));
  const onDisk = JSON.parse(readFileSync(path.join(root, "proxy", "catalog.json"), "utf8"));
  assert.deepEqual(onDisk, now, "proxy/catalog.json が古い：ワーカーの --catalog で書き出し直す");
});
