import * as THREE from './vendor/three-bundle.min.js';
import { makeQuestion, makeMemory } from './questions.js';

// =====================================================================
// Outils
// =====================================================================
const $ = id => document.getElementById(id);
const clamp = (v, a, b) => v < a ? a : v > b ? b : v;
const lerp = (a, b, t) => a + (b - a) * t;
const rnd = (a, b) => a + Math.random() * (b - a);
const damp = (a, b, k, dt) => lerp(a, b, 1 - Math.exp(-k * dt));
function seeded(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const isTouch = matchMedia('(pointer: coarse)').matches;

// =====================================================================
// Sauvegarde
// =====================================================================
const save = { unlocked: 1, best: {}, stars: {}, sound: true, diff: 1, quality: isTouch ? 1 : 2 };
try { const s = JSON.parse(localStorage.getItem('recre-rider-3d') || 'null'); if (s) Object.assign(save, s); } catch (e) { }
const store = () => { try { localStorage.setItem('recre-rider-3d', JSON.stringify(save)); } catch (e) { } };

// =====================================================================
// Son (synthétisé)
// =====================================================================
let ac = null, wind = null;
function audio() {
  if (!ac) {
    try {
      ac = new (window.AudioContext || window.webkitAudioContext)();
      const len = ac.sampleRate * 2, buf = ac.createBuffer(1, len, ac.sampleRate), d = buf.getChannelData(0);
      let last = 0; for (let i = 0; i < len; i++) { last = (last + .02 * (Math.random() * 2 - 1)) / 1.02; d[i] = last * 3.5; }
      const src = ac.createBufferSource(); src.buffer = buf; src.loop = true;
      const f = ac.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = 500;
      const g = ac.createGain(); g.gain.value = 0;
      src.connect(f).connect(g).connect(ac.destination); src.start();
      wind = { g, f };
    } catch (e) { ac = null; }
  }
  if (ac && ac.state === 'suspended') ac.resume().catch(() => { });
}
function beep(f, d = .12, type = 'square', v = .08, f2 = null, delay = 0) {
  if (!save.sound || !ac) return;
  const t = ac.currentTime + delay, o = ac.createOscillator(), g = ac.createGain();
  o.type = type; o.frequency.setValueAtTime(f, t); if (f2) o.frequency.exponentialRampToValueAtTime(f2, t + d);
  g.gain.setValueAtTime(v, t); g.gain.exponentialRampToValueAtTime(.0001, t + d);
  o.connect(g).connect(ac.destination); o.start(t); o.stop(t + d + .02);
}
const sfx = {
  kick: () => beep(170, .1, 'square', .09, 60),
  hit: () => { beep(320, .08, 'sawtooth', .1, 90); beep(80, .25, 'triangle', .16, 35, .03); },
  crash: () => { beep(140, .4, 'sawtooth', .12, 40); beep(60, .3, 'triangle', .14, 30, .05); },
  candy: () => beep(880, .07, 'square', .045, 1320),
  power: () => { beep(520, .1, 'square', .06, 1040); beep(780, .12, 'square', .06, 1560, .08); },
  good: () => [660, 880, 1320].forEach((f, i) => beep(f, .12, 'triangle', .09, null, i * .07)),
  bad: () => { beep(300, .25, 'sawtooth', .08, 120); },
  bell: () => { for (let i = 0; i < 6; i++) beep(i % 2 ? 1180 : 1240, .09, 'triangle', .09, null, i * .09); },
  tick: () => beep(660, .12, 'square', .07),
  go: () => beep(990, .3, 'square', .08),
  slip: () => beep(400, .25, 'sine', .07, 200),
  jump: () => beep(300, .2, 'triangle', .08, 700),
  land: () => beep(110, .12, 'triangle', .12, 60),
  near: () => beep(1200, .05, 'sine', .05, 1500),
  memo: () => [523, 659, 784].forEach((f, i) => beep(f, .1, 'sine', .07, null, i * .12)),
  honk: () => { beep(330, .3, 'square', .05); beep(415, .3, 'square', .05); },
  win: () => [523, 659, 784, 1046].forEach((f, i) => beep(f, .16, 'square', .07, null, i * .12)),
};

// =====================================================================
// Contenu : parcours, difficultés, personnages
// =====================================================================
const LEVELS = [
  { name: "Rue de l'École", desc: 'Quartier calme, soleil doré', len: 1000, sun: [9, 205], hills: .6, curve: 3, theme: 'day', gates: 4, dens: 1, w: { cone: 3, bin: 2, puddle: 2, dog: 1, ball: 1, ramp: 2, car: 1 } },
  { name: 'Allée du Parc', desc: 'Virages, flaques et chiens', len: 1300, sun: [24, 160], hills: 1.8, curve: 7, theme: 'park', gates: 5, dens: 1.2, w: { cone: 2, bin: 1, puddle: 4, dog: 3, ball: 2, ramp: 3, car: 1 } },
  { name: 'La Grande Côte', desc: 'De nuit, ça monte et ça descend', len: 1600, sun: [-3, 235], hills: 5, curve: 9, theme: 'night', gates: 6, dens: 1.4, w: { cone: 3, bin: 3, puddle: 2, dog: 2, ball: 2, ramp: 3, car: 3 } },
];
const DIFFS = [
  { name: 'Facile', tier: 0, ai: [10.6, 11.8], aggr: .25, reveal: 130, aiSmart: .45, penalty: 0 },
  { name: 'Normal', tier: 1, ai: [11.4, 12.8], aggr: .5, reveal: 105, aiSmart: .62, penalty: 0 },
  { name: 'Cerveau en feu', tier: 2, ai: [12.2, 13.7], aggr: .85, reveal: 80, aiSmart: .8, penalty: 1 },
];
const RIVALS = [
  { name: 'Lina', shirt: 0xf2c94c, shorts: 0x2d3a6a, hair: 0x6b3a1f, tail: 1, bag: 0x5b6bd6, bike: 0xe8742c, skin: 0xe9b48a },
  { name: 'Tom', shirt: 0xf4ecd6, shorts: 0x3a5f8a, hair: 0x2a1a14, tail: 0, bag: 0xd9483a, bike: 0x4fb0c6, skin: 0xc68c5e },
  { name: 'Sami', shirt: 0xd9583a, shorts: 0x5a4a3a, hair: 0x1a1210, tail: 0, bag: 0x2f8f8a, bike: 0x8ac926, skin: 0x8d5a3b },
  { name: 'Jade', shirt: 0x7a8fe0, shorts: 0x22263f, hair: 0x1a1420, tail: -1, bag: 0xf2c94c, bike: 0xc75bd6, skin: 0xf0c8a0 },
  { name: 'Noé', shirt: 0x4fae6a, shorts: 0x6a5a48, hair: 0xd9a95a, tail: 0, bag: 0x8a4a2a, bike: 0xf2c94c, skin: 0xe2a77c },
];
const PLAYER = { name: 'Toi', shirt: 0xffffff, shorts: 0x1f2a5a, hair: 0x3a2416, tail: 0, bag: 0xd9532a, bike: 0xff5a2c, skin: 0xd99a6c };

// =====================================================================
// Rendu
// =====================================================================
const canvas = $('gl');
const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
renderer.outputColorSpace = THREE.SRGBColorSpace;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1;
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(62, 1, .1, 1500);
const pmrem = new THREE.PMREMGenerator(renderer);

const hemi = new THREE.HemisphereLight(0xbfd8ff, 0x4a5a3a, .8); scene.add(hemi);
const sun = new THREE.DirectionalLight(0xffe0b0, 2.6);
sun.castShadow = true; sun.shadow.bias = -.0004; sun.shadow.normalBias = .03;
const SC = sun.shadow.camera; SC.left = -26; SC.right = 26; SC.top = 26; SC.bottom = -26; SC.near = 1; SC.far = 140;
scene.add(sun, sun.target);
const lampLights = [0, 1, 2, 3].map(() => { const l = new THREE.PointLight(0xffc880, 0, 24, 1.6); scene.add(l); return l; });
const headlight = new THREE.SpotLight(0xfff2d0, 0, 45, .55, .5, 1.2); scene.add(headlight, headlight.target);
const sky = new THREE.Sky(); sky.scale.setScalar(1200); scene.add(sky);
const skyU = sky.material.uniforms;
scene.fog = new THREE.Fog(0xd8b48a, 70, 330);


function applyQuality() {
  const q = save.quality; // 0 basse, 1 normale, 2 haute
  renderer.setPixelRatio(Math.min(devicePixelRatio || 1, q === 2 ? 2 : q === 1 ? 1.5 : 1));
  renderer.shadowMap.enabled = q > 0;
  const ms = q === 2 ? 2048 : 1024;
  if (sun.shadow.mapSize.x !== ms) { sun.shadow.mapSize.set(ms, ms); if (sun.shadow.map) { sun.shadow.map.dispose(); sun.shadow.map = null; } }
  scene.traverse(o => { if (o.material) { const m = Array.isArray(o.material) ? o.material : [o.material]; m.forEach(x => x.needsUpdate = true); } });
  resize();
  $('qBtn').textContent = 'Qualité : ' + ['basse', 'normale', 'haute'][q];
}
function resize() {
  const r = $('app').getBoundingClientRect();
  renderer.setSize(r.width, r.height, false);
  camera.aspect = r.width / r.height; camera.updateProjectionMatrix();

}
addEventListener('resize', resize);

// =====================================================================
// Textures dessinées
// =====================================================================
function canvasTex(w, h, draw, repeat = true) {
  const c = document.createElement('canvas'); c.width = w; c.height = h;
  draw(c.getContext('2d'), w, h);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace;
  if (repeat) { t.wrapS = t.wrapT = THREE.RepeatWrapping; }
  t.anisotropy = Math.min(8, renderer.capabilities.getMaxAnisotropy());
  return t;
}
function noise(g, w, h, n, cols, size = 2) { for (let i = 0; i < n; i++) { g.fillStyle = cols[i % cols.length]; g.fillRect(Math.random() * w, Math.random() * h, size * Math.random() + .5, size * Math.random() + .5); } }
const TEX = {};
function makeTextures() {
  // route : 12 m de large, motif de 12 m de long (512 px = 12 m)
  TEX.road = canvasTex(512, 512, (g, w, h) => {
    g.fillStyle = '#5a5b63'; g.fillRect(0, 0, w, h);
    noise(g, w, h, 9000, ['#4c4d55', '#66676f', '#55565e', '#707178', '#45464d'], 2.2);
    for (let i = 0; i < 8; i++) { g.strokeStyle = 'rgba(30,30,36,.35)'; g.lineWidth = 1 + Math.random() * 2; g.beginPath(); let x = Math.random() * w, y = Math.random() * h; g.moveTo(x, y); for (let k = 0; k < 6; k++) { x += rnd(-30, 30); y += rnd(-20, 40); g.lineTo(x, y); } g.stroke(); }
    g.fillStyle = 'rgba(40,40,46,.25)'; g.fillRect(w * .2, 0, w * .12, h); g.fillRect(w * .68, 0, w * .12, h);
    g.fillStyle = '#ece6d6'; g.fillRect(10, 0, 9, h); g.fillRect(w - 19, 0, 9, h);
    g.fillStyle = '#f2c94c'; g.fillRect(w / 2 - 5, 0, 10, h * .42);
  });
  TEX.side = canvasTex(256, 256, (g, w, h) => {
    g.fillStyle = '#b9a88e'; g.fillRect(0, 0, w, h);
    for (let y = 0; y < h; y += 32) for (let x = (y / 32) % 2 * 32; x < w + 64; x += 64) {
      const c = 170 + Math.random() * 30; g.fillStyle = `rgb(${c},${c - 12},${c - 30})`; g.fillRect(x - 32 + 2, y + 2, 60, 28);
    }
    noise(g, w, h, 1500, ['rgba(0,0,0,.12)', 'rgba(255,255,255,.1)'], 2);
  });
  TEX.grass = canvasTex(256, 256, (g, w, h) => {
    g.fillStyle = '#4f7f35'; g.fillRect(0, 0, w, h);
    noise(g, w, h, 7000, ['#5e8f3e', '#456f2e', '#6d9e48', '#3d6428', '#7aa850'], 3);
    for (let i = 0; i < 60; i++) { g.fillStyle = Math.random() < .5 ? '#f4e9a0' : '#f4ecd6'; g.fillRect(Math.random() * w, Math.random() * h, 2, 2); }
  });
  TEX.dirt = canvasTex(256, 256, (g, w, h) => {
    g.fillStyle = '#9a7a55'; g.fillRect(0, 0, w, h);
    noise(g, w, h, 6000, ['#8a6a48', '#a8885f', '#7a5c3e', '#b39670'], 3);
  });
  TEX.cross = canvasTex(256, 64, (g, w, h) => { g.clearRect(0, 0, w, h); g.fillStyle = 'rgba(240,236,224,.92)'; for (let x = 6; x < w; x += 26) g.fillRect(x, 4, 14, h - 8); }, false);
  TEX.check = canvasTex(256, 64, (g, w, h) => { for (let x = 0; x < 16; x++) for (let y = 0; y < 4; y++) { g.fillStyle = (x + y) % 2 ? '#1c1f3a' : '#f4ecd6'; g.fillRect(x * 16, y * 16, 16, 16); } }, false);
  TEX.ramp = canvasTex(128, 128, (g, w, h) => { for (let i = -4; i < 8; i++) { g.fillStyle = i % 2 ? '#f2c94c' : '#1c1f3a'; g.beginPath(); g.moveTo(i * 24, 0); g.lineTo(i * 24 + 24, 0); g.lineTo(i * 24 + 24 + 64, h); g.lineTo(i * 24 + 64, h); g.fill(); } });
  TEX.ball = canvasTex(128, 64, (g, w, h) => { g.fillStyle = '#f4ecd6'; g.fillRect(0, 0, w, h); g.fillStyle = '#1c1f3a'; for (let i = 0; i < 6; i++) { g.beginPath(); g.arc(i * 22 + 10, (i % 2) * 30 + 16, 9, 0, 7); g.fill(); } }, false);
  TEX.glow = canvasTex(64, 64, (g, w, h) => { const r = g.createRadialGradient(32, 32, 0, 32, 32, 32); r.addColorStop(0, 'rgba(255,255,255,1)'); r.addColorStop(.35, 'rgba(255,255,255,.5)'); r.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = r; g.fillRect(0, 0, w, h); }, false);
  TEX.facades = [0, 1, 2, 3].map(i => facade(i, false));
  TEX.facadesLit = [0, 1, 2, 3].map(i => facade(i, true));
}
const WALLS = ['#d9a07a', '#c9b48a', '#b87a6a', '#e0c9a0', '#9aa6b8', '#c98f5a'];
function facade(v, lit) {
  return canvasTex(256, 256, (g, w, h) => {
    const R = seeded(v * 11 + 3);
    g.fillStyle = lit ? '#000' : WALLS[v % WALLS.length]; g.fillRect(0, 0, w, h);
    if (!lit) noise(g, w, h, 2500, ['rgba(0,0,0,.06)', 'rgba(255,255,255,.06)'], 3);
    for (let r = 0; r < 2; r++) for (let c = 0; c < 3; c++) {
      const x = 22 + c * 78, y = 40 + r * 110, on = R() > .45;
      if (lit) { g.fillStyle = on ? (R() > .5 ? '#ffcf7a' : '#ffe2a8') : '#000'; g.fillRect(x, y, 56, 64); continue; }
      g.fillStyle = '#f4ecd6'; g.fillRect(x - 4, y - 4, 64, 72);
      g.fillStyle = R() > .5 ? '#5d7a95' : '#46607a'; g.fillRect(x, y, 56, 64);
      g.fillStyle = 'rgba(255,255,255,.25)'; g.fillRect(x + 4, y + 4, 14, 56);
      g.fillStyle = '#f4ecd6'; g.fillRect(x + 26, y, 4, 64); g.fillRect(x, y + 30, 56, 4);
      g.fillStyle = ['#3f6a4a', '#8a3a3a', '#2d4a7a'][v % 3]; g.fillRect(x - 12, y - 4, 8, 72); g.fillRect(x + 60, y - 4, 8, 72);
    }
  }, false);
}
function textTex(lines, opt = {}) {
  const w = opt.w || 512, h = opt.h || 256;
  return canvasTex(w, h, (g) => {
    g.fillStyle = opt.bg || '#1b2552'; g.fillRect(0, 0, w, h);
    if (opt.border) { g.strokeStyle = opt.border; g.lineWidth = 14; g.strokeRect(7, 7, w - 14, h - 14); }
    g.fillStyle = opt.fg || '#fff'; g.textAlign = 'center'; g.textBaseline = 'middle';
    lines.forEach((l, i) => { g.font = l.font || `italic 900 ${opt.size || 110}px "Barlow Condensed", Impact, sans-serif`; g.fillText(l.t, w / 2, h / 2 + (i - (lines.length - 1) / 2) * (l.lh || 120)); });
  }, false);
}

// =====================================================================
// Matériaux et géométries partagés
// =====================================================================
const M = {};
const G = {};
function makeShared() {
  const std = (c, o = {}) => new THREE.MeshStandardMaterial({ color: c, roughness: .8, ...o });
  Object.assign(M, {
    road: std(0xffffff, { map: TEX.road, roughness: .92 }),
    side: std(0xffffff, { map: TEX.side, roughness: .9 }),
    grass: std(0xffffff, { map: TEX.grass, roughness: 1 }),
    dirt: std(0xffffff, { map: TEX.dirt, roughness: 1 }),
    curb: std(0xd8d4c8, { roughness: .85 }),
    cross: new THREE.MeshStandardMaterial({ map: TEX.cross, transparent: true, roughness: .8, polygonOffset: true, polygonOffsetFactor: -2 }),
    check: std(0xffffff, { map: TEX.check, side: THREE.DoubleSide }),
    trunk: std(0x5a3e2b, { roughness: 1 }),
    leaf: std(0xffffff, { roughness: .9, flatShading: true }),
    roof: std(0x6a3a32, { roughness: .85 }),
    roof2: std(0x3a3f52, { roughness: .8 }),
    pole: std(0x2c2f3a, { metalness: .6, roughness: .45 }),
    lampHead: std(0x333333, { emissive: 0xffd9a0, emissiveIntensity: 0 }),
    cone: std(0xff6a1a, { roughness: .6 }),
    white: std(0xf4f4ee, { roughness: .6 }),
    bin: std(0x2f7f6f, { roughness: .55, metalness: .1 }),
    binLid: std(0x245f53, { roughness: .5 }),
    puddle: new THREE.MeshStandardMaterial({ color: 0x1c2a3a, roughness: .04, metalness: .2, transparent: true, opacity: .85, polygonOffset: true, polygonOffsetFactor: -4 }),
    dog: std(0xb8793e), dogDark: std(0x6a4426),
    ball: std(0xffffff, { map: TEX.ball, roughness: .5 }),
    ramp: std(0xffffff, { map: TEX.ramp, roughness: .7 }),
    wood: std(0x8a6a48, { roughness: .95 }),
    tire: std(0x1a1a1e, { roughness: .9 }),
    chrome: std(0xcfd3da, { metalness: .9, roughness: .25 }),
    seat: std(0x1e1e24, { roughness: .6 }),
    candy: [0xff4d6d, 0xffd23f, 0x5b8cff, 0x8ac926].map(c => std(c, { roughness: .25, emissive: c, emissiveIntensity: .25 })),
    soda: std(0xd9383a, { metalness: .7, roughness: .25, emissive: 0x551010 }),
    aid: std(0xe8b98a, { roughness: .7, emissive: 0x332010 }),
    headlight: new THREE.MeshBasicMaterial({ color: 0xfff4d0 }),
    taillight: new THREE.MeshBasicMaterial({ color: 0xff2a20 }),
    glass: std(0x223344, { metalness: .4, roughness: .1 }),
    hedge: std(0x3d6a2e, { roughness: 1, flatShading: true }),
    fence: std(0xf4ecd6, { roughness: .8 }),
    mud: new THREE.MeshStandardMaterial({ color: 0x4a3420, roughness: .3, transparent: true, opacity: .9, polygonOffset: true, polygonOffsetFactor: -4 }),
  });
  Object.assign(G, {
    box: new THREE.BoxGeometry(1, 1, 1),
    roofPyr: (() => { const g = new THREE.ConeGeometry(.75, .5, 4, 1); g.rotateY(Math.PI / 4); g.translate(0, .25, 0); return g; })(),
    trunk: (() => { const g = new THREE.CylinderGeometry(.12, .18, 1, 6); g.translate(0, .5, 0); return g; })(),
    leaf: new THREE.IcosahedronGeometry(1, 1),
    pole: (() => { const g = new THREE.CylinderGeometry(.06, .08, 1, 6); g.translate(0, .5, 0); return g; })(),
    cone: (() => { const g = new THREE.ConeGeometry(.24, .72, 16); g.translate(0, .36 + .04, 0); return g; })(),
    coneBand: (() => { const g = new THREE.CylinderGeometry(.135, .165, .12, 16, 1, true); g.translate(0, .42, 0); return g; })(),
    coneBase: (() => { const g = new THREE.BoxGeometry(.56, .05, .56); g.translate(0, .025, 0); return g; })(),
    bin: (() => { const g = new THREE.CylinderGeometry(.36, .32, .95, 14); g.translate(0, .475, 0); return g; })(),
    binLid: (() => { const g = new THREE.CylinderGeometry(.4, .4, .08, 14); g.translate(0, .99, 0); return g; })(),
    puddle: (() => { const g = new THREE.CircleGeometry(1, 20); g.rotateX(-Math.PI / 2); return g; })(),
    sphere: new THREE.SphereGeometry(1, 16, 12),
    ramp: (() => { const s = new THREE.Shape(); s.moveTo(0, 0); s.lineTo(3, 0); s.lineTo(3, .85); s.lineTo(0, 0); const g = new THREE.ExtrudeGeometry(s, { depth: 2.6, bevelEnabled: false }); g.translate(-1.5, 0, -1.3); g.rotateY(Math.PI / 2); return g; })(),
    cyl: new THREE.CylinderGeometry(1, 1, 1, 10),
    wheel: new THREE.TorusGeometry(.33, .04, 8, 24),
    candy: new THREE.SphereGeometry(.16, 12, 10),
    candyWrap: new THREE.ConeGeometry(.1, .18, 8),
    can: new THREE.CylinderGeometry(.14, .14, .4, 14),
    plane: new THREE.PlaneGeometry(1, 1),
  });
}

// =====================================================================
// Tracé de la route : virages et collines
// =====================================================================
let LV = LEVELS[0];
let CURVE_SEED = [0, 0, 0];
const center = d => LV.curve * (Math.sin(d / 95 + CURVE_SEED[0]) * .6 + Math.sin(d / 41 + CURVE_SEED[1]) * .25 + Math.sin(d / 230 + CURVE_SEED[2]) * .9) * clamp(d / 120, 0, 1);
const height = d => LV.hills * (Math.sin(d / 120 + 1.3) * .7 + Math.sin(d / 47) * .3) * clamp(d / 80, 0, 1);
const heading = d => Math.atan2(center(d + 1) - center(d - 1), 2);
const slope = d => (height(d + 1) - height(d - 1)) / 2;
function wpos(x, d, y = 0, out = new THREE.Vector3()) {
  const h = heading(d);
  return out.set(center(d) + x * Math.cos(h), height(d) + y, -d + x * Math.sin(h));
}
// ruban de géométrie qui suit le tracé
function ribbon(x0, x1, y0, y1, d0, d1, step, uScale, vScale) {
  const n = Math.ceil((d1 - d0) / step), pos = [], uv = [], idx = [];
  for (let i = 0; i <= n; i++) {
    const d = d0 + i * step;
    for (const [x, y, u] of [[x0, y0, 0], [x1, y1, 1]]) {
      const p = wpos(x, d, y); pos.push(p.x, p.y, p.z);
      uv.push(uScale ? x / uScale : u, d / vScale);
    }
    if (i < n) { const a = i * 2; if (x1 > x0) idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); else idx.push(a, a + 2, a + 1, a + 1, a + 2, a + 3); }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
  g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
  g.setIndex(idx); g.computeVertexNormals();
  return g;
}

// =====================================================================
// Monde
// =====================================================================
const RW = 6, XMAX = 5.3, LANES = [-3.6, 0, 3.6];
let world = null;
const trash = [];
function own(x) { trash.push(x); return x; }
function clearWorld() {
  if (world) { scene.remove(world); world.traverse(o => { if (o.geometry && !Object.values(G).includes(o.geometry)) o.geometry.dispose(); }); }
  trash.forEach(x => x.dispose && x.dispose()); trash.length = 0;
}
function mesh(geo, mat, parent, cast = true, recv = true) { const m = new THREE.Mesh(geo, mat); m.castShadow = cast; m.receiveShadow = recv; if (parent) parent.add(m); return m; }
function place(obj, x, d, y = 0, yawExtra = 0) { wpos(x, d, y, obj.position); obj.rotation.y = -heading(d) + yawExtra; return obj; }

function instanced(geo, mat, list, parent, cast = true) {
  if (!list.length) return null;
  const im = new THREE.InstancedMesh(geo, mat, list.length);
  const o = new THREE.Object3D(), c = new THREE.Color();
  list.forEach((it, i) => {
    o.position.copy(it.p); o.rotation.set(it.rx || 0, it.ry || 0, it.rz || 0); o.scale.copy(it.s); o.updateMatrix(); im.setMatrixAt(i, o.matrix);
    if (it.c !== undefined) im.setColorAt(i, c.set(it.c));
  });
  im.castShadow = cast; im.receiveShadow = true; im.computeBoundingSphere(); parent.add(im); own(im);
  return im;
}

function buildWorld(li, diffIdx, forMenu = false) {
  clearWorld();
  LV = LEVELS[li];
  const R = seeded(li * 977 + 13 + diffIdx * 31);
  CURVE_SEED = [R() * 6, R() * 6, R() * 6];
  world = new THREE.Group(); scene.add(world);
  const L = LV.len, D0 = -80, D1 = L + 160, night = LV.theme === 'night', park = LV.theme === 'park';

  // ciel et lumière
  const [elev, az] = LV.sun;
  const phi = THREE.MathUtils.degToRad(90 - elev), theta = THREE.MathUtils.degToRad(az);
  const sunDir = new THREE.Vector3().setFromSphericalCoords(1, phi, theta);
  skyU.sunPosition.value.copy(sunDir);
  skyU.turbidity.value = night ? 6 : 8; skyU.rayleigh.value = night ? 3.5 : 2.2; skyU.mieCoefficient.value = .006; skyU.mieDirectionalG.value = .85;
  world.userData.sunDir = sunDir.clone().multiplyScalar(60);
  sun.color.set(night ? 0xa8b8ff : elev < 12 ? 0xffc890 : 0xfff0d8);
  sun.intensity = night ? .9 : elev < 12 ? 2.4 : 2.2;
  lampLights.forEach(l => l.intensity = night ? 38 : 0); headlight.intensity = night ? 70 : 0;
  hemi.color.set(night ? 0x7080c0 : 0xbfd8ff); hemi.groundColor.set(night ? 0x2a3040 : 0x4a5a3a); hemi.intensity = night ? 1.0 : .75;
  scene.fog.color.set(night ? 0x2a2c55 : elev < 12 ? 0xe0b48a : 0xc8d8e8);
  scene.fog.near = night ? 40 : 70; scene.fog.far = night ? 220 : 340;
  renderer.toneMappingExposure = night ? 1.05 : elev < 12 ? .85 : .72;
  // environnement pour les reflets
  const envScene = new THREE.Scene(); const s2 = new THREE.Sky(); s2.scale.setScalar(100); envScene.add(s2);
  Object.keys(skyU).forEach(k => { if (s2.material.uniforms[k]) s2.material.uniforms[k].value = skyU[k].value.clone ? skyU[k].value.clone() : skyU[k].value; });
  const env = pmrem.fromScene(envScene, .02).texture; own(env); s2.geometry.dispose(); s2.material.dispose();
  scene.environment = env; scene.environmentIntensity = night ? .25 : .55;
  M.lampHead.emissiveIntensity = night ? 14 : 0;

  // sols
  M.road.map.repeat.set(1, 1);
  mesh(ribbon(-RW, RW, 0, 0, D0, D1, 3, 0, 12), park ? M.dirt : M.road, world, false);
  for (const s of [-1, 1]) {
    mesh(ribbon(s * RW, s * (RW + .18), .16, .16, D0, D1, 3, 0, 1), M.curb, world, false);
    mesh(ribbon(s * (RW + .18), s * (RW + 2.6), .16, .16, D0, D1, 3, 2.6, 2.6), park ? M.grass : M.side, world, false);
    mesh(ribbon(s * (RW + 2.6), s * (RW + 70), .14, -1.5, D0, D1, 4, 8, 8), M.grass, world, false);
  }
  // passages piétons et routes transversales
  const crossings = [];
  for (let d = 180; d < L - 150; d += 260 + R() * 120) crossings.push(d);
  crossings.forEach(d => {
    const cw = mesh(new THREE.PlaneGeometry(11.6, 3), M.cross, world, false); cw.rotation.x = -Math.PI / 2; place(cw, 0, d, .02); cw.rotation.order = 'YXZ'; cw.rotation.y = -heading(d);
    for (const s of [-1, 1]) { const sr = mesh(new THREE.PlaneGeometry(60, 7), park ? M.dirt : M.road, world, false); sr.rotation.order = 'YXZ'; sr.rotation.x = -Math.PI / 2; place(sr, s * (RW + 30), d + 6, .17); sr.rotation.y = -heading(d); }
  });
  world.userData.crossings = crossings;

  // décor instancié
  const trunks = [], leaves = [], houses = [[], [], [], []], housesLit = [[], [], [], []], roofs = [], roofs2 = [], poles = [], heads = [], hedges = [], fences = [];
  const nearCross = d => crossings.some(c => Math.abs(c + 6 - d) < 10);
  const lampDs = [];
  for (let d = D0; d < D1; d += 9) {
    for (const s of [-1, 1]) {
      const r = R();
      if (nearCross(d)) continue;
      if (Math.abs(d) < 25 || Math.abs(d - L) < 30) continue;
      if (!park && r < .42 && (Math.floor(d / 9) % 2 === (s > 0 ? 0 : 1))) {
        const v = Math.floor(R() * 4), w = rnd(7, 10), h = rnd(5.5, 9), dp = rnd(7, 9), off = RW + 2.6 + 4 + dp / 2 + R() * 3;
        const p = wpos(s * off, d, -.1), ry = -heading(d) + (s > 0 ? -Math.PI / 2 : Math.PI / 2);
        houses[v].push({ p, ry, s: new THREE.Vector3(dp, h, w) });
        if (night) housesLit[v].push({ p, ry, s: new THREE.Vector3(dp + .02, h, w + .02) });
        (R() < .5 ? roofs : roofs2).push({ p: p.clone().setY(p.y + h), ry, s: new THREE.Vector3(dp * 1.15, rnd(2, 3.5), w * 1.15) });
        if (R() < .7) fences.push({ p: wpos(s * (RW + 3.4), d, .16), ry: -heading(d), s: new THREE.Vector3(.08, .7, 8.6) });
      } else if (r < .8) {
        const off = RW + 2.6 + 1.5 + R() * (park ? 18 : 6), sc = rnd(.8, 1.4) * (park ? 1.25 : 1);
        const p = wpos(s * off, d + rnd(-3, 3), .1);
        trunks.push({ p, ry: R() * 6, s: new THREE.Vector3(sc, sc * rnd(2.2, 3.2), sc) });
        const top = p.y + sc * 2.6;
        for (let k = 0; k < 3; k++) leaves.push({ p: new THREE.Vector3(p.x + rnd(-.8, .8) * sc, top + rnd(0, 1.4) * sc, p.z + rnd(-.8, .8) * sc), ry: R() * 6, rx: R(), s: new THREE.Vector3(1, .85, 1).multiplyScalar(sc * rnd(1.1, 1.7)), c: new THREE.Color().setHSL(rnd(.22, .3), rnd(.35, .55), night ? rnd(.12, .2) : rnd(.22, .34)) });
        if (park && R() < .4) hedges.push({ p: wpos(s * (RW + 2.2 + R()), d, .16), ry: -heading(d), s: new THREE.Vector3(.9, .8, rnd(3, 6)) });
      }
    }
    if (Math.floor(d / 9) % 3 === 0) {
      const s = (Math.floor(d / 27) % 2) ? 1 : -1;
      const p = wpos(s * (RW + .6), d, .16);
      poles.push({ p, s: new THREE.Vector3(1, 5.2, 1) });
      const hp = wpos(s * (RW - .4), d, 5.15);
      heads.push({ p: hp, ry: -heading(d), s: new THREE.Vector3(.5, .14, .9) });
      poles.push({ p: wpos(s * (RW + .1), d, 5.1), rz: s * Math.PI / 2, ry: -heading(d), s: new THREE.Vector3(.6, 1.0, .6) });
      lampDs.push({ d, x: s * (RW - .4) });
    }
  }
  instanced(G.trunk, M.trunk, trunks, world);
  instanced(G.leaf, M.leaf, leaves, world);
  houses.forEach((list, v) => {
    const mat = own(new THREE.MeshStandardMaterial({ map: TEX.facades[v], roughness: .85, emissiveMap: night ? TEX.facadesLit[v] : null, emissive: night ? 0xffffff : 0x000000, emissiveIntensity: night ? 1.6 : 0 }));
    const g = new THREE.BoxGeometry(1, 1, 1); g.translate(0, .5, 0); own(g);
    instanced(g, mat, list, world);
  });
  instanced(G.roofPyr, M.roof, roofs, world); instanced(G.roofPyr, M.roof2, roofs2, world);
  instanced(G.pole, M.pole, poles, world);
  instanced(G.box, M.lampHead, heads, world, false);
  const hg = new THREE.BoxGeometry(1, 1, 1); hg.translate(0, .5, 0); own(hg);
  instanced(hg, M.hedge, hedges, world); instanced(hg, M.fence, fences, world);
  world.userData.lamps = lampDs;
  if (night) {
    const gp = new Float32Array(heads.length * 3); heads.forEach((h, i) => gp.set([h.p.x, h.p.y - .1, h.p.z], i * 3));
    const gg = new THREE.BufferGeometry(); gg.setAttribute('position', new THREE.BufferAttribute(gp, 3)); own(gg);
    const glow = new THREE.Points(gg, own(new THREE.PointsMaterial({ map: TEX.glow, color: 0xffc070, size: 4.5, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, opacity: .8 })));
    world.add(glow);
  }

  // école au départ, maison à l'arrivée, arche d'arrivée
  landmark(-28, 'ÉCOLE', 0x9a4a3a, 22, 11);
  landmark(L + 40, 'MAISON', 0x4f7a5a, 12, 8);
  for (const d of [0, L]) {
    const arch = new THREE.Group(); world.add(arch); place(arch, 0, d);
    for (const s of [-1, 1]) { const p = mesh(G.cyl, M.pole, arch); p.scale.set(.16, 5.4, .16); p.position.set(s * 6.3, 2.7, 0); }
    const ban = mesh(new THREE.PlaneGeometry(12.6, 1.3), d ? M.check : own(new THREE.MeshStandardMaterial({ map: own(textTex([{ t: 'DÉPART' }], { w: 1024, h: 128, size: 96, bg: '#ff7a3c' })), side: THREE.DoubleSide })), arch);
    ban.position.y = 4.9;
    if (d) { const t = mesh(new THREE.PlaneGeometry(12.6, .01), M.check, arch); t.visible = false; }
    const line = mesh(new THREE.PlaneGeometry(12, 1), d ? M.check : M.white, arch, false); line.rotation.x = -Math.PI / 2; line.position.y = .025;
  }
  if (forMenu) return { obs: [], picks: [], gates: [], crossings };

  // obstacles, bonus, portes
  const obs = [], picks = [], gates = [];
  const dif = DIFFS[diffIdx], tier = li + 1 + dif.tier;
  const gateDs = [];
  const gap = (L - 260) / LV.gates;
  for (let i = 0; i < LV.gates; i++) gateDs.push(Math.round(170 + i * gap + R() * gap * .4));
  gateDs.forEach((d, i) => {
    const memory = i > 0 && (i % 3 === 2 || (tier >= 4 && i % 2 === 1));
    const Q = memory ? makeMemory(R, tier) : makeQuestion(R, tier);
    gates.push(makeGate(d, Q, memory, (i ? gateDs[i - 1] : 60) + 40));
  });
  const types = Object.entries(LV.w), tot = types.reduce((a, t) => a + t[1], 0);
  const freeAt = d => !gateDs.some(g => Math.abs(g - d) < 30) && d > 70 && d < L - 50;
  for (let d = 90; d < L - 60;) {
    if (freeAt(d)) {
      const n = R() < .35 * LV.dens ? 2 : 1;
      for (let k = 0; k < n; k++) {
        let q = R() * tot, t = types[0][0];
        for (const [nm, w] of types) { if ((q -= w) < 0) { t = nm; break; } }
        const x = rnd(-XMAX + .6, XMAX - .6);
        if (t === 'car') { const c = crossings.find(c => Math.abs(c + 6 - d) < 60 && !obs.some(o => o.t === 'car' && o.d === c + 6)); if (c) obs.push(makeObs('car', 0, c + 6)); }
        else obs.push(makeObs(t, t === 'ramp' ? pickLane(R) : x, d + k * 6));
      }
      const pr = R();
      if (pr < .5) { const x0 = rnd(-4, 4); for (let i = 0; i < 6; i++) picks.push(makePick('candy', x0 + Math.sin(i * .8) * 1.2, d + 14 + i * 3)); }
      else if (pr < .64) picks.push(makePick('soda', rnd(-4.5, 4.5), d + 18));
      else if (pr < .69) picks.push(makePick('aid', rnd(-4.5, 4.5), d + 18));
    }
    d += (34 + R() * 30) / LV.dens;
  }
  // bonbons de récompense après chaque porte
  return { obs, picks, gates, crossings };
}
const pickLane = R => LANES[Math.floor(R() * 3)] + rnd(-.6, .6);
function landmark(d, txt, color, w, h) {
  for (const s of [-1, 1]) {
    const grp = new THREE.Group(); world.add(grp); place(grp, s * (RW + 2.6 + w / 2 + 3), d);
    const body = mesh(G.box, own(new THREE.MeshStandardMaterial({ color, roughness: .85 })), grp); body.scale.set(w, h, 14); body.position.y = h / 2;
    const roof = mesh(G.roofPyr, M.roof2, grp); roof.scale.set(w * 1.1, 3, 15.4); roof.position.y = h;
    for (let r = 0; r < 2; r++) for (let c = 0; c < 4; c++) {
      const win = mesh(G.plane, LV.theme === 'night' ? M.headlight : M.glass, grp, false); win.scale.set(1.6, 1.8, 1); win.position.set(-s * (w / 2 + .01), 2.2 + r * 3.4, -5 + c * 3.3); win.rotation.y = -s * Math.PI / 2;
    }
  }
  const sign = mesh(G.plane, own(new THREE.MeshStandardMaterial({ map: own(textTex([{ t: txt }], { w: 1024, h: 256, size: 150, bg: '#f4ecd6', fg: '#1c1f3a', border: '#1c1f3a' })), roughness: .7, side: THREE.DoubleSide })), world);
  sign.scale.set(8, 2, 1); place(sign, 0, d + 6, 7.2);
  for (const s of [-1, 1]) { const p = mesh(G.cyl, M.pole, world); p.scale.set(.12, 8, .12); place(p, s * 4.2, d + 6, 4); }
}

function makeObs(t, x, d) {
  const g = new THREE.Group(); world.add(g);
  const o = { t, x, d, g, r: .45, y: 0, vx: 0, on: 0, hit: 0, passed: 0 };
  if (t === 'cone') { mesh(G.cone, M.cone, g); mesh(G.coneBand, M.white, g, false); mesh(G.coneBase, M.cone, g); o.r = .35; }
  else if (t === 'bin') { mesh(G.bin, M.bin, g); mesh(G.binLid, M.binLid, g); o.r = .45; }
  else if (t === 'puddle') { const p = mesh(G.puddle, M.puddle, g, false); p.scale.set(1.5, 1, 1.1); p.position.y = .015; o.r = 1.3; }
  else if (t === 'dog') { buildDog(g); o.r = .6; o.x = (Math.random() < .5 ? -1 : 1) * 9; }
  else if (t === 'ball') { const b = mesh(G.sphere, M.ball, g); b.scale.setScalar(.22); b.position.y = .22; o.ball = b; o.r = .35; o.x = (Math.random() < .5 ? -1 : 1) * 8; }
  else if (t === 'ramp') { mesh(G.ramp, M.ramp, g); o.r = 1.4; }
  else if (t === 'car') { buildCar(g); o.r = 1.1; o.x = -30; }
  place(g, o.x, d);
  return o;
}
function buildDog(g) {
  const b = mesh(G.sphere, M.dog, g); b.scale.set(.22, .2, .42); b.position.y = .45;
  const h = mesh(G.sphere, M.dog, g); h.scale.set(.17, .16, .2); h.position.set(0, .62, -.44);
  const sn = mesh(G.sphere, M.dogDark, g); sn.scale.set(.08, .07, .1); sn.position.set(0, .58, -.6);
  for (const s of [-1, 1]) { const e = mesh(G.sphere, M.dogDark, g); e.scale.set(.05, .1, .07); e.position.set(s * .12, .74, -.4); }
  g.userData.legs = [];
  for (const [x, z] of [[-.12, -.25], [.12, -.25], [-.12, .25], [.12, .25]]) { const piv = new THREE.Group(); piv.position.set(x, .4, z); g.add(piv); const l = mesh(G.cyl, M.dogDark, piv); l.scale.set(.045, .36, .045); l.position.y = -.18; g.userData.legs.push(piv); }
  const tail = mesh(G.cyl, M.dog, g); tail.scale.set(.03, .3, .03); tail.position.set(0, .6, .48); tail.rotation.x = -.8; g.userData.tail = tail;
}
function buildCar(g) {
  const col = [0xc9302c, 0x2f6fb5, 0xe8e2d0, 0x3a7a4a, 0xe0a030][Math.floor(Math.random() * 5)];
  const paint = own(new THREE.MeshPhysicalMaterial({ color: col, metalness: .5, roughness: .3, clearcoat: 1, clearcoatRoughness: .1 }));
  const inner = new THREE.Group(); g.add(inner); inner.rotation.y = Math.PI / 2; g.userData.inner = inner;
  const body = mesh(G.box, paint, inner); body.scale.set(1.8, .7, 4.2); body.position.y = .65;
  const cab = mesh(G.box, M.glass, inner); cab.scale.set(1.6, .6, 2.2); cab.position.set(0, 1.28, .2);
  const roofm = mesh(G.box, paint, inner); roofm.scale.set(1.62, .08, 2.0); roofm.position.set(0, 1.6, .2);
  for (const [x, z] of [[-.85, -1.35], [.85, -1.35], [-.85, 1.35], [.85, 1.35]]) { const w = mesh(G.cyl, M.tire, inner); w.scale.set(.36, .26, .36); w.rotation.z = Math.PI / 2; w.position.set(x, .36, z); }
  for (const x of [-.6, .6]) { const hl = mesh(G.box, M.headlight, inner, false); hl.scale.set(.35, .16, .05); hl.position.set(x, .75, -2.11); const tl = mesh(G.box, M.taillight, inner, false); tl.scale.set(.35, .14, .05); tl.position.set(x, .78, 2.11); }
  if (LV.theme === 'night') { const sp = new THREE.Sprite(own(new THREE.SpriteMaterial({ map: TEX.glow, color: 0xfff0c0, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, opacity: .9 }))); sp.scale.set(5, 2.5, 1); sp.position.set(0, .8, -3); inner.add(sp); }
}
function makePick(t, x, d) {
  const g = new THREE.Group(); world.add(g);
  if (t === 'candy') { const m = M.candy[Math.floor(Math.random() * 4)]; mesh(G.candy, m, g); for (const s of [-1, 1]) { const w = mesh(G.candyWrap, m, g); w.rotation.z = s * Math.PI / 2; w.position.x = s * .22; } }
  else if (t === 'soda') { mesh(G.can, M.soda, g); const r = mesh(G.cyl, M.chrome, g); r.scale.set(.14, .03, .14); r.position.y = .21; }
  else { const b = mesh(G.box, M.aid, g); b.scale.set(.5, .16, .22); const c = mesh(G.box, M.white, g); c.scale.set(.16, .17, .23); }
  const glow = new THREE.Sprite(own(new THREE.SpriteMaterial({ map: TEX.glow, color: t === 'soda' ? 0xffd23f : t === 'aid' ? 0xff9a7a : 0xffffff, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, opacity: t === 'candy' ? .35 : .7 })));
  glow.scale.setScalar(t === 'candy' ? .9 : 1.6); g.add(glow);
  place(g, x, d, 1.0);
  return { t, x, d, g, got: 0, gt: 0 };
}
function makeGate(d, Q, memory, boardD) {
  const g = new THREE.Group(); world.add(g); place(g, 0, d);
  const frame = own(new THREE.MeshStandardMaterial({ color: memory ? 0x7a4ad9 : 0x1b2552, roughness: .5, metalness: .3 }));
  for (const x of [-5.4, -1.8, 1.8, 5.4]) { const p = mesh(G.box, frame, g); p.scale.set(.25, 4.6, .25); p.position.set(x, 2.3, 0); }
  const beam = mesh(G.box, frame, g); beam.scale.set(11.3, .5, .4); beam.position.y = 4.6;
  const panels = Q.answers.map((a, i) => {
    const mat = own(new THREE.MeshStandardMaterial({ map: own(textTex([{ t: a }], { w: 512, h: 256, size: a.length > 6 ? 80 : 130, bg: '#f4ecd6', fg: '#1c1f3a', border: memory ? '#7a4ad9' : '#1b2552' })), roughness: .6, emissive: 0x000000, emissiveIntensity: 1 }));
    const pl = mesh(G.plane, mat, g, false); pl.scale.set(3.2, 1.6, 1); pl.position.set(LANES[i], 3.55, -.22);
    return mat;
  });
  const label = mesh(G.plane, own(new THREE.MeshStandardMaterial({ map: own(textTex([{ t: memory ? 'MÉMOIRE' : 'ÉNIGME' }], { w: 512, h: 96, size: 70, bg: memory ? '#7a4ad9' : '#ff7a3c' })), roughness: .6 })), g, false);
  label.scale.set(3.4, .64, 1); label.position.set(0, 5.2, -.22);
  const gate = { d, Q, memory, g, panels, shown: 0, done: 0, memoShown: 0 };
  if (memory) {
    // panneau à mémoriser 230 m avant
    const md = boardD, bb = new THREE.Group(); world.add(bb);
    const side = Math.random() < .5 ? -1 : 1; place(bb, side * (RW + 1.5), md);
    for (const x of [-1.6, 1.6]) { const p = mesh(G.cyl, M.pole, bb); p.scale.set(.1, 4, .1); p.position.set(x, 2, 0); }
    const bm = mesh(G.plane, own(new THREE.MeshStandardMaterial({ map: own(textTex([{ t: Q.show.join('  '), font: '150px system-ui, sans-serif' }], { w: 512, h: 256, bg: '#f4ecd6', fg: '#7a4ad9', border: '#7a4ad9' })), roughness: .6, emissive: 0x302050, side: THREE.DoubleSide })), bb, false);
    bm.scale.set(4.4, 2.2, 1); bm.position.y = 4.6; bb.rotation.y += side * .35;
    gate.memoD = md;
  }
  return gate;
}

// =====================================================================
// Cyclistes 3D (pédalage par cinématique inverse)
// =====================================================================
function tubeBetween(a, b, r, mat, parent) {
  const len = a.distanceTo(b), m = mesh(G.cyl, mat, parent);
  m.scale.set(r, len, r); m.position.copy(a).add(b).multiplyScalar(.5);
  m.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), b.clone().sub(a).normalize());
  return m;
}
function capsule(r, len, mat, parent) { const g = own(new THREE.CapsuleGeometry(r, len, 4, 8)); const m = mesh(g, mat, parent); return m; }
const V = (x, y, z) => new THREE.Vector3(x, y, z);
function makeRiderModel(c) {
  const std = (col, o = {}) => own(new THREE.MeshStandardMaterial({ color: col, roughness: .75, ...o }));
  const mat = { shirt: std(c.shirt), shorts: std(c.shorts), skin: std(c.skin, { roughness: .6 }), hair: std(c.hair, { roughness: .9 }), bag: std(c.bag, { roughness: .7 }), bike: own(new THREE.MeshPhysicalMaterial({ color: c.bike, metalness: .6, roughness: .3, clearcoat: .8 })), shoe: std(0xf4f4f4) };
  const root = new THREE.Group(), body = new THREE.Group(), bike = new THREE.Group();
  root.add(bike, body);
  // vélo (avant = -z)
  const wf = mesh(G.wheel, M.tire, bike); wf.position.set(0, .34, -.56); wf.rotation.y = Math.PI / 2;
  const wr = mesh(G.wheel, M.tire, bike); wr.position.set(0, .34, .56); wr.rotation.y = Math.PI / 2;
  for (const w of [wf, wr]) for (let k = 0; k < 3; k++) { const sp = mesh(G.box, M.chrome, w, false); sp.scale.set(.62, .012, .012); sp.rotation.z = k * Math.PI / 3; }
  const BB = V(0, .33, .02), SEAT = V(0, .86, .26), HEAD = V(0, .84, -.42), RA = V(0, .34, .56), FA = V(0, .34, -.56);
  [[BB, SEAT], [SEAT, HEAD.clone().add(V(0, -.04, .06))], [BB, HEAD.clone().add(V(0, -.1, .04))], [BB, RA], [SEAT, RA], [HEAD, FA]].forEach(([a, b]) => tubeBetween(a, b, .028, mat.bike, bike));
  tubeBetween(HEAD, V(0, 1.0, -.44), .022, M.chrome, bike);
  tubeBetween(V(-.3, 1.0, -.44), V(.3, 1.0, -.44), .018, M.chrome, bike);
  const seat = mesh(G.box, M.seat, bike); seat.scale.set(.14, .05, .26); seat.position.set(0, .9, .27);
  const crank = new THREE.Group(); crank.position.copy(BB); bike.add(crank);
  const ring = mesh(G.cyl, M.chrome, crank); ring.scale.set(.1, .015, .1); ring.rotation.z = Math.PI / 2;
  const pedals = [];
  for (const s of [-1, 1]) { const arm = mesh(G.box, M.chrome, crank, false); arm.scale.set(.02, .17, .025); arm.position.set(s * .1, s * .085, 0); pedals.push(arm); }
  // corps
  const hipY = .98, hipZ = .2;
  const pelvis = mesh(G.box, mat.shorts, body); pelvis.scale.set(.3, .16, .2); pelvis.position.set(0, hipY, hipZ);
  const torso = new THREE.Group(); torso.position.set(0, hipY, hipZ); body.add(torso);
  const tor = capsule(.15, .3, mat.shirt, torso); tor.position.set(0, .22, -.08); tor.rotation.x = -.55; tor.scale.set(1.1, 1, .8);
  const bag = mesh(G.box, mat.bag, torso); bag.scale.set(.3, .34, .14); bag.position.set(0, .3, .08); bag.rotation.x = -.55;
  const bagTop = mesh(G.box, mat.bag, torso); bagTop.scale.set(.28, .06, .16); bagTop.position.set(0, .45, .0); bagTop.rotation.x = -.55;
  const head = new THREE.Group(); head.position.set(0, .5, -.3); torso.add(head);
  const skull = mesh(G.sphere, mat.skin, head); skull.scale.set(.13, .14, .13);
  const hair = mesh(G.sphere, mat.hair, head); hair.scale.set(.14, .12, .14); hair.position.set(0, .04, .015);
  if (c.tail) { const t = mesh(G.sphere, mat.hair, head); t.scale.set(.06, .13, .06); t.position.set(0, .0, .16); t.rotation.x = .6; }
  for (const s of [-1, 1]) { const e = mesh(G.sphere, mat.skin, head, false); e.scale.set(.03, .045, .03); e.position.set(s * .13, 0, 0); }
  // bras vers le guidon
  const arms = [];
  for (const s of [-1, 1]) { const a = tubeBetween(V(s * .17, .38, -.2), V(s * .28, .02, -.64), .045, mat.skin, torso); arms.push(a); const sl = tubeBetween(V(s * .17, .38, -.2), V(s * .2, .28, -.32), .07, mat.shirt, torso); }
  // jambes
  const legs = [-1, 1].map(s => {
    const hip = new THREE.Group(); hip.position.set(s * .1, hipY, hipZ); body.add(hip);
    const th = capsule(.065, .34, mat.shorts, hip); th.position.y = -.22;
    const knee = new THREE.Group(); knee.position.y = -.44; hip.add(knee);
    const sh = capsule(.05, .34, mat.skin, knee); sh.position.y = -.22;
    const foot = mesh(G.box, mat.shoe, knee); foot.scale.set(.1, .07, .2); foot.position.set(0, -.45, -.04);
    return { hip, knee, s };
  });
  root.traverse(o => { if (o.isMesh) o.castShadow = true; });
  return { root, body, bike, wf, wr, crank, legs, torso, head };
}
const L1 = .44, L2 = .45;
function solveLeg(leg, py, pz) {
  // hanche à (hipY, hipZ) dans le repère du cycliste
  const dy = py - .98, dz = pz - .2;
  const D = clamp(Math.hypot(dy, dz), .2, L1 + L2 - .005);
  const phi = Math.atan2(-dz, -dy);
  const a = Math.acos(clamp((L1 * L1 + D * D - L2 * L2) / (2 * L1 * D), -1, 1));
  const b = Math.acos(clamp((L1 * L1 + L2 * L2 - D * D) / (2 * L1 * L2), -1, 1));
  leg.hip.rotation.set(phi + a, 0, 0);
  leg.knee.rotation.set(-(Math.PI - b), 0, 0);
}
function animateRider(r, dt) {
  const m = r.m;
  r.crankA += r.v * dt / .34 * .55 * (r.crash > 0 ? .2 : 1);
  const wa = r.v * dt / .34;
  m.wf.rotation.x -= wa; m.wr.rotation.x -= wa;
  m.crank.rotation.x = -r.crankA;
  for (const leg of m.legs) {
    const a = -r.crankA + (leg.s > 0 ? Math.PI : 0);
    const py = .33 + Math.sin(a) * -.17, pz = .02 + Math.cos(a) * .17;
    solveLeg(leg, py, pz);
    leg.hip.rotation.z = 0;
  }
  // coup de pied : une jambe part sur le côté
  if (r.kick > 0) {
    const e = Math.sin((1 - r.kick / .32) * Math.PI);
    const leg = m.legs[r.kdir > 0 ? 1 : 0];
    leg.hip.rotation.set(-.3 * e, 0, r.kdir * 1.35 * e);
    leg.knee.rotation.set(-.15 * (1 - e), 0, 0);
    m.torso.rotation.z = -r.kdir * .25 * e;
  } else m.torso.rotation.z = damp(m.torso.rotation.z, 0, 10, dt);
  m.torso.rotation.x = r.sprinting ? -.18 : 0;
  // inclinaison dans les virages, cabrage en l'air, chute
  const lean = -(r.steerV || 0) * .3;
  if (r.crash > 0) {
    r.fallT = Math.min(1, (r.fallT || 0) + dt * 3);
    m.root.rotation.set(0, r.spinY, 0); m.body.rotation.set(0, 0, 0);
    m.bike.rotation.z = r.fallDir * 1.4 * r.fallT; m.body.rotation.z = r.fallDir * 1.5 * r.fallT; m.body.position.x = r.fallDir * .5 * r.fallT;
    r.spinY += r.spinV * dt; r.spinV *= .95;
  } else {
    r.fallT = 0; r.spinY = 0; m.body.position.x = 0;
    m.bike.rotation.z = damp(m.bike.rotation.z, lean, 12, dt); m.body.rotation.z = m.bike.rotation.z;
    m.root.rotation.x = r.air ? clamp(r.vy * .06, -.4, .4) : -Math.atan(slope(r.d)) * .0;
  }
}

