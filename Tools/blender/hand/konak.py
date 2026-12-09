"""Kasaba Konağı: hayat (sofa), başoda, selamlık, konak kapısı, havuzlu bahçe — el yapımı eşyalar."""
import math, random
from .lib import *  # noqa: F401,F403
from . import lib as Lb
from .shells import K, L_, SAF, Z, M, CR, WALL, N
from .nine import wall_kilim, oil_lamp


# =============================================================================== hayat
def swept(s=0):
    """Süpürülmüş taşlık: cilalı karolar + ortada çini göbek."""
    rnd = random.Random(71)
    for i in range(9):
        for j in range(9):
            col = shade('#EADFCB' if (i + j) % 2 else '#C9B79A', rnd.uniform(0.95, 1.04))
            box(0.5 + i + 0.03, 0.5 + j + 0.03, -0.01, 0.94, 0.94, 0.04, matte(col, rough=0.18, coat=0.6, var=0.08, bump=0.02), bevel=0.012, name='tile')
    for i in range(3):
        for j in range(3):
            o = box(3.53 + i, 3.53 + j, 0.0, 0.94, 0.94, 0.04, cini(1), bevel=0.01, name='cini')
            uv_project(o, 'fit')


def stairs(s=0):
    tread = wood('#B8804C', grain=1.3)
    riser = wood('#7C4E2A', grain=1.3)
    for k in range(7):
        y = 6.4 - k * 0.6
        box(0.3, y, k * 0.5, 2.0, 0.6, 0.5, riser, bevel=0.02, name='riser')
        box(0.28, y - 0.03, (k + 1) * 0.5 - 0.06, 2.06, 0.66, 0.08, tread, bevel=0.02, name='tread')
    box(0.3, 0.3, 3.4, 2.0, 2.3, 0.15, tread, bevel=0.03, name='landing')
    bal = wood('#6B4426', axis='z')
    for k in range(8):   # tornalanmış korkuluk babaları
        y = 6.9 - k * 0.6
        z = min(3.55, (k + 1) * 0.5)
        lathe(2.24, y, z, [(0.05, 0), (0.07, 0.1), (0.04, 0.3), (0.06, 0.5), (0.04, 0.75), (0.05, 0.9)], bal, 12, 'baluster')
    cyl_axis((2.24, 7.1, 1.4), (2.24, 2.55, 4.45), 0.05, wood('#5E3519'), 12, 'handrail')
    o = box(0.45, 2.0, 3.56, 1.7, 1.9, 0.02, fabric('yildiz_1.png'), bevel=0, name='rug')
    uv_project(o, 'fit')


def columns(s=0):
    col = ['#F3EEE4', '#C9572E', '#4E7FB5'][s]
    cm = matte(col, rough=0.3, coat=0.3, var=0.06) if s == 0 else matte(col, rough=0.45, var=0.1)
    for (x, y) in ((5.2, 4.0), (8.4, 4.0), (5.2, 7.5)):
        box(x - 0.38, y - 0.38, 0, 0.76, 0.76, 0.28, stone('#B7A68C', bump=0.3), bevel=0.04, name='plinth')
        lathe(x, y, 0.28, [(0.34, 0), (0.34, 0.06), (0.28, 0.14), (0.3, 0.2)], stone('#C9BBA3', bump=0.2), 32, 'base')
        o = lathe(x, y, 0.48, [(0.27, 0), (0.25, 2.2), (0.23, 4.3)], cm, 32, 'shaft')
        for k in range(16):   # yiv
            a = k / 16 * math.tau
            cyl_axis((x + math.cos(a) * 0.255, y + math.sin(a) * 0.255, 0.55), (x + math.cos(a) * 0.235, y + math.sin(a) * 0.235, 4.7), 0.02,
                     matte(shade(col, 0.88), rough=0.4), 5, 'flute')
        lathe(x, y, 4.78, [(0.24, 0), (0.32, 0.1), (0.42, 0.18), (0.42, 0.22)], stone('#C9BBA3', bump=0.2), 32, 'capital')
        box(x - 0.45, y - 0.45, 4.98, 0.9, 0.9, 0.2, stone('#B7A68C', bump=0.3), bevel=0.04, name='abacus')


