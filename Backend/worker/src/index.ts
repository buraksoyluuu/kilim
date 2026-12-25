import { privacyPage } from './privacy';
// Kilim backend: Cloudflare Worker + D1. Kimlik: Firebase Anonymous Auth ID token (ücretsiz Spark planı).
// İstemci: Unity/Kilim/Assets/Kilim/Scripts/Runtime/Backend.cs — uçlar Backend/README.md'de.
import { D1Store } from './d1store';
import { decodePayload, verifyFirebaseToken } from './jwt';
import * as L from './logic';
import * as S from './score';
import { D1Board } from './d1board';
import { Store } from './store';
import { Env, appleTransaction, verifyApple, verifyGoogle } from './stores';

type Handler = (c: { uid: string; body: any; url: URL; store: Store; env: Env; board: S.Board }) => Promise<unknown>;

const routes: Record<string, Handler> = {
  'GET /time': async () => ({ now: Date.now() }),
  'GET /config': async ({ store }) => (await store.get('config/live')) ?? {},

  'GET /save': async ({ uid, store }) => {
    const p = await store.get(`players/${uid}`);
    return { save: p?.save ?? null, maxLevel: p?.maxLevel ?? 0 };
  },
  'PUT /save': async ({ uid, body, store }) => L.putSave(store, uid, String(body.save), Number(body.maxLevel), Date.now()),

  'POST /purchase': async ({ uid, body, store, env }) => {
    const v = body.platform === 'ios' ? await verifyApple(env, String(body.transactionId))
                                      : await verifyGoogle(env, String(body.sku), String(body.transactionId));
    if (!v.valid) return { valid: false, reason: v.reason };
    if (v.sku !== body.sku) return { valid: false, reason: 'sku_mismatch' };
    const r = await L.recordPurchase(store, uid, v.txId!, v.sku!, String(body.platform), Date.now());
    return { valid: true, granted: r.granted, txId: v.txId };
  },

  'GET /entitlements': async ({ uid, store }) => {
    const refunds = await store.list(`players/${uid}/refunds`);
    return { refunds: refunds.filter((r) => !r.data.acked).map((r) => ({ txId: r.id, sku: r.data.sku })) };
  },
  'POST /entitlements/ack': async ({ uid, body, store }) => {
    await store.run(async (tx) => {
      for (const id of (body.txIds ?? []) as string[]) {
        const p = `players/${uid}/refunds/${id}`;
        const d = await tx.get(p);
        if (d) tx.set(p, { ...d, acked: true });
      }
    });
    return { ok: true };
  },

  'POST /race/join': async ({ uid, body, store }) => {
    const w = L.raceWindow(Date.now(), Number(body.tz ?? 0));
    if (!w.active) return { joined: false, reason: 'inactive' };
    return { joined: true, group: await L.joinRace(store, uid, String(body.nick).slice(0, 24), w.weekId), weekId: w.weekId };
  },
  'POST /race/flag': async ({ uid, body, store }) =>
    ({ result: await L.addFlag(store, uid, Number(body.level), Number(body.attempt), Date.now(), Number(body.tz ?? 0)) }),
  'GET /race': async ({ uid, url, store }) => {
    const w = L.raceWindow(Date.now(), Number(url.searchParams.get('tz') ?? 0));
    return { weekId: w.weekId, active: w.active, endMs: w.endMs, standings: await L.standings(store, uid, w.weekId) };
  },
  'POST /race/claim': async ({ uid, body, store }) => L.claimRace(store, uid, String(body.weekId), Date.now(), Number(body.tz ?? 0)),

  // Çökme/hata raporu: kişisel veri yok; imza başına sayaç + son örnek (Actions › Crash report ile okunur).
  'POST /crash': async ({ body, store }) => {
    const msg = String(body.message ?? '').slice(0, 300);
    const stack = String(body.stack ?? '').slice(0, 2000);
    const ver = String(body.version ?? '').slice(0, 20);
    const plat = String(body.platform ?? '').slice(0, 10);
    let h = 0;
    for (const c of (msg.split('\n')[0] + stack.split('\n')[0])) h = (h * 31 + c.charCodeAt(0)) | 0;
    const id = `crashes/${plat}-${(h >>> 0).toString(16)}`;
    await store.run(async (tx) => {
      const d = (await tx.get(id)) ?? { count: 0, first: Date.now() };
      tx.set(id, { ...d, count: (d.count ?? 0) + 1, message: msg, stack, version: ver, platform: plat, scene: String(body.scene ?? '').slice(0, 40), last: Date.now() });
    });
    return { ok: true };
  },

  // Usta Puanı: bölüm sonucu → sunucu puanı hesaplar; özet + çevre döner
  'POST /score': async ({ uid, body, board }) => S.submit(board, uid, body, Date.now()),
  'GET /score': async ({ uid, url, board }) => S.summary(board, uid, Date.now(), Number(url.searchParams.get('tz') ?? 0)),
  'POST /score/claim': async ({ uid, body, board }) => S.claim(board, uid, Date.now(), Number(body.tz ?? 0)),
  'POST /score/nick': async ({ uid, body, board }) => S.setNick(board, uid, body, Date.now()),
  'POST /score/minor': async ({ uid, body, board }) => { await board.setMinor(uid, body.minor ? 1 : 0); return { ok: true }; },

  'POST /delete': async ({ uid, store, board }) => { await L.deletePlayer(store, uid, Date.now()); await board.remove(uid); return { ok: true }; },
};

