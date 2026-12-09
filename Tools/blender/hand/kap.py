"""Kapadokya: peri bacaları, mağara ev, Avanos çömlekçisi, güvercinlik, balon tepesi — el yapımı eşyalar."""
import math, random
from .lib import *  # noqa: F401,F403
from . import lib as Lb
from .shells import K, L_, SAF, Z, M, CR, WALL, N, peri, balloon

TUF, TUF2, TUF3, BAZALT = '#EBCFA8', '#D9B48A', '#F4E2C4', '#6E5A4A'


def tufts(seed, n=26):
    if Lb.G.old:
        return
    grass_tufts(0.5, 0.5, 9.5, 9.5, n, '#8A9A4A', seed=seed, h=0.2)


def arch_door(cxp, w, h, m_frame, m_leaf, axis='y'):
    """Kemerli ahşap kapı (tüfe oyulmuş): çerçeve + yarım daire üst."""
    x, y, z = cxp
    if axis == 'y':   # kapı yüzü +y'ye bakar
        box(x - w / 2, y, z, w, 0.06, h, m_leaf, bevel=0.02, name='leaf')
        lathe(0, 0, 0, [(0.0, 0), (w / 2, 0), (w / 2, 0.06), (0.0, 0.06)], m_leaf, 24, 'arch').matrix_world = \
            Lb.Matrix.Translation((x, y + 0.06, z + h)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'X')
        for k in range(4):
            box(x - w / 2 + 0.05 + k * (w - 0.1) / 4, y + 0.06, z + 0.05, 0.02, 0.02, h - 0.1, m_frame, bevel=0, name='plankline')
    else:
        box(x, y - w / 2, z, 0.06, w, h, m_leaf, bevel=0.02, name='leaf')


# =============================================================================== peri bacaları
def fixed_peri():
    tufts(1)


def peri_path(s=0):
    rnd = random.Random(7)
    for k in range(14):
        t = k / 13
        x, y = 1.0 + t * 8.0, 8.8 - t * 4.2 + math.sin(t * 5) * 0.8
        r = rnd.uniform(0.32, 0.45)
        sphere((x, y, 0.02), (r, r * 0.8, 0.06), stone(rnd.choice(['#F4E2C4', '#E9D3B0', '#F8EBD3']), bump=0.4), 14, 'step', jitter=0.05, seed=k)


def peri_house(s=0):
    """Peri bacası ev: oyma kapı, kemerli pencereler, sundurma, saksılar."""
    x, y = 6.2, 3.4
    peri(x, y, 6.6, 1.9 / 1.15, TUF, seed=11)
    lw = wood('#A8703F', grain=1.4, axis='z')
    arch_door((x - 0.2 + 0.05, y + 1.38, 0.0), 0.7, 1.15, wood('#7C4E2A'), lw)
    dark = matte('#3a2618', rough=1)
    for (ox, oz) in ((-0.5, 3.0), (0.6, 3.4), (0.0, 4.6)):
        wx, wy = x + ox * 0.6, y + 1.08 - abs(ox) * 0.2 - (oz - 3) * 0.12
        box(wx - 0.2, wy, oz, 0.4, 0.06, 0.4, dark, bevel=0.01, name='win')
        lathe(0, 0, 0, [(0.0, 0), (0.2, 0), (0.2, 0.06), (0.0, 0.06)], dark, 16, 'winarch').matrix_world = \
            Lb.Matrix.Translation((wx, wy + 0.06, oz + 0.4)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'X')
        box(wx - 0.25, wy, oz - 0.06, 0.5, 0.16, 0.06, stone(TUF3), bevel=0.02, name='sill')
    # sundurma (ahşap direk + çatı)
    for dx in (-0.8, 0.6):
        box(x + dx, y + 1.8, 0, 0.1, 0.1, 1.6, wood('#7C4E2A', axis='z'), bevel=0.01, name='post')
    box(x - 0.9, y + 1.3, 1.6, 1.7, 0.65, 0.08, wood('#8A5A32'), bevel=0.02, name='roof', rot=(-12, 0, 0), pivot=(x, y + 1.3, 1.6))
    for dx in (-1.1, 0.9):
        lathe(x + dx, y + 2.0, 0, [(0.12, 0), (0.18, 0.3), (0.2, 0.32)], clay('#C4693A'), 20, 'pot')
        foliage(x + dx, y + 2.0, 0.48, 0.13, '#4F7E2E', 6, 0.12, seed=int(dx * 10 + 40), flowers='#E04A6A')


