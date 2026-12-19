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

        /// <summary>Sıra numarası bu kadar oyuncudan itibaren gösterilir (0.6.0: tablo rakiplerle en az 50 kişi).</summary>
        public const int ShowRankFromPlayers = 10;
    }

    public sealed class ScoreRow { public string Nick; public int Total; public bool Me; public int Rank; }

    /// <summary>Tek sıralama tahtası (günlük / haftalık / tüm zamanlar): puan, sıra, bir üstteki, çevre, ilk 10.</summary>
    public sealed class ScoreBoard
    {
        public int Pts, Rank, Players, NextGap;
        public string NextNick = "";
        public readonly List<ScoreRow> Around = new List<ScoreRow>();
        public readonly List<ScoreRow> Top = new List<ScoreRow>();

        public static ScoreBoard From(Dictionary<string, object> d)
        {
            if (d == null) return null;
            var b = new ScoreBoard { Pts = Data.Int(d, "pts"), Rank = Data.Int(d, "rank"), Players = Data.Int(d, "players"),
                NextGap = Data.Int(d, "nextGap"), NextNick = Data.Str(d, "nextNick", "") };
            Rows(Data.List(d, "around"), b.Around);
            Rows(Data.List(d, "top"), b.Top);
            return b;
        }

        internal static void Rows(List<object> src, List<ScoreRow> dst)
        {
            foreach (var o in src)
                if (o is Dictionary<string, object> x)
                    dst.Add(new ScoreRow { Nick = Data.Str(x, "nick", ""), Total = Data.Int(x, "total"), Me = Data.Bool(x, "me"), Rank = Data.Int(x, "rank") });
        }
    }

    /// <summary>Takma ad kuralları (sunucu: Backend/worker/src/score.ts validNick — ikisi aynı).</summary>
    public static class Nicks
    {
        public static readonly string[] A = { "Mavi", "Altın", "Sessiz", "Neşeli", "Hızlı", "Usta", "Minik", "Parlak", "Gece", "Yayla", "Rüzgâr", "Kızıl", "Bulut", "Zeytin", "Safran", "Lale" };
        public static readonly string[] B = { "Mekik", "İlmek", "Boncuk", "Turna", "Nar", "Yıldız", "Kuş", "Tezgâh", "Desen", "Motif", "Kilim", "Yün", "Saçak", "Çini", "Ay", "Kervan" };

        /// <summary>Hazır ad önerisi: "Mavi Mekik 42" (18 yaş altı yalnız bunlardan seçer).</summary>
        public static string Suggest(Random r) => $"{A[r.Next(A.Length)]} {B[r.Next(B.Length)]} {r.Next(10, 100)}";

        public static bool IsPreset(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            var p = n.Split(' ');
            return p.Length == 3 && Array.IndexOf(A, p[0]) >= 0 && Array.IndexOf(B, p[1]) >= 0 && p[2].Length == 2 && p[2][0] >= '1' && p[2][0] <= '9' && char.IsDigit(p[2][1]);
        }

        /// <summary>Yetişkin serbest adı için istemci ön kontrolü (asıl karar sunucuda: küfür süzgeci orada).</summary>
        public static string Clean(string raw)
        {
            var n = System.Text.RegularExpressions.Regex.Replace((raw ?? "").Trim(), @"\s+", " ");
            if (n.Length < 3 || n.Length > 16) return null;
            bool letter = false;
            foreach (var c in n)
            {
                if (char.IsLetter(c)) letter = true;
                else if (!(char.IsDigit(c) || c == ' ' || c == '_' || c == '.' || c == '-')) return null;
            }
            return letter ? n : null;
        }
    }

    /// <summary>Sunucudan gelen sıralama özeti (son bilinen hâli profilde önbelleklenir).</summary>
    public sealed class ScoreSummary
    {
        public string Nick = "";
        public int Total, Rank, Players, Percentile = 100, WeekPoints, WeekRank, WeekPlayers, NextGap;
        public int Gained, LevelPoints, PrevRank;
        public string Week = "";
        public readonly List<ScoreRow> Around = new List<ScoreRow>();
        /// <summary>0.6.0: üç tahta (day/week/all), takma ad seçildi mi, bu bölümle geçilenler, kovalayan rakip.</summary>
        public ScoreBoard Day, WeekBoard, All;
        public bool NickSet;
        public readonly List<string> Passed = new List<string>();
        public string ChaseNick = "", ChaseBoard = "";
        public int ChaseInMin;
        public int PrevWeekRank;
        private Dictionary<string, object> _raw;
        internal static Dictionary<string, object> Obj(Dictionary<string, object> d, string k) =>
            d != null && d.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;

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
            ScoreBoard.Rows(Data.List(d, "around"), s.Around);
            s._raw = d;
            s.NickSet = Data.Bool(d, "nickSet");
            s.PrevWeekRank = Data.Int(d, "prevWeekRank");
            if (Obj(d, "boards") is Dictionary<string, object> bs)
            {
                s.Day = ScoreBoard.From(Obj(bs, "day"));
                s.WeekBoard = ScoreBoard.From(Obj(bs, "week"));
                s.All = ScoreBoard.From(Obj(bs, "all"));
            }
            foreach (var o in Data.List(d, "passed")) if (o is string n && n.Length > 0) s.Passed.Add(n);
            if (Obj(d, "chase") is Dictionary<string, object> c)
            {
                s.ChaseNick = Data.Str(c, "nick", ""); s.ChaseInMin = Data.Int(c, "inMin"); s.ChaseBoard = Data.Str(c, "board", "");
            }
            return s;
        }

        /// <summary>Önbellek: sunucunun gönderdiği hâli aynen (tahtalar dahil; çevrimdışında son tablo gösterilir).</summary>
        public Dictionary<string, object> ToJson() => _raw != null ? _raw : new Dictionary<string, object>
        {
            { "nick", Nick }, { "total", Total }, { "rank", Rank }, { "players", Players }, { "percentile", Percentile },
            { "weekPoints", WeekPoints }, { "weekRank", WeekRank }, { "weekPlayers", WeekPlayers }, { "nextGap", NextGap }, { "week", Week },
        };
    }
}
