using System;
using System.Linq;
using static Kilim.Core.Tests.TestLevels;

namespace Kilim.Core.Tests
{
    public static class ShapeTests
    {
        [Test("ROT-01")]
        public static void RotateIsClockwise()
        {
            // └ (dikey + sağa ayak) saat yönünde 90° → ┌ (üstte yatay + solda bacak)
            var l = S(0, 0, 1, 0, 1, 1);
            Assert.Equal(S(0, 0, 0, 1, 1, 0), l.RotateCW());
        }

        [Test("ROT-02")]
        public static void FourRotationsReturnOriginal()
        {
            var t = S(0, 0, 0, 1, 0, 2, 1, 1);
            Assert.Equal(t, t.RotateCW().RotateCW().RotateCW().RotateCW());
        }

        [Test]
        public static void DistinctRotationCounts()
        {
            Assert.Equal(1, S(0, 0, 0, 1, 1, 0, 1, 1).DistinctRotations().Count, "kare");
            Assert.Equal(2, S(0, 0, 0, 1, 0, 2).DistinctRotations().Count, "I3");
            Assert.Equal(4, S(0, 0, 1, 0, 1, 1).DistinctRotations().Count, "L3");
        }

        [Test]
        public static void ShapeNormalizes()
        {
            Assert.Equal(S(0, 0, 0, 1), Shape.From(new[] { new Cell(5, 4), new Cell(5, 3) }));
            Assert.Throws<System.ArgumentException>(() => Shape.From(new[] { new Cell(0, 0), new Cell(0, 0) }));
        }
    }

    public static class LevelTests
    {
        [Test("LVL-01")]
        public static void Region1Has20ValidLevels()
        {
            Assert.Equal(20, Region1.Count);
            foreach (var l in Region1)
            {
                var errs = l.Validate();
                Assert.True(errs.Count == 0, $"bölüm {l.Id}: {string.Join("; ", errs)}");
            }
        }

        [Test("LVL-01")]
        public static void AllLevelsValidAndSequential()
        {
            for (int i = 0; i < All.Count; i++)
            {
                Assert.Equal(i + 1, All[i].Id, "bölüm sırası");
                var errs = All[i].Validate();
                Assert.True(errs.Count == 0, $"bölüm {All[i].Id}: {string.Join("; ", errs)}");
            }
            Assert.True(All.Count >= 160, $"en az 160 bölüm (şu an {All.Count})");
        }

        [Test("LVL-02, STAR-03")]
        public static void AllSolutionsReplayTo3Stars()
        {
            foreach (var l in All)
            {
                Assert.True(l.Solution.Count == l.Queue.Count, $"bölüm {l.Id} çözüm yolu eksik");
                var s = new GameSession(l);
                foreach (var step in l.Solution)
                {
                    Assert.Equal(SessionState.Playing, s.State, $"bölüm {l.Id}");
                    var r = PlaceCells(s, SlotOf(s, step.QueueIndex), step.Cells);
                    Assert.True(r.Success, $"bölüm {l.Id} adım q{step.QueueIndex} yerleşmedi");
                }
                Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}");
                Assert.Equal(3, s.Stars, $"bölüm {l.Id}");
                Assert.Equal(1.0, s.PatternPercent, $"bölüm {l.Id}");
            }
        }

        [Test("SCORE-01")]
        public static void ScoreRulesMatchServer()
        {
            // Backend/worker/src/test/score.test.ts ile aynı değerler: kural iki tarafta aynı kalmalı
            Assert.Equal(140, ScoreRules.LevelPoints(1, 3, 0, 1));
            Assert.Equal(60, ScoreRules.LevelPoints(1, 1, 2, 3));
            Assert.Equal(1400, ScoreRules.LevelPoints(100, 3, 0, 1));
            Assert.Equal(0, ScoreRules.LevelPoints(1, 0, 0, 1));
        }

