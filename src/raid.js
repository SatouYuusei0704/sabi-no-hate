// 出撃1回分の進行: 敵・戦利品・脱出・制限時間
import * as THREE from 'three';
import { BAG_SIZE, RARITIES, WEAPON_TYPES, affixValue, rollLoot } from './items.js';
import { equip } from './profile.js';
import { Physics, NavGrid, rayBox } from './world.js';
import { crateModel, crateSize, itemModel } from './view.js';
import { Enemy } from './enemy.js';
import { Player } from './player.js';
import { sfx, setWind } from './audio.js';

export const RAID_TIME = 480; // 秒。過ぎると砂嵐
export const EXTRACT_TIME = 10;
const EXIT_RADIUS = 3.6, FOG_DENSITY = 0.011, CRATES_PER_RAID = 15;
const CRATE_NAME = { supply: '物資箱', weapon: '武器ケース', med: '医療箱', vault: '要塞の金庫' };
const OPEN_TIME = { supply: 0.7, weapon: 1.1, med: 0.7, vault: 3 };
const dist = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const rnd = (a, b) => a + Math.random() * (b - a);
const shuffle = (src) => {
  const a = [...src];
  for (let i = a.length - 1; i > 0; i--) { const j = (Math.random() * (i + 1)) | 0; [a[i], a[j]] = [a[j], a[i]]; }
  return a;
};

const beamTex = (() => {
  const c = document.createElement('canvas'); c.width = 4; c.height = 64;
  const g = c.getContext('2d'), l = g.createLinearGradient(0, 0, 0, 64);
  l.addColorStop(0, '#000'); l.addColorStop(1, '#fff');
  g.fillStyle = l; g.fillRect(0, 0, 4, 64);
  return new THREE.CanvasTexture(c);
})();
const beamGeo = new THREE.CylinderGeometry(0.012, 0.022, 1, 8, 1, true).translate(0, 0.5, 0);
const shotGeo = new THREE.BoxGeometry(0.035, 0.035, 0.9), shotMat = new THREE.MeshBasicMaterial({ color: '#ff9c52' });
const ammoGeo = new THREE.BoxGeometry(0.26, 0.17, 0.17), ammoMat = new THREE.MeshStandardMaterial({ color: '#6b7040', emissive: '#4a4a10' });
const glow = (color, opacity) => new THREE.MeshBasicMaterial({ color, map: beamTex, transparent: true, opacity, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, fog: false });

