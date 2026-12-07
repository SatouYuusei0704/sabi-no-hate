// マップの見た目・空・光・3Dモデル。画像ファイルは使わず、すべてコードで生成する
import * as THREE from 'three';
import { mergeGeometries } from '../lib/BufferGeometryUtils.js';
import { RARITIES } from './items.js';
import { HALF } from './world.js';

export const FOG = new THREE.Color('#c98d5c');
const rnd = Math.random;

// ---------- テクスチャ ----------
function canvasTex(size, draw) {
  const c = document.createElement('canvas');
  c.width = c.height = size;
  const g = c.getContext('2d');
  draw(g, size);
  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 8;
  return t;
}
function noise(g, s, n, colors, min, max, alpha) {
  for (let i = 0; i < n; i++) {
    g.globalAlpha = alpha * (0.4 + rnd() * 0.6);
    g.fillStyle = colors[(rnd() * colors.length) | 0];
    const x = rnd() * s, y = rnd() * s, r = min + rnd() * (max - min);
    // 端で途切れないように反対側にも描く
    for (const ox of [-s, 0, s]) for (const oy of [-s, 0, s]) {
      if (x + ox + r < 0 || x + ox - r > s || y + oy + r < 0 || y + oy - r > s) continue;
      g.beginPath(); g.ellipse(x + ox, y + oy, r, r * (0.5 + (i % 5) / 10), i, 0, 7); g.fill();
    }
  }
  g.globalAlpha = 1;
}
const fill = (g, s, c) => { g.fillStyle = c; g.fillRect(0, 0, s, s); };

function makeMaterials() {
  const sand = canvasTex(512, (g, s) => {
    fill(g, s, '#b58a5e');
    noise(g, s, 90, ['#a67a50', '#c69c6e', '#98704a'], 20, 80, 0.16);
    noise(g, s, 2600, ['#8a6543', '#d3ab7d', '#a37b52'], 0.5, 2, 0.5);
    noise(g, s, 70, ['#75573c', '#8d7357'], 2, 4.5, 0.7);
  });
  const concrete = canvasTex(256, (g, s) => {
    fill(g, s, '#b5aa9a');
    noise(g, s, 60, ['#8f8474', '#c8beae', '#9c8468'], 10, 50, 0.16);
    noise(g, s, 900, ['#7d7365', '#cfc6b8'], 0.4, 1.5, 0.5);
    g.strokeStyle = '#5c5245'; g.lineWidth = 1; g.globalAlpha = 0.6;
    for (let i = 0; i < 4; i++) { let x = rnd() * s, y = rnd() * s; g.beginPath(); g.moveTo(x, y); for (let k = 0; k < 9; k++) g.lineTo(x += (rnd() - 0.5) * 34, y += rnd() * 16); g.stroke(); }
  });
  const plaster = canvasTex(256, (g, s) => {
    fill(g, s, '#d2c4aa');
    noise(g, s, 50, ['#b39a78', '#ded2bb', '#99805f'], 8, 45, 0.2);
    for (let i = 0; i < 3; i++) { // はがれて見えるレンガ
      const x = ((rnd() * 7) | 0) * 32, y = ((rnd() * 14) | 0) * 16;
      for (let r = 0; r < 3; r++) for (let c = 0; c < 2; c++) { g.fillStyle = ['#8f5840', '#7d4a36', '#9a6448'][(rnd() * 3) | 0]; g.fillRect(x + c * 14 + (r % 2) * 6, y + r * 7, 13, 6); }
    }
    noise(g, s, 500, ['#8d7a5e', '#e3d8c4'], 0.4, 1.5, 0.4);
  });
  const corrugated = (rusty) => canvasTex(256, (g, s) => {
    fill(g, s, '#c9beb0');
    for (let x = 0; x < s; x += 16) {
      const l = g.createLinearGradient(x, 0, x + 16, 0);
      l.addColorStop(0, '#887d70'); l.addColorStop(0.4, '#ded4c6'); l.addColorStop(1, '#887d70');
      g.fillStyle = l; g.fillRect(x, 0, 16, s);
    }
    noise(g, s, rusty ? 70 : 22, ['#7a4022', '#96552f', '#5d3018'], 4, 26, rusty ? 0.42 : 0.35);
    noise(g, s, 500, ['#5a331d', '#e0cdb4'], 0.4, 1.8, 0.4);
  });
  const metal = canvasTex(256, (g, s) => {
    fill(g, s, '#cfc7bc');
    noise(g, s, 40, ['#8a5233', '#a39a8e', '#6e3d24'], 4, 24, 0.28);
    noise(g, s, 600, ['#6b4a35', '#efe6da'], 0.4, 1.4, 0.45);
  });
  const wood = canvasTex(256, (g, s) => {
    for (let y = 0; y < s; y += 32) {
      g.fillStyle = ['#b99b76', '#a98a66', '#c4a680'][(y / 32) % 3]; g.fillRect(0, y, s, 32);
      g.strokeStyle = '#7c6246'; g.globalAlpha = 0.45;
      for (let i = 0; i < 6; i++) { const yy = y + rnd() * 32; g.beginPath(); g.moveTo(0, yy); g.bezierCurveTo(80, yy + 4, 160, yy - 4, s, yy); g.stroke(); }
      g.globalAlpha = 1; g.fillStyle = '#4b3826'; g.fillRect(0, y, s, 2);
    }
  });
  const M = (map, rough = 0.95, metalness = 0) => new THREE.MeshStandardMaterial({ map, roughness: rough, metalness, vertexColors: true });
  return {
    sand: new THREE.MeshStandardMaterial({ map: sand, roughness: 1 }),
    concrete: M(concrete), plaster: M(plaster), rust: M(corrugated(true), 0.8, 0.15), container: M(corrugated(false), 0.75, 0.15),
    metal: M(metal, 0.7, 0.2), wood: M(wood),
    plain: new THREE.MeshStandardMaterial({ roughness: 0.95, vertexColors: true, flatShading: true, side: THREE.DoubleSide }),
  };
}

