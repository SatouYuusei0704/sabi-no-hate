// アイテム生成。武器の性能バランスや確率を変えたいときは、まずこのファイルを触る。

export const RARITIES = [
  { name: 'コモン', color: '#b9b09c', mult: 1.0, affixes: 0 },
  { name: 'アンコモン', color: '#7fc25f', mult: 1.12, affixes: 1 },
  { name: 'レア', color: '#57a5ea', mult: 1.26, affixes: 2 },
  { name: 'エピック', color: '#bd74ea', mult: 1.42, affixes: 3 },
  { name: 'レジェンダリー', color: '#ffac33', mult: 1.62, affixes: 3 },
];
const RARITY_WEIGHTS = [52, 28, 13, 5.5, 1.5];

// 危険度ごとの倍率
export const DANGER = [
  null,
  { name: '郊外の廃墟', hp: 0.8, dmg: 0.6, item: 1.0, luck: 0 },
  { name: '略奪者の縄張り', hp: 1.35, dmg: 0.95, item: 1.35, luck: 1 },
  { name: '死の砂原', hp: 2.1, dmg: 1.4, item: 1.8, luck: 2.2 },
];
export const MAX_DANGER = 3;

export const WEAPON_TYPES = {
  pistol: { label: '拳銃', name: 'ネズミ', dmg: 24, pellets: 1, rpm: 330, mag: 12, reload: 1.2, spread: 0.010, range: 45, auto: false, recoil: 0.016, zoom: 1.25, value: 60 },
  smg: { label: '短機関銃', name: 'ガラガラ蛇', dmg: 14, pellets: 1, rpm: 780, mag: 32, reload: 1.8, spread: 0.026, range: 32, auto: true, recoil: 0.008, zoom: 1.25, value: 110 },
  rifle: { label: '突撃銃', name: 'ハイエナ', dmg: 24, pellets: 1, rpm: 520, mag: 28, reload: 2.1, spread: 0.014, range: 65, auto: true, recoil: 0.013, zoom: 1.5, value: 140 },
  shotgun: { label: '散弾銃', name: '雷おやじ', dmg: 13, pellets: 8, rpm: 75, mag: 6, reload: 2.5, spread: 0.060, range: 18, auto: false, recoil: 0.05, zoom: 1.2, value: 130 },
  sniper: { label: '狙撃銃', name: 'ハゲタカ', dmg: 115, pellets: 1, rpm: 48, mag: 5, reload: 2.8, spread: 0.030, range: 140, auto: false, recoil: 0.06, zoom: 4, value: 170 },
};

const AFFIXES = {
  dmg: { prefix: '高威力の', roll: [8, 22], text: (v) => `ダメージ +${v}%` },
  rpm: { prefix: '速射の', roll: [8, 24], text: (v) => `連射速度 +${v}%` },
  mag: { prefix: '大容量の', roll: [20, 60], text: (v) => `装弾数 +${v}%` },
  reload: { prefix: '早業の', roll: [12, 35], text: (v) => `リロード時間 -${v}%` },
  spread: { prefix: '精密な', roll: [20, 50], text: (v) => `弾のばらつき -${v}%` },
  crit: { prefix: '急所狙いの', roll: [20, 60], text: (v) => `頭部ダメージ +${v}%` },
  burn: { prefix: '焼けつく', roll: [15, 35], text: (v) => `炎上: 3秒間 毎秒${v}%の追加ダメージ` },
  killheal: { prefix: '血に飢えた', roll: [5, 14], text: (v) => `撃破時に HP +${v}` },
};

export const SPECIALS = {
  explode: { name: '火葬屋', text: '【固有】命中した場所が爆発し、周囲を巻き込む' },
  chain: { name: '嵐を呼ぶ者', text: '【固有】命中時、近くの敵に電撃が連鎖する' },
  leech: { name: '赤い渇き', text: '【固有】与えたダメージの8%を回復する' },
};