export class Raid {
  constructor({ scene, view, layout, fx, hud }, danger, loadout, onEnd) {
    Object.assign(this, { scene, view, layout, fx, hud, danger, loadout, onEnd });
    this.group = new THREE.Group(); scene.add(this.group);
    this.time = 0; this.left = RAID_TIME; this.kills = 0;
    this.enemies = []; this.drops = []; this.shots = []; this.crates = [];
    this.bagOpen = false; this.ended = false; this.storm = false; this.stormTick = 0;
    this.hold = 0; this.target = null; this.atExit = null; this.reinforce = 70; this.lastHit = null; this.lastHitT = 0;
    this.startIds = new Set(this.carried().map((x) => x.id));
    this.walls = new Physics(layout.solids); // 箱を含まない判定
    fx.clear(); scene.fog.density = FOG_DENSITY;

    const solids = [...layout.solids];
    const vaults = layout.lootSpots.filter((s) => s.type === 'vault');
    const others = shuffle(layout.lootSpots.filter((s) => s.type !== 'vault')).slice(0, CRATES_PER_RAID);
    for (const s of [...vaults, ...others]) {
      const model = crateModel(s.type), [w, h, d] = crateSize(s.type), r = Math.max(w, d) * 0.4;
      model.position.set(s.x, 0.06, s.z); model.rotation.y = this.openSide(s);
      this.group.add(model);
      solids.push({ x0: s.x - r, x1: s.x + r, y0: 0, y1: h, z0: s.z - r, z1: s.z + r });
      this.crates.push({ ...s, name: CRATE_NAME[s.type], model, opened: false, lid: 0, h });
    }
    this.phys = new Physics(solids); this.nav = new NavGrid(solids);

    const spawn = layout.spawns[(Math.random() * layout.spawns.length) | 0];
    this.player = new Player(this, spawn);

    // 出撃地点から遠い2か所が脱出地点になる
    this.exits = [...layout.exits].sort((a, b) => dist(b, spawn) - dist(a, spawn)).slice(0, 2).map((e) => ({ ...e, progress: 0, called: false }));
    for (const e of this.exits) {
      e.ring = new THREE.Mesh(new THREE.CylinderGeometry(EXIT_RADIUS, EXIT_RADIUS, 1.1, 40, 1, true).translate(0, 0.55, 0), glow('#6dff9a', 0.5));
      const beam = new THREE.Mesh(new THREE.CylinderGeometry(0.25, 0.25, 26, 8, 1, true).translate(0, 13, 0), glow('#6dff9a', 0.35));
      e.ring.position.set(e.x, 0.02, e.z); beam.position.copy(e.ring.position);
      this.group.add(e.ring, beam);
    }

    const spots = shuffle(layout.enemySpots.filter((p) => dist(p, spawn) > 17)).slice(0, 5 + danger * 2);
    spots.forEach((p, i) => this.spawn(i === 0 ? 'elite' : i % 5 < 3 ? 'raider' : 'mutant', p));
    for (const g of layout.guardSpots) this.spawn('raider', g);
    this.boss = this.spawn('boss', layout.bossSpot);
    setWind(0.16);
    this.note(`脱出地点: ${this.exits.map((e) => e.name).join(' / ')}`, 6);
  }
  carried() { return [...Object.values(this.loadout.equip), ...this.loadout.bag].filter(Boolean); }
  // 箱の正面を、壁のない開けた側に向ける
  openSide(s) {
    let best = 0, bt = -1;
    for (let i = 0; i < 4; i++) {
      const a = i * Math.PI / 2, { t } = this.walls.ray({ x: s.x, y: 0.4, z: s.z }, { x: Math.sin(a), y: 0, z: Math.cos(a) }, 4);
      if (t > bt + 0.1) { bt = t; best = a; }
    }
    return best;
  }
  spawn(type, p) { const e = new Enemy(this, type, p.x, p.z); this.enemies.push(e); return e; }
  note(text, sec) { this.hud.note(text, sec); }
  sound(name, pos, arg, gain = 1) {
    const p = this.player, dx = pos.x - p.pos.x, dz = pos.z - p.pos.z, d = Math.hypot(dx, dz);
    sfx(name, arg, gain / (1 + (d / 9) ** 1.6), d > 0.5 ? (dx * Math.cos(p.yaw) - dz * Math.sin(p.yaw)) / d * 0.75 : 0);
  }
  // 音を聞いた敵が、音のした方へ向かう
  noise(pos, radius) {
    for (const e of this.enemies) {
      if (e.dead || e.state === 'combat') continue;
      const d = dist(e.pos, pos), j = d * 0.1;
      if (d < radius) e.alert({ x: pos.x + rnd(-j, j), z: pos.z + rnd(-j, j) }, false);
    }
  }

