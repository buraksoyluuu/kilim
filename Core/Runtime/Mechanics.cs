using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>Dokumacı rütbesi: bölüm numarasına göre aşama ve o aşamada açılan kurallar.</summary>
    public sealed class Rank
    {
        public int Index;          // 0 Çaylak, 1 Kalfa, 2 Usta, 3 Üstat, 4 Pir
        public string Name;
        public int FromLevel;
        /// <summary>Tahtadaki düğüm (kilitli) karo sayısı; komşusuna parça konunca çözülür.</summary>
        public int Knots;
        /// <summary>Zincir: art arda 3 tam eşleşmeli yerleşim, bir sonraki hamle için deseni tahtada aydınlatır.</summary>
        public bool ChainLight;
        public string Intro;
    }

    /// <summary>
    /// 40. bölüm sonrası derinlik (veri bölüm dosyalarına dokunmadan, bölüm numarasından türetilir):
    /// rütbe tablosu + düğüm karoların çözümü bozmayacak biçimde seçilmesi.
    /// </summary>
    /// <summary>
    /// Bölüm süresi: parça sayısı × parça başı saniye (zorluk aşamasına göre artar), usta bölümü ×1.25, her düğüm +3 sn,
    /// kolay mod ×1.5; 5 saniyeye yuvarlanır, en az 10 sn. Örn. 1–2. bölüm 10 sn, 30. bölüm 45 sn.
    /// Süre oyuncunun ilk dokunuşunda başlar; günlük desende süre yoktur.
    /// </summary>
    public static class LevelTimer
    {
        public static double PerPiece(int levelId) =>
            levelId <= 5 ? 2.5 : levelId <= 15 ? 3.0 : levelId <= 30 ? 3.5 : levelId <= 60 ? 4.0 : levelId <= 100 ? 4.5 : 5.0;

        public static int Seconds(LevelData level, int knots, bool easyMode, double mult = 1.0)
        {
            double t = level.Queue.Count * PerPiece(level.Id);
            if (level.Boss) t *= 1.25;
            t += knots * 3;
            if (easyMode) t *= 1.5;
            t *= mult;
            int r = (int)(Math.Round(t / 5.0, MidpointRounding.ToEven) * 5);
            return Math.Max(10, r);
        }
    }

    public static class Mechanics
    {
        /// <summary>Rütbe merdiveni (Çaylak → Efsane). Mekanik eşikleri: düğüm 41'de (Usta), 81'de 2, 121'de 3.</summary>
        public static readonly Rank[] Ranks =
        {
            new Rank { Index = 0, Name = "Çaylak",   FromLevel = 1,   Knots = 0, ChainLight = false, Intro = "" },
            new Rank { Index = 1, Name = "Çırak",    FromLevel = 11,  Knots = 0, ChainLight = false, Intro = "Desenler çoğalıyor. Takılırsan Nine son hamleni geri alır." },
            new Rank { Index = 2, Name = "Kalfa",    FromLevel = 21,  Knots = 0, ChainLight = false, Intro = "Süreli bölümler başlıyor; süre ilk dokunuşta başlar. Tahtada daha az ipucu var." },
            new Rank { Index = 3, Name = "Usta",     FromLevel = 41,  Knots = 1, ChainLight = true,
                       Intro = "Düğümlü karolar geldi: komşusuna parça koyunca çözülür. Art arda 3 tam eşleşme deseni bir hamleliğine aydınlatır." },
            new Rank { Index = 4, Name = "Baş Usta", FromLevel = 61,  Knots = 1, ChainLight = true,  Intro = "Düğümler sıklaşıyor; zinciri korumaya çalış." },
            new Rank { Index = 5, Name = "Üstat",    FromLevel = 81,  Knots = 2, ChainLight = true,  Intro = "Daha çok düğüm: hangi komşuyu önce dokuyacağını planla." },
            new Rank { Index = 6, Name = "Pir",      FromLevel = 121, Knots = 3, ChainLight = true,  Intro = "Pir dokumacı: düğümler çoğaldı, zinciri koru." },
            new Rank { Index = 7, Name = "Efsane",   FromLevel = 151, Knots = 3, ChainLight = true,  Intro = "Köyün efsane dokumacısısın. Son desenler en zorları." },
        };

        public static Rank RankOf(int levelId)
        {
            var r = Ranks[0];
            foreach (var k in Ranks) if (levelId >= k.FromLevel) r = k;
            return r;
        }

        /// <summary>Bu bölümde bir rütbe ilk kez mi başlıyor (tanıtım gösterilir).</summary>
        public static bool IsRankStart(int levelId) => Ranks.Any(r => r.FromLevel == levelId && r.Index > 0);

        /// <summary>Bölüm için düğüm sayısı: rütbe + 61. bölümden sonra her 20 bölümde 1 artar, usta bölümünde +1; küçük tahtada en çok 1.</summary>
        public static int KnotCount(LevelData level)
        {
            var rank = RankOf(level.Id);
            if (rank.Knots == 0 && level.Tier != LevelTier.Extreme && level.Tier != LevelTier.Ultra) return 0;
            int n = rank.Knots + (level.Id >= 61 && level.Id < 81 ? 1 : 0) + (level.Boss ? 1 : 0)
                  + (level.Tier == LevelTier.Ultra ? 2 : level.Tier == LevelTier.Extreme ? 1 : 0);   // ekstra/ultra: daha çok düğüm
            if (level.Size <= 4) n = Math.Min(n, 1);
            else if (level.Size == 5) n = Math.Min(n, 2);
            return Math.Min(n, 4);
        }

        /// <summary>
        /// Düğüm seçimi (deterministik): çözüm sırasında kendisinden ÖNCE bir komşusu dokunan hücreler adaydır —
        /// böylece kayıtlı çözüm her zaman oynanabilir kalır. Düğümler birbirine komşu olmaz.
        /// Çözüm verisi yoksa düğüm yok.
        /// </summary>
        public static List<Cell> SelectKnots(LevelData level, int count)
        {
            var picked = new List<Cell>();
            if (count <= 0 || level.Solution == null || level.Solution.Count == 0) return picked;
            var step = new Dictionary<Cell, int>();
            for (int i = 0; i < level.Solution.Count; i++)
                foreach (var c in level.Solution[i].Cells) step[c] = i;
            var cand = new List<Cell>();
            foreach (var kv in step)
            {
                var c = kv.Key;
                if (kv.Value == 0) continue;
                bool ok = false;
                foreach (var n in Neighbors(c))
                    if (step.TryGetValue(n, out int ns) && ns < kv.Value) { ok = true; break; }
                if (ok) cand.Add(c);
            }
            // Bölüme göre karışık ama tekrarlanabilir sıra
            cand.Sort((a, b) => Hash(level.Id, a).CompareTo(Hash(level.Id, b)));
            foreach (var c in cand)
            {
                if (picked.Count >= count) break;
                if (picked.Any(p => Math.Abs(p.Row - c.Row) + Math.Abs(p.Col - c.Col) <= 1)) continue;
                picked.Add(c);
            }
            return picked;
        }

        public static IEnumerable<Cell> Neighbors(Cell c)
        {
            yield return new Cell(c.Row - 1, c.Col);
            yield return new Cell(c.Row + 1, c.Col);
            yield return new Cell(c.Row, c.Col - 1);
            yield return new Cell(c.Row, c.Col + 1);
        }

        private static int Hash(int id, Cell c)
        {
            unchecked
            {
                int h = id * 73856093 ^ c.Row * 19349663 ^ c.Col * 83492791;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h;
            }
        }
    }
}
