// 表紙から4枚目までの 3D：ハンズフリー雨よけ（研究所で作った本物の発明の模型）、人型、雨、発明台の輪。
// 場面（mode）ごとに模型・人型・雨・カメラの目標を決め、切り替えのたびに今の姿から目標へ動かす。
//   cover  ：部品が集まって雨よけが組み上がり、輪の上に浮く。雨は覆いに当たって跳ねる
//   rain   ：雨だけ（傘の写真の後ろ）
//   idea   ：段0 人の頭の上に浮いてついていく／段1 部品がばらけて止まり、雨が人に当たる
//   gather ：人が消え、ばらけた部品が輪の上に並ぶ。雨がやむ
// 時刻は止められる（?t=秒）。雨と跳ねは時刻から計算するので、止めても同じ絵になる。
import { THREE, createRenderer, createScene, loadModel, measure, stageRing, dress } from "./stage3d.js";
import { LiftStage } from "./liftstage.js";
import { LibraryStage } from "./librarystage.js";

const LIFT_MODES = new Set(["explode", "print"]);

const ease = (x) => 1 - Math.pow(1 - Math.min(1, Math.max(0, x)), 3);
/** 落ちる動き：はじめゆっくり、床で止まる直前がいちばん速い（重さで落ちる感じ）。 */
const fallEase = (x) => { x = Math.min(1, Math.max(0, x)); return x * x; };
const smooth = (x) => { x = Math.min(1, Math.max(0, x)); return x * x * (3 - 2 * x); };
function rng(seed) { let s = seed >>> 0; return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296); }

const HEAD_TOP = 1.74, CANOPY_Y = 2.08;          // 人の頭のてっぺんと、浮かぶ覆いの高さ（m）
const RAIN = { n: 1100, w: 4.2, d: 2.6, top: 4.2, len: 0.16, wind: -0.35 };
const SPLASH_AGE = 0.14;
const RING_X = 0.35;                              // 輪の中心（x）

export class World {
  constructor(canvas, { hold = null } = {}) {
    this.hold = hold;
    this.renderer = createRenderer({ canvas, antialias: true });
    this.renderer.setClearColor(0x000000, 1);
    this.renderer.setSize(1920, 1080, false);
    this.scene = createScene(this.renderer);
    this.scene.environmentIntensity = 0.45;
    this.camera = new THREE.PerspectiveCamera(26, 1920 / 1080, 0.05, 80);
    this.mode = null; this.step = 0;
    this.clock0 = performance.now();
    this.phase0 = 0;
    this.camFrom = null; this.camTo = null;
    this.ready = this.build();
    this.loop = this.loop.bind(this);
    requestAnimationFrame(this.loop);
  }

