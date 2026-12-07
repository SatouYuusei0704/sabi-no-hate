// アイテム表示の共通部品と、拠点・バッグ・ポーズ・結果の各画面
import { BAG_SIZE, STASH_SIZE, DANGER, MAX_DANGER, RARITIES, dps, kindLabel, statRows, traitTexts } from './items.js';
import * as P from './profile.js';
import { sfx, setVolume } from './audio.js';

export const $ = (s, root = document) => root.querySelector(s);
const ICONS = {
  pistol: 'M18 20h50v12H44l-4 6h-6l-6 20H14l6-22z', smg: 'M8 18h58v6h22v5H66v5H50v22h-9V34h-7l-5 16H18l5-16H8z',
  rifle: 'M2 22h20l6-4h34v3h34v5H66v6H52l5 20h-11l-6-20h-6l-5 14H19l4-14-21 6z', shotgun: 'M2 26l26-8h68v5H62v3h30v4H60v4H34l-8 2-20 12H2z',
  sniper: 'M2 28l24-6h8v-4h-6v-6h30v6h-8v4h48v4H54v6H38l-4 12h-9l2-11L6 42H2z',
  armor: 'M30 6l10 6h20l10-6 12 10-6 12v28H24V28l-6-12z', med: 'M14 14h72v42H14zM44 20v9h-9v11h9v9h12v-9h9V29h-9v-9z', junk: 'M50 6l30 14v28L50 62 20 48V20zM50 14L30 23l20 9 20-9z',
};
const icon = (it) => `<svg viewBox="0 0 100 64" aria-hidden="true"><path fill-rule="evenodd" d="${ICONS[it.kind === 'weapon' ? it.type : it.kind]}"/></svg>`;
const mainStat = (it) => it.kind === 'weapon' ? dps(it) : it.kind === 'armor' ? it.ap : it.kind === 'junk' ? it.value : '';

export const tile = (it, sel, emptyText = '') => it
  ? `<button class="tile ${sel === it.id ? 'sel' : ''}" data-id="${it.id}" style="--c:${RARITIES[it.rarity].color}" aria-label="${it.name}">${icon(it)}<small>${mainStat(it)}</small></button>`
  : `<div class="tile empty">${emptyText}</div>`;
const grid = (items, size, sel) => `<div class="grid">${Array.from({ length: size }, (_, i) => tile(items[i], sel)).join('')}</div>`;
const slots = (E, sel) => `<div class="slots">${[['w1', '武器 1'], ['w2', '武器 2'], ['armor', '防具']].map(([k, n]) => `<div><label>${n}</label>${tile(E[k], sel, 'なし')}</div>`).join('')}</div>`;

// cmp: 今の装備。性能の差を矢印で出す
export function card(it, cmp) {
  const other = cmp && cmp.id !== it.id && cmp.kind === it.kind ? statRows(cmp) : null;
  const rows = statRows(it).map(([n, v, num, high], i) => {
    const d = other ? num - other[i][2] : 0, good = high ? d > 0 : d < 0;
    const diff = Math.abs(d) > 0.005 ? `<dd class="${good ? 'up' : 'down'}">${d > 0 ? '+' : '−'}${Math.abs(d) >= 10 ? Math.round(Math.abs(d)) : +Math.abs(d).toFixed(1)}</dd>` : '<dd></dd>';
    return `<dt>${n}</dt><dd>${v}</dd>${diff}`;
  }).join('');
  const traits = traitTexts(it).map((t) => `<li>${t}</li>`).join('');
  return `<div class="card" style="--c:${RARITIES[it.rarity].color}"><h3>${it.name}</h3><div class="sub">${RARITIES[it.rarity].name} ${kindLabel(it)}${other ? ' ・ 差は装備中との比較' : ''}</div>${rows ? `<dl>${rows}</dl>` : ''}${traits ? `<ul>${traits}</ul>` : ''}<div class="val">売値 ${it.value} スクラップ</div></div>`;
}
export const compareFor = (E, it, slot = 'w1') => it.kind === 'armor' ? E.armor : it.kind === 'weapon' ? E[slot] ?? E.w1 ?? E.w2 : null;

