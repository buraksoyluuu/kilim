"""Kilim · 2.5D izometrik odalar (Homescapes tarzı kesit diorama).

Her alan için:
  Resources/rooms/{key}/base_new.png  onarılmış kabuk (duvar/zemin/sabit dekor, ışık)
  Resources/rooms/{key}/base_old.png  bakımsız kabuk (tozlu, örtülü, çatlak ama okunur)
  Resources/rooms/{key}/{taskId}[_{i}].png  görev eşyası (kırpılmış; stil varyantı i)
  Resources/rooms/{key}/meta.json  {objects: {taskId: {x,y,w,h,depth,anim}}}  (0..1 tuval koordinatı, y yukarı)

İzometri: x sağ-aşağı, y sol-aşağı, z yukarı. Sağ duvar y=0 düzlemi, sol duvar x=0 düzlemi.
Çalıştır: python3 Tools/gen_rooms3d.py  (rsvg-convert gerekir)
"""
import os, io, json, math, random, subprocess
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'rooms')
CW = CH = 1024          # tuval
RENDER = 1024           # çıktı çözünürlüğü
N = 10.0                # oda ızgarası
WALL = 6.0
S = 56.0                # birim → piksel
CX, Y0 = 512.0, 404.0   # arka köşe (0,0,0)
COS, SIN = 0.8660254, 0.5

K, L, SAF, Z, M, CR = '#B23A2E', '#26385F', '#D9A23A', '#6B7A2E', '#6E3A5E', '#F6EFE3'


def P(x, y, z=0.0):
    return (CX + (x - y) * COS * S, Y0 + (x + y) * SIN * S - z * S)


def pts(*ps):
    return ' '.join(f'{a:.1f},{b:.1f}' for a, b in ps)


def shade(hexc, k):
    if not hexc.startswith('#'):
        return hexc
    hexc = hexc.lstrip('#')
    if len(hexc) == 3:
        hexc = ''.join(ch * 2 for ch in hexc)
    r, g, b = int(hexc[0:2], 16), int(hexc[2:4], 16), int(hexc[4:6], 16)
    if k >= 1:
        r, g, b = [int(c + (255 - c) * (k - 1)) for c in (r, g, b)]
    else:
        r, g, b = [int(c * k) for c in (r, g, b)]
    return '#%02x%02x%02x' % tuple(max(0, min(255, c)) for c in (r, g, b))


def mix(a, b, t):
    a, b = a.lstrip('#'), b.lstrip('#')
    ca = [int(a[i:i + 2], 16) for i in (0, 2, 4)]
    cb = [int(b[i:i + 2], 16) for i in (0, 2, 4)]
    return '#%02x%02x%02x' % tuple(int(x + (y - x) * t) for x, y in zip(ca, cb))


class Ctx:
    """Bir katmanın SVG içeriği + desen tanımları. old=True: soluk/eskimiş palet."""

    def __init__(self, old=False):
        self.old = old
        self.defs = []
        self.body = []
        self.n = 0

    def c(self, hexc):
        """Eskimiş hâlde renk soldurma (yine okunur)."""
        if not self.old or not isinstance(hexc, str) or not hexc.startswith('#'):
            return hexc
        h = hexc.lstrip('#')
        if len(h) == 3:
            h = ''.join(ch * 2 for ch in h)
        r, g, b = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
        l = 0.3 * r + 0.59 * g + 0.11 * b
        r, g, b = [int(x * 0.45 + l * 0.55) for x in (r, g, b)]
        r, g, b = int(r * 0.92 + 14), int(g * 0.88 + 10), int(b * 0.8 + 4)
        return '#%02x%02x%02x' % tuple(max(0, min(255, v)) for v in (r, g, b))

    def add(self, s):
        self.body.append(s)

    def uid(self, p='p'):
        self.n += 1
        return f'{p}{self.n}'

    # ---------- desenler (düzlem koordinatında, 1 birim = 1 ızgara) ----------
    def pattern(self, kind, plane, origin, scale=1.0, cols=None):
        """plane: 'floor'(x,y) | 'L'(y,z on x=const) | 'R'(x,z on y=const). origin: (x,y,z) dünyada."""
        ox, oy = P(*origin)
        u = scale
        if plane == 'floor':
            m = (COS * S * u, SIN * S * u, -COS * S * u, SIN * S * u, ox, oy)
        elif plane == 'L':
            m = (-COS * S * u, SIN * S * u, 0, -S * u, ox, oy)
        else:
            m = (COS * S * u, SIN * S * u, 0, -S * u, ox, oy)
        pid = self.uid('pat')
        cols = [self.c(x) for x in (cols or [K, SAF, L, CR])]
        a, b, cc, d = cols[0], cols[1], cols[2], cols[3]
        if kind == 'kilim':
            inner = (f'<rect width="1" height="1" fill="{a}"/><path d="M.5 .08 L.92 .5 L.5 .92 L.08 .5Z" fill="{b}"/>'
                     f'<path d="M.5 .26 L.74 .5 L.5 .74 L.26 .5Z" fill="{cc}"/><path d="M.5 .42 L.58 .5 L.5 .58 L.42 .5Z" fill="{d}"/>'
                     f'<path d="M0 0 L.12 0 L0 .12Z M1 0 L.88 0 L1 .12Z M0 1 L.12 1 L0 .88Z M1 1 L.88 1 L1 .88Z" fill="{d}"/>')
        elif kind == 'stripes':
            inner = (f'<rect width="1" height="1" fill="{a}"/><rect y=".2" width="1" height=".12" fill="{b}"/>'
                     f'<rect y=".55" width="1" height=".2" fill="{cc}"/><rect y=".82" width="1" height=".06" fill="{d}"/>')
        elif kind == 'planks':
            inner = (f'<rect width="1" height="1" fill="{a}"/><rect width="1" height=".03" fill="{b}"/>'
                     f'<rect y=".5" width="1" height=".03" fill="{b}"/><rect x=".35" width=".02" height=".5" fill="{b}"/>'
                     f'<rect x=".8" y=".5" width=".02" height=".5" fill="{b}"/><rect y=".08" width="1" height=".14" fill="{cc}" opacity=".25"/>')
        elif kind == 'tiles':
            inner = (f'<rect width="1" height="1" fill="{a}"/><rect x=".04" y=".04" width=".92" height=".92" rx=".1" fill="{b}"/>'
                     f'<path d="M.5 .3 L.7 .5 L.5 .7 L.3 .5Z" fill="{cc}" opacity=".28"/>')
        elif kind == 'stone':
            inner = (f'<rect width="1" height="1" fill="{b}"/><rect x=".03" y=".03" width=".55" height=".44" rx=".08" fill="{a}"/>'
                     f'<rect x=".62" y=".03" width=".35" height=".44" rx=".08" fill="{cc}"/><rect x=".03" y=".52" width=".3" height=".45" rx=".08" fill="{cc}"/>'
                     f'<rect x=".37" y=".52" width=".6" height=".45" rx=".08" fill="{a}"/>')
        elif kind == 'brick':
            inner = (f'<rect width="1" height="1" fill="{b}"/><rect x=".02" y=".03" width=".46" height=".44" fill="{a}"/><rect x=".52" y=".03" width=".46" height=".44" fill="{cc}"/>'
                     f'<rect x="-.23" y=".53" width=".46" height=".44" fill="{cc}"/><rect x=".27" y=".53" width=".46" height=".44" fill="{a}"/><rect x=".77" y=".53" width=".46" height=".44" fill="{cc}"/>')
        elif kind == 'grass':
            inner = (f'<rect width="1" height="1" fill="{a}"/><path d="M.1 .3 l.03 -.12 l.03 .12 M.6 .7 l.03 -.14 l.03 .14 M.4 .15 l.02 -.1 l.02 .1 M.8 .35 l.03 -.12 l.03 .12" stroke="{b}" stroke-width=".03" fill="none"/>'
                     f'<circle cx=".25" cy=".75" r=".05" fill="{cc}" opacity=".5"/><circle cx=".75" cy=".15" r=".04" fill="{cc}" opacity=".4"/>')
        elif kind == 'plaster':
            inner = (f'<rect width="1" height="1" fill="{a}"/><rect x="0" y=".48" width="1" height=".02" fill="{cc}" opacity=".18"/>'
                     f'<rect x=".1" y=".1" width=".35" height=".25" rx=".1" fill="{b}" opacity=".07"/>'
                     f'<rect x=".55" y=".62" width=".4" height=".22" rx=".1" fill="{b}" opacity=".06"/>')
        else:  # earth
            inner = (f'<rect width="1" height="1" fill="{a}"/><circle cx=".3" cy=".3" r=".08" fill="{b}" opacity=".5"/>'
                     f'<circle cx=".7" cy=".6" r=".06" fill="{b}" opacity=".4"/><circle cx=".5" cy=".85" r=".05" fill="{cc}" opacity=".4"/>')
        self.defs.append(f'<pattern id="{pid}" width="1" height="1" patternUnits="userSpaceOnUse" '
                         f'patternTransform="matrix({" ".join(f"{v:.3f}" for v in m)})">{inner}</pattern>')
        return f'url(#{pid})'

    # ---------- ilkel şekiller ----------
    def poly(self, ps, fill, extra=''):
        self.add(f'<polygon points="{pts(*ps)}" fill="{fill}" {extra}/>')

    def floor_rect(self, x, y, w, d, fill, z=0.0, extra=''):
        self.poly([P(x, y, z), P(x + w, y, z), P(x + w, y + d, z), P(x, y + d, z)], fill, extra)

    def wallL_rect(self, y, z, w, h, fill, x=0.0, extra=''):
        """Sol duvar (x sabit) üzerinde y..y+w, z..z+h."""
        self.poly([P(x, y, z), P(x, y + w, z), P(x, y + w, z + h), P(x, y, z + h)], fill, extra)

    def wallR_rect(self, x, z, w, h, fill, y=0.0, extra=''):
        self.poly([P(x, y, z), P(x + w, y, z), P(x + w, y, z + h), P(x, y, z + h)], fill, extra)

    def box(self, x, y, z, w, d, h, col, top=None, left=None, right=None, pat_top=None, pat_front=None, edge=True):
        col = self.c(col)
        t = top or shade(col, 1.18)
        lf = left or shade(col, 0.96)
        rt = right or shade(col, 0.74)
        # sol ön yüz (y = y+d), sağ ön yüz (x = x+w), üst
        self.poly([P(x, y + d, z), P(x + w, y + d, z), P(x + w, y + d, z + h), P(x, y + d, z + h)], lf)
        if pat_front:
            self.poly([P(x, y + d, z), P(x + w, y + d, z), P(x + w, y + d, z + h), P(x, y + d, z + h)], pat_front, 'opacity=".9"')
        self.poly([P(x + w, y, z), P(x + w, y + d, z), P(x + w, y + d, z + h), P(x + w, y, z + h)], rt)
        self.poly([P(x, y, z + h), P(x + w, y, z + h), P(x + w, y + d, z + h), P(x, y + d, z + h)], t)
        if pat_top:
            self.poly([P(x, y, z + h), P(x + w, y, z + h), P(x + w, y + d, z + h), P(x, y + d, z + h)], pat_top, 'opacity=".95"')
        if edge:
            a, b, cc = P(x, y + d, z + h), P(x + w, y + d, z + h), P(x + w, y, z + h)
            self.add(f'<polyline points="{pts(a, b, cc)}" fill="none" stroke="#ffffff" stroke-opacity=".35" stroke-width="2"/>')

    def cyl(self, x, y, z, r, h, col, top=None, rim=None):
        col = self.c(col)
        cx, cy = P(x, y, z)
        _, ty = P(x, y, z + h)
        rx, ry = r * S * 1.0, r * S * 0.5
        gid = self.uid('g')
        self.defs.append(f'<linearGradient id="{gid}" x1="0" x2="1"><stop offset="0" stop-color="{shade(col, 1.1)}"/>'
                         f'<stop offset=".45" stop-color="{col}"/><stop offset="1" stop-color="{shade(col, 0.62)}"/></linearGradient>')
        self.add(f'<path d="M{cx - rx:.1f} {ty:.1f} L{cx - rx:.1f} {cy:.1f} A{rx:.1f} {ry:.1f} 0 0 0 {cx + rx:.1f} {cy:.1f} '
                 f'L{cx + rx:.1f} {ty:.1f}Z" fill="url(#{gid})"/>')
        self.add(f'<ellipse cx="{cx:.1f}" cy="{ty:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{self.c(top) if top else shade(col, 1.2)}"/>')
        if rim:
            self.add(f'<ellipse cx="{cx:.1f}" cy="{ty:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="none" stroke="{self.c(rim)}" stroke-width="4"/>')

    def shadow(self, x, y, rx, ry=None, op=0.28):
        cx, cy = P(x, y, 0)
        self.add(f'<ellipse cx="{cx:.1f}" cy="{cy:.1f}" rx="{rx * S:.1f}" ry="{(ry or rx * 0.5) * S:.1f}" fill="#2a1408" '
                 f'opacity="{op}" filter="url(#blur8)"/>')

    def ell(self, x, y, z, rx, ry, col, extra=''):
        cx, cy = P(x, y, z)
        self.add(f'<ellipse cx="{cx:.1f}" cy="{cy:.1f}" rx="{rx * S:.1f}" ry="{ry * S:.1f}" fill="{self.c(col)}" {extra}/>')

    def bush(self, x, y, z, r, col, flowers=None, seed=1):
        rnd = random.Random(seed)
        self.shadow(x, y, r * 0.9)
        for i in range(9):
            a = i / 9 * math.pi * 2
            dx, dz = math.cos(a) * r * 0.45, math.sin(a) * r * 0.35 + r * 0.6
            self.ell(x + dx * 0.6, y - dx * 0.6, z + dz, r * 0.48, r * 0.42, shade(col, 0.85 + rnd.random() * 0.3))
        self.ell(x, y, z + r * 0.75, r * 0.55, r * 0.45, shade(col, 1.12))
        if flowers:
            for i in range(10):
                a = rnd.random() * math.pi * 2
                dx = math.cos(a) * r * 0.5
                self.ell(x + dx * 0.6, y - dx * 0.6, z + r * 0.5 + rnd.random() * r * 0.6, 0.09, 0.09, flowers)

    def tree(self, x, y, h, col, seed=3, trunk='#6B4426'):
        self.shadow(x, y, 1.6, 0.8, 0.3)
        self.cyl(x, y, 0, 0.22, h * 0.55, trunk)
        rnd = random.Random(seed)
        for i in range(14):
            a = rnd.random() * math.pi * 2
            rr = rnd.random() * 1.0
            dx, dz = math.cos(a) * rr, math.sin(a) * rr * 0.7
            self.ell(x + dx * 0.7, y - dx * 0.7, h * 0.78 + dz, 0.75, 0.62, shade(col, 0.78 + rnd.random() * 0.4))
        self.ell(x - 0.2, y + 0.2, h * 0.95, 0.6, 0.45, shade(col, 1.2))

    def text(self, x, y, z, s, size, col, anchor='middle'):
        cx, cy = P(x, y, z)
        self.add(f'<text x="{cx:.1f}" y="{cy:.1f}" font-family="DejaVu Sans" font-weight="bold" font-size="{size}" '
                 f'fill="{self.c(col)}" text-anchor="{anchor}">{s}</text>')

    def svg(self):
        defs = ('<defs><filter id="blur8" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="8"/></filter>'
                '<filter id="blur3" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="3"/></filter>'
                '<filter id="blur20" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="22"/></filter>'
                + ''.join(self.defs) + '</defs>')
        return f'<svg xmlns="http://www.w3.org/2000/svg" width="{CW}" height="{CH}" viewBox="0 0 {CW} {CH}">{defs}{"".join(self.body)}</svg>'


def render(ctx):
    p = subprocess.run(['rsvg-convert', '-w', str(RENDER), '-h', str(RENDER)], input=ctx.svg().encode(), capture_output=True, check=True)
    return Image.open(io.BytesIO(p.stdout)).convert('RGBA')


# =====================================================================================
# Oda kabukları
# =====================================================================================

def shell_indoor(cx, wall='#EED9B6', wall2='#E3C99E', floor=('planks', '#B8804C', '#7A4E2C', '#D9A56E'), trim='#8E5C34',
                 window=True, door=False, beams=True, niche=False, rug=None, corner=True):
    o = cx.old
    # zemin
    fk = floor[0]
    cx.floor_rect(0, 0, N, N, cx.c(floor[1]))
    cx.floor_rect(0, 0, N, N, cx.pattern(fk, 'floor', (0, 0, 0), 1.0 if fk != 'planks' else 1.25, [floor[1], floor[2], floor[3], '#ffffff']))
    # duvarlar (sol açık, sağ biraz koyu)
    cx.wallL_rect(0, 0, N, WALL, cx.c(wall))
    cx.wallL_rect(0, 0, N, WALL, cx.pattern('plaster', 'L', (0, 0, 0), 2.0, [wall, '#ffffff', '#d6b98c', '#fff']))
    cx.wallR_rect(0, 0, N, WALL, cx.c(wall2))
    cx.wallR_rect(0, 0, N, WALL, cx.pattern('plaster', 'R', (0, 0, 0), 2.0, [wall2, '#ffffff', '#c9a878', '#fff']))
    # duvar dibi süpürgelik + üst kilim bordür
    cx.wallL_rect(0, 0, N, 0.35, cx.c(trim))
    cx.wallR_rect(0, 0, N, 0.35, cx.c(shade(trim, 0.85)))
    if not o:
        cx.wallL_rect(0, WALL - 0.55, N, 0.4, cx.pattern('kilim', 'L', (0, 0, WALL - 0.55), 0.4))
        cx.wallR_rect(0, WALL - 0.55, N, 0.4, cx.pattern('kilim', 'R', (0, 0, WALL - 0.55), 0.4))
    # duvar kalınlığı (üst kenar)
    cx.poly([P(0, 0, WALL), P(N, 0, WALL), P(N, -0.35, WALL), P(-0.35, -0.35, WALL), P(-0.35, N, WALL), P(0, N, WALL)], cx.c(shade(trim, 0.9)))
    if beams:
        for i in range(1, 5):
            xx = i * N / 5
            cx.wallR_rect(xx - 0.12, WALL - 0.2, 0.24, 0.2, cx.c(trim))
    if niche:
        cx.wallR_rect(6.4, 2.6, 1.6, 2.2, cx.c(shade(wall2, 0.78)))
        cx.wallR_rect(6.5, 2.7, 1.4, 1.9, cx.c(shade(wall2, 0.68)))
    if window:
        # sol duvarda pencere boşluğu + gökyüzü
        cx.wallL_rect(2.6, 2.4, 2.8, 2.6, cx.c('#6E4A2C'))
        cx.wallL_rect(2.75, 2.55, 2.5, 2.3, '#a9cbe0' if not o else '#9aa3a6')
        cx.wallL_rect(2.75, 2.55, 2.5, 0.9, '#9dbf5e' if not o else '#8f957d')
        cx.wallL_rect(3.98, 2.55, 0.06, 2.3, cx.c('#6E4A2C'))
        cx.wallL_rect(2.75, 3.7, 2.5, 0.06, cx.c('#6E4A2C'))
        # içeri düşen ışık
        if not o:
            a, b = P(0, 2.75, 4.85), P(0, 5.25, 4.85)
            c2, d2 = P(4.5, 7.6, 0), P(4.5, 4.3, 0)
            cx.add(f'<polygon points="{pts(a, b, c2, d2)}" fill="#FFF3C8" opacity=".22" filter="url(#blur20)"/>')
        else:
            # tahta çakılmış
            for k in range(3):
                cx.wallL_rect(2.6, 2.9 + k * 0.7, 2.8, 0.22, '#7a6650')
    if door:
        cx.wallR_rect(1.2, 0.35, 1.8, 3.6, cx.c('#7C4E2A'))
        cx.wallR_rect(1.3, 0.35, 1.6, 3.45, cx.c('#9A6538'))
    if rug and not o:
        x, y, w, d = rug
        cx.floor_rect(x, y, w, d, cx.pattern('kilim', 'floor', (x, y, 0), 1.0))
    decor_indoor(cx, corner=corner)
    if o:
        dirt(cx)