// =====================================================================
// Particules et traits de vitesse
// =====================================================================
const PN = 500;
const pGeo = new THREE.BufferGeometry();
const pPos = new Float32Array(PN * 3), pCol = new Float32Array(PN * 3);
pGeo.setAttribute('position', new THREE.BufferAttribute(pPos, 3));
pGeo.setAttribute('color', new THREE.BufferAttribute(pCol, 3));
const parts = [];
for (let i = 0; i < PN; i++) { parts.push({ life: 0, max: 1, x: 0, y: -999, z: 0, vx: 0, vy: 0, vz: 0, g: 0, c: new THREE.Color() }); pPos[i * 3 + 1] = -999; }
let pMat, pts, pHead = 0;
function emit(p, n, color, speed = 3, up = 3, life = .8, g = 9) {
  for (let i = 0; i < n; i++) {
    const q = parts[pHead = (pHead + 1) % PN];
    q.x = p.x; q.y = p.y; q.z = p.z; q.vx = rnd(-1, 1) * speed; q.vy = rnd(.3, 1) * up; q.vz = rnd(-1, 1) * speed;
    q.life = q.max = life * rnd(.6, 1.2); q.g = g; q.c.set(color);
  }
}
function updateParts(dt) {
  for (let i = 0; i < PN; i++) {
    const q = parts[i];
    if (q.life <= 0) { pPos[i * 3 + 1] = -999; continue; }
    q.life -= dt; q.vy -= q.g * dt; q.x += q.vx * dt; q.y += q.vy * dt; q.z += q.vz * dt;
    pPos[i * 3] = q.x; pPos[i * 3 + 1] = q.y; pPos[i * 3 + 2] = q.z;
    const f = clamp(q.life / q.max, 0, 1);
    pCol[i * 3] = q.c.r * f; pCol[i * 3 + 1] = q.c.g * f; pCol[i * 3 + 2] = q.c.b * f;
  }
  pGeo.attributes.position.needsUpdate = true; pGeo.attributes.color.needsUpdate = true;
}
const SL = 70, slGeo = new THREE.BufferGeometry(), slPos = new Float32Array(SL * 6), slData = [];
slGeo.setAttribute('position', new THREE.BufferAttribute(slPos, 3));
const slMat = new THREE.LineBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0, depthWrite: false });
const speedLines = new THREE.LineSegments(slGeo, slMat); speedLines.frustumCulled = false; camera.add(speedLines); scene.add(camera);
for (let i = 0; i < SL; i++) { const a = Math.random() * 6.28, r = rnd(1.2, 3.2); slData.push({ x: Math.cos(a) * r, y: Math.sin(a) * r * .7, z: -rnd(2, 30), l: rnd(1, 3) }); }
function updateSpeedLines(dt, v, op) {
  slMat.opacity = damp(slMat.opacity, op, 6, dt);
  for (let i = 0; i < SL; i++) {
    const s = slData[i]; s.z += v * 1.6 * dt; if (s.z > -1) { s.z = -30; const a = Math.random() * 6.28, r = rnd(1.2, 3.2); s.x = Math.cos(a) * r; s.y = Math.sin(a) * r * .7; }
    slPos.set([s.x, s.y, s.z, s.x, s.y, s.z - s.l], i * 6);
  }
  slGeo.attributes.position.needsUpdate = true;
}

