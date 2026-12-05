"""Tanıtım kareleri (art/intro_1..4, 1024×512): 3D Nine + gerçek render tezgâh sahneleri, sıcak arka plan."""
import bpy, math, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from weave import weave_height
from PIL import Image, ImageDraw, ImageFilter
import nine as N9

ROOMS = os.path.join(ROOT, 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'rooms')
W, H = 1024, 512


def bg(top='#F7E9D2', bottom='#E9C9A2', vignette=True):
    t = tuple(int(top[i:i + 2], 16) for i in (1, 3, 5)); b = tuple(int(bottom[i:i + 2], 16) for i in (1, 3, 5))
    im = Image.new('RGB', (W, H))
    d = ImageDraw.Draw(im)
    for y in range(H):
        k = y / H; d.line([(0, y), (W, y)], fill=tuple(int(t[i] + (b[i] - t[i]) * k) for i in range(3)))
    im = im.convert('RGBA')
    pat = Image.open(os.path.join(ART, 'pattern_bg.png')).convert('RGBA').resize((256, 256))
    tile = Image.new('RGBA', (W, H))
    for x in range(0, W, 256):
        for y in range(0, H, 256): tile.paste(pat, (x, y))
    tile.putalpha(tile.getchannel('A').point(lambda a: int(a * 0.07)))
    im.alpha_composite(tile)
    if vignette:
        v = Image.new('L', (W, H), 0); ImageDraw.Draw(v).ellipse([-200, -160, W + 200, H + 160], fill=255)
        v = v.filter(ImageFilter.GaussianBlur(90))
        dark = Image.new('RGBA', (W, H), (90, 50, 30, 90)); dark.putalpha(v.point(lambda a: int((255 - a) * 0.45)))
        im.alpha_composite(dark)
    return im


def room(key, restored):
    base = Image.open(os.path.join(ROOMS, key, 'base_new.jpg' if restored else 'base_old.jpg')).convert('RGBA')
    if restored:
        Wb, Hb = base.size
        meta = json.load(open(os.path.join(ROOMS, key, 'meta.json')))['objects']
        for name, m in sorted(meta.items(), key=lambda kv: -kv[1]['depth']):
            p = os.path.join(ROOMS, key, name + ('.png' if m['styles'] == 1 else '_0.png'))
            o = Image.open(p).convert('RGBA')
            bw, bh = int(m['w'] * Wb), int(m['h'] * Hb)
            s = min(bw / o.width, bh / o.height); o = o.resize((max(1, int(o.width * s)), max(1, int(o.height * s))), Image.LANCZOS)
            base.alpha_composite(o, (int(m['x'] * Wb) + (bw - o.width) // 2, int((1 - m['y'] - m['h']) * Hb) + (bh - o.height)))
    # krem zemini şeffaflaştır (oda sahnesi arka plana otursun)
    px = base.load(); c0 = px[4, 4]
    mask = Image.new('L', base.size, 255); mp = mask.load()
    for y in range(base.height):
        for x in range(base.width):
            r, g, b, a = px[x, y]
            if abs(r - c0[0]) + abs(g - c0[1]) + abs(b - c0[2]) < 18: mp[x, y] = 0
    mask = mask.filter(ImageFilter.GaussianBlur(1.2))
    base.putalpha(mask)
    return base


def nine_bust(out, size=640, mood='happy'):
    reset(64, (size, size))
    N9.build_nine()
    camera((0.6, -12, 1.2), (0, 0, 1.05), lens=36 * 12 / 3.0)
    studio((0, 0, 1.2), 1.3)
    return render(out)


def loom_scene(out, fill=0.55, stars=False, piece=True, samples=64):
    """Ahşap tezgâh + kısmen dokunmuş kilim (dolu hücreler renkli, boşlar çözgü ipi) + düşen parça."""
    reset(samples, (W, H))
    # desen: 8x8 elmas
    n = 8; cols = ['K', 'L', 'S', 'CR']
    def code(r, c):
        d = abs(r - 3.5) + abs(c - 3.5)
        return 'CR' if d < 1.2 else 'S' if d < 2.4 else 'L' if d < 3.6 else 'K'
    order = sorted([(r, c) for r in range(n) for c in range(n)], key=lambda rc: (-rc[0], rc[1]))
    filled = set(order[:int(len(order) * fill)])
    cs = 64
    tex = Image.new('RGBA', (n * cs, n * cs), (0, 0, 0, 0)); d = ImageDraw.Draw(tex)
    for r in range(n):
        for c in range(n):
            x0, y0 = c * cs, r * cs
            if (r, c) in filled:
                col = PAL[code(r, c)]
                d.rectangle([x0, y0, x0 + cs - 1, y0 + cs - 1], fill=col)
            else:
                d.rectangle([x0, y0, x0 + cs - 1, y0 + cs - 1], fill='#EADFCB')
                for k in range(4): d.line([(x0 + 8 + k * 16, y0), (x0 + 8 + k * 16, y0 + cs)], fill='#B39B78', width=4)
    tp = os.path.join(TMP, f'loom_{fill:.2f}.png'); tex.save(tp)
    wh = weave_height()
    bpy.ops.mesh.primitive_plane_add(size=2.4, location=(0, 0, 0), rotation=(math.radians(90), 0, 0))
    cloth = bpy.context.object
    m = image_mat('cloth', tp, bump_path=wh, bump_scale=6, bump_strength=0.5, alpha=False, closest=True, rough=0.88, sheen=0.35)
    cloth.data.materials.append(m)
    if stars:
        gl = mat('glow', '#FFD36B', 0.3, emit=3.0)
        for r in range(n):
            for c in range(n):
                x = -1.2 + (c + 0.5) * 0.3; z = 1.2 - (r + 0.5) * 0.3
        for (x, z, sx, sz) in ((0, 1.21, 2.46, 0.04), (0, -1.21, 2.46, 0.04), (-1.21, 0, 0.04, 2.46), (1.21, 0, 0.04, 2.46)):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(x, -0.03, z)); o = bpy.context.object; o.scale = (sx, 0.03, sz); add(o, gl)
    wood = mat('wood', '#8A5A35', 0.55)
    for x in (-1.35, 1.35): bpy.ops.mesh.primitive_cube_add(size=1, location=(x, 0.02, -0.2)); o = bpy.context.object; o.scale = (0.14, 0.14, 3.2); add(o, wood); bevel_mod(o, 0.03)
    for z in (1.38, -1.38): bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.02, z)); o = bpy.context.object; o.scale = (3.1, 0.18, 0.16); add(o, wood); bevel_mod(o, 0.04)
    for x in (-1.35, 1.35): bpy.ops.mesh.primitive_cube_add(size=1, location=(x, 0.5, -1.7)); o = bpy.context.object; o.scale = (0.12, 1.0, 0.12); add(o, wood); bevel_mod(o, 0.03)
    if piece:
        pm = mat('piece', '#B23A2E', 0.7, sheen=0.5)
        for dx, dz in ((0, 0), (0.3, 0), (0.3, 0.3)):
            bpy.ops.mesh.primitive_cube_add(size=0.28, location=(1.85 + dx, -0.45, 0.55 + dz)); o = bpy.context.object; add(o, pm); bevel_mod(o, 0.05)
            o.rotation_euler = (0, math.radians(-12), 0)
    if stars:
        gold = mat('gold', '#FFD15C', 0.3, metal=0.85, emit=0.35)
        for i, (x, z, s) in enumerate(((-0.7, 1.85, 0.32), (0, 2.0, 0.42), (0.7, 1.85, 0.32))):
            pts = [((1.0 if k % 2 == 0 else 0.45) * math.cos(math.pi / 2 + k * math.pi / 5), (1.0 if k % 2 == 0 else 0.45) * math.sin(math.pi / 2 + k * math.pi / 5)) for k in range(10)]
            verts = [(x + px * s, -0.4, z + pz * s) for px, pz in pts] + [(x, -0.4 - 0.12 * s * 3, z), (x, -0.4 + 0.05, z)]
            faces = [(k, (k + 1) % 10, 10) for k in range(10)] + [((k + 1) % 10, k, 11) for k in range(10)]
            me = bpy.data.meshes.new('st'); me.from_pydata(verts, [], faces); me.update()
            o = bpy.data.objects.new('st', me); bpy.context.scene.collection.objects.link(o); add(o, gold)
    camera((0.25, -10, 0.5), (0.25, 0, 0.2), lens=36 * 10 / 7.6)
    studio((0, 0, 0), 1.8)
    return render(out)


