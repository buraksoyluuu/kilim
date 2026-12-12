"""Kilim müzik temaları v3: her 10 bölümde bir değişen, Anadolu makamlarında katmanlı oyun müzikleri.

Her tema 4 katmandır (L0 dem+bas · L1 ostinato · L2 arpej · L3 ezgi+usul); oyunda desen %25/%50/%75'te katman açılır.
Temalar sunucudan iner (Backend/worker/public/music/<tema>/L0..L3.wav + index.json); uygulamada yalnız
Uşşak (ussak) gömülüdür ve her zaman yedektir. Sıra ve liste index.json'dan okunur (uygulama güncellemeden değişir).

Dosyalar küçük tutulur: 24 kHz, tek kanal, 16 bit (katman başına ~2 MB). Döngü kesintisiz (yankı başa katlanır).

Çalıştır: python3 Tools/gen_music3.py            (fluidsynth + fluid-soundfont-gm, mido, soundfile)
"""
import hashlib
import json
import os
import random
import sys

import numpy as np
import soundfile as sf

sys.path.insert(0, os.path.dirname(__file__))
import gen_music2 as g  # noqa: E402

SR = 24000
ROOT = os.path.join(os.path.dirname(__file__), '..')
OUT = os.path.join(ROOT, 'Backend', 'worker', 'public', 'music')

UD, KANUN, NEY, PAD, CELLO, HARP = 24, 15, 77, 49, 42, 46
VIOLIN, SITAR, CLARINET, OBOE, FLUTE, STRINGS2 = 40, 104, 71, 68, 73, 48

# Makam dizileri (yarım ses, sent)
HICAZ = [(0, 0), (1, 10), (4, -10), (5, 0), (7, 0), (9, 0), (10, 0), (12, 0)]
NIHAVEND = [(0, 0), (2, 0), (3, 0), (5, 0), (7, 0), (8, 0), (11, 0), (12, 0)]
KURDI = [(0, 0), (1, 0), (3, 0), (5, 0), (7, 0), (8, 0), (10, 0), (12, 0)]
HUSEYNI = [(0, 0), (2, -45), (3, 0), (5, 0), (7, 0), (9, -20), (10, 0), (12, 0)]
SABA = [(0, 0), (2, -45), (3, 0), (4, 0), (7, 0), (8, 0), (10, 0), (12, 0)]

# Usuller: (vuruş, davul tuşu, güç) — 4/4 içinde
SOFYAN = [(0, 64, 74), (2, 63, 54), (3, 63, 50)]
DUYEK = [(0, 64, 72), (1, 63, 50), (1.5, 63, 44), (2, 64, 66), (3, 63, 54)]
SOFT = [(0, 64, 56), (2, 63, 40)]
DAVUL = [(0, 36, 88), (1, 38, 52), (1.5, 36, 70), (2, 36, 84), (3, 38, 60), (3.5, 38, 46)]
DARBUKA = [(0, 60, 72), (0.75, 61, 48), (1.5, 61, 52), (2, 60, 66), (2.5, 61, 44), (3, 61, 54), (3.5, 61, 40)]

THEMES = [
    # id, ad, makam, kök (MIDI), BPM, dem, ostinato, arpej, ezgi, usul
    dict(id='hicaz', name='Hicaz', scale=HICAZ, root=57, bpm=96, pad=PAD, ost=UD, arp=KANUN, mel=NEY, usul=SOFYAN, seed=11),
    dict(id='nihavend', name='Nihavend', scale=NIHAVEND, root=55, bpm=88, pad=STRINGS2, ost=CELLO, arp=HARP, mel=VIOLIN, usul=SOFT, seed=23),
    dict(id='rast', name='Rast', scale=g.RAST, root=55, bpm=108, pad=PAD, ost=UD, arp=KANUN, mel=OBOE, usul=DAVUL, seed=37),
    dict(id='huseyni', name='Hüseyni', scale=HUSEYNI, root=57, bpm=84, pad=PAD, ost=UD, arp=HARP, mel=NEY, usul=DUYEK, seed=41),
    dict(id='kurdi', name='Kürdi', scale=KURDI, root=57, bpm=100, pad=STRINGS2, ost=SITAR, arp=KANUN, mel=CLARINET, usul=DARBUKA, seed=53),
    dict(id='saba', name='Saba', scale=SABA, root=57, bpm=76, pad=PAD, ost=CELLO, arp=HARP, mel=FLUTE, usul=SOFT, seed=67),
]


