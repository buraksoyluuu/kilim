"""Mağaza/reklam tanıtım videosu (16.12): 1080x1920, ~25 sn, sıcak krem zemin, Nine, gerçek oyun görüntüsü + başlıklar.
Kullanım: python3 Tools/promo_video.py <klip_dizini> <dil> <çıktı.mp4>
klip_dizini: v1<dil>.mp4 (oynanış), v2<dil>.mp4 (oda), v3<dil>.mp4 (ana ekran) — emülatör 'cap' kayıtları.
Müzik: pakete gömülü Uşşak katmanları (FluidR3 GM örnekleri, MIT)."""
import os, subprocess, sys, tempfile
import numpy as np
import soundfile as sf
from PIL import Image, ImageDraw, ImageFont

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
ART = f'{R}/Unity/Kilim/Assets/Kilim/Resources/art'
AUD = f'{R}/Unity/Kilim/Assets/Kilim/Resources/audio'
F = f'{R}/Unity/Kilim/Assets/Kilim/Resources/fonts/KilimSans-Bold.ttf'
W, H = 1080, 1920
NAVY, TERRA = (11, 30, 79), (176, 74, 46)
T = {
    'tr': {'title': 'Kilim', 'tag': "Rahatla, doku,\nNine'nin evini canlandır", 'c1': 'Desen desen doku', 'c2': "Nine'nin evini onar",
           'c3': 'Her gün Nine seni bekliyor', 'end': 'Şimdi indir', 'store': 'App Store ve Google Play'},
    'en': {'title': 'Kilim', 'tag': "Relax, weave and bring\nGrandma's home to life", 'c1': 'Weave pattern by pattern', 'c2': "Restore Grandma's home",
           'c3': 'Grandma is waiting every day', 'end': 'Download now', 'store': 'App Store and Google Play'},
}


def bg():
    y = np.linspace(0, 1, H)[:, None, None]
    col = np.array((252, 243, 226), float) * (1 - y) + np.array((241, 222, 190), float) * y
    img = Image.fromarray(np.broadcast_to(col, (H, W, 3)).astype('uint8')).convert('RGBA')
    pat = Image.open(f'{ART}/pattern_bg.png').convert('L').resize((W // 3, W // 3))
    layer = Image.new('L', (W, H))
    for px in range(0, W, pat.width):
        for py in range(0, H, pat.height): layer.paste(pat, (px, py))
    a = np.array(layer).astype(float); a = (a - a.min()) / max(1, a.max() - a.min())
    tint = Image.new('RGBA', (W, H), TERRA + (0,)); tint.putalpha(Image.fromarray((a * 16).astype('uint8')))
    img.alpha_composite(tint)
    return img


def text(d, s, size, y, color=NAVY):
    f = ImageFont.truetype(F, size)
    while size > 30 and max(d.textlength(l, font=f) for l in s.split('\n')) > W * 0.9:   # sığdır (kesilmesin)
        size -= 4; f = ImageFont.truetype(F, size)
    for line in s.split('\n'):
        w = d.textlength(line, font=f); d.text(((W - w) / 2, y), line, font=f, fill=color); y += int(size * 1.2)
    return y


def card(lang, kind, path):
    c = bg(); d = ImageDraw.Draw(c); t = T[lang]
    nine = Image.open(f'{ART}/{"nine_proud" if kind == "end" else "nine"}.png').convert('RGBA').resize((620, 620), Image.LANCZOS)
    c.alpha_composite(nine, ((W - 620) // 2, 260))
    y = text(d, t['title'], 150, 930, TERRA)
    y = text(d, t['tag'] if kind == 'start' else t['end'], 76, y + 40)
    if kind == 'end': text(d, t['store'], 48, y + 30, (110, 80, 60))
    c.convert('RGB').save(path)


def caption_layer(lang, key, path):
    c = bg(); d = ImageDraw.Draw(c)
    text(d, T[lang][key], 84, 90)
    c.convert('RGB').save(path)


def run(cmd): subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def main(clips, lang, out):
    tmp = tempfile.mkdtemp()
    card(lang, 'start', f'{tmp}/start.png'); card(lang, 'end', f'{tmp}/end.png')
    segs = []
    # başlangıç kartı 2.5 sn (hafif yakınlaşma)
    run(['ffmpeg', '-y', '-loop', '1', '-i', f'{tmp}/start.png', '-t', '2.5', '-vf', "zoompan=z='1+0.0006*on':d=75:s=1080x1920:fps=30", '-pix_fmt', 'yuv420p', f'{tmp}/s0.mp4'])
    segs.append(f'{tmp}/s0.mp4')
    for i, (clip, key, ss, dur) in enumerate([('v1', 'c1', 5.5, 6.5), ('v2', 'c2', 0.3, 5.5), ('v3', 'c3', 0.3, 4.5)]):
        caption_layer(lang, key, f'{tmp}/cap{i}.png')
        src = os.path.join(clips, f'{clip}{lang}.mp4')
        # oyun görüntüsü 1500 px yüksekliğe, başlığın altına, yuvarlatılmış gölgesiz yerleşir
        run(['ffmpeg', '-y', '-loop', '1', '-i', f'{tmp}/cap{i}.png', '-ss', str(ss), '-i', src, '-filter_complex',
             "[1:v]scale=-2:1560,fps=30[v];[0:v][v]overlay=(W-w)/2:300:shortest=1,format=yuv420p",
             '-t', str(dur), f'{tmp}/s{i + 1}.mp4'])
        segs.append(f'{tmp}/s{i + 1}.mp4')
    run(['ffmpeg', '-y', '-loop', '1', '-i', f'{tmp}/end.png', '-t', '3', '-vf', 'fps=30,format=yuv420p', f'{tmp}/s9.mp4'])
    segs.append(f'{tmp}/s9.mp4')
    with open(f'{tmp}/list.txt', 'w') as fh:
        for s in segs: fh.write(f"file '{s}'\n")
    run(['ffmpeg', '-y', '-f', 'concat', '-safe', '0', '-i', f'{tmp}/list.txt', '-c', 'copy', f'{tmp}/v.mp4'])
    # müzik: gömülü Uşşak katmanları, sonda 1.5 sn kısılır
    L = [sf.read(f'{AUD}/music_game_L{k}.wav', always_2d=True) for k in range(4)]
    sr = L[0][1]; n = min(len(a) for a, _ in L)
    m = sum(a[:n].mean(axis=1) for a, _ in L)
    dur = 2.5 + 6.5 + 5.5 + 4.5 + 3
    need = int(dur * sr); m = np.tile(m, need // len(m) + 1)[:need]
    m *= 0.8 / max(1e-6, np.abs(m).max())
    fade = int(1.5 * sr); m[-fade:] *= np.linspace(1, 0, fade); m[:int(0.3 * sr)] *= np.linspace(0, 1, int(0.3 * sr))
    sf.write(f'{tmp}/a.wav', m.astype('float32'), sr)
    run(['ffmpeg', '-y', '-i', f'{tmp}/v.mp4', '-i', f'{tmp}/a.wav', '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '20',
         '-c:a', 'aac', '-b:a', '160k', '-shortest', '-movflags', '+faststart', out])
    print('ok', out)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3])
