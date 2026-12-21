-- Belge deposu: Firestore benzeri yol → JSON. Mantık katmanı (src/logic.ts) bu soyutlamayla çalışır.
CREATE TABLE IF NOT EXISTS docs (
  path TEXT PRIMARY KEY,
  parent TEXT NOT NULL,
  data TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS docs_parent ON docs(parent);

-- Usta Puanı sıralaması (src/score.ts). Sıra = kendinden yüksek puanlı oyuncu sayısı + 1 (indeksli COUNT).
CREATE TABLE IF NOT EXISTS scores (
  uid TEXT PRIMARY KEY,
  nick TEXT NOT NULL,
  total INTEGER NOT NULL DEFAULT 0,
  minor INTEGER NOT NULL DEFAULT 0,
  updated INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS scores_total ON scores(total);
-- Bölüm başına en iyi puan (tekrar oynayarak şişirme yok)
CREATE TABLE IF NOT EXISTS score_levels (
  uid TEXT NOT NULL,
  k TEXT NOT NULL,
  best INTEGER NOT NULL,
  PRIMARY KEY (uid, k)
);
-- Haftalık puan (Pazartesi başlangıçlı) + ödül alındı mı
CREATE TABLE IF NOT EXISTS score_weeks (
  uid TEXT NOT NULL,
  week TEXT NOT NULL,
  pts INTEGER NOT NULL DEFAULT 0,
  claimed INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (uid, week)
);
CREATE INDEX IF NOT EXISTS score_weeks_rank ON score_weeks(week, pts);
-- Günlük puan (yerel gün; 0.6.0 günlük sıralama)
CREATE TABLE IF NOT EXISTS score_days (
  uid TEXT NOT NULL,
  day TEXT NOT NULL,
  pts INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (uid, day)
);
CREATE INDEX IF NOT EXISTS score_days_rank ON score_days(day, pts);

-- Anonim ölçüm (12.12): kimlik yok, yalnız günlük sayaçlar. k: ls/lw/lf/lq/tut/iap/adr/adi ya da "open:<kurulum günü>"
-- (l = kurulumdan bu yana gün → tutunma). l: bölüm numarası ya da gün farkı.
CREATE TABLE IF NOT EXISTS metrics (
  day TEXT NOT NULL,
  k TEXT NOT NULL,
  l INTEGER NOT NULL DEFAULT 0,
  n INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (day, k, l)
);
-- Takma ad benzersizliği (0.6.1): anahtar = küçük harf, boşluk/noktalama yok
CREATE TABLE IF NOT EXISTS nicks (
  key TEXT PRIMARY KEY,
  uid TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS nicks_uid ON nicks(uid);
