using System.Linq;

namespace Kilim.Core.Tests
{
    /// <summary>Köy Meydanı avantajları, Kilim Tezgâhı ve sıradaki ilmek hedefi.</summary>
    public static class VillageLoomTests
    {
        private static void FinishHouses(PlayerProfile p, int count)
        {
            foreach (var h in Home.Houses.Take(count)) foreach (var t in h.Tasks) p.HomeTasksDone.Add(t.Id);
        }

        private static void FinishArea(PlayerProfile p, string key)
        {
            var h = Village.House;
            int i = System.Array.IndexOf(h.AreaArt, key);
            foreach (var t in h.Tasks.Skip(i * 4).Take(4)) p.HomeTasksDone.Add(t.Id);
        }

        [Test("VIL-01")]
        public static void VillageFollowsKonakAndHasSixBuildings()
        {
            var h = Village.House;
            Assert.True(h != null, "köy mekânı var");
            Assert.Equal("konak", Home.Houses[Home.Houses.IndexOf(h) - 1].Id, "konaktan sonra");
            Assert.Equal(6, h.Areas.Length);
            Assert.Equal(24, h.Tasks.Count);
            foreach (var k in Village.Keys) Assert.True(Village.PerkText.ContainsKey(k), "avantaj metni " + k);
            var p = new PlayerProfile();
            FinishHouses(p, 4);
            Assert.True(Home.IsUnlocked(p, h));
            Assert.Equal(h.Tasks[0], Home.NextTask(p), "konaktan sonra köy görevi gelir (içerik bitmez)");
            Assert.True(h.Tasks.All(t => Home.CostOf(t) >= 7), "köy görevleri konaktan pahalı");
        }

        [Test("VIL-02")]
        public static void PerksTurnOnOnlyWhenBuildingDone()
        {
            var p = new PlayerProfile();
            FinishHouses(p, 4);
            Assert.False(Village.Has(p, Village.Kahve));
            Assert.Equal(0, Village.CoinBonus(p, 100));
            FinishArea(p, Village.Kahve);
            Assert.True(Village.Has(p, Village.Kahve));
            int before = p.Wallet.Coins;
            Assert.Equal(10, Village.CoinBonus(p, 100));
            Assert.Equal(before + 10, p.Wallet.Coins);
            FinishArea(p, Village.Pazar);
            Assert.Equal(80, Village.DecorPrice(p, 100));
        }

        [Test("VIL-03")]
        public static void DailyPerksOncePerDay()
        {
            var p = new PlayerProfile();
            Assert.Equal(null, Village.ClaimFirin(p, "2026-12-04"), "fırın yokken hediye yok");
            FinishArea(p, Village.Firin);
            Assert.True(Village.ClaimFirin(p, "2026-12-04").HasValue);
            Assert.Equal(null, Village.ClaimFirin(p, "2026-12-04"), "günde bir");
            Assert.True(Village.ClaimFirin(p, "2026-12-05").HasValue, "ertesi gün yine");
            var clock = new ManualClock(new System.DateTime(2026, 12, 4, 9, 0, 0, System.DateTimeKind.Utc));
            var lives = new Lives(p, clock, new LivesConfig());
            FinishArea(p, Village.Cesme);
            Assert.False(Village.ClaimCesme(p, "2026-12-04", lives), "canlar doluyken harcanmaz");
            p.Lives = 1;
            Assert.True(Village.ClaimCesme(p, "2026-12-04", lives));
            Assert.True(lives.IsFull);
            p.Lives = 1;
            Assert.False(Village.ClaimCesme(p, "2026-12-04", lives), "günde bir");
        }

        [Test("VIL-04")]
        public static void MillGivesIlmekEveryThirdNewWin()
        {
            var p = new PlayerProfile();
            Assert.Equal(0, Village.OnNewLevelWon(p));
            FinishArea(p, Village.Degirmen);
            int got = 0;
            for (int i = 0; i < 6; i++) got += Village.OnNewLevelWon(p);
            Assert.Equal(2, got);
            Assert.Equal(2, p.Wallet.Ilmek);
        }

