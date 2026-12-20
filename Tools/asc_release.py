"""Onaylanmış ve elle yayın bekleyen (PENDING_DEVELOPER_RELEASE) sürümü App Store'da yayına alır.
Yalnız elle tetiklenir (Burak onayıyla). Ortam: VERSION, APPSTORE_*."""
import os, time
exec(open('Tools/asc_prepare.py').read().split("app = call('GET'")[0])
VERSION = os.environ['VERSION']
app = call('GET', f'/v1/apps?filter[bundleId]={BUNDLE}')['data'][0]
ver = [v for v in pages(f"/v1/apps/{app['id']}/appStoreVersions?filter[platform]=IOS") if v['attributes']['versionString'] == VERSION][0]
st = ver['attributes']['appStoreState']
print('sürüm', VERSION, st)
if st != 'PENDING_DEVELOPER_RELEASE':
    raise SystemExit(f'yayına alınamaz: durum {st}')
r = S.post(API + '/v1/appStoreVersionReleaseRequests', json={'data': {'type': 'appStoreVersionReleaseRequests',
     'relationships': {'appStoreVersion': {'data': {'type': 'appStoreVersions', 'id': ver['id']}}}}})
print('yayın isteği', r.status_code, r.text[:300])
r.raise_for_status()
for _ in range(20):
    st = call('GET', f"/v1/appStoreVersions/{ver['id']}")['data']['attributes']['appStoreState']
    print('  durum', st)
    if st in ('READY_FOR_SALE', 'PROCESSING_FOR_APP_STORE'): break
    time.sleep(15)