def rock_stairs(s=0):
    x, y = 3.4, 5.0
    rnd = random.Random(212)
    for k in range(6):
        box(x + k * 0.45, y - k * 0.2, k * 0.32, 0.9, 1.6, 0.32, stone(shade('#E2C49C', rnd.uniform(0.9, 1.06)), bump=0.7), bevel=0.06, seg=3, name='step')
    w = wood('#8A5A32', axis='z')
    box(x - 0.6, y + 1.6, 0, 0.12, 0.12, 1.1, w, bevel=0.01, name='post')
    box(x + 2.4, y + 0.6, 0, 0.12, 0.12, 2.6, w, bevel=0.01, name='post')
    cyl_axis((x - 0.54, y + 1.66, 1.1), (x + 2.46, y + 0.66, 2.6), 0.04, wood('#7C4E2A'), 10, 'rail')
    rope = matte('#B8955E')
    cyl_axis((x - 0.54, y + 1.66, 0.6), (x + 2.46, y + 0.66, 2.1), 0.015, rope, 5, 'rope')


def peri_lamps(s=0):
    cols = [('#C47A3A', '#FFD98A'), ('#9BC4D9', '#FFF1B0'), ('#B8693A', '#FFC56E')][s % 3]
    for (x, y) in ((2.0, 8.2), (5.2, 6.8), (8.6, 5.4)):
        box(x - 0.05, y - 0.05, 0, 0.1, 0.1, 1.85, wood('#5a3a22', axis='z'), bevel=0.01, name='pole')
        lathe(x, y, 1.82, [(0.1, 0), (0.15, 0.06), (0.15, 0.32), (0.06, 0.4), (0.02, 0.46)], ceramic(cols[0]) if s != 1 else glass('#BFE0F0'), 16, 'lantern')
        lathe(x, y, 1.9, [(0.0, 0), (0.09, 0.05), (0.09, 0.2), (0.0, 0.25)], emit(cols[1], 6), 12, 'glow')
        for k in range(8):   # delikli kabuk (Avanos feneri)
            a = k / 8 * math.tau
            sphere((x + math.cos(a) * 0.152, y + math.sin(a) * 0.152, 2.05), 0.025, emit(cols[1], 10), 6, 'hole')
        point_light(x, y, 2.05, 45, (1, 0.75, 0.45), 0.1)


# =============================================================================== mağara ev
def fixed_magara():
    """Kayaya oyulmuş oda: kemerli geçit, oyma pencere, keski izleri."""
    old = Lb.G.old
    box(7.2, 0.0, 0, 1.8, 0.05, 2.6, matte('#4a321e', rough=1), bevel=0, name='passage')
    lathe(0, 0, 0, [(0.0, 0), (0.9, 0), (0.9, 0.05), (0.0, 0.05)], matte('#4a321e', rough=1), 24, 'passarch').matrix_world = \
        Lb.Matrix.Translation((8.1, 0.05, 2.6)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'X')
    for k in range(9):   # kemer kenarı taşları
        a = math.pi - k * math.pi / 8
        box(8.1 + math.cos(a) * 0.98 - 0.08, 0.0, 2.6 + math.sin(a) * 0.98 - 0.08, 0.16, 0.12, 0.16, stone('#C9A47A'), bevel=0.03, name='archstone')
    sky = emit('#F6E3B8' if not old else '#b8ad9c', 1.6 if not old else 0.6)
    box(0.0, 1.0, 3.0, 0.05, 1.2, 0.8, sky, bevel=0, name='window')
    lathe(0, 0, 0, [(0.0, 0), (0.6, 0), (0.6, 0.05), (0.0, 0.05)], sky, 24, 'winarch').matrix_world = \
        Lb.Matrix.Translation((0.0, 1.6, 3.8)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'Y') @ Lb.Matrix.Rotation(math.radians(90), 4, 'Z')
    rnd = random.Random(31)
    chis = matte('#B8946A', rough=1)
    for k in range(60):   # keski izleri
        u, z = rnd.uniform(0.5, 9.5), rnd.uniform(0.6, 5.4)
        if k % 2:
            box(u, 0.0, z, 0.18, 0.015, 0.03, chis, bevel=0, name='chisel', rot=(0, 20, 0))
        else:
            box(0.0, u, z, 0.015, 0.18, 0.03, chis, bevel=0, name='chisel', rot=(-20, 0, 0))