// ---------- マップ ----------
export function buildWorld(scene, layout) {
  const mats = makeMaterials();
  const buckets = {};
  const add = (geo, mat, tint, m4) => {
    let g = geo.index ? geo.toNonIndexed() : geo.clone();
    if (m4) g.applyMatrix4(m4);
    const p = g.attributes.position, n = g.attributes.normal, uv = new Float32Array(p.count * 2), col = new Float32Array(p.count * 3);
    const c = new THREE.Color(tint);
    for (let i = 0; i < p.count; i++) {
      const ax = Math.abs(n.getX(i)), ay = Math.abs(n.getY(i)), az = Math.abs(n.getZ(i));
      const x = p.getX(i), y = p.getY(i), z = p.getZ(i);
      const [u, v] = ay > ax && ay > az ? [x, z] : ax > az ? [z, y] : [x, y];
      const size = mat === 'plaster' ? 5 : 2.5; // 画像1枚が何mか
      uv[i * 2] = u / size; uv[i * 2 + 1] = v / size;
      const shade = 0.72 + 0.28 * Math.min(1, y / 1.2 + (ay > 0.5 ? 0.6 : 0)); // 地面近くを少し暗く
      col[i * 3] = c.r * shade; col[i * 3 + 1] = c.g * shade; col[i * 3 + 2] = c.b * shade;
    }
    g.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
    g.setAttribute('color', new THREE.BufferAttribute(col, 3));
    (buckets[mat] ??= []).push(g);
  };
  const at = (x, y, z, ry = 0, s = 1, rx = 0, rz = 0) => new THREE.Matrix4().compose(
    new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz, 'YXZ')), new THREE.Vector3(s, s, s));

  for (const b of layout.boxes) add(new THREE.BoxGeometry(b.w, b.h, b.d), b.mat, b.tint, at(b.x, b.y + b.h / 2, b.z));

  for (const p of layout.props) {
    const base = at(p.x, 0, p.z, p.rot, p.scale);
    const part = (geo, mat, tint, x, y, z, rx = 0, ry = 0, rz = 0) => add(geo, mat, tint, base.clone().multiply(at(x, y, z, ry, 1, rx, rz)));
    const B = (w, h, d) => new THREE.BoxGeometry(w, h, d), C = (a, b, h, n = 10) => new THREE.CylinderGeometry(a, b, h, n);
    if (p.type === 'barrel') {
      part(C(0.3, 0.3, 0.95, 14), 'metal', p.tint, 0, 0.475, 0);
      for (const y of [0.05, 0.35, 0.65, 0.93]) part(C(0.325, 0.325, 0.04, 14), 'metal', p.tint, 0, y, 0);
    } else if (p.type === 'tires') {
      for (let i = 0; i < 3; i++) part(new THREE.TorusGeometry(0.33, 0.13, 7, 14), 'plain', '#2b2622', (i % 2) * 0.06, 0.13 + i * 0.25, 0, Math.PI / 2);
    } else if (p.type === 'tree') {
      part(C(0.1, 0.2, 2.6, 6), 'plain', '#5b4534', 0, 1.3, 0, 0.05);
      for (const [y, a, r, l] of [[1.7, 0, 0.9, 1.5], [2.1, 2.2, 0.8, 1.3], [2.4, 4.1, 0.6, 1.5], [2.5, 1.1, 0.4, 1.1]])
        part(C(0.02, 0.08, l, 5), 'plain', '#5b4534', Math.sin(a) * Math.sin(r) * l / 2, y + Math.cos(r) * l / 2, Math.cos(a) * Math.sin(r) * l / 2, r, a);
    } else if (p.type === 'rock') {
      const g = new THREE.IcosahedronGeometry(0.85, 1), q = g.attributes.position;
      for (let i = 0; i < q.count; i++) { const f = 0.86 + 0.2 * Math.sin(q.getX(i) * 5 + p.x) * Math.cos(q.getZ(i) * 4 + p.z); q.setXYZ(i, q.getX(i) * f, q.getY(i) * f * 0.85, q.getZ(i) * f); }
      g.computeVertexNormals();
      part(g, 'plain', '#a07a58', 0, 0.35, 0);
    } else if (p.type === 'grass') {
      for (let i = 0; i < 7; i++) part(new THREE.ConeGeometry(0.03, 0.5, 3), 'plain', i % 2 ? '#a88d52' : '#8c7443', Math.sin(i * 2.4) * 0.13, 0.2, Math.cos(i * 2.4) * 0.13, Math.cos(i * 2.4) * 0.5, 0, -Math.sin(i * 2.4) * 0.5);
    } else if (p.type === 'debris') {
      for (let i = 0; i < 4; i++) part(B(0.14 + i * 0.07, 0.1, 0.16), 'concrete', '#a89a86', Math.sin(i * 2 + p.x) * 0.3, 0.04, Math.cos(i * 3 + p.z) * 0.3, 0.2 * i, i, 0.1);
    } else if (p.type === 'car') {
      part(B(1.8, 0.55, 4.1), 'metal', p.tint, 0, 0.58, 0);
      part(B(1.55, 0.5, 2.0), 'plain', '#231f1c', 0, 1.08, -0.15);
      part(B(1.6, 0.07, 1.9), 'metal', p.tint, 0, 1.34, -0.15);
      for (const sx of [-0.76, 0.76]) for (const z of [-1.1, -0.15, 0.82]) part(B(0.09, 0.5, 0.09), 'metal', p.tint, sx, 1.08, z);
      for (const sx of [-0.85, 0.85]) for (const z of [-1.3, 1.3]) part(C(0.34, 0.34, 0.22, 12), 'plain', '#2b2622', sx, 0.32, z, 0, 0, Math.PI / 2);
      part(B(1.7, 0.16, 0.12), 'metal', '#857b6d', 0, 0.42, 2.08); part(B(1.7, 0.16, 0.12), 'metal', '#857b6d', 0, 0.42, -2.08);
    } else if (p.type === 'watertank') {
      part(C(2.2, 2.2, 3, 16), 'rust', '#b5744e', 0, 6.6, 0); part(new THREE.ConeGeometry(2.4, 1, 16), 'rust', '#8f5537', 0, 8.6, 0);
      part(B(4.2, 0.2, 4.2), 'wood', '#7c6650', 0, 5, 0);
    } else if (p.type === 'tower') {
      for (const sx of [-1, 1]) for (const sz of [-1, 1]) part(B(0.14, 14, 0.14), 'metal', '#94503a', sx * 0.42, 7.5, sz * 0.42, -sz * 0.035, 0, sx * 0.035);
      for (let y = 1.6; y < 14; y += 1.5) { const w = 1.4 - y * 0.06; part(B(w, 0.08, w), 'metal', '#94503a', 0, y, 0); }
      part(B(5, 0.14, 0.14), 'metal', '#94503a', 0, 12.4, 0); part(B(3.4, 0.14, 0.14), 'metal', '#94503a', 0, 14, 0);
    }
  }

  // 外周のスクラップ柵と、その外の岩山・廃ビルの影
  for (let i = 0; i < 4; i++) for (let k = -HALF; k < HALF; k += 2.5) {
    const h = 2.6 + Math.abs(Math.sin(k * 1.7 + i * 3)) * 1.7, o = HALF + 0.15, t = ['#a9654a', '#8f8371', '#7b5543', '#b08a5c'][Math.abs(Math.round(k * 3 + i)) % 4];
    const [x, z] = [[k + 1.25, -o], [k + 1.25, o], [-o, k + 1.25], [o, k + 1.25]][i];
    add(new THREE.BoxGeometry(i < 2 ? 2.6 : 0.16, h, i < 2 ? 0.16 : 2.6), 'rust', t, at(x, h / 2 - 0.1, z, 0, 1, i < 2 ? 0.03 : 0, i < 2 ? 0 : 0.03));
  }
  for (let i = 0; i < 46; i++) {
    const a = i / 46 * 6.283 + Math.sin(i * 7) * 0.05, r = 78 + (i * 37 % 60), x = Math.cos(a) * r, z = Math.sin(a) * r;
    if (i % 3) { const h = 10 + (i * 53 % 26); add(new THREE.BoxGeometry(8 + i % 5, h, 8 + i % 4), 'plain', '#7d5a42', at(x, h / 2 - 1, z, a, 1, 0, (i % 7 - 3) * 0.02)); } else add(new THREE.CylinderGeometry(7, 14, 13 + i % 9, 7), 'plain', '#98694a', at(x, 5, z, a));
  }
  for (const [k, list] of Object.entries(buckets)) {
    const m = new THREE.Mesh(mergeGeometries(list), mats[k]);
    m.castShadow = m.receiveShadow = true;
    scene.add(m);
  }

  const gg = new THREE.PlaneGeometry(420, 420, 70, 70); gg.rotateX(-Math.PI / 2);
  const q = gg.attributes.position, uv = gg.attributes.uv;
  for (let i = 0; i < q.count; i++) {
    const x = q.getX(i), z = q.getZ(i), out = Math.max(0, Math.max(Math.abs(x), Math.abs(z)) - HALF - 6);
    q.setY(i, out ? Math.min(1, out / 25) * (2.5 + 3 * Math.sin(x * 0.07) * Math.cos(z * 0.06)) : 0);
    uv.setXY(i, x / 7, z / 7);
  }
  gg.computeVertexNormals();
  const ground = new THREE.Mesh(gg, mats.sand); ground.receiveShadow = true; scene.add(ground);

  // 空
  const sunDir = new THREE.Vector3(-0.55, 0.42, -0.5).normalize();
  const sky = new THREE.Mesh(new THREE.SphereGeometry(300, 32, 16), new THREE.ShaderMaterial({
    side: THREE.BackSide, depthWrite: false, fog: false,
    uniforms: { hor: { value: FOG }, top: { value: new THREE.Color('#5d7480') }, sun: { value: sunDir } },
    vertexShader: 'varying vec3 d; void main(){ d=position; gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.); }',
    fragmentShader: `uniform vec3 hor,top,sun; varying vec3 d; void main(){ vec3 n=normalize(d); float h=max(n.y,0.);
      vec3 c=mix(hor,top,smoothstep(.02,.65,h)); float s=max(dot(n,sun),0.);
      c+=vec3(1.,.62,.3)*(pow(s,8.)*.35+pow(s,700.)*4.); float b=sin(n.x*9.+n.y*26.)*sin(n.z*7.-n.y*19.); c+=hor*.10*smoothstep(.2,.9,b)*smoothstep(.0,.2,h)*(1.-smoothstep(.3,.7,h));
      gl_FragColor=vec4(c,1.);
      #include <tonemapping_fragment>
      #include <colorspace_fragment>
    }`,
  }));
  scene.add(sky);
  scene.fog = new THREE.FogExp2(FOG.getHex(), 0.011);
  scene.add(new THREE.HemisphereLight('#dccdbd', '#a47c58', 2.9));
  const sun = new THREE.DirectionalLight('#ffd3a0', 3.4);
  sun.position.copy(sunDir).multiplyScalar(90);
  sun.castShadow = true;
  sun.shadow.mapSize.set(4096, 4096);
  Object.assign(sun.shadow.camera, { left: -58, right: 58, top: 50, bottom: -50, near: 10, far: 190 });
  sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.04;
  scene.add(sun);
  return { sky };
}

