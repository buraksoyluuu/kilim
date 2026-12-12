"""Dokuma temalı oyun sesleri (12.12): tezgâh tokmağı, mekik, kumaş hışırtısı, kanun teli.
Aynı adlarla yazar (place, rotate, match, click, invalid): kod değişmez, akış bozulmaz.
Ahşap vuruş: kipli sentez (uyumsuz kısmi sesler, hızlı sönüm) + bant geçiren gürültü; kumaş: yumuşak zarflı gürültü;
kanun: FluidR3 GM (MIT lisanslı örnek kütüphanesi) Dulcimer. Ses düzeyi eski dosyalarla eşitlenir.
Çalıştır: python3 Tools/gen_sfx_loom.py"""
import os, subprocess, tempfile
import numpy as np, soundfile as sf
import mido

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), '..', 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'audio')
SF2 = '/usr/share/sounds/sf2/FluidR3_GM.sf2'
rng = np.random.default_rng(7)


def t(d): return np.arange(int(SR * d)) / SR


def wood(d, f0, decay, partials=((1, 1), (2.76, .5), (5.4, .25), (8.9, .12)), noise=.35, nf=(800, 4000)):
    x = t(d); y = np.zeros_like(x)
    for r, a in partials: y += a * np.sin(2 * np.pi * f0 * r * x) * np.exp(-x * decay * (1 + r * .35))
    n = bp(rng.standard_normal(len(x)), *nf) * np.exp(-x * decay * 3)
    return y + noise * n / (np.abs(n).max() + 1e-9)


def bp(x, lo, hi):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    X[(f < lo) | (f > hi)] = 0
    return np.fft.irfft(X, len(x))


def cloth(d, lo=1500, hi=7000, att=.03):
    x = t(d); n = bp(rng.standard_normal(len(x)), lo, hi)
    env = np.minimum(1, x / att) * np.exp(-x * 9)
    return n / (np.abs(n).max() + 1e-9) * env


def pluck(notes, d=0.5, prog=15, vel=92):
    with tempfile.TemporaryDirectory() as tmp:
        m = mido.MidiFile(); tr = mido.MidiTrack(); m.tracks.append(tr)
        tr.append(mido.Message('program_change', program=prog, time=0))
        step = 0
        for i, n in enumerate(notes):
            tr.append(mido.Message('note_on', note=n, velocity=vel, time=step)); step = 60
        tr.append(mido.Message('note_off', note=notes[-1], velocity=0, time=int(480 * d * 2)))
        mid = os.path.join(tmp, 'a.mid'); wav = os.path.join(tmp, 'a.wav'); m.save(mid)
        subprocess.run(['fluidsynth', '-ni', '-g', '0.8', '-r', str(SR), '-F', wav, SF2, mid], check=True,
                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        a, _ = sf.read(wav, always_2d=True)
    a = a.mean(axis=1)[: int(SR * d)]
    fade = np.ones(len(a)); k = int(SR * .08); fade[-k:] = np.linspace(1, 0, k)
    return a * fade


def mix(*parts):
    n = max(len(p) for _, p in parts); y = np.zeros(n)
    for off, p in parts:
        i = int(off * SR); y[i:i + len(p)] += p[: n - i]
    return y


def fit(name, y):
    old, _ = sf.read(os.path.join(OUT, name + '.wav'), always_2d=True)
    ref = np.sqrt(np.mean(old.mean(axis=1) ** 2)) + 1e-9
    y = y * (ref / (np.sqrt(np.mean(y ** 2)) + 1e-9))
    pk = np.abs(y).max()
    if pk > .95: y *= .95 / pk
    k = int(SR * .004); y[:k] *= np.linspace(0, 1, k)   # tık önleyici
    sf.write(os.path.join(OUT, name + '.wav'), y.astype(np.float32), SR, subtype='PCM_16')
    print(name, round(len(y) / SR, 2), 's')


def main():
    # Yerleştirme: tokmak atkıyı sıkıştırır (tok ahşap) + kumaşın kısa hışırtısı
    fit('place', mix((0, wood(.22, 150, 28, noise=.5, nf=(300, 2500))), (0.01, .35 * cloth(.2, 1200, 5000))))
    # Döndürme: mekik tıkı (küçük, sert ahşap)
    fit('rotate', mix((0, wood(.09, 620, 70, noise=.6, nf=(1500, 7000)))))
    # Dokunma: yumuşak ahşap tıkı
    fit('click', mix((0, wood(.045, 900, 120, noise=.3, nf=(2000, 8000)))))
    # Desen eşleşmesi: tokmak + kanun teli (uşşak çeşnisi: la-do-mi)
    fit('match', mix((0, .7 * wood(.2, 160, 26, noise=.4, nf=(300, 2500))), (0.03, pluck([69, 72, 76], .42))))
    # Olmaz: boğuk, gevşek ip
    fit('invalid', mix((0, wood(.14, 95, 30, partials=((1, 1), (1.5, .4)), noise=.25, nf=(150, 900)))))


if __name__ == '__main__':
    main()
