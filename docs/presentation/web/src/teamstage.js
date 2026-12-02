// 社会的意義の 2 枚の 3D。描画装置は World と同じものを使う。
//   focus（技術者が開発に専念できるようになる）
//     段 0：左の女性が Quest をかけて、目の前の雨よけを部品から組み立てて眺める。右の技術者（白衣）は机に向かって打ち、はんだごてを当てる
//     段 1：女性が組み上がった雨よけを押し出す → 弧を描いて技術者の机の輪へ → 技術者が手に取って見て、画面が三面図に変わり、また作業に戻る
//   rise（技術者でない人の発想も開発に加わり、日本の技術力を底上げする）
//     段 0：真ん中の台で技術者が作業している
//     段 1：まわりに輪が現れ、年齢の違う 5 人が Quest で発明を組み立てる。できた発明は真ん中へ飛んで土台に加わり、全員の立つ土台が持ち上がる
// 人の動き（assemble・push・work・receive）は Blender で作った GLB の中にある（tools/vr_human.py・people.py）。時刻は止められる（?t=秒）。
import { THREE, createScene, loadModel, measure, stageRing, dress } from "./stage3d.js";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
import * as SkeletonUtils from "three/addons/utils/SkeletonUtils.js";

const smooth = (x) => { x = Math.min(1, Math.max(0, x)); return x * x * (3 - 2 * x); };
const ease = (x) => 1 - Math.pow(1 - Math.min(1, Math.max(0, x)), 3);
const FPS = 30;
// Blender の動きと合わせる値（vr_human.py）
const ASSEMBLE = { len: 8, place: [32, 62, 92, 122].map((f) => f / FPS), turn: [135 / FPS, 175 / FPS, 215 / FPS] };
const WORK = { len: 10, iron: [140 / FPS, 265 / FPS] };
const RECEIVE = { len: 6, hold: [46 / FPS, 108 / FPS], drawingAt: 115 / FPS };
const DESK_RING = new THREE.Vector3(-0.52, 0.742, 0.40);       // 机の上の小さな輪（技術者の座標。Blender の (x, y, z) は (x, z, -y)）
const MINI_AT = (s) => new THREE.Vector3(0, 1.12 * s, 0.42 * s);  // 組み立てる人の前の試作品の中心（人の座標）
const TRAY_AT = (s) => new THREE.Vector3(-0.40 * s, 1.24 * s, 0.34 * s);

function loadGlb(key) {
  return new Promise((resolve, reject) => {
    const b64 = window.ILAB_GLBS?.[key];
    if (!b64) { reject(new Error(`no model: ${key}`)); return; }
    const bin = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
    new GLTFLoader().parse(bin.buffer, "", resolve, reject);
  });
}

/** 1 人分：骨の動き・出し入れする物・濃さ。同じ GLB から何人でも作れる（骨ごと写す）。 */
class Person {
  constructor(gltf, { tint = {} } = {}) {
    this.scene = SkeletonUtils.clone(gltf.scene);
    this.root = new THREE.Group();
    this.root.add(this.scene);
    this.mats = [];
    this.scene.traverse((o) => {
      if (!o.isMesh) return;
      o.frustumCulled = false; o.castShadow = true; o.receiveShadow = true;
      const m = o.material.clone(); o.material = m;
      if (m.transparent || m.alphaTest > 0) { m.transparent = false; m.alphaTest = 0.4; m.depthWrite = true; }
      for (const [k, c] of Object.entries(tint)) if (m.name.includes(k)) m.color.set(c);
      this.mats.push(m);
    });
    this.mixer = new THREE.AnimationMixer(this.scene);
    this.acts = Object.fromEntries(gltf.animations.map((c) => [c.name, this.mixer.clipAction(c)]));
    const get = (n) => this.scene.getObjectByName(n);
    this.gear = ["VR_Headset", "VR_Controller_R", "VR_Controller_L"].map(get).filter(Boolean);
    this.props = ["PROP_Phone", "PROP_Bag"].map(get).filter(Boolean);
    this.coat = get("LabCoat");
    this.hand = get("hand_r");
    this.cur = null; this.blend = null;
    for (const p of this.props) p.visible = false;
  }

