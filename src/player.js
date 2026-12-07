// プレイヤーの移動・射撃・手に持つ武器の表示
import * as THREE from 'three';
import { WEAPON_TYPES } from './items.js';
import { weaponModel } from './view.js';
import { sfx } from './audio.js';

const LOOK_SPEED = 0.0015; // 感度1のとき、マウス1カウントで回る角度(ラジアン)
const R = 0.35, STAND = 1.8, CROUCH = 1.2;
const damp = (a, b, k, dt) => a + (b - a) * (1 - Math.exp(-k * dt));
const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));

export class Player {
  constructor(raid, spawn) {
    this.raid = raid; this.load = raid.loadout;
    this.pos = new THREE.Vector3(spawn.x, 0, spawn.z); this.vel = new THREE.Vector3();
    this.yaw = Math.atan2(spawn.x, spawn.z); this.pitch = 0; // マップ中央を向く
    this.hp = this.maxHp = 100; this.stamina = 100; this.tired = false;
    this.grounded = true; this.crouch = false; this.height = STAND; this.eyeY = STAND - 0.12;
    this.ads = 0; this.recoil = 0; this.recoilYaw = 0; this.push = 0; this.pushYaw = 0; this.bloom = 0; this.spread = 0.02; this.cool = 0; this.reload = 0; this.swap = 0.4; this.healing = 0; this.melee = 0;
    this.bob = 0; this.sway = new THREE.Vector2(); this.kick = 0; this.shake = 0; this.flash = 0; this.run = 0; this.turn = 0;
    this.dead = false; this.deadT = 0;
    this.ammo = new Map(); this.apLeft = new Map();
    this.slot = this.load.equip.w1 ? 'w1' : 'w2';
    for (const s of ['w1', 'w2']) { const w = this.load.equip[s]; if (w) this.ammo.set(w.id, { mag: w.mag, res: w.mag * 5 }); }
    this.holder = new THREE.Group();
    raid.view.scene.add(this.holder);
    this.refresh();
  }
  get weapon() { return this.load.equip[this.slot]; }
  get armor() { return this.load.equip.armor; }
  get ap() { const a = this.armor; return a ? this.apLeft.get(a.id) ?? a.ap : 0; }
  get eye() { return new THREE.Vector3(this.pos.x, this.pos.y + this.height - 0.12, this.pos.z); }
  ammoOf(w) {
    if (!this.ammo.has(w.id)) this.ammo.set(w.id, { mag: w.mag, res: w.mag * 2 });
    return this.ammo.get(w.id);
  }
  forward() {
    const p = Math.min(1.55, this.pitch + this.recoil), y = this.yaw + this.recoilYaw, c = Math.cos(p);
    return new THREE.Vector3(-Math.sin(y) * c, Math.sin(p), -Math.cos(y) * c);
  }

  // 装備が変わったら、持っている武器の見た目を作り直す
  refresh() {
    if (!this.weapon) { const o = this.slot === 'w1' ? 'w2' : 'w1'; if (this.load.equip[o]) this.slot = o; }
    if (this.shown === this.weapon?.id) return;
    this.shown = this.weapon?.id;
    this.holder.clear(); this.model = null;
    this.reload = 0; this.swap = 0.35; this.bloom = 0;
    if (!this.weapon) return;
    this.model = weaponModel(this.weapon.type, this.weapon.rarity);
    const glove = new THREE.MeshStandardMaterial({ color: '#4d3a2b', roughness: 0.9 });
    const sleeve = new THREE.MeshStandardMaterial({ color: '#75654a', roughness: 1 });
    const long = this.weapon.type !== 'pistol';
    for (const [x, y, z, rz, rx] of [[0.015, -0.09, 0.05, 0.25, 0.9], [-0.02, -0.06, long ? -0.36 : -0.02, -0.5, 0.75]]) {
      const h = new THREE.Mesh(new THREE.BoxGeometry(0.075, 0.08, 0.1), glove);
      h.position.set(x, y, z);
      const a = new THREE.Mesh(new THREE.CylinderGeometry(0.04, 0.055, 0.42, 8), sleeve);
      a.position.set(x + Math.sin(rz) * 0.16, y - 0.16, z + 0.17); a.rotation.set(-rx, 0, rz);
      this.model.add(h, a);
    }
    this.holder.add(this.model);
  }
  select(s) {
    if (s === this.slot || !this.load.equip[s]) return;
    this.slot = s; this.healing = 0; this.refresh();
  }
  startReload() {
    const w = this.weapon;
    if (!w || this.reload > 0 || this.healing > 0) return;
    const a = this.ammoOf(w);
    if (a.mag >= w.mag || a.res <= 0) return;
    this.reload = w.reload; sfx('reload');
  }
  useMed() {
    if (this.healing > 0 || this.hp >= this.maxHp) return;
    if (!this.load.bag.some((x) => x.kind === 'med')) { this.raid.note('応急キットを持っていない'); return; }
    this.healing = 1.6; this.reload = 0;
  }