// =====================================================================
// État du jeu
// =====================================================================
let S = null, mode = 'menu', menuT = 0;
const input = { l: 0, r: 0, s: 0 };
let flashT = 0, timeScale = 1, slowT = 0, shake = 0;

function newGame(li) {
  const dif = DIFFS[save.diff];
  const built = buildWorld(li, save.diff);
  const riders = [];
  const grid = [[-3, 6], [0, 6], [3, 6], [-1.8, 9], [1.8, 9]];
  RIVALS.forEach((c, i) => riders.push(makeRider(c, grid[i][0], -grid[i][1], true, dif)));
  const p = makeRider(PLAYER, 0, -12, false, dif); p.hearts = 3; p.sprint = .6;
  riders.push(p);
  S = { li, dif, riders, p, ...built, t: 0, count: 3.4, kicks: 0, falls: 0, candy: 0, good: 0, bad: 0, score: 0, combo: 0, comboT: 0, best: 0, order: 0, done: 0, quiz: null, memo: null, air: 0 };
  initParticles();
  camPos.copy(wpos(0, -24, 4)); camLook.copy(wpos(0, 0, 1));
}
function makeRider(c, x, d, ai, dif) {
  const m = makeRiderModel(c); world.add(m.root);
  const r = { ...c, ai, m, x, d, v: 0, y: 0, vy: 0, air: 0, crash: 0, inv: 0, kick: 0, kdir: 0, kcd: rnd(1, 2), wob: 0, boost: 0, fin: 0, steer: 0, steerV: 0, crankA: Math.random() * 6, spinY: 0, spinV: 0, fallDir: 1, tx: x, tt: 0, base: rnd(dif.ai[0], dif.ai[1]), aggr: dif.aggr * rnd(.7, 1.3), sprinting: 0 };
  if (ai) {
    const tag = new THREE.Sprite(own(new THREE.SpriteMaterial({ map: own(textTex([{ t: c.name, font: '700 100px Caveat, cursive' }], { w: 256, h: 112, bg: '#f4ecd6', fg: '#1c1f3a' })), depthWrite: false, transparent: true })));
    tag.scale.set(.75, .33, 1); tag.position.y = 2.15; m.root.add(tag); r.tag = tag;
  }
  return r;
}
function initParticles() {
  if (!pMat) {
    pMat = new THREE.PointsMaterial({ size: .22, map: TEX.glow, vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending });
    pts = new THREE.Points(pGeo, pMat); pts.frustumCulled = false;
  }
  scene.add(pts);
  parts.forEach(q => q.life = 0);
}