def cave_niches(s=0):
    for (yy, zz) in ((2.0, 2.4), (4.4, 2.4), (6.8, 2.4)):
        box(0.0, yy, zz, 0.06, 1.4, 1.6, matte('#B8946A', rough=1, bump=0.4), bevel=0.01, name='niche')
        box(0.02, yy + 0.1, zz + 0.1, 0.06, 1.2, 1.3, matte('#7E6044', rough=1), bevel=0.01, name='nicein')
        box(0.0, yy + 0.05, zz + 0.05, 0.45, 1.3, 0.08, stone('#C9A47A'), bevel=0.02, name='ledge')
        prof = [(0.12, 0), (0.24, 0.12), (0.26, 0.35), (0.14, 0.52), (0.1, 0.6), (0.13, 0.64)]
        lathe(0.25, yy + 0.7, zz + 0.13, prof, clay('#B8693A'), 28, 'jug', cap_top=False)
    for (xx, zz) in ((2.4, 2.6), (4.6, 2.6)):
        box(xx, 0.0, zz, 1.6, 0.06, 1.4, matte('#A88660', rough=1, bump=0.4), bevel=0.01, name='niche')
        box(xx + 0.1, 0.02, zz + 0.1, 1.4, 0.06, 1.1, matte('#7E6044', rough=1), bevel=0.01, name='nicein')
        box(xx + 0.05, 0.0, zz + 0.05, 1.5, 0.45, 0.08, stone('#C9A47A'), bevel=0.02, name='ledge')
        lathe(xx + 0.8, 0.25, zz + 0.13, [(0.1, 0), (0.22, 0.15), (0.18, 0.38), (0.08, 0.45)], ceramic('#D9A23A'), 24, 'pot')


def tandir(s=0):
    x, y = 6.0, 6.0
    lathe(x, y, -0.02, [(1.0, 0), (0.95, 0.05), (0.7, 0.07), (0.62, 0.0)], stone('#9C7A56', bump=0.5), 40, 'rim', cap_top=False)
    cyl(x, y, -0.05, 0.62, 0.04, matte('#2a1408', rough=1), 32, 'pit')
    for k in range(8):
        a = k / 8 * math.tau
        sphere((x + math.cos(a) * 0.35, y + math.sin(a) * 0.35, 0.0), 0.1, emit('#FF6A20', 5), 8, 'coal')
    flame(x, y, 0.0, 0.55)
    lathe(x + 1.6, y + 0.4, 0, [(0.25, 0), (0.35, 0.3), (0.3, 0.5), (0.32, 0.52)], clay('#7A4A2A'), 24, 'pot', cap_top=False)
    for k in range(3):   # duvarda pişen ekmek hissi: tandır çubuğu
        cyl_axis((x - 0.6 + k * 0.6, y + 1.0, 0.02), (x - 0.4 + k * 0.6, y + 1.3, 0.9), 0.015, iron(), 6, 'rod')


def cave_bench(s=0):
    imgs = ['elibelinde_0.png', 'muska_2.png', 'nar_0.png'][s % 3]
    box(0.2, 1.0, 0, 1.6, 7.2, 1.1, stone('#E2C49C', bump=0.6), bevel=0.12, seg=3, name='bench')
    o = soft(0.25, 1.05, 1.1, 1.5, 7.1, 0.12, fabric(imgs, rep=(1, 4)), r=0.05)
    cols = [K, SAF, L_, '#6E3A5E']
    for k in range(4):
        c = soft(0.28, 1.4 + k * 1.7, 1.2, 0.45, 1.2, 0.8, fabric(['goz_0.png', 'akrep_1.png', 'yildiz_0.png', 'pitrak_1.png'][k]), r=0.13, puff=0.22)
        Lb.rotate(c, (0, 12, 0), (0.4, 2.0 + k * 1.7, 1.2))


