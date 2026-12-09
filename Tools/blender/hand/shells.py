"""El yapımı oda kabukları: iç mekân (duvar, zemin, pencere, kiriş, niş, kapı, sabit dekor) ve dış alan
(ada, zemin, tepe/peri sırtı, arka duvar, çit, ağaç, çalı). Eski hâl: toz, çatlak, döküntü, tahta çakılmış pencere."""
import math, random
from .lib import *  # noqa: F401,F403
from . import lib as Lb

N, WALL, T = 10.0, 6.0, 0.35
K, L_, SAF, Z, M, CR = '#B23A2E', '#26385F', '#D9A23A', '#6B7A2E', '#6E3A5E', '#F6EFE3'


# ----------------------------------------------------------------------------- zeminler
def floor_planks(c1, c2, c3, rnd):
    for i in range(17):
        yy = i * 0.6
        x = -rnd.uniform(0, 2.5)
        while x < N:
            L = rnd.uniform(2.4, 4.2)
            x0, x1 = max(0, x), min(N, x + L)
            col = shade(rnd.choice([c1, c1, c3]), rnd.uniform(0.93, 1.05))
            box(x0 + 0.01, yy + 0.012, -0.12, x1 - x0 - 0.02, 0.576, 0.12, wood(col, grain=rnd.uniform(0.8, 1.3), axis='x'), bevel=0.015, name='plank')
            x += L
    # derz (koyu alt zemin)
    box(0, 0, -0.16, N, N, 0.04, matte('#3a2414'), bevel=0, name='subfloor')


def floor_tiles(c1, c2, c3, rnd, size=0.98):
    grout = matte(shade(c1, 0.75), rough=0.95)
    box(0, 0, -0.1, N, N, 0.08, grout, bevel=0, name='grout')
    n = int(N / size + 0.5)
    for i in range(n):
        for j in range(n):
            col = shade(c2 if (i + j) % 2 else c1, rnd.uniform(0.93, 1.06))
            m = matte(col, rough=0.35, coat=0.35, var=0.12, bump=0.05)
            box(i * size + 0.03, j * size + 0.03, -0.06, size - 0.06, size - 0.06, 0.06, m, bevel=0.015, name='tile')
    if not Lb.G.old:   # ortada çini göbek
        for i in range(4):
            for j in range(4):
                o = box(3.04 + i * 0.98, 3.04 + j * 0.98, -0.055, 0.92, 0.92, 0.06, cini(0), bevel=0.01, name='cini')
                uv_project(o, 'fit')


def floor_stone(c1, c2, c3, rnd):
    grout = matte(shade(c2, 0.8), rough=1.0)
    box(0, 0, -0.1, N, N, 0.07, grout, bevel=0, name='grout')
    y = 0.0
    while y < N - 0.05:
        h = rnd.uniform(0.7, 1.2)
        h = min(h, N - y)
        x = 0.0
        while x < N - 0.05:
            w = min(rnd.uniform(0.8, 1.6), N - x)
            col = shade(rnd.choice([c1, c3, c1]), rnd.uniform(0.85, 1.1))
            box(x + 0.04, y + 0.04, -0.08, w - 0.08, h - 0.08, 0.08 + rnd.uniform(0, 0.03), stone(col, 0.5), bevel=0.05, seg=2, name='flag')
            x += w
        y += h


def floor_earth(c1, c2, c3, rnd):
    m = stone(c1, bump=0.9, scale=2.5)
    box(0, 0, -0.1, N, N, 0.1, m, bevel=0, name='earth')
    pebbles(0.4, 0.4, N - 0.4, N - 0.4, 40, c2, seed=rnd.randint(0, 99), size=0.12)
    straw = matte('#D9B86A', rough=0.9)
    for i in range(60):   # saman çöpleri
        x, y = rnd.uniform(0.5, 9.5), rnd.uniform(0.5, 9.5)
        a = rnd.random() * math.pi
        cyl_axis((x, y, 0.02), (x + math.cos(a) * 0.35, y + math.sin(a) * 0.35, 0.02), 0.012, straw, 5, 'straw')


FLOORS = {'planks': floor_planks, 'tiles': floor_tiles, 'stone': floor_stone, 'earth': floor_earth, 'grass': floor_earth}


