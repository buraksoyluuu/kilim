"""Kilim · tüm odaları Blender (Cycles) ile gerçek 3B ışık/malzemeyle üretir.

Oda tanımları Tools/gen_rooms3d.py'deki ile aynıdır (yerleşim, görevler, stiller, derinlik); yalnızca çizim arka ucu değişir:
  - kutu / silindir / elips / zemin-duvar yüzeyleri / ağaç / çalı / peri bacası → gerçek 3B geometri + PBR malzeme
  - desenler (kilim, tahta, taş, çini, sıva…) → döşenen doku
  - ışıma, alev, su, yazı gibi düz SVG efektleri → 3B render'ın altına/üstüne aynı sırayla bindirilir
  - sıcak ışımalar 3B sahnede gerçek nokta ışığı olur
Ek çıktı: meta.json → objects[*].idle (oyunda sürekli hafif animasyon) ve "amb" (ağaç/çiçek gibi rüzgârda sallanan
taban katmanları; taban görselinden çıkarılır, gölgeleri tabanda kalır).

Kullanım: python3 Tools/blender/rooms_blender.py OUT_DIR [oda ...] [--size 1024] [--samples 48]
"""
import argparse, io, json, math, os, random, re, subprocess, sys, hashlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(ROOT, 'Tools'))
import gen_rooms3d as G  # noqa: E402
import bpy, bmesh  # noqa: E402
from mathutils import Vector, Matrix  # noqa: E402
from PIL import Image  # noqa: E402

S = G.S
KPX = 1.2247449       # iso görüntü: dünya birimi → S piksel ölçeği (ekrana dik düzlemde)
TMP = '/tmp/kilim_rooms'
os.makedirs(TMP, exist_ok=True)

# ----------------------------------------------------------------------------- P() dünya koordinatını taşısın
_P0 = G.P


class WP(tuple):
    pass


def P3(x, y, z=0.0):
    t = WP(_P0(x, y, z))
    t.w = (x, y, z)
    return t


def wof(p):
    return getattr(p, 'w', None)


G.P = P3

FLAME = {'#ffb347', '#fff3c8', '#ffe9a8', '#ffd166', '#f28c28', '#e85d2c', '#ffd98a', '#fff6dc', '#ffe08a', '#ffcc66'}


def _op(extra):
    m = re.search(r'(?<![-\w])opacity="([\d.]+)"', extra or '')
    return float(m.group(1)) if m else 1.0


class BCtx(G.Ctx):
    """Aynı çizim API'si; çizimleri sırayla kaydeder: ('3d', tür, ...) ya da ('svg', parça)."""

    def __init__(self, old=False):
        super().__init__(old)
        self.rec = []
        self.pats = {}
        self.grp = None
        self.lights = []

    # düz SVG (efekt) — sıradan çizim sırası korunur
    def add(self, s):
        self.rec.append(('svg', s, self.grp))
        super().add(s)

    def pattern(self, kind, plane, origin, scale=1.0, cols=None):
        url = super().pattern(kind, plane, origin, scale, cols)
        d = self.defs[-1]
        inner = d[d.index('>') + 1:d.rindex('</pattern>')]
        self.pats[url] = dict(kind=kind, plane=plane, origin=origin, scale=scale, inner=inner)
        return url

    def poly(self, ps, fill, extra=''):
        ws = [wof(p) for p in ps]
        if all(ws) and 'filter' not in (extra or '') and 'stroke' not in (extra or ''):
            self.rec.append(('3d', 'poly', dict(ws=ws, fill=fill, op=_op(extra), pat=self.pats.get(fill)), self.grp))
        else:
            super().poly(ps, fill, extra)

    def box(self, x, y, z, w, d, h, col, top=None, left=None, right=None, pat_top=None, pat_front=None, edge=True):
        self.rec.append(('3d', 'box', dict(x=x, y=y, z=z, w=w, d=d, h=h, col=self.c(col),
                                           pt=self.pats.get(pat_top), pf=self.pats.get(pat_front)), self.grp))

    def cyl(self, x, y, z, r, h, col, top=None, rim=None):
        self.rec.append(('3d', 'cyl', dict(x=x, y=y, z=z, r=r, h=h, col=self.c(col), top=self.c(top) if top else None,
                                           rim=self.c(rim) if rim else None), self.grp))

    def shadow(self, *a, **k):
        pass   # gerçek gölge

    def ell(self, x, y, z, rx, ry, col, extra=''):
        if extra:
            if 'filter' in extra and isinstance(col, str) and col.lower() in FLAME | {'#fff3c8', '#ffd98a', '#ffb347'}:
                self.lights.append((x, y, z, rx, col))
            super().ell(x, y, z, rx, ry, col, extra)
            return
        self.rec.append(('3d', 'ell', dict(x=x, y=y, z=z, rx=rx, ry=ry, col=self.c(col)), self.grp))

    def _group(self, name, fn):
        prev = self.grp
        self.grp = self.grp or name
        try:
            fn()
        finally:
            self.grp = prev

    def bush(self, x, y, z, r, col, flowers=None, seed=1):
        self._group(f'bush_{x:.1f}_{y:.1f}', lambda: self.rec.append(
            ('3d', 'bush', dict(x=x, y=y, z=z, r=r, col=self.c(col), fl=self.c(flowers) if flowers else None, seed=seed), self.grp)))

    def tree(self, x, y, h, col, seed=3, trunk='#6B4426'):
        self._group(f'tree_{x:.1f}_{y:.1f}', lambda: self.rec.append(
            ('3d', 'tree', dict(x=x, y=y, h=h, col=self.c(col), seed=seed, trunk=self.c(trunk)), self.grp)))


