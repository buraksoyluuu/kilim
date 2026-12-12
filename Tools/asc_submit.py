"""Sürümü App Store incelemesine gönderir: "Yenilikler" metni (TR/EN), derleme kontrolü, inceleme gönderimi.
Yalnızca elle tetiklenir (Burak "gönder" dedikten sonra). Ortam: VERSION, BUILD, APPSTORE_*."""
import os
exec(open('Tools/asc_prepare.py').read().split("app = call('GET'")[0])
VERSION = os.environ['VERSION']
BUILD = os.environ.get('BUILD', '').strip()
NOTES = {
    'tr': "• Yeni ana ekran: Nine'nin evi tüm ekranda, Nine yanında\n"
          "• Her 10 bölümde değişen yeni müzikler: Hicaz, Nihavend, Rast, Hüseyni, Kürdi, Saba\n"
          "• Sürpriz Desenler: yeni parça biçimleri, altın ilmekler, dev parça ve boşluklu tablalar\n"
          "• Güve artık daha anlaşılır: kalan hamle noktaları, Nine anlatıyor, yakalamak için parça zamanında geliyor\n"
          "• Serbest dokuma ana ekranda; mağaza daha kolay\n"
          "• Desen taşları daha net, oyun tarzı en başta seçiliyor\n"
          "• Hata düzeltmeleri ve iyileştirmeler",
    'en': "• New home screen: Nine's house fills the screen, with Nine by your side\n"
          "• New music that changes every 10 levels: Hijaz, Nihavend, Rast, Huseyni, Kurdi, Saba\n"
          "• Surprise Patterns: new piece shapes, golden stitches, giant pieces and open-motif looms\n"
          "• The moth is clearer: move dots, Nine explains, and a piece to catch it arrives in time\n"
          "• Free weave on the home screen; easier shop\n"
          "• Clearer pattern tiles; pick your play style right away\n"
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
        if st in ('PREPARE_FOR_SUBMISSION', 'DEVELOPER_REJECTED', 'REJECTED', 'METADATA_REJECTED', 'INVALID_BINARY'):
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
