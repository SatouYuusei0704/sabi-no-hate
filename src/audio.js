// 効果音。音声ファイルは使わず WebAudio で合成する
let ctx, master, noiseBuf, wind;

export function unlockAudio(volume) {
  if (!ctx) {
    try {
      ctx = new AudioContext();
      master = ctx.createGain(); master.connect(ctx.destination);
      noiseBuf = ctx.createBuffer(1, ctx.sampleRate * 2, ctx.sampleRate);
      const d = noiseBuf.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
      const s = ctx.createBufferSource(); s.buffer = noiseBuf; s.loop = true;
      const f = ctx.createBiquadFilter(); f.type = 'bandpass'; f.frequency.value = 320; f.Q.value = 0.7;
      const lfo = ctx.createOscillator(), lg = ctx.createGain(); lfo.frequency.value = 0.13; lg.gain.value = 140; lfo.connect(lg).connect(f.frequency); lfo.start();
      wind = ctx.createGain(); wind.gain.value = 0; s.connect(f).connect(wind).connect(master); s.start();
    } catch { ctx = null; return; }
  }
  if (ctx.state === 'suspended') ctx.resume().catch(() => {});
  setVolume(volume);
}
export function setVolume(v) { if (ctx) master.gain.value = v; }
export function setWind(v) { if (ctx) wind.gain.setTargetAtTime(v, ctx.currentTime, 1); }

function out(gain, pan) {
  const g = ctx.createGain(), p = ctx.createStereoPanner(); g.gain.value = gain; p.pan.value = Math.max(-1, Math.min(1, pan)); g.connect(p).connect(master); return g;
}
function burst(dest, { f0, f1, dur, gain = 1, type = 'lowpass', q = 0.7, delay = 0 }) {
  const t = ctx.currentTime + delay, s = ctx.createBufferSource(), f = ctx.createBiquadFilter(), g = ctx.createGain();
  s.buffer = noiseBuf; f.type = type; f.Q.value = q; f.frequency.setValueAtTime(f0, t); f.frequency.exponentialRampToValueAtTime(f1, t + dur);
  g.gain.setValueAtTime(gain, t); g.gain.exponentialRampToValueAtTime(0.001, t + dur);
  s.connect(f).connect(g).connect(dest); s.start(t, Math.random()); s.stop(t + dur);
}
function tone(dest, { f0, f1 = f0, dur, gain = 0.3, type = 'sine', delay = 0 }) {
  const t = ctx.currentTime + delay, o = ctx.createOscillator(), g = ctx.createGain();
  o.type = type; o.frequency.setValueAtTime(f0, t); o.frequency.exponentialRampToValueAtTime(f1, t + dur);
  g.gain.setValueAtTime(0.0001, t); g.gain.linearRampToValueAtTime(gain, t + 0.005); g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  o.connect(g).connect(dest); o.start(t); o.stop(t + dur);
}
const GUN = { pistol: [3200, 0.16, 170], smg: [3800, 0.11, 200], rifle: [2900, 0.2, 130], shotgun: [1700, 0.38, 85], sniper: [2300, 0.6, 75] };

