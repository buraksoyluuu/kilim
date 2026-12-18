"""Play mağaza girişleri (18.12): Tools/store/listing_ios.json'daki çevirilerden Play başlık/kısa/tam açıklamayı yazar ve
Tools/store/<dil>/play_1..5.png telefon ekran görüntülerini yükler. Yalnız LANGS'taki diller; TR/EN'e dokunmaz.
Ortam: GOOGLE_PLAY_JSON (servis hesabı JSON), LANGS (ör. de-DE,fr-FR,es-ES,es-419,pt-BR), DRY=1 ise yalnız gösterir."""
import json, os, sys
import requests
from google.oauth2 import service_account
from google.auth.transport.requests import Request

PKG = 'com.kilimgames.kilim'
API = f'https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{PKG}'
UP = f'https://androidpublisher.googleapis.com/upload/androidpublisher/v3/applications/{PKG}'
STORE = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'store')
L = json.load(open(os.path.join(STORE, 'listing_ios.json'), encoding='utf-8'))
SRC = {'de-DE': ('de-DE', 'de'), 'fr-FR': ('fr-FR', 'fr'), 'es-ES': ('es-ES', 'es'), 'es-419': ('es-MX', 'es'), 'pt-BR': ('pt-BR', 'pt')}
LANGS = [x.strip() for x in os.environ.get('LANGS', ','.join(SRC)).split(',') if x.strip()]
DRY = os.environ.get('DRY') == '1'

cred = service_account.Credentials.from_service_account_info(json.loads(os.environ['GOOGLE_PLAY_JSON']),
                                                             scopes=['https://www.googleapis.com/auth/androidpublisher'])
cred.refresh(Request())
S = requests.Session(); S.headers['Authorization'] = 'Bearer ' + cred.token

import time
_req = S.request
def _retry(method, url, **kw):
    # Play API arada 5xx veriyor (18.12: 503): 5 kez, artan beklemeyle tekrar dene
    for i in range(5):
        r = _req(method, url, **kw)
        if r.status_code < 500: return r
        print('  tekrar', r.status_code, url.split('/edits/')[-1][:60]); time.sleep(3 * (i + 1))
    return r
S.request = _retry

def ok(r, what):
    if r.status_code >= 300: print('!!', what, r.status_code, r.text[:400]); sys.exit(1)
    return r.json() if r.text else {}

edit = ok(S.post(f'{API}/edits'), 'edit')['id']
print('edit', edit)
for lang in LANGS:
    key, folder = SRC[lang]
    t = L[key]
    body = {'language': lang, 'title': t['name'], 'shortDescription': t['short'], 'fullDescription': t['description']}
    assert len(body['title']) <= 30 and len(body['shortDescription']) <= 80 and len(body['fullDescription']) <= 4000
    print(lang, '›', body['title'], '|', body['shortDescription'])
    if DRY: continue
    ok(S.put(f'{API}/edits/{edit}/listings/{lang}', json=body), f'listing {lang}')
    ok(S.delete(f'{API}/edits/{edit}/listings/{lang}/phoneScreenshots'), f'sil {lang}')
    for k in range(1, 6):
        p = os.path.join(STORE, folder, f'play_{k}.png')
        ok(S.post(f'{UP}/edits/{edit}/listings/{lang}/phoneScreenshots?uploadType=media', data=open(p, 'rb').read(),
                  headers={'Content-Type': 'image/png'}), f'görsel {lang} {k}')
    print('✓', lang, 'metin + 5 ekran görüntüsü')
if DRY:
    S.delete(f'{API}/edits/{edit}'); print('DRY: değişiklik yok'); sys.exit(0)
r = S.post(f'{API}/edits/{edit}:commit')
if r.status_code >= 300:
    try: e = r.json().get('error', {}); print('commit hata:', e.get('status'), '|', ' '.join(e.get('message', '').split())[:400].replace(PKG, 'PKG'))
    except Exception: pass
    r = S.post(f'{API}/edits/{edit}:commit?changesNotSentForReview=true')
print('commit', r.status_code)
if r.status_code >= 300:
    try: e = r.json().get('error', {}); print('commit2 hata:', e.get('status'), '|', ' '.join(e.get('message', '').split())[:400].replace(PKG, 'PKG'))
    except Exception: pass
if r.status_code >= 300: sys.exit(1)
