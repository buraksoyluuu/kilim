"""Facebook SDK for Unity'yi (GitHub sürümü .unitypackage) Assets altına açar. CI'da build öncesi çalışır; depoya konmaz.
Kullanım: python3 Tools/fb_sdk.py [--list]   (FB_SDK_TAG ortamı: sürüm etiketi, boşsa en son)"""
import io, json, os, sys, tarfile, urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, 'Unity', 'Kilim')
SKIP = ('Assets/FacebookSDK/Examples', 'Assets/Examples', 'Assets/ExternalDependencyManager', 'Assets/FacebookSDK/Plugins/Windows',
        'Assets/FacebookSDK/Plugins/Canvas', 'Assets/IAPiOS', 'Assets/Scripts', 'Assets/StreamingAssets')  # EDM UPM'den gelir; örnek/IAP sarmalayıcıları gereksiz


def get(url):
    h = {'User-Agent': 'kilim-ci'}
    if os.environ.get('GITHUB_TOKEN'): h['Authorization'] = 'Bearer ' + os.environ['GITHUB_TOKEN']
    return urllib.request.urlopen(urllib.request.Request(url, headers=h), timeout=120).read()


tag = os.environ.get('FB_SDK_TAG', '').strip()
api = 'https://api.github.com/repos/facebook/facebook-sdk-for-unity/releases/' + (f'tags/{tag}' if tag else 'latest')
rel = json.loads(get(api))
print('Facebook SDK', rel['tag_name'], [a['name'] for a in rel['assets']])
asset = next((a for a in rel['assets'] if a['name'].endswith('.unitypackage')), None) \
    or next(a for a in rel['assets'] if a['name'].endswith('.zip'))
data = get(asset['browser_download_url'])
if asset['name'].endswith('.zip'):
    import zipfile
    z = zipfile.ZipFile(io.BytesIO(data))
    names = [n for n in z.namelist() if n.endswith('.unitypackage')]
    print('zip içi', names[:10])
    data = z.read(next(n for n in names if 'facebook-unity-sdk' in n.lower() or 'FacebookSDK' in n) if names else None)
tf = tarfile.open(fileobj=io.BytesIO(data), mode='r:gz')
members = {m.name[2:] if m.name.startswith('./') else m.name: m for m in tf.getmembers()}
entries = {}
for name in members:
    parts = name.split('/')
    if len(parts) == 2 and parts[1] == 'pathname':
        entries[parts[0]] = tf.extractfile(members[name]).read().decode().splitlines()[0].strip()
written = 0
for guid, path in sorted(entries.items(), key=lambda x: x[1]):
    if '--list' in sys.argv:
        print(path); continue
    if path.startswith(SKIP) or '..' in path: continue
    dst = os.path.join(ASSETS, path)
    a = members.get(f'{guid}/asset')
    if a is None:
        os.makedirs(dst, exist_ok=True)
    else:
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        open(dst, 'wb').write(tf.extractfile(a).read())
    meta = members.get(f'{guid}/asset.meta')
    if meta is not None:
        open(dst + '.meta', 'wb').write(tf.extractfile(meta).read())
    written += 1
print('yazılan', written)
