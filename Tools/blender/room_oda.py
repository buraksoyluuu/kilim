"""Pilot: Nine'nin Evi · Oturma odası — gerçek 3B (Cycles) oda. Eski SVG odayla aynı izometrik kamera ve koordinatlar
(N=10 ızgara, duvar 6, sol duvar x=0, sağ duvar y=0), böylece eşya katmanları oyundaki yerlerine oturur.
Çalıştır: python3 Tools/blender/room_oda.py [out_dir] [size] [samples] [mode]
mode: full (bitmiş oda, tüm eşyalar) | new | old | obj:<id>[:style]
"""
import bpy, bmesh, math, os, sys, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from mathutils import Vector

OUT = sys.argv[1] if len(sys.argv) > 1 else '/tmp/kb'
SIZE = int(sys.argv[2]) if len(sys.argv) > 2 else 1024
SAMPLES = int(sys.argv[3]) if len(sys.argv) > 3 else 64
MODE = sys.argv[4] if len(sys.argv) > 4 else 'full'
N, WALL, T = 10.0, 6.0, 0.35
KILIM_SRC = os.path.join(ART, 'kilims')
KILIM = os.path.join(TMP, 'kilimtex')
os.makedirs(OUT, exist_ok=True); os.makedirs(KILIM, exist_ok=True)


def _prep_kilims():
    """Kilim görselleri saçaklı ve kenarı saydam: dokuya çevirmek için desen alanına kırp (saçak/kenar boşluğu atılır)."""
    from PIL import Image
    for f in os.listdir(KILIM_SRC):
        if not f.endswith('.png'): continue
        im = Image.open(os.path.join(KILIM_SRC, f)).convert('RGBA')
        bb = im.split()[3].point(lambda a: 255 if a > 250 else 0).getbbox()
        if not bb: continue
        x0, y0, x1, y1 = bb
        dy = int((y1 - y0) * 0.07)   # üst/alt saçak
        im = im.crop((x0 + 2, y0 + dy, x1 - 2, y1 - dy))
        bg = Image.new('RGB', im.size, (180, 60, 46)); bg.paste(im, mask=im.split()[3])
        bg.save(os.path.join(KILIM, f))


_prep_kilims()
rnd = random.Random(7)


# ------------------------------------------------------------------ malzemeler
def nodes_mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    return m, m.node_tree.nodes, m.node_tree.links, m.node_tree.nodes['Principled BSDF']


def plaster(name, col, old=False):
    m, N_, L, b = nodes_mat(name)
    tc = N_.new('ShaderNodeTexCoord')
    nz = N_.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 3.5; nz.inputs['Detail'].default_value = 8
    L.new(tc.outputs['Object'], nz.inputs['Vector'])
    ramp = N_.new('ShaderNodeValToRGB')
    c0 = lin(col); c1 = tuple(min(1, x * (0.82 if not old else 0.7)) for x in c0[:3]) + (1,)
    ramp.color_ramp.elements[0].color = c1; ramp.color_ramp.elements[1].color = c0
    ramp.color_ramp.elements[0].position = 0.35; ramp.color_ramp.elements[1].position = 0.7
    L.new(nz.outputs['Fac'], ramp.inputs['Fac']); L.new(ramp.outputs['Color'], b.inputs['Base Color'])
    nz2 = N_.new('ShaderNodeTexNoise'); nz2.inputs['Scale'].default_value = 40; nz2.inputs['Detail'].default_value = 6
    L.new(tc.outputs['Object'], nz2.inputs['Vector'])
    bm = N_.new('ShaderNodeBump'); bm.inputs['Strength'].default_value = 0.25 if not old else 0.45; bm.inputs['Distance'].default_value = 0.02
    L.new(nz2.outputs['Fac'], bm.inputs['Height']); L.new(bm.outputs['Normal'], b.inputs['Normal'])
    b.inputs['Roughness'].default_value = 0.9
    return m


