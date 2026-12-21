using System;
using System.Collections.Generic;
using System.Linq;
using static Kilim.Core.Tests.TestLevels;

namespace Kilim.Core.Tests
{
    /// <summary>
    /// 0.5.7: "Nine yol göstersin" ön izlemesi (kaç hamle geri alınacak), Değiştir'den sonraki çoklu geri almanın
    /// tutarlılığı ve Uzman tarzın kademeli izi.
    /// </summary>
    public static class RewindTests
    {
        /// <summary>Testlerde süre sınırı yok: çözücü yalnız düğüm bütçesiyle durur, sonuç makine hızından bağımsızdır.</summary>
        private const long NoCap = long.MaxValue / 4;

        private static List<(int, Cell)> Options(GameSession s, LevelData l)
        {
            var opts = new List<(int, Cell)>();
            for (int k = 0; k < 4 && opts.Count == 0; k++)
            {
                if (k > 0) for (int i = 0; i < GameSession.TraySlots; i++) if (s.Tray[i] != null) s.Rotate(i);
                for (int i = 0; i < GameSession.TraySlots + GameSession.BonusSlots; i++)
                    for (int r = 0; r < l.Size; r++)
                        for (int c = 0; c < l.Size; c++)
                            if (s.Tray[i] != null && s.CanPlace(i, new Cell(r, c))) opts.Add((i, new Cell(r, c)));
            }
            return opts;
        }

        private static string Pieces(GameSession s) =>
            "T[" + string.Join(",", s.Tray.Select(t => t == null ? "-" : t.QueueIndex.ToString())) + "] P[" + string.Join(",", s.PendingQueue) + "]";

        private static string Pieces(GameSession.View v) =>
            "T[" + string.Join(",", v.Tray.Select(t => t == null ? "-" : t.QueueIndex.ToString())) + "] P[" + string.Join(",", v.Pending) + "]";

        private static string Cells(GameSession s)
        {
            var sb = new System.Text.StringBuilder();
            for (int r = 0; r < s.Level.Size; r++)
                for (int c = 0; c < s.Level.Size; c++) sb.Append(s.Board.OwnerAt(r, c) != Board.Empty ? '1' : '0');
            return sb + " K[" + string.Join(";", s.Board.Knots.OrderBy(k => k.Row).ThenBy(k => k.Col).Select(k => k.Row + "," + k.Col)) + "]";
        }

        private static string Cells(GameSession.View v, int n)
        {
            var sb = new System.Text.StringBuilder();
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++) sb.Append(v.Occ[r, c] ? '1' : '0');
            return sb + " K[" + string.Join(";", v.Knots.OrderBy(k => k.Row).ThenBy(k => k.Col).Select(k => k.Row + "," + k.Col)) + "]";
        }

        /// <summary>Tezgâh + kuyruk + tahtadaki parçalar: her kuyruk parçası tam bir kez.</summary>
        private static void AssertPieceSet(GameSession s, LevelData l, int placedQueuePieces, string where)
        {
            var have = s.Tray.Where(t => t != null && !t.IsSingleStitch).Select(t => t.QueueIndex).Concat(s.PendingQueue).ToList();
            Assert.True(have.Count == have.Distinct().Count(), $"{where}: parça çoğaldı ({Pieces(s)})");
            Assert.Equal(l.Queue.Count - placedQueuePieces, have.Count, $"{where}: parça sayısı ({Pieces(s)})");
        }

        [Test("UNDO-SWAP")]
        public static void MultiUndoAcrossSwapKeepsEveryPieceOnce()
        {
            // Yerleştir › Değiştir › yerleştir › iki kez geri al: eskiden bir parça çoğalıyor, biri kayboluyordu.
            var l = All.First(x => x.Id == 12);
            var s = new GameSession(l);
            var mv = HintPolicy.NextMove(l, s);
            PlaceCells(s, mv.Slot, mv.Cells);
            Assert.True(s.Swap(mv.Slot), "Değiştir uygulanmalı");
            Assert.False(s.CanUndo, "Değiştir'den hemen sonra Geri Al pasif (kural değişmedi)");
            var opts = Options(s, l).Where(o => o.Item1 != mv.Slot).ToList();
            s.Place(opts[0].Item1, opts[0].Item2);
            AssertPieceSet(s, l, 2, "iki yerleşim");
            Assert.True(s.Undo(), "son yerleşim geri alınır");
            AssertPieceSet(s, l, 1, "bir geri alma");
            Assert.True(s.Undo(), "Değiştir'den önceki yerleşim de geri alınır");
            AssertPieceSet(s, l, 0, "iki geri alma");
            Assert.Equal(0, s.PlacementCount);
            Assert.Equal(0, s.Board.FilledCount);
            // Oyun bu hâlden bitirilebilir (parça seti tam): çözücü yol bulur
            Assert.True(HintSolver.Solvable(l, s, 2000000, 0) == true, "geri alma sonrası tamamlanabilir");
        }

