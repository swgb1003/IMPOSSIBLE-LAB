// 図面（STEP）を発明の基本の形と寸法から OpenCascade（LGPL-2.1。npm の opencascade.js を改変せずに使う）で作り、
// 形（STL）は同じ形の決まりで、部品ごとの閉じたメッシュを自分で作る（2026-12-07。SERVICE_READINESS 115）。
// ・部品ごとに閉じた立体を作り、足し合わせずに 1 つの STEP（立体の集まり）にする。部品どうしが点や面で接していると、
//   足し合わせ（ブール演算）が失敗して部品が消えることがあるため（試したときは、楕円体と箱が 1 点で接して楕円体が消えた）。
// ・形の決まりはアプリと同じ（Core/ShapeDistance.cs・FormMesher.cs）：
//   箱 = 大きさそのもの／球 = 半径が大きさの半分の楕円体／円柱 = 高さ y・断面の半径 x/2・z/2（車輪とローラーは横倒しで軸が x）／
//   カプセル = Unity のカプセル（高さ 2・半径 0.5）を (x, y/2, z) に伸ばした形／ドーム = 下が開いた曲面の板（厚さは直径の 3 %、3〜15 mm）／
//   円すい = 上の直径が下の 30 % の円すい台／輪 = 寝かせた輪（太さは高さと、直径の 1/4 の小さい方）。
// ・座標：アプリは上が y・前が z（左手系）。STEP は上が Z の右手系にして、アプリの (x, y, z) を (x, z, y) に置く。単位は mm。
// ・覆いのドームの仕上げ（傘の形）と品番の見た目は、アプリの見た目だけにあり、STEP には入らない（DNA の形のまま）。
import { createRequire } from "node:module";
import { pathToFileURL } from "node:url";

export interface CadPart {
  id: string;
  shapeId: "box" | "cylinder" | "sphere" | "capsule" | "dome" | "cone" | "ring";
  /** 中心の位置（m、アプリの座標）。 */
  positionM: [number, number, number];
  /** 大きさ（m、アプリの部品の大きさ）。 */
  sizeM: [number, number, number];
  /** 横倒しの円柱（車輪・ローラー）は "x"。 */
  axis?: "x";
}

export interface CadResult {
  step: string;
  /** バイナリの STL。 */
  stl: Buffer;
  /** 立体の数と、OpenCascade で測った体積の合計（mm³）。 */
  solids: number;
  volumeMm3: number;
}

// eslint-disable-next-line @typescript-eslint/no-explicit-any
type Oc = any;
let ocPromise: Promise<Oc> | null = null;

/** OpenCascade を読み込む（初回は 10 秒ほどかかる。2 回目からは同じものを使う）。 */
export function openCascade(): Promise<Oc> {
  if (!ocPromise) {
    // 型の定義（9 MB）を型検査に読み込ませないよう、名前を変数で渡す
    const spec = createRequire(import.meta.url).resolve("opencascade.js/dist/node.js");
    ocPromise = import(pathToFileURL(spec).href).then((m) => m.default());
    ocPromise.catch(() => { ocPromise = null; });
  }
  return ocPromise;
}

const MM = 1000;
/** ドームの板の厚さ（m）：直径の 3 %、3〜15 mm（アプリの FormMesher.DomeThickness と同じ）。 */
export const domeThickness = (diameter: number) => Math.min(0.015, Math.max(0.003, diameter * 0.03));
/** 円すいの上の直径の割合（FormMesher.ConeTop）。 */
export const CONE_TOP = 0.3;
/** 輪の太さ（FormMesher.RingTube）。 */
export const ringTube = (s: [number, number, number]) => Math.min(s[1], Math.max(s[0], s[2]) * 0.25);