def wood(name, col, old=False, grain=1.0):
    m, N_, L, b = nodes_mat(name)
    tc = N_.new('ShaderNodeTexCoord')
    mp = N_.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1.0, 7.0 * grain, 1.0)
    L.new(tc.outputs['Object'], mp.inputs['Vector'])
    wv = N_.new('ShaderNodeTexWave'); wv.inputs['Scale'].default_value = 1.4; wv.inputs['Distortion'].default_value = 12; wv.inputs['Detail'].default_value = 4
    L.new(mp.outputs['Vector'], wv.inputs['Vector'])
    ramp = N_.new('ShaderNodeValToRGB')
    c0 = lin(col)
    ramp.color_ramp.elements[0].color = tuple(x * 0.78 for x in c0[:3]) + (1,)
    ramp.color_ramp.elements[1].color = tuple(min(1, x * 1.12) for x in c0[:3]) + (1,)
    L.new(wv.outputs['Fac'], ramp.inputs['Fac'])
    if old:
        mixn = N_.new('ShaderNodeMix'); mixn.data_type = 'RGBA'; mixn.inputs['Factor'].default_value = 0.45
        L.new(ramp.outputs['Color'], mixn.inputs['A']); mixn.inputs['B'].default_value = lin('#8E8578')
        L.new(mixn.outputs['Result'], b.inputs['Base Color'])
    else:
        L.new(ramp.outputs['Color'], b.inputs['Base Color'])
    bm = N_.new('ShaderNodeBump'); bm.inputs['Strength'].default_value = 0.15; bm.inputs['Distance'].default_value = 0.01
    L.new(wv.outputs['Fac'], bm.inputs['Height']); L.new(bm.outputs['Normal'], b.inputs['Normal'])
    b.inputs['Roughness'].default_value = 0.55 if not old else 0.85
    if not old: b.inputs['Coat Weight'].default_value = 0.15
    return m


def fabric(name, img=None, col=None, rep=(1, 1), sheen=0.8, rot=0.0):
    """Yün kumaş: görsel (kilim deseni) ya da düz renk + ince dokuma kabartması."""
    m, N_, L, b = nodes_mat(name)
    tc = N_.new('ShaderNodeTexCoord')
    if img:
        mp = N_.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (rep[0], rep[1], 1); mp.inputs['Rotation'].default_value = (0, 0, rot)
        L.new(tc.outputs['UV'], mp.inputs['Vector'])
        t = N_.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(img, check_existing=True); t.extension = 'REPEAT'
        L.new(mp.outputs['Vector'], t.inputs['Vector']); L.new(t.outputs['Color'], b.inputs['Base Color'])
    else:
        b.inputs['Base Color'].default_value = lin(col)
    ck = N_.new('ShaderNodeTexChecker'); ck.inputs['Scale'].default_value = 400
    L.new(tc.outputs['UV'], ck.inputs['Vector'])
    bm = N_.new('ShaderNodeBump'); bm.inputs['Strength'].default_value = 0.35; bm.inputs['Distance'].default_value = 0.004
    L.new(ck.outputs['Fac'], bm.inputs['Height']); L.new(bm.outputs['Normal'], b.inputs['Normal'])
    b.inputs['Roughness'].default_value = 0.92
    b.inputs['Sheen Weight'].default_value = sheen
    b.inputs['Sheen Tint'].default_value = (1, 0.95, 0.9, 1) if hasattr(b.inputs['Sheen Tint'], 'default_value') and len(b.inputs['Sheen Tint'].default_value) == 4 else b.inputs['Sheen Tint'].default_value
    return m


def ceramic(name, col):
    return mat(name, col, rough=0.18, coat=0.6)