// ---------- モデル ----------
const matCache = {};
const M = (color, o = {}) => matCache[color + JSON.stringify(o)] ??= new THREE.MeshStandardMaterial({ color, roughness: 0.75, ...o });
const boxGeo = new THREE.BoxGeometry(1, 1, 1), cylGeo = new THREE.CylinderGeometry(0.5, 0.5, 1, 10), sphGeo = new THREE.SphereGeometry(0.5, 12, 8);
function P(parent, geo, mat, x, y, z, sx, sy, sz, rx = 0, ry = 0, rz = 0) {
  const m = new THREE.Mesh(geo, mat);
  m.position.set(x, y, z); m.scale.set(sx, sy, sz); m.rotation.set(rx, ry, rz); m.castShadow = true;
  parent.add(m);
  return m;
}

// 銃口は -z 方向。userData.muzzle に銃口の位置
export function weaponModel(type, rarity = 0) {
  const g = new THREE.Group();
  const gun = M('#4a443e', { metalness: 0.45, roughness: 0.5 }), dark = M('#282420', { metalness: 0.3, roughness: 0.6 }), wood = M('#7d5434');
  const acc = M(RARITIES[rarity].color, { emissive: RARITIES[rarity].color, emissiveIntensity: rarity > 2 ? 0.7 : rarity ? 0.25 : 0 });
  const b = (m, x, y, z, w, h, d, rx = 0) => P(g, boxGeo, m, x, y, z, w, h, d, rx);
  const tube = (m, y, z, r, l) => P(g, cylGeo, m, 0, y, z, r * 2, l, r * 2, Math.PI / 2);
  let mz = -0.5, sight = 0.1;
  if (type === 'pistol') {
    b(gun, 0, 0.03, -0.1, 0.045, 0.06, 0.26); b(wood, 0, -0.06, 0.0, 0.042, 0.14, 0.065, 0.25); b(dark, 0, -0.015, -0.1, 0.04, 0.03, 0.18); b(acc, 0, 0.035, -0.06, 0.048, 0.016, 0.1); mz = -0.25; sight = 0.075;
    b(dark, 0, 0.067, -0.21, 0.008, 0.015, 0.01);
  } else if (type === 'smg') {
    b(gun, 0, 0.02, -0.12, 0.06, 0.09, 0.36); tube(dark, 0.03, -0.38, 0.016, 0.2); b(dark, 0, -0.14, -0.16, 0.035, 0.24, 0.055, -0.1); b(dark, 0, -0.08, 0.03, 0.042, 0.13, 0.055, 0.3); b(gun, 0, 0.01, 0.17, 0.025, 0.05, 0.22); b(acc, 0, 0.03, -0.12, 0.064, 0.018, 0.2); mz = -0.49; sight = 0.1;
    b(dark, 0, 0.078, -0.27, 0.008, 0.035, 0.012);
  } else if (type === 'rifle') {
    b(gun, 0, 0.02, -0.12, 0.06, 0.1, 0.42); b(wood, 0, 0.02, -0.43, 0.056, 0.065, 0.24); tube(dark, 0.03, -0.65, 0.014, 0.32); b(dark, 0, -0.13, -0.17, 0.04, 0.2, 0.08, 0.22); b(dark, 0, -0.08, 0.05, 0.042, 0.13, 0.055, 0.3); b(wood, 0, -0.01, 0.22, 0.045, 0.1, 0.27); b(acc, 0, 0.035, -0.1, 0.064, 0.018, 0.24); mz = -0.82; sight = 0.115;
    b(dark, 0, 0.08, -0.74, 0.008, 0.06, 0.012); b(dark, -0.018, 0.085, -0.02, 0.01, 0.035, 0.02); b(dark, 0.018, 0.085, -0.02, 0.01, 0.035, 0.02);
  } else if (type === 'shotgun') {
    b(gun, 0, 0.02, -0.08, 0.065, 0.1, 0.32); tube(dark, 0.045, -0.5, 0.021, 0.6); tube(gun, 0, -0.45, 0.019, 0.48); b(wood, 0, 0, -0.42, 0.068, 0.06, 0.2); b(wood, 0, -0.04, 0.2, 0.048, 0.11, 0.32, 0.16); b(acc, 0, 0.03, -0.08, 0.069, 0.018, 0.2); mz = -0.8; sight = 0.1;
    b(acc, 0, 0.075, -0.77, 0.01, 0.016, 0.012);
  } else {
    b(wood, 0, -0.01, -0.12, 0.055, 0.08, 0.6); b(gun, 0, 0.04, -0.1, 0.045, 0.05, 0.4); tube(dark, 0.045, -0.75, 0.014, 0.72); tube(dark, 0.12, -0.1, 0.028, 0.32); P(g, cylGeo, dark, 0, 0.12, -0.27, 0.075, 0.07, 0.075, Math.PI / 2); b(dark, 0, 0.08, -0.1, 0.02, 0.05, 0.03); b(wood, 0, -0.05, 0.28, 0.048, 0.12, 0.28, 0.1); b(acc, 0, 0.035, -0.08, 0.059, 0.014, 0.24); mz = -1.12; sight = 0.12;
  }
  g.userData = { muzzle: new THREE.Vector3(0, 0.035, mz), sight };
  return g;
}

