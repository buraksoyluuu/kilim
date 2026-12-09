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
    # Nar Bereketi etkinliğinin son ödülü (müzede tek renk turuyla): nar gövdesi, taç, taneler
    'nar': [(1, [(.3, .2), (.7, .2), (.9, .4), (.9, .65), (.7, .9), (.3, .9), (.1, .65), (.1, .4)]),
            (2, [(.4, .22), (.42, .06), (.5, .14), (.58, .06), (.6, .22)]),
            (3, diamond(.38, .45, .05, .06)), (3, diamond(.62, .45, .05, .06)), (3, diamond(.5, .6, .05, .06)),
            (3, diamond(.38, .72, .05, .06)), (3, diamond(.62, .72, .05, .06))],
}
EXTRA = {'nar': ['#26385F', '#B23A2E', '#7FA04A', '#F2E6CF', '#16203A']}   # tek palet: {id}_0.png
ORDER = ['elibelinde', 'kocboynuzu', 'goz', 'pitrak', 'yildiz', 'hayatagaci', 'suyolu', 'kurtizi', 'akrep', 'muska', 'sacbagi', 'bukagi']


def poly(pts, ox, oy, sw, sh, fill):
    return '<polygon points="' + ' '.join(f'{ox + x * sw:.1f},{oy + y * sh:.1f}' for x, y in pts) + f'" fill="{fill}"/>'


def svg(motif, pal):
    """Elde dokunmuş his: saçaklı uçlar, atkı (yatay iplik) dokusu, hafif düzensiz motif kenarları, çift bordür."""
    import random
    rnd = random.Random(hash(motif) & 0xffff)
    bg, a, b, c, edge = pal
    F = 30                         # saçak yüksekliği
    top, bot = F, H - F
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}">']
    out.append('<defs><pattern id="weft" width="6" height="4" patternUnits="userSpaceOnUse">'
               '<rect width="6" height="2" fill="#000" opacity=".07"/><rect y="2" width="3" height="2" fill="#fff" opacity=".05"/></pattern>'
               '<filter id="rough"><feTurbulence type="fractalNoise" baseFrequency=".9" numOctaves="1" seed="3"/>'
               '<feDisplacementMap in="SourceGraphic" scale="2.2"/></filter></defs>')
    # saçaklar (çözgü ipleri, uçları düğümlü)
    for k in range(14, W - 10, 9):
        j = rnd.uniform(-2, 2)
        out.append(f'<line x1="{k}" y1="{top}" x2="{k + j:.1f}" y2="{4 + rnd.uniform(0, 6):.1f}" stroke="#EFE3CC" stroke-width="3" stroke-linecap="round"/>')
        out.append(f'<line x1="{k}" y1="{bot}" x2="{k + j:.1f}" y2="{H - 4 - rnd.uniform(0, 6):.1f}" stroke="#EFE3CC" stroke-width="3" stroke-linecap="round"/>')
    out.append(f'<rect x="8" y="{top - 6}" width="{W - 16}" height="8" rx="3" fill="#D8C7A6"/>')
    out.append(f'<rect x="8" y="{bot - 2}" width="{W - 16}" height="8" rx="3" fill="#D8C7A6"/>')
    g = ['<g filter="url(#rough)">']
    m = 14
    g.append(f'<rect x="{m}" y="{top}" width="{W - 2 * m}" height="{bot - top}" fill="{edge}"/>')
    inner = (m + 16, top + 16, W - 2 * m - 32, bot - top - 32)
    g.append(f'<rect x="{inner[0]}" y="{inner[1]}" width="{inner[2]}" height="{inner[3]}" fill="{bg}"/>')
    # kenar suyu: dişli baklava şeridi
    for k in range(m, W - m, 20):
        g.append(poly(diamond(.5, .5, .5, .5), k, top + 2, 20, 12, c))
        g.append(poly(diamond(.5, .5, .5, .5), k, bot - 14, 20, 12, c))
    for k in range(top, bot, 20):
        g.append(poly(diamond(.5, .5, .5, .5), m + 2, k, 12, 20, c))
        g.append(poly(diamond(.5, .5, .5, .5), W - m - 14, k, 12, 20, c))
    # çift iç bordür
    g.append(f'<rect x="{inner[0] + 8}" y="{inner[1] + 8}" width="{inner[2] - 16}" height="{inner[3] - 16}" fill="none" stroke="{a}" stroke-width="5"/>')
    g.append(f'<rect x="{inner[0] + 16}" y="{inner[1] + 16}" width="{inner[2] - 32}" height="{inner[3] - 32}" fill="none" stroke="{b}" stroke-width="2" stroke-dasharray="6 4"/>')
    cols = [bg, a, b, c]
    cw = inner[2] - 50
    rows = [(top + (bot - top) * 0.2, 2, 0.42), (top + (bot - top) * 0.5, 1, 0.6), (top + (bot - top) * 0.8, 2, 0.42)]
    for cy, n, scale in rows:
        size = cw * scale
        for i in range(n):
            cxm = W / 2 + (i - (n - 1) / 2) * (cw / n)
            ox, oy = cxm - size / 2, cy - size / 2
            for ci, pts in MOTIFS[motif]:
                g.append(poly(pts, ox, oy, size, size, cols[ci]))
    # motifler arası küçük "göz" serpiştirme
    for _ in range(10):
        x, y = rnd.uniform(inner[0] + 30, inner[0] + inner[2] - 30), rnd.uniform(inner[1] + 30, inner[1] + inner[3] - 30)
        g.append(poly(diamond(.5, .5, .5, .5), x - 5, y - 5, 10, 10, c))
    g.append('</g>')
    out += g
    # atkı dokusu + renk abraşı (doğal boya dalgalanması)
    out.append(f'<rect x="{m}" y="{top}" width="{W - 2 * m}" height="{bot - top}" fill="url(#weft)"/>')
    for _ in range(4):
        y = rnd.uniform(top, bot - 40)
        out.append(f'<rect x="{m}" y="{y:.0f}" width="{W - 2 * m}" height="{rnd.uniform(14, 40):.0f}" fill="#fff" opacity="{rnd.uniform(.03, .07):.2f}"/>')
    out.append('</svg>')
    return ''.join(out)


def main():
    import sys
    os.makedirs(OUT, exist_ok=True)
    if '--only' in sys.argv:   # tek kilim (diğer görseller değişmesin: svg() rastgelesi süreçten sürece değişir)
        mid = sys.argv[sys.argv.index('--only') + 1]
        pal = EXTRA.get(mid, PALETTES[0])
        subprocess.run(['rsvg-convert', '-o', os.path.join(OUT, f'{mid}_0.png')], input=svg(mid, pal).encode(), check=True)
        print('kilim:', mid)
        return
    for mid in ORDER:
        for r, pal in enumerate(PALETTES):
            path = os.path.join(OUT, f'{mid}_{r}.png')
            subprocess.run(['rsvg-convert', '-o', path], input=svg(mid, pal).encode(), check=True)
    print('kilim:', len(ORDER) * len(PALETTES))


if __name__ == '__main__':
    main()