  // ---------- 射撃 ----------
  trace(o, d, max) {
    const w = this.phys.ray(o, d, max);
    let hit = { t: w.t, axis: w.axis, enemy: null, head: false };
    for (const e of this.enemies) {
      const h = e.dead ? null : e.rayHit(o, d, hit.t);
      if (h) hit = { ...h, enemy: e, axis: -1 };
    }
    return hit;
  }
  playerShot(o, dirs, w, muzzle) {
    const range = WEAPON_TYPES[w.type].range, hits = new Map();
    let blast = null, healed = 0;
    for (const d of dirs) {
      const h = this.trace(o, d, 160), p = o.clone().addScaledVector(d, h.t);
      if (h.t > 1.5) this.fx.tracer(muzzle, p, w.rarity === 4 ? '#ffac33' : '#ffd98a');
      if (h.enemy) {
        const fall = h.t <= range ? 1 : Math.max(0.35, 1 - (h.t - range) / (range * 1.2));
        const s = hits.get(h.enemy) ?? { dmg: 0, head: false, at: p };
        s.dmg += w.dmg * fall * (h.head ? w.crit : 1); s.head ||= h.head;
        hits.set(h.enemy, s);
        this.fx.burst(p, 4, { color: h.enemy.type === 'mutant' ? '#7c8a2a' : '#8f2219', speed: 1.6, life: 0.35, size: 0.12, g: 7 });
      } else if (h.axis >= 0) {
        this.fx.decal(p, h.axis, d);
        this.fx.burst(p, 4, { color: '#cfae84', speed: 1, life: 0.45, size: 0.15, grow: 0.8, alpha: 0.6 });
        this.fx.burst(p, 2, { color: '#ffd27a', speed: 3, life: 0.2, size: 0.05, g: 8 });
      }
      if (h.enemy || h.axis >= 0) blast ??= p;
    }
    // 散弾は敵ごとに合計して1回のダメージにする
    const burn = affixValue(w, 'burn');
    for (const [e, s] of hits) {
      healed += Math.min(s.dmg, e.hp);
      if (burn) { e.burnDps = Math.max(e.burn > 0 ? e.burnDps : 0, s.dmg * burn / 100); e.burn = 3; }
      this.damageEnemy(e, s.dmg, { head: s.head, at: s.at, weapon: w });
      if (w.special === 'chain') {
        const near = this.enemies.filter((x) => x !== e && !x.dead && dist(x.pos, e.pos) < 8).sort((a, b) => dist(a.pos, e.pos) - dist(b.pos, e.pos)).slice(0, 2);
        for (const x of near) { this.fx.tracer(s.at, x.eye, '#7fd4ff', 0.04, 0.18); this.damageEnemy(x, s.dmg * 0.5, { weapon: w }); }
      }
    }
    if (w.special === 'explode' && blast) {
      this.fx.explosion(blast); this.sound('boom', blast, null, 0.6);
      for (const e of this.enemies) if (!e.dead && e.eye.distanceTo(blast) < 3.4) this.damageEnemy(e, w.dmg * w.pellets * 0.5, { weapon: w });
    }
    if (w.special === 'leech') this.heal(healed * 0.08);
  }
  heal(n) { const p = this.player; if (!p.dead) p.hp = Math.min(p.maxHp, p.hp + n); }
  damageEnemy(e, n, o = {}) {
    if (e.dead) return;
    if (o.weapon) e.lastWeapon = o.weapon;
    this.hud.damage(o.at ?? e.eye, n, o.head, o.dot);
    this.lastHit = e; this.lastHitT = 3;
    e.hurt(n, o);
    if (!o.dot) { this.hud.marker(o.head, e.dead); sfx(o.head ? 'crit' : 'hit'); }
  }
  onKill(e) {
    this.kills++; sfx('kill');
    this.hud.feed(`${e.d.name}を撃破`, e.type === 'boss' || e.type === 'elite' ? '#ffac33' : undefined);
    if (e.lastWeapon) this.heal(affixValue(e.lastWeapon, 'killheal'));
    for (const it of rollLoot(e.type, this.danger)) this.drop(it, e.pos);
    if (Math.random() < (e.type === 'mutant' ? 0.4 : 0.85)) this.drop(null, e.pos);
    if (e.type === 'boss') { this.drop(null, e.pos); this.note('鉄屑の王を倒した! 戦利品を持って脱出しろ', 5); }
  }
  enemyShot(from, d, dmg, speed) {
    const m = new THREE.Mesh(shotGeo, shotMat), p = new THREE.Vector3(from.x, from.y, from.z);
    m.position.copy(p); m.lookAt(p.x + d.x, p.y + d.y, p.z + d.z);
    this.group.add(m);
    this.shots.push({ p, d, dmg, speed, m, life: 2.2, from: { x: from.x, z: from.z } });
  }
  hurtPlayer(n, from) { // from がなければ砂嵐などの環境ダメージ(装甲を無視)
    const p = this.player;
    if (p.dead || this.ended) return;
    p.hurt(n, !from);
    if (from) { sfx('hurt', null, 0.8); this.hud.hurtFrom(from); }
    this.hud.hurtFlash(n);
    if (p.dead) { sfx('lose'); this.hud.onDeath(); }
  }