def shell_outdoor(cx, ground=('grass', '#8DB255', '#5E8A36', '#C9D98A'), back='hills', edge='#7A5534', fence=False,
                  backwall=None, path=None, trees=True, balloons=False):
    """Havada süzülen diorama adası: zemin + kalın toprak kenar + arka plan (tepe/duvar)."""
    o = cx.old
    # arka plan: gök ve tepeler (sağ/sol arka kenarlar boyunca yükselen)
    # gök kutusu yok: tepeler doğrudan sıcak arka zemine oturur (diorama adası)
    if back == 'hills':
        for i, (h, col) in enumerate([(3.6, '#9DC27A'), (2.4, '#7FA85A')]):
            colc = cx.c(col)
            cx.add(f'<path d="M{P(0, 0, 0)[0]:.1f} {P(0, 0, 0)[1]:.1f} '
                   + ' '.join(f'L{P(t, 0, h * (0.6 + 0.4 * math.sin(t * 0.9 + i)))[0]:.1f} {P(t, 0, h * (0.6 + 0.4 * math.sin(t * 0.9 + i)))[1]:.1f}' for t in [k * 0.5 for k in range(21)])
                   + f' L{P(N, 0, 0)[0]:.1f} {P(N, 0, 0)[1]:.1f}Z" fill="{colc}"/>')
            cx.add(f'<path d="M{P(0, 0, 0)[0]:.1f} {P(0, 0, 0)[1]:.1f} '
                   + ' '.join(f'L{P(0, t, h * (0.6 + 0.4 * math.sin(t * 0.8 + i + 2)))[0]:.1f} {P(0, t, h * (0.6 + 0.4 * math.sin(t * 0.8 + i + 2)))[1]:.1f}' for t in [k * 0.5 for k in range(21)])
                   + f' L{P(0, N, 0)[0]:.1f} {P(0, N, 0)[1]:.1f}Z" fill="{shade(colc, 0.94)}"/>')
    if back == 'peri':
        peri_backdrop(cx, balloons)
    if backwall:
        col, kind = backwall
        cx.wallR_rect(0, 0, N, 3.2, cx.c(col))
        cx.wallR_rect(0, 0, N, 3.2, cx.pattern(kind, 'R', (0, 0, 0), 0.8, [col, shade(col, 0.75), shade(col, 1.12), '#fff']))
        cx.wallL_rect(0, 0, N, 3.2, cx.c(shade(col, 1.06)))
        cx.wallL_rect(0, 0, N, 3.2, cx.pattern(kind, 'L', (0, 0, 0), 0.8, [shade(col, 1.06), shade(col, 0.78), shade(col, 1.15), '#fff']))
        cx.poly([P(0, 0, 3.2), P(N, 0, 3.2), P(N, -0.3, 3.4), P(-0.3, -0.3, 3.4), P(-0.3, N, 3.4), P(0, N, 3.2)], cx.c(shade(col, 0.7)))
    # ada kenarı (toprak kalınlığı, ön iki yüz)
    dz = 1.3
    cx.poly([P(0, N, 0), P(N, N, 0), P(N, N, -dz), P(0, N, -dz)], cx.c(edge))
    cx.poly([P(N, 0, 0), P(N, N, 0), P(N, N, -dz), P(N, 0, -dz)], cx.c(shade(edge, 0.72)))
    for k in range(6):
        t = k * 1.7 + 0.5
        cx.ell(t, N, -dz * 0.45, 0.35, 0.14, shade(edge, 0.8))
        cx.ell(N, t, -dz * 0.6, 0.3, 0.12, shade(edge, 0.62))
    # zemin
    cx.floor_rect(0, 0, N, N, cx.c(ground[1]))
    cx.floor_rect(0, 0, N, N, cx.pattern(ground[0], 'floor', (0, 0, 0), 1.0, [ground[1], ground[2], ground[3], '#fff']))
    if path:
        x, y, w, d, col = path
        cx.floor_rect(x, y, w, d, cx.c(col))
        cx.floor_rect(x, y, w, d, cx.pattern('earth', 'floor', (x, y, 0), 0.7, [col, shade(col, 0.8), shade(col, 1.1), '#fff']))
    if fence:
        for t in [k * 1.0 + 0.5 for k in range(10)]:
            cx.box(t - 0.06, 0.05, 0, 0.12, 0.12, 1.4, '#8A5A32', edge=False)
            cx.box(0.05, t - 0.06, 0, 0.12, 0.12, 1.4, '#8A5A32', edge=False)
        cx.wallR_rect(0, 1.0, N, 0.12, cx.c('#9C6A3E'), y=0.1)
        cx.wallL_rect(0, 1.0, N, 0.12, cx.c('#9C6A3E'), x=0.1)
    decor_outdoor(cx, trees=trees)
    if o:
        dirt(cx, outdoor=True)


def decor_indoor(cx, seed=1, lamp_xy=(5.0, 5.0), corner=True):
    """Sabit dekor: duvar tabakları, niş testileri, köşe minder, tavan kirişi, asılı lamba ışığı (görevden bağımsız)."""
    rnd = random.Random(seed)
    o = cx.old
    for i in range(3):
        y = 6.6 + i * 0.9
        cx.ell(0.04, y, 4.6, 0.32, 0.32, '#E8DCC6' if not o else '#bdb5a8')
        cx.ell(0.04, y, 4.6, 0.22, 0.22, ['#2F6FA8', K, Z][i] if not o else '#a09a90')
    # köşe minder ve kilim yolluk
    cx.box(8.6, 8.4, 0, 1.2, 1.2, 0.35, '#7A1F2B' if not o else '#8a8278')
    cx.box(8.7, 8.5, 0.35, 1.0, 1.0, 0.25, '#D9A23A' if not o else '#9a9286')
    if not o:
        cx.floor_rect(0.6, 7.6, 1.4, 2.2, cx.pattern('stripes', 'floor', (0.6, 7.6, 0), 0.5, [L, K, SAF, CR]), z=0.01)
    # yerde testi + saksı (sağ ön köşe). O köşeyi görev eşyası/kapı kullanan odalarda kapalı: üst üste binmesin
    if not corner: return
    cx.shadow(9.2, 1.0, 0.45)
    cx.cyl(9.2, 1.0, 0, 0.32, 0.9, '#B8693A', top='#8a4a24')
    cx.cyl(9.2, 1.0, 0.9, 0.16, 0.25, '#B8693A')
    if not o:
        cx.shadow(9.3, 2.4, 0.5)
        cx.cyl(9.3, 2.4, 0, 0.34, 0.5, '#C4693A', top='#5a3a22')
        cx.bush(9.3, 2.4, 0.35, 0.5, '#4F7E2E', seed=seed + 50)


def decor_outdoor(cx, seed=2, trees=True):
    rnd = random.Random(seed)
    o = cx.old
    for i in range(7):
        x, y = rnd.uniform(0.5, 9.5), rnd.uniform(8.6, 9.6) if i % 2 else rnd.uniform(0.5, 9.5)
        if i % 2 == 0:
            x = rnd.uniform(8.8, 9.6)
        cx.ell(x, y, 0.12, rnd.uniform(0.25, 0.45), rnd.uniform(0.14, 0.22), '#A8A090' if not o else '#9a968c')
    for i in range(4):
        x, y = [(0.7, 9.2), (9.3, 0.7), (9.2, 9.2), (0.8, 4.5)][i]
        cx.bush(x, y, 0, 0.55 + 0.1 * (i % 2), '#5E8A36' if not o else '#7d8270', flowers=(SAF if i % 2 else '#F7F3E8') if not o else None, seed=seed + i)
    # uzakta selvi/ağaçlar (arka kenarlar); kapı gibi arka duvara görev gelen alanlarda yok
    for t in ((2.0, 5.5, 8.5) if trees else ()):
        cx.tree(t, 0.4, 3.0, '#5E8A36' if not o else '#8a8e80', seed=int(t * 10))


def dirt(cx, outdoor=False, seed=5):
    """Bakımsız hâl: toz lekeleri, örümcek ağı, döküntü, çatlaklar (eşyalar örtülü değil, ama okunur)."""
    rnd = random.Random(seed)
    for i in range(14):
        x, y = rnd.uniform(0.8, N - 0.8), rnd.uniform(0.8, N - 0.8)
        cx.ell(x, y, 0, rnd.uniform(0.3, 0.9), rnd.uniform(0.15, 0.4), '#7d6f5f', 'opacity=".35"')
    for i in range(10):
        x, y = rnd.uniform(1, N - 1), rnd.uniform(1, N - 1)
        cx.box(x, y, 0, rnd.uniform(0.15, 0.4), rnd.uniform(0.1, 0.3), rnd.uniform(0.05, 0.15), '#8a7a66', edge=False)
    if not outdoor:
        # çatlaklar
        for wall in ('L', 'R'):
            x0 = rnd.uniform(1.5, 8)
            ps = [(x0, 5.5)]
            for k in range(5):
                ps.append((ps[-1][0] + rnd.uniform(-0.35, 0.35), ps[-1][1] - rnd.uniform(0.5, 0.9)))
            q = [P(0, a, b) if wall == 'L' else P(a, 0, b) for a, b in ps]
            cx.add(f'<polyline points="{pts(*q)}" fill="none" stroke="#5a4636" stroke-width="3" opacity=".7"/>')
        # köşe örümcek ağı
        c0 = P(0, 0, WALL)
        for k in range(5):
            a = math.radians(200 + k * 25)
            cx.add(f'<line x1="{c0[0]}" y1="{c0[1]}" x2="{c0[0] + math.cos(a) * 130:.1f}" y2="{c0[1] - math.sin(a) * 130:.1f}" stroke="#eee" stroke-width="1.5" opacity=".7"/>')
        for r in (40, 75, 110):
            cx.add(f'<path d="M{c0[0] - r:.1f} {c0[1] + r * 0.2:.1f} Q{c0[0]:.1f} {c0[1] + r * 0.9:.1f} {c0[0] + r:.1f} {c0[1] + r * 0.2:.1f}" fill="none" stroke="#eee" stroke-width="1.2" opacity=".6"/>')
    # toz huzmesi (soğuk)
    cx.add(f'<rect width="{CW}" height="{CH}" fill="#b8b0a0" opacity=".10"/>')


# =====================================================================================
# Eşyalar (görev başına). f(cx, s): s = stil indeksi (yoksa 0)
# =====================================================================================

def window_frame(cx, s):
    # çini çerçeve: pencere etrafında mavi-beyaz çini
    for k in range(9):
        t = 2.45 + k * 0.36
        col = ['#2F6FA8', '#ffffff', '#2F6FA8'][k % 3]
        cx.wallL_rect(t, 5.0, 0.34, 0.3, cx.c(col), x=0.02)
        cx.wallL_rect(t, 2.1, 0.34, 0.3, cx.c(col), x=0.02)
    for k in range(8):
        z = 2.4 + k * 0.34
        col = ['#2F6FA8', '#ffffff'][k % 2]
        cx.wallL_rect(2.45, z, 0.18, 0.32, cx.c(col), x=0.02)
        cx.wallL_rect(5.42, z, 0.18, 0.32, cx.c(col), x=0.02)
    cx.box(0.05, 2.4, 2.1, 0.55, 3.2, 0.14, '#E8DCC6')


def curtain(cx, s):
    cols = [(K, SAF, L), ('#7A1F2B', '#D9A23A', '#3B1E2A'), (L, '#C9A23A', K)][s]
    for side, y in ((0, 2.35), (1, 4.75)):
        for k in range(5):
            yy = y + k * 0.18
            cx.wallL_rect(yy, 2.2, 0.2, 3.05, shade(cols[0], 0.85 + 0.25 * (k % 2)), x=0.12)
        cx.wallL_rect(y, 2.2, 0.9, 3.05, cx.pattern('stripes', 'L', (0.13, y, 2.2), 0.5, [cols[0], cols[1], cols[2], CR]), x=0.13)
    cx.box(0.08, 2.1, 5.3, 0.12, 3.8, 0.12, '#6B4426')
    cx.ell(0.1, 2.1, 5.36, 0.12, 0.1, SAF)
    cx.ell(0.1, 5.9, 5.36, 0.12, 0.1, SAF)


def sedir_cushions(cx, s):
    for i, col in enumerate([K, L, SAF, Z]):
        x = 2.2 + i * 1.5
        cx.box(x, 0.45, 1.25, 1.1, 0.45, 1.0, col, pat_front=cx.pattern('kilim', 'L', (x, 0.9, 1.25), 0.5, [col, SAF, L, CR]))
        cx.ell(x + 0.55, 0.9, 1.75, 0.18, 0.12, CR)


def chest(cx, s):
    x, y = 6.6, 6.4
    cx.shadow(x + 1.0, y + 0.7, 1.5)
    cx.box(x, y, 0, 2.0, 1.3, 1.1, '#8A5530', pat_front=cx.pattern('stripes', 'L', (x, y + 1.3, 0.3), 0.5, ['#8A5530', SAF, '#5E3519', '#E8C37A']))
    cx.box(x - 0.05, y - 0.05, 1.1, 2.1, 1.4, 0.32, '#6E4220')
    for t in (0.35, 1.6):
        cx.wallR_rect(x + t, 0.2, 0.12, 1.2, cx.c(SAF), y=y + 1.31)
    cx.ell(x + 1.0, y + 1.31, 0.75, 0.12, 0.12, SAF)


def ocak_clean(cx, s):
    # taş ocak (sağ duvar) + ateş
    cx.box(3.2, 0.05, 0, 2.6, 1.2, 3.3, '#CFC2AE', pat_front=cx.pattern('stone', 'L', (3.2, 1.25, 0), 0.6, ['#D8CCB8', '#9c8d78', '#C4B49C', '#fff']))
    cx.box(3.0, 0.0, 3.3, 3.0, 1.5, 0.35, '#B7A68C')
    cx.wallR_rect(3.75, 0.25, 1.5, 1.5, '#3a2416', y=1.26)
    fire(cx, 4.5, 1.0, 0.3)


def fire(cx, x, y, z, k=1.0):
    cx.ell(x, y, z + 0.25 * k, 0.55 * k, 0.5 * k, '#FFB347', 'opacity=".55" filter="url(#blur8)"')
    for i, (dx, h, col) in enumerate([(-0.2, 0.7, '#E85D2C'), (0.15, 0.85, '#F28C28'), (0.0, 0.55, '#FFD166')]):
        bx, by = P(x + dx, y - dx, z)
        w = 0.22 * S * k
        cx.add(f'<path d="M{bx - w:.1f} {by:.1f} Q{bx - w * 0.6:.1f} {by - h * S * k * 0.7:.1f} {bx:.1f} {by - h * S * k:.1f} '
               f'Q{bx + w * 0.6:.1f} {by - h * S * k * 0.7:.1f} {bx + w:.1f} {by:.1f}Z" fill="{col}"/>')


def copper_pots(cx, s):
    cx.wallL_rect(1.0, 4.6, 7.8, 0.12, cx.c('#6B4426'), x=0.05)
    for i in range(6):
        y = 1.4 + i * 1.25
        r = 0.42 + 0.08 * (i % 3)
        cx.wallL_rect(y + 0.38, 4.0, 0.05, 0.62, cx.c('#444'), x=0.06)
        cx.cyl(0.45, y + 0.4, 3.4 - r, r, 0.55, '#C46E3A', top='#E6A066')


def sofra(cx, s):
    pat = ['kilim', 'stripes', 'plaster'][s]
    cols = [[CR, K, Z, SAF], [K, SAF, CR, L], ['#EDE3CF', '#d8ccb5', '#f6f0e2', '#fff']][s]
    x, y = 5.0, 5.0
    cx.shadow(x, y, 2.0)
    cx.cyl(x, y, 0, 1.8, 0.55, '#8A5530', top=cols[0])
    cx.ell(x, y, 0.56, 1.6, 0.78, cols[0])
    cx.ell(x, y, 0.57, 1.35, 0.64, cols[1], 'opacity=".55"')
    for i, col in enumerate(['#ffffff', '#E8C37A', K, '#ffffff']):
        a = i * math.pi / 2 + 0.5
        cx.cyl(x + math.cos(a) * 0.8, y + math.sin(a) * 0.8, 0.57, 0.22, 0.12, col)


def kiler(cx, s):
    for k in range(3):
        z = 1.0 + k * 1.2
        cx.box(0.05, 6.3, z, 0.7, 3.2, 0.12, '#8A5530')
        for j in range(4):
            col = [SAF, K, '#E8DCC6', Z][(j + k) % 4]
            cx.cyl(0.4, 6.75 + j * 0.75, z + 0.12, 0.25, 0.6, col, top='#C9B08A')


def courtyard_stones(cx, s):
    cx.floor_rect(1.5, 1.5, 7.5, 7.5, cx.pattern('stone', 'floor', (1.5, 1.5, 0), 0.9, ['#D8CBB6', '#9C8D78', '#C9BBA3', '#fff']))


def fountain(cx, s):
    cx.box(4.0, 0.2, 0, 2.6, 0.9, 2.6, '#D8CBB6', pat_front=cx.pattern('stone', 'L', (4.0, 1.1, 0), 0.6, ['#E3D7C3', '#a89880', '#d2c4ab', '#fff']))
    cx.box(3.8, 0.2, 0, 3.0, 1.9, 0.55, '#C9BBA3')
    cx.floor_rect(3.95, 1.15, 2.7, 0.85, '#6FB6D6', z=0.56)
    a, b = P(5.3, 1.1, 1.9), P(5.3, 1.6, 0.56)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{a[0] + 6:.1f} {(a[1] + b[1]) / 2:.1f} {b[0]:.1f} {b[1]:.1f}" stroke="#BEE6F5" stroke-width="7" fill="none"/>')
    cx.box(5.15, 1.05, 1.8, 0.3, 0.3, 0.12, '#B8873A')


def pergola(cx, s):
    for (x, y) in ((1.2, 5.2), (1.2, 8.6), (4.6, 5.2), (4.6, 8.6)):
        cx.box(x, y, 0, 0.24, 0.24, 3.6, '#7C4E2A')
    cx.box(1.1, 5.1, 3.6, 3.8, 3.8, 0.15, '#8A5A32')
    rnd = random.Random(9)
    for i in range(26):
        x, y = rnd.uniform(1.2, 4.8), rnd.uniform(5.2, 8.8)
        cx.ell(x, y, 3.85, 0.45, 0.25, shade('#6E9A3A', 0.8 + rnd.random() * 0.4))
    for i in range(6):
        x, y = rnd.uniform(1.5, 4.5), rnd.uniform(5.5, 8.5)
        cx.ell(x, y, 3.45, 0.14, 0.22, '#6E3A5E')


def geraniums(cx, s):
    col = [K, '#E77FA6', '#F4F1EA'][s]
    for i, (x, y) in enumerate(((7.2, 1.0), (8.2, 1.0), (9.0, 1.8), (9.0, 2.9))):
        cx.shadow(x, y, 0.5)
        cx.cyl(x, y, 0, 0.36, 0.55, '#C4693A', top='#5a3a22')
        cx.bush(x, y, 0.4, 0.55, '#4F7E2E', flowers=col, seed=i + 2)


def loom(cx, s):
    x, y = 2.0, 2.0
    cx.shadow(x + 2.2, y + 1.0, 2.6)
    for (dx, dy) in ((0, 0), (4.2, 0), (0, 1.6), (4.2, 1.6)):
        cx.box(x + dx, y + dy, 0, 0.25, 0.25, 4.0, '#7C4E2A')
    cx.box(x, y, 3.8, 4.45, 0.25, 0.25, '#8A5A32')
    cx.box(x, y + 1.6, 1.0, 4.45, 0.25, 0.22, '#8A5A32')
    # dokunan kilim (dikey)
    pts_ = [P(x + 0.4, y + 0.12, 3.75), P(x + 4.0, y + 0.12, 3.75), P(x + 4.0, y + 0.12, 1.6), P(x + 0.4, y + 0.12, 1.6)]
    cx.poly(pts_, cx.pattern('kilim', 'R', (x + 0.4, y + 0.12, 1.6), 0.72))
    for k in range(18):
        t = x + 0.4 + k * 0.2
        a, b = P(t, y + 0.12, 1.6), P(t, y + 0.12, 0.6)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#f3e6cc" stroke-width="2"/>')


def yarn(cx, s):
    # pencerenin (y 2.6–5.4) sağında, duvar tabaklarının altında askı
    cx.wallL_rect(5.9, 3.85, 3.6, 0.1, cx.c('#6B4426'), x=0.05)
    for i, col in enumerate([K, SAF, L, Z]):
        y = 6.05 + i * 0.85
        cx.wallL_rect(y, 2.6, 0.5, 1.25, cx.c(col), x=0.08)
        cx.wallL_rect(y + 0.05, 2.7, 0.4, 1.1, cx.pattern('stripes', 'L', (0.09, y, 2.6), 0.25, [col, shade(col, 1.25), shade(col, 0.75), '#fff']), x=0.09)


def wall_kilim(cx, s, x0=2.0, w=6.0):
    cols = [[K, SAF, L, CR], ['#7A1F2B', '#E8C37A', '#2F5E3A', CR], [L, K, SAF, CR]][s]
    cx.wallR_rect(x0, 1.6, w, 3.6, cx.pattern('kilim', 'R', (x0, 0.02, 1.6), 1.2, cols), y=0.02)
    cx.wallR_rect(x0, 5.1, w, 0.15, cx.c('#6B4426'), y=0.03)
    for k in range(int(w / 0.25)):
        t = x0 + k * 0.25
        a, b = P(t, 0.02, 1.6), P(t, 0.02, 1.35)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="{cx.c(CR)}" stroke-width="3"/>')