def compose(fg_items, out, bgimg=None):
    im = bgimg or bg()
    for path, (x, y, h) in fg_items:
        f = Image.open(path).convert('RGBA')
        bb = f.getbbox(); f = f.crop(bb)
        s = h / f.height; f = f.resize((int(f.width * s), int(f.height * s)), Image.LANCZOS)
        sh = Image.new('RGBA', f.size, (60, 30, 15, 0)); sh.putalpha(f.getchannel('A').point(lambda a: int(a * 0.35)))
        sh = sh.filter(ImageFilter.GaussianBlur(10))
        im.alpha_composite(sh, (int(x - f.width / 2) + 8, int(y - f.height) + 10))
        im.alpha_composite(f, (int(x - f.width / 2), int(y - f.height)))
    im.convert('RGB').save(out, quality=95)
    return out


def run_all():
    nb = os.path.join(TMP, 'nine_bust.png')
    if not os.path.exists(nb): nine_bust(nb)
    r_old = os.path.join(TMP, 'room_oda_old.png'); room('oda', False).save(r_old)
    r_new = os.path.join(TMP, 'room_avlu_new.png'); room('avlu', True).save(r_new)
    compose([(r_old, (400, 540, 560)), (nb, (830, 512, 380))], os.path.join(TMP, 'intro_1.png'),
            bg('#E9DFD0', '#CDBBA4'))
    loom_scene(os.path.join(TMP, 'loom_a.png'), fill=0.55, stars=False, piece=True)
    compose([(os.path.join(TMP, 'loom_a.png'), (512, 500, 470))], os.path.join(TMP, 'intro_2.png'))
    loom_scene(os.path.join(TMP, 'loom_b.png'), fill=1.0, stars=True, piece=False)
    compose([(os.path.join(TMP, 'loom_b.png'), (512, 500, 470))], os.path.join(TMP, 'intro_3.png'), bg('#FBEFD8', '#EFCB92'))
    compose([(r_new, (420, 540, 580)), (nb, (840, 512, 380))], os.path.join(TMP, 'intro_4.png'), bg('#DCEBD9', '#F3DDB4'))


if __name__ == '__main__':
    run_all()
