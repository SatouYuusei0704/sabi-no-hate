// 敵のAI。待機(巡回) → 発見 → 戦闘 → 見失って捜索 → 待機
import * as THREE from 'three';
import { DANGER } from './items.js';
import { rayBox } from './world.js';
import { enemyModel } from './view.js';

export const ENEMY = {
  raider: { name: '略奪者', hp: 75, dmg: 8, speed: 3.3, walk: 1.4, head: [1.64, 0, 0.2], scale: 1 },
  elite: { name: '賞金首', hp: 170, dmg: 8, speed: 3.7, walk: 1.4, head: [1.64, 0, 0.2], scale: 1.1 },
  mutant: { name: 'ミュータント', hp: 60, dmg: 16, speed: 5.6, walk: 1.2, head: [1.28, 0.5, 0.24], scale: 1 },
  boss: { name: '鉄屑の王', hp: 850, dmg: 9, speed: 2.6, walk: 1.0, head: [1.64, 0, 0.2], scale: 1.5 },
};
const R = 0.4;
const rnd = (a, b) => a + Math.random() * (b - a);

export class Enemy {
  constructor(raid, type, x, z) {
    const D = DANGER[raid.danger];
    this.raid = raid; this.type = type; this.d = ENEMY[type];
    this.pos = new THREE.Vector3(x, 0, z); this.vel = { x: 0, y: 0, z: 0 };
    this.home = { x, z }; this.yaw = Math.random() * 6.28;
    this.hp = this.maxHp = this.d.hp * D.hp; this.dmg = this.d.dmg * D.dmg;
    this.state = 'idle'; this.aware = 0; this.sees = false; this.lastSeen = null;
    this.think = Math.random() * 0.2; this.wait = rnd(0, 3); this.path = null; this.repath = 0; this.goal = null;
    this.cool = 1; this.burst = 0; this.react = 0; this.windup = 0; this.charge = 0; this.chargeCool = 4; this.search = 0;
    this.burn = 0; this.burnDps = 0; this.burnTick = 0; this.phase = Math.random() * 6; this.hurtT = 0; this.stuck = 0; this.dead = false; this.deadT = 0;
    this.model = enemyModel(type === 'elite' ? 'raider' : type, type === 'elite');
    this.model.scale.setScalar(this.d.scale);
    raid.group.add(this.model);
  }
  get eye() { return new THREE.Vector3(this.pos.x, this.pos.y + 1.55 * this.d.scale, this.pos.z); }
  headPos() {
    const [y, f] = this.d.head, s = this.d.scale;
    return { x: this.pos.x + Math.sin(this.yaw) * f * s, y: this.pos.y + y * s, z: this.pos.z + Math.cos(this.yaw) * f * s };
  }
  // 弾が当たる距離と部位
  rayHit(o, d, max) {
    const s = this.d.scale, h = this.headPos(), r = this.d.head[2] * s;
    const ox = h.x - o.x, oy = h.y - o.y, oz = h.z - o.z, b = ox * d.x + oy * d.y + oz * d.z, c = ox * ox + oy * oy + oz * oz - b * b;
    let best = null;
    if (b > 0 && c < r * r) { const t = b - Math.sqrt(r * r - c); if (t < max) best = { t, head: true }; }
    const w = 0.33 * s, t = rayBox(o, d, { x0: this.pos.x - w, x1: this.pos.x + w, y0: this.pos.y, y1: this.pos.y + (this.type === 'mutant' ? 1.3 : 1.46) * s, z0: this.pos.z - w, z1: this.pos.z + w }, best ? best.t : max);
    if (t >= 0 && (!best || t < best.t - 0.15)) best = { t, head: false };
    return best;
  }
  alert(pos, spread = true) {
    if (this.dead) return;
    this.lastSeen = { x: pos.x, z: pos.z }; this.search = 7; this.aware = 1;
    if (this.state === 'combat') return;
    this.state = 'combat'; this.react = rnd(0.35, 0.7); this.path = null; this.goal = null;
    this.raid.sound(this.type === 'mutant' || this.type === 'boss' ? 'growl' : 'alert', this.pos, null, 0.8);
    if (spread) for (const e of this.raid.enemies) if (e !== this && e.state !== 'combat' && e.pos.distanceTo(this.pos) < 11) e.alert(pos, false);
  }
  hurt(amount, o = {}) {
    if (this.dead) return;
    this.hp -= amount; this.hurtT = 0.12;
    if (this.hp <= 0) return this.die(o);
    if (!o.dot) this.alert(this.raid.player.pos);
  }
  die(o) {
    this.dead = true; this.fall = o.head ? -1 : 1;
    this.raid.onKill(this);
  }