const SFX = {
  shot: (d, t) => { const [f, dur, low] = GUN[t]; burst(d, { f0: f, f1: 250, dur, gain: 0.75 }); tone(d, { f0: low, f1: 38, dur: dur * 0.8, gain: 0.65 }); burst(d, { f0: 900, f1: 180, dur: dur * 3, gain: 0.13 }); },
  hit: (d) => tone(d, { f0: 1500, f1: 1100, dur: 0.05, gain: 0.16, type: 'square' }),
  crit: (d) => { tone(d, { f0: 2300, f1: 1700, dur: 0.08, gain: 0.2, type: 'square' }); },
  kill: (d) => { tone(d, { f0: 620, dur: 0.09, gain: 0.25, type: 'triangle' }); tone(d, { f0: 930, dur: 0.16, gain: 0.25, type: 'triangle', delay: 0.07 }); },
  hurt: (d) => { burst(d, { f0: 700, f1: 120, dur: 0.18, gain: 0.8 }); tone(d, { f0: 140, f1: 60, dur: 0.15, gain: 0.5 }); },
  empty: (d) => burst(d, { f0: 4000, f1: 2500, dur: 0.03, gain: 0.3, type: 'bandpass' }),
  reload: (d) => { burst(d, { f0: 2200, f1: 1200, dur: 0.05, gain: 0.45, type: 'bandpass', q: 3 }); burst(d, { f0: 1500, f1: 900, dur: 0.06, gain: 0.45, type: 'bandpass', q: 3, delay: 0.12 }); },
  reloaded: (d) => { burst(d, { f0: 2800, f1: 1500, dur: 0.05, gain: 0.5, type: 'bandpass', q: 3 }); burst(d, { f0: 3600, f1: 2000, dur: 0.04, gain: 0.5, type: 'bandpass', q: 3, delay: 0.09 }); },
  drop: (d, r) => { for (let i = 0; i <= r; i++) tone(d, { f0: 520 * 1.26 ** i, dur: 0.25 + r * 0.08, gain: 0.1 + r * 0.025, type: 'triangle', delay: i * 0.07 }); },
  pickup: (d) => { burst(d, { f0: 1800, f1: 700, dur: 0.07, gain: 0.3 }); tone(d, { f0: 740, f1: 990, dur: 0.09, gain: 0.15, type: 'triangle' }); },
  open: (d) => { burst(d, { f0: 500, f1: 1400, dur: 0.22, gain: 0.45, type: 'bandpass', q: 5 }); burst(d, { f0: 300, f1: 90, dur: 0.15, gain: 0.8, delay: 0.16 }); },
  step: (d) => burst(d, { f0: 520 + Math.random() * 250, f1: 160, dur: 0.09, gain: 0.22 }),
  alert: (d) => { tone(d, { f0: 230, f1: 320, dur: 0.12, gain: 0.3, type: 'sawtooth' }); tone(d, { f0: 190, f1: 130, dur: 0.16, gain: 0.26, type: 'sawtooth', delay: 0.11 }); },
  growl: (d) => { tone(d, { f0: 115, f1: 62, dur: 0.6, gain: 0.5, type: 'sawtooth' }); burst(d, { f0: 480, f1: 170, dur: 0.5, gain: 0.45, type: 'bandpass', q: 4 }); },
  swing: (d) => burst(d, { f0: 500, f1: 1700, dur: 0.14, gain: 0.35, type: 'bandpass', q: 2 }),
  heal: (d) => { tone(d, { f0: 440, f1: 880, dur: 0.3, gain: 0.18 }); },
  boom: (d) => { burst(d, { f0: 1100, f1: 60, dur: 0.7, gain: 1 }); tone(d, { f0: 90, f1: 28, dur: 0.5, gain: 0.8 }); },
  siren: (d) => { for (let i = 0; i < 3; i++) tone(d, { f0: 360, f1: 620, dur: 0.5, gain: 0.14, type: 'sawtooth', delay: i * 0.55 }); },
  beep: (d) => tone(d, { f0: 980, dur: 0.08, gain: 0.14, type: 'square' }),
  win: (d) => [392, 494, 587, 784].forEach((f, i) => tone(d, { f0: f, dur: 0.5, gain: 0.2, type: 'triangle', delay: i * 0.12 })),
  lose: (d) => [330, 262, 196].forEach((f, i) => tone(d, { f0: f, f1: f * 0.94, dur: 0.7, gain: 0.25, type: 'triangle', delay: i * 0.25 })),
  click: (d) => burst(d, { f0: 2600, f1: 1600, dur: 0.03, gain: 0.22, type: 'bandpass' }),
};
export function sfx(name, arg, gain = 1, pan = 0) {
  if (!ctx || ctx.state !== 'running' || gain < 0.02) return;
  SFX[name](out(gain, pan), arg);
}