  /** 姿を替える（見えている間は 0.3 秒で重ねる）。 */
  set(name, at, blend = true) {
    if (this.cur === name) return;
    const prev = this.cur;
    this.cur = name;
    this.blend = blend && prev && !Person.hold ? { from: prev, t0: at, prevT: this.lastT ?? 0 } : null;
    for (const [k, a] of Object.entries(this.acts)) {
      if (k === name) a.reset().play();
      else if (!(this.blend && k === prev)) a.stop();
    }
    const vr = name === "assemble" || name === "push";
    for (const g of this.gear) g.visible = vr;
    if (this.coat) this.coat.visible = name === "work" || name === "receive";
  }

  /** 今の姿の時刻 t（秒）で骨を動かす。now は重ねの進み具合に使う。 */
  pose(t, now) {
    const cur = this.acts[this.cur];
    if (!cur) return;
    let w = 1;
    if (this.blend) {
      w = smooth((now - this.blend.t0) / 0.3);
      const p = this.acts[this.blend.from];
      if (w >= 1) { p.stop(); this.blend = null; }
      else { p.enabled = true; p.setEffectiveWeight(1 - w); p.time = this.blend.prevT; }
    }
    cur.enabled = true; cur.setEffectiveWeight(w);
    cur.time = Math.min(t, cur.getClip().duration);
    this.lastT = cur.time;
    this.mixer.update(0);
    this.root.updateMatrixWorld(true);
  }

  fade(op) {
    const see = op < 0.999;
    for (const m of this.mats) {
      if (m.userData.see !== see) { m.userData.see = see; m.alphaHash = see; m.needsUpdate = true; }
      m.opacity = op;
    }
    this.root.visible = op > 0.01;
  }
}

/** 組み立てる人の前に浮かぶ試作品（小さくした発明）。部品は 4 回に分けて、右の部品置き場から飛んできて付く。 */
class Mini {
  constructor(model, size, s) {
    this.s = s;
    this.group = new THREE.Group();
    this.spin = new THREE.Group();
    this.group.add(this.spin);
    const m = measure(model);
    const k = size / Math.max(m.size.x, m.size.y, m.size.z);
    model.scale.setScalar(k);
    model.position.set(-m.center.x * k, -m.center.y * k, -m.center.z * k);
    this.spin.add(model);
    this.k = k;
    const top = model.getObjectByName("invention") ?? model;
    this.parts = top.children.filter((o) => o.isObject3D);
    this.parts.forEach((p, i) => { p.userData.rest = p.position.clone(); p.userData.batch = i % 4; });
    model.updateMatrixWorld(true);
    // 部品置き場（人の座標）を、模型の座標に直しておく
    this.group.position.copy(MINI_AT(s));
    this.group.updateMatrixWorld(true);
  }

  /** 組み立ての時刻 lt（0〜8 秒）での姿。done＝すべて付いた姿にする。 */
  at(lt, done = false) {
    const tray = TRAY_AT(this.s).sub(MINI_AT(this.s));
    for (const p of this.parts) {
      const P = ASSEMBLE.place[p.userData.batch];
      const k = done ? 1 : ease((lt - (P - 0.45)) / 0.45);
      p.visible = done || lt > P - 0.45;
      // 置き場から（模型の中の座標で）元の位置へ
      const from = p.parent.worldToLocal(this.spin.localToWorld(tray.clone()));
      p.position.copy(from.lerp(p.userData.rest, k));
    }
    const [a, b, c] = ASSEMBLE.turn;
    const ang = done ? 0 : lt < a ? 0 : lt < b ? smooth((lt - a) / (b - a)) : 1 - smooth((lt - b) / (c - b));
    this.spin.rotation.y = ang * THREE.MathUtils.degToRad(60);
    // くり返しの終わりで小さくなって消え、また初めから
    const out = done ? 0 : smooth((lt - 7.55) / 0.4);
    this.spin.scale.setScalar(1 - out);
  }
}

