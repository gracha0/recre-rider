"""Décor modulaire de la sortie d'école. Unités : mètres, sol z=0, façade tournée vers -Y."""
import bpy, math, random, bmesh
from mathutils import Vector as V, Matrix
from mats import mat, tmat, srgb
import bike as B
def M(k, **o):
    c = srgb
    t = dict(brique=lambda: tmat('MurBrique', 'briques', tile=.42), creme=lambda: tmat('MurCreme', 'enduit', c('#f0dfbd'), .3), blanc=lambda: tmat('MurBlanc', 'enduit', c('#f1ede4'), .3), rose=lambda: tmat('MurRose', 'enduit', c('#e2b59a'), .3), pierre=lambda: tmat('Pierre', 'enduit', c('#c9bda6'), .5), toit=lambda: tmat('Tuiles', 'tuiles', tile=.36), ardoise=lambda: tmat('Ardoise', 'briques', c('#56607a'), .8, rough=.5),
        bois=lambda: tmat('Bois', 'bois', tile=.8), haie=lambda: tmat('Haie', 'haie', tile=.7), herbe=lambda: tmat('Herbe', 'herbe', tile=.25), ecorce=lambda: tmat('Ecorce', 'ecorce', tile=1), feuilles=lambda: tmat('Feuilles', 'feuilles', rough=.6, cut=True), feuilles2=lambda: tmat('FeuillesClaires', 'feuilles', (1.35, 1.2, .7), rough=.6, cut=True),
        cadre=lambda: mat('Menuiserie', c('#f2f0ea'), .45), vitre=lambda: mat('Vitre', c('#1b2834'), .04, .0, coat=1), rideau=lambda: mat('Rideau', c('#d8d2c4'), .9), volet=lambda: mat('Volet', c('#4b7a83'), .6), voletv=lambda: mat('VoletVert', c('#5c7a4a'), .6), porte=lambda: mat('PorteRouge', c('#8c2f26'), .4, coat=.5), zinc=lambda: mat('Zinc', c('#8c9398'), .4, .8), noir=lambda: mat('MetalNoir', c('#25282b'), .45, .6), lampe=lambda: mat('Lampe', c('#ffe2ae'), .3, emit=2),
        orange=lambda: mat('ConeOrange', c('#f05a14'), .5), blancr=lambda: mat('BandeBlanche', c('#f5f5f2'), .3), gris=lambda: mat('PlastiqueGris', c('#4a5157'), .55), vertb=lambda: mat('PoubelleVerte', c('#2f6b45'), .5), pneu=lambda: mat('PneuAuto', c('#19191a'), .85), jante=lambda: mat('JanteAuto', c('#a9adb2'), .3, .9), vitrea=lambda: mat('VitreAuto', c('#0d1216'), .03, coat=1), phare=lambda: mat('Phare', c('#fdf8e6'), .08, coat=1, emit=.6), feu=lambda: mat('FeuRouge', c('#a80f12'), .12, coat=1, emit=.3), carro=lambda: mat('Carrosserie', c('#b3261f'), .28, .3, coat=1),
        poil=lambda: tmat('Poil', 'tissu', c('#9a5f34'), 3), museau=lambda: mat('Museau', c('#1a1412'), .4), ballon=lambda: mat('Ballon', c('#f3f3f0'), .35, coat=.4), ballonn=lambda: mat('BallonNoir', c('#1c1c1e'), .4, coat=.4))
    return t[k]()
