using System;
using System.Collections.Generic;

namespace Kilim.Core
{
    /// <summary>Zorlanma kaynakları (puan +1). Kayıp, yeniden başlatma, tıkanma sökmesi, uzun bekleme, yarıda çıkma.</summary>
    public enum StruggleReason { Fail, Restart, Stuck, Idle, Quit }

    /// <summary>
    /// Uyarlanır yardım (DDA). Her bölüm için bir zorlanma puanı tutulur; kaybetmek tek sinyal değildir (Sakin tarzda
    /// kayıp yok ama tıkanma, yeniden başlatma, uzun bekleme ve yarıda çıkma vardır). Kademeler:
    ///  1 sessiz yardım (süre +%, bir bağış fazla, ilk hamle hafifçe gösterilir) — oyuncu fark etmez;
    ///  2 Nine yardım eder (sıradaki hamle Nine'nin sözüyle gösterilir, tıkanınca otomatik) — pencere yok;
    ///  3 seçenek (ücretsiz ipucu / Sakin tarz / deseni atla) — bölüm başına bir kez.
    /// Zor bir bölüm 3+ denemede geçilirse sonraki bölüm "nefes bölümü"dür (kademe 1).
    /// Hızlı oyuncu: ilk denemede, ipucusuz, 3 yıldız ve hedef sürenin yarısından kısa → hız serisi; seri dolunca Uzman
    /// önerisi, reddedene bir süre sorulmaz; Dengeli oynayan hızlıya hız görevi (+coin) verilir.
    /// </summary>
    public static class Assist
    {
        public static int Score(PlayerProfile p, int levelId) => p.StruggleByLevel.TryGetValue(levelId, out var s) ? s : 0;

        /// <summary>Bölüme uygulanacak yardım kademesi (0–3). Uzman tarzda ve günlük desende yardım yok.</summary>
        public static int Level(PlayerProfile p, GameConfig c, int levelId)
        {
            if (!c.AssistOn || p.MasterMode) return 0;
            int s = Score(p, levelId);
            int lv = s >= c.AssistT3 ? 3 : s >= c.AssistT2 ? 2 : s >= c.AssistT1 ? 1 : 0;
            if (lv == 0 && p.BreatherLevel == levelId) lv = 1;
            return lv;
        }

        /// <summary>Puan ekler; yeni kademeyi döner (UI kademe geçişinde Nine'yi konuşturur / seçenek sunar).</summary>
        public static int Add(PlayerProfile p, GameConfig c, int levelId, StruggleReason why)
        {
            p.StruggleByLevel[levelId] = Score(p, levelId) + 1;
            return Level(p, c, levelId);
        }

        /// <summary>Kademe 3 seçenekleri bu bölümde sunulmalı mı (bir kez).</summary>
        public static bool ShouldOffer(PlayerProfile p, GameConfig c, int levelId) =>
            Level(p, c, levelId) >= 3 && !p.ChurnOffered.Contains(levelId);

        /// <summary>Süre çarpanı (kademe ≥1 → +AssistTimePct).</summary>
        public static double TimeMult(PlayerProfile p, GameConfig c, int levelId) =>
            Level(p, c, levelId) >= 1 ? 1 + c.AssistTimePct / 100.0 : 1.0;

        /// <summary>Kazanınca: puan sıfırlanır; çok denemeli zafer sonrası nefes bölümü; hız serisi güncellenir.</summary>
        public static void OnWin(PlayerProfile p, GameConfig c, int levelId, int attempt, int durationS, int targetS, int stars, bool usedHelp, bool replay)
        {
            p.StruggleByLevel.Remove(levelId);
            if (p.BreatherLevel == levelId) p.BreatherLevel = 0;
            if (replay) return;
            if (attempt >= c.BreatherAttempts) p.BreatherLevel = levelId + 1;
            bool fast = attempt <= 1 && stars >= 3 && !usedHelp && targetS > 0 && durationS * 100 <= targetS * c.FastRatioPct;
            p.FastWins = fast ? p.FastWins + 1 : 0;
        }

        /// <summary>Uzman önerisi zamanı mı: Dengeli tarz, (3★ serisi ya da hız serisi) ve son reddin üstünden yeterli bölüm geçti.</summary>
        public static bool MasterOfferDue(PlayerProfile p, GameConfig c, int threeStarStreakNeeded)
        {
            if (PlayStyles.Of(p) != PlayStyle.Balanced) return false;
            // 17.12: oyuncu temelleri, süreyi ve güçlendiricileri tanımadan Uzman sorulmaz (videoda 7. bölümde geliyordu)
            if (p.CurrentLevel <= c.MasterOfferFromLevel) return false;
            if (p.MasterOffered && p.MasterNextOfferLevel == 0) p.MasterNextOfferLevel = p.CurrentLevel + c.MasterReofferGap;   // eski kayıt
            if (p.CurrentLevel < p.MasterNextOfferLevel) return false;
            return p.ThreeStarStreak >= threeStarStreakNeeded || p.FastWins >= c.FastStreak;
        }

        public static void MasterOffered(PlayerProfile p, GameConfig c)
        {
            p.MasterOffered = true;
            p.MasterNextOfferLevel = p.CurrentLevel + c.MasterReofferGap;
        }

        /// <summary>Hız görevi süresi (sn); 0 = görev yok. Dengeli tarzda hız serisi olan oyuncuya.</summary>
        public static int ChallengeSeconds(PlayerProfile p, GameConfig c, int targetS, bool daily)
        {
            if (!c.ChallengeOn || daily || p.MasterMode || PlayStyles.Of(p) != PlayStyle.Balanced || targetS <= 0) return 0;
            if (p.FastWins < c.ChallengeFromFast) return 0;
            return Math.Max(10, targetS * c.ChallengeRatioPct / 100 / 5 * 5);
        }

        /// <summary>Deseni atla: bölüm geçilmiş sayılır (yıldız/ödül yok). Günde bir ücretsiz; fazlası ödüllü reklamla.</summary>
        public static bool Skip(PlayerProfile p, int levelId)
        {
            if (levelId < p.CurrentLevel) return false;
            p.SkippedLevels.Add(levelId);
            p.StruggleByLevel.Remove(levelId);
            p.FailsByLevel.Remove(levelId);
            p.CurrentLevel = levelId + 1;
            p.MaxLevelReached = Math.Max(p.MaxLevelReached, p.CurrentLevel);
            p.BreatherLevel = levelId + 1;
            return true;
        }

        public static bool FreeSkipAvailable(PlayerProfile p, DateTime nowLocal) => p.SkipDay != nowLocal.ToString("yyyy-MM-dd");
        public static void UseFreeSkip(PlayerProfile p, DateTime nowLocal) => p.SkipDay = nowLocal.ToString("yyyy-MM-dd");
    }
}
