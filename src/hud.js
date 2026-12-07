// 戦闘中の画面表示
import * as THREE from 'three';
import { BAG_SIZE, RARITIES } from './items.js';
import { HALF } from './world.js';
import { EXTRACT_TIME } from './raid.js';
import { $, card, compareFor } from './ui.js';

const wrap = (a) => Math.atan2(Math.sin(a), Math.cos(a));
const MAP_SCALE = 4; // 地図画像の 1m あたりのピクセル数

export class Hud {
  constructor(layout, camera) {
    this.camera = camera; this.el = $('#hud'); this.nums = []; this.dirs = []; this.noteT = 0; this.flash = 0; this.mark = 0; this.cache = new Map();
    const c = this.mapImg = document.createElement('canvas'); c.width = c.height = HALF * 2 * MAP_SCALE;
    const g = c.getContext('2d'); g.fillStyle = '#6b543c'; g.fillRect(0, 0, c.width, c.height);
    for (const s of layout.solids) { if (s.y0 > 1.5 || s.y1 < 0.5) continue; g.fillStyle = s.y1 > 1.8 ? '#d9c7a4' : '#a08a69'; g.fillRect((s.x0 + HALF) * MAP_SCALE, (s.z0 + HALF) * MAP_SCALE, (s.x1 - s.x0) * MAP_SCALE, (s.z1 - s.z0) * MAP_SCALE); }
    this.marks = {};
    for (const k of ['北', '東', '南', '西', 'e0', 'e1']) { const s = document.createElement('span'); s.textContent = k; if (k[0] === 'e') s.className = 'exit'; $('#compass').append(s); this.marks[k] = s; }
  }
  // 値が変わったときだけ画面を書き換える
  set(sel, prop, v) {
    const k = sel + prop; if (this.cache.get(k) === v) return; this.cache.set(k, v);
    const e = $(sel); if (prop === 'text') e.textContent = v; else if (prop === 'html') e.innerHTML = v; else if (prop === 'class') e.className = v; else e.style[prop] = v;
  }
  show(raid, onDeath) { this.raid = raid; this.onDeath = onDeath; this.el.hidden = false; $('#feed').innerHTML = ''; this.flash = 0; this.mark = 0; for (const n of [...this.nums, ...this.dirs]) n.e.remove(); this.nums = []; this.dirs = []; }
  hide() { this.el.hidden = true; }
  note(t, sec = 2.2) { this.set('#note', 'text', t); this.noteT = sec; }
  feed(t, color) {
    const s = document.createElement('span'); s.textContent = t; if (color) s.style.color = color; $('#feed').append(s);
    while ($('#feed').children.length > 6) $('#feed').firstChild.remove();
    setTimeout(() => { s.style.opacity = 0; setTimeout(() => s.remove(), 400); }, 3500);
  }
  damage(at, n, head, dot) {
    const e = document.createElement('span'); e.textContent = Math.max(1, Math.round(n)); e.className = head ? 'head' : dot ? 'dot' : ''; $('#numbers').append(e);
    this.nums.push({ e, p: new THREE.Vector3(at.x, at.y + 0.2, at.z), life: 0.8, dx: (Math.random() - 0.5) * 50 });
    if (this.nums.length > 40) this.nums.shift().e.remove();
  }
  marker(head, kill) { this.mark = kill ? 0.4 : 0.18; this.set('#marker', 'class', kill ? 'kill' : head ? 'head' : ''); }
  hurtFrom(p) { const e = document.createElement('i'); $('#hurtdirs').append(e); this.dirs.push({ e, p, life: 1.1 }); }
  hurtFlash(n) { this.flash = Math.min(1, this.flash + 0.25 + n * 0.02); }