def oil_lamp(cx, x, y, z):
    """Gaz lambası: pirinç gövde, cam şişe, alev; z = oturduğu yüzey."""
    cx.ell(x, y, z + 0.9, 1.6, 1.2, '#FFD98A', 'opacity=".35" filter="url(#blur20)"')
    cx.cyl(x, y, z, 0.28, 0.12, '#9C6B2E', top='#C9A23A')
    cx.cyl(x, y, z + 0.12, 0.2, 0.35, '#B8873A', top='#E6C06A')
    cx.cyl(x, y, z + 0.47, 0.17, 0.55, '#F6EBD0', top='#FFF6DC')
    cx.ell(x, y, z + 0.72, 0.09, 0.16, '#FFB347')
    cx.ell(x, y, z + 0.74, 0.05, 0.09, '#FFF3C8')


def lamp(cx, s, x=7.4, y=4.6):
    """Tezgâh odası: tezgâhın yanında küçük ahşap sehpa, üstünde yanan gaz lambası."""
    cx.shadow(x, y, 0.8)
    for dx, dy in ((-0.45, -0.45), (0.35, -0.45), (-0.45, 0.35), (0.35, 0.35)):
        cx.box(x + dx, y + dy, 0, 0.1, 0.1, 1.1, '#6B4426', edge=False)
    cx.box(x - 0.55, y - 0.55, 1.1, 1.1, 1.1, 0.12, '#8A5530')
    oil_lamp(cx, x, y, 1.22)


def gate(cx, s):
    col = ['#2F6FA8', '#3E7A44', '#9A6538'][s]
    cx.box(6.2, 0.05, 0, 0.35, 0.35, 3.0, '#B7A68C')
    cx.box(9.0, 0.05, 0, 0.35, 0.35, 3.0, '#B7A68C')
    cx.wallR_rect(6.55, 0.2, 2.45, 2.5, cx.c(col), y=0.2)
    for k in range(6):
        cx.wallR_rect(6.65 + k * 0.4, 0.3, 0.06, 2.3, cx.c(shade(col, 0.75)), y=0.21)
    cx.wallR_rect(6.55, 2.5, 2.45, 0.15, cx.c(shade(col, 0.7)), y=0.21)


def walnut(cx, s):
    for k in range(10):
        a = k / 10 * math.pi * 2
        cx.box(5 + math.cos(a) * 1.4 - 0.2, 4 + math.sin(a) * 1.4 - 0.2, 0, 0.4, 0.4, 0.3, '#C9BBA3', edge=False)
    cx.floor_rect(4.2, 3.2, 1.6, 1.6, cx.c('#6B4A2A'))
    cx.tree(5, 4, 4.8, '#4F7E2E', seed=11)


def well(cx, s):
    x, y = 2.5, 6.8
    cx.shadow(x, y, 1.3)
    cx.cyl(x, y, 0, 1.0, 1.2, '#BFB09A', top='#3a5f78', rim='#d6c8b0')
    for dx in (-0.85, 0.85):
        cx.box(x + dx - 0.1, y - dx - 0.1, 1.2, 0.2, 0.2, 1.6, '#7C4E2A')
    cx.box(x - 1.1, y - 0.3, 2.8, 2.2, 0.6, 0.12, '#8A5A32')
    cx.poly([P(x - 1.2, y - 0.5, 2.9), P(x + 1.2, y - 0.5, 2.9), P(x + 1.2, y, 3.6), P(x - 1.2, y, 3.6)], cx.c('#9C3A2A'))
    cx.poly([P(x - 1.2, y + 0.5, 2.9), P(x + 1.2, y + 0.5, 2.9), P(x + 1.2, y, 3.6), P(x - 1.2, y, 3.6)], cx.c('#B8473A'))


def garden_sedir(cx, s, x=6.0, y=6.5):
    cx.shadow(x + 1.5, y + 0.6, 2.0)
    cx.box(x, y, 0, 3.2, 1.2, 0.7, '#8A5A32')
    cx.box(x, y, 0.7, 3.2, 1.2, 0.25, K, pat_top=cx.pattern('kilim', 'floor', (x, y, 0.95), 0.6))
    for i in range(3):
        cx.box(x + 0.2 + i * 1.0, y + 0.05, 0.95, 0.8, 0.35, 0.7, [L, SAF, Z][i])


# ---- Bağ evi ----
def path_clear(cx, s):
    cx.floor_rect(3.6, 0, 2.6, N, cx.c('#D9C29A'))
    cx.floor_rect(3.6, 0, 2.6, N, cx.pattern('earth', 'floor', (3.6, 0, 0), 0.6, ['#D9C29A', '#B9A27A', '#E8D6B2', '#fff']))
    for k in range(10):
        cx.box(3.45, k + 0.1, 0, 0.18, 0.8, 0.15, '#BFB09A', edge=False)
        cx.box(6.2, k + 0.1, 0, 0.18, 0.8, 0.15, '#BFB09A', edge=False)


def stone_wall(cx, s):
    cx.box(0.2, 0.2, 0, 0.7, 9.6, 1.4, '#C9BBA3', pat_front=None,
           top='#D8CBB6', right=cx.pattern('stone', 'L', (0.9, 0.2, 0), 0.5, ['#D8CCB8', '#8f806b', '#C4B49C', '#fff']))


def vineyard_gate(cx, s):
    # patika x 3.6–6.2 boyunca uzanır: kapı onu y=3.0 hattında enine keser
    col = ['#8A5A32', '#3a3a3a', '#B8955E'][s]
    y = 3.0
    for x in (3.3, 6.25):
        cx.box(x, y - 0.15, 0, 0.3, 0.3, 2.8, '#7C4E2A')
    if s == 2:
        cx.wallR_rect(3.6, 0.3, 2.65, 2.0, cx.pattern('stripes', 'R', (3.6, y, 0.3), 0.25, ['#B8955E', '#8a6a3a', '#d4b27a', '#fff']), y=y)
    else:
        cx.wallR_rect(3.6, 0.3, 2.65, 2.0, cx.c(col), y=y)
        for k in range(6):
            cx.wallR_rect(3.7 + k * 0.42, 0.4, 0.06, 1.8, cx.c(shade(col, 0.7 if s == 0 else 1.6)), y=y + 0.01)
    cx.box(3.2, y - 0.25, 2.8, 3.45, 0.5, 0.2, '#6B4426')


def poplars(cx, s):
    for i, (x, y) in enumerate(((1.5, 8.5), (8.5, 1.2), (8.6, 4.0), (1.4, 5.0))):
        cx.shadow(x, y, 0.9)
        cx.cyl(x, y, 0, 0.12, 1.2, '#6B4426')
        for k in range(6):
            cx.ell(x, y, 1.6 + k * 0.75, 0.55 - k * 0.06, 0.7, shade('#4F7E2E', 0.85 + 0.06 * k))


def vine_rows(cx, s):
    for row in range(3):
        y = 2.5 + row * 2.6
        for k in range(5):
            x = 1.6 + k * 1.6
            cx.cyl(x, y, 0, 0.08, 1.2, '#6B4426')
            cx.bush(x, y, 0.9, 0.55, '#5E8A36', flowers='#6E3A5E', seed=row * 7 + k)


def stakes(cx, s):
    for row in range(3):
        y = 2.5 + row * 2.6
        a, b = P(1.2, y, 1.6), P(8.6, y, 1.6)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#d8c8a6" stroke-width="2.5"/>')
        for k in range(6):
            cx.box(1.2 + k * 1.48, y - 0.05, 0, 0.1, 0.1, 1.8, '#9A6538', edge=False)


def grape_baskets(cx, s):
    for i, (x, y) in enumerate(((7.5, 8.6), (8.6, 7.4), (6.4, 8.8))):
        cx.shadow(x, y, 0.7)
        cx.cyl(x, y, 0, 0.55, 0.6, '#B8955E', top='#6E3A5E')
        for k in range(5):
            cx.ell(x + (k - 2) * 0.12, y - (k - 2) * 0.12, 0.75, 0.16, 0.14, '#7A3E6A')


def scarecrow(cx, s):
    x, y = 2.6, 9.2   # asma sıraları ve üzüm sepetlerinden uzak, sol ön
    cx.shadow(x, y, 0.8)
    cx.box(x - 0.05, y - 0.05, 0, 0.1, 0.1, 2.8, '#7C4E2A')
    cx.box(x - 1.0, y - 0.05, 2.0, 2.0, 0.1, 0.1, '#7C4E2A')
    cx.box(x - 0.45, y - 0.25, 1.2, 0.9, 0.5, 1.1, K, pat_front=cx.pattern('stripes', 'L', (x - 0.45, y + 0.25, 1.2), 0.3, [K, SAF, L, CR]))
    cx.ell(x, y, 2.75, 0.32, 0.32, '#E8C79A')
    if s == 0:
        cx.ell(x, y, 3.05, 0.6, 0.12, '#C9A23A'); cx.ell(x, y, 3.15, 0.3, 0.2, '#C9A23A')
    elif s == 1:
        cx.cyl(x, y, 2.95, 0.25, 0.35, K, top=K)
    else:
        cx.ell(x, y, 2.95, 0.4, 0.25, '#2F6FA8')


def trough(cx, s):
    x, y = 2.0, 2.0
    cx.shadow(x + 1.5, y + 0.8, 2.0)
    cx.box(x, y, 0, 3.2, 1.6, 0.9, '#8A5A32')
    cx.floor_rect(x + 0.15, y + 0.15, 2.9, 1.3, '#6E3A5E', z=0.88)


def cauldrons(cx, s):
    for i, (x, y) in enumerate(((7.0, 2.2), (7.0, 4.4))):
        cx.box(x - 0.7, y - 0.7, 0, 1.4, 1.4, 0.6, '#9C8D78')
        cx.wallL_rect(y - 0.35, 0.05, 0.7, 0.42, cx.c('#2a1a10'), x=x + 0.71)   # ocak ağzı (ön yüz)
        cx.cyl(x, y, 0.6, 0.85, 0.9, '#C46E3A', top='#4a2a1a', rim='#E6A066')


def pekmez_fire(cx, s):
    # alev kazanın altındaki ocak ağzında yanar (kazanın içinde değil)
    for y in (2.2, 4.4):
        fire(cx, 7.75, y, 0.06, 0.45)
    cx.ell(7.9, 3.3, 0.2, 1.4, 1.6, '#FFB347', 'opacity=".25" filter="url(#blur20)"')


def jars(cx, s):
    for i in range(5):
        x, y = 2.0 + i * 1.05, 8.4
        cx.shadow(x, y, 0.55)
        cx.cyl(x, y, 0, 0.45, 1.2, '#B8693A', top='#8a4a24')
        cx.cyl(x, y, 1.2, 0.25, 0.2, '#B8693A')


def seki_platform(cx, s):
    cx.box(1.0, 1.0, 0, 6.5, 4.0, 0.9, '#E8D2AE', pat_front=cx.pattern('plaster', 'L', (1, 5, 0), 1.0, ['#E8D2AE', '#fff', '#cdb58a', '#fff']))


def minders(cx, s):
    pat = [('kilim', [K, SAF, L, CR]), ('stripes', [L, K, SAF, CR]), ('kilim', [Z, CR, K, SAF])][s]
    for i in range(3):
        x = 1.3 + i * 2.1
        cx.box(x, 1.3, 0.9, 1.8, 1.4, 0.3, pat[1][0], pat_top=cx.pattern(pat[0], 'floor', (x, 1.3, 1.2), 0.7, pat[1]))
        cx.box(x + 0.1, 1.15, 1.2, 1.6, 0.4, 0.9, pat[1][2])


def shade_canopy(cx, s):
    # arka kenardan öne eğimli tente: direkler sekinin arka köşelerinde, kumaş arka yarıyı örter
    for (x, y) in ((1.0, 1.0), (7.3, 1.0)):
        cx.box(x, y, 0.9, 0.18, 0.18, 3.4, '#7C4E2A')
    for (x, y) in ((1.0, 3.0), (7.3, 3.0)):
        cx.box(x, y, 0.9, 0.18, 0.18, 2.6, '#7C4E2A')
    quad = [P(0.8, 0.8, 4.3), P(7.7, 0.8, 4.3), P(7.7, 3.2, 3.5), P(0.8, 3.2, 3.5)]
    cx.poly(quad, cx.c(CR))
    cx.poly(quad, cx.pattern('stripes', 'floor', (0.8, 0.8, 4.3), 0.8, [CR, K, SAF, L]), 'opacity=".9"')
    for k in range(12):   # saçak püskülleri
        t = 0.9 + k * 0.57
        a, b = P(t, 3.2, 3.5), P(t, 3.2, 3.25)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="{cx.c(K)}" stroke-width="4"/>')


def samovar(cx, s):
    x, y = 6.6, 4.3   # sekinin ön köşesinde, minderlerin yanında (seki üstü z=0.9)
    cx.box(x - 0.55, y - 0.55, 0.9, 1.1, 1.1, 0.1, '#C46E3A')   # bakır tepsi
    cx.cyl(x, y, 1.0, 0.45, 1.1, '#C9A23A', top='#E6C06A')
    cx.cyl(x, y, 2.1, 0.2, 0.35, '#B8873A')
    cx.cyl(x, y, 2.45, 0.28, 0.35, '#E8DCC6', top='#B23A2E')
    cx.ell(x, y, 3.1, 0.5, 0.6, '#ffffff', 'opacity=".35" filter="url(#blur8)"')


def barn_door(cx, s, x0=3.0):
    cx.wallR_rect(x0, 0, 3.0, 3.6, cx.c('#4a2e1a'), y=0.02)
    for i in range(2):
        cx.wallR_rect(x0 + 0.1 + i * 1.45, 0.1, 1.35, 3.3, cx.c('#9A6538'), y=0.04)
        a, b = P(x0 + 0.1 + i * 1.45, 0.05, 0.2), P(x0 + 1.45 + i * 1.45, 0.05, 3.3)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="{cx.c("#6B4426")}" stroke-width="9"/>')


def sacks(cx, s):
    for i, (x, y, z) in enumerate(((1.6, 7.0, 0), (2.6, 7.4, 0), (1.9, 7.6, 0.9), (3.6, 7.0, 0))):
        cx.shadow(x, y, 0.6)
        cx.cyl(x, y, z, 0.5, 0.95, '#D8C39A', top='#C4AD84')
        cx.ell(x, y, z + 0.95, 0.2, 0.15, '#8a7350')


def barn_roof(cx, s):
    # onarılmış dam: iki duvarın üstünde ahşap başlık + duvardan çıkan kısa kiriş uçları + köşede direk
    cx.wallR_rect(0, WALL - 0.55, N, 0.55, cx.c('#7C4E2A'), y=0.05)
    cx.wallL_rect(0, WALL - 0.55, N, 0.55, cx.c('#8A5A32'), x=0.05)
    for k in range(5):
        t = 1.0 + k * 2.0
        cx.box(t - 0.15, 0.05, WALL - 0.75, 0.3, 1.1, 0.3, '#6B4426')
        cx.box(0.05, t - 0.15, WALL - 0.75, 1.1, 0.3, 0.3, '#6B4426')
    cx.box(0.1, 0.1, 0, 0.35, 0.35, WALL - 0.55, '#6B4426')


def nazarlik(cx, s):
    col = ['#2F6FA8', K, '#2F9BC0'][s]
    for i, (y, z) in enumerate(((6.5, 3.0), (7.5, 2.7), (8.5, 3.0))):
        cx.ell(0.06, y, z, 0.38, 0.38, col)
        cx.ell(0.06, y, z, 0.26, 0.26, '#ffffff')
        cx.ell(0.06, y, z, 0.15, 0.15, '#5EB6E0' if s != 1 else SAF)
        cx.ell(0.06, y, z, 0.07, 0.07, '#111')


# ---- Yayla ----
def tent(cx, s):
    x, y, w, d = 1.5, 1.5, 5.5, 4.5
    cx.shadow(x + w / 2, y + d / 2, 3.5, 1.8)
    for (px, py) in ((x, y), (x + w, y), (x, y + d), (x + w, y + d)):
        cx.box(px - 0.08, py - 0.08, 0, 0.16, 0.16, 2.4, '#5a3a22')
    cx.poly([P(x, y + d, 2.4), P(x + w, y + d, 2.4), P(x + w, y + d / 2, 3.6), P(x, y + d / 2, 3.6)], cx.c('#3a302a'))
    cx.poly([P(x + w, y, 2.4), P(x + w, y + d, 2.4), P(x + w, y + d / 2, 3.6)], cx.c('#2a221e'))
    cx.poly([P(x, y + d, 2.4), P(x + w, y + d, 2.4), P(x + w, y + d, 0.6), P(x, y + d, 0.6)], cx.pattern('stripes', 'L', (x, y + d, 0.6), 0.9, ['#3a302a', '#5a4a3a', '#2a221e', '#fff']), 'opacity=".9"')


def felts(cx, s):
    col = [K, L, '#D8C39A'][s]
    for i in range(3):
        x = 2.0 + i * 1.6
        cx.floor_rect(x, 6.6, 1.4, 2.4, cx.c(col), z=0.03)
        cx.floor_rect(x + 0.2, 6.8, 1.0, 2.0, cx.pattern('kilim', 'floor', (x + 0.2, 6.8, 0.04), 0.5, [col, SAF, CR, L]), z=0.04)


def tent_kilim(cx, s):
    x, y = 2.3, 6.08   # çadır ön yüzünün (y=6.0) hemen önünde
    cx.poly([P(x, y, 2.3), P(x + 3.8, y, 2.3), P(x + 3.8, y, 0.7), P(x, y, 0.7)], cx.pattern('kilim', 'R', (x, y, 0.7), 0.8))


def cradle(cx, s):
    # çadırın dışında üç ayaklı sırık, beşik ortasından sarkar
    x, y = 8.3, 7.6
    apex = P(x, y, 3.4)
    for dx, dy in ((-0.9, -0.6), (0.8, -0.6), (0.0, 0.9)):
        b = P(x + dx, y + dy, 0)
        cx.add(f'<line x1="{apex[0]:.1f}" y1="{apex[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#6B4426" stroke-width="6"/>')
    for dx in (-0.35, 0.35):
        b = P(x + dx, y, 2.0)
        cx.add(f'<line x1="{apex[0]:.1f}" y1="{apex[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#5a3a22" stroke-width="3"/>')
    cx.box(x - 0.6, y - 0.35, 1.5, 1.2, 0.7, 0.5, '#B8955E', pat_front=cx.pattern('kilim', 'L', (x - 0.6, y + 0.35, 1.5), 0.5))


def ahir_door(cx, s):
    barn_door(cx, s, x0=3.2)


def feeders(cx, s):
    for i in range(3):
        y = 2.0 + i * 2.4
        cx.box(0.4, y, 0, 0.9, 2.0, 0.8, '#8A5A32')
        for k in range(8):
            cx.ell(0.85, y + 0.2 + k * 0.22, 0.85, 0.08, 0.2, '#E0C46A')


def hay(cx, s):
    x, y = 7.0, 0.5   # sağ arka köşe, kapının yanında
    cx.shadow(x + 1, y, 1.8)
    for k in range(3):
        cx.box(x + k * 0.1, y - k * 0.1, k * 0.8, 2.4 - k * 0.3, 1.6 - k * 0.2, 0.8, '#D9B85A')
    rnd = random.Random(4)
    for k in range(30):
        a, b = P(x + rnd.uniform(0, 2.4), y + 1.6, rnd.uniform(0, 2.3)), None
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{a[0] + rnd.uniform(-8, 8):.1f}" y2="{a[1] + 10:.1f}" stroke="#b8963c" stroke-width="2"/>')


