using System.Linq;
using static Kilim.Core.Tests.TestLevels;

namespace Kilim.Core.Tests
{
    /// <summary>Motif güçleri ve güve tehdidi.</summary>
    public static class MotifMothTests
    {
        private static GameSession Session(LevelData l, GameConfig cfg, out Meta meta)
        {
            var p = new PlayerProfile();
            meta = new Meta(p, cfg, new ManualClock(new System.DateTime(2026, 12, 1, 9, 0, 0, System.DateTimeKind.Utc)));
            p.CurrentLevel = l.Id;
            return meta.StartLevel(l).Session;
        }

        [Test("MOTIF-01")]
        public static void ColorMappingAndFallback()
        {
            Assert.Equal(MotifPower.Kocboynuzu, MotifRules.FromColor("K"));
            Assert.Equal(MotifPower.Nazarlik, MotifRules.FromColor("L"));
            Assert.Equal(MotifPower.Bereket, MotifRules.FromColor("S"));
            Assert.Equal(MotifPower.SuYolu, MotifRules.FromColor("Z"));
            Assert.Equal(MotifPower.SuYolu, MotifRules.Effective(MotifPower.Kocboynuzu, 0, 0, 0), "düğüm/güve yoksa su yolu");
            Assert.Equal(MotifPower.Kocboynuzu, MotifRules.Effective(MotifPower.Kocboynuzu, 1, 0, 0));
            Assert.Equal(MotifPower.SuYolu, MotifRules.Effective(MotifPower.Nazarlik, 3, 0, 0), "güve/sökük yoksa su yolu");
        }

        /// <summary>Kayıtlı çözüm her yerleşimde tam eşleşir: zincir 3'te taş gelir, en çok 2 taş tutulur, geri al tekrar vermez.</summary>
        [Test("MOTIF-02")]
        public static void ChainEarnsPowersOnceAndCaps()
        {
            var l = All.First(x => x.Id >= 25 && x.Id < 41 && x.Solution.Count >= 9 && x.Solution.All(st => st.Cells.Count >= 2));
            var cfg3 = new GameConfig();
            cfg3.Apply("{\"motif_chain\":3,\"motif_max\":0}");   // eski kural: mekaniği sınırsız haliyle sına
            var s = Session(l, cfg3, out _);
            Assert.True(s.PowersEnabled);
            for (int i = 0; i < 3; i++) PlaceCells(s, SlotOf(s, l.Solution[i].QueueIndex), l.Solution[i].Cells);
            Assert.Equal(1, s.Powers.Count, "3 tam eşleşme → 1 taş");
            Assert.True(s.LastEarned.HasValue);
            // Geri al + aynı parçayı yeniden koy: ikinci taş yok
            s.Undo();
            PlaceCells(s, SlotOf(s, l.Solution[2].QueueIndex), l.Solution[2].Cells);
            Assert.Equal(1, s.Powers.Count, "geri al istismarı yok");
            for (int i = 3; i < 9; i++) PlaceCells(s, SlotOf(s, l.Solution[i].QueueIndex), l.Solution[i].Cells);
            Assert.Equal(MotifRules.MaxHeld, s.Powers.Count, "en çok 2 taş");
        }

        /// <summary>0.6.0 (Burak 19.12: taşlar çok sık): varsayılan zincir 5, bölümde en çok 2 taş, Su Yolu 2 hamle.</summary>
        [Test("MOTIF-06")]
        public static void StonesAreRarerByDefault()
        {
            var c = new GameConfig();
            Assert.Equal(5, c.MotifChain);
            Assert.Equal(2, c.MotifMaxPerLevel);
            Assert.Equal(2, c.SuYoluMoves);
            var l = All.First(x => x.Id >= 25 && x.Id < 41 && x.Solution.Count >= 9 && x.Solution.All(st => st.Cells.Count >= 2));
            var s = Session(l, c, out _);
            for (int i = 0; i < 4; i++) PlaceCells(s, SlotOf(s, l.Solution[i].QueueIndex), l.Solution[i].Cells);
            Assert.Equal(0, s.Powers.Count, "4 eşleşmede taş yok");
            PlaceCells(s, SlotOf(s, l.Solution[4].QueueIndex), l.Solution[4].Cells);
            Assert.Equal(1, s.Powers.Count, "5. tam eşleşmede taş");
            // Bölüm sınırı: elde boş yer olsa bile ikiden fazla taş kazanılmaz
            var one = new GameConfig();
            one.Apply("{\"motif_chain\":2,\"motif_max\":1}");
            var s1 = Session(l, one, out _);
            for (int i = 0; i < 6; i++) PlaceCells(s1, SlotOf(s1, l.Solution[i].QueueIndex), l.Solution[i].Cells);
            Assert.Equal(1, s1.StonesEarned, "motif_max=1 → tek taş");
            // Su Yolu 2 hamle yol gösterir
            int idx = s.Powers.ToList().FindIndex(p => p == MotifPower.SuYolu);
            if (idx >= 0) { Assert.True(s.UsePower(idx)); Assert.Equal(2, s.LightMoves); }
        }