// マウスを乗せたときの説明
export function bindTips(root, find, cmp) {
  const tip = $('#tip');
  root.addEventListener('mouseover', (e) => {
    const t = e.target.closest('.tile[data-id]'), it = t && find(t.dataset.id);
    if (!it) { tip.hidden = true; return; }
    tip.innerHTML = card(it, cmp(it)); tip.hidden = false;
    const r = t.getBoundingClientRect(), w = tip.offsetWidth, h = tip.offsetHeight;
    tip.style.left = `${r.right + 10 + w > innerWidth ? Math.max(6, r.left - w - 10) : r.right + 10}px`;
    tip.style.top = `${Math.max(6, Math.min(r.top, innerHeight - h - 6))}px`;
  });
  root.addEventListener('mouseleave', () => { tip.hidden = true; });
}
export const hideTip = () => { $('#tip').hidden = true; };

// ---------- 拠点 ----------
export class BaseScreen {
  constructor(profile, onDeploy, onHelp) {
    this.p = profile; this.onDeploy = onDeploy; this.onHelp = onHelp; this.sel = null; this.el = $('#base');
    this.el.addEventListener('click', (e) => this.click(e));
    this.el.addEventListener('dblclick', (e) => { const t = e.target.closest('.tile[data-id]'); if (t) this.act(this.defaultAct(t.dataset.id)); });
    this.el.addEventListener('contextmenu', (e) => e.preventDefault());
    bindTips(this.el, (id) => (id === this.sel ? null : P.locate(this.p, id)?.item), (it) => compareFor(this.p.equip, it));
  }
  show() { this.el.hidden = false; this.render(); }
  hide() { this.el.hidden = true; hideTip(); }
  defaultAct(id) {
    const l = P.locate(this.p, id);
    if (!l) return null;
    if (l.where === 'equip') return 'stash';
    return ['weapon', 'armor'].includes(l.item.kind) ? 'equip' : l.where === 'bag' ? 'stash' : 'bag';
  }
  click(e) {
    const t = e.target.closest('.tile[data-id]'), b = e.target.closest('button[data-act]');
    if (t) { if (this.sel !== t.dataset.id) { this.sel = t.dataset.id; sfx('click'); hideTip(); this.markSelection(); } } else if (b) this.act(b.dataset.act, b.dataset.v);
  }
  // 選択だけの変更では一覧を作り直さない(ダブルクリックを途切れさせないため)
  markSelection() {
    for (const t of this.el.querySelectorAll('.tile')) t.classList.toggle('sel', t.dataset.id === this.sel);
    $('.detail', this.el).innerHTML = this.detail();
  }
  act(a, v) {
    const p = this.p; let ok = true;
    if (a === 'equip') ok = P.equip(p, this.sel, v); else if (a === 'bag' || a === 'stash') ok = P.moveTo(p, this.sel, a);
    else if (a === 'sell') { ok = P.sell(p, this.sel); this.sel = null; } else if (a === 'selljunk') ok = P.sellJunk(p) > 0;
    else if (a === 'allstash') { for (const it of [...p.bag]) if (it.kind !== 'med') P.moveTo(p, it.id, 'stash'); } else if (a === 'buy') { const it = P.buy(p, v); ok = !!it; if (it) { this.sel = it.id; sfx('drop', it.rarity); } } else if (a === 'danger') p.danger = +v;
    else if (a === 'help') return this.onHelp();
    else if (a === 'deploy') { P.saveProfile(p); return this.onDeploy(); }
    sfx(ok ? 'click' : 'empty'); hideTip(); P.saveProfile(p); this.render();
  }
  detail() {
    const l = this.sel && P.locate(this.p, this.sel);
    if (!l) return '<p class="hint">アイテムを選ぶと、性能と操作が表示されます。ダブルクリックで装備・移動できます。</p>';
    const it = l.item, b = (a, t, v = '') => `<button data-act="${a}" data-v="${v}">${t}</button>`;
    const acts = [];
    if (it.kind === 'weapon') { if (l.slot !== 'w1') acts.push(b('equip', '武器1に装備', 'w1')); if (l.slot !== 'w2') acts.push(b('equip', '武器2に装備', 'w2')); }
    if (it.kind === 'armor' && l.where !== 'equip') acts.push(b('equip', '装備する'));
    if (l.where !== 'bag') acts.push(b('bag', 'バッグへ'));
    if (l.where !== 'stash') acts.push(b('stash', '倉庫へ'));
    acts.push(b('sell', `売る (+${it.value})`));
    return `${card(it, compareFor(this.p.equip, it))}<div class="acts">${acts.join('')}</div>`;
  }
  render() {
    const p = this.p, scroll = $('#stash')?.scrollTop ?? 0, junk = [...p.bag, ...p.stash].filter((x) => x.kind === 'junk').reduce((s, x) => s + x.value, 0);
    const dangers = Array.from({ length: MAX_DANGER }, (_, i) => i + 1).map((d) => `<button data-act="danger" data-v="${d}" class="${p.danger === d ? 'sel' : ''}" aria-pressed="${p.danger === d}" ${d > p.unlocked ? 'disabled' : ''}>危険度 ${d}  ${DANGER[d].name}<small>${d > p.unlocked ? `危険度 ${d - 1} から脱出すると解放` : d === 1 ? '敵は弱め。まずはここから' : '敵は強いが、戦利品の質が上がる'}</small></button>`).join('');
    this.el.innerHTML = `
      <header><h1>錆の果て</h1><span class="rec">出撃 ${p.stats.raids} ・ 生還 ${p.stats.escapes} ・ 撃破 ${p.stats.kills}</span><button data-act="help">操作方法と設定</button><span class="scrap">スクラップ<b>${p.scrap}</b></span></header>
      <div class="cols">
        <section class="panel"><h2>倉庫(死んでも失わない)<span>${p.stash.length}/${STASH_SIZE}</span></h2><div id="stash">${grid(p.stash, STASH_SIZE, this.sel)}</div></section>
        <div>
          <section class="panel"><h2>装備</h2>${slots(p.equip, this.sel)}${!p.equip.w1 && !p.equip.w2 ? '<p class="hint" style="margin-top:8px">武器なしで出撃すると、短機関銃・防具・応急キットが支給されます。</p>' : ''}</section>
          <section class="panel"><h2>バッグ <span>${p.bag.length}/${BAG_SIZE}</span><button data-act="allstash" ${p.bag.some((x) => x.kind !== 'med') ? '' : 'disabled'}>回復以外を倉庫へ</button></h2>${grid(p.bag, BAG_SIZE, this.sel)}</section>
          <section class="panel"><h2>商人<button data-act="selljunk" ${junk ? '' : 'disabled'}>換金品をまとめて売る${junk ? ` (+${junk})` : ''}</button></h2><div class="shop">${P.SHOP.map((s) => `<button data-act="buy" data-v="${s.id}" ${p.scrap < s.price ? 'disabled' : ''}><span>${s.name}</span><small>${s.desc}</small><b>${s.price}</b></button>`).join('')}</div></section>
        </div>
        <div>
          <section class="panel"><h2>出撃</h2><div class="danger">${dangers}</div><button class="go deploy" data-act="deploy">出撃する</button><p class="hint" style="margin-top:8px">死ぬと、装備とバッグの中身をすべて失います。</p></section>
          <section class="panel detail">${this.detail()}</section>
        </div>
      </div>`;
    $('#stash').scrollTop = scroll;
  }
}

