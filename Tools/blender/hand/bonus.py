"""Oda tamamlanınca gelen süsler (Kapadokya: atlar, kayısı ağaçları, kuş sürüleri…) ve köy yapı seviyeleri (lv2/lv3)."""
import math, random
from .lib import *  # noqa: F401,F403
from . import lib as Lb
from .shells import K, L_, SAF, Z, balloon
from .koy import _cat, _pot


def horse(x, y, col='#8A5A32', mane='#3a2618', facing=1, k=1.6):
    """Kapadokya atı: gövde, bacaklar, boyun, baş, yele, kuyruk, eyer örtüsü."""
    f = facing
    coat = matte(col, rough=0.55, sss=0.05, var=0.08)
    mm = matte(mane, rough=0.9, bump=0.8, scale=40)
    hoof = matte('#2a2420', rough=0.6)
    for dx in (-0.35, 0.33):
        for dy in (-0.1, 0.1):
            cyl_axis((x + dx * k, y + dy * k, 0.05), (x + dx * k, y + dy * k, 0.66 * k), 0.055 * k, coat, 10, 'leg')
            cyl(x + dx * k, y + dy * k, 0, 0.065 * k, 0.06, hoof, 10, 'hoof')
    sphere((x, y, 0.88 * k), (0.55 * k, 0.24 * k, 0.26 * k), coat, 24, 'body')
    cyl_axis((x + 0.42 * f * k, y, 0.98 * k), (x + 0.62 * f * k, y, 1.32 * k), 0.12 * k, coat, 14, 'neck')
    sphere((x + 0.74 * f * k, y, 1.3 * k), (0.22 * k, 0.1 * k, 0.11 * k), coat, 18, 'head')
    for dy in (-0.05, 0.05):
        lathe(x + 0.62 * f * k, y + dy * k, 1.42 * k, [(0.03 * k, 0), (0.0, 0.08 * k)], coat, 6, 'ear')
        sphere((x + 0.8 * f * k, y + dy * 1.6 * k, 1.34 * k), 0.018 * k, matte('#111', rough=0.2), 6, 'eye')
    tube([(x + 0.38 * f * k, y, 1.1 * k), (x + 0.5 * f * k, y, 1.3 * k), (x + 0.6 * f * k, y, 1.42 * k)], 0.05 * k, mm, 8, 'mane')
    tube([(x - 0.52 * f * k, y, 0.95 * k), (x - 0.65 * f * k, y, 0.8 * k), (x - 0.72 * f * k, y, 0.48 * k)], 0.06 * k, mm, 8, 'tail', taper=0.5)
    o = box(x - 0.2 * k, y - 0.27 * k, 0.98 * k, 0.45 * k, 0.54 * k, 0.12 * k, fabric('elibelinde_0.png'), bevel=0.04, name='saddle')
    uv_project(o, 'fit')


def apricot(x, y, h=2.4, seed=1):
    tree(x, y, h, '#6FA03A', seed, 'fruit')
    rnd = random.Random(seed + 9)
    fm = matte('#F2A03A', rough=0.4, sss=0.2)
    for k in range(12):
        a = rnd.random() * math.tau
        sphere((x + math.cos(a) * 0.6, y + math.sin(a) * 0.6, h * 0.8 + rnd.uniform(-0.3, 0.4)), 0.08, fm, 10, 'apricot')


def flock(x, y, z, n=6, seed=1):
    rnd = random.Random(seed)
    wm = matte('#F6F1E6', rough=0.6)
    for k in range(n):
        px, py, pz = x + rnd.uniform(-1.4, 1.4), y + rnd.uniform(-0.6, 0.6), z + rnd.uniform(-0.6, 0.6)
        sphere((px, py, pz), (0.12, 0.05, 0.05), wm, 10, 'bird')
        for side in (-1, 1):   # V kanatlar
            quad([(px - 0.04, py, pz), (px + 0.04, py, pz), (px, py + side * 0.28, pz + 0.12)], wm, 'wing', uv=None)


def dried():
    for i, y in enumerate((8.0, 8.6, 9.2)):
        cyl_axis((0.06, y, 5.0), (0.06, y, 3.5), 0.006, matte('#8A5A32'), 4, 'string')
        m = matte('#C9452E' if i != 1 else '#5A2E4E', rough=0.35, coat=0.3)
        for k in range(5):
            sphere((0.08, y, 4.8 - k * 0.3), (0.06, 0.06, 0.11) if i != 1 else (0.06, 0.06, 0.06), m, 10, 'dried')


def kuruyan():
    prof = [(0.12, 0), (0.22, 0.12), (0.24, 0.3), (0.12, 0.42), (0.13, 0.46)]
    for k in range(5):
        lathe(2.4 + k * 0.6, 7.4, 0, prof, matte('#C98A5E', rough=0.9, bump=0.2), 24, 'drying', cap_top=False)


def barrel_flowers(x, y, col):
    lathe(x, y, 0, [(0.3, 0), (0.36, 0.28), (0.3, 0.55)], wood('#8A5A32', axis='z'), 28, 'barrel', cap_top=False)
    for zz in (0.08, 0.47):
        torus((x, y, zz), 0.32, 0.015, iron(), 'z', 28)
    cyl(x, y, 0.45, 0.29, 0.04, matte('#4a2e1a', rough=1), 20, 'soil')
    foliage(x, y, 0.78, 0.2, '#4F7E2E', 9, 0.22, seed=int(x * 7 + y), flowers=col)


