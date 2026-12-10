"""Köy Meydanı: çeşme, fırın, değirmen, kahvehane, pazar, düğün meydanı — el yapımı eşyalar."""
import math, random
from .lib import *  # noqa: F401,F403
from .lib import logs as log_pile
from . import lib as Lb
from .shells import K, L_, SAF, Z, M, CR, WALL, N


def fixed_cesme():
    """Meydanın ulu çınarı (sallanır) + kasaba hayatı."""
    with group('tree_8.4_6.6'):
        tree(8.4, 6.6, 5.2, '#4F7E2E' if not Lb.G.old else '#8a8e80', 21, 'plane')
    life_village('cesme')


def fixed_degirmen():
    mill_house()
    life_village('degirmen')


# =============================================================================== çeşme
def fountain_body(s=0):
    """Mermer meydan çeşmesi: kesme taş gövde, kemerli ayna taşı, yeşil kitabe, saçak + kubbe."""
    x0, w = 3.4, 3.2
    stone_wall_blocks(x0, 0.7, x0 + w, 0.7, 0, 3.4, '#E3D9C6', seed=121, course=0.42, depth=0.8)
    box(x0 - 0.2, 0.2, 3.4, w + 0.4, 1.0, 0.22, stone('#C9BBA3', bump=0.3), bevel=0.05, name='cornice')
    box(x0 - 0.1, 0.25, 3.62, w + 0.2, 0.9, 0.1, stone('#B8AA92'), bevel=0.03, name='cornice2')
    lathe(x0 + w / 2, 0.7, 3.72, [(0.8, 0), (0.75, 0.25), (0.5, 0.6), (0.0, 0.8)], stone('#D8CBB6', bump=0.25), 32, 'dome')
    lathe(x0 + w / 2, 0.7, 4.5, [(0.06, 0), (0.06, 0.25), (0.0, 0.3)], brass(), 12, 'alem')
    marble = stone('#EDE4D3', bump=0.15, scale=1.2)
    box(x0 + 0.5, 1.1, 0.6, w - 1.0, 0.06, 1.6, marble, bevel=0.02, name='ayna')
    for k in range(13):   # kemer
        a = math.pi - k * math.pi / 12
        cx_, cz = x0 + w / 2 + math.cos(a) * 1.1, 2.2 + math.sin(a) * 0.9
        box(cx_ - 0.1, 1.1, cz - 0.1, 0.2, 0.12, 0.2, stone('#CDBFA6'), bevel=0.03, name='arch')
    box(x0 + 0.7, 1.12, 2.55, w - 1.4, 0.05, 0.45, matte('#2F6F5E', rough=0.35, coat=0.4), bevel=0.01, name='kitabe')
    for k in range(5):
        box(x0 + 0.85 + k * 0.38, 1.16, 2.68, 0.2, 0.02, 0.18, matte('#D9A23A', rough=0.3, metal=0.8), bevel=0.005, name='hat')


def fountain_spouts(s=0):
    wm = water('#BEE6F5')
    for k, x in enumerate((4.2, 5.0, 5.8)):
        lathe(x, 1.1, 1.6, [(0.08, 0), (0.06, 0.15), (0.05, 0.35)], brass(), 12, 'lule', cap_top=True)
        o = cyl_axis((x, 1.1, 1.6), (x, 1.48, 1.6), 0.04, brass(), 12, 'spout')
        tube([(x, 1.48, 1.6), (x, 1.6, 1.4), (x, 1.7, 1.0), (x, 1.75, 0.72)], 0.03, wm, 8, 'stream')
        torus((x, 1.75, 0.72), 0.12, 0.01, water('#EAF8FD'), 'z', 20)


def fountain_trough(s=0):
    stone_wall_blocks(3.4, 1.65, 6.6, 1.65, 0, 0.7, '#C9BBA3', seed=131, course=0.35, depth=1.0)
    box(3.35, 1.1, 0.7, 3.3, 1.1, 0.08, stone('#B8AA92'), bevel=0.03, name='lip')
    box(3.55, 1.25, 0.6, 2.9, 0.8, 0.14, water(), bevel=0, name='water')


def plane_bench(s=0):
    x, y = 4.2, 6.8
    if s == 0:   # taş seki
        stone_wall_blocks(x, y + 0.5, x + 2.6, y + 0.5, 0, 0.6, '#BFB09A', seed=141, course=0.3, depth=1.0)
        box(x - 0.05, y - 0.05, 0.6, 2.7, 1.1, 0.12, stone('#D8CBB6', bump=0.3), bevel=0.04, name='top')
    else:        # ahşap sedir (2: kilimli)
        w = wood('#8A5A32', grain=1.3)
        for dx in (0.1, 2.3):
            for dy in (0.1, 0.75):
                box(x + dx, y + dy, 0, 0.15, 0.15, 0.55, w, bevel=0.02, name='leg')
        box(x, y, 0.5, 2.6, 1.0, 0.1, w, bevel=0.02, name='seat')
        box(x, y - 0.05, 0.6, 2.6, 0.08, 0.6, w, bevel=0.02, name='back')
        if s == 2:
            soft(x + 0.05, y + 0.05, 0.6, 2.5, 0.9, 0.14, fabric('elibelinde_0.png', rep=(2, 1)), r=0.05, puff=0.1)


