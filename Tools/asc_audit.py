"""App Store yayın hazırlığı denetimi (SALT OKUNUR: hiçbir şeyi değiştirmez).
Uygulama bilgisi, sürüm, metinler, ekran görüntüleri, yaş derecelendirmesi, kategori, fiyat, inceleme bilgileri,
satın alma ürünleri ve son derlemeyi listeler. Ortam: APPSTORE_KEY_ID, APPSTORE_ISSUER_ID, APPSTORE_P8."""
import os, re, time, requests, jwt

BUNDLE = 'app.kilim.game'
API = 'https://api.appstoreconnect.apple.com'

def token():
    key = os.environ['APPSTORE_P8'].strip()
    if 'BEGIN' not in key or '\n' not in key:
        body = re.sub(r'-----[^-]+-----|\s', '', key)
        key = '-----BEGIN PRIVATE KEY-----\n' + '\n'.join(body[i:i + 64] for i in range(0, len(body), 64)) + '\n-----END PRIVATE KEY-----\n'
    now = int(time.time())
    return jwt.encode({'iss': os.environ['APPSTORE_ISSUER_ID'], 'iat': now, 'exp': now + 1100, 'aud': 'appstoreconnect-v1'},
                      key, algorithm='ES256', headers={'kid': os.environ['APPSTORE_KEY_ID'], 'typ': 'JWT'})

S = requests.Session(); S.headers['Authorization'] = 'Bearer ' + token()
def get(p):
    r = S.get(API + p)
    if r.status_code != 200: print(f'  !! GET {p} → {r.status_code} {r.text[:300]}'); return {}
    return r.json()

app = get(f'/v1/apps?filter[bundleId]={BUNDLE}')['data'][0]
aid = app['id']
print('APP', aid, app['attributes'].get('name'), 'primaryLocale', app['attributes'].get('primaryLocale'),
      'contentRights', app['attributes'].get('contentRightsDeclaration'))

infos = get(f'/v1/apps/{aid}/appInfos?include=primaryCategory,ageRatingDeclaration')
for inf in infos.get('data', []):
    a = inf['attributes']
    print('APPINFO', inf['id'], 'state', a.get('appStoreState') or a.get('state'), 'ageRating', a.get('appStoreAgeRating'), 'kids', a.get('kidsAgeBand'))
    print('  primaryCategory', (inf['relationships'].get('primaryCategory', {}).get('data') or {}).get('id'))
    for l in get(f'/v1/appInfos/{inf["id"]}/appInfoLocalizations').get('data', []):
        la = l['attributes']; print('  infoLoc', la.get('locale'), 'name=', la.get('name'), 'subtitle=', la.get('subtitle'), 'privacyUrl=', la.get('privacyPolicyUrl'))
    ar = get(f'/v1/appInfos/{inf["id"]}/ageRatingDeclaration').get('data')
    if ar: print('  ageDecl', {k: v for k, v in ar['attributes'].items() if v not in (None, 'NONE', False)})

vers = get(f'/v1/apps/{aid}/appStoreVersions?limit=5').get('data', [])
for v in vers:
    va = v['attributes']; vid = v['id']
    print('VERSION', vid, va.get('versionString'), 'state', va.get('appStoreState') or va.get('appVersionState'), 'platform', va.get('platform'), 'release', va.get('releaseType'))
    b = get(f'/v1/appStoreVersions/{vid}/build').get('data')
    print('  build', b and b['attributes'].get('version'))
    for l in get(f'/v1/appStoreVersions/{vid}/appStoreVersionLocalizations').get('data', []):
        la = l['attributes']
        print('  loc', la.get('locale'), 'desc', len(la.get('description') or ''), 'keywords', len(la.get('keywords') or ''),
              'support', la.get('supportUrl'), 'marketing', la.get('marketingUrl'), 'promo', len(la.get('promotionalText') or ''))
        for ss in get(f'/v1/appStoreVersionLocalizations/{l["id"]}/appScreenshotSets').get('data', []):
            n = len(get(f'/v1/appScreenshotSets/{ss["id"]}/appScreenshots').get('data', []))
            print('    screenshots', ss['attributes']['screenshotDisplayType'], n)
    rd = get(f'/v1/appStoreVersions/{vid}/appStoreReviewDetail').get('data')
    print('  reviewDetail', rd and {k: v for k, v in rd['attributes'].items() if k != 'demoAccountPassword'})

pr = get(f'/v1/apps/{aid}/appPriceSchedule?include=manualPrices')
print('PRICE schedule', bool(pr.get('data')), 'manual', len(pr.get('included', [])))
av = get(f'/v2/appAvailabilities/{aid}')
print('AVAILABILITY', av.get('data', {}).get('attributes'))

for i in get(f'/v1/apps/{aid}/inAppPurchasesV2?limit=50').get('data', []):
    print('IAP', i['attributes']['productId'], i['attributes'].get('state'))

builds = get(f'/v1/builds?filter[app]={aid}&sort=-uploadedDate&limit=3').get('data', [])
for b in builds:
    ba = b['attributes']
    print('BUILD', ba.get('version'), ba.get('processingState'), 'encryption', ba.get('usesNonExemptEncryption'), 'expired', ba.get('expired'))
    bd = get(f'/v1/builds/{b["id"]}/buildBetaDetail').get('data', {}).get('attributes', {})
    print('   beta', bd.get('internalBuildState'), bd.get('externalBuildState'), 'autoNotify', bd.get('autoNotifyEnabled'))
    print('   groups', [g['attributes'].get('name') for g in get(f'/v1/builds/{b["id"]}/betaGroups').get('data', [])])
for g in get(f'/v1/apps/{aid}/betaGroups').get('data', []):
    ga = g['attributes']
    print('GROUP', ga.get('name'), 'internal', ga.get('isInternalGroup'), 'allBuilds', ga.get('hasAccessToAllBuilds'))

# İnceleme gönderimleri ve içindeki öğeler (ret durumunda neyin bağlı olduğu)
for s in get(f'/v1/reviewSubmissions?filter[app]={aid}&limit=10').get('data', []):
    print('SUBMISSION', s['id'], s['attributes'])
    for it in get(f'/v1/reviewSubmissions/{s["id"]}/items?limit=50').get('data', []):
        rel = {k: (v.get('data') or {}).get('id') for k, v in it.get('relationships', {}).items() if isinstance(v, dict) and v.get('data')}
        print('  ITEM', it['attributes'], rel)
# Satın alma ürünlerinin inceleme ekran görüntüsü ve gönderime hazırlığı
for i in get(f'/v1/apps/{aid}/inAppPurchasesV2?limit=50').get('data', []):
    shot = get(f'/v2/inAppPurchases/{i["id"]}/appStoreReviewScreenshot').get('data')
    print('IAPDETAIL', i['attributes']['productId'], i['attributes'].get('state'), 'reviewShot', bool(shot), 'note', bool(i['attributes'].get('reviewNote')))
# Sürüme bağlı inceleme ekleri (ekran kaydı)
for v in get(f'/v1/apps/{aid}/appStoreVersions?limit=3').get('data', []):
    rd = get(f'/v1/appStoreVersions/{v["id"]}/appStoreReviewDetail').get('data')
    if rd:
        for a in get(f'/v1/appStoreReviewDetails/{rd["id"]}/appStoreReviewAttachments').get('data', []):
            print('ATTACHMENT', v['attributes']['versionString'], a['attributes'].get('fileName'), a['attributes'].get('fileSize'), (a['attributes'].get('assetDeliveryState') or {}).get('state'))
