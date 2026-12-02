using System;
using System.Collections.Generic;

namespace Kilim.Core
{
    /// <summary>
    /// Usta Puanı (sunucu tarafı: Backend/worker/src/score.ts — kural ikisinde de aynı). Puanı sunucu hesaplar;
    /// istemci yalnızca çevrimdışıyken anında gösterim için aynı formülle tahmin eder.
    /// Zorluk tabanı × yıldız (1★ %60, 2★ %80, 3★ %100) + ipucusuz %20 + ilk denemede %20. Her bölümün en iyisi sayılır.
    /// </summary>
    public static class ScoreRules
    {
        public static int TierPoints(LevelTier t) => t switch
        {
            LevelTier.Easy => 100, LevelTier.Normal => 150, LevelTier.Hard => 300,
            LevelTier.Boss => 450, LevelTier.Extreme => 700, LevelTier.Ultra => 1000, _ => 100,
        };

        public static int LevelPoints(int levelId, int stars, int hints, int attempt)
        {
            if (levelId < 1 || stars < 1 || stars > 3) return 0;
            double b = TierPoints(LevelData.TierForId(levelId));
            double p = b * new[] { 0, 0.6, 0.8, 1.0 }[stars];
            if (hints <= 0) p += b * 0.2;
            if (attempt == 1) p += b * 0.2;
            return (int)Math.Round(p, MidpointRounding.AwayFromZero);
        }

        /// <summary>Az oyuncu varken sıra numarası yerine yüzdelik göster (15 kişi arasında 3. ucuz durur).</summary>
        public const int ShowRankFromPlayers = 1000;
    }

    public sealed class ScoreRow { public string Nick; public int Total; public bool Me; }

    /// <summary>Sunucudan gelen sıralama özeti (son bilinen hâli profilde önbelleklenir).</summary>
    public sealed class ScoreSummary
    {
        public string Nick = "";
        public int Total, Rank, Players, Percentile = 100, WeekPoints, WeekRank, WeekPlayers, NextGap;
        public int Gained, LevelPoints, PrevRank;
        public string Week = "";
        public readonly List<ScoreRow> Around = new List<ScoreRow>();

        public bool ShowRank => Rank > 0 && Players >= ScoreRules.ShowRankFromPlayers;

        public static ScoreSummary From(Dictionary<string, object> d)
        {
            if (d == null) return null;
            var s = new ScoreSummary
            {
                Nick = Data.Str(d, "nick", ""), Total = Data.Int(d, "total"), Rank = Data.Int(d, "rank"), Players = Data.Int(d, "players"),
                Percentile = Data.Int(d, "percentile", 100), WeekPoints = Data.Int(d, "weekPoints"), WeekRank = Data.Int(d, "weekRank"),
                WeekPlayers = Data.Int(d, "weekPlayers"), NextGap = Data.Int(d, "nextGap"), Gained = Data.Int(d, "gained"),
                LevelPoints = Data.Int(d, "levelPoints"), PrevRank = Data.Int(d, "prevRank"), Week = Data.Str(d, "week", ""),
            };
            foreach (var o in Data.List(d, "around"))
                if (o is Dictionary<string, object> x) s.Around.Add(new ScoreRow { Nick = Data.Str(x, "nick", ""), Total = Data.Int(x, "total"), Me = Data.Bool(x, "me") });
            return s;
        }

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            { "nick", Nick }, { "total", Total }, { "rank", Rank }, { "players", Players }, { "percentile", Percentile },
            { "weekPoints", WeekPoints }, { "weekRank", WeekRank }, { "weekPlayers", WeekPlayers }, { "nextGap", NextGap }, { "week", Week },
        };
    }
}
