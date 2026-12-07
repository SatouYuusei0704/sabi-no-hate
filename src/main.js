// 起動・入力・画面の切り替え・メインループ
import * as THREE from 'three';
import { createLayout } from './world.js';
import { buildWorld, Effects } from './view.js';
import { loadProfile, saveProfile, makeLoadout, settle } from './profile.js';
import { Raid } from './raid.js';
import { Hud } from './hud.js';
import { $, BaseScreen, BagScreen, showPause, hidePause, showResult } from './ui.js';
import { unlockAudio } from './audio.js';

const canvas = $('#game'), profile = loadProfile();

// ---------- 描画 ----------
const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
renderer.setPixelRatio(Math.min(devicePixelRatio, 1.5));
renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFSoftShadowMap;
renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = 0.95;
renderer.autoClear = false;
const scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(75, 1, 0.05, 400);
const layout = createLayout(), { sky } = buildWorld(scene, layout), fx = new Effects(scene);

// 手元の武器は別シーンで重ねて描く(壁にめり込んで見えないように)
const view = { scene: new THREE.Scene(), camera: new THREE.PerspectiveCamera(58, 1, 0.01, 10) };
view.scene.add(new THREE.HemisphereLight('#e6d3bd', '#8a6544', 2.2));
const vl = new THREE.DirectionalLight('#ffd3a0', 2.6); vl.position.set(-2, 3, 1); view.scene.add(vl);
{
  const c = document.createElement('canvas'); c.width = c.height = 64;
  const g = c.getContext('2d'), r = g.createRadialGradient(32, 32, 1, 32, 32, 32);
  r.addColorStop(0, '#fff'); r.addColorStop(0.25, '#ffd98a'); r.addColorStop(1, '#ff7a1a00'); g.fillStyle = r;
  g.beginPath(); for (let i = 0; i < 14; i++) { const a = i / 14 * 6.283, l = i % 2 ? 12 : 32; g.lineTo(32 + Math.cos(a) * l, 32 + Math.sin(a) * l); } g.fill();
  view.flash = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), blending: THREE.AdditiveBlending, depthWrite: false, transparent: true }));
  view.flash.visible = false; view.scene.add(view.flash);
}
function resize() {
  const w = innerWidth || 1, h = innerHeight || 1;
  renderer.setSize(w, h, false);
  for (const c of [camera, view.camera]) { c.aspect = w / h; c.updateProjectionMatrix(); }
  fx.points.material.uniforms.h.value = h * renderer.getPixelRatio() * 0.65;
}
addEventListener('resize', resize); resize();

// ---------- 入力 ----------
const keys = new Set(), pressed = new Set(), buttons = new Set();
let mdx = 0, mdy = 0, clicked = false, wheeled = false;
const input = {
  down: (c) => keys.has(c), hit: (c) => pressed.has(c), button: (b) => buttons.has(b), click: () => clicked, wheel: () => wheeled,
  mouse: () => [mdx, mdy], get sens() { return profile.sens; },
};
const endFrame = () => { pressed.clear(); clicked = wheeled = false; mdx = mdy = 0; };
const releaseAll = () => { keys.clear(); buttons.clear(); endFrame(); };

// ---------- 進行 ----------
let raid = null, paused = false, freeLook = false;
const hud = new Hud(layout, camera), bag = new BagScreen();
const base = new BaseScreen(profile, deploy, () => showPause(profile, { inRaid: false, onResume: hidePause }));
const playing = () => raid && !raid.ended && !paused;

async function lock() {
  if (document.pointerLockElement) return;
  try {
    // OSのマウス加速を通さない入力。対応していない環境では通常の固定にする
    try { await canvas.requestPointerLock({ unadjustedMovement: true }); } catch (e) { if (e.name !== 'NotSupportedError') throw e; await canvas.requestPointerLock(); }
    if (document.pointerLockElement) freeLook = false;
  } catch { useFreeLook(); }
}
// マウスを固定できない環境(アプリ内の表示枠など)では、動かした分だけ視点を動かす。勝手には回さない
let freeLookTold = false, reentered = false, lastMove = 0;
function useFreeLook() {
  if (!playing() || raid.bagOpen) return;
  freeLook = true;
  if (!freeLookTold) { freeLookTold = true; hud.note('この画面ではマウスを固定できません。[X] で真後ろ、矢印キーで視点移動', 7); }
}
function adjustLook(dt) {
  if (raid.bagOpen) return;
  if (freeLook && !document.pointerLockElement) {
    // 速く振ると大きく、ゆっくり動かすと細かく回る。狭い画面でも振り向けて、ゆっくり戻せば続けて回れる
    const speed = Math.hypot(mdx, mdy) / dt, gain = 1.3 + 3.2 * Math.min(1, Math.max(0, (speed - 400) / 1600));
    mdx *= gain; mdy *= Math.min(gain, 1.8);
  }
  mdx += ((keys.has('ArrowRight') ? 1 : 0) - (keys.has('ArrowLeft') ? 1 : 0)) * 1800 * dt / profile.sens;
  mdy += ((keys.has('ArrowDown') ? 1 : 0) - (keys.has('ArrowUp') ? 1 : 0)) * 1000 * dt / profile.sens;
}
function unlock() { freeLook = false; if (document.pointerLockElement) document.exitPointerLock(); }

