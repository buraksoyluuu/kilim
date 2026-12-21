import { BOT_NICKS, BoardKind, BotRow, botCount, bots, chaser, naturalNick } from './bots';

// Usta Puanı + sıralama. Puanı telefon değil sunucu hesaplar (bölüm, yıldız, ipucu, deneme bilgisinden);
// her bölümün yalnızca EN İYİ puanı sayılır (aynı bölümü tekrar oynayarak puan şişirilemez).
// Takma adı da sunucu üretir (serbest metin yok → kişisel veri yok, küfür yok). 18 yaş altı oyuncunun adı
// başkalarına gösterilmez ("Gizli oyuncu").

export const TIER_POINTS: Record<string, number> = { easy: 100, normal: 150, hard: 300, boss: 450, extreme: 700, ultra: 1000 };
const WAVE = ['easy', 'easy', 'easy', 'normal', 'hard', 'easy', 'easy', 'normal', 'hard', 'boss'];
export const MIN_GAP_MS = 4_000;           // iki bölüm sonucu arası en az süre (bot/tekrar gönderim)
export const DAILY_POINTS = 120;           // Günün Deseni: 3 yıldızda
export const WEEK_PRIZES = [               // haftalık: yüzdelik dilim → coin (+ ilk %1'e çerçeve)
  { pct: 1, coins: 1000, frame: true },
  { pct: 10, coins: 500, frame: false },
  { pct: 25, coins: 250, frame: false },
];
export const MIN_WEEK_PLAYERS = 20;        // daha az katılımcıda ödül yok (tek başına %1 olunmasın)

/** Core/Runtime/LevelData.TierForId ile aynı kural. */
export function tierForId(id: number): string {
  if (id >= 50 && id % 50 === 0) return 'ultra';
  if (id >= 25 && id % 20 === 5) return 'extreme';
  let t = WAVE[(id - 1) % 10];
  if (id <= 15 && (t === 'hard' || t === 'boss')) t = 'normal';
  return t;
}

/** Bölüm puanı: zorluk tabanı × yıldız (1★ %60, 2★ %80, 3★ %100) + ipucusuz %20 + ilk denemede %20. */
export function levelPoints(level: number, stars: number, hints: number, attempt: number): number {
  if (!(level >= 1 && level <= 100_000) || !(stars >= 1 && stars <= 3)) return 0;
  const base = TIER_POINTS[tierForId(level)];
  let p = base * [0, 0.6, 0.8, 1][stars];
  if (hints <= 0) p += base * 0.2;
  if (attempt === 1) p += base * 0.2;
  return Math.round(p);
}

/** Hafta kimliği: Pazartesi 00:00 (yerel saat dilimine göre) başlayan haftanın tarihi. */
export function weekId(nowMs: number, tzOffsetMin: number): string {
  const local = new Date(nowMs + tzOffsetMin * 60_000);
  const dow = (local.getUTCDay() + 6) % 7;               // Pazartesi = 0
  const monday = new Date(Date.UTC(local.getUTCFullYear(), local.getUTCMonth(), local.getUTCDate() - dow));
  return monday.toISOString().slice(0, 10);
}

export function previousWeekId(nowMs: number, tzOffsetMin: number): string {
  return weekId(nowMs - 7 * 86_400_000, tzOffsetMin);
}

const NICKS = [
  'Safran Kuşu', 'Gece Dokumacısı', 'Mavi Boncuk', 'Zeytin Dalı', 'Sessiz İlmek', 'Kırmızı Yün', 'Nar Çiçeği', 'Ay Işığı',
  'Lale Deseni', 'Pamuk Bulut', 'Çini Ustası', 'Yayla Rüzgârı', 'İnce Saçak', 'Altın Mekik', 'Kervan Yolu', 'Göbek Motifi',
  'Bereket', 'Kuş Gözü', 'Elibelinde', 'Koçboynuzu', 'Hayat Ağacı', 'Su Yolu', 'Yıldız Göl', 'Bukağı', 'Muska', 'Pıtrak',
  'Akrep Kuyruğu', 'Saç Bağı', 'Küpe Motifi', 'Çengel', 'Turna Teli', 'Kervansaray',
];

