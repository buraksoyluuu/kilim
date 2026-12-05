"""Düz kilim görsellerini gerçek dokuma kumaş gibi 3D render eder (renk görselden, ilmek kabartması weave.py'den)."""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from weave import weave_height


def fabric_patch(src, out, size=512, stitches=40, tilt=8, wave=0.03, samples=40, shadow=True, fringe=False, rot=0):
    sc = reset(samples, (size, size))
    wh = weave_height()
    bpy.ops.mesh.primitive_plane_add(size=2, location=(0, 0, 0))
    p = bpy.context.object
    p.rotation_euler = (0, 0, math.radians(rot))
    sub = p.modifiers.new('s', 'SUBSURF'); sub.subdivision_type = 'SIMPLE'; sub.levels = 5; sub.render_levels = 5
    if wave:
        t = bpy.data.textures.new('n', 'CLOUDS'); t.noise_scale = 0.9
        dm = p.modifiers.new('d', 'DISPLACE'); dm.texture = t; dm.strength = wave; dm.mid_level = 0.5
    m = image_mat('fab', src, bump_path=wh, bump_scale=stitches / 8, bump_strength=0.55)
    m.node_tree.nodes['Principled BSDF'].inputs['Sheen Weight'].default_value = 0.35
    p.data.materials.append(m)
    sol = p.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = 0.02
    if shadow:
        bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, -0.06))
        sh = bpy.context.object; sh.is_shadow_catcher = True
    camera((0, -math.sin(math.radians(tilt)) * 6, math.cos(math.radians(tilt)) * 6), (0, 0, 0), lens=36 * 6 / 2.35)
    light('key', (-3, -3, 5), 190, 6, (1, 0.95, 0.88))
    light('fill', (3, -1, 3), 70, 5, (0.88, 0.92, 1))
    light('rim', (0, 4, 2), 90, 3, (1, 0.9, 0.8))
    return render(out)




def fabric_tile(src, out, size=512, stitches=48, samples=32):
    """Döşenebilir dokuma zemin (harita kilimleri): ortografik tepeden, tekdüze güneş ışığı → kenarlar dikişsiz."""
    sc = reset(samples, (size, size), transparent=False)
    sc.world.node_tree.nodes['Background'].inputs[0].default_value = (1, 1, 1, 1)
    sc.world.node_tree.nodes['Background'].inputs[1].default_value = 0.55
    wh = weave_height()
    bpy.ops.mesh.primitive_plane_add(size=2, location=(0, 0, 0))
    p = bpy.context.object
    m = image_mat('tile', src, bump_path=wh, bump_scale=stitches / 8, bump_strength=0.5, alpha=False, rough=0.9, sheen=0.3)
    m.node_tree.nodes['Image Texture'].extension = 'REPEAT'
    p.data.materials.append(m)
    camera((0, 0, 5), (0, 0, 0), ortho=2.0)
    sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 2.2; sun.angle = math.radians(25); sun.color = (1, 0.96, 0.9)
    so = bpy.data.objects.new('sun', sun); sc.collection.objects.link(so); so.rotation_euler = (math.radians(35), 0, math.radians(-30))
    return render(out)


def fabric_icon(src, out, size=1024, stitches=56, samples=48):
    """Uygulama simgesi: tam dolu (opak) dokuma kumaş, hafif yastık kabarıklığı ve kenar gölgesi."""
    sc = reset(samples, (size, size), transparent=False)
    sc.world.node_tree.nodes['Background'].inputs[0].default_value = (0.35, 0.1, 0.08, 1)
    wh = weave_height()
    bpy.ops.mesh.primitive_plane_add(size=2.3, location=(0, 0, 0))
    p = bpy.context.object
    sub = p.modifiers.new('s', 'SUBSURF'); sub.subdivision_type = 'SIMPLE'; sub.levels = 5; sub.render_levels = 5
    t = bpy.data.textures.new('n', 'CLOUDS'); t.noise_scale = 1.2
    dm = p.modifiers.new('d', 'DISPLACE'); dm.texture = t; dm.strength = 0.02
    m = image_mat('ic', src, bump_path=wh, bump_scale=stitches / 8, bump_strength=0.5, alpha=False, rough=0.85, sheen=0.35)
    m.node_tree.nodes['Image Texture'].extension = 'EXTEND'
    p.data.materials.append(m)
    camera((0, 0, 6), (0, 0, 0), ortho=2.0)
    light('key', (-2.5, 2.5, 4), 160, 5, (1, 0.95, 0.88)); light('fill', (2.5, -2, 3), 60, 5, (0.9, 0.93, 1))
    return render(out)


def run_all():
    A = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'src')   # düz kaynaklar
    fabric_patch(os.path.join(A, 'medallion.png'), os.path.join(TMP, 'medallion.png'))
    fabric_patch(os.path.join(A, 'logo.png'), os.path.join(TMP, 'logo.png'), tilt=10)
    for i in range(5):
        fabric_tile(os.path.join(A, f'map_kilim_{i}.png'), os.path.join(TMP, f'map_kilim_{i}.png'))
    fabric_icon(os.path.join(A, 'icon_1024.png'), os.path.join(TMP, 'icon_1024.png'))


if __name__ == '__main__':
    run_all()
