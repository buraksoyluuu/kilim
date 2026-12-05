"""Kilim dokuma kabartma dokusu (heightmap, döşenebilir): atkı yüzlü düz dokuma — yatay ilmek sıraları, sıra sıra kaydırılmış."""
from PIL import Image, ImageDraw, ImageFilter
import random, os
from common import TMP


def weave_height(path=os.path.join(TMP, 'weave_h.png'), size=256, rows=8, cols=4):
    random.seed(7)
    im = Image.new('L', (size, size), 0)
    d = ImageDraw.Draw(im)
    ch, cw = size / rows, size / cols
    for r in range(rows):
        off = (cw / 2) if r % 2 else 0
        for c in range(-1, cols + 1):
            x0 = c * cw + off + 2; y0 = r * ch + 2
            v = 200 + random.randint(-25, 30)
            d.rounded_rectangle([x0, y0, x0 + cw - 4, y0 + ch - 4], radius=ch * 0.45, fill=v)
    im = im.filter(ImageFilter.GaussianBlur(2.2))
    # lif gürültüsü
    n = Image.effect_noise((size, size), 30).filter(ImageFilter.GaussianBlur(0.6))
    im = Image.blend(im, n, 0.12)
    im.save(path)
    return path
