"""App Store sürümünü incelemeye gönderilecek hâle getirir (idempotent; GÖNDERMEZ).
Telif beyanı, gizlilik/destek bağlantıları, telif hakkı, yaş derecelendirmesi, inceleme bilgisi, fiyat (ücretsiz),
ülke erişimi, ekran görüntüleri (TR/EN 6,7"), satın alma ürünlerinin inceleme görseli ve en son derlemenin bağlanması.
Ortam: APPSTORE_KEY_ID, APPSTORE_ISSUER_ID, APPSTORE_P8. İsteğe bağlı: BUILD (derleme numarası, boşsa en son geçerli)."""
import hashlib, io, os, re, time, requests, jwt
from PIL import Image, ImageDraw, ImageFont

BUNDLE = 'app.kilim.game'
API = 'https://api.appstoreconnect.apple.com'
BASE = 'https://kilim-api.kilimgame.workers.dev'
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STORE = os.path.join(ROOT, 'Tools', 'store')
REVIEW_NOTES = (
    "Kilim is an offline-first pattern puzzle: drag pieces from the tray onto the board to recreate the target kilim pattern "
    "shown at the top right. No account or login is needed; a random anonymous ID is created on first launch.\n"
    "In-app purchases (coins, lives, piggy bank, Gold Path season pass, No Ads, Starter Pack) are in the Shop (bottom right on "
    "the home screen) and in the lives/coins popups. Rewarded ads are optional and are always behind a button.\n"
    "Ages: a neutral birth-year screen appears right after the first puzzle (level 1 takes about one minute; no ads, "
    "tracking or analytics run before it). Players under 18 get non-personalized, child-safe ads and no analytics; "
    "the App Tracking Transparency prompt is shown to players 18+ immediately after that birth-year screen. For players under 18 "
    "(or when no age was given) purchases are behind a parent check (a multiplication question) and an extra real-money "
    "confirmation; players 18+ go straight to the App Store payment sheet. Leaderboard nicknames are assigned by the system "
    "(no user-generated text).")


def token():
    key = os.environ['APPSTORE_P8'].strip()
    if 'BEGIN' not in key or '\n' not in key:
        body = re.sub(r'-----[^-]+-----|\s', '', key)
        key = '-----BEGIN PRIVATE KEY-----\n' + '\n'.join(body[i:i + 64] for i in range(0, len(body), 64)) + '\n-----END PRIVATE KEY-----\n'
    now = int(time.time())
    return jwt.encode({'iss': os.environ['APPSTORE_ISSUER_ID'], 'iat': now, 'exp': now + 1100, 'aud': 'appstoreconnect-v1'},
                      key, algorithm='ES256', headers={'kid': os.environ['APPSTORE_KEY_ID'], 'typ': 'JWT'})


S = requests.Session()
S.headers['Authorization'] = 'Bearer ' + token()
PROBLEMS = []


def call(m, path, body=None, ok=(200, 201, 204), quiet=False):
    r = S.request(m, API + path, json=body)
    if r.status_code not in ok:
        if not quiet:
            print(f'!! {m} {path} → {r.status_code} {r.text[:700]}')
        return None
    return r.json() if r.text else {}


def pages(path):
    out = []
    while path:
        j = call('GET', path)
        if not j:
            break
        out += j['data']
        nxt = j.get('links', {}).get('next')
        path = nxt.replace(API, '') if nxt else None
    return out


def upload(reserved, data):
    for op in reserved['data']['attributes']['uploadOperations']:
        hdr = {h['name']: h['value'] for h in op.get('requestHeaders', [])}
        chunk = data[op['offset']:op['offset'] + op['length']]
        r = requests.request(op['method'], op['url'], headers=hdr, data=chunk)
        if r.status_code >= 300:
            print('!! upload', r.status_code, r.text[:200])
            return False
    return True


app = call('GET', f'/v1/apps?filter[bundleId]={BUNDLE}')['data'][0]
aid = app['id']
print('app', aid)

# 1) Telif beyanı: üçüncü taraf içerik yok
if app['attributes'].get('contentRightsDeclaration') != 'DOES_NOT_USE_THIRD_PARTY_CONTENT':
    call('PATCH', f'/v1/apps/{aid}', {'data': {'type': 'apps', 'id': aid, 'attributes': {'contentRightsDeclaration': 'DOES_NOT_USE_THIRD_PARTY_CONTENT'}}})