def bird_cage(s=0):
    x, y = 7.6, 1.6
    gold = brass()
    cyl_axis((x, y, 6.0), (x, y, 4.05), 0.008, matte('#3a2a1a'), 4, 'chain')
    torus((x, y, 4.0), 0.08, 0.015, gold, 'y', 16)
    lathe(x, y, 2.6, [(0.0, 0), (0.5, 0), (0.52, 0.06)], gold, 32, 'floor')
    for k in range(18):   # tel kubbe
        a = k / 18 * math.tau
        pts = [(x + math.cos(a) * 0.5 * math.cos(t), y + math.sin(a) * 0.5 * math.cos(t), 3.2 + math.sin(t) * 0.7) for t in [i / 8 * math.pi / 2 for i in range(9)]]
        tube([(x + math.cos(a) * 0.5, y + math.sin(a) * 0.5, 2.62)] + pts, 0.008, gold, 4, 'wire')
    for zz in (2.9, 3.2):
        torus((x, y, zz), 0.5, 0.012, gold, 'z', 32)
    cyl_axis((x - 0.35, y, 2.95), (x + 0.35, y, 2.95), 0.012, wood('#6B4426'), 6, 'perch')
    # kanarya
    yel = matte('#F2C230', rough=0.5, sss=0.2)
    sphere((x, y, 3.07), (0.1, 0.07, 0.08), yel, 14, 'body')
    sphere((x + 0.08, y, 3.15), 0.055, yel, 12, 'head')
    lathe(x + 0.13, y, 3.14, [(0.015, 0), (0.0, 0.04)], matte('#E08A30'), 6, 'beak')
    box(x - 0.18, y - 0.02, 3.02, 0.1, 0.04, 0.02, yel, bevel=0, name='tail', rot=(0, 25, 0))


# =============================================================================== başoda
def ceiling_rosette(s=0):
    """Oyma ahşap tavan kornişi + ortadan sarkan pirinç kandil."""
    for side in ('R', 'L'):
        base = wood('#8A5530' if side == 'R' else '#9A6538', grain=1.3)
        if side == 'R':
            box(0.05, 0.03, WALL - 0.9, N - 0.05, 0.12, 0.5, base, bevel=0.02, name='cornice')
            box(0.05, 0.03, WALL - 0.4, N - 0.05, 0.25, 0.12, wood('#6E4220'), bevel=0.02, name='cornicetop')
        else:
            box(0.03, 0.05, WALL - 0.9, 0.12, N - 0.05, 0.5, base, bevel=0.02, name='cornice')
            box(0.03, 0.05, WALL - 0.4, 0.25, N - 0.05, 0.12, wood('#6E4220'), bevel=0.02, name='cornicetop')
        for k in range(20):
            t = 0.25 + k * 0.5
            m = brass() if k % 2 else wood('#6E4220', grain=1.6)
            if side == 'R':
                box(t, 0.12, WALL - 0.82, 0.3, 0.05, 0.34, m, bevel=0.03, name='rosette')
            else:
                box(0.12, t, WALL - 0.82, 0.05, 0.3, 0.34, m, bevel=0.03, name='rosette')
    x, y = 5.0, 5.0
    for a in (0, 2.1, 4.2):
        cyl_axis((x, y, WALL + 1.5), (x + math.cos(a) * 0.75, y + math.sin(a) * 0.75, 4.3), 0.008, brass(), 4, 'chain')
    lathe(x, y, 4.0, [(0.0, 0), (0.3, 0.02), (0.85, 0.18), (0.92, 0.3), (0.86, 0.32)], brass(), 48, 'kandil')
    for k in range(6):
        a = k / 6 * math.tau
        px, py = x + math.cos(a) * 0.65, y + math.sin(a) * 0.65
        lathe(px, py, 4.28, [(0.07, 0), (0.1, 0.06), (0.06, 0.18), (0.07, 0.2)], glass('#FFE9B0'), 12, 'cup')
        lathe(px, py, 4.36, [(0.0, 0), (0.025, 0.02), (0.0, 0.1)], emit('#FFC060', 25), 8, 'wickf')
    point_light(x, y, 4.55, 180, (1, 0.75, 0.45), 0.5)
    for k in range(12):   # sarkan kristal damlalar
        a = k / 12 * math.tau
        sphere((x + math.cos(a) * 0.9, y + math.sin(a) * 0.9, 3.88), (0.03, 0.03, 0.07), glass('#F8F4EC'), 8, 'drop')


