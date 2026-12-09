using System;
using System.Linq;

namespace Kilim.Core.Tests
{
    public static class EventTests
    {
        private static readonly DateTime Before = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Day1 = new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Day4 = new DateTime(2026, 12, 29, 9, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime AfterEnd = new DateTime(2027, 1, 5, 9, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Gone = new DateTime(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc);

        [Test("EV-01")]
        public static void AllWinterPatternsAreValidAndSolvable()
        {
            for (int d = 0; d < NarEvent.Days; d++)
            {
                var l = NarEvent.Pattern(d);
                Assert.True(l != null, $"Kış Deseni {d + 1} üretilemedi");
                Assert.True(LevelGenerator.Verify(l), $"Kış Deseni {d + 1} çözülemiyor");
                Assert.Equal(NarEvent.LevelIdBase + d, l.Id);
            }
            Assert.True(ReferenceEquals(NarEvent.Pattern(3), NarEvent.Pattern(3)), "deterministik ve önbellekli");
        }

        [Test("EV-02")]
        public static void PhasesFollowServerDatesAndTesters()
        {
            var c = new EventConfig(); var p = new PlayerProfile();
            Assert.Equal(EventPhase.Off, NarEvent.Phase(c, p, Before));
            Assert.Equal(EventPhase.Live, NarEvent.Phase(c, p, Day1));
            Assert.Equal(EventPhase.Claim, NarEvent.Phase(c, p, AfterEnd), "bitişten sonra 2 gün yalnızca ödül");
            Assert.Equal(EventPhase.Off, NarEvent.Phase(c, p, Gone));
            c.Testers.Add(p.PlayerId);
            Assert.Equal(EventPhase.Live, NarEvent.Phase(c, p, Before), "test grubu erken görür");
            c.On = false;
            Assert.Equal(EventPhase.Off, NarEvent.Phase(c, p, Day1), "tek ayarla kapanır");
        }

        [Test("EV-03")]
        public static void TokensPatternsAndClaims()
        {
            var clock = new ManualClock(Day4, TimeSpan.FromHours(3));
            var m = MetaTests.NewMeta(clock);
            var c = m.Config.Event; var p = m.Profile;
            Assert.Equal(3, NarEvent.OnLevelWin(c, p, Day4, 3, replay: false));
            Assert.Equal(1, NarEvent.OnLevelWin(c, p, Day4, 3, replay: true));
            Assert.Equal(4, NarEvent.OpenDays(c, p, Day4));
            Assert.Equal(5, NarEvent.OnPatternWin(c, p, Day4, 0));
            Assert.Equal(0, NarEvent.OnPatternWin(c, p, Day4, 0), "aynı gün ikinci kez ödül yok");
            Assert.Equal(0, NarEvent.OnPatternWin(c, p, Day4, 6), "henüz açılmamış gün");
            Assert.Equal(9, p.EventTokens);
            Assert.Equal(1, NarEvent.Claimable(c, p, Day4));
            int coins = p.Wallet.Coins;
            var r = NarEvent.Claim(m, 0);
            Assert.True(r != null && p.Wallet.Coins == coins + 150);
            Assert.True(NarEvent.Claim(m, 0) == null, "iki kez alınmaz");
            Assert.True(NarEvent.Claim(m, 1) == null, "eşiğe ulaşmadan alınmaz");
            Assert.Equal((1, 11), NarEvent.Next(c, p));
            var q = PlayerProfile.FromJson(p.ToJson());
            Assert.Equal(9, q.EventTokens); Assert.Equal(1, q.EventClaimed); Assert.Equal(1, q.EventDone);
        }

        [Test("EV-04")]
        public static void FinalRewardKilimAndNewEventResets()
        {
            var clock = new ManualClock(AfterEnd, TimeSpan.FromHours(3));
            var m = MetaTests.NewMeta(clock);
            var p = m.Profile; var c = m.Config.Event;
            p.EventId = c.Id; p.EventTokens = 999;
            Assert.Equal(0, NarEvent.OnLevelWin(c, p, AfterEnd, 3, false), "ödül döneminde tane toplanmaz");
            Assert.True(NarEvent.Claim(m, 7) != null && p.Cosmetics.Contains(NarEvent.KilimCosmetic), "son ödül: Nar Kilimi");
            m.Config.Apply("{\"event_id\":\"kis2027\",\"event_start\":\"2027-12-25T21:00:00Z\",\"event_end\":\"2028-01-04T21:00:00Z\"}");
            NarEvent.Ensure(m.Config.Event, p);
            Assert.Equal(0, p.EventTokens, "yeni etkinlikte sıfırdan");
            Assert.True(p.Cosmetics.Contains(NarEvent.KilimCosmetic), "kazanılan kilim kalır");
        }

        [Test("EV-06")]
        public static void EventTakesTheNoonNotification()
        {
            var clock = new ManualClock(new DateTime(2026, 12, 26, 5, 0, 0, DateTimeKind.Utc), TimeSpan.FromHours(3)); // yerel 08:00, 1. gün
            var m = MetaTests.NewMeta(clock);
            var plan = NotificationPlanner.Plan(m);
            var noon = plan.Find(n => n.FireLocal == new DateTime(2026, 12, 26, 13, 0, 0));
            Assert.True(noon != null && noon.Kind == NotifKind.Event && noon.Deeplink == "event", "etkinlik öğle yuvasını alır");
            Assert.True(plan.Count(n => n.FireLocal.Date == new DateTime(2026, 12, 26)) <= 3, "günde 3 kuralı bozulmaz");
        }

        [Test("PASS-10")]
        public static void MasterRoundOpensAfterClaimsThenBonusChests()
        {
            var clock = new ManualClock(new DateTime(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc), TimeSpan.FromHours(3));
            var m = MetaTests.NewMeta(clock);
            var p = m.Profile; var pass = m.Pass;
            for (int i = 0; i < 305; i++) pass.OnLevelWon(p);
            Assert.Equal(SeasonPass.Levels, pass.Level(p));
            Assert.Equal(0, p.PassRound, "alınmamış ödül varken Usta Yolu açılmaz (ödül kaybolmasın)");
            for (int l = 1; l <= SeasonPass.Levels; l++) pass.Claim(p, l, false);
            Assert.Equal(1, p.PassRound, "son ödül alınınca Usta Yolu açıldı");
            Assert.Equal(0, pass.Level(p), "yeni yolun 1. seviyesine 5 makara devretti");
            Assert.Equal(5, pass.SpoolsInLevel(p));
            Assert.True(SeasonPass.FreeReward(10, 1).Coins > SeasonPass.FreeReward(10, 0).Coins, "Usta Yolu ödülleri daha büyük");
            Assert.True(SeasonPass.GoldReward(30, pass.Theme, 1).Coins > SeasonPass.GoldReward(30, pass.Theme, 0).Coins);
            Assert.Equal(0, pass.BonusAvailable(p));
            for (int i = 0; i < 295; i++) pass.OnLevelWon(p);
            Assert.Equal(SeasonPass.Levels, pass.Level(p));
            for (int l = 1; l <= SeasonPass.Levels; l++) pass.Claim(p, l, false);
            Assert.Equal(1, p.PassRound, "üçüncü tur yok");
            for (int i = 0; i < 23; i++) pass.OnLevelWon(p);
            Assert.Equal(2, pass.BonusAvailable(p), "Usta Yolu'ndan sonra her 10 bölüm 1 sandık");
            Assert.Equal(3, pass.BonusProgress(p));
            int coins = p.Wallet.Coins;
            Assert.True(pass.ClaimBonus(p) != null && p.Wallet.Coins == coins + 150);
            p.GoldPass = true;
            var r = pass.ClaimBonus(p);
            Assert.True(r != null && r.Coins == 400 && r.Booster != null, "Altın Yol'da zengin sandık");
            var back = PlayerProfile.FromJson(p.ToJson());
            Assert.True(back.PassRound == 1 && back.PassBonusClaimed == 2, "kayıt korunur");
        }

        [Test("EV-05")]
        public static void CoinPackBonusAdultsOnly()
        {
            var c = new EventConfig(); var p = new PlayerProfile { Age = AgeBand.Adult };
            Assert.Equal(200, NarEvent.CoinBonus(c, p, Day1, 1000));
            Assert.Equal(0, NarEvent.CoinBonus(c, p, Before, 1000));
            p.Age = AgeBand.Teen;
            Assert.Equal(0, NarEvent.CoinBonus(c, p, Day1, 1000), "18 yaş altına satış bonusu yok");
        }
    }
}
