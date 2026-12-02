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

/** Sıralama deposu: üretimde D1 tabloları (schema.sql: scores, score_levels, score_weeks), testte bellek. */
export interface Board {
  player(uid: string): Promise<Row & { updated: number } | null>;
  levelBest(uid: string, key: string): Promise<number>;
  /** Bölüm en iyisini yaz, toplam ve haftayı farkla artır (tek işlem). */
  apply(uid: string, nick: string, minor: number, key: string, best: number, diff: number, week: string, nowMs: number): Promise<void>;
  setMinor(uid: string, minor: number): Promise<void>;
  rankAll(total: number): Promise<{ rank: number; players: number }>;
  around(uid: string, total: number, n: number): Promise<Row[]>;
  week(uid: string, week: string): Promise<number>;
  rankWeek(week: string, pts: number): Promise<{ rank: number; players: number }>;
  claimWeek(uid: string, week: string): Promise<boolean>;     // true: ilk kez (ödül verilebilir)
  remove(uid: string): Promise<void>;
}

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
  const before = me?.total ?? 0;
  const old = await b.levelBest(uid, key);
  const diff = Math.max(0, pts - old);
  await b.apply(uid, me?.nick ?? nickFor(uid), minor, key, Math.max(old, pts), diff, weekId(nowMs, tz), nowMs);
  const prevRank = me ? (await b.rankAll(before)).rank : 0;
  return { status: 'ok' as const, gained: diff, levelPoints: pts, prevRank, ...(await summary(b, uid, nowMs, tz)) };
}

/** Oyuncunun özet sıralaması + çevresi + bir sonraki hedef. */
export async function summary(b: Board, uid: string, nowMs: number, tz: number) {
  const me = await b.player(uid);
  const total = me?.total ?? 0;
  const all = await b.rankAll(total);
  const wk = weekId(nowMs, tz);
  const wpts = await b.week(uid, wk);
  const w = await b.rankWeek(wk, wpts);
  const around = me ? await b.around(uid, total, 5) : [];
  const above = around.filter((r) => r.total > total);
  const next = above.length ? Math.min(...above.map((r) => r.total)) - total : 0;
  return {
    nick: me?.nick ?? nickFor(uid),
    total, rank: me ? all.rank : 0, players: all.players,
    percentile: all.players > 0 && me ? Math.max(1, Math.ceil((all.rank / all.players) * 100)) : 100,
    week: wk, weekPoints: wpts, weekRank: wpts > 0 ? w.rank : 0, weekPlayers: w.players,
    nextGap: next,
    around: around.map((r) => ({ nick: r.uid === uid ? r.nick : r.minor ? 'Gizli oyuncu' : r.nick, total: r.total, me: r.uid === uid })),
  };
}

/** Geçen haftanın ödülü: yüzdelik dilime göre, bir kez. */
export async function claim(b: Board, uid: string, nowMs: number, tz: number) {
  const wk = previousWeekId(nowMs, tz);
  const pts = await b.week(uid, wk);
  if (pts <= 0) return { status: 'none' as const, week: wk };
  const r = await b.rankWeek(wk, pts);
  if (r.players < MIN_WEEK_PLAYERS) return { status: 'too_few' as const, week: wk };
  const pct = (r.rank / r.players) * 100;
  const prize = WEEK_PRIZES.find((p) => pct <= p.pct);
  if (!prize) return { status: 'none' as const, week: wk, rank: r.rank, players: r.players };
  if (!(await b.claimWeek(uid, wk))) return { status: 'already' as const, week: wk };
  return { status: 'ok' as const, week: wk, rank: r.rank, players: r.players, coins: prize.coins, frame: prize.frame, top: prize.pct };
}

export class MemoryBoard implements Board {
  players = new Map<string, Row & { updated: number }>();
  levels = new Map<string, number>();
  weeks = new Map<string, { pts: number; claimed: boolean }>();
  async player(uid: string) { const p = this.players.get(uid); return p ? { ...p } : null; }
  async levelBest(uid: string, key: string) { return this.levels.get(`${uid}|${key}`) ?? 0; }
  async apply(uid: string, nick: string, minor: number, key: string, best: number, diff: number, week: string, nowMs: number) {
    const p = this.players.get(uid) ?? { uid, nick, total: 0, minor, updated: 0 };
    p.total += diff; p.minor = minor; p.updated = nowMs; this.players.set(uid, p);
    this.levels.set(`${uid}|${key}`, best);
    const w = this.weeks.get(`${uid}|${week}`) ?? { pts: 0, claimed: false };
    w.pts += diff; this.weeks.set(`${uid}|${week}`, w);
  }
  async setMinor(uid: string, minor: number) { const p = this.players.get(uid); if (p) p.minor = minor; }
  async rankAll(total: number) {
    const all = [...this.players.values()];
    return { rank: all.filter((p) => p.total > total).length + 1, players: all.length };
  }
  async around(uid: string, total: number, n: number) {
    const all = [...this.players.values()].sort((a, b) => b.total - a.total || a.uid.localeCompare(b.uid));
    const i = all.findIndex((p) => p.uid === uid);
    return all.slice(Math.max(0, i - n), i + n + 1).map((p) => ({ uid: p.uid, nick: p.nick, total: p.total, minor: p.minor }));
  }
  async week(uid: string, week: string) { return this.weeks.get(`${uid}|${week}`)?.pts ?? 0; }
  async rankWeek(week: string, pts: number) {
    const all = [...this.weeks.entries()].filter(([k, v]) => k.endsWith(`|${week}`) && v.pts > 0).map(([, v]) => v.pts);
    return { rank: all.filter((x) => x > pts).length + 1, players: all.length };
  }
  async claimWeek(uid: string, week: string) {
    const w = this.weeks.get(`${uid}|${week}`); if (!w || w.claimed) return false; w.claimed = true; return true;
  }
  async remove(uid: string) {
    this.players.delete(uid);
    for (const k of [...this.levels.keys()]) if (k.startsWith(uid + '|')) this.levels.delete(k);
    for (const k of [...this.weeks.keys()]) if (k.startsWith(uid + '|')) this.weeks.delete(k);
  }
}

