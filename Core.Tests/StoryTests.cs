namespace Kilim.Core.Tests
{
    /// <summary>Her 10 bölümde bir hikâye anı: yalnız 10'un katında, bir kez, kayıtta korunur, oyuncunun durumuna bağlanır.</summary>
    public static class StoryTests
    {
        [Test("STORY-01")]
        public static void BeatEveryTenOnce()
        {
            var p = new PlayerProfile { CurrentLevel = 11 };
            Assert.True(StoryBeats.At(p, 9) == null, "9'da yok");
            var b = StoryBeats.At(p, 10);
            Assert.True(b.HasValue && b.Value.body.Length > 20, "10'da var");
            StoryBeats.MarkSeen(p, 10);
            Assert.True(StoryBeats.At(p, 10) == null, "ikinci kez yok");
            Assert.True(StoryBeats.At(p, 160).HasValue, "160'ta var (son satır)");
            Assert.True(StoryBeats.At(p, 300).HasValue, "taşmada son satır");
            var q = PlayerProfile.FromJson(p.ToJson());
            Assert.Equal(10, q.StorySeen, "kayıtta korunur");
            Assert.True(StoryBeats.Tail(p).Contains("Evde sıradaki iş"), "ev işine bağlanır");
        }
    }
}

namespace Kilim.Core.Tests
{
    /// <summary>Nine'nin sandığı: art arda günler 1→7 ilerler, gün kaçarsa 1'e döner, 7'den sonra 1, günde bir kez.</summary>
    public static class ChestTests
    {
        private sealed class Clk : IClock
        {
            public System.DateTime Now = new System.DateTime(2026, 12, 16, 10, 0, 0, System.DateTimeKind.Utc);
            public System.DateTime UtcNow => Now;
            public System.TimeSpan LocalOffset => System.TimeSpan.Zero;
        }

        [Test("CHEST-7")]
        public static void SevenDayCalendar()
        {
            var clk = new Clk();
            var d = new DailyPattern(new GameConfig(), clk);
            var p = new PlayerProfile();
            for (int day = 1; day <= 8; day++)
            {
                Assert.Equal(day == 8 ? 1 : day, d.ChestDay(p), "gün sırası");
                Assert.True(d.OpenCalendar(p).HasValue, "açılır");
                Assert.True(!d.OpenCalendar(p).HasValue, "günde bir kez");
                clk.Now = clk.Now.AddDays(1);
            }
            clk.Now = clk.Now.AddDays(1);   // bir gün kaçtı
            Assert.Equal(1, d.ChestDay(p), "kaçınca başa döner");
            Assert.True(p.Wallet.Ilmek >= 5, "4. ve 7. gün ilmek");
        }
    }
}
