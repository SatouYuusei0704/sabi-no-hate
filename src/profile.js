// 拠点の持ち物とセーブデータ
import { BAG_SIZE, STASH_SIZE, MAX_DANGER, makeWeapon, makeArmor, makeMedkit, makeStarterPistol } from './items.js';

const KEY = 'sabi-no-hate-save-v1';
export const SLOTS = ['w1', 'w2', 'armor'];

export const SHOP = [
  { id: 'med', name: '応急キット', desc: 'HPを60回復', price: 80, make: () => makeMedkit() },
  { id: 'armor', name: '中古の防具', desc: 'コモンかアンコモン', price: 160, make: () => makeArmor({ rarity: Math.random() < 0.6 ? 0 : 1 }) },
  { id: 'gun', name: '謎の武器箱', desc: '何が出るかは運次第', price: 350, make: (p) => makeWeapon({ luck: 1.2, danger: p.unlocked }) },
];

export function newProfile() {
  return {
    scrap: 200, unlocked: 1, danger: 1, sens: 1, volume: 0.6,
    equip: { w1: makeWeapon({ type: 'rifle', rarity: 0 }), w2: makeStarterPistol(), armor: makeArmor({ rarity: 0 }) },
    bag: [makeMedkit(), makeMedkit()], stash: [],
    stats: { raids: 0, escapes: 0, kills: 0 },
  };
}

export function loadProfile(storage = globalThis.localStorage) {
  try {
    const p = JSON.parse(storage.getItem(KEY));
    if (p?.equip && Array.isArray(p.bag) && Array.isArray(p.stash)) return { ...newProfile(), ...p };
  } catch { /* 壊れたセーブは新規扱い */ }
  return newProfile();
}
export function saveProfile(p, storage = globalThis.localStorage) {
  try { storage.setItem(KEY, JSON.stringify(p)); return true; } catch { return false; }
}

// アイテムが今どこにあるか
export function locate(p, id) {
  for (const s of SLOTS) if (p.equip[s]?.id === id) return { where: 'equip', slot: s, item: p.equip[s] };
  for (const where of ['bag', 'stash']) {
    const i = p[where].findIndex((x) => x.id === id);
    if (i >= 0) return { where, index: i, item: p[where][i] };
  }
  return null;
}
function take(p, loc) {
  if (loc.where === 'equip') p.equip[loc.slot] = null; else p[loc.where].splice(loc.index, 1);
}
const room = { bag: BAG_SIZE, stash: STASH_SIZE };

export function moveTo(p, id, dest) {
  const loc = locate(p, id);
  if (!loc || loc.where === dest || p[dest].length >= room[dest]) return false;
  take(p, loc);
  p[dest].push(loc.item);
  return true;
}

// 装備する。装備中の物は、元の場所と入れ替わる
export function equip(p, id, slot) {
  const loc = locate(p, id);
  if (!loc || !['weapon', 'armor'].includes(loc.item.kind)) return false;
  if (loc.item.kind === 'armor') slot = 'armor';
  else if (slot !== 'w1' && slot !== 'w2') slot = !p.equip.w1 ? 'w1' : !p.equip.w2 ? 'w2' : 'w1';
  if (loc.where === 'equip' && loc.slot === slot) return false;
  const old = p.equip[slot];
  take(p, loc);
  p.equip[slot] = loc.item;
  if (old) { if (loc.where === 'equip') p.equip[loc.slot] = old; else p[loc.where].splice(loc.index, 0, old); }
  return true;
}

export function sell(p, id) {
  const loc = locate(p, id);
  if (!loc) return false;
  take(p, loc);
  p.scrap += loc.item.value;
  return true;
}
export function sellJunk(p) {
  let n = 0;
  for (const it of [...p.bag, ...p.stash]) if (it.kind === 'junk' && sell(p, it.id)) n += it.value;
  return n;
}
export function buy(p, shopId) {
  const s = SHOP.find((x) => x.id === shopId);
  if (!s || p.scrap < s.price) return null;
  const dest = s.id === 'med' && p.bag.length < BAG_SIZE ? 'bag' : p.stash.length < STASH_SIZE ? 'stash' : p.bag.length < BAG_SIZE ? 'bag' : null;
  if (!dest) return null;
  p.scrap -= s.price;
  const it = s.make(p);
  p[dest].push(it);
  return it;
}

// 出撃する荷物のコピーを作る。武器がなければ短機関銃・防具・応急キットを支給(すべて売値0)
export function makeLoadout(p) {
  const l = structuredClone({ equip: p.equip, bag: p.bag, stash: [] });
  if (!l.equip.w1 && !l.equip.w2) {
    l.equip.w1 = { ...makeWeapon({ type: 'smg', rarity: 0 }), name: '支給品の短機関銃', value: 0 };
    l.equip.armor ??= { ...makeArmor({ rarity: 1 }), name: '支給品の防具', value: 0 };
    if (!l.bag.some((x) => x.kind === 'med')) while (l.bag.length < 2) l.bag.push({ ...makeMedkit(), value: 0 });
  }
  return l;
}

// 出撃の結果を反映する
export function settle(p, result) {
  p.stats.raids++;
  p.stats.kills += result.kills;
  if (result.escaped) {
    p.stats.escapes++;
    p.equip = result.loadout.equip;
    p.bag = result.loadout.bag;
    if (result.danger === p.unlocked && p.unlocked < MAX_DANGER) { p.unlocked++; return { unlocked: p.unlocked }; }
  } else {
    p.equip = { w1: null, w2: null, armor: null };
    p.bag = [];
  }
  return {};
}
