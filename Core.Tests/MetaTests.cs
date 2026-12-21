using System;
using System.Linq;
using static Kilim.Core.Tests.TestLevels;

namespace Kilim.Core.Tests
{
    public static class MetaTests
    {
        // Perşembe 2026-11-12 12:00 UTC, İstanbul +3
        private static ManualClock NewClock() => new ManualClock(new DateTime(2026, 11, 12, 12, 0, 0), TimeSpan.FromHours(3));

        internal static Meta NewMeta(ManualClock clock = null, AgeBand age = AgeBand.Adult)
        {
            var p = new PlayerProfile { Age = age, FirstSessionDone = true, RaceNickname = "Safran Kuşu" };
            return new Meta(p, GameConfig.Default, clock ?? NewClock());
        }

        internal static LevelRun WinFirst(Meta m) => WinLevel(m, Region1[0]);

        /// <summary>Eski reklam ritmi (6. bölümden, süre aralıksız): kural testleri sabit kalsın.</summary>
        internal static Meta LegacyAds(Meta m) { m.Config.InterFromLevel = 6; m.Config.InterGapSeconds = 0; return m; }

        internal static LevelRun WinLevel(Meta m, LevelData l)
        {
            var run = m.StartLevel(l);
            foreach (var step in run.Level.Solution) PlaceCells(run.Session, SlotOf(run.Session, step.QueueIndex), step.Cells);
            Assert.Equal(SessionState.Won, run.Session.State);
            return run;
        }

        [Test("VAR-01")]
        public static void LevelVariantsStaySolvableAndDiffer()
        {
            var m = NewMeta();
            foreach (var l in Region1)
                for (int v = 1; v <= 9; v++)
                {
                    var x = l.Variant(v);
                    Assert.Equal(0, x.Validate().Count, $"bölüm {l.Id} varyant {v} geçerli");
                    var s = new GameSession(x);
                    foreach (var step in x.Solution) PlaceCells(s, SlotOf(s, step.QueueIndex), step.Cells);
                    Assert.Equal(SessionState.Won, s.State, $"bölüm {l.Id} varyant {v} çözülür");
                    bool differs = false;
                    for (int r = 0; r < l.Size && !differs; r++)
                        for (int c = 0; c < l.Size && !differs; c++) differs = x.Motif[r, c] != l.Motif[r, c];
                    if (l.Size > 3 && l.Queue.Select(q => q.Color).Distinct().Count() > 1) Assert.True(differs, $"bölüm {l.Id} varyant {v} farklı görünür");
                }
            // ikinci denemede varyant gelir
            var first = m.StartLevel(Region1[3]);
            var second = m.StartLevel(Region1[3]);
            Assert.True(!ReferenceEquals(first.Level, second.Level), "tekrar denemede yeni düzen");
        }

        [Test("PATH-01")]
        public static void RewindReturnsToSolutionPath()
        {
            var l = Region1[5];
            var s = new GameSession(l);
            // ilk adımı çözüme uygun, ikincisini bilerek yanlış yere koy
            var st = l.Solution[0];
            PlaceCells(s, SlotOf(s, st.QueueIndex), st.Cells);
            Assert.True(s.IsOnSolutionPath());
            bool placedWrong = false;
            for (int i = 0; i < GameSession.TraySlots && !placedWrong; i++)
                for (int r = 0; r < l.Size && !placedWrong; r++)
                    for (int c = 0; c < l.Size && !placedWrong; c++)
                        if (s.CanPlace(i, new Cell(r, c)))
                        {
                            s.Place(i, new Cell(r, c));
                            placedWrong = !s.IsOnSolutionPath();
                            if (!placedWrong) s.Undo();
                        }
            Assert.True(placedWrong, "sapma oluşturuldu");
            Assert.True(s.RewindToSolutionPath() >= 1);
            Assert.True(s.IsOnSolutionPath());
            Assert.True(HintPolicy.NextMove(l, s) != null, "yol gösterilebilir");
        }

        [Test("DECOR-01")]
        public static void DecorVariantsBuySelectRewardsAlbum()
        {
            var m = NewMeta();
            var p = m.Profile;
            var h = Home.Houses[0];
            var t = h.Tasks[0];
            p.Wallet.AddIlmek(100);
            Assert.True(Home.Do(p, t));
            Assert.True(Decor.Owns(p, t, 0), "ilk varyant ilmekle");
            Assert.False(Decor.Owns(p, t, 1));
            Assert.False(Home.ChangeStyle(p, t, Decor.Variants(t)[1]), "sahip olunmayan varyanta bedava geçilmez");
            int price = Decor.Price(m.Config, t, 1);
            Assert.True(price > 0);
            int coins = p.Wallet.Coins;
            Assert.Equal(Decor.BuyResult.Bought, Decor.SelectOrBuy(p, m.Config, t, 1, out var cost));
            Assert.Equal(price, cost); Assert.Equal(coins - price, p.Wallet.Coins);
            Assert.Equal(Decor.BuyResult.Selected, Decor.SelectOrBuy(p, m.Config, t, 0, out cost), "sahip olunana geçiş ücretsiz");
            Assert.Equal(0, cost);
            Assert.True(Decor.Price(m.Config, h.Tasks[4], 1) > price, "oda ilerledikçe pahalılaşır");
            // oda ödülü bir kez
            for (int i = 1; i < 4; i++) Assert.True(Home.Do(p, h.Tasks[i]));
            var (rc, rb) = Decor.RoomReward(p, m.Config, h, 0);
            Assert.Equal(m.Config.RoomCompleteCoins, rc); Assert.True(rb.HasValue, "sandık");
            Assert.Equal(0, Decor.RoomReward(p, m.Config, h, 0).coins, "tekrar yok");
            // uzak ayar kapatma
            m.Config.Apply("{\"decor_on\": 0}");
            Assert.Equal(Decor.BuyResult.Disabled, Decor.SelectOrBuy(p, m.Config, t, 2, out cost));
            var (own, tot) = Decor.Album(p, h);
            Assert.Equal(h.Tasks.Count * 3, tot); Assert.Equal(5, own);
        }

        [Test("DECOR-02")]
        public static void DecorMigrationKeepsProgress()
        {
            var p = new PlayerProfile { Age = AgeBand.Adult, FirstSessionDone = true };
            var h = Home.Houses[0];
            var styled = h.Tasks.First(t => t.Styles != null);
            p.HomeTasksDone.Add(h.Tasks[0].Id);
            p.HomeTasksDone.Add(styled.Id);
            p.HomeStyles[styled.Id] = styled.Styles[2];
            var json = p.ToJson();
            var old = PlayerProfile.FromJson(json);
            Assert.Equal(0, old.DecorVersion);
            var m = new Meta(old, GameConfig.Default, NewClock());   // taşıma açılışta
            Assert.Equal(Decor.CurrentVersion, old.DecorVersion);
            Assert.True(Decor.Owns(old, styled, 2), "seçili stil korunur");
            Assert.True(Decor.Owns(old, h.Tasks[0], 0), "stilsiz görev → ilk varyant");
            Assert.False(Decor.Owns(old, styled, 0), "diğer stiller coinli");
            var again = PlayerProfile.FromJson(old.ToJson());
            Assert.True(Decor.Owns(again, styled, 2), "kayıt/geri yükleme");
            // bulut birleştirme sahipliği korur
            var other = PlayerProfile.FromJson(old.ToJson());
            other.DecorOwned.Add(Decor.Key(styled, 0));
            var merged = PlayerProfile.Merge(old, other);
            Assert.True(Decor.Owns(merged, styled, 0));
        }

