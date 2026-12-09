"""Nine'nin Evi: oturma odası, mutfak, avlu, tezgâh odası, bahçe — el yapımı eşyalar."""
import math, random
from .lib import *  # noqa: F401,F403
from . import lib as Lb
from .shells import K, L_, SAF, Z, CR, WALL

M90Y = lambda: Lb.Matrix.Rotation(math.radians(90), 4, 'Y')


# =============================================================================== oturma odası
def fixed_oda():
    """Sabit sedir: oymalı ahşap kasa + kalın minder (eski hâlde çarşafla örtülü)."""
    old = Lb.G.old
    sw = wood('#8A5530', grain=1.3)
    box(1.8, 0.2, 0, 6.6, 1.2, 0.62, sw, bevel=0.04, name='sedirbase')
    box(1.75, 0.15, 0.62, 6.7, 1.3, 0.08, wood('#6E4220'), bevel=0.02, name='sedirtop')
    for k in range(6):   # ön yüzde oyma panolar
        box(2.0 + k * 1.07, 1.4, 0.12, 0.9, 0.03, 0.4, wood('#6E4220', grain=1.6), bevel=0.01, name='carve')
    if not old:
        soft(1.82, 0.2, 0.7, 6.56, 1.18, 0.42, fabric('goz_1.png', rep=(6, 1)), r=0.14, puff=0.1)
    else:
        soft(1.82, 0.2, 0.7, 6.56, 1.18, 0.38, fabric(col='#B4AC9E'), r=0.12)
        soft(1.65, 0.1, 0.55, 6.9, 1.45, 0.62, fabric(col='#C8C2B6', sheen=0.2), r=0.28, puff=0.12)


def window_frame(s=0):
    blue, white = ceramic('#2F6FA8'), ceramic('#F4EEE2')
    for k in range(9):
        t = 2.45 + k * 0.36
        for z in (5.0, 2.1):
            o = box(0.0, t, z, 0.06, 0.34, 0.3, cini(k % 2), bevel=0.012, name='tile')
            uv_project(o, 'fit')
    for k in range(8):
        z = 2.4 + k * 0.34
        for y in (2.27, 5.42):
            o = box(0.0, y, z, 0.06, 0.18, 0.32, cini((k + 1) % 2), bevel=0.012, name='tile')
            uv_project(o, 'fit')
    box(0.0, 2.25, 5.3, 0.1, 3.4, 0.08, blue, bevel=0.02, name='tilecap')
    box(0.0, 2.3, 2.02, 0.6, 3.3, 0.12, matte('#EDE4D3', rough=0.3, coat=0.4), bevel=0.03, name='sill')
    lathe(0.35, 3.2, 2.14, [(0.07, 0), (0.12, 0.08), (0.1, 0.25), (0.05, 0.32), (0.06, 0.36)], ceramic('#2F6FA8'), 24, 'vase')
    foliage(0.35, 3.2, 2.62, 0.1, '#4F7E2E', 5, 0.08, seed=3, flowers='#E04A6A')


def curtain(s=0):
    img = ['goz_0.png', 'akrep_1.png', 'elibelinde_2.png'][s]
    cm = fabric(img, rep=(2, 3), sheen=0.6)
    cloth('L', 2.3, 2.15, 1.05, 3.1, cm, folds=4, depth=0.07, off=0.17, gather=0.35)
    cloth('L', 4.65, 2.15, 1.05, 3.1, cm, folds=4, depth=0.07, off=0.17, gather=0.35)
    rod = wood('#6B4426')
    cyl_axis((0.14, 2.0, 5.32), (0.14, 6.0, 5.32), 0.045, rod, 16)
    for y in (2.0, 6.0):
        sphere((0.14, y, 5.32), 0.09, brass(), 16, 'finial')
    tie = matte(SAF, rough=0.5, metal=0.3)
    for y in (2.85, 5.2):   # bağ ipleri
        torus((0.2, y, 3.2), 0.16, 0.03, tie, 'x', 20)