print('✓ telif beyanı')

# 2) Gizlilik bağlantısı (uygulama bilgisi, dil başına) + yaş derecelendirmesi
_infos = pages(f'/v1/apps/{aid}/appInfos')
_st = lambda i: i['attributes'].get('state') or i['attributes'].get('appStoreState') or ''
print('  uygulama bilgileri', [_st(i) for i in _infos])
_ed = [i for i in _infos if _st(i) in ('PREPARE_FOR_SUBMISSION', 'DEVELOPER_REJECTED', 'REJECTED', 'METADATA_REJECTED', 'INVALID_BINARY')]
info = (_ed or [i for i in _infos if _st(i) not in ('READY_FOR_DISTRIBUTION', 'READY_FOR_SALE', 'REPLACED_WITH_NEW_INFO')] or _infos)[0]
for l in pages(f'/v1/appInfos/{info["id"]}/appInfoLocalizations'):
    url = f'{BASE}/gizlilik' if l['attributes']['locale'].startswith('tr') else f'{BASE}/privacy'
    if l['attributes'].get('privacyPolicyUrl') != url:
        call('PATCH', f'/v1/appInfoLocalizations/{l["id"]}', {'data': {'type': 'appInfoLocalizations', 'id': l['id'], 'attributes': {'privacyPolicyUrl': url}}})
print('✓ gizlilik bağlantısı')

decl = call('GET', f'/v1/appInfos/{info["id"]}/ageRatingDeclaration')['data']
ENUMS = {'alcoholTobaccoOrDrugUseOrReferences', 'contests', 'gamblingSimulated', 'gunsOrOtherWeapons', 'horrorOrFearThemes',
         'matureOrSuggestiveThemes', 'medicalOrTreatmentInformation', 'profanityOrCrudeHumor', 'sexualContentGraphicAndNudity',
         'sexualContentOrNudity', 'violenceCartoonOrFantasy', 'violenceRealistic', 'violenceRealisticProlongedGraphicOrSadistic'}
SKIP = {'kidsAgeBand', 'ageRatingOverride', 'ageRatingOverrideV2', 'koreaAgeRatingOverride', 'developerAgeRatingInfoUrl', 'gracRatingClassificationNumber'}
attrs = {}
for k in decl['attributes']:
    if k in SKIP:
        continue
    attrs[k] = 'NONE' if k in ENUMS else (k == 'advertising')   # yalnızca "reklam var" evet; geri kalan hepsi hayır/yok
for _ in range(10):
    r = S.patch(API + f'/v1/ageRatingDeclarations/{decl["id"]}', json={'data': {'type': 'ageRatingDeclarations', 'id': decl['id'], 'attributes': attrs}})
    if r.status_code == 200:
        print('✓ yaş derecelendirmesi', {k: v for k, v in attrs.items() if v not in ('NONE', False)})
        break
    m = re.search(r"attribute '(\w+)'\. Expected a (\w+)", r.text)
    if m:
        attrs[m.group(1)] = False if m.group(2) == 'BOOLEAN' else 'NONE'
        continue
    m = re.search(r"attribute '(\w+)' cannot be set", r.text)
    if m:
        attrs.pop(m.group(1), None)
        continue
    print('  yaş', r.status_code, r.text[:500])
    PROBLEMS.append('yaş derecelendirmesi')
    break

# 3) Sürüm: telif hakkı, destek bağlantısı, inceleme bilgisi, ekran görüntüleri
_vs = pages(f'/v1/apps/{aid}/appStoreVersions?filter[platform]=IOS')
print('  sürümler', [(v['attributes'].get('versionString'), v['attributes'].get('appStoreState'), v['attributes'].get('appVersionState')) for v in _vs])
ver = [v for v in _vs
       if (v['attributes'].get('appStoreState') or v['attributes'].get('appVersionState')) in ('PREPARE_FOR_SUBMISSION', 'DEVELOPER_REJECTED', 'REJECTED', 'METADATA_REJECTED', 'INVALID_BINARY')]
