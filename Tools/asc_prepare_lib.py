"""App Store sürümünü incelemeye gönderilecek hâle getirir (idempotent; GÖNDERMEZ).
Telif beyanı, gizlilik/destek bağlantıları, telif hakkı, yaş derecelendirmesi, inceleme bilgisi, fiyat (ücretsiz),
ülke erişimi, ekran görüntüleri (TR/EN 6,7"), satın alma ürünlerinin inceleme görseli ve en son derlemenin bağlanması.
Ortam: APPSTORE_KEY_ID, APPSTORE_ISSUER_ID, APPSTORE_P8. İsteğe bağlı: BUILD (derleme numarası, boşsa en son geçerli)."""
import hashlib, io, os, re, time, requests, jwt
from PIL import Image, ImageDraw, ImageFont

BUNDLE = 'app.kilim.game'
API = 'https://api.appstoreconnect.apple.com'
BASE = 'https://kilim-api.kilimgame.workers.dev'
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STORE = os.path.join(ROOT, 'Tools', 'store')
REVIEW_NOTES = (
    "Kilim is an offline-first pattern puzzle: drag pieces from the tray onto the board to recreate the target kilim pattern "
    "shown at the top right. No account or login is needed; a random anonymous ID is created on first launch.\n"
    "In-app purchases (coins, lives, piggy bank, Gold Path season pass, No Ads, Starter Pack) are in the Shop (bottom right on "
    "the home screen) and in the lives/coins popups. Rewarded ads are optional and are always behind a button.\n"
    "Ages: an age gate on first launch; players under 18 get no personalized ads and no analytics. Leaderboard nicknames are "
    "assigned by the system (no user-generated text).")


def token():
    key = os.environ['APPSTORE_P8'].strip()
    if 'BEGIN' not in key or '\n' not in key:
        body = re.sub(r'-----[^-]+-----|\s', '', key)
        key = '-----BEGIN PRIVATE KEY-----\n' + '\n'.join(body[i:i + 64] for i in range(0, len(body), 64)) + '\n-----END PRIVATE KEY-----\n'
    now = int(time.time())
    return jwt.encode({'iss': os.environ['APPSTORE_ISSUER_ID'], 'iat': now, 'exp': now + 1100, 'aud': 'appstoreconnect-v1'},
                      key, algorithm='ES256', headers={'kid': os.environ['APPSTORE_KEY_ID'], 'typ': 'JWT'})


S = requests.Session()
S.headers['Authorization'] = 'Bearer ' + token()
PROBLEMS = []


def call(m, path, body=None, ok=(200, 201, 204), quiet=False):
    r = S.request(m, API + path, json=body)
    if r.status_code not in ok:
        if not quiet:
            print(f'!! {m} {path} → {r.status_code} {r.text[:700]}')
        return None
    return r.json() if r.text else {}


def pages(path):
    out = []
    while path:
        j = call('GET', path)
        if not j:
            break
        out += j['data']
        nxt = j.get('links', {}).get('next')
        path = nxt.replace(API, '') if nxt else None
    return out


