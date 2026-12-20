"""Salt okunur: Play'deki kanallar (track) ve sürümlerin durumu. Bir düzenleme açıp okur, kaydetmeden siler."""
import json, os
import requests
from google.oauth2 import service_account
from google.auth.transport.requests import Request

PKG = 'com.kilimgames.kilim'
API = f'https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{PKG}'
cred = service_account.Credentials.from_service_account_info(json.loads(os.environ['GOOGLE_PLAY_JSON']),
                                                             scopes=['https://www.googleapis.com/auth/androidpublisher'])
cred.refresh(Request())
S = requests.Session(); S.headers['Authorization'] = 'Bearer ' + cred.token
e = S.post(f'{API}/edits', json={}).json()['id']
try:
    for t in S.get(f'{API}/edits/{e}/tracks').json().get('tracks', []):
        rels = t.get('releases', [])
        if not rels: print(t['track'], '| (boş)')
        for r in rels:
            print(t['track'], '|', r.get('name'), '|', r.get('status'), '|', r.get('versionCodes'))
    print('testers alpha:', S.get(f'{API}/edits/{e}/testers/alpha').json())
finally:
    S.delete(f'{API}/edits/{e}')
