# Harita arka planı: mat, düşük kontrastlı, döşenebilir kilim desenleri (bölge başına renk ailesi).
from PIL import Image, ImageDraw, ImageFilter
import sys, random
out = sys.argv[1]
PAL = [  # zemin, desen1, desen2, çizgi — canlı ama mat (doğal boya tonları)
    ((214,92,70),(244,196,98),(122,40,34),(92,30,26)),     # kök boya kırmızısı
    ((52,74,122),(232,186,96),(176,64,52),(30,44,78)),     # çivit laciverti
    ((222,160,58),(160,52,44),(64,84,128),(120,70,30)),    # safran
    ((104,124,70),(236,196,110),(170,62,48),(60,74,40)),   # zeytin
    ((122,62,102),(238,192,110),(70,104,120),(78,36,66)),  # mürdüm
]
S = 512
def stepped_diamond(d, cx, cy, r, step, fill, outline):
    pts=[]
    # basamaklı elmas (kilim "göz")
    n = r//step
    for i in range(n+1): pts.append((cx + i*step, cy - (n-i)*step)); pts.append((cx + (i+1)*step if i<n else cx+i*step, cy-(n-i)*step))
    poly=[]
    for k in range(n):
        poly += [(cx - k*step, cy - (n-k)*step), (cx - (k+1)*step, cy - (n-k)*step)]
    poly=[(cx, cy-r)]
    for k in range(1,n+1): poly += [(cx + k*step - step, cy - r + k*step), (cx + k*step, cy - r + k*step)]
    for k in range(1,n+1): poly += [(cx + r - k*step + step, cy + k*step), (cx + r - k*step, cy + k*step)]
    for k in range(1,n+1): poly += [(cx - k*step + step, cy + r - k*step), (cx - k*step, cy + r - k*step)]
    for k in range(1,n+1): poly += [(cx - r + k*step - step, cy - k*step), (cx - r + k*step, cy - k*step)]
    d.polygon(poly, fill=fill, outline=outline)
for idx, (bg, a, b, ln) in enumerate(PAL):
    im = Image.new('RGB', (S, S), bg)
    d = ImageDraw.Draw(im)
    # kenar şeritleri (dokuma bordürü) — yatay, döşemede kesintisiz
    for y0 in (0, S//2):
        d.rectangle([0, y0, S, y0+10], fill=ln)
        for x in range(0, S, 32):
            d.polygon([(x, y0+10), (x+16, y0+26), (x+32, y0+10)], fill=b)
    # ana gözler
    for (cx, cy) in ((S//4, S//4+8), (3*S//4, 3*S//4+8), (3*S//4, S//4+8), (S//4, 3*S//4+8)):
        big = (cx//(S//2) + cy//(S//2)) % 2 == 0
        stepped_diamond(d, cx, cy, 88, 11, a if big else b, ln)
        stepped_diamond(d, cx, cy, 44, 11, b if big else a, ln)
        d.rectangle([cx-8, cy-8, cx+8, cy+8], fill=ln)
        # koç boynuzu kıvrımları
        for sx in (-1, 1):
            d.arc([cx+sx*110-18, cy-18, cx+sx*110+18, cy+18], 0, 360, fill=ln, width=5)
    # dokuma dokusu (hafif)
    rnd = random.Random(idx)
    px = im.load()
    for y in range(S):
        for x in range(S):
            if (x + y) % 4 == 0:
                r, g, bb = px[x, y]; k = rnd.randint(-6, 4)
                px[x, y] = (max(0, r+k), max(0, g+k), max(0, bb+k))
    im = im.filter(ImageFilter.GaussianBlur(0.6))
    # mat: zemine doğru %35 yıkama
    im = Image.blend(im, Image.new('RGB', (S, S), (244,234,214)), 0.38)   # hafif mat
    im.save(f"{out}/map_kilim_{idx}.png", optimize=True)
print("ok")
