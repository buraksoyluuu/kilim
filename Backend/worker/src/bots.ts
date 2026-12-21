// Rakipler (0.6.0): gerçek oyuncu azken sıralamalar boş görünmesin diye 50 kişilik rakip listesi.
// Gerçek oyuncu sayısı arttıkça rakipler kendiliğinden azalır (gerçek + rakip = en az BOT_TARGET).
// Her şey zamana bağlı ve deterministik: aynı anda soran herkes aynı tabloyu görür, rakipler gün içinde
// ilerler, kendi aralarında ve oyuncuyla yer değiştirir. Veritabanına hiçbir şey yazılmaz.

export const BOT_TARGET = 50;

export const BOT_NICKS = [
  'AyseNur', 'mert_42', 'Elif.K', 'Zeynep_dokur', 'Kerem', 'Selin34', 'ozan.y', 'Busra_', 'emre1907', 'Deniz K',
  'Melis', 'Can_06', 'Ece.T', 'burak.mavi', 'Ipek', 'Yusuf35', 'Damla_', 'Hakan.K', 'Esra_nur', 'Onur',
  'Gizem.a', 'Baris_16', 'Nazli', 'sinem.k', 'Tolga', 'Merve_01', 'Kaan.e', 'Ceren', 'Furkan_7', 'Asli.d',
  'Sude', 'Okan_35', 'Irem', 'Volkan.T', 'Hande_', 'Serkan', 'Ebru.k', 'Arda_10', 'Pinar', 'Levent.s',
  'Duygu_', 'Ali.r', 'Gamze', 'Cem_34', 'Tugba.y', 'Anna', 'luna.mia', 'Leo_K', 'Sophie', 'Noah.b',
];

export interface BotRow { uid: string; nick: string; total: number; minor: number }

const DAY = 86_400_000;
/** Rakiplerin "katıldığı" gün: toplam puan buradan bu yana büyür. */
const T0 = Date.UTC(2026, 11, 1);

export function h32(s: string): number {
  let h = 2166136261;
  for (const c of s) h = Math.imul(h ^ c.charCodeAt(0), 16777619) >>> 0;
  return h;
}
const r01 = (s: string) => (h32(s) % 100_000) / 100_000;
const r10 = (x: number) => Math.max(0, Math.round(x / 10) * 10);

/** Rakipler gerçek oyuncu FADE_FROM'a ulaşana kadar tam (50) kalır, FADE_TO'ya kadar azalarak çekilir. */
export const FADE_FROM = 150, FADE_TO = 200;
export function botCount(real: number): number {
  const r = Math.max(0, real);
  if (r <= FADE_FROM) return BOT_TARGET;
  if (r >= FADE_TO) return 0;
  return Math.round(BOT_TARGET * (FADE_TO - r) / (FADE_TO - FADE_FROM));
}

/** Takma ad seçmemiş gerçek oyuncu için doğal görünen ad (rakiplerle aynı tarz; eski "Muska #2251" biçimi yerine). */
const FIRST = ['Ayşe', 'Fatma', 'Zehra', 'Elif', 'Merve', 'Seda', 'Gül', 'Hatice', 'Nur', 'Derya', 'Sevgi', 'Esin', 'Ahmet', 'Mehmet', 'Murat', 'Emre',
  'Cansu', 'Yasemin', 'Tuba', 'Özge', 'Kübra', 'Şule', 'Leyla', 'Hülya', 'Serap', 'Aylin', 'Berk', 'Umut', 'Sinan', 'Ozan', 'Gökhan', 'Fikret'];
export function naturalNick(uid: string): string {
  const h = h32('n' + uid);
  const f = FIRST[h % FIRST.length];
  const style = (h >>> 8) % 4;
  const num = 10 + ((h >>> 12) % 90);
  return style === 0 ? `${f}${num}` : style === 1 ? `${f.toLocaleLowerCase('tr')}_${num}` : style === 2 ? `${f} ${String.fromCharCode(65 + ((h >>> 16) % 26))}.` : `${f}.${num}`;
}

/** Gösterilecek rakipler: sabit bir karışık sırayla ilk n (azalırken her basamaktan eşit eksilir). */
export function botIds(n: number): number[] {
  const all = [...Array(BOT_NICKS.length).keys()].sort((a, b) => h32(`perm${a}`) - h32(`perm${b}`));
  return all.slice(0, Math.min(n, all.length)).sort((a, b) => a - b);
}

