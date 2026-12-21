using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core.Tests
{
    /// <summary>0.6.0: sıralama özeti (üç tahta), takma ad kuralları, sıralama bildirimi, Güçlü başla ayarları.</summary>
    public static class V060Tests
    {
        [Test("LB-PARSE")]
        public static void SummaryParsesBoardsAndChase()
        {
            var json = "{\"nick\":\"Burak\",\"nickSet\":true,\"total\":980,\"rank\":42,\"players\":50,\"weekPoints\":980,\"weekRank\":21,\"weekPlayers\":50,"
                + "\"prevWeekRank\":24,\"passed\":[\"Gizem.a\",\"Nazli\"],\"chase\":{\"nick\":\"Gizem.a\",\"inMin\":240,\"board\":\"week\"},"
                + "\"boards\":{\"week\":{\"pts\":980,\"rank\":21,\"players\":50,\"nextGap\":200,\"nextNick\":\"Baris_16\","
                + "\"around\":[{\"nick\":\"Baris_16\",\"total\":1180,\"me\":false,\"rank\":20},{\"nick\":\"Burak\",\"total\":980,\"me\":true,\"rank\":21}],"
                + "\"top\":[{\"nick\":\"AyseNur\",\"total\":5990,\"me\":false,\"rank\":1}]},\"day\":{\"pts\":0,\"rank\":0,\"players\":38,\"around\":[],\"top\":[]},"
                + "\"all\":{\"pts\":980,\"rank\":42,\"players\":50,\"around\":[],\"top\":[]}}}";
            var s = ScoreSummary.From((Dictionary<string, object>)MiniJson.Parse(json));
            Assert.True(s.NickSet);
            Assert.Equal(21, s.WeekBoard.Rank);
            Assert.Equal("Baris_16", s.WeekBoard.NextNick);
            Assert.True(s.WeekBoard.Around[1].Me);
            Assert.Equal(1, s.WeekBoard.Top[0].Rank);
            Assert.Equal(0, s.Day.Rank);
            Assert.Equal(2, s.Passed.Count);
            Assert.Equal(240, s.ChaseInMin);
            Assert.Equal(24, s.PrevWeekRank);
            Assert.True(s.ShowRank, "rakiplerle tablo dolu: sıra numarası görünür");
            // Önbellek sunucunun gönderdiği hâli korur (çevrimdışında tahtalar da görünsün)
            var back = ScoreSummary.From(s.ToJson());
            Assert.Equal(21, back.WeekBoard.Rank);
        }

        [Test("NICK-RULES")]
        public static void NicknameRules()
        {
            var r = new Random(7);
            for (int i = 0; i < 50; i++) Assert.True(Nicks.IsPreset(Nicks.Suggest(r)), "öneri her zaman hazır listeden");
            Assert.False(Nicks.IsPreset("Burak"));
            Assert.False(Nicks.IsPreset("Mavi Mekik 05"));
            Assert.Equal("Elif K.", Nicks.Clean("  Elif   K. "));
            Assert.True(Nicks.Clean("ab") == null);
            Assert.True(Nicks.Clean("12345") == null);
            Assert.True(Nicks.Clean("<b>x</b>") == null);
            Assert.True(Nicks.Clean("çok uzun bir takma ad") == null);
        }

        [Test("NOTIF-RANK")]
        public static void RankNotificationTakesNextSlot()
        {
            var m = MetaTests.NewMeta();
            m.Profile.Notifications = true;
            m.Profile.RankChaseNick = "Gizem.a";
            m.Profile.RankChaseAtMs = Data.ToMs(m.Clock.UtcNow.AddHours(3));
            var plan = NotificationPlanner.Plan(m);
            var n = plan.FirstOrDefault(x => x.Kind == NotifKind.Rank);
            Assert.True(n != null, "sıralama bildirimi var");
            Assert.Equal("Gizem.a seni geçti!", n.Title);
            Assert.Equal("lead", n.Deeplink);
            Assert.True(n.FireLocal >= m.Clock.UtcNow.AddHours(3) + m.Clock.LocalOffset, "geçmeden önce söylemez");
            Assert.Equal(1, plan.Count(x => x.Kind == NotifKind.Rank), "bir kez");
            m.Profile.RankChaseAtMs = 0;
            Assert.False(NotificationPlanner.Plan(m).Any(x => x.Kind == NotifKind.Rank), "kovalayan yoksa yok");
        }

        [Test("STRONG-START")]
        public static void StrongStartConfig()
        {
            var c = new GameConfig();
            Assert.Equal(25, c.JokerDiscountPct);
            Assert.True(RvPlacement.All.Contains(RvPlacement.PreBoost));
            Assert.Equal(3, c.RewardedPlacementCap[RvPlacement.PreBoost]);
            c.Apply("{\"joker_discount_pct\":90,\"rv_cap_pre_boost\":1}");
            Assert.Equal(60, c.JokerDiscountPct, "indirim en çok %60");
            Assert.Equal(1, c.RewardedPlacementCap[RvPlacement.PreBoost]);
        }

        [Test("REVIEW-POLICY")]
        public static void ReviewOnlyForEngagedPlayersAndRarely()
        {
            var c = new GameConfig();
            var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
            var p = new PlayerProfile { CurrentLevel = 5, InstallDay = "2026-12-18" };
            Assert.False(ReviewPolicy.Due(p, c, now, "2026-12-20"), "7. bölümden önce sorulmaz");
            p.CurrentLevel = 8;
            Assert.True(ReviewPolicy.Due(p, c, now, "2026-12-20"));
            p.InstallDay = "2026-12-20";
            Assert.False(ReviewPolicy.Due(p, c, now, "2026-12-20"), "kurulum gününde sorulmaz");
            p.InstallDay = "2026-12-18";
            ReviewPolicy.MarkAsked(p, now);
            Assert.False(ReviewPolicy.Due(p, c, now.AddDays(59), "2027-02-17"), "60 gün içinde tekrar yok");
            Assert.True(ReviewPolicy.Due(p, c, now.AddDays(61), "2027-02-19"));
            c.Apply("{\"review_on\":0}");
            Assert.False(ReviewPolicy.Due(p, c, now.AddDays(61), "2027-02-19"), "uzaktan kapanır");
            var back = PlayerProfile.FromJson(p.ToJson());
            Assert.Equal(p.ReviewAskedMs, back.ReviewAskedMs);
            Assert.Equal(1, back.ReviewAskCount);
        }
    
        [Test("ECO-061")]
        public static void MoneyFlow061Defaults()
        {
            var c = new GameConfig();
            Assert.Equal(36, c.Economy.WinCoins(3, false), "bölüm ödülü yarıya");
            Assert.Equal(1, c.Economy.FreeBoostersOnUnlock);
            Assert.Equal(10, c.AreaUnlimitedLivesMinutes);
            Assert.Equal(5, c.AutoUndoUntil);
            Assert.True(c.SawLevels.Contains(10) && c.SawLevels.Contains(15), "testere dişleri");
            Assert.Equal(3, c.WinAdMult);
            c.Apply("{\"saw_levels\":\"12, 18\",\"win_ad_mult\":9,\"free_boosters_unlock\":3,\"auto_undo_until\":12,\"starter_on_fail\":0}");
            Assert.True(c.SawLevels.SetEquals(new[] { 12, 18 }));
            Assert.Equal(5, c.WinAdMult, "çarpan en çok 5");
            Assert.Equal(3, c.Economy.FreeBoostersOnUnlock);
            Assert.Equal(12, c.AutoUndoUntil);
            Assert.False(c.StarterOnFirstFail);
        }

        [Test("WIN-AD-MULT")]
        public static void WinAdGivesTripleCapped()
        {
            var m = MetaTests.NewMeta();
            var run = MetaTests.WinLevel(m, TestLevels.Region1[5]);
            var r = m.CompleteWin(run);
            r.CanDoubleCoins = true;
            int c0 = m.Wallet.Coins;
            Assert.True(m.DoubleWinCoins(run));
            Assert.Equal(Math.Min(r.Coins * 2, m.Config.WinDoubleMax), m.Wallet.Coins - c0, "×3: iki kat ek");
            Assert.False(m.DoubleWinCoins(run), "bir kez");
        }
}
}
