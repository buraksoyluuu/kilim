using System;

namespace Kilim.Core
{
    /// <summary>
    /// Mağaza puanlaması (0.6.0). Kurallar (Apple 5.6.1 + Google In-App Review): ön soru YOK ("Sevdin mi?" ya da
    /// "5 yıldız verir misin?" yasak), doğrudan sistem penceresi; düğmeyle tetiklenmez (kota dolunca boş kalır),
    /// mutlu anda (oda bitince / sıralamada yükselince), oyunu tanımış oyuncuya, seyrek.
    /// Uzak ayar: review_on, review_from_level, review_gap_days.
    /// </summary>
    public static class ReviewPolicy
    {
        public static bool Due(PlayerProfile p, GameConfig c, DateTime utcNow, string today)
        {
            if (!c.ReviewOn || p == null) return false;
            if (p.CurrentLevel <= c.ReviewFromLevel) return false;
            // En az iki farklı gün oynamış olsun (kurulum günü dışında bir gün)
            if (string.IsNullOrEmpty(p.InstallDay) || p.InstallDay == today) return false;
            if (p.ReviewAskedMs > 0 && utcNow - Data.FromMs(p.ReviewAskedMs) < TimeSpan.FromDays(c.ReviewGapDays)) return false;
            return true;
        }

        public static void MarkAsked(PlayerProfile p, DateTime utcNow) { p.ReviewAskedMs = Data.ToMs(utcNow); p.ReviewAskCount++; }
    }
}
