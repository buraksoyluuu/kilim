"""Sosyal medya görsel paketi (G1–G7). Çıktı: /tmp/kilim_social/
Çalıştır: python3 Tools/social_assets.py   (önce /tmp/spl/brand_mark_full.png için splash_make; rsvg-convert gerekir)
"""
import json, os, re, shutil, subprocess, sys, importlib.util
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = '/tmp/kilim_social'
ART = f'{R}/Unity/Kilim/Assets/Kilim/Resources/art'
FONT = f'{R}/Unity/Kilim/Assets/Kilim/Resources/fonts/KilimSans-Bold.ttf'
ROOMS_LOCAL = f'{R}/Unity/Kilim/Assets/Kilim/Resources/rooms'
ROOMS_REMOTE = f'{R}/Backend/worker/public/rooms6'
os.makedirs(OUT, exist_ok=True)

def save(img, name):
    img.save(os.path.join(OUT, name))
    print('  ', name, img.size)

def slug(s):
    t = s.lower()
    for a, b in zip('çğıöşüâî', 'cgiosuai'): t = t.replace(a, b)
    return re.sub(r'[^a-z0-9]+', '_', t).strip('_')

# ---------------- G1 ikon (köşesiz kare)
def g1():
    im = Image.open(f'{R}/Unity/Kilim/Assets/Kilim/Art/icon_1024.png').convert('RGB')
    save(im, 'G1_ikon_1024.png')

# ---------------- G2 logo: işaret, yazı logosu (krem ve lacivert), yatay kilit
def wordmark(color, h=440):
    f = ImageFont.truetype(FONT, h)
    l, t, r, b = f.getbbox('Kilim')
    im = Image.new('RGBA', (r - l + 40, b - t + 40), (0, 0, 0, 0))
    ImageDraw.Draw(im).text((20 - l, 20 - t), 'Kilim', font=f, fill=color)
    return im