def _peri(cx, x, y, h, r, col=G.TUF, cap=True, seed=1):
    cx.rec.append(('3d', 'peri', dict(x=x, y=y, h=h, r=r, col=cx.c(col), cap=cx.c(G.BAZALT) if cap else None, seed=seed), cx.grp))


def _poplar(cx, x, y, h=3.6, seed=1):
    cx._group(f'poplar_{x:.1f}_{y:.1f}', lambda: cx.rec.append(('3d', 'poplar', dict(x=x, y=y, h=h, seed=seed), cx.grp)))


G.peri = _peri
G._poplar = _poplar

sys.path.insert(0, HERE)
import hand as HANDPKG  # noqa: E402
from hand import lib as HL  # noqa: E402
HAND = HANDPKG.HAND


def _hand_rec(name):
    def f(cx, *args, **kw):
        cx.rec.append(('3d', 'hand', dict(fn=name, args=args, kw=kw), cx.grp))
    return f


G.shell_indoor = _hand_rec('shell_indoor')
G.shell_outdoor = _hand_rec('shell_outdoor')


# Kendi stil çizimi olan eşyalar (s parametresini kullanır); diğer tüm görev eşyaları da 3 stil alır,
# onların Doğal/Renkli hâli malzeme türüne göre yeniden renklendirilir (lib.restyle).
# Kendi stilleri gözle ayırt edilmeyecek kadar yakın çıkan eşyalar da otomatik varyant alır (renk ölçümüyle bulundu).
WEAK_NATIVE = {'r3-ahi-4', 'r6-com-3', 'r5-deg-4', 'r6-guv-4', 'r5-kah-4', 'r4-kap-3', 'r3-kay-4', 'r6-per-4', 'r4-sel-3'}
NATIVE_STYLED = set(G.STYLES) - WEAK_NATIVE
NATIVE_FNS = {fn.__name__ for _k, (_sh, _tasks, _fx) in G.AREAS.items() for tid, (fn, _a) in _tasks.items() if tid in NATIVE_STYLED}
for _k, (_sh, _tasks, _fx) in G.AREAS.items():
    for _tid in _tasks:
        G.STYLES.setdefault(_tid, 3)


def call_fn(cx, fn, *args):
    """Görev/sabit çizim: el yapımı karşılığı varsa onu kaydeder, yoksa otomatik dönüşüm."""
    if fn.__name__ in HAND:
        auto = args[0] if args and isinstance(args[0], int) and fn.__name__ not in NATIVE_FNS else 0
        cx.rec.append(('3d', 'hand', dict(fn=fn.__name__, args=args, kw={}, auto=auto), cx.grp))
    else:
        fn(cx, *args)

# ----------------------------------------------------------------------------- Blender sahnesi
def B(x, y, z):
    """Oda koordinatı → Blender. x/y yer değiştirir: kamera ekranında (x - y) yönü SVG ile aynı olur (ayna yok)."""
    return Vector((y, x, z))


VIEW = Vector((1, 1, 1)).normalized()
RIGHT = Vector((1, -1, 0)).normalized()
UP = VIEW.cross(RIGHT).normalized()
if UP.z < 0:
    UP = -UP


def lin(h):
    h = h.lstrip('#')
    if len(h) == 3:
        h = ''.join(c * 2 for c in h)
    return tuple((int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4))


def lum(h):
    r, g, b = lin(h)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


