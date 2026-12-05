"""Küçük 3D nesneler: coin, ilmek makarası, yıldız (beyaz, renklenebilir), harita düğmesi (beyaz), düğüm, güve."""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from PIL import Image, ImageDraw, ImageFilter


def _cam_front(dist=6, tilt=18, lens=None, frame=2.4):
    t = math.radians(tilt)
    lens = lens or 36 * dist / frame
    camera((0, -math.cos(t) * dist, math.sin(t) * dist), (0, 0, 0), lens=lens)


def coin(out, size=128):
    reset(48, (size, size))
    gold = mat('gold', '#E7B44C', 0.28, metal=1.0)
    # gövde
    c = cyl((0, 0, 0), 1.0, 0.22, gold, rot=(math.radians(90), 0, 0), verts=96, bevel=0.06)
    # kabartma: halka + elmas motif
    torus((0, -0.12, 0), 0.82, 0.045, gold, rot=(math.radians(90), 0, 0))
    bpy.ops.mesh.primitive_cube_add(size=0.62, location=(0, -0.12, 0), rotation=(0, math.radians(45), 0))
    d = bpy.context.object; d.scale = (1, 0.12, 1); add(d, mat('red', '#B23A2E', 0.35, coat=0.6)); bevel_mod(d, 0.03)
    bpy.ops.mesh.primitive_cube_add(size=0.28, location=(0, -0.15, 0), rotation=(0, math.radians(45), 0))
    d2 = bpy.context.object; d2.scale = (1, 0.12, 1); add(d2, gold); bevel_mod(d2, 0.02)
    for a in range(4):
        x, z = math.cos(a * math.pi / 2) * 0.55, math.sin(a * math.pi / 2) * 0.55
        sphere((x, -0.13, z), (0.06, 0.04, 0.06), gold, 24)
    _cam_front(8, 12, frame=2.35)
    studio((0, 0, 0), 1.6)
    return render(out)


def ilmek(out, size=128):
    reset(48, (size, size))
    wood = mat('wood', '#9A6A42', 0.55)
    yarn = mat('yarn', '#A92A1F', 0.95, sheen=0.6)
    cyl((0, 0, 0.78), 0.62, 0.16, wood, bevel=0.05)
    cyl((0, 0, -0.78), 0.62, 0.16, wood, bevel=0.05)
    cyl((0, 0, 0), 0.22, 1.5, wood)
    # sarılı ip: helis halkalar
    for i in range(20):
        z = -0.62 + i * 0.065
        torus((0, 0, z), 0.43, 0.05, yarn, rot=(math.radians(5 if i % 2 else -5), math.radians(3 if i % 3 else -3), 0))
    _cam_front(7, 14, frame=2.1)
    studio((0, 0, 0), 1.6)
    return render(out)


def star(out, size=256):
    """Beyaz 3D yıldız: oyun kodu Theme.Gold ile renklendiriyor (çarpma), gölgeler hacim verir."""
    reset(48, (size, size))
    white = mat('w', '#FFFFFF', 0.35, coat=0.5)
    verts, faces = [], []
    pts = []
    for i in range(10):
        r = 1.0 if i % 2 == 0 else 0.45
        a = math.pi / 2 + i * math.pi / 5
        pts.append((math.cos(a) * r, math.sin(a) * r))
    # piramit yüzlü yıldız (orta tepe öne çıkık)
    verts = [(x, 0, z) for x, z in pts] + [(0, -0.32, 0), (0, 0.12, 0)]
    for i in range(10):
        j = (i + 1) % 10
        faces.append((i, j, 10)); faces.append((j, i, 11))
    me = bpy.data.meshes.new('star'); me.from_pydata(verts, [], faces); me.update()
    o = bpy.data.objects.new('star', me); bpy.context.scene.collection.objects.link(o); add(o, white)
    bevel_mod(o, 0.03, 4)
    _cam_front(7, 6, frame=2.25)
    light('key', (-3, -5, 4), 520, 4, (1, 1, 1)); light('fill', (4, -3, 1), 140, 5); light('rim', (0, 4, 3), 300, 3)
    return render(out)


def map_node(out, size=176):
    """Beyaz yuvarlak harita düğmesi (kod renklendiriyor): kabarık disk + iç halka."""
    reset(48, (size, size))
    white = mat('w', '#FFFFFF', 0.4, coat=0.4)
    cyl((0, 0, 0), 1.0, 0.3, white, rot=(math.radians(90), 0, 0), verts=96, bevel=0.14)
    torus((0, -0.17, 0), 0.74, 0.04, white, rot=(math.radians(90), 0, 0))
    _cam_front(8, 10, frame=2.3)
    light('key', (-3, -5, 4), 520, 4); light('fill', (4, -3, 1), 140, 5); light('rim', (0, 4, 3), 300, 3)
    return render(out)