def sedir_cushions(s=0):
    for i, k in enumerate(['elibelinde_0.png', 'goz_0.png', 'akrep_0.png', 'bukagi_0.png']):
        x = 2.2 + i * 1.5
        c = soft(x, 0.3, 1.1, 1.15, 0.42, 0.95, fabric(k), r=0.14, puff=0.25)
        Lb.rotate(c, (-14, 0, Lb.G.rnd.uniform(-4, 4)), (x + 0.57, 0.5, 1.1))
        tass = matte(SAF, rough=0.6)
        for cx_ in (x + 0.05, x + 1.1):
            sphere((cx_, 0.75, 2.02), 0.05, tass, 8, 'tassel')
    # yuvarlak yan yastıklar (minder uçlarında)
    for x in (1.95, 8.2):
        o = cyl_axis((x, 0.35, 1.32), (x + 0.3, 0.35, 1.32), 0.22, fabric('kurtizi_0.png'), 24, 'bolster')
        Lb.uv_project(o, 'fit')


def chest(s=0):
    x, y = 6.6, 6.4
    cw = wood('#8A5530', grain=1.4)
    box(x, y, 0.12, 2.0, 1.3, 1.0, cw, bevel=0.05, name='body')
    for (dx, dy) in ((0.05, 0.05), (1.8, 0.05), (0.05, 1.1), (1.8, 1.1)):   # oymalı ayaklar
        lathe(x + dx + 0.075, y + dy + 0.075, 0, [(0.07, 0), (0.09, 0.05), (0.06, 0.12)], wood('#5E3519'), 12, 'foot')
    lid = box(x - 0.05, y - 0.05, 1.1, 2.1, 1.4, 0.28, wood('#6E4220', grain=1.4), bevel=0.08, name='lid')
    b = brass()
    for t in (0.3, 1.55):
        box(x + t, y + 1.28, 0.15, 0.14, 0.05, 1.25, b, bevel=0.01, name='strap')
        box(x + t, y - 0.07, 1.38, 0.14, 1.48, 0.04, b, bevel=0.01, name='strap')
    box(x + 0.85, y + 1.3, 0.75, 0.3, 0.04, 0.35, b, bevel=0.02, name='lockplate')
    sphere((x + 1.0, y + 1.35, 0.85), (0.06, 0.03, 0.07), iron(), 12, 'keyhole')
    for k in range(8):   # çiviler
        sphere((x + 0.12 + k * 0.25, y + 1.31, 1.02), 0.025, b, 8, 'nail')
    pan = box(x + 0.55, y + 1.3, 0.3, 0.9, 0.02, 0.38, fabric('bukagi_1.png'), bevel=0.005, name='panel')
    uv_project(pan, 'fit')


# =============================================================================== mutfak
def ocak_clean(s=0):
    """Taş ocak: yontma taş gövde, davlumbaz, ocak ağzı, kül, yanan odun + ateş, asılı kazan."""
    x0 = 3.2
    D = 1.2
    stone_wall_blocks(x0, D / 2, x0 + 0.55, D / 2, 0, 1.85, '#CFC2AE', seed=11, course=0.37, depth=D)
    stone_wall_blocks(x0 + 2.05, D / 2, x0 + 2.6, D / 2, 0, 1.85, '#CFC2AE', seed=12, course=0.37, depth=D)
    stone_wall_blocks(x0, D / 2, x0 + 2.6, D / 2, 1.85, 1.45, '#CFC2AE', seed=13, course=0.36, depth=D)
    box(x0 + 0.5, 0.0, 0.0, 1.6, 0.12, 1.9, matte('#1E120A', rough=1), bevel=0, name='back')
    box(x0 + 0.5, 0.05, 0.0, 1.6, 1.15, 0.22, stone('#8E8070'), bevel=0.03, name='hearth')
    box(x0 + 0.45, 0.0, 1.82, 1.7, 1.26, 0.16, stone('#A89880'), bevel=0.04, name='lintel')
    box(x0 - 0.2, 0.0, 3.3, 3.0, 1.5, 0.28, stone('#B7A68C', bump=0.5), bevel=0.06, name='mantel')
    # davlumbaz: yukarı daralan sıvalı baca, duvara yaslı + tavana uzanan baca
    frustum(x0 + 1.3, 0.75, 3.58, 2.7, 1.5, 1.3, 1.1, 0.7, plaster('#E8DCC6', 0.5), 'hood', back_flat='y0')
    box(x0 + 0.75, 0.0, 4.88, 1.1, 0.7, WALL - 4.88, plaster('#E3D5BC', 0.5), bevel=0.03, name='flue')
    box(x0 - 0.25, 0.0, 3.56, 3.1, 1.55, 0.06, wood('#6E4220'), bevel=0.02, name='shelfedge')
    for k in range(3):   # davlumbaz rafında bakır tabaklar
        p_ = lathe(0, 0, 0, [(0.0, 0), (0.22, 0.0), (0.25, 0.04), (0.0, 0.03)], copper(), 24, 'plate')
        p_.matrix_world = Lb.Matrix.Translation((x0 + 0.5 + k * 0.8, 0.25, 3.85)) @ Lb.Matrix.Rotation(math.radians(-80), 4, 'X')
    box(x0 + 0.5, 0.25, 0.22, 1.6, 0.7, 0.04, matte('#4a4440', rough=1), bevel=0, name='ash')
    logs(x0 + 1.3, 0.75, 0.26, 3, 0.9, 0.08, ang=10)
    flame(x0 + 1.3, 0.75, 0.38, 0.85)
    # kazan, çengel
    cyl_axis((x0 + 1.3, 0.55, 1.82), (x0 + 1.3, 0.55, 1.2), 0.012, iron(), 5, 'chain')
    lathe(x0 + 1.3, 0.55, 0.85, [(0.0, 0), (0.22, 0.02), (0.3, 0.15), (0.29, 0.33), (0.31, 0.35)], iron(), 32, 'pot', cap_top=False)
    for k in range(5):   # yanda dizili maşa/kepçe
        cyl_axis((x0 + 2.75 + k * 0.1, 1.3, 0.05), (x0 + 2.7 + k * 0.1, 1.35, 1.5), 0.02, iron(), 6, 'tool')