def yukluk(s=0):
    """Gömme yüklük dolabı: çerçeveli kapaklar, oyma panolar, pirinç kulplar."""
    x0, w = 0.8, 4.2
    body = wood('#8A5530', grain=1.3)
    box(x0, 0.05, 0, w, 1.0, 4.6, body, bevel=0.03, name='cabinet')
    box(x0 - 0.1, 0.0, 4.6, w + 0.2, 1.15, 0.2, wood('#6E4220'), bevel=0.04, name='crown')
    box(x0 - 0.05, 0.0, 0, w + 0.1, 1.1, 0.2, wood('#6E4220'), bevel=0.03, name='plinth')
    door = wood('#A86F40', grain=1.4, axis='z')
    pan = wood('#8A5530', grain=1.6, axis='z')
    for k in range(3):
        dx = x0 + 0.1 + k * 1.37
        box(dx, 1.05, 0.3, 1.25, 0.05, 4.0, door, bevel=0.02, name='door')
        for zz in (0.6, 2.5):
            box(dx + 0.15, 1.1, zz, 0.95, 0.035, 1.6, pan, bevel=0.012, name='panel')
            box(dx + 0.3, 1.135, zz + 0.2, 0.65, 0.02, 1.2, wood('#6E4220', grain=1.2, axis='z'), bevel=0.008, name='inner')
        sphere((dx + (1.1 if k % 2 == 0 else 0.15), 1.14, 2.35), 0.05, brass(), 12, 'knob')


def big_carpet(s=0):
    imgs = ['hayatagaci_2.png', 'kocboynuzu_0.png', 'yildiz_2.png'][s]
    kilim_rug(2.2, 2.4, 6.0, 5.4, imgs, z=0.0, thick=0.04)


def hood(s=0):
    """Başoda ocağı: taş gövde, bakır davlumbaz, ateş, maşa askısı."""
    stone_wall_blocks(6.5, 0.55, 6.85, 0.55, 0, 1.6, '#CFC2AE', seed=81, course=0.33, depth=1.0)
    stone_wall_blocks(8.35, 0.55, 8.7, 0.55, 0, 1.6, '#CFC2AE', seed=82, course=0.33, depth=1.0)
    stone_wall_blocks(6.5, 0.55, 8.7, 0.55, 1.6, 1.2, '#CFC2AE', seed=83, course=0.3, depth=1.0)
    box(6.85, 0.0, 0, 1.5, 0.1, 1.6, matte('#1E120A', rough=1), bevel=0, name='back')
    box(6.85, 0.05, 0, 1.5, 1.05, 0.15, stone('#8E8070'), bevel=0.03, name='hearth')
    logs(7.6, 0.55, 0.15, 3, 0.8, 0.07, ang=15)
    flame(7.6, 0.6, 0.25, 0.7)
    cu = copper()
    lathe(7.6, 0.65, 2.8, [(1.35, 0), (1.3, 0.1), (0.75, 1.3), (0.6, 1.8)], cu, 4, 'hood', scale_y=0.55, cap_top=False, cap_bot=False)
    box(6.3, 0.05, 2.78, 2.6, 1.25, 0.08, cu, bevel=0.02, name='hoodrim')
    for k in range(8):   # perçin
        sphere((6.5 + k * 0.32, 1.31, 2.82), 0.025, brass(), 8, 'rivet')