/** 部品の立体（mm、STEP の座標）。 */
function solidOf(oc: Oc, p: CadPart) {
  const s = p.sizeM.map((v) => Math.max(1e-4, Math.abs(v))) as [number, number, number];
  const [px, py, pz] = p.positionM;
  // 単位の形 u（中心が原点、上が Z）を、行列 m（3×3、行ごと）で伸ばして、中心へ動かす
  const place = (u: Oc, m: number[][]) => {
    const g = new oc.gp_GTrsf_1();
    g.SetVectorialPart(new oc.gp_Mat_2(m[0][0], m[0][1], m[0][2], m[1][0], m[1][1], m[1][2], m[2][0], m[2][1], m[2][2]));
    g.SetTranslationPart(new oc.gp_XYZ_2(px * MM, pz * MM, py * MM));
    return new oc.BRepBuilderAPI_GTransform_2(u, g, true).Shape();
  };
  // アプリの大きさ (x, y, z) は、STEP の (X, Y, Z) = (x, z, y)
  const diag = (x: number, y: number, z: number) => [[x * MM, 0, 0], [0, z * MM, 0], [0, 0, y * MM]];
  const pnt = (x: number, y: number, z: number) => new oc.gp_Pnt_3(x, y, z);
  const dirZ = () => new oc.gp_Dir_4(0, 0, 1);
  /** XZ 面の折れ線と円弧の輪郭を Z 軸のまわりに 1 周回した立体。 */
  const revolve = (edges: Oc[]) => {
    const w = new oc.BRepBuilderAPI_MakeWire_1();
    for (const e of edges) w.Add_1(e);
    const face = new oc.BRepBuilderAPI_MakeFace_15(w.Wire(), true).Face();
    return new oc.BRepPrimAPI_MakeRevol_1(face, new oc.gp_Ax1_2(pnt(0, 0, 0), dirZ()), 2 * Math.PI, false).Shape();
  };
  const line = (a: Oc, b: Oc) => new oc.BRepBuilderAPI_MakeEdge_3(a, b).Edge();
  const arc = (a: Oc, mid: Oc, b: Oc) => new oc.BRepBuilderAPI_MakeEdge_24(new oc.Handle_Geom_Curve_2(new oc.GC_MakeArcOfCircle_4(a, mid, b).Value().get())).Edge();

  switch (p.shapeId) {
    case "sphere":
      return place(new oc.BRepPrimAPI_MakeSphere_1(0.5).Shape(), diag(s[0], s[1], s[2]));
    case "cylinder": {
      const u = new oc.BRepPrimAPI_MakeCylinder_3(new oc.gp_Ax2_3(pnt(0, 0, -0.5), dirZ()), 0.5, 1).Shape();
      if (p.axis !== "x") return place(u, diag(s[0], s[1], s[2]));
      // 横倒し：軸がアプリの x（長さ y）、断面の半径はアプリの y 方向が x/2・z 方向が z/2。行列の向きは裏返らないもの（行列式が正）
      return place(u, [[0, 0, s[1] * MM], [s[2] * MM, 0, 0], [0, s[0] * MM, 0]]);
    }
    case "capsule": {
      // 半径 0.5・円柱の長さ 1・全体の高さ 2 のカプセルを (x, y/2, z) に伸ばす
      const sq = Math.SQRT1_2 * 0.5;
      const u = revolve([
        line(pnt(0, 0, -1), pnt(0, 0, 1)),
        arc(pnt(0, 0, 1), pnt(sq, 0, 0.5 + sq), pnt(0.5, 0, 0.5)),
        line(pnt(0.5, 0, 0.5), pnt(0.5, 0, -0.5)),
        arc(pnt(0.5, 0, -0.5), pnt(sq, 0, -0.5 - sq), pnt(0, 0, -1)),
      ]);
      return place(u, diag(s[0], s[1] / 2, s[2]));
    }
    case "dome": {
      // 半径 R の円盤の縁（高さ ±t/2）から、中央が h だけ盛り上がった球面の板。実寸（m）で作り、x・z を大きさに合わせる
      const R = Math.max(s[0], s[2]) / 2, t = domeThickness(R * 2), h = Math.max(s[1] - t, t * 0.2);
      const rho = (R * R + h * h) / (2 * h);
      const mid = (top: number) => {
        // 球面（中心 (0, top − rho)）の上の、縁と中央の間の点
        const x = R / 2;
        return pnt(x, 0, top - rho + Math.sqrt(rho * rho - x * x));
      };
      const shift = -h / 2;
      const outerTop = h + t / 2 + shift, innerTop = h - t / 2 + shift;
      const u = revolve([
        line(pnt(0, 0, innerTop), pnt(0, 0, outerTop)),
        arc(pnt(0, 0, outerTop), mid(outerTop), pnt(R, 0, t / 2 + shift)),
        line(pnt(R, 0, t / 2 + shift), pnt(R, 0, -t / 2 + shift)),
        arc(pnt(R, 0, -t / 2 + shift), mid(innerTop), pnt(0, 0, innerTop)),
      ]);
      return place(u, diag(s[0] / (2 * R), 1, s[2] / (2 * R)));
    }
    case "cone": {
      const u = new oc.BRepPrimAPI_MakeCone_3(new oc.gp_Ax2_3(pnt(0, 0, -0.5), dirZ()), 0.5, 0.5 * CONE_TOP, 1).Shape();
      return place(u, diag(s[0], s[1], s[2]));
    }
    case "ring": {
      const R = Math.max(s[0], s[2]) / 2, rt = ringTube(s) / 2, rc = Math.max(R - rt, rt);
      const u = new oc.BRepPrimAPI_MakeTorus_1(rc, rt).Shape();
      return place(u, diag(s[0] / (2 * R), 1, s[2] / (2 * R)));
    }
    default: {
      const u = new oc.BRepPrimAPI_MakeBox_3(pnt(-0.5, -0.5, -0.5), 1, 1, 1).Shape();
      return place(u, diag(s[0], s[1], s[2]));
    }
  }
}

