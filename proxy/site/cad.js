// 図面と形の書き出し（ログインした開発者など）。試作品の GLB から、このブラウザの中で作る。
// ・三面図（DXF）：単位 mm・第三角法（正面図の上に平面図、右に右側面図）。折れ目の線と、その向きから見た輪郭の線を描く。
//   隠れた線は消していない。全体の幅・高さ・奥行の寸法を入れる。文字は CAD で文字化けしないよう英数字だけにする。
// ・形（STL）：単位 mm のバイナリ STL。
// ・見本の図（板の空いた所に出す）：三面図は DXF と同じ線の SVG、形は色を外した灰色の立体、3D は色つきの立体。
import * as THREE from "three";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
import { STLExporter } from "three/addons/exporters/STLExporter.js";
import { mergeVertices } from "three/addons/utils/BufferGeometryUtils.js";

const MM = 1000;

function load(url) {
  return new Promise((resolve, reject) => new GLTFLoader().load(url, (g) => { g.scene.updateMatrixWorld(true); resolve(g.scene); }, undefined, reject));
}

/** 形（STL、mm）。 */
export async function stlOf(url) {
  const root = await load(url);
  root.scale.setScalar(MM);
  root.updateMatrixWorld(true);
  const data = new STLExporter().parse(root, { binary: true });
  return { blob: new Blob([data], { type: "model/stl" }), ext: "stl" };
}

/** 辺と、その辺をはさむ面の向き（世界座標、mm）。 */
function edgesOf(root) {
  const edges = [];
  root.traverse((o) => {
    if (!o.isMesh || !o.visible) return;
    const g0 = new THREE.BufferGeometry();
    // 頂点を小さい整数で持つ GLB（KHR_mesh_quantization）もあるので、小数に直してから拡大する
    const p0 = o.geometry.getAttribute("position"), f = new Float32Array(p0.count * 3);
    for (let i = 0; i < p0.count; i++) { f[i * 3] = p0.getX(i); f[i * 3 + 1] = p0.getY(i); f[i * 3 + 2] = p0.getZ(i); }
    g0.setAttribute("position", new THREE.BufferAttribute(f, 3));
    if (o.geometry.index) g0.setIndex(o.geometry.index.clone());
    const g = mergeVertices(g0, 1e-5);
    g.applyMatrix4(new THREE.Matrix4().makeScale(MM, MM, MM).multiply(o.matrixWorld));
    const pos = g.getAttribute("position"), idx = g.index;
    const v = (i) => new THREE.Vector3().fromBufferAttribute(pos, i);
    const map = new Map();
    const tri = idx ? idx.count / 3 : pos.count / 3;
    for (let t = 0; t < tri; t++) {
      const ids = [0, 1, 2].map((k) => (idx ? idx.getX(t * 3 + k) : t * 3 + k));
      const [a, b, c] = ids.map(v);
      const n = new THREE.Vector3().subVectors(b, a).cross(new THREE.Vector3().subVectors(c, a));
      if (n.lengthSq() < 1e-12) continue;
      n.normalize();
      for (const [i, j] of [[ids[0], ids[1]], [ids[1], ids[2]], [ids[2], ids[0]]]) {
        const key = i < j ? `${i}_${j}` : `${j}_${i}`;
        const e = map.get(key);
        if (e) e.n.push(n); else map.set(key, { a: v(i), b: v(j), n: [n] });
      }
    }
    edges.push(...map.values());
  });
  return edges;
}

const CREASE = Math.cos((30 * Math.PI) / 180);

/** その向きから見て描く辺：面の境目・30° 以上の折れ目・輪郭（両側の面の向きが表と裏に分かれる辺）。 */
function visibleEdge(e, dir) {
  if (e.n.length !== 2) return true;
  const [n1, n2] = e.n;
  if (n1.dot(n2) < CREASE) return true;
  return Math.sign(n1.dot(dir)) !== Math.sign(n2.dot(dir));
}

