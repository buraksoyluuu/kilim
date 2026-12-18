"""Nine'nin sesi (Gemini TTS) örnekleri. Ortam: GEMINI_API_KEY, VOICES (virgülle), MODEL, OUT.
Ücretsiz katmanın günlük istek sınırı düşük: her ses için TEK istekte tüm sözler okunur (Nine_<ses>.mp3).
Anahtar loglanmaz."""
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
cands = ([os.environ['MODEL']] if os.environ.get('MODEL') else []) + sorted([m for m in tts if 'flash' in m and 'lite' not in m], reverse=True) + [m for m in tts if 'lite' in m]
print('denenecek modeller:', cands)
text = L['style'] + '\n\n' + '\n\n'.join(t for _, t in L['lines'])
ok_any = False
for v in VOICES:
    body = {'contents': [{'parts': [{'text': text}]}],
            'generationConfig': {'responseModalities': ['AUDIO'], 'speechConfig': {'voiceConfig': {'prebuiltVoiceConfig': {'voiceName': v}}}}}
    got = None
    for m in cands:   # her modelin günlük kotası ayrı: 429'da sıradakine geç
        r = requests.post(f'{B}/models/{m}:generateContent', headers=H, json=body, timeout=300)
        if r.status_code == 200: got = (m, r.json()); break
        print('  ', v, m, r.status_code)
        time.sleep(5)
    if not got: continue
    m, j = got
    d = j['candidates'][0]['content']['parts'][0]['inlineData']
    pcm = base64.b64decode(d['data']); mt = d.get('mimeType', '')
    rate = mt.split('rate=')[1].split(';')[0] if 'rate=' in mt else '24000'
    open(f'{OUT}/a.pcm', 'wb').write(pcm)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 's16le', '-ar', rate, '-ac', '1', '-i', f'{OUT}/a.pcm', '-c:a', 'libmp3lame', '-b:a', '96k', f'{OUT}/Nine_{v}.mp3'], check=True)
    os.remove(f'{OUT}/a.pcm'); ok_any = True
    print('✓', v, m, round(len(pcm) / (int(rate) * 2), 1), 'sn')
    time.sleep(25)
print('bitti' if ok_any else 'hiç ses üretilemedi')
sys.exit(0 if ok_any else 1)