def cave_lamps(s=0):
    for (x, y) in ((3.8, 8.9), (5.2, 9.1)):
        lathe(x, y, 0, [(0.2, 0), (0.36, 0.3), (0.36, 0.7), (0.2, 1.0), (0.16, 1.2), (0.2, 1.28)], clay('#B8693A'), 32, 'kup', cap_top=False)
    for yy in (3.0, 5.6):   # duvar kandilleri
        box(0.0, yy - 0.2, 4.4, 0.35, 0.4, 0.08, stone('#C9A47A'), bevel=0.02, name='shelf')
        lathe(0.2, yy, 4.48, [(0.0, 0), (0.12, 0.02), (0.14, 0.08), (0.05, 0.1)], clay('#9A6A3E'), 16, 'kandil')
        lathe(0.32, yy, 4.56, [(0.0, 0), (0.03, 0.03), (0.0, 0.14)], emit('#FFC060', 25), 8, 'flamek')
        point_light(0.4, yy, 4.75, 55, (1, 0.72, 0.4), 0.08)


# =============================================================================== çömlekçi
def fixed_comlek():
    tufts(2, 8)


def potter_wheel(s=0):
    x, y = 4.6, 4.4
    w = wood('#8A5A32', grain=1.2)
    box(x - 1.0, y - 1.0, 0, 2.0, 2.0, 0.3, w, bevel=0.03, name='frame')
    cyl_axis((x, y, 0.3), (x, y, 1.4), 0.06, iron(), 12, 'shaft')
    lathe(x, y, 0.32, [(0.75, 0), (0.75, 0.1)], wood('#6E4628'), 40, 'kickwheel')
    lathe(x, y, 1.38, [(0.5, 0), (0.52, 0.08)], wood('#A8703F'), 40, 'head')
    wet = matte('#B5532E', rough=0.25, coat=0.6, bump=0.15)
    lathe(x, y, 1.46, [(0.22, 0), (0.3, 0.12), (0.27, 0.3), (0.14, 0.42), (0.16, 0.48)], wet, 32, 'pot', cap_top=False)
    box(x + 1.1, y - 0.5, 0, 0.9, 1.0, 0.7, w, bevel=0.03, name='seat')
    lathe(x + 1.3, y + 0.8, 0, [(0.15, 0), (0.2, 0.25)], wood('#6E4220'), 16, 'bucket', cap_top=False)
    for k in range(3):   # araçlar
        cyl_axis((x - 0.8 + k * 0.15, y - 0.85, 0.31), (x - 0.5 + k * 0.15, y - 0.6, 0.31), 0.015, wood('#5E3519'), 5, 'tool')


def red_clay(s=0):
    x, y = 7.2, 6.8
    box(x - 1.3, y - 0.8, 0, 2.6, 1.6, 0.6, wood('#7C4E2A', grain=1.3), bevel=0.04, name='table')
    cm = matte('#B5532E', rough=0.6, bump=0.5, scale=8)
    for k in range(3):
        sphere((x - 0.7 + k * 0.7, y, 0.78), (0.34, 0.26, 0.2), cm, 18, 'clay', jitter=0.06, seed=k)
    lathe(x + 1.8, y + 0.6, 0, [(0.25, 0), (0.35, 0.6)], wood('#9A6A3E'), 24, 'bucket', cap_top=False)
    cyl(x + 1.8, y + 0.6, 0.5, 0.33, 0.02, water('#5aa0c8'), 24, 'water')
    cyl_axis((x - 1.2, y - 0.7, 0.62), (x - 0.5, y - 0.65, 0.62), 0.006, matte('#C9C9C9', metal=1, rough=0.3), 4, 'wire')


def jug_shelf(s=0):
    gl = [(clay('#B5532E'), None), (ceramic('#C46E3A'), '#F4E2C4'), (ceramic('#2F7A8A'), '#F2C94C')][s % 3]
    w = wood('#8A5A32', grain=1.2)
    for zz in (0.0, 1.0, 2.0):
        box(0.3, 2.0, zz, 1.0, 5.0, 0.12, w, bevel=0.02, name='shelf')
    for yy in (2.0, 6.9):
        box(0.3, yy, 0, 1.0, 0.1, 2.6, w, bevel=0.02, name='side')
    prof = [(0.14, 0), (0.26, 0.12), (0.3, 0.3), (0.2, 0.48), (0.11, 0.56), (0.1, 0.68), (0.14, 0.74)]
    for zz in (0.12, 1.12, 2.12):
        for k in range(4):
            yy = 2.6 + k * 1.15
            lathe(0.8, yy, zz, prof, gl[0], 32, 'jug', cap_top=False)
            tube([(0.8, yy + 0.12, 0.6 + zz), (0.8, yy + 0.32, 0.5 + zz), (0.8, yy + 0.28, 0.28 + zz)], 0.025, gl[0], 6, 'handle')
            if gl[1]:
                torus((0.8, yy, zz + 0.3), 0.3, 0.012, matte(gl[1], rough=0.3), 'z', 32)