class Mats:
    def __init__(self, old):
        self.old = old
        self.cache = {}

    def _base(self, name):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        return m, nt.nodes, nt.links, nt.nodes['Principled BSDF']

    def _grain(self, N, L, b, col_socket_from, strength=0.18, scale=6.0, bump=0.12):
        """Renge hafif düzensizlik (eskimiş/el yapımı) + ince kabartma."""
        tc = N.new('ShaderNodeTexCoord')
        nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = scale; nz.inputs['Detail'].default_value = 6
        L.new(tc.outputs['Object'], nz.inputs['Vector'])
        mix = N.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
        mix.inputs['Factor'].default_value = strength
        L.new(col_socket_from, mix.inputs['A'])
        mr = N.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value = 0.75; mr.inputs['To Max'].default_value = 1.25
        L.new(nz.outputs['Fac'], mr.inputs['Value'])
        cmb = N.new('ShaderNodeCombineColor')
        for s in ('Red', 'Green', 'Blue'):
            L.new(mr.outputs['Result'], cmb.inputs[s])
        L.new(cmb.outputs['Color'], mix.inputs['B'])
        L.new(mix.outputs['Result'], b.inputs['Base Color'])
        nz2 = N.new('ShaderNodeTexNoise'); nz2.inputs['Scale'].default_value = 45; nz2.inputs['Detail'].default_value = 5
        L.new(tc.outputs['Object'], nz2.inputs['Vector'])
        bm = N.new('ShaderNodeBump'); bm.inputs['Strength'].default_value = bump * (1.6 if self.old else 1.0)
        bm.inputs['Distance'].default_value = 0.02
        L.new(nz2.outputs['Fac'], bm.inputs['Height']); L.new(bm.outputs['Normal'], b.inputs['Normal'])

    def color(self, hexc, op=1.0, kind='solid'):
        if not isinstance(hexc, str) or not hexc.startswith('#'):
            hexc = '#999999'
        key = (hexc.lower(), round(op, 2), kind)
        if key in self.cache:
            return self.cache[key]
        m, N, L, b = self._base(f'c{len(self.cache)}')
        rgb = N.new('ShaderNodeRGB'); rgb.outputs[0].default_value = (*lin(hexc), 1)
        if kind == 'leaf':
            self._grain(N, L, b, rgb.outputs[0], strength=0.55, scale=9, bump=0.5)
            b.inputs['Roughness'].default_value = 0.65
            b.inputs['Subsurface Weight'].default_value = 0.15
        elif kind == 'flame' or hexc.lower() in FLAME:
            L.new(rgb.outputs[0], b.inputs['Base Color'])
            L.new(rgb.outputs[0], b.inputs['Emission Color'])
            b.inputs['Emission Strength'].default_value = 6.0
        elif kind == 'stone':
            self._grain(N, L, b, rgb.outputs[0], strength=0.4, scale=3.5, bump=0.45)
            b.inputs['Roughness'].default_value = 0.95
        else:
            self._grain(N, L, b, rgb.outputs[0], strength=0.22 if not self.old else 0.4, scale=5, bump=0.1)
            # metal görünümlü sarı/pirinç tonlar biraz parlak
            r, g, bb = lin(hexc)
            brass = r > 0.35 and g > 0.18 and bb < 0.12 and r > 2.2 * bb
            b.inputs['Roughness'].default_value = 0.42 if brass else (0.72 if not self.old else 0.9)
            if brass and not self.old:
                b.inputs['Metallic'].default_value = 0.35
        if op < 0.999:
            b.inputs['Alpha'].default_value = op
        self.cache[key] = m
        return m

    def pattern(self, pat, op=1.0):
        key = ('pat', pat['inner'], round(op, 2))
        if key in self.cache:
            return self.cache[key]
        hsh = hashlib.md5(pat['inner'].encode()).hexdigest()[:12]
        png = os.path.join(TMP, f'tile_{hsh}.png')
        if not os.path.exists(png):
            svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 1 1">'
                   f'{pat["inner"]}</svg>')
            out = subprocess.run(['rsvg-convert', '-w', '256', '-h', '256'], input=svg.encode(), capture_output=True, check=True).stdout
            Image.open(io.BytesIO(out)).convert('RGBA').save(png)
        m, N, L, b = self._base(f'p{len(self.cache)}')
        tc = N.new('ShaderNodeTexCoord')
        t = N.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(png, check_existing=True)
        t.extension = 'REPEAT'; t.interpolation = 'Cubic'
        L.new(tc.outputs['UV'], t.inputs['Vector'])
        kind = pat['kind']
        self._grain(N, L, b, t.outputs['Color'], strength=0.18 if kind != 'stone' else 0.35, scale=4,
                    bump=0.25 if kind in ('stone', 'brick', 'plaster', 'earth') else 0.08)
        b.inputs['Roughness'].default_value = 0.85 if kind not in ('tiles',) else 0.3
        if kind == 'kilim' or kind == 'stripes':
            b.inputs['Sheen Weight'].default_value = 0.6
            b.inputs['Roughness'].default_value = 0.95
        if kind == 'tiles' and not self.old:
            b.inputs['Coat Weight'].default_value = 0.4
        # desen kendi saydamlığını (tile alfa) ve katman opaklığını taşır
        if op < 0.999:
            mul = N.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = op
            L.new(t.outputs['Alpha'], mul.inputs[0]); L.new(mul.outputs[0], b.inputs['Alpha'])
        else:
            L.new(t.outputs['Alpha'], b.inputs['Alpha'])
        self.cache[key] = m
        return m


