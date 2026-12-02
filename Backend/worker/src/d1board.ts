// D1 üzerinde sıralama tabloları (schema.sql: scores, score_levels, score_weeks).
import { Board, Row } from './score';

export class D1Board implements Board {
  constructor(private db: D1Database) {}
  async player(uid: string) {
    return (await this.db.prepare('SELECT uid, nick, total, minor, updated FROM scores WHERE uid = ?').bind(uid).first<Row & { updated: number }>()) ?? null;
  }
  async levelBest(uid: string, key: string) {
    const r = await this.db.prepare('SELECT best FROM score_levels WHERE uid = ? AND k = ?').bind(uid, key).first<{ best: number }>();
    return r?.best ?? 0;
  }
  async apply(uid: string, nick: string, minor: number, key: string, best: number, diff: number, week: string, nowMs: number) {
    await this.db.batch([
      this.db.prepare(`INSERT INTO scores(uid, nick, total, minor, updated) VALUES (?, ?, ?, ?, ?)
        ON CONFLICT(uid) DO UPDATE SET total = total + excluded.total, minor = excluded.minor, updated = excluded.updated`).bind(uid, nick, diff, minor, nowMs),
      this.db.prepare(`INSERT INTO score_levels(uid, k, best) VALUES (?, ?, ?)
        ON CONFLICT(uid, k) DO UPDATE SET best = MAX(best, excluded.best)`).bind(uid, key, best),
      this.db.prepare(`INSERT INTO score_weeks(uid, week, pts, claimed) VALUES (?, ?, ?, 0)
        ON CONFLICT(uid, week) DO UPDATE SET pts = pts + excluded.pts`).bind(uid, week, diff),
    ]);
  }
  async setMinor(uid: string, minor: number) { await this.db.prepare('UPDATE scores SET minor = ? WHERE uid = ?').bind(minor, uid).run(); }
  async rankAll(total: number) {
    const r = await this.db.prepare('SELECT (SELECT COUNT(*) FROM scores WHERE total > ?) AS above, (SELECT COUNT(*) FROM scores) AS n').bind(total).first<{ above: number; n: number }>();
    return { rank: (r?.above ?? 0) + 1, players: r?.n ?? 0 };
  }
  async around(uid: string, total: number, n: number) {
    const up = await this.db.prepare('SELECT uid, nick, total, minor FROM scores WHERE total > ? OR (total = ? AND uid < ?) ORDER BY total ASC, uid DESC LIMIT ?').bind(total, total, uid, n).all<Row>();
    const me = await this.db.prepare('SELECT uid, nick, total, minor FROM scores WHERE uid = ?').bind(uid).all<Row>();
    const down = await this.db.prepare('SELECT uid, nick, total, minor FROM scores WHERE total < ? OR (total = ? AND uid > ?) ORDER BY total DESC, uid ASC LIMIT ?').bind(total, total, uid, n).all<Row>();
    return [...(up.results ?? []).reverse(), ...(me.results ?? []), ...(down.results ?? [])];
  }
  async week(uid: string, week: string) {
    const r = await this.db.prepare('SELECT pts FROM score_weeks WHERE uid = ? AND week = ?').bind(uid, week).first<{ pts: number }>();
    return r?.pts ?? 0;
  }
  async rankWeek(week: string, pts: number) {
    const r = await this.db.prepare('SELECT (SELECT COUNT(*) FROM score_weeks WHERE week = ? AND pts > ?) AS above, (SELECT COUNT(*) FROM score_weeks WHERE week = ? AND pts > 0) AS n')
      .bind(week, pts, week).first<{ above: number; n: number }>();
    return { rank: (r?.above ?? 0) + 1, players: r?.n ?? 0 };
  }
  async claimWeek(uid: string, week: string) {
    const r = await this.db.prepare('UPDATE score_weeks SET claimed = 1 WHERE uid = ? AND week = ? AND claimed = 0').bind(uid, week).run();
    return (r.meta?.changes ?? 0) > 0;
  }
  async remove(uid: string) {
    await this.db.batch([
      this.db.prepare('DELETE FROM scores WHERE uid = ?').bind(uid),
      this.db.prepare('DELETE FROM score_levels WHERE uid = ?').bind(uid),
      this.db.prepare('DELETE FROM score_weeks WHERE uid = ?').bind(uid),
    ]);
  }
}