        [Test("UNDO-SWAP")]
        public static void RandomPlayWithSwapsAndRewindsNeverCorruptsPieces()
        {
            var rng = new Random(21);
            int swaps = 0, rewinds = 0;
            foreach (var l in All.Where(x => x.Id >= 9 && x.Id <= 80 && x.Id % 3 == 0))
            {
                for (int run = 0; run < 6; run++)
                {
                    var s = new GameSession(l);
                    s.Board.SetKnots(Mechanics.SelectKnots(l, Mechanics.KnotCount(l)));
                    int guard = 0;
                    while (s.State != SessionState.Won && guard++ < 120)
                    {
                        int placed = Enumerable.Range(0, l.Size * l.Size).Select(i => s.Board.OwnerAt(i / l.Size, i % l.Size)).Where(o => o != Board.Empty).Distinct().Count();
                        int roll = rng.Next(10);
                        if (roll == 0)
                        {
                            var can = Enumerable.Range(0, GameSession.TraySlots).Where(s.CanSwap).ToList();
                            if (can.Count > 0) { s.Swap(can[rng.Next(can.Count)]); swaps++; }
                        }
                        else if (roll <= 2 && s.HistoryCount > 0)
                        {
                            int n = rng.Next(1, 4);
                            for (int i = 0; i < n && s.RewindOne(); i++) rewinds++;
                        }
                        else
                        {
                            if (s.State != SessionState.Playing) { if (!s.RewindOne()) break; rewinds++; continue; }
                            var opts = Options(s, l);
                            if (opts.Count == 0) break;
                            var (slot, at) = opts[rng.Next(opts.Count)];
                            s.Place(slot, at);
                        }
                        if (s.State == SessionState.Won) break;
                        int onBoard = s.HistoryCount;
                        AssertPieceSet(s, l, onBoard, $"bölüm {l.Id}, adım {guard}");
                        Assert.Equal(onBoard, s.PlacementCount, $"bölüm {l.Id}: yerleşim sayacı");
                    }
                }
            }
            Assert.True(swaps > 30 && rewinds > 100, $"yeterli karışım (değiştir {swaps}, geri sarma {rewinds})");
        }

        [Test("UNDO-SINGLE")]
        public static void UndoneSingleStitchDoesNotOverwriteAnotherOne()
        {
            // Tek İlmek kon › yeni Tek İlmek al › parça koy › iki kez geri al: ilk Tek İlmek öbür ek yuvaya döner.
            var l = All.First(x => x.Id == 12);
            var s = new GameSession(l);
            Assert.True(s.AddSingleStitch());
            int b1 = Enumerable.Range(GameSession.TraySlots, GameSession.BonusSlots).First(i => s.Tray[i] != null);
            var free = Enumerable.Range(0, l.Size * l.Size).Select(i => new Cell(i / l.Size, i % l.Size)).First(c => s.CanPlace(b1, c));
            Assert.True(s.Place(b1, free).Success);
            Assert.True(s.AddSingleStitch());
            var mv = Options(s, l).First(o => o.Item1 < GameSession.TraySlots);
            Assert.True(s.Place(mv.Item1, mv.Item2).Success);
            Assert.True(s.Undo());
            Assert.True(s.Undo(), "ilk Tek İlmek de geri alınır");
            int singles = s.Tray.Count(t => t != null && t.IsSingleStitch);
            Assert.Equal(2, singles, "iki Tek İlmek de tezgâhta");
            AssertPieceSet(s, l, 0, "tek ilmekler");
        }

        [Test("GUIDE-PREVIEW")]
        public static void ViewAfterUndoMatchesRealUndo()
        {
            // Ön izleme görüntüsü, gerçekten geri alınmış oturumla hücre hücre aynı olmalı (düğümlü bölümler ve Değiştir dahil).
            var rng = new Random(33);
            int compared = 0;
            foreach (var l in All.Where(x => x.Id % 7 == 0 && x.Id <= 140))
            {
                for (int run = 0; run < 4; run++)
                {
                    var s = new GameSession(l);
                    s.Board.SetKnots(Mechanics.SelectKnots(l, Mechanics.KnotCount(l)));
                    int guard = 0;
                    while (s.State == SessionState.Playing && guard++ < 60)
                    {
                        if (rng.Next(8) == 0)
                        {
                            var can = Enumerable.Range(0, GameSession.TraySlots).Where(s.CanSwap).ToList();
                            if (can.Count > 0) s.Swap(can[rng.Next(can.Count)]);
                            if (s.State != SessionState.Playing) break;
                        }
                        // yarı yarıya doğru hamle / rastgele hamle: tahta dolsun, sonra bozulsun
                        var good = rng.Next(2) == 0 ? HintPolicy.NextMove(l, s) : null;
                        if (good != null) PlaceCells(s, good.Slot, good.Cells);
                        else
                        {
                            var opts = Options(s, l);
                            if (opts.Count == 0) break;
                            var (slot, at) = opts[rng.Next(opts.Count)];
                            s.Place(slot, at);
                        }
                    }
                    if (s.State == SessionState.Won) continue;
                    int h = s.HistoryCount;
                    var views = Enumerable.Range(0, h + 1).Select(k => s.ViewAfterUndo(k)).ToList();
                    Assert.True(s.ViewAfterUndo(h + 1) == null, "geçmişten fazla geri alma yok");
                    for (int k = 0; k <= h; k++)
                    {
                        var v = views[k];
                        Assert.True(v != null, $"bölüm {l.Id}: {k} hamle görüntüsü");
                        Assert.Equal(Cells(s), Cells(v, l.Size), $"bölüm {l.Id}, {k} geri: tahta");
                        Assert.Equal(Pieces(s), Pieces(v), $"bölüm {l.Id}, {k} geri: parçalar");
                        Assert.Equal(s.IsOnSolutionPath(), v.OnPath, $"bölüm {l.Id}, {k} geri: çözüm yolu");
                        Assert.Equal(s.Board.PlayableCells - s.Board.FilledCount, v.Free, $"bölüm {l.Id}, {k} geri: boş hücre");
                        Assert.Equal(s.Board.MatchCount, v.Match, $"bölüm {l.Id}, {k} geri: desene uyan hücre");
                        compared++;
                        if (k < h) Assert.True(s.RewindOne(), $"bölüm {l.Id}: {k + 1}. geri alma");
                    }
                }
            }
            Assert.True(compared > 300, $"yeterli karşılaştırma ({compared})");
        }

