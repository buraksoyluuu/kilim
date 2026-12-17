using System;

namespace Kilim.Core
{
    public enum InterstitialBlock
    {
        None, NoAds, FirstSession, BeforeLevel, AfterFail, RecentPurchase, LevelGap, TimeGap, Tutorial, Blocked, AfterRewarded,
    }

    /// <summary>Reklam kuralları (Spec 2 §3, Spec 3 §3). Saf karar; SDK çağrısı Unity katmanında.</summary>
    public sealed class AdPolicy
    {
        private readonly GameConfig _cfg;
        private readonly IClock _clock;

        public AdPolicy(GameConfig cfg, IClock clock) { _cfg = cfg; _clock = clock; }

        /// <summary>
        /// Reklam kapısı: oyuncunun geçeceği bölüm (CurrentLevel) için en son reklam kapısı. Kapılar 6, 9, 12, 15…
        /// (InterFromLevel + k·InterEveryLevels). 1–5 reklamsız. Kapı yoksa 0.
        /// </summary>
        public int GateFor(int nextLevel)
        {
            if (nextLevel < _cfg.InterFromLevel) return 0;
            int every = Math.Max(1, _cfg.InterEveryLevels);
            return _cfg.InterFromLevel + (nextLevel - _cfg.InterFromLevel) / every * every;
        }

        /// <summary>
        /// Kazandın ekranından çıkarken (sonraki bölüm / tekrar / ana menü) tam ekran reklam gösterilsin mi.
        /// Kural: "Reklamsız" satın almayan oyuncuya, 6. bölüme geçmeden önce, sonra her 3 bölümde bir (9, 12, 15…)
        /// bir reklam. Her kapı bir kez gösterilir (tekrar oynanan bölümler ek reklam tetiklemez); reklam yüklenemezse
        /// kapı açık kalır ve sonraki çıkışta gösterilir. Kayıptan sonra ve 13 yaş altı / yaşı bilinmeyen profilde asla.
        /// </summary>
        public InterstitialBlock CanShowInterstitial(PlayerProfile p, int levelJustWon, bool cameFromFail)
        {
            if (p.Age == AgeBand.Blocked || p.Age == AgeBand.Unknown) return InterstitialBlock.Blocked;
            if (cameFromFail) return InterstitialBlock.AfterFail;
            if (p.IsNoAdsActive(_clock.UtcNow)) return InterstitialBlock.NoAds;
            int gate = GateFor(p.CurrentLevel);
            if (gate == 0) return InterstitialBlock.BeforeLevel;
            if (gate <= p.LastAdGate) return InterstitialBlock.LevelGap;
            if (_cfg.InterNoAfterPurchaseHours > 0 && p.LastPurchaseMs > 0 &&
                _clock.UtcNow - Data.FromMs(p.LastPurchaseMs) < TimeSpan.FromHours(_cfg.InterNoAfterPurchaseHours))
                return InterstitialBlock.RecentPurchase;
            // Ödüllü reklam izlendiyse bu kapı atlanır (OnInterstitialSkipped kapıyı kapatır).
            if (_cfg.RewardedSkipsNextInterstitial && p.SkipNextInterstitial) return InterstitialBlock.AfterRewarded;
            // Gönüllü reklam izleyen oyuncuya hemen ardından zorunlu reklam gösterme (kapı açık kalır, sonra gösterilir).
            if (_cfg.InterAfterRewardedSeconds > 0 && p.LastRewardedMs > 0 &&
                _clock.UtcNow - Data.FromMs(p.LastRewardedMs) < TimeSpan.FromSeconds(_cfg.InterAfterRewardedSeconds))
                return InterstitialBlock.TimeGap;
            if (_cfg.InterGapSeconds > 0 && p.LastInterstitialMs > 0 &&
                _clock.UtcNow - Data.FromMs(p.LastInterstitialMs) < TimeSpan.FromSeconds(_cfg.InterGapSeconds))
                return InterstitialBlock.TimeGap;
            return InterstitialBlock.None;
        }

        /// <summary>Her kazanılan bölümden sonra çağrılır (reklam gösterilsin ya da gösterilmesin).</summary>
        public void OnLevelCompleted(PlayerProfile p) => p.LevelsSinceInterstitial++;

        public void OnInterstitialShown(PlayerProfile p)
        {
            p.LastInterstitialMs = Data.ToMs(_clock.UtcNow);
            p.LevelsSinceInterstitial = 0;
            p.LastAdGate = Math.Max(p.LastAdGate, GateFor(p.CurrentLevel));
            p.InterstitialCount++;
        }

        /// <summary>Kapı ödüllü reklam nedeniyle atlandı: kapı tüketilir, bayrak iner (bir sonraki kapı normal işler).</summary>
        public void OnInterstitialSkipped(PlayerProfile p)
        {
            p.SkipNextInterstitial = false;
            p.LastAdGate = Math.Max(p.LastAdGate, GateFor(p.CurrentLevel));
        }

