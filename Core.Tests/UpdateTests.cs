namespace Kilim.Core.Tests
{
    public static class UpdateTests
    {
        [Test("UPD-01")]
        public static void Thresholds()
        {
            Assert.Equal(UpdateNeed.None, AppUpdate.Decide(120, 0, 0));
            Assert.Equal(UpdateNeed.Force, AppUpdate.Decide(119, 120, 0));
            Assert.Equal(UpdateNeed.None, AppUpdate.Decide(120, 120, 0));
            Assert.Equal(UpdateNeed.Soft, AppUpdate.Decide(121, 120, 125));
            Assert.Equal(UpdateNeed.Force, AppUpdate.Decide(110, 120, 125), "zorunlu, isteğe bağlıdan önce gelir");
            Assert.Equal(UpdateNeed.None, AppUpdate.Decide(0, 999, 999), "build bilinmiyorsa kimse kilitlenmez");
        }

        [Test("UPD-02")]
        public static void ConfigKeys()
        {
            var c = GameConfig.Default;
            c.Apply("{\"min_build\":130,\"soft_build\":140}");
            Assert.Equal(130, c.MinBuildIos); Assert.Equal(130, c.MinBuildAndroid);
            Assert.Equal(140, c.SoftBuildIos); Assert.Equal(140, c.SoftBuildAndroid);
            c = GameConfig.Default;
            c.Apply("{\"min_build\":130,\"min_build_ios\":135}");
            Assert.Equal(135, c.MinBuildIos, "platforma özel anahtar ortak olanı ezer");
            Assert.Equal(130, c.MinBuildAndroid);
            Assert.Equal(UpdateNeed.Force, AppUpdate.Decide(132, c, ios: true));
            Assert.Equal(UpdateNeed.None, AppUpdate.Decide(132, c, ios: false));
        }

        [Test("UPD-03")]
        public static void SoftOncePerDay()
        {
            Assert.True(AppUpdate.SoftDue(null, "2026-12-08"));
            Assert.False(AppUpdate.SoftDue("2026-12-08", "2026-12-08"));
            Assert.True(AppUpdate.SoftDue("2026-12-07", "2026-12-08"));
        }
    }
}