        [Test("MOTIF-03")]
        public static void PowersOffBelowThresholdAndDaily()
        {
            var low = All.First(x => x.Id == 10);
            Assert.False(Session(low, GameConfig.Default, out _).PowersEnabled);
            var hi = All.First(x => x.Id == 30);
            var p = new PlayerProfile();
            var meta = new Meta(p, GameConfig.Default, new ManualClock(new System.DateTime(2026, 12, 1, 9, 0, 0, System.DateTimeKind.Utc)));
            Assert.False(meta.StartLevel(hi, isDaily: true).Session.PowersEnabled, "günlükte kapalı");
            var cfg = GameConfig.Default; cfg.Apply("{\"motif_on\":0}");
            Assert.False(Session(hi, cfg, out _).PowersEnabled, "uzak ayarla kapanır");
        }

        [Test("MOTIF-04")]
        public static void KocboynuzuUntiesAndCatches()
        {
            var l = All.First(x => x.Id >= 121 && Moths.Count(x, GameConfig.Default) > 0 && Mechanics.KnotCount(x) > 0);
            var s = Session(l, GameConfig.Default, out _);
            Assert.True(s.Board.Knots.Count > 0 && s.Moths.Count > 0);
            Give(s, MotifPower.Kocboynuzu);
            Assert.True(s.UsePower(s.Powers.Count - 1));
            Assert.Equal(0, s.Board.Knots.Count);
            Assert.Equal(0, s.Moths.Count);
            Assert.True(s.MothsCaught > 0);
            Assert.Equal(0, s.Powers.Count, "taş harcandı");
        }

        [Test("MOTIF-05")]
        public static void BereketAddsCoins()
        {
            var l = All.First(x => x.Id == 30);
            var cfgA = GameConfig.Default;
            var a = new Meta(new PlayerProfile { CurrentLevel = 30 }, cfgA, new ManualClock(new System.DateTime(2026, 12, 1, 9, 0, 0, System.DateTimeKind.Utc)));
            var b = new Meta(new PlayerProfile { CurrentLevel = 30 }, GameConfig.Default, new ManualClock(new System.DateTime(2026, 12, 1, 9, 0, 0, System.DateTimeKind.Utc)));
            var ra = a.StartLevel(l); var rb = b.StartLevel(l);
            Give(rb.Session, MotifPower.Bereket);
            Assert.True(rb.Session.UsePower(0));
            Assert.False(rb.Session.UsePower(0), "taş kalmadı");
            foreach (var run in new[] { ra, rb })
                foreach (var st in run.Level.Solution) PlaceCells(run.Session, SlotOf(run.Session, st.QueueIndex), st.Cells);
            var wa = a.CompleteWin(ra); var wb = b.CompleteWin(rb);
            Assert.True(wb.BereketCoins > 0);
            Assert.Equal(wa.Coins + wb.BereketCoins, wb.Coins);
        }

