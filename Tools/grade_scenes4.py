"""Mekân görselleri v4 ışık/malzeme geçişi (düz çizim hissini kırar, olgun casual görsel dil):
- sıva duvar ve ahşap zemin dokusu (malzeme), zemin-duvar birleşiminde ortam gölgesi (AO)
- sol üstten sıcak pencere ışığı + yumuşak parlama (bloom), gölgelerde sıcak kahve tonlama
- hafif keskinleştirme ve kenar karartması
Idempotent: her zaman BASE commit'teki orijinal PNG'den üretir.
Çalıştır: python3 Tools/grade_scenes4.py"""
import io, os, subprocess, random, math
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

BASE = 'cb40e8d58f5ddac5c67616cb9552a27a51174b1a'
REL = 'Unity/Kilim/Assets/Kilim/Resources/art'
ROOT = os.path.join(os.path.dirname(__file__), '..')


def original(name):
    data = subprocess.check_output(['git', '-C', ROOT, 'show', f'{BASE}:{REL}/{name}'])
    return Image.open(io.BytesIO(data)).convert('RGB')


def noise(w, h, scale, seed, blur):
    rnd = random.Random(seed)
    small = Image.new('L', (max(1, w // scale), max(1, h // scale)))
    small.putdata([rnd.randint(0, 255) for _ in range(small.width * small.height)])
    return small.resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur))


def wood(w, h, seed):
    rnd = random.Random(seed)
    img = Image.new('L', (w, h), 128)
    d = ImageDraw.Draw(img)
    y = 0
    while y < h:
        ph = rnd.uniform(0, 6.28)
        for x in range(0, w, 3):
            v = 128 + int(26 * math.sin(x * 0.011 + ph + math.sin(x * 0.003) * 2))
            d.line([(x, y), (x + 3, y)], fill=v, width=1)
        y += 1
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    # tahta aralıkları
    plank = max(18, h // 6)
    for yy in range(0, h, plank):
        d.line([(0, yy), (w, yy)], fill=70, width=2)
    return img.filter(ImageFilter.GaussianBlur(0.6))


def overlay_mask(img, tex, mask, strength):
    """tex (L, 128 nötr) ile overlay; mask bölgesinde strength oranında."""
    tex3 = Image.merge('RGB', [tex] * 3)
    ov = ImageChops.overlay(img, tex3)
    return Image.composite(ov, img, mask.point(lambda v: int(v * strength)))


def sample(img, x0, y0):
    """Göreli noktadaki küçük bölgenin ortanca rengi (duvar ya da zemin tonu)."""
    w, h = img.size
    box = img.crop((int(w * x0), int(h * y0), int(w * x0) + 40, int(h * y0) + 12)).resize((1, 1), Image.BOX)
    return box.getpixel((0, 0))


def similar(img, col, tol):
    """Renge yakın pikseller maskesi (eşyalar dokudan korunur)."""
    r, g, b = [ch.point(lambda v, c=c: min(255, abs(v - c) * 255 // max(1, tol))) for ch, c in zip(img.split(), col)]
    diff = ImageChops.lighter(ImageChops.lighter(r, g), b)
    return ImageChops.invert(diff).filter(ImageFilter.GaussianBlur(1.5))


def floor_line(img):
    """Zemin-duvar birleşimini bul: alt yarıda en güçlü yatay parlaklık kırılımı."""
    g = img.convert('L').resize((64, img.height))
    rows = [sum(g.getpixel((x, y)) for x in range(64)) / 64 for y in range(img.height)]
    best, by = 0, int(img.height * 0.7)
    for y in range(int(img.height * 0.5), int(img.height * 0.88)):
        d = abs(rows[y] - rows[y - 3])
        if d > best: best, by = d, y
    return by


def grade(name, restored):
    img = original(name)
    w, h = img.size
    fy = floor_line(img)
    # malzemeler
    wall = Image.new('L', (w, h), 0); ImageDraw.Draw(wall).rectangle([0, 0, w, fy], fill=255)
    floor = ImageChops.invert(wall)
    wall = ImageChops.multiply(wall, similar(img, sample(img, 0.08, 0.35), 34))
    floor = ImageChops.multiply(floor, similar(img, sample(img, 0.9, 0.97), 40))
    img = overlay_mask(img, noise(w, h, 2, name, 0.7).point(lambda v: 128 + (v - 128) // 6), wall, 0.8)
    img = overlay_mask(img, wood(w, h, name), floor, 0.5)
    # ortam gölgesi: duvar dibinde ve zeminin arkasında koyulaşma
    ao = Image.new('L', (w, h), 0)
    ImageDraw.Draw(ao).rectangle([0, fy - 6, w, fy + 26], fill=200)
    ao = ao.filter(ImageFilter.GaussianBlur(18))
    img = Image.composite(Image.new('RGB', (w, h), (62, 36, 20)), img, ao.point(lambda v: v * 45 // 100))
    # sıcak anahtar ışık (sol üst) + alt köşe gölgesi
    key = Image.new('L', (w, h), 0)
    ImageDraw.Draw(key).polygon([(w * 0.02, 0), (w * 0.32, 0), (w * 0.62, h), (w * 0.18, h)], fill=255 if restored else 150)
    key = key.filter(ImageFilter.GaussianBlur(60))
    img = Image.composite(ImageChops.screen(img, Image.new('RGB', (w, h), (120, 88, 40))), img, key.point(lambda v: v * 55 // 100))
    # bloom: parlak alanları yayarak ekle
    hi = img.convert('L').point(lambda v: 0 if v < 215 else (v - 215) * 6)
    glow = Image.composite(img, Image.new('RGB', (w, h)), hi).filter(ImageFilter.GaussianBlur(14))
    img = ImageChops.screen(img, ImageEnhance.Brightness(glow).enhance(0.55))
    # ton: gölgeler sıcak kahveye, kontrast hafif artı
    shadow = img.convert('L').point(lambda v: max(0, 140 - v) * 255 // 140)
    img = Image.composite(ImageChops.multiply(img, Image.new('RGB', (w, h), (235, 214, 196))), img, shadow)
    img = ImageEnhance.Contrast(img).enhance(1.08)
    if restored: img = ImageEnhance.Color(img).enhance(1.06)
    # kenar karartması
    vig = Image.new('L', (w, h), 0)
    ImageDraw.Draw(vig).ellipse([-w * 0.25, -h * 0.35, w * 1.25, h * 1.35], fill=255)
    vig = vig.filter(ImageFilter.GaussianBlur(80)).point(lambda v: 255 - int((255 - v) * 0.5))
    img = ImageChops.multiply(img, Image.merge('RGB', [vig] * 3))
    img = img.filter(ImageFilter.UnsharpMask(1.4, 60, 3))
    img.save(os.path.join(ROOT, REL, name))
    print('ok', name)


if __name__ == '__main__':
    for f in sorted(os.listdir(os.path.join(ROOT, REL))):
        if f.startswith('area_') and f.endswith('.png'):
            grade(f, f.endswith('_new.png'))
