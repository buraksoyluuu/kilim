"""Kilim Tezgâhı desenleri: her kilim (Core/Runtime/Village.cs Loom.Kilims) için 3 renk turu.
Çıktı: Unity/Kilim/Assets/Kilim/Resources/art/kilims/{id}_{tur}.png (dikey, 384x576).
Tezgâh ekranı görseli aşama aşama aşağıdan yukarı açar (dokuma gibi).
Çalıştır: python3 Tools/gen_kilims.py  (rsvg-convert gerekir)
"""
import os, subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'art', 'kilims')
W, H = 384, 576

PALETTES = [
    # zemin, ana motif, ikinci, vurgu, kenar
    ['#B23A2E', '#F2E6CF', '#26385F', '#D9A23A', '#6E1F1A'],
    ['#26385F', '#E8D7B0', '#B23A2E', '#7FA04A', '#16203A'],
    ['#6B7A2E', '#F4EBD6', '#8A2E3E', '#D9A23A', '#3E4818'],
]

# Motifler birim karede (0..1) çokgenler: [(renk indeksi, noktalar)]
def diamond(cx, cy, rx, ry):
    return [(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)]

MOTIFS = {
    'elibelinde': [(1, [(.5, .05), (.62, .25), (.85, .2), (.75, .45), (.95, .5), (.75, .55), (.85, .8), (.62, .75), (.5, .95), (.38, .75), (.15, .8), (.25, .55), (.05, .5), (.25, .45), (.15, .2), (.38, .25)]), (2, diamond(.5, .5, .16, .2))],
    'kocboynuzu': [(1, [(.2, .9), (.2, .45), (.05, .3), (.15, .1), (.3, .3), (.4, .5), (.5, .45), (.6, .5), (.7, .3), (.85, .1), (.95, .3), (.8, .45), (.8, .9), (.65, .9), (.65, .6), (.35, .6), (.35, .9)]), (3, diamond(.5, .75, .08, .1))],
    'goz': [(1, diamond(.5, .5, .45, .45)), (0, diamond(.5, .5, .3, .3)), (2, diamond(.5, .5, .16, .16)), (3, diamond(.5, .5, .06, .06))],
    'pitrak': [(1, [(.5, .02), (.58, .3), (.98, .5), (.58, .7), (.5, .98), (.42, .7), (.02, .5), (.42, .3)]), (2, diamond(.5, .5, .12, .12))],
    'yildiz': [(1, [(.5, .02), (.62, .35), (.98, .38), (.7, .6), (.8, .96), (.5, .76), (.2, .96), (.3, .6), (.02, .38), (.38, .35)]), (3, diamond(.5, .55, .1, .12))],
    'hayatagaci': [(1, [(.46, .95), (.46, .1), (.54, .1), (.54, .95)]), (2, [(.5, .1), (.85, .35), (.5, .3), (.15, .35)]), (2, [(.5, .38), (.8, .6), (.5, .55), (.2, .6)]), (2, [(.5, .62), (.75, .82), (.5, .78), (.25, .82)])],
    'suyolu': [(1, [(0, .4), (.25, .2), (.5, .4), (.75, .2), (1, .4), (1, .55), (.75, .35), (.5, .55), (.25, .35), (0, .55)]), (2, [(0, .75), (.25, .55), (.5, .75), (.75, .55), (1, .75), (1, .9), (.75, .7), (.5, .9), (.25, .7), (0, .9)])],
    'kurtizi': [(1, diamond(.5, .55, .18, .22)), (1, diamond(.25, .25, .1, .12)), (1, diamond(.5, .15, .1, .12)), (1, diamond(.75, .25, .1, .12)), (3, diamond(.5, .55, .07, .08))],
    'akrep': [(1, [(.5, .05), (.58, .25), (.58, .7), (.8, .55), (.9, .7), (.6, .9), (.4, .9), (.1, .7), (.2, .55), (.42, .7), (.42, .25)]), (2, diamond(.5, .2, .06, .08))],
    'muska': [(1, [(.5, .05), (.9, .6), (.9, .95), (.1, .95), (.1, .6)]), (2, [(.5, .3), (.72, .62), (.72, .8), (.28, .8), (.28, .62)]), (3, diamond(.5, .65, .07, .08))],
    'sacbagi': [(1, [(.1, .1), (.3, .1), (.5, .4), (.7, .1), (.9, .1), (.6, .5), (.9, .9), (.7, .9), (.5, .6), (.3, .9), (.1, .9), (.4, .5)]), (3, diamond(.5, .5, .06, .08))],
    'bukagi': [(1, [(.1, .3), (.45, .3), (.45, .1), (.55, .1), (.55, .3), (.9, .3), (.9, .45), (.1, .45)]), (2, [(.1, .55), (.9, .55), (.9, .7), (.55, .7), (.55, .9), (.45, .9), (.45, .7), (.1, .7)])],
}
ORDER = ['elibelinde', 'kocboynuzu', 'goz', 'pitrak', 'yildiz', 'hayatagaci', 'suyolu', 'kurtizi', 'akrep', 'muska', 'sacbagi', 'bukagi']


def poly(pts, ox, oy, sw, sh, fill):
    return '<polygon points="' + ' '.join(f'{ox + x * sw:.1f},{oy + y * sh:.1f}' for x, y in pts) + f'" fill="{fill}"/>'


def svg(motif, pal):
    bg, a, b, c, edge = pal
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}">']
    out.append(f'<rect width="{W}" height="{H}" fill="{edge}"/>')
    m = 22
    out.append(f'<rect x="{m}" y="{m}" width="{W - 2 * m}" height="{H - 2 * m}" fill="{bg}"/>')
    # kenar suyu: küçük baklavalar
    for k in range(0, W, 24):
        out.append(poly(diamond(.5, .5, .45, .45), k, 2, 24, 18, c))
        out.append(poly(diamond(.5, .5, .45, .45), k, H - 20, 24, 18, c))
    for k in range(0, H, 24):
        out.append(poly(diamond(.5, .5, .45, .45), 2, k, 18, 24, c))
        out.append(poly(diamond(.5, .5, .45, .45), W - 20, k, 18, 24, c))
    # iç bordür
    out.append(f'<rect x="{m + 12}" y="{m + 12}" width="{W - 2 * m - 24}" height="{H - 2 * m - 24}" fill="none" stroke="{a}" stroke-width="6"/>')
    # göbek: 3 sıra motif (orta büyük, üst/alt küçük çift)
    cols = [bg, a, b, c]
    cw = W - 2 * m - 60
    rows = [(H * 0.17, 2, 0.42), (H * 0.5, 1, 0.62), (H * 0.83, 2, 0.42)]
    for cy, n, scale in rows:
        size = cw * scale
        for i in range(n):
            cxm = W / 2 + (i - (n - 1) / 2) * (cw / n)
            ox, oy = cxm - size / 2, cy - size / 2
            for ci, pts in MOTIFS[motif]:
                out.append(poly(pts, ox, oy, size, size, cols[ci]))
    # saçak
    for k in range(10, W - 10, 12):
        out.append(f'<line x1="{k}" y1="0" x2="{k}" y2="-1" stroke="{a}"/>')
    out.append('</svg>')
    return ''.join(out)


def main():
    os.makedirs(OUT, exist_ok=True)
    for mid in ORDER:
        for r, pal in enumerate(PALETTES):
            path = os.path.join(OUT, f'{mid}_{r}.png')
            subprocess.run(['rsvg-convert', '-o', path], input=svg(mid, pal).encode(), check=True)
    print('kilim:', len(ORDER) * len(PALETTES))


if __name__ == '__main__':
    main()
