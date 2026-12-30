import bpy, math, random, numpy as np
from mathutils import Vector, noise, Matrix
from mathutils.bvhtree import BVHTree
import human as H
from mats import mat, tmat, srgb, eye_mat
import bike as B
SMILE = [('expression/units/caucasian/mouth-corner-puller', .55), ('expression/units/caucasian/eyebrows-left-up', .35), ('expression/units/caucasian/eyebrows-right-up', .35)]
DOM = np.array(H.BONES)[H.WM.argmax(1)]
def loose(n, flare=None):
    """Détend le vêtement : lissage répété, bords lissés entre eux, puis évasement."""
    def fn(ob, used):
        import bmesh
        bm = bmesh.new(); bm.from_mesh(ob.data)
        for _ in range(n):
            new = {}
            for v in bm.verts:
                nb = [e.other_vert(v) for e in v.link_edges if not v.is_boundary or e.is_boundary]
                if nb: new[v] = v.co.lerp(sum((x.co for x in nb), Vector()) / len(nb), .5)
            for v, c in new.items(): v.co = c
        bm.normal_update()
        for v in bm.verts:
            if flare: v.co += v.normal * flare(used[v.index], v.co)
        bm.to_mesh(ob.data); bm.free(); ob.data.update()
    return fn
def kid(o):
    V = H.morph(o['gender'], o['eth'], o.get('young', 0), o.get('extra', SMILE))
    foot = V[[i for g, f, _ in H.FACES if g == 'body' for i in f]][:, 2].min(); V = V - [0, 0, foot]
    arm = H.armature(V, 'Squelette'); J = lambda b, e='head': Vector(H.joint(V, b, e))
    body = [(f, u) for g, f, u in H.FACES if g == 'body']; tig = [(f, u) for g, f, u in H.FACES if g == 'helper-tights']
    # fraction le long d'un os
    def along(b, i): a, c = J(b), J(b, 'tail'); d = c - a; return (Vector(V[i]) - a).dot(d) / d.length_squared
    SL = o.get('sleeve', .55)
    def up(i, t): b = DOM[i]; return b.startswith('upperarm') and along(b, i) < t
    torso = lambda i: DOM[i].startswith(('spine', 'clavicle', 'pelvis')) or DOM[i].startswith('neck') and V[i][2] < J('neck_01').z + .012
    hipz = J('thigh_l').z
    shirt = [x for x in tig if all((torso(i) or up(i, SL)) and V[i][2] > hipz + .012 for i in x[0])]
    pants = [x for x in tig if all(DOM[i].startswith(('pelvis', 'thigh', 'calf', 'spine_01')) and V[i][2] < hipz + .10 and not (DOM[i].startswith('calf') and along(DOM[i], i) > .93) for i in x[0])]
    skin = [x for x in body if all(DOM[i].startswith(('head', 'neck', 'lowerarm', 'hand', 'thumb', 'index', 'middle', 'ring', 'pinky')) or DOM[i].startswith('upperarm') and along(DOM[i], i) > SL - .3 or DOM[i].startswith(('spine_03', 'clavicle')) and V[i][2] > J('neck_01').z - .035 for i in x[0])]
    sk = tmat('Peau_' + o['skin'][1:], 'peau', srgb(o['skin']), 5, sss=.12, bump=.5)
    cl = lambda n, c: tmat(n + c[1:], 'tissu', srgb(c), 34)
    parts = [H.build('Corps', V, skin, sk, arm, lambda i, co: -.012 * min(1, max(0, SL + .02 - along(DOM[i], i)) / .08) if DOM[i].startswith('upperarm') else 0, subdiv=1)]
    folds = lambda amp, fr, base: (lambda i, co: base + amp * noise.noise(Vector((co.x * fr, co.y * fr, co.z * fr * 1.9))) + amp * .5 * noise.noise(co * fr * 2.3))
    sh = H.build('TeeShirt', V, shirt, cl('Tissu', o['shirt']), arm, .016, subdiv=2, fn=loose(26, lambda i, co: .011 + .010 * max(0, min(1, (J('spine_03').z - co.z) / .2)) + .012 * noise.noise(Vector((co.x * 9, co.y * 9, co.z * 15))) + .005 * noise.noise(co * 31) + (.011 * min(1, max(0, along(DOM[i], i) / SL)) if DOM[i].startswith('upperarm') else 0))); parts.append(sh)
    def leg(i, co):
        b = DOM[i]; t = along(b, i) if b.startswith('calf') else 0
        return .006 + .012 * t + (.010 + .006 * t) * noise.noise(Vector((co.x * 14, co.y * 14, co.z * 30)))
    parts.append(H.build('Jean', V, pants, tmat('Jean' + o['pants'][1:], 'denim', tuple(1.25 * x for x in srgb(o['pants'])), 34), arm, .012, subdiv=2, fn=loose(10, leg)))
    for p in parts[1:]:
        s = p.modifiers.new('ep', 'SOLIDIFY'); s.thickness = .004; s.offset = -1
    # yeux
    for s in 'lr':
        ids = list({i for g, f, _ in H.FACES if g == f'helper-{s}-eye' for i in f}); c = V[ids].mean(0); r = np.linalg.norm(V[ids] - c, axis=1).max()
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=20, radius=1, location=c); e = bpy.context.object; e.name = 'Oeil_' + s; e.scale = (r * .985,) * 3
        bpy.ops.object.shade_smooth(); e.data.materials.append(eye_mat(o.get('iris', 'brun')))
        for lp in e.data.loops: q = e.data.vertices[lp.vertex_index].co; e.data.uv_layers[0].data[lp.index].uv = (.5 + q.x * .5 * (.98 if q.y < 0 else 1), .5 + q.z * .5)
        bone(e, arm, 'head'); parts.append(e)
    hairm = mat('Cheveux' + o['hair'][1:], srgb(o['hair']), .5)
    parts.append(H.build('Dents', V, [(f, u) for g, f, u in H.FACES if g == 'helper-upper-teeth'], mat('Dents', srgb('#efe9dc'), .25, coat=.5), arm))
    # cils
    lash = [(f, u) for g, f, u in H.FACES if 'eyelashes' in g]
    parts.append(H.build('Cils', V, lash, mat('Cils', (.01, .008, .007), .8), arm))
    # tête : surface de référence pour poser casque, cheveux et sourcils
    hb = BVHTree.FromPolygons([Vector(x) for x in V], [f for f, _ in body if all(DOM[i] == 'head' for i in f)])
    hv = V[[i for i in range(13380) if DOM[i] == 'head']]; top = hv[:, 2].max(); el = V[list({i for g, f, _ in H.FACES if g == 'helper-l-eye' for i in f})].mean(0)
    cen = Vector((0, (hv[:, 1].min() + hv[:, 1].max()) / 2 + .012, el[2] + .012))
    def shell(name, lo, off, m, seg=64, rings=22, front=0.0, rows=None):
        """Calotte épousant le crâne jusqu'à un angle `lo(azimut)`."""
        v, f = [], []
        for i in range(rings + 1):
            for k in range(seg):
                a = k / seg * math.tau; th = i / rings * lo(a); d = Vector((math.sin(th) * math.sin(a), -math.sin(th) * math.cos(a), math.cos(th)))
                h = hb.ray_cast(cen + d * .4, -d)[0]; r = ((h - cen).length if h else .1); v.append(cen + d * (r + off(a, th, i / rings)))
        for i in range(rings): f += [(i * seg + k, (i + 1) * seg + k, (i + 1) * seg + (k + 1) % seg, i * seg + (k + 1) % seg) for k in range(seg)]
        me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.polygons.foreach_set('use_smooth', [True] * len(f)); me.materials.append(m)
        ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); return ob
    # cheveux : base + mèches
    line = lambda a: 1.28 + .95 * (.5 - .5 * math.cos(a)) + .10 * math.sin(a * 2) ** 2      # bas de la nuque plus long que le front
    cap = shell('Cheveux', line, lambda a, t, i: .006 + .004 * noise.noise(Vector((math.sin(a) * 9, math.cos(a) * 9, t * 3))), hairm); bone(cap, arm, 'head'); parts.append(cap)
    rng = random.Random(o['name']); cu = bpy.data.curves.new('Meches', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = 1; cu.bevel_resolution = 1; cu.resolution_u = 3; cu.materials.append(hairm)
    def strand(ps, r):
        s = cu.splines.new('NURBS'); s.points.add(len(ps) - 1); s.order_u = 3; s.use_endpoint_u = True
        for i, p in enumerate(ps): s.points[i].co = (*p, 1); s.points[i].radius = r * (1 - (i / (len(ps) - 1)) ** 2 * .9)
    LEN = o.get('hairlen', .05)
    for k in range(900):
        a = rng.uniform(0, math.tau); L = line(a); t0 = L * rng.uniform(.72, .99); ps = []
        ln = LEN * rng.uniform(.6, 1.2) * (.45 if math.cos(a) > .6 else 1)
        for q in range(5):
            t = t0 + q / 4 * ln / .1; aa = a + (.10 * q / 4 * rng.uniform(-1, 1)); d = Vector((math.sin(t) * math.sin(aa), -math.sin(t) * math.cos(aa), math.cos(t)))
            h = hb.ray_cast(cen + d * .4, -d)[0]; r = min((h - cen).length if h else .1, .125); ps.append(cen + d * (r + .009 + .006 * math.sin(q) * rng.random()))
        strand(ps, rng.uniform(.0012, .0026))
    if o.get('tail'):
        root = cen + Vector((0, .085, -.035))
        for k in range(260):
            j = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))); e = Vector((rng.gauss(0, .02), 0, 0))
            strand([root + j * .005, root + Vector((0, .045, -.01)) + j * .009, root + Vector((0, .065, -.08)) + j * .013 + e * .5, root + Vector((0, .05, -.16)) + j * .012 + e, root + Vector((0, .035, -.20 - rng.random() * .04)) + j * .006 + e], rng.uniform(.0016, .003))
    for s in (-1, 1):                                       # sourcils
        for k in range(90):
            u = rng.random(); x = s * (.014 + .034 * u); z = el[2] + .0215 + .006 * math.sin(u * 2.4) - .004 * u + rng.uniform(-1, 1) * .0022 * (1.1 - u)
            h = hb.ray_cast(Vector((x, -.4, z)), Vector((0, 1, 0)))[0]
            if h: p = h + Vector((0, -.0008, 0)); strand([p, p + Vector((s * .004, -.0008, .002)), p + Vector((s * .008, .0006, .0015))], .00042)
    ho = bpy.data.objects.new('Meches', cu); bpy.context.collection.objects.link(ho); bone(ho, arm, 'head'); parts.append(ho)
    # casque : coque ventilée, visière, sangles
    hm = mat('Casque' + o['helmet'][1:], srgb(o['helmet']), .22, coat=1); foam = mat('Mousse', srgb('#202226'), .9)
    lowh = lambda a: 1.20 + .30 * (.5 - .5 * math.cos(a)) + .05 * math.sin(a) ** 2
    ridge = lambda a, t, i: .017 + .013 * math.sin(min(1, i * 1.15) * math.pi) ** .6 + .004 * math.cos(a * 8) * math.sin(i * math.pi)
    hel = shell('Casque', lowh, ridge, hm, 96, 30); vents = []
    for p in hel.data.polygons:
        c = p.center - cen; t = math.acos(max(-1, min(1, c.z / c.length))); a = math.atan2(c.x, -c.y); u = (a / math.tau * 8 + .5) % 1
        if .42 < t < 1.02 and abs(u - .5) < .24 * math.sin((t - .42) / .6 * math.pi) ** .5 : vents.append(p.index)
    import bmesh; bm = bmesh.new(); bm.from_mesh(hel.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in vents], context='FACES'); bm.to_mesh(hel.data); bm.free()
    x = hel.modifiers.new('e', 'SOLIDIFY'); x.thickness = .012; x.offset = -1; x = hel.modifiers.new('s', 'SUBSURF'); x.levels = 1; x.render_levels = 1
    inner = shell('CasqueInt', lambda a: lowh(a) - .03, lambda a, t, i: .012, foam); 
    for ob in (hel, inner): bone(ob, arm, 'head'); parts.append(ob)
    strap = mat('Sangle', srgb('#17181a'), .8)
    for s in (-1, 1):
        chin = Vector((0, hv[:, 1].min() + .045, J('head').z + .012)); pts = []
        for q in range(9):
            t = q / 8; p = Vector((s * .1 * math.cos(t * math.pi / 2) ** .7, cen.y - .005 + (chin.y - cen.y) * t * .8, cen.z - .01 + (chin.z - cen.z) * t)); d = Vector((s * 1, 0, 0)) if t < .75 else Vector((s * .4, 0, -1)).normalized()
            h = hb.ray_cast(p + d * .2, -d)[0]; pts.append((h or p) + d * .003)
        c = B.tube(pts, .0045, strap, None); c.data.bevel_resolution = 1; bone(c, arm, 'head'); parts.append(c)
    # chaussures
    for s, sg in (('l', 1), ('r', -1)):
        ids = sorted({i for f, _ in body for i in f if DOM[i] in (f'foot_{s}', f'ball_{s}') and V[i][2] < J(f'foot_{s}').z + .02}); P = V[ids]
        heel, toe = J(f'foot_{s}'), J(f'ball_{s}', 'tail'); ax = Vector((toe.x - heel.x, toe.y - heel.y, 0)).normalized(); si = Vector((-ax.y, ax.x, 0)); o0 = Vector((heel.x, heel.y, 0))
        q = np.array([[(Vector(p) - o0).dot(ax), (Vector(p) - o0).dot(si), p[2]] for p in P]); a0, a1 = q[:, 0].min() - .008, q[:, 0].max() + .012
        v, f, n, K = [], [], 24, 16
        def sec(u):
            x = a0 + (a1 - a0) * u; w = q[abs(q[:, 0] - x) < .022]; w = w if len(w) else q[abs(q[:, 0] - x).argsort()[:8]]
            return x, (w[:, 1].min() + w[:, 1].max()) / 2, (w[:, 1].max() - w[:, 1].min()) / 2 + .007, w[:, 2].max() + .008
        secs = [sec(i / (K - 1)) for i in range(K)]
        secs = [tuple(np.mean([secs[max(0, min(K - 1, i + d))][j] for d in (-1, 0, 1)]) for j in range(4)) for i in range(K)]
        def loft(name, prof, m):
            v, f = [], []
            for i, (x, c, w, h) in enumerate(secs):
                e = min(1, math.sin(max(.02, min(.98, i / (K - 1))) * math.pi) * 1.9) ** .55
                for k in range(n):
                    a = k / n * math.tau; y, z = prof(math.cos(a), math.sin(a), w * e, h, i / (K - 1)); p = o0 + ax * x + si * (c + y); v.append((p.x, p.y, z))
                if i: f += [((i - 1) * n + k, (i - 1) * n + (k + 1) % n, i * n + (k + 1) % n, i * n + k) for k in range(n)]
            f += [tuple(range(n)), tuple(reversed(range((K - 1) * n, K * n)))]; me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.polygons.foreach_set('use_smooth', [True] * len(f)); me.materials.append(m)
            ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); ob.modifiers.new('s', 'SUBSURF').render_levels = 1; bone(ob, arm, f'foot_{s}'); parts.append(ob)
        sp = lambda t, p: math.copysign(abs(t) ** p, t)
        loft('Basket_' + s, lambda c, z, w, h, u: (w * sp(c, .7) * (1 if z < 0 else 1 - .25 * z), .004 + h * (.5 + .5 * sp(z, .7))), cl('Basket', o['shoe']))
        loft('Semelle_' + s, lambda c, z, w, h, u: ((w + .005) * sp(c, .6), -.008 + .016 * (1 + sp(z, .3)) * (1 + .35 * (1 - u))), mat('Semelle', srgb('#f3f1ea'), .7))
        lace = mat('Lacet', srgb('#fafafa'), .8)
        for t in (.50, .57, .64, .71):
            i = t * (K - 1); x, c, w, h = secs[int(i)]
            pts = [o0 + ax * x + si * (c + w * .62 * j) + Vector((0, 0, h * (1.0 - .16 * j * j) + .006)) for j in (-1, -.5, 0, .5, 1)]; l = B.tube(pts, .0028, lace, None); bone(l, arm, f'foot_{s}'); parts.append(l)
    # cartable
    bg = mat('Cartable' + o['bag'][1:], srgb(o['bag']), .7); zz = J('spine_03').z
    back = max(p[1] for i, p in enumerate(V[:13380]) if DOM[i] in ('spine_03', 'spine_02') and abs(p[0]) < .1)
    def bag(sz, at, m, b=.035): ob = B.box(sz, m, None, at, b); ob.modifiers['b'].segments = 6; bone(ob, arm, 'spine_03'); parts.append(ob)
    bag((.27, .13, .34), (0, back + .075, zz - .02), bg, .045); bag((.21, .05, .16), (0, back + .15, zz - .085), bg, .022); bag((.17, .006, .012), (0, back + .177, zz - .03), mat('Bande', srgb('#e8ecec'), .2, .6), .002)
    tb = BVHTree.FromPolygons([Vector(x) for x in V], [f for f, _ in tig])
    for s in (-1, 1):
        pts = [Vector((s * .085, back + .02, zz + .10))]
        for q in range(8):
            a = math.pi * .30 + q / 7 * math.pi * 1.0; pts_o = Vector((s * (.092 + .012 * math.sin(a)), 0, zz + .03)); d = Vector((0, math.cos(a), math.sin(a)))
            h = tb.ray_cast(pts_o + d * .5, -d)[0]
            if h: pts.append(h + d * .022)
        pts.append(Vector((s * .11, back + .02, zz - .13))); c = B.tube(pts, .016, bg, None); c.data.bevel_resolution = 2; bone(c, arm, 'spine_03'); parts.append(c)
    return arm, parts, V
