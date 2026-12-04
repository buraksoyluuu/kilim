using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>
    /// Motif güçleri: art arda tam eşleşme zinciri (varsayılan 3) bir motif taşı kazandırır. Taşın türü zinciri tamamlayan
    /// parçanın renginden gelir; işe yaramayacaksa (düğüm/güve yoksa) Su Yolu'na döner. Oyuncu taşı istediği an kullanır.
    /// </summary>
    public enum MotifPower
    {
        /// <summary>Koçboynuzu (güç): tahtadaki tüm düğümleri çözer, tüm güveleri kovar.</summary>
        Kocboynuzu,
        /// <summary>Nazarlık (koruma): güve söküklerini onarır, güveleri birkaç tur uyutur.</summary>
        Nazarlik,
        /// <summary>Su Yolu (bereketli akış): deseni birkaç hamle boyunca tahtada aydınlatır.</summary>
        SuYolu,
        /// <summary>Bereket: bölüm sonunda kazanılan coin'e yüzde bonus.</summary>
        Bereket,
    }

    public static class MotifRules
    {
        /// <summary>Aynı anda elde tutulabilecek en çok taş.</summary>
        public const int MaxHeld = 2;
        /// <summary>Nazarlık güveleri kaç güve turu uyutur.</summary>
        public const int NazarSleepTurns = 2;

        /// <summary>Renk → motif: kırmızı koçboynuzu, lacivert nazarlık, sarı bereket (başak), yeşil/mor su yolu.</summary>
        public static MotifPower FromColor(string color)
        {
            switch (color)
            {
                case "K": return MotifPower.Kocboynuzu;
                case "L": return MotifPower.Nazarlik;
                case "S": return MotifPower.Bereket;
                default: return MotifPower.SuYolu;
            }
        }

        /// <summary>Taş tahtada işe yaramayacaksa (koçboynuzu: düğüm/güve yok; nazarlık: güve/sökük yok) Su Yolu verilir.</summary>
        public static MotifPower Effective(MotifPower p, int knots, int moths, int eaten)
        {
            if (p == MotifPower.Kocboynuzu && knots == 0 && moths == 0) return MotifPower.SuYolu;
            if (p == MotifPower.Nazarlik && moths == 0 && eaten == 0) return MotifPower.SuYolu;
            return p;
        }
    }

    /// <summary>Tahtadaki güve. Her zaman BOŞ bir hücrenin üstündedir; o hücreye parça konunca yakalanır.</summary>
    public sealed class Moth
    {
        public Cell At { get; internal set; }
        /// <summary>Nazarlık sonrası kalan uyku turu (uyurken yemez ve gezmez).</summary>
        public int Sleep { get; internal set; }
        /// <summary>Kaçacak boş komşusu kalmadı (kapana kısıldı); hâlâ yiyebilir, üstüne parça konunca yakalanır.</summary>
        public bool Trapped { get; internal set; }
        internal Moth(Cell at) { At = at; }
    }

    /// <summary>Bir güve turunun sonucu (arayüz animasyonu için).</summary>
    public readonly struct MothStep
    {
        public readonly Cell From, To;
        public readonly Cell? Ate;
        public readonly bool Slept;
        public MothStep(Cell from, Cell to, Cell? ate, bool slept) { From = from; To = to; Ate = ate; Slept = slept; }
    }

    /// <summary>
    /// Güve tehdidi (51+): güve boş bir hücrede durur, yerleşimi engellemez. Her N yerleşimde bir (varsayılan 3)
    /// yanındaki desene uyan dokunmuş hücreyi yer (sökük: eşleşme düşer) ve dokunmuş desene doğru bir boş hücre ilerler.
    /// Üstüne parça konursa yakalanır. Çözülebilirlik bozulmaz: güve hiçbir hücreyi kapatmaz, parça kaldırmaz.
    /// </summary>
    public static class Moths
    {
        /// <summary>Bölümdeki güve sayısı: başlangıç bölümünden itibaren 1, 111+ ve usta bölümünde +1 (en çok 2; küçük tahtada 1).</summary>
        public static int Count(LevelData level, GameConfig cfg)
        {
            if (!cfg.MothOn || level.Id < cfg.MothFromLevel) return 0;
            int n = 1 + (level.Id >= cfg.MothFromLevel + 60 ? 1 : 0) + (level.Boss ? 1 : 0);
            if (level.Size <= 5) n = 1;
            return Math.Min(n, 2);
        }

        /// <summary>
        /// Başlangıç hücreleri (deterministik): kayıtlı çözümde ikinci yarıda dokunan, düğüm olmayan hücreler;
        /// güveler birbirine komşu olmaz. Böylece ilk hamlelerde yakalanmaz, oyuncunun planlaması gerekir.
        /// </summary>
        public static List<Cell> SelectStart(LevelData level, int count, IEnumerable<Cell> knots)
        {
            var picked = new List<Cell>();
            if (count <= 0 || level.Solution == null || level.Solution.Count < 2) return picked;
            var knotSet = new HashSet<Cell>(knots ?? Enumerable.Empty<Cell>());
            int half = level.Solution.Count / 2;
            var cand = new List<Cell>();
            for (int i = half; i < level.Solution.Count; i++)
                foreach (var c in level.Solution[i].Cells)
                    if (!knotSet.Contains(c)) cand.Add(c);
            cand.Sort((a, b) => Hash(level.Id, a).CompareTo(Hash(level.Id, b)));
            foreach (var c in cand)
            {
                if (picked.Count >= count) break;
                if (picked.Any(p => Math.Abs(p.Row - c.Row) + Math.Abs(p.Col - c.Col) <= 1)) continue;
                picked.Add(c);
            }
            return picked;
        }

        internal static int Hash(int id, Cell c)
        {
            unchecked
            {
                int h = id * 19349663 ^ c.Row * 73856093 ^ c.Col * 83492791 ^ 0x2545F491;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h;
            }
        }
    }
}