function addCombo(n, label) {
  S.combo += n; S.comboT = 5; S.best = Math.max(S.best, S.combo);
  const el = $('combo'); el.style.transform = 'scale(1.35)'; setTimeout(() => el.style.transform = '', 120);
  if (label) flash(label);
}
const mult = () => 1 + Math.min(3, Math.floor(S.combo / 3) * .5);
function addScore(n) { S.score += Math.round(n * mult()); }
function flash(txt, col = '#fff') { const f = $('flash'); f.textContent = txt; f.style.color = col; flashT = 1.5; }

function startKick(k, dir) {
  if (k.kick > 0 || k.kcd > 0 || k.crash > 0 || k.fin || !S || S.count > 0) return;
  k.kick = .32; k.kdir = dir; k.kcd = k.ai ? rnd(1.1, 2.2) : .45;
  if (!k.ai) sfx.kick();
  for (const t of S.riders) {
    if (t === k || t.crash > 0 || t.inv > 0 || t.fin) continue;
    const dx = (t.x - k.x) * dir, dd = t.d - k.d;
    if (dx > .35 && dx < 2.3 && Math.abs(dd) < 1.7 && Math.abs(t.y - k.y) < 1) { knock(t, k, dir); break; }
  }
}
function knock(t, k, dir) {
  fall(t, dir); t.x += dir * .5;
  const p = wpos(t.x, t.d, 1.1);
  emit(p, 26, 0xffd23f, 4, 4, .6, 6); emit(p, 10, 0xffffff, 3, 3, .4, 4);
  if (k === S.p) { S.kicks++; addScore(150); addCombo(1, 'BAM ! ' + t.name + ' au tapis'); sfx.hit(); shake = .35; slowT = .5; }
  if (t === S.p) hurt('Aïe, ' + k.name + ' t\'a eu !');
  else if (Math.abs(t.d - S.p.d) < 40) sfx.hit();
}
function fall(r, dir) { r.crash = 1.4; r.inv = 2.6; r.fallDir = dir || (Math.random() < .5 ? -1 : 1); r.spinV = r.fallDir * rnd(2, 4); r.boost = 0; }
function hurt(msg) {
  const p = S.p; p.hearts--; S.falls++; shake = .5; sfx.crash(); S.combo = 0; flash(msg, '#ffb0a0');
  $('vign').style.boxShadow = 'inset 0 0 140px rgba(226,70,58,.75)'; setTimeout(() => $('vign').style.boxShadow = '', 350);
  if (p.hearts <= 0) { S.done = 1; setTimeout(() => endRace(false), 1200); }
}
function crashOn(r, what) { fall(r); if (r === S.p) hurt('Aïe, ' + what + ' !'); }