def phrase(rng, start, end, beats=8):
    """Makam seyri: çoğunlukla adım adım, sonda hedef dereceye iner. (derece, süre) listesi."""
    rhythms = [[1, 1, 1, 1, 2, 2], [1.5, 0.5, 1, 1, 2, 2], [1, 1, 2, 1, 1, 2], [0.5, 0.5, 1, 2, 1, 1, 2], [2, 1, 1, 1, 1, 2]]
    durs = rng.choice(rhythms)
    durs = durs[:]
    while sum(durs) < beats - 2: durs.append(1)
    notes = []
    d = start
    for i, du in enumerate(durs):
        left = len(durs) - i - 1
        if left == 0:
            d = end
        else:
            step = rng.choice([-1, -1, 1, 1, 0, -2, 2])
            d = max(end - 1, min(start + 3, d + step))
            if left <= 2 and abs(d - end) > left:   # hedefe yaklaş
                d += 1 if end > d else -1
        notes.append((d, du))
    return notes


def theme_layers(t, out):
    bpm, R, scale = t['bpm'], t['root'], t['scale']
    bars, B = 16, 4
    total = bars * B
    rng = random.Random(t['seed'])
    # Ezgi: 4 cümle × 2 tekrar (güçlü → durak), cümle başına 2 ölçü + nefes
    targets = [(5, 4), (6, 5), (8, 5), (4, 1)]
    phrases = [phrase(rng, s, e) for s, e in targets]
    ost_pats = [[(0, 0), (1, 2), (1.5, 1), (2.5, 2), (3, 4), (3.5, 2)], [(0, 0), (0.5, 4), (1, 2), (2, 0), (2.5, 4), (3, 3)],
                [(0, 0), (1, 4), (2, 2), (3, 4)]]
    ost = rng.choice(ost_pats)
    arp_seq = rng.choice([[1, 3, 5, 8, 5, 3, 5, 8], [1, 5, 8, 5, 3, 5, 4, 2], [8, 5, 3, 1, 3, 5, 8, 10]])
    arp_step = 0.25 if bpm < 100 else 0.5
    layers = []
    for L in range(4):
        s = g.Song(bpm)
        for b in range(bars):
            tt = b * B
            base = [1, 4, 5, 1][b // 4 % 4]
            if L == 0:
                for d, v in ((base, 44), (base + 4, 36)):
                    m, c = g.deg(scale, R - 12, d); s.note(t['pad'], m, c, tt, 4, v)
                for k in (0, 2):
                    m, c = g.deg(scale, R - 24, base); s.note(UD if t['ost'] != UD else CELLO, m, c, tt + k, 1.6, 68)
            elif L == 1:
                for off, dd in ost:
                    m, c = g.deg(scale, R - 12, base + dd); s.note(t['ost'], m, c, tt + off, 0.45, 64 if off == 0 else 54)
            elif L == 2:
                n = int(4 / arp_step)
                for k in range(n):
                    d = base + arp_seq[k % 8] - 1 + (7 if k >= 8 and b % 2 else 0)
                    m, c = g.deg(scale, R, d); s.note(t['arp'], m, c, tt + k * arp_step, arp_step * 1.2, 48 + (8 if k % 4 == 0 else 0))
            elif L == 3:
                for off, key, v in t['usul']:
                    s.drum(key, tt + off, v)
        if L == 3:
            tt = 0
            for rep in range(2):
                for ph in phrases:
                    for d, du in ph:
                        m, c = g.deg(scale, R + 12, d); s.note(t['mel'], m, c, tt, du * 0.95, 76); tt += du
                    tt += 2
        mid = f'{out}/L{L}.mid'
        s.save(mid, total + 8)
        raw = f'{out}/L{L}_raw.wav'
        g.subprocess.run(['fluidsynth', '-ni', '-g', '0.55', '-r', str(SR), '-F', raw, g.SF2, mid], check=True,
                         stdout=g.subprocess.DEVNULL, stderr=g.subprocess.DEVNULL)
        a, sr = sf.read(raw, always_2d=True)
        n = int(round(total * 60 / bpm * sr))
        body = a[:n].copy(); over = a[n:n + int(3 * sr)]; body[:len(over)] += over
        layers.append(body.mean(axis=1))
        os.remove(mid); os.remove(raw)
    n = min(len(x) for x in layers)
    layers = [x[:n] for x in layers]
    peak = np.abs(sum(layers)).max() + 1e-9
    files = []
    for i, x in enumerate(layers):
        p = f'{out}/L{i}.wav'
        sf.write(p, x * (0.89 / peak), SR, subtype='PCM_16')
        files.append(p)
    return files

USSAK = [(0, 0), (2, -45), (3, 0), (5, 0), (7, 0), (8, 0), (10, 0), (12, 0)]

# İkinci düzenlemeler (12.12): her makamın "B" hâli — aynı makam, başka çalgılar, başka ezgi ve usul.
# Sunucuda her tema 5 bölüm çalar (every=5): makam yine her 10 bölümde değişir, 5. bölümde aynı makamın B düzenlemesine geçilir.
# Uygulama değişmeden çalışır (sıra ve liste index.json'dan okunur).
VARIANTS = [
    dict(id='ussak_b', name='Uşşak II', scale=USSAK, root=57, bpm=92, pad=STRINGS2, ost=KANUN, arp=HARP, mel=VIOLIN, usul=SOFYAN, seed=105),
    dict(id='hicaz_b', name='Hicaz II', scale=HICAZ, root=57, bpm=104, pad=STRINGS2, ost=SITAR, arp=HARP, mel=CLARINET, usul=DARBUKA, seed=111),
    dict(id='nihavend_b', name='Nihavend II', scale=NIHAVEND, root=55, bpm=80, pad=PAD, ost=UD, arp=KANUN, mel=FLUTE, usul=SOFYAN, seed=123),
    dict(id='rast_b', name='Rast II', scale=g.RAST, root=55, bpm=100, pad=STRINGS2, ost=CELLO, arp=HARP, mel=NEY, usul=DUYEK, seed=137),
    dict(id='huseyni_b', name='Hüseyni II', scale=HUSEYNI, root=57, bpm=92, pad=STRINGS2, ost=KANUN, arp=KANUN, mel=VIOLIN, usul=DARBUKA, seed=141),
    dict(id='kurdi_b', name='Kürdi II', scale=KURDI, root=57, bpm=90, pad=PAD, ost=UD, arp=HARP, mel=NEY, usul=SOFT, seed=153),
    dict(id='saba_b', name='Saba II', scale=SABA, root=57, bpm=84, pad=STRINGS2, ost=UD, arp=KANUN, mel=OBOE, usul=DUYEK, seed=167),
]


def sha(p):
    return hashlib.sha256(open(p, 'rb').read()).hexdigest()


def main():
    os.makedirs(OUT, exist_ok=True)
    only = set(sys.argv[1:])   # yalnız verilen temaları yeniden üret (diğerleri diskteki dosyadan okunur)
    var = {v['id'][:-2]: v for v in VARIANTS}
    order, todo = ['ussak', 'ussak_b'], [var['ussak']]
    for t in THEMES:
        order += [t['id'], t['id'] + '_b']; todo += [t, var[t['id']]]
    index = {'version': 2, 'every': 5, 'bundled': 'ussak', 'order': order,
             'themes': [{'id': 'ussak', 'name': 'Uşşak', 'bundled': True}]}
    for t in todo:
        d = os.path.join(OUT, t['id'])
        os.makedirs(d, exist_ok=True)
        if only and t['id'] not in only and all(os.path.exists(f'{d}/L{i}.wav') for i in range(4)):
            files = [f'{d}/L{i}.wav' for i in range(4)]
        else:
            files = theme_layers(t, d)
        index['themes'].append({'id': t['id'], 'name': t['name'], 'bpm': t['bpm'],
                                'layers': [{'file': os.path.basename(f), 'sha': sha(f), 'bytes': os.path.getsize(f)} for f in files]})
        print(t['id'], [os.path.getsize(f) // 1024 for f in files], 'KB', flush=True)
    json.dump(index, open(os.path.join(OUT, 'index.json'), 'w'), ensure_ascii=False, indent=1)


if __name__ == '__main__':
    main()
