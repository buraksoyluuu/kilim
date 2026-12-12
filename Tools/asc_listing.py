"""App Store metinleri: düzenlenebilir sürüm yoksa VERSION ile oluşturur; Tools/store/listing_ios.json'daki açıklama, anahtar
kelime, tanıtım metni, yenilikler (sürüm yerelleştirmesi) ve alt başlığı (uygulama bilgisi) yazar. GÖNDERMEZ."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from asc_prepare_lib import call, pages, BUNDLE, STORE

L = json.load(open(os.path.join(STORE, 'listing_ios.json'), encoding='utf-8'))
VERSION = os.environ.get('VERSION', '0.5.1')
app = call('GET', f'/v1/apps?filter[bundleId]={BUNDLE}')['data'][0]; aid = app['id']
EDIT = ('PREPARE_FOR_SUBMISSION', 'DEVELOPER_REJECTED', 'REJECTED', 'METADATA_REJECTED', 'INVALID_BINARY')
vers = [v for v in pages(f'/v1/apps/{aid}/appStoreVersions?filter[platform]=IOS') if v['attributes'].get('appStoreState') in EDIT]
if vers:
    ver = vers[0]
    if ver['attributes']['versionString'] != VERSION:
        call('PATCH', f"/v1/appStoreVersions/{ver['id']}", {'data': {'type': 'appStoreVersions', 'id': ver['id'], 'attributes': {'versionString': VERSION}}})
else:
    ver = call('POST', '/v1/appStoreVersions', {'data': {'type': 'appStoreVersions', 'attributes': {'platform': 'IOS', 'versionString': VERSION, 'releaseType': 'MANUAL'},
              'relationships': {'app': {'data': {'type': 'apps', 'id': aid}}}}})['data']
print('✓ sürüm', VERSION, ver['id'])

def key(loc):
    return 'tr' if loc.startswith('tr') else ('en-US' if loc.startswith('en') else None)

for l in pages(f"/v1/appStoreVersions/{ver['id']}/appStoreVersionLocalizations"):
    k = key(l['attributes']['locale'])
    if not k: continue
    t = L[k]
    attrs = {'description': t['description'], 'keywords': t['keywords'], 'promotionalText': t['promotionalText'], 'whatsNew': t['whatsNew'], 'marketingUrl': 'https://kilim-api.kilimgame.workers.dev/'}
    call('PATCH', f"/v1/appStoreVersionLocalizations/{l['id']}", {'data': {'type': 'appStoreVersionLocalizations', 'id': l['id'], 'attributes': attrs}})
    print('✓ metinler', l['attributes']['locale'])

infos = pages(f'/v1/apps/{aid}/appInfos')
info = next((i for i in infos if i['attributes'].get('appStoreState') in EDIT or i['attributes'].get('state') in ('PREPARE_FOR_SUBMISSION',)), infos[0])
for l in pages(f"/v1/appInfos/{info['id']}/appInfoLocalizations"):
    k = key(l['attributes']['locale'])
    if not k: continue
    call('PATCH', f"/v1/appInfoLocalizations/{l['id']}", {'data': {'type': 'appInfoLocalizations', 'id': l['id'], 'attributes': {'subtitle': L[k]['subtitle']}}})
    print('✓ alt başlık', l['attributes']['locale'])