// ------------------------------------------------------------------ mise à jour
function update(dt) {
  const s = S, p = s.p, L = LV.len;
  s.t += dt;
  if (s.count > -1) {
    const before = Math.ceil(s.count); s.count -= dt; const after = Math.ceil(s.count);
    if (after !== before && before > 0) { if (after > 0) sfx.tick(); else { sfx.go(); sfx.bell(); } }
    if (s.count > 0) { updateRiders(0); return; }
  }
  // joueur
  p.steer = (input.r ? 1 : 0) - (input.l ? 1 : 0);
  p.sprinting = 0;
  if (input.s && p.sprint > 0 && p.crash <= 0 && !p.fin) { p.sprint = Math.max(0, p.sprint - .32 * dt); p.sprinting = 1; }
  else p.sprint = Math.min(1, p.sprint + .04 * dt);
  // IA
  for (const r of s.riders) {
    if (!r.ai) continue;
    r.tt -= dt; r.kcd -= dt;
    if (r.tt <= 0) { r.tx = rnd(-XMAX + .5, XMAX - .5); r.tt = rnd(1, 2.5); }
    // portes : l'IA vise une voie (bonne ou mauvaise selon son "intelligence")
    const gate = s.gates.find(g => g.d - r.d > 0 && g.d - r.d < 70);
    if (gate) {
      if (r.gateFor !== gate) { r.gateFor = gate; r.gateLane = Math.random() < s.dif.aiSmart ? gate.Q.correct : Math.floor(Math.random() * 3); }
      r.tx = LANES[r.gateLane]; r.tt = .3;
    } else {
      for (const o of s.obs) {
        const dd = o.d - r.d; if (dd < 2 || dd > 28) continue;
        const ox = o.t === 'car' || o.t === 'dog' || o.t === 'ball' ? o.x : o.x;
        if (o.t === 'ramp') { if (Math.random() < .002) r.tx = o.x; continue; }
        if (Math.abs(ox - r.x) < o.r + .9) { r.tx = ox > 0 ? ox - o.r - 1.6 : ox + o.r + 1.6; r.tt = .5; break; }
      }
      for (const t of s.riders) {
        if (t === r || t.crash > 0 || t.fin) continue;
        const dx = t.x - r.x, dd = t.d - r.d, ad = Math.abs(dx);
        const want = t === p ? r.aggr : r.aggr * .3;
        if (Math.abs(dd) < 6 && ad < 5 && Math.random() < want * dt * 2) { r.tx = t.x - Math.sign(dx || 1) * 1.3; r.tt = .5; }
        if (Math.abs(dd) < 1.5 && ad > .5 && ad < 2.1 && r.kcd <= 0 && Math.random() < want * dt * 6) startKick(r, Math.sign(dx));
      }
    }
    r.steer = clamp((r.tx - r.x) / 1.2, -1, 1);
  }
  updateRiders(dt);
  // collisions entre cyclistes
  const rs = s.riders;
  for (let i = 0; i < rs.length; i++) for (let j = i + 1; j < rs.length; j++) {
    const a = rs[i], b = rs[j], dx = b.x - a.x, dd = b.d - a.d;
    if (Math.abs(dx) < .8 && Math.abs(dd) < 1.8) { const push = (.8 - Math.abs(dx)) / 2 * Math.sign(dx || 1); a.x -= push; b.x += push; if (dd > 0) a.v *= .985; else b.v *= .985; }
  }
  // obstacles
  for (const o of s.obs) {
    const rel = o.d - p.d;
    o.g.visible = rel > -30 && rel < 260;
    if ((o.t === 'dog' || o.t === 'ball' || o.t === 'car') && !o.on && rel < (o.t === 'car' ? 75 : 45) && rel > 0) {
      o.on = 1; const dir = o.x < 0 ? 1 : -1; o.vx = dir * (o.t === 'dog' ? 3.2 : o.t === 'ball' ? 4.5 : 9.5);
      if (o.t === 'car') { o.x = -dir * 30; sfx.honk(); }
    }
    if (o.on) { o.x += o.vx * dt; if (o.t === 'dog' && Math.abs(o.x) > 12) o.vx = 0; }
    if (o.g.visible) {
      place(o.g, o.x, o.d);
      if (o.t === 'dog') o.g.rotation.y += o.vx > 0 ? -Math.PI / 2 : o.vx < 0 ? Math.PI / 2 : 0;
      if (o.t === 'car') o.g.userData.inner.rotation.y = o.vx >= 0 ? -Math.PI / 2 : Math.PI / 2;
      if (o.t === 'dog') { const lg = o.g.userData.legs; lg.forEach((l, i) => l.rotation.x = Math.sin(s.t * 14 + i * 1.6) * (o.vx ? .7 : .1)); o.g.userData.tail.rotation.z = Math.sin(s.t * 18) * .5; }
      if (o.t === 'ball' && o.ball) o.ball.rotation.z -= o.vx * dt / .22;
    }
    for (const r of rs) {
      if (r.crash > 0 || r.inv > 0) continue;
      const dx = Math.abs(r.x - o.x), dd = Math.abs(r.d - o.d);
      const hitW = o.t === 'car' ? 2.3 : o.r + .25, hitD = o.t === 'car' ? 1.3 : o.r * (o.t === 'puddle' ? .8 : 1) + .6;
      if (o.t === 'ramp') { if (dx < 1.3 && r.d > o.d - .2 && r.d < o.d + 1.4 && !r.air) { r.air = 1; r.vy = 6.2 + r.v * .12; if (r === p) { sfx.jump(); s.air = 0; } } continue; }
      if (r.air && r.y > .55 && o.t !== 'car') continue;
      if (dx < hitW && dd < hitD) {
        if (o.t === 'puddle') { if (r.wob <= 0) { r.wob = 1; if (r === p) { sfx.slip(); flash('Ça glisse !'); emit(wpos(r.x, r.d, .2), 20, 0x8ab4e0, 3, 3, .6); } } }
        else { crashOn(r, { cone: 'un cône', bin: 'une poubelle', dog: 'un chien', ball: 'un ballon', car: 'une voiture' }[o.t]); if (r === p) o.hit = 1; }
      }
    }
    // frôlement
    if (!o.passed && p.d > o.d + 1 && o.t !== 'ramp' && o.t !== 'puddle') {
      o.passed = 1;
      const dx = Math.abs(p.x - o.x) - (o.t === 'car' ? 2.3 : o.r + .25);
      if (!o.hit && p.crash <= 0 && dx >= 0 && dx < .9 && (o.t !== 'car' || o.on)) { addScore(60); addCombo(1, 'Frôlé !'); sfx.near(); }
    }
  }
  // portes-énigmes
  for (const g of s.gates) {
    if (g.memory && !g.memoShown && p.d > g.memoD - 25) { g.memoShown = 1; s.memo = { g, t: 4 }; sfx.memo(); }
    const rel = g.d - p.d;
    if (!g.shown && rel < s.dif.reveal && rel > 0) { g.shown = 1; s.quiz = g; }
    if (!g.done && p.d >= g.d) {
      g.done = 1; s.quiz = null;
      const lane = LANES.reduce((bi, x, i) => Math.abs(p.x - x) < Math.abs(p.x - LANES[bi]) ? i : bi, 0);
      const ok = lane === g.Q.correct;
      g.panels.forEach((m, i) => { m.emissive.set(i === g.Q.correct ? 0x1f8a3a : i === lane ? 0x8a1f1f : 0x000000); });
      if (ok) {
        s.good++; p.boost = 2.6; p.sprint = Math.min(1, p.sprint + .5); addScore(300); addCombo(2, 'Bonne réponse ! Boost'); sfx.good();
        emit(wpos(p.x, p.d, 1.4), 40, 0x43c46b, 5, 5, .8, 5);
      } else {
        s.bad++; p.v *= .55; p.wob = 1.2; s.combo = 0; flash('Raté ! C\'était ' + g.Q.answers[g.Q.correct], '#ffb0a0'); sfx.bad();
        emit(wpos(p.x, p.d, .3), 30, 0x6a4a2a, 3, 3, .8, 9);
        if (s.dif.penalty) hurt('Mauvaise porte !');
      }
    }
    for (const r of rs) if (r.ai && !r['g' + g.d] && r.d >= g.d) { r['g' + g.d] = 1; const lane = LANES.reduce((bi, x, i) => Math.abs(r.x - x) < Math.abs(r.x - LANES[bi]) ? i : bi, 0); if (lane === g.Q.correct) r.boost = 2.2; else { r.v *= .6; r.wob = 1; } }
  }
  if (s.memo) { s.memo.t -= dt; if (s.memo.t <= 0) s.memo = null; }
  // bonus
  for (const k of s.picks) {
    const rel = k.d - p.d; k.g.visible = rel > -10 && rel < 200 && (!k.got || k.gt > 0);
    if (!k.g.visible) continue;
    if (k.got) { k.gt -= dt; k.g.scale.setScalar(Math.max(.01, k.gt * 3)); k.g.position.y += dt * 3; continue; }
    k.g.rotation.y += dt * 3; k.g.position.y = height(k.d) + 1 + Math.sin(s.t * 4 + k.d) * .12;
    if (Math.abs(k.x - p.x) < .8 && Math.abs(k.d - p.d) < 1.2 && p.crash <= 0) {
      k.got = 1; k.gt = .3;
      if (k.t === 'candy') { s.candy++; addScore(10); p.sprint = Math.min(1, p.sprint + .04); sfx.candy(); }
      else if (k.t === 'soda') { p.sprint = 1; sfx.power(); flash('Canette : sprint plein !', '#ffd23f'); }
      else { p.hearts = Math.min(3, p.hearts + 1); sfx.power(); flash('Pansement +1', '#ffd2b0'); }
      emit(k.g.position, 12, 0xffd23f, 2, 2, .4, 2);
    }
  }
  if (s.comboT > 0) { s.comboT -= dt; if (s.comboT <= 0) s.combo = 0; }
  s.rank = [...rs].sort((a, b) => b.d - a.d).indexOf(p) + 1;
}
function updateRiders(dt) {
  const s = S, p = s.p, L = LV.len;
  for (const r of s.riders) {
    r.kick = Math.max(0, r.kick - dt); r.inv = Math.max(0, r.inv - dt); r.wob = Math.max(0, r.wob - dt); r.boost = Math.max(0, r.boost - dt);
    if (!r.ai) r.kcd -= dt;
    let target;
    if (s.count > 0) target = 0;
    else if (r.fin) target = 4;
    else if (r.ai) { const gap = r.d - p.d; target = r.base * (gap > 40 ? .9 : gap < -40 ? 1.13 : 1); }
    else target = r.sprinting ? 17.5 : 12.6;
    target *= 1 - slope(r.d) * 1.6; // ça monte = plus lent
    if (r.boost > 0) target += 5 * Math.min(1, r.boost);
    if (r.wob > 0) target *= .72;
    if (r.crash > 0) { r.crash -= dt; r.v = Math.max(0, r.v - 14 * dt); }
    else {
      r.v += clamp(target - r.v, -9 * dt, (r.boost > 0 ? 9 : 4.5) * dt);
      let st = r.steer || 0; if (r.wob > 0) st += Math.sin(s.t * 16 + r.d) * 1.1;
      r.steerV = damp(r.steerV, st, r.ai ? 6 : 10, dt);
      r.x += r.steerV * (r.ai ? 5 : 6.2) * dt;
    }
    r.x = clamp(r.x, -XMAX, XMAX);
    r.d += r.v * dt;
    if (r.air) { r.vy -= 18 * dt; r.y += r.vy * dt; if (r === p) s.air += dt; if (r.y <= 0) { r.y = 0; r.air = 0; r.vy = 0; if (r === p) { sfx.land(); emit(wpos(r.x, r.d, .1), 16, 0xc8b090, 3, 1.5, .5, 4); shake = .15; if (s.air > .5) { addScore(Math.round(s.air * 200)); addCombo(1, 'Saut de ' + s.air.toFixed(1) + ' s !'); } } } }
    if (!r.fin && r.d >= L) { r.fin = ++s.order; if (r === p) { p.place = r.fin; s.done = 1; sfx.win(); emit(wpos(p.x, p.d, 2), 80, 0xffd23f, 6, 6, 1.4, 4); emit(wpos(p.x, p.d, 2), 60, 0xff7a3c, 6, 6, 1.4, 4); setTimeout(() => endRace(true), 1600); } }
    // rendu
    wpos(r.x, r.d, r.y, r.m.root.position);
    r.m.root.rotation.y = -heading(r.d) + (r.crash > 0 ? r.spinY : 0) - r.steerV * .08;
    animateRider(r, dt);
    if (r.tag) r.tag.visible = Math.abs(r.d - p.d) < 45;
    if (r === p && r.v > 4 && !r.air && r.crash <= 0 && Math.random() < (r.sprinting ? .9 : .25)) emit(wpos(r.x, r.d + .6, .1), 1, LV.theme === 'park' ? 0xb08a5e : 0xbfb6a6, .6, 1, .5, 2);
    if (r.boost > 0 && Math.random() < .7) emit(wpos(r.x, r.d + .5, .8), 1, 0x43c46b, .5, 1, .5, 0);
  }
}

