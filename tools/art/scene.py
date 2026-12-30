"""Image d'aperçu : la rue de l'école montée avec les pièces exportées vers Unity."""
import bpy, math, random, sys, base64, re
import env as E, kid as K, bike as B, pose as P
from mats import mat, tmat, srgb
def inst(src, at, rz=0, s=1):
    o = bpy.data.objects.new(src.name, src.data); o.location = at; o.rotation_euler = (0, 0, rz); o.scale = (s,) * 3; bpy.context.collection.objects.link(o); return o
def strip(x0, x1, z, m, y0=-60, y1=140, z2=None):
    me = bpy.data.meshes.new('s'); me.from_pydata([(x0, y0, z), (x1, y0, z if z2 is None else z2), (x1, y1, z if z2 is None else z2), (x0, y1, z)], [], [(0, 1, 2, 3)]); u = me.uv_layers.new()
    for l in me.loops: c = me.vertices[l.vertex_index].co; u.data[l.index].uv = (c.x + c.z, c.y)
    me.materials.append(m); o = bpy.data.objects.new('s', me); bpy.context.collection.objects.link(o)
def street():
    R = random.Random(4); L = {k: f() for k, f in E.ALL.items()}
    for o in L.values(): o.location = (0, -500, 0)
    strip(-6, 6, 0, tmat('Asphalte', 'asphalte', tile=.16))
    for s in (-1, 1):
        a, b = sorted((s * 6, s * 6.25)); strip(a, b, .13, tmat('Bordure', 'enduit', srgb('#b9b4a8'), .8)); a, b = sorted((s * 6.25, s * 9.2)); strip(a, b, .13, tmat('Dalles', 'dalles', tile=.42)); a, b = sorted((s * 9.2, s * 60)); strip(a, b, .10, E.M('herbe')); strip(s * 6, s * 6.0001, 0, tmat('Bordure', 'enduit', tile=.8), z2=.13)
        y = 2
        while y < 130:
            n = 'Ecole' if s > 0 and y < 5 else R.choice(['MaisonBrique', 'MaisonCreme', 'MaisonRose', 'MaisonHaute']); w = {'Ecole': 27, 'MaisonBrique': 9.6, 'MaisonCreme': 8.6, 'MaisonRose': 11.1, 'MaisonHaute': 8.1}[n]
            inst(L[n], (s * (22 if n == 'Ecole' else 16.2), y + w / 2 - 6, .1), s * math.pi / 2 * 1); y += w + R.uniform(1.2, 3)
        for k in range(32):
            y = -8 + k * 4
            if s > 0 and 2 < y < 14: continue
            inst(L['Haie' if (k // 4 + (s > 0)) % 2 else 'Cloture'], (s * 9.7, y, .1), math.pi / 2)
        for k in range(9): inst(L['Lampadaire'], (s * 6.7, 6 + k * 16 + (8 if s > 0 else 0), .13), s * -math.pi / 2)
        for k in range(12): inst(L['Platane' if k % 2 else 'Tilleul'], (s * 7.9, 11 + k * 10.5 + s * 2, .13), R.random() * 6, R.uniform(.85, 1.1))
    inst(L['Portail'], (9.7, 8, .1), math.pi / 2)
    for k in range(40):
        me = strip(-.07, .07, .006, mat('Marquage', srgb('#dcdad2'), .7), -30 + k * 5, -27 + k * 5)
    for k in range(9): strip(-5.6 + k * 1.3, -4.95 + k * 1.3, .006, mat('Marquage', srgb('#dcdad2'), .7), 14, 17)
    return L
def world(h, strength=1.0):
    p = f'/tmp/{h}.exr'; open(p, 'wb').write(base64.b64decode(re.search(r"base64,([^']+)", open(f'{HDRI}/{h}.exr.js').read()).group(1)))
HDRI = '/home/user/work/dl/pm/package/hdri'
def sky(el=.42, rot=3.75, k=.12):
    w = bpy.data.worlds.new('w'); bpy.context.scene.world = w; w.use_nodes = True; n = w.node_tree.nodes; t = n.new('ShaderNodeTexSky')
    try: t.sky_type = 'MULTIPLE_SCATTERING'
    except TypeError: t.sky_type = 'NISHITA'
    t.sun_elevation = el; t.sun_rotation = rot; t.sun_disc = False; w.node_tree.links.new(t.outputs[0], n['Background'].inputs[0]); n['Background'].inputs[1].default_value = k
    s = bpy.data.lights.new('soleil', 'SUN'); s.energy = 4.2; s.angle = .012; s.color = (1, .80, .58); o = bpy.data.objects.new('soleil', s); bpy.context.collection.objects.link(o)
    d = B.V((math.sin(rot) * math.cos(el), math.cos(rot) * math.cos(el), math.sin(el))); o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
def rider(i, at, crank, tilt=0, rz=0):
    pre = set(bpy.data.objects); o = K.KIDS[i]; arm, _, V0 = K.kid(o); b = B.bike(o['bike']); P.ride(arm, V0, crank, look=0)
    [setattr(x, 'rotation_euler', (crank, 0, 0)) for x in bpy.data.objects if x not in pre and x.name.startswith('Pedalier')]
    root = bpy.data.objects.new('R', None); bpy.context.collection.objects.link(root); arm.parent = root; b.parent = root; root.location = at; root.rotation_euler = (0, tilt, rz); return root
if __name__ == '__main__':
    q, out = sys.argv[1], sys.argv[2]; bpy.ops.wm.read_factory_settings(use_empty=True); L = street(); sky()
    n = 6 if q == 'hd' else int(q)
    for i, at, c, t, z in [(0, (-.5, 0, 0), .6, .10, -.05), (1, (1.35, 1.9, 0), 2.1, -.05, .03), (3, (-2.5, 2.7, 0), 4.0, .06, 0), (2, (.35, 4.9, 0), 1.2, 0, 0), (4, (2.9, 5.6, 0), 3.1, -.03, 0), (5, (-1.6, 7.0, 0), 5.0, .04, 0)][:n]: rider(i, at, c, t, z)
    for k, at, z in (('Cone', (-3.6, -1.2, 0), .3), ('Cone', (-4.3, .7, 0), 1), ('Poubelle', (6.9, 1.2, .13), -1.4), ('Voiture', (4.75, 21, 0), 0), ('Chien', (4.5, 1.3, 0), 1.2), ('Ballon', (3.2, -.6, 0), .5)): inst(L[k], at, z)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 5; sc.cycles.transparent_max_bounces = 12; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = .1
    sc.cycles.samples = 48 if q == 'hd' else 10; sc.render.resolution_x = 1600 if q == 'hd' else 800; sc.render.resolution_y = 900 if q == 'hd' else 450
    c = bpy.data.cameras.new('c'); c.lens = 31; o = bpy.data.objects.new('c', c); o.location = (-1.5, -3.7, .85); o.rotation_euler = (B.V((.25, 3, 1.15)) - o.location).to_track_quat('-Z', 'Y').to_euler(); bpy.context.collection.objects.link(o); sc.camera = o; c.dof.use_dof = True; c.dof.focus_distance = 3.8; c.dof.aperture_fstop = 5
    sc.render.filepath = out; bpy.ops.render.render(write_still=True)
