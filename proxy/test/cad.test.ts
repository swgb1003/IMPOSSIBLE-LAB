// 図面（STEP）と形（STL）を基本の形から作る（2026-12-07。SERVICE_READINESS 115）。OpenCascade の読み込みに 10 秒ほどかかる。
import { test } from "node:test";
import assert from "node:assert/strict";
import { cadOf, cadPartsOf, stlVolume, CONE_TOP, ringTube, type CadPart } from "../src/cad.ts";

const P = (id: string, shapeId: CadPart["shapeId"], sizeM: [number, number, number], positionM: [number, number, number] = [0, 0, 0], axis?: "x"): CadPart =>
  ({ id, shapeId, sizeM, positionM, axis });

test("cad: every shape becomes a closed solid with the app's volume (mm)", { timeout: 120_000 }, async () => {
  const x = 0.2, y = 0.1, z = 0.3;
  const cases: [CadPart, number][] = [
    [P("box", "box", [x, y, z]), x * y * z],
    [P("sphere", "sphere", [x, y, z], [1, 0, 0]), (Math.PI / 6) * x * y * z],
    [P("cyl", "cylinder", [x, y, z], [2, 0, 0]), (Math.PI / 4) * x * z * y],
    [P("wheel", "cylinder", [x, y, z], [3, 0, 0], "x"), (Math.PI / 4) * x * z * y],
    // カプセル：長さ y/2 の楕円の柱 ＋ 半径 (x/2, y/4, z/2) の楕円体 = (π/8 + π/12) x y z
    [P("capsule", "capsule", [x, y, z], [4, 0, 0]), (Math.PI / 8 + Math.PI / 12) * x * y * z],
    [P("cone", "cone", [x, y, z], [5, 0, 0]), (Math.PI / 3) * (0.25 + 0.5 * 0.5 * CONE_TOP + 0.25 * CONE_TOP * CONE_TOP) * x * y * z],
  ];
  // 輪：直径 0.3・太さ min(0.05, 0.075)
  const ring = P("ring", "ring", [0.3, 0.05, 0.3], [6, 0, 0]);
  const rt = ringTube(ring.sizeM) / 2, rc = 0.15 - rt;
  cases.push([ring, 2 * Math.PI * Math.PI * rc * rt * rt]);
  for (const [p, v] of cases) {
    const r = await cadOf([p], "t");
    assert.equal(r.solids, 1);
    assert.ok(Math.abs(r.volumeMm3 / 1e9 - v) / v < 0.001, `${p.id}: ${r.volumeMm3 / 1e9} vs ${v}`);
    assert.match(r.step, /MANIFOLD_SOLID_BREP/);
    assert.match(r.step, /SI_UNIT\(\.MILLI\.,\.METRE\.\)/);
    // STL は同じ形を多角形で近づけたもの（周 64・輪郭 32 分割。体積は 1 % 以内で、少し小さい）
    const sv = stlVolume(r.stl) / 1e9;
    assert.ok(sv > 0 && Math.abs(sv - v) / v < 0.01, `${p.id} STL: ${sv} vs ${v}`);
  }
});

test("cad: the dome is a thin curved plate; parts stay separate solids in one STEP", { timeout: 120_000 }, async () => {
  const dome = P("canopy", "dome", [0.6, 0.12, 0.6], [0, 0.4, 0]);
  const r = await cadOf([dome, P("pole", "cylinder", [0.02, 0.8, 0.02]), P("base", "box", [0.3, 0.05, 0.3], [0, -0.425, 0])], "Shade 1");
  assert.equal(r.solids, 3);
  assert.equal((r.step.match(/MANIFOLD_SOLID_BREP/g) ?? []).length, 3, "接していても足し合わせずに、3 つの立体のまま");
  // ドームは上の面と下の面を縦に t だけずらした板なので、体積 = 円盤の面積 × t（厚さは直径の 3 % = 18 mm → 15 mm に丸める）
  const t = 0.015, R = 0.3;
  const plate = Math.PI * R * R * t;
  const domeOnly = (await cadOf([dome], "d")).volumeMm3 / 1e9;
  assert.ok(Math.abs(domeOnly - plate) / plate < 0.001, `${domeOnly} vs ${plate}`);
  assert.equal(r.stl.length, 84 + r.stl.readUInt32LE(80) * 50);
  assert.match(r.step, /Shade 1/);
});

test("cad: only design parts with a shape and position are drawn", () => {
  const parts = cadPartsOf([
    { id: "a", shapeId: "box", positionM: [0, 0, 0], sizeM: [1, 1, 1], origin: "design" },
    { id: "b", sizeM: [1, 1, 1], origin: "design" },
    { id: "assumed-battery", shapeId: "box", positionM: [0, 0, 0], sizeM: [1, 1, 1], origin: "assumed" },
  ]);
  assert.deepEqual(parts.map((p) => p.id), ["a"]);
});