        [Test("GUIDE-PREVIEW")]
        public static void PreviewRewindEqualsActualRewind()
        {
            // "N hamle geri alınacak" sayısı, gerçekten geri alınan hamle sayısıyla aynı; uygulayınca oyun sürer ve yol gösterilir.
            var rng = new Random(44);
            int fails = 0, big = 0;
            foreach (var l in All.Where(x => x.Id >= 5 && x.Id <= 34))
            {
                for (int run = 0; run < 12; run++)
                {
                    var a = new GameSession(l);
                    var b = new GameSession(l);
                    int guard = 0;
                    // oyuncu çoğunlukla doğru oynar, arada yanlış koyar (gerçek oyuncu gibi); iki oturum aynı hamleleri alır
                    while (a.State == SessionState.Playing && guard++ < 80)
                    {
                        var good = rng.Next(100) < 70 ? HintPolicy.NextMove(l, a) : null;
                        if (good != null) { PlaceCells(a, good.Slot, good.Cells); PlaceCells(b, good.Slot, good.Cells); }
                        else
                        {
                            var opts = Options(a, l);
                            if (opts.Count == 0) break;
                            var (slot, at) = opts[rng.Next(opts.Count)];
                            Options(b, l);   // aynı döndürmeler
                            for (int i = 0; i < GameSession.TraySlots; i++)
                                while (a.Tray[i] != null && b.Tray[i] != null && !b.Tray[i].Shape.Equals(a.Tray[i].Shape)) b.Rotate(i);
                            a.Place(slot, at); b.Place(slot, at);
                        }
                    }
                    if (a.State != SessionState.Failed) continue;
                    Assert.Equal(Pieces(a), Pieces(b), $"bölüm {l.Id}: ikiz oturum");
                    fails++;
                    int before = a.PlacementCount;
                    string snap = Cells(a) + Pieces(a);
                    int pv = HintPolicy.PreviewRewind(l, a, NoCap, 0);
                    Assert.Equal(snap, Cells(a) + Pieces(a), $"bölüm {l.Id}: ön izleme oturumu değiştirmemeli");
                    Assert.Equal(SessionState.Failed, a.State, "ön izleme durumu değiştirmemeli");
                    int real = HintPolicy.RewindUntilSolvable(l, b, NoCap, 0);
                    Assert.Equal(real, pv, $"bölüm {l.Id}: ön izleme = gerçek geri alma");
                    Assert.True(pv >= 1 && pv <= before, $"bölüm {l.Id}: 1..{before} arası ({pv})");
                    Assert.Equal(pv, HintPolicy.Rewind(a, pv), $"bölüm {l.Id}: uygulama");
                    Assert.Equal(Cells(b) + Pieces(b), Cells(a) + Pieces(a), $"bölüm {l.Id}: uygulama sonrası aynı durum");
                    Assert.Equal(SessionState.Playing, a.State, $"bölüm {l.Id}: oyun sürer");
                    Assert.True(HintPolicy.NextMove(l, a) != null, $"bölüm {l.Id}: geri almadan sonra yol gösterilebilir");
                    if (pv > before / 2) big++;
                }
            }
            Assert.True(fails > 60, $"yeterli kayıp ({fails})");
            Console.WriteLine($"    yol göster ön izlemesi: {fails} kayıp, {big} tanesinde hamlelerin yarısından fazlası geri alınıyor");
        }

        [Test("GUIDE-PREVIEW")]
        public static void PreviewAfterSwapStillFindsAWay()
        {
            // Değiştir'den sonra tıkanan oyuncu: eskiden geri sarma Değiştir'de duruyor, yol gösterilemiyordu (coin gidiyordu).
            var rng = new Random(9);
            int cases = 0;
            foreach (var l in All.Where(x => x.Id >= 9 && x.Id <= 30))
            {
                for (int run = 0; run < 10 && cases < 40; run++)
                {
                    var s = new GameSession(l);
                    int guard = 0; bool swapped = false;
                    while (s.State == SessionState.Playing && guard++ < 80)
                    {
                        if (!swapped && s.PlacementCount >= 2)
                        {
                            var can = Enumerable.Range(0, GameSession.TraySlots).Where(s.CanSwap).ToList();
                            if (can.Count > 0) { s.Swap(can[rng.Next(can.Count)]); swapped = true; if (s.State != SessionState.Playing) break; }
                        }
                        var opts = Options(s, l);
                        if (opts.Count == 0) break;
                        var (slot, at) = opts[rng.Next(opts.Count)];
                        s.Place(slot, at);
                    }
                    if (s.State != SessionState.Failed || !swapped) continue;
                    cases++;
                    int pv = HintPolicy.PreviewRewind(l, s, NoCap, 0);
                    Assert.True(pv >= 1, $"bölüm {l.Id}: Değiştir sonrası da geri alınabilir");
                    Assert.Equal(pv, HintPolicy.Rewind(s, pv));
                    Assert.Equal(SessionState.Playing, s.State);
                    AssertPieceSet(s, l, s.HistoryCount, $"bölüm {l.Id}: Değiştir + geri sarma");
                    Assert.True(HintPolicy.NextMove(l, s) != null, $"bölüm {l.Id}: yol gösterilebilir ({Pieces(s)})");
                }
            }
            Assert.True(cases >= 20, $"yeterli durum ({cases})");
        }