/** 技術者の画面：段 0 はプログラムの行、受け取った後は雨よけの三面図。 */
function screenTexture() {
  const c = document.createElement("canvas"); c.width = 640; c.height = 384;
  const g = c.getContext("2d");
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  const code = (scroll) => {
    g.fillStyle = "#0c1116"; g.fillRect(0, 0, 640, 384);
    g.fillStyle = "#151c23"; g.fillRect(0, 0, 150, 384);
    for (let i = 0; i < 18; i++) { g.fillStyle = "#2a3540"; g.fillRect(16, 18 + i * 20, 70 + ((i * 37) % 50), 7); }
    const r = (n) => ((Math.sin(n * 12.9898) * 43758.5453) % 1 + 1) % 1;
    for (let i = 0; i < 17; i++) {
      const n = i + Math.floor(scroll);
      const indent = [0, 1, 1, 2, 2, 1, 0][n % 7] * 22;
      g.fillStyle = ["#8a96a3", "#c9d1d9", "#7f8c99", "#b4bec8"][n % 4];
      g.fillRect(172 + indent, 20 + i * 21, 60 + r(n) * 300, 8);
      if (r(n + 7) > 0.6) { g.fillStyle = "#5f6b77"; g.fillRect(172 + indent + 80 + r(n) * 260, 20 + i * 21, 40 + r(n + 3) * 60, 8); }
    }
  };
  const drawing = () => {
    g.fillStyle = "#0c1116"; g.fillRect(0, 0, 640, 384);
    g.strokeStyle = "#d6dde4"; g.lineWidth = 2;
    // 正面図・上面図・側面図（雨よけ：浅い覆いと、下の骨組み・推進器）
    const front = (x, y) => {
      g.beginPath(); g.moveTo(x - 110, y); g.quadraticCurveTo(x, y - 55, x + 110, y); g.lineTo(x + 110, y + 22); g.lineTo(x - 110, y + 22); g.closePath(); g.stroke();
      g.beginPath(); g.moveTo(x - 90, y + 34); g.lineTo(x + 90, y + 34); g.stroke();
      for (const dx of [-80, -26, 26, 80]) { g.strokeRect(x + dx - 9, y + 26, 18, 12); }
    };
    front(170, 120);
    g.beginPath(); g.arc(470, 125, 95, 0, Math.PI * 2); g.stroke();
    g.beginPath(); g.moveTo(400, 58); g.lineTo(540, 192); g.moveTo(540, 58); g.lineTo(400, 192); g.stroke();
    for (const [dx, dy] of [[-50, -50], [50, -50], [-50, 50], [50, 50]]) { g.beginPath(); g.arc(470 + dx, 125 + dy, 12, 0, Math.PI * 2); g.stroke(); }
    front(170, 280);
    g.setLineDash([6, 6]); g.strokeStyle = "#7f8c99";
    g.beginPath(); g.moveTo(60, 330); g.lineTo(280, 330); g.moveTo(375, 245); g.lineTo(565, 245); g.stroke(); g.setLineDash([]);
    g.fillStyle = "#7f8c99"; g.fillRect(380, 290, 180, 8); g.fillRect(380, 310, 120, 8); g.fillRect(380, 330, 150, 8);
  };
  return { tex, code, drawing, mode: null, set(mode, scroll = 0) {
    const key = mode === "code" ? `code${Math.floor(scroll)}` : mode;
    if (this.mode === key) return;
    this.mode = key;
    if (mode === "code") code(scroll); else drawing();
    tex.needsUpdate = true;
  } };
}

/** 技術者と机：机・椅子・はんだごて（持っている間は手に付く）・画面。 */
class Engineer {
  constructor(humanGltf, deskGltf) {
    this.p = new Person(humanGltf);
    this.root = new THREE.Group();
    this.root.add(this.p.root);
    this.desk = deskGltf.scene.clone(true);
    this.desk.traverse((o) => { if (o.isMesh) { o.castShadow = true; o.receiveShadow = true; } });
    this.root.add(this.desk);
    this.iron = this.desk.getObjectByName("Iron");
    this.ironRest = this.iron.matrix.clone();
    this.screen = screenTexture();
    const scr = this.desk.getObjectByName("Screen");
    scr.material = new THREE.MeshBasicMaterial({ map: this.screen.tex, toneMapped: false });
    this.ring = stageRing(DESK_RING.clone(), DESK_RING.y + 0.002, 0.08);
    this.root.add(this.ring);
    this.p.set("work", 0, false);
    // 持つ物の、手からのずれ（つかむこまの姿で求める）
    this.ironOff = this.offsetAt("work", WORK.iron[0], this.iron);
    this.p.set("work", 0, false);
  }

