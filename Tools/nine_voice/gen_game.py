"""Oyun içi Nine sesleri: game_lines.json'daki her söz için ayrı .ogg (Vorbis) üretir.
Çıktı: OUT/<dil>/<olay>_<n>.ogg. Baştaki/sondaki sessizlik kırpılır. Yönergenin de okunduğu (fazla uzun) çıktılar yeniden üretilir.
Ortam: GEMINI_API_KEY, MODEL (varsayılan gemini-3.1-flash-tts-preview: Burak'ın seçtiği "Teyze 1"), OUT."""
import base64, json, os, subprocess, sys, time
import requests
KEY = os.environ['GEMINI_API_KEY']
D = os.path.dirname(os.path.abspath(__file__))
G = json.load(open(os.path.join(D, 'game_lines.json'), encoding='utf-8'))
OUT = os.environ.get('OUT', 'out')
MODEL = os.environ.get('MODEL') or 'gemini-3.1-flash-tts-preview'
H = {'x-goog-api-key': KEY, 'Content-Type': 'application/json'}
B = 'https://generativelanguage.googleapis.com/v1beta'
TRIM = 'silenceremove=start_periods=1:start_threshold=-45dB,areverse,silenceremove=start_periods=1:start_threshold=-45dB,areverse,apad=pad_dur=0.15'

def tts(text, voice):
    body = {'contents': [{'parts': [{'text': text}]}],
            'generationConfig': {'responseModalities': ['AUDIO'], 'speechConfig': {'voiceConfig': {'prebuiltVoiceConfig': {'voiceName': voice}}}}}
    for i in range(6):
        r = requests.post(f'{B}/models/{MODEL}:generateContent', headers=H, json=body, timeout=180)
        if r.status_code == 200:
            d = r.json()['candidates'][0]['content']['parts'][0]['inlineData']
            mt = d.get('mimeType', '')
            return base64.b64decode(d['data']), int(mt.split('rate=')[1].split(';')[0]) if 'rate=' in mt else 24000
        print('  tekrar', r.status_code); time.sleep(10 * (i + 1))
    raise SystemExit('TTS başarısız')

bad = 0
for lang, cfg in G.items():
    os.makedirs(f'{OUT}/{lang}', exist_ok=True)
    for key, lines in cfg['lines'].items():
        for n, line in enumerate(lines, 1):
            limit = len(line) / 5.0 + 4.0   # çok yavaş okuma bile bunu geçmez; geçiyorsa yönerge de okunmuş demektir
            for attempt in range(4):
                pcm, rate = tts(cfg['style'] + '\n\n' + line, cfg['voice'])
                sec = len(pcm) / (rate * 2)
                if sec <= limit: break
                print(f'  uzun ({sec:.1f} sn > {limit:.1f}), yeniden:', lang, key, n)
            else:
                bad += 1
            raw = f'{OUT}/x.pcm'; open(raw, 'wb').write(pcm)
            dst = f'{OUT}/{lang}/{key}_{n}.ogg'
            subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 's16le', '-ar', str(rate), '-ac', '1', '-i', raw, '-af', TRIM,
                            '-c:a', 'libvorbis', '-q:a', '3', dst], check=True)
            os.remove(raw)
            print(f'✓ {lang} {key}_{n} {sec:.1f} sn')
print('uzun kalan:', bad)