# =============================================================================== selamlık
def sedirs(s=0):
    for (x, y, w, d) in ((0.1, 1.5, 1.4, 7.5), (1.5, 0.1, 7.5, 1.4)):
        box(x, y, 0, w, d, 0.65, wood('#8A5530', grain=1.3), bevel=0.04, name='base')
        img = 'kocboynuzu_1.png' if w > d else 'kocboynuzu_1.png'
        soft(x + 0.02, y + 0.02, 0.65, w - 0.04, d - 0.04, 0.32, fabric(img, rep=(1, 5) if d > w else (5, 1)), r=0.1, puff=0.08)
    rnd = random.Random(91)
    imgs = ['akrep_0.png', 'goz_0.png', 'muska_0.png', 'pitrak_0.png', 'yildiz_0.png']
    for k in range(5):   # yaslanma yastıkları
        c = soft(0.15, 1.8 + k * 1.45, 0.97, 0.4, 1.2, 0.85, fabric(imgs[k]), r=0.13, puff=0.22)
        Lb.rotate(c, (0, 12, 0), (0.3, 2.4 + k * 1.45, 0.97))
        c = soft(1.8 + k * 1.45, 0.15, 0.97, 1.2, 0.4, 0.85, fabric(imgs[(k + 2) % 5]), r=0.13, puff=0.22)
        Lb.rotate(c, (-12, 0, 0), (2.4 + k * 1.45, 0.3, 0.97))


def lamps(s=0):
    for x in (1.8, 8.4):
        box(x - 0.45, 0.05, 2.6, 0.9, 0.6, 0.1, wood('#6B4426'), bevel=0.02, name='shelf')
        for dx in (-0.3, 0.3):
            box(x + dx - 0.04, 0.05, 2.2, 0.08, 0.5, 0.4, wood('#6B4426'), bevel=0.01, name='bracket', rot=(-45, 0, 0), pivot=(x + dx, 0.05, 2.6))
        oil_lamp(x, 0.35, 2.7)


def coffee_set(s=0):
    x, y = 5.5, 5.5
    lathe(x, y, 0, [(0.3, 0), (0.2, 0.15), (0.12, 0.35), (0.16, 0.6), (0.12, 0.7)], wood('#6B4426'), 16, 'stand')
    lathe(x, y, 0.7, [(1.0, 0), (1.05, 0.06), (1.0, 0.1)], brass(), 64, 'tray')
    for k in range(24):   # kakma süsleme halkası
        a = k / 24 * math.tau
        sphere((x + math.cos(a) * 0.85, y + math.sin(a) * 0.85, 0.79), (0.04, 0.04, 0.01), copper(), 6, 'inlay')
    cupc = [ceramic('#F7F3E8'), brass(), copper()][s]
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        px, py = x + math.cos(a) * 0.55, y + math.sin(a) * 0.55
        lathe(px, py, 0.8, [(0.13, 0), (0.15, 0.02), (0.12, 0.04)], cupc, 20, 'saucer')
        lathe(px, py, 0.84, [(0.06, 0), (0.08, 0.04), (0.09, 0.14)], cupc, 20, 'cup', cap_top=False)
        cyl(px, py, 0.95, 0.08, 0.01, matte('#2a1408', rough=0.2, coat=0.8), 16, 'coffee')
        sphere((px + 0.25 * math.cos(a + 1.2), py + 0.25 * math.sin(a + 1.2), 0.83), (0.06, 0.06, 0.04), matte('#E8C0D0', rough=0.8), 8, 'lokum')
    # cezve
    lathe(x, y, 0.8, [(0.0, 0), (0.12, 0), (0.15, 0.12), (0.11, 0.22), (0.13, 0.26)], copper(), 24, 'cezve', cap_top=False)
    cyl_axis((x + 0.12, y, 1.0), (x + 0.55, y, 1.12), 0.02, brass(), 8, 'handle')


def wall_rug(s=0):
    wall_kilim(1, x0=2.5, w=5.0)


# =============================================================================== kapı
def knocker(s=0):
    gold = brass()
    torus((5.7, 0.2, 1.78), 0.2, 0.03, gold, 'y', 32)
    lathe(5.7, 0.06, 2.0, [(0.09, 0), (0.09, 0.08), (0.0, 0.12)], gold, 16, 'mount')
    sphere((5.7, 0.2, 1.58), 0.05, gold, 10, 'striker')


