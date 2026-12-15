using System.Collections.Generic;
using System.Linq;
using static Kilim.Core.Tests.TestLevels;

namespace Kilim.Core.Tests
{
    /// <summary>
    /// Güve penceresi garantisi (geri bildirim B2) ve uçtan uca mekanik: hiçbir bölüm bozulmaz,
    /// garanti yalnızca kuyruk sırasını değiştirir, değişiklik çözülebilirliği bozmaz.
    /// </summary>
    public static class MothAssistTests
    {
        private static GameSession Start(LevelData l, bool assist, out Meta meta)
        {
            var p = new PlayerProfile();
            var cfg = GameConfig.Default;
            cfg.MothAssist = assist;
            meta = new Meta(p, cfg, new ManualClock(new System.DateTime(2026, 12, 1, 9, 0, 0, System.DateTimeKind.Utc)));
            p.CurrentLevel = l.Id;
            return meta.StartLevel(l).Session;
        }

        private static bool Covered(GameSession s, Cell at)
        {
            if (s.TrayCanCover(at)) return true;
            if (s.PendingQueue.Count == 0) return false;
            var d = s.Level.Queue[s.PendingQueue[0]];
            return s.CanCoverMatched(d.Shape, d.Color, at);
        }

        private static (int windows, int covered, bool won, int assists) Play(LevelData l, bool assist, int seed, bool randomish)
        {
            var s = Start(l, assist, out _);
            var rng = new System.Random(seed);
            int windows = 0, covered = 0, guard = 0;
            void Check()
            {
                foreach (var m in s.Moths)
                {
                    if (m.Sleep > 0 || !s.Board.IsFree(m.At.Row, m.At.Col)) continue;
                    windows++;
                    if (Covered(s, m.At)) covered++;
                }
            }
            Check();
            while (s.State == SessionState.Playing && guard++ < 400)
            {
                NextMove mv = randomish && rng.Next(4) == 0 ? null : HintPolicy.NextMove(l, s);
                if (mv == null)
                {
                    // Desene uyan rastgele bir yerleşim (gerçek oyuncu gibi saparak)
                    var opts = new List<(int, Cell)>();
                    for (int i = 0; i < GameSession.TraySlots; i++)
                        for (int r = 0; r < l.Size; r++)
                            for (int c = 0; c < l.Size; c++)
                                if (s.Tray[i] != null && s.CanPlace(i, new Cell(r, c))
                                    && s.Tray[i].Shape.Cells.All(o => l.Matches(r + o.Row, c + o.Col, s.Tray[i].Color)))
                                    opts.Add((i, new Cell(r, c)));
                    if (opts.Count == 0) { mv = HintPolicy.NextMove(l, s); if (mv == null) { HintPolicy.RewindUntilSolvable(l, s); mv = HintPolicy.NextMove(l, s); } if (mv == null) break; PlaceCells(s, mv.Slot, mv.Cells); }
                    else { var (slot, at) = opts[rng.Next(opts.Count)]; s.Place(slot, at); }
                }
                else PlaceCells(s, mv.Slot, mv.Cells);
                if (s.State == SessionState.Playing && !s.Board.IsFull && HintSolver.Solvable(l, s) == false) HintPolicy.RewindUntilSolvable(l, s);
                if (s.State == SessionState.Failed && s.Board.IsFull) { HintPolicy.RewindUntilSolvable(l, s); }
                if (s.LastMothSteps.Count > 0) Check();
            }
            return (windows, covered, s.State == SessionState.Won, s.MothAssistCount);
        }

        [Test("MOTH-COVER-UNIT")]
        public static void CoverCheckRespectsPattern()
        {
            var l = All.First(x => x.Id == 40);
            var s = new GameSession(l);
            // Tahtadaki her boş hücre için: örtebilir dediği her parçanın gerçekten desene uygun bir yerleşimi var.
            for (int r = 0; r < l.Size; r++)
                for (int c = 0; c < l.Size; c++)
                {
                    if (!s.Board.IsFree(r, c)) continue;
                    var t = new Cell(r, c);
                    foreach (var p in s.Tray.Where(x => x != null))
                        if (s.CanCoverMatched(p.BaseShape, p.Color, t)) Assert.True(l.Matches(r, c, p.Color), "örtücü renk hedef hücreyle eşleşir");
                }
        }

