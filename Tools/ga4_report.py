"""GA4 (Firebase Analytics) özet raporu — servis hesabı GOOGLE_PLAY_JSON ile. Kişisel veri çekmez, sadece toplu sayılar."""
import json, os, sys
from google.oauth2 import service_account
from google.auth.transport.requests import AuthorizedSession
PROP = os.environ.get('GA4_PROPERTY', '566764230')
DAYS = os.environ.get('DAYS', '28')
cred = service_account.Credentials.from_service_account_info(json.loads(os.environ['SA_JSON']),
        scopes=['https://www.googleapis.com/auth/analytics.readonly'])
s = AuthorizedSession(cred)
def run(dims, mets, filt=None, limit=60, order=None):
    body = {'dateRanges': [{'startDate': f'{DAYS}daysAgo', 'endDate': 'today'}],
            'dimensions': [{'name': d} for d in dims], 'metrics': [{'name': m} for m in mets], 'limit': limit}
    if filt: body['dimensionFilter'] = filt
    if order: body['orderBys'] = order
    r = s.post(f'https://analyticsdata.googleapis.com/v1beta/properties/{PROP}:runReport', json=body)
    if r.status_code != 200: print('HATA', r.status_code, r.text[:200]); sys.exit(1)
    return [([d['value'] for d in x['dimensionValues']], [m['value'] for m in x['metricValues']]) for x in r.json().get('rows', [])]
print('== genel'); [print(*a, *b) for a, b in run(['platform'], ['activeUsers', 'newUsers', 'sessions', 'averageSessionDuration'])]
print('== olaylar'); [print(*a, *b) for a, b in run(['eventName'], ['eventCount', 'totalUsers'], order=[{'metric': {'metricName': 'eventCount'}, 'desc': True}], limit=40)]

# Oda görselleri: hangi platform/sürüm/cihazda iniyor ya da düşüyor (özel boyut gerekmez)
ROOM = {'filter': {'fieldName': 'eventName', 'inListFilter': {'values': ['room_assets_failed', 'room_assets_downloaded']}}}
print('== oda görselleri'); [print(*a, *b) for a, b in run(['eventName', 'platform', 'appVersion', 'deviceModel', 'date'], ['eventCount', 'totalUsers'], ROOM, limit=40)]
# Ayrıntı: ödüllü reklam hunisi (DETAIL=rv). Özel boyutlar kayıtlı değilse o bölüm atlanır.
if os.environ.get('DETAIL', 'rv') == 'rv':
    RV = {'filter': {'fieldName': 'eventName', 'inListFilter': {'values': ['rv_offer_shown', 'rv_started', 'rv_completed', 'rv_failed', 'ad_impression', 'ad_interstitial']}}}
    print('== rv platform'); [print(*a, *b) for a, b in run(['eventName', 'platform'], ['eventCount', 'totalUsers'], RV)]
    print('== rv sürüm'); [print(*a, *b) for a, b in run(['eventName', 'appVersion'], ['eventCount', 'totalUsers'], RV, limit=80)]
    for dim in ('customEvent:placement', 'customEvent:reason', 'customEvent:ad_format'):
        body_ok = True
        try:
            rows = run(['eventName', dim], ['eventCount', 'totalUsers'], RV, limit=80)
        except SystemExit:
            print('  (boyut yok)', dim); continue
        print('==', dim); [print(*a, *b) for a, b in rows]

# Ayrıntı: kayıp kartı (0.6.1). Hangi ana teklif gösterildi, oyuncu neyi seçti (DETAIL=fail).
if os.environ.get('DETAIL', 'rv') in ('fail', 'all'):
    FAIL = {'filter': {'fieldName': 'eventName', 'inListFilter': {'values': ['fail_shown', 'fail_choice', 'starter_offer_shown', 'starter_offer_start', 'continue_result']}}}
    print('== kayıp kartı sürüm'); [print(*a, *b) for a, b in run(['eventName', 'appVersion'], ['eventCount', 'totalUsers'], FAIL, limit=80)]
    for dim in ('customEvent:primary', 'customEvent:choice', 'customEvent:result'):
        try:
            rows = run(['eventName', dim], ['eventCount', 'totalUsers'], FAIL, limit=80)
        except SystemExit:
            print('  (boyut yok)', dim); continue
        print('==', dim); [print(*a, *b) for a, b in rows]