class Mod:
    """Accumule boîtes, plans et tubes, puis en fait un seul maillage aux UV en mètres."""
    def __init__(s, name): s.n = name; s.parts = []
    def box(s, size, at, m, bev=0, rot=(0, 0, 0)):
        o = B.box(size, M(m), None, at, max(bev, .0005), rot)
        if 0 < bev < .02: o.modifiers['b'].segments = 1
        if not bev: o.modifiers.clear(); o.data.polygons.foreach_set('use_smooth', [False] * 6)
        s.parts.append(o); return o
    def poly(s, vs, fs, m, smooth=False, at=(0, 0, 0)):
        me = bpy.data.meshes.new('p'); me.from_pydata(vs, [], fs); me.materials.append(M(m)); me.polygons.foreach_set('use_smooth', [smooth] * len(fs)); me.update(); o = bpy.data.objects.new('p', me); o.location = at; bpy.context.collection.objects.link(o); s.parts.append(o); return o
    def tube(s, pts, r, m, smooth=False, cyc=False): o = B.tube(pts, r, M(m), None, smooth, 4, cyc); o.data.bevel_resolution = 2; s.parts.append(o); return o
    def spin(s, prof, m, at=(0, 0, 0), seg=24):
        o = B.lathe([(r, z) for r, z in prof], seg, M(m), None, at); o.rotation_euler = (0, -math.pi / 2, 0); s.parts.append(o); return o
    def done(s, keepuv=()):
        dg = bpy.context.evaluated_depsgraph_get(); bpy.context.view_layer.update(); out = bpy.data.objects.new(s.n, bpy.data.meshes.new(s.n)); bpy.context.collection.objects.link(out); bm = bmesh.new(); ul = bm.loops.layers.uv.new('UVMap'); mats = []
        for o in s.parts:
            ev = o.evaluated_get(dg); me = bpy.data.meshes.new_from_object(ev, depsgraph=dg); me.transform(o.matrix_world)
            if o.matrix_world.determinant() < 0: me.flip_normals()
            mm = me.materials[0] if len(me.materials) else o.data.materials[0]
            if mm not in mats: mats.append(mm)
            k = mats.index(mm); old = me.uv_layers.active if o.name.startswith('uv') else None; vs = [bm.verts.new(v.co) for v in me.vertices]; bm.verts.ensure_lookup_table()
            for p in me.polygons:
                try: f = bm.faces.new([vs[i] for i in p.vertices])
                except ValueError: continue
                f.material_index = k; f.smooth = p.use_smooth; n = p.normal; ax = max(range(3), key=lambda i: abs(n[i]))
                for lp, li in zip(f.loops, p.loop_indices):
                    c = lp.vert.co; lp[ul].uv = old.data[li].uv if old else ((c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y))
            bpy.data.objects.remove(o)
        bm.to_mesh(out.data); bm.free(); [out.data.materials.append(m) for m in mats]; return out
def window(a, x, z, w, h, y, volet=None, sill=True):
    a.box((w, .02, h), (x, y + .10, z), 'vitre'); a.box((w * .42, .01, h * .96), (x - w * .27, y + .125, z), 'rideau')
    for s in (-1, 1): a.box((.07, .09, h + .07), (x + s * w / 2, y + .055, z), 'cadre', .008); a.box((w + .07, .09, .07), (x, y + .055, z + s * h / 2), 'cadre', .008)
    a.box((.05, .07, h), (x, y + .06, z), 'cadre', .006); a.box((w, .06, .035), (x, y + .065, z + h * .18), 'cadre', .004)
    a.box((w + .34, .06, .16), (x, y - .02, z + h / 2 + .12), 'pierre', .01)
    if sill: a.box((w + .3, .24, .07), (x, y - .07, z - h / 2 - .07), 'pierre', .012)
    if volet:
        for s in (-1, 1):
            cx = x + s * (w / 2 + w * .27 + .05); a.box((w * .5, .035, h + .02), (cx, y - .035, z), volet, .006)
            for k in range(9): a.box((w * .42, .02, h / 9 * .55), (cx, y - .056, z - h / 2 + (k + .5) * h / 9), volet, 0, (.35, 0, 0))
