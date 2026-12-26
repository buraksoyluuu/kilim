"""Play: lacivert vitrin (ikon, öne çıkan görsel, 5 telefon ekranı; tüm giriş dilleri) ve/veya üretim sürümü, tek düzenlemede.
Not (21.12): servis hesabının üretime yayın izni yok; RELEASE ile commit 403 verir, üretim sürümü Play Console'dan.
Ortam: GOOGLE_PLAY_JSON, IMAGES=1, RELEASE=<versionCode> (boşsa sürüm yok), FRACTION (boş = %100), DRY=1."""
import json, os, sys, time
import requests
from google.oauth2 import service_account
from google.auth.transport.requests import Request

PKG = 'com.kilimgames.kilim'
API = f'https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{PKG}'
UP = f'https://androidpublisher.googleapis.com/upload/androidpublisher/v3/applications/{PKG}'
STORE = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'store')
FOLDER = {'tr': 'tr', 'en': 'en', 'de': 'de', 'fr': 'fr', 'es': 'es', 'pt': 'pt'}
IMAGES = os.environ.get('IMAGES') == '1'
RELEASE = os.environ.get('RELEASE', '').strip()
FRACTION = os.environ.get('FRACTION', '').strip()
DRY = os.environ.get('DRY') == '1'
# Sürüm notu: iOS "yenilikler" metninden (Tools/store/listing_ios.json), Play dil kodlarıyla; en fazla 500 karakter
_IOS = json.load(open(os.path.join(os.path.dirname(__file__), 'store', 'listing_ios.json'), encoding='utf-8'))
_MAP = {'tr': 'tr-TR', 'en-US': 'en-US', 'de-DE': 'de-DE', 'fr-FR': 'fr-FR', 'es-ES': 'es-ES', 'es-MX': 'es-419', 'pt-BR': 'pt-BR'}
NOTES = {_MAP[k]: v['whatsNew'][:500] for k, v in _IOS.items() if k in _MAP and isinstance(v, dict) and v.get('whatsNew')}

cred = service_account.Credentials.from_service_account_info(json.loads(os.environ['GOOGLE_PLAY_JSON']),
                                                             scopes=['https://www.googleapis.com/auth/androidpublisher'])
cred.refresh(Request())
S = requests.Session(); S.headers['Authorization'] = 'Bearer ' + cred.token
_req = S.request
def _retry(method, url, **kw):
    for i in range(5):
        r = _req(method, url, **kw)
        if r.status_code < 500: return r
        print('  tekrar', r.status_code); time.sleep(3 * (i + 1))
    return r
S.request = _retry
def ok(r, what):
    if r.status_code >= 300: print('!!', what, r.status_code, r.text[:500]); sys.exit(1)
    return r.json() if r.text else {}
def png(p): return open(p, 'rb').read()

edit = ok(S.post(f'{API}/edits'), 'edit')['id']
langs = [l['language'] for l in ok(S.get(f'{API}/edits/{edit}/listings'), 'listings').get('listings', [])]
if 'en-US' not in langs:
    # İngilizce giriş yoktu: İngilizce kullanıcılar Türkçe sayfa görüyordu. App Store metninden oluştur.
    L = json.load(open(os.path.join(STORE, 'listing_ios.json'), encoding='utf-8'))['en-US']
    body = {'language': 'en-US', 'title': 'Kilim: Pattern Puzzle', 'shortDescription': "Weave Anatolian kilim patterns piece by piece and restore Grandma's home!", 'fullDescription': L['description'][:4000]}
    print('en-US girişi eklenecek ›', body['title'], '|', body['shortDescription'])
    if not DRY: ok(S.put(f'{API}/edits/{edit}/listings/en-US', json=body), 'en-US giriş')
    langs.append('en-US')
print('diller:', langs)
if IMAGES:
    for lang in langs:
        folder = FOLDER.get(lang.split('-')[0])
        if not folder: print('  atla', lang); continue
        files = [os.path.join(STORE, 'icon_512.png'), os.path.join(STORE, folder, 'play_feature.png')] + \
                [os.path.join(STORE, folder, f'play_{k}.png') for k in range(1, 6)]
        assert all(os.path.exists(f) for f in files), files
        print(lang, '›', folder, '(ikon + öne çıkan + 5 ekran)')
        if DRY: continue
        for kind, paths in (('icon', files[:1]), ('featureGraphic', files[1:2]), ('phoneScreenshots', files[2:])):
            ok(S.delete(f'{API}/edits/{edit}/listings/{lang}/{kind}'), f'sil {lang} {kind}')
            for p in paths:
                ok(S.post(f'{UP}/edits/{edit}/listings/{lang}/{kind}?uploadType=media', data=png(p),
                          headers={'Content-Type': 'image/png'}), f'yükle {lang} {kind}')
        print('✓', lang)
if RELEASE:
    rel = {'versionCodes': [RELEASE], 'status': 'completed' if not FRACTION else 'inProgress',
           'releaseNotes': [{'language': k, 'text': v} for k, v in NOTES.items()]}
    if FRACTION: rel['userFraction'] = float(FRACTION)
    print('üretim ›', rel['versionCodes'], rel['status'], FRACTION or '%100')
    if not DRY: ok(S.put(f'{API}/edits/{edit}/tracks/production', json={'track': 'production', 'releases': [rel]}), 'üretim')
if DRY:
    S.delete(f'{API}/edits/{edit}'); print('DRY: değişiklik yok'); sys.exit(0)
r = S.post(f'{API}/edits/{edit}:commit')
print('commit', r.status_code, r.text[:400].replace(PKG, 'PKG'))
if r.status_code >= 300: sys.exit(1)
print('✓ gönderildi (Google incelemesine)')
