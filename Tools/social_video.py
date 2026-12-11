"""Emülatör kaydına oyunun sesini ekler ve teslim biçimine getirir.
Kullanım: python3 Tools/social_video.py <emu_klasörü> <çıktı_klasörü> <ad=çıktı_adı[:kırp_baş:süre]> ...
- Ses: logcat'teki "[QaSfx] sfx|music <ad> <ses> <unix_zaman>" satırları, kaydın başlama zamanına (rec_times.txt) göre yerleştirilir.
- Görüntü: 1080 genişlik, 60 fps sabit kare hızı, H.264 (yuv420p), AAC 192k.
"""
import os, re, subprocess, sys
import numpy as np
import soundfile as sf

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
AUD = f'{R}/Unity/Kilim/Assets/Kilim/Resources/audio'
SR = 48000
MUSIC_VOL = 0.38


def load(name):
    p = f'{AUD}/{name}.wav'
    if not os.path.exists(p): return None
    a, sr = sf.read(p, dtype='float32', always_2d=True)
    if a.shape[1] == 1: a = np.repeat(a, 2, axis=1)
    if sr != SR:
        n = int(len(a) * SR / sr); x = np.linspace(0, len(a) - 1, n)
        a = np.stack([np.interp(x, np.arange(len(a)), a[:, c]) for c in range(2)], 1).astype('float32')
    return a


def events(logcat):
    ev = []
    for line in open(logcat, errors='ignore'):
        m = re.search(r'\[QaSfx\] (sfx|music) (\S+) ([\d.]+) ([\d.]+)', line)
        if m: ev.append((float(m.group(4)), m.group(1), m.group(2), float(m.group(3))))
    return sorted(ev)


def build_audio(ev, t0, dur, music_hint=None):
    n = int(dur * SR); mix = np.zeros((n, 2), 'float32')
    # müzik: kayıttan önceki son parça + kayıt içindeki geçişler
    tracks = [(t - t0, name) for t, kind, name, v in ev if kind == 'music']
    before = [x for x in tracks if x[0] <= 0]
    seq = ([(0.0, before[-1][1])] if before else ([(0.0, music_hint)] if music_hint else [])) + [x for x in tracks if 0 < x[0] < dur]
    for i, (st, name) in enumerate(seq):
        clip = load(name)
        if clip is None: continue
        end = seq[i + 1][0] if i + 1 < len(seq) else dur
        a, b = int(st * SR), int(end * SR)
        reps = int(np.ceil((b - a) / len(clip))) + 1
        seg = np.tile(clip, (reps, 1))[: b - a] * MUSIC_VOL
        fade = min(len(seg), int(0.6 * SR))
        seg[:fade] *= np.linspace(0, 1, fade)[:, None]
        mix[a:b] += seg
    for t, kind, name, v in ev:
        if kind != 'sfx': continue
        st = t - t0
        if st < 0 or st >= dur: continue
        clip = load(name)
        if clip is None: continue
        a = int(st * SR); b = min(n, a + len(clip))
        mix[a:b] += clip[: b - a] * v
    peak = np.abs(mix).max()
    if peak > 0.98: mix *= 0.98 / peak
    return mix


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    starts = dict(l.split()[:2] for l in open(f'{src}/rec_times.txt'))
    ev = events(f'{src}/logcat.txt')
    for spec in sys.argv[3:]:
        name, rest = spec.split('=')
        parts = rest.split(':'); target = parts[0]
        ss = float(parts[1]) if len(parts) > 1 else 0.0
        dur = float(parts[2]) if len(parts) > 2 else None
        mp4 = f'{src}/{name}.mp4'
        if not os.path.exists(mp4): print('yok', name); continue
        full = float(subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', mp4], capture_output=True, text=True).stdout)
        dur = dur or (full - ss)
        t0 = float(starts[name]) + ss
        hint = 'music_game_0' if any(k in name for k in ('v1', 'v2', 'v5')) else 'music_menu'
        wav = f'/tmp/{name}_mix.wav'
        sf.write(wav, build_audio(ev, t0, dur, hint), SR)
        dst = os.path.join(out, target)
        subprocess.run(['ffmpeg', '-y', '-v', 'error', '-ss', f'{ss}', '-t', f'{dur}', '-i', mp4, '-i', wav,
                        '-map', '0:v', '-map', '1:a', '-vf', 'scale=1080:-2:flags=lanczos,fps=60',
                        '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '18', '-pix_fmt', 'yuv420p',
                        '-c:a', 'aac', '-b:a', '192k', '-shortest', '-movflags', '+faststart', dst], check=True)
        print('✓', target, f'{dur:.1f} sn')


if __name__ == '__main__':
    main()