class Builder:
    """Kayıtları gruplara göre birleşik bmesh nesnelerine çevirir."""

    def __init__(self, mats):
        self.mats = mats
        self.meshes = {}      # (grp, bevel) → [bm, [materials]]
        self.plane_count = {}

    def _bm(self, grp, bevel):
        k = (grp or '', bevel)
        if k not in self.meshes:
            self.meshes[k] = [bmesh.new(), []]
        return self.meshes[k]

    def _mi(self, entry, mat):
        if mat not in entry[1]:
            entry[1].append(mat)
        return entry[1].index(mat)

    def _set_mat(self, faces, idx):
        for f in faces:
            f.material_index = idx

    def poly(self, d, grp):
        ws = d['ws']
        vs = [B(*w) for w in ws]
        if len(vs) < 3:
            return
        n = (vs[1] - vs[0]).cross(vs[2] - vs[0])
        if n.length < 1e-9:
            for i in range(2, len(vs) - 1):
                n = (vs[1] - vs[0]).cross(vs[i + 1] - vs[0])
                if n.length > 1e-9:
                    break
        if n.length < 1e-9:
            return
        n.normalize()
        if n.dot(VIEW) < 0:
            n = -n
        key = (round(n.x, 2), round(n.y, 2), round(n.z, 2), round(n.dot(vs[0]), 2))
        k = self.plane_count.get(key, 0)
        self.plane_count[key] = k + 1
        off = n * (0.004 * k)
        e = self._bm(grp, False)
        bm = e[0]
        bv = [bm.verts.new(v + off) for v in vs]
        try:
            f = bm.faces.new(bv)
        except ValueError:
            return
        pat = d['pat']
        if pat:
            mat = self.mats.pattern(pat, d['op'])
            uv = bm.loops.layers.uv.verify()
            ox, oy, oz = pat['origin']
            sc = pat['scale']
            for loop, w in zip(f.loops, ws):
                x, y, z = w
                if pat['plane'] == 'floor':
                    loop[uv].uv = ((x - ox) / sc, -(y - oy) / sc)
                elif pat['plane'] == 'L':
                    loop[uv].uv = ((y - oy) / sc, -(z - oz) / sc)
                else:
                    loop[uv].uv = ((x - ox) / sc, -(z - oz) / sc)
        else:
            mat = self.mats.color(d['fill'], d['op'])
        f.material_index = self._mi(e, mat)
        f.smooth = False

    def _faces_of(self, verts):
        fs = set()
        for v in verts:
            fs.update(v.link_faces)
        return fs

    def box(self, d, grp):
        x, y, z, w, dd, h = d['x'], d['y'], d['z'], d['w'], d['d'], d['h']
        e = self._bm(grp, True)
        bm = e[0]
        c = B(x + w / 2, y + dd / 2, z + h / 2)
        mtx = Matrix.Translation(c) @ Matrix.Diagonal((dd, w, max(h, 0.005), 1))
        r = bmesh.ops.create_cube(bm, size=1.0, matrix=mtx)
        kind = 'stone' if lum(d['col']) > 0.35 and abs(lin(d['col'])[0] - lin(d['col'])[2]) < 0.15 and h > 1.2 else 'solid'
        self._set_mat(self._faces_of(r['verts']), self._mi(e, self.mats.color(d['col'], 1, kind)))
        for key, plane in (('pt', 'top'), ('pf', 'front')):
            pat = d[key]
            if not pat:
                continue
            if plane == 'top':
                ws = [(x, y, z + h + 0.003), (x + w, y, z + h + 0.003), (x + w, y + dd, z + h + 0.003), (x, y + dd, z + h + 0.003)]
            else:
                ws = [(x, y + dd + 0.003, z), (x + w, y + dd + 0.003, z), (x + w, y + dd + 0.003, z + h), (x, y + dd + 0.003, z + h)]
            self.poly(dict(ws=ws, fill=None, op=0.95, pat=pat), grp)

    def cyl(self, d, grp):
        R = d['r'] / KPX * 1.18
        e = self._bm(grp, True)
        bm = e[0]
        h = max(d['h'], 0.01)
        c = B(d['x'], d['y'], d['z'] + h / 2)
        r = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=28, radius1=R, radius2=R, depth=h,
                                  matrix=Matrix.Translation(c))
        fs = self._faces_of(r['verts'])
        self._set_mat(fs, self._mi(e, self.mats.color(d['col'])))
        for f in fs:
            f.smooth = len(f.verts) == 4
        if d['top']:
            ent = self._bm(grp, False)
            t = bmesh.ops.create_circle(ent[0], cap_ends=True, segments=28, radius=R * 0.86,
                                        matrix=Matrix.Translation(B(d['x'], d['y'], d['z'] + h + 0.004)))
            self._set_mat(self._faces_of(t['verts']), self._mi(ent, self.mats.color(d['top'])))

    def _ellipsoid(self, bm, ctr, sx, sy, sz, segs=(16, 10)):
        mtx = Matrix.Translation(ctr) @ Matrix(((RIGHT.x * sx, UP.x * sy, VIEW.x * sz, 0),
                                                 (RIGHT.y * sx, UP.y * sy, VIEW.y * sz, 0),
                                                 (RIGHT.z * sx, UP.z * sy, VIEW.z * sz, 0),
                                                 (0, 0, 0, 1)))
        r = bmesh.ops.create_uvsphere(bm, u_segments=segs[0], v_segments=segs[1], radius=1.0, matrix=mtx)
        fs = self._faces_of(r['verts'])
        for f in fs:
            f.smooth = True
        return fs

    def ell(self, d, grp, kind='solid'):
        sx, sy = d['rx'] / KPX * 1.15, d['ry'] / KPX * 1.15
        e = self._bm(grp, False)
        self.n_ell = getattr(self, 'n_ell', 0) + 1
        # sonra çizilen elips kameraya doğru az öne (izdüşüm değişmez): üst üste tabak/göz/çiçek sırası korunur
        ctr = B(d['x'], d['y'], d['z']) + VIEW * (0.012 * self.n_ell)
        fs = self._ellipsoid(e[0], ctr, sx, sy, min(sx, sy) * 0.6)
        self._set_mat(fs, self._mi(e, self.mats.color(d['col'], 1, kind)))

    def foliage(self, grp, x, y, z, r, col, seed, n, spread, flowers=None, tall=0.7):
        rnd = random.Random(seed)
        e = self._bm(grp, False)
        bm = e[0]
        for i in range(n):
            a = rnd.random() * math.tau
            rr = rnd.random() * spread
            dz = (rnd.random() - 0.3) * spread * tall
            k = 0.82 + rnd.random() * 0.36
            c = G.shade(col, 0.72 + rnd.random() * 0.45)
            fs = self._ellipsoid(bm, B(x + math.cos(a) * rr, y + math.sin(a) * rr, z + dz), r * k, r * k * 0.9, r * k, (14, 9))
            vs = {v for f in fs for v in f.verts}
            for v in vs:   # yaprak kümesi: düzensiz yüzey
                nn = (v.co - B(x, y, z)).normalized()
                v.co += nn * (rnd.random() - 0.5) * r * 0.22
            self._set_mat(fs, self._mi(e, self.mats.color(c, 1, 'leaf')))
        if flowers:
            for i in range(int(n * 1.6)):
                a = rnd.random() * math.tau
                el = rnd.uniform(0.0, 1.1)
                rr = (spread + r * 0.95)
                fs = self._ellipsoid(bm, B(x + math.cos(a) * math.cos(el) * rr, y + math.sin(a) * math.cos(el) * rr, z + math.sin(el) * rr * 0.8),
                                     0.085, 0.085, 0.07, (8, 6))
                self._set_mat(fs, self._mi(e, self.mats.color(flowers)))

    def bush(self, d, grp):
        r = d['r']
        self.foliage(grp, d['x'], d['y'], d['z'] + r * 0.55, r * 0.48, d['col'], d['seed'], 9, r * 0.5, d['fl'])

    def tree(self, d, grp):
        h = d['h']
        self.cyl(dict(x=d['x'], y=d['y'], z=0, r=0.22, h=h * 0.62, col=d['trunk'], top=None, rim=None), grp)
        self.foliage(grp, d['x'], d['y'], h * 0.82, 0.62, d['col'], d['seed'], 16, 0.85)

    def poplar(self, d, grp):
        h = d['h']
        self.cyl(dict(x=d['x'], y=d['y'], z=0, r=0.1, h=h * 0.3, col='#6B4426', top=None, rim=None), grp)
        rnd = random.Random(d['seed'])
        e = self._bm(grp, False)
        for k in range(7):
            zz = h * 0.28 + k * h * 0.105
            rr = (0.36 - k * 0.035) / KPX * 1.2
            fs = self._ellipsoid(e[0], B(d['x'], d['y'], zz + 0.2), rr, 0.4, rr, (14, 9))
            self._set_mat(fs, self._mi(e, self.mats.color(G.shade('#5E8A36', 0.85 + rnd.random() * 0.3), 1, 'leaf')))

    def peri(self, d, grp):
        """Peri bacası: kavisli tüf konisi (lathe) + bazalt şapka."""
        x, y, h, r = d['x'], d['y'], d['h'], d['r'] / KPX * 1.15
        rnd = random.Random(d['seed'])
        e = self._bm(grp, False)
        bm = e[0]
        rings, segs = 14, 30
        neck = r * 0.32
        prof = []
        for i in range(rings + 1):
            t = i / rings
            rad = neck + (r - neck) * (1 - t) ** 1.6
            prof.append((rad, t * h))
        verts = []
        for rad, zz in prof:
            row = []
            for s in range(segs):
                a = s / segs * math.tau
                wob = 1 + 0.06 * math.sin(a * 3 + rnd.random()) + 0.04 * rnd.random()
                row.append(bm.verts.new(B(x + math.cos(a) * rad * wob, y + math.sin(a) * rad * wob, zz)))
            verts.append(row)
        fs = []
        for i in range(rings):
            for s in range(segs):
                a, b2 = verts[i][s], verts[i][(s + 1) % segs]
                c, d2 = verts[i + 1][(s + 1) % segs], verts[i + 1][s]
                fs.append(bm.faces.new((a, b2, c, d2)))
        fs.append(bm.faces.new(list(reversed(verts[-1]))))
        for f in fs:
            f.smooth = True
        self._set_mat(fs, self._mi(e, self.mats.color(d['col'], 1, 'stone')))
        if d['cap']:
            cf = self._ellipsoid(bm, B(x, y, h + neck * 0.35), neck * 1.9, neck * 1.0, neck * 1.9, (18, 10))
            self._set_mat(cf, self._mi(e, self.mats.color(d['cap'], 1, 'stone')))

    def hand(self, d, grp):
        HL.G.grp = grp
        HL.G.auto = d.get('auto', 0)
        try:
            HAND[d['fn']](*d['args'], **d['kw'])
        finally:
            HL.G.grp = None
            HL.G.auto = 0

    def build(self, rec):
        for item in rec:
            if item[0] != '3d':
                continue
            _, kind, d, grp = item
            getattr(self, kind)(d, grp)

    def objects(self):
        objs = {}
        for (grp, bevel), (bm, mats) in self.meshes.items():
            me = bpy.data.meshes.new(f'm_{grp}_{bevel}')
            bm.to_mesh(me)
            bm.free()
            for m in mats:
                me.materials.append(m)
            o = bpy.data.objects.new(f'o_{grp}_{bevel}', me)
            bpy.context.scene.collection.objects.link(o)
            if bevel:
                bv = o.modifiers.new('bv', 'BEVEL')
                bv.width = 0.022; bv.segments = 2; bv.limit_method = 'ANGLE'; bv.angle_limit = math.radians(40)
                bv.harden_normals = False
            objs.setdefault(grp, []).append(o)
        SW = Matrix(((0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))   # el yapımı: oda koordinatı → B() (x↔y)
        for g, os_ in HL.G.objs.items():
            for o in os_:
                o.matrix_world = SW @ o.matrix_world
                objs.setdefault(g or '', []).append(o)
        return objs


# ----------------------------------------------------------------------------- sahne / ışık / render
def scene_reset(size, samples):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 5
    sc.cycles.transparent_max_bounces = 16
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = size
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    try:
        sc.view_settings.view_transform = 'AgX'
        sc.view_settings.look = 'AgX - Punchy'
    except Exception:
        pass
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
    cam = bpy.data.cameras.new('cam'); cam.type = 'ORTHO'
    cam.ortho_scale = 1024 / (S * KPX)
    cam.shift_y = -108 / 1024
    co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co)
    co.location = (30, 30, 30)
    co.rotation_euler = (-co.location).to_track_quat('-Z', 'Y').to_euler()
    cam.clip_end = 300
    sc.camera = co
    return sc


