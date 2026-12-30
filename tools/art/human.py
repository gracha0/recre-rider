"""Enfants cyclistes réalistes à partir de la base libre MakeHuman / MPFB (données CC0).
Le corps n'existe que là où il dépasse des habits : tête, cou, avant-bras, mains."""
import bpy, gzip, json, math, random
import numpy as np
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree
import os
D = os.environ.get('MPFB_DATA', '/home/user/makehumancommunity/mpfb2/src/mpfb/data')

def load_obj():
    vs, uvs, faces, grp = [], [], [], None
    for l in open(D + '/3dobjs/base.obj'):
        p = l.split()
        if not p: continue
        if p[0] == 'v': vs.append([float(x) for x in p[1:4]])
        elif p[0] == 'vt': uvs.append((float(p[1]), float(p[2])))
        elif p[0] == 'g': grp = p[1]
        elif p[0] == 'f':
            c = [q.split('/') for q in p[1:]]
            faces.append((grp, [int(q[0]) - 1 for q in c], [int(q[1]) - 1 for q in c]))
    return np.array(vs), uvs, faces
BASE, UVS, FACES = load_obj()

def target(path):
    out = np.zeros_like(BASE)
    with gzip.open(f'{D}/targets/{path}.target.gz', 'rt') as f:
        for l in f:
            if l[0] in '#\n': continue
            a = l.split()
            if len(a) == 4: out[int(a[0])] = [float(x) for x in a[1:]]
    return out

RIG = json.load(open(D + '/rigs/standard/rig.game_engine.json'))
W = json.load(open(D + '/rigs/standard/weights.game_engine.json'))['weights']
BONES = [b for b in W if b in RIG]
WM = np.zeros((len(BASE), len(BONES)))
for j, b in enumerate(BONES):
    for i, w in W[b]: WM[i, j] = w
CUBES = {}
for g, f, _ in FACES:
    if g.startswith('joint'): CUBES.setdefault(g, set()).update(f)

def morph(gender, eth, young=.15, extra=()):
    V = BASE.copy()
    for age, k in (('child', 1 - young), ('young', young)):
        for e, w in eth.items(): V += k * w * target(f'macrodetails/{e}-{gender}-{age}')
        V += k * target(f'macrodetails/universal-{gender}-{age}-averagemuscle-averageweight')
    for t, w in extra: V += w * target(t)
    return np.stack([V[:, 0], -V[:, 2], V[:, 1]], 1) * .1

def joint(V, b, end):
    s = RIG[b][end]
    if s['strategy'] == 'CUBE': return V[list(CUBES[s['cube_name']])].mean(0)
    if s['strategy'] == 'VERTEX': return V[s['vertex_index']]
    if s['strategy'] == 'MEAN': return V[s['vertex_indices']].mean(0)
    return np.array(s['default_position'])

def armature(V, name):
    a = bpy.data.armatures.new(name); o = bpy.data.objects.new(name, a); bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode='EDIT')
    for b in RIG:
        e = a.edit_bones.new(b); e.head = joint(V, b, 'head'); e.tail = joint(V, b, 'tail'); e.roll = RIG[b]['roll']
        if e.length < .005: e.tail = e.head + Vector((0, 0, .05))
    for b in RIG:
        if RIG[b]['parent']: a.edit_bones[b].parent = a.edit_bones[RIG[b]['parent']]
    bpy.ops.object.mode_set(mode='OBJECT'); return o

def build(name, V, faces, mat, arm, off=0.0, weights=None, subdiv=0, fn=None, uvs=True):
    """faces : [(indices, uv)] ; ne garde que les sommets utiles, pousse de `off` le long des normales."""
    used = sorted({i for f, _ in faces for i in f}); m = {v: i for i, v in enumerate(used)}
    me = bpy.data.meshes.new(name); me.from_pydata([V[i] for i in used], [], [[m[i] for i in f] for f, _ in faces])
    if uvs:
        ul = me.uv_layers.new(); k = 0
        for f, u in faces:
            for x in u: ul.data[k].uv = UVS[x]; k += 1
    me.update()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for v in list(me.vertices):
        pass
    N = [v.normal.copy() for v in me.vertices]
    for v in me.vertices:
        d = off(used[v.index], v.co) if callable(off) else off
        v.co += N[v.index] * d
    if fn: fn(o, used)
    for j, b in enumerate(BONES):
        vg = None
        for n, i in enumerate(used):
            w = WM[i, j]
            if w > .001:
                vg = vg or o.vertex_groups.new(name=b); vg.add([n], w, 'REPLACE')
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    if isinstance(mat, (list, tuple)): [me.materials.append(x) for x in mat]
    else: me.materials.append(mat)
    if subdiv:
        s = o.modifiers.new('sub', 'SUBSURF'); s.levels = s.render_levels = subdiv
    if arm:
        o.parent = arm; md = o.modifiers.new('arm', 'ARMATURE'); md.object = arm
    return o