        [Test("GUIDE-RESCUE")]
        public static void RescueRewindsLittleAndAlwaysLeadsToAWin()
        {
            // "Nine yol göstersin": kayıptan sonra en az geri alma + gösterilen hamleleri izleyen oyuncu bölümü HER ZAMAN bitirir.
            // Dengeli kuralı: 11. bölümden itibaren desenin en az yarısı tutmalı (MinMatchToWin).
            var rng = new Random(71);
            int fails = 0, sumStrict = 0, sumRescue = 0, sumPlaced = 0, big = 0, wins3 = 0, exact = 0;
            long worst = 0;
            foreach (var l in All.Where(x => x.Id >= 5 && x.Id <= 45))
            {
                for (int run = 0; run < 6; run++)
                {
                    var s = new GameSession(l);
                    if (l.Id >= 11) s.MinMatchToWin = Math.Min(l.Star3Cells, (int)Math.Ceiling(s.Board.PlayableCells * 0.5));
                    s.Board.SetKnots(Mechanics.SelectKnots(l, Mechanics.KnotCount(l)));
                    int guard = 0;
                    int skill = run % 2 == 0 ? 70 : 30;   // biri çoğunlukla doğru oynar, öbürü çoğunlukla rastgele (boş tahta)
                    while (s.State == SessionState.Playing && guard++ < 120)
                    {
                        var good = rng.Next(100) < skill ? HintPolicy.NextMove(l, s) : null;
                        if (good != null) PlaceCells(s, good.Slot, good.Cells);
                        else
                        {
                            var opts = Options(s, l);
                            if (opts.Count == 0) break;
                            var (slot, at) = opts[rng.Next(opts.Count)];
                            s.Place(slot, at);
                        }
                    }
                    if (s.State != SessionState.Failed) continue;
                    fails++;
                    int placed = s.PlacementCount;
                    string snap = Cells(s) + Pieces(s);
                    int strict = HintPolicy.PreviewRewind(l, s, NoCap, 0);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var res = HintPolicy.PlanRescue(l, s, NoCap, 0, 0);
                    worst = Math.Max(worst, sw.ElapsedMilliseconds);
                    Assert.True(res != null, $"bölüm {l.Id}: kurtarma planı kurulamadı");
                    Assert.Equal(snap, Cells(s) + Pieces(s), $"bölüm {l.Id}: plan oturumu değiştirmemeli");
                    Assert.Equal(SessionState.Failed, s.State, "plan durumu değiştirmemeli");
                    Assert.True(res.Undo >= 1 && res.Undo <= strict, $"bölüm {l.Id}: kurtarma ({res.Undo}) katı geri almadan ({strict}) fazla olamaz");
                    sumStrict += strict; sumRescue += res.Undo; sumPlaced += placed;
                    if (res.Undo > placed / 2) big++;
                    if (res.Exact) exact++;
                    Assert.Equal(res.Undo, HintPolicy.Rewind(s, res.Undo), $"bölüm {l.Id}: uygulama");
                    Assert.Equal(SessionState.Playing, s.State, $"bölüm {l.Id}: oyun sürer");
                    // Oyuncu gösterilen hamleleri izler
                    int steps = 0;
                    while (s.State == SessionState.Playing && steps++ < 80)
                    {
                        Assert.True(res.StillValid(s), $"bölüm {l.Id}: plan izlenirken geçersiz olmamalı");
                        var mv = res.Next(s);
                        Assert.True(mv != null, $"bölüm {l.Id}: kurtarmadan sonra hamle gösterilemedi (adım {steps}, {Pieces(s)})");
                        Assert.True(PlaceCells(s, mv.Slot, mv.Cells).Success, $"bölüm {l.Id}: gösterilen hamle yerleşmedi");
                    }
                    Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}: kurtarma kazanmaya götürmeli (desen %{(int)(s.PatternPercent * 100)}, eşik {s.MinMatchToWin})");
                    if (s.Stars == 3) { wins3++; }
                    Assert.True(s.Stars >= 1, $"bölüm {l.Id}: en az 1 yıldız");
                }
            }
            Console.WriteLine($"    kurtarma (rastgele oyuncu): {fails} kayıp · ort. yerleşim {(double)sumPlaced / fails:0.0} · katı geri alma ort. {(double)sumStrict / fails:0.0} · kurtarma ort. {(double)sumRescue / fails:0.0} · " +
                              $"yarıdan fazlası giden {big} · tam desen planı {exact} · 3★ biten {wins3} · en kötü süre {worst} ms");
            Assert.True(fails > 150, $"yeterli kayıp ({fails})");
            Assert.True(sumRescue < sumStrict, $"kurtarma daha az geri almalı (kurtarma {sumRescue}, katı {sumStrict})");
        }

        [Test("GUIDE-RESCUE")]
        public static void RescueKeepsTheBoardForColourBlindPlayer()
        {
            // Videodaki oyuncu (Uzman, boş tahta): parçaları şekline göre düzgün yerleştirir ama rengi göremez. Katı geri alma
            // neredeyse bütün tahtayı söker; kurtarma yalnızca son birkaç hamleyi geri alır ve bölümü bitirtir.
            var rng = new Random(101);
            int fails = 0, sumStrict = 0, sumRescue = 0, sumPlaced = 0, big = 0, early = 0, earlyR = 0, earlyS = 0, earlyP = 0;
            long worst = 0, sumMs = 0;
            var histR = new int[10]; var histS = new int[10];
            foreach (var l in All.Where(x => x.Id >= 5 && x.Id <= 40))
            {
                for (int run = 0; run < 16; run++)
                {
                    var s = new GameSession(l);
                    if (l.Id >= 11) s.MinMatchToWin = Math.Min(l.Star3Cells, (int)Math.Ceiling(s.Board.PlayableCells * 0.5));
                    int guard = 0;
                    while (s.State == SessionState.Playing && guard++ < 120)
                    {
                        // Şekle uyan (çözümdeki aynı şekilli bir yuvaya) ama renge bakmadan yerleşim; yoksa rastgele
                        var cands = new List<(int slot, IReadOnlyList<Cell> cells)>();
                        for (int i = 0; i < GameSession.TraySlots; i++)
                        {
                            var p = s.Tray[i];
                            if (p == null) continue;
                            foreach (var st in l.Solution)
                            {
                                if (st.Cells.Count != p.BaseShape.Count || st.Cells.Any(c => !s.Board.IsFree(c.Row, c.Col))) continue;
                                var target = Shape.From(st.Cells);
                                if (p.BaseShape.DistinctRotations().Any(rot => rot.Equals(target))) cands.Add((i, st.Cells));
                            }
                        }
                        if (cands.Count > 0 && rng.Next(100) < 85) { var (slot, cells) = cands[rng.Next(cands.Count)]; PlaceCells(s, slot, cells); }
                        else { var opts = Options(s, l); if (opts.Count == 0) break; var (slot, at) = opts[rng.Next(opts.Count)]; s.Place(slot, at); }
                    }
                    if (s.State != SessionState.Failed) continue;
                    fails++;
                    int placed = s.PlacementCount;
                    int strict = HintPolicy.PreviewRewind(l, s, NoCap, 0);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var res = HintPolicy.PlanRescue(l, s, NoCap, 0, 0);
                    worst = Math.Max(worst, sw.ElapsedMilliseconds);
                    Assert.True(res != null && res.Undo >= 1 && res.Undo <= strict, $"bölüm {l.Id}: kurtarma {res?.Undo} / katı {strict}");
                    sumStrict += strict; sumRescue += res.Undo; sumPlaced += placed;
                    if (res.Undo > placed / 2) big++;
                    histR[Math.Min(res.Undo, 9)]++; histS[Math.Min(strict, 9)]++; sumMs += sw.ElapsedMilliseconds;
                    if (l.Id <= 10) { early++; earlyR += res.Undo; earlyS += strict; earlyP += placed; }
                    HintPolicy.Rewind(s, res.Undo);
                    int steps = 0;
                    while (s.State == SessionState.Playing && steps++ < 80)
                    {
                        var mv = res.Next(s);
                        Assert.True(mv != null, $"bölüm {l.Id}: hamle gösterilemedi");
                        PlaceCells(s, mv.Slot, mv.Cells);
                    }
                    Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}: kurtarma kazandırmalı");
                }
            }
            Console.WriteLine($"    kurtarma (şekle göre, renge bakmadan oynayan): {fails} kayıp · ort. yerleşim {(double)sumPlaced / Math.Max(1, fails):0.0} · katı ort. {(double)sumStrict / Math.Max(1, fails):0.0} · " +
                              $"kurtarma ort. {(double)sumRescue / Math.Max(1, fails):0.0} · yarıdan fazlası giden {big} · en kötü süre {worst} ms");
            Console.WriteLine($"      geri alma dağılımı (1..9+): kurtarma [{string.Join(",", histR.Skip(1))}] · katı [{string.Join(",", histS.Skip(1))}] · ort. süre {sumMs / Math.Max(1, fails)} ms");
            Console.WriteLine($"      bölüm 5–10: {early} kayıp · yerleşim {(double)earlyP / Math.Max(1, early):0.0} · katı {(double)earlyS / Math.Max(1, early):0.0} · kurtarma {(double)earlyR / Math.Max(1, early):0.0}");
            Assert.True(fails > 100, $"yeterli kayıp ({fails})");
            Assert.True(sumRescue * 10 < sumStrict * 8, $"kurtarma belirgin biçimde az geri almalı (kurtarma {sumRescue}, katı {sumStrict})");
            Assert.True(histR[1] + histR[2] + histR[3] > 2 * (histS[1] + histS[2] + histS[3]) - 20, "1–3 hamlelik kurtarma katı geri almanın yaklaşık iki katı sıklıkta");
            Assert.True(histR[9] * 2 < histS[9] + 20, "9+ hamlelik geri alma yarıya inmeli");
        }

        [Test("GUIDE-RESCUE")]
        public static void RescueOutOfOrderAndDeviation()
        {
            // Oyuncu plandaki hamleleri sırasını bozarak da oynayabilir (tezgâhta olan her plan parçası yerine konabilir);
            // planın dışına çıkınca plan "geçersiz" görünür ve sıradaki hamle gösterilmez.
            var rng = new Random(13);
            int cases = 0, shuffled = 0, deviated = 0;
            foreach (var l in All.Where(x => x.Id >= 6 && x.Id <= 40))
            {
                for (int run = 0; run < 6; run++)
                {
                    var s = new GameSession(l);
                    int guard = 0;
                    while (s.State == SessionState.Playing && guard++ < 120)
                    {
                        var good = rng.Next(100) < 60 ? HintPolicy.NextMove(l, s) : null;
                        if (good != null) PlaceCells(s, good.Slot, good.Cells);
                        else { var opts = Options(s, l); if (opts.Count == 0) break; var (slot, at) = opts[rng.Next(opts.Count)]; s.Place(slot, at); }
                    }
                    if (s.State != SessionState.Failed) continue;
                    var res = HintPolicy.PlanRescue(l, s, NoCap, 0, 0);
                    Assert.True(res != null);
                    HintPolicy.Rewind(s, res.Undo);
                    cases++;
                    if (run % 3 == 2)
                    {
                        // Sapma: plandaki ilk hamle yerine başka bir yere koy
                        var planned = res.Next(s);
                        var other = Options(s, l).Where(o => !(o.Item1 == planned.Slot && planned.Cells.Contains(o.Item2))).ToList();
                        if (other.Count == 0) continue;
                        var (slot, at) = other[rng.Next(other.Count)];
                        var before = s.Tray[slot];
                        var placedCells = s.Place(slot, at).Cells;
                        bool onPlan = res.Plan.Any(st => st.QueueIndex == before.QueueIndex && st.Cells.Count == placedCells.Count && st.Cells.All(placedCells.Contains));
                        if (!onPlan)
                        {
                            deviated++;
                            Assert.False(res.StillValid(s), $"bölüm {l.Id}: plan dışı hamle planı geçersiz kılmalı");
                            Assert.True(res.Next(s) == null, $"bölüm {l.Id}: geçersiz plan hamle göstermez");
                            // Arayüz burada planı yeniden kurar: gerekirse sapma geri alınır, oyun yine bitirilebilir
                            var r2 = HintPolicy.PlanRescue(l, s, NoCap, 0, 0);
                            Assert.True(r2 != null, $"bölüm {l.Id}: sapmadan sonra plan yeniden kurulabilmeli");
                            HintPolicy.Rewind(s, r2.Undo);
                            int st2 = 0;
                            while (s.State == SessionState.Playing && st2++ < 80)
                            {
                                var m2 = r2.Next(s);
                                Assert.True(m2 != null, $"bölüm {l.Id}: yeniden kurulan planda hamle yok");
                                PlaceCells(s, m2.Slot, m2.Cells);
                            }
                            Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}: sapmadan sonra da kazanılır");
                        }
                        continue;
                    }
                    // Sıra bozarak: her adımda tezgâhtaki plan parçalarından rastgele birini yerine koy
                    int steps = 0;
                    while (s.State == SessionState.Playing && steps++ < 80)
                    {
                        var avail = new List<NextMove>();
                        foreach (var st in res.Plan)
                        {
                            if (st.Cells.Any(c => s.Board.OwnerAt(c.Row, c.Col) != Board.Empty)) continue;
                            for (int i = 0; i < GameSession.TraySlots; i++)
                                if (s.Tray[i] != null && s.Tray[i].QueueIndex == st.QueueIndex && st.Cells.All(c => s.Board.IsFree(c.Row, c.Col)))
                                    avail.Add(new NextMove { Slot = i, Cells = st.Cells });
                        }
                        Assert.True(avail.Count > 0, $"bölüm {l.Id}: plan parçalarından hiçbiri konamıyor (adım {steps})");
                        Assert.True(res.Next(s) != null, $"bölüm {l.Id}: sıradaki plan adımı her zaman gösterilebilir");
                        var mv = avail[rng.Next(avail.Count)];
                        if (avail.Count > 1) shuffled++;
                        Assert.True(PlaceCells(s, mv.Slot, mv.Cells).Success);
                    }
                    Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}: sırası bozulan plan da kazandırır");
                }
            }
            Assert.True(cases > 40 && shuffled > 40 && deviated > 10, $"yeterli durum ({cases}, karışık {shuffled}, sapma {deviated})");
        }

        [Test("GUIDE-RESCUE")]
        public static void RescueRespectsPatternThreshold()
        {
            // Tahta doldu ama desen eşiğin altında ("Desen tutmadı"): kurtarma, eşiği tutturacak kadar geri alır ve kazandırır.
            var rng = new Random(5);
            int cases = 0;
            foreach (var l in All.Where(x => x.Id >= 11 && x.Id <= 60))
            {
                for (int run = 0; run < 40 && cases < 60; run++)
                {
                    var s = new GameSession(l) { AutoUndoOnStuck = true };
                    s.MinMatchToWin = Math.Min(l.Star3Cells, (int)Math.Ceiling(s.Board.PlayableCells * 0.5));
                    int guard = 0;
                    while (s.State == SessionState.Playing && guard++ < 300)
                    {
                        var opts = Options(s, l);
                        if (opts.Count == 0) break;
                        var (slot, at) = opts[rng.Next(opts.Count)];
                        s.Place(slot, at);
                    }
                    if (!s.PatternShort) continue;
                    cases++;
                    s.AutoUndoOnStuck = false;
                    var res = HintPolicy.PlanRescue(l, s, NoCap, 0, 0);
                    Assert.True(res != null && res.Undo >= 1, $"bölüm {l.Id}: dolu tahtada en az bir hamle geri alınır");
                    HintPolicy.Rewind(s, res.Undo);
                    int steps = 0;
                    while (s.State == SessionState.Playing && steps++ < 80)
                    {
                        var mv = res.Next(s);
                        Assert.True(mv != null, $"bölüm {l.Id}: eşik kurtarmasında hamle yok");
                        PlaceCells(s, mv.Slot, mv.Cells);
                    }
                    Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id}: eşik tutmalı (desen {s.Board.MatchCount}/{s.MinMatchToWin})");
                }
            }
            Assert.True(cases >= 5, $"yeterli 'desen tutmadı' durumu ({cases})");
            Console.WriteLine($"    desen tutmadı kurtarması: {cases} durum");
        }

        [Test("STYLE-MASTER")]
        public static void MasterTraceIsOneStepLighterNotBlank()
        {
            const int tut = 4;
            // Eğitim bölümleri: herkesle aynı (tam iz)
            for (int id = 1; id <= tut; id++) Assert.Equal(HintLevel.Full, HintPolicy.For(id, false, false, true, tut), $"bölüm {id}");
            // 5–15: yalnız şekil (eskiden boş tahta)
            for (int id = tut + 1; id < HintPolicy.GlyphFrom; id++) Assert.Equal(HintLevel.Glyph, HintPolicy.For(id, false, false, true, tut), $"bölüm {id}");
            // 16+: boş tahta (Dengeli'de 31'den itibaren)
            Assert.Equal(HintLevel.None, HintPolicy.For(HintPolicy.GlyphFrom, false, false, true, tut));
            Assert.Equal(HintLevel.None, HintPolicy.For(HintPolicy.NoneFrom + 5, false, false, true, tut));
            // Dengeli değişmedi
            Assert.Equal(HintLevel.Full, HintPolicy.For(10, false, false, false, tut));
            Assert.Equal(HintLevel.Glyph, HintPolicy.For(HintPolicy.GlyphFrom, false, false, false, tut));
            Assert.Equal(HintLevel.None, HintPolicy.For(HintPolicy.NoneFrom, false, false, false, tut));
            // Günün Deseni ve Sakin her zaman tam iz (Uzman bayrağı açık olsa da)
            Assert.Equal(HintLevel.Full, HintPolicy.For(50, false, true, true, tut));
            Assert.Equal(HintLevel.Full, HintPolicy.For(50, true, false, true, tut));
        }
    }

    /// <summary>0.5.7: Türkçe sayı ekleri, coin eksiği reklamı, başlangıç paketinin ihtiyaç anında açılması.</summary>
    public static class V057Tests
    {
        [Test("TR-SUFFIX")]
        public static void PercentSuffixFollowsHowTheNumberIsRead()
        {
            var want = new Dictionary<int, string>
            {
                { 1, "'inden" }, { 2, "'sinden" }, { 3, "'ünden" }, { 4, "'ünden" }, { 5, "'inden" }, { 6, "'sından" }, { 7, "'sinden" },
                { 8, "'inden" }, { 9, "'undan" }, { 10, "'undan" }, { 20, "'sinden" }, { 23, "'ünden" }, { 30, "'undan" }, { 40, "'ından" },
                { 50, "'sinden" }, { 60, "'ından" }, { 67, "'sinden" }, { 69, "'undan" }, { 70, "'inden" }, { 80, "'inden" }, { 90, "'ından" },
                { 99, "'undan" }, { 100, "'ünden" },
            };
            foreach (var kv in want) Assert.Equal(kv.Value, TrText.OfFrom(kv.Key), $"%{kv.Key}");
            var loc = new Dictionary<int, string> { { 1, "'desin" }, { 3, "'tesin" }, { 5, "'tesin" }, { 10, "'dasın" }, { 20, "'desin" }, { 25, "'tesin" }, { 40, "'tasın" }, { 50, "'desin" }, { 6, "'dasın" }, { 9, "'dasın" } };
            foreach (var kv in loc) Assert.Equal(kv.Value, TrText.InYouAre(kv.Key), $"ilk %{kv.Key}");
        }

        [Test("ADS-COINSHORT")]
        public static void CoinShortAdCoversSmallGapsOnly()
        {
            var c = new GameConfig();
            Assert.Equal(50, Skus.CoinShortAdReward(42, c.CoinShortAdStep, c.CoinShortAdMax), "42 eksik › +50");
            Assert.Equal(50, Skus.CoinShortAdReward(50, c.CoinShortAdStep, c.CoinShortAdMax));
            Assert.Equal(100, Skus.CoinShortAdReward(51, c.CoinShortAdStep, c.CoinShortAdMax));
            Assert.Equal(100, Skus.CoinShortAdReward(100, c.CoinShortAdStep, c.CoinShortAdMax));
            Assert.Equal(0, Skus.CoinShortAdReward(101, c.CoinShortAdStep, c.CoinShortAdMax), "büyük eksik reklamla kapanmaz");
            Assert.Equal(0, Skus.CoinShortAdReward(0, c.CoinShortAdStep, c.CoinShortAdMax));
            Assert.Equal(0, Skus.CoinShortAdReward(40, 0, 100), "uzak ayarla kapatılabilir");
            // Günlük yer sınırı: 3 reklam
            Assert.Equal(3, c.RewardedPlacementCap[RvPlacement.CoinShort]);
            Assert.Equal(3, c.RewardedPlacementCap[RvPlacement.WinIlmek]);
            Assert.True(RvPlacement.All.Contains(RvPlacement.CoinShort) && RvPlacement.All.Contains(RvPlacement.WinIlmek), "uzak ayar anahtarları");
            // Sınır dolunca o yerde reklam sunulmaz, başka yer serbest kalır
            var clock = new ManualClock(new DateTime(2026, 12, 17, 9, 0, 0), TimeSpan.FromHours(3));
            var m = MetaTests.NewMeta(clock);
            for (int i = 0; i < 3; i++)
            {
                Assert.True(m.Ads.CanShowRewarded(m.Profile, RvPlacement.CoinShort), $"{i + 1}. reklam");
                m.Ads.OnRewardedEarned(m.Profile, RvPlacement.CoinShort);
                clock.Advance(TimeSpan.FromMinutes(2));
            }
            Assert.False(m.Ads.CanShowRewarded(m.Profile, RvPlacement.CoinShort), "günlük 3 sınırı");
            Assert.True(m.Ads.CanShowRewarded(m.Profile, RvPlacement.WinIlmek), "başka yer serbest");
        }

        [Test("OFFER-NEED")]
        public static void StarterOfferStartsAtFirstCoinShortage()
        {
            var clock = new ManualClock(new DateTime(2026, 12, 17, 9, 0, 0), TimeSpan.FromHours(3));
            var m = MetaTests.NewMeta(clock);
            m.Starter.OnLevelWon(m.Profile, 5);
            Assert.False(m.Starter.IsVisible(m.Profile), "bölüm eşiğinden önce kendiliğinden açılmaz");
            Assert.True(m.Starter.OnNeed(m.Profile), "coin ilk kez yetmeyince başlar");
            Assert.True(m.Starter.IsVisible(m.Profile));
            long start = m.Profile.StarterOfferStartMs;
            clock.Advance(TimeSpan.FromHours(3));
            Assert.False(m.Starter.OnNeed(m.Profile), "ikinci ihtiyaçta süre yeniden başlamaz");
            Assert.Equal(start, m.Profile.StarterOfferStartMs);
            m.Starter.OnLevelWon(m.Profile, 8);
            Assert.Equal(start, m.Profile.StarterOfferStartMs, "bölüm eşiği de süreyi yenilemez");
            clock.Advance(TimeSpan.FromHours(GameConfig.Default.StarterPackHours));
            Assert.False(m.Starter.IsVisible(m.Profile), "süre dolunca kapanır");
            Assert.False(m.Starter.OnNeed(m.Profile), "süresi dolan teklif geri gelmez");
            // Satın alan oyuncuya teklif başlamaz
            var m2 = MetaTests.NewMeta(clock);
            m2.Profile.StarterBought = true;
            Assert.False(m2.Starter.OnNeed(m2.Profile));
        }
    }

    public static class V058Tests
    {
        [Test("TIMER-FROM")]
        public static void TimerStartsAtLevelSixOutsideCalmAndDaily()
        {
            var c = new GameConfig();
            Assert.False(c.TimedLevel(5, false, false), "ilk 5 bölüm süresiz");
            Assert.True(c.TimedLevel(6, false, false), "6. bölümden süreli");
            Assert.False(c.TimedLevel(12, true, false), "Sakin tarzda süre yok");
            Assert.False(c.TimedLevel(12, false, true), "Günün Deseni süresiz");
            Assert.True(c.SoftTimer(6) && c.SoftTimer(9), "9. bölüme kadar süre dolunca kayıp yok");
            Assert.False(c.SoftTimer(10), "0.6.1: 10'dan sonra süre gerçek");
            Assert.True(c.EarlyTimerMult(6) > 1.5 && c.EarlyTimerMult(9) > 1.5, "6–9 bol süre");
            Assert.Equal(1.0, c.EarlyTimerMult(10));
            c.Apply("{\"timer_from\":21,\"timer_soft_until\":0}");
            Assert.False(c.TimedLevel(6, false, false), "uzak ayarla eski hâline döner");
            Assert.False(c.SoftTimer(6));
        }

        [Test("TIMER-BONUS")]
        public static void TimeBonusOnlyWhenFinishedInTime()
        {
            var m = MetaTests.NewMeta();
            var l = TestLevels.Region1[0];
            LevelRun Play(bool timed, bool ranOut)
            {
                var run = m.StartLevel(l);
                run.Timed = timed; run.TimeRanOut = ranOut;
                foreach (var step in run.Level.Solution) TestLevels.PlaceCells(run.Session, TestLevels.SlotOf(run.Session, step.QueueIndex), step.Cells);
                return run;
            }
            var a = m.CompleteWin(Play(true, false));
            Assert.Equal(m.Config.TimeBonusCoins, a.TimeCoins, "süre içinde bitirdi");
            Assert.True(a.Coins >= a.BaseCoins + a.TimeCoins, "bonus toplam coin'e dahil");
            var b = m.CompleteWin(Play(true, true));
            Assert.Equal(0, b.TimeCoins, "süre doldu (tekrar oynama da)");
            var c = m.CompleteWin(Play(false, false));
            Assert.Equal(0, c.TimeCoins, "süresiz bölüm");
        }

        [Test("STYLE-OFFER10")]
        public static void ExpertOfferWaitsUntilAfterLevelTen()
        {
            var m = MetaTests.NewMeta();
            var p = m.Profile;
            p.StyleAsked = true;
            p.ThreeStarStreak = 7;
            p.CurrentLevel = 8;
            Assert.False(Assist.MasterOfferDue(p, m.Config, PlayStyles.MasterOfferStreak), "8. bölümde Uzman sorulmaz");
            p.CurrentLevel = 11;
            Assert.True(Assist.MasterOfferDue(p, m.Config, PlayStyles.MasterOfferStreak), "10'dan sonra seri varsa sorulur");
        }

        [Test("VOICE-SETTING")]
        public static void NineVoiceSettingPersistsAndDefaultsOn()
        {
            var p = new PlayerProfile();
            Assert.True(p.NineVoice, "varsayılan açık");
            p.NineVoice = false;
            Assert.False(PlayerProfile.FromJson(p.ToJson()).NineVoice, "kapalı kalır");
            var old = new PlayerProfile().ToJson().Replace("\"nineVoice\":true", "\"nineVoice_x\":true");
            Assert.True(PlayerProfile.FromJson(old).NineVoice, "eski kayıtta açık başlar");
        }

        [Test("VOICE-LINES")]
        public static void SubtitlesMatchVoiceSourceAndRemoteSwitch()
        {
            // Altyazı tablosu, sesleri üreten kaynakla birebir aynı olmalı (ses ile yazı senkron)
            string dir = System.AppContext.BaseDirectory;
            string path = null;
            for (var d = new System.IO.DirectoryInfo(dir); d != null; d = d.Parent)
            {
                var f = System.IO.Path.Combine(d.FullName, "Tools", "nine_voice", "game_lines.json");
                if (System.IO.File.Exists(f)) { path = f; break; }
            }
            Assert.True(path != null, "game_lines.json bulundu");
            var root = MiniJson.Parse(System.IO.File.ReadAllText(path)) as Dictionary<string, object>;
            int n = 0;
            foreach (var lang in new[] { "tr", "en" })
            {
                var lines = (Dictionary<string, object>)((Dictionary<string, object>)root[lang])["lines"];
                Assert.Equal(lines.Count, NineLines.All[lang].Count, lang + " olay sayısı");
                foreach (var kv in lines)
                {
                    var arr = (List<object>)kv.Value;
                    for (int i = 0; i < arr.Count; i++) { Assert.Equal((string)arr[i], NineLines.Text(lang, kv.Key, i), lang + "/" + kv.Key + i); n++; }
                    Assert.True(NineLines.Text(lang, kv.Key, arr.Count) == null, "fazla söz yok");
                }
            }
            Assert.Equal(34, n, "34 söz");
            Assert.Equal(NineLines.Text("de", "win", 0), NineLines.Text("en", "win", 0), "diğer diller İngilizce");
            var c = new GameConfig();
            Assert.False(c.NineVoiceOn, "varsayılan kapalı (ses kaldırıldı)");
            c.Apply("{\"nine_voice\":false,\"nine_voice_max\":3}");
            Assert.False(c.NineVoiceOn, "uzaktan kapanır");
            Assert.Equal(3, c.NineVoiceMaxPerSession);
        }
    }
}