// ------------------------------------------------------------------ caméra
const camPos = new THREE.Vector3(), camLook = new THREE.Vector3(), tmp = new THREE.Vector3(), tmp2 = new THREE.Vector3();
function updateCamera(dt, rdt) {
  const p = S.p;
  const back = 6.2 + p.v * .08, up = 2.6 + p.v * .03;
  const target = wpos(p.x * .7, p.d - back, up + (p.air ? p.y * .5 : 0), tmp);
  camPos.x = damp(camPos.x, target.x, 5, rdt); camPos.y = damp(camPos.y, Math.max(target.y, height(p.d - back) + 1.2), 6, rdt); camPos.z = damp(camPos.z, target.z, 8, rdt);
  const look = wpos(p.x * .85, p.d + 9, 1.1 + p.y * .7, tmp2);
  camLook.lerp(look, 1 - Math.exp(-10 * rdt));
  camera.position.copy(camPos);
  if (shake > 0) { camera.position.x += rnd(-1, 1) * shake * .5; camera.position.y += rnd(-1, 1) * shake * .4; shake = Math.max(0, shake - rdt); }
  camera.up.set(Math.sin(-p.steerV * .05), 1, 0).normalize();
  camera.lookAt(camLook);
  const fov = 60 + clamp(p.v - 11, 0, 10) * 1.3 + (p.sprinting ? 6 : 0) + (p.boost > 0 ? 8 : 0);
  camera.fov = damp(camera.fov, fov, 4, rdt); camera.updateProjectionMatrix();
  // ombre qui suit
  wpos(0, p.d + 10, 0, sun.target.position);
  sun.position.copy(sun.target.position).add(world.userData.sunDir);
  if (LV.theme === 'night') {
    const ls = world.userData.lamps; let k = 0;
    for (const l of ls) { if (l.d > p.d - 8 && k < 4) { wpos(l.x, l.d, 4.6, lampLights[k].position); k++; } }
    wpos(p.x, p.d + .6, 1.1, headlight.position); wpos(p.x + p.steerV * 1.5, p.d + 14, 0, headlight.target.position);
  }
  updateSpeedLines(rdt, p.v, p.v > 14 || p.boost > 0 ? clamp((p.v - 13) / 6, .15, .55) : 0);
}

