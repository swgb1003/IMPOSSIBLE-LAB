// 表紙から4枚目までの 3D：ハンズフリー雨よけ（LAB の操作の録画で公開した発明の模型）、人（実験に出る人）、雨、発明台の輪。
// 場面（mode）ごとに模型・人・雨・カメラの目標を決め、切り替えのたびに今の姿から目標へ動かす。
// 人（human.glb）は 2 つの姿を持つ：vr（Quest をかけてコントローラーで遊ぶ）と rain（左手にスマホ、右手に紙袋）。
//   cover  ：発明台の輪の上で、Quest をかけた人が遊んでいる
//   rain   ：雨だけ（傘の写真の後ろ）
//   idea   ：段0 人の頭の上に浮いてついていく／段1 部品がばらけて床に落ち、人はスマホと紙袋を放り出し、頭を抱えて膝から崩れ落ちる。雨が人に当たる
//   gather ：人が消え、ばらけた部品が輪の上に並ぶ。雨がやむ
// 時刻は止められる（?t=秒）。雨と跳ねは時刻から計算するので、止めても同じ絵になる。
import { THREE, createRenderer, createScene, loadModel, measure, stageRing, dress } from "./stage3d.js";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
import { LiftStage } from "./liftstage.js";
import { LibraryStage } from "./librarystage.js";
import { TeamStage } from "./teamstage.js";

const LIFT_MODES = new Set(["explode", "print"]);
const TEAM_MODES = new Set(["focus", "rise"]);

const ease = (x) => 1 - Math.pow(1 - Math.min(1, Math.max(0, x)), 3);
/** 落ちる動き：はじめゆっくり、床で止まる直前がいちばん速い（重さで落ちる感じ）。 */
const fallEase = (x) => { x = Math.min(1, Math.max(0, x)); return x * x; };
const smooth = (x) => { x = Math.min(1, Math.max(0, x)); return x * x * (3 - 2 * x); };
function rng(seed) { let s = seed >>> 0; return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296); }