# =============================================================================== fırın
def dome_oven(s=0):
    """Tuğla kubbeli köy fırını: tuğla kaide, sıvalı kubbe, baca, kemerli ağız."""
    x, y = 2.6, 3.0
    rnd = random.Random(151)
    for r in range(3):   # tuğla kaide
        for k in range(8):
            bc = shade('#C9A27A', rnd.uniform(0.85, 1.1))
            box(x - 1.7 + k * 0.425 + (0.2 if r % 2 else 0), y + 1.62, r * 0.27, 0.4, 0.08, 0.25, matte(bc, rough=0.9, bump=0.3), bevel=0.01, name='brick')
            box(x + 1.62, y - 1.7 + k * 0.425 + (0.2 if r % 2 else 0), r * 0.27, 0.08, 0.4, 0.25, matte(bc, rough=0.9, bump=0.3), bevel=0.01, name='brick')
    box(x - 1.7, y - 1.7, 0, 3.4, 3.4, 0.8, matte('#9a7650', rough=1), bevel=0.03, name='core')
    lathe(x, y, 0.8, [(1.55, 0), (1.55, 0.3), (1.35, 0.9), (0.9, 1.35), (0.3, 1.55), (0.0, 1.58)], plaster('#E3C29C', 0.6), 48, 'dome')
    lathe(x + 0.6, y - 0.6, 2.0, [(0.2, 0), (0.18, 0.9), (0.24, 0.95), (0.24, 1.05)], plaster('#B8946A', 0.6), 16, 'chimney')
    # kemerli ağız (ön sağ yüz x=x+1.72)
    box(x + 1.66, y - 0.45, 0.85, 0.06, 0.9, 0.6, matte('#1E120A', rough=1), bevel=0, name='mouth')
    for k in range(9):
        a = math.pi - k * math.pi / 8
        box(x + 1.65, y + math.cos(a) * 0.52 - 0.07, 1.45 + math.sin(a) * 0.35 - 0.07, 0.12, 0.14, 0.14, matte('#A8703F', rough=0.9), bevel=0.02, name='archbrick')
    box(x + 1.65, y - 0.6, 0.78, 0.5, 1.2, 0.08, stone('#9C8D78'), bevel=0.02, name='sill')
    cyl_axis((x + 2.2, y + 0.9, 0.0), (x + 1.8, y + 0.7, 2.0), 0.03, wood('#8A5A32'), 8, 'kurek')
    box(x + 1.7, y + 0.6, 1.95, 0.4, 0.3, 0.03, wood('#A8703F'), bevel=0.01, name='kurekblade', rot=(0, 70, 0))


def firewood(s=0):
    x, y = 6.4, 0.6
    bark = matte('#6E4A2C', rough=0.95, bump=0.7, scale=8)
    end = matte('#C49A6A', rough=0.8)
    ring = matte('#8A5A32', rough=0.8)
    for r in range(3):
        for k in range(4 - r):
            lx, lz = x + k * 0.5 + r * 0.25, r * 0.43
            cyl_axis((lx + 0.23, y, lz + 0.23), (lx + 0.23, y + 1.8, lz + 0.23), 0.22, bark, 14, 'log')
            o = cyl_axis((lx + 0.23, y + 1.8, lz + 0.23), (lx + 0.23, y + 1.82, lz + 0.23), 0.2, end, 14, 'end')
            torus((lx + 0.23, y + 1.825, lz + 0.23), 0.1, 0.012, ring, 'y', 16)
    cyl_axis((x + 2.2, y + 2.2, 0), (x + 2.5, y + 2.5, 0.9), 0.025, wood('#8A5A32'), 8, 'axe')
    box(x + 2.45, y + 2.45, 0.85, 0.25, 0.05, 0.15, iron(), bevel=0.01, name='axehead', rot=(0, 0, 45))