def copper_pots(s=0):
    rail = wood('#6B4426')
    box(0.05, 1.0, 4.55, 0.14, 7.8, 0.14, rail, bevel=0.02, name='rail')
    for i in range(6):
        y = 1.4 + i * 1.25
        r = (0.42 + 0.08 * (i % 3)) * 0.82
        zc = 3.45 - r
        cyl_axis((0.12, y + 0.4, 4.55), (0.12, y + 0.4, zc + 0.5), 0.012, iron(), 5, 'hook')
        lathe(0.5, y + 0.4, zc - 0.1, [(0.0, 0), (r * 0.8, 0.02), (r, 0.22), (r * 0.98, 0.5), (r * 1.06, 0.55)], copper(), 40, 'pot', cap_top=False)
        torus((0.5, y + 0.4, zc + 0.48), r * 1.03, 0.018, copper(), 'z', 32)
        tube([(0.5 - r, y + 0.4, zc + 0.45), (0.5 - r - 0.12, y + 0.4, zc + 0.62), (0.5 - r - 0.02, y + 0.4, zc + 0.7)], 0.02, brass(), 6, 'handle')


def sofra(s=0):
    x, y = 5.0, 5.0
    cloths = ['nar_0.png', 'yildiz_1.png', None][s]
    # alçak yer sofrası: ahşap ayak + tepsi + sofra bezi
    lathe(x, y, 0, [(0.5, 0), (0.42, 0.1), (0.28, 0.4), (0.35, 0.52)], wood('#8A5530'), 24, 'base')
    lathe(x, y, 0.52, [(1.5, 0), (1.5, 0.04), (1.43, 0.06)], copper(), 64, 'tray')
    torus((x, y, 0.56), 1.47, 0.03, brass(), 'z', 64)
    if cloths:
        o = lathe(x, y, 0.0, [(1.75, 0.02), (1.62, 0.3), (1.5, 0.565)], fabric(cloths, rep=(3, 1)), 64, 'cloth', cap_top=False, cap_bot=False)
        uv_project(o, 'fit')
    else:
        lathe(x, y, 0.0, [(1.75, 0.02), (1.62, 0.3), (1.5, 0.565)], fabric(col='#EDE3CF'), 64, 'cloth', cap_top=False, cap_bot=False)
    # yemek: ekmek, kase, çay bardakları, zeytin
    for i in range(4):
        a = i * math.pi / 2 + 0.5
        px, py = x + math.cos(a) * 0.85, y + math.sin(a) * 0.85
        lathe(px, py, 0.57, [(0.0, 0), (0.16, 0.0), (0.24, 0.14), (0.25, 0.15)], ceramic(['#F4EEE2', '#2F6FA8', K, '#F4EEE2'][i]), 28, 'bowl')
        cyl(px, py, 0.62, 0.2, 0.04, matte(['#E8C37A', '#6B7A2E', '#C46E3A', '#F4F1EA'][i], rough=0.6), 20, 'food')
    sphere((x, y, 0.66), (0.4, 0.4, 0.1), matte('#C98A4A', rough=0.8), 24, 'bread')
    for i in range(3):
        a = i * math.tau / 3 + 0.2
        lathe(x + math.cos(a) * 0.45, y + math.sin(a) * 0.45, 0.57, [(0.05, 0), (0.04, 0.06), (0.055, 0.15)], glass('#C97A3A'), 16, 'tea')