if not ver:   # önceki sürüm yayında: yeni sürüm oluştur (Apple ekran görüntülerini ve metinleri öncekinden taşır)
    nv = os.environ.get('VERSION', '').strip()
    r = call('POST', '/v1/appStoreVersions', {'data': {'type': 'appStoreVersions', 'attributes': {'platform': 'IOS', 'versionString': nv},
             'relationships': {'app': {'data': {'type': 'apps', 'id': aid}}}}})
    print('✓ yeni sürüm oluşturuldu', nv)
    ver = [r['data']]
ver = ver[0]
_nv = os.environ.get('VERSION', '').strip()
if _nv and ver['attributes'].get('versionString') != _nv:   # açık sürümün numarası derlemeyle eşleşmeli (ör. 0.5.2 → 0.5.3)
    call('PATCH', f"/v1/appStoreVersions/{ver['id']}", {'data': {'type': 'appStoreVersions', 'id': ver['id'], 'attributes': {'versionString': _nv}}})
    print('✓ sürüm numarası', ver['attributes'].get('versionString'), '→', _nv)
    ver['attributes']['versionString'] = _nv
vid = ver['id']
call('PATCH', f'/v1/appStoreVersions/{vid}', {'data': {'type': 'appStoreVersions', 'id': vid, 'attributes': {'copyright': '2026 Kilim Games', 'releaseType': 'MANUAL'}}})
print('✓ telif hakkı satırı', ver['attributes']['versionString'])

for l in pages(f'/v1/appStoreVersions/{vid}/appStoreVersionLocalizations'):
    tr = l['attributes']['locale'].startswith('tr')
    call('PATCH', f'/v1/appStoreVersionLocalizations/{l["id"]}', {'data': {'type': 'appStoreVersionLocalizations', 'id': l['id'],
         'attributes': {'supportUrl': f'{BASE}/{"destek" if tr else "support"}'}}})
    sets = {s['attributes']['screenshotDisplayType']: s['id'] for s in pages(f'/v1/appStoreVersionLocalizations/{l["id"]}/appScreenshotSets')}
    _lc = l['attributes']['locale']
    folder = 'tr' if tr else next((f for p, f in (('de', 'de'), ('fr', 'fr'), ('es', 'es'), ('pt', 'pt')) if _lc.startswith(p)), 'en')
    for kind, size in (('APP_IPHONE_67', None), ('APP_IPHONE_61', (1206, 2622))):
        sid = sets.get(kind)
        if not sid:
            j = call('POST', '/v1/appScreenshotSets', {'data': {'type': 'appScreenshotSets', 'attributes': {'screenshotDisplayType': kind},
                     'relationships': {'appStoreVersionLocalization': {'data': {'type': 'appStoreVersionLocalizations', 'id': l['id']}}}}})
            sid = j['data']['id']
        have = pages(f'/v1/appScreenshotSets/{sid}/appScreenshots')
        if os.environ.get('SS_REPLACE') != '1' and len([h for h in have if (h['attributes'].get('assetDeliveryState') or {}).get('state') in ('COMPLETE', 'UPLOAD_COMPLETE')]) >= 5:
            print('✓ ekran görüntüleri zaten var', l['attributes']['locale'], kind)
            continue
        for h in have:
            call('DELETE', f'/v1/appScreenshots/{h["id"]}')
        for i in range(1, 6):
            path = os.path.join(STORE, folder, f'ios_{i}.png')
            data = open(path, 'rb').read()
            if size:
                b = io.BytesIO(); Image.open(path).convert('RGB').resize(size, Image.LANCZOS).save(b, 'PNG'); data = b.getvalue()
            res = call('POST', '/v1/appScreenshots', {'data': {'type': 'appScreenshots', 'attributes': {'fileName': f'ios_{i}.png', 'fileSize': len(data)},
                       'relationships': {'appScreenshotSet': {'data': {'type': 'appScreenshotSets', 'id': sid}}}}})
            if res and upload(res, data):
                call('PATCH', f'/v1/appScreenshots/{res["data"]["id"]}', {'data': {'type': 'appScreenshots', 'id': res['data']['id'],
                     'attributes': {'uploaded': True, 'sourceFileChecksum': hashlib.md5(data).hexdigest()}}})
        print('✓ ekran görüntüleri yüklendi', l['attributes']['locale'], kind)