def knot(out, size=128):
    """Düğüm: iki ilmekli altın sarısı yün düğüm + ortada bağ."""
    reset(48, (size, size))
    yarn = mat('yarn', '#E2A93A', 0.85, sheen=1.0)
    band = mat('band', '#B8792A', 0.8, sheen=0.8)
    torus((-0.42, 0, 0), 0.38, 0.13, yarn, rot=(math.radians(90), math.radians(20), 0))
    torus((0.42, 0, 0), 0.38, 0.13, yarn, rot=(math.radians(90), math.radians(-20), 0))
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.16, depth=1.5, location=(0, -0.05, 0))
    b = bpy.context.object; add(b, band); smooth(b); bevel_mod(b, 0.05)
    sphere((0, -0.08, 0), (0.24, 0.2, 0.24), yarn, 48)
    _cam_front(7, 10, frame=2.0)
    studio((0, 0, 0), 1.5)
    return render(out)


def moth(out, size=128):
    reset(48, (size, size))
    # kanat dokusu: bej + kilim elmasları
    wt = os.path.join(TMP, 'wing.png')
    im = Image.new('RGBA', (256, 256), (232, 214, 178, 255)); d = ImageDraw.Draw(im)
    for cx, cy, s in [(128, 120, 34), (60, 150, 18), (196, 150, 18)]:
        d.polygon([(cx, cy - s), (cx + s, cy), (cx, cy + s), (cx - s, cy)], fill=(178, 58, 46, 255))
        d.polygon([(cx, cy - s / 2), (cx + s / 2, cy), (cx, cy + s / 2), (cx - s / 2, cy)], fill=(217, 162, 58, 255))
    d.ellipse([0, 0, 255, 255], outline=(122, 86, 56, 255), width=10)
    im.save(wt)
    wing = mat('wing', '#E8D6B2', 0.9, sheen=0.7)
    red = mat('red', '#B23A2E', 0.8, sheen=0.5); gld = mat('g', '#D9A23A', 0.6)
    body = mat('body', '#7A5638', 0.8, sheen=0.8)
    for sx in (-1, 1):
        for up, sc_, z in ((1, (0.62, 0.05, 0.46), 0.22), (0, (0.42, 0.05, 0.32), -0.3)):
            bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, location=(sx * (0.55 if up else 0.42), 0.02, z))
            w = bpy.context.object; w.scale = sc_; w.rotation_euler = (0, math.radians(-sx * (25 if up else -30)), 0)
            add(w, wing); smooth(w)
            cx = sx * (0.62 if up else 0.45); cz = z + (0.05 if up else -0.02); s0 = 0.17 if up else 0.11
            bpy.ops.mesh.primitive_cube_add(size=s0, location=(cx, -0.04, cz), rotation=(0, math.radians(45), 0))
            dd = bpy.context.object; dd.scale = (1, 0.15, 1); add(dd, red); bevel_mod(dd, 0.01, 2)
            bpy.ops.mesh.primitive_cube_add(size=s0 * 0.45, location=(cx, -0.06, cz), rotation=(0, math.radians(45), 0))
            d3 = bpy.context.object; d3.scale = (1, 0.15, 1); add(d3, gld)
    sphere((0, -0.05, -0.05), (0.18, 0.18, 0.55), body, 48)
    sphere((0, -0.08, 0.5), (0.2, 0.2, 0.18), body, 48)
    eye_w = mat('ew', '#FFFFFF', 0.3); eye_b = mat('eb', '#2B2420', 0.2, coat=1)
    for sx in (-1, 1):
        sphere((sx * 0.09, -0.24, 0.55), (0.065, 0.04, 0.065), eye_w, 24)
        sphere((sx * 0.09, -0.27, 0.54), (0.035, 0.02, 0.035), eye_b, 16)
        bpy.ops.curve.primitive_bezier_curve_add(location=(0, 0, 0))
        cu = bpy.context.object; cu.data.bevel_depth = 0.02
        sp = cu.data.splines[0].bezier_points
        sp[0].co = (sx * 0.06, -0.1, 0.62); sp[0].handle_right = (sx * 0.1, -0.15, 0.85); sp[0].handle_left = sp[0].co
        sp[1].co = (sx * 0.32, -0.12, 0.9); sp[1].handle_left = (sx * 0.2, -0.15, 0.95); sp[1].handle_right = sp[1].co
        cu.data.materials.append(body)
    _cam_front(7, 8, frame=2.3)
    studio((0, 0, 0), 1.5)
    return render(out)


if __name__ == '__main__':
    which = sys.argv[-1]
    {'coin': lambda: coin(os.path.join(TMP, 'coin.png')), 'ilmek': lambda: ilmek(os.path.join(TMP, 'ilmek.png')),
     'star': lambda: star(os.path.join(TMP, 'star.png')), 'map_node': lambda: map_node(os.path.join(TMP, 'map_node.png')),
     'knot': lambda: knot(os.path.join(TMP, 'knot.png')), 'moth': lambda: moth(os.path.join(TMP, 'moth.png'))}[which]()
