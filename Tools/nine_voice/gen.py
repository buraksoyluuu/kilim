"""Nine'nin sesi (Gemini TTS) örnekleri. Ortam: GEMINI_API_KEY, VOICES (virgülle), OUT (dizin).
Her ses için her söz ayrı .ogg ve hepsi arka arkaya tek bir örnek dosyası üretir. Anahtar loglanmaz."""
import base64, json, os, subprocess, sys, time
import requests
KEY = os.environ['GEMINI_API_KEY']
D = os.path.dirname(os.path.abspath(__file__))
L = json.load(open(os.path.join(D, 'lines.json'), encoding='utf-8'))
OUT = os.environ.get('OUT', 'out'); os.makedirs(OUT, exist_ok=True)
VOICES = [v.strip() for v in os.environ.get('VOICES', 'Gacrux,Sulafat,Achernar').split(',') if v.strip()]
H = {'x-goog-api-key': KEY, 'Content-Type': 'application/json'}
B = 'https://generativelanguage.googleapis.com/v1beta'

models = [m['name'].split('/')[-1] for m in requests.get(f'{B}/models?pageSize=200', headers=H).json().get('models', [])]
tts = [m for m in models if 'tts' in m]
print('TTS modelleri:', tts)
pref = sorted([m for m in tts if 'flash' in m and 'lite' not in m], reverse=True) + tts   # ücretsiz katmanda pro yok (429)
MODEL = os.environ.get('MODEL') or (pref[0] if pref else 'gemini-2.5-flash-preview-tts')
print('model:', MODEL)

def say(text, voice):
    body = {'contents': [{'parts': [{'text': L['style'] + '\n' + text}]}],
            'generationConfig': {'responseModalities': ['AUDIO'],
                                 'speechConfig': {'voiceConfig': {'prebuiltVoiceConfig': {'voiceName': voice}}}}}
    for i in range(5):
        r = requests.post(f'{B}/models/{MODEL}:generateContent', headers=H, json=body, timeout=120)
        if r.status_code == 200: break
        print('  tekrar', r.status_code, r.text[:200].replace(KEY, '***')); time.sleep(25 * (i + 1))
    else: sys.exit(1)
    d = r.json()['candidates'][0]['content']['parts'][0]['inlineData']
    return base64.b64decode(d['data']), d.get('mimeType', '')

for v in VOICES:
    parts = []
    for name, text in L['lines']:
        pcm, mt = say(text, v)
        raw = f'{OUT}/{v}_{name}.pcm'; open(raw, 'wb').write(pcm)
        rate = '24000'
        if 'rate=' in mt: rate = mt.split('rate=')[1].split(';')[0]
        ogg = f'{OUT}/{v}_{name}.ogg'
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 's16le', '-ar', rate, '-ac', '1', '-i', raw, '-c:a', 'libopus', '-b:a', '40k', ogg], check=True)
        parts.append(raw); print('✓', v, name, len(pcm) // 48000, 'sn')
        time.sleep(21)   # ücretsiz katman dakika sınırı
    # tümü tek dosya, aralarda 0.7 sn sessizlik
    sil = b'\0' * int(24000 * 2 * 0.7)
    allpcm = b''.join(open(p, 'rb').read() + sil for p in parts)
    open(f'{OUT}/{v}_hepsi.pcm', 'wb').write(allpcm)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 's16le', '-ar', '24000', '-ac', '1', '-i', f'{OUT}/{v}_hepsi.pcm', '-c:a', 'libmp3lame', '-b:a', '96k', f'{OUT}/Nine_{v}.mp3'], check=True)
for f in os.listdir(OUT):
    if f.endswith('.pcm'): os.remove(os.path.join(OUT, f))
print('bitti')
