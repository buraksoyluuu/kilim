using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>
    /// Remote config (Spec 3 §3). Varsayılanlar spec değerleridir; uzaktan gelen JSON yalnızca verilen anahtarları ezer.
    /// </summary>
    public sealed class GameConfig
    {
        public EconomyConfig Economy { get; } = new EconomyConfig();
        public LivesConfig Lives { get; } = new LivesConfig();
        public NotifConfig Notif { get; } = new NotifConfig();

        public bool ContinueAdEnabled = true;
        /// <summary>İlk tam ekran reklam, bu bölüme GEÇMEDEN önce (1–5 reklamsız).</summary>
        public int InterFromLevel = 12;
        /// <summary>Sonra her N bölümde bir: 6, 9, 12, 15… bölümlere geçmeden önce.</summary>
        public int InterEveryLevels = 3;
        public int InterGapLevels = 3;
        /// <summary>İki reklam arası en az süre (sn). 0 = kapalı (kural yalnızca bölüm sayısına bakar).</summary>
        public int InterGapSeconds = 120;
        public int InterTeenGapLevels = 3;
        /// <summary>Herhangi bir satın almadan sonra reklamsız süre (saat). 0 = kapalı; yalnızca "Reklamsız" paketi muaf tutar.</summary>
        public int InterNoAfterPurchaseHours = 0;
        public int RewardedDailyCap = 20;
        public int RewardedGapSeconds = 30;
        /// <summary>Yer başı günlük ödüllü reklam sınırı (0 = yalnızca genel sınır). Uzak ayar: rv_cap_&lt;yer&gt;.</summary>
        public readonly Dictionary<string, int> RewardedPlacementCap = new Dictionary<string, int>
        {
            { RvPlacement.DailyGift, 1 }, { RvPlacement.WinDouble, 0 }, { RvPlacement.Hint, 0 }, { RvPlacement.Lives, 5 },
            { RvPlacement.WeeklyChest, 1 }, { RvPlacement.TimeExtend, 0 }, { RvPlacement.Continue, 0 },
            { RvPlacement.CoinShort, 3 }, { RvPlacement.WinIlmek, 3 }, { RvPlacement.PreBoost, 3 },
        };
        /// <summary>Yer bazında aç/kapa (uzak ayar: rv_on_&lt;yer&gt; = 0/1).</summary>
        public readonly Dictionary<string, bool> RewardedPlacementOn = new Dictionary<string, bool>();
        /// <summary>Ödüllü reklam izlendiyse sıradaki zorunlu reklam kapısı atlanır (uzak ayar: rv_skip_next_inter).</summary>
        public bool RewardedSkipsNextInterstitial = true;
        /// <summary>Reklam yüklenmediyse ödüllü düğme gizlensin mi (0 = "hazırlanıyor" göster). Uzak ayar: rv_hide_unloaded.</summary>
        public bool RewardedHideUnloaded = true;
        /// <summary>Bölüm başına reklamla ücretsiz ipucu hakkı (uzak ayar: rv_hint_per_level).</summary>
        public int RewardedHintsPerLevel = 1;
        /// <summary>Günlük hediye (sandık) coin'i; reklamla ×2 (uzak ayar: daily_gift_coins).</summary>
        public int DailyGiftCoins = 50;
        /// <summary>Haftalık sandık: aç/kapa ve coin (uzak ayar: weekly_chest_on, weekly_chest_coins); reklamla ×2.</summary>
        public bool WeeklyChestOn = true;
        /// <summary>Zor/zorlu tier coin bonusu yüzdesi.</summary>
        public int TierBonusPct(LevelTier t) => !TierOn ? 0 : t == LevelTier.Ultra ? TierCoinBonusUltra : t == LevelTier.Extreme ? TierCoinBonusExtreme
            : t == LevelTier.Boss ? TierCoinBonusBoss : t == LevelTier.Hard ? TierCoinBonusHard : 0;
        public int WeeklyChestCoins = 300;

        // ---------- Zorluk dalgası (PR2) ----------
        /// <summary>Tier sistemi aç/kapa (kapalıysa rozet, bonus, teklif yok). Uzak ayar: tier_on.</summary>
        public bool TierOn = true;
        /// <summary>Bölümü yeniden başlatmak / kaybetmek öğrenme bölümlerinde de 1 can götürür. Uzak ayar: restart_costs_life.</summary>
        public bool RestartCostsLife = true;
        /// <summary>Zor/zorlu bölüm coin bonusu (%). Uzak ayar: tier_coin_bonus_hard, tier_coin_bonus_boss.</summary>
        public int TierCoinBonusHard = 50, TierCoinBonusBoss = 50, TierCoinBonusExtreme = 100, TierCoinBonusUltra = 150;
        /// <summary>Tier başına süre çarpanı (canlı ayar). Uzak ayar: tier_timer_mult_easy/normal/hard/boss.</summary>
        public readonly Dictionary<LevelTier, double> TierTimerMult = new Dictionary<LevelTier, double>
            { { LevelTier.Easy, 1.0 }, { LevelTier.Normal, 1.0 }, { LevelTier.Hard, 0.8 }, { LevelTier.Boss, 0.85 }, { LevelTier.Extreme, 0.85 }, { LevelTier.Ultra, 0.75 } };
        /// <summary>Hedef ilk deneme kazanma oranı (analitik karşılaştırma). Uzak ayar: tier_win_min_/tier_win_max_&lt;tier&gt;.</summary>
        public readonly Dictionary<LevelTier, (double min, double max)> TierWinTarget = new Dictionary<LevelTier, (double, double)>
            { { LevelTier.Easy, (0.90, 1.0) }, { LevelTier.Normal, (0.75, 0.85) }, { LevelTier.Hard, (0.50, 0.65) }, { LevelTier.Boss, (0.40, 0.55) },
              { LevelTier.Extreme, (0.25, 0.40) }, { LevelTier.Ultra, (0.10, 0.25) } };
        /// <summary>Zor bölüm rozeti ve bölüm öncesi güçlendirici teklifi. Uzak ayar: tier_badge_on, tier_booster_offer_on.</summary>
        public bool TierBadgeOn = true, TierBoosterOfferOn = true;
        /// <summary>Joker Paketi indirimi (tek tek almaya göre %). Uzak ayar: joker_discount_pct.</summary>
        public int JokerDiscountPct = 25;
        /// <summary>Mağaza puanlaması (ReviewPolicy). Uzak ayar: review_on, review_from_level, review_gap_days.</summary>
        public bool ReviewOn = true;
        public int ReviewFromLevel = 7, ReviewGapDays = 60;
        /// <summary>Aynı bölümde N kayıp → ücretsiz ipucu / kolay mod önerisi. Uzak ayar: churn_offer_on, churn_fail_threshold.</summary>
        public bool ChurnOfferOn = true;
        public int ChurnFailThreshold = 2;
        // Uyarlanır yardım (Assist). Uzak ayar: assist_on, assist_t1/t2/t3, assist_idle_s, assist_time_pct, breather_attempts,
        // fast_ratio_pct, fast_streak, master_reoffer_gap, challenge_on, challenge_coins, challenge_from_fast, challenge_ratio_pct, skip_on
        public bool AssistOn = true;
        public int AssistT1 = 2, AssistT2 = 3, AssistT3 = 4, AssistIdleSeconds = 45, AssistTimePct = 20, BreatherAttempts = 3;
        public int FastRatioPct = 50, FastStreak = 3, MasterReofferGap = 10, MasterOfferFromLevel = 10;   // 17.12: Uzman teklifi en erken 10. bölümden sonra   // 15.12: "çok kolay" geri bildirimi; hızlı oyuncuya Usta teklifi daha erken
        public bool ChallengeOn = true, SkipOn = true;
        public int ChallengeCoins = 50, ChallengeFromFast = 3, ChallengeRatioPct = 60;
        /// <summary>Bölüm başına bağışlanan tıkanma (kayıp yerine son hamle geri alınır). 0 = kapalı.</summary>
        public int StuckForgive = 1;
        /// <summary>Usta tarzında kazanılan coin'e eklenen yüzde. 0 = kapalı.</summary>
        public int MasterCoinBonusPct = 25;
        /// <summary>Zorunlu / isteğe bağlı güncelleme eşikleri (CI build numarası; 0 = kapalı). Bkz. AppUpdate.</summary>
        public int MinBuildIos, MinBuildAndroid, SoftBuildIos, SoftBuildAndroid;
        public EventConfig Event = new EventConfig();
        /// <summary>Oda görselleri sürümü (rooms_version): artırılınca cihazlar odaları yeniden doğrular, değişen dosyaları indirir.</summary>
        public string RoomsVersion = "";
        public string StoreUrlIos = "https://apps.apple.com/app/id6838868701";
        public string StoreUrlAndroid = "https://play.google.com/store/apps/details?id=com.kilimgames.kilim";

        // ---------- Haftalık paket + sonsuz mod (PR3) ----------
        /// <summary>Paket indirme, sonsuz mod, "Yeni bölümler" rozeti. Uzak ayar: packs_on, endless_on, new_levels_badge_on, endless_budget_ms.</summary>
        public bool PacksOn = true, EndlessOn = true, NewLevelsBadgeOn = true;
        public int EndlessBudgetMs = 2000;

        // ---------- Dekor derinliği (PR4) ----------
        /// <summary>Coinle varyant satın alma (kapalıysa yalnızca sahip olunanlar seçilir). Uzak ayar: decor_on.</summary>
        public bool DecorOn = true;
        /// <summary>Evde 3B gezinti (room3d verisi olan odalar). Uzak ayar: room3d_on.</summary>
        public bool Room3DOn = false;   // 0.5.2: gerçek 3B modeller gelene kadar kapalı (uzak ayar: room3d_on)
        /// <summary>Bölüm başı hedef ekranı (goal_intro_on). İlk N bölümde "Başla"ya basılana kadar açık kalır,
        /// sonrası ve tekrar denemelerde kısa gösterilir (goal_intro_full_until, goal_intro_quick_sec).</summary>
        public bool GoalIntroOn = true;
        /// <summary>Usta Puanı + sıralama (score_on) ve haftalık dilim ödülleri (score_week_prizes_on).</summary>
        public bool ScoreOn = true, ScoreWeeklyPrizesOn = true;
        public int GoalIntroFullUntil = 20;
        public float GoalIntroQuickSec = 1.8f;
        /// <summary>Varyant fiyatı = taban + adım × oda sırası (+ adım 3. varyantta). Uzak ayar: decor_coin_base, decor_coin_step.</summary>
        public int DecorCoinBase = 250, DecorCoinStep = 30;   // geç alan stilleri 1.250 coin yerine ~1.000
        /// <summary>Oda bitince coin ve sandık (güçlendirici). Uzak ayar: room_complete_coins, room_chest_on.</summary>
        public int RoomCompleteCoins = 150;
        public bool RoomChestOn = true;
        /// <summary>Evin albümü tamamlanınca coin. Uzak ayar: album_reward_coins, album_on.</summary>
        public int AlbumRewardCoins = 1000;
        public bool AlbumOn = true;
        public int StarterPackLevel = 30;   // 0.6.1: asıl tetik ilk gerçek kayıp (StarterOnFirstFail); bu yalnız hiç kaybetmeyen için yedek
        public int StarterPackHours = 48;
        /// <summary>
        /// Coin yetmediğinde reklamla kapatılabilen en büyük eksik ve reklamın verdiği coin adımı (uzak ayar: coin_short_ad_max,
        /// coin_short_ad_step; 0 = kapalı). Eksik ≤ adım ise bir adım, değilse iki adım verilir: 42 coin eksik olan oyuncu
        /// 49,99 TL'lik pakete değil bir reklama yönelir (17.12 videosu: 8. dakikada, kayıp anında ödeme duvarı).
        /// </summary>
        public int CoinShortAdMax = 100, CoinShortAdStep = 50;
        /// <summary>Kayıp kartındaki "Nine yol göstersin" bu bölüme kadar ücretsiz (uzak ayar: guide_free_until).</summary>
        public int GuideFreeUntilLevel = 10;
        public int NoAdsOfferAfterInterstitials = 3;
        public int WinDoubleFromLevel = 5;
        /// <summary>"Reklam izle · coin ×2" ile tek bölümde eklenen en çok coin (uzak ayar: win_double_max). Coin şişmesini sınırlar.</summary>
        public int WinDoubleMax = 250;
        public int TutorialLastLevel = 4;
        public bool RaceEnabled = true;
        public string SeasonId = "s7-fas";
        public int DailyPatternReward = 100;
        public int TeenMonthlySpendNoticeUsd = 100;
        /// <summary>Mağazada tanımlı olmayan ürün test mağazasına düşsün mü (yalnızca beta; yayında 0).</summary>
        public bool IapTestStore;
        /// <summary>Bölüm süresi açık mı (uzak ayar: timer_on).</summary>
        public bool TimerOn = true;
        /// <summary>Tüm sürelere çarpan (uzak ayar: timer_mult; 1 = varsayılan).</summary>
        public double TimerMult = 1.5;
        /// <summary>Süreli bölümler bu bölümden başlar (öğrenme dönemi süresiz). Uzak ayar: timer_from.</summary>
        public int TimerFromLevel = 6;    // 17.12: 21'den 6'ya. Dengeli/Uzman seçen oyuncu 20 bölüm boyunca hiç süre görmüyordu.
        /// <summary>Bölüm süreli mi (Günün Deseni ve Sakin tarz hariç).</summary>
        public bool TimedLevel(int levelId, bool easy, bool daily) => TimerOn && !daily && !easy && levelId >= TimerFromLevel;
        public bool SoftTimer(int levelId) => levelId <= TimerSoftUntil;
        public double EarlyTimerMult(int levelId) => levelId <= TimerEarlyUntil ? TimerEarlyMult : 1.0;
        /// <summary>Bu bölüme kadar (dahil) süre "yumuşak": bitince bölüm kaybedilmez, yalnız süre bonusu gider. Uzak ayar: timer_soft_until.</summary>
        public int TimerSoftUntil = 9;   // 0.6.1: 20 → 9. Dengeli oyuncu 20. bölüme kadar hiç kaybetmiyordu.
        /// <summary>İlk süreli bölümlerde (TimerFromLevel..TimerEarlyUntil) süre bu kadar bol. Uzak ayar: timer_early_mult.</summary>
        public double TimerEarlyMult = 1.7;
        public int TimerEarlyUntil = 9;   // 0.6.1: 10. bölüm (testerenin ilk dişi) bol süreyle başlamasın
        /// <summary>Süreli bölümü süre dolmadan bitirene ek coin (0 = kapalı). Uzak ayar: time_bonus_coins.</summary>
        public int TimeBonusCoins = 10;
        /// <summary>Nine'nin sesi uzaktan kapatılabilir (nine_voice=false: hiç konuşmaz, ayar da gizlenir). Bekleme ve oturum sınırı da uzaktan.</summary>
        public bool NineVoiceOn = false; // ses kaldırıldı (0.5.9): ses dosyası yok, kapalı
        public int NineVoiceCooldown = 120, NineVoiceMaxPerSession = 8;
        /// <summary>Oyuncu ödüllü reklam izlediyse bu kadar saniye zorunlu reklam gösterilmez. Uzak ayar: inter_after_rewarded_s.</summary>
        public int InterAfterRewardedSeconds = 180;
        /// <summary>Süre dolunca eklenen saniye ve coin bedeli.</summary>
        public int TimeExtendSeconds = 15;
        public int TimeExtendCoins = 200;
        /// <summary>Alan tamamlayınca hediye sınırsız can (dakika).</summary>
        public int AreaUnlimitedLivesMinutes = 10;   // 0.6.1: 30 → 10 (videoda oyunun çoğu "∞ can")
        /// <summary>Coinle ipucu: sıradaki doğru hamleyi gösterir.</summary>
        public int HintCoins = 100;
        /// <summary>Dengeli/Uzman tarzda geçmek için en az desen yüzdesi (1★). Sakin, günlük ve ilk bölümlerde yok. Uzak: win_min_pattern_pct.</summary>
        public int WinMinPatternPct = 50;
        /// <summary>Desen eşiğinin başladığı bölüm. Uzak: win_min_pattern_from.</summary>
        public int WinMinPatternFrom = 11;
        public int RewindGuideCoins = 200;   // "Yol göster": hatalı hamleleri geri alır + yol gösterir (Geri Al'dan güçlü, ondan ucuz olmasın)
        /// <summary>Reklamlarda Google test birimleri (beta). Yayında 0.</summary>
        public bool AdsTestMode;
        /// <summary>Motif güçleri (uzak ayar: motif_on, motif_from_level, motif_chain, motif_bereket_pct).</summary>
        public bool MotifOn = true;
        public int MotifFromLevel = 25;
        // 0.6.0: taşlar çok sık geliyordu (Burak, 19.12): zincir 3 → 5, bölümde en çok 2 taş, Su Yolu 3 → 2 hamle
        public int MotifChain = 5;
        public int MotifMaxPerLevel = 2;
        public int SuYoluMoves = 2;
        public int MotifBereketPct = 50;
        /// <summary>Güve tehdidi (uzak ayar: moth_on, moth_from_level, moth_every).</summary>
        public bool MothOn = true;
        public int MothFromLevel = 51;
        public int MothEvery = 3;
        /// <summary>Güve penceresinde örtücü parça garantisi (uzak ayar: moth_assist).</summary>
        public bool MothAssist = true;
        /// <summary>Sürpriz Desen altın ilmeği başına coin (uzak ayar: gold_coin; yalnızca ilk kazanışta).</summary>
        public int GoldCoin = 10;
        /// <summary>KVKK rızası yokken Firebase'e kimliksiz (Consent Mode: analytics_storage=denied) ölçüm gitsin mi.</summary>
        public bool AnalyticsAnonymousOn = true;

        // ---------- 0.6.1 para akışı ----------
        /// <summary>Dengeli/Uzman'da otomatik geri alma (tıkanınca sökme) bu bölüme kadar. Uzak ayar: auto_undo_until.</summary>
        public int AutoUndoUntil = 5;
        /// <summary>Zorluk testeresi: bu bölümler en az "Zor" sayılır (sıkı süre, bonus, Güçlü başla teklifi). Uzak ayar: saw_levels (virgüllü).</summary>
        public HashSet<int> SawLevels = new HashSet<int> { 10, 15, 25 };
        /// <summary>Kazanma ekranı reklam çarpanı (2 = coin ×2). Uzak ayar: win_ad_mult.</summary>
        public int WinAdMult = 3;
        /// <summary>Başlangıç paketi ilk gerçek kayıpta açılır (48 saat). Uzak ayar: starter_on_fail.</summary>
        public bool StarterOnFirstFail = true;
        /// <summary>Kazanma ekranında ev işine yönlendirme yalnız ilk ziyarette (sonrası ana ekranda). Uzak ayar: win_house_soft_cta.</summary>
        public bool WinHouseSoftCta = false;

        public static GameConfig Default => new GameConfig();
        private static DateTime DateOr(string iso, DateTime fallback) =>
            !string.IsNullOrEmpty(iso) && DateTime.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var t) ? t : fallback;
        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Uzak JSON'u uygular. Bilinmeyen anahtarlar yok sayılır; hatalı JSON varsayılanları bozmaz.</summary>
        public void Apply(string json)
        {
            Dictionary<string, object> d;
            try { d = MiniJson.Parse(json) as Dictionary<string, object>; }
            catch (System.FormatException) { return; }
            if (d == null) return;

            var lv = Lives;
            lv.Max = Data.Int(d, "lives_max", lv.Max);
            lv.RefillMinutes = Math.Max(1, Data.Double(d, "lives_refill_min", lv.RefillMinutes));
            lv.RefillCoins = Data.Int(d, "lives_refill_coins", lv.RefillCoins);
            lv.FreeUntilLevel = Data.Int(d, "lives_free_until", lv.FreeUntilLevel);
            HintCoins = Data.Int(d, "hint_coins", HintCoins);
            WinMinPatternPct = Math.Max(0, Math.Min(100, Data.Int(d, "win_min_pattern_pct", WinMinPatternPct)));
            WinMinPatternFrom = Math.Max(1, Data.Int(d, "win_min_pattern_from", WinMinPatternFrom));
            RewindGuideCoins = Data.Int(d, "rewind_guide_coins", RewindGuideCoins);
            Home.CostMultiplier = Data.Double(d, "task_cost_mult", Home.CostMultiplier);

            var e = Economy;
            e.WinBase = Data.Int(d, "win_base", e.WinBase);
            e.WinPerExtraStar = Data.Int(d, "win_star_bonus", e.WinPerExtraStar);
            e.BossBonus = Data.Int(d, "boss_bonus", e.BossBonus);
            e.WinCoinCap = Math.Max(0, Data.Int(d, "win_coin_cap", e.WinCoinCap));
            e.ContinueLadder = Data.IntArray(d, "continue_prices", e.ContinueLadder);
            e.PiggyPerWin = Data.Int(d, "piggy_per_win", e.PiggyPerWin);
            e.PiggyCap = Data.Int(d, "piggy_cap", e.PiggyCap);
            var bp = Data.Dict(d, "booster_prices");
            e.BoosterPrice[Booster.Undo] = Data.Int(bp, "undo", e.BoosterPrice[Booster.Undo]);
            e.BoosterPrice[Booster.Swap] = Data.Int(bp, "swap", e.BoosterPrice[Booster.Swap]);
            e.BoosterPrice[Booster.SingleStitch] = Data.Int(bp, "single", e.BoosterPrice[Booster.SingleStitch]);

            var nc = Notif;
            nc.Enabled = Data.Int(d, "notif_enabled", nc.Enabled ? 1 : 0) == 1;
            // Eski notif_max_per_day / notif_daily_hour / notif_streak_hour artık okunmaz (yeni ritimle çakışmasın)
            nc.PerDay = Math.Max(1, Math.Min(3, Data.Int(d, "notif_per_day", nc.PerDay)));
            nc.MorningHour = Clamp(Data.Int(d, "notif_morning_hour", nc.MorningHour), 9, 21);
            nc.NoonHour = Clamp(Data.Int(d, "notif_noon_hour", nc.NoonHour), 9, 21);
            nc.EveningHour = Clamp(Data.Int(d, "notif_evening_hour", nc.EveningHour), 9, 21);
            nc.QuietAfterPlayH = Math.Max(0, Data.Int(d, "notif_quiet_after_play_h", nc.QuietAfterPlayH));
            nc.ThrottleAfter = Math.Max(0, Data.Int(d, "notif_throttle_after", nc.ThrottleAfter));
            nc.MaxAsks = Math.Max(1, Data.Int(d, "notif_max_asks", nc.MaxAsks));
            nc.ReaskDays = Math.Max(1, Data.Int(d, "notif_reask_days", nc.ReaskDays));
            var off = Data.Str(d, "notif_off", null);
            if (off != null)
            {
                nc.Off.Clear();
                foreach (var k in off.Split(','))
                    if (System.Enum.TryParse<NotifKind>(k.Trim(), true, out var nk)) nc.Off.Add(nk);
            }
            AdsTestMode = Data.Int(d, "ads_test_mode", AdsTestMode ? 1 : 0) == 1;
            MotifOn = Data.Int(d, "motif_on", MotifOn ? 1 : 0) == 1;
            MotifFromLevel = Math.Max(1, Data.Int(d, "motif_from_level", MotifFromLevel));
            MotifChain = Math.Max(2, Data.Int(d, "motif_chain", MotifChain));
            MotifMaxPerLevel = Math.Max(0, Data.Int(d, "motif_max", MotifMaxPerLevel));
            SuYoluMoves = Math.Clamp(Data.Int(d, "motif_suyolu_moves", SuYoluMoves), 1, 5);
            MotifBereketPct = Math.Max(0, Data.Int(d, "motif_bereket_pct", MotifBereketPct));
            MothOn = Data.Int(d, "moth_on", MothOn ? 1 : 0) == 1;
            MothFromLevel = Math.Max(1, Data.Int(d, "moth_from_level", MothFromLevel));
            MothEvery = Math.Max(2, Data.Int(d, "moth_every", MothEvery));
            MothAssist = Data.Int(d, "moth_assist", MothAssist ? 1 : 0) == 1;
            GoldCoin = Math.Max(0, Data.Int(d, "gold_coin", GoldCoin));
            AnalyticsAnonymousOn = Data.Int(d, "analytics_anonymous", AnalyticsAnonymousOn ? 1 : 0) == 1;
            IapTestStore = Data.Int(d, "iap_test_store", IapTestStore ? 1 : 0) == 1;
            ContinueAdEnabled = Data.Bool(d, "continue_ad_enabled", ContinueAdEnabled);
            // Yeni anahtarlar (eski inter_from_level/inter_gap_* farklı anlamdaydı; karışmasın diye ayrı ad)
            InterFromLevel = Math.Max(2, Data.Int(d, "inter_first_gate", InterFromLevel));
            InterEveryLevels = Math.Max(1, Data.Int(d, "inter_every", InterEveryLevels));
            InterGapSeconds = Math.Max(0, Data.Int(d, "inter_min_gap_s", InterGapSeconds));
            InterNoAfterPurchaseHours = Math.Max(0, Data.Int(d, "inter_after_purchase_h", InterNoAfterPurchaseHours));
            TimerOn = Data.Int(d, "timer_on", TimerOn ? 1 : 0) == 1;
            TimerMult = Math.Max(0.5, Math.Min(3.0, Data.Double(d, "timer_mult", TimerMult)));
            TimerFromLevel = Math.Max(1, Data.Int(d, "timer_from", TimerFromLevel));
            TimerSoftUntil = Math.Max(0, Data.Int(d, "timer_soft_until", TimerSoftUntil));
            TimerEarlyMult = Math.Max(1.0, Math.Min(3.0, Data.Double(d, "timer_early_mult", TimerEarlyMult)));
            TimerEarlyUntil = Math.Max(0, Data.Int(d, "timer_early_until", TimerEarlyUntil));
            TimeBonusCoins = Math.Max(0, Math.Min(200, Data.Int(d, "time_bonus_coins", TimeBonusCoins)));
            NineVoiceOn = Data.Bool(d, "nine_voice", NineVoiceOn);
            NineVoiceCooldown = Math.Max(10, Math.Min(3600, Data.Int(d, "nine_voice_cooldown", NineVoiceCooldown)));
            NineVoiceMaxPerSession = Math.Max(0, Math.Min(100, Data.Int(d, "nine_voice_max", NineVoiceMaxPerSession)));
            InterAfterRewardedSeconds = Math.Max(0, Data.Int(d, "inter_after_rewarded_s", InterAfterRewardedSeconds));
            TimeExtendSeconds = Math.Max(5, Data.Int(d, "time_extend_s", TimeExtendSeconds));
            TimeExtendCoins = Math.Max(0, Data.Int(d, "time_extend_coins", TimeExtendCoins));
            AreaUnlimitedLivesMinutes = Math.Max(0, Data.Int(d, "area_inf_lives_min", AreaUnlimitedLivesMinutes));
            AutoUndoUntil = Math.Max(0, Data.Int(d, "auto_undo_until", AutoUndoUntil));
            WinAdMult = Clamp(Data.Int(d, "win_ad_mult", WinAdMult), 2, 5);
            StarterOnFirstFail = Data.Int(d, "starter_on_fail", StarterOnFirstFail ? 1 : 0) == 1;
            WinHouseSoftCta = Data.Int(d, "win_house_soft_cta", WinHouseSoftCta ? 1 : 0) == 1;
            Economy.FreeBoostersOnUnlock = Clamp(Data.Int(d, "free_boosters_unlock", Economy.FreeBoostersOnUnlock), 0, 5);
            var saw = Data.Str(d, "saw_levels", null);
            if (saw != null) SawLevels = new HashSet<int>(saw.Split(',').Select(x => int.TryParse(x.Trim(), out var n) ? n : 0).Where(n => n > 0));
            InterTeenGapLevels = Data.Int(d, "inter_teen_gap_levels", InterTeenGapLevels);
            RewardedDailyCap = Data.Int(d, "rewarded_daily_cap", RewardedDailyCap);
            RewardedGapSeconds = Math.Max(0, Data.Int(d, "rewarded_gap_s", RewardedGapSeconds));
            foreach (var k in RvPlacement.All)
            {
                RewardedPlacementCap[k] = Math.Max(0, Data.Int(d, "rv_cap_" + k, RewardedPlacementCap.TryGetValue(k, out var c) ? c : 0));
                if (d.ContainsKey("rv_on_" + k)) RewardedPlacementOn[k] = Data.Int(d, "rv_on_" + k, 1) == 1;
            }
            RewardedSkipsNextInterstitial = Data.Int(d, "rv_skip_next_inter", RewardedSkipsNextInterstitial ? 1 : 0) == 1;
            RewardedHideUnloaded = Data.Int(d, "rv_hide_unloaded", RewardedHideUnloaded ? 1 : 0) == 1;
            RewardedHintsPerLevel = Math.Max(0, Data.Int(d, "rv_hint_per_level", RewardedHintsPerLevel));
            TierOn = Data.Int(d, "tier_on", TierOn ? 1 : 0) == 1;
            RestartCostsLife = Data.Int(d, "restart_costs_life", RestartCostsLife ? 1 : 0) == 1;
            TierCoinBonusHard = Math.Max(0, Data.Int(d, "tier_coin_bonus_hard", TierCoinBonusHard));
            TierCoinBonusBoss = Math.Max(0, Data.Int(d, "tier_coin_bonus_boss", TierCoinBonusBoss));
            TierCoinBonusExtreme = Math.Max(0, Data.Int(d, "tier_coin_bonus_extreme", TierCoinBonusExtreme));
            TierCoinBonusUltra = Math.Max(0, Data.Int(d, "tier_coin_bonus_ultra", TierCoinBonusUltra));
            foreach (LevelTier t in Enum.GetValues(typeof(LevelTier)))
            {
                var n = LevelData.TierName(t);
                TierTimerMult[t] = Math.Max(0.5, Math.Min(3.0, Data.Double(d, "tier_timer_mult_" + n, TierTimerMult[t])));
                var tw = TierWinTarget[t];
                TierWinTarget[t] = (Data.Double(d, "tier_win_min_" + n, tw.min), Data.Double(d, "tier_win_max_" + n, tw.max));
            }
            TierBadgeOn = Data.Int(d, "tier_badge_on", TierBadgeOn ? 1 : 0) == 1;
            TierBoosterOfferOn = Data.Int(d, "tier_booster_offer_on", TierBoosterOfferOn ? 1 : 0) == 1;
            JokerDiscountPct = Math.Clamp(Data.Int(d, "joker_discount_pct", JokerDiscountPct), 0, 60);
            ReviewOn = Data.Int(d, "review_on", ReviewOn ? 1 : 0) == 1;
            ReviewFromLevel = Math.Max(1, Data.Int(d, "review_from_level", ReviewFromLevel));
            ReviewGapDays = Math.Max(14, Data.Int(d, "review_gap_days", ReviewGapDays));
            ChurnOfferOn = Data.Int(d, "churn_offer_on", ChurnOfferOn ? 1 : 0) == 1;
            ChurnFailThreshold = Math.Max(1, Data.Int(d, "churn_fail_threshold", ChurnFailThreshold));
            AssistOn = Data.Int(d, "assist_on", AssistOn ? 1 : 0) == 1;
            AssistT1 = Clamp(Data.Int(d, "assist_t1", AssistT1), 1, 20);
            AssistT2 = Clamp(Data.Int(d, "assist_t2", AssistT2), AssistT1, 20);
            AssistT3 = Clamp(Data.Int(d, "assist_t3", AssistT3), AssistT2, 20);
            AssistIdleSeconds = Clamp(Data.Int(d, "assist_idle_s", AssistIdleSeconds), 10, 600);
            AssistTimePct = Clamp(Data.Int(d, "assist_time_pct", AssistTimePct), 0, 200);
            BreatherAttempts = Clamp(Data.Int(d, "breather_attempts", BreatherAttempts), 2, 20);
            FastRatioPct = Clamp(Data.Int(d, "fast_ratio_pct", FastRatioPct), 10, 100);
            FastStreak = Clamp(Data.Int(d, "fast_streak", FastStreak), 1, 50);
            MasterReofferGap = Clamp(Data.Int(d, "master_reoffer_gap", MasterReofferGap), 1, 500);
            MasterOfferFromLevel = Clamp(Data.Int(d, "master_offer_from", MasterOfferFromLevel), 1, 500);
            ChallengeOn = Data.Int(d, "challenge_on", ChallengeOn ? 1 : 0) == 1;
            SkipOn = Data.Int(d, "skip_on", SkipOn ? 1 : 0) == 1;
            ChallengeCoins = Clamp(Data.Int(d, "challenge_coins", ChallengeCoins), 0, 1000);
            ChallengeFromFast = Clamp(Data.Int(d, "challenge_from_fast", ChallengeFromFast), 1, 50);
            ChallengeRatioPct = Clamp(Data.Int(d, "challenge_ratio_pct", ChallengeRatioPct), 20, 100);
            StuckForgive = Math.Max(0, Data.Int(d, "stuck_forgive", StuckForgive));
            MasterCoinBonusPct = Math.Max(0, Math.Min(100, Data.Int(d, "master_coin_bonus_pct", MasterCoinBonusPct)));
            // Platforma özel anahtar ortak olanı ezer: min_build_ios > min_build
            int minAll = Data.Int(d, "min_build", 0), softAll = Data.Int(d, "soft_build", 0);
            MinBuildIos = Math.Max(0, Data.Int(d, "min_build_ios", minAll > 0 ? minAll : MinBuildIos));
            MinBuildAndroid = Math.Max(0, Data.Int(d, "min_build_android", minAll > 0 ? minAll : MinBuildAndroid));
            SoftBuildIos = Math.Max(0, Data.Int(d, "soft_build_ios", softAll > 0 ? softAll : SoftBuildIos));
            SoftBuildAndroid = Math.Max(0, Data.Int(d, "soft_build_android", softAll > 0 ? softAll : SoftBuildAndroid));
            StoreUrlIos = Data.Str(d, "store_url_ios", StoreUrlIos);
            StoreUrlAndroid = Data.Str(d, "store_url_android", StoreUrlAndroid);
            RoomsVersion = d != null && d.TryGetValue("rooms_version", out var rv) && rv != null ? Convert.ToString(rv, System.Globalization.CultureInfo.InvariantCulture) : RoomsVersion;
            // Etkinlik (Nar Bereketi)
            var ev = Event;
            ev.On = d != null && d.TryGetValue("event_on", out var eo) ? (eo is bool eb ? eb : Data.Int(d, "event_on", ev.On ? 1 : 0) != 0) : ev.On;   // true/false ya da 1/0
            ev.Id = Data.Str(d, "event_id", ev.Id);
            ev.StartUtc = DateOr(Data.Str(d, "event_start", null), ev.StartUtc);
            ev.EndUtc = DateOr(Data.Str(d, "event_end", null), ev.EndUtc);
            ev.TesterStartUtc = DateOr(Data.Str(d, "event_tester_start", null), ev.TesterStartUtc);
            ev.ClaimDays = Math.Max(0, Data.Int(d, "event_claim_days", ev.ClaimDays));
            ev.PatternTokens = Math.Max(0, Data.Int(d, "event_pattern_tokens", ev.PatternTokens));
            ev.DailyTokens = Math.Max(0, Data.Int(d, "event_daily_tokens", ev.DailyTokens));
            ev.ReplayTokens = Math.Max(0, Data.Int(d, "event_replay_tokens", ev.ReplayTokens));
            ev.CoinBonusPct = Math.Max(0, Math.Min(100, Data.Int(d, "event_coin_bonus_pct", ev.CoinBonusPct)));
            var steps = Data.Str(d, "event_steps", null);
            if (!string.IsNullOrEmpty(steps))
            {
                var parsed = steps.Split(',').Select(x => int.TryParse(x.Trim(), out var n) ? n : -1).ToArray();
                if (parsed.Length == NarEvent.Rewards.Length && parsed.All(n => n > 0)) ev.Steps = parsed;
            }
            var testers = Data.Str(d, "event_testers", null);
            if (testers != null) ev.Testers = new HashSet<string>(testers.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
            PacksOn = Data.Int(d, "packs_on", PacksOn ? 1 : 0) == 1;
            EndlessOn = Data.Int(d, "endless_on", EndlessOn ? 1 : 0) == 1;
            NewLevelsBadgeOn = Data.Int(d, "new_levels_badge_on", NewLevelsBadgeOn ? 1 : 0) == 1;
            EndlessBudgetMs = Math.Max(200, Math.Min(10000, Data.Int(d, "endless_budget_ms", EndlessBudgetMs)));
            DecorOn = Data.Int(d, "decor_on", DecorOn ? 1 : 0) == 1;
            Room3DOn = Data.Int(d, "room3d_on", Room3DOn ? 1 : 0) == 1;
            GoalIntroOn = Data.Int(d, "goal_intro_on", GoalIntroOn ? 1 : 0) == 1;
            ScoreOn = Data.Int(d, "score_on", ScoreOn ? 1 : 0) == 1;
            ScoreWeeklyPrizesOn = Data.Int(d, "score_week_prizes_on", ScoreWeeklyPrizesOn ? 1 : 0) == 1;
            GoalIntroFullUntil = Math.Max(0, Data.Int(d, "goal_intro_full_until", GoalIntroFullUntil));
            GoalIntroQuickSec = Math.Max(0.5f, (float)Data.Double(d, "goal_intro_quick_sec", GoalIntroQuickSec));
            DecorCoinBase = Math.Max(0, Data.Int(d, "decor_coin_base", DecorCoinBase));
            DecorCoinStep = Math.Max(0, Data.Int(d, "decor_coin_step", DecorCoinStep));
            RoomCompleteCoins = Math.Max(0, Data.Int(d, "room_complete_coins", RoomCompleteCoins));
            RoomChestOn = Data.Int(d, "room_chest_on", RoomChestOn ? 1 : 0) == 1;
            AlbumRewardCoins = Math.Max(0, Data.Int(d, "album_reward_coins", AlbumRewardCoins));
            AlbumOn = Data.Int(d, "album_on", AlbumOn ? 1 : 0) == 1;
            DailyGiftCoins = Math.Max(0, Data.Int(d, "daily_gift_coins", DailyGiftCoins));
            WeeklyChestOn = Data.Int(d, "weekly_chest_on", WeeklyChestOn ? 1 : 0) == 1;
            WeeklyChestCoins = Math.Max(0, Data.Int(d, "weekly_chest_coins", WeeklyChestCoins));
            StarterPackLevel = Data.Int(d, "starter_pack_level", StarterPackLevel);
            CoinShortAdMax = Math.Max(0, Data.Int(d, "coin_short_ad_max", CoinShortAdMax));
            CoinShortAdStep = Math.Max(0, Data.Int(d, "coin_short_ad_step", CoinShortAdStep));
            GuideFreeUntilLevel = Math.Max(0, Data.Int(d, "guide_free_until", GuideFreeUntilLevel));
            WinDoubleMax = Data.Int(d, "win_double_max", WinDoubleMax);
            RaceEnabled = Data.Bool(d, "race_enabled", RaceEnabled);
            SeasonId = Data.Str(d, "season_id", SeasonId);
            SeasonPass.ApplyThemes(Data.Str(d, "season_themes", null));
        }
    }

    /// <summary>Ödüllü reklam yerleri (analitik ve sınır anahtarları).</summary>
    public static class RvPlacement
    {
        public const string DailyGift = "daily_gift";
        public const string WinDouble = "win_double";
        public const string Hint = "hint";
        public const string Lives = "lives";
        public const string WeeklyChest = "weekly_chest";
        public const string TimeExtend = "time_extend";
        public const string Continue = "continue";
        public const string Skip = "skip";
        /// <summary>Coin yetmedi penceresinde küçük eksiği kapatan reklam.</summary>
        public const string CoinShort = "coin_short";
        /// <summary>Kazanç ekranında sıradaki ev işine 1 ilmek kala reklamla +1 ilmek.</summary>
        public const string WinIlmek = "win_ilmek";
        /// <summary>Zor bölüm hedef ekranında "Güçlü başla": reklamla +1 Geri Al.</summary>
        public const string PreBoost = "pre_boost";
        public static readonly string[] All = { DailyGift, WinDouble, Hint, Lives, WeeklyChest, TimeExtend, Continue, Skip, CoinShort, WinIlmek, PreBoost };
    }

    /// <summary>Mağaza ürünleri (Spec 2 §3). Fiyatlar mağazadan yerel para birimiyle gelir; buradaki USD yedek gösterimdir.</summary>
    public static class Skus
    {
        public const string Coins1 = "kilim.coins.1000";
        public const string Coins2 = "kilim.coins.2500";
        public const string Coins3 = "kilim.coins.6000";
        public const string Coins4 = "kilim.coins.14000";
        public const string Coins5 = "kilim.coins.32000";
        public const string NoAds = "kilim.noads";
        public const string Starter = "kilim.starter";
        public const string Piggy = "kilim.piggy";
        public const string GoldPass = "kilim.goldpass";
        /// <summary>Canları hemen doldur (tüketilebilir).</summary>
        public const string Lives = "kilim.lives";
        /// <summary>7 gün sınırsız can (tüketilebilir; süre üst üste eklenir).</summary>
        public const string Lives7 = "kilim.lives7d";

        public static readonly (string sku, int coins, string usd, string badge)[] CoinPacks =
        {
            (Coins1, 1000, "0,99 $", null),
            (Coins2, 2500, "2,49 $", null),
            (Coins3, 6000, "4,99 $", "En popüler"),
            (Coins4, 14000, "9,99 $", null),
            (Coins5, 32000, "19,99 $", "En avantajlı"),
        };

        // Altın Yol sezonluktur (her sezon sıfırlanır) → tüketilebilir ürün; mağazada da Consumable tanımlı (Integrations).
        public static bool IsConsumable(string sku) => sku != NoAds && sku != Starter;

        /// <summary>Türkiye fiyatları (App Store/Play'de TUR için elle ayarlı; Tools/asc_iap.py ile aynı).</summary>
        public static readonly System.Collections.Generic.Dictionary<string, string> TryPrices = new System.Collections.Generic.Dictionary<string, string>
        {
            { Coins1, "49,99 ₺" }, { Coins2, "119,99 ₺" }, { Coins3, "229,99 ₺" }, { Coins4, "449,99 ₺" }, { Coins5, "899,99 ₺" },
            { Lives, "19,99 ₺" }, { Lives7, "49,99 ₺" }, { Starter, "89,99 ₺" }, { Piggy, "129,99 ₺" }, { NoAds, "229,99 ₺" }, { GoldPass, "229,99 ₺" },
        };

        /// <summary>Mağaza fiyatı alınamadığında gösterilecek fiyat: Türkiye'de TL, diğer ülkelerde $ (mağaza fiyatı her zaman önceliklidir).</summary>
        public static string FallbackPrice(string sku, bool turkey) =>
            turkey && TryPrices.TryGetValue(sku, out var t) ? t : UsdPrice(sku);

        public static string UsdPrice(string sku)
        {
            foreach (var p in CoinPacks) if (p.sku == sku) return p.usd;
            switch (sku)
            {
                case NoAds: return "4,99 $";
                case Starter: return "1,99 $";
                case Piggy: return "2,99 $";
                case GoldPass: return "4,99 $";
                case Lives: return "0,49 $";
                case Lives7: return "0,99 $";
                default: return "";
            }
        }

        /// <summary>Coin eksiğini kapatan reklam ödülü: eksik ≤ adım → adım, ≤ en çok → iki adıma kadar; daha büyük eksikte 0 (reklam sunulmaz).</summary>
        public static int CoinShortAdReward(int missing, int step, int max)
        {
            if (missing <= 0 || step <= 0 || max <= 0 || missing > max) return 0;
            return (missing + step - 1) / step * step;
        }

        /// <summary>Coin yetmediğinde gösterilecek en küçük uygun coin paketi (Spec 2 §3).</summary>
        public static string SmallestPackCovering(int missingCoins)
        {
            foreach (var p in CoinPacks) if (p.coins >= missingCoins) return p.sku;
            return Coins5;
        }

        public static int CoinsOf(string sku)
        {
            foreach (var p in CoinPacks) if (p.sku == sku) return p.coins;
            return 0;
        }
    }
}