def wallholes(a, w, y, z0, z1, holes, m, side=1):
    """Mur percé : grille de pans autour des ouvertures."""
    xs = sorted({-w / 2, w / 2, *[x - a_ / 2 for x, z, a_, b_ in holes], *[x + a_ / 2 for x, z, a_, b_ in holes]}); zs = sorted({z0, z1, *[z - b_ / 2 for x, z, a_, b_ in holes], *[z + b_ / 2 for x, z, a_, b_ in holes]}); vs, fs = [], []
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            cx, cz = (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2
            if any(abs(cx - x) < a_ / 2 and abs(cz - z) < b_ / 2 for x, z, a_, b_ in holes): continue
            k = len(vs); vs += [(xs[i], y, zs[j]), (xs[i + 1], y, zs[j]), (xs[i + 1], y, zs[j + 1]), (xs[i], y, zs[j + 1])]; fs.append((k, k + 1, k + 2, k + 3))
    for x, z, w_, h_ in holes:      # tableaux
        q = [(x - w_ / 2, z - h_ / 2), (x + w_ / 2, z - h_ / 2), (x + w_ / 2, z + h_ / 2), (x - w_ / 2, z + h_ / 2)]
        for e in range(4): (x0, z0_), (x1, z1_) = q[e], q[(e + 1) % 4]; k = len(vs); vs += [(x0, y, z0_), (x0, y + .14, z0_), (x1, y + .14, z1_), (x1, y, z1_)]; fs.append((k, k + 1, k + 2, k + 3))
    a.poly(vs, fs, m)
def house(name, w=9, d=8, floors=2, wall='brique', volet='volet', roof='toit', seed=1, h=2.9, bays=3, gable=False):
    a = Mod(name); R = random.Random(seed); H = .45 + floors * h; y = -d / 2; holes, wins = [], []; dx = [(-w / 2 + w * (i + .5) / bays) for i in range(bays)]; door = R.randrange(bays)
    for f in range(floors):
        for i, x in enumerate(dx):
            z = .45 + f * h + 1.55
            if f == 0 and i == door: holes.append((x, .45 + 1.12, 1.1, 2.24))
            else: holes.append((x, z, 1.15, 1.45)); wins.append((x, z))
    wallholes(a, w, y, 0, H, holes, wall); a.poly([(-w / 2, y, 0), (-w / 2, -y, 0), (-w / 2, -y, H), (-w / 2, y, H)], [(3, 2, 1, 0)], wall); a.poly([(w / 2, y, 0), (w / 2, -y, 0), (w / 2, -y, H), (w / 2, y, H)], [(0, 1, 2, 3)], wall); a.poly([(-w / 2, -y, 0), (w / 2, -y, 0), (w / 2, -y, H), (-w / 2, -y, H)], [(3, 2, 1, 0)], wall)
    for x, z in wins: window(a, x, z, 1.15, 1.45, y, volet)
    x = dx[door]; a.box((1.1, .06, 2.2), (x, y + .12, 1.55), 'porte', .01); a.box((.34, .03, .5), (x, y + .085, 2.15), 'vitre')
    for k in range(2): a.box((.8, .02, .55), (x, y + .085, .85 + k * .0), 'porte', .01)
    a.box((.03, .06, .14), (x + .42, y + .06, 1.5), 'zinc', .008); a.box((1.5, .16, .22), (x, y - .05, 2.85), 'pierre', .015)
    for k in range(3): a.box((1.7 - k * .0, .3, .15), (x, y - .15 - .3 * (2 - k), .075 + .15 * k), 'pierre', .012)
    a.box((w + .1, .1, .42), (0, y - .02, .21), 'pierre', .01); a.box((w + .12, .1, .16), (0, y - .03, .45 + h), 'pierre', .01) if floors > 1 else None
    for s in (-1, 1):                                   # chaînes d'angle
        for k in range(int(H / .36)): a.box((.42 if k % 2 else .28, .07, .33), (s * (w / 2 - (.21 if k % 2 else .14)), y - .015, .2 + k * .36), 'pierre', .012)
    rh = d * .36; o = .45
    a.poly([(-w / 2 - .3, y - o, H - .12), (w / 2 + .3, y - o, H - .12), (w / 2 + .3, 0, H + rh), (-w / 2 - .3, 0, H + rh)], [(0, 1, 2, 3)], roof); a.poly([(-w / 2 - .3, -y + o, H - .12), (w / 2 + .3, -y + o, H - .12), (w / 2 + .3, 0, H + rh), (-w / 2 - .3, 0, H + rh)], [(3, 2, 1, 0)], roof)
    for s in (-1, 1): a.poly([(s * w / 2, y, H), (s * w / 2, -y, H), (s * w / 2, 0, H + rh - .1)], [(0, 1, 2) if s > 0 else (2, 1, 0)], wall); a.box((.05, math.hypot(d / 2 + o, rh) + .05, .2), (s * (w / 2 + .3), -(d / 2 + o) / 2, H + rh / 2 - .1), 'cadre', .005, (math.atan2(rh + .12, d / 2 + o), 0, 0))
    a.tube([(-w / 2 - .32, y - o - .05, H - .13), (w / 2 + .32, y - o - .05, H - .13)], .065, 'zinc'); a.tube([(w / 2 - .12, y - o, H - .18), (w / 2 - .12, y - .1, H - .55), (w / 2 - .12, y - .1, .1)], .045, 'zinc'); a.tube([(-w / 2 - .3, 0, H + rh + .02), (w / 2 + .3, 0, H + rh + .02)], .09, roof)
    cx = R.choice((-1, 1)) * w * .3; a.box((.8, .6, 1.7), (cx, d * .12, H + rh + .1), 'brique'); a.box((.92, .72, .12), (cx, d * .12, H + rh + .98), 'pierre', .02); [a.spin([(.0, .34), (.09, .34), (.12, 0)], 'orange' if False else 'toit', (cx + s * .2, d * .12, H + rh + 1.03), 12) for s in (-1, 1)]
    if floors > 1:                                      # lucarne
        lx = 0; ly = y * .48; lz = H + rh * .52; a.box((1.25, 1.5, 1.2), (lx, ly + .45, lz), 'cadre'); a.box((.9, .03, .85), (lx, ly - .31, lz + .05), 'vitre'); a.box((.05, .05, .85), (lx, ly - .33, lz + .05), 'cadre'); a.box((1.6, 1.9, .1), (lx, ly + .4, lz + .66), roof, 0, (-.12, 0, 0))
    return a.done()
def school():
    a = Mod('Ecole'); w, d, h = 26, 9, 3.6; y = -d / 2; H = .6 + 2 * h; xs = [-11.2 + i * 2.8 for i in range(9)]; holes = []
    for f in range(2):
        for i, x in enumerate(xs): holes.append((x, .6 + f * h + 1.95, 1.7, 2.1)) if not (f == 0 and i == 4) else holes.append((x, .6 + 1.45, 2.4, 2.9))
    wallholes(a, w, y, 0, H, holes, 'brique')
    for s in (-1, 1): a.poly([(s * w / 2, y, 0), (s * w / 2, -y, 0), (s * w / 2, -y, H), (s * w / 2, y, H)], [(0, 1, 2, 3) if s > 0 else (3, 2, 1, 0)], 'brique'); a.box((.7, .2, H), (s * (w / 2 - .35), y - .04, H / 2), 'pierre', .02)
    for f in range(2):
        for i, x in enumerate(xs):
            if not (f == 0 and i == 4): window(a, x, .6 + f * h + 1.95, 1.7, 2.1, y)
    for s in (-1, 1): a.box((1.15, .07, 2.8), (s * .6, y + .12, 2.0), 'volet', .02); a.box((.7, .03, 1.2), (s * .6, y + .075, 2.55), 'vitre'); a.box((.35, .4, 3.1), (s * 1.5, y - .1, 2.1), 'pierre', .03)
    a.box((4, .7, .4), (0, y - .2, 3.75), 'pierre', .04); a.box((6.4, .22, .95), (0, y - .1, .6 + h + .02 + .28 - .1), 'pierre', .03); [a.box((3.6 - k * .0, .35, .16), (0, y - .2 - .35 * (3 - k), .08 + .16 * k), 'pierre', .02) for k in range(4)]
    a.box((w + .3, .3, .3), (0, y - .06, H), 'pierre', .03); a.box((w + .1, .1, .5), (0, y - .02, .25), 'pierre', .01); rh = 3.2
    a.poly([(-w / 2 - .4, y - .4, H + .1), (w / 2 + .4, y - .4, H + .1), (w / 2 - 2.6, 0, H + rh), (-w / 2 + 2.6, 0, H + rh), (w / 2 + .4, -y + .4, H + .1), (-w / 2 - .4, -y + .4, H + .1)], [(0, 1, 2, 3), (1, 4, 2), (5, 0, 3), (4, 5, 3, 2)], 'ardoise')
    a.box((2.6, .8, 2.6), (0, y + .3, H + 1.3), 'brique'); a.poly([(-1.6, y - .2, H + 2.6), (1.6, y - .2, H + 2.6), (0, y - .2, H + 3.6), (-1.6, y + .8, H + 2.6), (1.6, y + .8, H + 2.6), (0, y + .8, H + 3.6)], [(0, 1, 2), (0, 2, 5, 3), (1, 4, 5, 2)], 'ardoise')
    c = a.spin([(0, .05), (.62, .05), (.72, .0), (.72, -.06)], 'cadre', (0, y - .14, H + 1.55), 40); c.rotation_euler = (0, 0, -math.pi / 2); a.box((.05, .02, .45), (0, y - .21, H + 1.72), 'noir'); a.box((.32, .02, .05), (.13, y - .21, H + 1.55), 'noir')
    return a.done()
def tree(name, h=7.5, seed=1, leaf='feuilles', spread=2.4):
    a = Mod(name); R = random.Random(seed); tips = []
    def br(p, d, L, r, k):
        n = 4; ps = [p.copy()]
        for i in range(n): d = (d + V((R.gauss(0, .13), R.gauss(0, .13), R.gauss(.05, .08)))).normalized(); p = p + d * L / n; ps.append(p.copy())
        c = B.tube(ps, [r * (1 - .45 * i / n) for i in range(n + 1)], M('ecorce'), None, True, 3); c.data.bevel_resolution = 2 if k < 2 else 0; a.parts.append(c)
        if k >= 2: tips.append(p)
        if k < 3:
            for i in range(4 if k == 0 else 3):
                an = R.random() * 6.28; t = V((math.cos(an), math.sin(an), R.uniform(.25, .9))).normalized(); br(ps[-1 if i < 2 else -2], (d * .6 + t).normalized(), L * R.uniform(.55, .75), r * .5, k + 1)
    br(V((0, 0, -.1)), V((0, 0, 1)), h * .36, h * .024, 0); vs, fs, uv = [], [], []
    for t in tips:
        for _ in range(5):
            c = t + V((R.gauss(0, .35), R.gauss(0, .35), R.gauss(.1, .28))); s = R.uniform(.55, .95); q = Matrix.Rotation(R.random() * 6.28, 3, 'Z') @ Matrix.Rotation(R.uniform(-1.2, 1.2), 3, 'X'); k = len(vs)
            vs += [c + q @ V((x * s, z * .0, z * s)) for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; fs.append((k, k + 1, k + 2, k + 3)); uv += [(0, 0), (1, 0), (1, 1), (0, 1)]
    o = a.poly(vs, fs, leaf); o.name = 'uv'; ul = o.data.uv_layers.new()
    for i, u in enumerate(uv): ul.data[i].uv = u
    ob = a.done(); mid = sum(tips, V()) / len(tips); li = [i for i, m in enumerate(ob.data.materials) if 'Feuilles' in m.name]
    ob.data.normals_split_custom_set([((ob.data.vertices[l.vertex_index].co - mid).normalized() + V((0, 0, .35))).normalized() if ob.data.polygons[pi].material_index in li else V(ob.data.corner_normals[l.index].vector) for pi, p in enumerate(ob.data.polygons) for l in (ob.data.loops[i] for i in p.loop_indices)]); return ob
def car(name='Voiture'):
    """Citadine : sections latérales lofées, avant = -Y."""
    a = Mod(name); prof = [(-2.02, .42, .60, .70), (-1.98, .30, .72, .78), (-1.75, .24, .83, .84), (-1.2, .22, .92, .87), (-.75, .21, .97, .88), (0, .21, .98, .89), (.8, .21, 1.0, .89), (1.5, .22, 1.0, .87), (1.88, .28, .98, .83), (1.98, .40, .85, .76)]; vs, fs = [], []; n = 20
    def sec(y, z0, z1, w): return [(w * math.copysign(abs(math.cos(t)) ** .32, math.cos(t)), y, (z0 + z1) / 2 + (z1 - z0) / 2 * math.copysign(abs(math.sin(t)) ** .5, math.sin(t))) for t in [k / n * math.tau for k in range(n)]]
    def loft(S, m, sub=2):
        vs = [p for s in S for p in s]; fs = [((i - 1) * n + (k + 1) % n, (i - 1) * n + k, i * n + k, i * n + (k + 1) % n) for i in range(1, len(S)) for k in range(n)] + [tuple(range(n)), tuple(reversed(range((len(S) - 1) * n, len(S) * n)))]; fs = [tuple(reversed(f)) for f in fs]
        o = a.poly(vs, fs, m, True); o.modifiers.new('s', 'SUBSURF').levels = sub; return o
    loft([sec(y, a0, a1, w) for y, a0, a1, w in prof], 'carro', 1); loft([sec(y, .85, z, w) for y, z, w in ((-1.12, .93, .74), (-.62, 1.24, .71), (-.28, 1.43, .67), (.3, 1.49, .66), (1.0, 1.46, .66), (1.55, 1.24, .69), (1.86, .95, .72))], 'vitrea', 1); loft([sec(y, z - .05, z + .025, w) for y, z, w in ((-.36, 1.40, .62), (-.1, 1.462, .655), (.4, 1.497, .655), (1.05, 1.468, .65), (1.32, 1.40, .60))], 'carro', 1)
    for s in (-1, 1):
        for y0, z0, y1, z1 in ((-1.1, .93, -.34, 1.41), (.38, .95, .40, 1.47), (1.85, .95, 1.28, 1.41)): a.tube([(s * .755, y0, z0), (s * .665, y1, z1)], .028, 'carro')
        a.box((.2, .12, .13), (s * .97, -.72, 1.02), 'carro', .04); a.box((.02, .17, .025), (s * .9, .12, .84), 'carro', .008); a.box((.03, 2.0, .07), (s * .885, .05, .42), 'gris', .01)
        a.box((.34, .16, .15), (s * .56, -1.90, .66), 'phare', .05); a.box((.2, .09, .28), (s * .68, 1.90, .78), 'feu', .04)
        for y in (-1.22, 1.25):
            w = B.lathe([(0, .0), (.19, .0), (.2, .02), (.21, .05), (.3, .06), (.32, .03), (.325, -.06), (.3, -.13), (0, -.13)], 36, M('pneu'), None, (s * .84, y, .325)); w.rotation_euler = (0, 0, 0 if s > 0 else math.pi); a.parts.append(w)
            w = B.lathe([(0, .035), (.05, .035), (.06, .02), (.19, .035), (.205, .055)], 36, M('jante'), None, (s * .84, y, .325)); w.rotation_euler = (0, 0, 0 if s > 0 else math.pi); a.parts.append(w)
            for k in range(5): an = k / 5 * math.tau; a.box((.02, .035, .07), (s * .885, y + .12 * math.cos(an), .325 + .12 * math.sin(an)), 'noir', .005, (an + math.pi / 2, 0, 0))
            a.tube([(s * .885, y + .37 * math.cos(t), .325 + .37 * math.sin(t)) for t in [k / 12 * math.pi for k in range(13)]], .022, 'gris', True)
    a.box((1.15, .04, .16), (0, -2.02, .50), 'noir', .015); a.box((.5, .02, .11), (0, -2.05, .40), 'blancr', .004); a.box((.5, .02, .11), (0, 1.99, .62), 'blancr', .004); a.box((1.5, .1, .16), (0, -1.99, .33), 'gris', .03); a.box((1.5, .1, .16), (0, 1.95, .36), 'gris', .03); return a.done()
def lamp():
    a = Mod('Lampadaire'); a.spin([(.0, 0), (.13, 0), (.13, .12), (.09, .2), (.085, .9), (.06, 1.0), (.045, 4.6), (.0, 4.6)], 'noir'); a.tube([(0, 0, 4.5), (0, -.15, 5.0), (0, -.55, 5.2), (0, -.95, 5.12)], .028, 'noir', True); a.spin([(.0, .22), (.06, .2), (.24, .02), (.25, 0), (.0, .0)], 'noir', (0, -.98, 4.92)); a.spin([(.19, .0), (.17, -.07), (.0, -.10)], 'lampe', (0, -.98, 4.92)); return a.done()
def fence():
    a = Mod('Cloture'); [a.box((.09, .022, .95), (-1.93 + k * .148, 0, .56), 'cadre', .006) for k in range(27)]; [a.box((4, .035, .08), (0, .03, z), 'cadre', .005) for z in (.32, .82)]; a.box((.12, .12, 1.15), (-2, .04, .57), 'cadre', .015); return a.done()
def hedge():
    a = Mod('Haie'); o = a.box((4, .8, 1.25), (0, 0, .62), 'haie', .12); s = o.modifiers.new('s', 'SUBSURF'); s.subdivision_type = 'SIMPLE'; s.levels = 3; t = bpy.data.textures.new('n', 'CLOUDS'); t.noise_scale = .22; d = o.modifiers.new('d', 'DISPLACE'); d.texture = t; d.strength = .22; d.mid_level = .6; return a.done()
def gate_school():
    a = Mod('Portail')
    for s in (-1, 1): a.box((.7, .7, 2.6), (s * 3.2, 0, 1.3), 'brique'); a.box((.9, .9, .16), (s * 3.2, 0, 2.68), 'pierre', .03); a.spin([(0, .5), (.16, .42), (.22, .25), (.16, .08), (.0, .0)], 'pierre', (s * 3.2, 0, 2.74), 20)
    return a.done()
def cone(): a = Mod('Cone'); a.box((.42, .42, .035), (0, 0, .018), 'gris', .012); a.spin([(.155, .03), (.13, .16), (.03, .68), (.024, .70), (0, .70)], 'orange'); a.spin([(.105, .30), (.079, .43)], 'blancr'); a.spin([(.067, .50), (.049, .59)], 'blancr'); return a.done()
def bin_():
    a = Mod('Poubelle'); o = a.box((.52, .58, .82), (0, 0, .56), 'vertb', .035)
    for v in o.data.vertices: v.co.x *= .86 if v.co.z < 0 else 1; v.co.y *= .86 if v.co.z < 0 else 1
    a.box((.58, .66, .07), (0, .0, 1.0), 'vertb', .025, (-.06, 0, 0)); a.tube([(-.24, .37, .93), (.24, .37, .93)], .018, 'vertb')
    for s in (-1, 1): w = B.lathe([(0, .025), (.09, .025), (.1, .015), (.1, -.015), (.09, -.025), (0, -.025)], 20, M('pneu'), None, (s * .24, .27, .1)); a.parts.append(w)
    return a.done()
def dog():
    """Chien façon beagle : volumes organiques fusionnés."""
    a = Mod('Chien'); bm = bmesh.new()
    def E(p, s): bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1, matrix=Matrix.Translation(p) @ Matrix.Diagonal((*s, 1)))
    E((0, -.12, .42), (.12, .20, .15)); E((0, .12, .43), (.10, .20, .12)); E((0, -.27, .54), (.075, .10, .12)); E((0, -.35, .64), (.085, .10, .085)); E((0, -.46, .615), (.045, .09, .045))
    for x in (-.075, .075):
        for y in (-.17, .23): E((x, y, .32), (.05, .065, .13)); E((x, y - .005 + (.02 if y > 0 else 0), .16), (.032, .038, .15)); E((x, y - .02, .035), (.038, .058, .035))
        E((x * 1.35, -.325, .60), (.022, .05, .085))
    for k in range(5): E((0, .30 + .03 * k, .50 + .055 * k), (.026, .03, .04))
    me = bpy.data.meshes.new('c'); bm.to_mesh(me); me.materials.append(M('poil')); o = bpy.data.objects.new('c', me); bpy.context.collection.objects.link(o); r = o.modifiers.new('r', 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = .014; r.use_smooth_shade = True; r = o.modifiers.new('l', 'SMOOTH'); r.factor = .6; r.iterations = 7; r = o.modifiers.new('d', 'DECIMATE'); r.ratio = .35
    a.parts.append(o); a.spin([(0, .02), (.018, .012), (.02, 0), (0, -.012)], 'museau', (0, -.552, .632), 12)
    for x in (-.036, .036): a.spin([(0, .011), (.008, .008), (.011, 0), (0, -.011)], 'museau', (x, -.427, .672), 12)
    a.tube([(.085 * math.cos(t), -.29 + .07 * math.sin(t), .535 + .05 * math.sin(t)) for t in [k / 16 * math.tau for k in range(16)]], .011, 'feu', False, True); return a.done()
def ball():
    a = Mod('Ballon'); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=.11); me = bpy.data.meshes.new('b'); bm.to_mesh(me); bmesh.ops.bevel(bm, geom=bm.verts[:], offset=.0386 * .97, affect='VERTICES', segments=1); vs = [v.co.normalized() * .11 for v in bm.verts]; F = [[v.index for v in f.verts] for f in bm.faces]
    for m, k in (('ballonn', 5), ('ballon', 6)):
        fs = [f for f in F if (len(f) == 5) == (k == 5)]
        if fs:
            o = a.poly(vs, fs, m, True, (0, 0, .11)); s = o.modifiers.new('s', 'SUBSURF'); s.subdivision_type = 'SIMPLE'; s.levels = 2; c = o.modifiers.new('c', 'CAST'); c.factor = 1; c.size = .11; c.use_radius_as_size = False
    return a.done()
def ramp(): a = Mod('Tremplin'); a.poly([(-1.3, -.0, 0), (1.3, 0, 0), (1.3, -1.5, .55), (-1.3, -1.5, .55), (-1.3, -1.5, 0), (1.3, -1.5, 0)], [(3, 2, 1, 0), (0, 4, 3), (1, 2, 5), (4, 5, 2, 3)], 'bois'); [a.box((2.6, .05, .03), (0, -.2 - k * .3, .085 + k * .11), 'noir', .004, (-.35, 0, 0)) for k in range(5)]; return a.done()
def portique():
    a = Mod('Portique'); [a.box((.22, .22, 4.7), (x, 0, 2.35), 'volet', .03) for x in (-5.4, -1.8, 1.8, 5.4)]; a.box((11.3, .34, .4), (0, 0, 4.75), 'volet', .04); [a.box((3.2, .10, 1.55), (x, 0, 3.72), 'cadre', .03) for x in (-3.6, 0, 3.6)]; [a.box((.5, .5, .1), (x, 0, .05), 'noir', .02) for x in (-5.4, -1.8, 1.8, 5.4)]; return a.done()
ALL = dict(MaisonBrique=lambda: house('MaisonBrique', 9, 8, 2, 'brique', 'volet', seed=1), MaisonCreme=lambda: house('MaisonCreme', 8, 7.5, 2, 'creme', 'voletv', seed=5), MaisonRose=lambda: house('MaisonRose', 10.5, 8, 1, 'rose', 'volet', seed=3, h=3.1), MaisonHaute=lambda: house('MaisonHaute', 7.5, 9, 3, 'blanc', 'voletv', 'ardoise', seed=8, bays=2), Ecole=school, Platane=lambda: tree('Platane', 8.5, 2), Tilleul=lambda: tree('Tilleul', 6.5, 7, 'feuilles2'), Voiture=car, Lampadaire=lamp, Cloture=fence, Haie=hedge, Portail=gate_school, Cone=cone, Poubelle=bin_, Chien=dog, Ballon=ball, Tremplin=ramp, Portique=portique)