async function levelAsset(env: Env, url: URL, file: string, cache: string): Promise<Response> {
  if (!env.ASSETS) return json({ error: 'not_found' }, 404);
  const r = await env.ASSETS.fetch(new Request(new URL(file, url.origin).toString()));
  if (!r.ok) return json({ error: 'not_found' }, 404);
  return new Response(r.body, { status: 200, headers: { 'content-type': 'application/json', 'cache-control': cache } });
}

const json = (data: unknown, status = 200) =>
  new Response(JSON.stringify(data), { status, headers: { 'content-type': 'application/json' } });

export default {
  async fetch(req: Request, env: Env): Promise<Response> {
    const url = new URL(req.url);
    const path = url.pathname.replace(/\/+$/, '') || '/';
    const store = new D1Store(env.DB);
    try {
      // app-ads.txt (IAB): AdMob'un bu yayıncı hesabını yetkili satıcı olarak doğrulaması için. Mağaza kaydındaki
      // "web sitesi" alanı bu alan adını göstermeli; yoksa AdMob "app-ads.txt bulunamadı" uyarısı verir.
      // Kök adres: mağaza kaydındaki "web sitesi" burayı gösterir (kısa tanıtım + gizlilik + iletişim).
      if (req.method === 'GET' && path === '/') {
        const tr = (req.headers.get('accept-language') ?? '').startsWith('tr');
        const html = `<!doctype html><html lang="${tr ? 'tr' : 'en'}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Kilim</title><style>body{margin:0;font:17px/1.6 system-ui,sans-serif;background:#f6eee3;color:#3a2a20}main{max-width:560px;margin:0 auto;padding:64px 24px;text-align:center}
h1{font-size:44px;margin:0 0 8px;color:#b8432f}p{margin:12px 0}a{color:#b8432f}</style></head><body><main>
<h1>Kilim</h1>
<p>${tr ? 'Renkli parçaları tezgâha yerleştir, kilim desenlerini doku. iOS ve Android için desen bulmacası.' : 'Place the coloured pieces on the loom and weave kilim patterns. A pattern puzzle for iOS and Android.'}</p>
<p><a href="/privacy">${tr ? 'Gizlilik Politikası' : 'Privacy Policy'}</a> · <a href="mailto:oyunkilim@gmail.com">oyunkilim@gmail.com</a></p>
</main></body></html>`;
        return new Response(html, { headers: { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'public, max-age=3600' } });
      }
      if (req.method === 'GET' && path === '/app-ads.txt')
        return new Response('google.com, pub-4872066441384078, DIRECT, f08c47fec0942fa0\n',
          { headers: { 'content-type': 'text/plain; charset=utf-8', 'cache-control': 'public, max-age=3600' } });
      if (req.method === 'GET' && (path === '/privacy' || path === '/gizlilik'))
        return privacyPage(url.searchParams.get('lang') ?? (path === '/privacy' && !(req.headers.get('accept-language') ?? '').startsWith('tr') ? 'en' : 'tr'));
      if (req.method === 'GET' && (path === '/support' || path === '/destek'))
        return supportPage(url.searchParams.get('lang') ?? (path === '/support' ? 'en' : 'tr'));
      // Haftalık bölüm paketleri (kimliksiz, statik): manifest kısa, paket uzun önbellek (sürüm adresi değişmez).
      if (req.method === 'GET' && path === '/levels/manifest') return levelAsset(env, url, '/levels/manifest.json', 'public, max-age=300');
      const pm = req.method === 'GET' ? /^\/levels\/pack\/(\d+)$/.exec(path) : null;
      if (pm) return levelAsset(env, url, `/levels/pack/${pm[1]}.json`, 'public, max-age=31536000, immutable');
      // Mağaza bildirimleri (kimliksiz; içerik Apple/Google API'sinden yeniden doğrulanır)
      // Anonim ölçüm: kimlik doğrulama yok, kişisel veri yok; yalnız sayaç artırır (en çok 200 kalem, n ≤ 500)
      if (req.method === 'POST' && path === '/m') return json(await metricsIngest(env, await req.json().catch(() => ({}))));
      if (req.method === 'GET' && path === `/stats/${STATS_PATH}`) return statsPage(env, url);
      if (req.method === 'POST' && path === '/notify/apple') return json(await appleNotification(env, store, await req.json()));
      if (req.method === 'POST' && path === '/notify/google') {
        if (!env.RTDN_TOKEN || url.searchParams.get('token') !== env.RTDN_TOKEN) return json({ error: 'forbidden' }, 403);
        return json(await googleNotification(store, await req.json()));
      }

      const h = routes[`${req.method} ${path}`];
      if (!h) return json({ error: 'not_found' }, 404);
      const auth = req.headers.get('authorization') ?? '';
      const uid = auth.startsWith('Bearer ') ? await verifyFirebaseToken(auth.slice(7), env.FIREBASE_PROJECT_ID).catch(() => null) : null;
      if (!uid) return json({ error: 'unauthenticated' }, 401);
      const body = req.method === 'GET' ? {} : await req.json().catch(() => ({}));
      return json(await h({ uid, body, url, store, env, board: new D1Board(env.DB) }));
    } catch (e) {
      console.error(path, e);
      return json({ error: 'internal' }, 500);
    }
  },
};

