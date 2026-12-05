"""Kilim · Blender (bpy) ortak yardımcılar: sahne, malzeme, ışık, kamera, render.
bpy 4.x/5.x ile başsız (headless) Cycles render. Çalıştır: python3 Tools/blender/render_all.py
"""
import bpy, math, os
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
ART = os.path.join(ROOT, 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'art')
TMP = os.path.join('/tmp', 'kilim3d')
os.makedirs(TMP, exist_ok=True)

PAL = {'K': '#B23A2E', 'L': '#26385F', 'S': '#D9A23A', 'Z': '#6B7A2E', 'M': '#6E3A5E', 'CR': '#F6EFE3',
       'GOLD': '#E2B04A', 'WOOD': '#8A5A35', 'SKIN': '#F1C29B', 'INK': '#3A2A22'}


def lin(hexcol):
    c = tuple(int(hexcol[i:i + 2], 16) / 255 for i in (1, 3, 5))
    return (*[x ** 2.2 for x in c], 1.0)


def reset(samples=64, size=(512, 512), transparent=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.device = 'CPU'
    sc.render.film_transparent = transparent
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'Medium High Contrast'
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (1, 0.96, 0.9, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = 0.25
    return sc


def mat(name, col, rough=0.6, metal=0.0, sss=0.0, sheen=0.0, coat=0.0, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = lin(col) if isinstance(col, str) else col
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if sss:
        b.inputs['Subsurface Weight'].default_value = sss
        b.inputs['Subsurface Radius'].default_value = (1, 0.4, 0.25)
    if sheen: b.inputs['Sheen Weight'].default_value = sheen
    if coat: b.inputs['Coat Weight'].default_value = coat
    if emit:
        b.inputs['Emission Color'].default_value = lin(col) if isinstance(col, str) else col
        b.inputs['Emission Strength'].default_value = emit
    return m


def smooth(o):
    for p in o.data.polygons: p.use_smooth = True
    return o


def add(o, m=None):
    if m is not None: o.data.materials.append(m)
    return o


def sphere(loc, scale, m, seg=64):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, location=loc)
    o = bpy.context.object; o.scale = scale; add(o, m); return smooth(o)


def cyl(loc, r, depth, m, rot=(0, 0, 0), verts=64, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.object; add(o, m); smooth(o)
    if bevel: bevel_mod(o, bevel)
    return o


def torus(loc, R, r, m, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, location=loc, rotation=rot, major_segments=64, minor_segments=20)
    o = bpy.context.object; add(o, m); return smooth(o)


def bevel_mod(o, w, seg=6):
    b = o.modifiers.new('bv', 'BEVEL'); b.width = w; b.segments = seg; b.limit_method = 'ANGLE'
    o.modifiers.new('wn', 'WEIGHTED_NORMAL')
    return o


def boolean(o, cutter, op='DIFFERENCE'):
    b = o.modifiers.new('b', 'BOOLEAN'); b.object = cutter; b.operation = op; b.solver = 'EXACT'
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier='b')
    bpy.data.objects.remove(cutter)
    return o


def light(name, loc, energy, size, col=(1, 1, 1), target=(0, 0, 0)):
    sc = bpy.context.scene
    l = bpy.data.lights.new(name, 'AREA'); l.energy = energy; l.size = size; l.color = col
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    o.visible_camera = False
    d = Vector(target) - o.location; o.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    return o


def studio(target=(0, 0, 0), scale=1.0, warm=True):
    k = (1, 0.93, 0.82) if warm else (1, 1, 1)
    light('key', (-3 * scale, -4 * scale, 4 * scale), 650 * scale * scale, 3 * scale, k, target)
    light('fill', (4 * scale, -3 * scale, 2 * scale), 220 * scale * scale, 4 * scale, (0.86, 0.9, 1), target)
    light('rim', (0, 4 * scale, 3.5 * scale), 520 * scale * scale, 3 * scale, (1, 0.86, 0.7), target)


def camera(loc, target, lens=85, ortho=None):
    sc = bpy.context.scene
    cam = bpy.data.cameras.new('cam'); cam.lens = lens
    if ortho: cam.type = 'ORTHO'; cam.ortho_scale = ortho
    o = bpy.data.objects.new('cam', cam); sc.collection.objects.link(o); o.location = loc
    d = Vector(target) - Vector(loc); o.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    sc.camera = o
    return o


def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def image_mat(name, img_path, rough=0.85, sheen=0.7, bump_path=None, bump_scale=1.0, bump_strength=0.6, alpha=True, closest=False):
    """Görsel dokulu kumaş malzemesi: renk+alfa görselden, dokuma kabartması (bump) ayrı ızgara dokusundan."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; Lk = nt.links
    b = N['Principled BSDF']
    b.inputs['Roughness'].default_value = rough
    b.inputs['Sheen Weight'].default_value = sheen
    tex = N.new('ShaderNodeTexImage'); tex.image = bpy.data.images.load(img_path)
    tex.interpolation = 'Closest' if closest else 'Linear'
    tex.extension = 'CLIP' if alpha else 'REPEAT'
    Lk.new(tex.outputs['Color'], b.inputs['Base Color'])
    if alpha:
        Lk.new(tex.outputs['Alpha'], b.inputs['Alpha'])
        m.blend_method = 'BLEND' if hasattr(m, 'blend_method') else None
    if bump_path:
        tc = N.new('ShaderNodeTexCoord'); mp = N.new('ShaderNodeMapping')
        mp.inputs['Scale'].default_value = (bump_scale, bump_scale, 1)
        bt = N.new('ShaderNodeTexImage'); bt.image = bpy.data.images.load(bump_path); bt.image.colorspace_settings.name = 'Non-Color'
        bt.extension = 'REPEAT'
        bm = N.new('ShaderNodeBump'); bm.inputs['Strength'].default_value = bump_strength; bm.inputs['Distance'].default_value = 0.02
        Lk.new(tc.outputs['UV'], mp.inputs['Vector']); Lk.new(mp.outputs['Vector'], bt.inputs['Vector'])
        Lk.new(bt.outputs['Color'], bm.inputs['Height']); Lk.new(bm.outputs['Normal'], b.inputs['Normal'])
    return m
