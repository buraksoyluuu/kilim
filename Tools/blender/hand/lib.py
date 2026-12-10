"""El yapımı oda kütüphanesi: malzemeler + geometri yardımcıları.
Koordinatlar gen_rooms3d ile aynı (N=10 ızgara, x sağ-aşağı, y sol-aşağı, z yukarı; sol duvar x=0, sağ duvar y=0).
rooms_blender.py, oluşan nesneleri sonunda x↔y aynalar (izometrik kamera SVG ile birebir).
Her nesne o an açık gruba (G.grp) kaydedilir: görev eşyası, sallanan ağaç vb. ayrı katman olur.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
KILIM_SRC = os.path.join(ROOT, 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'art', 'kilims')
TEX = '/tmp/kilim_hand_tex'
os.makedirs(TEX, exist_ok=True)


class _State:
    grp = None          # açık grup adı (None = taban)
    objs = {}           # grup → [nesne]
    old = False
    auto = 0            # otomatik stil: 0 Klasik · 1 Doğal · 2 Renkli (kendi stili olmayan eşyalar için)
    mats = {}
    rnd = random.Random(1)


G = _State()


def reset(old):
    G.grp = None
    G.objs = {}
    G.old = old
    G.mats = {}
    G.rnd = random.Random(11)


class group:
    """with group('r1-oda-1'): ... → içinde oluşan nesneler o gruba."""
    def __init__(self, name):
        self.name = name

    def __enter__(self):
        self.prev = G.grp
        G.grp = '__shellamb__' if G.grp == '__shell__' else (G.grp or self.name)
        return self

    def __exit__(self, *a):
        G.grp = self.prev


def reg(o):
    G.objs.setdefault(G.grp, []).append(o)
    return o


# =============================================================================== renk
def _hx(h):
    h = h.lstrip('#')
    return ''.join(c * 2 for c in h) if len(h) == 3 else h


def lin(h):
    h = _hx(h)
    return tuple((int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)) + (1.0,)


def fade(h):
    """Eski hâl: soluk, tozlu ton."""
    if not G.old or not isinstance(h, str):
        return h
    h = _hx(h)
    r, g, b = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
    l = 0.3 * r + 0.59 * g + 0.11 * b
    r, g, b = [int(x * 0.42 + l * 0.58) for x in (r, g, b)]
    r, g, b = int(r * 0.9 + 12), int(g * 0.88 + 10), int(b * 0.82 + 6)
    return '#%02x%02x%02x' % tuple(max(0, min(255, v)) for v in (r, g, b))


def restyle(col, kind='paint'):
    """Kendi stil çizimi olmayan eşyalar için malzeme türüne göre gerçek varyant rengi.
    Doğal: patinalı bakır, sırsız açık toprak, ham meşe, adaçayı/toprak boyalar.
    Renkli: kalaylı bakır, turkuaz sırlı çömlek, mavi boyalı ahşap, canlı (ton döndürülmüş) boyalar.
    Nötr (gri/beyaz/siyah) tonlar ve taş/sıva değişmez."""
    import colorsys
    st = G.auto
    if not st or not isinstance(col, str) or kind == 'none' or G.old:
        return col
    fixed = {'copper': ('#5F9A84', '#D3D7DA'), 'brass': ('#8E7A4C', '#C8CDD2'), 'clay': ('#DDBE98', '#2E8F9A'),
             'iron': ('#6B4F33', '#2F6FA8')}
    if kind in fixed:
        return fixed[kind][st - 1]
    h_ = _hx(col)
    r, g, b = int(h_[0:2], 16) / 255, int(h_[2:4], 16) / 255, int(h_[4:6], 16) / 255

    def blend(target, k):
        t = _hx(target)
        tr, tg, tb = int(t[0:2], 16) / 255, int(t[2:4], 16) / 255, int(t[4:6], 16) / 255
        return '#%02x%02x%02x' % tuple(max(0, min(255, int((a * (1 - k) + c * k) * 255))) for a, c in ((r, tr), (g, tg), (b, tb)))
    if kind == 'stone':   # taş/sıva: Doğal kum taşı, Renkli gül tüf (Kapadokya)
        return blend('#D2A86E', 0.5) if st == 1 else blend('#E8998A', 0.55)
    if kind == 'leaf':    # yaprak: Doğal zeytin, Renkli güz
        return blend('#8C9A4A', 0.4) if st == 1 else blend('#D9822B', 0.5)
    hh, sat, v = colorsys.rgb_to_hsv(r, g, b)
    if kind == 'wood':
        if st == 1:
            hh, sat, v = 0.09, sat * 0.6, min(1.0, v * 1.4 + 0.08)
        else:
            hh, sat, v = 0.57, min(1.0, 0.45 + sat * 0.3), min(1.0, v * 1.15 + 0.05)
    else:
        if v < 0.28:   # çok koyu (pekmez, gölge, ağız içi) değişmez
            return col
        if sat < 0.12:   # nötr (beyaz/krem/gri): Doğal sıcak ten, Renkli gök mavisi
            return blend('#C9A06A', 0.32) if st == 1 else blend('#5FA3D9', 0.34)
        if st == 1:
            hh = 0.25 if (hh < 0.15 or hh > 0.88) else 0.09
            sat, v = sat * 0.55, min(1.0, v * 1.08)
        else:
            hh, sat = (hh + 0.55) % 1.0, min(1.0, sat * 1.3 + 0.1)
    r, g, b = colorsys.hsv_to_rgb(hh, sat, v)
    return '#%02x%02x%02x' % tuple(max(0, min(255, int(c * 255))) for c in (r, g, b))


def shade(h, k):
    h = _hx(h)
    r, g, b = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
    if k >= 1:
        r, g, b = [int(c + (255 - c) * (k - 1)) for c in (r, g, b)]
    else:
        r, g, b = [int(c * k) for c in (r, g, b)]
    return '#%02x%02x%02x' % tuple(max(0, min(255, c)) for c in (r, g, b))


# =============================================================================== malzemeler
def _new(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    return m, nt.nodes, nt.links, nt.nodes['Principled BSDF']


def _cache(key, fn):
    if key not in G.mats:
        G.mats[key] = fn()
    return G.mats[key]


def _tag(m, col=None, img=None, rough=0.7, metal=0.0, emit=0.0, alpha=1.0, rep=(1, 1), transmit=0.0):
    """glTF dışa aktarımı için sade PBR karşılığı (prosedürel düğümler dosyaya taşınmaz)."""
    m['g_col'] = col or ''
    m['g_img'] = img or ''
    m['g_rough'] = float(rough)
    m['g_metal'] = float(metal)
    m['g_emit'] = float(emit)
    m['g_alpha'] = float(alpha)
    m['g_rep'] = list(rep)
    m['g_transmit'] = float(transmit)
    return m


def _noise(N, L, vec_src, scale, detail=6, rough=0.55):
    nz = N.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = scale
    nz.inputs['Detail'].default_value = detail
    nz.inputs['Roughness'].default_value = rough
    L.new(vec_src, nz.inputs['Vector'])
    return nz


def _bump(N, L, b, height_out, strength, dist=0.02):
    bm = N.new('ShaderNodeBump')
    bm.inputs['Strength'].default_value = strength
    bm.inputs['Distance'].default_value = dist
    L.new(height_out, bm.inputs['Height'])
    L.new(bm.outputs['Normal'], b.inputs['Normal'])
    return bm


def _ramp(N, L, fac_out, c0, c1, p0=0.3, p1=0.75):
    r = N.new('ShaderNodeValToRGB')
    r.color_ramp.elements[0].color = c0
    r.color_ramp.elements[1].color = c1
    r.color_ramp.elements[0].position = p0
    r.color_ramp.elements[1].position = p1
    L.new(fac_out, r.inputs['Fac'])
    return r


def _dust(N, L, b, color_out, tc):
    """Eski hâlde üst yüzeylere toz, genel kirlenme."""
    if not G.old:
        L.new(color_out, b.inputs['Base Color'])
        return
    nz = _noise(N, L, tc.outputs['Object'], 2.2, 4)
    mix = N.new('ShaderNodeMix'); mix.data_type = 'RGBA'
    geo = N.new('ShaderNodeNewGeometry')
    sep = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], sep.inputs[0])
    mr = N.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value = 0.3; mr.inputs['From Max'].default_value = 1.0
    mr.inputs['To Min'].default_value = 0.12; mr.inputs['To Max'].default_value = 0.6
    L.new(sep.outputs['Z'], mr.inputs['Value'])
    mul = N.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'
    L.new(mr.outputs['Result'], mul.inputs[0]); L.new(nz.outputs['Fac'], mul.inputs[1])
    mul2 = N.new('ShaderNodeMath'); mul2.operation = 'MULTIPLY'; mul2.inputs[1].default_value = 1.6
    L.new(mul.outputs[0], mul2.inputs[0])
    L.new(mul2.outputs[0], mix.inputs['Factor'])
    L.new(color_out, mix.inputs['A'])
    mix.inputs['B'].default_value = lin('#9C948A')
    L.new(mix.outputs['Result'], b.inputs['Base Color'])


def plaster(col, rough_bump=0.3):
    col = fade(restyle(col, 'stone'))

    def mk():
        m, N, L, b = _new('plaster')
        tc = N.new('ShaderNodeTexCoord')
        nz = _noise(N, L, tc.outputs['Object'], 1.6, 8)
        c0 = lin(col)
        r = _ramp(N, L, nz.outputs['Fac'], tuple(x * 0.86 for x in c0[:3]) + (1,), tuple(min(1, x * 1.04) for x in c0[:3]) + (1,), 0.35, 0.7)
        _dust(N, L, b, r.outputs['Color'], tc)
        n2 = _noise(N, L, tc.outputs['Object'], 22, 10, 0.65)
        _bump(N, L, b, n2.outputs['Fac'], rough_bump * (1.8 if G.old else 1.0), 0.03)
        b.inputs['Roughness'].default_value = 0.92
        return _tag(m, col, rough=0.92)
    return _cache(('plaster', col, rough_bump), mk)


def wood_png(col):
    """glTF için ahşap damar dokusu (256×64, tekrarlanır)."""
    from PIL import Image, ImageDraw
    h = _hx(col)
    p = os.path.join(TEX, f'wood_{h}.png')
    if os.path.exists(p):
        return p
    r0, g0, b0 = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
    rnd = random.Random(int(h, 16))
    im = Image.new('RGB', (256, 64))
    px = im.load()
    for y in range(64):
        ph = rnd.random() * 6
        for x in range(256):
            k = 0.86 + 0.14 * math.sin(x * 0.09 + math.sin(y * 0.35 + ph) * 2.2) + rnd.uniform(-0.03, 0.03)
            px[x, y] = (max(0, min(255, int(r0 * k))), max(0, min(255, int(g0 * k))), max(0, min(255, int(b0 * k))))
    im.save(p)
    return p


def wood(col, grain=1.0, gloss=0.15, axis='x'):
    col = fade(restyle(col, 'wood'))

    def mk():
        m, N, L, b = _new('wood')
        tc = N.new('ShaderNodeTexCoord')
        mp = N.new('ShaderNodeMapping')
        sc = {'x': (0.9, 9.0 * grain, 9.0 * grain), 'y': (9.0 * grain, 0.9, 9.0 * grain), 'z': (9.0 * grain, 9.0 * grain, 0.9)}[axis]
        mp.inputs['Scale'].default_value = sc
        L.new(tc.outputs['Object'], mp.inputs['Vector'])
        wv = N.new('ShaderNodeTexWave'); wv.wave_type = 'RINGS'
        wv.inputs['Scale'].default_value = 0.6; wv.inputs['Distortion'].default_value = 9; wv.inputs['Detail'].default_value = 5
        wv.inputs['Detail Scale'].default_value = 1.5
        L.new(mp.outputs['Vector'], wv.inputs['Vector'])
        c0 = lin(col)
        r = _ramp(N, L, wv.outputs['Fac'], tuple(x * 0.7 for x in c0[:3]) + (1,), tuple(min(1, x * 1.15) for x in c0[:3]) + (1,), 0.2, 0.85)
        nz = _noise(N, L, tc.outputs['Object'], 3, 4)
        mx = N.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs['Factor'].default_value = 0.25
        L.new(r.outputs['Color'], mx.inputs['A']); L.new(nz.outputs['Color'], mx.inputs['B'])
        _dust(N, L, b, mx.outputs['Result'], tc)
        _bump(N, L, b, wv.outputs['Fac'], 0.12, 0.01)
        b.inputs['Roughness'].default_value = 0.5 if not G.old else 0.85
        b.inputs['Coat Weight'].default_value = gloss if not G.old else 0.0
        return _tag(m, col, img=wood_png(col), rough=0.55)
    return _cache(('wood', col, grain, gloss, axis), mk)


def matte(col, rough=0.75, metal=0.0, coat=0.0, sss=0.0, var=0.15, bump=0.08, scale=6.0, kind='paint'):
    col = fade(restyle(col, kind))

    def mk():
        m, N, L, b = _new('matte')
        tc = N.new('ShaderNodeTexCoord')
        rgb = N.new('ShaderNodeRGB'); rgb.outputs[0].default_value = lin(col)
        nz = _noise(N, L, tc.outputs['Object'], scale, 5)
        mr = N.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value = 1 - var; mr.inputs['To Max'].default_value = 1 + var * 0.6
        L.new(nz.outputs['Fac'], mr.inputs['Value'])
        mx = N.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs['Factor'].default_value = 1.0
        cmb = N.new('ShaderNodeCombineColor')
        for s in ('Red', 'Green', 'Blue'):
            L.new(mr.outputs['Result'], cmb.inputs[s])
        L.new(rgb.outputs[0], mx.inputs['A']); L.new(cmb.outputs['Color'], mx.inputs['B'])
        _dust(N, L, b, mx.outputs['Result'], tc)
        n2 = _noise(N, L, tc.outputs['Object'], 40, 6)
        _bump(N, L, b, n2.outputs['Fac'], bump * (1.6 if G.old else 1), 0.01)
        b.inputs['Roughness'].default_value = rough if not G.old else min(1, rough + 0.2)
        b.inputs['Metallic'].default_value = metal if not G.old else metal * 0.4
        b.inputs['Coat Weight'].default_value = coat if not G.old else 0
        if sss:
            b.inputs['Subsurface Weight'].default_value = sss
        return _tag(m, col, rough=rough, metal=metal)
    return _cache(('matte', col, rough, metal, coat, sss, var, bump, scale), mk)


def ceramic(col):
    return matte(col, rough=0.18, coat=0.7, var=0.06, bump=0.02)


def clay(col='#B8693A'):
    if G.auto == 2:   # turkuaz sır: parlak
        return matte(restyle(col, 'clay'), rough=0.2, coat=0.7, var=0.08, bump=0.03, kind='none')
    return matte(col, rough=0.8, var=0.2, bump=0.15, scale=4, kind='clay')


def copper():
    return matte('#C46E3A', rough=0.28 if G.auto != 1 else 0.6, metal=1.0, var=0.25, bump=0.05, kind='copper')


def brass():
    return matte('#D9A23A', rough=0.25, metal=1.0, var=0.12, bump=0.02, kind='brass')


def iron():
    return matte('#3A3836', rough=0.55, metal=0.8, var=0.2, bump=0.1, kind='iron')


def stone(col, bump=0.6, scale=3.0):
    return matte(col, rough=0.95, var=0.28, bump=bump, scale=scale, kind='stone')


def leaf(col):
    col = fade(restyle(col, 'leaf'))

    def mk():
        m, N, L, b = _new('leaf')
        tc = N.new('ShaderNodeTexCoord')
        vo = N.new('ShaderNodeTexVoronoi'); vo.inputs['Scale'].default_value = 9
        L.new(tc.outputs['Object'], vo.inputs['Vector'])
        c0 = lin(col)
        r = _ramp(N, L, vo.outputs['Distance'], tuple(min(1, x * 1.35) for x in c0[:3]) + (1,), tuple(x * 0.55 for x in c0[:3]) + (1,), 0.05, 0.55)
        L.new(r.outputs['Color'], b.inputs['Base Color'])
        _bump(N, L, b, vo.outputs['Distance'], 0.9, 0.05)
        b.inputs['Roughness'].default_value = 0.55
        b.inputs['Subsurface Weight'].default_value = 0.2
        b.inputs['Sheen Weight'].default_value = 0.3
        return _tag(m, col, rough=0.6)
    return _cache(('leaf', col), mk)


def emit(col, strength=8.0):
    def mk():
        m, N, L, b = _new('emit')
        b.inputs['Base Color'].default_value = lin(col)
        b.inputs['Emission Color'].default_value = lin(col)
        b.inputs['Emission Strength'].default_value = strength
        return _tag(m, col, emit=min(strength, 4.0))
    return _cache(('emit', col, strength), mk)


def glow_mat(col='#FF8A3A', strength=3.0, alpha=0.45):
    """Yarı saydam ışıma (yere/duvara vuran ateş ışığı): kenara doğru söner."""
    def mk():
        m, N, L, b = _new('glow')
        b.inputs['Base Color'].default_value = lin(col)
        b.inputs['Emission Color'].default_value = lin(col)
        b.inputs['Emission Strength'].default_value = strength
        tc = N.new('ShaderNodeTexCoord')
        gr = N.new('ShaderNodeTexGradient'); gr.gradient_type = 'SPHERICAL'
        mp = N.new('ShaderNodeMapping'); mp.inputs['Location'].default_value = (-1, -1, 0); mp.inputs['Scale'].default_value = (2, 2, 2)
        L.new(tc.outputs['UV'], mp.inputs['Vector']); L.new(mp.outputs['Vector'], gr.inputs['Vector'])
        mul = N.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = alpha
        L.new(gr.outputs['Fac'], mul.inputs[0]); L.new(mul.outputs[0], b.inputs['Alpha'])
        return m
    return _cache(('glowm', col, strength, alpha), mk)


def glow_floor(x, y, r, col='#FF8A3A', strength=3.0, alpha=0.45, z=0.012):
    o = quad([(x - r, y - r, z), (x + r, y - r, z), (x + r, y + r, z), (x - r, y + r, z)], glow_mat(col, strength, alpha), 'glowfloor', uv='fit')
    o.visible_shadow = False
    return o


def glass(tint='#E6F0F5'):
    def mk():
        m, N, L, b = _new('glass')
        b.inputs['Base Color'].default_value = lin(tint) if not G.old else lin('#9A9C98')
        b.inputs['Transmission Weight'].default_value = 1.0 if not G.old else 0.6
        b.inputs['Roughness'].default_value = 0.04 if not G.old else 0.4
        return _tag(m, tint, rough=0.05, alpha=0.3)
    return _cache(('glass', tint), mk)


def water(col='#4FA3C8'):
    col = fade(col)

    def mk():
        m, N, L, b = _new('water')
        tc = N.new('ShaderNodeTexCoord')
        b.inputs['Base Color'].default_value = lin(col)
        b.inputs['Roughness'].default_value = 0.03
        b.inputs['Transmission Weight'].default_value = 0.35
        b.inputs['Coat Weight'].default_value = 1.0
        nz = _noise(N, L, tc.outputs['Object'], 6, 3)
        _bump(N, L, b, nz.outputs['Fac'], 0.25, 0.02)
        return _tag(m, col, rough=0.05, alpha=0.8)
    return _cache(('water', col), mk)


def kilim_png(name):
    """art/kilims/<ad>.png → saçak/saydam kenarı kırpılmış desen dokusu."""
    from PIL import Image
    out = os.path.join(TEX, name)
    if not os.path.exists(out):
        im = Image.open(os.path.join(KILIM_SRC, name)).convert('RGBA')
        bb = im.split()[3].point(lambda a: 255 if a > 250 else 0).getbbox()
        x0, y0, x1, y1 = bb
        dy = int((y1 - y0) * 0.07)
        im = im.crop((x0 + 2, y0 + dy, x1 - 2, y1 - dy))
        bg = Image.new('RGB', im.size, (180, 60, 46))
        bg.paste(im, mask=im.split()[3])
        bg.save(out)
    return out


def fabric(img=None, col=None, rep=(1, 1), sheen=0.7, rot=0.0, weave=400):
    """Yün dokuma: kilim deseni (img) ya da düz renk + ince dokuma kabartması. UV gerekir (uv_box ile verilir)."""
    col = restyle(col, 'paint') if col else col
    if img and G.auto and not G.old:   # kilim dokusu: stile göre aynı desenin başka renk takımı (<ad>_0/1/2)
        import re as _re
        mm = _re.match(r'(.+)_(\d)\.png$', img)
        if mm:
            cand = f'{mm.group(1)}_{(int(mm.group(2)) + G.auto) % 3}.png'
            if os.path.exists(os.path.join(KILIM_SRC, cand)):
                img = cand
    key = ('fabric', img, fade(col) if col else None, rep, sheen, rot, G.old)

    def mk():
        m, N, L, b = _new('fabric')
        tc = N.new('ShaderNodeTexCoord')
        if img:
            mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (rep[0], rep[1], 1)
            mp.inputs['Rotation'].default_value = (0, 0, rot)
            L.new(tc.outputs['UV'], mp.inputs['Vector'])
            t = N.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(kilim_png(img), check_existing=True)
            t.extension = 'REPEAT'
            L.new(mp.outputs['Vector'], t.inputs['Vector'])
            src = t.outputs['Color']
            if G.old:
                hs = N.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value = 0.35; hs.inputs['Value'].default_value = 0.85
                L.new(src, hs.inputs['Color']); src = hs.outputs['Color']
            _dust(N, L, b, src, tc)
        else:
            rgb = N.new('ShaderNodeRGB'); rgb.outputs[0].default_value = lin(fade(col))
            _dust(N, L, b, rgb.outputs[0], tc)
        ck = N.new('ShaderNodeTexChecker'); ck.inputs['Scale'].default_value = weave
        L.new(tc.outputs['UV'], ck.inputs['Vector'])
        nz = _noise(N, L, tc.outputs['Object'], 30, 4)
        add_ = N.new('ShaderNodeMath'); add_.operation = 'ADD'
        L.new(ck.outputs['Fac'], add_.inputs[0]); L.new(nz.outputs['Fac'], add_.inputs[1])
        _bump(N, L, b, add_.outputs[0], 0.3, 0.004)
        b.inputs['Roughness'].default_value = 0.95
        b.inputs['Sheen Weight'].default_value = sheen
        return _tag(m, fade(col) if col else '#B23A2E', img=kilim_png(img) if img else None, rough=0.95, rep=rep)
    return _cache(key, mk)


def tex_png(path, rep=(1, 1), rough=0.6, coat=0.0, bump=0.05):
    key = ('png', path, rep, rough, coat, G.old)

    def mk():
        m, N, L, b = _new('png')
        tc = N.new('ShaderNodeTexCoord')
        mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (rep[0], rep[1], 1)
        L.new(tc.outputs['UV'], mp.inputs['Vector'])
        t = N.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path, check_existing=True); t.extension = 'REPEAT'
        L.new(mp.outputs['Vector'], t.inputs['Vector'])
        src = t.outputs['Color']
        if G.old:
            hs = N.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value = 0.35; hs.inputs['Value'].default_value = 0.85
            L.new(src, hs.inputs['Color']); src = hs.outputs['Color']
        _dust(N, L, b, src, tc)
        nz = _noise(N, L, tc.outputs['Object'], 25, 5)
        _bump(N, L, b, nz.outputs['Fac'], bump, 0.01)
        b.inputs['Roughness'].default_value = rough
        b.inputs['Coat Weight'].default_value = coat if not G.old else 0
        return _tag(m, '#FFFFFF', img=path, rough=rough, rep=rep)
    return _cache(key, mk)


def cini_png(kind=0):
    """İznik çinisi karosu (PIL ile çizilir): beyaz zemin, kobalt/turkuaz/mercan motif."""
    from PIL import Image, ImageDraw
    p = os.path.join(TEX, f'cini_{kind}.png')
    if os.path.exists(p):
        return p
    S = 256
    im = Image.new('RGB', (S, S), (246, 242, 232))
    d = ImageDraw.Draw(im)
    blue, turq, red, green = (34, 72, 150), (40, 150, 160), (196, 60, 46), (60, 130, 80)
    d.rectangle([0, 0, S - 1, S - 1], outline=blue, width=6)
    c = S // 2
    if kind == 0:   # karanfil-lale yıldızı
        for a in range(8):
            t = a * math.pi / 4
            x, y = c + math.cos(t) * 70, c + math.sin(t) * 70
            d.ellipse([x - 22, y - 22, x + 22, y + 22], fill=blue if a % 2 else turq)
            d.ellipse([x - 8, y - 8, x + 8, y + 8], fill=(246, 242, 232))
        d.ellipse([c - 36, c - 36, c + 36, c + 36], fill=red)
        d.ellipse([c - 16, c - 16, c + 16, c + 16], fill=(246, 242, 232))
        for cx_, cy_ in ((0, 0), (S, 0), (0, S), (S, S)):
            d.pieslice([cx_ - 50, cy_ - 50, cx_ + 50, cy_ + 50], 0, 360, fill=blue)
    else:           # rumi geçme
        for k in range(4):
            t = k * math.pi / 2 + math.pi / 4
            x, y = c + math.cos(t) * 60, c + math.sin(t) * 60
            d.polygon([(c, c), (x + 30 * math.cos(t + 1.2), y + 30 * math.sin(t + 1.2)), (x, y),
                       (x + 30 * math.cos(t - 1.2), y + 30 * math.sin(t - 1.2))], fill=blue)
            d.ellipse([x - 14, y - 14, x + 14, y + 14], fill=green if k % 2 else red)
        d.ellipse([c - 20, c - 20, c + 20, c + 20], fill=turq)
    im.save(p)
    return p


def cini(kind=0, rep=(1, 1)):
    return tex_png(cini_png(kind), rep, rough=0.12, coat=0.8, bump=0.01)


# =============================================================================== geometri
def _obj(name, me, m):
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if m is not None:
        me.materials.append(m)
    return reg(o)


def _bm_obj(name, bm, m, smooth=False):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    return _obj(name, me, m)


def uv_project(o, mode='box', scale=1.0):
    """Basit izdüşüm UV: 'box' yüz normaline göre, 'top' xy, 'front' xz, 'side' yz, 'fit' üst yüz 0..1."""
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new()
    uv = me.uv_layers.active.data
    vs = me.vertices
    if mode == 'fit':
        xs = [v.co.x for v in vs]; ys = [v.co.y for v in vs]; zs = [v.co.z for v in vs]
        x0, x1, y0, y1, z0, z1 = min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)
    for p in me.polygons:
        n = p.normal
        for li in p.loop_indices:
            co = vs[me.loops[li].vertex_index].co
            if mode == 'fit':
                if abs(n.z) > 0.6:
                    uv[li].uv = ((co.x - x0) / max(1e-6, x1 - x0), (co.y - y0) / max(1e-6, y1 - y0))
                elif abs(n.x) > abs(n.y):
                    uv[li].uv = ((co.y - y0) / max(1e-6, y1 - y0), (co.z - z0) / max(1e-6, z1 - z0))
                else:
                    uv[li].uv = ((co.x - x0) / max(1e-6, x1 - x0), (co.z - z0) / max(1e-6, z1 - z0))
            elif mode == 'top' or (mode == 'box' and abs(n.z) >= max(abs(n.x), abs(n.y))):
                uv[li].uv = (co.x * scale, co.y * scale)
            elif mode == 'side' or (mode == 'box' and abs(n.x) >= abs(n.y)):
                uv[li].uv = (co.y * scale, co.z * scale)
            else:
                uv[li].uv = (co.x * scale, co.z * scale)
    return o


def box(x, y, z, w, d, h, m, bevel=0.02, seg=2, name='box', uv=None, rot=None, pivot=None):
    """(x,y,z) en küçük köşe; w→x, d→y, h→z."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((x + w / 2, y + d / 2, z + h / 2)) @ Matrix.Diagonal((w, d, h, 1)))
    o = _bm_obj(name, bm, m)
    if uv:
        uv_project(o, uv)
    if bevel:
        bv = o.modifiers.new('bv', 'BEVEL'); bv.width = min(bevel, w * 0.45, d * 0.45, h * 0.45); bv.segments = seg
        bv.limit_method = 'ANGLE'
    if rot:
        rotate(o, rot, pivot or (x + w / 2, y + d / 2, z))
    return o