        [Test("HINT-10")]
        public static void SolverHintsAlwaysFinishFromCurrentState()
        {
            // Yalnızca çözücünün ipuçlarıyla oynayan oyuncu her bölümü bitirir; hiçbir ipucu geri alma gerektirmez.
            int checkedLv = 0; long worst = 0;
            foreach (var l in All)
            {
                if (l.Id % 7 != 3 && l.Tier != LevelTier.Ultra && l.Tier != LevelTier.Extreme) continue;
                var s = new GameSession(l);
                s.Board.SetKnots(Mechanics.SelectKnots(l, Mechanics.KnotCount(l)));
                int guard = 0;
                while (s.State == SessionState.Playing && guard++ < 200)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var mv = HintPolicy.NextMove(l, s);   // oyunda kullanılan yol: çözücü, yetmezse kayıtlı çözüm
                    worst = System.Math.Max(worst, sw.ElapsedMilliseconds);
                    Assert.True(mv != null, $"bölüm {l.Id}: {s.PlacementCount}. hamlede çözücü yol bulamadı");
                    var p = s.Tray[mv.Slot];
                    Cell? anchor = null;
                    for (int k = 0; k < 4 && anchor == null; k++)
                    {
                        var cells = new System.Collections.Generic.HashSet<Cell>(mv.Cells);
                        int r0 = int.MaxValue, c0 = int.MaxValue;
                        foreach (var c in mv.Cells) { r0 = System.Math.Min(r0, c.Row); c0 = System.Math.Min(c0, c.Col); }
                        bool same = p.Shape.Count == cells.Count;
                        foreach (var d in p.Shape.Cells) same &= cells.Contains(new Cell(r0 + d.Row, c0 + d.Col));
                        if (same) anchor = new Cell(r0, c0); else s.Rotate(mv.Slot);
                    }
                    Assert.True(anchor != null, $"bölüm {l.Id}: ipucu şekli tezgâhtaki parçaya uymuyor");
                    Assert.True(s.Place(mv.Slot, anchor.Value).Success, $"bölüm {l.Id}: ipucu yerleşmedi");
                }
                Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id} ipuçlarıyla bitmeli");
                checkedLv++;
            }
            Assert.True(checkedLv > 20, "yeterli bölüm denendi");
            System.Console.WriteLine($"    ipucu çözücü en kötü süre: {worst} ms");
        }

        [Test("DEADEND-01")]
        public static void LearningLevelsNeverStayInDeadEnd()
        {
            // Öğrenme dönemi (1–30): rastgele oynayan oyuncu çıkmaza girerse o hamlede geri alınır ve oyun hep biter.
            var rng = new System.Random(5);
            long worst = 0; int deadEnds = 0, unknown = 0, levels = 0;
            foreach (var l in All)
            {
                if (l.Id >= HintPolicy.NoneFrom) continue;
                for (int run = 0; run < 3; run++)
                {
                    var s = new GameSession(l) { AutoUndoOnStuck = true };
                    s.Board.SetKnots(Mechanics.SelectKnots(l, Mechanics.KnotCount(l)));
                    int guard = 0;
                    while (s.State == SessionState.Playing && guard++ < 300)
                    {
                        var opts = new System.Collections.Generic.List<(int, Cell)>();
                        int rot = rng.Next(GameSession.TraySlots);
                        if (s.Tray[rot] != null && rng.Next(2) == 0) s.Rotate(rot);
                        for (int k = 0; k < 4 && opts.Count == 0; k++)
                        {
                            if (k > 0) for (int i = 0; i < GameSession.TraySlots; i++) if (s.Tray[i] != null) s.Rotate(i);
                        for (int i = 0; i < GameSession.TraySlots; i++)
                            for (int r = 0; r < l.Size; r++)
                                for (int c = 0; c < l.Size; c++)
                                    if (s.Tray[i] != null && s.CanPlace(i, new Cell(r, c))) opts.Add((i, new Cell(r, c)));
                        }
                        if (opts.Count == 0) break;
                        var (slot, at) = opts[rng.Next(opts.Count)];
                        s.Place(slot, at);
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        var ok = HintSolver.Solvable(l, s);
                        worst = System.Math.Max(worst, sw.ElapsedMilliseconds);
                        if (ok == null && HintSolver.Find(l, s, 5000000, 0) != null) unknown++;   // çözülebilirken kanıtlanamadı = yanlış geri alma
                        if (ok != true)
                        {
                            deadEnds++;
                            Assert.True(HintPolicy.RewindDeadEnd(l, s) >= 1, $"bölüm {l.Id}: çıkmaz geri alınmadı");
                            Assert.True(HintSolver.Solvable(l, s) == true, $"bölüm {l.Id}: geri alma sonrası hâlâ çıkmaz");
                            // Oyuncu gösterilen ("parlayan") yere koyar.
                            var mv = HintPolicy.NextMove(l, s);
                            Assert.True(mv != null, $"bölüm {l.Id}: geri alma sonrası yol gösterilemedi (solv={HintSolver.Solvable(l, s)}, find={HintSolver.Find(l, s, 2000000, 0) != null}, state={s.State}, path={s.IsOnSolutionPath()})");
                            PlaceCells(s, mv.Slot, mv.Cells);
                        }
                    }
                    Assert.True(s.State == SessionState.Won, $"bölüm {l.Id}: oyun bitmedi ({s.State}, {guard} adım)");
                }
                levels++;
            }
            Assert.True(levels >= 25, "yeterli bölüm");
            Assert.True(unknown == 0, $"çözülebilir dizilim {unknown} kez gereksiz geri alınırdı");
            System.Console.WriteLine($"    çıkmaz: {deadEnds} kez yakalandı, en kötü süre {worst} ms");
        }

        [Test("DEADEND-ZEN")]
        public static void ZenModesNeverLoopInDeadEnd()
        {
            // Günün Deseni / Sakin: kayıp yok, sökme sınırsız. Oyuncu rastgele oynar; kesin çıkmaz ya da tıkanma sökmesi
            // sonrası kanıtlanamayan dizilim en az geri almayla çözülebilir hâle döner ve oyun hep biter (video: %81 döngüsü).
            var rng = new System.Random(11);
            int levels = 0, rewinds = 0;
            foreach (var l in All.Where((x, i) => i % 5 == 0).Take(30))
            {
                var s = new GameSession(l) { ZenMode = true };
                s.AutoUndone += _ => { if (s.State == SessionState.Playing && HintSolver.Solvable(l, s) != true) { rewinds++; HintPolicy.RewindUntilSolvable(l, s); } };
                int guard = 0, sameStuck = 0, lastAuto = 0;
                while (s.State == SessionState.Playing && guard++ < 600)
                {
                    var opts = new System.Collections.Generic.List<(int, Cell)>();
                    for (int k = 0; k < 4 && opts.Count == 0; k++)
                    {
                        if (k > 0) for (int i = 0; i < GameSession.TraySlots; i++) if (s.Tray[i] != null) s.Rotate(i);
                        for (int i = 0; i < GameSession.TraySlots; i++)
                            for (int r = 0; r < l.Size; r++)
                                for (int c = 0; c < l.Size; c++)
                                    if (s.Tray[i] != null && s.CanPlace(i, new Cell(r, c))) opts.Add((i, new Cell(r, c)));
                    }
                    if (opts.Count == 0) break;
                    // Oyuncu üçte bir rastgele, kalanında gösterilen yola uyar (gerçek oyuncu gibi yavaş yavaş öğrenir).
                    var mv = rng.Next(3) == 0 ? null : HintPolicy.NextMove(l, s);
                    if (mv != null) PlaceCells(s, mv.Slot, mv.Cells);
                    else { var (slot, at) = opts[rng.Next(opts.Count)]; s.Place(slot, at); }
                    if (s.State == SessionState.Playing && !s.Board.IsFull && HintSolver.Solvable(l, s) == false) { rewinds++; HintPolicy.RewindUntilSolvable(l, s); }
                    if (s.AutoUndoCount > lastAuto) { sameStuck++; lastAuto = s.AutoUndoCount; }
                }
                Assert.True(s.State == SessionState.Won, $"bölüm {l.Id}: zen oyunu bitmedi ({s.State}, {guard} adım, {sameStuck} tıkanma)");
                levels++;
            }
            Assert.True(levels >= 20, "yeterli bölüm");
            System.Console.WriteLine($"    zen: {levels} bölüm, {rewinds} geri sarma");
        }

        [Test("WIN-PATTERN")]
        public static void FullBoardBelowPatternThresholdIsNotAWin()
        {
            // Dengeli/Uzman: tahta dolsa da desen eşiğin altındaysa kazanılmaz; kayıtlı çözüm hep geçer.
            var l = All.First(x => x.Id == 40);
            var s = new GameSession(l) { MinMatchToWin = l.Star3Cells + 1 };
            var rng = new System.Random(3);
            int guard = 0;
            while (s.State == SessionState.Playing && guard++ < 200)
            {
                var mv = HintPolicy.NextMove(l, s);
                if (mv == null) break;
                PlaceCells(s, mv.Slot, mv.Cells);
            }
            Assert.True(s.Board.IsFull && s.State == SessionState.Failed && s.PatternShort, $"eşik üstü: kayıp beklenir ({s.State})");
            Assert.True(s.Undo() && s.State == SessionState.Playing, "geri alınca oyun sürer");
            var s2 = new GameSession(l) { MinMatchToWin = (int)System.Math.Ceiling(s.Board.PlayableCells * 0.5) };
            guard = 0;
            while (s2.State == SessionState.Playing && guard++ < 200)
            {
                var mv = HintPolicy.NextMove(l, s2);
                if (mv == null) break;
                PlaceCells(s2, mv.Slot, mv.Cells);
            }
            Assert.True(s2.State == SessionState.Won, $"çözüm %50 eşiği geçer ({s2.State})");
        }

        [Test("UNDO-MOTH")]
        public static void UndoRestoresCaughtMothAndKnots()
        {
            var l = All.First(x => x.Id == 40);
            var s = new GameSession(l);
            // Tezgâhtaki ilk parçanın sığdığı ilk yer + o yerin bir hücresine güve
            Cell at = default; int slot = -1;
            for (int i = 0; i < GameSession.TraySlots && slot < 0; i++)
                for (int r = 0; r < l.Size && slot < 0; r++)
                    for (int c = 0; c < l.Size && slot < 0; c++)
                        if (s.Tray[i] != null && s.CanPlace(i, new Cell(r, c))) { slot = i; at = new Cell(r, c); }
            var moth = at.Offset(s.Tray[slot].Shape.Cells.First());
            s.SetMoths(new[] { moth }, 3);
            int match0 = s.Board.MatchCount;
            Assert.True(s.Place(slot, at).Success, "yerleşti");
            Assert.Equal(1, s.MothsCaught, "güve yakalandı");
            Assert.Equal(0, s.Moths.Count);
            Assert.True(s.Undo(), "geri alındı");
            Assert.Equal(0, s.MothsCaught, "yakalama geri alındı");
            Assert.Equal(1, s.Moths.Count, "güve geri geldi");
            Assert.True(s.Moths[0].At.Equals(moth), "aynı yerde");
            Assert.Equal(match0, s.Board.MatchCount, "eşleşme sayısı tutarlı");
        }

        [Test("MECH-01")]
        public static void KnotLevelsStaySolvable()
        {
            int withKnots = 0;
            foreach (var l in All)
            {
                int n = Mechanics.KnotCount(l);
                var knots = Mechanics.SelectKnots(l, n);
                if (l.Id <= 40 && l.Tier != LevelTier.Extreme && l.Tier != LevelTier.Ultra) Assert.Equal(0, n, $"bölüm {l.Id} düğümsüz olmalı");
                if (knots.Count == 0) continue;
                withKnots++;
                var s = new GameSession(l);
                s.Board.SetKnots(knots);
                foreach (var step in l.Solution)
                {
                    var r = PlaceCells(s, SlotOf(s, step.QueueIndex), step.Cells);
                    Assert.True(r.Success, $"bölüm {l.Id} düğümle q{step.QueueIndex} yerleşmedi");
                }
                Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}");
                Assert.Equal(0, s.Board.Knots.Count, $"bölüm {l.Id} düğüm kaldı");
            }
            Assert.True(withKnots >= 100, $"40+ bölümlerin çoğunda düğüm olmalı ({withKnots})");
        }

        [Test("TIME-01")]
        public static void LevelTimes()
        {
            Assert.Equal(10, LevelTimer.Seconds(All[0], 0, false), "1. bölüm 10 sn");
            Assert.Equal(10, LevelTimer.Seconds(All[1], 0, false), "2. bölüm 10 sn");
            int t29 = LevelTimer.Seconds(All[28], 0, false);
            Assert.True(t29 >= 30 && t29 <= 60, $"29. bölüm ~40 sn ({t29})");
            Assert.True(LevelTimer.Seconds(All[0], 0, true) >= 15, "kolay mod daha uzun");
            foreach (var l in All)
            {
                int s = LevelTimer.Seconds(l, Mechanics.KnotCount(l), false);
                Assert.True(s >= 10 && s <= 180 && s % 5 == 0, $"bölüm {l.Id} süresi {s}");
            }
        }

        [Test("TIER-01")]
        public static void TierWavePattern()
        {
            foreach (var l in All)
            {
                Assert.Equal(LevelData.TierName(LevelData.TierForId(l.Id)), LevelData.TierName(l.Tier), $"bölüm {l.Id} tier");
                Assert.Equal(l.Tier == LevelTier.Boss || l.Tier == LevelTier.Ultra, l.Boss, $"bölüm {l.Id} boss bayrağı");
            }
            Assert.True(LevelData.TierForId(25) != LevelTier.Extreme, "25 aşırı zor değil");
            Assert.Equal(LevelTier.Extreme, LevelData.TierForId(45));
            Assert.Equal(LevelTier.Ultra, LevelData.TierForId(100));
            Assert.Equal(LevelTier.Boss, LevelData.TierForId(30));
            Assert.Equal(LevelTier.Normal, LevelData.TierForId(10), "1–15 zor yok");
            Assert.True(All.Take(15).All(l => !l.IsHardTier), "1–15'te zor yok");
            // varyant tier'ı korur
            Assert.Equal(All[19].Tier, All[19].Variant(3).Tier);
        }

        [Test("TIER-02")]
        public static void TierBonusAndChurnOffer()
        {
            var cfg = GameConfig.Default;
            Assert.Equal(50, cfg.TierBonusPct(LevelTier.Hard));
            Assert.Equal(0, cfg.TierBonusPct(LevelTier.Easy));
            cfg.Apply("{\"tier_coin_bonus_boss\": 80, \"tier_on\": 1, \"churn_fail_threshold\": 2}");
            Assert.Equal(80, cfg.TierBonusPct(LevelTier.Boss));
            var p = new PlayerProfile { Age = AgeBand.Adult, FirstSessionDone = true };
            var m = new Meta(p, cfg, new ManualClock(new DateTime(2026, 11, 12, 12, 0, 0), TimeSpan.FromHours(3)));
            var lv = All.First(l => l.Tier == LevelTier.Hard);
            m.GiveUp(m.StartLevel(lv));
            Assert.False(m.ShouldOfferChurnHelp(lv.Id), "1 kayıp");
            m.GiveUp(m.StartLevel(lv));
            Assert.True(m.ShouldOfferChurnHelp(lv.Id), "eşik");
            m.AcceptChurnHelp(lv.Id, "hint");
            Assert.Equal(1, p.FreeHints);
            Assert.False(m.ShouldOfferChurnHelp(lv.Id), "bir kez");
            cfg.Apply("{\"tier_on\": 0}");
            Assert.Equal(0, cfg.TierBonusPct(LevelTier.Boss), "kapatılabilir");
        }

        [Test("PACK-01")]
        public static void GeneratorDeterministicSolvableAndWave()
        {
            for (int id = 161; id <= 260; id++)
            {
                var a = LevelGenerator.Endless(id, 2000);
                Assert.True(a != null, $"bölüm {id} üretildi");
                Assert.True(LevelGenerator.Verify(a), $"bölüm {id} çözülür");
                Assert.Equal(LevelGenerator.TierFor(id), a.Tier, $"bölüm {id} dalga");
                var b = LevelGenerator.Endless(id, 2000);
                Assert.Equal(MiniJson.Serialize(LevelPacks.ToJson(a)), MiniJson.Serialize(LevelPacks.ToJson(b)), $"bölüm {id} deterministik");
            }
        }

        [Test("PACK-02")]
        public static void PackHashVerificationAndFallback()
        {
            var levels = Enumerable.Range(161, 5).Select(i => LevelGenerator.Endless(i)).ToList();
            var json = MiniJson.Serialize(levels.Select(l => (object)LevelPacks.ToJson(l)).ToList());
            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            var m = new LevelPacks.Manifest { Version = 1, FirstId = 161, Count = 5, Sha256 = LevelPacks.Sha256Hex(bytes) };
            var ok = LevelPacks.VerifyAndParse(m, bytes);
            Assert.True(ok != null && ok.Count == 5 && ok[0].Id == 161, "geçerli paket");
            var bad = (byte[])bytes.Clone(); bad[bad.Length / 2] ^= 1;
            Assert.True(LevelPacks.VerifyAndParse(m, bad) == null, "bozuk paket reddedilir");
            Assert.True(LevelPacks.VerifyAndParse(new LevelPacks.Manifest { Version = 1, FirstId = 161, Count = 4, Sha256 = m.Sha256 }, bytes) == null, "sayı uyuşmazlığı");
            Assert.True(LevelPacks.VerifyAndParse(m, new byte[0]) == null, "boş");
            var mj = LevelPacks.ParseManifest("{\"version\":3,\"firstId\":211,\"count\":50,\"sha256\":\"ab\",\"url\":\"/levels/pack/3\"}");
            Assert.Equal(3, mj.Version); Assert.Equal(211, mj.FirstId); Assert.Equal("/levels/pack/3", mj.Url);
        }

        [Test("MECH-02")]
        public static void RankTable()
        {
            Assert.Equal("Çaylak", Mechanics.RankOf(1).Name);
            Assert.Equal("Kalfa", Mechanics.RankOf(40).Name);
            Assert.Equal("Usta", Mechanics.RankOf(41).Name);
            Assert.True(Mechanics.IsRankStart(41));
            Assert.False(Mechanics.IsRankStart(42));
        }

        [Test]
        public static void DoubleMotifCellAcceptsBothColors()
        {
            var l = Make(new[] { "KKK", "KKK", "KKK" }, (S(0, 0), "K"));
            l.Motif[1, 1] = "K|L";
            Assert.True(l.Matches(1, 1, "K"));
            Assert.True(l.Matches(1, 1, "L"));
            Assert.False(l.Matches(1, 1, "S"));
            Assert.False(l.Matches(1, 1, ""));
        }
    }

    public static class TrayTests
    {
        [Test("TRAY-01")]
        public static void TrayShowsFirstFourAndRemaining()
        {
            var s = new GameSession(Legacy1); // 9 parça
            Assert.Equal("0,1,2,3", string.Join(",", s.Tray.Take(4).Select(p => p.QueueIndex)));
            Assert.Equal(5, s.RemainingInQueue);
            Assert.Equal(9, s.RemainingPieces);
        }

        [Test("TRAY-02")]
        public static void RefillGoesToEmptiedSlot()
        {
            var l = Legacy1;
            var s = new GameSession(l);
            var step = l.Solution[0]; // q3
            int slot = SlotOf(s, step.QueueIndex);
            Assert.True(PlaceCells(s, slot, step.Cells).Success);
            Assert.Equal(4, s.Tray[slot].QueueIndex, "boşalan yuvaya sıradaki (q4)");
            Assert.Equal(0, s.Tray[0].QueueIndex, "diğer yuvalar yerinde");
            Assert.Equal(8, s.RemainingPieces);
        }

        [Test("CORE-03")]
        public static void InvalidPlacementChangesNothing()
        {
            var s = new GameSession(ThreeByThree());
            Assert.False(s.Place(0, new Cell(2, 2)).Success, "taşan konum");
            Assert.False(s.Place(0, new Cell(-1, 0)).Success, "negatif");
            Assert.Equal(0, s.Board.FilledCount);
            Assert.True(s.Place(0, new Cell(0, 0)).Success);
            Assert.False(s.CanPlace(1, new Cell(0, 0)), "dolu hücre");
        }

        [Test("IAP-11, BST-10")]
        public static void DoublePlaceOnSameSlotIsSafe()
        {
            var s = new GameSession(ThreeByThree());
            Assert.True(s.Place(0, new Cell(0, 1)).Success);
            Assert.False(s.Place(0, new Cell(0, 1)).Success, "boş yuvadan ikinci yerleşim");
            Assert.Equal(4, s.Board.FilledCount);
        }
    }

    public static class MagnetTests
    {
        [Test("CORE-05")]
        public static void SnapsToNearestValidUpLeftOnTie()
        {
            var s = new GameSession(ThreeByThree());
            var square = s.Tray[0].Shape;
            Assert.Equal(new Cell(1, 1), s.Board.SnapAnchor(square, new Cell(1, 1)).Value, "geçerliyse kendisi");
            // (2,2) geçersiz; komşular: (1,1) çapraz → tek geçerli aday
            Assert.Equal(new Cell(1, 1), s.Board.SnapAnchor(square, new Cell(2, 2)).Value);
            // (2,1) geçersiz; (1,1) ve (1,0) dikey/çapraz: en yakın dikey (1,1)
            Assert.Equal(new Cell(1, 1), s.Board.SnapAnchor(square, new Cell(2, 1)).Value);
            // (1,2) geçersiz; aday (0,1),(1,1): (1,1) mesafe 1 → kazanır
            Assert.Equal(new Cell(1, 1), s.Board.SnapAnchor(square, new Cell(1, 2)).Value);
            // eşitlik: (2,0)... aday (1,0) mesafe 1 tek; daha uzak hedef → null
            Assert.True(s.Board.SnapAnchor(square, new Cell(5, 5)) == null);
        }

        [Test("CORE-05")]
        public static void TieBreaksUpThenLeft()
        {
            // I2 yatay, hedef (1,1) dolu: (0,1) ve (1,0)… eşit mesafe 1 → yukarı (0,1) kazanır
            var l = Make(new[] { "KKK", "KKK", "KKK" },
                (S(0, 0), "K"), (S(0, 0, 0, 1), "K"), (S(0, 0, 0, 1, 1, 0, 1, 1), "K"), (S(0, 0, 1, 0), "K"));
            var s = new GameSession(l);
            Assert.True(s.Place(0, new Cell(1, 1)).Success); // ortayı doldur
            var dom = s.Tray[1].Shape;
            Assert.Equal(new Cell(0, 1), s.Board.SnapAnchor(dom, new Cell(1, 1)).Value);
        }
    }

    public static class WinFailTests
    {
        [Test("WIN-01")]
        public static void FullBoardWins()
        {
            var s = new GameSession(ThreeByThree());
            Assert.True(s.Place(0, new Cell(0, 0)).Success);   // kare sol-üst
            Assert.True(PlaceCells(s, 1, new[] { new Cell(0, 2), new Cell(1, 2), new Cell(2, 2) }).Success);
            Assert.True(s.Place(2, new Cell(2, 0)).Success);   // domino alt
            Assert.Equal(SessionState.Won, s.State);
            Assert.Equal(3, s.Stars);
        }

        [Test("FAIL-01")]
        public static void TrayFullWhenNothingFits()
        {
            var s = new GameSession(ThreeByThree());
            SessionState? seen = null;
            s.StateChanged += st => seen = st;
            Assert.True(s.Place(0, new Cell(0, 1)).Success);    // kare sağ-üst
            Assert.True(s.Place(2, new Cell(2, 0)).Success);    // domino (2,0)-(2,1)
            // kalan boş: (0,0),(1,0),(2,2) → I3 hiçbir dönüşle sığmaz
            Assert.Equal(SessionState.Failed, s.State);
            Assert.Equal(SessionState.Failed, seen.Value, "olay tetiklendi");
            Assert.Equal(1, s.FailCount);
            Assert.False(s.Place(1, new Cell(0, 0)).Success, "kayıpta yerleşim yok");
            Assert.False(s.Rotate(1), "kayıpta döndürme yok");
        }

        [Test("FAIL-02")]
        public static void RotationIsConsideredBeforeFail()
        {
            // Yalnızca dikey I3 sığar; tezgâhtaki yatay I3 kayıp sayılmamalı.
            var l = Make(new[] { "K..", "K..", "K.." }, (S(0, 0, 0, 1, 0, 2), "K"));
            var s = new GameSession(l);
            Assert.Equal(SessionState.Playing, s.State);
            Assert.True(PlaceCells(s, 0, new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0) }).Success);
            Assert.Equal(SessionState.Won, s.State);
        }

        [Test("STAR-01")]
        public static void StarsByPattern()
        {
            // 5 hücre K, 4 hücre L. Hepsi K parçası → eşleşen 5/9 < stars.2 (6) → 1★
            var oneStar = Make(new[] { "KKK", "KKL", "LLL" },
                (S(0, 0, 0, 1, 0, 2), "K"), (S(0, 0, 0, 1, 0, 2), "K"), (S(0, 0, 0, 1, 0, 2), "K"));
            var s = new GameSession(oneStar);
            for (int r = 0; r < 3; r++) Assert.True(s.Place(r, new Cell(r, 0)).Success);
            Assert.Equal(SessionState.Won, s.State);
            Assert.Equal(1, s.Stars);

            // Satır 2 L → eşleşen 8/9 ≥ 6 ama <9 → 2★
            var twoStar = Make(new[] { "KKK", "KKL", "LLL" },
                (S(0, 0, 0, 1, 0, 2), "K"), (S(0, 0, 0, 1, 0, 2), "K"), (S(0, 0, 0, 1, 0, 2), "L"));
            s = new GameSession(twoStar);
            for (int r = 0; r < 3; r++) s.Place(r, new Cell(r, 0));
            Assert.Equal(2, s.Stars);
            Assert.Equal(0, new GameSession(twoStar).Stars, "bitmeden yıldız yok");
        }
    }

    public static class BoosterMechanicTests
    {
        [Test("BST-01")]
        public static void UndoRestoresBoardTrayAndQueue()
        {
            var l = Legacy1;
            var s = new GameSession(l);
            var step = l.Solution[0];
            int slot = SlotOf(s, step.QueueIndex);
            PlaceCells(s, slot, step.Cells);
            Assert.True(s.CanUndo);
            Assert.True(s.Undo());
            Assert.Equal(0, s.Board.FilledCount);
            Assert.Equal(step.QueueIndex, s.Tray[slot].QueueIndex, "parça eski yuvasında");
            Assert.Equal(5, s.RemainingInQueue, "kuyruk eski hali");
            Assert.Equal(0, s.PlacementCount);
        }

        [Test("BST-02")]
        public static void UndoNotAvailableAfterSwap()
        {
            var s = new GameSession(Legacy1);
            PlaceCells(s, SlotOf(s, Legacy1.Solution[0].QueueIndex), Legacy1.Solution[0].Cells);
            Assert.True(s.Swap(0));
            Assert.False(s.CanUndo);
            Assert.False(s.Undo());
        }

        [Test("BST-03")]
        public static void SwapSendsToQueueEnd()
        {
            var s = new GameSession(Legacy1); // tezgâh q0..q3, kuyruk q4..q8
            Assert.True(s.Swap(1));
            Assert.Equal(4, s.Tray[1].QueueIndex, "yuvaya sıradaki");
            Assert.Equal(5, s.RemainingInQueue, "sayı değişmez");
            // kuyruk q5..q8,q1 → q4,q5,q6,q7,q8 sırayla geçer, 5. değişimde q1 geri gelir
            for (int i = 0; i < 5; i++) s.Swap(1);
            Assert.Equal(1, s.Tray[1].QueueIndex);
        }

        [Test("BST-04")]
        public static void SwapDisabledWhenQueueEmpty()
        {
            var s = new GameSession(ThreeByThree()); // 3 parça, kuyruk boş
            Assert.False(s.CanSwap(0));
            Assert.False(s.Swap(0));
        }

        [Test("BST-05, FAIL-04")]
        public static void SingleStitchRescuesFromFail()
        {
            var s = new GameSession(ThreeByThree());
            s.Place(0, new Cell(0, 1));
            s.Place(2, new Cell(2, 0));
            Assert.Equal(SessionState.Failed, s.State);
            Assert.True(s.HasRescue, "Tek İlmek kurtarabilir");
            Assert.True(s.AddSingleStitch(), "kayıpta kurtarma");
            Assert.Equal(SessionState.Playing, s.State, "oyun sürer");
            int bonus = GameSession.TraySlots;
            Assert.True(s.Tray[bonus].IsSingleStitch);
            Assert.True(s.Place(bonus, new Cell(2, 2)).Success);
            Assert.True(s.UsedSingleStitch);
            // Boş: (0,0),(1,0) → I3 yine sığmaz → ikinci kayıp
            Assert.Equal(SessionState.Failed, s.State);
            Assert.Equal(2, s.FailCount);
        }

        [Test("FAIL-05")]
        public static void UndoRescuesFromFail()
        {
            var s = new GameSession(ThreeByThree());
            s.Place(0, new Cell(0, 1));
            s.Place(2, new Cell(2, 0));
            Assert.Equal(SessionState.Failed, s.State);
            Assert.True(s.Undo(), "kayıpta geri al");
            Assert.Equal(SessionState.Playing, s.State);
            Assert.Equal(1, s.PlacementCount);
        }

        [Test("FAIL-06")]
        public static void LastHolesCanBeFilledWithSingleStitch()
        {
            // Hiçbir parça sığmıyor; Tek İlmek'lerle boşluklar tek tek kapatılıp bölüm bitirilebilir.
            var s = new GameSession(ThreeByThree());
            s.Place(0, new Cell(0, 1));
            s.Place(2, new Cell(2, 0));
            int bonus = GameSession.TraySlots;
            foreach (var hole in new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 2) })
            {
                Assert.Equal(SessionState.Failed, s.State);
                Assert.True(s.AddSingleStitch());
                Assert.True(s.Place(bonus, hole).Success);
            }
            Assert.Equal(SessionState.Won, s.State);
            Assert.False(s.CanAddSingleStitch, "tahta dolu");
        }

        [Test("BST-06, STAR-05")]
        public static void SingleStitchPreventsThreeStars()
        {
            var l = Make(new[] { "KKK", "...", "..." }, (S(0, 0, 0, 1), "K"));
            var s = new GameSession(l);
            Assert.True(s.AddSingleStitch());
            Assert.True(s.Place(GameSession.TraySlots, new Cell(0, 2)).Success);
            Assert.True(s.Place(0, new Cell(0, 0)).Success);
            Assert.Equal(SessionState.Won, s.State);
            Assert.Equal(2, s.Stars, "Tek İlmek hücresi eşleşmez");
        }

        [Test("BST-07")]
        public static void BonusSlotsAreLimited()
        {
            var s = new GameSession(Legacy1);
            Assert.True(s.AddSingleStitch());
            Assert.True(s.AddSingleStitch());
            Assert.False(s.AddSingleStitch(), "en fazla 2 ek yuva");
        }
    }
}
