"""Yayla Evi: oba (çadır), ahır, ocak başı, çayır, kaynak — el yapımı eşyalar."""
import math, random
from .lib import *  # noqa: F401,F403
from . import lib as Lb
from .shells import K, L_, SAF, Z, CR, WALL, N
from .bag import barn_door


# =============================================================================== oba
def tent(s=0):
    """Kara çadır (keçi kılı): direkler, gergin dokuma örtü, ip ve kazıklar, açık ön kapı."""
    x, y, w, d = 1.5, 1.5, 5.5, 4.5
    pw = wood('#5a3a22', axis='z')
    for (px, py) in ((x, y), (x + w, y), (x, y + d), (x + w, y + d), (x, y + d / 2), (x + w, y + d / 2)):
        box(px - 0.08, py - 0.08, 0, 0.16, 0.16, 2.4 if py != y + d / 2 else 3.6, pw, bevel=0.02, name='pole')
    hair = matte('#2E2622', rough=0.95, bump=0.9, scale=35)
    stripe = matte('#4A3E36', rough=0.95, bump=0.9, scale=35)
    bm = Lb.bmesh.new()
    cols, rows = 24, 12
    vs = []
    for r in range(rows + 1):   # sağ ve sol eğimli örtü, kumaş sarkması
        t = r / rows
        yy = y - 0.2 + t * (d + 0.4)
        row = []
        for c in range(cols + 1):
            u = c / cols
            xx = x - 0.2 + u * (w + 0.4)
            ridge = 1 - abs(t - 0.5) * 2
            zz = 2.3 + ridge * 1.3 - math.sin(u * math.pi * 4) ** 2 * 0.06
            row.append(bm.verts.new((xx, yy, zz)))
        vs.append(row)
    for r in range(rows):
        for c in range(cols):
            bm.faces.new((vs[r][c], vs[r][c + 1], vs[r + 1][c + 1], vs[r + 1][c]))
    o = Lb._bm_obj('tentroof', bm, hair, True)
    o.modifiers.new('sol', 'SOLIDIFY').thickness = 0.04
    for k in range(5):   # açık şeritler
        box(x - 0.2 + k * 1.35, y - 0.25, 2.25, 0.12, d + 0.5, 0.02, stripe, bevel=0, name='stripe')
    # yan duvarlar (perde)
    for (pts, nm) in (([(x + w, y, 0.0), (x + w, y + d, 0.0), (x + w, y + d, 2.3), (x + w, y, 2.3)], 'sideR'),
                      ([(x, y, 0.0), (x + w, y, 0.0), (x + w, y, 2.3), (x, y, 2.3)], 'back')):
        quad(pts, hair, nm)
    # ön: yarı açık kapı kanatları + kamış çit
    reed = matte('#C9A86A', rough=0.9, bump=0.5, scale=30)
    for k in range(30):
        t = x + 0.1 + k * 0.18
        if x + 2.0 < t < x + 3.5:
            continue
        cyl_axis((t, y + d + 0.02, 0), (t, y + d + 0.02, 1.4), 0.03, reed, 5, 'reed')
    cyl_axis((x, y + d + 0.05, 1.0), (x + w, y + d + 0.05, 1.0), 0.015, matte('#8a2a2a'), 4, 'tie')
    rope = matte('#B8955E', rough=0.9)
    for (px, py, gx, gy) in ((x, y, x - 0.9, y - 0.9), (x + w, y, x + w + 0.9, y - 0.9), (x + w, y + d, x + w + 0.9, y + d + 0.6)):
        cyl_axis((px, py, 2.4), (gx, gy, 0.1), 0.012, rope, 4, 'guy')
        box(gx - 0.04, gy - 0.04, 0, 0.08, 0.08, 0.25, wood('#6B4426'), bevel=0.01, name='peg')


