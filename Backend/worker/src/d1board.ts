// D1 üzerinde sıralama tabloları (schema.sql: scores, score_levels, score_weeks, score_days).
import { Board, Period, Row } from './score';

const TBL: Record<Period, { t: string; k: string }> = { w: { t: 'score_weeks', k: 'week' }, d: { t: 'score_days', k: 'day' } };

export class D1Board implements Board {
  constructor(private db: D1Database) {}
  async player(uid: string) {
    return (await this.db.prepare('SELECT uid, nick, total, minor, updated FROM scores WHERE uid = ?').bind(uid).first<Row & { updated: number }>()) ?? null;
  }
  async levelBest(uid: string, key: string) {
    const r = await this.db.prepare('SELECT best FROM score_levels WHERE uid = ? AND k = ?').bind(uid, key).first<{ best: number }>();
    return r?.best ?? 0;
  }
  async apply(uid: string, nick: string, minor: number, key: string, best: number, diff: number, week: string, day: string, nowMs: number) {
    await this.db.batch([
      this.db.prepare(`INSERT INTO scores(uid, nick, total, minor, updated) VALUES (?, ?, ?, ?, ?)
        ON CONFLICT(uid) DO UPDATE SET total = total + excluded.total, minor = excluded.minor, updated = excluded.updated`).bind(uid, nick, diff, minor, nowMs),
      this.db.prepare(`INSERT INTO score_levels(uid, k, best) VALUES (?, ?, ?)
        ON CONFLICT(uid, k) DO UPDATE SET best = MAX(best, excluded.best)`).bind(uid, key, best),
      this.db.prepare(`INSERT INTO score_weeks(uid, week, pts, claimed) VALUES (?, ?, ?, 0)
        ON CONFLICT(uid, week) DO UPDATE SET pts = pts + excluded.pts`).bind(uid, week, diff),
      this.db.prepare(`INSERT INTO score_days(uid, day, pts) VALUES (?, ?, ?)
        ON CONFLICT(uid, day) DO UPDATE SET pts = pts + excluded.pts`).bind(uid, day, diff),
    ]);
  }
  async setMinor(uid: string, minor: number) { await this.db.prepare('UPDATE scores SET minor = ? WHERE uid = ?').bind(minor, uid).run(); }
  async setNick(uid: string, nick: string, minor: number, nowMs: number) {
    await this.db.prepare(`INSERT INTO scores(uid, nick, total, minor, updated) VALUES (?, ?, 0, ?, 0)
      ON CONFLICT(uid) DO UPDATE SET nick = excluded.nick, minor = excluded.minor`).bind(uid, nick, minor).run();
    void nowMs;
  }
  async rankAll(total: number) {
    const r = await this.db.prepare('SELECT (SELECT COUNT(*) FROM scores WHERE total > ?) AS above, (SELECT COUNT(*) FROM scores WHERE total > 0) AS n').bind(total).first<{ above: number; n: number }>();
    return { rank: (r?.above ?? 0) + 1, players: r?.n ?? 0 };
  }
  async activeSince(ms: number) {
    const r = await this.db.prepare('SELECT COUNT(*) AS n FROM scores WHERE total > 0 AND updated >= ?').bind(ms).first<{ n: number }>();
    return r?.n ?? 0;
  }
  async around(uid: string, total: number, n: number) {
    const up = await this.db.prepare('SELECT uid, nick, total, minor FROM scores WHERE total > ? OR (total = ? AND uid < ?) ORDER BY total ASC, uid DESC LIMIT ?').bind(total, total, uid, n).all<Row>();
    const me = await this.db.prepare('SELECT uid, nick, total, minor FROM scores WHERE uid = ?').bind(uid).all<Row>();
    const down = await this.db.prepare('SELECT uid, nick, total, minor FROM scores WHERE total > 0 AND (total < ? OR (total = ? AND uid > ?)) ORDER BY total DESC, uid ASC LIMIT ?').bind(total, total, uid, n).all<Row>();
    return [...(up.results ?? []).reverse(), ...(me.results ?? []), ...(down.results ?? [])];
  }
  async top(n: number) {
    return (await this.db.prepare('SELECT uid, nick, total, minor FROM scores WHERE total > 0 ORDER BY total DESC, uid ASC LIMIT ?').bind(n).all<Row>()).results ?? [];
  }
  async period(uid: string, t: Period, key: string) {
    const { t: tb, k } = TBL[t];
    const r = await this.db.prepare(`SELECT pts FROM ${tb} WHERE uid = ? AND ${k} = ?`).bind(uid, key).first<{ pts: number }>();
    return r?.pts ?? 0;
  }
  async rankPeriod(t: Period, key: string, pts: number) {
    const { t: tb, k } = TBL[t];
    const r = await this.db.prepare(`SELECT (SELECT COUNT(*) FROM ${tb} WHERE ${k} = ? AND pts > ?) AS above, (SELECT COUNT(*) FROM ${tb} WHERE ${k} = ? AND pts > 0) AS n`)
      .bind(key, pts, key).first<{ above: number; n: number }>();
    return { rank: (r?.above ?? 0) + 1, players: r?.n ?? 0 };
  }
  async aroundPeriod(uid: string, t: Period, key: string, pts: number, n: number) {
    const { t: tb, k } = TBL[t];
    const sel = `SELECT p.uid AS uid, COALESCE(s.nick, '') AS nick, p.pts AS total, COALESCE(s.minor, 0) AS minor FROM ${tb} p LEFT JOIN scores s ON s.uid = p.uid WHERE p.${k} = ?`;
    const up = await this.db.prepare(`${sel} AND (p.pts > ? OR (p.pts = ? AND p.uid < ?)) ORDER BY p.pts ASC, p.uid DESC LIMIT ?`).bind(key, pts, pts, uid, n).all<Row>();
    const me = await this.db.prepare(`${sel} AND p.uid = ?`).bind(key, uid).all<Row>();
    const down = await this.db.prepare(`${sel} AND p.pts > 0 AND (p.pts < ? OR (p.pts = ? AND p.uid > ?)) ORDER BY p.pts DESC, p.uid ASC LIMIT ?`).bind(key, pts, pts, uid, n).all<Row>();
    return [...(up.results ?? []).reverse(), ...(me.results ?? []), ...(down.results ?? [])];
  }
  async topPeriod(t: Period, key: string, n: number) {
    const { t: tb, k } = TBL[t];
    return (await this.db.prepare(`SELECT p.uid AS uid, COALESCE(s.nick, '') AS nick, p.pts AS total, COALESCE(s.minor, 0) AS minor FROM ${tb} p LEFT JOIN scores s ON s.uid = p.uid
      WHERE p.${k} = ? AND p.pts > 0 ORDER BY p.pts DESC, p.uid ASC LIMIT ?`).bind(key, n).all<Row>()).results ?? [];
  }
  async claimWeek(uid: string, week: string) {
    const r = await this.db.prepare('UPDATE score_weeks SET claimed = 1 WHERE uid = ? AND week = ? AND claimed = 0').bind(uid, week).run();
    return (r.meta?.changes ?? 0) > 0;
  }
  async claimNick(uid: string, key: string) {
    const own = await this.db.prepare('SELECT uid FROM nicks WHERE key = ?').bind(key).first<{ uid: string }>();
    if (own && own.uid !== uid) return false;
    // nicks tablosundan önce seçilmiş adlar (0.6.0): aynı ad başka oyuncuda varsa alınmış say
    const old = await this.db.prepare(`SELECT uid FROM scores WHERE uid <> ? AND
      replace(replace(replace(replace(lower(nick), ' ', ''), '_', ''), '.', ''), '-', '') = ? LIMIT 1`).bind(uid, key).first<{ uid: string }>();
    if (old) return false;
    await this.db.batch([
      this.db.prepare('DELETE FROM nicks WHERE uid = ? AND key <> ?').bind(uid, key),
      this.db.prepare('INSERT INTO nicks(key, uid) VALUES (?, ?) ON CONFLICT(key) DO NOTHING').bind(key, uid),
    ]);
    const now = await this.db.prepare('SELECT uid FROM nicks WHERE key = ?').bind(key).first<{ uid: string }>();
    return !!now && now.uid === uid;
  }

  async remove(uid: string) {
    await this.db.batch([
      this.db.prepare('DELETE FROM nicks WHERE uid = ?').bind(uid),
      this.db.prepare('DELETE FROM scores WHERE uid = ?').bind(uid),
      this.db.prepare('DELETE FROM score_levels WHERE uid = ?').bind(uid),
      this.db.prepare('DELETE FROM score_weeks WHERE uid = ?').bind(uid),
      this.db.prepare('DELETE FROM score_days WHERE uid = ?').bind(uid),
    ]);
  }
}
