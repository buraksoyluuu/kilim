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