/** Basamak: iki rakip aynı basamakta (100'de 2 kişi, 90'da 2 kişi gibi), basamaklar geometrik iner. */
const step = (i: number) => Math.floor(i / 2);

/** Tüm zamanlar: en üst ~52.000, en alt ~400; her rakip kendi hızında her gün büyür. */
export function botTotal(i: number, nowMs: number): number {
  const base = 52_000 * Math.pow(0.82, step(i)) * (1 - 0.035 * (i % 2) - 0.02 * r01(`b${i}`));
  const days = Math.max(0, (nowMs - T0) / DAY);
  const rate = 0.004 + 0.014 * r01(`r${i}`);
  return r10(base * (1 + rate * days));
}

/** İlerleme eğrisi: bazı rakipler haftanın/günün başında hızlı, bazıları sonunda (sıralar kesişir). */
const curve = (x: number, pace: number) => Math.pow(Math.min(1, Math.max(0, x)), pace);

// 0.6.1 (21.12): hafta/gün başında tüm rakipler 0'dı; yeni oyuncu 2 bölümde "1 oyuncu arasında 1." oluyordu, gece "Bugün"
// tahtası boştu. Artık rakipler gece de oynar, eğriler öne yüklüdür (pace < 1) ve hafta/gün yarım gün önden başlar:
// hafta başında oyuncunun önünde ~15 kişi vardır, birincilik emek ister.
const WEEK_HEAD = 0.5, DAY_HEAD_H = 3;

/** Haftalık puan: hafta başından (Pazartesi 00:00 yerel) bu yana (yarım gün önden). */
export function botWeek(i: number, week: string, weekStartMs: number, nowMs: number): number {
  const end = 7_000 * Math.pow(0.84, step(i)) * (0.85 + 0.3 * r01(`w${week}${i}`));
  const pace = 0.35 + 0.65 * r01(`p${week}${i}`);
  const x = ((nowMs - weekStartMs) / DAY + WEEK_HEAD) / (7 + WEEK_HEAD);
  return r10(end * curve(x, pace));
}

/** Günlük puan: gün boyu (gece de) oynanır, 3 saat önden; her gün rakiplerin ~%20'si hiç oynamaz. */
export function botDay(i: number, day: string, dayStartMs: number, nowMs: number): number {
  if (r01(`a${day}${i}`) < 0.2) return 0;
  const end = 1_800 * Math.pow(0.84, step(i)) * (0.6 + 0.8 * r01(`d${day}${i}`));
  const pace = 0.35 + 0.85 * r01(`q${day}${i}`);
  const x = ((nowMs - dayStartMs) / 3_600_000 + DAY_HEAD_H) / (24 + DAY_HEAD_H);
  return r10(end * curve(x, pace));
}

export type BoardKind = 'all' | 'week' | 'day';

/** Belirli bir tahta ve an için gösterilen rakipler (puanı 0 olanlar haftalık/günlükte listeye girmez). */
export function bots(kind: BoardKind, n: number, key: string, startMs: number, nowMs: number): BotRow[] {
  return botIds(n).map((i) => ({
    uid: `bot:${i}`, nick: BOT_NICKS[i], minor: 0,
    total: kind === 'all' ? botTotal(i, nowMs) : kind === 'week' ? botWeek(i, key, startMs, nowMs) : botDay(i, key, startMs, nowMs),
  })).filter((b) => kind === 'all' || b.total > 0);
}

/**
 * Bildirim için "kovalayan": şu an oyuncunun altında olup önümüzdeki saatlerde onu geçecek ilk rakip.
 * Oyuncu oynamazsa o saatte "X seni geçti" bildirimi gider (istemci yerel bildirim kurar).
 */
export function chaser(kind: 'week' | 'day', n: number, key: string, startMs: number, nowMs: number, myPts: number, horizonH = 24) {
  if (myPts <= 0) return null;
  const endMs = startMs + (kind === 'week' ? 7 : 1) * DAY;
  const ids = botIds(n);
  const val = (i: number, t: number) => kind === 'week' ? botWeek(i, key, startMs, t) : botDay(i, key, startMs, t);
  const below = ids.filter((i) => val(i, nowMs) <= myPts);
  for (let h = 1; h <= horizonH; h++) {
    const t = nowMs + h * 3_600_000;
    if (t >= endMs) break;
    const by = below.filter((i) => val(i, t) > myPts).sort((a, b) => val(b, t) - val(a, t));
    if (by.length) return { nick: BOT_NICKS[by[0]], inMin: h * 60, board: kind };
  }
  return null;
}