export function itemModel(it) {
  if (it.kind === 'weapon') { const m = weaponModel(it.type, it.rarity); m.scale.setScalar(1.15); return m; }
  const g = new THREE.Group(), c = RARITIES[it.rarity].color, a = M(c, { emissive: c, emissiveIntensity: 0.3 });
  if (it.kind === 'armor') { P(g, boxGeo, M('#5f5a4c'), 0, 0, 0, 0.42, 0.46, 0.2); P(g, boxGeo, a, 0, 0.05, 0.105, 0.28, 0.2, 0.03); for (const x of [-0.15, 0.15]) P(g, boxGeo, M('#5f5a4c'), x, 0.28, 0, 0.09, 0.14, 0.18); } else if (it.kind === 'med') { P(g, boxGeo, M('#e6dfd0'), 0, 0, 0, 0.36, 0.24, 0.14); P(g, boxGeo, M('#c4392b'), 0, 0, 0.075, 0.16, 0.05, 0.01); P(g, boxGeo, M('#c4392b'), 0, 0, 0.075, 0.05, 0.16, 0.01); } else { P(g, cylGeo, M('#6b6154', { metalness: 0.4 }), 0, 0, 0, 0.2, 0.26, 0.2); P(g, cylGeo, a, 0, 0.02, 0, 0.21, 0.09, 0.21); }
  return g;
}