def arched_door(s=0):
    """Kemerli konak kapısı: kesme taş söve, oymalı çift kanat, demir çivi sıraları."""
    x0 = 3.6
    rnd = random.Random(101)
    stone_wall_blocks(x0 - 0.35, 0.2, x0, 0.2, 0, 3.2, '#C9BBA3', seed=102, course=0.4, depth=0.4)
    stone_wall_blocks(x0 + 2.8, 0.2, x0 + 3.15, 0.2, 0, 3.2, '#C9BBA3', seed=103, course=0.4, depth=0.4)
    for k in range(11):   # kemer taşları
        a = math.pi - k * math.pi / 10
        cxa, cza = x0 + 1.4 + math.cos(a) * 1.58, 3.2 + math.sin(a) * 0.95
        o = box(cxa - 0.17, 0.02, cza - 0.17, 0.34, 0.38, 0.36, stone(shade('#C9BBA3', rnd.uniform(0.9, 1.08))), bevel=0.04, name='voussoir',
                rot=(0, -math.degrees(a) + 90, 0), pivot=(cxa, 0.2, cza))
    box(x0 + 1.22, 0.0, 4.05, 0.36, 0.42, 0.42, stone('#B8AA92'), bevel=0.05, name='keystone')
    w = wood('#6E4220', grain=1.5, axis='z')
    for k in range(2):
        box(x0 + 0.05 + k * 1.37, 0.03, 0, 1.33, 0.1, 3.2, w, bevel=0.02, name='leaf')
        for zz in (0.3, 1.3, 2.3):
            box(x0 + 0.2 + k * 1.37, 0.1, zz, 1.03, 0.05, 0.8, wood('#8A5530', grain=1.6, axis='z'), bevel=0.05, name='panel')
            box(x0 + 0.38 + k * 1.37, 0.13, zz + 0.18, 0.67, 0.03, 0.44, wood('#6E4220', grain=2), bevel=0.04, name='carve')
        for zz in (0.25, 1.15, 2.15, 3.05):
            for j in range(6):
                sphere((x0 + 0.17 + k * 1.37 + j * 0.2, 0.14, zz), 0.03, iron(), 8, 'stud')
    # kemer içi dolgu (koyu ahşap yarım ay)
    lathe(x0 + 1.4, 0.06, 3.2, [(1.38, 0.0), (1.38, 0.01)], wood('#5E3519'), 32, 'tympanum', scale_y=0.02)


def sign(s=0):
    txt = ['KİLİM EVİ', 'DOKUMA', "NİNE'NİN"][s]
    box(3.3, 0.04, 4.4, 3.4, 0.1, 0.9, wood('#2F4A6B'), bevel=0.04, name='board')
    box(3.4, 0.12, 4.5, 3.2, 0.04, 0.7, matte('#3A5E86', rough=0.4, coat=0.4), bevel=0.02, name='face')
    for xx in (3.5, 6.5):
        cyl_axis((xx, 0.0, 5.4), (xx, 0.12, 5.3), 0.02, brass(), 6, 'hook')
    # yazı: gerçek 3B metin (altın yaldız)
    cu = Lb.bpy.data.curves.new('txt', 'FONT')
    cu.body = txt
    cu.size = 0.42
    cu.extrude = 0.015
    cu.align_x = 'CENTER'
    cu.align_y = 'CENTER'
    o = Lb.bpy.data.objects.new('signtext', cu)
    Lb.bpy.context.scene.collection.objects.link(o)
    cu.materials.append(matte('#F3D27A', rough=0.25, metal=0.9))
    o.matrix_world = Lb.Matrix.Translation((5.0, 0.18, 4.85)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'X')
    Lb.reg(o)


def lanterns(s=0):
    for x in (2.6, 7.4):
        tube([(x, 0.05, 3.3), (x, 0.45, 3.35), (x, 0.55, 3.15)], 0.025, iron(), 6, 'arm')
        lathe(x, 0.55, 2.5, [(0.12, 0), (0.18, 0.05), (0.18, 0.5), (0.22, 0.55), (0.1, 0.68), (0.03, 0.72)], iron(), 6, 'frame', cap_bot=True)
        lathe(x, 0.55, 2.56, [(0.16, 0), (0.16, 0.42)], glass('#FFE9B0'), 6, 'pane', cap_top=False, cap_bot=False)
        lathe(x, 0.55, 2.6, [(0.0, 0), (0.04, 0.05), (0.0, 0.18)], emit('#FFC060', 30), 10, 'flamef')
        point_light(x, 0.6, 2.8, 90, (1, 0.72, 0.4), 0.1)