# ----------------------------------------------------------------------------- iç mekân
def window_L(y0=2.6, z0=2.4, w=2.8, h=2.6):
    """Sol duvarda pencere: derin pervaz, kayıt, cam, dışarıda gök + bahçe, mermer denizlik."""
    old = Lb.G.old
    fr = wood('#6E4A2C', grain=1.2)
    box(-T, y0, z0 + h - 0.15, T + 0.08, w, 0.15, fr, name='frT')
    box(-T, y0, z0, T + 0.12, w, 0.15, fr, name='frB')
    box(-T, y0, z0, T + 0.08, 0.15, h, fr, name='frL')
    box(-T, y0 + w - 0.15, z0, T + 0.08, 0.15, h, fr, name='frR')
    box(-T * 0.55, y0 + w / 2 - 0.035, z0 + 0.1, 0.07, 0.07, h - 0.2, fr, name='mullion')
    box(-T * 0.55, y0 + 0.1, z0 + h * 0.5, 0.07, w - 0.2, 0.07, fr, name='transom')
    quad([(-T * 0.5, y0 + 0.15, z0 + 0.15), (-T * 0.5, y0 + w - 0.15, z0 + 0.15), (-T * 0.5, y0 + w - 0.15, z0 + h - 0.15),
          (-T * 0.5, y0 + 0.15, z0 + h - 0.15)], glass(), 'glass', uv=None)
    # dışarısı: uzak tepe + gök (ışık yayar, gölge yapmaz)
    sky = emit('#BFE0F2' if not old else '#A6ADB0', 2.0 if not old else 0.8)
    s = quad([(-0.5, y0 - 0.3, z0 - 0.3), (-0.5, y0 + w + 0.3, z0 - 0.3), (-0.5, y0 + w + 0.3, min(WALL - 0.05, z0 + h + 0.3)), (-0.5, y0 - 0.3, min(WALL - 0.05, z0 + h + 0.3))], sky, 'sky', uv=None)
    s.visible_shadow = False
    hill = emit('#9DBF5E' if not old else '#8F957D', 1.4 if not old else 0.6)
    hq = quad([(-0.45, y0 - 0.3, z0 - 0.3), (-0.45, y0 + w + 0.3, z0 - 0.3), (-0.45, y0 + w + 0.3, z0 + 0.9), (-0.45, y0 + w * 0.4, z0 + 1.3), (-0.45, y0 - 0.3, z0 + 0.8)], hill, 'hill', uv=None)
    hq.visible_shadow = False
    box(0, y0 - 0.15, z0 - 0.16, 0.5, w + 0.3, 0.12, matte('#E8DCC6' if not old else '#B8B0A2', rough=0.35, coat=0.3), bevel=0.03, name='sill')
    if old:
        pl = wood('#7A6650', grain=1.4)
        rnd = Lb.G.rnd
        for k in range(3):
            box(0.03, y0 - 0.25, z0 + 0.5 + k * 0.7, 0.07, w + 0.5, 0.22, pl, name='board', rot=(rnd.uniform(-7, 7), 0, 0))
        iron_ = iron()
        for k in range(6):
            sphere((0.1, y0 - 0.1 + (k % 2) * (w + 0.2), z0 + 0.6 + (k // 2) * 0.7), 0.03, iron_, 6, 'nail')


def walls(wall, wall2, trim, window, beams, door, niche):
    old = Lb.G.old
    pL, pR = plaster(wall), plaster(wall2)
    if window:
        y0, z0, w, h = 2.6, 2.4, 2.8, 2.6
        box(-T, -T, 0, T, y0 + T, WALL, pL, bevel=0, name='wallL')
        box(-T, y0 + w, 0, T, N - y0 - w, WALL, pL, bevel=0, name='wallL')
        box(-T, y0, 0, T, w, z0, pL, bevel=0, name='wallL')
        box(-T, y0, z0 + h, T, w, WALL - z0 - h, pL, bevel=0, name='wallL')
        window_L(y0, z0, w, h)
    else:
        box(-T, -T, 0, T, N + T, WALL, pL, bevel=0, name='wallL')
    box(0, -T, 0, N, T, WALL, pR, bevel=0, name='wallR')
    tm = wood(trim, grain=1.3)
    box(0, 0, 0, 0.07, N, 0.35, tm, bevel=0.012, name='skirt')
    box(0, 0, 0, N, 0.07, 0.35, wood(shade(trim, 0.9), grain=1.3), bevel=0.012, name='skirt')
    cap = wood(shade(trim, 0.85), grain=1.2)
    box(-T - 0.05, 0.0, WALL, T + 0.12, N, 0.14, cap, bevel=0.02, name='cap')
    box(-T - 0.05, -T - 0.05, WALL, T + 0.12, T + 0.05, 0.14, cap, bevel=0.02, name='cap')
    box(0.07, -T - 0.05, WALL, N - 0.07, T + 0.12, 0.14, cap, bevel=0.02, name='cap')
    if beams:   # tavan kirişleri (sağ duvardan çıkan)
        for i in range(1, 5):
            box(i * 2 - 0.13, 0, WALL - 0.26, 0.26, 0.7, 0.26, tm, bevel=0.03, name='beam')
            box(0, i * 2 - 0.13, WALL - 0.26, 0.7, 0.26, 0.26, tm, bevel=0.03, name='beam')
    if not old:   # duvar üstü kilim kuşak
        b = box(0.005, 0.07, WALL - 0.62, 0.02, N - 0.07, 0.42, fabric('sacbagi_0.png', rep=(9, 1)), bevel=0, name='band')
        uv_project(b, 'fit')
        b = box(0.07, 0.005, WALL - 0.62, N - 0.07, 0.02, 0.42, fabric('sacbagi_0.png', rep=(9, 1)), bevel=0, name='band')
        uv_project(b, 'fit')
    if niche:   # sağ duvarda kemerli niş (gerçek girinti hissi: koyu iç + çerçeve)
        box(6.4, 0.0, 2.6, 1.6, 0.04, 2.2, matte(shade(wall2, 0.62), rough=0.95), bevel=0, name='niche')
        box(6.3, 0.0, 2.5, 1.8, 0.1, 0.1, tm, name='nicefr'); box(6.3, 0.0, 4.8, 1.8, 0.1, 0.12, tm, name='nichefr')
        box(6.3, 0.0, 2.5, 0.1, 0.1, 2.4, tm, name='nichefr'); box(8.0, 0.0, 2.5, 0.1, 0.1, 2.4, tm, name='nichefr')
        box(6.45, 0.04, 3.5, 1.5, 0.45, 0.07, tm, name='nicheshelf')
        if not old:
            lathe(6.85, 0.3, 3.57, [(0.1, 0), (0.18, 0.15), (0.16, 0.38), (0.07, 0.5), (0.08, 0.6)], ceramic('#2F6FA8'), 28, 'vase')
            lathe(7.55, 0.3, 3.57, [(0.09, 0), (0.15, 0.12), (0.12, 0.3), (0.05, 0.42), (0.06, 0.48)], clay('#B8693A'), 28, 'jug')
    if door:
        dm = wood('#7C4E2A', grain=1.4)
        box(1.1, 0.0, 0.35, 2.0, 0.12, 3.7, wood('#5E3A20'), name='doorframe')
        for k in range(2):
            box(1.22 + k * 0.88, 0.1, 0.4, 0.82, 0.08, 3.5, dm, name='doorleaf')
            for zz in (0.9, 2.2, 3.3):
                box(1.3 + k * 0.88, 0.16, zz, 0.66, 0.03, 0.5, wood('#6E4220'), name='doorpanel')
        sphere((2.0, 0.22, 1.9), 0.06, brass(), 12, 'knob')


def decor_indoor(corner=True):
    old = Lb.G.old
    rnd = Lb.G.rnd
    # duvar tabakları (sol duvar): tabak + boyalı göbek + kenar
    for i in range(3):
        y = 6.6 + i * 0.9
        rim = '#E8DCC6' if not old else '#BDB5A8'
        p = lathe(0, 0, 0, [(0.0, 0), (0.3, 0.0), (0.34, 0.05), (0.3, 0.06), (0.0, 0.03)], ceramic(rim), 32, 'plate')
        p.matrix_world = Lb.Matrix.Translation((0.04, y, 4.6)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'Y')
        if not old:
            c = lathe(0, 0, 0, [(0.0, 0.035), (0.2, 0.035), (0.2, 0.045), (0.0, 0.045)], ceramic(['#2F6FA8', K, Z][i]), 32, 'platec')
            c.matrix_world = Lb.Matrix.Translation((0.04, y, 4.6)) @ Lb.Matrix.Rotation(math.radians(90), 4, 'Y')
    # köşe minderi (ön köşe)
    soft(8.6, 8.4, 0, 1.2, 1.2, 0.35, fabric('goz_2.png') if not old else fabric(col='#8A8278'), r=0.12, puff=0.15)
    soft(8.7, 8.5, 0.35, 1.0, 1.0, 0.25, fabric('yildiz_0.png') if not old else fabric(col='#9A9286'), r=0.1, puff=0.2)
    if not old:
        kilim_rug(0.6, 7.6, 1.4, 2.2, 'suyolu_0.png', z=0.0)
    if not corner:
        return
    # sağ ön köşe: testi + saksı
    lathe(9.2, 1.0, 0, [(0.18, 0), (0.3, 0.15), (0.34, 0.45), (0.26, 0.78), (0.12, 0.95), (0.1, 1.1), (0.14, 1.18)], clay(), 36, 'testi')
    tube([(9.2, 1.3, 1.05), (9.2, 1.48, 0.95), (9.2, 1.45, 0.6), (9.2, 1.3, 0.5)], 0.035, clay(), 8, 'handle')
    if not old:
        with group('plant_9.3_2.4'):
            lathe(9.3, 2.4, 0, [(0.22, 0), (0.34, 0.45), (0.36, 0.5), (0.3, 0.5)], clay('#C4693A'), 32, 'pot')
            cyl(9.3, 2.4, 0.42, 0.3, 0.06, matte('#4a2e1a', rough=1), 24, 'soil')
            foliage(9.3, 2.4, 0.85, 0.22, '#4F7E2E', 10, 0.25, seed=5, flowers='#E04A6A')
    else:
        # kırık saksı
        lathe(9.3, 2.4, 0, [(0.22, 0), (0.34, 0.25), (0.3, 0.28)], clay('#8E7A6A'), 24, 'pot')
        for k in range(4):
            box(9.0 + rnd.uniform(-0.3, 0.4), 2.6 + rnd.uniform(-0.2, 0.5), 0, 0.15, 0.1, 0.04, clay('#8E7A6A'), bevel=0.01, name='shard',
                rot=(0, 0, rnd.uniform(0, 90)))


def dirt_indoor():
    """Bakımsız iç: toz, döküntü, örümcek ağı, çatlak sıva, kırık sandık."""
    rnd = Lb.G.rnd
    dust = stone('#8E8578', bump=0.4)
    for k in range(18):
        box(rnd.uniform(1, 9), rnd.uniform(1, 9), 0, rnd.uniform(0.08, 0.3), rnd.uniform(0.08, 0.25), rnd.uniform(0.04, 0.12), dust, bevel=0.02,
            name='rubble', rot=(0, 0, rnd.uniform(0, 90)))
    # düşmüş sıva parçaları + duvarda açık kalan tuğla
    for wall in ('L', 'R'):
        for k in range(2):
            a, z = rnd.uniform(1.5, 8), rnd.uniform(0.8, 4.5)
            wall_panel(wall, a, z, rnd.uniform(0.5, 1.0), rnd.uniform(0.35, 0.6), matte('#9E7A5E', rough=1, bump=0.5), off=0.012, name='bare')
    # örümcek ağı (köşede ince iplikler)
    web = matte('#E8E4DC', rough=0.6)
    for k in range(6):
        a = math.radians(5 + k * 16)
        tube([(0.05, 0.05, WALL - 0.05), (0.05 + math.cos(a) * 1.2, 0.05 + math.sin(a) * 1.2 * 0, WALL - 0.05 - math.sin(a) * 1.2)], 0.006, web, 4, 'web')
        tube([(0.05, 0.05, WALL - 0.05), (0.05, 0.05 + math.cos(a) * 1.2, WALL - 0.05 - math.sin(a) * 1.2)], 0.006, web, 4, 'web')
    # kırık sandık + çuval
    box(4.4, 7.6, 0, 0.9, 0.7, 0.42, wood('#8A7A66'), bevel=0.02, name='crate', rot=(0, 0, 12))
    box(4.55, 7.7, 0.42, 0.6, 0.5, 0.05, wood('#8A7A66'), bevel=0.01, name='crate', rot=(0, 8, 30))
    soft(6.2, 8.4, 0, 0.8, 0.6, 0.55, fabric(col='#A89880'), r=0.2, puff=0.35)


def shell_indoor(wall='#EED9B6', wall2='#E3C99E', floor=('planks', '#B8804C', '#7A4E2C', '#D9A56E'), trim='#8E5C34',
                 window=True, door=False, beams=True, niche=False, rug=None, corner=True):
    rnd = random.Random(3)
    FLOORS.get(floor[0], floor_planks)(floor[1], floor[2], floor[3], rnd)
    walls(wall, wall2, trim, window, beams, door, niche)
    if rug and not Lb.G.old:
        x, y, w, d = rug
        kilim_rug(x, y, w, d, 'elibelinde_0.png', z=0.0)
    decor_indoor(corner)
    if Lb.G.old:
        dirt_indoor()


# ----------------------------------------------------------------------------- dış alan
def hills(kind='hills'):
    """Arka kenarlar boyunca 3B sırtlar (yumuşak, katmanlı)."""
    old = Lb.G.old
    cols = [('#9DC27A', 3.6), ('#7FA85A', 2.4)] if kind == 'hills' else [('#F0D7B4', 3.2), ('#E2BE94', 2.2)]
    for i, (col, h) in enumerate(cols):
        m = matte(col, rough=0.95, var=0.18, bump=0.3, scale=1.5) if kind == 'hills' else stone(col, bump=0.5, scale=1.2)
        for side in ('R', 'L'):
            bm = Lb.bmesh.new()
            prof = []
            for k in range(41):
                t = k * N / 40
                f = (0.6 + 0.4 * math.sin(t * 0.9 + i + (2 if side == 'L' else 0))) if kind == 'hills' else \
                    (0.55 + 0.25 * math.sin(t * 1.3 + i) + 0.2 * (1 if int(t * 1.7 + i) % 3 == 0 else 0))
                prof.append((t, h * f))
            back = -0.6 - i * 0.9
            front = -0.05 - i * 0.6
            vs_b, vs_t, vs_f = [], [], []
            for t, zz in prof:
                if side == 'R':
                    vs_b.append(bm.verts.new((t, back, 0))); vs_t.append(bm.verts.new((t, (back + front) / 2, zz))); vs_f.append(bm.verts.new((t, front, 0)))
                else:
                    vs_b.append(bm.verts.new((back, t, 0))); vs_t.append(bm.verts.new(((back + front) / 2, t, zz))); vs_f.append(bm.verts.new((front, t, 0)))
            for k in range(len(prof) - 1):
                bm.faces.new((vs_f[k], vs_f[k + 1], vs_t[k + 1], vs_t[k]))
                bm.faces.new((vs_t[k], vs_t[k + 1], vs_b[k + 1], vs_b[k]))
            o = Lb._bm_obj('hill', bm, m, True)
            sub = o.modifiers.new('s', 'SUBSURF'); sub.levels = 1; sub.render_levels = 2
        if kind == 'hills' and not old and i == 0:   # sırtta seyrek ağaçlar
            rnd = random.Random(8)
            for k in range(7):
                t = rnd.uniform(0.5, 9.5)
                p = (t, -0.45) if k % 2 else (-0.45, t)
                foliage(p[0], p[1], 1.6 + rnd.uniform(0, 0.8), 0.32, '#5E8A36', 4, 0.2, seed=k + 20)


def peri(x, y, h, r, col='#EBCFA8', cap=True, seed=1):
    """Peri bacası: aşınmış, katmanlı tüf konisi + bazalt şapka."""
    rnd = random.Random(seed)
    prof = []
    neck = r * 0.32
    for i in range(15):
        t = i / 14
        rad = neck + (r - neck) * (1 - t) ** 1.6
        rad *= 1 + 0.05 * math.sin(t * 19 + seed)       # yatay erozyon katmanları
        prof.append((rad, t * h))
    o = lathe(x, y, 0, prof, stone(col, bump=0.9, scale=2.2), 36, 'peri')
    disp = o.modifiers.new('d', 'DISPLACE')
    tx = Lb.bpy.data.textures.new('pn', 'CLOUDS'); tx.noise_scale = 0.35
    disp.texture = tx; disp.strength = 0.08
    if cap:
        sphere((x, y, h + neck * 0.35), (neck * 1.9, neck * 1.9, neck * 1.0), stone('#6E5A4A', bump=0.8), 20, 'cap', jitter=neck * 0.3, seed=seed)


def balloon(x, y, z, k, col, col2):
    """Sıcak hava balonu: dilimli zarf + halat + sepet."""
    prof = [(0.12, 0), (0.35, 0.25), (0.85, 0.9), (1.0, 1.4), (0.92, 1.9), (0.6, 2.25), (0.0, 2.4)]
    prof = [(r * k, zz * k) for r, zz in prof]
    for s in range(8):   # dilimler: iki renk sırayla
        pass
    o = lathe(x, y, z, prof, matte(col, rough=0.5, sss=0.1), 32, 'envelope')
    band = lathe(x, y, z + 0.85 * k, [(0.88 * k, 0), (0.98 * k, 0.25 * k), (1.0 * k, 0.5 * k)], matte(col2, rough=0.5), 32, 'band', cap_top=False, cap_bot=False)
    box(x - 0.15 * k, y - 0.15 * k, z - 0.45 * k, 0.3 * k, 0.3 * k, 0.25 * k, matte('#8A5A32', rough=0.9), bevel=0.02, name='basket')
    rope = matte('#5a4030')
    for a in range(4):
        t = a * math.pi / 2 + math.pi / 4
        tube([(x + math.cos(t) * 0.14 * k, y + math.sin(t) * 0.14 * k, z - 0.2 * k), (x + math.cos(t) * 0.12 * k, y + math.sin(t) * 0.12 * k, z)], 0.01, rope, 4)


def peri_backdrop(balloons=False):
    old = Lb.G.old
    hills('peri')
    if balloons and not old:
        for (x, y, z, col, col2, k) in [(2.2, -1.5, 5.4, '#D9452E', '#F2C94C', 0.9), (6.4, -2.0, 6.0, '#2F6FA8', '#F6EFE3', 0.75),
                                        (-1.6, 4.0, 5.0, '#3E8E5A', '#F2C94C', 0.65), (9.5, -3.0, 6.2, '#B23A6E', '#F6EFE3', 0.55)]:
            with group(f'balloon_{x}_{y}'):
                balloon(x, y, z, k, col, col2)
    if not old:
        for (x, y, h) in ((2.2, 1.0, 3.2), (6.0, 0.9, 3.6), (8.2, 1.2, 3.0)):
            with group(f'poplar_{x}_{y}'):
                tree(x, y, h, '#5E8A36', int(x * 10), 'poplar')
        for (x, y) in ((1.0, 3.4), (1.1, 6.0)):
            with group(f'bush_{x}_{y}'):
                foliage(x, y, 0.45, 0.32, '#6FA03A', 9, 0.35, seed=int(y * 10), flowers='#F2A03A')
    for (x, y, h, r) in [(1.2, 0.3, 4.2, 0.8), (3.0, 0.2, 5.4, 0.95), (4.7, 0.3, 3.6, 0.7), (7.4, 0.25, 4.8, 0.9), (9.0, 0.4, 3.4, 0.7),
                         (0.3, 2.4, 4.6, 0.8), (0.25, 4.6, 3.4, 0.7), (0.35, 7.0, 4.4, 0.85)]:
        peri(x, y, h, r / 1.15, '#EBCFA8' if (x + y) % 2 > 1 else '#D9B48A', seed=int(x * 10 + y))


def island(edge):
    """Havada süzülen ada: toprak katmanlı kalın kenar, çıkıntılı taşlar, kökler."""
    rnd = random.Random(12)
    dz = 1.3
    em = stone(edge, bump=0.8, scale=2.0)
    box(0, 0, -dz, N, N, dz - 0.02, em, bevel=0.06, seg=3, name='island')
    dark = stone(shade(edge, 0.7), bump=0.9)
    for k in range(18):   # kenarda gömülü taşlar
        if k % 2:
            box(rnd.uniform(0.2, 9.4), N - 0.15, -dz * rnd.uniform(0.25, 0.85), rnd.uniform(0.3, 0.6), 0.22, rnd.uniform(0.15, 0.28), dark, bevel=0.06, name='rock')
        else:
            box(N - 0.15, rnd.uniform(0.2, 9.4), -dz * rnd.uniform(0.25, 0.85), 0.22, rnd.uniform(0.3, 0.6), rnd.uniform(0.15, 0.28), dark, bevel=0.06, name='rock')
    root = matte('#4a3020', rough=0.9)
    for k in range(5):   # sarkan kökler
        x = rnd.uniform(1, 9)
        tube([(x, N + 0.02, -0.15), (x + 0.1, N + 0.06, -0.5), (x - 0.05, N + 0.05, -0.9)], 0.025, root, 5, 'root', taper=0.7)


def ground(kind, c1, c2, c3):
    rnd = random.Random(21)
    if kind == 'grass':
        box(0, 0, -0.06, N, N, 0.06, matte(c1, rough=0.95, var=0.25, bump=0.4, scale=1.8), bevel=0, name='turf')
        grass_tufts(0.15, 0.15, N - 0.15, N - 0.15, 260 if not Lb.G.old else 120, c2 if not Lb.G.old else '#9A9068', seed=7)
        if not Lb.G.old:   # yabani çiçekler
            fm = [matte(c, rough=0.5) for c in ('#F4F1EA', '#F2C94C', '#E04A6A')]
            for i in range(45):
                sphere((rnd.uniform(0.3, 9.7), rnd.uniform(0.3, 9.7), 0.08), (0.04, 0.04, 0.025), fm[i % 3], 6, 'wildflower')
    elif kind == 'stone':
        floor_stone(c1, c2, c3, rnd)
    elif kind == 'tiles':
        floor_tiles(c1, c2, c3, rnd)
    else:   # toprak / avlu
        box(0, 0, -0.06, N, N, 0.06, stone(c1, bump=0.7, scale=1.6), bevel=0, name='earth')
        pebbles(0.3, 0.3, N - 0.3, N - 0.3, 55, c2, seed=9, size=0.13)
        grass_tufts(0.2, 0.2, N - 0.2, N - 0.2, 40, '#8A9A4A', seed=8, h=0.18)


def back_wall(col, kind):
    if kind in ('stone',):
        stone_wall_blocks(0, -0.15, N, -0.15, 0, 3.2, col, seed=3)
        stone_wall_blocks(-0.15, 0, -0.15, N, 0, 3.2, shade(col, 1.04), seed=4)
    elif kind == 'brick':
        rnd = random.Random(5)
        for side in ('R', 'L'):
            box(*((0, -0.3, 0, N, 0.25, 3.2) if side == 'R' else (-0.3, 0, 0, 0.25, N, 3.2)), matte(shade(col, 0.7), rough=1), bevel=0, name='mortar')
            for r in range(8):
                z = r * 0.4
                t = -0.25 if r % 2 else 0
                while t < N:
                    w = 0.5
                    c = shade(col, rnd.uniform(0.82, 1.1))
                    if side == 'R':
                        box(max(0, t) + 0.02, -0.08, z + 0.02, min(w, N - max(0, t)) - 0.04, 0.06, 0.36, matte(c, rough=0.9, bump=0.3), bevel=0.015, name='brick')
                    else:
                        box(-0.08, max(0, t) + 0.02, z + 0.02, 0.06, min(w, N - max(0, t)) - 0.04, 0.36, matte(c, rough=0.9, bump=0.3), bevel=0.015, name='brick')
                    t += w
    else:   # sıvalı duvar
        box(0, -0.35, 0, N, 0.35, 3.2, plaster(col), bevel=0.02, name='bwall')
        box(-0.35, -0.35, 0, 0.35, N + 0.35, 3.2, plaster(shade(col, 1.05)), bevel=0.02, name='bwall')
    box(-0.4, -0.4, 0, 0.45, 0.45, 3.2, stone(shade(col, 0.9), bump=0.4), bevel=0.03, name='corner')
    cap = stone(shade(col, 0.72), bump=0.4)
    box(-0.4, -0.4, 3.2, N + 0.4, 0.45, 0.2, cap, bevel=0.04, name='wallcap')
    box(-0.4, 0.05, 3.2, 0.45, N - 0.05, 0.2, cap, bevel=0.04, name='wallcap')


def fence():
    rnd = random.Random(14)
    w = wood('#8A5A32', grain=1.5, axis='z')
    for t in [k * 1.0 + 0.5 for k in range(10)]:
        box(t - 0.06, 0.05, 0, 0.12, 0.12, 1.4 + rnd.uniform(-0.08, 0.05), w, bevel=0.02, name='post', rot=(0, rnd.uniform(-3, 3), 0) if Lb.G.old else None)
        box(0.05, t - 0.06, 0, 0.12, 0.12, 1.4 + rnd.uniform(-0.08, 0.05), w, bevel=0.02, name='post')
    rail = wood('#9C6A3E', grain=1.2)
    for zz in (0.55, 1.05):
        if Lb.G.old and zz == 1.05:
            box(0, 0.08, zz, N * 0.6, 0.06, 0.1, rail, name='rail', rot=(0, 6, 0))
        else:
            box(0, 0.08, zz, N, 0.06, 0.1, rail, name='rail')
        box(0.08, 0, zz, 0.06, N, 0.1, rail, name='rail')


def decor_outdoor(trees=True):
    old = Lb.G.old
    rnd = random.Random(2)
    pebbles(8.6, 0.5, 9.6, 9.6, 6, '#A8A090', seed=3, size=0.3)
    for i in range(4):
        x, y = [(0.7, 9.2), (9.3, 0.7), (9.2, 9.2), (0.8, 4.5)][i]
        with group(f'bush_{x}_{y}'):
            foliage(x, y, 0.45, 0.3, '#5E8A36' if not old else '#7d8270', 9, 0.35, seed=2 + i,
                    flowers=((SAF if i % 2 else '#F7F3E8') if not old else None))
    for t in ((2.0, 5.5, 8.5) if trees else ()):
        with group(f'tree_{t}_0.4'):
            tree(t, 0.4, 3.0, '#5E8A36' if not old else '#8a8e80', int(t * 10), 'round')


def dirt_outdoor():
    rnd = Lb.G.rnd
    for k in range(12):   # kuru yaprak öbekleri, çöp, kırık tahta
        x, y = rnd.uniform(1, 9), rnd.uniform(1, 9)
        for j in range(6):
            box(x + rnd.uniform(-0.3, 0.3), y + rnd.uniform(-0.3, 0.3), 0.01, 0.1, 0.06, 0.01, matte(rnd.choice(['#8A6A3A', '#6E5A3A', '#A07A4A'])), bevel=0,
                name='deadleaf', rot=(0, 0, rnd.uniform(0, 180)))
    for k in range(5):
        box(rnd.uniform(1, 9), rnd.uniform(1, 9), 0, rnd.uniform(0.5, 1.1), 0.12, 0.05, wood('#7A6650'), bevel=0.01, name='plank', rot=(0, 0, rnd.uniform(0, 180)))
    pebbles(1, 1, 9, 9, 20, '#8a7a66', seed=33, size=0.16)


def shell_outdoor(ground_=('grass', '#8DB255', '#5E8A36', '#C9D98A'), back='hills', edge='#7A5534', fence_=False,
                  backwall=None, path=None, trees=True, balloons=False):
    if back == 'hills':
        hills('hills')
    elif back == 'peri':
        peri_backdrop(balloons)
    if backwall:
        back_wall(*backwall)
    island(edge)
    ground(*ground_)
    if path:
        x, y, w, d, col = path
        box(x, y, -0.02, w, d, 0.04, stone(col, bump=0.5), bevel=0, name='path')
    if fence_:
        fence()
    decor_outdoor(trees)
    if Lb.G.old:
        dirt_outdoor()
