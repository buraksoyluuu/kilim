import { test } from 'node:test';
import assert from 'node:assert/strict';
import * as S from '../score';
import * as B from '../bots';

const T0 = Date.UTC(2026, 11, 2, 9); // 2 Aralık 2026 Çarşamba
const TZ = 180;

test('zorluk kuralı istemciyle aynı', () => {
  assert.equal(S.tierForId(10), 'normal');   // 1–15 zor yok
  assert.equal(S.tierForId(25), 'extreme');
  assert.equal(S.tierForId(30), 'boss');
  assert.equal(S.tierForId(100), 'ultra');
});

test('puan: yıldız, ipucusuz, ilk deneme', () => {
  assert.equal(S.levelPoints(1, 3, 0, 1), 140);       // 100 + %20 + %20
  assert.equal(S.levelPoints(1, 1, 2, 3), 60);
  assert.equal(S.levelPoints(100, 3, 0, 1), 1400);
  assert.equal(S.levelPoints(1, 0, 0, 1), 0);         // geçersiz
});

test('tekrar oynamak puan şişirmez, yalnız iyileşme sayılır', async () => {
  const b = new S.MemoryBoard();
  const r1 = await S.submit(b, 'a', { level: 5, stars: 1, hints: 1, attempt: 2, tz: TZ }, T0);
  assert.equal(r1.status, 'ok');
  const r2 = await S.submit(b, 'a', { level: 5, stars: 1, hints: 1, attempt: 2, tz: TZ }, T0 + 10_000);
  assert.equal((r2 as any).gained, 0);
  const r3 = await S.submit(b, 'a', { level: 5, stars: 3, hints: 0, attempt: 2, tz: TZ }, T0 + 20_000);
  assert.equal((r3 as any).gained, (r3 as any).levelPoints - (r1 as any).levelPoints);
  assert.equal(r3.total, (r3 as any).levelPoints);
});

test('çok hızlı gönderim reddedilir', async () => {
  const b = new S.MemoryBoard();
  await S.submit(b, 'a', { level: 1, stars: 3, tz: TZ }, T0);
  assert.equal((await S.submit(b, 'a', { level: 2, stars: 3, tz: TZ }, T0 + 1000)).status, 'too_fast');
});

test('sıra, çevre, sonraki hedef; 18 yaş altında serbest ad gizli', async () => {
  const b = new S.MemoryBoard();
  for (let i = 0; i < 12; i++) await S.submit(b, `u${i}`, { level: i === 11 ? 30 : i + 1, stars: 3, hints: 0, attempt: 1, minor: false, tz: TZ }, T0);
  await S.setNick(b, 'u10', { nick: 'Serbest Ad', minor: false }, T0);
  await b.setMinor('u10', 1);   // sonradan 18 altı olduğu anlaşıldı: serbest ad başkasına görünmez
  const me = await S.summary(b, 'u0', T0, TZ);
  assert.equal(me.players, 62);   // 12 gerçek + 50 rakip
  assert.ok(me.rank >= 1 && me.rank <= 62);
  assert.ok(me.around.some((r) => r.me));
  const top = await S.summary(b, 'u11', T0, TZ);
  assert.ok(top.rank < me.rank, 'daha çok puanlı daha üstte');
  const other = await S.summary(b, 'u9', T0, TZ);
  const all = [...other.boards.all.around, ...other.boards.all.top].map((r) => r.nick);
  assert.ok(!all.includes('Serbest Ad'));
  assert.ok(other.nextGap > 0 && other.boards.all.nextNick.length > 0);
});

