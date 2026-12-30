"""VTT d'enfant détaillé. Avant = -Y, sol z=0. Pièces séparées pour l'animation dans Unity."""
import bpy, math
from mathutils import Vector as V, Matrix
from mats import mat, srgb
R = .255                       # roues de 20 pouces
RA, FA, BB = V((0, .44, R)), V((0, -.47, R)), V((0, .06, .27))
SEAT, HEADT, HEADB = V((0, .215, .60)), V((0, -.315, .70)), V((0, -.345, .585))
def new(name, me, m, parent=None, at=(0, 0, 0)):
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    if m: me.materials.append(m)
    o.location = at
    if parent: o.parent = parent
    return o
def tube(pts, r, m, parent, smooth=True, res=8, cyc=False, name='tube'):
    c = bpy.data.curves.new(name, 'CURVE'); c.dimensions = '3D'; c.bevel_depth = r if not isinstance(r, (list, tuple)) else 1; c.bevel_resolution = 4; c.use_fill_caps = True; c.resolution_u = res
    s = c.splines.new('NURBS' if smooth and len(pts) > 2 else 'POLY'); s.points.add(len(pts) - 1)
    for i, p in enumerate(pts): s.points[i].co = (*p, 1); s.points[i].radius = r[i] if isinstance(r, (list, tuple)) else 1
    if s.type == 'NURBS': s.order_u = 3; s.use_endpoint_u = True
    s.use_cyclic_u = cyc
    o = bpy.data.objects.new(name, c); bpy.context.collection.objects.link(o); c.materials.append(m); o.parent = parent; return o
def lathe(prof, seg, m, parent, at=(0, 0, 0), name='lathe'):
    """Profil (rayon, x) tourné autour de l'axe X."""
    v, f = [], []; n = len(prof)
    for i in range(seg):
        a = i / seg * math.tau
        for r, x in prof: v.append((x, r * math.cos(a), r * math.sin(a)))
    for i in range(seg):
        for j in range(n - 1):
            a, b = i * n + j, (i + 1) % seg * n + j; f.append((a, a + 1, b + 1, b))
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.polygons.foreach_set('use_smooth', [True] * len(f)); me.update()
    o = new(name, me, m, parent, at); md = o.modifiers.new('e', 'EDGE_SPLIT'); md.split_angle = math.radians(40); return o
def box(size, m, parent, at, bev=.006, rot=(0, 0, 0), name='box'):
    x, y, z = [s / 2 for s in size]
    me = bpy.data.meshes.new(name); me.from_pydata([(a, b, c) for a in (-x, x) for b in (-y, y) for c in (-z, z)], [], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])
    o = new(name, me, m, parent, at); o.rotation_euler = rot
    b = o.modifiers.new('b', 'BEVEL'); b.width = bev; b.segments = 3; me.polygons.foreach_set('use_smooth', [True] * 6); return o
def wheel(name, at, root, M):
    w = bpy.data.objects.new(name, None); bpy.context.collection.objects.link(w); w.parent = root; w.location = at
    lathe([(R - .042, -.013), (R - .03, -.021), (R - .012, -.022), (R - .003, -.014), (R, 0), (R - .003, .014), (R - .012, .022), (R - .03, .021), (R - .042, .013)], 72, M['tire'], w, name='pneu')
    for k in range(60):                                     # crampons
        a = k / 60 * math.tau
        for s in (-1, 1):
            b = box((.012, .013, .006), M['tire'], w, (s * .009, (R - .001) * math.cos(a + s * .026), (R - .001) * math.sin(a + s * .026)), .001, (a + s * .026 - math.pi / 2, 0, 0))
    lathe([(R - .06, -.006), (R - .056, -.013), (R - .036, -.014), (R - .036, .014), (R - .056, .013), (R - .06, .006), (R - .06, -.006)], 72, M['alu'], w, name='jante')
    lathe([(0, -.045), (.008, -.045), (.008, -.03), (.022, -.028), (.022, -.024), (.012, -.02), (.012, .02), (.022, .024), (.022, .028), (.008, .03), (.008, .045), (0, .045)], 24, M['alu'], w, name='moyeu')
    for k in range(28):
        a = k / 28 * math.tau; s = -1 if k % 2 else 1; off = .55 * (1 if k % 4 < 2 else -1)
        tube([(s * .026, .02 * math.cos(a + off), .02 * math.sin(a + off)), (0, (R - .058) * math.cos(a), (R - .058) * math.sin(a))], .0011, M['alu'], w, False, name='rayon')
    lathe([(.05, .031), (.068, .031), (.068, .033), (.05, .033), (.05, .031)], 36, M['alu'], w, name='disque')
    return w