/** 部品の立体を集めて、STEP（AP214、mm）と STL（ASCII、mm）を作る。 */
export async function cadOf(parts: CadPart[], name: string): Promise<CadResult> {
  const oc = await openCascade();
  const builder = new oc.BRep_Builder();
  const all = new oc.TopoDS_Compound();
  builder.MakeCompound(all);
  let volume = 0, solids = 0;
  for (const p of parts) {
    const shape = solidOf(oc, p);
    const props = new oc.GProp_GProps_1();
    // 伸ばした形（B スプライン）は、既定の積分では 1 % ほどずれるので、誤差の目標を決めて測る
    oc.BRepGProp.VolumeProperties_2(shape, props, 1e-6, true, false);
    volume += props.Mass();
    solids++;
    builder.Add(all, shape);
  }
  const progress = () => new oc.Message_ProgressRange_1();
  // 製品の名前（英数字だけ。CAD で文字化けしないように）
  oc.Interface_Static.SetCVal("write.step.product.name", name.replace(/[^\x20-\x7e]/g, "").trim() || "invention");
  const writer = new oc.STEPControl_Writer_1();
  writer.Transfer(all, oc.STEPControl_StepModelType.STEPControl_AsIs, true, progress());
  const stepPath = `/cad-${process.pid}-${Date.now()}.step`;
  writer.Write(stepPath);
  const step = oc.FS.readFile(stepPath, { encoding: "utf8" }) as string;
  oc.FS.unlink(stepPath);
  return { step, stl: stlOf(parts), solids, volumeMm3: volume };
}

// ---------------- 形（STL）：部品ごとの閉じたメッシュ ----------------
// OpenCascade の STL は面の継ぎ目で頂点がつながらず閉じた形にならなかった（FreeCAD で確かめた）ので、
// 同じ形の決まりで、継ぎ目の頂点を共有するメッシュを自分で作る。

type V3 = [number, number, number];
const SEG = 64, ARC = 32;