test('takma ad kararlı ve serbest metin yok', () => {
  assert.equal(S.nickFor('abc'), S.nickFor('abc'));
  assert.match(S.nickFor('abc'), /^.+ #\d{4}$/);
});

test('haftalık ödül: dilim, bir kez, az katılımda yok', async () => {
  const b = new S.MemoryBoard();
  const lastWeek = T0 - 7 * 86_400_000;
  for (let i = 0; i < 30; i++) await S.submit(b, `u${i}`, { level: 1 + (i % 40), stars: 1 + (i % 3), hints: 0, attempt: 1, tz: TZ }, lastWeek);
  // En iyi oyuncu hafta boyunca çok bölüm bitirir: rakiplerin de üstüne çıkar
  for (let l = 50; l <= 1000; l += 50) await S.submit(b, 'u0', { level: l, stars: 3, hints: 0, attempt: 1, tz: TZ }, lastWeek + l * 10_000);
  const best = 'u0';
  const c = await S.claim(b, best, T0, TZ);
  assert.equal(c.status, 'ok');
  assert.equal((await S.claim(b, best, T0, TZ)).status, 'already');
  const few = new S.MemoryBoard();
  await S.submit(few, 'x', { level: 1, stars: 3, tz: TZ }, lastWeek);
  assert.equal((await S.claim(few, 'x', T0, TZ)).status, 'none');   // rakiplerin gerisinde: ödül yok
});

test('hafta Pazartesi başlar (yerel)', () => {
  assert.equal(S.weekId(T0, TZ), '2026-11-30');
});

test('rakipler: 50 kişi, gerçek oyuncu 150–200 arasında çekilir, zamanla ilerler', async () => {
  assert.equal(B.botCount(10), 50);
  assert.equal(B.botCount(150), 50);
  assert.equal(B.botCount(175), 25);
  assert.equal(B.botCount(200), 0);
  assert.match(B.naturalNick('abc'), /^\S/);
  const b = new S.MemoryBoard();
  await S.submit(b, 'a', { level: 3, stars: 3, hints: 0, attempt: 1, tz: TZ }, T0);
  const s1 = await S.summary(b, 'a', T0, TZ);
  assert.equal(s1.boards.all.players, 51);
  assert.ok(!s1.boards.all.top.some((r) => /#\d{4}$/.test(r.nick)), 'eski otomatik ad görünmez');
  assert.ok(s1.boards.all.top.length === 10 && s1.boards.all.top[0].total > s1.boards.all.top[9].total);
  assert.ok(s1.boards.all.around.some((r) => r.me));
  for (let i = 0; i < 70; i++) await S.submit(b, `r${i}`, { level: 1, stars: 1, tz: TZ }, T0);
  const s2 = await S.summary(b, 'a', T0, TZ);
  assert.equal(s2.boards.all.players, 121);   // 71 gerçek + 50 rakip (henüz 150 altı)
  // Haftalık rakipler hafta ilerledikçe puan toplar
  const e = new S.MemoryBoard();
  await S.submit(e, 'z', { level: 3, stars: 3, tz: TZ }, T0);
  const w1 = await S.summary(e, 'z', T0, TZ);
  const w2 = await S.summary(e, 'z', T0 + 2 * 86_400_000, TZ);
  assert.ok(w2.boards.week.top[0].total > w1.boards.week.top[0].total);
  assert.ok(w2.boards.week.rank >= w1.boards.week.rank, 'oynamayan oyuncu geriye düşer');
});

test('günlük tahta ve kovalayan rakip (bildirim için)', async () => {
  const b = new S.MemoryBoard();
  const morning = Date.UTC(2026, 11, 2, 6);   // 09:00 yerel
  await S.submit(b, 'a', { level: 3, stars: 3, hints: 0, attempt: 1, tz: TZ }, morning);
  const s = await S.summary(b, 'a', morning, TZ);
  assert.equal(s.day, '2026-12-02');
  assert.ok(s.boards.day.pts > 0 && s.boards.day.rank > 0);
  assert.ok(s.chase && s.chase.inMin >= 60 && s.chase.nick.length > 0, 'oynamazsa birisi geçecek');
});

test('bölümle geçilen oyuncular döner', async () => {
  const b = new S.MemoryBoard();
  await S.submit(b, 'a', { level: 1, stars: 3, tz: TZ }, T0);
  const r = await S.submit(b, 'a', { level: 100, stars: 3, hints: 0, attempt: 1, tz: TZ }, T0 + 60_000) as any;
  assert.ok(r.boards.week.rank < r.prevWeekRank);
  assert.ok(Array.isArray(r.passed) && r.passed.length > 0);
});

test('test sürümü (qa) tabloya yazmaz', async () => {
  const b = new S.MemoryBoard();
  const r = await S.submit(b, 'q', { level: 5, stars: 3, tz: TZ, qa: true }, T0) as any;
  assert.equal(r.status, 'ok');
  assert.ok(r.total > 0);
  assert.equal(b.players.size, 0);
});

test('takma ad: herkes kendi adını yazar, süzgeçten geçer, ad tek oyuncuya ait', async () => {
  assert.equal(S.validNick('Mavi Mekik 42', true), 'Mavi Mekik 42');
  assert.equal(S.validNick('Burak', true), 'Burak');   // 0.6.1: çocuk da yazar (başkalarına "Gizli oyuncu" görünür)
  assert.equal(S.validNick('s1kt1r', true), null);
  const u = new S.MemoryBoard();
  assert.equal((await S.setNick(u, 'x', { nick: 'Lale_Kuş' }, T0)).status, 'ok');
  assert.equal((await S.setNick(u, 'y', { nick: 'lale kuş' }, T0)).status, 'taken', 'büyük/küçük harf ve boşluk fark etmez');
  assert.equal((await S.setNick(u, 'x', { nick: 'LALE.KUŞ' }, T0)).status, 'ok', 'kendi adını yeniden yazabilir');
  assert.equal((await S.setNick(u, 'y', { nick: 'Can_06' }, T0)).status, 'taken', 'rakip adları alınmış sayılır');
  assert.equal((await S.setNick(u, 'x', { nick: 'Yeni Ad' }, T0)).status, 'ok');
  assert.equal((await S.setNick(u, 'y', { nick: 'Lale Kuş' }, T0)).status, 'ok', 'bırakılan ad boşa çıkar');
  await S.setNick(u, 'k', { nick: 'Minik Ali', minor: true }, T0);
  await S.submit(u, 'k', { level: 3, stars: 3, tz: TZ, minor: true }, T0);
  await S.submit(u, 'y', { level: 3, stars: 3, tz: TZ }, T0);
  const sy = await S.summary(u, 'y', T0, TZ);
  assert.ok(!JSON.stringify(sy).includes('Minik Ali'), 'çocuğun yazdığı ad başkasına görünmez');
  assert.equal(S.validNick('Burak', false), 'Burak');
  assert.equal(S.validNick('ab', false), null);
  assert.equal(S.validNick('12345', false), null);
  assert.equal(S.validNick('s1kt1r adam', false), null);
  assert.equal(S.validNick('mal oğlu', false), null);
  assert.equal(S.validNick('Malatyalı', false), 'Malatyalı');   // kelime içinde "mal" serbest
  assert.equal(S.validNick('<script>', false), null);
  const b = new S.MemoryBoard();
  assert.equal((await S.setNick(b, 'a', { nick: 'Elif Kara', minor: false }, T0)).status, 'ok');
  await S.submit(b, 'a', { level: 3, stars: 3, tz: TZ }, T0);
  const s = await S.summary(b, 'a', T0, TZ);
  assert.equal(s.nick, 'Elif Kara');
  assert.equal(s.nickSet, true);
  assert.ok(s.boards.all.around.some((r) => r.me && r.nick === 'Elif Kara'));
});