const VALUABLES = [
  { name: '古い缶詰', value: 25, rarity: 0 },
  { name: '銅線の束', value: 40, rarity: 0 },
  { name: '真空管', value: 75, rarity: 1 },
  { name: '燃料セル', value: 130, rarity: 2 },
  { name: '軍用基板', value: 240, rarity: 3 },
  { name: '旧世界のデータコア', value: 700, rarity: 4 },
];
const ARMOR_NAMES = ['ボロ布の防具', '革の胸当て', '鉄板ベスト', '複合装甲ベスト', '旧軍の強化外装'];

export const BAG_SIZE = 12;
export const STASH_SIZE = 40;

let counter = 0;
const newId = () => `${Date.now().toString(36)}-${(counter++).toString(36)}-${Math.random().toString(36).slice(2, 7)}`;
const pick = (arr, rng) => arr[Math.floor(rng() * arr.length)];

export function rollRarity(luck = 0, rng = Math.random) {
  const w = RARITY_WEIGHTS.map((v, i) => v * (1 + luck * i * 0.55));
  let r = rng() * w.reduce((a, b) => a + b, 0);
  for (let i = 0; i < w.length; i++) { r -= w[i]; if (r < 0) return i; }
  return 0;
}

export function makeWeapon({ type, rarity, luck = 0, danger = 1, rng = Math.random } = {}) {
  type ??= pick(['pistol', 'smg', 'smg', 'rifle', 'rifle', 'shotgun', 'sniper'], rng);
  rarity ??= rollRarity(luck, rng);
  const b = WEAPON_TYPES[type];
  const R = RARITIES[rarity];
  const keys = Object.keys(AFFIXES);
  const affixes = [];
  while (affixes.length < R.affixes) {
    const k = keys.splice(Math.floor(rng() * keys.length), 1)[0];
    const [lo, hi] = AFFIXES[k].roll;
    affixes.push({ k, v: Math.round(lo + rng() * (hi - lo)) });
  }
  const a = (k) => (affixes.find((x) => x.k === k)?.v ?? 0) / 100;
  const special = rarity === 4 ? pick(Object.keys(SPECIALS), rng) : null;
  const vary = 0.94 + rng() * 0.12;
  const prefix = affixes.length ? AFFIXES[affixes[0].k].prefix : '錆びた';
  return {
    id: newId(), kind: 'weapon', type, rarity, danger, special, affixes,
    name: special ? `${b.label}「${SPECIALS[special].name}」` : `${prefix}${b.label}「${b.name}」`,
    dmg: +(b.dmg * R.mult * DANGER[danger].item * vary * (1 + a('dmg'))).toFixed(1),
    pellets: b.pellets,
    rpm: Math.round(b.rpm * (1 + a('rpm'))),
    mag: Math.round(b.mag * (1 + a('mag'))),
    reload: +(b.reload * (1 - a('reload'))).toFixed(2),
    spread: b.spread * (1 - a('spread')),
    crit: +(2 + a('crit')).toFixed(2),
    value: Math.round(b.value * [1, 1.8, 3.4, 6.5, 14][rarity] * DANGER[danger].item),
  };
}

export function makeArmor({ rarity, luck = 0, danger = 1, rng = Math.random } = {}) {
  rarity ??= rollRarity(luck, rng);
  return {
    id: newId(), kind: 'armor', rarity, danger, name: ARMOR_NAMES[rarity],
    ap: Math.round((30 + rarity * 18) * (0.92 + rng() * 0.16) * (1 + (DANGER[danger].item - 1) * 0.7)),
    speed: rarity >= 2 ? Math.round(2 + rng() * 2 * rarity) : 0,
    value: Math.round(70 * [1, 1.8, 3.4, 6.5, 14][rarity] * DANGER[danger].item),
  };
}

export const makeMedkit = () => ({ id: newId(), kind: 'med', rarity: 0, name: '応急キット', heal: 60, value: 35 });