        [Test("VIL-05")]
        public static void BuildingsUpgradeWithCoinsAndPerksGrow()
        {
            var p = new PlayerProfile();
            Assert.Equal(0, Village.Level(p, Village.Kahve), "bitmemiş yapı seviye 0");
            Assert.False(Village.Upgrade(p, Village.Kahve), "bitmemiş yapı geliştirilemez");
            FinishArea(p, Village.Kahve);
            Assert.Equal(1, Village.Level(p, Village.Kahve));
            Assert.Equal(6000, Village.NextCost(p, Village.Kahve));
            p.Wallet.TrySpend(p.Wallet.Coins);   // başlangıç coin'ini sıfırla
            p.Wallet.AddCoins(5999);
            Assert.False(Village.Upgrade(p, Village.Kahve), "coin yetmezse olmaz");
            p.Wallet.AddCoins(1);
            Assert.True(Village.Upgrade(p, Village.Kahve));
            Assert.Equal(0, p.Wallet.Coins, "bedel düşüldü");
            Assert.Equal(2, Village.Level(p, Village.Kahve));
            Assert.Equal(20, Village.CoinBonus(p, 100), "kahvehane %20");
            p.Wallet.AddCoins(15000);
            Assert.True(Village.Upgrade(p, Village.Kahve));
            Assert.Equal(3, Village.Level(p, Village.Kahve));
            Assert.Equal(0, Village.NextCost(p, Village.Kahve), "en yüksek seviye");
            p.Wallet.AddCoins(20000);
            Assert.False(Village.Upgrade(p, Village.Kahve), "seviye 3'ten öte yok");

            FinishArea(p, Village.Pazar); p.VillageLv[Village.Pazar] = 2;
            Assert.Equal(60, Village.DecorPrice(p, 100), "pazar seviye 3: %40");
            FinishArea(p, Village.Degirmen); p.VillageLv[Village.Degirmen] = 2;
            Assert.Equal(1, Village.OnNewLevelWon(p), "değirmen seviye 3: her bölüm");

            // Kayıt ve bulut birleştirmede seviye kaybolmaz
            var back = PlayerProfile.FromJson(p.ToJson());
            Assert.Equal(3, Village.Level(back, Village.Kahve));
            var fresh = new PlayerProfile(); FinishArea(fresh, Village.Kahve); fresh.MaxLevelReached = 999;
            var merged = PlayerProfile.Merge(fresh, p);
            Assert.Equal(3, Village.Level(merged, Village.Kahve));
        }

        [Test("VIL-06")]
        public static void UpgradedCesmeGivesUnlimitedEvenWhenFull()
        {
            var p = new PlayerProfile();
            var clock = new ManualClock(new System.DateTime(2026, 12, 4, 9, 0, 0, System.DateTimeKind.Utc));
            var lives = new Lives(p, clock, new LivesConfig());
            FinishArea(p, Village.Cesme); p.VillageLv[Village.Cesme] = 1;
            Assert.True(lives.IsFull);
            Assert.True(Village.ClaimCesme(p, "2026-12-04", lives), "seviye 2: doluyken de sınırsız can");
            Assert.True(lives.Unlimited);
        }

        [Test("KAP-01")]
        public static void CappadociaFollowsVillageAndCostsMore()
        {
            var kap = Home.Houses.FirstOrDefault(h => h.Id == "kapadokya");
            Assert.True(kap != null, "Kapadokya var");
            Assert.Equal(Home.Houses.IndexOf(Village.House) + 1, Home.Houses.IndexOf(kap), "köyden sonra gelir");
            Assert.Equal(20, kap.Tasks.Count);
            Assert.True(kap.Tasks.Min(t => Home.CostOf(t)) > Village.House.Tasks.Max(t => Home.CostOf(t)) - 1, "köyden pahalı");
            var p = new PlayerProfile();
            FinishHouses(p, Home.Houses.IndexOf(kap));
            Assert.Equal(kap.Tasks[0], Home.NextTask(p), "köy bitince Kapadokya görevi gelir");
            Assert.True(Home.IsUnlocked(p, kap));
        }