  update(dt) {
    const r = this.raid, p = r.player, cam = this.camera, E = r.loadout.equip;
    const w = innerWidth, h = innerHeight;
    // 体力など
    this.flash = Math.max(0, this.flash - dt * 1.6);
    this.set('#vignette', 'opacity', Math.max(this.flash, p.hp < 35 ? 0.55 - p.hp / 90 : 0).toFixed(2));
    this.set('.hp i', 'width', `${Math.round(p.hp / p.maxHp * 100)}%`); this.set('.hp span', 'text', `${Math.ceil(p.hp)}`);
    this.set('.ap i', 'width', p.armor ? `${Math.round(p.ap / p.armor.ap * 100)}%` : '0%'); this.set('.ap span', 'text', p.armor ? `装甲 ${Math.ceil(p.ap)}` : '防具なし');
    this.set('.st i', 'width', `${Math.round(p.stamina)}%`);
    this.set('#medn', 'text', r.loadout.bag.filter((x) => x.kind === 'med').length); this.set('#bagn', 'text', `${r.loadout.bag.length}/${BAG_SIZE}`);
    // 弾
    const gun = p.weapon, a = gun && p.ammoOf(gun), o = E[p.slot === 'w1' ? 'w2' : 'w1'];
    this.set('#mag', 'text', a ? a.mag : '—'); this.set('#res', 'text', a ? `/ ${a.res}` : ''); this.set('#mag', 'color', a && a.mag <= gun.mag * 0.25 ? '#ff8256' : '');
    this.set('#gunname', 'text', gun?.name ?? '素手'); this.set('#gunname', 'color', gun ? RARITIES[gun.rarity].color : ''); this.set('#othergun', 'text', o ? `[${p.slot === 'w1' ? 2 : 1}] ${o.name}` : '');
    // 照準
    const gap = Math.max(4, p.spread / Math.tan(cam.fov * Math.PI / 360) * h / 2);
    $('#cross').style.setProperty('--g', `${gap.toFixed(1)}px`);
    this.set('#cross', 'display', p.dead || r.bagOpen || p.scoped || (p.ads > 0.6 && gun?.type !== 'shotgun') || p.sprinting ? 'none' : 'block'); this.set('#scope', 'display', p.scoped ? 'block' : 'none');
    this.mark = Math.max(0, this.mark - dt); this.set('#marker', 'opacity', Math.min(1, this.mark * 8).toFixed(2));
    // 時計
    const t = Math.ceil(r.left);
    this.set('#clock-t', 'text', r.storm ? '砂嵐' : `${Math.floor(t / 60)}:${String(t % 60).padStart(2, '0')}`); this.set('#clock-s', 'text', r.storm ? '体力が減り続ける' : '砂嵐まで'); this.set('#clock', 'class', t < 60 ? 'late' : '');
    // 方位と脱出地点
    const cw = $('#compass').clientWidth, place = (k, ang, text) => { const d = wrap(p.yaw - ang); this.set(`#compass span:nth-child(${Object.keys(this.marks).indexOf(k) + 1})`, 'transform', Math.abs(d) > 1.25 ? 'translateX(-9999px)' : `translateX(calc(${(d / 2.5 * cw).toFixed(1)}px - 50%))`); if (text) this.set(`#compass span:nth-child(${Object.keys(this.marks).indexOf(k) + 1})`, 'text', text); };
    place('北', 0); place('西', Math.PI / 2); place('南', Math.PI); place('東', -Math.PI / 2);
    r.exits.forEach((e, i) => place(`e${i}`, Math.atan2(p.pos.x - e.x, p.pos.z - e.z), `▼脱出 ${Math.round(Math.hypot(p.pos.x - e.x, p.pos.z - e.z))}m`));
    // 敵の体力
    const e = r.lastHit, on = e && r.lastHitT > 0;
    this.set('#enemybar', 'opacity', on ? 1 : 0); if (on) { this.set('#enemybar span', 'text', e.d.name); this.set('#enemybar i', 'width', `${Math.max(0, e.hp / e.maxHp * 100).toFixed(0)}%`); }
    // 通知・脱出・進行バー
    this.noteT -= dt; this.set('#note', 'opacity', this.noteT > 0 ? 1 : 0);
    const x = r.atExit; this.set('#extract', 'display', x ? 'block' : 'none'); if (x) { this.set('#extract strong', 'text', Math.max(0, EXTRACT_TIME - x.progress).toFixed(1)); this.set('#extract i', 'width', `${(x.progress / EXTRACT_TIME * 100).toFixed(0)}%`); }
    const act = p.dead ? null : p.healing > 0 ? ['回復中', 1 - p.healing / 1.6] : p.reload > 0 ? ['リロード', 1 - p.reload / gun.reload] : r.hold > 0 ? ['開けている', r.hold] : null;
    this.set('#action', 'display', act ? 'block' : 'none'); if (act) { this.set('#action span', 'text', act[0]); this.set('#action i', 'width', `${(act[1] * 100).toFixed(0)}%`); }
    // 目の前の物
    const q = r.target; let html = '';
    if (q?.type === 'crate') html = `<div class="plain"><kbd>E</kbd> 長押しで開ける: ${q.ref.name}</div>`;
    else if (q) { const it = q.ref.item; html = `${card(it, compareFor(E, it, p.slot))}<div class="keys"><span><kbd>E</kbd> 拾う</span>${['weapon', 'armor'].includes(it.kind) ? '<span><kbd>F</kbd> 今すぐ装備</span>' : ''}</div>`; }
    this.set('#prompt', 'html', html);
    // ダメージ数字と被弾方向
    const v = new THREE.Vector3();
    this.nums = this.nums.filter((n) => {
      n.life -= dt; if (n.life <= 0) { n.e.remove(); return false; }
      v.copy(n.p).project(cam); const k = 1 - n.life / 0.8;
      n.e.style.transform = v.z < 1 ? `translate(${(v.x + 1) / 2 * w + n.dx * k}px, ${(1 - v.y) / 2 * h - 55 * k * (2 - k)}px)` : 'translate(-999px,0)'; n.e.style.opacity = Math.min(1, n.life * 4);
      return true;
    });
    this.dirs = this.dirs.filter((d) => { d.life -= dt; if (d.life <= 0) { d.e.remove(); return false; } d.e.style.transform = `rotate(${wrap(p.yaw - Math.atan2(p.pos.x - d.p.x, p.pos.z - d.p.z))}rad)`; d.e.style.opacity = d.life; return true; });
    this.drawMap(r, p);
  }
  drawMap(r, p) {
    const c = $('#map'), g = c.getContext('2d'), S = c.width, Z = 5.2; // Z: 1m あたりの表示ピクセル
    g.setTransform(1, 0, 0, 1, 0, 0); g.clearRect(0, 0, S, S);
    g.translate(S / 2, S / 2); g.rotate(p.yaw); g.scale(Z, Z); g.translate(-p.pos.x, -p.pos.z);
    g.globalAlpha = 0.85; g.drawImage(this.mapImg, -HALF, -HALF, HALF * 2, HALF * 2); g.globalAlpha = 1;
    const dot = (x, z, rad, col) => { g.fillStyle = col; g.beginPath(); g.arc(x, z, rad, 0, 7); g.fill(); };
    for (const d of r.drops) if (d.item?.rarity >= 1) dot(d.to.x, d.to.z, 0.9, RARITIES[d.item.rarity].color);
    for (const e of r.enemies) if (!e.dead && e.sees && e.state === 'combat') dot(e.pos.x, e.pos.z, e.type === 'boss' ? 1.9 : 1.2, '#ff3a22');
    for (const e of r.exits) { // 地図の外なら縁に表示
      const dx = e.x - p.pos.x, dz = e.z - p.pos.z, l = Math.hypot(dx, dz), k = Math.min(1, (S / 2 / Z - 2.4) / (l || 1)); dot(p.pos.x + dx * k, p.pos.z + dz * k, 2.1, '#62f092');
    }
    g.setTransform(1, 0, 0, 1, S / 2, S / 2); g.fillStyle = '#fff'; g.strokeStyle = '#000'; g.lineWidth = 2; g.beginPath(); g.moveTo(0, -13); g.lineTo(9, 10); g.lineTo(0, 5); g.lineTo(-9, 10); g.closePath(); g.fill(); g.stroke();
  }
}