def pottery_kiln(s=0):
    x, y = 7.4, 2.4
    lathe(x, y, 0, [(1.5, 0), (1.5, 1.1), (1.3, 1.6), (0.8, 2.05), (0.3, 2.2), (0.25, 2.5), (0.3, 2.55)], plaster('#C98A5E', 0.7), 48, 'kiln')
    box(x - 0.35, y + 1.42, 0.0, 0.7, 0.1, 0.7, matte('#1E0E06', rough=1), bevel=0, name='mouth')
    lathe(0, 0, 0, [(0.0, 0), (0.35, 0), (0.35, 0.1), (0.0, 0.1)], matte('#1E0E06', rough=1), 20, 'moutharch').matrix_world = \
        Lb.Matrix.Translation((x, y + 1.52, 0.7)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'X')
    flame(x, y + 1.3, 0.05, 0.45)
    for k in range(5):
        sphere((x + (k - 2) * 0.12, y + 1.2, 0.05), 0.07, emit('#FF6A20', 5), 8, 'coal')


# =============================================================================== güvercinlik
def fixed_guvercin():
    tufts(3)


def dove_rock(s=0):
    x, y = 4.0, 2.8
    peri(x, y, 5.6, 2.3 / 1.15, TUF2, cap=False, seed=21)
    peri(x + 2.2, y - 0.8, 4.2, 1.3 / 1.15, TUF, seed=22)
    dark = matte('#2a1a10', rough=1)
    for row, zz in enumerate((2.0, 3.0, 4.0)):   # güvercin delikleri
        for k in range(-2, 3):
            a = math.radians(45 + k * 14)
            r = 1.6 - row * 0.28
            box(x + math.cos(a) * r, y + math.sin(a) * r, zz + 0.1, 0.1, 0.12, 0.16, dark, bevel=0.01, name='hole', rot=(0, 0, math.degrees(a)))


def dove_paint(s=0):
    x, y = 4.0, 2.8
    white = matte('#FBF6EC', rough=0.85)
    red = matte('#C9452E', rough=0.7)
    for row, zz in enumerate((1.8, 2.8, 3.8)):
        r = 1.62 - row * 0.28
        for k in range(18):   # kireç badana bandı (kavisli)
            a = math.radians(20 + k * 3.0)
            box(x + math.cos(a) * r, y + math.sin(a) * r, zz, 0.03, 0.12, 0.22, white, bevel=0, name='band', rot=(0, 0, math.degrees(a)))
        for k in range(-2, 3):
            a = math.radians(45 + k * 14)
            torus((x + math.cos(a) * (r + 0.02), y + math.sin(a) * (r + 0.02), zz + 0.45), 0.1, 0.015, red, 'x', 16)


def _pigeon(x, y, z=0.0, a=0.0):
    body = matte('#9AA3AE', rough=0.6, sss=0.1)
    head = matte('#7E8794', rough=0.6)
    neck = matte('#5E9A8A', rough=0.3, coat=0.4)
    sphere((x, y, z + 0.22), (0.2, 0.12, 0.12), body, 14, 'body')
    sphere((x + 0.15, y, z + 0.34), 0.08, head, 12, 'head')
    sphere((x + 0.1, y, z + 0.29), (0.07, 0.07, 0.05), neck, 10, 'neck')
    box(x - 0.3, y - 0.05, z + 0.2, 0.15, 0.1, 0.03, matte('#6E7680'), bevel=0.01, name='tail')
    lathe(0, 0, 0, [(0.015, 0), (0.0, 0.05)], matte('#E6A23A'), 6, 'beak').matrix_world = Lb.Matrix.Translation((x + 0.22, y, z + 0.34)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'Y')
    for dy in (-0.04, 0.04):
        cyl_axis((x, y + dy, z), (x, y + dy, z + 0.12), 0.01, matte('#C8574A'), 4, 'leg')