def felts(s=0):
    imgs = [['yildiz_0.png', 'akrep_2.png', 'muska_2.png'], ['suyolu_1.png', 'goz_1.png', 'pitrak_2.png'], ['kocboynuzu_2.png', 'nar_0.png', 'sacbagi_1.png']][s]
    for i in range(3):
        x = 2.0 + i * 1.6
        kilim_rug(x, 6.6, 1.4, 2.4, imgs[i], z=0.0, thick=0.05)


def tent_kilim(s=0):
    x, y = 2.3, 6.08
    o = box(x, y, 0.7, 3.8, 0.04, 1.6, fabric('hayatagaci_1.png'), bevel=0.005, name='kilim')
    uv_project(o, 'fit')
    cyl_axis((x - 0.1, y + 0.05, 2.33), (x + 3.9, y + 0.05, 2.33), 0.035, wood('#6B4426'), 10, 'rod')


def cradle(s=0):
    """Üç ayaklı sırıktan sarkan ahşap beşik (yörük salıncağı)."""
    x, y = 8.3, 7.6
    apex = (x, y, 3.4)
    pw = wood('#6B4426')
    for dx, dy in ((-0.9, -0.6), (0.8, -0.6), (0.0, 0.9)):
        cyl_axis((x + dx, y + dy, 0), apex, 0.05, pw, 10, 'leg')
    rope = matte('#D8C8A6', rough=0.9)
    for dx in (-0.45, 0.45):
        cyl_axis(apex, (x + dx, y, 2.0), 0.012, rope, 4, 'rope')
    bw = wood('#B8955E', grain=1.3)
    box(x - 0.6, y - 0.35, 1.5, 1.2, 0.06, 0.5, bw, bevel=0.02, name='side')
    box(x - 0.6, y + 0.29, 1.5, 1.2, 0.06, 0.5, bw, bevel=0.02, name='side')
    box(x - 0.6, y - 0.35, 1.45, 1.2, 0.7, 0.06, bw, bevel=0.02, name='bottom')
    for dx in (-0.6, 0.54):
        lathe(x + dx + 0.03, y, 1.45, [(0.35, 0), (0.35, 0.55)], bw, 4, 'end', scale_y=1.0)
    o = soft(x - 0.55, y - 0.3, 1.52, 1.1, 0.6, 0.3, fabric('kurtizi_0.png'), r=0.1, puff=0.2)
    cyl_axis((x - 0.6, y, 2.0), (x + 0.6, y, 2.0), 0.03, pw, 8, 'bar')
    for k in range(3):   # nazar boncuğu, püskül
        sphere((x - 0.3 + k * 0.3, y + 0.33, 1.85), 0.05, ceramic('#1E4F9A'), 10, 'bead')


# =============================================================================== ahır
def ahir_door(s=0):
    barn_door(s, x0=3.2)


def feeders(s=0):
    rnd = random.Random(3)
    hay = matte('#E0C46A', rough=0.9, bump=0.8, scale=50)
    for i in range(3):
        y = 2.0 + i * 2.4
        w = wood('#8A5A32', grain=1.2)
        box(0.4, y, 0.4, 0.9, 2.0, 0.08, w, bevel=0.02, name='floor')
        for (xx, dd) in ((0.4, 0.08), (1.22, 0.08)):
            box(xx, y, 0.4, dd, 2.0, 0.45, w, bevel=0.02, name='side')
        for dy in (0.05, 1.85):
            box(0.4, y + dy, 0, 0.9, 0.1, 0.9, w, bevel=0.02, name='end')
        for k in range(10):   # V şeklinde çıtalar
            cyl_axis((0.45, y + 0.1 + k * 0.2, 0.85), (1.25, y + 0.1 + k * 0.2, 1.4), 0.025, w, 6, 'rack')
        for k in range(40):
            yy = y + 0.1 + rnd.random() * 1.8
            cyl_axis((rnd.uniform(0.5, 1.2), yy, rnd.uniform(0.5, 0.9)), (rnd.uniform(0.5, 1.2), yy + rnd.uniform(-0.2, 0.2), rnd.uniform(0.7, 1.1)),
                     0.012, hay, 4, 'hay')