/** Oyuncu kimliğinden kararlı takma ad: "Elibelinde #4821". */
export function nickFor(uid: string): string {
  let h = 2166136261;
  for (const c of uid) h = Math.imul(h ^ c.charCodeAt(0), 16777619) >>> 0;
  return `${NICKS[h % NICKS.length]} #${1000 + (Math.floor(h / NICKS.length) % 9000)}`;
}

export interface Row { uid: string; nick: string; total: number; minor: number }
export type Period = 'w' | 'd';

/** Sıralama deposu: üretimde D1 tabloları (schema.sql: scores, score_levels, score_weeks, score_days), testte bellek. */
export interface Board {
  player(uid: string): Promise<Row & { updated: number } | null>;
  levelBest(uid: string, key: string): Promise<number>;
  /** Bölüm en iyisini yaz, toplam, hafta ve günü farkla artır (tek işlem). */
  apply(uid: string, nick: string, minor: number, key: string, best: number, diff: number, week: string, day: string, nowMs: number): Promise<void>;
  setMinor(uid: string, minor: number): Promise<void>;
  setNick(uid: string, nick: string, minor: number, nowMs: number): Promise<void>;
  /** Adı bu oyuncuya ayırır (büyük/küçük harf, boşluk ve noktalama fark etmez). Başkasındaysa false. */
  claimNick(uid: string, key: string): Promise<boolean>;
  rankAll(total: number): Promise<{ rank: number; players: number }>;
  activeSince(ms: number): Promise<number>;
  around(uid: string, total: number, n: number): Promise<Row[]>;
  top(n: number): Promise<Row[]>;
  /** Hafta (w) / gün (d) puanı, sırası, çevresi, ilkleri. */
  period(uid: string, t: Period, key: string): Promise<number>;
  rankPeriod(t: Period, key: string, pts: number): Promise<{ rank: number; players: number }>;
  aroundPeriod(uid: string, t: Period, key: string, pts: number, n: number): Promise<Row[]>;
  topPeriod(t: Period, key: string, n: number): Promise<Row[]>;
  claimWeek(uid: string, week: string): Promise<boolean>;     // true: ilk kez (ödül verilebilir)
  remove(uid: string): Promise<void>;
}

/** Yerel gün kimliği ve o günün başlangıcı (UTC ms). */
export function dayId(nowMs: number, tzOffsetMin: number): string {
  return new Date(nowMs + tzOffsetMin * 60_000).toISOString().slice(0, 10);
}
const startMs = (localDate: string, tz: number) => Date.parse(localDate + 'T00:00:00Z') - tz * 60_000;

// ---------- Takma ad (0.6.0) ----------
// 18 yaş altı (ya da yaşı bilinmeyen) yalnız hazır listeden seçer: serbest metin yok → kişisel veri ve küfür yok.
// Yetişkin serbest yazar: harf/rakam/boşluk/_.- ve 3–16 karakter, küfür süzgecinden geçer.
export const NICK_A = ['Mavi', 'Altın', 'Sessiz', 'Neşeli', 'Hızlı', 'Usta', 'Minik', 'Parlak', 'Gece', 'Yayla', 'Rüzgâr', 'Kızıl', 'Bulut', 'Zeytin', 'Safran', 'Lale'];
export const NICK_B = ['Mekik', 'İlmek', 'Boncuk', 'Turna', 'Nar', 'Yıldız', 'Kuş', 'Tezgâh', 'Desen', 'Motif', 'Kilim', 'Yün', 'Saçak', 'Çini', 'Ay', 'Kervan'];
const PRESET = new RegExp(`^(${NICK_A.join('|')}) (${NICK_B.join('|')}) [1-9][0-9]$`, 'u');
export const isPresetNick = (n: string) => PRESET.test(n);

const BAD_WORDS = ['amk', 'amına', 'amina', 'aminako', 'sik', 'siktir', 'sikerim', 'orospu', 'orosbu', 'piç', 'yarrak', 'yarak', 'ibne', 'kahpe',
  'pezevenk', 'ananı', 'anani', 'gavat', 'kaltak', 'yavşak', 'yavsak', 'şerefsiz', 'serefsiz', 'fuck', 'shit', 'bitch', 'cunt', 'dick', 'pussy', 'nigger',
  'nigga', 'faggot', 'whore', 'slut', 'porn', 'porno', 'sex', 'seks', 'nazi', 'hitler', 'admin', 'moderat', 'kilimgames', 'apple', 'google'];