def bike(color, accent='#f4f4f4'):
    M = dict(paint=mat('Cadre_' + color[1:], srgb(color), .3, .35, coat=1), acc=mat('Accent', srgb(accent), .4), tire=mat('Pneu', srgb('#1b1b1c'), .9, bump=.3, scale=300), alu=mat('Alu', srgb('#b9bcc0'), .28, 1), black=mat('NoirMat', srgb('#1d1e20'), .55), rub=mat('Gomme', srgb('#232325'), .85), red=mat('Catadioptre', srgb('#d0141a'), .15, coat=1, emit=.3), white=mat('CataBlanc', srgb('#f5f5f0'), .1, coat=1))
    root = bpy.data.objects.new('Velo', None); bpy.context.collection.objects.link(root)
    P, A, K = M['paint'], M['alu'], M['black']
    # cadre : tube supérieur et diagonal légèrement cintrés
    tube([HEADT, V((0, -.08, .635)), SEAT + V((0, 0, -.03))], .0155, P, root); tube([HEADB, V((0, -.17, .40)), BB], .0205, P, root)
    tube([BB, SEAT], .0165, P, root, False); tube([HEADB - V((0, 0, .015)).lerp(V((0, 0, 0)), 0), HEADT + V((0, .004, .015))], .021, P, root, False)
    for s in (-1, 1):
        tube([BB + V((s * .02, .02, 0)), V((s * .045, .2, .262)), RA + V((s * .052, 0, 0))], .0085, P, root)
        tube([SEAT + V((s * .012, 0, -.05)), V((s * .043, .3, .46)), RA + V((s * .052, 0, 0))], .007, P, root)
    tube([SEAT, V((0, .245, .70))], .0125, A, root, False); lathe([(.021, -.012), (.021, .012)], 24, K, root, SEAT)
    # selle : loft
    v, f = [], []; n = 14
    for i, (y, w, h) in enumerate([(.03, .018, .735), (.05, .024, .742), (.12, .03, .742), (.18, .048, .744), (.235, .075, .752), (.28, .083, .760), (.31, .07, .762), (.325, .045, .757)]):
        for k in range(n):
            a = k / n * math.tau; c = math.cos(a); s = math.sin(a); v.append((w * c, y, h + (.012 if s > 0 else .03) * s - .012 * (abs(c) ** 3)))
        if i: f += [((i - 1) * n + k, (i - 1) * n + (k + 1) % n, i * n + (k + 1) % n, i * n + k) for k in range(n)]
    f += [tuple(range(n)), tuple(reversed(range(7 * n, 8 * n)))]
    me = bpy.data.meshes.new('selle'); me.from_pydata(v, [], f); me.polygons.foreach_set('use_smooth', [True] * len(f)); o = new('selle', me, K, root); o.modifiers.new('s', 'SUBSURF').render_levels = 2
    for s in (-1, 1): tube([(s * .018, .07, .725), (s * .022, .16, .705), (s * .022, .24, .705), (s * .03, .29, .73)], .0035, A, root)
    # pédalier
    cr = bpy.data.objects.new('Pedalier', None); bpy.context.collection.objects.link(cr); cr.parent = root; cr.location = BB
    prof = []; t = 32; vv, ff = [], []
    for i in range(t * 4):
        a = i / (t * 4) * math.tau; r = .066 + (.004 if i % 4 in (1, 2) else 0)
        for x in (.038, .042): vv += [(x, r * math.cos(a), r * math.sin(a)), (x, .046 * math.cos(a), .046 * math.sin(a))]
    N = t * 4
    for i in range(N):
        a, b = i * 4, (i + 1) % N * 4; ff += [(a, a + 1, b + 1, b), (a + 2, b + 2, b + 3, a + 3), (a, b, b + 2, a + 2), (a + 1, a + 3, b + 3, b + 1)]
    me = bpy.data.meshes.new('plateau'); me.from_pydata(vv, [], ff); new('plateau', me, K, cr)
    for k in range(5): a = k / 5 * math.tau; tube([(.04, .01 * math.cos(a), .01 * math.sin(a)), (.04, .05 * math.cos(a), .05 * math.sin(a))], .005, K, cr, False)
    tube([(-.055, 0, 0), (.055, 0, 0)], .013, A, cr, False)
    for s, nme in ((-1, 'PedaleD'), (1, 'PedaleG')):
        box((.012, .024, .15), A, cr, (s * .062, 0, s * .062), .005)
        pd = bpy.data.objects.new(nme, None); bpy.context.collection.objects.link(pd); pd.parent = cr; pd.location = (s * .112, 0, s * .13)
        box((.082, .07, .016), K, pd, (0, 0, 0), .004)
        for y in (-.036, .036): box((.05, .004, .01), mat('CataOrange', srgb('#ff8a10'), .2, emit=.2), pd, (0, y, 0), .001)
    # chaîne + pignons
    pts = []; r1, r2 = .069, .036; d = RA - BB
    for k in range(13): a = math.pi / 2 + k / 12 * math.pi; pts.append((.04, BB.y - math.sin(a - math.pi / 2) * r1, BB.z + math.cos(a - math.pi / 2) * r1))
    for k in range(13): a = -math.pi / 2 + k / 12 * math.pi; pts.append((.04, RA.y + math.cos(a) * r2, RA.z + math.sin(a) * r2))
    tube(pts, .0042, mat('Chaine', srgb('#6d6a66'), .35, 1), root, False, cyc=True, name='chaine')
    for i in range(6): lathe([(.012, .026 + i * .003), (.022 + i * .003 - 0, .026 + i * .003), (.022 + i * .003, .0275 + i * .003)], 32, A, root, RA)
    box((.014, .03, .07), K, root, RA + V((.05, .0, -.055)), .005, (.3, 0, 0))
    # garde-boue AR, catadioptre
    # direction
    st = bpy.data.objects.new('Direction', None); bpy.context.collection.objects.link(st); st.parent = root; st.location = HEADT
    def L(p): return V(p) - HEADT
    for s in (-1, 1):
        tube([L(HEADB + V((s * .045, -.01, -.03))), L((s * .05, -.40, .42))], .0165, M['black'], st, False)
        tube([L((s * .05, -.40, .42)), L(FA + V((s * .05, 0, 0)))], .0125, A, st, False)
    tube([L(HEADB + V((-.05, -.01, -.03))), L(HEADB + V((.05, -.01, -.03)))], .017, K, st, False)
    tube([L(HEADB), L((0, -.302, .775))], .0125, K, st, False); box((.04, .075, .04), K, st, L((0, -.325, .775)), .008)
    bar = [(-.285, -.29, .815), (-.2, -.325, .812), (-.11, -.35, .785), (0, -.352, .775), (.11, -.35, .785), (.2, -.325, .812), (.285, -.29, .815)]
    tube([L(p) for p in bar], .0105, K, st)
    for s in (-1, 1):
        g0, g1 = L((s * .195, -.3265, .812)), L((s * .29, -.288, .815)); tube([g0, g1], .0155, M['rub'], st, False)
        for k in range(8): p = g0.lerp(g1, (k + .5) / 8); q = (g1 - g0).normalized() * .003; tube([p - q, p + q], .0172, M['rub'], st, False)
        tube([L((s * .17, -.345, .808)), L((s * .2, -.375, .80)), L((s * .275, -.352, .792))], .0045, A, st)
        tube([L((s * .16, -.345, .80)), L((s * .1, -.46, .78)), L((0, -.43, .66)), L((s * .03, -.40, .5))], .0025, K, st)
    lathe([(0, .014), (.012, .013), (.02, .006), (.022, 0), (.0, 0)], 24, A, st, L((-.13, -.348, .815))).rotation_euler = (0, -math.pi / 2, 0)
    box((.05, .02, .035), M['white'], st, L((0, -.385, .745)), .006); box((.045, .015, .035), M['red'], root, (0, .262, .67), .006)
    wheel('RoueAR', RA, root, M); wf = wheel('RoueAV', L(FA), st, M)
    # garde-boue
    for c, par, a0, a1 in ((RA, root, 40, 150), (L(FA), st, 35, 125)):
        v, f = [], []; k = 26
        for i in range(k + 1):
            a = math.radians(a0 + (a1 - a0) * i / k)
            if par is root: a = math.pi - a - math.radians(20)
            for x, r in ((-.026, R + .012), (-.018, R + .024), (0, R + .028), (.018, R + .024), (.026, R + .012)): v.append((c.x + x, c.y + r * math.cos(a), c.z + r * math.sin(a)))
        for i in range(k): f += [(i * 5 + j, i * 5 + j + 1, i * 5 + j + 6, i * 5 + j + 5) for j in range(4)]
        me = bpy.data.meshes.new('gardeboue'); me.from_pydata(v, [], f); me.polygons.foreach_set('use_smooth', [True] * len(f)); o = new('gardeboue', me, M['acc'], par); sm = o.modifiers.new('s', 'SOLIDIFY'); sm.thickness = .003
    return root