def bread_table(s=0):
    x, y = 5.6, 5.0
    lw = wood('#6B4426', axis='z')
    for dx, dy in ((0.1, 0.1), (2.3, 0.1), (0.1, 1.1), (2.3, 1.1)):
        box(x + dx, y + dy, 0, 0.15, 0.15, 1.2, lw, bevel=0.02, name='leg')
    box(x, y, 1.2, 2.6, 1.4, 0.14, wood('#C49A6A', grain=1.2), bevel=0.03, name='top')
    o = box(x + 0.1, y + 0.1, 1.34, 2.4, 1.2, 0.01, fabric(col='#F6EFE3'), bevel=0, name='cloth')
    crust = matte('#C98A4A', rough=0.75, bump=0.3)
    for k in range(4):   # somunlar
        sphere((x + 0.45 + k * 0.55, y + 0.7, 1.45), (0.24, 0.16, 0.12), crust, 20, 'loaf', jitter=0.02, seed=k)
        for j in range(3):
            box(x + 0.35 + k * 0.55 + j * 0.08, y + 0.6, 1.55, 0.02, 0.2, 0.01, matte('#E3C090'), bevel=0, name='score')
    lathe(x + 2.2, y + 0.4, 1.34, [(0.25, 0), (0.3, 0.2), (0.32, 0.22)], matte('#B8955E', rough=0.9, bump=0.8, scale=25), 20, 'basket', cap_top=False)
    for j in range(5):
        sphere((x + 2.2 + (j - 2) * 0.08, y + 0.4, 1.55), (0.1, 0.06, 0.04), matte('#D9A060'), 8, 'simit')


def oven_fire(s=0):
    x, y = 2.6, 3.0
    log_pile(x + 1.4, y, 0.86, 2, 0.5, 0.05, ang=90)
    flame(x + 1.55, y, 0.9, 0.45)
    tx, ty = 5.4, 2.8
    box(tx, ty, 0, 1.6, 1.0, 0.65, wood('#8A5A32'), bevel=0.03, name='stand')
    lathe(tx + 0.8, ty + 0.5, 0.65, [(0.0, 0), (0.9, 0), (0.92, 0.06)], copper(), 4, 'tray', scale_y=0.66)
    crust = [matte('#C98A4A', rough=0.75), matte('#D9A060', rough=0.75), matte('#E8C48A', rough=0.8)][s]
    for k in range(3):
        if s == 0:
            sphere((tx + 0.35 + k * 0.5, ty + 0.5, 0.82), (0.22, 0.17, 0.13), crust, 18, 'somun')
        elif s == 1:   # pide: kenarları kıvrık, ortası yumurtalı
            sphere((tx + 0.35 + k * 0.5, ty + 0.5, 0.76), (0.15, 0.35, 0.05), crust, 18, 'pide')
            sphere((tx + 0.35 + k * 0.5, ty + 0.5, 0.79), (0.08, 0.2, 0.02), matte('#F2C230', rough=0.4), 12, 'egg')
        else:
            lathe(tx + 0.35 + k * 0.5, ty + 0.5, 0.72, [(0.0, 0.06), (0.24, 0.03), (0.26, 0.0)], crust, 24, 'bazlama')


# =============================================================================== değirmen
def mill_house():
    """Taş değirmen evi: kesme taş duvar, kiremit çatı, ahşap kapı, küçük pencere."""
    old = Lb.G.old
    stone_wall_blocks(0.6, 3.45, 4.6, 3.45, 0, 3.2, '#C9BBA3', seed=161, course=0.4, depth=0.3)
    stone_wall_blocks(4.45, 0.6, 4.45, 3.6, 0, 3.2, '#C2B49C', seed=162, course=0.4, depth=0.3)
    box(0.6, 0.6, 0, 3.7, 2.85, 3.2, stone('#B7A68C'), bevel=0, name='core')
    rnd = random.Random(163)
    ang = math.degrees(math.atan2(1.4, 1.75))
    box(0.4, 0.5, 3.2, 4.6, 3.2, 0.12, wood('#6B4426'), bevel=0.02, name='eaves')
    for side in (-1, 1):   # çatı: yarım silindir kiremit sıraları
        for r in range(7):
            t = (r + 0.5) / 7
            yy = 2.1 + side * t * 2.2
            zz = 4.6 - t * 1.4 + 0.12
            for c in range(16):
                xx = 0.4 + c * 0.3
                cl = clay(shade('#A8442E' if not old else '#8a6a60', rnd.uniform(0.85, 1.12)))
                cyl_axis((xx, yy - side * 0.18, zz + 0.12 * (0.18 / 0.31)), (xx, yy + side * 0.17, zz - 0.11), 0.13, cl, 10, 'tile')
    box(0.3, 2.02, 4.58, 4.8, 0.16, 0.12, clay('#8E3426'), bevel=0.03, name='ridge')
    for side in (-1, 1):   # alın üçgeni (sağ yüz)
        pass
    quad([(4.6, 0.5, 3.2), (4.6, 3.7, 3.2), (4.6, 2.1, 4.55)], plaster('#D8CBB6'), 'gable')
    w = wood('#6B4426', grain=1.5, axis='z')
    box(4.6, 1.4, 0, 0.08, 1.0, 2.0, w, bevel=0.02, name='door')
    for zz in (0.4, 1.5):
        box(4.66, 1.45, zz, 0.03, 0.9, 0.08, iron(), bevel=0.005, name='strap')
    box(4.6, 2.9, 1.8, 0.06, 0.5, 0.6, matte('#2a1a10'), bevel=0, name='window')
    box(4.6, 2.85, 1.75, 0.1, 0.6, 0.08, wood('#5E3519'), bevel=0.01, name='sill')