        private static void FinishKap(PlayerProfile p, string key)
        {
            var h = Cappadocia.House;
            int i = System.Array.IndexOf(h.AreaArt, key);
            foreach (var t in h.Tasks.Skip(i * 4).Take(4)) p.HomeTasksDone.Add(t.Id);
        }

        [Test("KAP-02")]
        public static void CappadociaPerksWork()
        {
            var p = new PlayerProfile();
            foreach (var k in Cappadocia.House.AreaArt) Assert.True(Cappadocia.PerkText.ContainsKey(k), "avantaj metni " + k);
            Assert.Equal(0, Cappadocia.OnNewLevelWon(p, 3).coins, "alan bitmeden avantaj yok");
            FinishKap(p, Cappadocia.Peri);
            Assert.Equal(Cappadocia.PeriCoins, Cappadocia.OnNewLevelWon(p, 3).coins);
            Assert.Equal(0, Cappadocia.OnNewLevelWon(p, 2).coins, "yalnız 3 yıldızda");
            FinishKap(p, Cappadocia.Guvercin);
            int gifts = 0;
            for (int i = 0; i < 10; i++) if (Cappadocia.OnNewLevelWon(p, 1).booster != null) gifts++;
            Assert.Equal(2, gifts, "her 5 bölümde bir");
            Assert.False(Cappadocia.ClaimMagara(p, "2026-12-08"));
            FinishKap(p, Cappadocia.Magara);
            int h0 = p.FreeHints;
            Assert.True(Cappadocia.ClaimMagara(p, "2026-12-08"));
            Assert.Equal(h0 + 1, p.FreeHints);
            Assert.False(Cappadocia.ClaimMagara(p, "2026-12-08"), "günde bir");
            FinishKap(p, Cappadocia.Balon);
            int c0 = p.Wallet.Coins;
            Assert.True(Cappadocia.ClaimBalon(p, "2026-12-08"));
            Assert.Equal(c0 + Cappadocia.BalonCoins, p.Wallet.Coins);
            Assert.Equal(0, Cappadocia.LoomBonus(p, 200));
            FinishKap(p, Cappadocia.Comlek);
            Assert.Equal(100, Cappadocia.LoomBonus(p, 200));
            var back = PlayerProfile.FromJson(p.ToJson());
            Assert.Equal(p.DoveWins, back.DoveWins);
            Assert.Equal("2026-12-08", back.PerkMagaraDay);
        }

        [Test("KAP-03")]
        public static void LettersFlowWithLevelsAndArrive()
        {
            var p = new PlayerProfile();
            Assert.Equal(0, Journey.Earned(p).Count, "başta mektup yok");
            p.CurrentLevel = Journey.FirstLevel;
            Assert.Equal(1, Journey.Earned(p).Count);
            Assert.Equal(Journey.FirstLevel + Journey.Every, Journey.NextLetterLevel(p));
            p.CurrentLevel = 300;   // çok ileride: yol mektuplarının hepsi, tek tek okunur
            Assert.Equal(Journey.Road.Length, Journey.Unread(p));
            Assert.Equal(1, Journey.NextUnread(p).No);
            Journey.MarkRead(p);
            Assert.Equal(2, Journey.NextUnread(p).No);
            Assert.True(Cappadocia.TasksLeft(p) > 0);
            FinishHouses(p, Home.Houses.IndexOf(Cappadocia.House));
            Assert.Equal(0, Cappadocia.TasksLeft(p));
            Assert.Equal(Journey.Road.Length + 1, Journey.Earned(p).Count, "Kapadokya açılınca karşılama mektubu");
            FinishKap(p, Cappadocia.Peri);
            Assert.Equal(Journey.Road.Length + 2, Journey.Earned(p).Count, "alan bitince teyzeden mektup");
            Assert.Equal(1f, Cappadocia.RoadProgress(p));
        }

