import bpy, os
TEX = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/RecreRider/Assets/Art/Textures')
SPEC = {}      # nom du matériau -> réglages relus par Unity (Assets/Art/materials.json)
def _img(f, data=False):
    if not os.path.exists(f'{TEX}/{f}'): f = f[:-4] + '.jpg'
    i = bpy.data.images.load(os.path.abspath(f'{TEX}/{f}'), check_existing=True)
    if data: i.colorspace_settings.name = 'Non-Color'
    return i
def tmat(name, tex, tint=(1, 1, 1), tile=1, rough=None, metal=0, coat=0, sss=0, cut=False, normal=True, bump=1.0):
    """Matériau texturé : identique dans Blender et dans Unity (URP Lit)."""
    if name in bpy.data.materials: return bpy.data.materials[name]
    SPEC[name] = dict(tex=tex, color=list(tint), tile=tile, rough=-1 if rough is None else rough, metal=metal, coat=coat, cut=cut, emit=0, alpha=1, normal=normal and not cut, bump=bump)
    m = bpy.data.materials.new(name); m.use_nodes = True; n = m.node_tree.nodes; L = m.node_tree.links; b = n['Principled BSDF']
    uv = n.new('ShaderNodeUVMap'); mp = n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (tile, tile, 1); L.new(uv.outputs[0], mp.inputs[0])
    def T(f, d=False): t = n.new('ShaderNodeTexImage'); t.image = _img(f, d); L.new(mp.outputs[0], t.inputs[0]); return t
    c = T(tex + '_c.png'); mx = n.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1; mx.inputs[7].default_value = (*tint, 1); L.new(c.outputs[0], mx.inputs[6]); L.new(mx.outputs[2], b.inputs['Base Color'])
    b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .05; b.inputs['Roughness'].default_value = rough if rough is not None else .85
    if sss: b.inputs['Subsurface Weight'].default_value = sss; b.inputs['Subsurface Radius'].default_value = (.012, .004, .002); b.inputs['Subsurface Scale'].default_value = 1
    if cut: L.new(c.outputs[1], b.inputs['Alpha']); b.inputs['Transmission Weight'].default_value = .0
    elif normal:
        if rough is None: t = T(tex + '_m.png', True); iv = n.new('ShaderNodeMath'); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1; L.new(t.outputs[1], iv.inputs[1]); L.new(iv.outputs[0], b.inputs['Roughness'])
        t = T(tex + '_n.png', True); nm = n.new('ShaderNodeNormalMap'); nm.inputs[0].default_value = bump; L.new(t.outputs[0], nm.inputs['Color']); L.new(nm.outputs[0], b.inputs['Normal'])
    return m
def mat(name, col, rough=.6, metal=0, coat=0, sss=0, noise=None, bump=0, scale=40, spec=.5, emit=0, alpha=1):
    if name in bpy.data.materials: return bpy.data.materials[name]
    SPEC[name] = dict(tex='', color=list(col), tile=1, rough=rough, metal=metal, coat=coat, cut=False, emit=emit, alpha=alpha, normal=False, bump=1)
    m = bpy.data.materials.new(name); m.use_nodes = True; n = m.node_tree.nodes; L = m.node_tree.links
    b = n['Principled BSDF']; b.inputs['Alpha'].default_value = alpha; b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .08
    b.inputs['Specular IOR Level'].default_value = spec
    if sss: b.inputs['Subsurface Weight'].default_value = sss; b.inputs['Subsurface Radius'].default_value = (.012, .004, .002); b.inputs['Subsurface Scale'].default_value = 1
    if emit: b.inputs['Emission Color'].default_value = (*col, 1); b.inputs['Emission Strength'].default_value = emit
    if noise or bump:
        tc = n.new('ShaderNodeTexCoord'); tx = n.new('ShaderNodeTexNoise'); tx.inputs['Scale'].default_value = scale; tx.inputs['Detail'].default_value = 8
        L.new(tc.outputs['Object'], tx.inputs['Vector'])
        if noise:
            r = n.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position = .3; r.color_ramp.elements[1].position = .7
            r.color_ramp.elements[0].color = (*[c * (1 - noise) for c in col], 1); r.color_ramp.elements[1].color = (*[min(1, c * (1 + noise)) for c in col], 1)
            L.new(tx.outputs['Fac'], r.inputs['Fac']); L.new(r.outputs['Color'], b.inputs['Base Color'])
        if bump:
            bp = n.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = bump; bp.inputs['Distance'].default_value = .002
            L.new(tx.outputs['Fac'], bp.inputs['Height']); L.new(bp.outputs['Normal'], b.inputs['Normal'])
    return m
def srgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c)
def eye_mat(k): return tmat('Oeil_' + k, 'oeil_' + k, rough=.12, coat=1, normal=False)