// ---------- 出撃中のバッグ ----------
export class BagScreen {
  constructor() {
    this.el = $('#bag');
    const find = (id) => this.raid?.carried().find((x) => x.id === id);
    this.el.addEventListener('click', (e) => {
      const t = e.target.closest('.tile[data-id]'), b = e.target.closest('button[data-act]');
      if (t) { this.sel = t.dataset.id; this.mark(); } else if (b) { this.raid.bagAction(b.dataset.act, this.sel); sfx('click'); hideTip(); this.render(); }
    });
    this.el.addEventListener('dblclick', (e) => { const t = e.target.closest('.tile[data-id]'), it = t && find(t.dataset.id); if (it && it.kind !== 'junk' && this.raid.loadout.bag.includes(it)) { this.raid.bagAction(it.kind === 'med' ? 'use' : 'equip', it.id); this.render(); } });
    this.el.addEventListener('contextmenu', (e) => { e.preventDefault(); const t = e.target.closest('.tile[data-id]'); if (t) { this.raid.bagAction('drop', t.dataset.id); hideTip(); this.render(); } });
    bindTips(this.el, (id) => (id === this.sel ? null : find(id)), (it) => compareFor(this.raid.loadout.equip, it, this.raid.player.slot));
    this.find = find;
  }
  open(raid) { this.raid = raid; this.sel = null; this.el.hidden = false; this.render(); }
  close() { this.el.hidden = true; hideTip(); }
  mark() { for (const t of this.el.querySelectorAll('.tile')) t.classList.toggle('sel', t.dataset.id === this.sel); $('.detail', this.el).innerHTML = this.detail(); }
  detail() {
    const it = this.find(this.sel), L = this.raid.loadout;
    if (!it) return '<p class="hint">この画面を開いている間も時間は進みます。<br><br>ダブルクリック: 装備・使用<br>右クリック: 捨てる<br>Tab: 閉じる</p>';
    const inBag = L.bag.includes(it);
    return `${card(it, compareFor(L.equip, it, this.raid.player.slot))}<div class="acts">${inBag && ['weapon', 'armor'].includes(it.kind) ? '<button data-act="equip">装備する</button>' : ''}${it.kind === 'med' ? '<button data-act="use">使う</button>' : ''}<button data-act="drop">捨てる</button></div>`;
  }
  render() {
    const L = this.raid.loadout;
    this.count = L.bag.length;
    this.el.innerHTML = `<div class="sheet"><div><h2>装備</h2>${slots(L.equip, this.sel)}<h2>バッグ ${L.bag.length}/${BAG_SIZE}</h2>${grid(L.bag, BAG_SIZE, this.sel)}</div><div class="detail">${this.detail()}</div></div>`;
  }
  tick() { if (this.raid.loadout.bag.length !== this.count) this.render(); }
}

