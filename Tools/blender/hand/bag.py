"""Bağ Evi: patika, bağ, pekmezhane, seki, ambar — el yapımı eşyalar."""
import math, random
from .lib import *  # noqa: F401,F403
from . import lib as Lb
from .shells import K, L_, SAF, Z, CR, WALL, N


# =============================================================================== patika
def path_clear(s=0):
    rnd = random.Random(5)
    box(3.6, 0, -0.03, 2.6, N, 0.05, stone('#D9C29A', bump=0.6, scale=2), bevel=0, name='path')
    pebbles(3.7, 0.2, 6.1, 9.8, 30, '#B9A27A', seed=6, size=0.1)
    for k in range(10):   # kenar taşları
        for x in (3.42, 6.2):
            c = shade('#BFB09A', rnd.uniform(0.85, 1.1))
            box(x, k + 0.1 + rnd.uniform(-0.05, 0.05), -0.02, 0.2, 0.8, 0.16, stone(c), bevel=0.05, name='curb', rot=(0, 0, rnd.uniform(-3, 3)))
    # tekerlek izleri
    for x in (4.3, 5.5):
        box(x, 0.1, -0.005, 0.18, 9.8, 0.01, stone('#C4AC82', bump=0.3), bevel=0, name='rut')


def stone_wall(s=0):
    """Kuru taş duvar (harçsız), üstünde yer yer yosun ve otlar."""
    stone_wall_blocks(0.55, 0.2, 0.55, 9.8, 0, 1.4, '#C9BBA3', seed=17, course=0.35, depth=0.7)
    rnd = random.Random(8)
    for k in range(9):
        foliage(0.55 + rnd.uniform(-0.2, 0.2), 0.6 + k * 1.05, 1.45, 0.12, '#6E9A3A', 3, 0.08, seed=k)


def vineyard_gate(s=0):
    col = ['#8A5A32', '#3a3a3a', '#B8955E'][s]
    y = 3.0
    pw = wood('#7C4E2A', axis='z')
    for x in (3.3, 6.25):
        box(x, y - 0.15, 0, 0.3, 0.3, 2.8, pw, bevel=0.03, name='post')
    box(3.2, y - 0.25, 2.8, 3.45, 0.5, 0.2, wood('#6B4426'), bevel=0.04, name='lintel')
    if s == 1:   # dövme demir
        m = iron()
        for k in range(12):
            t = 3.7 + k * 0.22
            cyl_axis((t, y, 0.3), (t, y, 2.25), 0.025, m, 8, 'bar')
            sphere((t, y, 2.3), 0.04, m, 8, 'spike')
        for zz in (0.45, 1.3, 2.15):
            cyl_axis((3.6, y, zz), (6.25, y, zz), 0.03, m, 8, 'rail')
        for k in range(5):
            torus((3.95 + k * 0.52, y, 1.75), 0.18, 0.02, m, 'y', 24)
    elif s == 2:   # hasır örgü
        o = box(3.6, y - 0.04, 0.3, 2.65, 0.08, 2.0, matte('#B8955E', rough=0.9, bump=0.6, scale=20), bevel=0.01, name='weave')
        for k in range(8):
            box(3.6, y - 0.06, 0.4 + k * 0.24, 2.65, 0.1, 0.04, matte('#8A6A3A', rough=0.9), bevel=0.005, name='band')
    else:   # ahşap tahta
        w = wood(col, grain=1.4, axis='z')
        for k in range(7):
            box(3.62 + k * 0.38, y - 0.04, 0.3, 0.34, 0.08, 2.0, w, bevel=0.02, name='board')
        for zz in (0.6, 1.9):
            box(3.6, y - 0.1, zz, 2.65, 0.06, 0.18, wood(shade(col, 0.75)), bevel=0.02, name='brace')
        box(3.7, y - 0.12, 0.6, 0.18, 0.06, 1.45, wood(shade(col, 0.75)), bevel=0.02, name='diag', rot=(0, -38, 0), pivot=(3.7, y, 0.6))
    # üstte asma
    vine = matte('#5E3A22', rough=0.9)
    tube([(3.35, y, 0.2), (3.4, y, 1.5), (3.6, y, 2.6), (4.5, y, 3.0), (5.5, y, 3.0)], 0.035, vine, 6, 'vine')
    foliage(4.6, y, 3.15, 0.2, '#6E9A3A', 9, 0.9, seed=7, flat=0.3)