  update(dt, input) {
    this.shake = Math.max(0, this.shake - dt * 2.5);
    if (this.dead) {
      this.deadT += dt; this.eyeY = damp(this.eyeY, 0.25, 5, dt);
      this.vel.set(0, this.vel.y - 14 * dt, 0);
      this.raid.phys.move(this.pos, this.vel, dt, R, 0.5, true);
      return;
    }
    const free = !this.raid.bagOpen;
    const key = (c) => free && input.down(c), hit = (c) => free && input.hit(c);
    if (hit('KeyX')) this.turn = Math.PI; // 真後ろを向く
    this.look(dt, free, input);
    const v = this.walk(dt, key, hit, free, input);

    // 回復
    if (hit('KeyQ')) this.useMed();
    if (this.healing > 0) {
      this.healing -= dt;
      const i = this.load.bag.findIndex((x) => x.kind === 'med');
      if (i < 0) this.healing = 0;
      else if (this.healing <= 0) { this.hp = Math.min(this.maxHp, this.hp + this.load.bag[i].heal); this.load.bag.splice(i, 1); sfx('heal'); }
    }

    // 武器
    if (hit('Digit1')) this.select('w1');
    if (hit('Digit2')) this.select('w2');
    if (free && input.wheel()) this.select(this.slot === 'w1' ? 'w2' : 'w1');
    if (hit('KeyR')) this.startReload();
    if (hit('KeyV') && this.melee <= 0) this.doMelee();
    this.cool -= dt; this.swap -= dt; this.melee -= dt;
    this.bloom = damp(this.bloom, 0, 7, dt); 
    // 反動は滑らかに跳ねて、必ず元の照準に戻る(プレイヤーの向き自体は変えない)
    this.push = damp(this.push, 0, 9, dt); this.pushYaw = damp(this.pushYaw, 0, 9, dt);
    this.recoil = damp(this.recoil, this.push, 35, dt); this.recoilYaw = damp(this.recoilYaw, this.pushYaw, 35, dt);
    this.kick = damp(this.kick, 0, 13, dt);
    this.ads = damp(this.ads, this.aiming ? 1 : 0, 16, dt);

    const w = this.weapon;
    if (!w) { this.spread = 0.03; return; }
    const t = WEAPON_TYPES[w.type], a = this.ammoOf(w);
    if (this.reload > 0 && (this.reload -= dt) <= 0) {
      const n = Math.min(w.mag - a.mag, a.res);
      a.mag += n; a.res -= n; sfx('reloaded');
    }
    if (a.mag === 0 && a.res > 0 && this.cool <= 0 && this.swap <= 0) this.startReload();
    const adsCut = { shotgun: 0.3, sniper: 0.98 }[w.type] ?? 0.7;
    this.spread = w.spread * (1 - this.ads * adsCut) * (v < 1 ? 1 : 1.5) * (this.grounded ? 1 : 2) * (this.crouch ? 0.75 : 1) + this.bloom * (1 - this.ads * 0.6);
    const trigger = free && (t.auto ? input.button(0) : input.click());
    if (trigger && this.cool <= 0 && this.reload <= 0 && this.swap <= 0 && this.healing <= 0 && this.melee <= 0.2) {
      if (a.mag > 0) this.fire(w, t, a);
      else { this.cool = 0.25; sfx('empty'); this.raid.note('弾切れ  [1][2] 持ち替え / [V] 近接攻撃'); }
    }
  }
  look(dt, free, input) {
    const zoom = 1 + ((WEAPON_TYPES[this.weapon?.type]?.zoom ?? 1) - 1) * this.ads;
    const [mx, my] = free ? input.mouse() : [0, 0], s = LOOK_SPEED * input.sens / zoom;
    const q = Math.min(this.turn, dt * Math.PI / 0.16);
    this.turn -= q;
    this.yaw -= mx * s + q;
    this.pitch = clamp(this.pitch - my * s, -1.5, 1.5);
    this.sway.x = damp(this.sway.x, clamp(mx * 0.02, -1, 1), 10, dt);
    this.sway.y = damp(this.sway.y, clamp(my * 0.02, -1, 1), 10, dt);
  }
  walk(dt, key, hit, free, input) {
    if (hit('KeyC')) this.crouch = !this.crouch;
    let f = (key('KeyW') ? 1 : 0) - (key('KeyS') ? 1 : 0), r = (key('KeyD') ? 1 : 0) - (key('KeyA') ? 1 : 0);
    const len = Math.hypot(f, r) || 1; f /= len; r /= len;
    this.aiming = free && input.button(2) && !!this.weapon && this.reload <= 0 && this.healing <= 0 && this.swap <= 0;
    if (this.stamina <= 0) this.tired = true; else if (this.stamina > 25) this.tired = false;
    const sprint = this.sprinting = key('ShiftLeft') && f > 0 && !this.aiming && !this.tired && !(free && input.button(0)) && this.healing <= 0;
    this.stamina = clamp(this.stamina + (sprint ? -17 : 22) * dt, 0, 100);
    if (sprint) this.crouch = false;

    // 頭上に物があるときは立ち上がれない
    const canStand = this.height === STAND || !this.raid.phys.overlaps(this.pos.x, this.pos.y + 0.01, this.pos.z, R, STAND - 0.02);
    if (!this.crouch && !canStand) this.crouch = true;
    this.height = this.crouch ? CROUCH : STAND;

    const speed = (this.crouch ? 2.4 : sprint ? 7 : 4.6) * (this.aiming ? 0.6 : 1) * (this.healing > 0 ? 0.5 : 1) * (1 + (this.armor?.speed ?? 0) / 100);
    const sin = Math.sin(this.yaw), cos = Math.cos(this.yaw), k = this.grounded ? 12 : 2.5;
    this.vel.x = damp(this.vel.x, (-sin * f + cos * r) * speed, k, dt);
    this.vel.z = damp(this.vel.z, (-cos * f - sin * r) * speed, k, dt);
    if (hit('Space') && this.grounded) { if (this.crouch) this.crouch = false; else this.vel.y = 5.4; }
    this.vel.y -= 14 * dt;
    const oy = this.pos.y, fallV = this.vel.y;
    const g = this.raid.phys.move(this.pos, this.vel, dt, R, this.height, this.grounded);
    if (g && !this.grounded) { sfx('step', null, 1.2); this.kick += Math.min(0.5, -fallV * 0.04); }
    const stepped = g && this.grounded ? oy - this.pos.y : 0; // 段差で視点が跳ねないように補間
    this.grounded = g;
    this.eyeY = damp(this.eyeY + stepped, this.height - 0.12, 13, dt);
    const v = Math.hypot(this.vel.x, this.vel.z), ob = this.bob;
    if (g) this.bob += v * dt * 1.55;
    if (Math.floor(ob / Math.PI) !== Math.floor(this.bob / Math.PI) && v > 1) {
      sfx('step', null, this.crouch ? 0.25 : 1);
      if (sprint) this.raid.noise(this.pos, 11);
    }
    return v;
  }
  fire(w, t, a) {
    a.mag--; this.cool = 60 / w.rpm;
    const eye = this.eye, f = this.forward(), ry = this.yaw + this.recoilYaw, right = new THREE.Vector3(Math.cos(ry), 0, -Math.sin(ry)), up = right.clone().cross(f);
    const muzzle = eye.clone().addScaledVector(f, 0.7).addScaledVector(right, 0.17 * (1 - this.ads)).addScaledVector(up, -0.13 + 0.06 * this.ads);
    const dirs = [];
    for (let i = 0; i < w.pellets; i++) {
      const ang = Math.random() * 6.283, rad = Math.sqrt(Math.random()) * this.spread;
      dirs.push(f.clone().addScaledVector(right, Math.cos(ang) * rad).addScaledVector(up, Math.sin(ang) * rad).normalize());
    }
    this.raid.playerShot(eye, dirs, w, muzzle);
    this.push += t.recoil * (this.ads > 0.5 ? 0.75 : 1);
    this.pushYaw += (Math.random() - 0.5) * t.recoil * 0.5;
    this.bloom = Math.min(0.05, this.bloom + t.recoil * 0.28);
    this.kick = Math.min(1.4, this.kick + 0.35 + t.recoil * 11);
    this.flash = 0.045; sfx('shot', w.type, 0.8);
    this.raid.fx.flash(muzzle, 24);
    this.raid.noise(this.pos, w.type === 'pistol' ? 15 : 24);
  }
  doMelee() {
    this.melee = 0.55; this.reload = 0; this.healing = 0; sfx('swing');
    const eye = this.eye, f = this.forward(), fl = Math.hypot(f.x, f.z) || 1;
    for (const e of this.raid.enemies) {
      if (e.dead) continue;
      const dx = e.pos.x - eye.x, dz = e.pos.z - eye.z, l = Math.hypot(dx, dz) || 1;
      if (l < 2.3 && (dx * f.x + dz * f.z) / (l * fl) > 0.6 && this.raid.phys.los(eye, e.eye)) {
        this.raid.damageEnemy(e, e.state === 'combat' ? 35 : 120, { at: e.eye }); // 気付かれていなければ大ダメージ
        e.vel.x += dx / l * 6; e.vel.z += dz / l * 6;
        break;
      }
    }
  }
  hurt(n, pierce = false) {
    const a = this.armor;
    if (!pierce && a && this.ap > 0) { const abs = Math.min(this.ap, n * 0.7); this.apLeft.set(a.id, this.ap - abs); n -= abs; }
    this.hp -= n;
    if (!pierce) this.shake = Math.min(1, this.shake + 0.25 + n * 0.015);
    if (this.hp <= 0) { this.hp = 0; this.dead = true; this.scoped = false; }
  }