        [Test("LOOM-01")]
        public static void LoomUnlocksAfterKonakAndNeverEnds()
        {
            var p = new PlayerProfile();
            Assert.False(Loom.Unlocked(p));
            FinishHouses(p, 4);
            Assert.True(Loom.Unlocked(p));
            p.Wallet.AddIlmek(10000);
            int completed = 0;
            for (int i = 0; i < 200; i++)
            {
                var r = Loom.Weave(p);
                Assert.True(r.Ok, "her aşama dokunur");
                if (r.Completed) { completed++; Assert.True(r.Coins > 0 && r.Boosters.Length > 0, "kilim ödülü"); }
            }
            Assert.True(completed > Loom.Kilims.Length, "12 desenden sonra da devam eder");
            Assert.True(Loom.Round(p) >= 1);
            Assert.True(Loom.BaseCost(p.LoomIndex) <= 12, "maliyet tavanı");
        }

        [Test("LOOM-EARLY")]
        public static void LoomOpensAtLevel12AndHousesGateNextKilims()
        {
            var p = new PlayerProfile();
            p.CurrentLevel = Loom.OpenFromLevel - 1;
            Assert.False(Loom.Unlocked(p));
            p.CurrentLevel = Loom.OpenFromLevel;
            Assert.True(Loom.Unlocked(p));
            Assert.True(Loom.GatedBy(p) == null, "ilk kilim hemen dokunur");
            Assert.Equal(3, Loom.Stages(0));
            p.Wallet.AddIlmek(1000);
            int spent = 0;
            while (p.LoomIndex == 0) { int c = Loom.StageCost(p); Assert.True(Loom.Weave(p).Ok); spent += c; }
            Assert.True(spent <= 6, "ilk kilim ucuz");
            Assert.True(Loom.GatedBy(p) == Home.Houses[0], "ikinci kilim ilk ev bitince");
            Assert.False(Loom.CanWeave(p));
            Assert.False(Loom.Weave(p).Ok, "kilitliyken ilmek harcanmaz");
            Assert.Equal(1000 - spent, p.Wallet.Ilmek);
            Assert.True(Goals.Next(p) != null && Goals.Next(p).Kind == "task", "hedef evde kalır");
            FinishHouses(p, 1);
            Assert.True(Loom.GatedBy(p) == null);
            Assert.True(Loom.Weave(p).Ok);
        }

        [Test("LOOM-02")]
        public static void LoomSpendsAndRespectsWallet()
        {
            var p = new PlayerProfile();
            FinishHouses(p, 4);
            int cost = Loom.StageCost(p);
            p.Wallet.AddIlmek(cost - 1);
            Assert.False(Loom.CanWeave(p));
            Assert.False(Loom.Weave(p).Ok, "yetersiz ilmek");
            Assert.Equal(0, p.LoomStage);
            p.Wallet.AddIlmek(1);
            Assert.True(Loom.Weave(p).Ok);
            Assert.Equal(1, p.LoomStage);
            Assert.Equal(0, p.Wallet.Ilmek);
            FinishArea(p, Village.Dugun);
            Assert.True(Loom.StageCost(p) < cost, "düğün meydanı indirimi");
        }

        [Test("LOOM-03")]
        public static void LoomStateRoundTrips()
        {
            var p = new PlayerProfile { LoomIndex = 7, LoomStage = 2, MillWins = 5, PerkFirinDay = "2026-12-04", PerkCesmeDay = "2026-12-03" };
            var q = PlayerProfile.FromJson(p.ToJson());
            Assert.Equal(7, q.LoomIndex);
            Assert.Equal(2, q.LoomStage);
            Assert.Equal(5, q.MillWins);
            Assert.Equal("2026-12-04", q.PerkFirinDay);
            Assert.Equal("2026-12-03", q.PerkCesmeDay);
        }

        [Test("GOAL-01")]
        public static void GoalAlwaysExistsAfterKonak()
        {
            var p = new PlayerProfile();
            var g = Goals.Next(p);
            Assert.Equal("task", g.Kind);
            foreach (var h in Home.Houses) foreach (var t in h.Tasks) p.HomeTasksDone.Add(t.Id);
            g = Goals.Next(p);
            Assert.True(g != null, "tüm evler bitse de hedef var");
            Assert.Equal("loom", g.Kind);
            Assert.True(g.Cost > 0);
        }
    }
}
