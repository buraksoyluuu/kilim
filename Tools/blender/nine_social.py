"""Nine — sosyal medya karakter görselleri (şeffaf): yüz yakın planı ve tam boy, ifadeler: gulen, sasiran, goz_kirpan.
Çalıştır: python3 Tools/blender/nine_social.py <çıktı_klasörü> [boyut] [örnek]
Oyundaki portre (nine.py) ile aynı model; yalnız yüz parçaları ifadeye göre değişir.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import nine as N9


def _clear_face():
    for o in list(bpy.data.objects):
        if o.name.startswith(('eyeL', 'eyeR', 'Torus', 'nose', 'cheek', 'mouth', 'brow', 'pupil', 'shine')):
            bpy.data.objects.remove(o, do_unlink=True)


def _half_torus(loc, r, m, keep_top=True, thick=0.022):
    bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=thick, location=loc, rotation=(math.radians(90), 0, 0),
                                     major_segments=48, minor_segments=12)
    t = bpy.context.object; t.data.materials.append(m); bpy.ops.object.shade_smooth()
    bpy.ops.mesh.primitive_cube_add(size=1, location=(loc[0], loc[1], loc[2] + (-0.5 if keep_top else 0.5)))
    cb = bpy.context.object
    b = t.modifiers.new('c', 'BOOLEAN'); b.object = cb; b.operation = 'DIFFERENCE'
    bpy.context.view_layer.objects.active = t; bpy.ops.object.modifier_apply(modifier='c')
    bpy.data.objects.remove(cb)
    return t


def face(expr):
    """Gözler/ağız: gulen (orijinal), sasiran (açık yuvarlak göz + 'o' ağız + kalkık kaş), goz_kirpan (sol açık, sağ kapalı)."""
    DARK = mat('dark2', '#3A2A22', 0.35)
    WHITE = mat('shine2', '#FFFFFF', 0.2, emit=0.6)
    SKIN = mat('skin2', '#F1C29B', 0.5, sss=0.15)
    PINK = mat('cheek2', '#E88A7E', 0.6)
    BROW = mat('brow2', '#E9E2D6', 0.7)

    def open_eye(x):
        sphere((x, -0.565, 1.615), (0.055, 0.03, 0.065), DARK)
        sphere((x + 0.018, -0.595, 1.64), (0.016, 0.01, 0.016), WHITE)

    if expr == 'gulen':
        _half_torus((-0.21, -0.555, 1.62), 0.075, DARK); _half_torus((0.21, -0.555, 1.62), 0.075, DARK)
        _half_torus((0, -0.56, 1.40), 0.12, DARK, keep_top=False)
    elif expr == 'sasiran':
        open_eye(-0.21); open_eye(0.21)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.055, minor_radius=0.022, location=(0, -0.575, 1.37),
                                         rotation=(math.radians(90), 0, 0), major_segments=40, minor_segments=12)
        o = bpy.context.object; o.data.materials.append(DARK); bpy.ops.object.shade_smooth(); o.scale = (1, 1, 1.25)
        sphere((0, -0.56, 1.37), (0.05, 0.02, 0.065), mat('mouthin', '#7A2E26', 0.6))
        for x in (-0.21, 0.21):
            _half_torus((x, -0.57, 1.78), 0.08, BROW, thick=0.018)
    elif expr == 'goz_kirpan':
        open_eye(-0.21)
        _half_torus((0.21, -0.555, 1.60), 0.075, DARK, keep_top=False)
        _half_torus((0, -0.56, 1.40), 0.14, DARK, keep_top=False)
    sphere((0, -0.6, 1.50), (0.07, 0.06, 0.06), SKIN)
    for x in (-0.33, 0.33): sphere((x, -0.47, 1.47), (0.11, 0.05, 0.075), PINK)


def build(expr):
    import bpy as _b
    N9.build_nine()
    # orijinal yüz parçalarını kaldır (gözler, ağız, burun, yanak) ve ifadeyi yeniden kur
    for o in list(_b.data.objects):
        n = o.name
        if n in ('eyeL', 'eyeR') or n.startswith(('nose', 'cheek', 'Torus')) and o.location.z < 1.45 and abs(o.location.x) < 0.05:
            _b.data.objects.remove(o, do_unlink=True)
    for o in list(_b.data.objects):
        if o.name.startswith(('nose', 'cheek')):
            _b.data.objects.remove(o, do_unlink=True)
    face(expr)


def shot(out, expr, kind, size, samples):
    reset(samples, (size, size) if kind == 'yuz' else (size, int(size * 1.4)), transparent=True)
    build(expr)
    if kind == 'yuz':
        camera((0.0, -14, 1.52), (0, 0, 1.52), lens=36 * 14 / 2.15)
        studio((0, 0, 1.4), 1.3)
    else:
        camera((2.2, -13, 1.6), (0, 0, 0.95), lens=36 * 14 / 3.6)
        studio((0, 0, 1.0), 1.4)
    render(out)
    if kind != 'yuz':   # yumuşak zemin gölgesi (gölge yakalayıcı gri bir alan bırakıyordu)
        from PIL import Image, ImageDraw, ImageFilter
        im = Image.open(out).convert('RGBA'); W, H = im.size
        a = im.getchannel('A'); bb = a.getbbox()
        sh = Image.new('L', (W, H), 0)
        cx, by = (bb[0] + bb[2]) / 2, bb[3]
        ImageDraw.Draw(sh).ellipse((cx - (bb[2] - bb[0]) * 0.55, by - H * 0.025, cx + (bb[2] - bb[0]) * 0.55, by + H * 0.025), fill=110)
        sh = sh.filter(ImageFilter.GaussianBlur(W * 0.02))
        base = Image.new('RGBA', (W, H), (20, 16, 30, 0)); base.putalpha(sh)
        base.alpha_composite(im); base.save(out)


if __name__ == '__main__':
    out = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else (sys.argv[1] if len(sys.argv) > 1 else '/tmp/nine_social')
    size = int(sys.argv[2]) if len(sys.argv) > 2 else 1536
    samples = int(sys.argv[3]) if len(sys.argv) > 3 else 64
    os.makedirs(out, exist_ok=True)
    for expr in ('gulen', 'sasiran', 'goz_kirpan'):
        for kind in (os.environ.get('KINDS', 'yuz tam_boy').split()):
            shot(os.path.join(out, f'G3_nine_{kind}_{expr}.png'), expr, kind, size, samples)
            print('ok', expr, kind)