def kiler(s=0):
    """Kiler rafı: ahşap raflar + turşu, reçel, bakliyat kavanozları, kurutulmuş biber dizisi."""
    sh = wood('#8A5530')
    for k in range(3):
        z = 1.0 + k * 1.2
        box(0.05, 6.3, z, 0.75, 3.2, 0.1, sh, bevel=0.02, name='shelf')
        for j in range(4):
            col = [SAF, K, '#E8DCC6', Z][(j + k) % 4]
            yy = 6.75 + j * 0.75
            lathe(0.42, yy, z + 0.1, [(0.18, 0), (0.22, 0.05), (0.22, 0.42), (0.14, 0.5), (0.15, 0.56)], glass('#E8F0E0'), 24, 'jar')
            lathe(0.42, yy, z + 0.12, [(0.0, 0), (0.2, 0.0), (0.2, 0.38), (0.0, 0.38)], matte(col, rough=0.4, sss=0.3), 20, 'content')
            lathe(0.42, yy, z + 0.6, [(0.15, 0), (0.17, 0.02), (0.0, 0.08)], fabric(col='#F6EFE3'), 16, 'cap')
    for y in (6.3, 9.45):
        box(0.05, y, 0, 0.75, 0.08, 3.8, sh, bevel=0.02, name='side')
    pep = matte('#B8241C', rough=0.35, coat=0.3)
    for k in range(9):   # kurutulmuş biber dizisi
        sphere((0.25, 6.0, 3.9 - k * 0.22), (0.06, 0.06, 0.12), pep, 10, 'pepper')
    cyl_axis((0.25, 6.0, 4.05), (0.25, 6.0, 1.9), 0.006, matte('#D9B86A'), 4, 'string')


# =============================================================================== avlu
def courtyard_stones(s=0):
    rnd = random.Random(41)
    y = 1.5
    while y < 9.0 - 0.05:
        h = min(rnd.uniform(0.6, 1.0), 9.0 - y)
        x = 1.5
        while x < 9.0 - 0.05:
            w = min(rnd.uniform(0.7, 1.3), 9.0 - x)
            c = shade(rnd.choice(['#D8CBB6', '#C9BBA3', '#E3D7C3']), rnd.uniform(0.9, 1.06))
            box(x + 0.04, y + 0.04, -0.02, w - 0.08, h - 0.08, 0.08, stone(c, 0.5), bevel=0.05, seg=2, name='paver')
            x += w
        y += h
    grass_tufts(1.5, 1.5, 9.0, 9.0, 40, '#7FA85A', seed=9, h=0.12)