const CRATES = { supply: ['#8a6b48', '#c9a24d', [0.95, 0.6, 0.6]], weapon: ['#59613f', '#d8c069', [1.15, 0.5, 0.55]], med: ['#d8cfbd', '#c4392b', [0.75, 0.55, 0.5]], vault: ['#4a3b34', '#ffac33', [1.1, 0.95, 0.8]] };
export const crateSize = (t) => CRATES[t][2];
export function crateModel(type) {
  const [c, a, [w, h, d]] = CRATES[type], g = new THREE.Group(), body = M(c), acc = M(a, { emissive: a, emissiveIntensity: 0.35 });
  P(g, boxGeo, body, 0, h * 0.36, 0, w, h * 0.72, d); P(g, boxGeo, M('#15110e'), 0, h * 0.721, 0, w * 0.9, 0.01, d * 0.88);
  for (const x of [-0.36, 0.36]) P(g, boxGeo, M('#3a322b'), x * w, h * 0.36, 0, 0.07, h * 0.74, d + 0.03);
  P(g, boxGeo, acc, 0, h * 0.5, d / 2 + 0.01, w * 0.3, h * 0.2, 0.03);
  const lid = new THREE.Group(); lid.position.set(0, h * 0.72, -d / 2); g.add(lid);
  P(lid, boxGeo, body, 0, h * 0.14, d / 2, w + 0.04, h * 0.28, d + 0.04);
  P(lid, boxGeo, acc, 0, h * 0.285, d / 2, w * 0.5, 0.012, 0.1);
  if (type === 'med') P(lid, boxGeo, acc, 0, h * 0.285, d / 2, 0.1, 0.012, d * 0.6);
  g.userData.lid = lid;
  return g;
}