def mill_channel(s=0):
    stone_wall_blocks(0, 3.85, N, 3.85, -0.05, 0.2, '#8f806b', seed=171, course=0.25, depth=0.15)
    stone_wall_blocks(0, 4.75, N, 4.75, -0.05, 0.2, '#8f806b', seed=172, course=0.25, depth=0.15)
    box(0, 3.92, -0.02, N, 0.76, 0.1, water('#5FA8C8'), bevel=0, name='water')
    for k in range(9):
        torus((0.6 + k * 1.1, 4.3, 0.09), 0.18, 0.008, water('#EAF8FD'), 'z', 16)


def mill_wheel(s=0):
    xc, y, zc, r = 2.6, 3.85, 1.5, 1.4
    w = wood('#7C4E2A', grain=1.3)
    for yy in (y, y + 0.35):
        torus((xc, yy, zc), r - 0.08, 0.07, w, 'y', 48)
        torus((xc, yy, zc), r * 0.55, 0.05, w, 'y', 32)
    for k in range(16):   # kanatlar
        a = k / 16 * math.tau
        px, pz = xc + math.cos(a) * (r - 0.1), zc + math.sin(a) * (r - 0.1)
        box(px - 0.12, y, pz - 0.03, 0.24, 0.35, 0.06, wood('#9C6A3E'), bevel=0.01, name='paddle', rot=(0, -math.degrees(a), 0), pivot=(px, y + 0.17, pz))
    for k in range(8):
        a = k * math.pi / 4
        cyl_axis((xc, y + 0.17, zc), (xc + math.cos(a) * r, y + 0.17, zc + math.sin(a) * r), 0.04, wood('#5a3a22'), 8, 'spoke')
    cyl_axis((xc, y - 0.4, zc), (xc, y + 0.6, zc), 0.12, iron(), 16, 'axle')
    for k in range(5):   # damlalar
        a = math.radians(200 + k * 20)
        sphere((xc + math.cos(a) * r, y + 0.2, zc + math.sin(a) * r - 0.1), 0.04, water('#DDF3FB'), 8, 'drop')


def millstone(s=0):
    x, y = 6.8, 6.6
    lathe(x, y, 0, [(1.0, 0), (1.02, 0.4), (1.0, 0.45)], stone('#9C8D78', bump=0.7), 48, 'base')
    lathe(x, y, 0.45, [(0.95, 0), (0.97, 0.38), (0.15, 0.4), (0.15, 0.3), (0.0, 0.3)], stone('#A89880', bump=0.9), 48, 'runner')
    for k in range(12):   # yarıklar
        a = k / 12 * math.tau
        box(x + math.cos(a) * 0.55 - 0.3, y + math.sin(a) * 0.55 - 0.02, 0.84, 0.6, 0.04, 0.02, matte('#5a4a3a'), bevel=0, name='groove',
            rot=(0, 0, math.degrees(a)))
    cyl_axis((x, y, 0.85), (x, y, 1.6), 0.06, iron(), 10, 'spindle')
    lathe(x, y, 1.55, [(0.0, 0), (0.15, 0.25), (0.4, 0.7), (0.42, 0.75)], wood('#8A5A32'), 4, 'hopper', cap_top=False)
    sphere((x, y, 0.92), (0.4, 0.4, 0.05), matte('#F4EEE2', rough=0.9), 16, 'flour')


def flour_sacks(s=0):
    col = ['#EDE4D3', '#E8C860', '#D9CCA8'][s]
    burlap = matte('#D8CBB6', rough=0.95, bump=0.9, scale=40)
    for i, (x, y) in enumerate(((2.2, 6.8), (3.2, 6.9), (2.7, 7.8), (3.7, 7.9))):
        lathe(x, y, 0, [(0.38, 0), (0.45, 0.15), (0.46, 0.6), (0.38, 0.85), (0.3, 0.92), (0.0, 0.94)], burlap, 32, 'sack')
        sphere((x, y, 0.92), (0.28, 0.28, 0.08), matte(col, rough=0.9), 16, 'flour')
        box(x - 0.15, y + 0.43, 0.3, 0.3, 0.02, 0.25, matte('#9C3A2A'), bevel=0, name='stamp')