  look() {
    const p = this.raid.player, dx = p.pos.x - this.pos.x, dz = p.pos.z - this.pos.z, dist = Math.hypot(dx, dz);
    const combat = this.state === 'combat';
    const range = (combat ? 46 : p.crouch ? 17 : 30) * (this.raid.storm ? 0.6 : 1);
    const front = (dx * Math.sin(this.yaw) + dz * Math.cos(this.yaw)) / (dist || 1);
    this.dist = dist;
    const inView = dist < range && (combat || front > 0.3 || dist < (p.crouch ? 1.8 : 4.5));
    this.sees = !p.dead && inView && this.raid.phys.los(this.eye, p.eye);
    if (this.sees) {
      if (combat) { this.lastSeen = { x: p.pos.x, z: p.pos.z }; this.search = 7; } else { this.aware += 0.18 * (0.6 + 5 * (1 - dist / range)); if (this.aware >= 1) this.alert(p.pos); }
    } else if (!combat) this.aware = Math.max(0, this.aware - 0.05);
  }
  // 目標地点へ。到着したら true
  go(to, speed, dt) {
    const d = Math.hypot(to.x - this.pos.x, to.z - this.pos.z);
    if (d < 0.5) { this.want = null; return true; }
    this.repath -= dt;
    if (this.repath <= 0) {
      this.repath = rnd(0.5, 0.9);
      this.path = this.raid.nav.straight(this.pos, to) ? [to] : this.raid.nav.path(this.pos, to);
      // 先頭は自分のいるマス。戻って足踏みしないように飛ばす
      if (this.path?.length > 1) this.path.shift();
    }
    if (!this.path?.length) { this.want = null; return this.path !== null && this.repath > 0; }
    const n = this.path[0], nd = Math.hypot(n.x - this.pos.x, n.z - this.pos.z);
    if (nd < 0.35) { this.path.shift(); return this.path.length === 0; }
    this.want = { x: (n.x - this.pos.x) / nd * speed, z: (n.z - this.pos.z) / nd * speed };
    return false;
  }
  randomNear(c, r) {
    for (let i = 0; i < 12; i++) {
      const a = Math.random() * 6.28, d = rnd(r * 0.3, r), q = { x: c.x + Math.cos(a) * d, z: c.z + Math.sin(a) * d };
      if (this.raid.nav.free(q.x, q.z)) return q;
    }
    return null;
  }
  face(x, z, dt, rate = 7) {
    const want = Math.atan2(x - this.pos.x, z - this.pos.z);
    const d = Math.atan2(Math.sin(want - this.yaw), Math.cos(want - this.yaw));
    this.yaw += d * Math.min(1, rate * dt);
    return Math.abs(d);
  }

  update(dt) {
    const p = this.raid.player;
    if (this.dead) {
      this.deadT += dt;
      const k = Math.min(1, this.deadT * 2.6);
      this.model.rotation.set(-this.fall * k * k * 1.5 * (this.type === 'mutant' ? -1 : 1), this.yaw, 0, 'YXZ');
      this.model.position.y = this.pos.y + 0.12 * k - Math.max(0, this.deadT - 9) * 0.3;
      return this.deadT < 12;
    }
    if (this.burn > 0) {
      this.burn -= dt; this.burnTick -= dt;
      if (Math.random() < dt * 25) this.raid.fx.emit(this.pos.x + rnd(-0.2, 0.2), this.pos.y + rnd(0.4, 1.5), this.pos.z + rnd(-0.2, 0.2), { color: '#ff8a2a', speed: 0.3, vy: 1.2, life: 0.4, size: 0.25 });
      if (this.burnTick <= 0) { this.burnTick = 0.5; this.raid.damageEnemy(this, this.burnDps * 0.5, { dot: true }); if (this.dead) return true; }
    }
    this.think -= dt;
    if (this.think <= 0) { this.think = 0.18; this.look(); }
    this.want = null; this.cool -= dt; this.chargeCool -= dt; this.hurtT -= dt;

    if (this.state === 'idle') {
      if (this.wait > 0) this.wait -= dt;
      else {
        this.goal ??= this.randomNear(this.home, this.type === 'boss' ? 5 : 7);
        if (!this.goal || this.go(this.goal, this.d.walk, dt)) { this.goal = null; this.wait = rnd(1.5, 5); }
      }
      if (this.want) this.face(this.pos.x + this.want.x, this.pos.z + this.want.z, dt, 5);
    } else if (this.react > 0) {
      this.react -= dt; this.face(this.lastSeen.x, this.lastSeen.z, dt, 9);
    } else this.combat(dt, p);

    this.applyMove(dt);
    this.animate(dt);
    return true;
  }