const BAD_TOKENS = ['am', 'aq', 'oç', 'oc', 'göt', 'got', 'mal', 'puşt', 'pust'];

// 0.6.1 (Burak, 21.12): herkes kendi adını yazar, öneri yok; her ad tek bir oyuncuya ait.
// 18 yaş altının yazdığı ad yalnız kendisine görünür, diğerleri "Gizli oyuncu" görür (KVKK/COPPA: kişisel veri yayılmaz).
export function validNick(raw: string, minor: boolean): string | null {
  void minor;
  const n = String(raw ?? '').normalize('NFC').replace(/\s+/g, ' ').trim();
  if (isPresetNick(n)) return n;
  if (!/^[\p{L}\p{N} _.\-]{3,16}$/u.test(n) || !/\p{L}/u.test(n)) return null;
  const low = n.toLocaleLowerCase('tr');
  const flat = low.replace(/[\s_.\-]/g, '').replace(/0/g, 'o').replace(/1/g, 'i').replace(/3/g, 'e').replace(/4/g, 'a').replace(/5/g, 's').replace(/7/g, 't');
  if (BAD_WORDS.some((w) => flat.includes(w) || low.includes(w))) return null;
  if (low.split(/[\s_.\-]+/).some((t) => BAD_TOKENS.includes(t))) return null;
  return n;
}

/** Benzersizlik anahtarı: "Elif K." = "elif_k" = "ELİF K". */
export const nickKey = (n: string) => n.normalize('NFC').toLocaleLowerCase('tr').replace(/[\s_.\-]+/g, '');
const BOT_KEYS = new Set(BOT_NICKS.map(nickKey));

export async function setNick(b: Board, uid: string, body: any, nowMs: number) {
  const minor = !!body.minor;
  const n = validNick(body.nick, minor);
  if (!n) return { status: 'invalid' as const };
  const key = nickKey(n);
  if (BOT_KEYS.has(key) || !(await b.claimNick(uid, key))) return { status: 'taken' as const };
  await b.setNick(uid, n, minor ? 1 : 0, nowMs);
  return { status: 'ok' as const, nick: n };
}

/** 18 yaş altında yalnız hazır listeden gelen ad başkalarına görünür; eski otomatik adlar da güvenli. */
const AUTO = /^.+ #\d{4}$/;
/** Ekranda görünen ad: eski otomatik ad ("Muska #2251") doğal ada döner; 18 altında serbest ad gizlenir. */
const shown = (r: Row, uid: string) => {
  if (!r.nick || AUTO.test(r.nick)) return naturalNick(r.uid);
  return r.uid === uid || !r.minor || isPresetNick(r.nick) ? r.nick : 'Gizli oyuncu';
};

export async function submit(b: Board, uid: string, body: any, nowMs: number) {
  const level = Number(body.level ?? 0), stars = Number(body.stars ?? 0), hints = Number(body.hints ?? 0), attempt = Number(body.attempt ?? 1);
  const daily = String(body.daily ?? '');
  const minor = body.minor ? 1 : 0;
  const tz = Number(body.tz ?? 0);
  const me = await b.player(uid);
  if (me && nowMs - me.updated < MIN_GAP_MS) return { status: 'too_fast' as const, ...(await summary(b, uid, nowMs, tz)) };
  let key: string, pts: number;
  if (/^\d{4}-\d{2}-\d{2}$/.test(daily)) { key = `d:${daily}`; pts = Math.round(DAILY_POINTS * Math.min(3, Math.max(0, stars)) / 3); }
  else { key = `l:${level}`; pts = levelPoints(level, stars, hints, attempt); }
  if (pts <= 0) return { status: 'invalid' as const, ...(await summary(b, uid, nowMs, tz)) };
  // Test/emülatör sürümü: gerçek tabloya yazılmaz, yalnız "yazılsaydı" özeti döner
  if (body.qa) {
    const s = await summary(b, uid, nowMs, tz, pts);
    return { status: 'ok' as const, gained: pts, levelPoints: pts, prevRank: s.rank, qa: true, ...s };
  }
  const old = await b.levelBest(uid, key);
  const diff = Math.max(0, pts - old);
  const prev = me ? await summary(b, uid, nowMs, tz) : null;
  await b.apply(uid, me?.nick ?? nickFor(uid), minor, key, Math.max(old, pts), diff, weekId(nowMs, tz), dayId(nowMs, tz), nowMs);
  const s = await summary(b, uid, nowMs, tz);
  // Bu bölümle geçilen oyuncular (kazanma ekranında "X'i geçtin!")
  const passed = prev ? passedNames(prev.boards.week, s.boards.week) : [];
  return { status: 'ok' as const, gained: diff, levelPoints: pts, prevRank: prev?.rank ?? 0, prevWeekRank: prev?.weekRank ?? 0, passed, ...s };
}