// 敵。正面は +z。userData の手足をアニメーションさせる
export function enemyModel(type, elite) {
  const g = new THREE.Group(), u = g.userData;
  const limb = (parent, x, y, z) => { const p = new THREE.Group(); p.position.set(x, y, z); parent.add(p); return p; };
  u.body = limb(g, 0, 0, 0);
  if (type === 'mutant') {
    const skin = M('#8d7b5e'), raw = M('#7c3d33'), bone = M('#d5c5a0'), eye = M('#ffdf6b', { emissive: '#ffb52e', emissiveIntensity: 2.5 });
    const t = limb(u.body, 0, 0.85, 0); t.rotation.x = 0.75; u.torso = t;
    P(t, boxGeo, skin, 0, 0.3, 0, 0.44, 0.62, 0.3); P(t, sphGeo, raw, 0, 0.42, -0.12, 0.42, 0.42, 0.28);
    for (let i = 0; i < 4; i++) P(t, boxGeo, bone, 0, 0.1 + i * 0.15, -0.22, 0.05, 0.05, 0.12, -0.5);
    u.head = limb(u.body, 0, 1.28, 0.5);
    P(u.head, sphGeo, skin, 0, 0, 0, 0.3, 0.3, 0.38); P(u.head, boxGeo, raw, 0, -0.12, 0.1, 0.2, 0.08, 0.2); P(u.head, boxGeo, bone, 0, -0.07, 0.17, 0.16, 0.03, 0.06);
    for (const x of [-0.08, 0.08]) P(u.head, sphGeo, eye, x, 0.04, 0.16, 0.055, 0.055, 0.055);
    u.armL = limb(u.body, 0.28, 1.2, 0.3); u.armR = limb(u.body, -0.28, 1.2, 0.3);
    for (const a of [u.armL, u.armR]) { P(a, boxGeo, skin, 0, -0.4, 0, 0.12, 0.85, 0.13); for (const x of [-0.05, 0, 0.05]) P(a, boxGeo, bone, x, -0.9, 0.04, 0.025, 0.2, 0.03, -0.3); }
    u.legL = limb(u.body, 0.14, 0.85, 0); u.legR = limb(u.body, -0.14, 0.85, 0);
    for (const l of [u.legL, u.legR]) { P(l, boxGeo, skin, 0, -0.42, 0, 0.16, 0.85, 0.17); P(l, boxGeo, raw, 0, -0.8, 0.07, 0.15, 0.09, 0.28); }
  } else {
    const boss = type === 'boss';
    const cloth = M(boss ? '#4a3d35' : elite ? '#5b2b22' : '#7d6749'), pants = M(boss ? '#3a322c' : '#54493b'), leather = M('#3b2a20'), skin = M('#b98560');
    const plate = M(boss ? '#8f4c2e' : elite ? '#c08a2e' : '#8b8171', { metalness: 0.4, roughness: 0.55 }), eye = M(boss ? '#ff5a2a' : '#e6a13a', { emissive: boss ? '#ff3a10' : '#d9821d', emissiveIntensity: boss ? 3 : 1.1 });
    u.torso = limb(u.body, 0, 0.88, 0);
    P(u.torso, boxGeo, cloth, 0, 0.3, 0, 0.46, 0.6, 0.27); P(u.torso, boxGeo, plate, 0, 0.38, 0.14, 0.36, 0.32, 0.06); P(u.torso, boxGeo, leather, 0, 0.04, 0, 0.49, 0.1, 0.3); P(u.torso, boxGeo, leather, 0, 0.32, -0.21, 0.34, 0.42, 0.17);
    u.head = limb(u.body, 0, 1.64, 0);
    P(u.head, sphGeo, skin, 0, 0, 0, 0.27, 0.32, 0.29); P(u.head, boxGeo, leather, 0, -0.06, 0.09, 0.2, 0.14, 0.14); P(u.head, cylGeo, plate, 0, -0.08, 0.19, 0.08, 0.06, 0.08, Math.PI / 2);
    for (const x of [-0.06, 0.06]) P(u.head, sphGeo, eye, x, 0.04, 0.125, 0.085, 0.075, 0.05);
    if (boss) { P(u.head, boxGeo, plate, 0, 0.12, 0, 0.31, 0.12, 0.31); for (let i = 0; i < 5; i++) P(u.head, boxGeo, plate, (i - 2) * 0.065, 0.24, 0, 0.03, 0.2 - Math.abs(i - 2) * 0.03, 0.05); } else if (elite) { for (let i = 0; i < 5; i++) P(u.head, boxGeo, M('#d13b22'), 0, 0.19, 0.1 - i * 0.055, 0.035, 0.14, 0.05); } else P(u.head, sphGeo, cloth, 0, 0.05, -0.03, 0.31, 0.29, 0.31);
    u.armL = limb(u.body, 0.29, 1.4, 0); u.armR = limb(u.body, -0.29, 1.4, 0);
    for (const a of [u.armL, u.armR]) { P(a, boxGeo, cloth, 0, -0.16, 0, 0.14, 0.36, 0.15); P(a, boxGeo, skin, 0, -0.43, 0, 0.1, 0.28, 0.11); P(a, boxGeo, plate, 0, 0.03, 0, boss ? 0.28 : 0.19, 0.12, boss ? 0.3 : 0.2); }
    u.armR.rotation.x = -1.3; u.armL.rotation.set(-1.35, 0, -0.55);
    u.gun = weaponModel(boss ? 'shotgun' : elite ? 'smg' : 'rifle'); u.gun.rotation.y = Math.PI; u.gun.position.set(-0.2, 1.3, 0.42); u.body.add(u.gun);
    u.legL = limb(u.body, 0.13, 0.88, 0); u.legR = limb(u.body, -0.13, 0.88, 0);
    for (const l of [u.legL, u.legR]) { P(l, boxGeo, pants, 0, -0.4, 0, 0.18, 0.78, 0.2); P(l, boxGeo, leather, 0, -0.8, 0.05, 0.17, 0.16, 0.32); }
  }
  return g;
}