// =====================================================================
// HUD
// =====================================================================
const hud = { prog: [], last: {} };
function buildHud() {
  const pr = $('prog'); pr.innerHTML = '';
  hud.prog = S.riders.map(r => { const e = document.createElement(r.ai ? 'i' : 'b'); if (r.ai) e.style.background = '#' + r.shirt.toString(16).padStart(6, '0'); pr.appendChild(e); return e; });
  S.gates.forEach(g => { const e = document.createElement('i'); e.style.cssText = `left:${g.d / LV.len * 100}%;background:${g.memory ? '#a87af0' : '#ff7a3c'};height:14px;top:0;width:3px;opacity:.7`; pr.appendChild(e); });
}
function setText(id, v) { if (hud.last[id] !== v) { hud.last[id] = v; $(id).innerHTML = v; } }
function updateHud(dt) {
  const s = S, p = s.p;
  s.riders.forEach((r, i) => hud.prog[i].style.left = clamp(r.d / LV.len, 0, 1) * 100 + '%');
  const rk = s.rank || 6;
  setText('rank', `${rk}${rk === 1 ? 'er' : 'e'}<small>/6</small>`);
  $('rank').style.color = rk === 1 ? '#d9532a' : '';
  setText('lives', [0, 1, 2].map(i => `<span class="${i < p.hearts ? '' : 'off'}"></span>`).join(''));
  setText('score', s.score + ' pts');
  setText('combo', s.combo >= 2 ? `COMBO ×${mult().toFixed(1).replace('.0', '')}` : '');
  setText('speed', `${Math.round(p.v * 3.6)}<small>km/h</small>`);
  $('sprintbar').firstChild.style.height = `calc(${p.sprint * 100}% - 4px)`;
  // énigme ou mémoire
  const qz = $('quiz');
  if (s.memo) {
    qz.hidden = false;
    qz.querySelector('.q').textContent = 'Mémorise ce panneau !';
    const sp = qz.querySelectorAll('.a span'); s.memo.g.Q.show.forEach((x, i) => { sp[i].textContent = x; sp[i].style.background = '#7a4ad9'; });
    qz.querySelector('.t i').style.width = (s.memo.t / 4 * 100) + '%';
  } else if (s.quiz) {
    const g = s.quiz, rel = g.d - p.d;
    qz.hidden = false;
    qz.querySelector('.q').textContent = g.Q.q;
    const sp = qz.querySelectorAll('.a span'); g.Q.answers.forEach((a, i) => { sp[i].textContent = (g.memory ? '' : ['◀ ', '▲ ', '▶ '][i]) + a; sp[i].style.background = g.memory ? '#7a4ad9' : '#1b2552'; });
    qz.querySelector('.t i').style.width = clamp(rel / s.dif.reveal, 0, 1) * 100 + '%';
  } else qz.hidden = true;
  if (flashT > 0) { flashT -= dt; $('flash').style.opacity = Math.min(1, flashT * 2); } else $('flash').style.opacity = 0;
  const cd = s.count > 0 ? (Math.ceil(s.count) > 3 ? '' : String(Math.ceil(s.count))) : s.count > -.8 ? 'Partez !' : '';
  setText('cd', cd);
  if (wind) { wind.g.gain.value = save.sound ? clamp((p.v - 3) / 18, 0, 1) * .18 : 0; wind.f.frequency.value = 300 + p.v * 60; }
}