const HEAD_TOP = 1.75, CANOPY_Y = 2.12;          // 人の頭のてっぺんと、浮かぶ覆いの高さ（m）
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
    const canopy = this.canopy = this.parts.reduce((a, b) => (box.setFromObject(b).getSize(new THREE.Vector3()).x > (a ? box.setFromObject(a).getSize(new THREE.Vector3()).x : 0) ? b : a), null);
    // 覆いは録画の LAB と同じ見え方に（書き出したときの濃さに戻し、中の骨組みはほとんど見せない）
    canopy.traverse((n) => { if (n.isMesh && n.material.transparent && n.material.userData.opacity0 != null) n.material.opacity = n.material.userData.opacity0; });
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

    // ---- 人（実験に出る人。Quest・コントローラー・スマホ・紙袋は姿ごとに出し入れする） ----
    const gltf = await loadGlb("human");
    this.person = new THREE.Group();
    this.person.add(gltf.scene);
    this.personMats = [];
    gltf.scene.traverse((o) => {
      if (!o.isMesh) return;
      o.frustumCulled = false;                       // 骨で動くので、元の箱で外れて消えないように
      const m = o.material;
      // スマホの画面は点いている（見ていたので。床に落ちても見つけやすい）
      if (o.name.startsWith("PROP_PhoneScreen")) { m.emissive = new THREE.Color(0x2c4d70); m.emissiveIntensity = 0.7; }
      // 髪・眉・まつげは切り抜き（半透明の重なりの順で欠けないように）
      if (m.transparent || m.alphaTest > 0) { m.transparent = false; m.alphaTest = 0.4; m.depthWrite = true; }
      m.userData.cut = m.alphaTest > 0;
      if (!this.personMats.includes(m)) this.personMats.push(m);
    });
    this.gear = ["VR_Headset", "VR_Controller_R", "VR_Controller_L"].map((n) => gltf.scene.getObjectByName(n)).filter(Boolean);
    this.props = ["PROP_Phone", "PROP_Bag"].map((n) => gltf.scene.getObjectByName(n)).filter(Boolean);
    const coat = gltf.scene.getObjectByName("LabCoat");          // 白衣は社会的意義の 2 枚だけで使う
    if (coat) coat.visible = false;
    gltf.scene.updateMatrixWorld(true);
    for (const o of this.props) {
      // 手に戻すときのための、骨への付き方と、小物の箱（小物の座標で）
      o.userData.bone = o.parent;
      o.userData.local = { p: o.position.clone(), q: o.quaternion.clone(), s: o.scale.clone() };
      const inv = o.matrixWorld.clone().invert(), box = new THREE.Box3();
      o.traverse((m) => {
        if (!m.isMesh) return;
        m.geometry.computeBoundingBox();
        box.union(m.geometry.boundingBox.clone().applyMatrix4(inv.clone().multiply(m.matrixWorld)));
      });
      o.userData.box = box;
    }
    this.bones = Object.fromEntries(["head", "neck_01", "spine_03", "pelvis"].map((n) => [n, gltf.scene.getObjectByName(n)]));
    this.mixer = new THREE.AnimationMixer(gltf.scene);
    this.poses = Object.fromEntries(gltf.animations.map((c) => [c.name, this.mixer.clipAction(c)]));
    this.person.position.x = RING_X;                 // 浮かぶ雨よけの真下
    S.add(this.person);
    this.setPose("rain");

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
    this.team = new TeamStage(this.renderer);
    this.team.hold = this.hold != null;
    await Promise.all([this.lift.ready, this.shelf.ready, this.team.ready]);
  }

  /** 人の姿：vr（Quest とコントローラー）／rain（スマホと紙袋）／despair（頭を抱えて崩れ落ちる。小物は放り出す）。
   *  見えている間に替わるときは、前の姿から 0.3 秒で重ねて移る。 */
  setPose(name, blend = false) {
    if (this.pose === name || !this.poses[name]) return;
    const prev = this.pose;
    this.pose = name;
    this.blend = blend && prev ? { from: prev, t0: this.now() } : null;
    for (const [k, a] of Object.entries(this.poses)) {
      if (k === name) a.reset().play();
      else if (!(this.blend && k === prev)) a.stop();
    }
    for (const o of this.gear) o.visible = name === "vr";
    for (const o of this.props) o.visible = name === "rain" || name === "despair";
    if (name !== "despair") this.catchProps();
  }

  /** 姿ごとの時刻：くり返す姿は全体の時刻で、despair は段が始まってから（0〜2 秒で崩れ、そのあと 2〜5 秒をくり返す）。 */
  poseTime(name, t, time) {
    const d = this.poses[name].getClip().duration;
    if (name === "despair") return t < d ? t : 2 + ((t - 2) % (d - 2));
    return time % d;
  }

  /** 人の骨を動かす（重ねている間は両方の姿を混ぜる）。 */
  updatePerson(t, time) {
    const cur = this.poses[this.pose];
    if (!cur) return;
    let w = 1;
    if (this.blend) {
      w = smooth((this.now() - this.blend.t0) / 0.3);
      const prev = this.poses[this.blend.from];
      if (w >= 1) { prev.stop(); this.blend = null; }
      else { prev.enabled = true; prev.setEffectiveWeight(1 - w); prev.time = this.poseTime(this.blend.from, t, time); }
    }
    cur.enabled = true; cur.setEffectiveWeight(w);
    cur.time = this.poseTime(this.pose, t, time);
    this.mixer.update(0);
    this.person.updateMatrixWorld(true);
    if (this.pose === "despair") this.tossProps(t, time);
  }

  /** スマホと紙袋を放り出す：頭を抱えようと手を上げたところで手を離れ、回りながら飛んで床に落ちる（時刻から計算）。 */
  tossProps(t, time) {
    const TR = 0.3;                                    // 手を離れる時刻（段が始まってから）
    if (t < TR) { this.catchProps(); return; }
    if (!this.thrown || this.thrown.phase !== this.phase0) {
      // 手を離れる瞬間の位置と向きを求めて、人の下に付け替える
      this.catchProps();
      this.poses.despair.time = TR; this.mixer.update(0); this.person.updateMatrixWorld(true);
      const plan = { PROP_Phone: { land: new THREE.Vector3(0.50, 0, 0.32), T: 0.65, yaw: 0.6, flip: 1 },
                     PROP_Bag: { land: new THREE.Vector3(-0.58, 0, -0.02), T: 0.45, yaw: -0.9, flip: 0 } };
      this.thrown = { phase: this.phase0, items: [] };
      for (const o of this.props) {
        const pl = plan[o.name]; if (!pl) continue;
        this.person.attach(o);                          // 世界の姿のまま、人の座標へ
        const box = o.userData.box, c = box.getCenter(new THREE.Vector3());
        const q0 = o.quaternion.clone(), c0 = c.clone().applyQuaternion(q0).add(o.position);
        // 床に寝かせた向き（小物の +Z＝スマホの画面・袋の厚みを上へ）と、そのときの箱の底
        const qL = new THREE.Quaternion().setFromEuler(new THREE.Euler(0, pl.yaw, 0)).multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), -Math.PI / 2));
        let minY = Infinity;
        for (let i = 0; i < 8; i++) {
          const v = new THREE.Vector3(i & 1 ? box.max.x : box.min.x, i & 2 ? box.max.y : box.min.y, i & 4 ? box.max.z : box.min.z).applyQuaternion(qL);
          minY = Math.min(minY, v.y);
        }
        const cL = c.clone().applyQuaternion(qL);
        const c1 = new THREE.Vector3(pl.land.x, cL.y - minY + 0.002, pl.land.z);
        const v = new THREE.Vector3((c1.x - c0.x) / pl.T, (c1.y - c0.y + 4.9 * pl.T * pl.T) / pl.T, (c1.z - c0.z) / pl.T);
        this.thrown.items.push({ o, c, q0, c0, qL, c1, v, T: pl.T, flip: pl.flip });
      }
      this.poses.despair.time = this.poseTime("despair", t, time); this.mixer.update(0); this.person.updateMatrixWorld(true);
    }
    const dt = t - TR;
    for (const it of this.thrown.items) {
      const s = Math.min(1, dt / it.T);
      const ctr = s < 1 ? it.c0.clone().addScaledVector(it.v, dt).add(new THREE.Vector3(0, -4.9 * dt * dt, 0)) : it.c1.clone();
      const q = it.q0.clone().slerp(it.qL, smooth(s));
      if (it.flip) q.multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), Math.PI * 2 * ease(s)));
      it.o.quaternion.copy(q);
      it.o.position.copy(ctr.sub(it.c.clone().applyQuaternion(q)));
    }
  }

  /** 放り出した小物を手に戻す。 */
  catchProps() {
    if (!this.thrown) return;
    for (const o of this.props) {
      const L = o.userData.local;
      o.userData.bone.add(o);
      o.position.copy(L.p); o.quaternion.copy(L.q); o.scale.copy(L.s);
    }
    this.thrown = null;
  }

  /** 人の濃さ。切り替えのときだけ、点の粗さで透かす（半透明の重なりで服の下の体が透けないように）。 */
  fadePerson(op) {
    const see = op < 0.999;
    for (const m of this.personMats) {
      if (m.userData.see !== see) { m.userData.see = see; m.alphaHash = see; m.needsUpdate = true; }
      m.opacity = op;
    }
    this.person.visible = op > 0.01;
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
    if (TEAM_MODES.has(mode)) { this.phase0 = this.now(); this.team.show(mode, step); return; }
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
    this.snap = !prevMode || LIFT_MODES.has(prevMode) || prevMode === "shelf" || TEAM_MODES.has(prevMode);
    if (this.snap) for (const p of this.parts) p.userData.from = null;
    this.devFrom = this.snap ? null : this.device.position.clone();
    this.ringFrom = this.ringOpacity ?? 0;
    this.ringScaleFrom = this.snap || this.ringScaleNow == null ? (this.target()?.ringScale ?? 1) : this.ringScaleNow;
    this.personFrom = this.personOpacity ?? 0;
    this.rainFrom = this.rainOpacity ?? 0;
    this.camFrom = this.camNow && !this.snap ? { pos: this.camNow.pos.clone(), at: this.camNow.at.clone() } : null;
    this.prevMode = prevMode; this.prevStep = prevStep;
    this.setVisible(true);
  }

  /** 場面ごとの目標。 */
  target() {
    const m = this.mode, s = this.step;
    if (m === "cover") return { cam: { pos: new THREE.Vector3(-0.70, 1.06, 5.2), at: new THREE.Vector3(-0.70, 0.90, 0) }, dev: new THREE.Vector3(RING_X, 8, 0), parts: "hidden", ring: 1, ringScale: 0.6, person: 1, pose: "vr", turn: -0.42, rain: 0, block: "none" };
    if (m === "rain") return { cam: { pos: new THREE.Vector3(0, 1.6, 7), at: new THREE.Vector3(0, 1.6, 0) }, dev: new THREE.Vector3(0, 8, 0), parts: "hidden", ring: 0, person: 0, rain: 0.3, block: "none" };
    if (m === "idea") return { cam: { pos: new THREE.Vector3(-0.85, 1.35, 7.2), at: new THREE.Vector3(-0.85, 1.18, 0) }, dev: new THREE.Vector3(0.35, CANOPY_Y, 0), parts: s >= 1 ? "burst" : "assembled", ring: 0, person: 1, pose: s >= 1 ? "despair" : "rain", turn: -0.35, rain: 0.42, block: s >= 1 ? "person" : "canopy" };
    if (m === "finale") return { cam: { pos: new THREE.Vector3(-0.8, 1.45, 6.6), at: new THREE.Vector3(-0.8, 1.2, 0) }, dev: new THREE.Vector3(0.35, CANOPY_Y, 0), parts: "assembled", ring: 0, person: 1, pose: "dance", turn: -0.35, rain: 0.42, block: "canopy" };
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
    if (TEAM_MODES.has(this.mode)) { this.team.render(t, this.hold != null ? this.hold : this.now()); return; }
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
    this.ringScaleNow = (this.ringScaleFrom ?? 1) + ((T.ringScale ?? 1) - (this.ringScaleFrom ?? 1)) * smooth(t / 1.2);
    this.ring.scale.setScalar((0.85 + 0.15 * smooth(t / 1.2) * T.ring + (1 - T.ring) * 0.15) * this.ringScaleNow);
    this.personOpacity = this.personFrom + (T.person - this.personFrom) * smooth(t / 0.8);
    if (T.pose) this.setPose(T.pose, this.personOpacity > 0.02);   // 人が見えていないとき（2 枚目など）はすぐ替える
    if (T.turn != null) this.person.rotation.y = T.turn;
    this.updatePerson(t, time);
    this.fadePerson(this.personOpacity);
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
        // 床に落ちて、人の足もとに散らばる（覆いがいちばん初め、ほかは大きい順に、前後左右へ）
        const order = [this.canopy, ...this.parts.filter((q) => q !== this.canopy).sort((a, b) => b.userData.size.x - a.userData.size.x)];
        const j = order.indexOf(p);
        const spots = [[1.00, -0.80], [-1.02, -0.48], [0.42, 0.98], [-0.80, 0.80], [0.30, -0.72], [-1.20, 0.30],
          [1.05, 0.78], [-0.40, -0.80], [1.50, 0.40], [-1.40, -0.20], [0.70, -0.95], [0.02, 1.25]];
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
      // 壊れて落ちるときは、先に横へ滑ってから落ちる（大きな覆いが人の頭を通り抜けないように）
      if (kind === "burst") { const kh = ease(t / 0.7); tmp.x = f.w.x + (wTo.x - f.w.x) * kh; tmp.z = f.w.z + (wTo.z - f.w.z) * kh; }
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
    // 頭（球）と、肩から背中（楕円）の高さ。骨の位置から求める
    const hd = this.bones.head ? this.bones.head.localToWorld(new THREE.Vector3(0, 0.07, 0)) : new THREE.Vector3(this.person.position.x, HEAD_TOP - 0.11, 0);
    const bk = this.bones.spine_03 ? this.bones.spine_03.localToWorld(new THREE.Vector3(0, 0.16, 0)) : new THREE.Vector3(this.person.position.x, 1.44, 0);
    bk.y += 0.08;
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
        const r2 = (x - hd.x) ** 2 + (z - hd.z) ** 2;
        if (r2 < 0.11 * 0.11) surf = hd.y + Math.sqrt(0.11 * 0.11 - r2);
        else if ((x - bk.x) ** 2 / (0.26 * 0.26) + (z - bk.z) ** 2 / (0.16 * 0.16) < 1) surf = bk.y;   // 肩と背中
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

/** 文字にした GLB（window.ILAB_GLBS）をそのまま読む（素材は書き出したまま使う）。 */
function loadGlb(key) {
  return new Promise((resolve, reject) => {
    const b64 = window.ILAB_GLBS?.[key];
    if (!b64) { reject(new Error(`no model: ${key}`)); return; }
    const bin = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
    new GLTFLoader().parse(bin.buffer, "", resolve, reject);
  });
}