/** App Store Server Notifications v2: REFUND/REVOKE → işlem Apple API'sinden yeniden çekilir, iptal tarihi varsa iade işlenir. */
async function appleNotification(env: Env, store: Store, body: any) {
  const n = decodePayload(String(body.signedPayload ?? ''));
  if (n.notificationType !== 'REFUND' && n.notificationType !== 'REVOKE') return { ignored: n.notificationType };
  const claimed = decodePayload(String(n.data?.signedTransactionInfo ?? ''));
  const tx = await appleTransaction(env, String(claimed.transactionId));
  if (!tx?.revocationDate) return { ignored: 'not_revoked' };
  return { refunded: await L.markRefunded(store, tx.originalTransactionId ?? tx.transactionId, Date.now()) };
}

/** Google Play RTDN (Pub/Sub push): iptal edilen satın alma. */
async function googleNotification(store: Store, body: any) {
  const msg = JSON.parse(atob(String(body?.message?.data ?? '')));
  const orderId = msg?.voidedPurchaseNotification?.orderId;
  if (!orderId) return { ignored: true };
  return { refunded: await L.markRefunded(store, orderId, Date.now()) };
}

/** Mağaza "destek" bağlantısı: iletişim e-postası, sık sorulanlar, gizlilik ve hesap silme. */
function supportPage(lang: string): Response {
  const tr = lang !== 'en';
  const t = tr
    ? { title: 'Kilim: Desen Bulmacası · Destek', h: 'Destek', mail: 'Soru, öneri ve sorunlar için bize yazın:', faq: 'Sık sorulanlar',
        q: [['Satın aldığım ürün gelmedi', 'Ayarlar › Satın alımları geri yükle düğmesine basın. Sorun sürerse makbuz ekran görüntüsüyle bize yazın.'],
            ['İlerlemem kayboldu', 'Oyun ilerlemenizi cihazda ve sunucuda saklar. Aynı cihazda uygulamayı silmeden güncellemeniz yeterlidir.'],
            ['Hesabımı ve verilerimi silmek istiyorum', 'Ayarlar › Verilerimi sil ile tüm sunucu kayıtlarınız silinir.']],
        priv: 'Gizlilik politikası' }
    : { title: 'Kilim: Pattern Puzzle · Support', h: 'Support', mail: 'For questions, ideas and problems, email us:', faq: 'FAQ',
        q: [['My purchase did not arrive', 'Tap Settings › Restore purchases. If it persists, email us with your receipt.'],
            ['I lost my progress', 'Progress is stored on your device and our server. Update the app without deleting it.'],
            ['Delete my account and data', 'Settings › Delete my data removes all your server records.']],
        priv: 'Privacy policy' };
  const html = `<!doctype html><html lang="${tr ? 'tr' : 'en'}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>${t.title}</title><style>body{font-family:system-ui,sans-serif;max-width:680px;margin:40px auto;padding:0 20px;color:#3b2418;background:#fbf4e6}h1{color:#b8432f}a{color:#b8432f}dt{font-weight:600;margin-top:14px}</style></head>
<body><h1>${t.h}</h1><p>${t.mail} <a href="mailto:oyunkilim@gmail.com">oyunkilim@gmail.com</a></p><h2>${t.faq}</h2><dl>${t.q.map(([a, b]) => `<dt>${a}</dt><dd>${b}</dd>`).join('')}</dl>
<p><a href="/${tr ? 'gizlilik' : 'privacy'}">${t.priv}</a></p></body></html>`;
  return new Response(html, { headers: { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'public, max-age=3600' } });
}



