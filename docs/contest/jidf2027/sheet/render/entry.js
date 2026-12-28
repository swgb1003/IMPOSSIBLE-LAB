// 発明品の 3D（GLB）を、背景が透明の PNG にする（応募資料の「その他の発明品」）。make_inv.py から使う。
import * as THREE from "three";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";
import { RoomEnvironment } from "three/examples/jsm/environments/RoomEnvironment.js";

// az・el はカメラの向き（度）、shadow は床の影の濃さ、blur は影のぼけ
window.renderGLB = async (b64, o = {}) => {
  const W = o.w ?? 1600, H = o.h ?? 1200;
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true });
  renderer.setPixelRatio(1);
  renderer.setSize(W, H);
  renderer.setClearColor(0x000000, 0);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.NoToneMapping;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.VSMShadowMap;
  const scene = new THREE.Scene();
  const pmrem = new THREE.PMREMGenerator(renderer);
  scene.environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
  scene.environmentIntensity = o.env ?? 0.75;
  const bin = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
  const gltf = await new Promise((res, rej) => new GLTFLoader().parse(bin.buffer, "", res, rej));
  const root = gltf.scene;
  scene.add(root);
  root.updateMatrixWorld(true);
  root.traverse((m) => { if (m.isMesh) { m.castShadow = true; m.receiveShadow = true; } });
  const box = new THREE.Box3().setFromObject(root);
  const size = box.getSize(new THREE.Vector3()), c = box.getCenter(new THREE.Vector3());
  scene.add(new THREE.HemisphereLight(0xffffff, 0xb9b4a8, o.hemi ?? 0.5));
  const key = new THREE.DirectionalLight(0xffffff, o.key ?? 1.5);
  const R = Math.max(size.x, size.y, size.z);
  key.position.set(c.x - R * 0.5, box.max.y + R * 3, c.z + R * 0.7);
  key.target.position.copy(c);
  key.castShadow = true;
  key.shadow.mapSize.set(4096, 4096);
  const sc = key.shadow.camera; sc.left = -R * 1.6; sc.right = R * 1.6; sc.top = R * 1.6; sc.bottom = -R * 1.6; sc.near = 0.01; sc.far = R * 8;
  key.shadow.radius = o.blur ?? 14; key.shadow.blurSamples = 25; key.shadow.bias = -0.0002;
  scene.add(key, key.target);
  const fill = new THREE.DirectionalLight(0xffffff, o.fill ?? 0.35);
  fill.position.set(c.x + R * 2, c.y + R * 0.6, c.z + R * 1.2);
  scene.add(fill);
  const g = new THREE.Mesh(new THREE.PlaneGeometry(R * 8, R * 8), new THREE.ShadowMaterial({ opacity: o.shadow ?? 0.2 }));
  g.rotation.x = -Math.PI / 2; g.position.set(c.x, box.min.y + 0.0005, c.z); g.receiveShadow = true;
  scene.add(g);
  const cam = new THREE.PerspectiveCamera(o.fov ?? 24, W / H, 0.01, 200);
  const az = ((o.az ?? 35) * Math.PI) / 180, el = ((o.el ?? 18) * Math.PI) / 180;
  const dir = new THREE.Vector3(Math.sin(az) * Math.cos(el), Math.sin(el), Math.cos(az) * Math.cos(el));
  // 8 つの角がすべて画面に収まる距離を探す
  let d = R * 2;
  const corners = [];
  for (const x of [box.min.x, box.max.x]) for (const y of [box.min.y, box.max.y]) for (const z of [box.min.z, box.max.z]) corners.push(new THREE.Vector3(x, y, z));
  for (let i = 0; i < 40; i++) {
    cam.position.copy(c).addScaledVector(dir, d); cam.lookAt(c); cam.updateMatrixWorld(true); cam.updateProjectionMatrix();
    let m = 0;
    for (const p of corners) { const q = p.clone().project(cam); m = Math.max(m, Math.abs(q.x), Math.abs(q.y)); }
    d *= m / (o.fit ?? 0.9);
  }
  cam.position.copy(c).addScaledVector(dir, d); cam.lookAt(c);
  renderer.render(scene, cam);
  const url = renderer.domElement.toDataURL("image/png");
  renderer.dispose();
  return { url, size: size.toArray() };
};