        /// <summary>3. tam ekran reklamdan sonra reklamsız paket bir kez önerilir.</summary>
        public bool ShouldOfferNoAds(PlayerProfile p) =>
            !p.NoAds && !p.NoAdsOfferShown && p.InterstitialCount >= _cfg.NoAdsOfferAfterInterstitials;

        // ---------- Ödüllü ----------

        public bool CanShowRewarded(PlayerProfile p, string placement = null)
        {
            if (p.Age == AgeBand.Blocked || p.Age == AgeBand.Unknown) return false;
            RollRewardedDay(p);
            if (p.RewardedToday >= _cfg.RewardedDailyCap) return false;
            if (placement != null)
            {
                if (_cfg.RewardedPlacementOn.TryGetValue(placement, out var on) && !on) return false;
                if (_cfg.RewardedPlacementCap.TryGetValue(placement, out var cap) && cap > 0
                    && p.RewardedByPlacement.TryGetValue(placement, out var used) && used >= cap) return false;
            }
            if (p.LastRewardedMs > 0 &&
                _clock.UtcNow - Data.FromMs(p.LastRewardedMs) < TimeSpan.FromSeconds(_cfg.RewardedGapSeconds))
                return false;
            return true;
        }

        /// <summary>Yalnızca SDK "ödül kazanıldı" dediğinde çağrılır (UAT ADS-12).</summary>
        public void OnRewardedEarned(PlayerProfile p, string placement = null)
        {
            RollRewardedDay(p);
            p.RewardedToday++;
            p.LastRewardedMs = Data.ToMs(_clock.UtcNow);
            if (placement != null) p.RewardedByPlacement[placement] = (p.RewardedByPlacement.TryGetValue(placement, out var n) ? n : 0) + 1;
            if (_cfg.RewardedSkipsNextInterstitial) p.SkipNextInterstitial = true;
        }

        private void RollRewardedDay(PlayerProfile p)
        {
            var day = _clock.LocalDate().ToString("yyyy-MM-dd");
            if (p.RewardedDay != day) { p.RewardedDay = day; p.RewardedToday = 0; p.RewardedByPlacement.Clear(); }
        }

        /// <summary>
        /// 12.12: Yaş sorulmuyor; herkes aynı korumayla oynar: kişiselleştirilmiş reklam ve takip YOK (çocuklara
        /// yönelik/karma kitle politikaları: Apple 1.3/5.1.4, Google Play Aileler, COPPA, KVKK). Reklam herkese, bağlama göre.
        /// </summary>
        public static bool PersonalizedAdsAllowed(PlayerProfile p, bool umpConsentPersonalized) =>
            p.Age == AgeBand.Adult && umpConsentPersonalized;   // 12.12 (akşam): nötr yaş sorusu geri; yalnız 18+ ve rızayla
    }

    /// <summary>Başlangıç paketi (Spec 2 §3): bölüm 8 sonrası, 48 saat, bir kez. Sayaç gerçek süre (UAT OFFER-02).</summary>
    public sealed class StarterOffer
    {
        private readonly GameConfig _cfg;
        private readonly IClock _clock;
        public StarterOffer(GameConfig cfg, IClock clock) { _cfg = cfg; _clock = clock; }

        /// <summary>Bölüm kazanıldıktan sonra çağrılır; eşik geçildiyse sayaç başlar.</summary>
        public void OnLevelWon(PlayerProfile p, int level)
        {
            if (p.StarterOfferStartMs == 0 && !p.StarterBought && level >= _cfg.StarterPackLevel)
                p.StarterOfferStartMs = Data.ToMs(_clock.UtcNow);
        }

        /// <summary>
        /// İhtiyaç anı (coin ilk kez yetmedi): teklif, bölüm eşiği beklenmeden başlar. Eskiden yalnız 8. bölüm KAZANILINCA
        /// açılıyordu; 8. bölümde takılıp coin'i biten oyuncu en uygun paketi hiç göremiyordu. Başladıysa true.
        /// </summary>
        public bool OnNeed(PlayerProfile p)
        {
            if (p.StarterOfferStartMs != 0 || p.StarterBought) return false;
            p.StarterOfferStartMs = Data.ToMs(_clock.UtcNow);
            return true;
        }

        public TimeSpan Remaining(PlayerProfile p)
        {
            if (p.StarterOfferStartMs == 0 || p.StarterBought) return TimeSpan.Zero;
            var end = Data.FromMs(p.StarterOfferStartMs) + TimeSpan.FromHours(_cfg.StarterPackHours);
            var left = end - _clock.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        public bool IsVisible(PlayerProfile p) => Remaining(p) > TimeSpan.Zero;
    }
}