        [Test("WIN-08")]
        public static void WinRewardsAppliedExactlyOnce()
        {
            var m = NewMeta();
            var run = WinLevel(m, Region1[0]);
            var r1 = m.CompleteWin(run);
            var r2 = m.CompleteWin(run);
            Assert.True(ReferenceEquals(r1, r2));
            Assert.Equal(536, m.Wallet.Coins);
            Assert.Equal(3, m.Wallet.Ilmek);
            Assert.Equal(20, m.Wallet.Piggy);
            Assert.Equal(1, m.Profile.SeasonSpools);
            Assert.Equal(2, m.Profile.CurrentLevel);
        }

        [Test("SAVE-01, SAVE-03")]
        public static void ProfileRoundTripsThroughJson()
        {
            var m = NewMeta();
            m.CompleteWin(WinLevel(m, Region1[0]));
            m.Profile.HomeStyles["x"] = "Uşak \"özel\"";
            m.Profile.DailyStamps.Add("2026-11-12");
            m.ApplyPurchase(Skus.NoAds, "tx-1", 499);
            var json = m.Profile.ToJson();
            var back = PlayerProfile.FromJson(json);
            Assert.Equal(json, back.ToJson(), "aynı JSON");
            Assert.Equal(536, back.Wallet.Coins);
            Assert.Equal(3, back.Wallet.BestStars(1));
            Assert.True(back.NoAds);
            Assert.True(PlayerProfile.FromJson("{bozuk") == null, "bozuk kayıt null");
        }

        [Test("AGE-02, AGE-03, AGE-04")]
        public static void AgeBands()
        {
            var today = new DateTime(2026, 11, 12);
            Assert.Equal(AgeBand.Blocked, AgePolicy.BandFor(2014, today));
            Assert.Equal(AgeBand.Teen, AgePolicy.BandFor(2012, today));
            Assert.Equal(AgeBand.Teen, AgePolicy.BandFor(2008, today));
            Assert.Equal(AgeBand.Adult, AgePolicy.BandFor(2007, today));
            Assert.Equal(AgeBand.Unknown, AgePolicy.BandFor(1900, today));
        }