def sheep(cx, s):
    bell = ['#C9A23A', '#C46E3A', '#777777'][s]
    for i, (x, y) in enumerate(((4.4, 5.0), (6.2, 6.4), (4.0, 7.4))):
        cx.shadow(x, y, 0.9)
        for k in range(4):
            cx.box(x - 0.4 + (k % 2) * 0.6, y - 0.2 + (k // 2) * 0.4, 0, 0.1, 0.1, 0.5, '#333', edge=False)
        cx.ell(x, y, 0.95, 0.75, 0.48, '#F3EEE4')
        for k in range(5):
            cx.ell(x + (k - 2) * 0.22, y - (k - 2) * 0.22, 1.2, 0.3, 0.25, '#FAF6EE')
        cx.ell(x + 0.6, y - 0.6, 1.05, 0.25, 0.22, '#3a3330')
        cx.ell(x + 0.5, y - 0.5, 0.7, 0.1, 0.12, bell)


def hearth_stones(cx, s):
    x, y = 5.0, 5.0
    for k in range(12):
        a = k / 12 * math.pi * 2
        cx.box(x + math.cos(a) * 1.2 - 0.2, y + math.sin(a) * 1.2 - 0.2, 0, 0.45, 0.45, 0.45, '#9C8D78', edge=False)
    fire(cx, x, y, 0.1, 1.1)


def sac(cx, s):
    x, y = 5.0, 5.0
    cx.ell(x, y, 0.7, 1.2, 0.55, '#2a2a2a')
    cx.ell(x, y, 0.78, 0.9, 0.38, '#4a4a4a')
    cx.ell(x, y, 0.82, 0.5, 0.2, '#E8C79A')


def churn(cx, s):
    x, y = 7.8, 3.0
    for dx in (-0.7, 0.7):
        cx.box(x + dx - 0.06, y - 0.06, 0, 0.12, 0.12, 2.4, '#7C4E2A')
    cx.box(x - 0.7, y - 0.06, 2.3, 1.4, 0.12, 0.12, '#7C4E2A')
    cx.cyl(x, y, 1.1, 0.4, 1.1, '#B8955E', top='#8a6a3a')


def kazan(cx, s):
    x, y = 2.8, 7.2
    cx.box(x - 0.8, y - 0.8, 0, 1.6, 1.6, 0.5, '#9C8D78')
    fire(cx, x, y, 0.3, 0.6)
    cx.cyl(x, y, 0.6, 0.7, 0.8, '#C46E3A', top='#E8E2D6', rim='#E6A066')
    for k in range(3):
        cx.ell(x + 0.1 * k, y, 1.8 + k * 0.5, 0.4, 0.45, '#ffffff', 'opacity=".35" filter="url(#blur8)"')


def fences(cx, s):
    for t in [k * 0.95 + 0.4 for k in range(10)]:
        cx.box(t - 0.06, 9.6, 0, 0.12, 0.12, 1.2, '#8A5A32', edge=False)
        cx.box(9.6, t - 0.06, 0, 0.12, 0.12, 1.2, '#8A5A32', edge=False)
    cx.wallR_rect(0, 0.8, N, 0.1, cx.c('#9C6A3E'), y=9.62)
    cx.wallL_rect(0, 0.8, N, 0.1, cx.c('#9C6A3E'), x=9.62)


def wildflowers(cx, s):
    col = [K, '#F7F3E8', '#9C7BC9'][s]
    rnd = random.Random(7 + s)
    for k in range(40):
        x, y = rnd.uniform(1, 9), rnd.uniform(5.5, 9)
        a = P(x, y, 0)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{a[0]:.1f}" y2="{a[1] - 14:.1f}" stroke="#4F7E2E" stroke-width="2"/>')
        cx.ell(x, y, 0.28, 0.12, 0.1, col)
        if s == 1:
            cx.ell(x, y, 0.28, 0.04, 0.04, SAF)


def swing(cx, s):
    x, y = 3.0, 3.0
    cx.tree(x, y, 5.2, '#5E8A36', seed=21)
    for dy in (1.0, 1.8):
        a, b = P(x + 0.4, y + dy, 3.7), P(x + 0.4, y + dy, 1.0)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#d8c8a6" stroke-width="3"/>')
    cx.box(x + 0.1, y + 0.9, 0.95, 0.6, 1.0, 0.12, '#8A5A32')


def flag(cx, s):
    x, y = 8.0, 2.0
    cx.cyl(x, y, 0, 0.08, 5.0, '#d8d0c0')
    a = P(x, y, 5.0)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} q40 -10 80 6 q-4 26 0 46 q-40 -14 -80 -6Z" fill="{cx.c("#E30A17")}"/>')
    cx.add(f'<circle cx="{a[0] + 32:.1f}" cy="{a[1] + 20:.1f}" r="11" fill="#fff"/><circle cx="{a[0] + 36:.1f}" cy="{a[1] + 20:.1f}" r="9" fill="{cx.c("#E30A17")}"/>')


def spring(cx, s):
    cx.box(0.2, 1.5, 0, 1.5, 2.5, 1.8, '#9C8D78', pat_front=cx.pattern('stone', 'L', (0.2, 4.0, 0), 0.6, ['#B8A88E', '#7f705b', '#a8987e', '#fff']))
    pts_ = [P(1.7, 2.4, 0.05), P(9.8, 5.4, 0.05), P(9.8, 6.8, 0.05), P(1.7, 3.4, 0.05)]
    cx.poly(pts_, '#79BEDC')
    cx.poly(pts_, '#ffffff', 'opacity=".25"')
    a, b = P(1.7, 2.9, 1.2), P(2.3, 2.9, 0.05)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{a[0] + 10:.1f} {(a[1] + b[1]) / 2:.1f} {b[0]:.1f} {b[1]:.1f}" stroke="#CFEFFA" stroke-width="8" fill="none"/>')


def yalak(cx, s):
    x, y = 3.5, 6.5
    cx.shadow(x + 1.4, y + 0.6, 1.8)
    cx.box(x, y, 0, 2.8, 1.1, 0.8, '#BFB09A')
    cx.floor_rect(x + 0.15, y + 0.15, 2.5, 0.8, '#79BEDC', z=0.78)


def stone_bridge(cx, s):
    # dere x≈6.5–8.1 aralığında y 4.8–6.4 bandından akar; köprü iki yakadaki ayaklara oturur, su altından geçer
    x, y0, y1 = 6.5, 3.1, 7.8
    cx.box(x, y0, 0, 1.6, 1.2, 0.9, '#B7A68C')            # arka ayak (kuru zemin)
    cx.box(x, y1 - 1.2, 0, 1.6, 1.2, 0.9, '#B7A68C')      # ön ayak
    cx.box(x, y0, 0.9, 1.6, y1 - y0, 0.3, '#C9BBA3', pat_top=cx.pattern('stone', 'floor', (x, y0, 1.2), 0.6, ['#D8CBB6', '#9C8D78', '#C9BBA3', '#fff']))
    cx.box(x, y0, 1.2, 0.16, y1 - y0, 0.4, '#B7A68C')
    cx.box(x + 1.44, y0, 1.2, 0.16, y1 - y0, 0.4, '#B7A68C')


def wish_tree(cx, s):
    col = [K, '#F7F3E8', Z][s]
    x, y = 2.5, 8.0
    cx.tree(x, y, 4.2, '#5E8A36', seed=31)
    rnd = random.Random(s + 3)
    for k in range(12):
        z = rnd.uniform(2.2, 3.6)
        dx = rnd.uniform(-0.9, 0.9)
        a = P(x + dx, y - dx, z)
        cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} l3 18 l-6 6" stroke="{cx.c(col)}" stroke-width="5" fill="none"/>')


# ---- Konak ----
def swept(cx, s):
    cx.floor_rect(0.5, 0.5, 9, 9, cx.pattern('tiles', 'floor', (0.5, 0.5, 0), 1.0, ['#C9B79A', '#EADFCB', '#B23A2E', '#fff']))


def stairs(cx, s):
    # sol duvar boyunca yukarı (sofaya) çıkan ahşap merdiven: her basamak ayrı, üstte korkuluk
    for k in range(7):
        y = 6.4 - k * 0.6
        cx.box(0.3, y, 0, 2.0, 0.6, (k + 1) * 0.5, '#7C4E2A', top='#B8804C')
    cx.box(0.3, 0.3, 3.5, 2.0, 2.3, 0.15, '#B8804C')   # sahanlık
    for k in range(8):
        y = 6.9 - k * 0.6
        z = min(3.5, (k + 1) * 0.5)
        cx.box(2.2, y, z, 0.08, 0.08, 0.9, '#6B4426', edge=False)
    a, b = P(2.24, 6.9, 1.4), P(2.24, 2.7, 4.4)
    cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="{cx.c("#6B4426")}" stroke-width="7"/>')


def columns(cx, s):
    col = ['#F3EEE4', '#C9572E', '#4E7FB5'][s]
    for (x, y) in ((5.2, 4.0), (8.4, 4.0), (5.2, 7.5)):   # merdiven x 0.3–2.3: önüne düşmesin
        cx.shadow(x, y, 0.6)
        cx.box(x - 0.35, y - 0.35, 0, 0.7, 0.7, 0.3, '#B7A68C')
        cx.cyl(x, y, 0.3, 0.26, 4.6, col)
        cx.box(x - 0.4, y - 0.4, 4.9, 0.8, 0.8, 0.25, '#B7A68C')


def bird_cage(cx, s):
    x, y = 7.6, 1.6   # merdiven ve sütunlardan uzak, sağ duvar önünde
    top = P(x, y, 5.2)
    b = P(x, y, 4.0)
    cx.add(f'<line x1="{top[0]:.1f}" y1="{top[1] - 150:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#3a2a1a" stroke-width="3"/>')
    cx.ell(x, y, 3.3, 0.6, 0.8, '#C9A23A', 'fill-opacity=".15" stroke="#C9A23A" stroke-width="4"')
    for k in range(5):
        a = P(x + (k - 2) * 0.22, y - (k - 2) * 0.22, 3.9)
        c = P(x + (k - 2) * 0.22, y - (k - 2) * 0.22, 2.6)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{c[0]:.1f}" y2="{c[1]:.1f}" stroke="#C9A23A" stroke-width="2"/>')
    cx.ell(x, y, 3.1, 0.18, 0.14, '#F2C230')


def ceiling_rosette(cx, s):
    # oyma ahşap tavan kornişi iki duvarın tepesinde; ortadaki göbekten pirinç kandil sarkar
    cx.wallR_rect(0, WALL - 0.9, N, 0.5, cx.c('#8A5530'), y=0.03)
    cx.wallL_rect(0, WALL - 0.9, N, 0.5, cx.c('#9A6538'), x=0.03)
    for k in range(20):
        t = 0.25 + k * 0.5
        cx.wallR_rect(t, WALL - 0.85, 0.3, 0.4, cx.c('#C9A23A' if k % 2 else '#6E4220'), y=0.04)
        cx.wallL_rect(t, WALL - 0.85, 0.3, 0.4, cx.c('#C9A23A' if k % 2 else '#6E4220'), x=0.04)
    x, y = 5.0, 5.0
    top, b = P(x, y, WALL + 2.2), P(x, y, 4.3)
    cx.add(f'<line x1="{top[0]:.1f}" y1="{top[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#6B4426" stroke-width="3"/>')
    cx.ell(x, y, 4.2, 0.9, 0.35, '#C9A23A')
    cx.ell(x, y, 4.05, 0.65, 0.25, '#E6C06A')
    cx.ell(x, y, 3.9, 0.25, 0.25, '#FFE9A8', 'opacity=".9"')


def yukluk(cx, s):
    # sağ duvar boyunca gömme dolap (pencere sol duvarda, önü boş kalır)
    x0, w = 0.8, 4.2
    cx.box(x0, 0.05, 0, w, 1.0, 4.6, '#8A5530')
    for k in range(3):
        cx.wallR_rect(x0 + 0.1 + k * 1.37, 0.3, 1.25, 4.0, cx.c('#A86F40'), y=1.06)
        cx.wallR_rect(x0 + 0.25 + k * 1.37, 0.6, 0.95, 1.6, cx.c('#8A5530'), y=1.07)
        cx.wallR_rect(x0 + 0.25 + k * 1.37, 2.5, 0.95, 1.6, cx.c('#8A5530'), y=1.07)


def big_carpet(cx, s):
    cols = [[K, '#1F3A5F', SAF, CR], ['#7A1F2B', SAF, '#2F5E3A', CR], [M, SAF, K, CR]][s]
    cx.floor_rect(2.2, 2.4, 6.0, 5.4, cx.c(cols[0]))
    cx.floor_rect(2.5, 2.7, 5.4, 4.8, cx.pattern('kilim', 'floor', (2.5, 2.7, 0.01), 1.2, cols), z=0.01)


def hood(cx, s):
    cx.box(6.5, 0.05, 0, 2.2, 1.0, 2.8, '#CFC2AE')
    cx.wallR_rect(7.1, 0.3, 1.0, 1.3, '#2a1a10', y=1.06)
    fire(cx, 7.6, 0.8, 0.3, 0.7)
    cx.poly([P(6.3, 0.05, 2.8), P(8.9, 0.05, 2.8), P(8.9, 1.3, 2.8), P(6.3, 1.3, 2.8)], cx.c('#C46E3A'))
    cx.poly([P(6.3, 1.3, 2.8), P(8.9, 1.3, 2.8), P(8.2, 0.6, 4.6), P(7.0, 0.6, 4.6)], cx.c('#D98A50'))
    cx.poly([P(8.9, 0.05, 2.8), P(8.9, 1.3, 2.8), P(8.2, 0.6, 4.6), P(8.2, 0.05, 4.6)], cx.c('#A85A2A'))


def sedirs(cx, s):
    cx.box(0.1, 1.5, 0, 1.4, 7.5, 0.7, '#8A5530')
    cx.box(0.1, 1.5, 0.7, 1.4, 7.5, 0.3, '#7A1F2B', pat_top=cx.pattern('kilim', 'floor', (0.1, 1.5, 1.0), 0.7, ['#7A1F2B', SAF, L, CR]))
    cx.box(1.5, 0.1, 0, 7.5, 1.4, 0.7, '#8A5530')
    cx.box(1.5, 0.1, 0.7, 7.5, 1.4, 0.3, '#7A1F2B', pat_top=cx.pattern('kilim', 'floor', (1.5, 0.1, 1.0), 0.7, ['#7A1F2B', SAF, L, CR]))


def lamps(cx, s):
    # duvar halısının iki yanında, sağ duvara çakılı raf üstünde gaz lambaları
    for x in (1.8, 8.4):
        cx.box(x - 0.45, 0.05, 2.6, 0.9, 0.6, 0.1, '#6B4426')
        cx.wallR_rect(x - 0.1, 2.2, 0.2, 0.4, cx.c('#6B4426'), y=0.06)
        oil_lamp(cx, x, 0.35, 2.7)


def coffee_set(cx, s):
    x, y = 5.5, 5.5
    cx.shadow(x, y, 1.3)
    cx.cyl(x, y, 0, 0.12, 0.7, '#6B4426')
    cx.cyl(x, y, 0.7, 1.1, 0.12, '#C9A23A', top='#E6C06A')
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        px, py = x + math.cos(a) * 0.6, y + math.sin(a) * 0.6
        if s == 0:
            cx.cyl(px, py, 0.82, 0.14, 0.2, '#F7F3E8', top='#5a3418')
        elif s == 1:
            cx.cyl(px, py, 0.82, 0.16, 0.24, '#C9A23A', top='#F7F3E8')
        else:
            cx.cyl(px, py, 0.82, 0.13, 0.22, '#C46E3A', top='#3a2010')
    if s == 2:
        cx.cyl(x, y, 0.82, 0.22, 0.4, '#C46E3A', top='#3a2010')


def wall_rug(cx, s):
    wall_kilim(cx, 1, x0=2.5, w=5.0)


def knocker(cx, s):
    # kemerli kapının sağ kanadında (x 5.05–6.3), göz hizasında
    cx.ell(5.7, 0.06, 1.8, 0.22, 0.22, SAF, 'fill-opacity="0" stroke="#C9A23A" stroke-width="6"')
    cx.ell(5.7, 0.06, 2.05, 0.08, 0.08, SAF)


def arched_door(cx, s):
    x0 = 3.6
    cx.wallR_rect(x0 - 0.3, 0, 3.4, 3.6, cx.c('#C9BBA3'), y=0.02)
    cx.wallR_rect(x0, 0, 2.8, 3.2, cx.c('#6E4220'), y=0.03)
    for k in range(2):
        cx.wallR_rect(x0 + 0.1 + k * 1.35, 0.1, 1.25, 3.0, cx.c('#8A5530'), y=0.04)
    a, b, c = P(x0, 0.03, 3.2), P(x0 + 1.4, 0.03, 4.2), P(x0 + 2.8, 0.03, 3.2)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{b[0]:.1f} {b[1] - 40:.1f} {c[0]:.1f} {c[1]:.1f}Z" fill="{cx.c("#6E4220")}"/>')


def sign(cx, s):
    txt = ['KİLİM EVİ', 'DOKUMA', "NİNE'NİN"][s]
    cx.wallR_rect(3.3, 4.4, 3.4, 0.9, cx.c('#2F4A6B'), y=0.04)
    cx.wallR_rect(3.4, 4.5, 3.2, 0.7, cx.c('#3A5E86'), y=0.05)
    a = P(5.0, 0.05, 4.72)
    cx.add(f'<text x="{a[0]:.1f}" y="{a[1]:.1f}" font-family="DejaVu Sans" font-weight="bold" font-size="26" fill="#F3D27A" '
           f'text-anchor="middle" transform="skewY(30) translate(0 {-a[0] * 0.577:.1f})">{txt}</text>')


def lanterns(cx, s):
    # kapının (x 3.3–6.7) iki yanında duvara çakılı kollu fenerler
    for x in (2.6, 7.4):
        cx.box(x - 0.05, 0.05, 3.2, 0.1, 0.55, 0.08, '#2a2a2a')
        cx.ell(x, 0.55, 3.0, 1.0, 0.8, '#FFD98A', 'opacity=".45" filter="url(#blur20)"')
        cx.cyl(x, 0.55, 2.55, 0.2, 0.6, '#3a3a3a', top='#2a2a2a')
        cx.ell(x, 0.55, 2.85, 0.13, 0.2, '#FFE9A8')


def pool_clean(cx, s):
    x, y = 3.0, 3.0
    cx.box(x, y, 0, 4.5, 4.5, 0.6, '#D8CBB6')
    cx.floor_rect(x + 0.3, y + 0.3, 3.9, 3.9, '#5FB0D6', z=0.6)
    cx.floor_rect(x + 0.3, y + 0.3, 3.9, 3.9, cx.pattern('tiles', 'floor', (x + 0.3, y + 0.3, 0.6), 0.65, ['#5FB0D6', '#7CC6E4', '#ffffff', '#fff']), z=0.6, extra='opacity=".35"')


def jet(cx, s):
    x, y = 5.25, 5.25
    cx.cyl(x, y, 0.6, 0.25, 0.5, '#C9BBA3')
    a = P(x, y, 1.1)
    for k in range(5):
        dx = (k - 2) * 14
        cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{a[0] + dx:.1f} {a[1] - 120:.1f} {a[0] + dx * 2.2:.1f} {a[1] + 10:.1f}" stroke="#D6F2FC" stroke-width="5" fill="none" opacity=".9"/>')


def roses(cx, s):
    col = [K, '#E77FA6', '#F2C230'][s]
    for i, (x, y) in enumerate(((2.4, 2.4), (5.25, 2.2), (8.1, 2.4), (2.2, 5.25))):   # havuzun arka ve sol kenarı
        cx.bush(x, y, 0, 0.65, '#3E6B2A', flowers=col, seed=40 + i)


def kilim_expo(cx, s):
    for i, (x, y) in enumerate(((0.9, 6.6), (0.9, 8.4))):   # sol ön köşe, havuzdan ayrı
        for dy in (0, 1.6):
            cx.box(x, y + dy - 0.05, 0, 0.1, 0.1, 2.6, '#6B4426', edge=False)
        cx.poly([P(x + 0.05, y, 2.5), P(x + 0.05, y + 1.6, 2.5), P(x + 0.05, y + 1.6, 0.6), P(x + 0.05, y, 0.6)],
                cx.pattern('kilim', 'L', (x + 0.05, y, 0.6), 0.55, [[K, SAF, L, CR], [L, K, SAF, CR]][i]))



# ---- Köy Meydanı ----
def ring_R(cx, xc, y, zc, r, n=28):
    """y sabit düzlemde (x,z) çember noktaları."""
    return [P(xc + r * math.cos(t * 2 * math.pi / n), y, zc + r * math.sin(t * 2 * math.pi / n)) for t in range(n)]


def village_fixed_tree(cx):
    cx.tree(8.4, 6.6, 5.2, '#4F7E2E' if not cx.old else '#8a8e80', seed=21)


def fountain_body(cx, s):
    # mermer duvar çeşmesi: arka kenarda (y 0.3–1.1), kemerli ayna taşı ve kitabe
    x0, w = 3.4, 3.2
    cx.box(x0, 0.3, 0, w, 0.8, 3.4, '#E3D9C6', pat_front=cx.pattern('stone', 'L', (x0, 1.1, 0), 0.7, ['#EDE4D3', '#b8ab94', '#ddd2bd', '#fff']))
    cx.box(x0 - 0.2, 0.2, 3.4, w + 0.4, 1.0, 0.25, '#C9BBA3')
    arch = [P(x0 + 0.5, 1.11, 0.6), P(x0 + 0.5, 1.11, 2.2)] + [P(x0 + w / 2 + 1.1 * math.cos(a), 1.11, 2.2 + 0.9 * math.sin(a)) for a in [math.pi - k * math.pi / 12 for k in range(13)]] + [P(x0 + w - 0.5, 1.11, 0.6)]
    cx.poly(arch, cx.c('#CDBFA6'))
    cx.wallR_rect(x0 + 0.7, 2.55, w - 1.4, 0.45, cx.c('#2F6F5E'), y=1.12)
    for k in range(5):
        cx.wallR_rect(x0 + 0.85 + k * 0.38, 2.68, 0.2, 0.18, cx.c('#D9A23A'), y=1.13)


