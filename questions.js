// Générateur d'énigmes pour les portes. Chaque énigme : { q, answers: [3 textes], correct: index }.
// tier 1 = facile … 5 = très dur.

const NAMES = ['Léo', 'Zoé', 'Max', 'Inès', 'Sami', 'Lina', 'Tom', 'Jade', 'Noé', 'Emma'];
export const SYMBOLS = ['▲', '●', '■', '★', '◆', '✚'];

function pick(R, arr) { return arr[Math.floor(R() * arr.length)]; }
function int(R, a, b) { return a + Math.floor(R() * (b - a + 1)); }
function shuffle(R, arr) { for (let i = arr.length - 1; i > 0; i--) { const j = Math.floor(R() * (i + 1)); [arr[i], arr[j]] = [arr[j], arr[i]]; } return arr; }

// Construit 3 réponses : la bonne + 2 leurres distincts et plausibles.
function pack(R, q, good, lures) {
  const g = String(good), seen = new Set([g]), out = [g];
  for (const l of lures) { const s = String(l); if (!seen.has(s) && out.length < 3) { seen.add(s); out.push(s); } }
  let k = 1;
  while (out.length < 3) { const s = String(typeof good === 'number' ? good + k * (R() < .5 ? -1 : 1) * int(R, 1, 3) : g + k); if (!seen.has(s)) { seen.add(s); out.push(s); } k++; }
  shuffle(R, out);
  return { q, answers: out, correct: out.indexOf(g) };
}
const near = (R, n, spread = 3) => [n + int(R, 1, spread), n - int(R, 1, spread), n + 10, n - 10];