  combat(dt, p) {
    if (!this.sees) {
      this.search -= dt;
      if (this.search <= 0 || p.dead) { this.state = 'idle'; this.aware = 0; this.goal = null; this.wait = 1; this.home = { x: this.pos.x, z: this.pos.z }; return; }
    }
    if (this.type === 'mutant') {
      if (this.windup > 0) {
        this.windup -= dt; this.face(p.pos.x, p.pos.z, dt, 8);
        if (this.windup <= 0) { this.cool = 0.75; this.raid.sound('swing', this.pos); if (this.dist2(p) < 2.3 && Math.abs(p.pos.y - this.pos.y) < 1.8 && this.sees) this.raid.hurtPlayer(this.dmg, this.pos); }
        return;
      }
      if (this.sees && this.dist2(p) < 1.75) { this.face(p.pos.x, p.pos.z, dt, 10); if (this.cool <= 0) this.windup = 0.34; return; }
      this.chase(dt);
      return;
    }
    if (this.type === 'boss' && this.bossMoves(dt, p)) return;

    if (!this.sees) { this.burst = 0; this.chase(dt); return; }
    const off = this.face(p.pos.x, p.pos.z, dt, 8);
    // 距離を保ちつつ左右に動く
    const near = this.type === 'boss' ? 5 : 7, far = this.type === 'boss' ? 12 : 22;
    this.strafe = (this.strafe ?? 0) - dt;
    if (this.strafe <= 0 || !this.goal) {
      this.strafe = rnd(1.2, 2.8);
      const dx = (p.pos.x - this.pos.x) / this.dist, dz = (p.pos.z - this.pos.z) / this.dist, side = Math.random() < 0.5 ? -1 : 1;
      const fwd = this.dist > far ? 5 : this.dist < near ? -4 : rnd(-1, 1.5), s = rnd(1.5, 4) * side;
      const g = { x: this.pos.x + dx * fwd - dz * s, z: this.pos.z + dz * fwd + dx * s };
      this.goal = this.raid.nav.free(g.x, g.z) ? g : this.randomNear(this.pos, 4); this.repath = 0;
    }
    if (this.goal && this.go(this.goal, this.d.speed * (this.burst ? 0.45 : 0.8), dt)) this.goal = { x: this.pos.x, z: this.pos.z };
    if (this.cool <= 0 && off < 0.3) {
      if (!this.burst) this.burst = this.type === 'boss' ? 1 : this.type === 'elite' ? 6 : 3;
      this.shoot(p);
      this.burst--;
      this.cool = this.burst ? (this.type === 'elite' ? 0.09 : 0.14) : this.type === 'boss' ? 1.7 : rnd(0.9, 1.9);
    }
  }
  dist2(p) { return Math.hypot(p.pos.x - this.pos.x, p.pos.z - this.pos.z); }
  chase(dt) {
    const arrived = this.go(this.sees ? this.raid.player.pos : this.lastSeen, this.d.speed, dt);
    if (arrived && !this.sees) { const q = this.randomNear(this.pos, 6); if (q) this.lastSeen = q; }
    if (this.want) this.face(this.pos.x + this.want.x, this.pos.z + this.want.z, dt, 9);
  }
  bossMoves(dt, p) {
    if (this.charge > 0) { // 突進
      this.charge -= dt;
      if (this.charge > 1.1) { this.face(p.pos.x, p.pos.z, dt, 6); if (Math.random() < dt * 40) this.raid.fx.emit(this.pos.x, 0.2, this.pos.z, { color: '#ff6a2a', speed: 1.5, life: 0.5, size: 0.35 }); return true; }
      this.want = { x: Math.sin(this.yaw) * 10.5, z: Math.cos(this.yaw) * 10.5 };
      if (this.dist2(p) < 1.7 && p.pos.y < 1.8) { this.raid.hurtPlayer(this.dmg * 3.6, this.pos); p.vel.x += this.want.x * 0.9; p.vel.z += this.want.z * 0.9; p.vel.y = 3.5; this.charge = 0; }
      return true;
    }
    if (this.sees && this.chargeCool <= 0 && this.dist > 3 && this.dist < 15) { this.chargeCool = rnd(6, 9); this.charge = 2.0; this.raid.sound('growl', this.pos, null, 1.4); return true; }
    return false;
  }
  shoot(p) {
    const s = this.d.scale, from = { x: this.pos.x + Math.sin(this.yaw) * 0.9 * s - Math.cos(this.yaw) * 0.2 * s, y: this.pos.y + 1.33 * s, z: this.pos.z + Math.cos(this.yaw) * 0.9 * s + Math.sin(this.yaw) * 0.2 * s };
    // 壁越しに銃口だけ突き抜けた場合は体の中心から撃つ
    if (!this.raid.phys.los(this.eye, from)) { from.x = this.pos.x; from.z = this.pos.z; }
    const n = this.type === 'boss' ? 7 : 1;
    const moving = Math.hypot(p.vel.x, p.vel.z) / 7;
    for (let i = 0; i < n; i++) {
      const sp = (this.type === 'boss' ? 0.1 : 0.04) + moving * 0.03;
      const d = new THREE.Vector3(p.pos.x - from.x, p.pos.y + p.height * 0.62 - from.y, p.pos.z - from.z).normalize();
      d.x += rnd(-sp, sp); d.y += rnd(-sp, sp) * 0.6; d.z += rnd(-sp, sp); d.normalize();
      this.raid.enemyShot(from, d, this.dmg, this.type === 'boss' ? 26 : 44);
    }
    this.raid.sound('shot', this.pos, this.type === 'boss' ? 'shotgun' : this.type === 'elite' ? 'smg' : 'rifle', 0.7);
    this.raid.fx.burst(from, 3, { color: '#ffc46b', speed: 0.8, life: 0.07, size: 0.3 });
  }
  applyMove(dt) {
    const w = this.want ?? { x: 0, z: 0 }, k = Math.min(1, dt * 9);
    this.vel.x += (w.x - this.vel.x) * k; this.vel.z += (w.z - this.vel.z) * k; this.vel.y -= 14 * dt;
    for (const e of this.raid.enemies) if (e !== this && !e.dead) {
      const dx = this.pos.x - e.pos.x, dz = this.pos.z - e.pos.z, d = Math.hypot(dx, dz);
      if (d < 0.9 && d > 0.001) { this.vel.x += dx / d * 9 * dt; this.vel.z += dz / d * 9 * dt; }
    }
    const ox = this.pos.x, oz = this.pos.z;
    this.raid.phys.move(this.pos, this.vel, dt, R, 1.7, true);
    const moved = Math.hypot(this.pos.x - ox, this.pos.z - oz) / dt;
    if (this.want && moved < 0.3) { this.stuck += dt; if (this.stuck > 0.7) { this.stuck = 0; this.goal = null; this.repath = 0; const q = this.randomNear(this.pos, 2); if (q) { this.path = [q]; this.repath = 0.6; } if (this.charge > 0) this.charge = 0; } } else this.stuck = 0;
    this.moved = moved;
  }
  animate(dt) {
    const u = this.model.userData, v = Math.min(1.1, this.moved / 4);
    this.phase += dt * (3 + this.moved * 2.1);
    const s = Math.sin(this.phase) * v;
    this.model.position.copy(this.pos); this.model.rotation.set(0, this.yaw, 0);
    u.legL.rotation.x = s * 0.9; u.legR.rotation.x = -s * 0.9;
    u.body.position.y = Math.abs(Math.cos(this.phase)) * 0.05 * v; u.body.rotation.x = this.hurtT > 0 ? -0.14 : this.charge > 0 ? (this.charge > 1.1 ? -0.2 : 0.35) : 0;
    u.head.rotation.x = Math.sin(this.phase * 0.3) * 0.06;
    if (this.type === 'mutant') {
      const a = this.windup > 0 ? -2.4 * (1 - this.windup / 0.34) : this.cool > 0.45 ? 0.6 : -0.3;
      u.armL.rotation.x += ((-s * 0.8 + a) - u.armL.rotation.x) * Math.min(1, dt * 18); u.armR.rotation.x += ((s * 0.8 + a) - u.armR.rotation.x) * Math.min(1, dt * 18);
    } else {
      const ready = this.state === 'combat' ? 0 : 0.45;
      this.low = (this.low ?? ready) + (ready - (this.low ?? ready)) * Math.min(1, dt * 8);
      u.gun.rotation.x = this.low; u.gun.position.y = 1.3 - this.low * 0.3; u.armR.rotation.x = -1.3 + this.low; u.armL.rotation.x = -1.35 + this.low;
    }
  }
}
