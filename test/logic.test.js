import test from 'node:test';
import assert from 'node:assert/strict';
import { makeWeapon, rollRarity, rollLoot, makeValuable, makeMedkit, BAG_SIZE, RARITIES } from '../src/items.js';
import * as P from '../src/profile.js';
import { createLayout, NavGrid, Physics } from '../src/world.js';

const L = createLayout();
const nav = new NavGrid(L.solids);
const phys = new Physics(L.solids);

test('武器: レアリティに応じた特性数になり、性能が正しい値になる', () => {
  for (let i = 0; i < 500; i++) {
    const w = makeWeapon({ danger: 1 + i % 3 });
    assert.equal(w.affixes.length, RARITIES[w.rarity].affixes);
    assert.equal(new Set(w.affixes.map((a) => a.k)).size, w.affixes.length);
    for (const k of ['dmg', 'rpm', 'mag', 'reload', 'spread', 'value']) assert.ok(w[k] > 0 && Number.isFinite(w[k]), k);
    assert.equal(!!w.special, w.rarity === 4);
  }
});

test('運が高いほど良いレアリティが出る', () => {
  const avg = (l) => { let s = 0; for (let i = 0; i < 20000; i++) s += rollRarity(l); return s / 20000; };
  assert.ok(avg(3) > avg(0) + 0.3);
});

test('全ての戦利品テーブルが動く。ボスはエピック以上を必ず落とす', () => {
  for (const s of ['raider', 'elite', 'mutant', 'boss', 'weapon', 'med', 'vault', 'supply'])
    for (let i = 0; i < 100; i++) for (const it of rollLoot(s, 1 + i % 3)) assert.ok(it.id && it.name && it.value >= 0);
  for (let i = 0; i < 50; i++) assert.ok(rollLoot('boss').some((x) => x.kind === 'weapon' && x.rarity >= 3));
});

test('装備の入れ替えでアイテムが消えたり増えたりしない', () => {
  const p = P.newProfile();
  const w = makeWeapon(); p.stash.push(w);
  const ids = () => [...Object.values(p.equip), ...p.bag, ...p.stash].filter(Boolean).map((x) => x.id).sort();
  const before = ids();
  assert.ok(P.equip(p, w.id, 'w2'));
  assert.equal(p.equip.w2.id, w.id);
  assert.ok(P.equip(p, w.id, 'w1'));
  assert.equal(p.equip.w1.id, w.id);
  assert.ok(P.moveTo(p, w.id, 'bag'));
  assert.deepEqual(ids(), before);
});

test('バッグは上限を超えない。換金品の売却と購入', () => {
  const p = P.newProfile();
  while (p.bag.length < BAG_SIZE) p.bag.push(makeMedkit());
  const v = makeValuable(); p.stash.push(v);
  assert.equal(P.moveTo(p, v.id, 'bag'), false);
  const s = p.scrap;
  assert.equal(P.sellJunk(p), v.value);
  assert.equal(p.scrap, s + v.value);
  p.scrap = 10; assert.equal(P.buy(p, 'gun'), null); assert.equal(p.scrap, 10);
});

test('脱出で持ち帰り、死亡で装備とバッグを失う(倉庫は残る)', () => {
  const p = P.newProfile(); p.stash.push(makeMedkit());
  const loadout = P.makeLoadout(p); loadout.bag.push(makeValuable());
  assert.equal(P.settle(p, { escaped: true, kills: 1, danger: 1, loadout }).unlocked, 2);
  assert.equal(p.bag.length, 3);
  P.settle(p, { escaped: false, kills: 0, danger: 1, loadout: P.makeLoadout(p) });
  assert.equal(p.bag.length, 0); assert.equal(p.equip.w1, null); assert.equal(p.stash.length, 1);
  const free = P.makeLoadout(p);
  assert.equal(free.equip.w1.name, '支給品の短機関銃');
  assert.equal([free.equip.w1, free.equip.armor, ...free.bag].reduce((s, x) => s + x.value, 0), 0); // 支給品を売って稼げない
});

test('セーブと読み込み。壊れたデータでも起動できる', () => {
  const m = {}; const st = { getItem: (k) => m[k] ?? null, setItem: (k, v) => { m[k] = v; } };
  const p = P.newProfile(); p.scrap = 777;
  P.saveProfile(p, st); assert.deepEqual(P.loadProfile(st), p);
  for (const k in m) m[k] = '{broken'; assert.equal(P.loadProfile(st).scrap, 200);
});

test('マップ: 全地点が壁に埋まらず、どの出撃地点からも歩いて行ける', () => {
  const pts = [...L.exits, ...L.enemySpots, ...L.guardSpots, L.bossSpot, ...L.spawns];
  for (const p of pts) assert.ok(nav.free(p.x, p.z), `埋まっている ${JSON.stringify(p)}`);
  for (const p of L.lootSpots) assert.ok(!phys.overlaps(p.x, 0.07, p.z, 0.42, 0.7), `箱が埋まっている ${JSON.stringify(p)}`);
  for (const s of L.spawns) for (const p of [...pts, ...L.lootSpots]) {
    const path = nav.path(s, p);
    assert.ok(path, `到達不能 ${JSON.stringify(p)}`);
    const e = path.at(-1);
    assert.ok(Math.hypot(e.x - p.x, e.z - p.z) < 1.6, `遠い ${JSON.stringify(p)}`);
  }
});

test('物理: 壁を抜けず、低い段差は上れる', () => {
  const ph = new Physics([{ x0: 2, x1: 3, y0: 0, y1: 3, z0: -5, z1: 5 }, { x0: -3, x1: -2, y0: 0, y1: 0.5, z0: -5, z1: 5 }]);
  const p = { x: 0, y: 0, z: 0 };
  for (let i = 0; i < 100; i++) ph.move(p, { x: 7, y: -1, z: 0 }, 0.016, 0.35, 1.8, true);
  assert.ok(p.x < 1.66 && p.x > 1.6);
  const q = { x: 0, y: 0, z: 0 };
  for (let i = 0; i < 22; i++) ph.move(q, { x: -7, y: -1, z: 0 }, 0.016, 0.35, 1.8, true);
  assert.ok(Math.abs(q.y - 0.5) < 1e-6);
  assert.equal(ph.los({ x: 0, y: 1, z: 0 }, { x: 5, y: 1, z: 0 }), false);
});