rd = call('GET', f'/v1/appStoreVersions/{vid}/appStoreReviewDetail', quiet=True)
rd_attrs = {'demoAccountRequired': False, 'notes': REVIEW_NOTES, 'contactEmail': 'oyunkilim@gmail.com'}
if rd and rd.get('data'):
    call('PATCH', f'/v1/appStoreReviewDetails/{rd["data"]["id"]}', {'data': {'type': 'appStoreReviewDetails', 'id': rd['data']['id'], 'attributes': rd_attrs}})
else:
    call('POST', '/v1/appStoreReviewDetails', {'data': {'type': 'appStoreReviewDetails', 'attributes': {**rd_attrs, 'contactFirstName': 'Burak', 'contactLastName': 'Soylu'},
         'relationships': {'appStoreVersion': {'data': {'type': 'appStoreVersions', 'id': vid}}}}})
print('✓ inceleme bilgisi (demo hesap yok, not yazıldı)')

# 4) Fiyat: ücretsiz (taban ABD)
if not call('GET', f'/v1/apps/{aid}/appPriceSchedule', quiet=True):
    free = [p for p in pages(f'/v1/apps/{aid}/appPricePoints?filter[territory]=USA&limit=200') if float(p['attributes']['customerPrice']) == 0.0]
    if free:
        call('POST', '/v1/appPriceSchedules', {
            'data': {'type': 'appPriceSchedules', 'relationships': {
                'app': {'data': {'type': 'apps', 'id': aid}},
                'baseTerritory': {'data': {'type': 'territories', 'id': 'USA'}},
                'manualPrices': {'data': [{'type': 'appPrices', 'id': '${free}'}]}}},
            'included': [{'type': 'appPrices', 'id': '${free}', 'attributes': {'startDate': None},
                          'relationships': {'appPricePoint': {'data': {'type': 'appPricePoints', 'id': free[0]['id']}}}}]})
print('✓ fiyat: ücretsiz' if call('GET', f'/v1/apps/{aid}/appPriceSchedule', quiet=True) else PROBLEMS.append('fiyat') or '!! fiyat')

# 5) Ülkeler: tümü + yeni ülkeler otomatik
if not call('GET', f'/v1/apps/{aid}/appAvailabilityV2', quiet=True):
    terr = [t['id'] for t in pages('/v1/territories?limit=200')]
    call('POST', '/v2/appAvailabilities', {
        'data': {'type': 'appAvailabilities', 'attributes': {'availableInNewTerritories': True}, 'relationships': {
            'app': {'data': {'type': 'apps', 'id': aid}},
            'territoryAvailabilities': {'data': [{'type': 'territoryAvailabilities', 'id': f'${{{t}}}'} for t in terr]}}},
        'included': [{'type': 'territoryAvailabilities', 'id': f'${{{t}}}', 'attributes': {'available': True},
                      'relationships': {'territory': {'data': {'type': 'territories', 'id': t}}}} for t in terr]})
print('✓ ülkeler' if call('GET', f'/v1/apps/{aid}/appAvailabilityV2', quiet=True) else PROBLEMS.append('ülke erişimi') or '!! ülkeler')

# Oyun lisansı isteyen ülkeler (Çin anakarası, Vietnam): lisans yok → kapalı
av = call('GET', f'/v1/apps/{aid}/appAvailabilityV2', quiet=True)
if av:
    for t in pages(f'/v2/appAvailabilities/{av["data"]["id"]}/territoryAvailabilities?include=territory&limit=200'):
        tid = t['relationships']['territory']['data']['id']
        if tid in ('CHN', 'VNM') and t['attributes'].get('available'):
            call('PATCH', f'/v1/territoryAvailabilities/{t["id"]}', {'data': {'type': 'territoryAvailabilities', 'id': t['id'], 'attributes': {'available': False}}})
            print('  kapatıldı', tid)