// ---------------------------------------------------------------- anonim ölçüm + gösterge sayfası (12.12)
const STATS_PATH = 'k7w2-dokuma-9fq4x';   // yetenek bağlantısı: yalnız toplu, kişisel olmayan sayılar
const KEY_RE = /^(ls|lw|lf|lq|tut|iap|adr|adi|np|npy|ng|nd|rd|rfi|rff|open:\d{4}-\d{2}-\d{2})$/;

async function metricsIngest(env: Env, body: any) {
  const day = typeof body?.d === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(body.d) ? body.d : new Date().toISOString().slice(0, 10);
  const items = Array.isArray(body?.i) ? body.i.slice(0, 200) : [];
  const stmts = [];
  for (const it of items) {
    const k = String(it?.k ?? ''), l = Math.max(0, Math.min(100000, Number(it?.l) | 0)), n = Math.max(1, Math.min(500, Number(it?.n) | 0));
    if (!KEY_RE.test(k)) continue;
    stmts.push(env.DB.prepare('INSERT INTO metrics(day,k,l,n) VALUES(?,?,?,?) ON CONFLICT(day,k,l) DO UPDATE SET n = n + excluded.n').bind(day, k, l, n));
  }
  if (stmts.length) await env.DB.batch(stmts);
  return { ok: true, n: stmts.length };
}