        [Test("MOTH-01")]
        public static void MothThresholdsAndStartCells()
        {
            var cfg = GameConfig.Default;
            Assert.True(All.Where(x => x.Id < 51).All(x => Moths.Count(x, cfg) == 0), "51 öncesi güve yok");
            int with = 0;
            foreach (var l in All.Where(x => x.Id >= 51))
            {
                int n = Moths.Count(l, cfg);
                Assert.True(n >= 1 && n <= 2, $"bölüm {l.Id}");
                var knots = Mechanics.SelectKnots(l, Mechanics.KnotCount(l));
                var start = Moths.SelectStart(l, n, knots);
                if (start.Count > 0) with++;
                Assert.True(start.All(c => l.IsPlayable(c.Row, c.Col) && !knots.Contains(c)), $"bölüm {l.Id} güve hücresi");
                Assert.True(start.SequenceEqual(Moths.SelectStart(l, n, knots)), "deterministik");
            }
            Assert.True(with >= 100, $"51+ bölümlerin çoğunda güve olmalı ({with})");
        }

        /// <summary>Güve hiçbir hücreyi kapatmaz: tüm 51+ bölümler kayıtlı çözümle güve ve düğümle birlikte kazanılır.</summary>
        [Test("MOTH-02")]
        public static void MothLevelsStaySolvable()
        {
            foreach (var l in All.Where(x => x.Id >= 51))
            {
                var s = Session(l, GameConfig.Default, out _);
                foreach (var st in l.Solution)
                {
                    var r = PlaceCells(s, SlotOf(s, st.QueueIndex), st.Cells);
                    Assert.True(r.Success, $"bölüm {l.Id} q{st.QueueIndex}");
                }
                Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}");
                Assert.Equal(0, s.Moths.Count, $"bölüm {l.Id}: dolu tahtada güve kalmaz");
                Assert.True(s.Board.MatchCount + s.Board.Eaten.Count == s.Board.PlayableCells, $"bölüm {l.Id} sayım");
            }
        }

        [Test("MOTH-03")]
        public static void MothEatsMovesAndNazarRepairs()
        {
            // Güvenin yemek için vakit bulduğu bir bölüm bul.
            foreach (var l in All.Where(x => x.Id >= 51))
            {
                var s = Session(l, GameConfig.Default, out _);
                int i = 0;
                while (s.CellsEaten == 0 && i < l.Solution.Count - 1)
                {
                    var st = l.Solution[i++];
                    PlaceCells(s, SlotOf(s, st.QueueIndex), st.Cells);
                    foreach (var m in s.Moths) Assert.True(s.Board.IsFree(m.At.Row, m.At.Col), "güve hep boş hücrede");
                }
                if (s.CellsEaten == 0) continue;
                Assert.True(s.Board.Eaten.Count > 0);
                var e = s.Board.Eaten.First();
                Assert.False(s.Board.IsMatchAt(e.Row, e.Col), "sökük eşleşme saymaz");
                int before = s.Board.MatchCount;
                Give(s, MotifPower.Nazarlik);
                Assert.True(s.UsePower(s.Powers.Count - 1));
                Assert.Equal(0, s.Board.Eaten.Count);
                Assert.True(s.Board.MatchCount > before, "onarım eşleşmeyi geri verir");
                Assert.True(s.Moths.All(m => m.Sleep == MotifRules.NazarSleepTurns));
                return;
            }
            throw new AssertFailed("hiçbir bölümde güve yemedi");
        }

        [Test("MOTH-04")]
        public static void UndoClearsEatenWithoutDoubleCount()
        {
            foreach (var l in All.Where(x => x.Id >= 51))
            {
                var s = Session(l, GameConfig.Default, out _);
                int i = 0;
                while (s.CellsEaten == 0 && i < l.Solution.Count - 1)
                { var st = l.Solution[i++]; PlaceCells(s, SlotOf(s, st.QueueIndex), st.Cells); }
                if (s.CellsEaten == 0) continue;
                while (s.Undo()) { }
                Assert.Equal(0, s.Board.FilledCount);
                Assert.Equal(0, s.Board.MatchCount, "geri alınca eşleşme sayımı sıfıra döner");
                Assert.Equal(0, s.Board.Eaten.Count);
                return;
            }
        }

        private static void Give(GameSession s, MotifPower p)
        {
            var f = typeof(GameSession).GetField("_powers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            ((System.Collections.Generic.List<MotifPower>)f.GetValue(s)).Add(p);
        }
    }
}