// ---------- 粒子・弾道・弾痕 ----------
export class Effects {
  constructor(scene) {
    this.scene = scene;
    const N = this.N = 900;
    this.pos = new Float32Array(N * 3); this.col = new Float32Array(N * 4); this.size = new Float32Array(N);
    this.ps = Array.from({ length: N }, () => ({ life: 0 })); this.next = 0;
    const g = this.geo = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(this.pos, 3)); g.setAttribute('pcol', new THREE.BufferAttribute(this.col, 4)); g.setAttribute('psize', new THREE.BufferAttribute(this.size, 1));
    const pts = new THREE.Points(g, new THREE.ShaderMaterial({
      transparent: true, depthWrite: false, uniforms: { h: { value: 800 } },
      vertexShader: 'attribute vec4 pcol; attribute float psize; varying vec4 c; uniform float h; void main(){ c=pcol; vec4 m=modelViewMatrix*vec4(position,1.); gl_PointSize=min(psize*h/max(-m.z,.1),300.); gl_Position=projectionMatrix*m; }',
      fragmentShader: `varying vec4 c; void main(){ float d=length(gl_PointCoord-.5)*2.; float a=c.a*smoothstep(1.,.3,d); if(a<.01)discard; gl_FragColor=vec4(c.rgb,a);
        #include <colorspace_fragment>
      }`,
    }));
    pts.frustumCulled = false; scene.add(pts); this.points = pts;
    this.tracers = Array.from({ length: 40 }, () => {
      const m = new THREE.Mesh(boxGeo, new THREE.MeshBasicMaterial({ color: '#ffd98a', transparent: true, blending: THREE.AdditiveBlending, depthWrite: false }));
      m.visible = false; scene.add(m); return { m, life: 0 };
    }); this.ti = 0;
    const dm = new THREE.MeshBasicMaterial({ color: '#1c1510', transparent: true, opacity: 0.75, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2 });
    this.decals = Array.from({ length: 70 }, () => { const m = new THREE.Mesh(new THREE.CircleGeometry(0.045, 8), dm); m.visible = false; scene.add(m); return m; }); this.di = 0;
    this.light = new THREE.PointLight('#ffb35c', 0, 14, 1.8); scene.add(this.light);
  }
  emit(x, y, z, o) {
    const p = this.ps[this.next]; this.next = (this.next + 1) % this.N;
    const s = o.speed ?? 1, c = new THREE.Color(o.color);
    Object.assign(p, { x, y, z, vx: (rnd() - 0.5) * 2 * s + (o.vx ?? 0), vy: (rnd() - 0.3) * 1.6 * s + (o.vy ?? 0), vz: (rnd() - 0.5) * 2 * s + (o.vz ?? 0), life: o.life * (0.6 + rnd() * 0.4), g: o.g ?? 0, size: o.size, grow: o.grow ?? 0, a: o.alpha ?? 1, r: c.r, gr: c.g, b: c.b });
    p.max = p.life;
  }
  burst(p, n, o) { for (let i = 0; i < n; i++) this.emit(p.x, p.y, p.z, o); }
  tracer(a, b, color = '#ffd98a', w = 0.018, life = 0.07) {
    const t = this.tracers[this.ti]; this.ti = (this.ti + 1) % this.tracers.length;
    t.m.visible = true; t.life = t.max = life; t.m.material.color.set(color);
    t.m.position.set((a.x + b.x) / 2, (a.y + b.y) / 2, (a.z + b.z) / 2); t.m.lookAt(b.x, b.y, b.z);
    t.m.scale.set(w, w, Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z));
  }
  decal(p, axis, d) {
    const m = this.decals[this.di]; this.di = (this.di + 1) % this.decals.length;
    const n = [0, 0, 0]; n[axis] = -Math.sign([d.x, d.y, d.z][axis]);
    m.visible = true; m.position.set(p.x + n[0] * 0.006, p.y + n[1] * 0.006, p.z + n[2] * 0.006); m.lookAt(m.position.x + n[0], m.position.y + n[1], m.position.z + n[2]);
  }
  flash(p, power = 30) { this.light.position.copy(p); this.light.intensity = power; }
  explosion(p) {
    this.burst(p, 26, { color: '#ff9c3a', speed: 4, life: 0.45, size: 0.5, grow: 0.6 }); this.burst(p, 14, { color: '#4a3c32', speed: 1.8, life: 1.1, size: 0.7, grow: 1, alpha: 0.6, vy: 0.8 }); this.flash(p, 90);
  }
  clear() { for (const p of this.ps) p.life = 0; for (const d of this.decals) d.visible = false; }
  update(dt) {
    this.ps.forEach((p, i) => {
      if (p.life <= 0) { this.size[i] = 0; this.col[i * 4 + 3] = 0; return; }
      p.life -= dt; p.vy -= p.g * dt; p.x += p.vx * dt; p.y += p.vy * dt; p.z += p.vz * dt;
      if (p.g && p.y < 0.02) { p.y = 0.02; p.vx *= 0.7; p.vz *= 0.7; p.vy = 0; }
      const k = Math.max(0, p.life / p.max);
      this.pos.set([p.x, p.y, p.z], i * 3); this.col.set([p.r, p.gr, p.b, p.a * Math.min(1, k * 2) * Math.min(1, (1 - k) * 12 + 0.2)], i * 4); this.size[i] = p.size * (1 + p.grow * (1 - k) * 2);
    });
    for (const k of ['position', 'pcol', 'psize']) this.geo.attributes[k].needsUpdate = true;
    for (const t of this.tracers) if (t.life > 0) { t.life -= dt; t.m.material.opacity = Math.max(0, t.life / t.max); if (t.life <= 0) t.m.visible = false; }
    this.light.intensity *= Math.exp(-dt * 22);
  }
}