def rotate(o, rot_deg, pivot):
    p = Vector(pivot)
    R = Matrix.Rotation(math.radians(rot_deg[2]), 4, 'Z') @ Matrix.Rotation(math.radians(rot_deg[1]), 4, 'Y') @ Matrix.Rotation(math.radians(rot_deg[0]), 4, 'X')
    o.matrix_world = Matrix.Translation(p) @ R @ Matrix.Translation(-p) @ o.matrix_world
    return o


def frustum(cx, cy, z, w, d, h, tw, td, m, name='frustum', bevel=0.03, back_flat=None):
    """Kesik piramit (davlumbaz, baca): taban w×d, tepe tw×td, merkez (cx,cy). back_flat='y0': arka yüz duvara yaslı (dik)."""
    bm = bmesh.new()
    def rect(zz, ww, dd):
        if back_flat == 'y0':
            y0 = cy - d / 2
            return [bm.verts.new(p) for p in ((cx - ww / 2, y0, zz), (cx + ww / 2, y0, zz), (cx + ww / 2, y0 + dd, zz), (cx - ww / 2, y0 + dd, zz))]
        return [bm.verts.new(p) for p in ((cx - ww / 2, cy - dd / 2, zz), (cx + ww / 2, cy - dd / 2, zz), (cx + ww / 2, cy + dd / 2, zz), (cx - ww / 2, cy + dd / 2, zz))]
    a, b = rect(z, w, d), rect(z + h, tw, td)
    bm.faces.new(list(reversed(a)))
    bm.faces.new(b)
    for i in range(4):
        bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
    o = _bm_obj(name, bm, m)
    if bevel:
        bv = o.modifiers.new('bv', 'BEVEL'); bv.width = bevel; bv.segments = 3; bv.limit_method = 'ANGLE'
    return o