def hay(s=0):
    x, y = 7.0, 0.5
    rnd = random.Random(4)
    for k in range(3):
        o = soft(x + k * 0.1, y - k * 0.1, k * 0.78, 2.4 - k * 0.3, 1.6 - k * 0.2, 0.8, matte('#D9B85A', rough=0.95, bump=1.2, scale=60), r=0.12)
        for j in range(2):   # balya ipleri
            box(x + k * 0.1 + 0.5 + j * (1.1 - k * 0.15), y - k * 0.1 - 0.02, k * 0.78 - 0.01, 0.04, 1.64 - k * 0.2, 0.82, matte('#8A6A3A'), bevel=0, name='twine')
    straw = matte('#C9A84A', rough=0.9)
    for k in range(60):   # dağılmış saman
        px, py = x + rnd.uniform(-0.4, 2.8), y + rnd.uniform(1.5, 2.6)
        a = rnd.random() * math.pi
        cyl_axis((px, py, 0.02), (px + math.cos(a) * 0.3, py + math.sin(a) * 0.3, 0.03), 0.01, straw, 4, 'straw')
    cyl_axis((x + 2.6, y + 1.8, 0), (x + 2.2, y + 1.2, 2.2), 0.03, wood('#8A5A32'), 8, 'pitchfork')