# =============================================================================== kahvehane
def coffee_pergola(s=0):
    pw = wood('#7C4E2A', axis='z')
    for (x, y) in ((2.0, 3.0), (2.0, 7.4), (7.0, 3.0), (7.0, 7.4)):
        box(x, y, 0, 0.22, 0.22, 3.4, pw, bevel=0.03, name='post')
    for y in (2.95, 7.35):
        box(1.9, y, 3.4, 5.4, 0.3, 0.2, wood('#8A5A32'), bevel=0.03, name='beam')
    for k in range(7):
        t = 2.0 + k * 0.85
        box(t, 2.9, 3.6, 0.14, 4.7, 0.12, wood('#8A5A32'), bevel=0.02, name='lath')
    vine = matte('#5E3A22', rough=0.9)
    tube([(2.1 + 0.1 * math.sin(t * 6), 3.1 + 0.1 * math.cos(t * 6), t * 3.6) for t in [i / 14 for i in range(15)]], 0.04, vine, 6, 'vine')
    for y0 in (3.25, 7.15):
        foliage(4.6, y0, 3.82, 0.36, '#6E9A3A', 18, 1.0, seed=int(y0 * 10), flat=0.25, flowers='#B38BE0' if y0 < 4 else None)
    for k in range(6):   # asılı bakır fener
        if k % 2:
            continue
        x = 2.8 + k * 0.85
        cyl_axis((x, 5.2, 3.6), (x, 5.2, 3.1), 0.006, iron(), 4, 'chain')
        lathe(x, 5.2, 2.85, [(0.06, 0), (0.12, 0.05), (0.12, 0.22), (0.04, 0.27)], copper(), 12, 'lantern')
        point_light(x, 5.2, 2.95, 35, (1, 0.75, 0.45), 0.05)


def straw_chairs(s=0):
    lw = wood('#6B4426', axis='z')
    straw = matte('#D9B86A', rough=0.95, bump=1.0, scale=40)
    for (x, y) in ((3.2, 4.2), (5.6, 4.2), (3.2, 6.2), (5.6, 6.2)):
        for dx, dy in ((0, 0), (0.55, 0), (0, 0.55), (0.55, 0.55)):
            box(x + dx, y + dy, 0, 0.07, 0.07, 0.7 if dx else 1.5, lw, bevel=0.01, name='leg')
        box(x, y, 0.66, 0.62, 0.62, 0.07, straw, bevel=0.02, name='seat')
        for zz in (0.95, 1.2, 1.42):
            box(x, y + 0.02, zz, 0.07, 0.56, 0.05, lw, bevel=0.01, name='slat')
        for zz in (0.25,):
            box(x, y + 0.03, zz, 0.62, 0.03, 0.03, lw, bevel=0.005, name='stretch')


def cezve_stove(s=0):
    x, y = 8.4, 1.4
    stone_wall_blocks(x - 0.6, y, x + 0.6, y, 0, 1.0, '#9C8D78', seed=181, course=0.33, depth=1.2)
    box(x + 0.6, y - 0.3, 0.1, 0.04, 0.6, 0.4, emit('#FF6A1E', 6), bevel=0, name='mouthglow')
    box(x + 0.6, y - 0.32, 0.0, 0.4, 0.64, 0.08, stone('#8E7E6A'), bevel=0.02, name='hearth')
    flame(x + 0.8, y, 0.08, 0.38)
    for k in range(5):
        sphere((x + 0.7 + k * 0.05, y - 0.15 + k * 0.07, 0.1), 0.035, emit('#FF5A14', 6), 8, 'ember')
    glow_floor(x + 1.0, y, 0.7, '#FF8A3A', 2.2, 0.45)
    box(x - 0.65, y - 0.65, 1.0, 1.3, 1.3, 0.06, iron(), bevel=0.02, name='plate')
    box(x - 0.4, y - 0.5, 1.06, 0.8, 0.3, 0.08, matte('#D9C29A', rough=0.9), bevel=0.01, name='sand')
    for k in range(2):
        lathe(x - 0.2 + k * 0.4, y - 0.35, 1.08, [(0.0, 0), (0.1, 0), (0.13, 0.12), (0.09, 0.2), (0.11, 0.24)], copper(), 20, 'cezve', cap_top=False)
        cyl_axis((x - 0.2 + k * 0.4, y - 0.25, 1.25), (x - 0.2 + k * 0.4, y + 0.3, 1.38), 0.02, brass(), 6, 'handle')
    lathe(x, y + 0.35, 1.06, [(0.0, 0), (0.15, 0), (0.14, 0.12)], ceramic('#F7F3E8'), 16, 'cup')