# 6) Satın alma ürünleri: inceleme görseli (zorunlu) — ürün adı ve fiyatıyla mağaza kartı
def review_png(name, desc):
    im = Image.new('RGB', (1290, 2796), (251, 244, 230))
    d = ImageDraw.Draw(im)
    try:
        big = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 96)
        mid = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 60)
    except OSError:
        big = mid = ImageFont.load_default()
    d.rectangle([0, 0, 1290, 260], fill=(184, 67, 47))
    d.text((645, 130), 'Kilim · Shop / Mağaza', fill='white', font=mid, anchor='mm')
    d.rounded_rectangle([120, 900, 1170, 1700], radius=60, fill='white', outline=(201, 162, 39), width=8)
    d.text((645, 1150), name, fill=(59, 36, 24), font=big, anchor='mm')
    d.text((645, 1320), desc, fill=(120, 90, 70), font=mid, anchor='mm')
    d.rounded_rectangle([370, 1450, 920, 1600], radius=75, fill=(184, 67, 47))
    d.text((645, 1525), 'Buy / Satın al', fill='white', font=mid, anchor='mm')
    b = io.BytesIO(); im.save(b, 'PNG'); return b.getvalue()

for iap in pages(f'/v1/apps/{aid}/inAppPurchasesV2?limit=50'):
    a = iap['attributes']
    has = call('GET', f'/v2/inAppPurchases/{iap["id"]}/appStoreReviewScreenshot', quiet=True)
    if not (has and has.get('data')):
        locs = pages(f'/v2/inAppPurchases/{iap["id"]}/inAppPurchaseLocalizations')
        en = next((x['attributes'] for x in locs if x['attributes']['locale'].startswith('en')), {'name': a['name'], 'description': ''})
        data = review_png(en.get('name') or a['name'], en.get('description') or '')
        res = call('POST', '/v1/inAppPurchaseAppStoreReviewScreenshots', {'data': {'type': 'inAppPurchaseAppStoreReviewScreenshots',
                   'attributes': {'fileName': f'{a["productId"]}.png', 'fileSize': len(data)},
                   'relationships': {'inAppPurchaseV2': {'data': {'type': 'inAppPurchases', 'id': iap['id']}}}}})
        if res and upload(res, data):
            call('PATCH', f'/v1/inAppPurchaseAppStoreReviewScreenshots/{res["data"]["id"]}', {'data': {'type': 'inAppPurchaseAppStoreReviewScreenshots',
                 'id': res['data']['id'], 'attributes': {'uploaded': True, 'sourceFileChecksum': hashlib.md5(data).hexdigest()}}})
    # inceleme notu
    if not a.get('reviewNote'):
        call('PATCH', f'/v2/inAppPurchases/{iap["id"]}', {'data': {'type': 'inAppPurchases', 'id': iap['id'],
             'attributes': {'reviewNote': 'Open Shop from the home screen (bottom right). Purchases are validated on our server.'}}})
time.sleep(5)
for iap in pages(f'/v1/apps/{aid}/inAppPurchasesV2?limit=50'):
    st = iap['attributes'].get('state')
    print('  IAP', iap['attributes']['productId'], st)
    if st == 'MISSING_METADATA':
        locs = pages(f'/v2/inAppPurchases/{iap["id"]}/inAppPurchaseLocalizations')
        price = call('GET', f'/v2/inAppPurchases/{iap["id"]}/iapPriceSchedule', quiet=True)
        avail = call('GET', f'/v2/inAppPurchases/{iap["id"]}/inAppPurchaseAvailability', quiet=True)
        print('    locs', [x['attributes']['locale'] for x in locs], 'price', bool(price), 'avail', bool(avail))

# 7) Derleme: istenen ya da en son geçerli
want = os.environ.get('BUILD', '').strip()
builds = pages(f'/v1/builds?filter[app]={aid}&filter[processingState]=VALID&sort=-uploadedDate&limit=10')
b = next((x for x in builds if not want or x['attributes']['version'] == want), None)
if b:
    if b['attributes'].get('usesNonExemptEncryption') is None:
        call('PATCH', f'/v1/builds/{b["id"]}', {'data': {'type': 'builds', 'id': b['id'], 'attributes': {'usesNonExemptEncryption': False}}})
    call('PATCH', f'/v1/appStoreVersions/{vid}/relationships/build', {'data': {'type': 'builds', 'id': b['id']}})
    print('✓ derleme bağlandı', b['attributes']['version'])
else:
    PROBLEMS.append('derleme')

print('EKSİK:', PROBLEMS or 'yok (App Privacy ve Business sözleşmeleri API dışında)')