function passedNames(a: View, b: View): string[] {
  if (!a.rank || !b.rank || b.rank >= a.rank) return [];
  const mine = b.around.find((r) => r.me)?.total ?? 0;
  const was = a.around.find((r) => r.me)?.total ?? 0;
  return a.around.filter((r) => !r.me && r.total > was && r.total < mine).map((r) => r.nick).slice(0, 3);
}

export interface ViewRow { nick: string; total: number; me: boolean; rank: number }
export interface View { pts: number; rank: number; players: number; nextGap: number; nextNick: string; around: ViewRow[]; top: ViewRow[] }

/** Gerçek oyuncular + rakipler tek tablo: sıra, çevre (5 üst 5 alt), ilk 10, bir üstteki. */
function merge(uid: string, nick: string, pts: number, realAbove: number, realPlayers: number, around: Row[], top: Row[], bts: BotRow[], counted: boolean): View {
  const meRow: Row = { uid, nick, total: pts, minor: 0 };
  const pool = new Map<string, Row>();
  for (const r of [...around, ...top, ...bts]) pool.set(r.uid, r);
  if (pts > 0) pool.set(uid, { ...(pool.get(uid) ?? meRow), nick, total: pts });
  else pool.delete(uid);
  const sorted = [...pool.values()].sort((x, y) => y.total - x.total || (x.uid === uid ? -1 : y.uid === uid ? 1 : x.uid.localeCompare(y.uid)));
  const botsAbove = bts.filter((b) => b.total > pts).length;
  const players = realPlayers + bts.length + (pts > 0 && !counted ? 1 : 0);
  const rank = pts > 0 ? realAbove + botsAbove + 1 : 0;
  // Sıra numarası: ilk 10 kesin; çevrede kendi sıramızdan göreli
  const topRows = sorted.slice(0, 10).map((r, i) => ({ nick: shown(r, uid), total: r.total, me: r.uid === uid, rank: i + 1 }));
  let aroundRows: ViewRow[] = [];
  const i = sorted.findIndex((r) => r.uid === uid);
  if (i >= 0) aroundRows = sorted.slice(Math.max(0, i - 5), i + 6).map((r, j, arr) => ({
    nick: shown(r, uid), total: r.total, me: r.uid === uid, rank: rank + (j - arr.findIndex((x) => x.uid === uid)),
  }));
  else aroundRows = sorted.slice(-6).map((r) => ({ nick: shown(r, uid), total: r.total, me: false, rank: 0 }));
  const above = i > 0 ? sorted.slice(0, i).reverse().find((r) => r.total > pts) : undefined;
  return { pts, rank, players, nextGap: above ? above.total - pts : 0, nextNick: above ? shown(above, uid) : '', around: aroundRows, top: topRows };
}

