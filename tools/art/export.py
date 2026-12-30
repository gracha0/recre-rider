"""Exporte enfants, vélo et décor en FBX vers le projet Unity, avec la table des matériaux."""
import bpy, json, os, sys, bmesh
import kid as K, bike as B, env as E, mats
from mats import mat, tmat, srgb
OUT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/RecreRider/Assets/Resources/Models'))
def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)
def lighten():
    """Version jeu : moins de facettes que l'image d'aperçu."""
    for o in bpy.data.objects:
        if o.type == 'CURVE':
            c = o.data; c.bevel_resolution = 0 if o.name.startswith('Meches') else min(c.bevel_resolution, 1); c.resolution_u = min(c.resolution_u, 2 if o.name.startswith('Meches') else 4)
            if o.name.startswith('Meches'):
                for i, s in reversed(list(enumerate(c.splines))):
                    if i % 4: c.splines.remove(s)
                    else:
                        for p in s.points: p.radius *= 2.1
        for m in o.modifiers:
            if m.type == 'SUBSURF': m.levels = 0 if o.name.startswith(('Corps', 'Casque', 'Semelle', 'selle')) else 1
            if m.type == 'SUBSURF' and o.name.startswith('Casque'): m.show_viewport = False
            if m.type == 'BEVEL': m.segments = 1 if m.width < .02 else 2
            if m.type == 'SOLIDIFY' and o.name.startswith(('TeeShirt', 'Jean')): m.show_viewport = False
def join(name, objs, arm=None):
    """Fusionne des objets évalués en un maillage ; garde poids et UV."""
    bpy.context.view_layer.update(); 
    for o in objs:
        for m in o.modifiers:
            if m.type == 'ARMATURE': m.show_viewport = False
    dg = bpy.context.evaluated_depsgraph_get(); new = []
    for o in objs:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg); w = o.matrix_world.copy(); me.transform(w)
        if w.determinant() < 0: me.flip_normals()
        if not len(me.materials) and o.data.materials: me.materials.append(o.data.materials[0])
        while len(me.uv_layers) > 1: me.uv_layers.remove(me.uv_layers[-1])
        if not me.uv_layers: me.uv_layers.new(name='UVMap')
        me.uv_layers[0].name = 'UVMap'; n = bpy.data.objects.new(o.name + '_x', me); bpy.context.collection.objects.link(n)
        if arm:
            if o.parent_type == 'BONE': n.vertex_groups.new(name=o.parent_bone).add(range(len(me.vertices)), 1, 'REPLACE')
            else:
                for g in o.vertex_groups: n.vertex_groups.new(name=g.name)
        new.append(n)
    bpy.ops.object.select_all(action='DESELECT'); [n.select_set(True) for n in new]; bpy.context.view_layer.objects.active = new[0]; bpy.ops.object.join(); r = bpy.context.object; r.name = r.data.name = name
    return r
def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
def fbx(name, objs, arm=False):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{name}.fbx', use_selection=True, object_types={'ARMATURE', 'MESH', 'EMPTY'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False, mesh_smooth_type='OFF', use_tspace=False, use_armature_deform_only=False)
def kids(which):
    for i in which:
        reset(); o = K.KIDS[i]; arm, parts, V = K.kid(o); lighten(); m = join('Maillage', parts, arm); m.parent = arm; md = m.modifiers.new('a', 'ARMATURE'); md.object = arm; n = 'Enfant_' + o['name'].replace('é', 'e'); print(n, tris(m), 'triangles', len(m.data.materials), 'matériaux', 'sans poids:', sum(1 for v in m.data.vertices if not v.groups)); fbx(n, [arm, m])
def bikes():
    reset(); root = B.bike('#ffffff'); lighten(); bpy.context.view_layer.update(); keep = [o for o in bpy.data.objects if o.type == 'EMPTY']; tot = 0; res = []
    for e in keep:
        ch = [c for c in e.children if c.type != 'EMPTY']
        if not ch: continue
        m = join('M_' + e.name, ch); tot += tris(m); m.data.transform(e.matrix_world.inverted()); m.matrix_world = e.matrix_world; mw = m.matrix_world.copy(); m.parent = e; m.matrix_parent_inverse.identity(); m.matrix_basis.identity(); res.append(m)
    print('Velo', tot, 'triangles'); fbx('Velo', keep + res)
def decor():
    reset()
    for n, f in E.ALL.items(): o = f(); print(n, tris(o), 'triangles'); fbx(n, [o]); bpy.data.objects.remove(o)
    # matériaux utilisés seulement par les scripts Unity
    tmat('Asphalte', 'asphalte', tile=.16); tmat('Bordure', 'enduit', srgb('#b9b4a8'), .8); tmat('Dalles', 'dalles', tile=.42); E.M('herbe'); mat('Marquage', srgb('#dcdad2'), .7); mat('Eau', (.02, .03, .04), .02, coat=1)
    for a, b in (('BonbonRouge', '#e23b4e'), ('BonbonVert', '#3fae5a'), ('BonbonJaune', '#f4c430'), ('Canette', '#2f7fd6'), ('Pansement', '#e8b98a')): mat(a, srgb(b), .2, coat=1)
if __name__ == '__main__':
    k = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
    if k == 'kids': kids([int(x) for x in sys.argv[2:]])
    elif k == 'bike': bikes()
    else: decor()
    os.makedirs('/tmp/specs', exist_ok=True); json.dump(mats.SPEC, open(f'/tmp/specs/{k}{"".join(sys.argv[2:])}.json', 'w'))
