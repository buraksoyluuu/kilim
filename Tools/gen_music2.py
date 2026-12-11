"""Kilim müzikleri v2: gerçek çalgı örnekleriyle (FluidR3_GM, MIT lisanslı) daha dolgun ses.

Makamlar mikrotonal: segah/eviç perdeleri ayrı MIDI kanallarında pitch-bend ile çalınır.
  menu      Rast (Sol), 84 BPM · ney + kanun arpeji + yaylı dem + def
  game_L0-3 Uşşak (La), 92 BPM · katmanlı: L0 dem+bas · L1 ud ostinatosu · L2 kanun · L3 ney + def (düyek)
            Oyunda desen %25/%50/%75'e ulaştıkça katmanlar açılır.
  win1/win3 kazanma ezgisi (1★ kısa, 3★ coşkulu)
Çalıştır: python3 Tools/gen_music2.py <çıktı_klasörü>   (fluidsynth + fluid-soundfont-gm, mido gerekir)
"""
import os, subprocess, sys
import numpy as np, soundfile as sf
import mido

SF2 = '/usr/share/sounds/sf2/FluidR3_GM.sf2'
SR = 44100
TPB = 480

# GM program numaraları (0 tabanlı)
NEY, KANUN, UD, PAD, CELLO, HARP = 77, 15, 24, 49, 42, 46


class Song:
    def __init__(self, bpm):
        self.bpm = bpm
        self.ev = []        # (tick, kanal, mesaj)
        self.chan = {}      # (çalgı, bükme_sent) -> kanal
        self.next = 0

    def ch(self, prog, cents):
        key = (prog, cents)
        if key not in self.chan:
            c = self.next if self.next < 9 else self.next + 1
            self.next += 1
            self.chan[key] = c
            self.ev.append((0, c, mido.Message('program_change', channel=c, program=prog)))
            bend = int(round(cents / 200 * 8191))
            self.ev.append((0, c, mido.Message('pitchwheel', channel=c, pitch=bend)))
            self.ev.append((0, c, mido.Message('control_change', channel=c, control=91, value=70)))   # yankı
            self.ev.append((0, c, mido.Message('control_change', channel=c, control=93, value=20)))
        return self.chan[key]

    def note(self, prog, midi, cents, beat, dur, vel, vol=100):
        c = self.ch(prog, cents)
        t0 = int(beat * TPB); t1 = int((beat + dur) * TPB)
        self.ev.append((t0, c, mido.Message('note_on', channel=c, note=midi, velocity=max(1, min(127, int(vel))))))
        self.ev.append((t1, c, mido.Message('note_off', channel=c, note=midi, velocity=0)))

    def drum(self, key, beat, vel):
        t0 = int(beat * TPB)
        self.ev.append((t0, 9, mido.Message('note_on', channel=9, note=key, velocity=int(vel))))
        self.ev.append((t0 + 120, 9, mido.Message('note_off', channel=9, note=key, velocity=0)))

    def volume(self, prog, cents, v):
        c = self.ch(prog, cents)
        self.ev.append((0, c, mido.Message('control_change', channel=c, control=7, value=v)))

    def save(self, path, total_beats):
        mf = mido.MidiFile(ticks_per_beat=TPB)
        tr = mido.MidiTrack(); mf.tracks.append(tr)
        tr.append(mido.MetaMessage('set_tempo', tempo=mido.bpm2tempo(self.bpm)))
        self.ev.append((int(total_beats * TPB), 0, mido.Message('control_change', channel=0, control=123, value=0)))
        last = 0
        for t, c, m in sorted(self.ev, key=lambda e: (e[0], 0 if e[2].type != 'note_on' else 1)):
            tr.append(m.copy(time=t - last)); last = t
        mf.save(path)


# Makam dizileri: (yarım ses, sent) — derece 1..8 ve ötesi
RAST = [(0, 0), (2, 0), (4, -35), (5, 0), (7, 0), (9, 0), (11, -20), (12, 0)]      # Sol rast
USSAK = [(0, 0), (2, -45), (3, 0), (5, 0), (7, 0), (8, 0), (10, 0), (12, 0)]       # La uşşak (segah ~ Si yarım bemol)


