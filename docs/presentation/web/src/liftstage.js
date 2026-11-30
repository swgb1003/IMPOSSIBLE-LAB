// アゲルくん（だんボール持ち上げリフト）の 3D。描画装置は World と同じものを使う。
//   explode：部品が少し離れて浮き、部品ごとの重さの札が横に付く（札は HTML。ここで画面の位置を決める）
//   print  ：下から1層ずつ積み上がる（3D 印刷の見立て。切り口に水色の輪）
import { THREE, createScene, loadModel, measure, stageRing, dress } from "./stage3d.js";

const ease = (x) => 1 - Math.pow(1 - Math.min(1, Math.max(0, x)), 3);
const smooth = (x) => { x = Math.min(1, Math.max(0, x)); return x * x * (3 - 2 * x); };

export class LiftStage {
  constructor(renderer) {
    this.renderer = renderer;
    this.scene = createScene(renderer);
    this.scene.environmentIntensity = 0.5;
    this.camera = new THREE.PerspectiveCamera(24, 1920 / 1080, 0.05, 80);
    this.mode = null;
    this.tags = [];
    this.ready = this.build();
  }

  async build() {
    const S = this.scene;
    const root = await loadModel(null, "lift");
    this.root = root;
    const m = measure(root);
    this.m = m;
    root.position.x -= m.center.x; root.position.z -= m.center.z;
    root.updateMatrixWorld(true);
    this.m = measure(root);
    this.lights = await dress(S, root, this.m, { floating: false });
    S.add(root);
    this.ring = stageRing(new THREE.Vector3(0, 0, 0), this.m.floor, this.m.halfWidth);
    S.add(this.ring);
    const top = root.getObjectByName("invention") ?? root;
    this.parts = top.children.filter((o) => o.name);
    const box = new THREE.Box3();
    const c = this.m.center, H = this.m.size.y;
    for (const p of this.parts) {
      box.setFromObject(p);
      const pc = box.getCenter(new THREE.Vector3());
      const d = pc.clone().sub(c);
      const flat = new THREE.Vector3(d.x, 0, d.z);
      if (flat.lengthSq() > 1e-6) flat.normalize();
      const away = new THREE.Vector3(d.x * 0.7, d.y * 0.35, d.z * 0.7).addScaledVector(flat, H * 0.08);
      const local = p.parent.worldToLocal(pc.clone().add(away)).sub(p.parent.worldToLocal(pc.clone()));
      p.userData.rest = p.position.clone();
      p.userData.away = local;
      p.userData.center = pc;
    }
    // 3D 印刷の見立て：切り取る面（下から上へ）と、切り口の水色の輪
    this.clip = new THREE.Plane(new THREE.Vector3(0, -1, 0), 0);
    root.traverse((n) => { if (n.isMesh) { n.material = n.material.clone(); n.material.clippingPlanes = []; } });
    const R = Math.max(this.m.size.x, this.m.size.z) * 0.62;
    this.layer = new THREE.Mesh(new THREE.RingGeometry(R * 0.98, R, 128), new THREE.MeshBasicMaterial({ color: 0x2fe3e6, side: THREE.DoubleSide, transparent: true, opacity: 0.9 }));
    this.layer.rotation.x = -Math.PI / 2;
    this.layer.visible = false;
    S.add(this.layer);
  }

  /** 部品の重さの札（HTML の [data-part]）を受け取る。 */
  bindTags(nodes) { this.tags = nodes.map((el) => ({ el, part: this.parts?.find((p) => p.name === el.dataset.part) })); }

  show(mode, t0) {
    this.mode = mode;
    this.t0 = t0;
    const printing = mode === "print";
    this.renderer.localClippingEnabled = printing;
    this.root.traverse((n) => { if (n.isMesh) n.material.clippingPlanes = printing ? [this.clip] : []; });
    this.layer.visible = printing;
  }

  render(t, time) {
    const m = this.m, H = m.size.y;
    let yaw, pos, at;
    if (this.mode === "explode") {
      const k = smooth((t - 0.3) / 1.4);
      for (const p of this.parts) p.position.copy(p.userData.rest).addScaledVector(p.userData.away, k);
      yaw = -0.55 + Math.sin(time * 0.25) * 0.08;
      at = new THREE.Vector3(m.center.x - 0.95, m.center.y + 0.05, m.center.z);
      pos = at.clone().add(new THREE.Vector3(Math.sin(yaw) * 6.6, 0.9, Math.cos(yaw) * 6.6));
      this.camera.clearViewOffset();
    } else {
      for (const p of this.parts) p.position.copy(p.userData.rest);
      yaw = 0.5 + time * 0.18;
      // 下から積み上がる（5 秒で上まで。上まで行ったら少し止まって、またはじめから）
      const cycle = 6.5, u = ((t % cycle) / 5);
      const h = m.floor + (H + 0.02) * Math.min(1, ease(u));
      this.clip.constant = h;
      this.layer.position.set(m.center.x, h, m.center.z);
      this.layer.material.opacity = u < 1 ? 0.9 : Math.max(0, 0.9 - (u - 1) * 3);
      at = new THREE.Vector3(m.center.x, m.center.y - 0.05, m.center.z);
      pos = at.clone().add(new THREE.Vector3(Math.sin(yaw) * 6.4, 1.1, Math.cos(yaw) * 6.4));
      this.camera.setViewOffset(1920, 1080, -330, 0, 1920, 1080);   // 試作品を右へ寄せる（文字は左）
    }
    this.camera.position.copy(pos);
    this.camera.lookAt(at);
    this.camera.updateMatrixWorld(true);
    this.lights.light(yaw);
    this.renderer.render(this.scene, this.camera);
    if (this.mode === "explode") this.placeTags(t);
  }

  /** 札を部品の横に置く（右の部品は右へ、左は左へ。重なれば下へずらす）。座標は舞台（1920×1080）の値。 */
  placeTags(t) {
    const show = smooth((t - 1.2) / 0.6);
    const v = new THREE.Vector3(), box = new THREE.Box3();
    const cx = (() => { v.copy(this.m.center).project(this.camera); return (v.x + 1) / 2 * 1920; })();
    const list = this.tags.filter((g) => g.part).map((g) => {
      box.setFromObject(g.part).getCenter(v).project(this.camera);
      return { g, x: (v.x + 1) / 2 * 1920, y: (1 - v.y) / 2 * 1080 };
    });
    for (const side of [list.filter((q) => q.x >= cx), list.filter((q) => q.x < cx)]) {
      side.sort((a, b) => a.y - b.y);
      let floor = -Infinity;
      for (const q of side) { q.y = Math.max(q.y, floor + 64); floor = q.y; }
    }
    for (const q of list) {
      const right = q.x >= cx, w = q.g.el.offsetWidth;
      const x = right ? q.x + 60 : q.x - 60 - w;
      q.g.el.style.transform = `translate(${Math.round(x)}px, ${Math.round(q.y - 22)}px)`;
      q.g.el.style.opacity = show;
    }
  }
}