  // ---------- 戦利品 ----------
  drop(item, src, radius) { // item が null なら弾薬
    const o = { x: src.x, y: (src.y ?? 0) + 0.6, z: src.z };
    let to = null;
    for (let i = 0; i < 16 && !to; i++) {
      const a = Math.random() * 6.283, r = radius ?? rnd(0.7, 1.8), q = { x: o.x + Math.cos(a) * r, y: o.y, z: o.z + Math.sin(a) * r };
      if (this.nav.free(q.x, q.z) && this.walls.los(o, q)) to = q;
    }
    to ??= o;
    const g = new THREE.Group(), m = item ? itemModel(item) : new THREE.Mesh(ammoGeo, ammoMat);
    g.add(m);
    if (item) {
      const r = item.rarity, b = new THREE.Mesh(beamGeo, glow(RARITIES[r].color, 0.45 + r * 0.08));
      b.scale.set(1 + r * 0.25, 0.9 + r * 0.75, 1 + r * 0.25); b.position.y = -0.3;
      g.add(b); this.sound('drop', src, r, 1.3);
    }
    this.group.add(g);
    const floor = 1.4 - this.phys.ray({ x: to.x, y: 1.4, z: to.z }, { x: 0, y: -1, z: 0 }, 1.4).t;
    this.drops.push({ item, g, m, from: o, to: { x: to.x, y: floor + 0.35, z: to.z }, t: 0, pos: new THREE.Vector3(o.x, o.y, o.z) });
  }
  removeDrop(d) {
    this.group.remove(d.g); this.drops.splice(this.drops.indexOf(d), 1);
    if (this.target?.ref === d) this.target = null;
  }
  pick(d) {
    if (this.loadout.bag.length >= BAG_SIZE) { this.note('バッグが一杯  [Tab] で整理しよう'); sfx('empty'); return; }
    this.loadout.bag.push(d.item); this.removeDrop(d); sfx('pickup');
    this.hud.feed(`${d.item.name} を拾った`, RARITIES[d.item.rarity].color);
  }
  wear(d) { // 拾ってそのまま装備。今の装備は足元に落とす
    const it = d.item, E = this.loadout.equip;
    const slot = it.kind === 'armor' ? 'armor' : !E.w1 ? 'w1' : !E.w2 ? 'w2' : this.player.slot;
    const old = E[slot];
    E[slot] = it; this.removeDrop(d);
    if (old) this.drop(old, this.player.pos, 0.9);
    if (it.kind === 'weapon') this.player.slot = slot;
    this.player.refresh(); sfx('pickup');
  }
  bagAction(act, id) { // 持ち物画面からの操作
    const L = this.loadout;
    if (act === 'equip') {
      const weapon = L.bag.find((x) => x.id === id)?.kind === 'weapon';
      equip(L, id, weapon && L.equip.w1 && L.equip.w2 ? this.player.slot : undefined);
    } else if (act === 'use') this.player.useMed();
    else if (act === 'drop') {
      const i = L.bag.findIndex((x) => x.id === id), s = Object.keys(L.equip).find((k) => L.equip[k]?.id === id);
      const it = i >= 0 ? L.bag.splice(i, 1)[0] : s ? L.equip[s] : null;
      if (s) L.equip[s] = null;
      if (it) this.drop(it, this.player.pos, 1);
    }
    this.player.refresh();
  }
  findTarget() {
    const eye = this.player.eye, f = this.player.forward();
    let best = null, score = 0.84;
    const test = (type, ref, at, range) => {
      const dx = at.x - eye.x, dy = at.y - eye.y, dz = at.z - eye.z, l = Math.hypot(dx, dy, dz);
      if (Math.hypot(dx, dz) > range || l < 0.01) return;
      const s = (dx * f.x + dy * f.y + dz * f.z) / l;
      if (s > score && this.walls.los(eye, at)) { score = s; best = { type, ref }; }
    };
    for (const d of this.drops) if (d.item && d.t >= 1) test('drop', d, d.to, 2.9);
    for (const c of this.crates) if (!c.opened) test('crate', c, { x: c.x, y: c.h * 0.6 + 0.1, z: c.z }, 2.3);
    if (best?.ref !== this.target?.ref) this.hold = 0;
    this.target = best;
  }
  interact(dt, input) {
    if (this.bagOpen) { this.target = null; return; }
    this.findTarget();
    const t = this.target;
    if (!t) return;
    if (t.type === 'drop') {
      if (input.hit('KeyE')) this.pick(t.ref);
      else if (input.hit('KeyF') && ['weapon', 'armor'].includes(t.ref.item.kind)) this.wear(t.ref);
      return;
    }
    if (!input.down('KeyE')) { this.hold = 0; return; }
    this.hold += dt / OPEN_TIME[t.ref.type];
    if (this.hold >= 1) this.openCrate(t.ref);
  }
  openCrate(c) {
    c.opened = true; this.hold = 0; this.target = null; this.sound('open', c);
    const src = { x: c.x, y: c.h, z: c.z };
    for (const it of rollLoot(c.type, this.danger)) this.drop(it, src, rnd(1.1, 1.6));
    if (Math.random() < 0.65) this.drop(null, src, 1.2);
  }