def fountain_spouts(cx, s):
    # üç lüle ve akan su (yalağa düşer)
    for k, x in enumerate((4.2, 5.0, 5.8)):
        cx.box(x - 0.08, 1.1, 1.55, 0.16, 0.35, 0.12, '#B8873A')
        a, b = P(x, 1.45, 1.6), P(x, 1.75, 0.72)
        cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{a[0] + 5:.1f} {(a[1] + b[1]) / 2:.1f} {b[0]:.1f} {b[1]:.1f}" stroke="#BEE6F5" stroke-width="6" fill="none" opacity=".95"/>')
        cx.ell(x, 1.75, 0.72, 0.18, 0.06, '#ffffff', 'opacity=".7"')


def fountain_trough(cx, s):
    cx.box(3.4, 1.15, 0, 3.2, 1.0, 0.7, '#C9BBA3', pat_front=cx.pattern('stone', 'L', (3.4, 2.15, 0), 0.5, ['#D8CBB6', '#9C8D78', '#C9BBA3', '#fff']))
    cx.floor_rect(3.55, 1.25, 2.9, 0.8, '#6FB6D6', z=0.71)


def plane_bench(cx, s):
    col = ['#BFB09A', '#8A5A32', '#8A5A32'][s]
    x, y = 4.2, 6.8   # çınar (8.4, 6.6) sağında kalır
    cx.shadow(x + 1.2, y + 0.5, 1.6)
    cx.box(x, y, 0, 2.6, 1.0, 0.6, col)
    if s == 2:
        cx.box(x, y, 0.6, 2.6, 1.0, 0.15, K, pat_top=cx.pattern('kilim', 'floor', (x, y, 0.75), 0.5))
    elif s == 0:
        cx.box(x, y, 0.6, 2.6, 1.0, 0.12, '#D8CBB6')


def dome_oven(cx, s):
    x, y = 2.6, 3.0
    cx.shadow(x, y, 2.0)
    cx.box(x - 1.7, y - 1.7, 0, 3.4, 3.4, 0.8, '#C9A27A', pat_front=cx.pattern('brick', 'L', (x - 1.7, y + 1.7, 0), 0.4, ['#C9A27A', '#9a7650', '#d8b48c', '#fff']))
    cx.cyl(x, y, 0.8, 1.55, 0.6, '#D8B48C', top='#E3C29C')
    cx.ell(x, y, 1.7, 1.45, 0.95, '#E3C29C')
    cx.ell(x - 0.2, y + 0.2, 2.05, 0.9, 0.5, '#EBD0AE')
    cx.cyl(x + 0.6, y - 0.6, 2.2, 0.18, 0.8, '#8a6a4a')
    # ağız (ön sağ yüz, x = x+1.7 düzlemi)
    cx.wallL_rect(y - 0.45, 0.85, 0.9, 0.75, cx.c('#2a1a10'), x=x + 1.72)


def logs(cx, s):
    # meşe odunu yığını: kütükler y yönünde uzanır, uçları önde görünür
    x, y = 6.4, 0.6
    cx.shadow(x + 0.9, y + 1.0, 1.4)
    for r in range(3):
        for k in range(4 - r):
            lx, lz = x + k * 0.5 + r * 0.25, r * 0.45
            cx.box(lx, y, lz, 0.46, 1.8, 0.45, '#7C4E2A', edge=False)
            cx.ell(lx + 0.23, y + 1.8, lz + 0.23, 0.2, 0.2, '#C49A6A')
            cx.ell(lx + 0.23, y + 1.8, lz + 0.23, 0.08, 0.08, '#8A5A32')


def bread_table(cx, s):
    x, y = 5.6, 5.0
    cx.shadow(x + 1.2, y + 0.6, 1.8)
    for dx, dy in ((0.1, 0.1), (2.3, 0.1), (0.1, 1.1), (2.3, 1.1)):
        cx.box(x + dx, y + dy, 0, 0.15, 0.15, 1.2, '#6B4426', edge=False)
    cx.box(x, y, 1.2, 2.6, 1.4, 0.18, '#C49A6A')
    for k in range(4):
        cx.ell(x + 0.45 + k * 0.55, y + 0.7, 1.45, 0.24, 0.13, '#F3E3C3')


def oven_fire(cx, s):
    x, y = 2.6, 3.0
    fire(cx, x + 1.78, y, 0.88, 0.5)
    cx.ell(x + 2.2, y, 0.6, 1.2, 1.0, '#FFB347', 'opacity=".28" filter="url(#blur20)"')
    # ekmek tepsisi (stil: somun / pide / bazlama) fırının önünde
    tx, ty = 5.4, 2.8
    cx.box(tx, ty, 0, 1.6, 1.0, 0.65, '#8A5A32')
    cx.box(tx - 0.1, ty - 0.1, 0.65, 1.8, 1.2, 0.08, '#B8873A')
    for k in range(3):
        if s == 0:
            cx.ell(tx + 0.35 + k * 0.5, ty + 0.5, 0.92, 0.24, 0.16, '#C98A4A')
        elif s == 1:
            cx.ell(tx + 0.35 + k * 0.5, ty + 0.5, 0.82, 0.16, 0.08, '#D9A060')
        else:
            cx.ell(tx + 0.35 + k * 0.5, ty + 0.5, 0.78, 0.26, 0.1, '#E8C48A')


def mill_house(cx):
    o = cx.old
    cx.box(0.6, 0.6, 0, 4.0, 3.0, 3.2, '#C9BBA3' if not o else '#a9a092', pat_front=cx.pattern('stone', 'L', (0.6, 3.6, 0), 0.6, ['#D8CBB6', '#9C8D78', '#C9BBA3', '#fff']))
    cx.poly([P(0.4, 0.4, 3.2), P(4.8, 0.4, 3.2), P(4.8, 2.1, 4.6), P(0.4, 2.1, 4.6)], cx.c('#9C3A2A'))
    cx.poly([P(0.4, 3.8, 3.2), P(4.8, 3.8, 3.2), P(4.8, 2.1, 4.6), P(0.4, 2.1, 4.6)], cx.c('#B8473A'))
    cx.poly([P(4.8, 0.4, 3.2), P(4.8, 3.8, 3.2), P(4.8, 2.1, 4.6)], cx.c('#8E3426'))
    cx.wallL_rect(1.4, 0, 1.0, 2.0, cx.c('#6B4426'), x=4.61)   # kapı (sağ ön yüz)


def mill_channel(cx, s):
    # ark: değirmenin önünden (y 3.8–4.8) soldan sağa akar, çark bu suya iner
    cx.floor_rect(0, 3.8, N, 1.0, cx.c('#8f806b'), z=0.0)
    cx.floor_rect(0, 3.95, N, 0.7, '#6FB6D6', z=0.01)
    for k in range(9):
        cx.ell(0.6 + k * 1.1, 4.3, 0.02, 0.25, 0.05, '#ffffff', 'opacity=".55"')


def mill_wheel(cx, s):
    # çark değirmenin ön yüzünde (y = 3.7), alt kısmı arkın içine iner
    xc, y, zc, r = 2.6, 3.75, 1.5, 1.4
    cx.poly(ring_R(cx, xc, y, zc, r), cx.c('#7C4E2A'))
    cx.poly(ring_R(cx, xc, y + 0.02, zc, r - 0.25), cx.c('#9C6A3E'))
    for k in range(8):
        a = k * math.pi / 4
        p1, p2 = P(xc, y + 0.03, zc), P(xc + r * math.cos(a), y + 0.03, zc + r * math.sin(a))
        cx.add(f'<line x1="{p1[0]:.1f}" y1="{p1[1]:.1f}" x2="{p2[0]:.1f}" y2="{p2[1]:.1f}" stroke="{cx.c("#5a3a22")}" stroke-width="6"/>')
    cx.ell(xc, y + 0.04, zc, 0.2, 0.2, '#3a2a1a')


def millstone(cx, s):
    x, y = 6.8, 6.6
    cx.shadow(x, y, 1.3)
    cx.cyl(x, y, 0, 1.0, 0.45, '#9C8D78', top='#B7A68C')
    cx.cyl(x, y, 0.45, 0.95, 0.4, '#A89880', top='#C9BBA3', rim='#8f806b')
    cx.cyl(x, y, 0.85, 0.15, 0.1, '#5a4a3a')


def flour_sacks(cx, s):
    col = ['#EDE4D3', '#E8C860', '#D9CCA8'][s]
    for i, (x, y) in enumerate(((2.2, 6.8), (3.2, 6.9), (2.7, 7.8), (3.7, 7.9))):
        cx.shadow(x, y, 0.55)
        cx.cyl(x, y, 0, 0.45, 0.9, '#D8CBB6', top='#C9BBA3')
        cx.ell(x, y, 0.95, 0.3, 0.14, col)


def coffee_pergola(cx, s):
    for (x, y) in ((2.0, 3.0), (2.0, 7.4), (7.0, 3.0), (7.0, 7.4)):
        cx.box(x, y, 0, 0.22, 0.22, 3.4, '#7C4E2A')
    for k in range(7):
        t = 2.0 + k * 0.85
        cx.box(t, 2.9, 3.4, 0.14, 4.7, 0.14, '#8A5A32', edge=False)
    rnd = random.Random(14)
    for i in range(22):
        x, y = rnd.uniform(2.0, 7.2), rnd.choice([rnd.uniform(2.9, 3.6), rnd.uniform(6.9, 7.6)])
        cx.ell(x, y, 3.6, 0.42, 0.24, shade('#6E9A3A', 0.8 + rnd.random() * 0.4))


def straw_chairs(cx, s):
    for (x, y) in ((3.2, 4.2), (5.6, 4.2), (3.2, 6.2), (5.6, 6.2)):
        cx.shadow(x + 0.3, y + 0.3, 0.5)
        for dx, dy in ((0, 0), (0.55, 0), (0, 0.55), (0.55, 0.55)):
            cx.box(x + dx, y + dy, 0, 0.08, 0.08, 0.7, '#6B4426', edge=False)
        cx.box(x, y, 0.7, 0.65, 0.65, 0.08, '#D9B86A')
        cx.box(x, y, 0.78, 0.08, 0.65, 0.8, '#7C4E2A')


def cezve_stove(cx, s):
    x, y = 8.4, 1.4
    cx.box(x - 0.6, y - 0.6, 0, 1.2, 1.2, 1.0, '#9C8D78')
    cx.wallL_rect(y - 0.3, 0.1, 0.6, 0.4, cx.c('#2a1a10'), x=x + 0.61)
    fire(cx, x + 0.63, y, 0.12, 0.35)
    cx.cyl(x, y, 1.0, 0.25, 0.4, '#C46E3A', top='#4a2a1a')
    cx.box(x + 0.2, y - 0.05, 1.25, 0.55, 0.1, 0.06, '#6B4426', edge=False)
    cx.ell(x, y, 1.9, 0.3, 0.4, '#ffffff', 'opacity=".3" filter="url(#blur8)"')


def tavla_table(cx, s):
    col = ['#8A5A32', '#5a3a22', K][s]
    x, y = 4.2, 5.1
    cx.shadow(x + 0.6, y + 0.4, 0.9)
    cx.box(x + 0.5, y + 0.3, 0, 0.2, 0.2, 0.95, '#6B4426', edge=False)
    cx.box(x, y - 0.1, 0.95, 1.3, 1.0, 0.1, '#A8703F')
    cx.box(x + 0.1, y, 1.05, 1.1, 0.8, 0.12, col, pat_top=cx.pattern('stripes', 'floor', (x + 0.1, y, 1.17), 0.25, [col, '#EDE4D3', shade(col, 1.4), '#fff']))
    for k in range(3):
        cx.ell(x + 0.3 + k * 0.3, y + 0.4, 1.2, 0.07, 0.04, '#F6EFE3' if k % 2 else '#2a1a10')


def market_stalls(cx, s):
    for (x, y) in ((1.0, 1.4), (4.2, 1.4), (7.2, 1.4)):
        cx.shadow(x + 1.2, y + 0.6, 1.5)
        for dx, dy in ((0, 0), (2.2, 0), (0, 1.1), (2.2, 1.1)):
            cx.box(x + dx, y + dy, 0, 0.14, 0.14, 1.1, '#6B4426', edge=False)
        cx.box(x - 0.1, y - 0.1, 1.1, 2.5, 1.4, 0.16, '#A8703F')


def market_awnings(cx, s):
    cols = [[K, CR], ['#B23A2E', '#D9503F'], ['#E8DCC6', '#C9BBA3']][s]
    for i, (x, y) in enumerate(((1.0, 1.4), (4.2, 1.4), (7.2, 1.4))):
        for dx in (0, 2.2):
            cx.box(x + dx, y - 0.2, 1.26, 0.1, 0.1, 1.9, '#6B4426', edge=False)
        quad = [P(x - 0.2, y - 0.3, 3.2), P(x + 2.5, y - 0.3, 3.2), P(x + 2.5, y + 1.6, 2.5), P(x - 0.2, y + 1.6, 2.5)]
        cx.poly(quad, cx.c(cols[0]))
        cx.poly(quad, cx.pattern('stripes', 'floor', (x - 0.2, y - 0.3, 3.2), 0.5, [cols[0], cols[1], cols[0], cols[1]]), 'opacity=".85"')