/** (半径, 高さ) の輪郭。両端が軸の上（r = 0）なら軸の点を 1 つにまとめる。loop は輪郭が閉じた輪（輪の断面）。 */
function profileOf(p: CadPart, s: V3): { pts: [number, number][]; loop: boolean } {
  const arc = (cz: number, r: number, a0: number, a1: number) =>
    Array.from({ length: ARC + 1 }, (_, i) => { const a = a0 + ((a1 - a0) * i) / ARC; return [r * Math.cos(a), cz + r * Math.sin(a)] as [number, number]; });
  switch (p.shapeId) {
    case "sphere": return { pts: arc(0, 0.5, -Math.PI / 2, Math.PI / 2), loop: false };
    case "cylinder": return { pts: [[0, -0.5], [0.5, -0.5], [0.5, 0.5], [0, 0.5]], loop: false };
    case "cone": return { pts: [[0, -0.5], [0.5, -0.5], [0.5 * CONE_TOP, 0.5], [0, 0.5]], loop: false };
    case "capsule": return { pts: [...arc(-0.5, 0.5, -Math.PI / 2, 0), ...arc(0.5, 0.5, 0, Math.PI / 2)], loop: false };
    case "dome": {
      const R = Math.max(s[0], s[2]) / 2, t = domeThickness(R * 2), h = Math.max(s[1] - t, t * 0.2);
      const rho = (R * R + h * h) / (2 * h), shift = -h / 2;
      const a = Math.asin(R / rho);
      // 下の面（中央 → 縁）、縁、上の面（縁 → 中央）
      const inner = Array.from({ length: ARC + 1 }, (_, i) => { const th = (a * i) / ARC; return [rho * Math.sin(th), h - t / 2 + shift - rho + rho * Math.cos(th)] as [number, number]; });
      const outer = inner.map(([r, z]) => [r, z + t] as [number, number]).reverse();
      return { pts: [...inner, ...outer], loop: false };
    }
    case "ring": {
      const R = Math.max(s[0], s[2]) / 2, rt = ringTube(s) / 2, rc = Math.max(R - rt, rt);
      return { pts: Array.from({ length: SEG / 2 }, (_, i) => { const a = (2 * Math.PI * i) / (SEG / 2); return [rc + rt * Math.cos(a), rt * Math.sin(a)] as [number, number]; }), loop: true };
    }
    default: return { pts: [], loop: false };
  }
}

/** 部品の閉じたメッシュ（三角形の頂点、mm、STEP と同じ座標）。 */
function meshOf(p: CadPart): V3[][] {
  const s = p.sizeM.map((v) => Math.max(1e-4, Math.abs(v))) as V3;
  const [px, py, pz] = p.positionM;
  // solidOf と同じ伸ばし方：単位の形（上が Z）→ 行列 → 中心
  let m: number[][];
  if (p.shapeId === "cylinder" && p.axis === "x") m = [[0, 0, s[1]], [s[2], 0, 0], [0, s[0], 0]];
  else if (p.shapeId === "capsule") m = [[s[0], 0, 0], [0, s[2], 0], [0, 0, s[1] / 2]];
  else if (p.shapeId === "dome" || p.shapeId === "ring") { const R = Math.max(s[0], s[2]) / 2; m = [[s[0] / (2 * R), 0, 0], [0, s[2] / (2 * R), 0], [0, 0, 1]]; }
  else m = [[s[0], 0, 0], [0, s[2], 0], [0, 0, s[1]]];
  const to = (v: V3): V3 => [
    (m[0][0] * v[0] + m[0][1] * v[1] + m[0][2] * v[2] + px) * MM,
    (m[1][0] * v[0] + m[1][1] * v[1] + m[1][2] * v[2] + pz) * MM,
    (m[2][0] * v[0] + m[2][1] * v[1] + m[2][2] * v[2] + py) * MM,
  ];
  const tris: V3[][] = [];
  if (p.shapeId === "box" || !["sphere", "cylinder", "cone", "capsule", "dome", "ring"].includes(p.shapeId)) {
    const c = (i: number): V3 => [i & 1 ? 0.5 : -0.5, i & 2 ? 0.5 : -0.5, i & 4 ? 0.5 : -0.5];
    for (const [a, b, cc, d] of [[0, 2, 3, 1], [4, 5, 7, 6], [0, 1, 5, 4], [2, 6, 7, 3], [0, 4, 6, 2], [1, 3, 7, 5]]) {
      tris.push([to(c(a)), to(c(b)), to(c(cc))], [to(c(a)), to(c(cc)), to(c(d))]);
    }
  } else {
    const { pts, loop } = profileOf(p, s);
    // 輪郭の点ごとに 1 周の頂点（軸の上の点は 1 つ）。同じ頂点を使い回すので、継ぎ目で閉じる
    const ring = pts.map(([r, z]) => r < 1e-9
      ? [to([0, 0, z])]
      : Array.from({ length: SEG }, (_, k) => { const a = (2 * Math.PI * k) / SEG; return to([r * Math.cos(a), r * Math.sin(a), z]); }));
    const n = loop ? pts.length : pts.length - 1;
    for (let i = 0; i < n; i++) {
      const A = ring[i], B = ring[(i + 1) % pts.length];
      for (let k = 0; k < SEG; k++) {
        const k1 = (k + 1) % SEG;
        if (A.length === 1 && B.length === 1) continue;
        if (A.length === 1) tris.push([A[0], B[k1], B[k]]);
        else if (B.length === 1) tris.push([A[k], A[k1], B[0]]);
        else tris.push([A[k], A[k1], B[k1]], [A[k], B[k1], B[k]]);
      }
    }
  }
  // 外向きにそろえる（符号つきの体積が負なら裏返す）
  const vol = tris.reduce((acc, [a, b, c]) => acc + (a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0]) + a[2] * (b[0] * c[1] - b[1] * c[0])) / 6, 0);
  return vol < 0 ? tris.map(([a, b, c]) => [a, c, b]) : tris;
}