        [Test("ADS-01..ADS-08")]
        public static void InterstitialRules()
        {
            var clock = NewClock();
            var m = LegacyAds(NewMeta(clock));
            var p = m.Profile;
            p.FirstSessionDone = false; // ilk oturumda da kurala göre gösterilir
            // 1–5 arası reklam yok: 5'i kazanınca CurrentLevel=6 → reklam
            var shown = new System.Collections.Generic.List<int>();
            for (int won = 1; won <= 16; won++)
            {
                p.CurrentLevel = won + 1;
                if (m.Ads.CanShowInterstitial(p, won, false) == InterstitialBlock.None) { shown.Add(p.CurrentLevel); m.Ads.OnInterstitialShown(p); }
                m.Ads.OnLevelCompleted(p);
            }
            Assert.Equal("6,9,12,15", string.Join(",", shown), "reklam yalnızca 6, 9, 12, 15'e geçmeden önce");

            // Tekrar oynanan eski bölüm ek reklam tetiklemez
            p.CurrentLevel = 17;
            Assert.Equal(InterstitialBlock.LevelGap, m.Ads.CanShowInterstitial(p, 4, false));
            // Kayıptan sonra asla
            p.CurrentLevel = 18;
            Assert.Equal(InterstitialBlock.AfterFail, m.Ads.CanShowInterstitial(p, 17, true));
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 17, false));
            // Reklam yüklenemezse kapı açık kalır: 18'de gösterilmeyen 18 kapısı 19'a geçerken gösterilir
            p.CurrentLevel = 19;
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 18, false));
            // Reklamsız paket
            p.NoAds = true;
            Assert.Equal(InterstitialBlock.NoAds, m.Ads.CanShowInterstitial(p, 18, false));
            p.NoAds = false;
            // İlk 5 bölümde hiç reklam yok
            var q = NewMeta(clock).Profile;
            for (int lvl = 2; lvl <= 5; lvl++) { q.CurrentLevel = lvl; Assert.Equal(InterstitialBlock.BeforeLevel, m.Ads.CanShowInterstitial(q, lvl - 1, false)); }
        }

        [Test("LIFE-INF")]
        public static void UnlimitedLivesAndTimeoutCostsLife()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            var p = m.Profile;
            int before = m.Lives.Count;
            m.Lives.GrantUnlimited(TimeSpan.FromMinutes(30));
            Assert.True(m.Lives.Unlimited);
            Assert.True(m.Lives.TryConsume());
            Assert.Equal(before, m.Lives.Count, "sınırsız canda harcanmaz");
            clock.Advance(TimeSpan.FromMinutes(31));
            Assert.False(m.Lives.Unlimited);
            p.GoldPass = true;
            Assert.False(m.Lives.Unlimited, "Altın Yol kalıcı sınırsız can vermez");
            Assert.True(SeasonPass.GoldReward(1).UnlimitedMinutes > 0, "Altın Yol süreli sınırsız can verir");
            p.GoldPass = false;
            // öğrenme döneminde süre dolması can götürmez; sonrasında götürür
            var run = m.StartLevel(TestLevels.Legacy1);
            int full = m.Lives.Count + 1;
            m.GiveUp(run, timedOut: true);
            Assert.Equal(full, m.Lives.Count, "öğrenmede süre dolması iade");
            var run2 = m.StartLevel(TestLevels.WithId(Region1[11], 25));
            int afterStart = m.Lives.Count;
            m.GiveUp(run2, timedOut: true);
            Assert.Equal(afterStart, m.Lives.Count, "21+ süre dolunca iade yok");
            // arayüz metni ile davranış aynı kuraldan: LossIsFree
            Assert.True(m.LossIsFree(run, true), "öğrenme + süre = bedava");
            Assert.False(m.LossIsFree(run2, true), "21+ süre = can gider");
            Assert.Equal(!m.Config.RestartCostsLife, m.LossIsFree(run, false), "öğrenmede yeniden başlat kurala bağlı");
        }

        [Test("ADS-12L")]
        public static void InterstitialStartsAt12With2MinGap()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            var p = m.Profile;
            p.CurrentLevel = 9;
            Assert.Equal(InterstitialBlock.BeforeLevel, m.Ads.CanShowInterstitial(p, 8, false), "12'den önce reklam yok");
            p.CurrentLevel = 12;
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 11, false));
            m.Ads.OnInterstitialShown(p);
            p.CurrentLevel = 15;
            clock.Advance(TimeSpan.FromSeconds(60));
            Assert.Equal(InterstitialBlock.TimeGap, m.Ads.CanShowInterstitial(p, 14, false), "2 dk dolmadan yok");
            clock.Advance(TimeSpan.FromSeconds(70));
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 14, false));
            Assert.Equal(InterstitialBlock.AfterFail, m.Ads.CanShowInterstitial(p, 14, true), "kayıptan sonra asla");
        }

        [Test("ADS-09")]
        public static void TeenSameCadenceAndChildrenNever()
        {
            var m = LegacyAds(NewMeta(age: AgeBand.Teen));
            var p = m.Profile;
            p.CurrentLevel = 6;
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 5, false));
            var k = LegacyAds(NewMeta(age: AgeBand.Blocked)).Profile;
            k.CurrentLevel = 6;
            Assert.Equal(InterstitialBlock.Blocked, m.Ads.CanShowInterstitial(k, 5, false));
        }

        [Test("ADS-10, ADS-11")]
        public static void RewardedCapAndGap()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            for (int i = 0; i < 20; i++)
            {
                Assert.True(m.Ads.CanShowRewarded(m.Profile), $"#{i}");
                m.Ads.OnRewardedEarned(m.Profile);
                Assert.False(m.Ads.CanShowRewarded(m.Profile), "30 sn ara");
                clock.Advance(TimeSpan.FromSeconds(31));
            }
            Assert.False(m.Ads.CanShowRewarded(m.Profile), "günlük 20");
            clock.Advance(TimeSpan.FromDays(1));
            Assert.True(m.Ads.CanShowRewarded(m.Profile), "ertesi gün");
        }

        [Test("RV-01")]
        public static void RewardedPlacementCapsCooldownAndFlags()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            var p = m.Profile;
            // günlük hediye yer başı 1
            Assert.True(m.Ads.CanShowRewarded(p, RvPlacement.DailyGift));
            m.Ads.OnRewardedEarned(p, RvPlacement.DailyGift);
            clock.Advance(TimeSpan.FromSeconds(31));
            Assert.False(m.Ads.CanShowRewarded(p, RvPlacement.DailyGift), "yer sınırı");
            Assert.True(m.Ads.CanShowRewarded(p, RvPlacement.Hint), "başka yer serbest");
            // 30 sn bekleme tüm yerlerde
            m.Ads.OnRewardedEarned(p, RvPlacement.Hint);
            Assert.False(m.Ads.CanShowRewarded(p, RvPlacement.Lives), "bekleme");
            clock.Advance(TimeSpan.FromSeconds(31));
            Assert.True(m.Ads.CanShowRewarded(p, RvPlacement.Lives));
            // uzak ayar: sınır ve kapatma
            m.Config.Apply("{\"rv_cap_hint\": 1, \"rv_on_lives\": 0, \"rewarded_gap_s\": 0, \"rv_hide_unloaded\": 0}");
            Assert.False(m.Ads.CanShowRewarded(p, RvPlacement.Hint), "uzak yer sınırı");
            Assert.False(m.Ads.CanShowRewarded(p, RvPlacement.Lives), "yer kapalı");
            Assert.False(m.Config.RewardedHideUnloaded);
            // ertesi gün yer sayaçları sıfırlanır
            clock.Advance(TimeSpan.FromDays(1));
            Assert.True(m.Ads.CanShowRewarded(p, RvPlacement.DailyGift), "ertesi gün");
            // NoAds ödüllüyü engellemez
            p.NoAds = true;
            Assert.True(m.Ads.CanShowRewarded(p, RvPlacement.WinDouble));
        }

        [Test("RV-02")]
        public static void RewardedSkipsNextInterstitialGate()
        {
            var clock = NewClock();
            var m = LegacyAds(NewMeta(clock));
            var p = m.Profile;
            p.CurrentLevel = 6;
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 5, false));
            m.Ads.OnRewardedEarned(p, RvPlacement.WinDouble);
            Assert.Equal(InterstitialBlock.AfterRewarded, m.Ads.CanShowInterstitial(p, 5, false));
            m.Ads.OnInterstitialSkipped(p);
            Assert.False(p.SkipNextInterstitial);
            clock.Advance(TimeSpan.FromMinutes(10));
            Assert.Equal(InterstitialBlock.LevelGap, m.Ads.CanShowInterstitial(p, 5, false), "kapı tüketildi");
            p.CurrentLevel = 9;
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 8, false), "sonraki kapı normal");
            // kayıptan sonra asla
            Assert.Equal(InterstitialBlock.AfterFail, m.Ads.CanShowInterstitial(p, 8, true));
            // bayrak kapatılabilir
            m.Config.Apply("{\"rv_skip_next_inter\": 0}");
            m.Ads.OnRewardedEarned(p, RvPlacement.Hint);
            clock.Advance(TimeSpan.FromMinutes(10));
            Assert.Equal(InterstitialBlock.None, m.Ads.CanShowInterstitial(p, 8, false));
        }

        [Test("RV-03")]
        public static void WeeklyChestOncePerWeekAndConfig()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            var p = m.Profile;
            int c0 = m.Wallet.Coins;
            Assert.True(m.Weekly.Available(p));
            Assert.Equal(600, m.Weekly.Open(p, true), "reklamla ×2");
            Assert.False(m.Weekly.Available(p));
            clock.Advance(TimeSpan.FromDays(7));
            Assert.True(m.Weekly.Available(p), "yeni hafta");
            m.Config.Apply("{\"weekly_chest_on\": 0, \"daily_gift_coins\": 70}");
            Assert.False(m.Weekly.Available(p), "kapatılabilir");
            Assert.Equal(70, m.Daily.OpenChest(p, false), "günlük hediye uzak ayar");
            Assert.Equal(c0 + 670, m.Wallet.Coins);
        }

        [Test("OFFER-01, OFFER-02")]
        public static void StarterOfferRealTimer()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            int at = m.Config.StarterPackLevel;   // 0.6.1: asıl tetik ilk kayıp (OnNeed); bölüm eşiği yedek
            m.Starter.OnLevelWon(m.Profile, at - 1);
            Assert.False(m.Starter.IsVisible(m.Profile));
            m.Starter.OnLevelWon(m.Profile, at);
            Assert.True(m.Starter.IsVisible(m.Profile));
            clock.Advance(TimeSpan.FromHours(47));
            Assert.Equal(1, (int)Math.Round(m.Starter.Remaining(m.Profile).TotalHours));
            clock.Advance(TimeSpan.FromHours(2));
            Assert.False(m.Starter.IsVisible(m.Profile));
            m.Starter.OnLevelWon(m.Profile, at + 1);
            Assert.False(m.Starter.IsVisible(m.Profile), "yeniden başlamaz");
            Assert.False(m.Starter.OnNeed(m.Profile), "kayıpta da yeniden başlamaz");
        }

        [Test("IAP-04, IAP-11, IAP-10")]
        public static void PurchasesIdempotentAndRefundable()
        {
            var m = NewMeta();
            Assert.Equal(PurchaseOutcome.Granted, m.ApplyPurchase(Skus.Coins3, "t1", 499));
            Assert.Equal(PurchaseOutcome.AlreadyProcessed, m.ApplyPurchase(Skus.Coins3, "t1", 499));
            Assert.Equal(6500, m.Wallet.Coins);
            m.Wallet.TrySpend(6000);
            m.ApplyRefund(Skus.Coins3);
            Assert.Equal(0, m.Wallet.Coins, "negatife inmez");
            m.ApplyPurchase(Skus.NoAds, "t2");
            m.ApplyRefund(Skus.NoAds);
            Assert.False(m.Profile.NoAds);
        }

        [Test("OFFER-03, IAP-05")]
        public static void StarterPackContentsAndRestore()
        {
            var m = NewMeta();
            m.ApplyPurchase(Skus.Starter, "s1", 199);
            Assert.Equal(2500, m.Wallet.Coins);
            Assert.Equal(3, m.Wallet.BoosterCount(Booster.Swap));
            Assert.True(m.Profile.IsNoAdsActive(m.Clock.UtcNow));
            Assert.False(m.Profile.IsNoAdsActive(m.Clock.UtcNow.AddHours(25)), "24 saat");

            var fresh = NewMeta();
            fresh.ApplyPurchase(Skus.NoAds, "r1", isRestore: true);
            fresh.ApplyPurchase(Skus.Starter, "r2", isRestore: true);
            Assert.True(fresh.Profile.NoAds);
            Assert.Equal(500, fresh.Wallet.Coins, "geri yüklemede tüketilebilir içerik yok");
        }

        [Test("PIG-03")]
        public static void PiggyBreakPurchase()
        {
            var m = NewMeta();
            for (int i = 0; i < 100; i++) m.Wallet.ApplyWin(1000 + i, 1, false, m.Config.Economy);
            int before = m.Wallet.Coins;
            m.ApplyPurchase(Skus.Piggy, "p1", 299);
            Assert.Equal(before + 2000, m.Wallet.Coins);
            Assert.Equal(0, m.Wallet.Piggy);
        }

        [Test("DAILY-01..DAILY-06")]
        public static void DailyPatternRewardOncePerDay()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            Assert.Equal(0, m.Daily.OnWin(m.Profile, 2), "3★ değilse ödül yok");
            Assert.Equal(100, m.Daily.OnWin(m.Profile, 3));
            Assert.Equal(0, m.Daily.OnWin(m.Profile, 3), "aynı gün ikinci kez yok");
            for (int d = 1; d < 7; d++) { clock.Advance(TimeSpan.FromDays(1)); m.Daily.OnWin(m.Profile, 3); }
            Assert.Equal(7, m.Profile.DailyStreak);
            Assert.Equal(1, m.Profile.StreakBadges.Count);
            clock.Advance(TimeSpan.FromDays(2));
            Assert.Equal(0, m.Daily.CurrentStreak(m.Profile), "seri kırıldı");
            var pick1 = m.Daily.PickLevel(Region1);
            Assert.True(ReferenceEquals(pick1, m.Daily.PickLevel(Region1)), "aynı gün aynı desen");
        }

        [Test("DAILY-02")]
        public static void ZenModeAutoUndoesInsteadOfFail()
        {
            var s = new GameSession(ThreeByThree()) { ZenMode = true };
            int undone = 0;
            s.AutoUndone += _ => undone++;
            s.Place(0, new Cell(0, 1));
            s.Place(2, new Cell(2, 0));
            Assert.Equal(SessionState.Playing, s.State);
            Assert.Equal(1, undone);
            Assert.Equal(4, s.Board.FilledCount, "son yerleşim geri alındı");
            Assert.True(s.Tray[2] != null, "domino tezgâha döndü");
        }

        [Test("STUCK-DEEP")]
        public static void AutoUndoGoesBackUntilEveryTrayPieceFits()
        {
            // 3×3: kare + iki domino. Birinci domino ortaya konunca kare artık hiçbir yere sığmaz; ikinci domino
            // tıkanmayı tetikler. Yalnızca son hamleyi sökmek yetmez (kare yine sığmaz), bu yüzden iki hamle sökülmeli.
            var lvl = Make(new[] { "KKK", "KKK", "KKK" },
                (S(0, 0, 0, 1, 1, 0, 1, 1), "K"), (S(0, 0, 0, 1), "K"), (S(0, 0, 0, 1), "K"));
            var s = new GameSession(lvl) { AutoUndoOnStuck = true };
            int undone = 0;
            s.AutoUndone += _ => undone++;
            s.Place(1, new Cell(1, 1));
            Assert.Equal(SessionState.Playing, s.State, "domino hâlâ sığıyor");
            s.Place(2, new Cell(0, 0));
            Assert.Equal(SessionState.Playing, s.State);
            Assert.Equal(1, undone);
            Assert.Equal(2, s.LastAutoUndoSteps, "iki hamle söküldü");
            Assert.Equal(0, s.Board.FilledCount);
            Assert.True(s.Board.FitsAnyRotation(s.Tray[0].Shape), "kare yeniden sığıyor");
        }

        [Test("STUCK-FORGIVE")]
        public static void FirstStuckIsForgivenSecondFails()
        {
            var s = new GameSession(ThreeByThree()) { StuckForgive = 1 };
            int undone = 0;
            s.AutoUndone += _ => undone++;
            s.Place(0, new Cell(0, 1));
            s.Place(2, new Cell(2, 0));
            Assert.Equal(SessionState.Playing, s.State, "ilk tıkanma kayıp değil");
            Assert.Equal(1, undone);
            Assert.Equal(0, s.StuckForgive);
            Assert.Equal(1, s.AutoUndoCount);
            var (fit, total) = s.TrayFit();
            Assert.True(total >= fit && total > 0);
            s.Place(2, new Cell(2, 0));
            Assert.Equal(SessionState.Failed, s.State, "ikinci tıkanma kayıp");
            Assert.True(s.ForgiveFail(), "Sakin mod kabulü kaybı bağışlar");
            Assert.Equal(SessionState.Playing, s.State);
            Assert.Equal(2, undone);
        }

        [Test("STUCK-FORGIVE-2")]
        public static void NormalLevelsGetOneForgiveDailyNone()
        {
            var m = NewMeta(new ManualClock(new DateTime(2026, 11, 13, 8, 0, 0), TimeSpan.FromHours(3)));
            m.Profile.CurrentLevel = 30;
            Assert.Equal(m.Config.StuckForgive, m.StartLevel(Region1[1]).Session.StuckForgive);
            Assert.True(m.Config.StuckForgive >= 1);
            Assert.Equal(0, m.StartLevel(Region1[1], true).Session.StuckForgive, "günlük desen zaten zen");
        }

        [Test("FREE-WEAVE")]
        public static void FreeWeaveIsZenAndRewardIsCappedPerDay()
        {
            var m = NewMeta(new ManualClock(new DateTime(2026, 11, 13, 8, 0, 0), TimeSpan.FromHours(3)));
            int lives = m.Lives.Count, attempts = m.Profile.AttemptsOf(Region1[5].Id);
            var run = m.StartFree(Region1[5], 3);
            Assert.True(run.IsFree && run.IsDaily, "zen kuralları");
            Assert.True(run.Session.ZenMode);
            Assert.Equal(lives, m.Lives.Count, "can harcanmaz");
            Assert.Equal(attempts, m.Profile.AttemptsOf(Region1[5].Id), "deneme sayılmaz");
            int before = m.Profile.Wallet.Ilmek, got = 0;
            for (int i = 0; i < FreeWeave.DailyIlmek + 4; i++) got += FreeWeave.OnWin(m.Profile, "2026-11-13");
            Assert.Equal(FreeWeave.DailyIlmek, got, "günlük sınır");
            Assert.Equal(before + FreeWeave.DailyIlmek, m.Profile.Wallet.Ilmek);
            Assert.Equal(0, FreeWeave.LeftToday(m.Profile, "2026-11-13"));
            Assert.Equal(1, FreeWeave.OnWin(m.Profile, "2026-11-14"), "ertesi gün yeniden");
            Assert.Equal(FreeWeave.DailyIlmek + 5, PlayerProfile.FromJson(m.Profile.ToJson()).FreeWeaveTotal);
        }

        [Test("RESET-BOARD")]
        public static void ResetBoardKeepsLayoutAndIsFreeInFirstMoves()
        {
            var m = NewMeta(new ManualClock(new DateTime(2026, 11, 13, 8, 0, 0), TimeSpan.FromHours(3)));
            var late = TestLevels.WithId(Region1[11], 25);
            m.Profile.CurrentLevel = late.Id;
            var run = m.StartLevel(late);
            int lives = m.Lives.Count, attempts = m.Profile.AttemptsOf(late.Id);
            Assert.True(m.ResetIsFree(run), "ilk hamlelerde bedava");
            var again = m.ResetBoard(run, paid: false);
            Assert.True(ReferenceEquals(run.Level, again.Level), "aynı düzen (renk ve yön değişmez)");
            Assert.True(!ReferenceEquals(run.Session, again.Session) && again.Session.PlacementCount == 0, "tezgâh başa döndü");
            Assert.True(ReferenceEquals(run.Ladder, again.Ladder), "devam merdiveni sıfırlanmaz");
            Assert.Equal(lives, m.Lives.Count, "can gitmez");
            Assert.Equal(attempts, m.Profile.AttemptsOf(late.Id), "deneme sayılmaz");
            Assert.Equal(m.Config.StuckForgive, again.Session.StuckForgive, "bağışlama hakkı yenilenir");
            Assert.Equal(m.Profile.CurrentLevel, late.Id, "bölüm ilerlemesi silinmez");
            // ücretli sıfırlama: yeni deneme sayılır
            m.GiveUp(again);
            var paid = m.ResetBoard(again, paid: true);
            Assert.Equal(attempts + 1, m.Profile.AttemptsOf(late.Id));
            Assert.True(ReferenceEquals(again.Level, paid.Level));
            Assert.Equal(lives - 1, m.Lives.Count, "kaybedilen can gitti, yenisi tutuluyor");
        }

        [Test("QUIT-RULE")]
        public static void QuitFollowsResetRule()
        {
            var m = NewMeta(new ManualClock(new DateTime(2026, 11, 13, 8, 0, 0), TimeSpan.FromHours(3)));
            var late = TestLevels.WithId(Region1[11], 25);
            m.Profile.CurrentLevel = late.Id;
            var run = m.StartLevel(late);
            Assert.True(m.QuitIsFree(run), "hamle yapmadan çıkış bedava");
            Assert.Equal(m.ResetIsFree(run), m.QuitIsFree(run), "çıkış = sıfırlama kuralı");
            var early = m.StartLevel(Region1[2]);
            Assert.True(m.QuitIsFree(early), "öğrenme bölümünde çıkış bedava");
        }

        [Test("PLAY-STYLE")]
        public static void PlayStylesChangeRulesNotLevels()
        {
            var m = NewMeta(new ManualClock(new DateTime(2026, 11, 13, 8, 0, 0), TimeSpan.FromHours(3)));
            var late = TestLevels.WithId(Region1[11], 25);
            m.Profile.CurrentLevel = 25;
            Assert.Equal(PlayStyle.Balanced, PlayStyles.Of(m.Profile));
            var bal = m.StartLevel(late).Session;
            Assert.True(!bal.AutoUndoOnStuck && bal.StuckForgive == m.Config.StuckForgive, "dengeli: bir bağış");
            PlayStyles.Set(m.Profile, PlayStyle.Calm);
            Assert.True(m.Profile.EasyMode && !m.Profile.MasterMode);
            Assert.True(m.StartLevel(late).Session.AutoUndoOnStuck, "sakin: hep geri alınır");
            PlayStyles.Set(m.Profile, PlayStyle.Master);
            Assert.True(!m.Profile.EasyMode && m.Profile.MasterMode);
            var mas = m.StartLevel(late).Session;
            Assert.True(!mas.AutoUndoOnStuck && mas.StuckForgive == 0, "usta: bağışlama yok");
            Assert.True(!m.StartLevel(Region1[11]).Session.AutoUndoOnStuck, "usta: öğrenme dönemi yardımı da yok");
            Assert.True(m.StartLevel(Region1[1]).Session.AutoUndoOnStuck, "eğitim bölümleri herkese yardımlı");
            var back = PlayerProfile.FromJson(m.Profile.ToJson());
            Assert.Equal(PlayStyle.Master, PlayStyles.Of(back));
            m.AcceptChurnHelp(25, "easy");
            Assert.Equal(PlayStyle.Calm, PlayStyles.Of(m.Profile), "sakin teklifi ustayı kapatır");
        }

        [Test("RACE-FILL")]
        public static void RaceGroupIsFilledWhenServerGroupIsSmall()
        {
            var clock = new ManualClock(new DateTime(2026, 11, 13, 8, 0, 0), TimeSpan.FromHours(3)); // Cuma 11:00 yerel
            var m = NewMeta(clock);
            m.Profile.RaceNickname = "Ay Işığı";
            var server = new System.Collections.Generic.List<RaceEntry>
            {
                new RaceEntry { Name = "Ay Işığı", Flags = 0, IsPlayer = true },
                new RaceEntry { Name = "Gerçek Oyuncu", Flags = 99 },
            };
            var g = m.Race.FillGroup(m.Profile, server);
            Assert.Equal(Race.GroupSize, g.Count, "grup hazır rakiplerle dolar");
            Assert.Equal(1, g.Count(x => x.IsPlayer), "oyuncu bir kez");
            Assert.Equal("Gerçek Oyuncu", g[0].Name, "gerçek oyuncular korunur");
            Assert.Equal(g.Count, g.Select(x => x.Name).Distinct().Count(), "ad tekrarı yok");
            Assert.Equal(Race.GroupSize, m.Race.FillGroup(m.Profile, null).Count, "sunucu yoksa yerel grup");
        }

        [Test("RACE-MID")]
        public static void NewRacerIsNotLastMidRace()
        {
            // Cumartesi öğlen katılan, 0 bayraklı oyuncu grubun sonunda başlamaz (önce 30/30'du)
            int worst = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var clock = new ManualClock(new DateTime(2026, 11, 14, 9, 0, 0), TimeSpan.FromHours(3));
                var m = NewMeta(clock);
                m.Profile.PlayerId = "p" + seed;
                m.Profile.RaceNickname = "Ay Işığı";
                var g = m.Race.BuildGroup(m.Profile);
                int rank = g.FindIndex(x => x.IsPlayer) + 1;
                worst = Math.Max(worst, rank);
                Assert.True(g[0].Flags >= 3, "yine de yarışılacak rakip var");
            }
            Assert.True(worst <= 27, "0 bayrakla en sonda değil: " + worst);
        }

        [Test("RACE-01..RACE-07")]
        public static void RaceWindowFlagsAndPrizes()
        {
            var clock = new ManualClock(new DateTime(2026, 11, 13, 6, 0, 0), TimeSpan.FromHours(3)); // Cuma 09:00 yerel
            var m = NewMeta(clock);
            Assert.False(m.Race.IsActive, "Cuma 10:00 öncesi");
            clock.Advance(TimeSpan.FromHours(2));
            Assert.True(m.Race.IsActive);
            Assert.True(m.Race.OnLevelWon(m.Profile, 1));
            Assert.False(m.Race.OnLevelWon(m.Profile, 2), "2. deneme bayrak yok");
            Assert.Equal(1, m.Race.Flags(m.Profile));

            var group = m.Race.BuildGroup(m.Profile);
            Assert.Equal(Race.GroupSize, group.Count);
            Assert.Equal(1, group.Count(g => g.IsPlayer));

            clock.Advance(TimeSpan.FromDays(3)); // Pazartesi
            Assert.False(m.Race.IsActive);
            var ranking = Race.Rank(new[]
            {
                new RaceEntry { Name = "A", Flags = 5, ReachedMs = 200 },
                new RaceEntry { Name = "B", Flags = 5, ReachedMs = 100 },
            });
            Assert.Equal("B", ranking[0].Name, "eşitlikte önce ulaşan");
        }

        [Test("RACE-07")]
        public static void RaceZeroFlagsNoPrize()
        {
            var clock = new ManualClock(new DateTime(2026, 11, 13, 9, 0, 0), TimeSpan.FromHours(3));
            var m = NewMeta(clock);
            m.Profile.RaceWeek = m.Race.WeekId;
            clock.Advance(TimeSpan.FromDays(2.6));
            var group = m.Race.BuildGroup(m.Profile);
            Assert.Equal((0, 0), m.Race.ClaimIfEnded(m.Profile, group));
        }

        [Test("PASS-01..PASS-04")]
        public static void SeasonPassProgressAndRollover()
        {
            var clock = NewClock();
            var m = NewMeta(clock);
            for (int i = 0; i < 25; i++) m.Pass.OnLevelWon(m.Profile);
            Assert.Equal(2, m.Pass.Level(m.Profile));
            Assert.Equal(5, m.Pass.SpoolsInLevel(m.Profile));
            Assert.True(m.Pass.CanClaim(m.Profile, 1, false));
            Assert.False(m.Pass.CanClaim(m.Profile, 3, false));
            Assert.False(m.Pass.CanClaim(m.Profile, 1, true), "altın yol kapalı");
            m.Pass.Claim(m.Profile, 1, false);
            Assert.False(m.Pass.CanClaim(m.Profile, 1, false), "ikinci kez yok");
            m.ApplyPurchase(Skus.GoldPass, "g1", 499);
            Assert.True(m.Pass.CanClaim(m.Profile, 1, true), "geçmiş altın ödüller");
            clock.Advance(TimeSpan.FromDays(SeasonPass.SeasonDays));
            m.Pass.Roll(m.Profile);
            Assert.Equal(0, m.Pass.Level(m.Profile));
            Assert.False(m.Profile.GoldPass);
        }

        [Test("META-01..META-05")]
        public static void HomeTasksCostAndOrder()
        {
            Assert.Equal(68, Home.TotalCost);   // ev 1: ilk alan 1–2, sonra 3–4 ilmek
            Assert.Equal(20, Home.Region1.Count);
            var m = NewMeta();
            var first = Home.NextTask(m.Profile);
            Assert.False(Home.Do(m.Profile, first), "ilmek yok");
            m.CompleteWin(WinLevel(m, Region1[0]));  // +3 ilmek
            Assert.True(Home.Do(m.Profile, first), "ilk görev 2–3 ilmek");
            m.CompleteWin(WinLevel(m, Region1[1]));  // +3 ilmek
            var second = Home.NextTask(m.Profile);
            Assert.True(Home.Do(m.Profile, second, "Hereke"));
            Assert.Equal("Hereke", m.Profile.HomeStyles[second.Id]);
            Assert.False(Home.ChangeStyle(m.Profile, second, "Yörük"), "PR4: diğer stiller coinli");
            Assert.True(Home.ChangeStyle(m.Profile, second, "Hereke"), "sahip olunan stile geçiş");
            int yi = System.Array.IndexOf(second.Styles, "Yörük");
            m.Profile.Wallet.AddCoins(5000);
            Assert.Equal(Decor.BuyResult.Bought, Decor.SelectOrBuy(m.Profile, m.Config, second, yi, out _));
            Assert.Equal(6 - Home.CostOf(first) - Home.CostOf(second), m.Wallet.Ilmek);
        }

        [Test("META-06")]
        public static void HousesChainAfterFirstIsDone()
        {
            Assert.True(Home.Houses.Count >= 4, "en az 4 mekân");
            foreach (var h in Home.Houses)
            {
                Assert.Equal(h.Areas.Length * 4, h.Tasks.Count, h.Name);
                Assert.True(h.Areas.Length >= 5, h.Name);
                Assert.Equal(h.Areas.Length, h.AreaArt.Length, h.Name);
            }
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var t in Home.All) Assert.True(ids.Add(t.Id), "tekil görev kimliği " + t.Id);
            var p = new PlayerProfile();
            Assert.False(Home.IsUnlocked(p, Home.Houses[1]));
            foreach (var t in Home.Houses[0].Tasks) p.HomeTasksDone.Add(t.Id);
            Assert.True(Home.IsUnlocked(p, Home.Houses[1]));
            Assert.Equal(Home.Houses[1], Home.CurrentHouse(p));
            Assert.Equal(Home.Houses[1].Tasks[0], Home.NextTask(p));
        }

        [Test("LVL-07")]
        public static void ReplayDoesNotAdvanceAndPaysHalf()
        {
            var m = NewMeta();
            var r1 = m.CompleteWin(WinLevel(m, Region1[0]));
            Assert.False(r1.IsReplay);
            Assert.Equal(2, m.Profile.CurrentLevel);
            int ilmek = m.Wallet.Ilmek, piggy = m.Wallet.Piggy;
            var r2 = m.CompleteWin(WinLevel(m, Region1[0]));
            Assert.True(r2.IsReplay);
            Assert.Equal(r1.Coins / 2, r2.Coins);
            Assert.Equal(2, m.Profile.CurrentLevel, "ilerleme değişmez");
            Assert.Equal(ilmek, m.Wallet.Ilmek, "yeni yıldız yoksa ilmek yok");
            Assert.Equal(piggy, m.Wallet.Piggy, "tekrarda kumbara yok");
            Assert.Equal(3, r2.PreviousBest);
        }

        [Test("LVL-08")]
        public static void HintsFadeWithLevel()
        {
            Assert.Equal(HintLevel.Full, HintPolicy.For(1, false, false));
            Assert.Equal(HintLevel.Glyph, HintPolicy.For(HintPolicy.GlyphFrom, false, false));
            Assert.Equal(HintLevel.None, HintPolicy.For(HintPolicy.NoneFrom, false, false));
            Assert.Equal(HintLevel.Full, HintPolicy.For(100, true, false), "kolay mod");
            Assert.Equal(HintLevel.Full, HintPolicy.For(100, false, true), "günün deseni");
        }

        [Test("SAVE-05")]
        public static void NewProfileFieldsRoundTrip()
        {
            var p = new PlayerProfile { EasyMode = true, IntroSeen = true };
            p.HousesIntroduced.Add("bag");
            var q = PlayerProfile.FromJson(p.ToJson());
            Assert.True(q.EasyMode);
            Assert.True(q.IntroSeen);
            Assert.True(q.HousesIntroduced.Contains("bag"));
        }

        [Test("NOTIF-01")]
        public static void NotificationPlanRespectsQuietHoursCapAndConfig()
        {
            var clock = new ManualClock(new DateTime(2026, 11, 12, 18, 30, 0), TimeSpan.FromHours(3)); // yerel 21:30
            var m = NewMeta(clock);
            m.GiveUp(m.StartLevel(Region1[11]));                      // 1 can gitti → 3 saat sonra (00:30) dolar
            var plan = NotificationPlanner.Plan(m);
            var lives = plan.Find(n => n.Kind == NotifKind.LivesFull);
            Assert.True(lives != null && lives.FireLocal == new DateTime(2026, 11, 13, 13, 0, 0), "gece dolan can → ertesi günün ilk uygun yuvası (öğle)");
            foreach (var g in plan.GroupBy(n => n.FireLocal.Date)) Assert.True(g.Count() <= 3, "günde en fazla 3");
            Assert.True(plan.All(n => n.FireLocal.Hour >= 9 && n.FireLocal.Hour < 22), "gece bildirim yok");
            m.Config.Apply("{\"notif_off\": \"LivesFull,Comeback3\"}");
            Assert.True(NotificationPlanner.Plan(m).All(n => n.Kind != NotifKind.LivesFull && n.Kind != NotifKind.Comeback3), "uzaktan kapatma");
            m.Profile.Notifications = false;
            Assert.Equal(0, NotificationPlanner.Plan(m).Count, "oyuncu kapattı");
        }

        [Test("NOTIF-02")]
        public static void NotificationRhythmThreeSlotsWithStory()
        {
            var clock = new ManualClock(new DateTime(2026, 11, 12, 4, 0, 0), TimeSpan.FromHours(3)); // yerel 07:00
            var m = NewMeta(clock);
            var plan = NotificationPlanner.Plan(m);
            var today = plan.Where(n => n.FireLocal.Date == new DateTime(2026, 11, 12)).ToList();
            Assert.Equal(3, today.Count, "sabah, öğle, akşam");
            Assert.Equal(9, today[0].FireLocal.Hour); Assert.Equal(13, today[1].FireLocal.Hour); Assert.Equal(20, today[2].FireLocal.Hour);
            Assert.Equal(NotifKind.Daily, today[0].Kind);
            Assert.True(today[1].Title.Contains("Nine") || today[1].Kind != NotifKind.Daily, "öğle: kaldığı yere göre hikâye");
            Assert.True(plan.Select(n => n.Id).Distinct().Count() == plan.Count, "kimlikler tekil");
            Assert.True(plan.Any(n => n.Kind == NotifKind.Comeback3) && plan.Any(n => n.Kind == NotifKind.Comeback7));
        }

        [Test("NOTIF-03")]
        public static void NotificationQuietAfterPlayAndThrottle()
        {
            var clock = new ManualClock(new DateTime(2026, 11, 12, 9, 0, 0), TimeSpan.FromHours(3)); // yerel 12:00, az önce oynadı
            var m = NewMeta(clock);
            var plan = NotificationPlanner.Plan(m);
            Assert.True(plan.All(n => n.FireLocal >= new DateTime(2026, 11, 12, 14, 0, 0)), "oynadıktan sonra 2 saat sessiz");
            m.Profile.NotifIgnored = 3;
            var thr = NotificationPlanner.Plan(m).Where(n => n.Id < 100).GroupBy(n => n.FireLocal.Date);
            Assert.True(thr.All(g => g.Count() == 1), "3 bildirim açılmadı → günde 1");
            m.Config.Apply("{\"notif_per_day\": 2}");
            m.Profile.NotifIgnored = 0;
            var two = NotificationPlanner.Plan(m).Where(n => n.Id < 100 && n.FireLocal.Date == new DateTime(2026, 11, 13)).ToList();
            Assert.Equal(2, two.Count, "uzaktan günde 2");
            Assert.True(two.Any(n => n.FireLocal.Hour == 13), "öğle (hikâye) önce kalır");
        }

        [Test("NOTIF-04")]
        public static void NotificationIgnoredCounterAndReask()
        {
            var p = new PlayerProfile();
            var plan = new System.Collections.Generic.List<PlannedNotification> {
                new PlannedNotification { FireLocal = new DateTime(2026, 11, 12, 13, 0, 0) },
                new PlannedNotification { FireLocal = new DateTime(2026, 11, 12, 20, 0, 0) },
                new PlannedNotification { FireLocal = new DateTime(2026, 11, 13, 9, 0, 0) } };
            NotificationPlanner.Remember(p, plan);
            NotificationPlanner.OnSessionStart(p, new DateTime(2026, 11, 12, 21, 0, 0), openedFromNotification: false);
            Assert.Equal(2, p.NotifIgnored, "tetiklenen iki bildirim açılmadı");
            NotificationPlanner.OnSessionStart(p, new DateTime(2026, 11, 13, 10, 0, 0), openedFromNotification: true);
            Assert.Equal(0, p.NotifIgnored, "bildirime dokununca sıfırlanır");
            var c = new NotifConfig();
            Assert.True(NotificationPlanner.ShouldAsk(p, c, "2026-11-12"));
            p.NotifAskCount = 1; p.NotifAskDay = "2026-11-12";
            Assert.False(NotificationPlanner.ShouldAsk(p, c, "2026-11-14"), "3 gün dolmadan sorma");
            Assert.True(NotificationPlanner.ShouldAsk(p, c, "2026-11-15"));
            p.NotifAskCount = 3;
            Assert.False(NotificationPlanner.ShouldAsk(p, c, "2026-12-30"), "en çok 3 kez");
            var q = PlayerProfile.FromJson(p.ToJson());
            Assert.Equal(3, q.NotifAskCount);
        }

        [Test("HINT-01")]
        public static void CoinHintGivesSolutionMoveAndCharges()
        {
            var m = NewMeta();
            var run = m.StartLevel(Region1[11]);
            int before = m.Wallet.Coins;
            var mv = m.BuyHint(run);
            Assert.True(mv != null, "ipucu var");
            Assert.Equal(before - m.Config.HintCoins, m.Wallet.Coins, "coin düştü");
            var anchorPiece = run.Session.Tray[mv.Slot];
            Assert.True(anchorPiece != null && mv.Cells.Count == anchorPiece.Shape.Cells.Count, "parça boyu tutuyor");
        }

        [Test("STUCK-01")]
        public static void EarlyLevelsAndEasyModeAutoUndoInsteadOfFail()
        {
            var m = NewMeta();
            Assert.True(m.StartLevel(Region1[1]).Session.AutoUndoOnStuck, "öğrenme bölümü");
            Assert.True(m.StartLevel(Region1[4]).Session.AutoUndoOnStuck, "ilk 5 bölüm öğrenme");
            Assert.True(!m.StartLevel(Region1[11]).Session.AutoUndoOnStuck, "0.6.1: 6. bölümden sonra otomatik geri alma yok");
            var late = TestLevels.WithId(Region1[11], 25);
            Assert.True(!m.StartLevel(late).Session.AutoUndoOnStuck, "normal bölüm");
            m.Profile.FailsByLevel[25] = 2;
            Assert.True(m.StartLevel(late).Session.AutoUndoOnStuck, "2 kayıptan sonra yardım");
            m.Profile.FailsByLevel.Remove(25);
            m.Profile.EasyMode = true;
            Assert.True(m.StartLevel(late).Session.AutoUndoOnStuck, "kolay mod");
        }

        [Test("LIFE-01")]
        public static void LivesConsumeOnStartRefundOnWinRegenHourly()
        {
            var m = NewMeta();
            var clock = (ManualClock)m.Clock;
            Assert.Equal(5, m.Lives.Count);
            m.GiveUp(m.StartLevel(Region1[0]), timedOut: true);
            Assert.Equal(5, m.Lives.Count, "ilk 10 bölümde süre dolması can götürmez");
            m.GiveUp(m.StartLevel(Region1[0]));
            Assert.Equal(4, m.Lives.Count, "yeniden başlatma 1 can götürür");
            m.Config.Apply("{\"restart_costs_life\": 0}");
            m.GiveUp(m.StartLevel(Region1[0]));
            Assert.Equal(4, m.Lives.Count, "uzak ayarla kapatılabilir");
            m.Config.Apply("{\"restart_costs_life\": 1}");
            m.Lives.Refill();
            var run = m.StartLevel(Region1[11]);
            Assert.Equal(4, m.Lives.Count, "başlarken 1 can");
            m.GiveUp(run);
            Assert.Equal(4, m.Lives.Count, "pes etmek ek can yakmaz");
            for (int i = 0; i < 4; i++) m.StartLevel(Region1[11]);
            Assert.Equal(0, m.Lives.Count);
            Assert.False(m.Lives.CanPlay);
            Assert.True(m.Lives.NextIn.TotalMinutes > 29 && m.Lives.NextIn.TotalMinutes <= 30, "sıradaki can 30 dk");
            Assert.True(m.Lives.FullIn.TotalMinutes > 149 && m.Lives.FullIn.TotalMinutes <= 150, "5 can 2,5 saat");
            clock.Advance(System.TimeSpan.FromMinutes(29));
            Assert.Equal(0, m.Lives.Count, "süre dolmadan can yok");
            clock.Advance(System.TimeSpan.FromMinutes(32));
            Assert.Equal(2, m.Lives.Count, "her 30 dk'da 1 can");
            Assert.True(m.Lives.NextIn.TotalMinutes < 30, "sayaç devam eder");
            clock.Advance(System.TimeSpan.FromHours(3));
            Assert.Equal(5, m.Lives.Count, "en fazla Max");
            m.Config.Apply("{\"lives_refill_min\": 20}");
            Assert.Equal(20.0, m.Config.Lives.RefillMinutes, "uzaktan ayar");
            m.CompleteWin(WinLevel(m, Region1[11]));
            Assert.Equal(5, m.Lives.Count, "kazanınca iade");
        }

        [Test("LIFE-02")]
        public static void LivesRefillAndClockRollback()
        {
            var m = NewMeta();
            var clock = (ManualClock)m.Clock;
            for (int i = 0; i < 3; i++) m.StartLevel(Region1[0]);
            m.Wallet.AddCoins(1000);
            Assert.True(m.Lives.TryRefillWithCoins(m.Wallet));
            Assert.Equal(5, m.Lives.Count);
            m.StartLevel(Region1[0]);
            clock.Advance(System.TimeSpan.FromHours(-10)); // saat geri alındı
            Assert.Equal(4, m.Lives.Count, "geri saat can vermez");
            Assert.Equal(PurchaseOutcome.Granted, m.ApplyPurchase(Skus.Lives, "tx-l1"));
            Assert.Equal(5, m.Lives.Count);
            var p = PlayerProfile.FromJson(m.Profile.ToJson());
            Assert.Equal(5, p.Lives);
            Assert.Equal(PurchaseOutcome.Granted, m.ApplyPurchase(Skus.Lives7, "tx-l7"));
            Assert.True(m.Lives.Unlimited && m.Lives.UnlimitedLeft.TotalDays > 6.9, "7 gün sınırsız can");
        }

        [Test("FAIL-09")]
        public static void ThirdConsecutiveGiveUpGiftsUndoOnce()
        {
            var m = NewMeta();
            var l = Region1[6]; // bölüm 7 → Geri Al açık
            var run = m.StartLevel(l);
            Assert.False(m.GiveUp(run));
            run = m.StartLevel(l);
            Assert.False(m.GiveUp(run));
            run = m.StartLevel(l);
            int before = m.Wallet.BoosterCount(Booster.Undo);
            Assert.True(m.WillGiftUndoOnGiveUp(run));
            Assert.True(m.GiveUp(run));
            Assert.Equal(before + 1, m.Wallet.BoosterCount(Booster.Undo));
            run = m.StartLevel(l);
            Assert.False(m.GiveUp(run), "bölüm başına 1 kez");
            Assert.Equal(4, m.Profile.AttemptsOf(7));
        }

        [Test("CFG-01..CFG-04")]
        public static void RemoteConfigOverridesOnlyGivenKeys()
        {
            var c = GameConfig.Default;
            c.Apply("{\"continue_prices\":[700,1500,2500],\"inter_first_gate\":20,\"booster_prices\":{\"undo\":250}}");
            Assert.Equal(700, c.Economy.ContinuePrice(0));
            Assert.Equal(20, c.InterFromLevel);
            Assert.Equal(250, c.Economy.BoosterPrice[Booster.Undo]);
            Assert.Equal(400, c.Economy.BoosterPrice[Booster.Swap]);
            c.Apply("bozuk json");
            Assert.Equal(20, c.InterFromLevel, "bozuk config değeri bozmaz");
        }

        [Test("INT-04")]
        public static void TrustedClockIgnoresDeviceClockChange()
        {
            var device = NewClock();
            var trusted = new TrustedClock(device);
            trusted.Sync(new DateTime(2026, 11, 12, 12, 0, 0));
            device.UtcNow = device.UtcNow.AddDays(1); // oyuncu saati ileri aldı… ama fark sabit kalır
            Assert.Equal(new DateTime(2026, 11, 13, 12, 0, 0), trusted.UtcNow);
            trusted.Sync(new DateTime(2026, 11, 12, 12, 0, 5)); // tekrar senkron → gerçek zaman
            Assert.Equal(new DateTime(2026, 11, 12, 12, 0, 5), trusted.UtcNow);
        }

        [Test("SAVE-03")]
        public static void CloudMergeKeepsFurthestProgressAndPurchases()
        {
            var a = new PlayerProfile { MaxLevelReached = 10 };
            var b = new PlayerProfile { MaxLevelReached = 6, NoAds = true };
            b.Wallet.AddCoins(1000);
            var merged = PlayerProfile.Merge(a, b);
            Assert.Equal(10, merged.MaxLevelReached);
            Assert.True(merged.NoAds);
            Assert.Equal(1500, merged.Wallet.Coins);
        }
    }
}
