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
                Assert.True(on.won, $"bölüm {l.Id}: garantiyle oyun bitmedi");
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