def add_light(name, kind, loc, energy, color, size=1.0, target=None):
    l = bpy.data.lights.new(name, kind)
    l.energy = energy; l.color = color
    if kind == 'AREA':
        l.size = size
    if kind == 'POINT':
        l.shadow_soft_size = size
    o = bpy.data.objects.new(name, l)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    if target is not None:
        o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o


def lighting(old, indoor, glows):
    sc = bpy.context.scene
    bg = sc.world.node_tree.nodes['Background']
    bg.inputs[0].default_value = (1, 0.95, 0.88, 1) if not old else (0.85, 0.87, 0.9, 1)
    bg.inputs[1].default_value = (0.4 if indoor else 0.7) if not old else 0.45
    sun = bpy.data.lights.new('sun', 'SUN')
    sun.energy = (5.5 if indoor else 6.0) if not old else 1.3
    sun.angle = math.radians(5)
    sun.color = (1, 0.88, 0.7) if not old else (0.9, 0.93, 1)
    so = bpy.data.objects.new('sun', sun); sc.collection.objects.link(so)
    # güneş sol üstten (SVG'deki sıcak anahtar ışığı ile aynı yön); B() ekseni: x↔y
    so.rotation_euler = Vector((0.3, 0.75, -1.25)).to_track_quat('-Z', 'Y').to_euler()
    add_light('fill', 'AREA', (18, 18, 12), 900 if not old else 700, (1, 0.97, 0.93), 12, (5, 5, 1))
    if indoor:
        add_light('ceil', 'AREA', (5, 5, 8.5), 700 if not old else 380, (1, 0.94, 0.85) if not old else (0.92, 0.94, 1), 7, (5, 5, 0))
    for (x, y, z, r, col) in glows:
        add_light('glow', 'POINT', B(x, y, z), 60 + 120 * r, (1, 0.72, 0.38), 0.25)


