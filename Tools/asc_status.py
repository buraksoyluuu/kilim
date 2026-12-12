"""Hesaptaki tüm uygulamaların App Store sürüm ve inceleme durumunu yazar (salt okuma)."""
import os, re, time, jwt, requests


def token():
    key = os.environ['APPSTORE_P8'].strip()
    if 'BEGIN' not in key or '\n' not in key:
        body = re.sub(r'-----[^-]+-----|\s', '', key)
        key = '-----BEGIN PRIVATE KEY-----\n' + '\n'.join(body[i:i + 64] for i in range(0, len(body), 64)) + '\n-----END PRIVATE KEY-----\n'
    now = int(time.time())
    return jwt.encode({'iss': os.environ['APPSTORE_ISSUER_ID'], 'iat': now, 'exp': now + 1100, 'aud': 'appstoreconnect-v1'},
                      key, algorithm='ES256', headers={'kid': os.environ['APPSTORE_KEY_ID'], 'typ': 'JWT'})


H = {'Authorization': 'Bearer ' + token()}
B = 'https://api.appstoreconnect.apple.com/v1'
apps = requests.get(f'{B}/apps?limit=50', headers=H).json()['data']
for a in apps:
    n, aid = a['attributes']['name'], a['id']
    print(f"\n== {n} ({a['attributes']['bundleId']}, {aid})")
    vs = requests.get(f'{B}/apps/{aid}/appStoreVersions?limit=5', headers=H).json().get('data', [])
    for v in vs:
        at = v['attributes']
        print(f"  sürüm {at['versionString']}: {at.get('appStoreState') or at.get('appVersionState')} (oluşturma {at.get('createdDate','')[:10]})")
    rs = requests.get(f'{B}/reviewSubmissions?filter[app]={aid}&limit=5', headers=H).json().get('data', [])
    for r in rs:
        at = r['attributes']
        print(f"  inceleme gönderimi: {at.get('state')} gönderildi {str(at.get('submittedDate'))[:16]} platform {at.get('platform')}")