def g2():
    mark = Image.open('/tmp/spl/brand_mark_full.png').convert('RGBA').resize((1024, 1036), Image.LANCZOS)
    save(mark, 'G2_logo_isaret.png')
    for name, col in (('krem', (246, 234, 210, 255)), ('lacivert', (30, 47, 92, 255))):
        wm = wordmark(col)
        save(wm, f'G2_logo_yazi_{name}.png')
        m = mark.resize((int(wm.height * 1.25), int(wm.height * 1.25 * 1036 / 1024)), Image.LANCZOS)
        lock = Image.new('RGBA', (m.width + 40 + wm.width, max(m.height, wm.height)), (0, 0, 0, 0))
        lock.alpha_composite(m, (0, (lock.height - m.height) // 2))
        lock.alpha_composite(wm, (m.width + 40, (lock.height - wm.height) // 2))
        save(lock, f'G2_logo_yatay_{name}.png')

# ---------------- G4 motif taşları: oyundaki karo (renk) + işaret, 512 şeffaf; motif güç taşları
MOTIFS = [('K', 'circle', 'elibelinde', (178, 58, 46)), ('L', 'square', 'yildiz', (31, 162, 166)),
          ('S', 'triangle', 'kocboynuzu', (217, 162, 58)), ('Z', 'diamond', 'hayat_agaci', (107, 122, 46)),
          ('M', 'cross', 'goz_nazar', (155, 79, 138))]
POWERS = [('kocboynuzu', 'koçboynuzu', (178, 58, 46)), ('nazarlik', 'nazarlık', (31, 162, 166)),
          ('suyolu', 'su_yolu', (107, 122, 46)), ('bereket', 'bereket', (217, 162, 58))]

def stone(color, glyph, n=512, glyph_scale=0.62):
    S = 4; N = n * S; pad = int(N * 0.06); r = int(N * 0.2)
    im = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    sh = Image.new('L', (N, N), 0)
    ImageDraw.Draw(sh).rounded_rectangle((pad, pad + int(N * 0.04), N - pad, N - pad + int(N * 0.03)), r, fill=150)
    sh = sh.filter(ImageFilter.GaussianBlur(N * 0.02))
    shadow = Image.new('RGBA', (N, N), (20, 12, 8, 0)); shadow.putalpha(sh)
    im = Image.alpha_composite(im, shadow)
    body = Image.new('RGBA', (N, N), (0, 0, 0, 0)); d = ImageDraw.Draw(body)
    dark = tuple(int(c * 0.72) for c in color)
    d.rounded_rectangle((pad, pad + int(N * 0.025), N - pad, N - pad), r, fill=dark + (255,))
    d.rounded_rectangle((pad, pad, N - pad, N - pad - int(N * 0.035)), r, fill=color + (255,))
    # üst parlaklık
    gl = Image.new('L', (N, N), 0)
    ImageDraw.Draw(gl).rounded_rectangle((pad + N * 0.04, pad + N * 0.03, N - pad - N * 0.04, N * 0.45), r * 0.8, fill=60)
    gl = gl.filter(ImageFilter.GaussianBlur(N * 0.03))
    white = Image.new('RGBA', (N, N), (255, 255, 255, 0)); white.putalpha(gl)
    body = Image.alpha_composite(body, white)
    im = Image.alpha_composite(im, body)
    g = glyph.convert('RGBA').resize((int(N * glyph_scale),) * 2, Image.LANCZOS)
    ga = g.getchannel('A')
    cream = Image.new('RGBA', g.size, (250, 240, 220, 0)); cream.putalpha(ga)
    gs = Image.new('RGBA', g.size, (0, 0, 0, 0)); gs.putalpha(ga.point(lambda v: v * 0.35))
    off = (N - g.width) // 2, (N - g.height) // 2 - int(N * 0.02)
    im.alpha_composite(gs, (off[0], off[1] + int(N * 0.012)))
    im.alpha_composite(cream, off)
    return im.resize((n, n), Image.LANCZOS)

def hi_glyph(shape, N=2048):
    spec = importlib.util.spec_from_file_location('ga3', f'{R}/Tools/gen_art3.py')
    ga = importlib.util.module_from_spec(spec); spec.loader.exec_module(ga)
    fn = {'circle': ga.m_elibelinde, 'square': ga.m_yildiz, 'triangle': ga.m_kocboynuzu, 'diamond': ga.m_hayat, 'cross': ga.m_goz}[shape]
    img = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    fn(ImageDraw.Draw(img), N, (255, 255, 255, 255))
    return img

def hi_icon(name, N=2048):
    p = f'/tmp/ks/icon_{name}.png'
    subprocess.run(['rsvg-convert', '-w', str(N), '-h', str(N), f'{R}/Tools/svg/icon_{name}.svg', '-o', p], check=True)
    return Image.open(p)

def g4():
    for code, shape, name, col in MOTIFS:
        save(stone(col, hi_glyph(shape)), f'G4_{name}.png')
    for icon, name, col in POWERS:
        save(stone(col, hi_icon(icon), glyph_scale=0.56), f'G4_guc_tasi_{slug(name)}.png')

# ---------------- G5 kilimler: SVG'den yüksek çözünürlük (1536x2304), adı + yöresi dosya adında
def g5():
    spec = importlib.util.spec_from_file_location('gk', f'{R}/Tools/gen_kilims.py')
    gk = importlib.util.module_from_spec(spec); spec.loader.exec_module(gk)
    src = open(f'{R}/Core/Runtime/Village.cs', encoding='utf-8').read()
    defs = re.findall(r'new KilimDef\("(\w+)", "([^"]+)", "([^"]+)", "([^"]+)"\)', src)
    info = []
    for kid, region, name, meaning in defs:
        if kid not in gk.MOTIFS: continue
        svg = gk.svg(kid, gk.PALETTES[0])
        p = f'/tmp/ks/{kid}.svg'; open(p, 'w').write(svg)
        out = os.path.join(OUT, f'G5_kilim_{kid}_{slug(region)}.png')
        subprocess.run(['rsvg-convert', '-w', '1536', '-h', '2304', p, '-o', out], check=True)
        print('  ', os.path.basename(out))
        info.append(f'{name} ({region}): {meaning}')
    if 'nar' in gk.MOTIFS:
        p = '/tmp/ks/nar.svg'; open(p, 'w').write(gk.svg('nar', gk.PALETTES[0]))
        subprocess.run(['rsvg-convert', '-w', '1536', '-h', '2304', p, '-o', os.path.join(OUT, 'G5_kilim_nar_etkinlik.png')], check=True)
        info.append('Nar Kilimi (Nar Bereketi etkinliği ödülü)')
    open(os.path.join(OUT, 'G5_kilimler.txt'), 'w', encoding='utf-8').write('\n'.join(info) + '\n')

# ---------------- G6/G7 mekânlar: oyundaki katmanlardan (taban + ağaç + eşyalar) temiz sahne
def house_defs():
    src = open(f'{R}/Core/Runtime/Home.cs', encoding='utf-8').read()
    out = []
    for m in re.finditer(r'H\("(\w+)", "([^"]+)",.*?new\[\] \{([^}]*)\},\s*new\[\] \{([^}]*)\}', src, re.S):
        hid, hname = m.group(1), m.group(2)
        names = re.findall(r'"([^"]+)"', m.group(3)); keys = re.findall(r'"([^"]+)"', m.group(4))
        out.append((hid, hname, list(zip(names, keys))))
    return out

def room_dir(key):
    for d in (f'{ROOMS_LOCAL}/{key}', f'{ROOMS_REMOTE}/{key}'):
        if os.path.exists(f'{d}/base_new.jpg') or os.path.exists(f'{d}/base_new.png'):
            return d
    return None

def layer(d, name):
    for ext in ('.png', '.jpg'):
        if os.path.exists(f'{d}/{name}{ext}'): return Image.open(f'{d}/{name}{ext}').convert('RGBA')
    return None

def place(canvas, img, m, tint=None):
    W, H = canvas.size
    x0 = int(m['x'] * W); w = max(1, int(m['w'] * W)); h = max(1, int(m['h'] * H))
    y0 = int(H - (m['y'] + m['h']) * H)   # Unity çapası alttan
    im = img.resize((w, h), Image.LANCZOS)
    if tint is not None:
        im = ImageChops.multiply(im, Image.new('RGBA', im.size, tint))
    canvas.alpha_composite(im, (x0, y0))

def compose(d, restored, style):
    meta = json.load(open(f'{d}/meta.json'))
    base = layer(d, 'base_new' if restored else 'base_old')
    c = base.copy()
    amb_t = (255, 255, 255, 255) if restored else (153, 153, 145, 255)
    for k, m in sorted(meta.get('amb', {}).items(), key=lambda kv: kv[1].get('depth', 0)):
        a = layer(d, k)
        if a is not None: place(c, a, m, amb_t)
    if restored:
        for k, m in sorted(meta.get('objects', {}).items(), key=lambda kv: kv[1].get('depth', 0)):
            n = m.get('styles', 1)
            a = layer(d, f'{k}_{min(style, n - 1)}') if n > 1 else layer(d, k)
            if a is None: a = layer(d, f'{k}_0')
            if a is not None: place(c, a, m)
    return c.convert('RGB')

def g6_g7():
    for hid, hname, areas in house_defs():
        hs = slug(hname)
        for aname, key in areas:
            d = room_dir(key)
            if d is None: print('   (yok)', key); continue
            before = compose(d, False, 0); after = compose(d, True, 0)
            tag = f'{hs}_{slug(aname)}'
            save(before, f'G6_{tag}_once.png'); save(after, f'G6_{tag}_sonra.png')
            pair = Image.new('RGB', (before.width * 2 + 24, before.height), (30, 47, 92))
            pair.paste(before, (0, 0)); pair.paste(after, (before.width + 24, 0))
            save(pair, f'G6_{tag}_once_sonra_yanyana.png')
            for s, sn in ((0, 'klasik'), (1, 'dogal'), (2, 'renkli')):
                save(compose(d, True, s), f'G7_{tag}_{sn}.png')

if __name__ == '__main__':
    steps = sys.argv[1:] or ['g1', 'g2', 'g4', 'g5', 'g6']
    for s in steps:
        print(s); {'g1': g1, 'g2': g2, 'g4': g4, 'g5': g5, 'g6': g6_g7}[s]()