/** 三面図の線と文字（mm）。segs：[x1, y1, x2, y2, 層]、texts：[x, y, 高さ, 文字, 層]。 */
function drawingOf(root, title) {
  const box = new THREE.Box3().setFromObject(root);
  const min = box.min.clone().multiplyScalar(MM), max = box.max.clone().multiplyScalar(MM);
  const W = max.x - min.x, H = max.y - min.y, D = max.z - min.z;
  const big = Math.max(W, H, D, 1);
  const gap = big * 0.3 + 40, txt = Math.max(4, big * 0.035), off = big * 0.12 + 10;
  const edges = edgesOf(root);
  const segs = [], texts = [];
  const line = (x1, y1, x2, y2, layer = "SHAPE") => segs.push([x1, y1, x2, y2, layer]);
  const text = (x, y, h, s, layer = "TEXT") => texts.push([x, y, h, s, layer]);

  // 正面図：+Z の側から見る（x 右・y 上）。平面図：上から見て正面図の上へ（手前ほど下）。右側面図：+X の側から見て正面図の右へ（手前ほど左）
  const views = [
    { dir: new THREE.Vector3(0, 0, 1), map: (p) => [p.x - min.x, p.y - min.y] },
    { dir: new THREE.Vector3(0, 1, 0), map: (p) => [p.x - min.x, H + gap + (max.z - p.z)] },
    { dir: new THREE.Vector3(1, 0, 0), map: (p) => [W + gap + (max.z - p.z), p.y - min.y] },
  ];
  for (const vw of views) {
    const seen = new Set();
    for (const e of edges) {
      if (!visibleEdge(e, vw.dir)) continue;
      const [x1, y1] = vw.map(e.a), [x2, y2] = vw.map(e.b);
      if (Math.hypot(x2 - x1, y2 - y1) < 0.05) continue;
      const k = [x1, y1, x2, y2].map((n) => Math.round(n * 20)).join(",");
      const k2 = [x2, y2, x1, y1].map((n) => Math.round(n * 20)).join(",");
      if (seen.has(k) || seen.has(k2)) continue;
      seen.add(k);
      line(x1, y1, x2, y2);
    }
  }
  text(0, H + txt * 0.6, txt * 0.8, "FRONT");
  text(0, H + gap + D + txt * 0.6, txt * 0.8, "TOP");
  text(W + gap, H + txt * 0.6, txt * 0.8, "RIGHT");

  // 寸法：幅（正面図の下）・高さ（正面図の左）・奥行（右側面図の下）
  const dimH = (x1, x2, y, label) => {
    line(x1, 0, x1, y - txt * 0.4, "DIM"); line(x2, 0, x2, y - txt * 0.4, "DIM");
    line(x1, y, x2, y, "DIM");
    line(x1, y, x1 + txt * 0.6, y + txt * 0.25, "DIM"); line(x1, y, x1 + txt * 0.6, y - txt * 0.25, "DIM");
    line(x2, y, x2 - txt * 0.6, y + txt * 0.25, "DIM"); line(x2, y, x2 - txt * 0.6, y - txt * 0.25, "DIM");
    text((x1 + x2) / 2 - txt * label.length * 0.3, y - txt * 1.5, txt, label, "DIM");
  };
  dimH(0, W, -off, `W ${Math.round(W)}`);
  dimH(W + gap, W + gap + D, -off, `D ${Math.round(D)}`);
  const x = -off;
  line(0, 0, x - txt * 0.4, 0, "DIM"); line(0, H, x - txt * 0.4, H, "DIM");
  line(x, 0, x, H, "DIM");
  line(x, 0, x - txt * 0.25, txt * 0.6, "DIM"); line(x, 0, x + txt * 0.25, txt * 0.6, "DIM");
  line(x, H, x - txt * 0.25, H - txt * 0.6, "DIM"); line(x, H, x + txt * 0.25, H - txt * 0.6, "DIM");
  text(x - txt * 5, H / 2, txt, `H ${Math.round(H)}`, "DIM");
  if (title) text(0, -off - txt * 4, txt, `IMPOSSIBLE LIBRARY  ${title}  UNIT mm  THIRD-ANGLE PROJECTION  HIDDEN LINES SHOWN`);
  return { segs, texts };
}

