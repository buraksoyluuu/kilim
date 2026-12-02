import { test } from 'node:test';
import assert from 'node:assert/strict';
import * as S from '../score';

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

test('sıra, çevre, sonraki hedef; 18 yaş altı adı gizli', async () => {
  const b = new S.MemoryBoard();
  for (let i = 0; i < 12; i++) await S.submit(b, `u${i}`, { level: i === 11 ? 30 : i + 1, stars: 3, hints: 0, attempt: 1, minor: i === 11, tz: TZ }, T0);
  const me = await S.summary(b, 'u0', T0, TZ);
  assert.equal(me.players, 12);
  assert.ok(me.rank >= 1 && me.rank <= 12);
  assert.ok(me.around.some((r) => r.me));
  const top = await S.summary(b, 'u11', T0, TZ);
  assert.equal(top.rank, 1);
  const second = [...b.players.values()].sort((x, y) => y.total - x.total)[1].uid;
  const other = await S.summary(b, second, T0, TZ);
  assert.ok(other.around.some((r) => r.nick === 'Gizli oyuncu'));
  assert.ok(other.nextGap > 0);
});

test('takma ad kararlı ve serbest metin yok', () => {
  assert.equal(S.nickFor('abc'), S.nickFor('abc'));
  assert.match(S.nickFor('abc'), /^.+ #\d{4}$/);
});

test('haftalık ödül: dilim, bir kez, az katılımda yok', async () => {
  const b = new S.MemoryBoard();
  const lastWeek = T0 - 7 * 86_400_000;
  for (let i = 0; i < 30; i++) await S.submit(b, `u${i}`, { level: 1 + (i % 40), stars: 1 + (i % 3), hints: 0, attempt: 1, tz: TZ }, lastWeek);
  const best = [...b.players.values()].sort((x, y) => y.total - x.total)[0].uid;
  const c = await S.claim(b, best, T0, TZ);
  assert.equal(c.status, 'ok');
  assert.equal((await S.claim(b, best, T0, TZ)).status, 'already');
  const few = new S.MemoryBoard();
  await S.submit(few, 'x', { level: 1, stars: 3, tz: TZ }, lastWeek);
  assert.equal((await S.claim(few, 'x', T0, TZ)).status, 'too_few');
});

test('hafta Pazartesi başlar (yerel)', () => {
  assert.equal(S.weekId(T0, TZ), '2026-11-30');
});