async function statsPage(env: Env, url: URL): Promise<Response> {
  const days = Math.max(1, Math.min(90, Number(url.searchParams.get('days') ?? 30)));
  const since = new Date(Date.now() - days * 86400000).toISOString().slice(0, 10);
  const lv = (await env.DB.prepare(`SELECT l, SUM(CASE WHEN k='ls' THEN n ELSE 0 END) s, SUM(CASE WHEN k='lw' THEN n ELSE 0 END) w,
      SUM(CASE WHEN k='lf' THEN n ELSE 0 END) f, SUM(CASE WHEN k='lq' THEN n ELSE 0 END) q
      FROM metrics WHERE day >= ? AND k IN ('ls','lw','lf','lq') GROUP BY l ORDER BY l`).bind(since).all()).results as any[];
  const op = (await env.DB.prepare(`SELECT k, l, SUM(n) n FROM metrics WHERE k LIKE 'open:%' AND substr(k,6) >= ? GROUP BY k, l`).bind(since).all()).results as any[];
  const tot = (await env.DB.prepare(`SELECT k, SUM(n) n FROM metrics WHERE day >= ? AND k IN ('iap','adr','adi','tut','np','npy','ng','nd','rd','rfi','rff') GROUP BY k`).bind(since).all()).results as any[];
  const coh: Record<string, Record<number, number>> = {};
  for (const r of op) { const c = String(r.k).slice(5); (coh[c] ??= {})[Number(r.l)] = Number(r.n); }
  const pct = (a: number, b: number) => (b > 0 ? `${Math.round((100 * a) / b)}%` : '–');
  const cohRows = Object.keys(coh).sort().reverse().map((c) => {
    const d = coh[c], b = d[0] ?? 0;
    return `<tr><td>${c}</td><td>${b}</td><td>${pct(d[1] ?? 0, b)}</td><td>${pct(d[7] ?? 0, b)}</td><td>${pct(d[30] ?? 0, b)}</td></tr>`;
  }).join('');
  const sum = (x: number) => x;
  let B = 0, R1 = 0, R7 = 0, R30 = 0;
  for (const c of Object.keys(coh)) { const d = coh[c]; B += d[0] ?? 0; R1 += d[1] ?? 0; R7 += d[7] ?? 0; R30 += d[30] ?? 0; }
  const lvRows = lv.map((r) => {
    const s = Number(r.s), w = Number(r.w), q = Number(r.q), f = Number(r.f);
    const warn = s >= 10 && q / s > 0.08 ? ' style="background:#fde8e8"' : '';
    return `<tr${warn}><td>${r.l}</td><td>${s}</td><td>${w}</td><td>${f}</td><td>${q}</td><td>${pct(w, s)}</td><td>${pct(q, s)}</td></tr>`;
  }).join('');
  const t = Object.fromEntries(tot.map((r) => [r.k, Number(r.n)]));
  const html = `<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Kilim · Ölçüm</title><style>body{font-family:system-ui,sans-serif;margin:16px;color:#1e2f5c}table{border-collapse:collapse;margin:8px 0 20px;font-size:14px}
td,th{border:1px solid #d6dbe8;padding:4px 8px;text-align:right}th{background:#eef1f8}.k{display:inline-block;margin:0 16px 8px 0;padding:10px 14px;background:#f4f6fb;border-radius:8px}</style>
<h2>Kilim · son ${sum(days)} gün (anonim)</h2>
<div><span class="k">Yeni oyuncu <b>${B}</b></span><span class="k">1. gün <b>${pct(R1, B)}</b></span><span class="k">7. gün <b>${pct(R7, B)}</b></span><span class="k">30. gün <b>${pct(R30, B)}</b></span>
<span class="k">Satın alma <b>${t.iap ?? 0}</b></span><span class="k">Ödüllü reklam <b>${t.adr ?? 0}</b></span><span class="k">Ara reklam <b>${t.adi ?? 0}</b></span></div>
<h3>Bildirim izni</h3><div><span class="k">Ön soru <b>${t.np ?? 0}</b></span><span class="k">Evet <b>${t.npy ?? 0}</b></span><span class="k">İzin verdi <b>${t.ng ?? 0}</b></span><span class="k">Reddetti <b>${t.nd ?? 0}</b></span><span class="k">İzin oranı <b>${pct(t.ng ?? 0, t.np ?? 0)}</b></span></div>
<h3>Oda görselleri</h3><div><span class="k">İndi <b>${t.rd ?? 0}</b></span><span class="k">Liste alınamadı <b>${t.rfi ?? 0}</b></span><span class="k">Dosya inmedi <b>${t.rff ?? 0}</b></span></div>
<h3>Tutunma (kurulum gününe göre)</h3><table><tr><th>Kurulum</th><th>Oyuncu</th><th>1. gün</th><th>7. gün</th><th>30. gün</th></tr>${cohRows}</table>
<h3>Bölüm hunisi</h3><p>Kırmızı satır: en az 10 başlangıçta bırakma %8'in üstünde.</p>
<table><tr><th>Bölüm</th><th>Başladı</th><th>Kazandı</th><th>Kaybetti</th><th>Bıraktı</th><th>Kazanma</th><th>Bırakma</th></tr>${lvRows}</table></html>`;
  return new Response(html, { headers: { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'no-store' } });
}