/** Oyuncunun üç sıralaması (günlük, haftalık, tüm zamanlar) + bildirim için kovalayan. extra: test sürümünde eklenecek puan. */
export async function summary(b: Board, uid: string, nowMs: number, tz: number, extra = 0) {
  const me = await b.player(uid);
  const nick = me?.nick && !AUTO.test(me.nick) ? me.nick : naturalNick(uid);
  const total = (me?.total ?? 0) + extra;
  const wk = weekId(nowMs, tz), dy = dayId(nowMs, tz);
  const wStart = startMs(wk, tz), dStart = startMs(dy, tz);

  const all = await b.rankAll(total);
  const active = await b.activeSince(nowMs - 14 * 86_400_000);
  const nAll = botCount(active);
  const mine = (me?.total ?? 0) > 0;
  const vAll = merge(uid, nick, total, all.rank - 1, all.players, mine ? await b.around(uid, total, 5) : [], await b.top(10),
    bots('all', nAll, '', 0, nowMs), mine);

  const wpts = (await b.period(uid, 'w', wk)) + extra;
  const w = await b.rankPeriod('w', wk, wpts);
  const nW = botCount(w.players);
  const vW = merge(uid, nick, wpts, w.rank - 1, w.players, wpts > 0 ? await b.aroundPeriod(uid, 'w', wk, wpts, 5) : [], await b.topPeriod('w', wk, 10),
    bots('week', nW, wk, wStart, nowMs), wpts - extra > 0);

  const dpts = (await b.period(uid, 'd', dy)) + extra;
  const d = await b.rankPeriod('d', dy, dpts);
  const nD = botCount(d.players);
  const vD = merge(uid, nick, dpts, d.rank - 1, d.players, dpts > 0 ? await b.aroundPeriod(uid, 'd', dy, dpts, 5) : [], await b.topPeriod('d', dy, 10),
    bots('day', nD, dy, dStart, nowMs), dpts - extra > 0);

  const chase = chaser('week', nW, wk, wStart, nowMs, wpts) ?? chaser('day', nD, dy, dStart, nowMs, dpts);
  return {
    nick, nickSet: !!me && !!me.nick && !AUTO.test(me.nick),
    // Eski alanlar (0.5.x istemcileri)
    total, rank: total > 0 ? vAll.rank : 0, players: vAll.players,
    percentile: vAll.players > 0 && vAll.rank > 0 ? Math.max(1, Math.ceil((vAll.rank / vAll.players) * 100)) : 100,
    week: wk, weekPoints: wpts, weekRank: vW.rank, weekPlayers: vW.players,
    nextGap: vAll.nextGap,
    around: vAll.around.map((r) => ({ nick: r.nick, total: r.total, me: r.me })),
    // 0.6.0: üç tahta + kovalayan
    day: dy, boards: { day: vD, week: vW, all: vAll } as Record<BoardKind, View>,
    chase,
  };
}

/** Geçen haftanın ödülü: yüzdelik dilime göre (rakipler dahil, ekranda görülen sırayla aynı), bir kez. */
export async function claim(b: Board, uid: string, nowMs: number, tz: number) {
  const wk = previousWeekId(nowMs, tz);
  const pts = await b.period(uid, 'w', wk);
  if (pts <= 0) return { status: 'none' as const, week: wk };
  const real = await b.rankPeriod('w', wk, pts);
  const wStart = startMs(wk, tz);
  const bt = bots('week', botCount(real.players), wk, wStart, wStart + 7 * 86_400_000 - 1);
  const rank = real.rank + bt.filter((x) => x.total > pts).length;
  const players = real.players + bt.length;
  if (players < MIN_WEEK_PLAYERS) return { status: 'too_few' as const, week: wk };
  const pct = (rank / players) * 100;
  const prize = WEEK_PRIZES.find((p) => pct <= p.pct);
  if (!prize) return { status: 'none' as const, week: wk, rank, players };
  if (!(await b.claimWeek(uid, wk))) return { status: 'already' as const, week: wk };
  return { status: 'ok' as const, week: wk, rank, players, coins: prize.coins, frame: prize.frame, top: prize.pct };
}

