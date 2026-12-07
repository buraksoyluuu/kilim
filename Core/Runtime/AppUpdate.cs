namespace Kilim.Core
{
    public enum UpdateNeed { None, Soft, Force }

    /// <summary>
    /// Zorunlu / isteğe bağlı güncelleme kararı. Build numarası CI'nin sıra numarasıdır (iki platformda aynı).
    /// Sunucu config'i: min_build / soft_build (ortak) ya da min_build_ios / min_build_android (platforma özel, öncelikli).
    /// Build numarası bilinmiyorsa (0) ya da eşik verilmemişse hiçbir şey sorulmaz; çevrimdışı oyuncu kilitlenmez.
    /// </summary>
    public static class AppUpdate
    {
        public static UpdateNeed Decide(int myBuild, int minBuild, int softBuild)
        {
            if (myBuild <= 0) return UpdateNeed.None;
            if (minBuild > 0 && myBuild < minBuild) return UpdateNeed.Force;
            if (softBuild > 0 && myBuild < softBuild) return UpdateNeed.Soft;
            return UpdateNeed.None;
        }

        public static UpdateNeed Decide(int myBuild, GameConfig cfg, bool ios) =>
            Decide(myBuild, ios ? cfg.MinBuildIos : cfg.MinBuildAndroid, ios ? cfg.SoftBuildIos : cfg.SoftBuildAndroid);

        /// <summary>İsteğe bağlı pencere günde bir kez: aynı gün gösterildiyse tekrar sorma.</summary>
        public static bool SoftDue(string lastShownDay, string today) => lastShownDay != today;
    }
}