const GEN = {
  add: (R, t) => { const m = t < 2 ? 9 : 45; const a = int(R, 2, m), b = int(R, 2, m); return pack(R, `${a} + ${b} = ?`, a + b, near(R, a + b)); },
  sub: (R, t) => { const m = t < 2 ? 15 : 90; const a = int(R, 6, m), b = int(R, 2, a - 1); return pack(R, `${a} − ${b} = ?`, a - b, near(R, a - b)); },
  mul: (R, t) => { const a = int(R, 2, t < 3 ? 9 : 12), b = int(R, 3, 9); return pack(R, `${a} × ${b} = ?`, a * b, [a * b + a, a * b - b, (a + 1) * b]); },
  missing: (R) => { const a = int(R, 3, 9), b = int(R, 3, 9); return pack(R, `? × ${b} = ${a * b}`, a, [a + 1, a - 1, b]); },
  arith: (R, t) => { const a = int(R, 1, 20), k = int(R, 2, t < 3 ? 5 : 9); const s = [a, a + k, a + 2 * k, a + 3 * k]; return pack(R, `${s.join(', ')}, ?`, a + 4 * k, [a + 4 * k + 1, a + 5 * k, a + 3 * k + 2]); },
  geom: (R) => { const a = int(R, 1, 4), k = int(R, 2, 3); const s = [a, a * k, a * k * k, a * k ** 3]; return pack(R, `${s.join(', ')}, ?`, a * k ** 4, [a * k ** 3 * 2 + (k === 2 ? 1 : 0), a * k ** 3 + a * k * k, a * k ** 4 + k]); },
  squares: (R) => { const o = int(R, 1, 4); const s = [o, o + 1, o + 2, o + 3].map(n => n * n); return pack(R, `${s.join(', ')}, ?`, (o + 4) ** 2, [(o + 4) ** 2 - 1, s[3] + (s[3] - s[2]), (o + 4) ** 2 + o]); },
  fibo: (R) => { let a = int(R, 1, 3), b = int(R, a, 5); const s = [a, b]; for (let i = 0; i < 3; i++) s.push(s[s.length - 1] + s[s.length - 2]); const n = s[3] + s[4]; return pack(R, `${s.join(', ')}, ?`, n, [n + 1, s[4] * 2, n - 2]); },
  prio: (R) => { const a = int(R, 2, 9), b = int(R, 2, 6), c = int(R, 2, 6); return pack(R, `${a} + ${b} × ${c} = ?`, a + b * c, [(a + b) * c, a * b + c, a + b + c]); },
  intrus: (R) => { const k = pick(R, [3, 4, 5, 6, 7]); const m = shuffle(R, [2, 3, 4, 5, 6, 7, 8]).slice(0, 2).map(n => n * k); let x; do { x = int(R, 10, 60); } while (x % k === 0); return pack(R, `L'intrus ? (pas multiple de ${k})`, x, m); },
  bigger: (R) => { const f = shuffle(R, [['1/2', .5], ['1/3', 1 / 3], ['3/4', .75], ['2/3', 2 / 3], ['1/4', .25], ['3/5', .6], ['5/6', 5 / 6]]).slice(0, 3); const best = f.reduce((a, b) => b[1] > a[1] ? b : a); return pack(R, 'La plus grande fraction ?', best[0], f.filter(x => x !== best).map(x => x[0])); },
  logic: (R) => { const n = shuffle(R, NAMES.slice()).slice(0, 3); return pack(R, `${n[0]} > ${n[1]} et ${n[1]} > ${n[2]}. Le plus petit ?`, n[2], [n[0], n[1]]); },
  logic2: (R) => { const n = shuffle(R, NAMES.slice()).slice(0, 3); return pack(R, `${n[0]} arrive avant ${n[1]}, ${n[2]} après ${n[1]}. Qui est 2e ?`, n[1], [n[0], n[2]]); },
  clock: (R) => { const h = int(R, 13, 17), m = int(R, 1, 5) * 10, add = pick(R, [25, 35, 45, 50]); const t = h * 60 + m + add; const f = x => `${Math.floor(x / 60)}h${String(x % 60).padStart(2, '0')}`; return pack(R, `${f(h * 60 + m)} + ${add} min = ?`, f(t), [f(t + 10), f(t - 10), f(t + 60)]); },
  pct: (R) => { const p = pick(R, [10, 20, 25, 50]), n = pick(R, [40, 60, 80, 120, 150, 200]); const v = n * p / 100; return pack(R, `${p} % de ${n} = ?`, v, [v * 2, v + 10, n - v]); },
  half: (R) => { const n = int(R, 3, 30) * 2; return pack(R, `Le double de la moitié de ${n} ?`, n, [n / 2, n * 2, n + 2]); },
};
const TIERS = {
  1: ['add', 'sub', 'add', 'arith'],
  2: ['add', 'sub', 'mul', 'arith', 'missing', 'half'],
  3: ['mul', 'missing', 'arith', 'squares', 'prio', 'intrus', 'logic'],
  4: ['prio', 'geom', 'fibo', 'intrus', 'bigger', 'logic', 'logic2', 'clock'],
  5: ['geom', 'fibo', 'squares', 'bigger', 'logic2', 'clock', 'pct', 'prio'],
};
export function makeQuestion(R, tier) {
  const t = Math.max(1, Math.min(5, tier));
  return GEN[pick(R, TIERS[t])](R, t);
}
// Énigme de mémoire : on montre 3 symboles, la porte demande l'un d'eux.
export function makeMemory(R, tier) {
  const s = shuffle(R, SYMBOLS.slice()).slice(0, 3);
  const pos = tier < 3 ? int(R, 0, 2) : int(R, 0, 3);
  if (pos === 3) {
    const absent = SYMBOLS.filter(x => !s.includes(x));
    return { show: s, ...pack(R, 'Quel symbole n’était PAS sur le panneau ?', pick(R, absent), shuffle(R, s.slice()).slice(0, 2)) };
  }
  const where = ['à gauche', 'au milieu', 'à droite'][pos];
  const others = shuffle(R, SYMBOLS.filter(x => x !== s[pos])).slice(0, 2);
  // Les leurres viennent surtout du panneau lui-même pour forcer à bien retenir l'ordre.
  const lures = s.filter((x, i) => i !== pos).concat(others);
  return { show: s, ...pack(R, `Quel symbole était ${where} ?`, s[pos], lures) };
}