  /** 姿 name の時刻 t での、右手から見た obj（今の置き場）の姿。 */
  offsetAt(name, t, obj) {
    this.p.set(name, 0, false);
    this.p.pose(t, 0);
    this.root.updateMatrixWorld(true);
    return new THREE.Matrix4().copy(this.p.hand.matrixWorld).invert().multiply(obj.matrixWorld);
  }

  /** 持っている物を手に付ける（手の世界の姿 × ずれ を、物の親の座標に直す）。 */
  attach(obj, off) {
    const w = new THREE.Matrix4().multiplyMatrices(this.p.hand.matrixWorld, off);
    const local = new THREE.Matrix4().copy(obj.parent.matrixWorld).invert().multiply(w);
    local.decompose(obj.position, obj.quaternion, obj.scale);
  }

  /** 作業（くり返し）。wt はくり返しの中の時刻。 */
  work(wt, now) {
    this.p.set("work", now);
    this.p.pose(wt, now);
    const held = wt >= WORK.iron[0] && wt < WORK.iron[1];
    if (held) this.attach(this.iron, this.ironOff);
    else this.ironRest.decompose(this.iron.position, this.iron.quaternion, this.iron.scale);
    this.screen.set("code", wt * 1.6);
  }
}

export class TeamStage {
  constructor(renderer) {
    this.renderer = renderer;
    this.scenes = {};
    this.ready = this.build();
  }

  async build() {
    const [human, woman, child, elderM, elderW, desk] = await Promise.all(["human", "woman", "child", "elder_man", "elder_woman", "desk"].map(loadGlb));
    const inv = async (key) => loadModel(null, key);
    // ---------- focus ----------
    {
      const S = createScene(this.renderer); S.environmentIntensity = 0.5;
      const cam = new THREE.PerspectiveCamera(28, 1920 / 1080, 0.05, 80);
      const all = new THREE.Group(); S.add(all);
      const w = new Person(woman, { tint: { "t-shirt": 0x8a3b45 } });
      w.root.position.set(-1.05, 0, 0.25); w.root.rotation.y = 0.40;
      all.add(w.root);
      all.add(stageRing(new THREE.Vector3(-1.05, 0, 0.25), 0.003, 0.42));
      const mini = new Mini(await inv("rain"), 0.34, 1.60 / 1.75);
      w.root.add(mini.group);
      const eng = new Engineer(human, desk);
      eng.root.position.set(1.35, 0, -0.30); eng.root.rotation.y = THREE.MathUtils.degToRad(118);
      all.add(eng.root);
      // 机の輪に置く小さな雨よけ（届いてから）
      const deskMini = new Mini(await inv("rain"), 0.22, 1);
      deskMini.at(0, true);
      eng.root.add(deskMini.group);
      deskMini.group.position.copy(DESK_RING).add(new THREE.Vector3(0, 0.05, 0));
      deskMini.group.visible = false;
      all.updateMatrixWorld(true);
      eng.miniOff = eng.offsetAt("receive", RECEIVE.hold[0], deskMini.group);
      deskMini.home = deskMini.group.matrix.clone();
      eng.p.set("work", 0, false);
      const m = measure(all);
      const lights = await dress(S, all, { ...m, radius: m.radius * 0.75 }, { floating: false });
      this.scenes.focus = { S, cam, w, mini, eng, deskMini, lights, all };
    }
    // ---------- rise ----------
    {
      const S = createScene(this.renderer); S.environmentIntensity = 0.5;
      const cam = new THREE.PerspectiveCamera(30, 1920 / 1080, 0.05, 120);
      const lift = new THREE.Group(); S.add(lift);        // 土台ごと持ち上がる
      // 土台：黒い円柱の台（上の縁に橙の細い線）。高さは持ち上がった分だけ伸びる
      const baseMat = new THREE.MeshStandardMaterial({ color: 0x15181b, roughness: 0.8, metalness: 0.1 });
      const base = new THREE.Mesh(new THREE.CylinderGeometry(3.4, 3.4, 1, 96, 1, false), baseMat);
      base.receiveShadow = true; S.add(base);
      const edge = new THREE.Mesh(new THREE.TorusGeometry(3.4, 0.008, 6, 160), new THREE.MeshBasicMaterial({ color: 0xff6a26 }));
      edge.rotation.x = -Math.PI / 2; S.add(edge);
      const eng = new Engineer(human, desk);
      eng.root.rotation.y = THREE.MathUtils.degToRad(122);
      eng.root.position.set(0.25, 0, -0.75);
      lift.add(eng.root);
      const center = new THREE.Vector3(0, 0.9, -0.6);
      const who = [
        [woman, { "t-shirt": 0x8a3b45 }, 1.60, "lib-light", -2.55, 0.05, 0.75],
        [child, { "t-shirt": 0xd2a93c }, 1.34, "lib-phone", -1.70, 1.35, 0.45],
        [human, {}, 1.75, "lift", -0.55, 2.05, 0.15],
        [elderW, {}, 1.52, "lib-heater", 1.75, 1.35, -0.45],
        [elderM, { polo: 0xb9a98a }, 1.66, "lib-pack", 2.55, 0.05, -0.75],
      ];
      const people = [];
      for (const [i, [g, tint, h, key, x, z, ry]] of who.entries()) {
        const p = new Person(g, { tint });
        p.root.position.set(x, 0, z); p.root.rotation.y = ry;
        p.set("assemble", 0, false);
        lift.add(p.root);
        const ring = stageRing(new THREE.Vector3(x, 0, z), 0.003, 0.36);
        lift.add(ring);
        const mini = new Mini(await inv(key), 0.30, h / 1.75);
        p.root.add(mini.group);
        // 1 人目が 2.6 秒、そのあと 0.8 秒ずつおいて、組み上がった発明を真ん中へ送る
        const launch = 2.6 + i * 0.8;
        people.push({ p, ring, mini, launch, phase: 4.5 - launch, h });
      }
      const m = measure(lift);
      const lights = await dress(S, lift, { ...m, radius: m.radius * 0.7 }, { floating: false });
      this.scenes.rise = { S, cam, lift, base, edge, eng, people, center, lights };
    }
  }