def tavla_table(s=0):
    col = ['#8A5A32', '#5a3a22', K][s]
    x, y = 4.2, 5.1
    lathe(x + 0.6, y + 0.4, 0, [(0.3, 0), (0.08, 0.1), (0.07, 0.9), (0.1, 0.95)], wood('#6B4426'), 16, 'ped')
    box(x, y - 0.1, 0.95, 1.3, 1.0, 0.08, wood('#A8703F', grain=1.2), bevel=0.02, name='top')
    tb = wood(col, grain=1.4) if s != 2 else matte(K, rough=0.4, coat=0.5)
    box(x + 0.1, y, 1.03, 1.1, 0.8, 0.08, tb, bevel=0.015, name='tavla')
    ivory, dark = matte('#F6EFE3', rough=0.4), matte('#3A2416', rough=0.4)
    for k in range(12):   # oklar
        for side in (0, 1):
            xx = x + 0.17 + (k % 6) * 0.08 + (0.52 if k >= 6 else 0)
            yy = y + 0.05 + side * 0.7
            tip = y + 0.4 - (0.05 if side else -0.05)
            quad([(xx - 0.03, yy, 1.112), (xx + 0.03, yy, 1.112), (xx, tip, 1.112)], ivory if k % 2 else matte('#8A3020', rough=0.5), 'point')
    for k in range(5):
        cyl(x + 0.25 + k * 0.08, y + 0.15, 1.11, 0.035, 0.02, ivory if k % 2 else dark, 16, 'checker')
    for k in range(2):
        box(x + 0.75 + k * 0.12, y + 0.4, 1.11, 0.06, 0.06, 0.06, ivory, bevel=0.01, name='dice')
    lathe(x + 1.0, y + 0.65, 1.03, [(0.0, 0), (0.07, 0), (0.06, 0.1)], glass('#B8541C'), 12, 'tea')


# =============================================================================== pazar
def market_stalls(s=0):
    lw = wood('#6B4426', axis='z')
    for (x, y) in ((1.0, 1.4), (4.2, 1.4), (7.2, 1.4)):
        for dx, dy in ((0, 0), (2.2, 0), (0, 1.1), (2.2, 1.1)):
            box(x + dx, y + dy, 0, 0.14, 0.14, 1.1, lw, bevel=0.02, name='leg')
        box(x - 0.1, y - 0.1, 1.1, 2.5, 1.4, 0.12, wood('#A8703F', grain=1.2), bevel=0.03, name='top')
        box(x - 0.1, y + 1.28, 0.75, 2.5, 0.04, 0.35, wood('#8A5A32'), bevel=0.01, name='apron')


def market_awnings(s=0):
    imgs = ['suyolu_0.png', 'sacbagi_1.png', None][s]
    lw = wood('#6B4426', axis='z')
    for i, (x, y) in enumerate(((1.0, 1.4), (4.2, 1.4), (7.2, 1.4))):
        for dx in (0, 2.2):
            box(x + dx, y - 0.2, 1.22, 0.1, 0.1, 1.95, lw, bevel=0.01, name='post')
        bm = Lb.bmesh.new()
        cols, rows = 16, 8
        vs = []
        for r in range(rows + 1):
            t = r / rows
            row = []
            for c in range(cols + 1):
                u = c / cols
                row.append(bm.verts.new((x - 0.2 + u * 2.7, y - 0.3 + t * 1.9, 3.2 - t * 0.7 - math.sin(t * math.pi) * 0.1)))
            vs.append(row)
        for r in range(rows):
            for c in range(cols):
                bm.faces.new((vs[r][c], vs[r][c + 1], vs[r + 1][c + 1], vs[r + 1][c]))
        m = fabric(imgs, rep=(2, 1)) if imgs else fabric(col='#E8DCC6')
        o = Lb._bm_obj('awning', bm, m, True)
        uv_project(o, 'fit')
        o.modifiers.new('sol', 'SOLIDIFY').thickness = 0.02
        for k in range(9):   # dilimli saçak
            sphere((x - 0.1 + k * 0.3, y + 1.6, 2.44), (0.13, 0.02, 0.1), matte(K if s != 2 else '#C9BBA3', rough=0.7), 8, 'scallop')


def fruit_baskets(s=0):
    fr = [('#C8372D', '#E6C84A'), ('#E6A23A', '#7A9A3A'), ('#6E3A5E', '#C49A6A')]
    rnd = random.Random(191)
    wicker = matte('#B8873A', rough=0.9, bump=0.9, scale=25)
    for i, (x, y) in enumerate(((1.6, 1.8), (4.8, 1.8), (7.8, 1.8))):
        for k in range(2):
            bx = x + k * 1.1
            lathe(bx, y + 0.3, 1.22, [(0.28, 0), (0.38, 0.28), (0.4, 0.3)], wicker, 24, 'basket', cap_top=False)
            torus((bx, y + 0.3, 1.52), 0.4, 0.03, matte('#8A5A32'), 'z', 24)
            for j in range(18):
                a = rnd.random() * math.tau
                rr = math.sqrt(rnd.random()) * 0.3
                sphere((bx + math.cos(a) * rr, y + 0.3 + math.sin(a) * rr, 1.5 + (0.3 - rr) * 0.4), 0.1,
                       matte(fr[i][(j + k) % 2], rough=0.35, coat=0.3, sss=0.1), 12, 'fruit')


