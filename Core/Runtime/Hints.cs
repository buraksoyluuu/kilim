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

        /// <summary>Çözümden, tepside duran ve hücreleri hâlâ boş olan ilk adım (oyuncu saptıysa null → geri al önerilir).</summary>
        /// <summary>
        /// En az geri alma: tamamlanabilir bir dizilime ulaşana kadar son hamleleri tek tek geri alır
        /// (eskiden kayıtlı çözüme dönene kadar doğru hamleler de gidiyordu).
        /// </summary>
        public static int RewindUntilSolvable(LevelData level, GameSession s)
        {
            // Büyük tahtada kısa bütçe "bilinmiyor" deyip her şeyi geri saldırıyordu (Bölüm 110: %7'ye dönüş).
            // Şimdi: geniş bütçeyle en az geri alma; toplam süre sınırı aşılırsa kayıtlı çözüme dönülür.
            // Dolu ama deseni tutmayan tahta: "tamamlanabilir" sayılır ama çözüm değildir → kayıtlı çözüme dön
            if (s.Board.IsFull) return s.RewindToSolutionPath();
            int n = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!s.IsOnSolutionPath() && clock.ElapsedMilliseconds < 2500)
            {
                if (HintSolver.Solvable(level, s, 250000, 400) == true) return n;
                if (!s.Undo()) break;
                n++;
            }
            if (HintSolver.Find(level, s) == null) n += s.RewindToSolutionPath();
            return n;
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
