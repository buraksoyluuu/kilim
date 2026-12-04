"""TestFlight çökme raporlarını listeler (salt okunur)."""
exec(open('Tools/asc_prepare.py').read().split("app = call('GET'")[0])
aid = '6838868701'
for c in pages(f'/v1/apps/{aid}/betaFeedbackCrashSubmissions?limit=5&sort=-createdDate'):
    a = c['attributes']
    print('CRASH', a.get('createdDate'), a.get('deviceModel'), a.get('osVersion'), a.get('buildBundleId'), a.get('comment'))
    log = call('GET', f'/v1/betaFeedbackCrashSubmissions/{c["id"]}/crashLog', quiet=True)
    if log: print((log.get('data', {}).get('attributes', {}).get('logText') or '')[:6000])