def bunting(y0=9.6):
    cols = [K, SAF, L_, '#3E8E5A', '#6E3A5E']
    pts = [(0.4 + 9.2 * t, y0, 2.4 - math.sin(t * math.pi) * 0.45) for t in [i / 20 for i in range(21)]]
    tube(pts, 0.01, matte('#5a3a22'), 4, 'cord')
    for k in range(11):
        t = (k + 0.5) / 11
        px, pz = 0.4 + 9.2 * t, 2.4 - math.sin(t * math.pi) * 0.45
        quad([(px - 0.16, y0, pz), (px + 0.16, y0, pz), (px, y0, pz - 0.38)], matte(cols[k % 5], rough=0.6), 'pennant', uv=None)


def banner(x, y):
    lathe(x, y, 0, [(0.06, 0), (0.05, 3.0)], brass(), 12, 'pole')
    sphere((x, y, 3.08), 0.09, brass(), 12, 'knob')
    bm = Lb.bmesh.new()
    vs = []
    for r in range(7):
        row = []
        for c in range(9):
            u, v = c / 8, r / 6
            row.append(bm.verts.new((x + u * 0.8, y + math.sin(u * 5) * 0.06, 2.95 - v * 0.75 + (0.1 * (abs(v - 0.5) * 2) * u if u > 0.85 else 0))))
        vs.append(row)
    for r in range(6):
        for c in range(8):
            bm.faces.new((vs[r][c], vs[r][c + 1], vs[r + 1][c + 1], vs[r + 1][c]))
    o = Lb._bm_obj('banner', bm, fabric('yildiz_0.png'), True)
    uv_project(o, 'fit')
    o.modifiers.new('sol', 'SOLIDIFY').thickness = 0.01


def golden_lantern(x, y):
    box(x - 0.04, y - 0.04, 0, 0.08, 0.08, 1.8, wood('#5a3a22', axis='z'), bevel=0.01, name='pole')
    lathe(x, y, 1.78, [(0.1, 0), (0.14, 0.05), (0.14, 0.28), (0.05, 0.36), (0.02, 0.42)], brass(), 8, 'frame')
    lathe(x, y, 1.84, [(0.0, 0), (0.11, 0.03), (0.11, 0.2), (0.0, 0.24)], emit('#FFE08A', 6), 12, 'glow')
    point_light(x, y, 1.95, 40, (1, 0.8, 0.45), 0.1)


def _balloons():
    balloon(8.6, 1.0, 3.6, 0.55 / 1.2, '#F2C94C', '#D9452E')
    balloon(1.0, 2.0, 4.6, 0.5 / 1.2, '#6E3A5E', '#F6EFE3')


PROPS = {
    'bonus:peri:kb-at': lambda: (horse(5.6, 9.0, '#8A5A32'), horse(7.6, 9.6, '#E8E0D0', '#8a7a66', -1)),
    'bonus:peri:kb-agac': lambda: (apricot(9.5, 7.6, 2.4, 3), apricot(9.3, 1.4, 2.0, 4)),
    'bonus:peri:kb-kus': lambda: flock(4.0, 2.0, 6.4, 7, 2),
    'bonus:magara:kb-kurut': dried,
    'bonus:magara:kb-kedi': lambda: _cat(1.0, 4.2),
    'bonus:comlek:kb-agac': lambda: (apricot(1.4, 8.6, 2.3, 5), tree(9.0, 8.8, 3.4, '#5E8A36', 6, 'poplar')),
    'bonus:comlek:kb-kuruyan': kuruyan,
    'bonus:comlek:kb-at': lambda: horse(6.4, 9.7, '#5a3a22', '#2a1a10', -1),
    'bonus:guvercin:kb-kus': lambda: (flock(4.2, 1.0, 6.8, 9, 7), flock(7.0, 2.0, 5.6, 5, 8)),
    'bonus:guvercin:kb-agac': lambda: (tree(9.0, 2.0, 3.8, '#5E8A36', 1, 'poplar'), tree(9.2, 3.4, 3.4, '#5E8A36', 2, 'poplar'), apricot(9.6, 7.0, 2.0, 6)),
    'bonus:balon:kb-balon': _balloons,
    'bonus:balon:kb-at': lambda: horse(2.0, 4.2, '#E8E0D0', '#8a7a66'),
    'bonus:balon:kb-cicek': lambda: [_pot(x, y, c) for (x, y, c) in ((8.4, 8.6, '#E04A6A'), (8.9, 7.8, '#F2C94C'), (2.6, 8.8, '#B38BE0'))],
    'lv2:*:lv2': lambda: (barrel_flowers(9.0, 8.2, '#E04A6A'), barrel_flowers(1.2, 9.2, '#F2C94C'), bunting()),
    'lv3:*:lv3': lambda: (banner(9.4, 6.6), banner(6.6, 9.4), golden_lantern(9.4, 4.6), golden_lantern(4.6, 9.4)),
}
