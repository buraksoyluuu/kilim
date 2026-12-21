"""Play öne çıkan görsel (1024x500), lacivert şablon: ikon + başlık solda, oyun ekranından kesit sağda.
Kullanım: python3 Tools/gen_feature.py  → Tools/store/<dil>/play_feature.png (tr, en, de, fr, es, pt)"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from PIL import Image, ImageDraw, ImageFilter
import gen_store_v2 as G

TXT = {'tr': ('KİLİM', 'Desen Bulmacası'), 'en': ('KILIM', 'Pattern Puzzle'), 'de': ('KILIM', 'Muster-Rätsel'),
       'fr': ('KILIM', 'Puzzle de motifs'), 'es': ('KILIM', 'Puzle de patrones'), 'pt': ('KILIM', 'Quebra-cabeça')}
W, H = 1024, 500

def make(lang):
    c = G.background(W, H)
    d = ImageDraw.Draw(c)
    # ikon (yuvarlatılmış köşe + gölge)
    ic = Image.open('Unity/Kilim/Assets/Kilim/Art/icon_1024.png').convert('RGBA').resize((190, 190), Image.LANCZOS)
    m = Image.new('L', ic.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, 189, 189), 42, fill=255); ic.putalpha(m)
    sh = Image.new('RGBA', c.size); ImageDraw.Draw(sh).rounded_rectangle((66, 66, 66 + 190, 66 + 190), 42, fill=(0, 0, 0, 120))
    c.alpha_composite(sh.filter(ImageFilter.GaussianBlur(10))); c.alpha_composite(ic, (60, 56))
    t, sub = TXT[lang]
    d.text((60, 268), t, font=G.font(104), fill=G.CREAM)
    f2 = G.font(46)
    while d.textlength(sub, font=f2) > 470: f2 = G.font(f2.size - 2)
    d.text((64, 392), sub, font=f2, fill=G.GOLD)
    # sağ: telefon, oyun ekranı (ev) — 1. vitrin görselindeki ekrandan
    src = Image.open(f'Tools/store/{lang}/play_1.png').convert('RGBA')
    shot = src.crop((int(src.width * 0.11), int(src.height * 0.258), int(src.width * 0.89), int(src.height * 0.80)))
    G.phone(c, shot, (610, 44, 960, 600), 34)
    return c.convert('RGB')

if __name__ == '__main__':
    for lang in TXT:
        if os.path.isdir(f'Tools/store/{lang}'):
            make(lang).save(f'Tools/store/{lang}/play_feature.png'); print('✓', lang)