def poplars(s=0):
    for i, (x, y) in enumerate(((1.5, 8.5), (8.5, 1.2), (8.6, 4.0), (1.4, 5.0))):
        with group(f'r2-yol-4_{i}'):
            tree(x, y, 5.6, '#4F7E2E', 30 + i, 'poplar')


# =============================================================================== bağ
def vine_rows(s=0):
    rnd = random.Random(4)
    vine = matte('#5E3A22', rough=0.95, bump=0.5)
    grape = matte('#5A2A4E', rough=0.28, coat=0.6)
    for row in range(3):
        y = 2.5 + row * 2.6
        for k in range(5):
            x = 1.6 + k * 1.6
            pts = [(x, y, 0)]
            for j in range(1, 5):   # bükülmüş asma gövdesi
                pts.append((x + rnd.uniform(-0.08, 0.08), y + rnd.uniform(-0.08, 0.08), j * 0.3))
            tube(pts, 0.06, vine, 8, 'trunk', taper=0.4)
            foliage(x, y, 1.45, 0.24, '#5E8A36', 10, 0.5, seed=row * 7 + k, flat=0.5)
            for c in range(3):
                gx, gy = x + rnd.uniform(-0.4, 0.4), y + rnd.uniform(-0.3, 0.3)
                for j in range(12):
                    sphere((gx + rnd.uniform(-0.06, 0.06), gy + rnd.uniform(-0.06, 0.06), 1.15 - (j // 4) * 0.08), 0.045, grape, 8, 'grape')


def stakes(s=0):
    wire = iron()
    pw = wood('#9A6538', grain=1.5, axis='z')
    for row in range(3):
        y = 2.5 + row * 2.6
        for k in range(6):
            box(1.2 + k * 1.48, y - 0.05, 0, 0.1, 0.1, 1.8, pw, bevel=0.015, name='stake')
        for zz in (1.0, 1.6):
            cyl_axis((1.2, y, zz), (8.7, y, zz), 0.008, wire, 4, 'wire')


def grape_baskets(s=0):
    rnd = random.Random(9)
    wicker = matte('#B8955E', rough=0.9, bump=0.8, scale=25)
    grape = matte('#5A2A4E', rough=0.28, coat=0.6)
    gl = leaf('#5E8A36')
    for i, (x, y) in enumerate(((7.5, 8.6), (8.6, 7.4), (6.4, 8.8))):
        lathe(x, y, 0, [(0.4, 0), (0.55, 0.5), (0.6, 0.6)], wicker, 32, 'basket', cap_top=False)
        torus((x, y, 0.6), 0.6, 0.05, matte('#8A6A3A', rough=0.9), 'z', 32)
        for r in range(3):
            torus((x, y, 0.15 + r * 0.15), 0.45 + r * 0.04, 0.02, matte('#9A7A4A'), 'z', 32)
        for j in range(40):   # tepeleme üzüm
            a = rnd.random() * math.tau
            rr = math.sqrt(rnd.random()) * 0.5
            sphere((x + math.cos(a) * rr, y + math.sin(a) * rr, 0.6 + (0.5 - rr) * 0.4 + rnd.uniform(0, 0.08)), 0.055, grape, 8, 'grape')
        sphere((x + 0.3, y, 0.85), (0.18, 0.12, 0.03), gl, 8, 'leaf')


def scarecrow(s=0):
    x, y = 2.6, 9.2
    pw = wood('#7C4E2A', axis='z')
    box(x - 0.05, y - 0.05, 0, 0.1, 0.1, 2.8, pw, bevel=0.01, name='pole')
    box(x - 1.0, y - 0.05, 2.0, 2.0, 0.1, 0.1, pw, bevel=0.01, name='arm')
    o = soft(x - 0.45, y - 0.25, 1.2, 0.9, 0.5, 1.0, fabric('sacbagi_1.png'), r=0.15, puff=0.15)
    for side in (-1, 1):   # kollar (kumaş) + saman uçları
        cyl_axis((x, y, 2.05), (x + side * 0.95, y, 2.05), 0.12, fabric(col=K), 12, 'sleeve')
        for j in range(6):
            cyl_axis((x + side * 0.95, y, 2.05), (x + side * (1.1 + 0.03 * j), y + (j - 3) * 0.03, 1.95 - 0.03 * j), 0.012, matte('#E3C06A'), 4, 'straw')
    sphere((x, y, 2.75), 0.32, fabric(col='#E8C79A'), 24, 'head')
    for dy in (-0.1, 0.1):   # dikiş gözler
        box(x + 0.1, y + dy - 0.04, 2.8, 0.25, 0.08, 0.02, matte('#3a2a22'), bevel=0, name='eye', rot=(0, 0, 45))
    if s == 0:
        lathe(x, y, 2.98, [(0.62, 0), (0.6, 0.05), (0.3, 0.08), (0.28, 0.32), (0.0, 0.34)], matte('#C9A23A', rough=0.9, bump=0.6, scale=30), 32, 'hat')
    elif s == 1:
        lathe(x, y, 2.98, [(0.28, 0), (0.3, 0.32), (0.0, 0.36)], fabric(col=K), 24, 'fez')
        cyl_axis((x, y, 3.34), (x + 0.15, y, 3.1), 0.01, matte('#111'), 4, 'tassel')
    else:
        sphere((x, y, 3.0), (0.4, 0.4, 0.2), fabric(col='#2F6FA8'), 20, 'cap')


# =============================================================================== pekmezhane
def trough(s=0):
    x, y = 2.0, 2.0
    stone_wall_blocks(x, y + 0.08, x + 3.2, y + 0.08, 0, 0.9, '#B8AA92', seed=21, course=0.3, depth=0.16)
    stone_wall_blocks(x, y + 1.52, x + 3.2, y + 1.52, 0, 0.9, '#B8AA92', seed=22, course=0.3, depth=0.16)
    stone_wall_blocks(x + 0.08, y + 0.16, x + 0.08, y + 1.44, 0, 0.9, '#B8AA92', seed=23, course=0.3, depth=0.16)
    stone_wall_blocks(x + 3.12, y + 0.16, x + 3.12, y + 1.44, 0, 0.9, '#B8AA92', seed=24, course=0.3, depth=0.16)
    box(x, y, 0, 3.2, 1.6, 0.6, stone('#9C8D78'), bevel=0, name='troughbed')
    box(x + 0.15, y + 0.15, 0.6, 2.9, 1.3, 0.26, matte('#3E1A30', rough=0.15, coat=1.0), bevel=0, name='must')
    for k in range(18):   # şıra köpüğü
        sphere((x + 0.3 + (k % 6) * 0.48, y + 0.35 + (k // 6) * 0.4, 0.86), (0.08, 0.08, 0.015), matte('#8A5A6A', rough=0.4), 8, 'foam')
    lathe(x + 3.3, y + 0.8, 0.0, [(0.0, 0), (0.12, 0), (0.14, 0.04)], stone('#9C8D78'), 16, 'spout')


def cauldrons(s=0):
    for i, (x, y) in enumerate(((7.0, 2.2), (7.0, 4.4))):
        stone_wall_blocks(x - 0.7, y, x + 0.7, y, 0, 0.6, '#9C8D78', seed=31 + i, course=0.3, depth=1.4)
        box(x + 0.69, y - 0.35, 0.05, 0.04, 0.7, 0.42, matte('#1E120A', rough=1), bevel=0, name='mouth')
        prof = [(0.0, 0), (0.5, 0.03), (0.78, 0.25), (0.85, 0.6), (0.82, 0.85), (0.9, 0.9)]
        lathe(x, y, 0.6, prof, copper(), 48, 'kazan', cap_top=False)
        torus((x, y, 1.5), 0.9, 0.04, brass(), 'z', 48)
        cyl(x, y, 1.3, 0.8, 0.02, matte('#4A1E28', rough=0.2, coat=1), 40, 'pekmez')
        for side in (-1, 1):
            torus((x, y + side * 0.92, 1.35), 0.14, 0.025, iron(), 'y', 16)
    # karıştırma küreği
    cyl_axis((7.2, 2.4, 1.35), (7.9, 3.0, 2.6), 0.03, wood('#8A5A32'), 8, 'paddle')


def pekmez_fire(s=0):
    """Kazan ocağını yak: ocak ağzı kazanın önüne (kameraya) taşar; kızıl ağız + taşan alev + yere vuran ateş ışığı.
    Stiller: 0 Klasik (meşe odunu, turuncu alev) · 1 Doğal (asma çubuğu demeti, sarı alev, bol kor) · 2 Renkli (çinili ağız, kızıl-mor alev)."""
    rnd = random.Random(61 + s)
    for i, y in enumerate((2.2, 4.4)):
        x0 = 7.7
        # ağız çerçevesi (kazan ayağından dışarı çıkan taş ağız)
        frame = stone('#8E7E6A', bump=0.6) if s != 2 else cini(i % 2)
        for (dy, w) in ((-0.48, 0.16), (0.32, 0.16)):
            o = box(x0, y + dy, 0.0, 0.5, w, 0.55, frame, bevel=0.04, name='jamb')
            if s == 2:
                uv_project(o, 'fit')
        o = box(x0, y - 0.5, 0.55, 0.52, 1.0, 0.14, frame, bevel=0.04, name='lintel')
        if s == 2:
            uv_project(o, 'fit')
        box(x0 + 0.01, y - 0.32, 0.02, 0.05, 0.64, 0.52, emit('#FF6A1E' if s != 2 else '#FF3A3A', 7), bevel=0, name='mouthglow')
        box(x0, y - 0.32, 0.0, 0.5, 0.64, 0.04, matte('#3a2a22', rough=1), bevel=0, name='hearth')
        # yakıt
        if s == 1:
            vine = matte('#6E4A2C', rough=0.95, bump=0.4)
            for k in range(9):
                a = math.radians(rnd.uniform(-20, 20))
                cyl_axis((x0 + 0.05, y - 0.2 + k * 0.05, 0.06), (x0 + 0.75, y - 0.2 + k * 0.05 + math.sin(a) * 0.3, 0.1 + rnd.uniform(0, 0.08)), 0.018, vine, 5, 'vinestick')
        else:
            logs(x0 + 0.35, y, 0.04, 3, 0.6, 0.065, ang=rnd.uniform(-8, 8))
        fk = [0.7, 0.55, 0.75][s]
        flame(x0 + 0.42, y, 0.1, fk)
        if s == 2:   # renkli: bakır tuzu yeşil/mor dil
            lathe(x0 + 0.48, y + 0.1, 0.12, [(0.0, 0), (0.07, 0.05), (0.06, 0.2), (0.0, 0.38)], emit('#7A4BFF', 12), 12, 'flamec')
            lathe(x0 + 0.45, y - 0.12, 0.12, [(0.0, 0), (0.06, 0.05), (0.05, 0.18), (0.0, 0.32)], emit('#2FD08A', 12), 12, 'flamec')
        for k in range(10 if s == 1 else 6):   # kor
            sphere((x0 + rnd.uniform(0.15, 0.6), y + rnd.uniform(-0.28, 0.28), 0.05), 0.045, emit('#FF5A14', 6), 8, 'ember')
        glow_floor(x0 + 0.6, y, 0.9, '#FF8A3A' if s != 2 else '#FF6A6A', 2.5, 0.5)
        # alevin kazan dibine vurduğu ışık (kazanın altını aydınlatır)
        point_light(x0 + 0.3, y, 0.45, 120, (1, 0.55, 0.25), 0.15)


def jars(s=0):
    for i in range(5):
        x, y = 2.0 + i * 1.05, 8.4
        prof = [(0.2, 0), (0.38, 0.2), (0.45, 0.55), (0.4, 0.95), (0.24, 1.18), (0.22, 1.28), (0.28, 1.34)]
        lathe(x, y, 0, prof, clay(shade('#B8693A', 0.92 + 0.04 * (i % 3))), 40, 'kup', cap_top=False)
        torus((x, y, 1.34), 0.27, 0.035, clay('#A85A2E'), 'z', 32)
        cyl(x, y, 1.22, 0.22, 0.02, matte('#2a1410', rough=0.3), 24, 'inside')
        for zz in (0.5, 0.85):   # boyalı bant
            torus((x, y, zz), 0.45 - (0.03 if zz > 0.6 else 0), 0.012, matte('#F3E6CC', rough=0.6), 'z', 40)
        if i % 2 == 0:
            o = soft(x - 0.3, y - 0.3, 1.33, 0.6, 0.6, 0.06, fabric(col='#F6EFE3'), r=0.03)


# =============================================================================== seki
def seki_platform(s=0):
    pm = plaster('#E8D2AE')
    box(1.0, 1.0, 0, 6.5, 4.0, 0.9, pm, bevel=0.05, name='seki')
    box(0.95, 0.95, 0.88, 6.6, 4.1, 0.08, wood('#8A5A32', grain=1.2), bevel=0.02, name='edge')
    for k in range(3):   # basamak
        box(3.5 + k * 0.0, 5.0 + k * 0.35, 0, 1.4, 0.35, 0.6 - k * 0.3, stone('#C9BBA3'), bevel=0.03, name='step')
    o = box(1.3, 1.3, 0.965, 5.9, 3.4, 0.03, fabric('kocboynuzu_1.png', rep=(2, 1)), bevel=0.005, name='kilim')
    uv_project(o, 'fit')


def minders(s=0):
    imgs = [['elibelinde_0.png', 'goz_0.png', 'akrep_0.png'], ['suyolu_1.png', 'sacbagi_2.png', 'suyolu_2.png'], ['kurtizi_2.png', 'pitrak_1.png', 'muska_1.png']][s]
    for i in range(3):
        x = 1.3 + i * 2.1
        soft(x, 1.3, 0.95, 1.8, 1.4, 0.28, fabric(imgs[i]), r=0.12, puff=0.12)
        c = soft(x + 0.1, 1.15, 1.2, 1.6, 0.38, 0.85, fabric(imgs[(i + 1) % 3]), r=0.14, puff=0.22)
        Lb.rotate(c, (-12, 0, 0), (x + 0.9, 1.3, 1.2))


def shade_canopy(s=0):
    pw = wood('#7C4E2A', axis='z')
    for (x, y, h) in ((1.0, 1.0, 3.4), (7.3, 1.0, 3.4), (1.0, 3.0, 2.6), (7.3, 3.0, 2.6)):
        box(x, y, 0.9, 0.18, 0.18, h, pw, bevel=0.02, name='post')
    # kumaş tente: hafif sarkan, çizgili
    bm = Lb.bmesh.new()
    cols, rows = 30, 10
    vs = []
    for r in range(rows + 1):
        t = r / rows
        row = []
        for c in range(cols + 1):
            u = c / cols
            x = 0.8 + u * 6.9
            y = 0.8 + t * 2.4
            z = 4.3 - t * 0.8 - math.sin(u * math.pi * 2) ** 2 * 0.06 - math.sin(t * math.pi) * 0.12
            row.append(bm.verts.new((x, y, z)))
        vs.append(row)
    for r in range(rows):
        for c in range(cols):
            bm.faces.new((vs[r][c], vs[r][c + 1], vs[r + 1][c + 1], vs[r + 1][c]))
    o = Lb._bm_obj('canopy', bm, fabric('suyolu_0.png', rep=(4, 1)), True)
    uv_project(o, 'fit')
    o.modifiers.new('sol', 'SOLIDIFY').thickness = 0.02
    tm = matte(K, rough=0.7)
    for k in range(12):   # saçak püskülleri
        t = 0.9 + k * 0.57
        cyl_axis((t, 3.2, 3.45), (t, 3.22, 3.2), 0.02, tm, 6, 'tassel')
        sphere((t, 3.22, 3.18), 0.04, tm, 8, 'tasselb')


def samovar(s=0):
    x, y = 6.6, 4.3
    lathe(x, y, 0.92, [(0.55, 0), (0.55, 0.04), (0.5, 0.06)], copper(), 48, 'tray')
    prof = [(0.32, 0), (0.25, 0.12), (0.38, 0.3), (0.45, 0.7), (0.4, 1.05), (0.2, 1.15), (0.18, 1.45), (0.25, 1.5)]
    lathe(x, y, 0.98, prof, matte('#E6B85A', rough=0.3, metal=0.55, coat=0.4, var=0.08), 48, 'body')
    for zz in (1.3, 1.6):
        torus((x, y, 0.98 + zz - 0.7), 0.43 if zz < 1.5 else 0.42, 0.015, copper(), 'z', 40)
    tube([(x + 0.44, y, 1.6), (x + 0.6, y, 1.55), (x + 0.65, y, 1.45)], 0.035, brass(), 8, 'tap')
    for side in (-1, 1):
        tube([(x, y + side * 0.4, 2.0), (x, y + side * 0.58, 1.95), (x, y + side * 0.42, 1.65)], 0.025, iron(), 8, 'handle')
    # demlik
    lathe(x, y, 2.48, [(0.15, 0), (0.24, 0.1), (0.22, 0.28), (0.1, 0.35), (0.05, 0.42)], ceramic('#F4EEE2'), 32, 'teapot')
    for k in range(6):
        torus((x, y, 2.58 + k * 0.0), 0.235, 0.012, ceramic('#2F6FA8'), 'z', 32) if k == 0 else None
    tube([(x + 0.2, y, 2.58), (x + 0.36, y, 2.66), (x + 0.42, y, 2.75)], 0.03, ceramic('#F4EEE2'), 8, 'spout')
    for k in range(4):   # ince belli bardaklar
        a = k * math.pi / 2 + 0.4
        lathe(x + math.cos(a) * 0.38, y + math.sin(a) * 0.38, 0.98, [(0.045, 0), (0.035, 0.06), (0.055, 0.16)], glass('#B8541C'), 14, 'tea')


# =============================================================================== ambar
def barn_door(s=0, x0=3.0):
    box(x0, 0.0, 0, 3.0, 0.06, 3.6, matte('#2a1a10', rough=1), bevel=0, name='frame')
    w = wood('#9A6538', grain=1.5, axis='z')
    for i in range(2):
        for k in range(4):
            box(x0 + 0.1 + i * 1.45 + k * 0.34, 0.06, 0.1, 0.32, 0.08, 3.3, w, bevel=0.015, name='board')
        for zz in (0.4, 1.6, 2.9):
            box(x0 + 0.1 + i * 1.45, 0.14, zz, 1.35, 0.05, 0.16, wood('#6B4426'), bevel=0.01, name='brace')
        box(x0 + 0.15 + i * 1.45, 0.15, 0.4, 0.14, 0.05, 2.7, wood('#6B4426'), bevel=0.01, name='diag',
            rot=(0, 28 if i == 0 else -28, 0), pivot=(x0 + 0.78 + i * 1.45, 0.15, 1.7))
        for zz in (0.6, 2.7):
            box(x0 + (0.1 if i == 0 else 2.4) + 0.05, 0.16, zz, 0.45, 0.03, 0.09, iron(), bevel=0.005, name='hinge')
    box(x0 + 1.2, 0.16, 1.5, 0.6, 0.06, 0.1, iron(), bevel=0.01, name='latch')


def sacks(s=0):
    burlap = matte('#D8C39A', rough=0.95, bump=0.9, scale=40)
    for i, (x, y, z) in enumerate(((1.6, 7.0, 0), (2.6, 7.4, 0), (1.9, 7.6, 0.85), (3.6, 7.0, 0))):
        o = lathe(x, y, z, [(0.42, 0), (0.5, 0.15), (0.52, 0.55), (0.42, 0.85), (0.2, 0.98), (0.12, 1.05), (0.16, 1.15), (0.0, 1.18)], burlap, 32, 'sack')
        o.modifiers.new('d', 'DISPLACE').strength = 0.03
        torus((x, y, z + 1.0), 0.12, 0.025, matte('#8a7350'), 'z', 16)
        if i == 3:   # açık çuval: buğday
            sphere((x, y, z + 0.9), (0.32, 0.32, 0.12), matte('#D9B86A', rough=0.8, bump=0.6, scale=60), 16, 'wheat')


def barn_roof(s=0):
    w = wood('#7C4E2A', grain=1.3)
    box(0.05, 0.05, WALL - 0.55, N - 0.05, 0.12, 0.55, w, bevel=0.02, name='plateR')
    box(0.05, 0.05, WALL - 0.55, 0.12, N - 0.05, 0.55, wood('#8A5A32'), bevel=0.02, name='plateL')
    for k in range(5):
        t = 1.0 + k * 2.0
        box(t - 0.15, 0.05, WALL - 0.75, 0.3, 1.3, 0.3, wood('#6B4426'), bevel=0.03, name='joist')
        box(0.05, t - 0.15, WALL - 0.75, 1.3, 0.3, 0.3, wood('#6B4426'), bevel=0.03, name='joist')
    box(0.12, 0.12, 0, 0.35, 0.35, WALL - 0.55, wood('#6B4426', axis='z'), bevel=0.03, name='post')
    box(0.12, 0.12, WALL - 1.3, 0.9, 0.12, 0.12, wood('#6B4426'), bevel=0.02, name='strut', rot=(0, -40, 0), pivot=(0.3, 0.18, WALL - 1.3))


def nazarlik(s=0):
    cols = [('#1E4F9A', '#5EB6E0'), (K, SAF), ('#2F9BC0', '#9BE0F0')][s]
    for i, (y, z) in enumerate(((6.5, 3.0), (7.5, 2.7), (8.5, 3.0))):
        cyl_axis((0.06, y, z + 0.4), (0.06, y, z + 0.85), 0.008, matte('#8a2a2a'), 4, 'cord')
        rings = [(0.38, cols[0]), (0.27, '#F6F6F2'), (0.16, cols[1]), (0.075, '#111111')]
        for k, (r, c) in enumerate(rings):
            o = lathe(0, 0, 0, [(0.0, 0), (r, 0.0), (r * 0.96, 0.04), (0.0, 0.07 + k * 0.012)], ceramic(c), 32, 'nazar')
            o.matrix_world = Lb.Matrix.Translation((0.04 + k * 0.012, y, z)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'Y')


PROPS = {
    'path_clear': path_clear, 'stone_wall': stone_wall, 'vineyard_gate': vineyard_gate, 'poplars': poplars,
    'vine_rows': vine_rows, 'stakes': stakes, 'grape_baskets': grape_baskets, 'scarecrow': scarecrow,
    'trough': trough, 'cauldrons': cauldrons, 'pekmez_fire': pekmez_fire, 'jars': jars,
    'seki_platform': seki_platform, 'minders': minders, 'shade_canopy': shade_canopy, 'samovar': samovar,
    'barn_door': barn_door, 'sacks': sacks, 'barn_roof': barn_roof, 'nazarlik': nazarlik,
}
