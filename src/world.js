// マップの配置データ・当たり判定・経路探索(描画には依存しない)
// 座標は x, z が -40〜40 の 80m 四方。y が高さ。

export const HALF = 40;
const T = 0.4; // 壁の厚さ

function seeded(a) {
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function createLayout() {
  const rng = seeded(77);
  const boxes = []; // 見える箱
  const props = []; // 箱以外の小物(見た目は view.js)
  const solids = []; // 当たり判定

  const solid = (x, y, z, w, h, d) => solids.push({ x0: x - w / 2, x1: x + w / 2, y0: y, y1: y + h, z0: z - d / 2, z1: z + d / 2 });
  const box = (x, y, z, w, h, d, mat, tint = '#ffffff', o = {}) => {
    boxes.push({ x, y, z, w, h, d, mat, tint });
    if (o.solid !== false) solid(x, y, z, w, h, d);
  };
  const prop = (type, x, z, o = {}) => {
    props.push({ type, x, z, rot: rng() * 6.28, scale: 1, ...o });
    if (o.c) solid(x, o.y ?? 0, z, o.c[0], o.c[1], o.c[2]);
  };

  // axis='x' なら x 方向に伸びる壁。openings: {at, w, win}
  const wall = (axis, cx, cz, len, h, openings, mat, tint, ruin = 0) => {
    const piece = (a, b, y0, y1) => {
      if (b - a < 0.02 || y1 - y0 < 0.02) return;
      const c = (a + b) / 2;
      if (axis === 'x') box(cx + c, y0, cz, b - a, y1 - y0, T, mat, tint);
      else box(cx, y0, cz + c, T, y1 - y0, b - a, mat, tint);
    };
    const full = (a, b) => {
      if (!ruin) return piece(a, b, 0, h);
      const n = Math.max(1, Math.round((b - a) / 1.3));
      for (let i = 0; i < n; i++) piece(a + (b - a) * i / n, a + (b - a) * (i + 1) / n, 0, Math.max(1.0, h * (1 - rng() * ruin)));
    };
    let cur = -len / 2;
    for (const o of [...openings].sort((p, q) => p.at - q.at)) {
      const a = o.at - o.w / 2, b = o.at + o.w / 2;
      full(cur, a);
      if (o.win) { piece(a, b, 0, 1.05); if (!ruin) piece(a, b, 2.1, h); } else if (!ruin && h > 2.6) piece(a, b, 2.5, h);
      cur = b;
    }
    full(cur, len / 2);
  };
  const building = (cx, cz, w, d, h, o) => {
    wall('x', cx, cz - d / 2 + T / 2, w, h, o.n ?? [], o.mat, o.tint, o.ruin);
    wall('x', cx, cz + d / 2 - T / 2, w, h, o.s ?? [], o.mat, o.tint, o.ruin);
    wall('z', cx - w / 2 + T / 2, cz, d - 2 * T, h, o.w ?? [], o.mat, o.tint, o.ruin);
    wall('z', cx + w / 2 - T / 2, cz, d - 2 * T, h, o.e ?? [], o.mat, o.tint, o.ruin);
    for (const [x0, z0, x1, z1] of o.roof ?? []) box(cx + (x0 + x1) / 2, h, cz + (z0 + z1) / 2, x1 - x0, 0.25, z1 - z0, o.roofMat ?? 'concrete', '#a89a86');
    box(cx, 0, cz, w - 0.1, 0.06, d - 0.1, 'concrete', '#8d8272', { solid: false });
  };
  const door = (at, w = 2.2) => ({ at, w });
  const win = (at, w = 1.6) => ({ at, w, win: true });

  // --- 中央: スクラップ要塞(ボス) ---
  building(0, -2, 22, 18, 3.8, {
    mat: 'rust', tint: '#c98f6a', n: [door(-5, 3), win(5, 2)], s: [door(4, 3), win(-5, 2)], e: [door(0, 3)], w: [win(-4, 2), win(4, 2)],
    roof: [[-11, -9, -4, -3], [5, 3, 11, 9]], roofMat: 'rust',
  });
  box(-8, 0, -8, 4, 0.5, 4, 'concrete', '#9b8a78');
  box(-9.2, 0.5, -9.2, 1.2, 2.4, 1.2, 'metal', '#7c3a26');
  box(3, 0, -4, 3, 1.2, 1.2, 'rust', '#b87a55'); box(-3, 0, 1, 1.2, 1.2, 3, 'rust', '#b87a55');
  box(6.5, 0, -8, 1.6, 2.2, 1.6, 'metal', '#6b5f4c'); box(-7.5, 0, 4, 2.4, 1.2, 1.4, 'wood', '#a88660');
  box(1, 0, 3.6, 1.4, 1.2, 1.4, 'wood', '#b08f68');

  // --- 北西: ガソリンスタンド ---
  building(-27, -28, 10, 8, 3.2, { mat: 'plaster', tint: '#c9b48e', s: [door(-2.5), win(1.5, 2.6)], e: [door(0.5)], w: [win(0)], roof: [[-5, -4, 5, 4]] });
  box(-28, 0, -29, 4.5, 1.1, 0.7, 'wood', '#8f6f4e'); box(-31, 0, -30.8, 1.2, 1.9, 0.8, 'metal', '#8a5038');
  box(-25, 3.9, -18, 11, 0.5, 7, 'metal', '#a3472d');
  for (const x of [-29.5, -20.5]) for (const z of [-20.5, -15.5]) box(x, 0, z, 0.4, 3.9, 0.4, 'metal', '#d5c8ae');
  for (const x of [-27, -23]) { box(x, 0, -18, 1.0, 0.2, 3.2, 'concrete', '#b5a892'); box(x, 0.2, -18, 0.7, 1.5, 0.9, 'metal', '#b5452b'); }

  // --- 北東: 崩れたアパート ---
  building(25, -24, 16, 13, 5.5, { mat: 'plaster', tint: '#b8a58c', ruin: 0.55, s: [door(-4), win(0), win(4)], n: [win(-4), door(3)], w: [door(2), win(-3)], e: [win(0), win(4)] });
  wall('z', 25, -26.5, 7, 3.2, [door(0.5)], 'plaster', '#a89a80', 0.4);
  wall('x', 29, -22.8, 7, 3.2, [door(0.5)], 'plaster', '#a89a80', 0.4);
  box(20.5, 0, -28, 2.2, 0.6, 1.2, 'wood', '#7c6650'); box(30, 0, -27.5, 1.2, 1.0, 2.4, 'wood', '#7c6650');
  box(21, 0, -21, 1.8, 0.8, 1.8, 'concrete', '#a3957f');

  // --- 南西: 倉庫 ---
  building(-25, 23, 18, 13, 4.6, {
    mat: 'rust', tint: '#93a39b', n: [door(3, 4)], e: [door(2, 2.4), win(-3)], s: [win(-5), win(3), door(7, 2.2)], w: [win(0, 2)],
    roof: [[-9, -6.5, 1, 6.5], [5, -6.5, 9, 6.5]], roofMat: 'rust',
  });
  for (const x of [-31, -27.6]) { box(x, 0, 24.5, 0.9, 2.6, 6, 'wood', '#9a7c58'); }
  box(-22, 0, 25.5, 2, 1.2, 2, 'wood', '#b1926a'); box(-20, 0, 26, 1.6, 1.0, 1.6, 'wood', '#9c7d58'); box(-22, 1.2, 25.5, 1.2, 1.0, 1.2, 'wood', '#a5865f');

  // --- 南東: コンテナ置き場 ---
  const cont = (x, z, along, tint, y = 0) => box(x, y, z, along ? 6.2 : 2.5, 2.6, along ? 2.5 : 6.2, 'container', tint);
  cont(18, 16, true, '#b5532f'); cont(26, 16, true, '#4d7470'); cont(33, 19, false, '#c29a48');
  cont(16, 23, false, '#54697c'); cont(23, 23, false, '#b5532f'); cont(23, 23, false, '#c29a48', 2.6);
  cont(28.5, 27, true, '#6d7a4a'); cont(19, 31, true, '#4d7470'); cont(29, 33, true, '#b5532f');
  box(20.1, 0, 19.5, 1.2, 1.2, 1.2, 'wood', '#b1926a');

  // --- 外周の目印 ---
  box(-33, 0, 0, 3, 0.6, 3, 'concrete', '#a3957f');
  prop('tower', -33, 0, { rot: 0 });
  solid(-33, 0.6, 0, 1.4, 12, 1.4);
  box(31, 0.5, 1, 2.7, 2.5, 9, 'metal', '#b88a35'); // 焼けたバス
  box(31, 0, 1, 2.4, 0.5, 8, 'metal', '#2e2823');
  prop('watertank', 2, 30, { rot: 0 });
  for (const [x, z] of [[0.4, 28.4], [3.6, 28.4], [0.4, 31.6], [3.6, 31.6]]) box(x, 0, z, 0.3, 5, 0.3, 'metal', '#7c5a42');
  solid(2, 5, 30, 4.4, 3.4, 4.4);
  // 高速道路の残骸
  for (const x of [-9, 3, 13]) box(x, 0, -31, 1.4, 5.4, 1.4, 'concrete', '#b3a48c');
  box(-5, 5.4, -31, 14, 0.8, 7, 'concrete', '#a3957f'); box(10, 5.4, -31, 9, 0.8, 7, 'concrete', '#a3957f');
  box(4, 0, -27.5, 3.4, 0.9, 2, 'concrete', '#9c8e78');

  // --- 車と遮蔽物 ---
  const car = (x, z, along, tint) => prop('car', x, z, { rot: along ? Math.PI / 2 : 0, tint, c: along ? [4.2, 1.35, 1.9] : [1.9, 1.35, 4.2] });
  car(-14, -15, true, '#7d4630'); car(-17, 5, false, '#6e7a72'); car(14, -13, false, '#a08a5c'); car(17, 5, true, '#59656e');
  car(-8, 17, true, '#8f3f2a'); car(8, 21, false, '#6b6454'); car(-33, -10, false, '#7d4630'); car(34, -12, true, '#6e7a72');
  const bar = (x, z, along) => box(x, 0, z, along ? 3 : 0.6, 1.05, along ? 0.6 : 3, 'concrete', '#b9ab93');
  bar(-16, -4, false); bar(-5, 11, true); bar(9, 12, true); bar(16, -3, false); bar(-4, -16, true); bar(8, -17, true);
  bar(-12, 30, false); bar(12, 33, true); bar(-35, 12, true); bar(36, 10, true); bar(-24, 9, true); bar(24, 8, true); bar(-14, -33, false); bar(17, -34, false);

  // 散らばる小物(種固定の乱数なので毎回同じ)
  const clear = (x, z, r) => solids.every((s) => x + r < s.x0 || x - r > s.x1 || z + r < s.z0 || z - r > s.z1);
  const spawns = [[-35, -35], [35, -35], [-35, 35], [35, 35]].map(([x, z]) => ({ x, z }));
  const exits = [
    { name: '東の検問所', x: 36, z: -5 }, { name: '西の送電塔', x: -36, z: 6 },
    { name: '南の給水塔', x: 8, z: 36 }, { name: '北の高架下', x: -4, z: -36.5 },
  ];
  // 漁れる場所。vault は必ず出現、他は毎回ランダムに選ばれる
  const L = (type, x, z) => ({ type, x, z });
  const lootSpots = [
    L('vault', -6.8, -5.2), L('weapon', 8.8, 4.8), L('supply', 9, -5.5),
    L('supply', -24, -30.8), L('med', -30.8, -26), L('supply', -20.5, -12.5), L('weapon', -29.5, -30.8),
    L('weapon', 31.3, -29), L('supply', 19, -25.5), L('med', 31.2, -19.5), L('supply', 23, -29),
    L('weapon', -32.8, 28), L('supply', -29.3, 18.5), L('supply', -24.5, 27.8), L('med', -18, 18.5), L('weapon', -29.3, 27.5),
    L('weapon', 19.5, 27), L('supply', 31, 23), L('supply', 26, 30.2), L('med', 36.5, 24), L('supply', 21.8, 18.6),
    L('supply', 28, -3), L('supply', -30, 2.5), L('weapon', 2, 30), L('supply', 10.5, -29), L('med', -6.5, -28.5),
  ];
  const enemySpots = [
    [-22, -24], [-17, -19], [-30, -14], [20, -18], [28, -20], [22, -32], [12, -24], [-20, 17], [-24, 21], [-12, 24],
    [20, 21.5], [27, 20], [31, 29], [13, 28], [-20, -2], [20, 1], [0, 14], [0, -21], [27, 11], [-28, 11], [5, 25], [-8, -25],
  ].map(([x, z]) => ({ x, z }));
  const guardSpots = [{ x: 6, z: 1 }, { x: -5, z: 4.5 }];
  const bossSpot = { x: -2, z: -5 };

  const keep = [...spawns, ...exits];
  const points = [...lootSpots, ...enemySpots];
  const scatter = (n, type, c, r, extra = () => ({})) => {
    for (let i = 0, tries = 0; i < n && tries < 600; tries++) {
      const x = (rng() * 2 - 1) * 37, z = (rng() * 2 - 1) * 37;
      if (!clear(x, z, r) || keep.some((k) => Math.hypot(k.x - x, k.z - z) < 4.5) || points.some((k) => Math.hypot(k.x - x, k.z - z) < 2.2)) continue;
      if (Math.abs(x) < 12 && z > -12 && z < 8) continue;
      prop(type, x, z, { c, ...extra() });
      i++;
    }
  };
  scatter(12, 'tree', [0.45, 4, 0.45], 1.6, () => ({ scale: 0.8 + rng() * 0.6 }));
  scatter(13, 'rock', [1.5, 1.1, 1.5], 1.9, () => ({ scale: 0.9 + rng() * 0.3 }));
  scatter(14, 'barrel', [0.62, 1.0, 0.62], 1.3, () => ({ tint: ['#a3472d', '#59706a', '#b08a3c'][Math.floor(rng() * 3)] }));
  scatter(9, 'tires', [0.95, 0.75, 0.95], 1.3);
  scatter(70, 'grass', null, 0.4, () => ({ scale: 0.6 + rng() * 0.8 }));
  scatter(45, 'debris', null, 0.4, () => ({ scale: 0.6 + rng() }));

  // 外壁
  const W = HALF * 2 + 4;
  solid(0, 0, -HALF - 1, W, 14, 2); solid(0, 0, HALF + 1, W, 14, 2);
  solid(-HALF - 1, 0, 0, 2, 14, W); solid(HALF + 1, 0, 0, 2, 14, W);

  return { boxes, props, solids, spawns, exits, lootSpots, enemySpots, guardSpots, bossSpot };
}

// 光線と箱の交差。当たらなければ -1。当たった面の軸は rayBox.axis に入る
export function rayBox(o, d, b, max) {
  let t0 = 0, t1 = max, axis = -1;
  for (let i = 0; i < 3; i++) {
    const oi = i === 0 ? o.x : i === 1 ? o.y : o.z;
    const di = i === 0 ? d.x : i === 1 ? d.y : d.z;
    const lo = i === 0 ? b.x0 : i === 1 ? b.y0 : b.z0;
    const hi = i === 0 ? b.x1 : i === 1 ? b.y1 : b.z1;
    if (Math.abs(di) < 1e-9) { if (oi < lo || oi > hi) return -1; continue; }
    let a = (lo - oi) / di, c = (hi - oi) / di;
    if (a > c) { const t = a; a = c; c = t; }
    if (a > t0) { t0 = a; axis = i; }
    if (c < t1) t1 = c;
    if (t0 > t1) return -1;
  }
  rayBox.axis = axis;
  return t0;
}

export class Physics {
  constructor(solids) { this.solids = solids; }

  // 戻り値 {t, axis} 地面(y=0)も含む。axis: 0=x 1=y 2=z -1=なし
  ray(o, d, max) {
    let t = max, axis = -1;
    if (d.y < -1e-6) { const g = -o.y / d.y; if (g >= 0 && g < t) { t = g; axis = 1; } }
    for (const s of this.solids) {
      const h = rayBox(o, d, s, t);
      if (h >= 0 && h < t) { t = h; axis = rayBox.axis; }
    }
    return { t, axis };
  }
  los(a, b) {
    const dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
    const len = Math.hypot(dx, dy, dz);
    if (len < 1e-4) return true;
    const d = { x: dx / len, y: dy / len, z: dz / len };
    for (const s of this.solids) if (rayBox(a, d, s, len) >= 0) return false;
    return true;
  }
  overlaps(x, y, z, r, h) {
    for (const s of this.solids) if (x + r > s.x0 && x - r < s.x1 && z + r > s.z0 && z - r < s.z1 && y + h > s.y0 && y < s.y1) return s;
    return null;
  }
  // 物体を動かして壁で止める。接地していれば true。p は足元の位置、v は速度
  move(p, v, dt, r, h, grounded) {
    const STEP = 0.55, E = 0.001;
    for (const ax of ['x', 'z']) {
      p[ax] += v[ax] * dt;
      for (let n = 0; n < 4; n++) {
        const s = this.overlaps(p.x, p.y + E, p.z, r, h - E);
        if (!s) break;
        if (grounded && s.y1 - p.y <= STEP && !this.overlaps(p.x, s.y1 + E, p.z, r, h - E)) { p.y = s.y1; break; }
        p[ax] = v[ax] > 0 ? s[`${ax}0`] - r - E : s[`${ax}1`] + r + E;
      }
    }
    p.y += v.y * dt;
    let land = false;
    if (p.y <= 0) { p.y = 0; land = true; }
    const s = this.overlaps(p.x, p.y, p.z, r, h);
    if (s) {
      if (v.y <= 0) { p.y = s.y1; land = true; } else p.y = s.y0 - h - E;
      v.y = 0;
    }
    if (land) v.y = 0;
    return land;
  }
}

// 1m マスの経路探索
export class NavGrid {
  constructor(solids, r = 0.42) {
    this.n = HALF * 2;
    this.blocked = new Uint8Array(this.n * this.n);
    for (const s of solids) {
      if (s.y0 > 1.8 || s.y1 < 0.45) continue;
      for (let j = this.cell(s.z0 - r); j <= this.cell(s.z1 + r); j++)
        for (let i = this.cell(s.x0 - r); i <= this.cell(s.x1 + r); i++) {
          const x = i - HALF + 0.5, z = j - HALF + 0.5;
          if (x > s.x0 - r && x < s.x1 + r && z > s.z0 - r && z < s.z1 + r) this.blocked[j * this.n + i] = 1;
        }
    }
  }
  cell(v) { return Math.max(0, Math.min(this.n - 1, Math.floor(v + HALF))); }
  free(x, z) { return Math.abs(x) < HALF && Math.abs(z) < HALF && !this.blocked[this.cell(z) * this.n + this.cell(x)]; }
  nearest(x, z) {
    const ci = this.cell(x), cj = this.cell(z);
    let best = -1, bd = 1e9;
    for (let R = 0; R <= 6 && best < 0; R++)
      for (let j = Math.max(0, cj - R); j <= Math.min(this.n - 1, cj + R); j++)
        for (let i = Math.max(0, ci - R); i <= Math.min(this.n - 1, ci + R); i++) {
          if (this.blocked[j * this.n + i]) continue;
          const d = Math.hypot(i - HALF + 0.5 - x, j - HALF + 0.5 - z);
          if (d < bd) { bd = d; best = j * this.n + i; }
        }
    return best;
  }
  straight(a, b) {
    const len = Math.hypot(b.x - a.x, b.z - a.z), n = Math.ceil(len / 0.3);
    for (let i = 1; i <= n; i++) if (!this.free(a.x + (b.x - a.x) * i / n, a.z + (b.z - a.z) * i / n)) return false;
    return true;
  }
  path(a, b) {
    const n = this.n, start = this.nearest(a.x, a.z), goal = this.nearest(b.x, b.z);
    if (start < 0 || goal < 0) return null;
    const g = new Float32Array(n * n).fill(Infinity), from = new Int32Array(n * n).fill(-1), done = new Uint8Array(n * n);
    const gi = goal % n, gj = (goal / n) | 0;
    const heur = (c) => { const dx = Math.abs(c % n - gi), dy = Math.abs(((c / n) | 0) - gj); return Math.max(dx, dy) + 0.414 * Math.min(dx, dy); };
    const heap = [[heur(start), start]];
    const push = (e) => { let i = heap.push(e) - 1; while (i) { const p = (i - 1) >> 1; if (heap[p][0] <= heap[i][0]) break; [heap[p], heap[i]] = [heap[i], heap[p]]; i = p; } };
    const pop = () => {
      const top = heap[0], last = heap.pop();
      if (heap.length) {
        heap[0] = last;
        for (let i = 0; ;) {
          let c = i * 2 + 1;
          if (c >= heap.length) break;
          if (c + 1 < heap.length && heap[c + 1][0] < heap[c][0]) c++;
          if (heap[i][0] <= heap[c][0]) break;
          [heap[c], heap[i]] = [heap[i], heap[c]]; i = c;
        }
      }
      return top[1];
    };
    g[start] = 0;
    while (heap.length) {
      const c = pop();
      if (c === goal) {
        const out = [];
        for (let k = c; k !== -1; k = from[k]) out.push({ x: k % n - HALF + 0.5, z: ((k / n) | 0) - HALF + 0.5 });
        return out.reverse();
      }
      if (done[c]) continue;
      done[c] = 1;
      const i = c % n, j = (c / n) | 0;
      for (let dj = -1; dj <= 1; dj++) for (let di = -1; di <= 1; di++) {
        if (!di && !dj) continue;
        const ni = i + di, nj = j + dj;
        if (ni < 0 || nj < 0 || ni >= n || nj >= n) continue;
        const k = nj * n + ni;
        if (this.blocked[k] || done[k]) continue;
        if (di && dj && (this.blocked[j * n + ni] || this.blocked[nj * n + i])) continue;
        const ng = g[c] + (di && dj ? 1.414 : 1);
        if (ng < g[k]) { g[k] = ng; from[k] = c; push([ng + heur(k), k]); }
      }
    }
    return null;
  }
}