  // ---------- 毎フレーム ----------
  update(dt, input) {
    if (this.ended) return;
    this.time += dt; this.lastHitT -= dt;
    const p = this.player;
    p.update(dt, input);
    if (!p.dead) this.interact(dt, input);
    else if (p.deadT > 2.6) return this.end(false);
    for (const e of [...this.enemies]) if (!e.update(dt)) { this.group.remove(e.model); this.enemies.splice(this.enemies.indexOf(e), 1); }
    this.updateShots(dt); this.updateDrops(dt); this.updateExits(dt);
    if (this.ended) return;
    for (const c of this.crates) if (c.opened && c.lid < 1) { c.lid = Math.min(1, c.lid + dt * 3); c.model.userData.lid.rotation.x = -1.9 * c.lid * (2 - c.lid); }
    this.updateWeather(dt, p); this.updateReinforce(dt, p);
  }
  updateWeather(dt, p) {
    this.left = Math.max(0, RAID_TIME - this.time);
    if (!this.storm && this.left <= 0) { this.storm = true; setWind(0.7); sfx('siren'); this.note('砂嵐が来た! すぐに脱出しろ', 6); }
    if (this.storm) {
      this.scene.fog.density = Math.min(0.05, this.scene.fog.density + dt * 0.006);
      if ((this.stormTick += dt) > 1) { this.stormTick = 0; this.hurtPlayer(3); }
    }
    if (Math.random() < dt * (this.storm ? 90 : 9)) {
      const a = Math.random() * 6.28, r = rnd(3, 17), s = this.storm;
      this.fx.emit(p.pos.x + Math.cos(a) * r, rnd(0.2, 3.2), p.pos.z + Math.sin(a) * r, { color: '#e3b887', speed: 0.3, vx: s ? 9 : 1.4, vz: s ? 4 : 0.6, life: 2.5, size: s ? 0.9 : 0.05, alpha: s ? 0.16 : 0.5 });
    }
  }
  updateReinforce(dt, p) { // 時間とともに、見えない場所から敵が追加で来る
    if ((this.reinforce -= dt) > 0) return;
    this.reinforce = this.storm ? 20 : 55;
    if (this.enemies.filter((e) => !e.dead).length >= 15) return;
    const spots = shuffle(this.layout.enemySpots).filter((s) => dist(s, p.pos) > 24 && !this.phys.los({ x: s.x, y: 1.5, z: s.z }, p.eye));
    for (const s of spots.slice(0, Math.random() < 0.5 ? 1 : 2)) this.spawn(Math.random() < 0.65 ? 'mutant' : 'raider', s).alert({ x: p.pos.x + rnd(-10, 10), z: p.pos.z + rnd(-10, 10) }, false);
  }
  updateShots(dt) {
    const p = this.player;
    for (const s of [...this.shots]) {
      const step = s.speed * dt, w = this.phys.ray(s.p, s.d, step);
      const body = { x0: p.pos.x - 0.33, x1: p.pos.x + 0.33, y0: p.pos.y, y1: p.pos.y + p.height, z0: p.pos.z - 0.33, z1: p.pos.z + 0.33 };
      let gone = (s.life -= dt) <= 0;
      if (!p.dead && rayBox(s.p, s.d, body, w.t) >= 0) { this.hurtPlayer(s.dmg, s.from); gone = true; } else if (w.t < step) { this.fx.burst(s.p.clone().addScaledVector(s.d, w.t), 4, { color: '#cfae84', speed: 1, life: 0.35, size: 0.14, alpha: 0.6 }); gone = true; }
      if (gone) { this.group.remove(s.m); this.shots.splice(this.shots.indexOf(s), 1); } else { s.p.addScaledVector(s.d, step); s.m.position.copy(s.p); }
    }
  }
  updateDrops(dt) {
    const p = this.player;
    for (const d of [...this.drops]) {
      if (d.t < 1) {
        d.t = Math.min(1, d.t + dt * 2.2);
        const k = d.t, { from: a, to: b } = d;
        d.pos.set(a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k + Math.sin(k * Math.PI) * 0.9, a.z + (b.z - a.z) * k);
      } else d.pos.y = d.to.y + Math.sin(this.time * 2 + d.to.x) * 0.04;
      d.g.position.copy(d.pos); d.m.rotation.y += dt * (d.t < 1 ? 9 : 0.9);
      if (!d.item && d.t >= 1 && !p.dead && d.pos.distanceTo(p.pos) < 1.5) this.takeAmmo(d);
    }
  }
  takeAmmo(d) {
    let got = false;
    for (const s of ['w1', 'w2']) {
      const w = this.loadout.equip[s];
      if (!w) continue;
      const a = this.player.ammoOf(w), n = Math.min(w.mag * 6 - a.res, Math.ceil(w.mag * 1.2));
      if (n > 0) { a.res += n; got = true; }
    }
    if (got) { this.removeDrop(d); sfx('pickup'); this.hud.feed('弾薬を補充'); }
  }
  updateExits(dt) {
    const p = this.player;
    this.atExit = null;
    for (const e of this.exits) {
      const inside = !p.dead && dist(p.pos, e) < EXIT_RADIUS;
      e.ring.material.opacity = inside ? 0.9 : 0.4 + Math.sin(this.time * 2) * 0.12;
      if (Math.random() < dt * 9) this.fx.emit(e.x, 0.2, e.z, { color: '#5fd488', speed: 0.35, vy: 1.8, vx: 0.4, life: 3.6, size: 0.7, grow: 1.3, alpha: 0.32 });
      if (!inside) { e.progress = Math.max(0, e.progress - dt * 2); continue; }
      this.atExit = e;
      if (!e.called) { e.called = true; sfx('siren'); this.note('脱出信号を発信。円の中で耐えろ!', 4); this.noise(p.pos, 38); }
      const before = Math.floor(e.progress);
      e.progress += dt;
      if (Math.floor(e.progress) !== before) sfx('beep');
      if (e.progress >= EXTRACT_TIME) return this.end(true);
    }
  }
  end(escaped) {
    if (this.ended) return;
    this.ended = true; setWind(0.06);
    if (escaped) sfx('win');
    this.onEnd({ escaped, kills: this.kills, time: this.time, danger: this.danger, loadout: this.loadout, gained: this.carried().filter((x) => !this.startIds.has(x.id)) });
  }
  dispose() {
    this.player.dispose(); this.scene.remove(this.group);
    this.scene.fog.density = FOG_DENSITY; this.fx.clear();
  }
}