def pigeons(s=0):
    for (x, y) in ((6.4, 6.0), (7.0, 6.6), (5.8, 7.0), (7.6, 5.6), (6.8, 7.6)):
        _pigeon(x, y)
    box(6.2, 6.3, 0, 1.2, 0.5, 0.25, wood('#8A5A32'), bevel=0.02, name='feeder')
    grain_ = matte(SAF, rough=0.7)
    for k in range(20):
        sphere((6.3 + (k % 10) * 0.1, 6.4 + (k // 10) * 0.2, 0.27), 0.025, grain_, 5, 'grain')
    for (x, y, z) in ((4.2, 4.6, 3.2), (3.4, 4.6, 2.2)):
        _pigeon(x, y, z)


def dove_vines(s=0):
    grape = matte(['#4A2A4E', '#7E9A3A', '#7A2E3E'][s % 3], rough=0.3, coat=0.5)
    rnd = random.Random(231)
    for r in range(3):
        y = 6.6 + r * 1.0
        for k in range(5):
            x = 1.0 + k * 1.0
            box(x - 0.04, y - 0.04, 0, 0.08, 0.08, 0.9, wood('#6B4426', axis='z'), bevel=0.01, name='stake')
            foliage(x, y, 0.75, 0.18, '#5E8A36', 7, 0.25, seed=r * 10 + k, flat=0.6)
            for j in range(10):
                sphere((x + 0.15 + rnd.uniform(-0.05, 0.05), y + 0.2 + rnd.uniform(-0.05, 0.05), 0.6 - (j // 3) * 0.07), 0.04, grape, 6, 'grape')


# =============================================================================== balon tepesi
def fixed_balon():
    tufts(4, 10)


def terrace(s=0):
    x, y, w, d = 3.0, 3.0, 5.0, 4.4
    for k in range(int(d / 0.4)):   # tahta döşeme
        box(x, y + k * 0.4 + 0.01, 0.18, w, 0.38, 0.12, wood(shade('#B8804C', 0.92 + 0.08 * (k % 3) / 2), grain=1.2, axis='x'), bevel=0.015, name='plank')
    box(x, y, 0, w, d, 0.18, wood('#7A4E2C'), bevel=0.02, name='joist')
    pw = wood('#7C4E2A', axis='z')
    for (px, py) in ((x, y + d), (x + w, y + d), (x + w, y)):
        box(px - 0.08, py - 0.08, 0.3, 0.16, 0.16, 1.0, pw, bevel=0.02, name='post')
    cyl_axis((x, y + d, 1.25), (x + w, y + d, 1.25), 0.05, pw, 10, 'rail')
    cyl_axis((x + w, y + d, 1.25), (x + w, y, 1.25), 0.05, pw, 10, 'rail')
    for k in range(12):
        t = k / 11
        cyl_axis((x + w * t, y + d, 0.3), (x + w * t, y + d, 1.25), 0.02, pw, 6, 'baluster')
        cyl_axis((x + w, y + d * t, 0.3), (x + w, y + d * t, 1.25), 0.02, pw, 6, 'baluster')


def terrace_cushions(s=0):
    o = box(3.4, 3.4, 0.3, 4.2, 1.6, 0.03, fabric('kocboynuzu_0.png', rep=(2, 1)), bevel=0.005, name='kilim')
    uv_project(o, 'fit')
    for k, img in enumerate(['goz_0.png', 'suyolu_2.png', 'yildiz_1.png', 'muska_0.png']):
        soft(3.5 + k * 1.05, 3.45, 0.33, 0.9, 0.7, 0.3, fabric(img), r=0.1, puff=0.2)


def tea_samovar(s=0):
    x, y = 6.8, 6.2
    box(x - 0.6, y - 0.5, 0.3, 1.2, 1.0, 0.5, wood('#7C4E2A', grain=1.2), bevel=0.03, name='table')
    prof = [(0.22, 0), (0.18, 0.08), (0.28, 0.2), (0.33, 0.5), (0.28, 0.75), (0.14, 0.82), (0.13, 1.0), (0.18, 1.05)]
    lathe(x, y, 0.8, prof, brass(), 40, 'samovar')
    tube([(x + 0.32, y, 1.2), (x + 0.45, y, 1.15), (x + 0.48, y, 1.05)], 0.025, brass(), 6, 'tap')
    lathe(x, y, 1.85, [(0.12, 0), (0.2, 0.08), (0.18, 0.22), (0.08, 0.28), (0.04, 0.34)], ceramic('#F6F1E6'), 24, 'teapot')
    for k in range(3):
        lathe(x - 0.9 + k * 0.3, y + 0.8, 0.3, [(0.045, 0), (0.035, 0.06), (0.055, 0.16)], glass('#B8341C'), 14, 'tea')


def big_balloon(s=0):
    col, col2, kil, rb = [('#D9452E', '#F2C94C', False, False), ('#B23A2E', '#F6EFE3', True, False), ('#2F6FA8', '#F2C94C', False, True)][s % 3]
    x, y, z, k = 2.0, 7.6, 3.4, 1.35
    gores = ['#D9452E', '#F2C94C', '#3E8E5A', '#2F6FA8', '#6E3A5E'] if rb else [col, col2]
    prof = [(0.12, 0), (0.35, 0.25), (0.85, 0.9), (1.0, 1.4), (0.92, 1.9), (0.6, 2.25), (0.0, 2.4)]
    n = 16
    for g in range(n):   # dilimler (gore): her biri ayrı renk
        bm = Lb.bmesh.new()
        a0, a1 = g / n * math.tau, (g + 1) / n * math.tau
        rings = []
        for r, zz in prof:
            ring = []
            for j in range(5):
                a = a0 + (a1 - a0) * j / 4
                bul = 1 + 0.04 * math.sin(j / 4 * math.pi)
                ring.append(bm.verts.new((x + math.cos(a) * r * k * bul, y + math.sin(a) * r * k * bul, z + zz * k)))
            rings.append(ring)
        for i in range(len(rings) - 1):
            for j in range(4):
                bm.faces.new((rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]))
        Lb._bm_obj('gore', bm, matte(gores[g % len(gores)], rough=0.45, sss=0.1), True)
    if kil:   # kilim bandı
        o = lathe(x, y, z + 1.15 * k, [(0.97 * k, 0), (1.0 * k, 0.25 * k), (0.99 * k, 0.45 * k)], fabric('elibelinde_0.png', rep=(6, 1)), 48, 'band',
                  cap_top=False, cap_bot=False)
        uv_project(o, 'fit')
    lathe(x, y, z - 0.25, [(0.12 * k, 0), (0.2 * k, 0.2)], iron(), 16, 'burnerring', cap_top=False, cap_bot=False)
    point_light(x, y, z + 0.1, 60, (1, 0.6, 0.3), 0.2)
    box(x - 0.3, y - 0.3, z - 1.25, 0.6, 0.6, 0.5, matte('#8A5A32', rough=0.9, bump=0.8, scale=30), bevel=0.04, name='basket')
    rope = matte('#5a3a22')
    for (dx, dy) in ((-0.28, -0.28), (0.28, -0.28), (-0.28, 0.28), (0.28, 0.28)):
        cyl_axis((x + dx, y + dy, z - 0.75), (x + dx * 0.5, y + dy * 0.5, z + 0.05), 0.012, rope, 4, 'rope')
    for (dx, dy) in ((-0.9, 0.5), (0.9, -0.5)):   # bağlama halatları (zemine)
        cyl_axis((x + dx * 0.3, y + dy * 0.3, z - 1.2), (x + dx, y + dy, 0), 0.012, rope, 4, 'tether')
        box(x + dx - 0.05, y + dy - 0.05, 0, 0.1, 0.1, 0.2, wood('#6B4426'), bevel=0.01, name='peg')


PROPS = {
    'fixed_peri': fixed_peri, 'fixed_magara': fixed_magara, 'fixed_comlek': fixed_comlek, 'fixed_guvercin': fixed_guvercin, 'fixed_balon': fixed_balon,
    'peri_path': peri_path, 'peri_house': peri_house, 'rock_stairs': rock_stairs, 'peri_lamps': peri_lamps,
    'cave_niches': cave_niches, 'tandir': tandir, 'cave_bench': cave_bench, 'cave_lamps': cave_lamps,
    'potter_wheel': potter_wheel, 'red_clay': red_clay, 'jug_shelf': jug_shelf, 'pottery_kiln': pottery_kiln,
    'dove_rock': dove_rock, 'dove_paint': dove_paint, 'pigeons': pigeons, 'dove_vines': dove_vines,
    'terrace': terrace, 'terrace_cushions': terrace_cushions, 'tea_samovar': tea_samovar, 'big_balloon': big_balloon,
}