def fountain(s=0):
    """Duvar çeşmesi: mermer ayna taşı, kemer, lüle, akan su, yalak."""
    marble = stone('#E3D7C3', bump=0.25, scale=1.5)
    box(4.0, 0.2, 0.55, 2.6, 0.7, 2.1, marble, bevel=0.05, name='ayna')
    arch = [(0.6, 0), (0.6, 1.0)] + [(0.6 * math.cos(a), 1.0 + 0.6 * math.sin(a)) for a in [k * math.pi / 10 for k in range(11)]]
    box(4.55, 0.88, 0.8, 1.5, 0.04, 1.35, matte('#C9BBA3', rough=0.7), bevel=0.01, name='nişfon')
    for k in range(9):   # kemer taşları
        a = math.pi - k * math.pi / 8
        box(5.3 + math.cos(a) * 0.82 - 0.09, 0.88, 2.15 + math.sin(a) * 0.5 - 0.09, 0.18, 0.08, 0.18, stone('#B8AA92'), bevel=0.03, name='voussoir')
    box(3.85, 0.15, 2.65, 2.9, 0.85, 0.18, stone('#C9BBA3'), bevel=0.04, name='cornice')
    lathe(5.3, 0.2, 2.83, [(0.35, 0), (0.25, 0.2), (0.0, 0.45)], stone('#C9BBA3'), 4, 'crown', scale_y=0.6)
    cyl_axis((5.3, 0.9, 1.75), (5.3, 1.25, 1.75), 0.04, brass(), 12, 'spout')
    tube([(5.3, 1.25, 1.75), (5.3, 1.38, 1.5), (5.3, 1.45, 1.0), (5.3, 1.47, 0.6)], 0.035, water('#BEE6F5'), 8, 'stream', taper=-0.2)
    # yalak
    box(3.8, 0.2, 0, 3.0, 1.9, 0.55, stone('#C9BBA3', bump=0.4), bevel=0.05, name='trough')
    box(3.95, 0.95, 0.38, 2.7, 1.0, 0.12, water(), bevel=0, name='water')
    for k in range(3):   # su halkaları
        torus((5.3, 1.47, 0.51), 0.12 + k * 0.1, 0.008, water('#DDF3FB'), 'z', 24)


