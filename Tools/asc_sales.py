"""Salt okunur: App Store satış/indirme raporları (günlük SUMMARY). VENDOR boşsa hatayı gösterir."""
import os, time, gzip, io, csv, datetime as dt, jwt, requests
key = os.environ['APPSTORE_P8'].strip()
if 'BEGIN' not in key:
    import base64; key = base64.b64decode(key).decode()
now = int(time.time())
tok = jwt.encode({'iss': os.environ['APPSTORE_ISSUER_ID'], 'iat': now, 'exp': now + 1100, 'aud': 'appstoreconnect-v1'}, key, algorithm='ES256', headers={'kid': os.environ['APPSTORE_KEY_ID'], 'typ': 'JWT'})
H = {'Authorization': f'Bearer {tok}'}
V = os.environ.get('VENDOR', '').strip() or '00000000'
tot = {}
for d in range(1, int(os.environ.get('DAYS', '30')) + 1):
    day = (dt.date.today() - dt.timedelta(days=d)).isoformat()
    r = requests.get('https://api.appstoreconnect.apple.com/v1/salesReports', headers=H, params={
        'filter[frequency]': 'DAILY', 'filter[reportType]': 'SALES', 'filter[reportSubType]': 'SUMMARY',
        'filter[vendorNumber]': V, 'filter[reportDate]': day, 'filter[version]': '1_1'})
    if r.status_code != 200:
        print(day, r.status_code, r.text[:400]);
        if V == '00000000' or r.status_code in (401, 403): break
        continue
    rows = list(csv.DictReader(io.StringIO(gzip.decompress(r.content).decode()), delimiter='\t'))
    for x in rows:
        k = (x.get('SKU'), x.get('Product Type Identifier'), x.get('Country Code'))
        tot[k] = tot.get(k, 0) + int(x.get('Units') or 0)
        print(day, x.get('Title'), x.get('Product Type Identifier'), x.get('Country Code'), x.get('Units'), x.get('Developer Proceeds'), x.get('Customer Currency'))
print('TOPLAM', sorted(tot.items(), key=lambda t: -t[1])[:40])
