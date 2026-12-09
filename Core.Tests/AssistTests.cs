using System;
using static Kilim.Core.Tests.TestLevels;

namespace Kilim.Core.Tests
{
    public static class AssistTests
    {
        [Test("ASSIST-01")]
        public static void StruggleScoreMapsToTiersAndMasterGetsNone()
        {
            var m = MetaTests.NewMeta();
            var p = m.Profile; var c = m.Config;
            Assert.Equal(0, Assist.Level(p, c, 30));
            m.Struggle(30, StruggleReason.Stuck);
            Assert.Equal(0, Assist.Level(p, c, 30), "1 puan: yardım yok");
            m.Struggle(30, StruggleReason.Restart);
            Assert.Equal(1, Assist.Level(p, c, 30), "2 puan: sessiz yardım");
            m.Struggle(30, StruggleReason.Idle);
            Assert.Equal(2, Assist.Level(p, c, 30), "3 puan: Nine gösterir");
            m.Struggle(30, StruggleReason.Quit);
            Assert.Equal(3, Assist.Level(p, c, 30));
            Assert.True(m.ShouldOfferChurnHelp(30), "Sakin'de kayıp olmasa da seçenek sunulur");
            p.MasterMode = true;
            Assert.Equal(0, Assist.Level(p, c, 30), "Uzman tarzda yardım yok");
        }

        [Test("ASSIST-02")]
        public static void AssistChangesSessionRulesAndTimer()
        {
            var m = MetaTests.NewMeta();
            var late = WithId(Region1[11], 40);
            m.Profile.CurrentLevel = late.Id;
            var r0 = m.StartLevel(late);
            Assert.True(!r0.Session.AutoUndoOnStuck && r0.AssistLevel == 0);
            int forgive0 = r0.Session.StuckForgive;
            m.GiveUp(r0); m.GiveUp(m.StartLevel(late), false, StruggleReason.Restart); m.GiveUp(m.StartLevel(late), false, StruggleReason.Quit);
            var r = m.StartLevel(late);
            Assert.Equal(2, r.AssistLevel);
            Assert.True(r.Session.AutoUndoOnStuck, "kademe 2: tıkanma kayıp değil");
            Assert.Equal(forgive0 + 1, r.Session.StuckForgive, "kademe 1+: bir bağış fazla");
            Assert.True(Assist.TimeMult(m.Profile, m.Config, late.Id) > 1.0, "süre uzar");
        }

        [Test("ASSIST-03")]
        public static void HardWinGivesBreatherAndWinClearsScore()
        {
            var m = MetaTests.NewMeta();
            var p = m.Profile; var c = m.Config;
            p.StruggleByLevel[50] = 3;
            Assist.OnWin(p, c, 50, attempt: 4, durationS: 200, targetS: 120, stars: 2, usedHelp: true, replay: false);
            Assert.Equal(0, Assist.Score(p, 50), "puan sıfırlandı");
            Assert.Equal(51, p.BreatherLevel);
            Assert.Equal(1, Assist.Level(p, c, 51), "sonraki bölüm nefes bölümü");
            Assist.OnWin(p, c, 51, 1, 60, 120, 3, false, false);
            Assert.Equal(0, p.BreatherLevel, "nefes bölümü kullanıldı");
        }

        [Test("ASSIST-04")]
        public static void FastPlayerGetsMasterOfferWithCooldownAndChallenge()
        {
            var m = MetaTests.NewMeta();
            var p = m.Profile; var c = m.Config;
            p.CurrentLevel = 30;
            for (int i = 0; i < c.ChallengeFromFast; i++) Assist.OnWin(p, c, 30 + i, 1, 20, 100, 3, false, false);
            Assert.True(Assist.ChallengeSeconds(p, c, 100, false) > 0, "hız görevi açıldı");
            Assert.Equal(0, Assist.ChallengeSeconds(p, c, 100, true), "günlük desende görev yok");
            for (int i = 0; i < c.FastStreak; i++) Assist.OnWin(p, c, 40 + i, 1, 20, 100, 3, false, false);
            Assert.True(Assist.MasterOfferDue(p, c, 99), "hız serisi Uzman önerisini açar");
            Assist.MasterOffered(p, c);
            Assert.True(!Assist.MasterOfferDue(p, c, 99), "reddedince bir süre sorulmaz");
            p.CurrentLevel += c.MasterReofferGap;
            Assert.True(Assist.MasterOfferDue(p, c, 99), "ara dolunca yeniden sorulur");
            Assist.OnWin(p, c, 99, 1, 90, 100, 3, false, false);
            Assert.Equal(0, p.FastWins, "yavaş zafer seriyi bozar");
        }

        [Test("ASSIST-05")]
        public static void SkipAdvancesWithoutRewardsAndFreeOncePerDay()
        {
            var m = MetaTests.NewMeta();
            var p = m.Profile;
            p.CurrentLevel = 70;
            int coins = m.Wallet.Coins;
            Assert.True(m.SkipLevel(70));
            Assert.Equal(71, p.CurrentLevel);
            Assert.Equal(coins, m.Wallet.Coins, "ödül yok");
            Assert.True(!m.SkipLevel(60), "geçilmiş bölüm atlanmaz");
            var now = new DateTime(2026, 12, 10, 10, 0, 0);
            Assert.True(Assist.FreeSkipAvailable(p, now));
            Assist.UseFreeSkip(p, now);
            Assert.True(!Assist.FreeSkipAvailable(p, now) && Assist.FreeSkipAvailable(p, now.AddDays(1)));
            var back = PlayerProfile.FromJson(p.ToJson());
            Assert.True(back.SkippedLevels.Contains(70) && back.SkipDay == p.SkipDay, "kayıt korunur");
        }
    }
}