  // カメラと手元の武器の位置を決める
  pose(dt, camera) {
    const view = this.raid.view;
    const v = Math.hypot(this.vel.x, this.vel.z), b = Math.min(1, v / 5) * (this.grounded ? 1 : 0) * (1 - this.ads * 0.85);
    const t = performance.now() / 1000, sh = this.shake * this.shake * 0.02;
    camera.position.set(this.pos.x, this.pos.y + this.eyeY + Math.sin(this.bob * 2) * 0.012 * b, this.pos.z);
    camera.rotation.set(Math.min(1.55, this.pitch + this.recoil), this.yaw + this.recoilYaw, // 被弾の揺れは傾きだけにして、照準を動かさない
      this.dead ? Math.min(0.9, this.deadT * 2) : Math.sin(t * 31) * sh, 'YXZ');
    const zoom = 1 + ((WEAPON_TYPES[this.weapon?.type]?.zoom ?? 1) - 1) * this.ads;
    camera.fov = damp(camera.fov, 2 * Math.atan(Math.tan(37.5 * Math.PI / 180) / zoom) * 180 / Math.PI + this.run * 2, 18, dt);
    camera.updateProjectionMatrix();
    this.scoped = !this.dead && this.weapon?.type === 'sniper' && this.ads > 0.85;
    this.holder.visible = !this.dead && !this.scoped;
    this.flash = Math.max(0, this.flash - dt);
    view.flash.visible = this.flash > 0 && this.holder.visible && !!this.model;
    if (!this.model) return;

    const a = this.ads, rl = this.reload > 0 ? Math.sin((1 - this.reload / this.weapon.reload) * Math.PI) : 0;
    const down = Math.max(0, this.swap / 0.35) * 0.35 + (this.healing > 0 ? 0.3 : 0), ml = Math.max(0, this.melee - 0.2) / 0.35;
    const run = this.run = damp(this.run, this.sprinting ? 1 : 0, 10, dt);
    this.holder.position.set(
      0.2 * (1 - a) + Math.cos(this.bob) * 0.012 * b - this.sway.x * 0.025 * (1 - a),
      -0.19 * (1 - a) - this.model.userData.sight * a - Math.abs(Math.sin(this.bob)) * 0.014 * b - down - rl * 0.08 + this.sway.y * 0.02 * (1 - a),
      -0.52 + 0.04 * a + this.kick * 0.055 - ml * 0.3);
    this.holder.rotation.set(this.kick * 0.05 * (1 - a * 0.7) - rl * 0.35 - down - run * 0.25, this.sway.x * 0.05 + run * 0.55 + ml * 0.9, rl * 0.45 + run * 0.1);
    if (view.flash.visible) {
      this.holder.updateMatrixWorld(true);
      view.flash.position.copy(this.model.localToWorld(this.model.userData.muzzle.clone()));
      view.flash.material.rotation = Math.random() * 6;
      view.flash.scale.setScalar(0.2 + Math.random() * 0.16);
    }
  }
  dispose() { this.raid.view.scene.remove(this.holder); this.raid.view.flash.visible = false; }
}