export function makeValuable({ luck = 0, rng = Math.random } = {}) {
  const r = rollRarity(luck + 0.6, rng);
  return { id: newId(), kind: 'junk', ...pick(VALUABLES.filter((v) => v.rarity === r), rng) };
}

// 初期装備がないときに必ず支給される武器(売値0)
export function makeStarterPistol() {
  return { ...makeWeapon({ type: 'pistol', rarity: 0, rng: () => 0.5 }), name: '支給品の拳銃', value: 0 };
}

// source: 敵の種類やコンテナの種類ごとの中身
export function rollLoot(source, danger = 1, rng = Math.random) {
  const luck = DANGER[danger].luck;
  const o = (extra = 0) => ({ luck: luck + extra, danger, rng });
  const out = [];
  const maybe = (p, f) => { if (rng() < p) out.push(f()); };
  switch (source) {
    case 'raider':
      maybe(0.42, () => makeWeapon(o())); maybe(0.14, () => makeArmor(o()));
      maybe(0.3, () => makeValuable(o())); maybe(0.18, makeMedkit);
      break;
    case 'elite':
      out.push(makeWeapon(o(3))); maybe(0.5, () => makeArmor(o(2))); out.push(makeValuable(o(2)));
      break;
    case 'mutant':
      maybe(0.4, () => makeValuable(o())); maybe(0.08, makeMedkit);
      break;
    case 'boss':
      out.push(makeWeapon({ ...o(), rarity: rng() < 0.3 ? 4 : 3 }), makeWeapon(o(4)), makeArmor(o(5)), makeValuable(o(6)));
      break;
    case 'weapon':
      out.push(makeWeapon(o(0.8))); maybe(0.35, () => makeWeapon(o())); maybe(0.3, () => makeArmor(o(0.8)));
      break;
    case 'med':
      out.push(makeMedkit()); maybe(0.5, makeMedkit); maybe(0.3, () => makeArmor(o()));
      break;
    case 'vault':
      out.push(makeWeapon({ ...o(), rarity: rng() < 0.25 ? 4 : rng() < 0.5 ? 3 : 2 }), makeArmor(o(4)), makeValuable(o(8)), makeValuable(o(4)));
      break;
    default: // supply
      out.push(makeValuable(o())); maybe(0.5, () => makeValuable(o()));
      maybe(0.28, () => makeWeapon(o())); maybe(0.2, makeMedkit);
  }
  return out;
}

export const dps = (w) => Math.round(w.dmg * w.pellets * w.rpm / 60);

// 画面表示用の性能一覧。[名前, 表示値, 比較用の数値, 大きいほど良いか]
export function statRows(it) {
  if (it.kind === 'weapon') return [
    ['ダメージ', it.pellets > 1 ? `${it.dmg}×${it.pellets}` : `${it.dmg}`, it.dmg * it.pellets, true],
    ['秒間火力', `${dps(it)}`, dps(it), true],
    ['連射速度', `${it.rpm}/分`, it.rpm, true],
    ['装弾数', `${it.mag}`, it.mag, true],
    ['リロード', `${it.reload}秒`, it.reload, false],
  ];
  if (it.kind === 'armor') return [
    ['装甲値', `${it.ap}`, it.ap, true],
    ['移動速度', `+${it.speed}%`, it.speed, true],
  ];
  if (it.kind === 'med') return [['回復量', `${it.heal}`, it.heal, true]];
  return [];
}
export function traitTexts(it) {
  if (it.kind !== 'weapon') return it.kind === 'junk' ? ['拠点で売るとスクラップになる'] : [];
  return [...it.affixes.map((a) => AFFIXES[a.k].text(a.v)), ...(it.special ? [SPECIALS[it.special].text] : [])];
}
export const affixValue = (w, k) => w.affixes.find((a) => a.k === k)?.v ?? 0;
export const kindLabel = (it) => it.kind === 'weapon' ? WEAPON_TYPES[it.type].label : { armor: '防具', med: '回復', junk: '換金品' }[it.kind];
