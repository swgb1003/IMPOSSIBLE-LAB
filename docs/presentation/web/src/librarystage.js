// 6枚目 IMPOSSIBLE LIBRARY の背景：ライブラリーに公開されている発明の 3D を、発明台の橙の輪に1つずつ載せて奥へ並べる。
// 描画装置は World と同じものを使う。模型はどれも同じくらいの大きさにそろえ（実物の大きさは違う）、ゆっくり回す。
import { THREE, createScene, loadModel, measure, stageRing, dress } from "./stage3d.js";

// 手前から奥へ。最初は LAB の動画で公開した雨よけ（rain：3 枚目に浮かぶのと同じ模型）
const KEYS = ["rain", "lift", "lib-light", "lib-pack", "lib-canopy", "lib-heater", "lib-phone"];
const SIZE = 0.9;        // 模型の大きさ（いちばん長い辺, m）
const GAP = 2.0;         // 台と台の間（m）

export class LibraryStage {
  constructor(renderer) {
    this.renderer = renderer;
    this.scene = createScene(renderer);
    this.scene.environmentIntensity = 0.5;
    this.camera = new THREE.PerspectiveCamera(30, 1920 / 1080, 0.05, 120);
    this.items = [];
    this.ready = this.build();
  }

  async build() {
    const S = this.scene;
    // 手前の右から、奥の左へ斜めに並べる（文字は左下）
    const dir = new THREE.Vector3(-0.3, 0, -0.95).normalize();
    const start = new THREE.Vector3(2.0, 0, -0.5);
    const roots = await Promise.all(KEYS.map((k) => loadModel(null, k).catch(() => null)));
    const all = new THREE.Group();
    roots.forEach((root, i) => {
      if (!root) return;
      const m0 = measure(root);
      const s = SIZE / Math.max(m0.size.x, m0.size.y, m0.size.z);
      root.scale.setScalar(s);
      root.updateMatrixWorld(true);
      const m = measure(root);
      const at = start.clone().addScaledVector(dir, GAP * i);
      // 模型の足元を床に、真ん中を台の中心に
      const spin = new THREE.Group();
      root.position.set(-m.center.x, -m.floor + 0.02, -m.center.z);
      spin.add(root);
      spin.position.copy(at);
      spin.rotation.y = 0.6 + i * 0.9;
      all.add(spin);
      all.add(stageRing(at, 0.003, Math.max(m.halfWidth, SIZE * 0.42)));
      this.items.push({ spin, base: spin.rotation.y });
    });
    S.add(all);
    all.updateMatrixWorld(true);
    const m = measure(all);
    this.m = m;
    // 光と床：並び全体を1つの撮影台として照らす（床は奥ほど明るく、外へ向かって黒に溶ける）
    this.lights = await dress(S, all, { ...m, radius: m.radius * 0.8 }, { floating: false });
  }

  show(t0) { this.t0 = t0; }

  render(t, time) {
    for (const [i, it] of this.items.entries()) it.spin.rotation.y = it.base + time * 0.22 * (i % 2 ? -1 : 1);
    // 並びに沿って、ゆっくり横へ動く
    const drift = Math.sin(time * 0.12) * 0.3;
    const at = new THREE.Vector3(0.1 + drift * 0.5, 0.15, -4.5);
    const pos = new THREE.Vector3(0.9 + drift, 2.5, 6.4);
    this.camera.position.copy(pos);
    this.camera.lookAt(at);
    this.camera.updateMatrixWorld(true);
    this.lights.light(-0.35);
    this.renderer.render(this.scene, this.camera);
  }
}