        [Test("MOTH-ASSIST-SAFE")]
        public static void AssistOnlyReordersAndKeepsSolvable()
        {
            // Garanti açıkken: kuyruk aynı parçalardan oluşur (ekleme/silme yok), her garanti anında tahta tamamlanabilir.
            int checkedLevels = 0, assists = 0;
            foreach (var l in All.Where(x => x.Id >= GameConfig.Default.MothFromLevel))
            {
                var s = Start(l, true, out _);
                if (s.Moths.Count == 0) continue;
                var all = new HashSet<int>(s.PendingQueue.Concat(s.Tray.Where(p => p != null && !p.IsSingleStitch).Select(p => p.QueueIndex)));
                Assert.Equal(l.Queue.Count, all.Count, $"bölüm {l.Id}: parça kaybı/eklemesi yok");
                if (s.MothAssistCount > 0)
                    Assert.True(HintSolver.Solvable(l, s, 400000, 0) == true, $"bölüm {l.Id}: düzeltme sonrası tamamlanabilir");
                // Kayıtlı çözüm yeni sırayla da baştan sona oynanır (ipucu yedeği bozulmaz)
                foreach (var st in l.Solution) PlaceCells(s, SlotOf(s, st.QueueIndex), st.Cells);
                Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}: kayıtlı çözüm kazanır");
                assists += s.MothAssistCount;
                checkedLevels++;
            }
            Assert.True(checkedLevels >= 100, $"güveli bölüm sayısı {checkedLevels}");
            System.Console.WriteLine($"    {checkedLevels} güveli bölüm, başlangıçta {assists} sıra düzeltmesi");
        }

        [Test("MOTH-REACH")]
        public static void EveryMothWindowHasACoverer()
        {
            int wOff = 0, cOff = 0, wOn = 0, cOn = 0, winsOn = 0, winsOff = 0, levels = 0, assists = 0;
            foreach (var l in All.Where(x => x.Id >= GameConfig.Default.MothFromLevel))
            {
                var off = Play(l, false, l.Id, true);
                var on = Play(l, true, l.Id, true);
                if (on.windows == 0 && off.windows == 0) continue;
                wOff += off.windows; cOff += off.covered; wOn += on.windows; cOn += on.covered;
                if (on.won) winsOn++;
                if (off.won) winsOff++;
                assists += on.assists;
                levels++;
                if (!on.won) System.Console.WriteLine($"    DEBUG {l.Id}: on={on.won} off={off.won}");
                Assert.True(on.won || !off.won, $"bölüm {l.Id}: garantiyle oyun bitmedi (garantisiz bitti)");
            }
            double pOff = wOff == 0 ? 1 : (double)cOff / wOff, pOn = wOn == 0 ? 1 : (double)cOn / wOn;
            System.Console.WriteLine($"    {levels} bölüm · örtücü hazır: garanti kapalı %{pOff * 100:F0} ({cOff}/{wOff}) → açık %{pOn * 100:F0} ({cOn}/{wOn}) · {assists} düzeltme · kazanılan {winsOff}→{winsOn}");
            Assert.True(winsOn >= winsOff, "garanti kazanmayı azaltmaz");
            Assert.True(pOn >= pOff, "garanti örtücü hazır olma oranını düşürmez");
            Assert.True(pOn >= 0.9, $"pencerelerin en az %90'ında örtücü hazır (şu an %{pOn * 100:F0})");
        }

        [Test("E2E-ALL-LEVELS")]
        public static void EveryLevelCompletesWithHintsAllModes()
        {
            // Uçtan uca: 160 bölümün hepsi, gerçek kurulumla (düğüm, güve, motif, eşik), yalnız ipucu izleyerek kazanılır.
            int n = 0;
            foreach (var l in All)
            {
                var s = Start(l, true, out _);
                int guard = 0;
                while (s.State == SessionState.Playing && guard++ < 400)
                {
                    var mv = HintPolicy.NextMove(l, s);
                    if (mv == null) { HintPolicy.RewindUntilSolvable(l, s); mv = HintPolicy.NextMove(l, s); }
                    if (mv == null) break;
                    PlaceCells(s, mv.Slot, mv.Cells);
                    if (s.State == SessionState.Failed && s.Board.IsFull) HintPolicy.RewindUntilSolvable(l, s);
                }
                Assert.True(s.State == SessionState.Won, $"bölüm {l.Id}: ipucuyla bitmedi ({s.State}, {guard} adım)");
                n++;
            }
            Assert.Equal(All.Count, n);
        }
    }
}

