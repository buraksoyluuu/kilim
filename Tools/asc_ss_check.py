import sys; sys.argv=['x']
exec(open('Tools/asc_prepare.py').read().split("app = call('GET'")[0])
app = call('GET', f'/v1/apps?filter[bundleId]={BUNDLE}')['data'][0]; aid=app['id']
for v in pages(f'/v1/apps/{aid}/appStoreVersions?filter[platform]=IOS'):
    print('VER', v['id'], v['attributes']['versionString'], v['attributes']['appStoreState'])
    for l in pages(f'/v1/appStoreVersions/{v["id"]}/appStoreVersionLocalizations'):
        for s in pages(f'/v1/appStoreVersionLocalizations/{l["id"]}/appScreenshotSets'):
            shots = pages(f'/v1/appScreenshotSets/{s["id"]}/appScreenshots')
            print(' ', l['attributes']['locale'], s['attributes']['screenshotDisplayType'], [(x['attributes'].get('assetDeliveryState') or {}).get('state') for x in shots], [ (x['attributes'].get('assetDeliveryState') or {}).get('errors') for x in shots][:1])