  show(mode, step) { this.mode = mode; this.step = step; Person.hold = this.hold; }

  render(t, time) {
    const sc = this.scenes[this.mode];
    if (!sc) return;
    if (this.mode === "focus") this.renderFocus(sc, t, time);
    else this.renderRise(sc, t, time);
    this.renderer.render(sc.S, sc.cam);
  }

  renderFocus(sc, t, time) {
    const { w, mini, eng, deskMini } = sc;
    const s1 = this.step >= 1;
    const now = time;
    // 女性
    if (!s1) {
      w.set("assemble", now, false); w.pose(time % ASSEMBLE.len, now);
      mini.at(time % ASSEMBLE.len);
      mini.group.visible = true;
    } else {
      w.set("push", now, true);
      const pt = t < 4 ? t : 2 + ((t - 2) % 2);
      w.pose(pt, now);
      // 押し出す間は手と一緒に前へ、0.6 秒で手を離れて机の輪へ
      mini.at(0, true);
      const reach = smooth(t / 0.67) * 0.22 * (1.60 / 1.75);
      const start = MINI_AT(1.60 / 1.75).add(new THREE.Vector3(0, 0, reach));
      const FLY = [0.6, 2.1];
      if (t < FLY[0]) { mini.group.visible = true; mini.group.position.copy(start); mini.group.scale.setScalar(1); }
      else if (t < FLY[1]) {
        mini.group.visible = true;
        const k = smooth((t - FLY[0]) / (FLY[1] - FLY[0]));
        const a = w.root.localToWorld(start.clone());
        const b = eng.root.localToWorld(DESK_RING.clone().add(new THREE.Vector3(0, 0.05, 0)));
        const p = a.clone().lerp(b, k); p.y += Math.sin(Math.PI * k) * 0.55;
        mini.group.position.copy(w.root.worldToLocal(p));
        mini.group.scale.setScalar(1 - 0.5 * k);
      } else mini.group.visible = false;
      deskMini.group.visible = t >= FLY[1];
    }
    // 技術者
    const RS = 2.1;                                   // 受け取りの始まり
    if (!s1 || t < RS) { eng.work(time % WORK.len, now); if (!s1) deskMini.group.visible = false; }
    else if (t < RS + RECEIVE.len) {
      const rt = t - RS;
      eng.p.set("receive", now); eng.p.pose(rt, now);
      eng.ironRest.decompose(eng.iron.position, eng.iron.quaternion, eng.iron.scale);
      if (rt >= RECEIVE.hold[0] && rt < RECEIVE.hold[1]) eng.attach(deskMini.group, eng.miniOff);
      else deskMini.home.decompose(deskMini.group.position, deskMini.group.quaternion, deskMini.group.scale);
      if (rt >= RECEIVE.drawingAt) eng.screen.set("drawing"); else eng.screen.set("code", 0);
    } else {
      eng.work((t - RS - RECEIVE.len) % WORK.len, now);
      eng.screen.set("drawing");
      deskMini.home.decompose(deskMini.group.position, deskMini.group.quaternion, deskMini.group.scale);
    }
    w.fade(1); eng.p.fade(1);
    // カメラ：2 人を正面やや上から。段 1 は少しだけ寄る
    const k = s1 ? smooth(t / 3) : 0;
    sc.cam.position.set(0.15 + 0.2 * k, 2.05 - 0.05 * k, 6.7 - 0.35 * k);
    sc.cam.lookAt(0.2 + 0.1 * k, 1.12, 0);
    sc.lights.light(0);
  }