namespace Kilim.Core.Tests
{
    /// <summary>Sürpriz Desen: altın ilmek sayımı, ödül (yalnız ilk kazanış), varyant dönüşümü, veri kuralları.</summary>
    public static class SurpriseTests
    {
        [Test("GOLD-01")]
        public static void GoldCountsOnlyMatchedAndPaysOnce()
        {
            var l = All.First(x => x.Id == 40);
            l = l.Variant(0);
            var gold = l.Solution.Take(3).Select(st => st.Cells[0]).ToList();
            var withGold = new LevelData
            {
                Id = l.Id, Region = l.Region, Size = l.Size, Boss = l.Boss, Tier = l.Tier, Blocked = l.Blocked, Motif = l.Motif,
                Queue = l.Queue, Solution = l.Solution, Star2Cells = l.Star2Cells, Star3Cells = l.Star3Cells, PerfectPossible = true,
                SurpriseKind = "gold", SurprisePalette = "bayram", Gold = gold,
            };
            Assert.True(withGold.Validate().Count == 0, "geçerli");
            var p = new PlayerProfile { CurrentLevel = withGold.Id };
            var meta = new Meta(p, GameConfig.Default, new ManualClock(new System.DateTime(2026, 12, 1, 9, 0, 0, System.DateTimeKind.Utc)));
            var run = meta.StartLevel(withGold);
            var s = run.Session;
            foreach (var st in withGold.Solution) PlaceCells(s, SlotOf(s, st.QueueIndex), st.Cells);
            Assert.Equal(SessionState.Won, s.State);
            Assert.True(s.GoldMatched >= 1 && s.GoldMatched <= 3, $"altın sayımı {s.GoldMatched}");
            var r = meta.CompleteWin(run);
            Assert.Equal(s.GoldMatched * GameConfig.Default.GoldCoin, r.GoldCoins, "ilk kazanış ödülü");
            // Tekrar oynama: altın ödülü yok
            var run2 = meta.StartLevel(withGold);
            foreach (var st in run2.Level.Solution) PlaceCells(run2.Session, SlotOf(run2.Session, st.QueueIndex), st.Cells);
            var r2 = meta.CompleteWin(run2);
            Assert.Equal(0, r2.GoldCoins, "tekrarda altın ödülü verilmez");
            // Varyant: altın hücreler dönüşümle taşınır, oynanabilir kalır
            for (int v = 1; v <= 7; v++)
            {
                var lv = withGold.Variant(v);
                Assert.True(lv.Validate().Count == 0, $"varyant {v} geçerli");
                Assert.Equal(3, lv.Gold.Count);
                Assert.Equal("gold", lv.SurpriseKind);
            }
        }

        [Test("SURPRISE-DATA")]
        public static void SurpriseLevelsFollowTheRule()
        {
            // 1–25 sade (12/17/22 hariç); sürpriz 35, 45, …; altın ilmekler oynanabilir hücrede.
            foreach (var l in All)
            {
                // 16.12: ilk 25'te yalnız üç erken sürpriz (12, 17, 22); diğerleri sade
                bool early = l.Id == 12 || l.Id == 17 || l.Id == 22;
                if (l.Id <= 25 && !early) Assert.True(!l.IsSurprise && l.Gold.Count == 0, $"bölüm {l.Id}: ilk 25 sade");
                if (l.IsSurprise) Assert.True(early || (l.Id >= 35 && l.Id % 10 == 5), $"bölüm {l.Id}: sürpriz sırası");
                Assert.True(l.Validate().Count == 0, $"bölüm {l.Id}: {string.Join(";", l.Validate())}");
            }
        }
    }
}
