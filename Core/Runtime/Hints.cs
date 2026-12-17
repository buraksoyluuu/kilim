using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>İpucu: hangi tepsi yuvasındaki parça hangi hücrelere.</summary>
    public sealed class NextMove
    {
        public int Slot;
        public IReadOnlyList<Cell> Cells;
    }

    /// <summary>Tahtadaki desen ipucunun gücü.</summary>
    public enum HintLevel
    {
        /// <summary>Boş hücre motif rengiyle boyalı + şekil işareti (öğrenme bölümleri, Kolay mod).</summary>
        Full,
        /// <summary>Yalnızca soluk şekil işareti; renk desen kartından okunur.</summary>
        Glyph,
        /// <summary>Tahta boş; desen yalnızca üstteki desen kartında görünür (ezberle ve dokuy).</summary>
        None,
    }

    /// <summary>
    /// Zorluk eğrisi (oyuncu geri bildirimi: ipuçları tahtada kalınca yerleştirme mekanikleşiyor).
    /// İpucu kademeli azalır; Kolay mod ve Günün Deseni her zaman tam ipucu gösterir. Yıldız kuralı değişmez.
    /// </summary>
    public static class HintPolicy
    {
        public const int GlyphFrom = 16;
        public const int NoneFrom = 31;

        public static HintLevel For(int levelId, bool easyMode, bool daily)
        {
            if (easyMode || daily || levelId < GlyphFrom) return HintLevel.Full;
            return levelId < NoneFrom ? HintLevel.Glyph : HintLevel.None;
        }

        /// <summary>
        /// Uzman tarz: tahtadaki iz Dengeli'den bir kademe azdır (tam iz yerine yalnız şekil, şekil yerine boş tahta);
        /// eğitim bölümlerinde (≤ tutorialLast) herkesle aynıdır. Eskiden eğitim biter bitmez (5. bölüm) tahta tamamen
        /// boşalıyordu: Uzman'ı erken seçen oyuncu rengi göremeden oynuyor, üst üste kaybediyordu (17.12 videosu).
        /// </summary>
        public static HintLevel For(int levelId, bool easyMode, bool daily, bool master, int tutorialLast)
        {
            var h = For(levelId, easyMode, daily);
            if (!master || easyMode || daily || levelId <= tutorialLast) return h;
            return h == HintLevel.Full ? HintLevel.Glyph : HintLevel.None;
        }

        /// <summary>Çözümden, tepside duran ve hücreleri hâlâ boş olan ilk adım (oyuncu saptıysa null → geri al önerilir).</summary>
        /// <summary>
        /// En az geri alma: tamamlanabilir bir dizilime ulaşana kadar son hamleleri tek tek geri alır
        /// (eskiden kayıtlı çözüme dönene kadar doğru hamleler de gidiyordu).
        /// </summary>
        public static int RewindUntilSolvable(LevelData level, GameSession s, long totalMs = 2500, long callMs = 400)
        {
            // Büyük tahtada kısa bütçe "bilinmiyor" deyip her şeyi geri saldırıyordu (Bölüm 110: %7'ye dönüş).
            // Şimdi: geniş bütçeyle en az geri alma; toplam süre sınırı aşılırsa kayıtlı çözüme dönülür.
            // Dolu ama deseni tutmayan tahta: "tamamlanabilir" sayılır ama çözüm değildir → kayıtlı çözüme dön
            if (s.Board.IsFull) return s.RewindToSolutionPath();
            int n = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!s.IsOnSolutionPath() && clock.ElapsedMilliseconds < totalMs)
            {
                if (HintSolver.Solvable(level, s, 250000, callMs) == true) return n;
                if (!s.RewindOne()) break;   // araya Değiştir/Tek İlmek girmiş olsa da geri sarar (eskiden orada kalıyor, yol gösterilemiyordu)
                n++;
            }
            if (HintSolver.Find(level, s, HintSolver.DefaultBudget, callMs == 0 ? 0 : 120) == null) n += s.RewindToSolutionPath();
            return n;
        }

        /// <summary>
        /// "Yol göster" ön izlemesi: <see cref="RewindUntilSolvable"/> çağrılsa kaç hamle geri alınırdı. Oturuma dokunmaz;
        /// oyuncu coin harcamadan önce kaç hamlesinin gideceğini görür. Dönen sayı <see cref="Rewind"/> ile uygulanır
        /// (çözücü ikinci kez çalışmaz, sonuç ön izlemeyle aynı olur).
        /// </summary>
        public static int PreviewRewind(LevelData level, GameSession s, long totalMs = 2500, long callMs = 400)
        {
            int h = s.HistoryCount;
            GameSession.View V(int k) => s.ViewAfterUndo(k);
            int ToPath(int from)
            {
                int k = from;
                while (k < h) { var v = V(k); if (v == null || v.OnPath) break; k++; }
                return k;
            }
            if (s.State == SessionState.Won) return 0;
            if (s.Board.IsFull) return ToPath(0);
            int n = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < totalMs)
            {
                var v = V(n);
                if (v == null || v.OnPath) break;
                // Kayıp durumundaki oturum (n = 0) "tamamlanabilir" sayılmaz: en az bir hamle geri alınır (RewindUntilSolvable ile aynı)
                if ((n > 0 || s.State == SessionState.Playing) && HintSolver.Solvable(level, v, 250000, callMs) == true) return n;
                if (n >= h || V(n + 1) == null) break;
                n++;
            }
            var end = V(n);
            if (end != null && HintSolver.Find(level, end, HintSolver.DefaultBudget, callMs == 0 ? 0 : 120) == null) n = ToPath(n);
            return n;
        }

        /// <summary>
        /// Kurtarma ("Nine yol göstersin"): oyunun yeniden BİTİRİLEBİLİR olması için en az kaç hamle geri alınmalı ve oradan
        /// bitişe hangi hamlelerle gidilir. Sırayla denenir: kayıtlı çözüm yolu, desene tam uyan bitiş, son olarak renge
        /// uymayan parçalar yerinde kalarak tahtanın dolması (bitişte desen eşiği <see cref="GameSession.MinMatchToWin"/>
        /// tutmalı). Oturuma dokunmaz: oyuncu coin harcamadan önce kaç hamlesinin gideceğini görür. Sonuç
        /// <see cref="Rewind"/> ile uygulanır; arayüz planı adım adım gösterir (<see cref="Rescue.Next"/>).
        /// Süre biterse kayıtlı çözüm yoluna dönülür (her zaman bitirilebilir).
        /// </summary>
        /// <summary>Kurtarma aramasının denendiği en çok geri alma sayısı.</summary>
        public const int RescueWindow = 6;

        public static Rescue PlanRescue(LevelData level, GameSession s, long totalMs = 1500, long strictMs = 300, long anyMs = 100)
        {
            if (s.State == SessionState.Won) return null;
            int h = s.HistoryCount, need = s.MinMatchToWin;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            List<PlanStep> Stored(GameSession.View v)
            {
                // Kayıtlı çözümün henüz konmamış adımları, çözüm sırasıyla (yoldayken bu sıra her zaman oynanabilir)
                var steps = new List<PlanStep>();
                if (level.Solution == null) return steps;
                foreach (var st in level.Solution)
                    if (st.Cells.All(c => !v.Occ[c.Row, c.Col])) steps.Add(new PlanStep { QueueIndex = st.QueueIndex, Cells = st.Cells });
                return steps;
            }
            for (int n = 0; n <= h; n++)
            {
                var v = s.ViewAfterUndo(n);
                if (v == null) break;   // daha geriye alınamıyor (iki ek yuva dolu)
                bool live = n > 0 || s.State == SessionState.Playing;   // kayıp durumunda en az bir hamle geri alınır
                if (live && v.Free > 0)
                {
                    if (v.OnPath && level.Solution != null && level.Solution.Count > 0) return new Rescue { Undo = n, Plan = Stored(v), Exact = true };
                    if (v.Match + v.Free >= need)
                    {
                        var strict = HintSolver.Plan(level, v, false, 0, 250000, strictMs);
                        if (strict != null) return new Rescue { Undo = n, Plan = strict, Exact = true };
                    }
                    // Kurtarma araması yalnızca son birkaç hamle için: orada hem değerli (tahta yerinde kalır) hem ucuzdur
                    // (az parça kalmıştır). Daha geride arama pahalılaşır; orada katı arama / kayıtlı yol yeterlidir.
                    if (n <= RescueWindow)
                    {
                        var any = HintSolver.Plan(level, v, true, need, 60000, anyMs);
                        if (any != null) return new Rescue { Undo = n, Plan = any, Exact = false };
                    }
                }
                if (clock.ElapsedMilliseconds > totalMs)
                {
                    for (int k = System.Math.Max(n, 1); k <= h; k++)
                    {
                        var w = s.ViewAfterUndo(k);
                        if (w == null) break;
                        if (w.OnPath && w.Free > 0) return new Rescue { Undo = k, Plan = Stored(w), Exact = true };
                    }
                    break;
                }
            }
            return null;
        }

        /// <summary>Kurtarma planı: geri alınacak hamle sayısı + bitişe giden hamleler.</summary>
        public sealed class Rescue
        {
            public int Undo;
            public List<PlanStep> Plan;
            /// <summary>Plan desene tam uyuyor (3 yıldız mümkün); false ise bazı parçalar renge uymadan yerleşir.</summary>
            public bool Exact;

            /// <summary>
            /// Sıradaki plan adımı: parçası tezgâhta olan, hücreleri boş ve düğümsüz ilk adım. Oyuncu planın dışına çıktıysa
            /// (plandaki bir hücreyi başka parçayla kapattıysa) null: plan artık geçersizdir.
            /// </summary>
            public NextMove Next(GameSession s)
            {
                if (Plan == null || s.State != SessionState.Playing) return null;
                if (!StillValid(s)) return null;
                foreach (var st in Plan)
                {
                    bool placed = st.Cells.All(c => s.Board.OwnerAt(c.Row, c.Col) != Board.Empty);
                    if (placed) continue;
                    for (int i = 0; i < GameSession.TraySlots; i++)
                    {
                        var p = s.Tray[i];
                        if (p == null || p.QueueIndex != st.QueueIndex) continue;
                        if (st.Cells.All(c => s.Board.IsFree(c.Row, c.Col))) return new NextMove { Slot = i, Cells = st.Cells };
                    }
                }
                return null;
            }

            /// <summary>Tahtadaki her yerleşim planla uyumlu mu (oyuncu planı izliyor mu). Uyumsuzsa plan yeniden kurulmalı.</summary>
            public bool StillValid(GameSession s)
            {
                if (Plan == null) return false;
                foreach (var st in Plan)
                {
                    int filled = st.Cells.Count(c => s.Board.OwnerAt(c.Row, c.Col) != Board.Empty);
                    if (filled != 0 && filled != st.Cells.Count) return false;
                    if (filled == 0) continue;
                    // Adımın hücrelerini plandaki parça kapatmış olmalı (aynı şekilli başka parça kapattıysa plan bozulmuştur)
                    if (st.Cells.Any(c => s.PieceAt(c.Row, c.Col) != st.QueueIndex)) return false;
                }
                return true;
            }
        }

        /// <summary>Son <paramref name="n"/> yerleşimi geri alır (ön izlemenin uygulaması). Kaç hamle geri alındığını döner.</summary>
        public static int Rewind(GameSession s, int n)
        {
            int done = 0;
            while (done < n && s.RewindOne()) done++;
            return done;
        }

        /// <summary>
        /// Çıkmaz koruması: dizilimin tamamlanabildiği kanıtlanamıyorsa (kesin çıkmaz ya da bütçe yetmedi) tamamlanabilir
        /// olduğu kanıtlanan hâle dönene kadar son hamleleri geri alır. Kaç hamle geri alındığını döner (0 = sorun yok ya da bilinmiyor).
        /// </summary>
        public static int RewindDeadEnd(LevelData level, GameSession s, int maxSteps = 12)
        {
            int n = 0;
            while (n < maxSteps && HintSolver.Solvable(level, s) != true && s.Undo()) n++;
            return n;
        }

        public static NextMove NextMove(LevelData level, GameSession s)
        {
            // Önce mevcut dizilimden çöz: oyuncu kayıtlı çözümden farklı ama doğru ilerliyorsa parçaları geri alınmaz.
            var live = HintSolver.Find(level, s);
            if (live != null) return live;
            if (!s.IsOnSolutionPath()) return null;   // bu dizilimle tamamlanamıyor: arayüz "geri alıp göstereyim mi?" sorar
            if (level.Solution == null) return null;
            foreach (var step in level.Solution)
            {
                int slot = -1;
                for (int i = 0; i < GameSession.TraySlots; i++)
                    if (s.Tray[i] != null && s.Tray[i].QueueIndex == step.QueueIndex) { slot = i; break; }
                if (slot < 0) continue;
                if (step.Cells.All(c => s.Board.OwnerAt(c.Row, c.Col) == Board.Empty)) return new NextMove { Slot = slot, Cells = step.Cells };
            }
            return null;
        }
    }
}