def objs_bbox(objs, size, pad=40):
    from bpy_extras.object_utils import world_to_camera_view
    sc = bpy.context.scene
    dg = bpy.context.evaluated_depsgraph_get()
    xs, ys = [], []
    for o in objs:
        if o.type != 'MESH':
            continue
        oe = o.evaluated_get(dg)
        for c in oe.bound_box:
            v = world_to_camera_view(sc, sc.camera, oe.matrix_world @ Vector(c))
            xs.append(v.x * size); ys.append((1 - v.y) * size)
    if not xs:
        return None
    return (int(min(xs)) - pad, int(min(ys)) - pad, int(max(xs)) + pad, int(max(ys)) + pad)


def render_to(path, border=None):
    sc = bpy.context.scene
    if border:
        x0, y0, x1, y1 = border   # piksel, üst-sol başlangıç
        n = sc.render.resolution_x
        sc.render.use_border = True
        sc.render.use_crop_to_border = False
        sc.render.border_min_x, sc.render.border_max_x = max(0, x0 / n), min(1, x1 / n)
        sc.render.border_min_y, sc.render.border_max_y = max(0, 1 - y1 / n), min(1, 1 - y0 / n)
    else:
        sc.render.use_border = False
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def svg_layer(ctx, items, size):
    if not items:
        return None
    defs = ('<defs><filter id="blur8" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="8"/></filter>'
            '<filter id="blur3" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="3"/></filter>'
            '<filter id="blur20" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="22"/></filter>'
            + ''.join(ctx.defs) + '</defs>')
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{G.CW}" height="{G.CH}" viewBox="0 0 {G.CW} {G.CH}">{defs}{"".join(items)}</svg>'
    out = subprocess.run(['rsvg-convert', '-w', str(size), '-h', str(size)], input=svg.encode(), capture_output=True, check=True).stdout
    return Image.open(io.BytesIO(out)).convert('RGBA')


def split_svg(ctx, grp_filter=None):
    """3B çizimden önceki SVG parçaları alta, sonrakiler üste."""
    under, over, seen3d = [], [], False
    for it in ctx.rec:
        if it[0] == '3d':
            if grp_filter is None or grp_filter(it[3]):
                seen3d = True
            continue
        if grp_filter is not None and not grp_filter(it[2]):
            continue
        (over if seen3d else under).append(it[1])
    return under, over


def screen_bbox(ctx, grp_filter, size, pad=70):
    """Kayıtlı 3B parçaların ekran kutusu (render bölgesi için, yaklaşık + pay)."""
    xs, ys = [], []
    for it in ctx.rec:
        if it[0] != '3d' or not grp_filter(it[3]):
            continue
        d = it[2]
        pts = []
        if it[1] == 'poly':
            pts = d['ws']
        elif it[1] in ('box',):
            pts = [(d['x'] + a * d['w'], d['y'] + b * d['d'], d['z'] + c * d['h']) for a in (0, 1) for b in (0, 1) for c in (0, 1)]
        elif it[1] in ('cyl', 'ell', 'bush'):
            r = d.get('r') or max(d.get('rx', 0.3), d.get('ry', 0.3))
            z0 = d.get('z', 0); z1 = z0 + d.get('h', r * 2)
            pts = [(d['x'] + a * r, d['y'] + b * r, zz) for a in (-1, 1) for b in (-1, 1) for zz in (z0 - r, z1 + r)]
        elif it[1] in ('tree', 'poplar', 'peri'):
            r = 1.6
            pts = [(d['x'] + a * r, d['y'] + b * r, zz) for a in (-1, 1) for b in (-1, 1) for zz in (0, d['h'] + 1.2)]
        for p in pts:
            sx, sy = _P0(*p)
            xs.append(sx); ys.append(sy)
    if not xs:
        return None
    k = size / G.CW
    return (int(min(xs) * k) - pad, int(min(ys) * k) - pad, int(max(xs) * k) + pad, int(max(ys) * k) + pad)


