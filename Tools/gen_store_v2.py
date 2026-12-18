"""Mağaza vitrini (0.5.1 teması): gerçek uygulama ekranları (emülatör, yeni tema) + marka laciverdi çerçeve + başlık.
Kullanım: python3 Tools/gen_store_v2.py <ham_dizin>   (ham_dizin/<dil>/s1..s5.png)
Çıktı: Tools/store/<dil>/ios_1..5.png (1290x2796) ve play_1..5.png (1080x1920)."""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

R = 'Unity/Kilim/Assets/Kilim/Resources/'
F = R + 'fonts/KilimSans-Bold.ttf'
OUT = 'Tools/store'
NAVY, NAVY_D, CREAM, SOFT, GOLD = (18, 44, 108), (11, 30, 79), (246, 234, 210), (201, 214, 242), (211, 160, 74)
CAP = {
    'tr': ["Nine'nin evini\noda oda canlandır", "Anadolu desenlerini\nparça parça doku", "Odaları 3B gez,\nkendi tarzınla süsle",
           "Yüzlerce el yapımı bölüm,\nher gün yeni desen", "Sakin, keyifli,\nstressiz bir mola"],
    'en': ["Restore Grandma's\nhome room by room", "Weave Anatolian\npatterns piece by piece", "Tour rooms in 3D,\ndecorate your way",
           "Hundreds of handcrafted\nlevels, a new pattern daily", "A calm, cozy,\nstress-free break"],
    # 18.12: oyun içi dil EN olduğundan bu dillerde ekranlar EN ham görüntülerden
    'de': ["Richte Omas Haus\nRaum für Raum ein", "Webe anatolische Muster\nStück für Stück", "Räume in 3D erkunden,\nnach deinem Stil",
           "Hunderte handgemachte Level,\ntäglich ein neues Muster", "Eine ruhige, gemütliche\nPause ohne Stress"],
    'fr': ["Rénove la maison\nde Mamie pièce par pièce", "Tisse des motifs\nanatoliens un à un", "Visite les pièces en 3D,\ndécore à ta façon",
           "Des centaines de niveaux,\nun nouveau motif par jour", "Une pause calme,\ndouce et sans stress"],
    'es': ["Renueva la casa\nde Nana paso a paso", "Teje patrones de\nAnatolia pieza a pieza", "Recorre las salas en 3D\ny decora a tu estilo",
           "Cientos de niveles hechos\na mano, un patrón al día", "Un descanso tranquilo\ny sin estrés"],
    'pt': ["Reforme a casa da\nvovó cômodo a cômodo", "Teça padrões da Anatólia\npeça por peça", "Explore cômodos em 3D\ne decore do seu jeito",
           "Centenas de fases feitas\nà mão, um padrão por dia", "Uma pausa calma,\naconchegante e sem estresse"],
}

def font(s): return ImageFont.truetype(F, s)

def background(W, H):
    y = np.linspace(0, 1, H)[:, None]; x = np.linspace(-1, 1, W)[None, :]
    glow = np.clip(1 - np.sqrt((x * 0.9) ** 2 + ((y - 0.18) * 2.2) ** 2), 0, 1) ** 2
    base = np.array(NAVY_D, float)[None, None, :] * (1 - y[..., None] * 0) 
    col = np.array(NAVY, float) * (1 - 0.35 * y[..., None]) + np.array(NAVY_D, float) * 0.35 * y[..., None]
    col = col + glow[..., None] * np.array([28, 40, 70], float)
    img = Image.fromarray(np.clip(col, 0, 255).astype('uint8')).convert('RGBA')
    pat = Image.open(R + 'art/pattern_bg.png').convert('L').resize((W // 3, W // 3))
    layer = Image.new('L', (W, H))
    for px in range(0, W, pat.width):
        for py in range(0, H, pat.height): layer.paste(pat, (px, py))
    a = np.array(layer).astype(float); a = (a - a.min()) / max(1, a.max() - a.min())
    tint = Image.new('RGBA', (W, H), (255, 255, 255, 0)); tint.putalpha(Image.fromarray((a * 9).astype('uint8')))
    img.alpha_composite(tint)
    return img

def caption(c, text, W, top):
    d = ImageDraw.Draw(c); size = int(W * 0.068); f = font(size); y = top
    # Uzun dillerde (DE, PT) satır kenara taşmasın: en uzun satır genişliğin %92'sine sığana dek küçült
    while size > int(W * 0.05) and max(d.textlength(l, font=f) for l in text.split('\n')) > W * 0.92:
        size -= 2; f = font(size)
    for line in text.split('\n'):
        w = d.textlength(line, font=f)
        d.text(((W - w) / 2, y + 5), line, font=f, fill=(0, 0, 0, 70)); d.text(((W - w) / 2, y), line, font=f, fill=CREAM)
        y += int(W * 0.082)
    lw = int(W * 0.12); d.rounded_rectangle(((W - lw) / 2, y + 18, (W + lw) / 2, y + 26), 4, fill=GOLD)
    return y + 26

def phone(c, shot, box, r):
    x0, y0, x1, y1 = box
    sh = shot.convert('RGB')
    # ekran oranını koru: kutuya genişlikten sığdır, taşan alt kısım kırpılır (çerçevenin altı zaten ekran dışı)
    w = x1 - x0; h = int(sh.height * w / sh.width); sh = sh.resize((w, h), Image.LANCZOS)
    sh = sh.crop((0, 0, w, min(h, y1 - y0))); h = sh.height
    shadow = Image.new('RGBA', c.size); ImageDraw.Draw(shadow).rounded_rectangle((x0 + 8, y0 + 30, x1 + 8, y0 + h + 30), r, fill=(0, 0, 0, 120))
    c.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(36)))
    bez = int(w * 0.022)
    ImageDraw.Draw(c).rounded_rectangle((x0 - bez, y0 - bez, x1 + bez, y0 + h + bez), r + bez, fill=(14, 20, 38))
    m = Image.new('L', (w, h), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, w - 1, h - 1), r, fill=255)
    c.paste(sh, (x0, y0), m)

def compose(lang, shots, W, H):
    outs = []
    for i, s in enumerate(shots):
        c = background(W, H)
        y = caption(c, CAP[lang][i], W, int(H * 0.055))
        top = y + int(H * 0.04)
        # Telefon alt kenara kadar insin (kısa ekran görüntüsünde altta boşluk kalmasın); en fazla genişliğin %90'ı
        pw = min(int(W * 0.9), int((H - top + int(H * 0.03)) * s.width / s.height))
        m = (W - pw) // 2
        phone(c, s, (m, top, W - m, H + 400), int(W * 0.06))
        outs.append(c.convert('RGB'))
    return outs

if __name__ == '__main__':
    raw = sys.argv[1]
    langs = sys.argv[2].split(',') if len(sys.argv) > 2 else ['tr', 'en']
    for lang in langs:
        src = lang if os.path.isdir(os.path.join(raw, lang)) else 'en'
        shots = [Image.open(os.path.join(raw, src, f's{k}.png')) for k in range(1, 6)]
        os.makedirs(f'{OUT}/{lang}', exist_ok=True)
        for k, im in enumerate(compose(lang, shots, 1290, 2796)): im.save(f'{OUT}/{lang}/ios_{k + 1}.png')
        for k, im in enumerate(compose(lang, shots, 1080, 1920)): im.save(f'{OUT}/{lang}/play_{k + 1}.png')
    print('ok')