# =============================================================================== havuz
def pool_clean(s=0):
    x, y = 3.0, 3.0
    rnd = random.Random(111)
    box(x, y, 0, 4.5, 4.5, 0.55, stone('#D8CBB6', bump=0.3), bevel=0.05, name='rim')
    box(x - 0.1, y - 0.1, 0.55, 4.7, 4.7, 0.08, stone('#C9BBA3', bump=0.3), bevel=0.04, name='coping')
    for i in range(6):   # çini havuz tabanı
        for j in range(6):
            o = box(x + 0.3 + i * 0.65, y + 0.3 + j * 0.65, 0.3, 0.62, 0.62, 0.02, cini((i + j) % 2), bevel=0.005, name='pooltile')
            uv_project(o, 'fit')
    box(x + 0.3, y + 0.3, 0.32, 3.9, 3.9, 0.24, water('#5FB0D6'), bevel=0, name='water')
    for k in range(5):   # nilüfer
        px, py = x + 0.8 + rnd.random() * 2.9, y + 0.8 + rnd.random() * 2.9
        cyl(px, py, 0.57, 0.18, 0.01, leaf('#4F7E2E'), 16, 'pad')
        if k % 2 == 0:
            for j in range(6):
                a = j / 6 * math.tau
                sphere((px + math.cos(a) * 0.05, py + math.sin(a) * 0.05, 0.62), (0.05, 0.03, 0.03), matte('#F2B8C8', rough=0.5), 6, 'lotus')


def jet(s=0):
    x, y = 5.25, 5.25
    lathe(x, y, 0.4, [(0.35, 0), (0.3, 0.1), (0.12, 0.25), (0.1, 0.5), (0.25, 0.6), (0.28, 0.7)], stone('#C9BBA3', bump=0.2), 32, 'fount')
    wm = water('#D6F2FC')
    for k in range(8):   # su kavisleri
        a = k / 8 * math.tau
        pts = [(x + math.cos(a) * t * 0.9, y + math.sin(a) * t * 0.9, 1.15 + 0.9 * t - 1.6 * t * t) for t in [i / 10 for i in range(11)]]
        tube(pts, 0.03, wm, 6, 'jet')
    tube([(x, y, 1.1), (x, y, 1.8), (x, y, 1.6)], 0.045, wm, 8, 'center')
    for k in range(3):
        torus((x, y, 0.57), 0.5 + k * 0.25, 0.012, water('#EAF8FD'), 'z', 32)


def roses(s=0):
    col = [K, '#E77FA6', '#F2C230'][s]
    for i, (x, y) in enumerate(((2.4, 2.4), (5.25, 2.2), (8.1, 2.4), (2.2, 5.25))):
        foliage(x, y, 0.55, 0.3, '#3E6B2A', 10, 0.38, seed=40 + i, flowers=col)


def kilim_expo(s=0):
    pw = wood('#6B4426', axis='z')
    imgs = ['elibelinde_2.png', 'kurtizi_1.png']
    for i, (x, y) in enumerate(((0.9, 6.6), (0.9, 8.4))):
        for dy in (0, 1.6):
            box(x, y + dy - 0.05, 0, 0.1, 0.1, 2.6, pw, bevel=0.01, name='post')
        cyl_axis((x + 0.05, y - 0.1, 2.5), (x + 0.05, y + 1.7, 2.5), 0.03, pw, 8, 'bar')
        cloth('L', y, 0.6, 1.6, 1.85, fabric(imgs[i]), folds=2, depth=0.04, off=x + 0.06, name='kilim')


PROPS = {
    'swept': swept, 'stairs': stairs, 'columns': columns, 'bird_cage': bird_cage,
    'ceiling_rosette': ceiling_rosette, 'yukluk': yukluk, 'big_carpet': big_carpet, 'hood': hood,
    'sedirs': sedirs, 'lamps': lamps, 'coffee_set': coffee_set, 'wall_rug': wall_rug,
    'knocker': knocker, 'arched_door': arched_door, 'sign': sign, 'lanterns': lanterns,
    'pool_clean': pool_clean, 'jet': jet, 'roses': roses, 'kilim_expo': kilim_expo,
}