export class MemoryBoard implements Board {
  players = new Map<string, Row & { updated: number }>();
  levels = new Map<string, number>();
  periods = new Map<string, { pts: number; claimed: boolean }>();   // `${t}|${key}|${uid}`
  async player(uid: string) { const p = this.players.get(uid); return p ? { ...p } : null; }
  async levelBest(uid: string, key: string) { return this.levels.get(`${uid}|${key}`) ?? 0; }
  async apply(uid: string, nick: string, minor: number, key: string, best: number, diff: number, week: string, day: string, nowMs: number) {
    const p = this.players.get(uid) ?? { uid, nick, total: 0, minor, updated: 0 };
    p.total += diff; p.minor = minor; p.updated = nowMs; this.players.set(uid, p);
    this.levels.set(`${uid}|${key}`, best);
    for (const [t, k] of [['w', week], ['d', day]] as const) {
      const e = this.periods.get(`${t}|${k}|${uid}`) ?? { pts: 0, claimed: false };
      e.pts += diff; this.periods.set(`${t}|${k}|${uid}`, e);
    }
  }
  async setMinor(uid: string, minor: number) { const p = this.players.get(uid); if (p) p.minor = minor; }
  async setNick(uid: string, nick: string, minor: number, nowMs: number) {
    const p = this.players.get(uid) ?? { uid, nick, total: 0, minor, updated: 0 };
    p.nick = nick; p.minor = minor; this.players.set(uid, p); void nowMs;
  }
  nicks = new Map<string, string>();
  async claimNick(uid: string, key: string) {
    const owner = this.nicks.get(key);
    if (owner && owner !== uid) return false;
    for (const [k, u] of [...this.nicks]) if (u === uid && k !== key) this.nicks.delete(k);
    this.nicks.set(key, uid);
    return true;
  }
  async rankAll(total: number) {
    const all = [...this.players.values()].filter((p) => p.total > 0);
    return { rank: all.filter((p) => p.total > total).length + 1, players: all.length };
  }
  async activeSince(ms: number) { return [...this.players.values()].filter((p) => p.total > 0 && p.updated >= ms).length; }
  private sorted() { return [...this.players.values()].filter((p) => p.total > 0).sort((a, b) => b.total - a.total || a.uid.localeCompare(b.uid)); }
  async around(uid: string, total: number, n: number) {
    const all = this.sorted();
    const i = all.findIndex((p) => p.uid === uid);
    return all.slice(Math.max(0, i - n), i + n + 1).map((p) => ({ uid: p.uid, nick: p.nick, total: p.total, minor: p.minor }));
  }
  async top(n: number) { return this.sorted().slice(0, n).map((p) => ({ uid: p.uid, nick: p.nick, total: p.total, minor: p.minor })); }
  private rows(t: Period, key: string) {
    const out: Row[] = [];
    for (const [k, v] of this.periods) {
      const [tt, kk, uid] = k.split('|');
      if (tt !== t || kk !== key || v.pts <= 0) continue;
      const p = this.players.get(uid);
      out.push({ uid, nick: p?.nick ?? nickFor(uid), total: v.pts, minor: p?.minor ?? 0 });
    }
    return out.sort((a, b) => b.total - a.total || a.uid.localeCompare(b.uid));
  }
  async period(uid: string, t: Period, key: string) { return this.periods.get(`${t}|${key}|${uid}`)?.pts ?? 0; }
  async rankPeriod(t: Period, key: string, pts: number) { const r = this.rows(t, key); return { rank: r.filter((x) => x.total > pts).length + 1, players: r.length }; }
  async aroundPeriod(uid: string, t: Period, key: string, pts: number, n: number) {
    const r = this.rows(t, key); const i = r.findIndex((x) => x.uid === uid); void pts;
    return r.slice(Math.max(0, i - n), i + n + 1);
  }
  async topPeriod(t: Period, key: string, n: number) { return this.rows(t, key).slice(0, n); }
  async claimWeek(uid: string, week: string) {
    const w = this.periods.get(`w|${week}|${uid}`); if (!w || w.claimed) return false; w.claimed = true; return true;
  }
  async remove(uid: string) {
    this.players.delete(uid);
    for (const [k, u] of [...this.nicks]) if (u === uid) this.nicks.delete(k);
    for (const k of [...this.levels.keys()]) if (k.startsWith(uid + '|')) this.levels.delete(k);
    for (const k of [...this.periods.keys()]) if (k.endsWith('|' + uid)) this.periods.delete(k);
  }
}