def kilim_stand(s=0):
    x, y = 1.2, 6.0
    lw = wood('#6B4426', axis='z')
    for dy in (0, 3.2):
        box(x, y + dy - 0.05, 0, 0.12, 0.12, 2.9, lw, bevel=0.015, name='post')
    cyl_axis((x + 0.06, y - 0.1, 2.88), (x + 0.06, y + 3.3, 2.88), 0.05, wood('#7C4E2A'), 10, 'bar')
    for i, img in enumerate(['elibelinde_0.png', 'kocboynuzu_2.png']):
        y0 = y + 0.1 + i * 1.55
        cloth('L', y0, 0.5, 1.45, 2.3, fabric(img), folds=2, depth=0.03, off=x + 0.06, name='kilim')
    for k, img in enumerate(['muska_1.png', 'pitrak_2.png', 'yildiz_2.png']):   # katlanmış kilim yığını
        o = box(x + 1.0, y + 0.6, k * 0.15, 1.4, 1.0, 0.14, fabric(img), bevel=0.04, name='folded')
        uv_project(o, 'fit')


# =============================================================================== düğün meydanı
def square_swept(s=0):
    rnd = random.Random(201)
    y = 1.2
    while y < 8.8 - 0.05:
        h = min(rnd.uniform(0.6, 1.0), 8.8 - y)
        x = 1.2
        while x < 8.8 - 0.05:
            w = min(rnd.uniform(0.7, 1.3), 8.8 - x)
            c = shade(rnd.choice(['#D8CBB6', '#C9BBA3', '#E3D7C3']), rnd.uniform(0.9, 1.06))
            box(x + 0.04, y + 0.04, -0.02, w - 0.08, h - 0.08, 0.08, stone(c, 0.5), bevel=0.05, seg=2, name='paver')
            x += w
        y += h


def flags_lanterns(s=0):
    poles = [(1.0, 1.0), (9.0, 1.0), (1.0, 9.0)]
    lw = wood('#7C4E2A', axis='z')
    for (x, y) in poles:
        box(x - 0.08, y - 0.08, 0, 0.16, 0.16, 4.2, lw, bevel=0.02, name='pole')
    cord = matte('#3a2a1a')
    for (a, b) in ((poles[0], poles[1]), (poles[0], poles[2])):
        pts = []
        for k in range(21):
            t = k / 20
            pts.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, 4.0 - math.sin(t * math.pi) * 0.7))
        tube(pts, 0.012, cord, 4, 'cord')
        for k in range(1, 20):
            px, py, pz = pts[k]
            if k % 3 == 0:   # kâğıt fener
                lathe(px, py, pz - 0.45, [(0.0, 0), (0.12, 0.05), (0.15, 0.2), (0.12, 0.35), (0.0, 0.4)], emit('#FFD98A', 3.5), 16, 'lantern')
                point_light(px, py, pz - 0.25, 18, (1, 0.8, 0.5), 0.1)
            else:   # üçgen flama
                col = [K, SAF, L_, Z][k % 4]
                d = ((b[0] - a[0]) / 20 * 0.4, (b[1] - a[1]) / 20 * 0.4)
                quad([(px - d[0], py - d[1], pz), (px + d[0], py + d[1], pz), (px, py, pz - 0.4)], matte(col, rough=0.6), 'pennant', uv=None)


def drum_zurna(s=0):
    x, y = 8.2, 2.0
    lw = wood('#6B4426')
    for dx in (-0.4, 0.4):
        cyl_axis((x + dx, y - 0.3, 0), (x + dx * 0.5, y, 0.95), 0.03, lw, 6, 'stand')
        cyl_axis((x + dx, y + 0.3, 0), (x + dx * 0.5, y, 0.95), 0.03, lw, 6, 'stand')
    o = cyl_axis((x, y - 0.45, 1.3), (x, y + 0.45, 1.3), 0.6, matte('#B23A2E', rough=0.45, coat=0.3), 32, 'drum')
    for yy in (y - 0.46, y + 0.46):
        cyl_axis((x, yy, 1.3), (x, yy + (0.01 if yy > y else -0.01), 1.3), 0.62, matte('#EDE4D3', rough=0.6), 32, 'skin')
        torus((x, yy, 1.3), 0.62, 0.035, brass(), 'y', 32)
    for k in range(10):   # çapraz ipler
        a = k / 10 * math.tau
        cyl_axis((x + math.cos(a) * 0.6, y - 0.45, 1.3 + math.sin(a) * 0.6), (x + math.cos(a + 0.6) * 0.6, y + 0.45, 1.3 + math.sin(a + 0.6) * 0.6),
                 0.01, matte('#D9A23A'), 4, 'rope')
    cyl_axis((x + 0.5, y + 0.6, 0.0), (x + 0.2, y + 0.6, 1.0), 0.02, wood('#8A5A32'), 6, 'tokmak')
    zx, zy = 8.6, 3.4
    box(zx - 0.4, zy - 0.3, 0, 0.8, 0.6, 0.7, wood('#8A5A32'), bevel=0.03, name='table')
    lathe(0, 0, 0, [(0.03, 0), (0.035, 0.5), (0.06, 0.65), (0.14, 0.75)], wood('#7C4E2A', grain=1.4), 16, 'zurna').matrix_world = \
        Lb.Matrix.Translation((zx - 0.35, zy, 0.78)) @ Lb.Matrix.Rotation(math.radians(80), 4, 'Y')