  renderRise(sc, t, time) {
    const { eng, people, base, edge, lift } = sc;
    const s1 = this.step >= 1;
    eng.work(time % WORK.len, time);
    // 土台の高さ：真ん中に届いた発明の数だけ上がる（5 つで 0.55 m）
    let arrived = 0;
    for (const it of people) {
      const show = s1 ? smooth((t - 0.2 - people.indexOf(it) * 0.25) / 0.6) : 0;
      it.p.fade(show);
      it.ring.traverse((n) => { if (n.material) { n.material.transparent = true; n.material.opacity = show; } });
      if (show <= 0.01) { it.mini.group.visible = false; continue; }
      const lt = ((t + it.phase) % ASSEMBLE.len + ASSEMBLE.len) % ASSEMBLE.len;
      it.p.pose(lt, time);
      // 組み上がって 4.5 秒で、真ん中へ飛ぶ（1.2 秒）。そのあと次を組み立てる
      const since = t - it.launch;
      const cyc = since >= 0 ? since % ASSEMBLE.len : -1;
      if (cyc >= 0 && cyc < 1.2) {
        const k = smooth(cyc / 1.2);
        const a = it.p.root.localToWorld(MINI_AT(it.h / 1.75));
        const b = lift.localToWorld(sc.center.clone());
        const p = a.clone().lerp(b, k); p.y += Math.sin(Math.PI * k) * 0.8;
        it.mini.at(0, true);
        it.mini.group.position.copy(it.p.root.worldToLocal(p));
        it.mini.group.scale.setScalar(1 - 0.85 * k);
        it.mini.group.visible = true;
      } else {
        it.mini.group.position.copy(MINI_AT(it.h / 1.75)); it.mini.group.scale.setScalar(1);
        it.mini.at(lt);
        it.mini.group.visible = !(cyc >= 1.2 && lt > 4.5);
      }
      if (since >= 1.2) arrived += 1;
    }
    const h = s1 ? 0.55 * smooth(Math.min(5, arrived) / 5) : 0;
    this.riseH = (this.riseH ?? h) + (h - (this.riseH ?? h)) * 0.06;
    if (this.hold) this.riseH = h;
    const H = this.riseH;
    lift.position.y = H;
    base.scale.set(1, Math.max(0.001, H), 1); base.position.y = H / 2; base.visible = H > 0.005;
    edge.position.y = H + 0.002; edge.visible = H > 0.005;
    // カメラ：段 0 は技術者に寄り、段 1 で引いて上がる
    const k = s1 ? smooth(t / 3.5) : 0;
    sc.cam.position.set(0.9 - 0.9 * k, 1.9 + 1.9 * k + H * 0.7, 3.9 + 5.0 * k);
    sc.cam.lookAt(0.1 - 0.1 * k, 0.95 + H * 0.8 - 0.05 * k, -0.6 + 0.9 * k);
    sc.lights.light(0);
  }
}