# ------------------------------------------------------------------ geometri
def box(name, x, y, z, w, d, h, m, bevel=0.03, seg=3):
    """(x,y,z) en küçük köşe; w→x, d→y, h→z."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x + w / 2, y + d / 2, z + h / 2))
    o = bpy.context.object; o.name = name; o.scale = (w, d, h)
    bpy.ops.object.transform_apply(scale=True)
    add(o, m)
    if bevel:
        bv = o.modifiers.new('bv', 'BEVEL'); bv.width = bevel; bv.segments = seg; bv.limit_method = 'ANGLE'
    return o


def soft_box(name, x, y, z, w, d, h, m, round_=0.12, puff=0.0):
    """Yumuşak minder/yastık: yuvarlak kenar + düzgün gölgeleme; puff>0 ise ortası hafif şişkin."""
    r = min(round_, w * 0.45, d * 0.45, h * 0.45)
    o = box(name, x, y, z, w, d, h, m, bevel=r, seg=8)
    for p in o.data.polygons: p.use_smooth = True
    o.modifiers.new('wn', 'WEIGHTED_NORMAL')
    if puff:
        sub = o.modifiers.new('sub', 'SUBSURF'); sub.levels = 1; sub.render_levels = 2
        o.modifiers.move(len(o.modifiers) - 1, 0)
        c = o.modifiers.new('cast', 'CAST'); c.factor = puff; c.cast_type = 'SPHERE'
    return o


def plane(name, x, y, z, w, d, m, rot=(0, 0, 0), uv_rep=None):
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0))
    o = bpy.context.object; o.name = name; o.scale = (w, d, 1)
    bpy.ops.object.transform_apply(scale=True)
    o.rotation_euler = rot
    o.location = (x, y, z)
    add(o, m)
    return o


# ------------------------------------------------------------------ sahne
class Room:
    def __init__(self, old):
        self.old = old
        self.fixed, self.objs = [], {}

    def mark(self, o, group=None):
        (self.objs.setdefault(group, []) if group else self.fixed).append(o)
        return o

    def build_shell(self):
        o = self.old
        wallL = plaster('wallL', '#F1DFC0' if not o else '#C9C0B0', o)
        wallR = plaster('wallR', '#E8D2AC' if not o else '#BDB3A2', o)
        trim = wood('trim', '#8E5C34', o)
        # zemin: tek tek tahtalar (x boyunca)
        for i in range(17):
            yy = i * 0.6
            col = rnd.choice(['#B8804C', '#AE7644', '#C08A55', '#A86F3F'])
            self.mark(box(f'plank{i}', 0.0, yy + 0.015, -0.12, N, 0.57, 0.12, wood(f'pl{i}', col, o, grain=rnd.uniform(0.8, 1.3)), bevel=0.02))
        # duvarlar (kalınlıklı) + pencere boşluğu
        L = self.mark(box('wallL', -T, -T, 0, T, N + T, WALL, wallL, bevel=0))
        cut = box('cut', -T - 0.2, 2.6, 2.4, T + 0.4, 2.8, 2.6, None, bevel=0)
        boolean(L, cut)
        self.mark(box('wallR', 0, -T, 0, N, T, WALL, wallR, bevel=0))
        self.mark(box('corner', -T, -T, 0, T, T, WALL, wallR, bevel=0))
        # süpürgelik
        self.mark(box('baseL', 0, 0, 0, 0.06, N, 0.35, trim, bevel=0.01))
        self.mark(box('baseR', 0, 0, 0, N, 0.06, 0.35, trim, bevel=0.01))
        # duvar üstü kenar
        cap = wood('cap', '#7A4E2C', o)
        self.mark(box('capL', -T - 0.05, 0.06, WALL, T + 0.1, N - 0.01, 0.12, cap, bevel=0.02))
        self.mark(box('capC', -T - 0.05, -T - 0.05, WALL, T + 0.1, T + 0.1, 0.12, cap, bevel=0.02))
        self.mark(box('capR', 0.06, -T - 0.05, WALL, N - 0.01, T + 0.1, 0.12, cap, bevel=0.02))
        # kirişler (sağ duvar üstü)
        for i in range(1, 5):
            self.mark(box(f'beam{i}', i * 2 - 0.12, 0, WALL - 0.22, 0.24, 0.5, 0.22, trim, bevel=0.02))
        # pencere çerçevesi + cam + dışarısı
        fr = wood('frame', '#6E4A2C', o)
        self.mark(box('frT', -T, 2.6, 4.85, T + 0.08, 2.8, 0.15, fr)); self.mark(box('frB', -T, 2.6, 2.4, T + 0.12, 2.8, 0.15, fr))
        self.mark(box('frL', -T, 2.6, 2.4, T + 0.08, 0.15, 2.6, fr)); self.mark(box('frR', -T, 5.25, 2.4, T + 0.08, 0.15, 2.6, fr))
        self.mark(box('frM', -T * 0.6, 3.95, 2.5, 0.06, 0.06, 2.4, fr)); self.mark(box('frH', -T * 0.6, 2.7, 3.7, 0.06, 2.6, 0.06, fr))
        glass = bpy.data.materials.new('glass'); glass.use_nodes = True
        gb = glass.node_tree.nodes['Principled BSDF']; gb.inputs['Transmission Weight'].default_value = 1.0; gb.inputs['Roughness'].default_value = 0.05
        gb.inputs['Base Color'].default_value = (0.9, 0.95, 1, 1) if not o else (0.6, 0.6, 0.58, 1)
        self.mark(plane('glass', -T * 0.6, 3.95, 3.65, 2.5, 2.3, glass, rot=(0, math.radians(90), 0)))
        sky = bpy.data.materials.new('sky'); sky.use_nodes = True
        sn = sky.node_tree.nodes; sl = sky.node_tree.links
        em = sn.new('ShaderNodeEmission'); em.inputs['Strength'].default_value = 2.2 if not o else 0.9
        grad_tc = sn.new('ShaderNodeTexCoord'); sep = sn.new('ShaderNodeSeparateXYZ'); rr = sn.new('ShaderNodeValToRGB')
        rr.color_ramp.elements[0].color = lin('#9DBF5E') if not o else lin('#8F957D'); rr.color_ramp.elements[0].position = 0.42
        rr.color_ramp.elements[1].color = lin('#BFE0F2') if not o else lin('#A6ADB0'); rr.color_ramp.elements[1].position = 0.46
        sl.new(grad_tc.outputs['Generated'], sep.inputs[0]); sl.new(sep.outputs['Y'], rr.inputs['Fac']); sl.new(rr.outputs['Color'], em.inputs['Color'])
        sl.new(em.outputs['Emission'], sn['Material Output'].inputs['Surface']); sn.remove(sn['Principled BSDF'])
        out = self.mark(plane('outside', -0.9, 3.95, 3.65, 3.0, 3.4, sky, rot=(0, math.radians(90), 0)))
        out.visible_shadow = False   # güneş pencereden içeri düşsün
        if o:   # tahta çakılmış pencere
            pl = wood('board', '#7A6650', True)
            for k in range(3):
                b = self.mark(box(f'board{k}', 0.02, 2.4, 2.9 + k * 0.7, 0.08, 3.2, 0.24, pl))
                b.rotation_euler = (math.radians(rnd.uniform(-6, 6)), 0, 0)
        # sabit sedir (görev yastık koyar)
        sw = wood('sedirW', '#8A5530', o)
        self.mark(box('sedirBase', 1.8, 0.2, 0, 6.6, 1.2, 0.7, sw, bevel=0.04))
        self.mark(soft_box('mattress', 1.82, 0.22, 0.7, 6.56, 1.16, 0.5,
                           fabric('mat', os.path.join(KILIM, 'goz_1.png'), rep=(6, 1)) if not o else fabric('mat', col='#B4AC9E', sheen=0.5), round_=0.15))
        if o:   # üstü çarşafla örtülü
            sheet = fabric('sheet', col='#C8C2B6', sheen=0.2)
            s = self.mark(soft_box('sheet', 1.7, 0.15, 0.62, 6.8, 1.35, 0.7, sheet, round_=0.25))
        # duvar tabakları (sol duvar)
        for i in range(3):
            y = 6.6 + i * 0.9
            pm = ceramic(f'plate{i}', '#E8DCC6' if not o else '#BDB5A8')
            p = self.mark(cyl((0.04, y, 4.6), 0.34, 0.05, pm, rot=(0, math.radians(90), 0)))
            if not o:
                self.mark(cyl((0.07, y, 4.6), 0.22, 0.02, ceramic(f'pc{i}', ['#2F6FA8', '#B23A2E', '#6B7A2E'][i]), rot=(0, math.radians(90), 0)))
        # köşe minder
        self.mark(soft_box('cornerA', 8.6, 8.4, 0, 1.2, 1.2, 0.35, fabric('cA', col='#7A1F2B' if not o else '#8A8278'), round_=0.1))
        self.mark(soft_box('cornerB', 8.7, 8.5, 0.35, 1.0, 1.0, 0.25, fabric('cB', col='#D9A23A' if not o else '#9A9286'), round_=0.1))
        # testi + saksı (sağ ön köşe)
        clay = mat('clay', '#B8693A' if not o else '#8E7A6A', rough=0.7)
        self.mark(cyl((9.2, 1.0, 0.45), 0.32, 0.9, clay, verts=48))
        self.mark(sphere((9.2, 1.0, 0.75), (0.36, 0.36, 0.3), clay, seg=32))
        self.mark(cyl((9.2, 1.0, 1.05), 0.13, 0.3, clay, verts=32))
        if not o:
            self.mark(cyl((9.3, 2.4, 0.25), 0.34, 0.5, mat('pot', '#C4693A', rough=0.6), verts=48))
            leaf = mat('leaf', '#4F7E2E', rough=0.5, sss=0.2)
            for k in range(9):
                a = k / 9 * math.tau
                self.mark(sphere((9.3 + 0.25 * math.cos(a), 2.4 + 0.25 * math.sin(a), 0.75 + 0.15 * (k % 3)), (0.22, 0.22, 0.18), leaf, seg=24))
            # kilim halı + çizgili yolluk + üst kilim bordür
            rug = self.mark(box('rug', 3.2, 3.6, 0.0, 3.6, 2.8, 0.04, fabric('rug', os.path.join(KILIM, 'elibelinde_0.png'), rep=(1, 1)), bevel=0.01))
            self.uv_top(rug)
            run = self.mark(box('runner', 0.6, 7.6, 0.0, 1.4, 2.2, 0.03, fabric('run', os.path.join(KILIM, 'goz_0.png'), rep=(1, 2)), bevel=0.01))
            self.uv_top(run)
            band = fabric('band', os.path.join(KILIM, 'elibelinde_1.png'), rep=(12, 1))
            bl = self.mark(plane('bandL', 0.01, N / 2, WALL - 0.45, 0.55, N, band, rot=(0, math.radians(90), 0)))
            br = self.mark(plane('bandR', N / 2, 0.01, WALL - 0.45, N, 0.55, band, rot=(math.radians(90), 0, 0)))
        else:
            # toz, örümcek ağı yerine kırık sıva lekeleri ve dağınık taşlar
            dust = mat('dust', '#8E8578', rough=1.0)
            for k in range(7):
                self.mark(box(f'rubble{k}', rnd.uniform(2, 8), rnd.uniform(2, 8), 0, rnd.uniform(0.1, 0.3), rnd.uniform(0.1, 0.3), 0.08, dust, bevel=0.02))
            self.mark(box('crate', 4.4, 7.6, 0, 0.9, 0.7, 0.4, wood('crate', '#8A7A66', True)))

    @staticmethod
    def uv_top(o):
        # kutunun üst yüzü tüm görseli kaplasın (basit üstten izdüşüm)
        me = o.data
        if not me.uv_layers: me.uv_layers.new()
        uv = me.uv_layers.active.data
        xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
        x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
        for poly in me.polygons:
            for li in poly.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                uv[li].uv = ((v.x - x0) / (x1 - x0), (v.y - y0) / (y1 - y0))

    # ---------------------------------------------------------- görev eşyaları
    def window_frame(self, s=0):
        g = 'r1-oda-1'
        blue, white = ceramic('tileB', '#2F6FA8'), ceramic('tileW', '#F4EEE2')
        for k in range(9):
            t = 2.45 + k * 0.36
            m = [blue, white, blue][k % 3]
            self.mark(box(f'tT{k}', 0.0, t, 5.0, 0.06, 0.34, 0.3, m, bevel=0.015), g)
            self.mark(box(f'tB{k}', 0.0, t, 2.1, 0.06, 0.34, 0.3, m, bevel=0.015), g)
        for k in range(8):
            z = 2.4 + k * 0.34
            m = [blue, white][k % 2]
            self.mark(box(f'tl{k}', 0.0, 2.27, z, 0.06, 0.18, 0.32, m, bevel=0.015), g)
            self.mark(box(f'tr{k}', 0.0, 5.42, z, 0.06, 0.18, 0.32, m, bevel=0.015), g)
        self.mark(box('sill', 0.0, 2.3, 2.12, 0.55, 3.3, 0.14, mat('sill', '#E8DCC6', rough=0.4), bevel=0.03), g)

    def curtain(self, s=0):
        g = 'r1-oda-2'
        stripes = [('goz_0.png'), ('akrep_1.png'), ('elibelinde_2.png')][s]
        cm = fabric(f'cur{s}', os.path.join(KILIM, stripes), rep=(2, 3), sheen=0.6)
        for side, y0 in ((0, 2.3), (1, 4.6)):
            bpy.ops.mesh.primitive_grid_add(x_subdivisions=24, y_subdivisions=8, size=1)
            o = bpy.context.object; o.name = f'curtain{side}'
            for v in o.data.vertices:
                u = v.co.x + 0.5
                v.co.x = math.sin(u * math.pi * 5) * 0.06   # kıvrım (duvardan dışarı)
                v.co.y = y0 + u * 1.1
                v.co.z = 2.2 + (v.co.y * 0 + (v.co.z if False else 0))
            # yükseklik: grid'in y ekseni → z
            bpy.ops.object.mode_set(mode='OBJECT')
            me = o.data
            for v in me.vertices: pass
            o.location = (0.16, 0, 0)
            o.scale = (1, 1, 1)
            add(o, cm); smooth(o)
            # grid'in orijinal y'si kayboldu; z'yi indekslerden kur
            cols, rows = 25, 9
            for i, v in enumerate(me.vertices):
                r = i // cols
                v.co.z = 2.15 + (r / (rows - 1)) * 3.1
            self.mark(o, g)
        rod = mat('rod', '#6B4426', rough=0.4)
        self.mark(cyl((0.12, 4.0, 5.32), 0.05, 4.0, rod, rot=(math.radians(90), 0, 0), verts=24), g)
        gold = mat('knob', '#D9A23A', rough=0.25, metal=0.9)
        self.mark(sphere((0.12, 2.0, 5.32), (0.09, 0.09, 0.09), gold, 24), g)
        self.mark(sphere((0.12, 6.0, 5.32), (0.09, 0.09, 0.09), gold, 24), g)

    def cushions(self, s=0):
        g = 'r1-oda-3'
        for i, k in enumerate(['elibelinde_0.png', 'goz_0.png', 'akrep_0.png', 'bukagi_0.png']):
            x = 2.2 + i * 1.5
            c = soft_box(f'cushion{i}', x, 0.3, 1.18, 1.15, 0.42, 0.95, fabric(f'cu{i}', os.path.join(KILIM, k), rep=(1, 1)), round_=0.14)
            c.rotation_euler = (math.radians(-14), 0, math.radians(rnd.uniform(-4, 4)))
            self.uv_front(c)
            self.mark(c, g)

    @staticmethod
    def uv_front(o):
        me = o.data
        if not me.uv_layers: me.uv_layers.new()
        uv = me.uv_layers.active.data
        xs = [v.co.x for v in me.vertices]; zs = [v.co.z for v in me.vertices]
        x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)
        for poly in me.polygons:
            for li in poly.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                uv[li].uv = ((v.x - x0) / (x1 - x0), (v.z - z0) / (z1 - z0))

    def chest(self, s=0):
        g = 'r1-oda-4'
        x, y = 6.6, 6.4
        cw = wood('chest', '#8A5530', grain=1.4)
        self.mark(box('chestBody', x, y, 0, 2.0, 1.3, 1.1, cw, bevel=0.05), g)
        lid = box('chestLid', x - 0.05, y - 0.05, 1.1, 2.1, 1.4, 0.32, wood('lid', '#6E4220', grain=1.4), bevel=0.08)
        self.mark(lid, g)
        brass = mat('brass', '#D9A23A', rough=0.3, metal=0.9)
        for t in (0.3, 1.55):
            self.mark(box(f'strap{t}', x + t, y + 1.28, 0.05, 0.14, 0.06, 1.35, brass, bevel=0.01), g)
            self.mark(box(f'strapT{t}', x + t, y - 0.06, 1.42, 0.14, 1.5, 0.04, brass, bevel=0.01), g)
        self.mark(sphere((x + 1.0, y + 1.33, 0.8), (0.12, 0.05, 0.14), brass, 24), g)
        # ön yüzde dokuma kilim pano
        pan = box('chestPanel', x + 0.55, y + 1.29, 0.25, 0.9, 0.03, 0.6, fabric('chp', os.path.join(KILIM, 'bukagi_1.png')), bevel=0.005)
        self.uv_front(pan)
        self.mark(pan, g)


# ------------------------------------------------------------------ ışık + kamera
def lighting(old):
    sc = bpy.context.scene
    w = sc.world.node_tree.nodes['Background']
    w.inputs[0].default_value = (1, 0.95, 0.88, 1) if not old else (0.86, 0.87, 0.88, 1)
    w.inputs[1].default_value = 0.55 if not old else 0.5
    # pencereden içeri güneş (sıcak), tavandan yumuşak ışık, önden dolgu
    sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 5.5 if not old else 0.9; sun.angle = math.radians(6)
    sun.color = (1, 0.88, 0.7) if not old else (0.9, 0.93, 1)
    so = bpy.data.objects.new('sun', sun); sc.collection.objects.link(so)
    so.rotation_euler = Vector((1.0, 0.35, -0.75)).to_track_quat('-Z', 'Y').to_euler()
    light('ceil', (5, 5, 9), 900 if not old else 500, 8, (1, 0.94, 0.85) if not old else (0.92, 0.94, 1), (5, 5, 0))
    light('front', (16, 16, 8), 1400 if not old else 900, 10, (1, 0.97, 0.92), (4, 4, 2))


def iso_camera():
    sc = bpy.context.scene
    cam = bpy.data.cameras.new('cam'); cam.type = 'ORTHO'
    cam.ortho_scale = 1024 / (56.0 * 0.8660254 / 0.70710678)
    cam.shift_y = -108 / 1024
    o = bpy.data.objects.new('cam', cam); sc.collection.objects.link(o)
    o.location = (30, 30, 30)
    o.rotation_euler = (Vector((0, 0, 0)) - o.location).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = o
    cam.clip_end = 200


def main():
    old = MODE == 'old'
    reset(samples=SAMPLES, size=(SIZE, SIZE), transparent=True)
    sc = bpy.context.scene
    try:
        sc.view_settings.view_transform = 'AgX'
        sc.view_settings.look = 'AgX - Punchy'
    except Exception:
        try: sc.view_settings.look = 'Medium High Contrast'
        except Exception: pass
    sc.cycles.max_bounces = 6
    r = Room(old)
    r.build_shell()
    if not old and MODE in ('full',):
        r.window_frame(); r.curtain(0); r.cushions(); r.chest()
    lighting(old)
    iso_camera()
    path = os.path.join(OUT, f'oda_{MODE.replace(":", "_")}.png')
    render(path)
    # Kamera ekranda (y - x) verir; eski SVG odalar (x - y). Yatay çevirince birebir aynı yerleşim.
    from PIL import Image
    Image.open(path).transpose(Image.FLIP_LEFT_RIGHT).save(path)


if __name__ == '__main__':
    main()
