"""Sürümü App Store incelemesine gönderir: "Yenilikler" metni (TR/EN), derleme kontrolü, inceleme gönderimi.
Yalnızca elle tetiklenir (Burak "gönder" dedikten sonra). Ortam: VERSION, BUILD, APPSTORE_*."""
import os
exec(open('Tools/asc_prepare.py').read().split("app = call('GET'")[0])
VERSION = os.environ['VERSION']
BUILD = os.environ.get('BUILD', '').strip()
NOTES = {
    'tr': "• Desen taşları gece zemininde daha net: lacivert yerine turkuaz, mürdüm daha açık\n"
          "• Oyun tarzını (Sakin, Dengeli, Uzman) en başta seçebilir, istediğin zaman Ayarlar'dan değiştirebilirsin\n"
          "• Yeni müzikler: desen ilerledikçe çalgılar birer birer katılıyor\n"
          "• Devam edince yanlış giden hamleler ücretsiz geri alınıyor, doğru yer gösteriliyor\n"
          "• Dengeli ve Uzman tarzda desenin en az yarısını tutturmak gerekiyor\n"
          "• Hata düzeltmeleri ve iyileştirmeler",
    'en': "• Pattern tiles are clearer on the night background: turquoise instead of navy, brighter plum\n"
          "• Choose your play style (Calm, Balanced, Expert) right away and change it anytime in Settings\n"
          "• New music: instruments join one by one as your pattern grows\n"
          "• When you continue, wrong moves are undone for free and the right spot is shown\n"
          "• Balanced and Expert now ask you to match at least half of the pattern\n"
          "• Bug fixes and improvements",
}
app = call('GET', f'/v1/apps?filter[bundleId]={BUNDLE}')['data'][0]
aid = app['id']
ver = [v for v in pages(f'/v1/apps/{aid}/appStoreVersions?filter[platform]=IOS') if v['attributes']['versionString'] == VERSION][0]
vid = ver['id']
print('sürüm', VERSION, ver['attributes']['appStoreState'])

# İncelemede bekleyen eski gönderim varsa geri çek (yeni derleme gönderilecek)
import time
if os.environ.get('REPLACE') in ('1', '2'):   # 2 = yalnız geri çek (görsel değişikliği için)
    for s_ in pages(f'/v1/reviewSubmissions?filter[app]={aid}&filter[platform]=IOS'):
        if s_['attributes'].get('state') in ('WAITING_FOR_REVIEW', 'IN_REVIEW', 'UNRESOLVED_ISSUES'):
            r = S.patch(API + f'/v1/reviewSubmissions/{s_["id"]}', json={'data': {'type': 'reviewSubmissions', 'id': s_['id'], 'attributes': {'canceled': True}}})
            print('geri çekme', s_['id'], r.status_code, r.text[:300])
    for _ in range(40):
        st = call('GET', f'/v1/appStoreVersions/{vid}')['data']['attributes']['appStoreState']
        print('  durum', st)
        if st in ('PREPARE_FOR_SUBMISSION', 'DEVELOPER_REJECTED', 'REJECTED', 'METADATA_REJECTED'):
            break
        time.sleep(15)
    if os.environ.get('REPLACE') == '2':
        print('yalnız geri çekildi'); raise SystemExit(0)
    if BUILD:
        bs = pages(f'/v1/builds?filter[app]={aid}&filter[processingState]=VALID&sort=-uploadedDate&limit=10')
        bb = next((x for x in bs if x['attributes']['version'] == BUILD), None)
        if not bb:
            raise SystemExit(f'!! derleme {BUILD} henüz hazır değil')
        if bb['attributes'].get('usesNonExemptEncryption') is None:
            call('PATCH', f'/v1/builds/{bb["id"]}', {'data': {'type': 'builds', 'id': bb['id'], 'attributes': {'usesNonExemptEncryption': False}}})
        call('PATCH', f'/v1/appStoreVersions/{vid}/relationships/build', {'data': {'type': 'builds', 'id': bb['id']}})
        print('✓ derleme bağlandı', BUILD)
for l in pages(f'/v1/appStoreVersions/{vid}/appStoreVersionLocalizations'):
    txt = NOTES['tr' if l['attributes']['locale'].startswith('tr') else 'en']
    call('PATCH', f'/v1/appStoreVersionLocalizations/{l["id"]}', {'data': {'type': 'appStoreVersionLocalizations', 'id': l['id'], 'attributes': {'whatsNew': txt}}})
    print('✓ yenilikler', l['attributes']['locale'])
b = call('GET', f'/v1/appStoreVersions/{vid}/build', quiet=True)
bv = (b or {}).get('data') and b['data']['attributes']['version']
print('bağlı derleme', bv)
if BUILD and bv != BUILD:
    raise SystemExit(f'!! bağlı derleme {bv}, beklenen {BUILD}: gönderilmedi')
subs = [s for s in pages(f'/v1/reviewSubmissions?filter[app]={aid}&filter[platform]=IOS')
        if s['attributes'].get('state') in ('READY_FOR_REVIEW',)]
if subs:
    sid = subs[0]['id']
else:
    sid = call('POST', '/v1/reviewSubmissions', {'data': {'type': 'reviewSubmissions', 'attributes': {'platform': 'IOS'},
               'relationships': {'app': {'data': {'type': 'apps', 'id': aid}}}}})['data']['id']
items = pages(f'/v1/reviewSubmissions/{sid}/items')
if not items:
    call('POST', '/v1/reviewSubmissionItems', {'data': {'type': 'reviewSubmissionItems', 'relationships': {
        'reviewSubmission': {'data': {'type': 'reviewSubmissions', 'id': sid}},
        'appStoreVersion': {'data': {'type': 'appStoreVersions', 'id': vid}}}}})
r = S.patch(API + f'/v1/reviewSubmissions/{sid}', json={'data': {'type': 'reviewSubmissions', 'id': sid, 'attributes': {'submitted': True}}})
print('gönderim', r.status_code, r.text[:600])
print('durum', call('GET', f'/v1/reviewSubmissions/{sid}')['data']['attributes'])