/** 三面図（DXF R12、mm）。 */
export async function dxfOf(url, title) {
  const { segs, texts } = drawingOf(await load(url), title);
  const out = ["0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", "AC1009", "9", "$INSUNITS", "70", "4", "0", "ENDSEC", "0", "SECTION", "2", "ENTITIES"];
  const f = (n) => String(Math.round(n * 1000) / 1000);
  for (const [x1, y1, x2, y2, layer] of segs) out.push("0", "LINE", "8", layer, "10", f(x1), "20", f(y1), "30", "0", "11", f(x2), "21", f(y2), "31", "0");
  for (const [x, y, h, s, layer] of texts) out.push("0", "TEXT", "8", layer, "10", f(x), "20", f(y), "30", "0", "40", f(h), "1", s.replace(/[^\x20-\x7e]/g, ""));
  out.push("0", "ENDSEC", "0", "EOF");
  return { blob: new Blob([out.join("\r\n") + "\r\n"], { type: "application/dxf" }), ext: "dxf" };
}

/** 三面図の見本（SVG の data URL）。線の色は板の文字の色、寸法は控えめな色。 */
function drawingSvg({ segs, texts }, ink, dim) {
  let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
  const grow = (x, y) => { minX = Math.min(minX, x); minY = Math.min(minY, y); maxX = Math.max(maxX, x); maxY = Math.max(maxY, y); };
  for (const [x1, y1, x2, y2] of segs) { grow(x1, y1); grow(x2, y2); }
  for (const [x, y, h, s] of texts) { grow(x, y); grow(x + h * s.length * 0.6, y + h); }
  const pad = (maxX - minX) * 0.03, w = maxX - minX + pad * 2, h = maxY - minY + pad * 2;
  const X = (x) => (x - minX + pad).toFixed(1), Y = (y) => (maxY - y + pad).toFixed(1); // DXF は上が +、SVG は下が +
  const stroke = w / 500;
  const path = (layer) => segs.filter((s) => s[4] === layer).map(([x1, y1, x2, y2]) => `M${X(x1)} ${Y(y1)}L${X(x2)} ${Y(y2)}`).join("");
  const words = texts.map(([x, y, th, s, layer]) => `<text x="${X(x)}" y="${Y(y)}" font-size="${(th * 1.15).toFixed(1)}" fill="${layer === "DIM" ? dim : ink}">${s}</text>`).join("");
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w.toFixed(1)} ${h.toFixed(1)}" font-family="sans-serif">`
    + `<path d="${path("SHAPE")}" stroke="${ink}" stroke-width="${stroke}" fill="none" stroke-linecap="round"/>`
    + `<path d="${path("DIM")}" stroke="${dim}" stroke-width="${stroke}" fill="none"/>${words}</svg>`;
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
}

/** 立体の見本（PNG の data URL）。gray のときは色と模様を外した灰色（STL には色が無いので）。 */
async function solidPng(root, gray, w, h) {
  const { createRenderer, createScene, measure, aim } = await import("./stage3d.js");
  const canvas = document.createElement("canvas");
  canvas.width = w; canvas.height = h;
  const renderer = createRenderer({ canvas, preserveDrawingBuffer: true });
  renderer.setPixelRatio(1);
  renderer.setSize(w, h, false);
  try {
    const scene = createScene(renderer);
    const model = root.clone(true);
    if (gray) {
      const mat = new THREE.MeshStandardMaterial({ color: 0xb9c2c6, roughness: 0.62, metalness: 0.05 });
      model.traverse((o) => { if (o.isMesh) o.material = mat; });
    }
    scene.add(model);
    const m = measure(model);
    const cam = new THREE.PerspectiveCamera(28, w / h, 0.01, 100);
    aim(cam, m.center, m.radius * 0.8, 0.6, 0.38);
    renderer.render(scene, cam);
    return canvas.toDataURL("image/png");
  } finally {
    renderer.dispose();
    renderer.forceContextLoss?.();
  }
}

/**
 * 見本の図 3 枚：dxf（三面図の線）・stl（灰色の立体）・glb（色つきの立体）。
 * 立体が描けない画面（WebGL が使えない）では、三面図だけを返す。
 */
export async function thumbsOf(url, { w = 640, h = 480, ink = "#e7eef0", dim = "#8b989d" } = {}) {
  const root = await load(url);
  const out = { dxf: drawingSvg(drawingOf(root, ""), ink, dim) };
  try {
    out.stl = await solidPng(root, true, w, h);
    out.glb = await solidPng(root, false, w, h);
  } catch { /* 立体は描けなくても、三面図は出す */ }
  return out;
}
