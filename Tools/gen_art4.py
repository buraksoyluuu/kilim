"""Kilim UI v4 varlıkları: 2.5D kabartmalı parça/hücre, oyma ahşap tezgâh, harita düğümleri, parıltı, kurdele.
Gri tonlu (Unity'de renkle çarpılan) sprite'lar beyaz-yoğun üretilir ki renk canlı kalsın.
Çalıştır: python3 Tools/gen_art4.py"""
import os, math, random
from PIL import Image, ImageDraw, ImageFilter, ImageChops

ART = os.path.join(os.path.dirname(__file__), '..', 'Unity/Kilim/Assets/Kilim/Resources/art')
SS = 4  # süper örnekleme


def P(n): return os.path.join(ART, n + '.png')


def rmask(w, h, r, inset=0):
    m = Image.new('L', (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle([inset, inset, w - 1 - inset, h - 1 - inset], r, fill=255)
    return m


def vgrad(w, h, stops):
    """stops: [(t, v)] 0..1 → gri"""
    g = Image.new('L', (1, h))
    for y in range(h):
        t = y / max(1, h - 1)
        for i in range(len(stops) - 1):
            t0, v0 = stops[i]; t1, v1 = stops[i + 1]
            if t0 <= t <= t1:
                k = (t - t0) / max(1e-6, t1 - t0)
                g.putpixel((0, y), int(v0 + (v1 - v0) * k)); break
    return g.resize((w, h))


def weave_tex(w, h, cell, lo, hi, seed=3):
    """Kilim dokuma: yatay atkı ilmekleri, satır satır kaydırılmış."""
    random.seed(seed)
    t = Image.new('L', (w, h), (lo + hi) // 2)
    d = ImageDraw.Draw(t)
    rh = cell
    for row in range(h // rh + 2):
        off = (row % 2) * cell
        for col in range(-1, w // (cell * 2) + 2):
            x = col * cell * 2 + off
            y = row * rh
            v = hi - random.randint(0, (hi - lo) // 3)
            d.rounded_rectangle([x + 1, y + 1, x + cell * 2 - 2, y + rh - 2], rh // 2, fill=v)
    return t.filter(ImageFilter.GaussianBlur(cell * 0.06))


def save(img, n, size):
    img.resize((size, size) if isinstance(size, int) else size, Image.LANCZOS).save(P(n))
    print('ok', n)


def raised_tile(n=192, r=34):
    N = n * SS; R = r * SS
    shape = rmask(N, N, R)
    lip = int(N * 0.07)
    # gövde (alt dudak için biraz yukarıda)
    body = rmask(N, N - lip, R)
    base = Image.new('L', (N, N), 0)
    # alt dudak: koyu
    base.paste(118, (0, 0), shape)
    face = vgrad(N, N - lip, [(0, 250), (0.12, 236), (0.7, 214), (1, 196)])
    tex = weave_tex(N, N - lip, int(N / 12), 140, 250)
    face = ImageChops.multiply(face, tex.point(lambda v: 120 + v * 135 // 255))
    base.paste(face, (0, 0), body)
    # iç kabartma halkası (kenara yakın aydınlık, sonra hafif koyu)
    ring = rmask(N, N - lip, R, inset=int(N * 0.045)).filter(ImageFilter.GaussianBlur(N * 0.02))
    edge = ImageChops.subtract(body, ring)
    hl = Image.new('L', (N, N - lip), 255)
    top = vgrad(N, N - lip, [(0, 255), (0.5, 120), (1, 0)])
    base.paste(hl, (0, 0), ImageChops.multiply(edge, top))
    # parlak yansıma: sol üst elips
    gl = Image.new('L', (N, N), 0)
    ImageDraw.Draw(gl).ellipse([int(N * .10), int(N * .06), int(N * .62), int(N * .34)], fill=200)
    gl = gl.filter(ImageFilter.GaussianBlur(N * .05))
    base = Image.composite(Image.new('L', (N, N), 255), base, ImageChops.multiply(gl, shape))
    out = Image.merge('RGBA', (base, base, base, shape))
    save(out, 'weave', n)


def socket_tile(n=192, r=30):
    N = n * SS; R = r * SS
    shape = rmask(N, N, R)
    face = vgrad(N, N, [(0, 206), (0.18, 232), (1, 246)])
    tex = weave_tex(N, N, int(N / 11), 205, 245, seed=7)
    face = ImageChops.multiply(face, tex.point(lambda v: 190 + v * 65 // 255))
    # iç gölge (üstten)
    inner = rmask(N, N, R, inset=int(N * 0.05)).filter(ImageFilter.GaussianBlur(N * 0.04))
    shade = ImageChops.invert(inner)
    shade = ImageChops.multiply(shade, vgrad(N, N, [(0, 255), (0.6, 110), (1, 30)]))
    face = ImageChops.subtract(face, shade.point(lambda v: v * 55 // 255))
    # alt kenar ışığı
    rim = ImageChops.subtract(shape, rmask(N, N, R, inset=int(N * 0.02)).transform((N, N), Image.AFFINE, (1, 0, 0, 0, 1, int(N * 0.02))))
    face = Image.composite(Image.new('L', (N, N), 255), face, rim.point(lambda v: v * 0.6))
    out = Image.merge('RGBA', (face, face, face, shape))
    save(out, 'weave_flat', n)


def wood_frame(n=256, r=46):
    N = n * SS; R = r * SS
    random.seed(11)
    shape = rmask(N, N, R)
    # ahşap damar
    wood = Image.new('RGB', (N, N))
    px = wood.load()
    for y in range(N):
        for x in range(0, N):
            g = math.sin((x * 0.012 + math.sin(y * 0.004) * 3.0)) * 0.5 + 0.5
            g2 = math.sin(x * 0.07 + y * 0.002) * 0.5 + 0.5
            k = 0.78 + 0.16 * g + 0.06 * g2
            px[x, y] = (int(150 * k), int(92 * k), int(52 * k))
    # dış kabartma
    hl = vgrad(N, N, [(0, 90), (0.1, 30), (0.9, 0), (1, 0)])
    sh = vgrad(N, N, [(0, 0), (0.85, 0), (1, 120)])
    wood = Image.composite(Image.new('RGB', (N, N), (255, 226, 180)), wood, ImageChops.multiply(hl, shape).point(lambda v: v * 0.8))
    wood = Image.composite(Image.new('RGB', (N, N), (40, 20, 8)), wood, sh)
    d = ImageDraw.Draw(wood)
    # altın kakma çizgisi
    ins = int(N * 0.115)
    d.rounded_rectangle([ins, ins, N - ins, N - ins], int(R * .75), outline=(222, 176, 82), width=int(N * 0.012))
    # kilim dişleri (köşe kakmaları)
    for cx, cy in [(ins, ins), (N - ins, ins), (ins, N - ins), (N - ins, N - ins)]:
        s = int(N * .035)
        d.polygon([(cx, cy - s), (cx + s, cy), (cx, cy + s), (cx - s, cy)], fill=(178, 58, 46), outline=(232, 190, 96))
    # iç çukur
    well_in = int(N * 0.15)
    well = rmask(N, N, int(R * .6), inset=well_in)
    wcol = Image.new('RGB', (N, N), (74, 48, 34))
    wood.paste(wcol, (0, 0), well)
    inner = rmask(N, N, int(R * .6), inset=well_in + int(N * .04)).filter(ImageFilter.GaussianBlur(N * .03))
    ish = ImageChops.subtract(well, inner)
    ish = ImageChops.multiply(ish, vgrad(N, N, [(0, 255), (1, 120)]))
    wood = Image.composite(Image.new('RGB', (N, N), (28, 16, 10)), wood, ish.point(lambda v: v * 0.85))
    out = wood.convert('RGBA'); out.putalpha(shape)
    save(out, 'frame_wood', n)


def node(n=176):
    """Harita düğümü (gri, renkle çarpılır): kabartmalı madalyon."""
    N = n * SS
    m = Image.new('L', (N, N), 0)
    ImageDraw.Draw(m).ellipse([0, 0, N - 1, N - 1], fill=255)
    base = Image.new('L', (N, N), 120)
    face = Image.new('L', (N, N), 0)
    lip = int(N * .07)
    ImageDraw.Draw(face).ellipse([0, 0, N - 1, N - 1 - lip], fill=255)
    g = vgrad(N, N, [(0, 255), (0.5, 228), (1, 196)])
    base.paste(g, (0, 0), face)
    ring = Image.new('L', (N, N), 0)
    ImageDraw.Draw(ring).ellipse([int(N * .09), int(N * .08), int(N * .91), int(N * .84)], outline=255, width=int(N * .035))
    base = Image.composite(Image.new('L', (N, N), 255), base, ring.filter(ImageFilter.GaussianBlur(N * .006)))
    gl = Image.new('L', (N, N), 0)
    ImageDraw.Draw(gl).ellipse([int(N * .2), int(N * .1), int(N * .7), int(N * .38)], fill=140)
    base = Image.composite(Image.new('L', (N, N), 255), base, gl.filter(ImageFilter.GaussianBlur(N * .05)))
    out = Image.merge('RGBA', (base, base, base, m))
    save(out, 'map_node', n)


def radial(name, n, inner, outer, power=1.6):
    a = Image.new('L', (n, n))
    c = (n - 1) / 2
    for y in range(n):
        for x in range(n):
            d = math.hypot(x - c, y - c) / c
            v = 0 if d >= 1 else (1 - d) ** power
            a.putpixel((x, y), int(255 * v))
    w = Image.new('L', (n, n), 255)
    Image.merge('RGBA', (w, w, w, a)).save(P(name)); print('ok', name)


def sparkle(n=96):
    N = n * SS
    a = Image.new('L', (N, N), 0)
    d = ImageDraw.Draw(a)
    c = N / 2
    for ang in (0, 90):
        r = math.radians(ang)
        pts = []
        for k, rad in [(0, c), (45, c * .16), (90, c), (135, c * .16), (180, c), (225, c * .16), (270, c), (315, c * .16)]:
            t = math.radians(k) + r
            pts.append((c + math.cos(t) * rad, c + math.sin(t) * rad))
        d.polygon(pts, fill=255)
    a = a.filter(ImageFilter.GaussianBlur(N * .01))
    w = Image.new('L', (N, N), 255)
    save(Image.merge('RGBA', (w, w, w, a)), 'sparkle', n)


def shine(w=160, h=64):
    a = Image.new('L', (w, h))
    for x in range(w):
        t = abs(x / (w - 1) - .5) * 2
        v = int(255 * max(0, 1 - t) ** 2 * .75)
        for y in range(h): a.putpixel((x, y), v)
    wh = Image.new('L', (w, h), 255)
    Image.merge('RGBA', (wh, wh, wh, a)).save(P('shine')); print('ok shine')


def ribbon(n=256, h=128):
    """Sezon kurdelesi (gri, renkle çarpılır; 9-dilim)."""
    W = n * SS; H = h * SS
    m = Image.new('L', (W, H), 0)
    d = ImageDraw.Draw(m)
    notch = int(H * .32)
    d.polygon([(0, 0), (W, 0), (W - notch, H // 2), (W, H), (0, H), (notch, H // 2)], fill=255)
    g = vgrad(W, H, [(0, 255), (0.45, 232), (0.55, 214), (1, 196)])
    st = ImageDraw.Draw(g)
    y1, y2 = int(H * .14), int(H * .86)
    for y in (y1, y2):
        for x in range(notch, W - notch, int(H * .12)):
            st.line([(x, y), (x + int(H * .06), y)], fill=255, width=int(H * .025))
    out = Image.merge('RGBA', (g, g, g, m))
    out.resize((n, h), Image.LANCZOS).save(P('ribbon')); print('ok ribbon')


def medallion(n=200):
    """Bölge dönüm noktası: renkli kilim göbeği (renkli, çarpılmaz)."""
    N = n * SS
    img = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = N / 2

    def dia(r, fill, outline=None, w=0):
        d.polygon([(c, c - r), (c + r, c), (c, c + r), (c - r, c)], fill=fill, outline=outline, width=w)
    dia(c * .98, (92, 52, 30, 255))
    dia(c * .9, (178, 58, 46, 255), (234, 190, 96, 255), int(N * .02))
    dia(c * .62, (38, 56, 95, 255), (255, 248, 236, 255), int(N * .018))
    dia(c * .36, (217, 164, 65, 255))
    dia(c * .14, (255, 248, 236, 255))
    for k in range(4):
        t = math.radians(90 * k)
        x, y = c + math.cos(t) * c * .76, c + math.sin(t) * c * .76
        s = N * .05
        d.polygon([(x, y - s), (x + s, y), (x, y + s), (x - s, y)], fill=(255, 248, 236, 255))
    sh = Image.new('L', (N, N), 0)
    ImageDraw.Draw(sh).polygon([(c, c * .06), (c * 1.94, c), (c, c * 1.94), (c * .06, c)], fill=110)
    gl = Image.new('RGBA', (N, N), (255, 255, 255, 0))
    ImageDraw.Draw(gl).ellipse([int(N * .25), int(N * .14), int(N * .62), int(N * .38)], fill=(255, 255, 255, 90))
    img = Image.alpha_composite(img, gl.filter(ImageFilter.GaussianBlur(N * .04)))
    save(img, 'medallion', n)


if __name__ == '__main__':
    raised_tile(); socket_tile(); wood_frame(); node()
    radial('glow', 128, 255, 0, 1.8); sparkle(); shine(); ribbon(); medallion()


def gloss(n=128, r=34):
    """Buton parlaklığı: üst yarıda yumuşak beyaz, 9-dilim (Art.Gloss)."""
    N = n * SS
    m = rmask(N, N, r * SS, inset=int(N * .04))
    a = vgrad(N, N, [(0, 120), (0.45, 40), (0.55, 0), (1, 0)])
    a = ImageChops.multiply(a, m)
    w = Image.new('L', (N, N), 255)
    save(Image.merge('RGBA', (w, w, w, a)), 'gloss', n)


if __name__ == '__main__':
    gloss()


def knot(n=128):
    """Düğüm karo işareti: iki ilmeğin çaprazlandığı altın düğüm (renkli)."""
    N = n * SS
    img = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    w = int(N * .11)
    gold, dark = (234, 190, 96, 255), (120, 74, 30, 255)
    for (box, col, ww) in [((int(N*.12), int(N*.22), int(N*.62), int(N*.78)), dark, w + int(N*.04)),
                           ((int(N*.38), int(N*.22), int(N*.88), int(N*.78)), dark, w + int(N*.04)),
                           ((int(N*.12), int(N*.22), int(N*.62), int(N*.78)), gold, w),
                           ((int(N*.38), int(N*.22), int(N*.88), int(N*.78)), gold, w)]:
        d.ellipse(box, outline=col, width=ww)
    # üstten geçen bağ
    d.line([(int(N*.5), int(N*.06)), (int(N*.5), int(N*.94))], fill=dark, width=w + int(N*.04))
    d.line([(int(N*.5), int(N*.06)), (int(N*.5), int(N*.94))], fill=(255, 226, 150, 255), width=w)
    save(img.filter(ImageFilter.GaussianBlur(N * .004)), 'knot', n)


if __name__ == '__main__':
    knot()