def sheep(s=0):
    bell = [brass(), copper(), iron()][s]
    wool = matte('#F3EEE4', rough=0.95, bump=1.4, scale=30, sss=0.1)
    face = matte('#3a3330', rough=0.8)
    for i, (x, y) in enumerate(((4.4, 5.0), (6.2, 6.4), (4.0, 7.4))):
        for k in range(4):
            lx, ly = x - 0.35 + (k % 2) * 0.6, y - 0.2 + (k // 2) * 0.4
            cyl_axis((lx, ly, 0), (lx, ly, 0.55), 0.05, face, 8, 'leg')
        for k in range(9):   # kabarık yün öbekleri
            a = k / 9 * math.tau
            sphere((x + math.cos(a) * 0.38, y + math.sin(a) * 0.22, 0.95 + math.sin(a * 2) * 0.05), 0.28, wool, 16, 'wool', jitter=0.08, seed=i * 9 + k)
        sphere((x, y, 1.05), (0.55, 0.35, 0.32), wool, 20, 'body', jitter=0.1, seed=i)
        sphere((x + 0.62, y - 0.05, 1.15), (0.2, 0.15, 0.2), face, 16, 'head')
        for dy in (-0.14, 0.14):
            sphere((x + 0.58, y - 0.05 + dy, 1.25), (0.1, 0.04, 0.05), face, 8, 'ear')
            sphere((x + 0.78, y - 0.05 + dy * 0.4, 1.22), 0.025, matte('#111', rough=0.2), 6, 'eye')
        lathe(x + 0.5, y - 0.05, 0.7, [(0.0, 0), (0.08, 0.02), (0.06, 0.16), (0.03, 0.2)], bell, 16, 'bell')


# =============================================================================== ocak başı
def hearth_stones(s=0):
    x, y = 5.0, 5.0
    rnd = random.Random(5)
    for k in range(12):
        a = k / 12 * math.tau
        sphere((x + math.cos(a) * 1.2, y + math.sin(a) * 1.2, 0.18), (0.28, 0.24, 0.22), stone(shade('#9C8D78', rnd.uniform(0.8, 1.1))), 12, 'stone',
               jitter=0.1, seed=k)
    box(x - 0.9, y - 0.9, 0, 1.8, 1.8, 0.02, matte('#3a3430', rough=1), bevel=0, name='ash')
    logs(x, y, 0.02, 4, 1.1, 0.09, ang=20)
    flame(x, y, 0.15, 1.1)
    for k in range(6):   # kor
        sphere((x + rnd.uniform(-0.5, 0.5), y + rnd.uniform(-0.5, 0.5), 0.05), 0.07, emit('#FF6A20', 4), 8, 'ember')


def sac(s=0):
    x, y = 5.0, 5.0
    for a in (0, 2.1, 4.2):   # üç ayak (sacayağı)
        cyl_axis((x + math.cos(a) * 0.9, y + math.sin(a) * 0.9, 0), (x + math.cos(a) * 0.6, y + math.sin(a) * 0.6, 0.62), 0.035, iron(), 8, 'leg')
    lathe(x, y, 0.62, [(0.0, 0.1), (0.6, 0.06), (1.05, 0.0), (1.08, 0.02)], iron(), 48, 'sac')
    for k in range(3):   # yufka
        lathe(x + 0.05 * k, y, 0.72 + k * 0.015, [(0.0, 0.02), (0.6, 0.0), (0.62, 0.005)], matte('#E8C79A', rough=0.85, bump=0.4), 40, 'yufka')
    for k in range(4):
        sphere((x + 0.2 * (k - 1.5), y + 0.15, 0.77), (0.07, 0.06, 0.008), matte('#9A6A3A'), 8, 'toast')
    cyl_axis((x + 1.3, y + 0.5, 0.0), (x + 0.4, y + 0.9, 0.9), 0.015, wood('#8A5A32'), 6, 'oklava')


def churn(s=0):
    x, y = 7.8, 3.0
    pw = wood('#7C4E2A', axis='z')
    for dx in (-0.7, 0.7):
        box(x + dx - 0.06, y - 0.06, 0, 0.12, 0.12, 2.4, pw, bevel=0.015, name='post')
    box(x - 0.7, y - 0.06, 2.3, 1.4, 0.12, 0.12, pw, bevel=0.015, name='bar')
    rope = matte('#D8C8A6')
    for dx in (-0.25, 0.25):
        cyl_axis((x + dx, y, 2.3), (x + dx * 1.6, y, 1.7), 0.012, rope, 4, 'rope')
    # deri tulum yayık (yatay, şişkin)
    o = cyl_axis((x - 0.55, y, 1.45), (x + 0.55, y, 1.45), 0.32, matte('#8A5A32', rough=0.6, bump=0.4), 24, 'churn')
    for xx in (x - 0.55, x + 0.55):
        sphere((xx, y, 1.45), (0.12, 0.3, 0.3), matte('#7A4A28', rough=0.6), 16, 'end')
    lathe(x, y, 0, [(0.22, 0), (0.3, 0.4), (0.32, 0.45)], wood('#8A5A32'), 24, 'bucket', cap_top=False)
    cyl(x, y, 0.35, 0.28, 0.02, matte('#FAF6EC', rough=0.3), 24, 'ayran')


def kazan(s=0):
    x, y = 2.8, 7.2
    stone_wall_blocks(x - 0.8, y, x + 0.8, y, 0, 0.5, '#9C8D78', seed=41, course=0.25, depth=1.6)
    logs(x, y + 0.9, 0.0, 2, 0.6, 0.06, ang=0)
    flame(x, y + 0.85, 0.05, 0.55)
    prof = [(0.0, 0), (0.45, 0.03), (0.68, 0.25), (0.72, 0.62), (0.68, 0.8), (0.76, 0.84)]
    lathe(x, y, 0.5, prof, copper(), 48, 'kazan', cap_top=False)
    torus((x, y, 1.34), 0.76, 0.04, brass(), 'z', 48)
    cyl(x, y, 1.2, 0.68, 0.02, matte('#F2EEE4', rough=0.25), 40, 'milk')


# =============================================================================== çayır
def fences(s=0):
    rnd = random.Random(6)
    pw = wood('#8A5A32', grain=1.5, axis='z')
    for t in [k * 0.95 + 0.4 for k in range(10)]:
        box(t - 0.06, 9.6, 0, 0.12, 0.12, 1.2 + rnd.uniform(-0.05, 0.05), pw, bevel=0.02, name='post')
        box(9.6, t - 0.06, 0, 0.12, 0.12, 1.2 + rnd.uniform(-0.05, 0.05), pw, bevel=0.02, name='post')
    rail = wood('#9C6A3E', grain=1.2)
    for zz in (0.45, 0.85):
        cyl_axis((0, 9.66, zz), (9.7, 9.66, zz), 0.045, rail, 8, 'rail')
        cyl_axis((9.66, 0, zz), (9.66, 9.7, zz), 0.045, rail, 8, 'rail')


def wildflowers(s=0):
    col = [K, '#F7F3E8', '#9C7BC9'][s]
    rnd = random.Random(7 + s)
    stem = leaf('#4F7E2E')
    fm = matte(col, rough=0.45, sss=0.25)
    cm = matte(SAF if s != 2 else '#F2E8A0', rough=0.5)
    for k in range(55):
        x, y = rnd.uniform(1, 9), rnd.uniform(5.5, 9)
        h = rnd.uniform(0.25, 0.45)
        cyl_axis((x, y, 0), (x + rnd.uniform(-0.04, 0.04), y + rnd.uniform(-0.04, 0.04), h), 0.012, stem, 4, 'stem')
        for j in range(5 if s != 1 else 8):
            a = j / (5 if s != 1 else 8) * math.tau
            sphere((x + math.cos(a) * 0.05, y + math.sin(a) * 0.05, h), (0.05, 0.05, 0.015) if s != 2 else (0.03, 0.03, 0.06), fm, 6, 'petal')
        sphere((x, y, h + 0.01), 0.025, cm, 6, 'center')


def swing(s=0):
    x, y = 3.0, 3.0
    with group('r3-cay-3_tree'):
        tree(x, y, 5.2, '#5E8A36', 21, 'plane')
    cyl_axis((x - 0.2, y + 0.9, 3.7), (x + 0.9, y + 2.0, 3.7), 0.09, matte('#6B4426', rough=0.95, bump=0.5), 10, 'branch')
    rope = matte('#D8C8A6', rough=0.9)
    for dy in (1.0, 1.8):
        cyl_axis((x + 0.4, y + dy, 3.68), (x + 0.4, y + dy, 1.05), 0.015, rope, 4, 'rope')
    box(x + 0.1, y + 0.9, 0.95, 0.6, 1.0, 0.1, wood('#8A5A32', grain=1.3), bevel=0.02, name='seat')


def flag(s=0):
    """Türk bayrağı: dalgalanan kumaş + ay yıldız (kumaşa dikili)."""
    x, y = 8.0, 2.0
    lathe(x, y, 0, [(0.12, 0), (0.1, 0.2), (0.06, 0.25), (0.06, 5.0), (0.0, 5.05)], matte('#d8d0c0', rough=0.3, metal=0.6), 16, 'pole')
    sphere((x, y, 5.1), 0.09, brass(), 12, 'finial')
    red = matte('#E30A17', rough=0.6, sss=0.1)
    white = matte('#FFFFFF', rough=0.5)
    bm = Lb.bmesh.new()
    cols, rows = 24, 12
    W, H = 1.8, 1.2
    vs = []
    for r in range(rows + 1):
        row = []
        for c in range(cols + 1):
            u, v = c / cols, r / rows
            wave = math.sin(u * 7 - 0.5) * 0.12 * u
            row.append(bm.verts.new((x + u * W * 0.72, y - u * W * 0.72 + wave, 5.0 - H + v * H - u * 0.08)))
        vs.append(row)
    for r in range(rows):
        for c in range(cols):
            bm.faces.new((vs[r][c], vs[r][c + 1], vs[r + 1][c + 1], vs[r + 1][c]))
    o = Lb._bm_obj('flag', bm, tex_png(flag_png(), rough=0.6, bump=0.02), True)
    me = o.data
    me.uv_layers.new()
    uv = me.uv_layers.active.data
    for p in me.polygons:
        for li in p.loop_indices:
            vi = me.loops[li].vertex_index
            r, c = divmod(vi, cols + 1)
            uv[li].uv = (c / cols, r / rows)
    o.modifiers.new('sol', 'SOLIDIFY').thickness = 0.01


def flag_png():
    """Türk bayrağı (Türk Bayrağı Kanunu ölçüleri, G = yükseklik): ay dış çapı G/2 (merkez G/2), iç çapı 0.4G (merkez 0.5625G); yıldız çapı G/4."""
    import os
    from PIL import Image, ImageDraw
    p = os.path.join(Lb.TEX, 'flag_tr.png')
    if os.path.exists(p):
        return p
    G_ = 400
    W = int(G_ * 1.5)
    im = Image.new('RGB', (W, G_), (227, 10, 23))
    d = ImageDraw.Draw(im)
    cy = G_ / 2
    cx1, r1 = 0.5 * G_, 0.25 * G_
    cx2, r2 = 0.5625 * G_, 0.2 * G_
    d.ellipse([cx1 - r1, cy - r1, cx1 + r1, cy + r1], fill=(255, 255, 255))
    d.ellipse([cx2 - r2, cy - r2, cx2 + r2, cy + r2], fill=(227, 10, 23))
    sx, sr = cx2 + G_ / 3, 0.125 * G_      # yıldız: iç daire merkezinden G/3 sağda, çapı G/4, bir ucu aya bakar
    pts = []
    for k in range(10):
        a = math.pi + k * math.pi / 5
        rr = sr if k % 2 == 0 else sr * 0.382
        pts.append((sx + math.cos(a) * rr, cy + math.sin(a) * rr))
    d.polygon(pts, fill=(255, 255, 255))
    im = im.resize((W // 2 * 2, G_), Image.LANCZOS)
    im.save(p)
    return p


# =============================================================================== kaynak
def spring(s=0):
    stone_wall_blocks(0.95, 1.5, 0.95, 4.0, 0, 1.8, '#9C8D78', seed=51, course=0.36, depth=1.5)
    cyl_axis((1.7, 2.9, 1.2), (2.0, 2.9, 1.2), 0.05, stone('#8E8070'), 10, 'spout')
    tube([(2.0, 2.9, 1.2), (2.15, 2.9, 0.9), (2.25, 2.9, 0.4), (2.3, 2.9, 0.06)], 0.05, water('#CFEFFA'), 8, 'fall')
    # dere: kıvrımlı yatak + taşlar
    bm = Lb.bmesh.new()
    pts = [(1.7, 2.9), (3.5, 3.3), (5.5, 4.6), (7.3, 5.6), (9.8, 6.1)]
    left, right = [], []
    for i in range(len(pts)):
        p = Lb.Vector((*pts[i], 0.03))
        q = Lb.Vector((*pts[min(i + 1, len(pts) - 1)], 0.03)) - Lb.Vector((*pts[max(i - 1, 0)], 0.03))
        n = Lb.Vector((-q.y, q.x, 0)).normalized()
        w = 0.5 + 0.15 * i
        left.append(bm.verts.new(p + n * w)); right.append(bm.verts.new(p - n * w))
    for i in range(len(pts) - 1):
        bm.faces.new((left[i], right[i], right[i + 1], left[i + 1]))
    o = Lb._bm_obj('stream', bm, water('#5FA8C8'), True)
    sub = o.modifiers.new('s', 'SUBSURF'); sub.levels = 2; sub.render_levels = 3
    rnd = random.Random(52)
    for i in range(len(pts) - 1):
        for k in range(5):
            t = rnd.random()
            px = pts[i][0] + (pts[i + 1][0] - pts[i][0]) * t
            py = pts[i][1] + (pts[i + 1][1] - pts[i][1]) * t
            off = rnd.choice((-1, 1)) * (0.55 + 0.15 * i)
            sphere((px - off * 0.3, py + off, 0.08), (0.2, 0.16, 0.1), stone(shade('#9C8D78', rnd.uniform(0.8, 1.1))), 10, 'bankstone', jitter=0.06, seed=k + i * 5)


def yalak(s=0):
    x, y = 3.5, 6.5
    box(x, y, 0, 2.8, 1.1, 0.8, stone('#BFB09A', bump=0.5), bevel=0.06, name='yalak')
    box(x + 0.15, y + 0.15, 0.62, 2.5, 0.8, 0.12, water(), bevel=0, name='water')
    for k in range(4):
        sphere((x + 0.3 + k * 0.7, y + 1.15, 0.02), (0.25, 0.18, 0.06), stone('#A89880'), 10, 'flag', jitter=0.04, seed=k)
    torus((x + 1.4, y + 0.55, 0.75), 0.25, 0.008, water('#E0F4FB'), 'z', 24)


def stone_bridge(s=0):
    x, y0, y1 = 6.5, 3.1, 7.8
    stone_wall_blocks(x + 0.8, y0, x + 0.8, y0 + 1.2, 0, 0.9, '#B7A68C', seed=61, course=0.3, depth=1.6)
    stone_wall_blocks(x + 0.8, y1 - 1.2, x + 0.8, y1, 0, 0.9, '#B7A68C', seed=62, course=0.3, depth=1.6)
    # kemerli tabla
    span = y1 - y0
    bm_pts = []
    for k in range(12):
        t = k / 11
        yy = y0 + t * span
        zz = 0.9 + math.sin(t * math.pi) * 0.35
        bm_pts.append((yy, zz))
    for k in range(11):
        (ya, za), (yb, zb) = bm_pts[k], bm_pts[k + 1]
        o = box(x, ya, min(za, zb) - 0.05, 1.6, yb - ya + 0.02, 0.32, stone(shade('#C9BBA3', 0.95 + 0.05 * (k % 2))), bevel=0.04, name='deck')
    for k in range(11):   # korkuluk taşları
        (ya, za) = bm_pts[k]
        for xx in (x, x + 1.44):
            box(xx, ya, za + 0.25, 0.16, span / 11 + 0.01, 0.36, stone('#B7A68C'), bevel=0.03, name='parapet')


def wish_tree(s=0):
    col = [K, '#F7F3E8', Z][s]
    x, y = 2.5, 8.0
    with group('r3-kay-4_tree'):
        tree(x, y, 4.2, '#5E8A36', 31, 'round')
    rnd = random.Random(s + 3)
    rib = matte(col, rough=0.6)
    for k in range(16):   # dallara bağlanmış çaputlar
        z = rnd.uniform(2.2, 3.6)
        a = rnd.random() * math.tau
        r = rnd.uniform(0.5, 1.0)
        px, py = x + math.cos(a) * r, y + math.sin(a) * r
        box(px - 0.03, py - 0.08, z - 0.35, 0.03, 0.16, 0.35, rib, bevel=0, name='ribbon', rot=(rnd.uniform(-10, 10), 0, math.degrees(a)))


PROPS = {
    'tent': tent, 'felts': felts, 'tent_kilim': tent_kilim, 'cradle': cradle,
    'ahir_door': ahir_door, 'feeders': feeders, 'hay': hay, 'sheep': sheep,
    'hearth_stones': hearth_stones, 'sac': sac, 'churn': churn, 'kazan': kazan,
    'fences': fences, 'wildflowers': wildflowers, 'swing': swing, 'flag': flag,
    'spring': spring, 'yalak': yalak, 'stone_bridge': stone_bridge, 'wish_tree': wish_tree,
}