def bone(ob, arm, b):
    """Suit rigidement un os, sans bouger au repos."""
    ob.parent = arm; ob.parent_type = 'BONE'; ob.parent_bone = b; bpy.context.view_layer.update()
    pb = arm.pose.bones[b]; ob.matrix_parent_inverse = (arm.matrix_world @ pb.matrix @ Matrix.Translation((0, pb.length, 0))).inverted()
KIDS = [
    dict(name='Toi', gender='male', eth={'african': .75, 'caucasian': .25}, skin='#8a5638', shirt='#f2f1ec', pants='#2f4468', hair='#120d0b', helmet='#ff5a2c', bag='#24407a', bike='#ff5a2c', shoe='#d8402e', hairlen=.018),
    dict(name='Lina', gender='female', eth={'caucasian': 1}, skin='#dba382', shirt='#eebc3a', pants='#2d3a6a', hair='#5a2f1a', helmet='#3aa6b9', bag='#5b6bd6', bike='#e8742c', shoe='#f0f0f0', tail=1, iris='noisette', hairlen=.07),
    dict(name='Tom', gender='male', eth={'caucasian': .6, 'asian': .4}, skin='#cf9a74', shirt='#5b8f72', pants='#4b4a48', hair='#2a1a14', helmet='#2a2d34', bag='#d9483a', bike='#4fb0c6', shoe='#26364f'),
    dict(name='Sami', gender='male', eth={'african': 1}, skin='#5d3724', shirt='#d9583a', pants='#5a4a3a', hair='#0f0b0a', helmet='#f2c94c', bag='#2f8f8a', bike='#8ac926', shoe='#f2f2f2', hairlen=.014),
    dict(name='Jade', gender='female', eth={'asian': .9, 'caucasian': .1}, skin='#e2b08c', shirt='#7a8fe0', pants='#22263f', hair='#120e10', helmet='#e8e4ea', bag='#f2c94c', bike='#b04bc4', shoe='#e88aa8', tail=1, hairlen=.07),
    dict(name='Noe', gender='male', eth={'caucasian': 1}, skin='#e3ae90', shirt='#c9453a', pants='#6a5a48', hair='#b07a3a', helmet='#2f6f4a', bag='#8a4a2a', bike='#f2c94c', shoe='#33363c', iris='bleu', hairlen=.06),
]