// =====================================================================
// Écrans
// =====================================================================
function tear(el) {
  const j = () => (1 + Math.random() * 3).toFixed(1), n = 12, p = [];
  for (let i = 0; i <= n; i++) p.push(`${(i * 100 / n).toFixed(1)}% ${j()}px`);
  for (let i = 1; i < 6; i++) p.push(`calc(100% - ${j()}px) ${(i * 100 / 6).toFixed(1)}%`);
  for (let i = n; i >= 0; i--) p.push(`${(i * 100 / n).toFixed(1)}% calc(100% - ${j()}px)`);
  for (let i = 5; i > 0; i--) p.push(`${j()}px ${(i * 100 / 6).toFixed(1)}%`);
  el.style.clipPath = `polygon(${p.join(',')})`;
}
const show = id => ['menu', 'how', 'paused', 'res'].forEach(o => $(o).hidden = o !== id);
function playing(on) { $('hud').hidden = !on; $('ctl').hidden = !on || !isTouch && !save.forcePads; $('pause').hidden = !on; }
let menuWorldFor = -1;
function renderMenu() {
  const firstNew = LEVELS.findIndex((l, i) => i < save.unlocked && !save.stars[i] && !save.best[i]);
  $('diff').innerHTML = DIFFS.map((d, i) => `<button data-d="${i}" aria-pressed="${i === save.diff}">${d.name}</button>`).join('');
  $('levels').innerHTML = LEVELS.map((l, i) => {
    const lock = i + 1 > save.unlocked, st = save.stars[i] || 0;
    return `<button class="lvb${i === firstNew ? ' cur' : ''}" data-l="${i}" ${lock ? 'disabled' : ''}>${i === firstNew ? '<span class="here paper hand torn">commence ici</span>' : ''}<span class="n">${i + 1}</span><span><span class="t">${l.name}</span><small>${lock ? 'termine le précédent dans le top 3' : l.desc + (save.best[i] ? ' · record ' + save.best[i] : '')}</small></span><span class="st">${'★'.repeat(st)}${'☆'.repeat(3 - st)}</span></button>`;
  }).join('');
  $('levels').querySelectorAll('.torn').forEach(tear);
  $('sndBtn').textContent = 'Son : ' + (save.sound ? 'oui' : 'non');
  mode = 'menu'; show('menu'); playing(false);
  const want = 0;
  if (menuWorldFor !== want || S) { S = null; buildWorld(want, save.diff, true); menuWorldFor = want; menuRiders(); }
}
let menuRs = [];
function menuRiders() {
  menuRs = [...RIVALS, PLAYER].map((c, i) => { const m = makeRiderModel(c); world.add(m.root); return { m, x: -3.5 + i * 1.4, d: 8 + (i % 2) * 2.2, v: 7 + i * .3, crankA: i, steerV: 0, kick: 0, crash: 0 }; });
  if (pts) scene.remove(pts);
}
function menuFrame(dt) {
  menuT += dt;
  for (const r of menuRs) {
    r.d += r.v * dt; if (r.d > 160) r.d -= 160;
    r.steerV = Math.sin(menuT * .7 + r.x) * .3; r.x += r.steerV * dt;
    wpos(r.x, r.d, 0, r.m.root.position); r.m.root.rotation.y = -heading(r.d);
    animateRider(r, dt);
  }
  const lead = menuRs[2] || { d: 40 };
  const a = menuT * .12;
  const c = wpos(0, 30 + Math.sin(a) * 6, 0);
  camera.position.set(c.x + Math.sin(a) * 2.5 + 2, c.y + 2.6 + Math.sin(menuT * .3) * .4, c.z + 13 + Math.cos(a) * 3);
  camera.up.set(0, 1, 0); camera.lookAt(wpos(0, 26, 2.2)); camera.fov = 55; camera.updateProjectionMatrix();
  wpos(0, 30, 0, sun.target.position); sun.position.copy(sun.target.position).add(world.userData.sunDir);
  slMat.opacity = 0;
}
function start(li) {
  audio(); newGame(li); menuWorldFor = -1; mode = 'play'; show(null); playing(true); buildHud(); hud.last = {};
}
function endRace(ok) {
  if (mode !== 'play') return;
  mode = 'end'; playing(false);
  const s = S, li = s.li, place = ok ? s.p.place : 0;
  const placeBonus = ok ? [0, 1000, 700, 450, 250, 120, 50][place] : 0;
  const brain = s.good * 150;
  const diffMul = [1, 1.25, 1.6][save.diff];
  const total = Math.round((s.score + placeBonus + brain + (ok ? s.p.hearts * 100 : 0)) * diffMul);
  const stars = !ok ? 0 : place === 1 ? 3 : place <= 2 ? 2 : place <= 3 ? 1 : 0;
  if (ok && place <= 3 && save.unlocked < li + 2) save.unlocked = Math.min(LEVELS.length, li + 2);
  if (total > (save.best[li] || 0)) save.best[li] = total;
  if (stars > (save.stars[li] || 0)) save.stars[li] = stars;
  store();
  $('rTitle').textContent = !ok ? 'Abandon !' : place === 1 ? '1er !' : place + 'e';
  $('rStars').textContent = '★'.repeat(stars) + '☆'.repeat(3 - stars);
  $('rStat').innerHTML = [
    ['Parcours', LV.name], ['Difficulté', s.dif.name], ['Énigmes réussies', `${s.good} / ${s.gates.length}`], ['Rivaux renversés', s.kicks],
    ['Meilleur combo', s.best], ['Chutes', s.falls], ['Score', total], ['Record', save.best[li]],
  ].map(([a, b]) => `<span>${a}</span><span>${b}</span>`).join('');
  $('rNext').hidden = !(li + 1 < LEVELS.length && save.unlocked > li + 1);
  $('rAgain').textContent = !ok || place > 3 ? 'Réessayer' : 'Rejouer';
  show('res'); tear($('res').querySelector('.torn'));
}
const pause = () => { if (mode === 'play' && !S.done) { mode = 'pause'; show('paused'); } };

// =====================================================================
// Entrées
// =====================================================================
function bindUi() {
  document.querySelectorAll('.torn').forEach(tear);
  $('levels').addEventListener('click', e => { const b = e.target.closest('button'); if (b && !b.disabled) start(+b.dataset.l); });
  $('diff').addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; save.diff = +b.dataset.d; store(); renderMenu(); });
  $('howBtn').onclick = () => show('how');
  $('howBack').onclick = () => show('menu');
  $('sndBtn').onclick = () => { save.sound = !save.sound; store(); audio(); $('sndBtn').textContent = 'Son : ' + (save.sound ? 'oui' : 'non'); };
  $('qBtn').onclick = () => { save.quality = (save.quality + 2) % 3; store(); applyQuality(); };
  $('pause').onclick = pause;
  $('resume').onclick = () => { mode = 'play'; show(null); };
  $('quit').onclick = renderMenu;
  $('rAgain').onclick = () => start(S.li);
  $('rNext').onclick = () => start(S.li + 1);
  $('rMenu').onclick = renderMenu;
  document.addEventListener('visibilitychange', () => { if (document.hidden) pause(); });
  const hold = (id, key) => {
    const el = $(id);
    const on = e => { e.preventDefault(); input[key] = 1; el.classList.add('on'); };
    const off = e => { e.preventDefault(); input[key] = 0; el.classList.remove('on'); };
    el.addEventListener('pointerdown', on); el.addEventListener('pointerup', off);
    el.addEventListener('pointercancel', off); el.addEventListener('pointerleave', off);
  };
  hold('bL', 'l'); hold('bR', 'r'); hold('bS', 's');
  for (const [id, d] of [['kL', -1], ['kR', 1]]) {
    const el = $(id);
    el.addEventListener('pointerdown', e => { e.preventDefault(); el.classList.add('on'); if (mode === 'play') startKick(S.p, d); });
    for (const ev of ['pointerup', 'pointercancel', 'pointerleave']) el.addEventListener(ev, () => el.classList.remove('on'));
  }
  const keymap = { ArrowLeft: 'l', a: 'l', ArrowRight: 'r', d: 'r', ' ': 's', Shift: 's', ArrowUp: 's', w: 's' };
  addEventListener('keydown', e => {
    const k = e.key.length === 1 ? e.key.toLowerCase() : e.key;
    if (keymap[k]) { input[keymap[k]] = 1; e.preventDefault(); }
    if (mode === 'play' && !e.repeat) { if (k === 'q' || k === 'z' || k === 'j') startKick(S.p, -1); if (k === 'e' || k === 'x' || k === 'l') startKick(S.p, 1); }
    if (k === 'p' || k === 'Escape') { if (mode === 'play') pause(); else if (mode === 'pause') { mode = 'play'; show(null); } }
  });
  addEventListener('keyup', e => { const k = e.key.length === 1 ? e.key.toLowerCase() : e.key; if (keymap[k]) input[keymap[k]] = 0; });
  // PWA
  let deferred = null;
  addEventListener('beforeinstallprompt', e => { e.preventDefault(); deferred = e; $('inst').innerHTML = '<button class="btn alt" id="instBtn">Installer le jeu</button>'; $('instBtn').onclick = () => { deferred.prompt(); deferred = null; $('inst').textContent = ''; }; });
  if ('serviceWorker' in navigator) { try { navigator.serviceWorker.register('sw.js').catch(() => { }); } catch (e) { } }
  if (/iphone|ipad/i.test(navigator.userAgent) && !navigator.standalone) $('inst').textContent = 'Sur iPhone : Partager puis « Sur l’écran d’accueil » pour l’installer.';
}

// =====================================================================
// Boucle
// =====================================================================
let last = performance.now(), fpsAcc = 0, fpsN = 0, lowFps = 0;
function frame(now) {
  requestAnimationFrame(frame);
  const rdt = Math.min(.05, (now - last) / 1000); last = now;
  try {
    if (slowT > 0) { slowT -= rdt; timeScale = damp(timeScale, .3, 20, rdt); } else timeScale = damp(timeScale, 1, 6, rdt);
    const dt = rdt * timeScale;
    if (mode === 'play' && S) { update(dt); updateParts(dt); updateCamera(dt, rdt); updateHud(rdt); }
    else if ((mode === 'pause' || mode === 'end') && S) { updateParts(rdt * .3); }
    else if (mode === 'menu') menuFrame(rdt);
    renderer.render(scene, camera);
    // qualité auto : si le téléphone peine, on baisse d'un cran
    fpsAcc += rdt; fpsN++;
    if (fpsAcc > 3) { const fps = fpsN / fpsAcc; fpsAcc = 0; fpsN = 0; if (fps < 32 && save.quality > 0 && mode === 'play') { if (++lowFps >= 2) { save.quality--; lowFps = 0; store(); applyQuality(); flash('Qualité réduite pour la fluidité'); } } else lowFps = 0; }
  } catch (e) { if (!frame.err) { frame.err = 1; window.__err && window.__err(e.message + ' [boucle]'); } }
}

// =====================================================================
// Démarrage
// =====================================================================
function boot() {
  makeTextures(); makeShared();
  bindUi();
  applyQuality();
  renderMenu();
  $('loading').hidden = true;
  requestAnimationFrame(frame);
}
const fontsReady = document.fonts && document.fonts.ready ? Promise.race([document.fonts.ready, new Promise(r => setTimeout(r, 2500))]) : Promise.resolve();
fontsReady.then(boot).catch(e => window.__err && window.__err(e.message));