def soft(x, y, z, w, d, h, m, r=0.12, puff=0.0, uv='fit', name='soft'):
    """Yumuşak minder/yastık/kumaş kütle."""
    r = min(r, w * 0.45, d * 0.45, h * 0.45)
    o = box(x, y, z, w, d, h, m, bevel=r, seg=6, name=name, uv=uv)
    for p in o.data.polygons:
        p.use_smooth = True
    if puff:
        o.modifiers.new('wn', 'WEIGHTED_NORMAL')
        c = o.modifiers.new('cast', 'CAST'); c.factor = puff; c.cast_type = 'SPHERE'
        sub = o.modifiers.new('sub', 'SUBSURF'); sub.levels = 1; sub.render_levels = 2
    return o


def lathe(cx, cy, z0, prof, m, segs=40, name='lathe', smooth=True, cap_top=True, cap_bot=True, scale_y=1.0):
    """Dönel gövde: prof = [(yarıçap, z), ...] alttan üste. Testi, kazan, sütun, semaver, fincan…"""
    bm = bmesh.new()
    rings = []
    for r, zz in prof:
        ring = []
        for s in range(segs):
            a = s / segs * math.tau
            ring.append(bm.verts.new((cx + math.cos(a) * r, cy + math.sin(a) * r * scale_y, z0 + zz)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for s in range(segs):
            bm.faces.new((rings[i][s], rings[i][(s + 1) % segs], rings[i + 1][(s + 1) % segs], rings[i + 1][s]))
    if cap_bot and prof[0][0] > 1e-4:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top and prof[-1][0] > 1e-4:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _bm_obj(name, bm, m, smooth)


def cyl(cx, cy, z0, r, h, m, segs=32, name='cyl', bevel=0.0):
    o = lathe(cx, cy, z0, [(r, 0), (r, h)], m, segs, name, smooth=False)
    for p in o.data.polygons:
        p.use_smooth = abs(p.normal.z) < 0.5
    if bevel:
        bv = o.modifiers.new('bv', 'BEVEL'); bv.width = bevel; bv.segments = 2; bv.limit_method = 'ANGLE'
    return o


def cyl_axis(p0, p1, r, m, segs=16, name='rod'):
    """İki nokta arasında silindir (çubuk, dal, kiriş)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    L = d.length
    o = lathe(0, 0, 0, [(r, 0), (r, L)], m, segs, name)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(p0) @ q.to_matrix().to_4x4()
    return o


def sphere(c, rad, m, segs=24, name='sph', jitter=0.0, seed=1):
    rx, ry, rz = (rad, rad, rad) if not isinstance(rad, (tuple, list)) else rad
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=max(6, segs // 2), radius=1.0,
                              matrix=Matrix.Translation(c) @ Matrix.Diagonal((rx, ry, rz, 1)))
    if jitter:
        rnd = random.Random(seed)
        cc = Vector(c)
        for v in bm.verts:
            n = (v.co - cc).normalized()
            v.co += n * (rnd.random() - 0.5) * jitter
    return _bm_obj(name, bm, m, True)


def torus(c, R, r, m, axis='z', segs=32, name='torus'):
    bm = bmesh.new()
    rings = []
    for i in range(segs):
        a = i / segs * math.tau
        ring = []
        for j in range(12):
            b = j / 12 * math.tau
            p = Vector(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b)))
            if axis == 'x':
                p = Vector((p.z, p.x, p.y))
            elif axis == 'y':
                p = Vector((p.x, p.z, p.y))
            ring.append(bm.verts.new(Vector(c) + p))
        rings.append(ring)
    for i in range(segs):
        for j in range(12):
            bm.faces.new((rings[i][j], rings[(i + 1) % segs][j], rings[(i + 1) % segs][(j + 1) % 12], rings[i][(j + 1) % 12]))
    return _bm_obj(name, bm, m, True)


def quad(pts, m, name='quad', uv='fit'):
    bm = bmesh.new()
    bm.faces.new([bm.verts.new(p) for p in pts])
    o = _bm_obj(name, bm, m)
    if uv:
        uv_project(o, uv)
    return o


def wall_panel(side, a, z, w, h, m, off=0.02, thick=0.0, name='panel', uv='fit'):
    """Duvar üstünde dikdörtgen: side 'L' (x=off, y=a..a+w) ya da 'R' (y=off, x=a..a+w). thick>0 ise kalınlıklı."""
    if thick:
        if side == 'L':
            return box(off, a, z, thick, w, h, m, bevel=min(0.02, thick * 0.4), name=name, uv=uv)
        return box(a, off, z, w, thick, h, m, bevel=min(0.02, thick * 0.4), name=name, uv=uv)
    if side == 'L':
        return quad([(off, a, z), (off, a + w, z), (off, a + w, z + h), (off, a, z + h)], m, name, uv)
    return quad([(a, off, z), (a + w, off, z), (a + w, off, z + h), (a, off, z + h)], m, name, uv)


def floor_quad(x, y, w, d, m, z=0.005, name='fq', uv='fit'):
    return quad([(x, y, z), (x + w, y, z), (x + w, y + d, z), (x, y + d, z)], m, name, uv)


def cloth(side, a, z, w, h, m, folds=5, depth=0.07, off=0.15, gather=0.0, name='cloth'):
    """Dökümlü kumaş (perde, örtü): duvara paralel, kıvrımlı. gather>0: alt uç içe toplanır."""
    bm = bmesh.new()
    cols, rows = 40, 16
    vs = []
    for r in range(rows + 1):
        t = r / rows
        row = []
        for c in range(cols + 1):
            u = c / cols
            k = 1 - gather * (1 - t) * 0.5
            along = a + (u - 0.5) * w * k + w * 0.5
            out = off + math.sin(u * math.pi * folds * 2) * depth * (0.6 + 0.4 * (1 - t))
            zz = z + t * h
            row.append(bm.verts.new((out, along, zz) if side == 'L' else (along, out, zz)))
        vs.append(row)
    for r in range(rows):
        for c in range(cols):
            bm.faces.new((vs[r][c], vs[r][c + 1], vs[r + 1][c + 1], vs[r + 1][c]))
    o = _bm_obj(name, bm, m, True)
    uv_project(o, 'fit')
    so = o.modifiers.new('sol', 'SOLIDIFY'); so.thickness = 0.02
    return o


def tube(points, r, m, segs=10, name='tube', taper=None):
    """Nokta dizisi boyunca boru (dal, asma, zincir, saman, kulp)."""
    pts = [Vector(p) for p in points]
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        a = t.orthogonal().normalized()
        b = t.cross(a).normalized()
        rr = r * (1 - (taper or 0) * i / max(1, len(pts) - 1))
        rings.append([bm.verts.new(p + (a * math.cos(s / segs * math.tau) + b * math.sin(s / segs * math.tau)) * rr) for s in range(segs)])
    for i in range(len(rings) - 1):
        for s in range(segs):
            bm.faces.new((rings[i][s], rings[i][(s + 1) % segs], rings[i + 1][(s + 1) % segs], rings[i + 1][s]))
    return _bm_obj(name, bm, m, True)


def foliage(x, y, z, r, col, n=9, spread=None, seed=1, flowers=None, flat=0.85, name='leaves'):
    """Yaprak kümesi: düzensiz, yaprak dokulu toplar + istenirse üstte çiçekler."""
    rnd = random.Random(seed)
    spread = spread if spread is not None else r * 0.9
    out = []
    for i in range(n):
        a = rnd.random() * math.tau
        rr = math.sqrt(rnd.random()) * spread
        dz = (rnd.random() - 0.35) * spread * flat
        k = 0.75 + rnd.random() * 0.45
        c = shade(col, 0.75 + rnd.random() * 0.45)
        out.append(sphere((x + math.cos(a) * rr, y + math.sin(a) * rr, z + dz), (r * k, r * k, r * k * 0.9), leaf(c), 14,
                          name, jitter=r * 0.35, seed=seed * 31 + i))
    if flowers:
        fm = matte(flowers, rough=0.5, sss=0.2, var=0.1)
        cm = matte('#F2C94C', rough=0.5)
        for i in range(int(n * 2.2)):
            a = rnd.random() * math.tau
            el = rnd.uniform(-0.1, 1.2)
            rr = spread + r * 0.85
            p = (x + math.cos(a) * math.cos(el) * rr, y + math.sin(a) * math.cos(el) * rr, z + math.sin(el) * rr * flat + r * 0.2)
            for j in range(5):   # beş taç yaprak
                b = j / 5 * math.tau
                sphere((p[0] + math.cos(b) * 0.06, p[1] + math.sin(b) * 0.06, p[2]), (0.055, 0.055, 0.03), fm, 8, 'petal')
            sphere(p, 0.03, cm, 6, 'pistil')
    return out


def tree(x, y, h, col='#5E8A36', seed=3, kind='round', trunk='#6B4426'):
    """Ağaç: kavisli gövde + dallar + yaprak kümeleri. kind: round | poplar | cypress | walnut | plane | fruit."""
    rnd = random.Random(seed)
    bark = matte(trunk, rough=0.95, var=0.35, bump=0.6, scale=8, kind='none')   # gövde boyanmaz; varyant yaprakta
    if kind in ('poplar', 'cypress'):
        th = h * 0.22
        tube([(x, y, 0), (x + 0.03, y, th * 0.5), (x, y + 0.02, th)], 0.1, bark, 8, taper=0.3)
        n = 9 if kind == 'poplar' else 12
        for k in range(n):
            t = k / (n - 1)
            zz = th + t * (h - th)
            rr = (0.42 if kind == 'poplar' else 0.36) * (1 - t * 0.75) + 0.08
            sphere((x + rnd.uniform(-0.05, 0.05), y + rnd.uniform(-0.05, 0.05), zz), (rr, rr, 0.45 if kind == 'poplar' else 0.38),
                   leaf(shade(col, 0.8 + rnd.random() * 0.35)), 14, 'crown', jitter=rr * 0.4, seed=seed + k)
        return
    th = h * (0.55 if kind != 'walnut' else 0.45)
    bend = rnd.uniform(-0.15, 0.15)
    tube([(x, y, 0), (x + bend * 0.5, y, th * 0.4), (x + bend, y + bend * 0.5, th * 0.8), (x + bend, y + bend * 0.4, th)],
         0.22 if kind != 'fruit' else 0.15, bark, 10, taper=0.35)
    tops = []
    for b in range(4 if kind != 'fruit' else 3):
        a = b / 4 * math.tau + rnd.uniform(-0.4, 0.4)
        L = rnd.uniform(0.7, 1.2) * (1.3 if kind in ('walnut', 'plane') else 1)
        p1 = (x + bend + math.cos(a) * L, y + bend * 0.4 + math.sin(a) * L, th + rnd.uniform(0.6, 1.1))
        tube([(x + bend, y + bend * 0.4, th * 0.85), ((x + bend + p1[0]) / 2, (y + p1[1]) / 2, th + 0.3), p1], 0.08, bark, 8, taper=0.6)
        tops.append(p1)
    R = {'round': 0.62, 'walnut': 0.78, 'plane': 0.85, 'fruit': 0.5}.get(kind, 0.62)
    cz = th + (h - th) * 0.55
    foliage(x + bend, y, cz, R, col, 14 if kind != 'fruit' else 10, R * 1.15, seed, flat=0.7, name='crown')
    for i, p in enumerate(tops):
        foliage(p[0], p[1], p[2] + 0.2, R * 0.8, col, 4, R * 0.5, seed + 7 * i, flat=0.6, name='crown')
    if kind == 'fruit':
        fm = matte('#D9452E', rough=0.35, coat=0.4)
        for i in range(14):
            a = rnd.random() * math.tau
            sphere((x + math.cos(a) * R * 1.2, y + math.sin(a) * R * 1.2, cz + rnd.uniform(-0.3, 0.5)), 0.09, fm, 10, 'fruit')


def flame(x, y, z, k=1.0, name='flame'):
    """Ateş: iç içe ışıyan alev dilleri + sıcak nokta ışığı (gerçek aydınlatma)."""
    cols = [('#E85D2C', 1.0, 0.0), ('#F28C28', 0.8, 0.12), ('#FFD166', 0.55, -0.1)]
    out = []
    for i, (c, s, dx) in enumerate(cols):
        h = 0.75 * k * s
        prof = [(0.0, 0), (0.18 * k * s, 0.08 * h), (0.2 * k * s, 0.3 * h), (0.12 * k * s, 0.65 * h), (0.0, h)]
        out.append(lathe(x + dx * k, y - dx * k * 0.5, z, prof, emit(c, 10 + 6 * i), 16, name))
    if not G.old:
        l = bpy.data.lights.new('fire', 'POINT'); l.energy = 140 * k * k; l.color = (1, 0.6, 0.28); l.shadow_soft_size = 0.2
        lo = bpy.data.objects.new('fireL', l); bpy.context.scene.collection.objects.link(lo); lo.location = (x, y, z + 0.45 * k)
        reg(lo)
    return out


def point_light(x, y, z, energy=60, col=(1, 0.75, 0.45), size=0.15):
    if G.old:
        return None
    l = bpy.data.lights.new('pl', 'POINT'); l.energy = energy; l.color = col; l.shadow_soft_size = size
    lo = bpy.data.objects.new('pl', l); bpy.context.scene.collection.objects.link(lo); lo.location = (x, y, z)
    return reg(lo)


def logs(x, y, z, n=3, L=0.9, r=0.11, ang=0.0):
    bark = matte('#5E3A22', rough=0.95, var=0.3, bump=0.5)
    cut = matte('#C9A06A', rough=0.8)
    for i in range(n):
        a = math.radians(ang + (i - n / 2) * 25)
        p0 = (x - math.cos(a) * L / 2, y - math.sin(a) * L / 2, z + r + (i % 2) * r * 1.4)
        p1 = (x + math.cos(a) * L / 2, y + math.sin(a) * L / 2, z + r + (i % 2) * r * 1.4)
        cyl_axis(p0, p1, r, bark, 12, 'log')
        sphere(p1, (r * 0.98, r * 0.98, r * 0.98), cut, 10, 'logend')


def grass_tufts(x0, y0, x1, y1, n, col='#6E9A3A', seed=4, h=0.25):
    """Çimen öbekleri: ince yaprak demetleri (zemine gerçek doku)."""
    rnd = random.Random(seed)
    lm = leaf(col)
    bm = bmesh.new()
    for i in range(n):
        x, y = rnd.uniform(x0, x1), rnd.uniform(y0, y1)
        for j in range(6):
            a = rnd.random() * math.tau
            hh = h * rnd.uniform(0.6, 1.3)
            lean = rnd.uniform(0.04, 0.12)
            p0 = Vector((x + math.cos(a) * 0.03, y + math.sin(a) * 0.03, 0))
            tip = Vector((x + math.cos(a) * lean, y + math.sin(a) * lean, hh))
            side = Vector((-math.sin(a), math.cos(a), 0)) * 0.018
            v = [bm.verts.new(p0 - side), bm.verts.new(p0 + side), bm.verts.new(tip)]
            bm.faces.new(v)
    return _bm_obj('grass', bm, lm, True)


def pebbles(x0, y0, x1, y1, n, col='#A8A090', seed=5, size=0.18):
    rnd = random.Random(seed)
    for i in range(n):
        s = size * rnd.uniform(0.5, 1.3)
        sphere((rnd.uniform(x0, x1), rnd.uniform(y0, y1), s * 0.2), (s, s * rnd.uniform(0.6, 1), s * 0.45),
               stone(shade(col, rnd.uniform(0.85, 1.15))), 10, 'pebble', jitter=s * 0.3, seed=seed + i)


def kilim_rug(x, y, w, d, img, z=0.0, thick=0.035, fringe=True, rot=0.0):
    """Gerçek kilim: dokuma doku + kenar saçakları."""
    o = box(x, y, z, w, d, thick, fabric(img), bevel=0.01, name='rug')
    uv_project(o, 'fit')
    if fringe:
        fm = matte('#EDE3CF', rough=0.9)
        for edge in (x - 0.12, x + w):
            for k in range(int(d / 0.09)):
                box(edge, y + 0.04 + k * 0.09, z, 0.12, 0.025, 0.012, fm, bevel=0, name='fringe')
    return o


def stone_wall_blocks(x0, y0, x1, y1, z0, h, col='#C9BBA3', seed=6, course=0.42, depth=0.3):
    """Taş duvar: tek tek yontulmuş taş bloklar (x0,y0)→(x1,y1) doğrultusunda."""
    rnd = random.Random(seed)
    L = math.hypot(x1 - x0, y1 - y0)
    ux, uy = (x1 - x0) / L, (y1 - y0) / L
    z = z0
    row = 0
    while z < z0 + h - 0.05:
        ch = min(course * rnd.uniform(0.85, 1.15), z0 + h - z)
        t = -rnd.uniform(0, 0.5) if row % 2 else 0
        while t < L:
            bw = min(rnd.uniform(0.5, 0.95), L - max(t, 0))
            if bw <= 0.05:
                break
            tt = max(t, 0)
            c = shade(col, rnd.uniform(0.85, 1.12))
            bx, by = x0 + ux * tt, y0 + uy * tt
            if abs(ux) > abs(uy):
                box(bx, by - depth / 2, z, bw - 0.03, depth + rnd.uniform(-0.03, 0.03), ch - 0.03, stone(c), bevel=0.05, seg=2, name='stone')
            else:
                box(bx - depth / 2, by, z, depth + rnd.uniform(-0.03, 0.03), bw - 0.03, ch - 0.03, stone(c), bevel=0.05, seg=2, name='stone')
            t = tt + bw
        z += ch
        row += 1
