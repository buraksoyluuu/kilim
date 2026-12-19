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
    if loc in L: return loc
    return 'tr' if loc.startswith('tr') else ('en-US' if loc.startswith('en') else None)

NEW = [k for k in L if k not in ('tr', 'en-US')]
# Yeni diller: önce uygulama bilgisi (ad, alt başlık, gizlilik), sonra sürüm yerelleştirmesi
_infos = pages(f'/v1/apps/{aid}/appInfos')
_st = lambda i: i['attributes'].get('state') or i['attributes'].get('appStoreState') or ''
_info = ([i for i in _infos if _st(i) in EDIT] or [i for i in _infos if _st(i) not in ('READY_FOR_DISTRIBUTION', 'READY_FOR_SALE', 'REPLACED_WITH_NEW_INFO')] or _infos)[0]
_have = {l['attributes']['locale'] for l in pages(f"/v1/appInfos/{_info['id']}/appInfoLocalizations")}
for k in NEW:
    if k in _have: continue
    r = call('POST', '/v1/appInfoLocalizations', {'data': {'type': 'appInfoLocalizations', 'attributes': {'locale': k, 'name': L[k]['name'], 'subtitle': L[k]['subtitle'],
             'privacyPolicyUrl': 'https://kilim-api.kilimgame.workers.dev/privacy'}, 'relationships': {'appInfo': {'data': {'type': 'appInfos', 'id': _info['id']}}}}})
    print('✓ yeni dil (bilgi)' if r else '!! yeni dil (bilgi) olmadı', k)
_vh = {l['attributes']['locale'] for l in pages(f"/v1/appStoreVersions/{ver['id']}/appStoreVersionLocalizations")}
for k in NEW:
    if k in _vh: continue
    r = call('POST', '/v1/appStoreVersionLocalizations', {'data': {'type': 'appStoreVersionLocalizations', 'attributes': {'locale': k},
             'relationships': {'appStoreVersion': {'data': {'type': 'appStoreVersions', 'id': ver['id']}}}}})
    print('✓ yeni dil (sürüm)' if r else '!! yeni dil (sürüm) olmadı', k)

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