def bride_kilim(s=0):
    img = ['nar_0.png', 'hayatagaci_0.png', 'yildiz_1.png'][s]
    kilim_rug(3.0, 3.0, 3.6, 4.4, img, z=0.0, thick=0.04)


# =============================================================================== köy hayatı (sabit canlılar, saksılar)
def _pot(x, y, col):
    lathe(x, y, 0, [(0.15, 0), (0.25, 0.35), (0.28, 0.38)], clay('#C4693A'), 24, 'pot')
    foliage(x, y, 0.55, 0.15, '#4F7E2E', 7, 0.15, seed=int(x * 7 + y), flowers=col)


def _cat(x, y):
    fur = matte('#D98A3A', rough=0.9, bump=0.6, scale=30)
    sphere((x, y, 0.2), (0.32, 0.2, 0.18), fur, 16, 'body')
    sphere((x + 0.3, y, 0.36), 0.14, fur, 14, 'head')
    for dy in (-0.07, 0.07):
        lathe(x + 0.32, y + dy, 0.45, [(0.05, 0), (0.0, 0.09)], fur, 6, 'ear')
    tube([(x - 0.3, y, 0.2), (x - 0.45, y + 0.15, 0.1), (x - 0.35, y + 0.35, 0.05)], 0.035, fur, 6, 'tail')


def _chicken(x, y, col='#F3EEE4'):
    m = matte(col, rough=0.8, bump=0.5, scale=30)
    sphere((x, y, 0.28), (0.2, 0.14, 0.16), m, 14, 'body')
    sphere((x + 0.15, y, 0.46), 0.08, m, 12, 'head')
    lathe(x + 0.15, y, 0.53, [(0.03, 0), (0.0, 0.07)], matte('#C8241C'), 6, 'comb')
    lathe(0, 0, 0, [(0.02, 0), (0.0, 0.06)], matte('#E8A23A'), 6, 'beak').matrix_world = Lb.Matrix.Translation((x + 0.22, y, 0.46)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'Y')
    for dy in (-0.05, 0.05):
        cyl_axis((x, y + dy, 0), (x, y + dy, 0.14), 0.012, matte('#E8A23A'), 4, 'leg')
    sphere((x - 0.2, y, 0.38), (0.07, 0.05, 0.12), m, 8, 'tailf')


def life_village(key):
    if Lb.G.old:
        return
    if key == 'cesme':
        _cat(1.6, 8.3); _pot(2.4, 1.6, '#E04A6A'); _pot(7.4, 1.6, '#F2C94C')
    elif key == 'firin':
        _chicken(1.4, 7.6); _chicken(2.3, 8.3, '#C98A4A'); _chicken(1.8, 8.9); _pot(8.6, 8.6, '#E04A6A')
    elif key == 'degirmen':
        _chicken(7.2, 6.8); _chicken(8.0, 7.4, '#C98A4A'); _pot(8.3, 8.6, '#F2C94C')
    elif key == 'kahve':
        _cat(8.2, 8.4); _pot(1.0, 1.4, '#E04A6A'); _pot(8.8, 3.2, '#B38BE0')
    elif key == 'pazar':
        _chicken(5.6, 8.0); _chicken(6.4, 8.6, '#C98A4A'); _pot(8.6, 8.8, '#F2C94C')
    elif key == 'dugun':
        _pot(1.4, 8.6, '#E04A6A'); _pot(8.6, 8.6, '#E04A6A'); _cat(1.8, 2.4)


PROPS = {
    'fixed_cesme': fixed_cesme, 'fixed_degirmen': fixed_degirmen,
    'fixed_firin': lambda: life_village('firin'), 'fixed_kahve': lambda: life_village('kahve'),
    'fixed_pazar': lambda: life_village('pazar'), 'fixed_dugun': lambda: life_village('dugun'),
    'fountain_body': fountain_body, 'fountain_spouts': fountain_spouts, 'fountain_trough': fountain_trough, 'plane_bench': plane_bench,
    'dome_oven': dome_oven, 'logs': firewood, 'bread_table': bread_table, 'oven_fire': oven_fire,
    'mill_channel': mill_channel, 'mill_wheel': mill_wheel, 'millstone': millstone, 'flour_sacks': flour_sacks,
    'coffee_pergola': coffee_pergola, 'straw_chairs': straw_chairs, 'cezve_stove': cezve_stove, 'tavla_table': tavla_table,
    'market_stalls': market_stalls, 'market_awnings': market_awnings, 'fruit_baskets': fruit_baskets, 'kilim_stand': kilim_stand,
    'square_swept': square_swept, 'flags_lanterns': flags_lanterns, 'drum_zurna': drum_zurna, 'bride_kilim': bride_kilim,
}