/** 形（バイナリの STL、mm）。部品ごとに閉じたメッシュ（足し合わせない）。 */
export function stlOf(parts: CadPart[]): Buffer {
  const tris = parts.flatMap(meshOf);
  const buf = Buffer.alloc(84 + tris.length * 50);
  buf.write("IMPOSSIBLE LAB invention (mm)", 0, "ascii");
  buf.writeUInt32LE(tris.length, 80);
  let o = 84;
  for (const [a, b, c] of tris) {
    const u = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], v = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
    const nx = u[1] * v[2] - u[2] * v[1], ny = u[2] * v[0] - u[0] * v[2], nz = u[0] * v[1] - u[1] * v[0];
    const l = Math.hypot(nx, ny, nz) || 1;
    for (const f of [nx / l, ny / l, nz / l, ...a, ...b, ...c]) { buf.writeFloatLE(f, o); o += 4; }
    buf.writeUInt16LE(0, o); o += 2;
  }
  return buf;
}

/** STL の体積（mm³。試験で、STEP の体積と比べる）。 */
export function stlVolume(stl: Buffer): number {
  const n = stl.readUInt32LE(80);
  let v = 0;
  for (let i = 0; i < n; i++) {
    const f = (k: number) => stl.readFloatLE(84 + i * 50 + 12 + k * 4);
    const a = [f(0), f(1), f(2)], b = [f(3), f(4), f(5)], c = [f(6), f(7), f(8)];
    v += (a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0]) + a[2] * (b[0] * c[1] - b[1] * c[0])) / 6;
  }
  return v;
}

/** 公開データの部品のうち、図面に使える部品（形の種類と位置がある設計の部品）。前の公開には無いので空になる。 */
export function cadPartsOf(parts: { id: string; shapeId?: string; positionM?: [number, number, number]; sizeM: [number, number, number]; axis?: "x"; origin?: string }[]): CadPart[] {
  return parts.filter((p) => p.shapeId && p.positionM && (p.origin ?? "design") === "design")
    .map((p) => ({ id: p.id, shapeId: p.shapeId as CadPart["shapeId"], positionM: p.positionM!, sizeM: p.sizeM, axis: p.axis }));
}