# ----------------------------------------------------------------------------- oda üretimi
IDLE = {
    # asılı: üstten sallanır
    'curtain': 'sway_top', 'nazarlik': 'sway_top', 'bird_cage': 'sway_top', 'flags_lanterns': 'sway_top', 'market_awnings': 'sway_top',
    'yarn': 'sway_top', 'swing': 'sway_top', 'cradle': 'sway_top', 'sign': 'sway_top', 'shade_canopy': 'sway_top', 'flag': 'sway_base',
    # bitki: dipten rüzgârda
    'geraniums': 'sway_base', 'roses': 'sway_base', 'wildflowers': 'sway_base', 'poplars': 'sway_base', 'walnut': 'sway_base',
    'wish_tree': 'sway_base', 'vine_rows': 'sway_base', 'dove_vines': 'sway_base', 'scarecrow': 'sway_base', 'plane_bench': 'sway_base',
    'coffee_pergola': 'sway_base', 'pergola': 'sway_base',
    # ateş / ışık: titrer
    'pekmez_fire': 'flicker', 'hearth_stones': 'flicker', 'oven_fire': 'flicker', 'tandir': 'flicker', 'pottery_kiln': 'flicker',
    'cezve_stove': 'flicker', 'lamp': 'flicker', 'lanterns': 'flicker', 'peri_lamps': 'flicker', 'cave_lamps': 'flicker', 'lamps': 'flicker',
    'hood': 'flicker', 'kazan': 'flicker', 'samovar': 'flicker', 'tea_samovar': 'flicker',
    # su: parıldar
    'fountain': 'water', 'jet': 'water', 'fountain_spouts': 'water', 'spring': 'water', 'pool_clean': 'water', 'mill_channel': 'water',
    'fountain_trough': 'water', 'yalak': 'water', 'trough': 'water',
    # süzülen
    'big_balloon': 'float', 'pigeons': 'float', 'mill_wheel': 'sway_base',
}


def composite(base_rgba, under, over, backdrop=None):
    size = base_rgba.size[0]
    out = backdrop.copy() if backdrop is not None else Image.new('RGBA', (size, size), (0, 0, 0, 0))
    if under is not None:
        out.alpha_composite(under)
    out.alpha_composite(base_rgba)
    if over is not None:
        out.alpha_composite(over)
    return out


def scene_for(ctx, old, size, samples, indoor):
    scene_reset(size, samples)
    mats = Mats(old)
    HL.reset(old)
    b = Builder(mats)
    b.build(ctx.rec)
    objs = b.objects()
    lighting(old, indoor, ctx.lights)
    return objs


def is_indoor(ctx):
    if any(it[0] == '3d' and it[1] == 'hand' and it[2]['fn'] == 'shell_indoor' for it in ctx.rec):
        return True
    if any(it[0] == '3d' and it[1] == 'hand' and it[2]['fn'] == 'shell_outdoor' for it in ctx.rec):
        return False
    return any(it[0] == '3d' and it[1] == 'poly' and it[2]['ws'] and all(abs(w[2]) >= 0 for w in it[2]['ws'])
               and max(w[2] for w in it[2]['ws']) >= G.WALL - 0.01 for it in ctx.rec)


def amb_groups(ctx):
    gs = []
    for it in ctx.rec:
        g = it[3] if it[0] == '3d' else it[2]
        if g and g not in gs:
            gs.append(g)
    return gs