def deg(scale, root, d):
    """d: 1 tabanlı derece; 0 ve altı/8 ve üstü oktav kaydırır."""
    o, i = divmod(d - 1, 7)
    semi, cents = scale[i]
    return root + 12 * o + semi, cents


def play(song, prog, scale, root, d, beat, dur, vel):
    m, c = deg(scale, root, d)
    song.note(prog, m, c, beat, dur, vel)


def render(mid, wav, gain=0.55):
    subprocess.run(['fluidsynth', '-ni', '-g', str(gain), '-r', str(SR), '-F', wav, SF2, mid], check=True,
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def loop_fix(wav, beats, bpm, tail=3.0):
    """Döngü: kayıt uzunluğuna kırp, sona taşan yankıyı başa ekle (kesintisiz döngü)."""
    a, sr = sf.read(wav, always_2d=True)
    n = int(round(beats * 60 / bpm * sr))
    body = a[:n].copy()
    over = a[n:n + int(tail * sr)]
    body[:len(over)] += over
    return body


def normalize(a, peak=0.89):
    return a * (peak / (np.abs(a).max() + 1e-9))


# ------------------------------------------------------------------ menü: Rast
def menu(out):
    s = Song(84); R = 55  # Sol (G3)
    bars = 16; B = 4
    # dem: yaylılar + çello bordun (1–5), 9–12. ölçüler 4. derece (Do) üzerinde
    for b in range(bars):
        t = b * B
        root_deg = 4 if 8 <= b < 12 else 1
        for d, v in ((root_deg, 46), (root_deg + 4, 40)):
            m, c = deg(RAST, R, d); s.note(PAD, m, c, t, 4, v)
        m, c = deg(RAST, R - 12, root_deg); s.note(CELLO, m, c, t, 4, 52)
    # kanun arpeji (sekizlik), 3. ölçüden itibaren
    arp = [1, 5, 8, 5, 3, 5, 8, 10]
    for b in range(2, bars):
        base = 4 if 8 <= b < 12 else 1
        for k, d in enumerate(arp):
            v = 62 + (10 if k == 0 else 0) - (8 if k % 2 else 0)
            play(s, KANUN, RAST, R, base + d - 1, b * B + k * 0.5, 0.6, v)
    # ney ezgisi: dört cümle (derece, vuruş)
    phrases = [
        [(5, 2), (6, 1), (5, 1), (4, 1), (3, 1), (2, 2), (3, 1), (4, 1), (5, 2), (3, 1.5), (2, 0.5), (1, 4)],
        [(5, 1), (6, 1), (7, 1), (8, 1), (8, 2), (7, 1), (6, 1), (5, 2), (6, 1), (5, 1), (4, 4)],
        [(8, 1.5), (9, 0.5), (8, 1), (7, 1), (6, 2), (5, 2), (6, 1), (7, 1), (8, 1), (6, 1), (5, 4)],
        [(5, 1), (4, 1), (3, 1), (4, 1), (5, 2), (3, 2), (2, 1), (3, 1), (2, 1), (1, 1), (1, 4)],
    ]
    t = 2 * B
    for ph in phrases[:3]:
        for d, du in ph:
            play(s, NEY, RAST, R + 12, d, t, du * 0.95, 78); t += du
        t = (int(t / B) + 1) * B if t % B else t
    for d, du in phrases[3]:
        if t >= bars * B: break
        play(s, NEY, RAST, R + 12, d, t, du * 0.95, 74); t += du
    # def: 5. ölçüden; düm 1'de, tek 3'te ve 4'ün arasında; zilli tef sekizlik çok hafif
    for b in range(4, bars):
        t = b * B
        s.drum(64, t, 70); s.drum(63, t + 2, 52); s.drum(63, t + 3.5, 46)
        for k in range(8): s.drum(54, t + k * 0.5, 22 if k % 2 else 30)
    mid = out + '/menu.mid'; s.save(mid, bars * B + 8); render(mid, out + '/menu_raw.wav')
    a = normalize(loop_fix(out + '/menu_raw.wav', bars * B, 84))
    sf.write(out + '/music_menu.wav', a, SR)
    return a


# ------------------------------------------------------------------ oyun: Uşşak, katmanlar
def game_layers(out):
    bpm = 92; R = 57; bars = 16; B = 4; total = bars * B
    layers = []
    for L in range(4):
        s = Song(bpm)
        for b in range(bars):
            t = b * B
            sec = b // 4 % 4                     # 4 ölçülük bölümler: I · IV · V · I
            base = [1, 4, 5, 1][sec]
            if L == 0:   # dem + yumuşak bas
                for d, v in ((base, 44), (base + 4, 36)):
                    m, c = deg(USSAK, R - 12, d); s.note(PAD, m, c, t, 4, v)
                for k in (0, 2):
                    m, c = deg(USSAK, R - 24, base); s.note(UD, m, c, t + k, 1.6, 70)
            elif L == 1:  # ud ostinatosu (düyek hissi: 1 . 3 4 . 6 7 .)
                pat = [(0, 0), (1, 2), (1.5, 1), (2.5, 2), (3, 4), (3.5, 2)]
                for off, dd in pat:
                    m, c = deg(USSAK, R - 12, base + dd); s.note(UD, m, c, t + off, 0.45, 64 if off == 0 else 54)
            elif L == 2:  # kanun on altılık arpeji (her yarım ölçüde yön değişir)
                seq = [1, 3, 5, 8, 5, 3, 5, 8]
                for k in range(16):
                    d = base + seq[k % 8] - 1 + (7 if k >= 8 and b % 2 else 0)
                    m, c = deg(USSAK, R, d); s.note(KANUN, m, c, t + k * 0.25, 0.3, 50 + (8 if k % 4 == 0 else 0))
            elif L == 3:  # def (düyek: düm tek tek düm tek) + ney
                for off, key, v in ((0, 64, 72), (1, 63, 50), (1.5, 63, 44), (2, 64, 66), (3, 63, 54), (3.5, 54, 30)):
                    s.drum(key, t + off, v)
        if L == 3:
            phrases = [[(5, 1), (4, 1), (3, 1), (2, 1), (3, 2), (1, 2)], [(4, 1), (5, 1), (6, 1), (5, 1), (4, 2), (3, 2)],
                       [(5, 1.5), (6, 0.5), (7, 1), (8, 1), (7, 2), (5, 2)], [(4, 1), (3, 1), (2, 1), (3, 1), (2, 2), (1, 2)]]
            t = 0
            for rep in range(2):
                for ph in phrases:
                    for d, du in ph:
                        m, c = deg(USSAK, R + 12, d); s.note(NEY, m, c, t, du * 0.95, 74); t += du
                    t += 2   # nefes
        mid = f'{out}/game_L{L}.mid'; s.save(mid, total + 8); render(mid, f'{out}/game_L{L}_raw.wav')
        layers.append(loop_fix(f'{out}/game_L{L}_raw.wav', total, bpm))
    n = min(len(x) for x in layers); layers = [x[:n] for x in layers]
    peak = np.abs(sum(layers)).max() + 1e-9
    for i, x in enumerate(layers):
        sf.write(f'{out}/music_game_L{i}.wav', x * (0.89 / peak), SR)
    return [x * (0.89 / peak) for x in layers]


# ------------------------------------------------------------------ kazanma ezgileri
def wins(out):
    for name, big in (('win1', False), ('win3', True)):
        s = Song(110); R = 55
        up = [1, 3, 5, 8] if not big else [1, 2, 3, 4, 5, 6, 7, 8, 10, 12]
        for k, d in enumerate(up): play(s, KANUN, RAST, R + 12, d, k * 0.25, 0.8, 80)
        t = len(up) * 0.25
        for d in (1, 5, 8): play(s, HARP, RAST, R, d, t, 3, 70)
        play(s, NEY, RAST, R + 12, 8, t, 2.5 if big else 1.6, 86)
        if big:
            for k in range(6): s.drum(63 if k % 2 else 64, k * 0.25, 60)
            s.drum(54, t, 70); s.drum(64, t, 80)
        mid = f'{out}/{name}.mid'; s.save(mid, t + 4); render(mid, f'{out}/{name}_raw.wav')
        a, _ = sf.read(f'{out}/{name}_raw.wav', always_2d=True)
        nz = np.where(np.abs(a).max(1) > 1e-3)[0]; a = a[: nz[-1] + 1] if len(nz) else a
        sf.write(f'{out}/{name}.wav', normalize(a, 0.85), SR)


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '/tmp/music2'
    os.makedirs(out, exist_ok=True)
    menu(out); game_layers(out); wins(out)
    print('ok', out)