  resize(scale) {
    this.renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2) * scale);
    this.renderer.setSize(1920, 1080, false);
  }

  now() { return (performance.now() - this.clock0) / 1000; }
  /** 場面が始まってからの秒（止めているときは指定の秒）。 */
  phaseT() { return this.hold != null ? this.hold : this.now() - this.phase0; }

  async build() {
    const S = this.scene;
    // ---- 雨よけの模型 ----
    const root = await loadModel(null, "rain");
    this.device = new THREE.Group();
    this.device.add(root);
    S.add(this.device);
    const top = root.getObjectByName("invention") ?? root;
    this.parts = top.children.filter((o) => o.name);
    root.updateMatrixWorld(true);
    const box = new THREE.Box3();
    const canopy = this.parts.reduce((a, b) => (box.setFromObject(b).getSize(new THREE.Vector3()).x > (a ? box.setFromObject(a).getSize(new THREE.Vector3()).x : 0) ? b : a), null);
    box.setFromObject(canopy);
    const cc = box.getCenter(new THREE.Vector3());
    this.canopyR = box.getSize(new THREE.Vector3()).x / 2;
    this.canopyTopLocal = box.max.y - cc.y;          // 覆いの中心から上の面まで
    root.position.sub(cc);                            // 覆いの中心を device の原点に
    root.updateMatrixWorld(true);
    const m = measure(root);
    this.lights = await dress(S, root, m, { floating: true });
    const mbox = new THREE.Box3().setFromObject(root);
    this.devCenter = mbox.getCenter(new THREE.Vector3());
    for (const p of this.parts) {
      p.userData.rest = { pos: p.position.clone(), quat: p.quaternion.clone(), parent: p.parent };
      const mats = [];
      p.traverse((n) => { if (n.isMesh) { mats.push({ m: n.material, base: n.material.opacity, tr: n.material.transparent, dw: n.material.depthWrite }); n.castShadow = false; } });
      p.userData.mats = mats;
      box.setFromObject(p);
      p.userData.center = box.getCenter(new THREE.Vector3());
      p.userData.size = box.getSize(new THREE.Vector3());
    }
    // ばらけるときの向き（部品の中心の向き＋少しのずれ。決まった乱数）
    const r = rng(7);
    this.parts.forEach((p, i) => {
      const d = p.userData.center.clone().sub(this.devCenter);
      d.y *= 0.6;
      if (d.lengthSq() < 1e-4) d.set(r() - 0.5, -0.4, r() - 0.5);
      d.normalize();
      d.x += (r() - 0.5) * 0.6; d.z += (r() - 0.5) * 0.6; d.y -= 0.15 + r() * 0.25;
      p.userData.burst = { dir: d.normalize().multiplyScalar(0.75 + r() * 0.45), spin: new THREE.Euler((r() - 0.5) * 2.0, (r() - 0.5) * 2.4, (r() - 0.5) * 2.0) };
      p.userData.order = i;
    });

    // ---- 発明台の輪（床） ----
    this.ring = stageRing(new THREE.Vector3(0, 0, 0), 0.002, Math.max(0.6, this.canopyR * 1.1));
    this.ring.position.x = RING_X;
    this.ring.traverse((n) => { if (n.material) { n.material = n.material.clone(); n.material.transparent = true; n.material.opacity = 0; } });
    S.add(this.ring);

    // ---- 人型（研究所の判定用の人と同じ、つるっとした灰色） ----
    const skin = new THREE.MeshStandardMaterial({ color: 0x3a3f45, roughness: 0.75, metalness: 0.05, transparent: true, opacity: 1 });
    this.person = new THREE.Group();
    // 胴・首・頭・腕・脚（大人 1.74 m）。顔は描かない
    const cap = (r, len, x, y, z = 0, rz = 0, sx = 1, sz = 1) => {
      const m = new THREE.Mesh(new THREE.CapsuleGeometry(r, len, 8, 24), skin);
      m.position.set(x, y, z); m.rotation.z = rz; m.scale.set(sx, 1, sz);
      this.person.add(m); return m;
    };
    cap(0.15, 0.40, 0, 1.18, 0, 0, 1.25, 0.78);            // 胴
    cap(0.05, 0.06, 0, 1.47);                              // 首
    const head = new THREE.Mesh(new THREE.SphereGeometry(0.11, 32, 16), skin);
    head.position.y = HEAD_TOP - 0.11; head.scale.set(0.92, 1.05, 1); this.person.add(head);
    cap(0.075, 0.70, -0.095, 0.47); cap(0.075, 0.70, 0.095, 0.47);   // 脚
    cap(0.052, 0.52, -0.255, 1.08, 0, -0.07); cap(0.052, 0.52, 0.255, 1.08, 0, 0.07);  // 腕
    this.personMat = skin;
    this.person.position.x = RING_X;                 // 浮かぶ雨よけの真下
    S.add(this.person);

    // ---- 雨（線）と跳ね（点） ----
    const rr = rng(42);
    this.drops = Array.from({ length: RAIN.n }, () => ({
      x: (rr() * 2 - 1) * RAIN.w, z: (rr() * 2 - 1) * RAIN.d, v: 6.5 + rr() * 2.5, ph: rr(), a: rr() * Math.PI * 2,
    }));
    const lg = new THREE.BufferGeometry();
    lg.setAttribute("position", new THREE.BufferAttribute(new Float32Array(RAIN.n * 6), 3));
    this.rainMat = new THREE.LineBasicMaterial({ color: 0x9fb2c2, transparent: true, opacity: 0, depthWrite: false });
    this.rain = new THREE.LineSegments(lg, this.rainMat);
    this.rain.frustumCulled = false;
    S.add(this.rain);
    const pg = new THREE.BufferGeometry();
    pg.setAttribute("position", new THREE.BufferAttribute(new Float32Array(RAIN.n * 3 * 3), 3));
    this.splashMat = new THREE.PointsMaterial({ color: 0xc8d6e2, size: 2, sizeAttenuation: false, transparent: true, opacity: 0, depthWrite: false });
    this.splash = new THREE.Points(pg, this.splashMat);
    this.splash.frustumCulled = false;
    S.add(this.splash);

    this.setVisible(false);
    // アゲルくんの場面（同じ描画装置で別の舞台）
    this.lift = new LiftStage(this.renderer);
    this.shelf = new LibraryStage(this.renderer);
    await Promise.all([this.lift.ready, this.shelf.ready]);
  }

  setVisible(on) {
    for (const o of [this.device, this.ring, this.person, this.rain, this.splash]) if (o) o.visible = on;
  }

  // ---------------- 場面の切り替え ----------------
  show(mode, step = 0, sameSlide = false) {
    const prevMode = this.mode, prevStep = this.step;
    this.mode = mode; this.step = step;
    if (!this.parts) return;
    if (!mode) { this.setVisible(false); return; }
    if (mode === "shelf") { this.phase0 = this.now(); this.shelf.show(this.phase0); return; }
    if (LIFT_MODES.has(mode)) {
      this.phase0 = this.now();
      if (!(prevMode === mode && sameSlide)) this.lift.show(mode, this.phase0);
      return;
    }
    if (prevMode === mode && prevStep === step && sameSlide) return;
    this.phase0 = this.now();
    // 今の姿を出発点にする
    for (const p of this.parts) {
      const w = new THREE.Vector3(); p.getWorldPosition(w);
      const q = new THREE.Quaternion(); p.getWorldQuaternion(q);
      p.userData.from = { w, q, fade: p.userData.fadeNow ?? 1 };
    }
    // 雨よけを使わない場面から来たときは、動かさずに目標の姿から始める
    this.snap = !prevMode || LIFT_MODES.has(prevMode) || prevMode === "shelf";
    if (this.snap) for (const p of this.parts) p.userData.from = null;
    this.devFrom = this.snap ? null : this.device.position.clone();
    this.ringFrom = this.ringOpacity ?? 0;
    this.personFrom = this.personOpacity ?? 0;
    this.rainFrom = this.rainOpacity ?? 0;
    this.camFrom = this.camNow && !this.snap ? { pos: this.camNow.pos.clone(), at: this.camNow.at.clone() } : null;
    this.prevMode = prevMode; this.prevStep = prevStep;
    this.setVisible(true);
  }

  /** 場面ごとの目標。 */
  target() {
    const m = this.mode, s = this.step;
    if (m === "cover") return { cam: { pos: new THREE.Vector3(-0.62, 0.95, 5.0), at: new THREE.Vector3(-0.62, 0.42, 0) }, dev: new THREE.Vector3(RING_X, 0.62, 0), parts: "assembled", ring: 1, person: 0, rain: 0.42, block: "canopy" };
    if (m === "rain") return { cam: { pos: new THREE.Vector3(0, 1.6, 7), at: new THREE.Vector3(0, 1.6, 0) }, dev: new THREE.Vector3(0, 8, 0), parts: "hidden", ring: 0, person: 0, rain: 0.3, block: "none" };
    if (m === "idea") return { cam: { pos: new THREE.Vector3(-0.85, 1.35, 7.2), at: new THREE.Vector3(-0.85, 1.18, 0) }, dev: new THREE.Vector3(0.35, CANOPY_Y, 0), parts: s >= 1 ? "burst" : "assembled", ring: 0, person: 1, rain: 0.42, block: s >= 1 ? "person" : "canopy" };
    if (m === "finale") return { cam: { pos: new THREE.Vector3(-0.8, 1.45, 6.6), at: new THREE.Vector3(-0.8, 1.2, 0) }, dev: new THREE.Vector3(0.35, CANOPY_Y, 0), parts: "assembled", ring: 0, person: 1, rain: 0.42, block: "canopy" };
    if (m === "gather") return { cam: { pos: new THREE.Vector3(-1.05, 3.7, 4.9), at: new THREE.Vector3(-1.05, 0.15, 0) }, dev: new THREE.Vector3(RING_X, 0.32, 0), parts: "assembled", ring: 1, person: 0, rain: 0, block: "none" };
    return null;
  }

  // ---------------- 毎こま ----------------
  loop() {
    requestAnimationFrame(this.loop);
    if (!this.parts || !this.mode) { this.renderer.clear(); return; }
    const t = this.phaseT();
    if (LIFT_MODES.has(this.mode)) { this.lift.render(t, this.hold != null ? this.hold : this.now()); return; }
    if (this.mode === "shelf") { this.shelf.render(t, this.hold != null ? this.hold : this.now()); return; }
    const T = this.target();
    if (!T) return;
    const k = ease(t / 1.4);
    // カメラ
    const camTo = T.cam;
    const from = this.camFrom ?? camTo;
    const pos = from.pos.clone().lerp(camTo.pos, this.camFrom ? smooth(t / 1.6) : 1);
    const at = from.at.clone().lerp(camTo.at, this.camFrom ? smooth(t / 1.6) : 1);
    this.camNow = { pos, at };
    this.camera.position.copy(pos);
    this.camera.lookAt(at);
    // 浮かぶ位置：ゆっくり上下・人の頭に合わせて揺れる
    const time = this.hold != null ? this.hold : this.now();
    const bob = Math.sin(time * 1.3) * 0.025;
    const sway = (this.mode === "idea" && this.step === 0) || this.mode === "finale" ? Math.sin(time * 0.9) * 0.05 : 0;
    const devTarget = T.dev.clone().add(new THREE.Vector3(sway, bob, 0));
    this.device.position.copy(this.devFrom ? this.devFrom.clone().lerp(devTarget, this.mode === this.prevMode ? 1 : k) : devTarget);
    if (this.mode === "rain") this.device.position.y = 9;
    this.device.rotation.y = this.mode === "cover" ? -0.5 + time * 0.12 : 0.35;
    this.device.updateMatrixWorld(true);

    this.poseParts(T.parts, t);

    // 輪・人・雨の濃さ
    this.ringOpacity = this.ringFrom + (T.ring - this.ringFrom) * smooth(t / 1.2);
    this.ring.traverse((n) => { if (n.material) n.material.opacity = this.ringOpacity; });
    this.ring.scale.setScalar(0.85 + 0.15 * smooth(t / 1.2) * T.ring + (1 - T.ring) * 0.15);
    this.personOpacity = this.personFrom + (T.person - this.personFrom) * smooth(t / 0.8);
    this.personMat.opacity = this.personOpacity;
    this.person.visible = this.personOpacity > 0.01;
    this.rainOpacity = this.rainFrom + (T.rain - this.rainFrom) * smooth(t / (T.rain < this.rainFrom ? 1.6 : 1.0));
    this.rainMat.opacity = this.rainOpacity;
    this.splashMat.opacity = Math.min(1, this.rainOpacity * 1.1);
    this.updateRain(time, T.block);

    this.lights.light(0.5);
    this.renderer.render(this.scene, this.camera);
  }

  /** 部品の姿：assembled（組み上がった姿）／burst（ばらけて止まる）／kit（床の輪の上に並ぶ）／hidden。 */
  poseParts(kind, t) {
    const n = this.parts.length;
    const tmp = new THREE.Vector3(), tq = new THREE.Quaternion();
    this.parts.forEach((p, i) => {
      const u = p.userData;
      let wTo = new THREE.Vector3(), qTo = new THREE.Quaternion(), fade = 1, kk;
      // 組み上がった姿の位置（device の中）
      const restW = u.rest.parent.localToWorld(u.rest.pos.clone());
      const restQ = u.rest.parent.getWorldQuaternion(new THREE.Quaternion()).multiply(u.rest.quat);
      if (kind === "assembled") {
        wTo.copy(restW); qTo.copy(restQ);
        // 表紙の最初：外から集まって組み上がる
        if (this.mode === "gather" && this.prevMode === "idea") {
          const st = 0.2 + i * 0.22;
          kk = ease((t - st) / 1.2);
          const f = u.from ?? { w: restW, q: restQ, fade: 1 };
          const lift = Math.sin(Math.PI * kk) * 0.35;                       // 弧を描いて台へ
          wTo = f.w.clone().lerp(restW, kk); wTo.y += lift;
          qTo = f.q.clone().slerp(restQ, kk);
          this.place(p, wTo, qTo, (f.fade ?? 1) + (1 - (f.fade ?? 1)) * kk);
          return;
        }
        if (this.mode === "cover" && this.prevMode !== "cover") {
          const st = 0.25 + i * 0.16;
          kk = ease((t - st) / 1.3);
          const off = u.burst.dir.clone().multiplyScalar(2.2).add(new THREE.Vector3(0, 0.9, 0));
          const start = restW.clone().add(off);
          wTo = start.lerp(restW, kk);
          qTo = restQ.clone().multiply(new THREE.Quaternion().setFromEuler(new THREE.Euler(u.burst.spin.x * (1 - kk) * 2, u.burst.spin.y * (1 - kk) * 2, u.burst.spin.z * (1 - kk) * 2)));
          fade = smooth((t - st) / 0.5);
          this.place(p, wTo, qTo, fade);
          return;
        }
      } else if (kind === "burst") {
        // 床に落ちて、人の足もとに散らばる（大きい順に、前後左右へ）
        const order = [...this.parts].sort((a, b) => b.userData.size.x - a.userData.size.x);
        const j = order.indexOf(p);
        const spots = [[0.55, 0.35], [-0.62, 0.25], [0.95, -0.15], [-0.25, 0.7], [0.3, -0.55], [-0.9, -0.3]];
        const [ox, oz] = spots[j % spots.length];
        qTo.setFromEuler(new THREE.Euler(j === 0 ? 0.18 : u.burst.spin.x * 0.4, u.burst.spin.y, j === 0 ? -0.12 : u.burst.spin.z * 0.4));
        wTo.set(this.person.position.x + ox, (j === 0 ? u.size.y * 0.5 + 0.05 : u.size.y * 0.5), this.person.position.z + oz);
        fade = 0.62;
      } else if (kind === "kit") {
        // 床の輪の上に並べる：いちばん大きい部品（覆い）を輪の真ん中に、ほかは輪の手前に1列（部品の大きさは保つ）
        const order = [...this.parts].sort((a, b) => b.userData.size.x - a.userData.size.x);
        const j = order.indexOf(p);
        if (j === 0) wTo.set(RING_X, u.size.y / 2 + 0.01, -0.05);
        else { const a = Math.PI * (0.25 + 0.5 * (j - 1) / Math.max(1, n - 2)); wTo.set(RING_X - Math.cos(a) * 0.95, u.size.y / 2 + 0.01, Math.sin(a) * 0.55 + 0.25); }
        qTo.copy(restQ);
        fade = 1;
      } else {
        p.visible = false; return;
      }
      p.visible = true;
      kk = kind === "burst" ? fallEase(t / 0.9) : ease(t / 1.5);
      const f = u.from ?? { w: wTo, q: qTo, fade };
      tmp.copy(f.w).lerp(wTo, kk);
      tq.copy(f.q).slerp(qTo, kk);
      this.place(p, tmp, tq, f.fade + (fade - f.fade) * kk);
    });
  }

  /** 部品を世界の位置・向き・濃さに置く（親は device のまま）。 */
  place(p, w, q, fade) {
    const parent = p.parent;
    parent.updateMatrixWorld(true);
    const local = parent.worldToLocal(w.clone());
    p.position.copy(local);
    const pq = parent.getWorldQuaternion(new THREE.Quaternion()).invert();
    p.quaternion.copy(pq.multiply(q));
    p.userData.fadeNow = fade;
    for (const s of p.userData.mats) {
      const o = s.base * fade;
      s.m.transparent = s.tr || fade < 0.999;
      s.m.depthWrite = fade < 0.999 ? false : s.dw;
      s.m.opacity = o;
    }
    p.visible = fade > 0.01;
  }

  /** 雨：時刻から位置を出す。覆い（または人）に当たった雨は消して、当たった所に跳ねを出す。 */
  updateRain(time, block) {
    const pos = this.rain.geometry.attributes.position.array;
    const sp = this.splash.geometry.attributes.position.array;
    const span = RAIN.top + 0.4;
    const cTop = this.device.position.y + this.canopyTopLocal;
    const cx = this.device.position.x, cz = this.device.position.z, cr = this.canopyR * 0.98;
    const px = this.person.position.x, pz = this.person.position.z;
    let si = 0;
    for (let i = 0; i < this.drops.length; i++) {
      const d = this.drops[i];
      const fall = ((d.ph * span + d.v * time) % span);
      const y = RAIN.top - fall;
      const x = d.x + RAIN.wind * (RAIN.top - y) * 0.1;
      const z = d.z;
      // 当たる面の高さ（無ければ床）
      let surf = 0;
      if (block === "canopy" && (x - cx) ** 2 + (z - cz) ** 2 < cr * cr) surf = cTop;
      else if (block === "person") {
        const r2 = (x - px) ** 2 + (z - pz) ** 2;
        if (r2 < 0.11 * 0.11) surf = HEAD_TOP - 0.11 + Math.sqrt(0.11 * 0.11 - r2);
        else if (Math.abs(x - px) < 0.29 && Math.abs(z - pz) < 0.12) surf = 1.44;   // 肩
      }
      const o = i * 6;
      if (y < surf) {
        pos[o] = pos[o + 3] = 0; pos[o + 1] = pos[o + 4] = -50; pos[o + 2] = pos[o + 5] = 0;
        const age = (surf - y) / d.v;
        if (surf > 0 && age < SPLASH_AGE && si < sp.length / 3 - 3) {
          for (let k = 0; k < 3; k++) {
            const a = d.a + k * 2.1;
            const r = 0.25 * age / SPLASH_AGE * (surf > 0 ? 1 : 0.6);
            sp[si * 3] = x + Math.cos(a) * r; sp[si * 3 + 1] = surf + (1.6 * age - 6 * age * age) * (surf > 0 ? 1 : 0.5); sp[si * 3 + 2] = z + Math.sin(a) * r;
            si++;
          }
        }
        continue;
      }
      pos[o] = x; pos[o + 1] = y; pos[o + 2] = z;
      pos[o + 3] = x - RAIN.wind * RAIN.len * 0.1; pos[o + 4] = y + RAIN.len; pos[o + 5] = z;
    }
    for (let j = si; j < sp.length / 3; j++) { sp[j * 3 + 1] = -50; }
    this.rain.geometry.attributes.position.needsUpdate = true;
    this.splash.geometry.attributes.position.needsUpdate = true;
  }
}