def build(key, out_root, size, samples):
    shell, tasks, fixed = G.AREAS[key]
    if key in G.LIFE:
        fixed = G.with_life(key, fixed)
    d = os.path.join(out_root, key)
    os.makedirs(d, exist_ok=True)
    meta = {'objects': {}, 'amb': {}}
    tmp = os.path.join(TMP, key)
    os.makedirs(tmp, exist_ok=True)

    def shell_ctx(old):
        cx = BCtx(old=old)
        shell(cx)
        if f'fixed_{key}' in HAND:
            cx.rec.append(('3d', 'hand', dict(fn=f'fixed_{key}', args=(), kw={}), cx.grp))
        elif fixed:
            call_fn(cx, fixed)
        return cx

    # ---- tabanlar
    for old in (False, True):
        cx = shell_ctx(old)
        indoor = is_indoor(cx)
        objs = scene_for(cx, old, size, samples, indoor)
        ambs = [] if old else [g for g in objs if g]
        for g in ambs:                      # sallanan katmanlar tabandan çıkar; gölgeleri tabanda kalır
            for o in objs.get(g, []):
                o.visible_camera = False
        p = os.path.join(tmp, f'base_{old}.png')
        render_to(p)
        under, over = split_svg(cx, (lambda g: not g) if ambs else None)
        img = composite(Image.open(p).convert('RGBA'), svg_layer(cx, under, size), svg_layer(cx, over, size), G.backdrop(old).resize((size, size)))
        img.convert('RGB').save(os.path.join(d, f'base_{"old" if old else "new"}.jpg'), quality=88, optimize=True)
        # ---- sallanan ağaç/çiçek katmanları (yalnız onarılmış hâl)
        for i, g in enumerate(ambs[:10]):
            objs = scene_for(cx, False, size, max(24, samples // 2), indoor)
            for gg, os_ in objs.items():
                for o in os_:
                    if gg != g:
                        o.is_holdout = True
            p = os.path.join(tmp, f'amb_{i}.png')
            bb = objs_bbox(objs.get(g, []), size, pad=24)
            render_to(p, bb)
            _, over_g = split_svg(cx, lambda x: x == g)
            img = Image.open(p).convert('RGBA')
            ov = svg_layer(cx, over_g, size)
            if ov is not None:
                img.alpha_composite(ov)
            box = img.split()[3].point(lambda v: 255 if v > 8 else 0).getbbox()
            if not box:
                continue
            name = f'amb{i}'
            img.crop(box).save(os.path.join(d, f'{name}.png'), optimize=True)
            x0, y0, x1, y1 = box
            meta['amb'][name] = {'x': x0 / size, 'y': 1 - y1 / size, 'w': (x1 - x0) / size, 'h': (y1 - y0) / size,
                                 'depth': y1 / size, 'idle': 'sway_base', 'amp': 1.6 if g.startswith('bush') else 0.9}

    shell_rec = shell_ctx(False)

    def obj_layer(fn_call, out_name, samples_):
        cx = BCtx(old=False)
        fn_call(cx)
        # zemin/duvarlar gölge yakalayıcı: eşyanın gölgesi kendi katmanına düşer
        sh = BCtx(old=False)
        sh.rec = [it for it in shell_rec.rec if it[0] == '3d' and not it[3]]
        sh.pats = shell_rec.pats
        both = BCtx(old=False)
        both.rec = [('3d', k, dd, '__shell__') for (_, k, dd, _) in sh.rec] + [it for it in cx.rec]
        both.pats = {**sh.pats, **cx.pats}
        both.lights = cx.lights
        objs = scene_for(both, False, size, samples_, is_indoor(shell_rec))
        for o in objs.get('__shell__', []):
            o.is_shadow_catcher = True
        for o in objs.get('__shellamb__', []):
            o.hide_render = True
        mine = [o for g, os_ in objs.items() if g not in ('__shell__', '__shellamb__') for o in os_]
        bb = objs_bbox(mine, size, pad=90)
        p = os.path.join(tmp, out_name + '.png')
        render_to(p, bb)
        img = Image.open(p).convert('RGBA')
        under, over = split_svg(cx)
        return composite(img, svg_layer(cx, under, size), svg_layer(cx, over, size))

    for tid, (fn, anim) in tasks.items():
        variants = G.STYLES.get(tid, 1)
        box = None
        imgs = []
        for si in range(variants):
            img = obj_layer(lambda cx, fn=fn, si=si: call_fn(cx, fn, si), f'{tid}_{si}', samples)
            bb = img.split()[3].point(lambda v: 255 if v > 6 else 0).getbbox() or (0, 0, 1, 1)
            imgs.append(img)
            box = bb if box is None else (min(box[0], bb[0]), min(box[1], bb[1]), max(box[2], bb[2]), max(box[3], bb[3]))
        pad = 6
        box = (max(0, box[0] - pad), max(0, box[1] - pad), min(size, box[2] + pad), min(size, box[3] + pad))
        for si, img in enumerate(imgs):
            img.crop(box).save(os.path.join(d, f'{tid}{"_" + str(si) if variants > 1 else ""}.png'), optimize=True)
        x0, y0, x1, y1 = box
        depth = y1 / size
        if tid in G.BASE_LAYER:
            depth = 0.001 * (1 + list(tasks).index(tid))
        depth = G.DEPTH_OVERRIDE.get(tid, depth)
        depth = {'r4-bas-1': 0.8}.get(tid, depth)   # el yapımı: kandil odanın ortasında, yüklüğün önünde
        meta['objects'][tid] = {'x': x0 / size, 'y': 1 - y1 / size, 'w': (x1 - x0) / size, 'h': (y1 - y0) / size,
                                'depth': depth, 'anim': anim, 'styles': variants, 'idle': IDLE.get(fn.__name__, '')}

    sections = {}
    if key in G.KAP_BONUS:
        sections['bonus'] = G.KAP_BONUS[key]
    if key in ('cesme', 'firin', 'degirmen', 'kahve', 'pazar', 'dugun'):
        sections.update(G.VILLAGE_LV)
    for sec, items in sections.items():
        meta.setdefault(sec, {})
        for bid, fn in items.items():
            hk = next((h for h in (f'{sec}:{key}:{bid}', f'{sec}:*:{bid}') if h in HAND), None)
            img = obj_layer(lambda cx, fn=fn, hk=hk: cx.rec.append(('3d', 'hand', dict(fn=hk, args=(), kw={}), cx.grp)) if hk else call_fn(cx, fn),
                            f'{sec}_{bid}', max(24, samples // 2))
            bb = img.split()[3].point(lambda v: 255 if v > 6 else 0).getbbox() or (0, 0, 1, 1)
            bb = (max(0, bb[0] - 6), max(0, bb[1] - 6), min(size, bb[2] + 6), min(size, bb[3] + 6))
            img.crop(bb).save(os.path.join(d, f'{bid}.png'), optimize=True)
            x0, y0, x1, y1 = bb
            meta[sec][bid] = {'x': x0 / size, 'y': 1 - y1 / size, 'w': (x1 - x0) / size, 'h': (y1 - y0) / size,
                              'depth': y1 / size, 'anim': 'pop', 'styles': 1}
    if not meta['amb']:
        del meta['amb']
    old_meta = os.path.join(d, 'meta.json')
    if os.path.exists(old_meta):   # 3B gezinti verisi (room3d) korunur; ayrıca yeniden üretilir
        try:
            prev = json.load(open(old_meta))
            if 'room3d' in prev:
                meta['room3d'] = prev['room3d']
        except Exception:
            pass
    with open(old_meta, 'w') as f:
        json.dump(meta, f, indent=1)
    print('ok', key, flush=True)


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('out')
    ap.add_argument('keys', nargs='*')
    ap.add_argument('--size', type=int, default=1024)
    ap.add_argument('--samples', type=int, default=48)
    a = ap.parse_args()
    for k in (a.keys or list(G.AREAS.keys())):
        build(k, a.out, a.size, a.samples)
