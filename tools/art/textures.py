"""Textures répétables générées par calcul : couleur (_c), relief (_n), rugosité dans l'alpha de _m (lissage Unity)."""
import numpy as np, os, sys
from PIL import Image, ImageDraw, ImageFilter
N = 1024; rng = np.random.default_rng(4)
def fbm(beta=1.8, lo=2, hi=400, seed=None, n=N):
    r = np.random.default_rng(seed) if seed is not None else rng
    f = np.fft.fftfreq(n) * n; k = np.hypot(*np.meshgrid(f, f)); a = np.where((k >= lo) & (k <= hi), 1 / np.maximum(k, 1) ** beta, 0)
    x = np.fft.ifft2(np.fft.fft2(r.normal(size=(n, n))) * a).real; return (x - x.mean()) / x.std()
def rgb(h): return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
def mix(a, b, t): t = np.clip(t, 0, 1)[..., None]; return a * (1 - t) + b * t
def save(out, name, col, h, rough, amp=4.0, metal=0):
    Image.fromarray((np.clip(col, 0, 1) * 255).astype('uint8')).save(f'{out}/{name}_c.png')
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * amp; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * amp
    n = np.stack([-gx, gy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); Image.fromarray(((n * .5 + .5) * 255).astype('uint8')).save(f'{out}/{name}_n.png')
    m = np.zeros((*h.shape, 4)); m[..., 0] = metal; m[..., 3] = 1 - np.clip(rough, 0, 1); Image.fromarray((m * 255).astype('uint8'), 'RGBA').save(f'{out}/{name}_m.png')
def blocks(rows, cols, shift, gap, soft=2.0, jitter=.0):
    """Appareillage de briques, pavés ou tuiles : masque de joint, identifiant, coordonnées locales."""
    y, x = np.mgrid[0:N, 0:N] / N; r = np.floor(y * rows); xx = (x * cols + (r % 2) * shift) % cols; c = np.floor(xx); u, v = xx - c, y * rows - r
    d = np.minimum(np.minimum(u, 1 - u) / cols, np.minimum(v, 1 - v) / rows) * N; m = np.clip((d - gap) / soft, 0, 1)
    ids = (r * 131 + c * 17).astype(int); t = np.random.default_rng(9).random(ids.max() + 1)[ids]; return m, t, u, v
def make(out):
    os.makedirs(out, exist_ok=True); g = lambda s, b=0, lo=1, hi=500: fbm(b, lo, hi, s)
    # asphalte usé : granulats, réparations, fissures
    gr = g(1, .15, 60, 512); big = g(2, 2.2, 1, 12); cr = np.abs(g(3, 1.6, 2, 90)); crack = np.clip(1 - cr / .022, 0, 1) * (g(4, 2, 1, 5) > .35)
    v = .235 + .035 * gr + .022 * big - .15 * crack; col = np.stack([v * 1.01, v, v * .985], -1); col = mix(col, rgb('#8f8a82'), np.clip(gr - 1.7, 0, 1) * .6); save(out, 'asphalte', col, gr * .16 - crack * .9, .86 - .05 * big + .05 * gr, 1.4)
    # dalles de trottoir
    m, t, u, vv = blocks(4, 4, 0, 3, 4); fine = g(5, .4, 40, 512); st = g(6, 2, 1, 20); v = (.56 + .07 * (t - .5) + .035 * st + .02 * fine) * (.55 + .45 * m); save(out, 'dalles', np.stack([v * 1.03, v, v * .94], -1), m * 1.6 + fine * .07, .85 + .05 * st, 1.5)
    # briques
    m, t, u, vv = blocks(16, 6, .5, 5, 3); fine = g(7, .5, 30, 512); st = g(8, 1.8, 1, 30); br = mix(rgb('#9c4a34'), rgb('#6e3226'), t)
    br = mix(br, rgb('#b87a5c'), np.clip((t - .82) * 4, 0, 1)); br = br * (1 + .07 * fine + .06 * st)[..., None]; col = mix(rgb('#b5aa98') * (1 + .05 * fine)[..., None], br, m); save(out, 'briques', col, m * 1.9 + fine * .1, .84 + .04 * fine, 1.5)
    # enduit
    fine = g(9, .7, 20, 512); st = g(10, 2.2, 1, 14); y = np.mgrid[0:N, 0:N][0] / N; col = np.ones((N, N, 3)) * (.86 + .025 * fine + .03 * st)[..., None]; save(out, 'enduit', col, fine * .3, .9 + 0 * fine, .8)
    # tuiles canal
    rows, cols = 10, 12; Y, X = np.mgrid[0:N, 0:N] / N; u = (X * cols) % 1; v = (Y * rows) % 1; ids = (np.floor(Y * rows) * 37 + np.floor(X * cols)).astype(int); t = np.random.default_rng(3).random(ids.max() + 1)[ids]; prof = np.sin(u * np.pi) ** .6; st = g(12, 1.7, 1, 60)
    col = mix(rgb('#a8553a'), rgb('#7a3b2a'), t); col = mix(col, rgb('#5d5647'), np.clip(st * .35, 0, .5)) * (.45 + .55 * prof)[..., None] * (.62 + .38 * np.clip(v * 7, 0, 1))[..., None]; save(out, 'tuiles', col, prof * 9 + v * 5, .82 + 0 * st, .8)
    # herbe
    a = g(13, .5, 50, 512); b = g(14, 1.9, 1, 25); col = mix(rgb('#3f5a22'), rgb('#7d8f3f'), .45 + .22 * a + .16 * b); col = mix(col, rgb('#8a7a4d'), np.clip(b - 1.4, 0, 1) * .6); save(out, 'herbe', col, a * .6, .95 + 0 * a, 1.2)
    # feuillage opaque (haies), écorce, bois, béton peint
    a = g(15, .8, 25, 300); col = mix(rgb('#1c3313'), rgb('#5d8034'), .42 + .3 * a); save(out, 'haie', col, a * 1.5, .75 + 0 * a, 1.6)
    X = np.mgrid[0:N, 0:N][1]; z = np.roll(g(16, 1.1, 6, 200), 0); z = np.repeat(np.repeat(z[::8, :], 8, 0), 1, 1); z = np.array(Image.fromarray(((z + 4) / 8 * 255).clip(0, 255).astype('uint8')).filter(ImageFilter.GaussianBlur(3))) / 255 * 8 - 4
    save(out, 'ecorce', mix(rgb('#3d3026'), rgb('#8b7a66'), .45 + .3 * z), z * .9, .92 + 0 * z, 1.6)
    save(out, 'bois', mix(rgb('#7a5432'), rgb('#b58a5a'), .5 + .25 * z), z * .3, .6 + 0 * z, 1.2)
    # tissus
    n = 256; Y, X = np.mgrid[0:N, 0:N]; w = np.sin(X * 2 * np.pi * 128 / N) * np.sin(Y * 2 * np.pi * 128 / N); f = g(17, .4, 40, 512); save(out, 'tissu', np.ones((N, N, 3)) * (.93 + .045 * w + .018 * f)[..., None], w * .5 + f * .15, .9 + 0 * w, 1)
    tw = np.sin((X + Y) * 2 * np.pi * 96 / N); th = g(18, .9, 8, 400); save(out, 'denim', np.ones((N, N, 3)) * (.82 + .10 * tw + .07 * th)[..., None], tw * .5, .93 + 0 * tw, 1)
    p = g(19, .6, 40, 300); q = g(20, 1.8, 2, 40); save(out, 'peau', np.stack([.965 + .012 * q, .945 + .02 * q + .008 * p, .94 + .02 * q + .008 * p], -1), p * .10, .50 + .05 * q, 1)
    # œil (projection de face)
    n = 512; Y, X = (np.mgrid[0:n, 0:n] - n / 2 + .5) / (n / 2); r = np.hypot(X, Y); an = np.arctan2(Y, X); fib = np.interp((an + np.pi) / 2 / np.pi * 180, np.arange(181), np.random.default_rng(5).random(181))
    for name, ir in (('brun', '#5a341a'), ('noisette', '#5f6b36'), ('bleu', '#4d7896')):
        c = np.ones((n, n, 3)) * rgb('#ece6de'); c = mix(c, rgb('#d8a59a'), np.clip((r - .62) * 1.2, 0, .45)); i = rgb(ir) * (.65 + .7 * fib)[..., None] * (1.25 - .9 * np.clip(r / .5, 0, 1) ** 4)[..., None]
        c = mix(c, i, np.clip((.52 - r) / .035, 0, 1)); c = mix(c, rgb('#050404'), np.clip((.235 - r) / .02, 0, 1)); Image.fromarray((np.clip(c, 0, 1) * 255).astype('uint8')).save(f'{out}/oeil_{name}_c.png')
    # touffe de feuilles avec transparence
    S = 1024; im = Image.new('RGBA', (S, S), (70, 98, 38, 0)); d = ImageDraw.Draw(im); R = np.random.default_rng(8)
    for k in range(520):
        a = R.random() * 6.283; q = R.random() ** .6 * S * .40; x, y = S / 2 + q * np.cos(a), S / 2 + q * np.sin(a); L = R.uniform(38, 74); t = a + R.normal(0, .8); w = L * .30
        px = [(x + L * np.cos(t), y + L * np.sin(t)), (x + L * .4 * np.cos(t) - w * np.sin(t), y + L * .4 * np.sin(t) + w * np.cos(t)), (x - L * .3 * np.cos(t), y - L * .3 * np.sin(t)), (x + L * .4 * np.cos(t) + w * np.sin(t), y + L * .4 * np.sin(t) - w * np.cos(t))]
        b = .45 + .55 * k / 520 * R.uniform(.75, 1.15); g_ = np.array([98, 128, 48]) * b + R.normal(0, 7, 3); d.polygon(px, fill=(*[int(np.clip(v, 0, 255)) for v in g_], 255)); d.line([px[0], px[2]], fill=(*[int(np.clip(v * 1.18, 0, 255)) for v in g_], 255), width=2)
    im.save(f'{out}/feuilles_c.png')
if __name__ == '__main__': make(sys.argv[1])