def fruit_baskets(cx, s):
    fruits = [('#C8372D', '#E6C84A'), ('#E6A23A', '#7A9A3A'), ('#6E3A5E', '#C49A6A')]
    for i, (x, y) in enumerate(((1.6, 1.8), (4.8, 1.8), (7.8, 1.8))):
        for k in range(2):
            bx = x + k * 1.1
            cx.cyl(bx, y + 0.3, 1.26, 0.38, 0.3, '#B8873A', top='#8A5A32')
            for j in range(5):
                cx.ell(bx - 0.18 + (j % 3) * 0.18, y + 0.3, 1.6 + (j // 3) * 0.12, 0.12, 0.11, fruits[i][(j + k) % 2])


def kilim_stand(cx, s):
    x, y = 1.2, 6.0
    for dy in (0, 3.2):
        cx.box(x, y + dy - 0.05, 0, 0.12, 0.12, 2.9, '#6B4426', edge=False)
    cx.box(x - 0.05, y - 0.1, 2.85, 0.2, 3.4, 0.12, '#7C4E2A', edge=False)
    for i in range(2):
        y0 = y + 0.1 + i * 1.55
        cx.poly([P(x + 0.06, y0, 2.8), P(x + 0.06, y0 + 1.45, 2.8), P(x + 0.06, y0 + 1.45, 0.5), P(x + 0.06, y0, 0.5)],
                cx.pattern('kilim', 'L', (x + 0.06, y0, 0.5), 0.5, [[K, SAF, L, CR], [Z, K, SAF, CR]][i]))
    cx.box(x + 1.0, y + 0.6, 0, 1.4, 1.0, 0.5, K, pat_top=cx.pattern('kilim', 'floor', (x + 1.0, y + 0.6, 0.5), 0.4, [L, SAF, K, CR]))


def square_swept(cx, s):
    cx.floor_rect(1.2, 1.2, 7.6, 7.6, cx.pattern('stone', 'floor', (1.2, 1.2, 0), 0.9, ['#D8CBB6', '#9C8D78', '#C9BBA3', '#fff']))


def flags_lanterns(cx, s):
    poles = [(1.0, 1.0), (9.0, 1.0), (1.0, 9.0)]
    for (x, y) in poles:
        cx.box(x - 0.08, y - 0.08, 0, 0.16, 0.16, 4.2, '#7C4E2A', edge=False)
    for (a, b) in ((poles[0], poles[1]), (poles[0], poles[2])):
        pa, pb = P(a[0], a[1], 4.0), P(b[0], b[1], 4.0)
        mid = ((pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2 + 40)
        cx.add(f'<path d="M{pa[0]:.1f} {pa[1]:.1f} Q{mid[0]:.1f} {mid[1]:.1f} {pb[0]:.1f} {pb[1]:.1f}" stroke="#3a2a1a" stroke-width="2" fill="none"/>')
        for k in range(1, 10):
            t = k / 10
            qx = (1 - t) ** 2 * pa[0] + 2 * (1 - t) * t * mid[0] + t * t * pb[0]
            qy = (1 - t) ** 2 * pa[1] + 2 * (1 - t) * t * mid[1] + t * t * pb[1]
            col = cx.c([K, SAF, L, Z][k % 4])
            if k % 3 == 0:
                cx.add(f'<ellipse cx="{qx:.1f}" cy="{qy + 14:.1f}" rx="9" ry="12" fill="#FFD98A"/>'
                       f'<ellipse cx="{qx:.1f}" cy="{qy + 14:.1f}" rx="22" ry="22" fill="#FFD98A" opacity=".35" filter="url(#blur8)"/>')
            else:
                cx.add(f'<polygon points="{qx - 9:.1f},{qy:.1f} {qx + 9:.1f},{qy:.1f} {qx:.1f},{qy + 22:.1f}" fill="{col}"/>')


def drum_zurna(cx, s):
    x, y = 8.2, 2.0   # meydanın sağ arka köşesi, kilimden uzak
    cx.shadow(x, y, 0.9)
    for dx in (-0.4, 0.4):
        cx.box(x + dx, y - 0.05, 0, 0.08, 0.1, 0.9, '#6B4426', edge=False)
    cx.cyl(x, y, 0.9, 0.7, 0.9, '#B23A2E', top='#EDE4D3', rim='#D9A23A')
    for k in range(5):
        a = P(x - 0.6 + k * 0.3, y + 0.35, 0.95)
        b = P(x - 0.45 + k * 0.3, y + 0.35, 1.75)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#D9A23A" stroke-width="2"/>')
    # zurna: davulun yanındaki sehpada
    zx, zy = 8.6, 3.4
    cx.box(zx - 0.4, zy - 0.3, 0, 0.8, 0.6, 0.7, '#8A5A32')
    a, b = P(zx - 0.3, zy, 0.78), P(zx + 0.45, zy, 0.86)
    cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#7C4E2A" stroke-width="9" stroke-linecap="round"/>')
    cx.ell(zx + 0.5, zy, 0.86, 0.12, 0.12, '#B8873A')


def bride_kilim(cx, s):
    cols = [[K, SAF, L, CR], [Z, SAF, K, CR], ['#C9A23A', K, L, CR]][s]
    cx.floor_rect(3.0, 3.0, 3.6, 4.4, cx.c(cols[0]), z=0.01)
    cx.floor_rect(3.15, 3.15, 3.3, 4.1, cx.pattern('kilim', 'floor', (3.15, 3.15, 0.02), 0.75, cols), z=0.02)


# =====================================================================================
# Kapadokya (6. mekân): peri bacaları, mağara ev, Avanos çömlekçisi, güvercinlik, balon tepesi
# Tüf rengi: pembe-bej; peri bacalarının tepesinde koyu bazalt "şapka".
# =====================================================================================
TUF, TUF2, TUF3, BAZALT = '#EBCFA8', '#D9B48A', '#F4E2C4', '#6E5A4A'


def peri(cx, x, y, h, r, col=TUF, cap=True, seed=1):
    """Peri bacası: tabanı geniş, yukarı incelen tüf konisi + bazalt şapka."""
    col = cx.c(col)
    bx, by = P(x, y, 0)
    tx, ty = P(x, y, h)
    rx, ry = r * S, r * S * 0.5
    gid = cx.uid('pg')
    cx.defs.append(f'<linearGradient id="{gid}" x1="0" x2="1"><stop offset="0" stop-color="{shade(col, 1.08)}"/>'
                   f'<stop offset=".5" stop-color="{col}"/><stop offset="1" stop-color="{shade(col, 0.7)}"/></linearGradient>')
    neck = r * 0.32 * S
    # gövde: taban elipsinden boyna kavisli koni
    cx.add(f'<path d="M{bx - rx:.1f} {by:.1f} C{bx - rx * 0.85:.1f} {by - (by - ty) * 0.45:.1f} {tx - neck * 1.1:.1f} {ty + (by - ty) * 0.2:.1f} {tx - neck:.1f} {ty:.1f} '
           f'L{tx + neck:.1f} {ty:.1f} C{tx + neck * 1.1:.1f} {ty + (by - ty) * 0.2:.1f} {bx + rx * 0.85:.1f} {by - (by - ty) * 0.45:.1f} {bx + rx:.1f} {by:.1f} '
           f'A{rx:.1f} {ry:.1f} 0 0 1 {bx - rx:.1f} {by:.1f}Z" fill="url(#{gid})"/>')
    # erozyon çizgileri
    rnd = random.Random(seed)
    for k in range(3):
        t = rnd.uniform(-0.5, 0.5)
        x0 = bx + t * rx * 0.8
        cx.add(f'<path d="M{x0:.1f} {by - 4:.1f} Q{x0 + t * 10:.1f} {(by + ty) / 2:.1f} {tx + t * neck:.1f} {ty + 6:.1f}" stroke="{shade(col, 0.82)}" stroke-width="2" fill="none" opacity=".5"/>')
    if cap:
        capc = cx.c(BAZALT)
        cx.add(f'<ellipse cx="{tx:.1f}" cy="{ty:.1f}" rx="{neck * 1.9:.1f}" ry="{neck * 0.8:.1f}" fill="{shade(capc, 0.8)}"/>')
        cx.add(f'<path d="M{tx - neck * 1.9:.1f} {ty:.1f} Q{tx:.1f} {ty - neck * 2.6:.1f} {tx + neck * 1.9:.1f} {ty:.1f}Z" fill="{capc}"/>')


def peri_backdrop(cx, balloons=False):
    """Arka kenar boyunca tüf sırtı + peri bacaları; istenirse gün doğumunda balonlar."""
    o = cx.old
    for i, (h, col) in enumerate([(3.2, '#F0D7B4'), (2.2, '#E2BE94')]):
        colc = cx.c(col)
        f = lambda t: h * (0.55 + 0.25 * math.sin(t * 1.3 + i) + 0.2 * (1 if int(t * 1.7 + i) % 3 == 0 else 0))
        cx.add(f'<path d="M{P(0, 0, 0)[0]:.1f} {P(0, 0, 0)[1]:.1f} ' + ' '.join(f'L{P(t, 0, f(t))[0]:.1f} {P(t, 0, f(t))[1]:.1f}' for t in [k * 0.5 for k in range(21)])
               + f' L{P(N, 0, 0)[0]:.1f} {P(N, 0, 0)[1]:.1f}Z" fill="{colc}"/>')
        cx.add(f'<path d="M{P(0, 0, 0)[0]:.1f} {P(0, 0, 0)[1]:.1f} ' + ' '.join(f'L{P(0, t, f(t + 3))[0]:.1f} {P(0, t, f(t + 3))[1]:.1f}' for t in [k * 0.5 for k in range(21)])
               + f' L{P(0, N, 0)[0]:.1f} {P(0, N, 0)[1]:.1f}Z" fill="{shade(colc, 0.94)}"/>')
    if balloons and not o:   # balonlar uzakta: sırtın ve bacaların arkasında
        for (x, y, z, col, col2, k) in [(2.2, -1.5, 5.4, '#D9452E', '#F2C94C', 0.9), (6.4, -2.0, 6.0, '#2F6FA8', '#F6EFE3', 0.75),
                                        (-1.6, 4.0, 5.0, '#3E8E5A', '#F2C94C', 0.65), (9.5, -3.0, 6.2, '#B23A6E', '#F6EFE3', 0.55)]:
            balloon(cx, x, y, z, k, col, col2)
    if not o:   # onarılmış hâl: vadide kavaklar ve kayısı bahçeleri yeşerir
        for (x, y, h) in ((2.2, 1.0, 3.2), (6.0, 0.9, 3.6), (8.2, 1.2, 3.0)):
            _poplar(cx, x, y, h, int(x * 10))
        for (x, y) in ((1.0, 3.4), (1.1, 6.0)):
            cx.bush(x, y, 0, 0.7, '#6FA03A', flowers='#F2A03A', seed=int(y * 10))
    for (x, y, h, r) in [(1.2, 0.3, 4.2, 0.8), (3.0, 0.2, 5.4, 0.95), (4.7, 0.3, 3.6, 0.7), (7.4, 0.25, 4.8, 0.9), (9.0, 0.4, 3.4, 0.7),
                         (0.3, 2.4, 4.6, 0.8), (0.25, 4.6, 3.4, 0.7), (0.35, 7.0, 4.4, 0.85)]:
        peri(cx, x, y, h, r, TUF if (x + y) % 2 > 1 else TUF2, seed=int(x * 10 + y))


def balloon(cx, x, y, z, k, col, col2, kilim=False, rainbow=False):
    """Sıcak hava balonu: zarf + dikey dilimler + sepet."""
    bx, by = P(x, y, z)
    R = 1.2 * k * S
    gid = cx.uid('bl')
    cx.defs.append(f'<radialGradient id="{gid}" cx=".35" cy=".35" r=".8"><stop offset="0" stop-color="{shade(col, 1.25)}"/>'
                   f'<stop offset=".6" stop-color="{col}"/><stop offset="1" stop-color="{shade(col, 0.6)}"/></radialGradient>')
    env = (f'M{bx - R:.1f} {by:.1f} C{bx - R:.1f} {by - R * 1.4:.1f} {bx + R:.1f} {by - R * 1.4:.1f} {bx + R:.1f} {by:.1f} '
           f'C{bx + R:.1f} {by + R * 0.6:.1f} {bx + R * 0.3:.1f} {by + R * 1.0:.1f} {bx + R * 0.22:.1f} {by + R * 1.15:.1f} '
           f'L{bx - R * 0.22:.1f} {by + R * 1.15:.1f} C{bx - R * 0.3:.1f} {by + R * 1.0:.1f} {bx - R:.1f} {by + R * 0.6:.1f} {bx - R:.1f} {by:.1f}Z')
    cx.add(f'<path d="{env}" fill="url(#{gid})"/>')
    cols = ['#D9452E', '#F2C94C', '#3E8E5A', '#2F6FA8', '#6E3A5E'] if rainbow else [col2]
    for i, t in enumerate((-0.55, 0.0, 0.55) if not rainbow else (-0.7, -0.35, 0.0, 0.35, 0.7)):
        c2 = cols[i % len(cols)]
        cx.add(f'<path d="M{bx + t * R * 0.2:.1f} {by - R * 1.05:.1f} Q{bx + t * R * 1.35:.1f} {by:.1f} {bx + t * R * 0.25:.1f} {by + R * 1.12:.1f}" '
               f'stroke="{cx.c(c2)}" stroke-width="{R * (0.16 if not rainbow else 0.2):.1f}" fill="none" opacity=".85"/>')
    if kilim:
        for j in range(5):
            yy = by - R * 0.2 + j * 0.0
            xx = bx - R * 0.6 + j * R * 0.3
            cx.add(f'<path d="M{xx:.1f} {by - R * 0.05:.1f} l{R * 0.12:.1f} {-R * 0.16:.1f} l{R * 0.12:.1f} {R * 0.16:.1f} l{-R * 0.12:.1f} {R * 0.16:.1f}Z" fill="{cx.c(SAF)}"/>')
        cx.add(f'<rect x="{bx - R * 0.9:.1f}" y="{by + R * 0.28:.1f}" width="{R * 1.8:.1f}" height="{R * 0.1:.1f}" fill="{cx.c(L)}" opacity=".8"/>')
    # ipler + sepet
    for t in (-0.2, 0.2):
        cx.add(f'<line x1="{bx + t * R:.1f}" y1="{by + R * 1.15:.1f}" x2="{bx + t * R * 0.8:.1f}" y2="{by + R * 1.55:.1f}" stroke="#5a3a22" stroke-width="{max(1.0, 2 * k):.1f}"/>')
    cx.add(f'<rect x="{bx - R * 0.2:.1f}" y="{by + R * 1.52:.1f}" width="{R * 0.4:.1f}" height="{R * 0.28:.1f}" rx="{R * 0.05:.1f}" fill="{cx.c("#8A5A32")}"/>')


# --- Peri bacaları ---
def peri_path(cx, s):
    rnd = random.Random(7)
    for k in range(14):
        t = k / 13
        x, y = 1.0 + t * 8.0, 8.8 - t * 4.2 + math.sin(t * 5) * 0.8
        cx.ell(x, y, 0.02, rnd.uniform(0.35, 0.5), rnd.uniform(0.18, 0.24), rnd.choice(['#F4E2C4', '#E9D3B0', '#F8EBD3']))


def peri_house(cx, s):
    x, y = 6.2, 3.4
    cx.shadow(x, y, 2.0)
    peri(cx, x, y, 6.6, 1.9, TUF, seed=11)
    # oyma kapı (kemerli) ve pencereler — ön sol yüze düşer
    dx, dy = P(x - 0.2, y + 1.5, 0.0)
    cx.add(f'<path d="M{dx - 22:.1f} {dy:.1f} L{dx - 22:.1f} {dy - 70:.1f} Q{dx:.1f} {dy - 100:.1f} {dx + 22:.1f} {dy - 70:.1f} L{dx + 22:.1f} {dy:.1f}Z" fill="{cx.c("#7C4E2A")}"/>')
    cx.add(f'<path d="M{dx - 16:.1f} {dy:.1f} L{dx - 16:.1f} {dy - 66:.1f} Q{dx:.1f} {dy - 90:.1f} {dx + 16:.1f} {dy - 66:.1f} L{dx + 16:.1f} {dy:.1f}Z" fill="{cx.c("#A8703F")}"/>')
    for (ox, oz) in ((-0.5, 3.0), (0.6, 3.4), (0.0, 4.6)):
        wx, wy = P(x + ox * 0.6, y + 1.1 - abs(ox) * 0.2, oz)
        cx.add(f'<path d="M{wx - 11:.1f} {wy:.1f} L{wx - 11:.1f} {wy - 18:.1f} Q{wx:.1f} {wy - 30:.1f} {wx + 11:.1f} {wy - 18:.1f} L{wx + 11:.1f} {wy:.1f}Z" fill="{cx.c("#3a2618")}"/>')
        cx.add(f'<rect x="{wx - 11:.1f}" y="{wy - 3:.1f}" width="22" height="4" fill="{cx.c("#F4E2C4")}"/>')


def rock_stairs(cx, s):
    x, y = 3.4, 5.0
    for k in range(6):
        cx.box(x + k * 0.45, y - k * 0.2, k * 0.32, 0.9, 1.6, 0.32, '#E2C49C', top='#F2DDBA')
    cx.box(x - 0.6, y + 1.6, 0, 0.25, 0.25, 1.1, '#8A5A32', edge=False)
    cx.box(x + 2.4, y + 0.6, 0, 0.25, 0.25, 2.6, '#8A5A32', edge=False)
    a, b = P(x - 0.48, y + 1.72, 1.1), P(x + 2.52, y + 0.72, 2.6)
    cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="{cx.c("#7C4E2A")}" stroke-width="6" stroke-linecap="round"/>')


def peri_lamps(cx, s):
    cols = [('#C47A3A', '#FFD98A'), ('#9BC4D9', '#FFF1B0'), ('#B8693A', '#FFC56E')][s % 3]
    for (x, y) in ((2.0, 8.2), (5.2, 6.8), (8.6, 5.4)):
        cx.shadow(x, y, 0.3)
        cx.box(x - 0.06, y - 0.06, 0, 0.12, 0.12, 1.9, '#5a3a22', edge=False)
        bx, by = P(x, y, 2.05)
        cx.add(f'<ellipse cx="{bx:.1f}" cy="{by:.1f}" rx="34" ry="34" fill="{cols[1]}" opacity=".35" filter="url(#blur8)"/>')
        cx.add(f'<rect x="{bx - 10:.1f}" y="{by - 14:.1f}" width="20" height="24" rx="6" fill="{cx.c(cols[0])}"/>')
        cx.add(f'<rect x="{bx - 6:.1f}" y="{by - 9:.1f}" width="12" height="14" rx="3" fill="{cols[1]}"/>')


# --- Mağara ev ---
def cave_fixed(cx):
    """Kayaya oyulmuş oda: kemerli geçit, oyma pencere, keski izleri, tavana doğru yuvarlanan köşe."""
    o = cx.old
    # sağ duvarda kemerli geçit (arka odaya)
    a, b = P(7.2, 0.02, 0), P(9.0, 0.02, 0)
    t = P(8.1, 0.02, 3.6)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} L{P(7.2, 0.02, 2.6)[0]:.1f} {P(7.2, 0.02, 2.6)[1]:.1f} Q{t[0]:.1f} {t[1] - 30:.1f} {P(9.0, 0.02, 2.6)[0]:.1f} {P(9.0, 0.02, 2.6)[1]:.1f} L{b[0]:.1f} {b[1]:.1f}Z" fill="{cx.c("#5a3e2a")}"/>')
    # sol duvarda oyma pencere (ışık)
    w0, w1, wt = P(0.02, 1.0, 3.0), P(0.02, 2.2, 3.0), P(0.02, 1.6, 4.4)
    cx.add(f'<path d="M{w0[0]:.1f} {w0[1]:.1f} L{P(0.02, 1.0, 3.8)[0]:.1f} {P(0.02, 1.0, 3.8)[1]:.1f} Q{wt[0]:.1f} {wt[1] - 14:.1f} {P(0.02, 2.2, 3.8)[0]:.1f} {P(0.02, 2.2, 3.8)[1]:.1f} L{w1[0]:.1f} {w1[1]:.1f}Z" fill="{"#F6E3B8" if not o else "#b8ad9c"}"/>')
    rnd = random.Random(31)
    for k in range(40):   # keski izleri
        wall = k % 2
        u, z = rnd.uniform(0.5, 9.5), rnd.uniform(0.6, 5.4)
        p0 = P(0.02, u, z) if wall == 0 else P(u, 0.02, z)
        cx.add(f'<path d="M{p0[0]:.1f} {p0[1]:.1f} l{8 if wall else -8} 3" stroke="{cx.c("#B8946A")}" stroke-width="2" opacity=".55"/>')


def cave_niches(cx, s):
    for (yy, zz) in ((2.0, 2.4), (4.4, 2.4), (6.8, 2.4)):
        cx.wallL_rect(yy, zz, 1.4, 1.6, cx.c('#B8946A'))
        cx.wallL_rect(yy + 0.1, zz + 0.1, 1.2, 1.3, cx.c('#8E6E4E'))
        a = P(0.02, yy + 0.1, zz + 1.4); b = P(0.02, yy + 1.3, zz + 1.4); t = P(0.02, yy + 0.7, zz + 1.9)
        cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{t[0]:.1f} {t[1]:.1f} {b[0]:.1f} {b[1]:.1f}Z" fill="{cx.c("#8E6E4E")}"/>')
        cx.cyl(0.5, yy + 0.7, zz + 0.1, 0.26, 0.6, '#B8693A', top='#8a4a24')
    for (xx, zz) in ((2.4, 2.6), (4.6, 2.6)):   # kapı x 7.2–9.0: nişler onun solunda kalır
        cx.wallR_rect(xx, zz, 1.6, 1.4, cx.c('#A88660'))
        cx.wallR_rect(xx + 0.1, zz + 0.1, 1.4, 1.1, cx.c('#7E6044'))
        cx.cyl(xx + 0.8, 0.5, zz + 0.1, 0.22, 0.45, '#D9A23A', top='#8a6a24')


def tandir(cx, s):
    x, y = 6.0, 6.0
    cx.ell(x, y, 0.01, 1.1, 0.55, cx.c('#9C7A56'))
    cx.ell(x, y, 0.02, 0.8, 0.4, cx.c('#3a2010'))
    bx, by = P(x, y, 0.1)
    cx.add(f'<ellipse cx="{bx:.1f}" cy="{by:.1f}" rx="40" ry="18" fill="#FF8A2A" opacity=".85"/>')
    cx.add(f'<ellipse cx="{bx:.1f}" cy="{by - 6:.1f}" rx="60" ry="40" fill="#FFB24A" opacity=".35" filter="url(#blur8)"/>')
    for k in range(3):
        cx.add(f'<path d="M{bx - 18 + k * 18:.1f} {by:.1f} q-6 -20 0 -36 q6 16 0 36Z" fill="#FFD36A" opacity=".9"/>')
    cx.cyl(x + 1.6, y + 0.4, 0, 0.35, 0.5, '#7A4A2A', top='#3a2010')


def cave_bench(cx, s):
    cols = [[K, SAF, L, CR], ['#6E3A5E', '#E8C77A', '#2F6FA8', CR], ['#B85C2E', '#F2E2C0', '#3E6E4A', '#2a1a10']][s % 3]
    cx.box(0.2, 1.0, 0, 1.6, 7.2, 1.1, '#E2C49C', top='#EED7B4')
    cx.poly([P(0.2, 1.0, 1.1), P(1.8, 1.0, 1.1), P(1.8, 8.2, 1.1), P(0.2, 8.2, 1.1)], cx.pattern('kilim', 'floor', (0.2, 1.0, 1.1), 0.8, cols))
    for k in range(4):
        cx.box(0.3, 1.4 + k * 1.7, 1.1, 0.5, 1.2, 0.8, cols[0], top=shade(cols[0], 1.15))


def cave_lamps(cx, s):
    for (x, y) in ((3.8, 8.9), (5.2, 9.1)):   # kemerli kapının önü boş kalsın
        cx.shadow(x, y, 0.4)
        cx.cyl(x, y, 0, 0.36, 1.0, '#B8693A', top='#8a4a24')
        cx.cyl(x, y, 1.0, 0.18, 0.3, '#B8693A')
    for (yy) in (3.0, 5.6):
        bx, by = P(0.4, yy, 4.6)
        cx.add(f'<ellipse cx="{bx:.1f}" cy="{by:.1f}" rx="44" ry="44" fill="#FFD98A" opacity=".3" filter="url(#blur8)"/>')
        cx.add(f'<path d="M{bx - 16:.1f} {by:.1f} q16 14 32 0 q-16 -6 -32 0Z" fill="{cx.c("#9A6A3E")}"/>')
        cx.add(f'<path d="M{bx + 12:.1f} {by - 2:.1f} q4 -14 0 -20 q-4 8 0 20Z" fill="#FFD36A"/>')


# --- Avanos çömlekçisi ---
def potter_wheel(cx, s):
    x, y = 4.6, 4.4
    cx.shadow(x, y, 1.4)
    cx.box(x - 1.0, y - 1.0, 0, 2.0, 2.0, 0.3, '#8A5A32')
    cx.cyl(x, y, 0.3, 0.12, 1.1, '#5a3a22')
    cx.cyl(x, y, 0.35, 0.75, 0.12, '#6E4628', top='#8A5A32')
    cx.cyl(x, y, 1.4, 0.5, 0.1, '#8A5A32', top='#A8703F')
    cx.cyl(x, y, 1.5, 0.3, 0.45, '#C46E3A', top='#8A4A22')
    cx.box(x + 1.1, y - 0.5, 0, 0.9, 1.0, 0.7, '#8A5A32')


def red_clay(cx, s):
    x, y = 7.2, 6.8
    cx.shadow(x, y, 1.6)
    cx.box(x - 1.3, y - 0.8, 0, 2.6, 1.6, 0.6, '#7C4E2A')
    for k in range(3):
        cx.ell(x - 0.7 + k * 0.7, y, 0.75, 0.42, 0.3, '#B5532E')
        cx.ell(x - 0.75 + k * 0.7, y - 0.05, 0.85, 0.24, 0.16, '#C9673E')
    cx.cyl(x + 1.8, y + 0.6, 0, 0.35, 0.6, '#9A6A3E', top='#5aa0c8')   # su kovası


def jug_shelf(cx, s):
    glaze = [('#B5532E', None), ('#C46E3A', '#F4E2C4'), ('#2F7A8A', '#F2C94C')][s % 3]
    cx.box(0.3, 2.0, 0, 1.0, 5.0, 0.15, '#8A5A32')
    for zz in (1.0, 2.0):
        cx.box(0.3, 2.0, zz, 1.0, 5.0, 0.12, '#8A5A32')
    for zz in (0.15, 1.12, 2.12):
        for k in range(4):
            yy = 2.6 + k * 1.15
            cx.cyl(0.8, yy, zz, 0.28, 0.55, glaze[0], top=shade(glaze[0], 0.6))
            cx.cyl(0.8, yy, zz + 0.55, 0.13, 0.2, glaze[0])
            if glaze[1]:
                bx, by = P(0.8, yy, zz + 0.3)
                cx.add(f'<ellipse cx="{bx:.1f}" cy="{by:.1f}" rx="15" ry="3" fill="{cx.c(glaze[1])}" opacity=".9"/>')


def pottery_kiln(cx, s):
    x, y = 7.4, 2.4
    cx.shadow(x, y, 1.9)
    cx.cyl(x, y, 0, 1.5, 1.1, '#C98A5E', top='#D9A27A')
    cx.ell(x, y, 1.6, 1.4, 1.0, '#D9A27A')
    cx.ell(x - 0.2, y + 0.2, 1.95, 0.8, 0.45, '#E3B48C')
    bx, by = P(x, y + 1.45, 0.5)
    cx.add(f'<path d="M{bx - 22:.1f} {by + 14:.1f} L{bx - 22:.1f} {by - 10:.1f} Q{bx:.1f} {by - 34:.1f} {bx + 22:.1f} {by - 10:.1f} L{bx + 22:.1f} {by + 14:.1f}Z" fill="#2a1408"/>')
    cx.add(f'<ellipse cx="{bx:.1f}" cy="{by:.1f}" rx="16" ry="12" fill="#FF8A2A"/>')
    cx.add(f'<ellipse cx="{bx:.1f}" cy="{by:.1f}" rx="46" ry="36" fill="#FFB24A" opacity=".35" filter="url(#blur8)"/>')


# --- Güvercinlik ---
def dove_rock(cx, s):
    x, y = 4.0, 2.8
    cx.shadow(x, y, 2.4)
    peri(cx, x, y, 5.6, 2.3, TUF2, cap=False, seed=21)
    peri(cx, x + 2.2, y - 0.8, 4.2, 1.3, TUF, seed=22)


def dove_paint(cx, s):
    x, y = 4.0, 2.8
    # beyaza boyanmış bantlar + güvercin delikleri (kayanın ön yüzü)
    for row, zz in enumerate((1.8, 2.8, 3.8)):
        bx, by = P(x, y + 1.9 - row * 0.35, zz)
        w = 70 - row * 12
        cx.add(f'<path d="M{bx - w:.1f} {by:.1f} Q{bx:.1f} {by - 14:.1f} {bx + w:.1f} {by:.1f} L{bx + w:.1f} {by + 12:.1f} Q{bx:.1f} {by - 2:.1f} {bx - w:.1f} {by + 12:.1f}Z" fill="{cx.c("#FBF6EC")}"/>')
        for k in range(-2, 3):
            hx = bx + k * w * 0.36
            cx.add(f'<ellipse cx="{hx:.1f}" cy="{by + 18:.1f}" rx="6" ry="8" fill="#2a1a10"/>')
            cx.add(f'<path d="M{hx - 9:.1f} {by + 18:.1f} q9 -14 18 0" stroke="{cx.c("#C9452E")}" stroke-width="2.5" fill="none"/>')


def _pigeon(cx, x, y, z=0.0):
    cx.shadow(x, y, 0.2) if z == 0 else None
    cx.ell(x, y, z + 0.22, 0.24, 0.15, '#9AA3AE')
    cx.ell(x + 0.15, y, z + 0.36, 0.1, 0.09, '#7E8794')
    cx.ell(x + 0.1, y, z + 0.3, 0.07, 0.05, '#5E9A8A')
    a = P(x + 0.24, y, z + 0.36)
    cx.add(f'<polygon points="{a[0]:.1f},{a[1] - 2:.1f} {a[0] + 6:.1f},{a[1]:.1f} {a[0]:.1f},{a[1] + 2:.1f}" fill="#E6A23A"/>')


def pigeons(cx, s):
    for (x, y) in ((6.4, 6.0), (7.0, 6.6), (5.8, 7.0), (7.6, 5.6), (6.8, 7.6)):
        _pigeon(cx, x, y)
    cx.box(6.2, 6.3, 0, 1.2, 0.5, 0.25, '#8A5A32')
    for k in range(5):
        cx.ell(6.4 + k * 0.2, 6.55, 0.27, 0.05, 0.03, SAF)
    for (x, y, z) in ((4.2, 4.6, 3.2), (3.4, 4.6, 2.2)):
        _pigeon(cx, x, y, z)


def dove_vines(cx, s):
    grape = ['#4A2A4E', '#7E9A3A', '#7A2E3E'][s % 3]
    for r in range(3):
        y = 6.6 + r * 1.0
        for k in range(5):
            x = 1.0 + k * 1.0
            cx.shadow(x, y, 0.35)
            cx.box(x - 0.05, y - 0.05, 0, 0.1, 0.1, 0.9, '#6B4426', edge=False)
            cx.bush(x, y, 0.4, 0.42, '#5E8A36', seed=r * 10 + k)
            cx.ell(x + 0.15, y + 0.2, 0.6, 0.12, 0.16, grape)


# --- Balon tepesi ---
def terrace(cx, s):
    x, y, w, d = 3.0, 3.0, 5.0, 4.4
    cx.box(x, y, 0, w, d, 0.3, '#A8703F', pat_top=cx.pattern('planks', 'floor', (x, y, 0.3), 1.0, ['#B8804C', '#7A4E2C', '#D9A56E', '#fff']))
    for (px, py) in ((x, y + d), (x + w, y + d), (x + w, y)):
        cx.box(px - 0.08, py - 0.08, 0.3, 0.16, 0.16, 1.0, '#7C4E2A', edge=False)
    a, b, c2 = P(x, y + d, 1.2), P(x + w, y + d, 1.2), P(x + w, y, 1.2)
    cx.add(f'<polyline points="{pts(a, b, c2)}" fill="none" stroke="{cx.c("#7C4E2A")}" stroke-width="6"/>')


def terrace_cushions(cx, s):
    cols = [K, '#2F6FA8', SAF, '#6E3A5E']
    cx.poly([P(3.4, 3.4, 0.31), P(7.6, 3.4, 0.31), P(7.6, 5.0, 0.31), P(3.4, 5.0, 0.31)], cx.pattern('kilim', 'floor', (3.4, 3.4, 0.31), 0.8))
    for k in range(4):
        cx.box(3.5 + k * 1.05, 3.45, 0.31, 0.9, 0.7, 0.35, cols[k], top=shade(cols[k], 1.15))


def tea_samovar(cx, s):
    x, y = 6.8, 6.2
    cx.box(x - 0.6, y - 0.5, 0.3, 1.2, 1.0, 0.5, '#7C4E2A')
    cx.cyl(x, y, 0.8, 0.32, 0.8, '#C9A04A', top='#E3C27A')
    cx.cyl(x, y, 1.6, 0.16, 0.25, '#C9A04A')
    cx.cyl(x, y, 1.85, 0.2, 0.18, '#E8E2D6', top='#F6F1E6')
    for k in range(3):
        cx.cyl(x - 0.9 + k * 0.3, y + 0.8, 0.3, 0.08, 0.18, '#C9452E', top='#7A2A1A')
    bx, by = P(x, y, 2.2)
    cx.add(f'<path d="M{bx:.1f} {by:.1f} q-10 -20 4 -36 q-8 18 6 30" stroke="#ffffff" stroke-width="4" fill="none" opacity=".6"/>')


def big_balloon(cx, s):
    col, col2, kil, rb = [('#D9452E', '#F2C94C', False, False), ('#B23A2E', '#F6EFE3', True, False), ('#2F6FA8', '#F2C94C', False, True)][s % 3]
    cx.shadow(2.0, 7.6, 1.2, 0.5, 0.2)
    balloon(cx, 2.0, 7.6, 5.2, 1.35, col, col2, kilim=kil, rainbow=rb)
    for (dx, dy) in ((-0.9, 0.5), (0.9, -0.5)):
        a, b = P(2.0 + dx * 0.3, 7.6 + dy * 0.3, 2.3), P(2.0 + dx, 7.6 + dy, 0)
        cx.add(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="#5a3a22" stroke-width="2"/>')


# ---- Köy hayatı: alan onarıldıkça (base_new belirdikçe) görünen kedi, tavuk, ördek, saksı ----
def _cat(cx, x, y):
    cx.shadow(x, y, 0.5)
    cx.ell(x, y, 0.3, 0.42, 0.28, '#D98A3A')
    cx.ell(x + 0.3, y, 0.62, 0.22, 0.2, '#D98A3A')
    for dx in (0.2, 0.4):
        a = P(x + dx, y, 0.78); cx.add(f'<polygon points="{a[0] - 5:.1f},{a[1]:.1f} {a[0] + 5:.1f},{a[1]:.1f} {a[0]:.1f},{a[1] - 12:.1f}" fill="#C47A2E"/>')
    a, b = P(x - 0.35, y, 0.35), P(x - 0.6, y, 0.75)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{a[0] - 18:.1f} {a[1] - 4:.1f} {b[0]:.1f} {b[1]:.1f}" stroke="#C47A2E" stroke-width="6" fill="none" stroke-linecap="round"/>')


def _chicken(cx, x, y, col='#F2EDE2'):
    cx.shadow(x, y, 0.32)
    cx.ell(x, y, 0.28, 0.28, 0.22, col)
    cx.ell(x + 0.18, y, 0.5, 0.13, 0.13, col)
    cx.ell(x + 0.2, y, 0.64, 0.06, 0.05, '#C8372D')
    a = P(x + 0.3, y, 0.5); cx.add(f'<polygon points="{a[0]:.1f},{a[1] - 3:.1f} {a[0] + 9:.1f},{a[1]:.1f} {a[0]:.1f},{a[1] + 3:.1f}" fill="#E6A23A"/>')


def _duck(cx, x, y):
    cx.ell(x, y, 0.04, 0.3, 0.16, '#F6F1E6')
    cx.ell(x + 0.2, y, 0.25, 0.11, 0.11, '#3E7A4A')
    a = P(x + 0.3, y, 0.24); cx.add(f'<polygon points="{a[0]:.1f},{a[1] - 2:.1f} {a[0] + 8:.1f},{a[1]:.1f} {a[0]:.1f},{a[1] + 3:.1f}" fill="#E6A23A"/>')


def _pot(cx, x, y, col):
    cx.shadow(x, y, 0.4)
    cx.cyl(x, y, 0, 0.3, 0.45, '#C46E3A', top='#8A4A22')
    cx.bush(x, y, 0.45, 0.32, '#4F7E2E', flowers=col, seed=int(x * 10 + y))


LIFE = {
    'cesme': lambda cx: (_cat(cx, 1.6, 8.3), _pot(cx, 2.4, 1.6, '#E04A6A'), _pot(cx, 7.4, 1.6, '#F2C94C')),
    'firin': lambda cx: (_chicken(cx, 1.4, 7.6), _chicken(cx, 2.3, 8.3, '#C98A4A'), _chicken(cx, 1.8, 8.9), _pot(cx, 8.6, 8.6, '#E04A6A')),
    'degirmen': lambda cx: (_chicken(cx, 7.2, 6.8), _chicken(cx, 8.0, 7.4, '#C98A4A'), _pot(cx, 8.3, 8.6, '#F2C94C')),
    'kahve': lambda cx: (_cat(cx, 8.2, 8.4), _pot(cx, 1.0, 1.4, '#E04A6A'), _pot(cx, 8.8, 3.2, '#B38BE0')),
    'pazar': lambda cx: (_chicken(cx, 5.6, 8.0), _chicken(cx, 6.4, 8.6, '#C98A4A'), _pot(cx, 8.6, 8.8, '#F2C94C')),
    'dugun': lambda cx: (_pot(cx, 1.4, 8.6, '#E04A6A'), _pot(cx, 8.6, 8.6, '#E04A6A'), _cat(cx, 1.8, 2.4)),
    'peri': lambda cx: _grass_tufts(cx, 1),
    'comlek': lambda cx: _grass_tufts(cx, 2, 8),
    'guvercin': lambda cx: _grass_tufts(cx, 3),
    'balon': lambda cx: _grass_tufts(cx, 4, 10),
}


# ---- Kapadokya'yı canlandır: onarıldıkça yeşeren bağ-bahçe, atlar ("Güzel atlar diyarı"), güvercin sürüleri ----
def _horse(cx, x, y, col='#8A5A32', mane='#3a2618', facing=1, k=1.6):
    cx.shadow(x, y, 0.7 * k, 0.3 * k)
    f = facing
    for dx in (-0.35, 0.35):   # bacaklar
        for dy in (-0.08, 0.08):
            cx.box(x + dx * k - 0.05, y + dy * k - 0.05, 0, 0.1, 0.1, 0.62 * k, shade(col, 0.8), edge=False)
    cx.ell(x, y, 0.85 * k, 0.55 * k, 0.26 * k, col)                                     # gövde
    cx.ell(x + 0.5 * f * k, y, 1.15 * k, 0.13 * k, 0.22 * k, col)                      # boyun
    cx.ell(x + 0.66 * f * k, y, 1.3 * k, 0.2 * k, 0.11 * k, shade(col, 1.05))          # baş
    cx.ell(x + 0.42 * f * k, y, 1.25 * k, 0.06 * k, 0.18 * k, mane)                    # yele
    a, b = P(x - 0.52 * f * k, y, 0.95 * k), P(x - 0.75 * f * k, y, 0.45 * k)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{(a[0] + b[0]) / 2 - 8 * f:.1f} {(a[1] + b[1]) / 2:.1f} {b[0]:.1f} {b[1]:.1f}" stroke="{cx.c(mane)}" stroke-width="{7 * k:.1f}" fill="none" stroke-linecap="round"/>')


def _apricot(cx, x, y, h=2.4, seed=1):
    cx.tree(x, y, h, '#6FA03A', seed=seed, trunk='#6B4426')
    rnd = random.Random(seed + 9)
    for k in range(9):
        a = rnd.random() * math.pi * 2
        cx.ell(x + math.cos(a) * 0.5, y - math.cos(a) * 0.5, h * 0.75 + math.sin(a) * 0.4, 0.08, 0.08, '#F2A03A')


def _poplar(cx, x, y, h=3.6, seed=1):
    cx.shadow(x, y, 0.5)
    cx.cyl(x, y, 0, 0.1, h * 0.25, '#6B4426')
    for k in range(6):
        z = h * 0.25 + k * h * 0.12
        cx.ell(x, y, z + 0.2, 0.34 - k * 0.04, 0.42, shade('#5E8A36', 0.9 + (k % 2) * 0.15))


def _flock(cx, x, y, z, n=6, seed=1):
    rnd = random.Random(seed)
    bx, by = P(x, y, z)
    for k in range(n):
        dx, dy = rnd.uniform(-90, 90), rnd.uniform(-40, 40)
        w = rnd.uniform(9, 14)
        cx.add(f'<path d="M{bx + dx - w:.1f} {by + dy:.1f} q{w / 2:.1f} {-w * 0.6:.1f} {w:.1f} 0 q{w / 2:.1f} {-w * 0.6:.1f} {w:.1f} 0" stroke="#F6F1E6" stroke-width="3.2" fill="none" stroke-linecap="round"/>')


def _grass_tufts(cx, seed=1, n=14):
    rnd = random.Random(seed)
    for k in range(n):
        x, y = rnd.uniform(0.6, 9.4), rnd.uniform(0.8, 9.4)
        cx.bush(x, y, 0, rnd.uniform(0.18, 0.3), '#7FA84A', flowers=rnd.choice([None, '#F2C94C', '#E04A6A', '#F6F1E6']), seed=seed * 50 + k)


def _dried(cx):
    """Duvarda kurutmalık biber ve üzüm dizileri."""
    for i, y in enumerate((8.0, 8.6, 9.2)):
        a = P(0.04, y, 5.0)
        cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} l0 80" stroke="#8A5A32" stroke-width="2"/>')
        for k in range(5):
            cx.ell(0.06, y, 4.8 - k * 0.3, 0.09, 0.14, '#C9452E' if i != 1 else '#5A2E4E')


KAP_BONUS = {
    'peri': {'kb-at': lambda cx: (_horse(cx, 5.6, 9.0, '#8A5A32'), _horse(cx, 7.6, 9.6, '#E8E0D0', '#8a7a66', -1)),   # sofra ve patikadan uzak, ön
             'kb-agac': lambda cx: (_apricot(cx, 9.5, 7.6, 2.4, 3), _apricot(cx, 9.3, 1.4, 2.0, 4)),   # köşelere: masa/fener/merdiven önünü kapatmasın
             'kb-kus': lambda cx: _flock(cx, 4.0, 2.0, 6.4, 7, 2)},
    'magara': {'kb-kurut': lambda cx: _dried(cx), 'kb-kedi': lambda cx: _cat(cx, 1.0, 4.2)},
    'comlek': {'kb-agac': lambda cx: (_apricot(cx, 1.4, 8.6, 2.3, 5), _poplar(cx, 9.0, 8.8, 3.4, 6)),
               'kb-kuruyan': lambda cx: [(cx.shadow(2.4 + k * 0.6, 7.4, 0.25), cx.cyl(2.4 + k * 0.6, 7.4, 0, 0.22, 0.42, '#C98A5E', top='#8A4A22')) for k in range(5)],
               'kb-at': lambda cx: _horse(cx, 6.4, 9.7, '#5a3a22', '#2a1a10', -1)},   # ön kenar: masa, fırın, ağaç ve çarktan uzak
    'guvercin': {'kb-kus': lambda cx: (_flock(cx, 4.2, 1.0, 6.8, 9, 7), _flock(cx, 7.0, 2.0, 5.6, 5, 8)),
                 'kb-agac': lambda cx: (_poplar(cx, 9.0, 2.0, 3.8, 1), _poplar(cx, 9.2, 3.4, 3.4, 2), _apricot(cx, 9.6, 7.0, 2.0, 6))},   # güvercinlerin önünden sağ kenara
    'balon': {'kb-balon': lambda cx: (balloon(cx, 8.6, 1.0, 3.6, 0.55, '#F2C94C', '#D9452E'), balloon(cx, 1.0, 2.0, 4.6, 0.5, '#6E3A5E', '#F6EFE3')),
              'kb-at': lambda cx: _horse(cx, 2.0, 4.2, '#E8E0D0', '#8a7a66'),
              'kb-cicek': lambda cx: [_pot(cx, x, y, c) for (x, y, c) in ((8.4, 8.6, '#E04A6A'), (8.9, 7.8, '#F2C94C'), (2.6, 8.8, '#B38BE0'))]},
}

# Köy yapısı seviyeleri: seviye 2 çiçekli fıçılar + bayrak dizisi, seviye 3 altın sancaklar + fenerler + nazarlık
def _barrel_flowers(cx, x, y, col):
    cx.shadow(x, y, 0.45)
    cx.cyl(x, y, 0, 0.34, 0.55, '#8A5A32', top='#5a3a22', rim='#C9A04A')
    cx.bush(x, y, 0.55, 0.36, '#4F7E2E', flowers=col, seed=int(x * 7 + y))


def _bunting(cx, y0=9.6):
    a, b = P(0.4, y0, 2.4), P(9.6, y0, 2.4)
    cx.add(f'<path d="M{a[0]:.1f} {a[1]:.1f} Q{(a[0] + b[0]) / 2:.1f} {(a[1] + b[1]) / 2 + 30:.1f} {b[0]:.1f} {b[1]:.1f}" stroke="#5a3a22" stroke-width="2" fill="none"/>')
    cols = [K, SAF, L, '#3E8E5A', '#6E3A5E']
    for k in range(11):
        t = (k + 0.5) / 11
        px = a[0] + (b[0] - a[0]) * t
        py = a[1] + (b[1] - a[1]) * t + 30 * 4 * t * (1 - t) * 0.5 * 2
        cx.add(f'<polygon points="{px - 9:.1f},{py:.1f} {px + 9:.1f},{py:.1f} {px:.1f},{py + 20:.1f}" fill="{cols[k % 5]}"/>')


def _banner(cx, x, y):
    cx.shadow(x, y, 0.3)
    cx.box(x - 0.05, y - 0.05, 0, 0.1, 0.1, 3.0, '#C9A04A', edge=False)
    bx, by = P(x, y, 3.0)
    cx.add(f'<circle cx="{bx:.1f}" cy="{by - 6:.1f}" r="9" fill="#F2C94C"/>')
    cx.add(f'<path d="M{bx:.1f} {by:.1f} l46 10 l-10 20 l10 20 l-46 -6Z" fill="{K}"/>')
    cx.add(f'<path d="M{bx + 12:.1f} {by + 22:.1f} l8 -8 l8 8 l-8 8Z" fill="{SAF}"/>')


def _golden_lantern(cx, x, y):
    cx.box(x - 0.04, y - 0.04, 0, 0.08, 0.08, 1.8, '#5a3a22', edge=False)
    bx, by = P(x, y, 1.95)
    cx.add(f'<ellipse cx="{bx:.1f}" cy="{by:.1f}" rx="36" ry="36" fill="#FFE08A" opacity=".4" filter="url(#blur8)"/>')
    cx.add(f'<rect x="{bx - 9:.1f}" y="{by - 13:.1f}" width="18" height="22" rx="5" fill="#C9A04A"/>')
    cx.add(f'<rect x="{bx - 5:.1f}" y="{by - 8:.1f}" width="10" height="12" rx="3" fill="#FFF1B0"/>')


VILLAGE_LV = {
    'lv2': {'lv2': lambda cx: (_barrel_flowers(cx, 9.0, 8.2, '#E04A6A'), _barrel_flowers(cx, 1.2, 9.2, '#F2C94C'), _bunting(cx))},
    'lv3': {'lv3': lambda cx: (_banner(cx, 9.4, 6.6), _banner(cx, 6.6, 9.4), _golden_lantern(cx, 9.4, 4.6), _golden_lantern(cx, 4.6, 9.4))},
}

def with_life(key, fixed):
    def f(cx):
        if fixed:
            fixed(cx)
        if not cx.old:
            LIFE[key](cx)
    return f

# =====================================================================================
# Alan tanımları
# =====================================================================================

def S_in(**kw):
    return lambda cx: shell_indoor(cx, **kw)


def S_out(**kw):
    return lambda cx: shell_outdoor(cx, **kw)


AREAS = {
    'oda': (S_in(rug=(3.2, 3.6, 3.6, 2.8)), {
        'r1-oda-1': (window_frame, 'wall'), 'r1-oda-2': (curtain, 'wall'), 'r1-oda-3': (sedir_cushions, 'pop'), 'r1-oda-4': (chest, 'drop')},
        # sabit sedir (görev yastık koyar)
        lambda cx: (cx.box(1.8, 0.2, 0, 6.6, 1.2, 0.7, '#8A5530'), cx.box(1.8, 0.2, 0.7, 6.6, 1.2, 0.55, '#E8D2AE'))),
    'mutfak': (S_in(floor=('tiles', '#C9B79A', '#EADFCB', '#B23A2E'), niche=True), {
        'r1-mut-1': (ocak_clean, 'glow'), 'r1-mut-2': (copper_pots, 'swing'), 'r1-mut-3': (sofra, 'drop'), 'r1-mut-4': (kiler, 'pop')}, None),
    'avlu': (S_out(ground=('earth', '#C9B48A', '#A8916A', '#DCCCA6'), back='hills', backwall=('#E3D2B4', 'brick')), {
        'r1-avl-1': (courtyard_stones, 'floor'), 'r1-avl-2': (fountain, 'glow'), 'r1-avl-3': (pergola, 'drop'), 'r1-avl-4': (geraniums, 'pop')}, None),
    'tezgah': (S_in(floor=('planks', '#A8703F', '#6E4628', '#C99460'), rug=(5.5, 5.5, 3.2, 3.0)), {
        'r1-tez-1': (loom, 'drop'), 'r1-tez-2': (yarn, 'swing'), 'r1-tez-3': (wall_kilim, 'wall'), 'r1-tez-4': (lamp, 'glow')}, None),
    'bahce': (S_out(fence=True), {
        'r1-bah-1': (gate, 'wall'), 'r1-bah-2': (walnut, 'pop'), 'r1-bah-3': (well, 'drop'), 'r1-bah-4': (garden_sedir, 'drop')}, None),
    'yol': (S_out(back='hills'), {
        'r2-yol-1': (path_clear, 'floor'), 'r2-yol-2': (stone_wall, 'drop'), 'r2-yol-3': (vineyard_gate, 'wall'), 'r2-yol-4': (poplars, 'pop')}, None),
    'bag': (S_out(ground=('earth', '#B49A5E', '#8F7744', '#C9B27A'), back='hills'), {
        'r2-bag-1': (vine_rows, 'pop'), 'r2-bag-2': (stakes, 'drop'), 'r2-bag-3': (grape_baskets, 'drop'), 'r2-bag-4': (scarecrow, 'pop')}, None),
    'pekmez': (S_in(floor=('stone', '#C9BBA3', '#9C8D78', '#D8CBB6'), wall='#E3CFA8', wall2='#D6BE92', window=True), {
        'r2-pek-1': (trough, 'drop'), 'r2-pek-2': (cauldrons, 'drop'), 'r2-pek-3': (pekmez_fire, 'glow'), 'r2-pek-4': (jars, 'pop')}, None),
    'seki': (S_out(back='hills', backwall=('#EAD8B8', 'plaster'), trees=False), {
        'r2-sek-1': (seki_platform, 'drop'), 'r2-sek-2': (minders, 'pop'), 'r2-sek-3': (shade_canopy, 'drop'), 'r2-sek-4': (samovar, 'glow')}, None),
    'ambar': (S_in(floor=('planks', '#9A6A3E', '#5E3E22', '#B8834E'), wall='#C9A878', wall2='#B8966A', window=False, beams=False), {
        'r2-amb-1': (barn_door, 'wall'), 'r2-amb-2': (sacks, 'drop'), 'r2-amb-3': (barn_roof, 'drop'), 'r2-amb-4': (nazarlik, 'swing')}, None),
    'oba': (S_out(ground=('grass', '#7FAE4E', '#4F7E2E', '#B9D27A'), back='hills'), {
        'r3-oba-1': (tent, 'drop'), 'r3-oba-2': (felts, 'floor'), 'r3-oba-3': (tent_kilim, 'wall'), 'r3-oba-4': (cradle, 'swing')}, None),
    'ahir': (S_in(floor=('earth', '#A88A5E', '#7F6640', '#C2A574'), wall='#C2A47A', wall2='#AE9068', window=False, beams=True, corner=False), {
        'r3-ahi-1': (ahir_door, 'wall'), 'r3-ahi-2': (feeders, 'drop'), 'r3-ahi-3': (hay, 'drop'), 'r3-ahi-4': (sheep, 'pop')}, None),
    'ocak': (S_out(ground=('grass', '#86B055', '#5A8636', '#C2D88A'), back='hills'), {
        'r3-oca-1': (hearth_stones, 'glow'), 'r3-oca-2': (sac, 'drop'), 'r3-oca-3': (churn, 'drop'), 'r3-oca-4': (kazan, 'glow')}, None),
    'cayir': (S_out(ground=('grass', '#8DBB58', '#5E8A36', '#D2E08A'), back='hills'), {
        'r3-cay-1': (fences, 'drop'), 'r3-cay-2': (wildflowers, 'pop'), 'r3-cay-3': (swing, 'swing'), 'r3-cay-4': (flag, 'swing')}, None),
    'kaynak': (S_out(ground=('grass', '#7FAE4E', '#4F7E2E', '#B9D27A'), back='hills'), {
        'r3-kay-1': (spring, 'floor'), 'r3-kay-2': (yalak, 'drop'), 'r3-kay-3': (stone_bridge, 'drop'), 'r3-kay-4': (wish_tree, 'swing')}, None),
    'hayat': (S_in(floor=('tiles', '#B9A78A', '#D9CCB4', '#8E5C34'), wall='#F1E4CC', wall2='#E4D3B4'), {
        'r4-hay-1': (swept, 'floor'), 'r4-hay-2': (stairs, 'drop'), 'r4-hay-3': (columns, 'drop'), 'r4-hay-4': (bird_cage, 'swing')}, None),
    'basoda': (S_in(floor=('planks', '#A8703F', '#6E4628', '#C99460'), wall='#F3E6CF', wall2='#E6D2B0', niche=False, corner=False), {
        'r4-bas-1': (ceiling_rosette, 'wall'), 'r4-bas-2': (yukluk, 'drop'), 'r4-bas-3': (big_carpet, 'floor'), 'r4-bas-4': (hood, 'glow')}, None),
    'selamlik': (S_in(floor=('planks', '#9A6238', '#5E3A20', '#B8804C'), wall='#EFE0C4', wall2='#E0CCA8', window=True), {
        'r4-sel-1': (sedirs, 'drop'), 'r4-sel-2': (lamps, 'glow'), 'r4-sel-3': (coffee_set, 'pop'), 'r4-sel-4': (wall_rug, 'wall')}, None),
    'kapi': (S_out(ground=('stone', '#C9BBA3', '#9C8D78', '#D8CBB6'), back='hills', backwall=('#E6D6BA', 'stone'), trees=False), {
        'r4-kap-1': (knocker, 'pop'), 'r4-kap-2': (arched_door, 'wall'), 'r4-kap-3': (sign, 'swing'), 'r4-kap-4': (lanterns, 'glow')}, None),
    'havuz': (S_out(ground=('grass', '#8DBB58', '#5E8A36', '#D2E08A'), back='hills', backwall=('#E6D6BA', 'brick')), {
        'r4-hav-1': (pool_clean, 'drop'), 'r4-hav-2': (jet, 'glow'), 'r4-hav-3': (roses, 'pop'), 'r4-hav-4': (kilim_expo, 'drop')}, None),
    'cesme': (S_out(ground=('stone', '#D8CBB6', '#9C8D78', '#C9BBA3'), back='hills'), {
        'r5-ces-1': (fountain_body, 'drop'), 'r5-ces-2': (fountain_spouts, 'glow'), 'r5-ces-3': (fountain_trough, 'drop'), 'r5-ces-4': (plane_bench, 'drop')},
        village_fixed_tree),
    'firin': (S_out(ground=('earth', '#C9B48A', '#A8916A', '#DCCCA6'), back='hills'), {
        'r5-fir-1': (dome_oven, 'drop'), 'r5-fir-2': (logs, 'pop'), 'r5-fir-3': (bread_table, 'drop'), 'r5-fir-4': (oven_fire, 'glow')}, None),
    'degirmen': (S_out(ground=('grass', '#8DBB58', '#5E8A36', '#D2E08A'), back='hills', trees=False), {
        'r5-deg-1': (mill_channel, 'floor'), 'r5-deg-2': (mill_wheel, 'swing'), 'r5-deg-3': (millstone, 'drop'), 'r5-deg-4': (flour_sacks, 'pop')},
        mill_house),
    'kahve': (S_out(ground=('earth', '#C9B48A', '#A8916A', '#DCCCA6'), back='hills'), {
        'r5-kah-1': (coffee_pergola, 'drop'), 'r5-kah-2': (straw_chairs, 'pop'), 'r5-kah-3': (cezve_stove, 'glow'), 'r5-kah-4': (tavla_table, 'drop')}, None),
    'pazar': (S_out(ground=('earth', '#D9C29A', '#B9A27A', '#E8D6B2'), back='hills'), {
        'r5-paz-1': (market_stalls, 'drop'), 'r5-paz-2': (market_awnings, 'swing'), 'r5-paz-3': (fruit_baskets, 'pop'), 'r5-paz-4': (kilim_stand, 'drop')}, None),
    'dugun': (S_out(ground=('grass', '#8DBB58', '#5E8A36', '#D2E08A'), back='hills'), {
        'r5-dug-1': (square_swept, 'floor'), 'r5-dug-2': (flags_lanterns, 'swing'), 'r5-dug-3': (drum_zurna, 'pop'), 'r5-dug-4': (bride_kilim, 'floor')}, None),
    # ---- Kapadokya ----
    'peri': (S_out(ground=('earth', '#E2C49C', '#C9A67A', '#EED7B4'), back='peri', edge='#B88A5E', trees=False), {
        'r6-per-1': (peri_path, 'floor'), 'r6-per-2': (peri_house, 'drop'), 'r6-per-3': (rock_stairs, 'drop'), 'r6-per-4': (peri_lamps, 'glow')}, None),
    'magara': (S_in(wall='#EBCFA8', wall2='#DDB98E', floor=('stone', '#D9BE98', '#B89A74', '#E8D2B0'), trim='#B8946A', window=False, beams=False, corner=False), {
        'r6-mag-1': (cave_niches, 'wall'), 'r6-mag-2': (tandir, 'glow'), 'r6-mag-3': (cave_bench, 'drop'), 'r6-mag-4': (cave_lamps, 'glow')}, cave_fixed),
    'comlek': (S_out(ground=('earth', '#D9A27A', '#B87A52', '#E8BE98'), back='peri', edge='#9A5E3A', trees=False), {
        'r6-com-1': (potter_wheel, 'drop'), 'r6-com-2': (red_clay, 'pop'), 'r6-com-3': (jug_shelf, 'drop'), 'r6-com-4': (pottery_kiln, 'glow')}, None),
    'guvercin': (S_out(ground=('earth', '#E2C49C', '#C9A67A', '#EED7B4'), back='peri', edge='#B88A5E', trees=False), {
        'r6-guv-1': (dove_rock, 'drop'), 'r6-guv-2': (dove_paint, 'wall'), 'r6-guv-3': (pigeons, 'pop'), 'r6-guv-4': (dove_vines, 'pop')}, None),
    'balon': (S_out(ground=('earth', '#E8CCA4', '#CDAA80', '#F2DCBA'), back='peri', edge='#B88A5E', trees=False, balloons=True), {
        'r6-bal-1': (terrace, 'floor'), 'r6-bal-2': (terrace_cushions, 'pop'), 'r6-bal-3': (tea_samovar, 'glow'), 'r6-bal-4': (big_balloon, 'swing')}, None),
}

# Çizim sırası: meta 'depth' küçük olan önce çizilir. Varsayılan = kutunun alt kenarı; bu eşyalar sabitlenir.
BASE_LAYER = {'r1-avl-1', 'r2-yol-1', 'r2-sek-1', 'r3-oba-2', 'r3-kay-1', 'r4-hay-1', 'r4-bas-3', 'r4-hav-1',
              'r5-deg-1', 'r5-dug-1', 'r5-dug-4', 'r6-per-1', 'r6-bal-1'}
DEPTH_OVERRIDE = {
    'r4-kap-1': 0.99,   # tokmak kapı kanadının üstünde
    'r4-kap-3': 0.98,   # tabela kemerin üstünde
    'r4-kap-4': 0.97,   # fenerler duvarda, kapının önünde değil
    'r1-oda-2': 0.6,    # perde pencere çerçevesinin üstünde
    'r2-sek-3': 0.95,   # tente minderlerin üstünde (arka yarı)
    'r4-bas-1': 0.05,   # tavan kornişi duvar kabuğu gibi en arkada
    'r5-ces-2': 0.97,   # su lülelerden yalağa düşer (yalağın üstünde)
    'r5-fir-4': 0.96,   # ateş fırın ağzında + ekmek tepsisi
    'r5-deg-2': 0.95,   # çark değirmen yüzünde, arkın üstünde
    'r5-kah-1': 0.98,   # çardak sandalyelerin üstünde
    'r5-paz-3': 0.93,   # sepetler tezgâhların üstünde
    'r5-paz-2': 0.97,   # gölgelikler en üstte
    'r5-dug-2': 0.2,    # bayrak dizisi arka kenarda
    'r6-guv-2': 0.9,    # boya bantları kayanın üstünde
    'r6-bal-2': 0.5,    # minderler terasın üstünde
    'r6-bal-3': 0.6,    # semaver terasın üstünde
}

# Stil sayısı (Home.cs ile aynı sıra)
STYLES = {'r2-pek-3': 3, 'r1-oda-2': 3, 'r1-mut-3': 3, 'r1-avl-4': 3, 'r1-tez-3': 3, 'r1-bah-1': 3, 'r2-yol-3': 3, 'r2-bag-4': 3,
          'r2-sek-2': 3, 'r2-amb-4': 3, 'r3-oba-2': 3, 'r3-ahi-4': 3, 'r3-cay-2': 3, 'r3-kay-4': 3, 'r4-hay-3': 3,
          'r4-bas-3': 3, 'r4-sel-3': 3, 'r4-kap-3': 3, 'r4-hav-3': 3,
          'r5-ces-4': 3, 'r5-fir-4': 3, 'r5-deg-4': 3, 'r5-kah-4': 3, 'r5-paz-2': 3, 'r5-dug-4': 3,
          'r6-per-4': 3, 'r6-mag-3': 3, 'r6-com-3': 3, 'r6-guv-4': 3, 'r6-bal-4': 3}


# =====================================================================================
# Işık / malzeme son işlemi
# =====================================================================================

def grade(img, old, indoor):
    w, h = img.size
    rgb = img.convert('RGB')
    a = img.split()[3]
    # sıcak anahtar ışık (sol üst) + yumuşak AO (alt köşeler)
    key = Image.new('L', (w, h), 0)
    ImageDraw.Draw(key).ellipse([-w * 0.3, -h * 0.25, w * 0.75, h * 0.8], fill=255)
    key = key.filter(ImageFilter.GaussianBlur(160))
    warm = (255, 214, 150) if not old else (210, 205, 195)
    rgb = Image.composite(ImageChops.screen(rgb, Image.new('RGB', (w, h), tuple(int(c * 0.28) for c in warm))), rgb, key)
    # bloom
    hi = rgb.convert('L').point(lambda v: 0 if v < 220 else (v - 220) * 7)
    glow = Image.composite(rgb, Image.new('RGB', (w, h)), hi).filter(ImageFilter.GaussianBlur(10))
    rgb = ImageChops.screen(rgb, ImageEnhance.Brightness(glow).enhance(0.5))
    if old:
        rgb = ImageEnhance.Color(rgb).enhance(0.75)
        rgb = ImageEnhance.Brightness(rgb).enhance(0.96)
    else:
        rgb = ImageEnhance.Color(rgb).enhance(1.08)
    rgb = ImageEnhance.Contrast(rgb).enhance(1.05)
    rnd = Image.effect_noise((w, h), 14).point(lambda v: 128 + (v - 128) // 4)
    rgb = ImageChops.overlay(rgb, Image.merge('RGB', [rnd] * 3))
    out = rgb.convert('RGBA')
    out.putalpha(a)
    return out


def backdrop(old):
    w = h = RENDER
    g = Image.new('RGB', (w, h))
    top, bot = ((250, 238, 214), (232, 206, 166)) if not old else ((226, 222, 214), (200, 194, 184))
    for y in range(h):
        t = y / h
        g.paste(tuple(int(a + (b - a) * t) for a, b in zip(top, bot)), (0, y, w, y + 1))
    glow = Image.new('L', (w, h), 0)
    ImageDraw.Draw(glow).ellipse([w * 0.1, h * 0.05, w * 0.9, h * 0.75], fill=90)
    glow = glow.filter(ImageFilter.GaussianBlur(120))
    g = Image.composite(Image.new('RGB', (w, h), (255, 248, 230)), g, glow)
    return g.convert('RGBA')


def ao_layer(img):
    """Eşya katmanı için temas gölgesi: alfadan türetilmiş yumuşak koyu hale (zemine oturma hissi)."""
    a = img.split()[3]
    sh = a.filter(ImageFilter.GaussianBlur(10)).point(lambda v: int(v * 0.35))
    shadow = Image.new('RGBA', img.size, (40, 20, 8, 0))
    shadow.putalpha(sh)
    base = Image.new('RGBA', img.size, (0, 0, 0, 0))
    base.alpha_composite(shadow, (6, 10))
    base.alpha_composite(img)
    return base


def build(key):
    shell, tasks, fixed = AREAS[key]
    if key in LIFE:
        fixed = with_life(key, fixed)
    d = os.path.join(OUT, key)
    os.makedirs(d, exist_ok=True)
    indoor = True
    meta = {'objects': {}}
    for old in (False, True):
        cx = Ctx(old=old)
        shell(cx)
        if fixed:
            fixed(cx)
        indoor = 'wallL' in ''.join(cx.body) or True
        img = grade(render(cx), old, True)
        bg = backdrop(old)
        bg.alpha_composite(img)
        img = bg
        img.convert('RGB').save(os.path.join(d, f'base_{"old" if old else "new"}.jpg'), quality=88, optimize=True)
    for tid, (fn, anim) in tasks.items():
        variants = STYLES.get(tid, 1)
        box = None
        for si in range(variants):
            cx = Ctx(old=False)
            fn(cx, si)
            img = render(cx)
            bb = img.split()[3].getbbox() or (0, 0, 1, 1)
            pad = 14
            bb = (max(0, bb[0] - pad), max(0, bb[1] - pad), min(RENDER, bb[2] + pad), min(RENDER, bb[3] + pad))
            box = box or bb
            img = ao_layer(grade(img, False, True))
            img.crop(box).save(os.path.join(d, f'{tid}{"_" + str(si) if variants > 1 else ""}.png'), optimize=True)
        x0, y0, x1, y1 = box
        depth = y1 / RENDER
        if tid in BASE_LAYER:
            depth = 0.001 * (1 + list(tasks).index(tid))
        depth = DEPTH_OVERRIDE.get(tid, depth)
        meta['objects'][tid] = {
            'x': x0 / RENDER, 'y': 1 - y1 / RENDER, 'w': (x1 - x0) / RENDER, 'h': (y1 - y0) / RENDER,
            'depth': depth, 'anim': anim, 'styles': variants,
        }
    sections = {}
    if key in KAP_BONUS:
        sections['bonus'] = KAP_BONUS[key]
    if key in ('cesme', 'firin', 'degirmen', 'kahve', 'pazar', 'dugun'):
        sections.update(VILLAGE_LV)
    for sec, items in sections.items():
        meta.setdefault(sec, {})
        for bid, fn in items.items():
            cx = Ctx(old=False)
            fn(cx)
            img = render(cx)
            bb = img.split()[3].getbbox() or (0, 0, 1, 1)
            pad = 14
            bb = (max(0, bb[0] - pad), max(0, bb[1] - pad), min(RENDER, bb[2] + pad), min(RENDER, bb[3] + pad))
            img = ao_layer(grade(img, False, True))
            img.crop(bb).save(os.path.join(d, f'{bid}.png'), optimize=True)
            x0, y0, x1, y1 = bb
            meta[sec][bid] = {'x': x0 / RENDER, 'y': 1 - y1 / RENDER, 'w': (x1 - x0) / RENDER, 'h': (y1 - y0) / RENDER,
                              'depth': y1 / RENDER, 'anim': 'pop', 'styles': 1}
    with open(os.path.join(d, 'meta.json'), 'w') as f:
        json.dump(meta, f, indent=1)
    print('ok', key)


if __name__ == '__main__':
    import sys
    keys = sys.argv[1:] or list(AREAS.keys())
    for k in keys:
        build(k)
