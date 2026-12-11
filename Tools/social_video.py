"""Kare kare kaydedilmiş (QaCapture, 60 fps) emülatör videolarına oyunun sesini ekler.
Kullanım: python3 Tools/social_video.py <emu_klasörü> <çıktı_klasörü> <kayıt_adı=çıktı_adı> ...
Ses olayları logcat'te: "[QaSfx] sfx|music <ad> <ses> <oyun_zamanı> <duvar>", "[QaSfx] capstart <oyun_zamanı>", "[QaSfx] capdone".
Oyun zamanı kayıtta kare/60 olduğu için sesler kareye tam oturur.
"""
import os, re, subprocess, sys
import numpy as np
import soundfile as sf

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
AUD = f'{R}/Unity/Kilim/Assets/Kilim/Resources/audio'
SR = 48000
MUSIC_VOL = 0.38
_cache = {}


def load(name):
    if name in _cache: return _cache[name]
    p = f'{AUD}/{name}.wav'
    a = None
    if os.path.exists(p):
        a, sr = sf.read(p, dtype='float32', always_2d=True)
        if a.shape[1] == 1: a = np.repeat(a, 2, axis=1)
        if sr != SR:
            n = int(len(a) * SR / sr); x = np.linspace(0, len(a) - 1, n)
            a = np.stack([np.interp(x, np.arange(len(a)), a[:, c]) for c in range(2)], 1).astype('float32')
    _cache[name] = a
    return a


def sessions(logcat):
    """Her kayıt (capstart..capdone) için: (capstart oyun zamanı, o oturumdaki olaylar)."""
    out, cur = [], []
    for line in open(logcat, errors='ignore'):
        m = re.search(r'\[QaSfx\] (\w+)(.*)', line)
        if not m: continue
        kind, rest = m.group(1), m.group(2).split()
        if kind in ('sfx', 'music') and len(rest) >= 3:
            cur.append((kind, rest[0], float(rest[1]), float(rest[2])))
        elif kind == 'capstart':
            cur.append(('start', '', 0.0, float(rest[0])))
        elif kind == 'capdone':
            out.append(cur); cur = []
    return out


def build_audio(ev, dur):
    st = next((t for k, _, _, t in ev if k == 'start'), 0.0)
    n = int(dur * SR); mix = np.zeros((n, 2), 'float32')
    music = [(t - st, name) for k, name, _, t in ev if k == 'music']
    before = [x for x in music if x[0] <= 0]
    seq = ([(0.0, before[-1][1])] if before else []) + [x for x in music if 0 < x[0] < dur]
    for i, (s0, name) in enumerate(seq):
        clip = load(name)
        if clip is None: continue
        e0 = seq[i + 1][0] if i + 1 < len(seq) else dur
        a, b = int(s0 * SR), int(e0 * SR)
        off = int(max(0, -min(0, s0)) * SR)
        reps = int(np.ceil((b - a) / len(clip))) + 1
        seg = np.tile(clip, (reps, 1))[: b - a] * MUSIC_VOL
        f = min(len(seg), int(0.5 * SR)); seg[:f] *= np.linspace(0, 1, f)[:, None]
        mix[a:b] += seg
    for k, name, v, t in ev:
        if k != 'sfx': continue
        s0 = t - st
        if s0 < 0 or s0 >= dur: continue
        clip = load(name)
        if clip is None: continue
        a = int(s0 * SR); b = min(n, a + len(clip)); mix[a:b] += clip[: b - a] * v
    tail = int(min(1.2, dur / 4) * SR); mix[-tail:] *= np.linspace(1, 0, tail)[:, None]
    peak = np.abs(mix).max()
    if peak > 0.97: mix *= 0.97 / peak
    return mix


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    order = [l.split()[0] for l in open(f'{src}/order.txt')] if os.path.exists(f'{src}/order.txt') else None
    ses = sessions(f'{src}/logcat.txt')
    for i, spec in enumerate(sys.argv[3:]):
        name, target = spec.split('=')
        mp4 = f'{src}/{name}.mp4'
        if not os.path.exists(mp4): print('yok', name); continue
        idx = order.index(name) if order else i
        ev = ses[idx] if idx < len(ses) else []
        dur = float(subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', mp4], capture_output=True, text=True).stdout)
        wav = f'/tmp/{name}_mix.wav'
        sf.write(wav, build_audio(ev, dur), SR)
        subprocess.run(['ffmpeg', '-y', '-v', 'error', '-i', mp4, '-i', wav, '-map', '0:v', '-map', '1:a', '-c:v', 'copy',
                        '-c:a', 'aac', '-b:a', '192k', '-shortest', '-movflags', '+faststart', os.path.join(out, target)], check=True)
        print('✓', target, f'{dur:.1f} sn', len([e for e in ev if e[0] == 'sfx']), 'ses')


if __name__ == '__main__':
    main()