def pergola(s=0):
    pw = wood('#7C4E2A', grain=1.4, axis='z')
    for (x, y) in ((1.2, 5.2), (1.2, 8.6), (4.6, 5.2), (4.6, 8.6)):
        box(x, y, 0, 0.24, 0.24, 3.6, pw, bevel=0.03, name='post')
        lathe(x + 0.12, y + 0.12, 0, [(0.2, 0), (0.18, 0.15), (0.14, 0.2)], stone('#B8AA92'), 12, 'base')
    bw = wood('#8A5A32', grain=1.4)
    for y in (5.2, 8.6):
        box(1.0, y, 3.6, 4.1, 0.24, 0.22, bw, bevel=0.03, name='beam')
    for k in range(8):
        box(1.1 + k * 0.52, 5.0, 3.82, 0.12, 4.0, 0.12, bw, bevel=0.02, name='lath')
    rnd = random.Random(9)
    vine = matte('#5E3A22', rough=0.9)
    for (x, y) in ((1.32, 5.32), (4.72, 8.72)):   # asma gövdeleri dolanır
        tube([(x + 0.15 * math.cos(t * 3), y + 0.15 * math.sin(t * 3), t * 3.8) for t in [i / 12 for i in range(13)]], 0.045, vine, 6, 'vine')
    foliage(2.9, 6.9, 4.0, 0.42, '#6E9A3A', 26, 1.6, seed=9, flat=0.25)
    grape = matte('#5A2A4E', rough=0.3, coat=0.5)
    for i in range(7):
        gx, gy = rnd.uniform(1.6, 4.3), rnd.uniform(5.6, 8.3)
        for j in range(14):   # salkım
            zz = 3.55 - (j // 4) * 0.09
            sphere((gx + rnd.uniform(-0.08, 0.08), gy + rnd.uniform(-0.08, 0.08), zz), 0.05, grape, 8, 'grape')


def geraniums(s=0):
    col = [K, '#E77FA6', '#F4F1EA'][s]
    for i, (x, y) in enumerate(((7.2, 1.0), (8.2, 1.0), (9.0, 1.8), (9.0, 2.9))):
        lathe(x, y, 0, [(0.2, 0), (0.33, 0.5), (0.37, 0.55), (0.32, 0.56)], clay('#C4693A'), 28, 'pot')
        torus((x, y, 0.5), 0.35, 0.03, clay('#B05A2E'), 'z', 24)
        cyl(x, y, 0.45, 0.31, 0.05, matte('#4a2e1a', rough=1), 20, 'soil')
        foliage(x, y, 0.82, 0.2, '#4F7E2E', 9, 0.22, seed=i + 2, flowers=col)


# =============================================================================== tezgâh odası
def loom(s=0):
    """Dikey kilim tezgâhı: kalın direkler, üst/alt levent, gerili çözgü ipleri, yarısı dokunmuş kilim, kirkit."""
    x, y = 2.0, 2.0
    pw = wood('#7C4E2A', grain=1.5, axis='z')
    for (dx, dy) in ((0, 0), (4.2, 0), (0, 1.6), (4.2, 1.6)):
        box(x + dx, y + dy, 0, 0.25, 0.25, 4.0, pw, bevel=0.03, name='post')
    for dx in (0, 4.2):
        box(x + dx, y, 0.6, 0.25, 1.85, 0.18, pw, bevel=0.02, name='brace')
    bw = wood('#8A5A32', grain=1.3)
    cyl_axis((x - 0.1, y + 0.12, 3.9), (x + 4.55, y + 0.12, 3.9), 0.12, bw, 20, 'beamT')
    cyl_axis((x - 0.1, y + 0.12, 0.85), (x + 4.55, y + 0.12, 0.85), 0.12, bw, 20, 'beamB')
    warp = matte('#F3E6CC', rough=0.8)
    for k in range(36):   # çözgü ipleri
        t = x + 0.42 + k * 0.1
        cyl_axis((t, y + 0.12, 0.85), (t, y + 0.12, 3.9), 0.008, warp, 4, 'warp')
    o = box(x + 0.4, y + 0.08, 1.6, 3.6, 0.06, 2.1, fabric('hayatagaci_0.png'), bevel=0.005, name='kilim')
    uv_project(o, 'fit')
    box(x + 0.35, y + 0.06, 1.55, 3.7, 0.1, 0.06, wood('#6E4220'), bevel=0.01, name='weftbar')
    # kirkit + yumak sepeti
    box(x + 1.5, y + 0.25, 1.5, 0.12, 0.6, 0.05, wood('#5E3519'), bevel=0.01, name='kirkit', rot=(0, 0, 20))
    lathe(x + 4.9, y + 1.6, 0, [(0.25, 0), (0.35, 0.3), (0.38, 0.35)], matte('#C9A06A', rough=0.9, bump=0.4), 24, 'basket', cap_top=False)
    for i, c in enumerate([K, SAF, L_]):
        sphere((x + 4.85 + (i - 1) * 0.15, y + 1.6 + (i % 2) * 0.12, 0.38), 0.14, fabric(col=c), 16, 'yarnball')


def yarn(s=0):
    """Pencere yanında askı: renkli yün çileleri."""
    box(0.05, 5.9, 3.85, 0.12, 3.6, 0.1, wood('#6B4426'), bevel=0.02, name='rack')
    for k in range(5):
        cyl_axis((0.05, 6.0 + k * 0.85, 3.9), (0.35, 6.0 + k * 0.85, 3.9), 0.025, wood('#5E3519'), 8, 'peg')
    for i, col in enumerate([K, SAF, L_, Z]):
        y = 6.3 + i * 0.85
        for j in range(5):   # çile: sarkan iplik demeti
            yy = y + (j - 2) * 0.06
            tube([(0.3, yy, 3.9), (0.33 + 0.02 * j, yy, 3.3), (0.31, yy + 0.02, 2.7)], 0.045, fabric(col=shade(col, 0.9 + j * 0.05)), 8, 'hank')
        torus((0.31, y, 2.75), 0.1, 0.05, fabric(col=col), 'x', 16)


def wall_kilim(s=0, x0=2.0, w=6.0):
    img = ['elibelinde_1.png', 'kocboynuzu_0.png', 'yildiz_2.png'][s]
    o = box(x0, 0.03, 1.6, w, 0.05, 3.5, fabric(img), bevel=0.005, name='kilim')
    uv_project(o, 'fit')
    cyl_axis((x0 - 0.2, 0.15, 5.15), (x0 + w + 0.2, 0.15, 5.15), 0.05, wood('#6B4426'), 16, 'pole')
    for xx in (x0 - 0.2, x0 + w + 0.2):
        sphere((xx, 0.15, 5.15), 0.08, brass(), 12, 'finial')
    fm = matte('#F3E6CC', rough=0.9)
    for k in range(int(w / 0.12)):   # alt saçak
        t = x0 + 0.05 + k * 0.12
        cyl_axis((t, 0.06, 1.62), (t + 0.01, 0.07, 1.35), 0.012, fm, 4, 'fringe')


def oil_lamp(x, y, z):
    lathe(x, y, z, [(0.26, 0), (0.28, 0.04), (0.18, 0.12), (0.2, 0.3), (0.12, 0.45), (0.08, 0.47)], brass(), 32, 'base')
    lathe(x, y, z + 0.47, [(0.08, 0), (0.17, 0.12), (0.17, 0.25), (0.08, 0.45), (0.09, 0.62)], glass('#FFF6E8'), 32, 'chimney', cap_top=False, cap_bot=False)
    lathe(x, y, z + 0.5, [(0.0, 0), (0.035, 0.03), (0.03, 0.12), (0.0, 0.2)], emit('#FFC060', 25), 12, 'wick')
    point_light(x, y, z + 0.62, 70, (1, 0.72, 0.4), 0.08)


def lamp(s=0, x=7.4, y=4.6):
    lw = wood('#6B4426')
    for dx, dy in ((-0.45, -0.45), (0.35, -0.45), (-0.45, 0.35), (0.35, 0.35)):
        lathe(x + dx + 0.05, y + dy + 0.05, 0, [(0.05, 0), (0.06, 0.3), (0.045, 0.6), (0.06, 0.9), (0.05, 1.1)], lw, 12, 'leg')
    box(x - 0.55, y - 0.55, 1.1, 1.1, 1.1, 0.1, wood('#8A5530'), bevel=0.03, name='top')
    o = box(x - 0.45, y - 0.45, 1.2, 0.9, 0.9, 0.012, fabric('pitrak_0.png'), bevel=0, name='doily')
    uv_project(o, 'fit')
    oil_lamp(x, y, 1.21)


# =============================================================================== bahçe
def gate(s=0):
    col = ['#2F6FA8', '#3E7A44', '#9A6538'][s]
    for xx in (6.2, 9.0):
        stone_wall_blocks(xx, 0.22, xx + 0.4, 0.22, 0, 3.0, '#B7A68C', seed=int(xx * 7), course=0.35, depth=0.4)
        box(xx - 0.05, 0.0, 3.0, 0.5, 0.45, 0.15, stone('#A89880'), bevel=0.04, name='postcap')
    pm = matte(col, rough=0.45, coat=0.25, var=0.12)
    for k in range(2):
        box(6.6 + k * 1.22, 0.18, 0.2, 1.18, 0.08, 2.4, pm, bevel=0.02, name='leaf')
        for j in range(3):
            box(6.68 + k * 1.22, 0.26, 0.35 + j * 0.75, 1.02, 0.03, 0.55, matte(shade(col, 0.78), rough=0.5), bevel=0.01, name='panel')
    for zz in (0.6, 2.0):
        for k in range(2):
            box(6.62 + k * 1.22, 0.27, zz, 0.5, 0.03, 0.08, iron(), bevel=0.005, name='hinge')
    torus((7.75, 0.3, 1.4), 0.1, 0.02, brass(), 'y', 20)
    torus((7.85, 0.3, 1.4), 0.1, 0.02, brass(), 'y', 20)


def walnut(s=0):
    rnd = random.Random(12)
    for k in range(12):
        a = k / 12 * math.tau
        c = shade('#C9BBA3', rnd.uniform(0.85, 1.1))
        sphere((5 + math.cos(a) * 1.4, 4 + math.sin(a) * 1.4, 0.1), (0.24, 0.22, 0.16), stone(c), 12, 'ring', jitter=0.08, seed=k)
    box(4.0, 3.0, -0.02, 2.0, 2.0, 0.04, matte('#5E4026', rough=1, bump=0.5), bevel=0, name='soil')
    with group('r1-bah-2'):
        tree(5, 4, 4.8, '#4F7E2E', 11, 'walnut')
        nut = matte('#7A8A3A', rough=0.6)
        for i in range(10):
            a = rnd.random() * math.tau
            sphere((5 + math.cos(a) * 1.0, 4 + math.sin(a) * 1.0, 3.3 + rnd.random() * 0.8), 0.07, nut, 8, 'walnut')


def well(s=0):
    x, y = 2.5, 6.8
    rnd = random.Random(3)
    for r in range(4):   # taş bilezik
        n = 14
        for k in range(n):
            a = (k + 0.5 * (r % 2)) / n * math.tau
            c = shade('#BFB09A', rnd.uniform(0.85, 1.1))
            o = box(x + math.cos(a) * 0.82 - 0.2, y + math.sin(a) * 0.82 - 0.12, r * 0.3, 0.4, 0.28, 0.27, stone(c), bevel=0.05, name='wellstone')
            Lb.rotate(o, (0, 0, math.degrees(a) + 90), (x + math.cos(a) * 0.82, y + math.sin(a) * 0.82, 0))
    cyl(x, y, 1.0, 0.72, 0.02, water('#2E5A70'), 32, 'water')
    pw = wood('#7C4E2A', axis='z')
    for dx in (-0.95, 0.95):
        box(x + dx - 0.1, y - 0.1, 0.9, 0.2, 0.2, 2.0, pw, bevel=0.03, name='post')
    cyl_axis((x - 1.05, y, 2.25), (x + 1.05, y, 2.25), 0.1, wood('#8A5A32'), 16, 'windlass')
    tube([(x + 1.05, y, 2.25), (x + 1.25, y, 2.25), (x + 1.25, y + 0.25, 2.05)], 0.03, iron(), 6, 'crank')
    cyl_axis((x, y, 2.15), (x, y, 1.45), 0.012, matte('#8A6A3A'), 5, 'rope')
    lathe(x, y, 1.15, [(0.14, 0), (0.18, 0.3), (0.19, 0.32)], wood('#6E4220'), 16, 'bucket')
    # kiremit çatı
    tile = clay('#9C3A2A')
    for side in (-1, 1):
        for k in range(6):
            zz = 2.95 + k * 0.12
            o = box(x - 1.3, y + side * (0.62 - k * 0.1) - 0.08, zz, 2.6, 0.18, 0.06, clay(shade('#A8442E', rnd.uniform(0.9, 1.1))), bevel=0.02, name='rooftile',
                    rot=(side * 35, 0, 0))
    box(x - 1.3, y - 0.06, 3.65, 2.6, 0.12, 0.1, wood('#5E3519'), bevel=0.02, name='ridge')


def garden_sedir(s=0, x=6.0, y=6.5):
    w = wood('#8A5A32', grain=1.3)
    box(x, y, 0.1, 3.2, 1.2, 0.6, w, bevel=0.04, name='frame')
    for (dx, dy) in ((0.05, 0.05), (3.0, 0.05), (0.05, 1.0), (3.0, 1.0)):
        box(x + dx, y + dy, 0, 0.15, 0.15, 0.12, wood('#5E3519'), bevel=0.02, name='foot')
    soft(x + 0.02, y + 0.02, 0.7, 3.16, 1.16, 0.25, fabric('muska_0.png', rep=(3, 1)), r=0.1, puff=0.1)
    for i, img in enumerate(['goz_2.png', 'yildiz_1.png', 'kurtizi_1.png']):
        c = soft(x + 0.2 + i * 1.0, y + 0.08, 0.95, 0.8, 0.32, 0.68, fabric(img), r=0.12, puff=0.25)
        Lb.rotate(c, (-12, 0, 0), (x + 0.6 + i, y + 0.2, 0.95))
    # yanında çay tepsisi
    lathe(x + 3.6, y + 0.6, 0, [(0.25, 0), (0.18, 0.2), (0.12, 0.45), (0.28, 0.5)], wood('#6E4220'), 16, 'stand')
    lathe(x + 3.6, y + 0.6, 0.5, [(0.42, 0), (0.42, 0.03)], copper(), 40, 'tray')
    for k in range(3):
        a = k * 2.1
        lathe(x + 3.6 + math.cos(a) * 0.22, y + 0.6 + math.sin(a) * 0.22, 0.53, [(0.04, 0), (0.035, 0.05), (0.05, 0.13)], glass('#B8541C'), 14, 'tea')


PROPS = {
    'fixed_oda': fixed_oda, 'window_frame': window_frame, 'curtain': curtain, 'sedir_cushions': sedir_cushions, 'chest': chest,
    'ocak_clean': ocak_clean, 'copper_pots': copper_pots, 'sofra': sofra, 'kiler': kiler,
    'courtyard_stones': courtyard_stones, 'fountain': fountain, 'pergola': pergola, 'geraniums': geraniums,
    'loom': loom, 'yarn': yarn, 'wall_kilim': wall_kilim, 'lamp': lamp,
    'gate': gate, 'walnut': walnut, 'well': well, 'garden_sedir': garden_sedir,
}
