"""Bruitages et musique générés par synthèse (aucun échantillon tiers)."""
import numpy as np, wave, os, sys
SR = 44100; R = np.random.default_rng(3); OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
T = lambda d: np.arange(int(SR * d)) / SR
def band(x, lo, hi, w=None):
    f = np.fft.rfftfreq(len(x), 1 / SR); g = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4); return np.fft.irfft(np.fft.rfft(x) * g, len(x))
noise = lambda d, lo, hi: (lambda x: x / np.abs(x).max())(band(R.normal(size=int(SR * d)), lo, hi))
def save(n, x, peak=.85, loop=False):
    if not loop: k = min(400, len(x) // 4); x[-k:] *= np.linspace(1, 0, k)
    x = x / np.abs(x).max() * peak
    with wave.open(f'{OUT}/{n}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
def modal(d, f0, ratios, dec, amps): t = T(d); return sum(a * np.exp(-t * k) * np.sin(2 * np.pi * f0 * r * t) for r, k, a in zip(ratios, dec, amps))
def at(buf, x, s, g=1): i = int(s * SR); n = min(len(x), len(buf) - i); buf[i:i + n] += x[:n] * g
# cloche d'école électrique : timbre de cloche frappé 14 fois par seconde
b = np.zeros(int(SR * 2.4)); st = modal(1.2, 1050, [1, 1.51, 2.32, 3.01, 4.2, 5.43], [4, 5, 7, 9, 13, 18], [1, .7, .6, .45, .3, .2])
for k in range(20): at(b, st, k * .072, R.uniform(.8, 1))
save('bell', b)
save('tick', modal(.25, 780, [1, 2.76], [22, 40], [1, .4]))
t = T(.22); save('kick', noise(.22, 300, 2600) * np.sin(np.pi * t / .22) ** 2 * np.exp(-t * 9), .6)
t = T(.5); save('hit', np.sin(2 * np.pi * (55 * t + 3.2 * (1 - np.exp(-t * 28)))) * np.exp(-t * 13) + .7 * noise(.5, 200, 3800) * np.exp(-t * 32))
c = np.zeros(int(SR * 1.3)); t = T(.5); at(c, np.sin(2 * np.pi * (48 * t + 3 * (1 - np.exp(-t * 25)))) * np.exp(-t * 10) + noise(.5, 150, 5000) * np.exp(-t * 20), 0)
for s, g in ((.05, .5), (.17, .35), (.33, .28), (.52, .16)): at(c, modal(.6, R.uniform(620, 1500), [1, 1.83, 2.71, 4.3], [9, 13, 18, 26], [1, .8, .6, .4]), s, g * .6); at(c, noise(.2, 400, 6000) * np.exp(-T(.2) * 35), s, g)
at(c, noise(.7, 900, 6500) * np.exp(-T(.7) * 5), .1, .22); save('crash', c)
t = T(.35); save('jump', noise(.35, 400, 3500) * np.sin(np.pi * t / .35) ** 1.5 + .35 * modal(.35, 190, [1, 2.4], [16, 24], [1, .5]), .55)
t = T(.35); save('land', np.sin(2 * np.pi * (62 * t + 1.6 * (1 - np.exp(-t * 30)))) * np.exp(-t * 17) + .35 * noise(.35, 500, 5000) * np.exp(-t * 28))
t = T(.8); s = noise(.8, 500, 7500) * np.exp(-t * 6) * (1 - np.exp(-t * 60))
for _ in range(16): f = R.uniform(500, 1800); q = T(.05); at(s, np.sin(2 * np.pi * (f * q + 5000 * q * q)) * np.exp(-q * 70), R.uniform(.05, .6), .25)
save('splash', s, .7); t = T(.28); save('near', noise(.28, 700, 5000) * np.exp(-((t - .12) / .055) ** 2), .6)
plk = lambda f, d=.7: modal(d, f, [1, 2, 3, 4.02], [6, 9, 13, 18], [1, .45, .2, .1])
def seq(n, fs, dt, p=.7): b = np.zeros(int(SR * (dt * len(fs) + .7))); [at(b, plk(f), i * dt) for i, f in enumerate(fs)]; save(n, b, p)
seq('candy', [1318.5, 1760], .05, .5); seq('good', [523.25, 659.26, 783.99, 1046.5], .07); seq('power', [392, 587.33, 783.99, 1174.7], .06); seq('memo', [659.26, 987.77, 830.6], .13, .6); seq('win', [523.25, 523.25, 659.26, 783.99, 659.26, 783.99, 1046.5], .13)
t = T(.6); save('bad', sum(np.sign(np.sin(2 * np.pi * f * t)) * np.exp(-t * 5) for f in (146.8, 155.6)) @ np.eye(1) if False else band(sum(np.sign(np.sin(2 * np.pi * f * t)) for f in (146.8, 155.6)) * np.exp(-t * 5), 80, 1400), .55)
t = T(.75); e = np.minimum(1, t * 40) * np.minimum(1, (.75 - t) * 25); save('horn', band(sum(np.sign(np.sin(2 * np.pi * f * t)) for f in (415, 523)), 300, 2800) * e, .6)
b = np.zeros(int(SR * .75))
for s, g in ((0, 1), (.34, .85)):
    q = T(.19); f = 420 + 330 * np.sin(np.pi * np.minimum(1, q / .16)) ; ph = 2 * np.pi * np.cumsum(f) / SR; v = sum(np.sin(ph * k) / k ** .7 for k in range(1, 14)); at(b, (band(v, 500, 2100) + .35 * noise(.19, 700, 3500)) * np.sin(np.pi * q / .19) ** .7, s, g)
save('bark', b, .7)
def loop(x): k = SR // 2; y = x[:-k].copy(); r = np.linspace(0, 1, k); y[:k] = x[:k] * np.sqrt(r) + x[-k:] * np.sqrt(1 - r); return y
w = noise(4.5, 120, 900); w *= 1 + .35 * np.sin(2 * np.pi * T(4.5) * .5) ; save('wind', loop(w), .7, True); save('tyre', loop(noise(3.5, 70, 420) + .35 * noise(3.5, 900, 2600)), .6, True)
b = np.zeros(SR); cl = noise(.012, 2500, 9000) * np.exp(-T(.012) * 380); [at(b, cl, k / 24, R.uniform(.8, 1)) for k in range(24)]; save('wheel', b, .5, True)
# musique : 8 mesures à 126 bpm, basse, ukulélé, claquements, sifflet
bt = 60 / 126; L = int(SR * bt * 32); m = np.zeros(L); chords = [(261.63, 329.63, 392), (196, 246.94, 392), (220, 261.63, 329.63), (174.61, 220, 349.23)] * 2; mel = [784, 0, 880, 784, 659, 0, 587, 659, 587, 0, 659, 587, 494, 0, 392, 494, 523, 0, 659, 784, 880, 0, 784, 659, 698, 659, 587, 523, 587, 0, 0, 0]
def wrap(x, s, g): i = int(s * SR) % L; n = min(len(x), L - i); m[i:i + n] += x[:n] * g; r = x[n:]; m[:len(r)] += r * g
for br, ch in enumerate(chords):
    for bb in range(4):
        s = (br * 4 + bb) * bt; q = T(.32); wrap(np.sin(2 * np.pi * ch[0] / 2 * q) * np.exp(-q * 7) + .3 * np.sin(2 * np.pi * ch[0] * q) * np.exp(-q * 11), s, .55 if bb % 2 == 0 else .3); q = T(.16); wrap(np.sin(2 * np.pi * (50 * q + 2.6 * (1 - np.exp(-q * 32)))) * np.exp(-q * 17), s, .6 if bb % 2 == 0 else 0)
        if bb % 2: wrap(noise(.12, 1200, 6000) * np.exp(-T(.12) * 38), s, .32)
        for h in (0, .5): wrap(noise(.04, 6000, 14000) * np.exp(-T(.04) * 110), s + h * bt, .09); [wrap(plk(f * 2, .4), s + (h + .02 * i) * bt + (.25 * bt if h else 0), .13) for i, f in enumerate(ch)]
for rep in (0,):
    for i, f in enumerate(mel):
        if f: q = T(bt * .95); wrap((np.sin(2 * np.pi * f * q + 5 * .02 * np.sin(2 * np.pi * 5.5 * q)) + .02 * noise(bt * .95, 1500, 5000)[:len(q)]) * np.minimum(1, q * 45) * np.exp(-q * 2.2), i * bt, .20)
save('music', m, .75, True)
# --- poursuite : battement de cœur, alerte, boucle de tension à 150 bpm (4 mesures en mi mineur)
b = np.zeros(int(SR * .5)); t = T(.22); th = np.sin(2 * np.pi * (46 * t + 1.4 * (1 - np.exp(-t * 40)))) * np.exp(-t * 20); th2 = th + .3 * modal(.22, 118, [1, 1.6], [26, 34], [1, .5]); at(b, th2, 0); at(b, th2, .17, .7); save('heart', b, .85)
t = T(.42); e = np.minimum(1, t * 60) * np.exp(-t * 5); g = np.where(t < .13, 740, 1108.7); save('warn', band(np.sign(np.sin(2 * np.pi * np.cumsum(g) / SR)), 300, 4200) * e, .55)
bt = 60 / 150; L = int(SR * bt * 16); m = np.zeros(L); bass = [82.41, 82.41, 98, 82.41, 73.42, 82.41, 110, 98]
for i in range(64):
    s = i * bt / 4; q = T(bt / 4); f = bass[(i // 8) % 8] * (2 if i % 8 in (3, 6) else 1); wrap(band(np.sign(np.sin(2 * np.pi * f * q)), 40, 520 + 260 * np.sin(i / 64 * 2 * np.pi)) * np.exp(-q * 9) * np.minimum(1, q * 300), s, .42)
    if i % 4 == 0: q = T(.2); wrap(np.sin(2 * np.pi * (48 * q + 3 * (1 - np.exp(-q * 34)))) * np.exp(-q * 15), s, .85)
    if i % 8 == 4: wrap(noise(.16, 900, 6500) * np.exp(-T(.16) * 26), s, .5)
    wrap(noise(.03, 7000, 15000) * np.exp(-T(.03) * 130), s, .13 if i % 2 else .2)
for i, f in enumerate([329.63, 0, 392, 329.63, 466.16, 0, 440, 392]): 
    if f: q = T(bt * 1.8); wrap(sum(band(np.sign(np.sin(2 * np.pi * f * d * q)), 200, 1700) for d in (1, 1.006)) * np.minimum(1, q * 12) * np.exp(-q * 2.2), i * bt * 2, .13)
save('chase', m, .75, True)