function deploy() {
  unlockAudio(profile.volume);
  base.hide(); releaseAll(); paused = false;
  raid = new Raid({ scene, view, layout, fx, hud }, profile.danger, makeLoadout(profile), finish);
  hud.show(raid, () => setBag(false));
  lock();
}
function finish(result) {
  setBag(false, false); hidePause(); unlock(); hud.hide();
  const info = settle(profile, result);
  if (!saveProfile(profile)) console.warn('セーブできませんでした');
  showResult(result, info, () => { raid.dispose(); raid = null; base.sel = null; base.show(); });
}
function setBag(open, relock = true) {
  if (!raid || raid.bagOpen === open) return;
  raid.bagOpen = open; releaseAll();
  if (open) { bag.open(raid); unlock(); } else { bag.close(); if (relock) lock(); }
}
function pause() {
  if (!playing()) return;
  setBag(false, false); paused = true; releaseAll(); unlock();
  showPause(profile, {
    inRaid: true,
    onResume: () => { hidePause(); paused = false; unlockAudio(profile.volume); lock(); },
    onQuit: () => { paused = false; raid.end(false); },
  });
}

addEventListener('keydown', (e) => {
  if (!playing()) return;
  if (e.code === 'Tab' || e.code === 'Space' || e.code.startsWith('Alt')) e.preventDefault();
  if (e.repeat) return;
  if (e.code === 'Tab') { if (!raid.player.dead) setBag(!raid.bagOpen); return; }
  if (e.code === 'Escape') { if (raid.bagOpen) setBag(false); else pause(); return; }
  keys.add(e.code); pressed.add(e.code);
});
addEventListener('keyup', (e) => keys.delete(e.code));
addEventListener('mousedown', (e) => {
  if (!playing() || raid.bagOpen) return;
  if (!document.pointerLockElement) lock();
  buttons.add(e.button); if (e.button === 0) clicked = true;
});
addEventListener('mouseup', (e) => buttons.delete(e.button));
addEventListener('mousemove', (e) => {
  if (reentered && !document.pointerLockElement) { reentered = false; return; } // 画面外から戻った瞬間に視点が飛ばないように
  if (playing() && (document.pointerLockElement || freeLook)) {
    // ブラウザがまれに送る異常な大ジャンプを1回だけ無視する
    const m = Math.hypot(e.movementX, e.movementY), spike = m > 400 && lastMove < 40;
    lastMove = m;
    if (!spike) { mdx += e.movementX; mdy += e.movementY; }
  }
});
document.documentElement.addEventListener('mouseleave', () => { reentered = true; });
document.addEventListener('pointerlockerror', useFreeLook);
addEventListener('wheel', () => { wheeled = true; }, { passive: true });
canvas.addEventListener('contextmenu', (e) => e.preventDefault());
document.addEventListener('pointerlockchange', () => { if (!document.pointerLockElement && playing() && !raid.bagOpen && !freeLook) pause(); });
addEventListener('blur', () => { releaseAll(); pause(); });

// ---------- ループ ----------
let last = performance.now(), idle = 0;
function step(dt) {
  if (playing()) { adjustLook(dt); raid.update(dt, input); if (raid.bagOpen) bag.tick(); }
  endFrame();
  if (!paused) fx.update(dt);
}
function draw(dt) {
  if (raid) {
    raid.player.pose(paused ? 0 : dt, camera);
    if (!raid.ended) hud.update(paused ? 0 : dt);
  } else { // 拠点の背景
    idle += dt * 0.03;
    camera.fov = 60; camera.updateProjectionMatrix();
    camera.position.set(Math.sin(idle) * 33, 8, Math.cos(idle) * 33); camera.lookAt(0, 2, 0);
  }
  sky.position.copy(camera.position);
  renderer.clear(); renderer.render(scene, camera);
  if (raid && !raid.ended) { renderer.clearDepth(); renderer.render(view.scene, view.camera); }
}
renderer.setAnimationLoop(() => {
  const now = performance.now(), dt = Math.min(0.05, (now - last) / 1000); last = now;
  step(dt); draw(dt);
});

base.show();
// 動作確認用。ブラウザの開発者ツールから状態を見られる
window.__game = { get raid() { return raid; }, get paused() { return paused; }, set paused(v) { paused = v; }, profile, base, input, keys, pressed, buttons, step, draw, deploy, hidePause, renderer, camera, click: () => { clicked = true; } };