// ---------- ポーズ / 操作説明 ----------
const KEYS = [['W A S D', '移動'], ['マウス / 矢印', '視点'], ['X', '真後ろを向く'], ['左クリック', '撃つ'], ['右クリック', '狙う'], ['Shift', '走る'], ['Space', 'ジャンプ'], ['C', 'しゃがむ(見つかりにくい)'], ['R', 'リロード'], ['E', '拾う / 長押しで箱を開ける'], ['F', '拾って今すぐ装備'], ['1 / 2', '武器の持ち替え'], ['V', '近接攻撃(不意打ちは強力)'], ['Q', '応急キットを使う'], ['Tab', 'バッグを開く'], ['Esc', '一時停止']];
export function showPause(profile, { inRaid, onResume, onQuit }) {
  const el = $('#pause'); el.hidden = false;
  el.innerHTML = `<div class="sheet"><h2>${inRaid ? '一時停止中' : '操作方法と設定'}</h2>
    <p>物資を漁り、緑の煙が上がる脱出地点で10秒耐えれば、持ち物を持ち帰れます。</p>
    <div class="keysheet">${KEYS.map(([k, t]) => `<kbd>${k}</kbd><span>${t}</span>`).join('')}</div>
    <div class="row"><label>マウス感度 <input type="range" id="sens" min="0.2" max="3" step="0.05" value="${profile.sens}"></label><label>音量 <input type="range" id="vol" min="0" max="1" step="0.05" value="${profile.volume}"></label></div>
    <div class="row"><button class="go" id="resume">${inRaid ? '再開する' : '閉じる'}</button>${inRaid ? '<button id="quit">あきらめる(装備とバッグを失う)</button>' : ''}</div></div>`;
  $('#sens').oninput = (e) => { profile.sens = +e.target.value; };
  $('#vol').oninput = (e) => { profile.volume = +e.target.value; setVolume(profile.volume); };
  el.onchange = () => P.saveProfile(profile);
  $('#resume').onclick = onResume;
  if (inRaid) $('#quit').onclick = onQuit;
}
export const hidePause = () => { $('#pause').hidden = true; };

// ---------- 結果 ----------
export function showResult(r, info, onClose) {
  const el = $('#result'), total = r.gained.reduce((s, x) => s + x.value, 0), m = Math.floor(r.time / 60), s = String(Math.floor(r.time % 60)).padStart(2, '0');
  el.hidden = false; el.className = `overlay ${r.escaped ? 'win' : 'lose'}`;
  el.innerHTML = `<div class="sheet"><h2>${r.escaped ? '脱出成功' : '死亡'}</h2><p>${r.escaped ? '手に入れた物を拠点に持ち帰った。' : '持っていた物はすべて荒野に消えた。倉庫の中身は無事だ。'}${info.unlocked ? `<br><b>危険度 ${info.unlocked}「${DANGER[info.unlocked].name}」が解放された。</b>` : ''}</p>
    <div class="sums"><div><b>${m}:${s}</b><span>滞在時間</span></div><div><b>${r.kills}</b><span>撃破</span></div><div><b>${total}</b><span>${r.escaped ? '戦利品の価値' : '失った戦利品'}</span></div></div>
    ${r.gained.length ? `<div class="grid">${r.gained.map((x) => tile(x)).join('')}</div>` : '<p class="hint">新しく手に入れた物はない。</p>'}
    <div class="row"><button class="go" id="back">拠点に戻る</button></div></div>`;
  bindTips($('.sheet', el), (id) => r.gained.find((x) => x.id === id), () => null);
  $('#back').onclick = () => { el.hidden = true; hideTip(); onClose(); };
  $('#back').focus();
}
