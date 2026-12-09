using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    public enum EventPhase { Off, Live, Claim }

    /// <summary>Etkinlik ayarları: hepsi uzaktan ayardan (event_*) değişir. Kod uygulamada hazır bekler, tarih gelince açılır.</summary>
    public sealed class EventConfig
    {
        public bool On = true;
        public string Id = "nar2026";
        /// <summary>Türkiye saatiyle 26 Aralık 00:00 – 5 Ocak 00:00 (10 gün). Sunucu saatine göre; telefon saati oynatılarak açılmaz.</summary>
        public DateTime StartUtc = new DateTime(2026, 12, 25, 21, 0, 0, DateTimeKind.Utc);
        public DateTime EndUtc = new DateTime(2027, 1, 4, 21, 0, 0, DateTimeKind.Utc);
        public int ClaimDays = 2;
        /// <summary>Test grubu (oyuncu kimlikleri) etkinliği bu tarihten itibaren görür.</summary>
        public DateTime TesterStartUtc = new DateTime(2026, 12, 19, 21, 0, 0, DateTimeKind.Utc);
        public HashSet<string> Testers = new HashSet<string>();
        public int[] Steps = { 8, 20, 35, 55, 80, 110, 145, 185 };
        public int PatternTokens = 5, DailyTokens = 2, ReplayTokens = 1;
        public int CoinBonusPct = 20;
    }

    public sealed class EventReward
    {
        public int Coins;
        public Booster? Booster;
        public int BoosterCount;
        public int UnlimitedHours;
        public string Cosmetic;
        public string Label;   // Türkçe kaynak (Loc ile çevrilir)
    }

    /// <summary>
    /// Nar Bereketi (yılbaşı etkinliği): bölüm kazandıkça nar tanesi toplanır, 8 basamaklı bereket yolunda ödüller açılır.
    /// Her gün bir "Kış Deseni" (10 özel bölüm) açılır, kaçırılan sonradan oynanır. Bitişten sonra ClaimDays gün yalnızca ödül alınır.
    /// Satış: yalnızca coin paketlerine +%20 (18 yaş altına gösterilmez ve verilmez). Son ödül müzeye Nar Kilimi.
    /// </summary>
    public static class NarEvent
    {
        public const int Days = 10;
        public const string KilimCosmetic = "kilim-nar";

        public static readonly EventReward[] Rewards =
        {
            new EventReward { Coins = 150, Label = "150 coin" },
            new EventReward { Booster = Kilim.Core.Booster.Undo, BoosterCount = 2, Label = "2 Geri Al" },
            new EventReward { Coins = 300, Label = "300 coin" },
            new EventReward { Booster = Kilim.Core.Booster.SingleStitch, BoosterCount = 1, Label = "1 Yama" },
            new EventReward { UnlimitedHours = 1, Label = "1 saat sınırsız can" },
            new EventReward { Coins = 500, Booster = Kilim.Core.Booster.Swap, BoosterCount = 1, Label = "500 coin + 1 Değiştir" },
            new EventReward { Coins = 800, Booster = Kilim.Core.Booster.Undo, BoosterCount = 2, Label = "800 coin + 2 Geri Al" },
            new EventReward { Coins = 1000, Cosmetic = KilimCosmetic, Label = "Nar Kilimi + 1.000 coin" },
        };

        public static bool IsTester(EventConfig c, PlayerProfile p) => c.Testers.Contains(p.PlayerId);
        private static DateTime StartFor(EventConfig c, PlayerProfile p) => IsTester(c, p) && c.TesterStartUtc < c.StartUtc ? c.TesterStartUtc : c.StartUtc;

        public static EventPhase Phase(EventConfig c, PlayerProfile p, DateTime nowUtc)
        {
            if (!c.On) return EventPhase.Off;
            if (nowUtc < StartFor(c, p)) return EventPhase.Off;
            if (nowUtc < c.EndUtc) return EventPhase.Live;
            if (nowUtc < c.EndUtc.AddDays(c.ClaimDays)) return EventPhase.Claim;
            return EventPhase.Off;
        }

        public static TimeSpan Remaining(EventConfig c, DateTime nowUtc) => c.EndUtc - nowUtc;

        /// <summary>Yeni etkinlik kimliği gelirse sayaçlar sıfırlanır (gelecek yıl / başka etkinlik).</summary>
        public static void Ensure(EventConfig c, PlayerProfile p)
        {
            if (p.EventId == c.Id) return;
            p.EventId = c.Id; p.EventTokens = 0; p.EventClaimed = 0; p.EventDone = 0;
        }

        /// <summary>Açık Kış Deseni sayısı: test grubu için başlangıç onların tarihidir.</summary>
        public static int OpenDays(EventConfig c, PlayerProfile p, DateTime nowUtc)
        {
            if (Phase(c, p, nowUtc) == EventPhase.Off) return 0;
            int d = (int)Math.Floor((nowUtc - StartFor(c, p)).TotalDays) + 1;
            return Math.Max(1, Math.Min(Days, d));
        }

        public static bool PatternDone(PlayerProfile p, int day) => (p.EventDone & (1 << day)) != 0;

        private static int Add(EventConfig c, PlayerProfile p, DateTime nowUtc, int n)
        {
            if (n <= 0 || Phase(c, p, nowUtc) != EventPhase.Live) return 0;
            Ensure(c, p);
            p.EventTokens += n;
            return n;
        }

        /// <summary>Normal bölüm: yeni bölümde yıldız kadar, tekrar oynamada 1 tane.</summary>
        public static int OnLevelWin(EventConfig c, PlayerProfile p, DateTime nowUtc, int stars, bool replay) =>
            Add(c, p, nowUtc, replay ? c.ReplayTokens : Math.Max(1, stars));

        public static int OnDailyWin(EventConfig c, PlayerProfile p, DateTime nowUtc) => Add(c, p, nowUtc, c.DailyTokens);

        /// <summary>Kış Deseni: her gün bir kez ödül verir (tekrar oynamak serbest, ödülsüz).</summary>
        public static int OnPatternWin(EventConfig c, PlayerProfile p, DateTime nowUtc, int day)
        {
            if (day < 0 || day >= Days || day >= OpenDays(c, p, nowUtc) || PatternDone(p, day)) return 0;
            int got = Add(c, p, nowUtc, c.PatternTokens);
            if (got > 0) p.EventDone |= 1 << day;
            return got;
        }

        public static bool Claimed(PlayerProfile p, int step) => (p.EventClaimed & (1 << step)) != 0;
        public static bool Reached(EventConfig c, PlayerProfile p, int step) => step < c.Steps.Length && p.EventTokens >= c.Steps[step];
        public static bool CanClaim(EventConfig c, PlayerProfile p, DateTime nowUtc, int step) =>
            Phase(c, p, nowUtc) != EventPhase.Off && p.EventId == c.Id && Reached(c, p, step) && !Claimed(p, step);
        public static int Claimable(EventConfig c, PlayerProfile p, DateTime nowUtc) =>
            Enumerable.Range(0, Math.Min(c.Steps.Length, Rewards.Length)).Count(i => CanClaim(c, p, nowUtc, i));

        /// <summary>Sıradaki basamak (yoksa -1) ve kalan tane.</summary>
        public static (int step, int left) Next(EventConfig c, PlayerProfile p)
        {
            for (int i = 0; i < Math.Min(c.Steps.Length, Rewards.Length); i++)
                if (p.EventTokens < c.Steps[i]) return (i, c.Steps[i] - p.EventTokens);
            return (-1, 0);
        }

        public static EventReward Claim(Meta m, int step)
        {
            var c = m.Config.Event; var p = m.Profile;
            if (!CanClaim(c, p, m.Clock.UtcNow, step)) return null;
            var r = Rewards[step];
            if (r.Coins > 0) p.Wallet.AddCoins(r.Coins);
            if (r.Booster != null) p.Wallet.AddBooster(r.Booster.Value, r.BoosterCount);
            if (r.UnlimitedHours > 0) m.Lives.GrantUnlimited(TimeSpan.FromHours(r.UnlimitedHours));
            if (r.Cosmetic != null) p.Cosmetics.Add(r.Cosmetic);
            p.EventClaimed |= 1 << step;
            return r;
        }

        /// <summary>Coin paketi bonusu: etkinlik canlıyken ve 18 yaş üstünde.</summary>
        public static int CoinBonus(EventConfig c, PlayerProfile p, DateTime nowUtc, int coins) =>
            Phase(c, p, nowUtc) == EventPhase.Live && p.Age != AgeBand.Teen && c.CoinBonusPct > 0 ? coins * c.CoinBonusPct / 100 : 0;

        // ---------------------------------------------------------------- Kış Desenleri (10 özel bölüm)

        // '.' kapalı hücre; K kırmızı, L lacivert, S sarı, Z zeytin, M mürdüm. Her renk bölgesi en az 2 hücre (tek hücre parça olmaz).
        public static readonly string[] Names = { "Nar", "Kar tanesi", "Soba", "Çay bardağı", "Kış yıldızı", "Nar taneleri", "Kış ağacı", "Kandil", "Kış kilimi", "Nar Kilimi" };

        private static readonly string[][] Motifs =
        {
            new[] { ".SZZZS.", "SSKKKSS", "SKKKKKS", "SKKKKKS", "SKKKKKS", "SSKKKSS", ".SSSSS." },
            new[] { ".LLSLL.", "LLLSLLL", "LLSSSLL", "SSSSSSS", "LLSSSLL", "LLLSLLL", ".LLSLL." },
            new[] { ".SSLLS.", "SSSLLSS", "SMMMMMS", "SMKKKMS", "SMKKKMS", "SMMMMMS", ".MSSSM." },
            new[] { ".SSSSS.", "SSKKKSS", "SSKKKSS", "SSSKSSS", "SSKKKSS", "SLLLLLS", ".LLLLL." },
            new[] { ".LLSSLL.", "LLLSSLLL", "SSSSSSSS", "LSSKKSSL", "LSSKKSSL", "SSSSSSSS", "LLLSSLLL", ".LLSSLL." },
            new[] { ".SSZZSS.", "SSKKKKSS", "SKKSSKKS", "KKKKKKKK", "KSSKKSSK", "SKKKKKKS", "SSKSSKSS", ".SSSSSS." },
            new[] { ".LLSSLL.", "LLLZZLLL", "LLZZZZLL", "LLLZZLLL", "LLZZZZLL", "LZZZZZZL", "LLLMMLLL", ".LLMMLL." },
            new[] { ".LLSSLL.", "LLLSSLLL", "LLKKKKLL", "LKKSSKKL", "LKKSSKKL", "LLKKKKLL", "LLLMMLLL", ".LMMMML." },
            new[] { ".KKKKKK.", "KSSSSSSK", "KSLLLLSK", "KSLZZLSK", "KSLZZLSK", "KSLLLLSK", "KSSSSSSK", ".KKKKKK." },
            new[] { ".LLLLLL.", "LSSZZSSL", "LSKKKKSL", "LKKMMKKL", "LKKMMKKL", "LSKKKKSL", "LSSKKSSL", ".LLLLLL." },
        };

        private static readonly LevelTier[] Tiers =
            { LevelTier.Easy, LevelTier.Easy, LevelTier.Easy, LevelTier.Normal, LevelTier.Normal, LevelTier.Normal, LevelTier.Normal, LevelTier.Hard, LevelTier.Hard, LevelTier.Hard };

        public const int LevelIdBase = 9001;
        private static readonly LevelData[] _cache = new LevelData[Days];

        /// <summary>Gün (0–9) için Kış Deseni. Deterministik: herkes aynı bölümü oynar; ilk geçerli tohum kullanılır.</summary>
        public static LevelData Pattern(int day)
        {
            if (day < 0 || day >= Days) return null;
            if (_cache[day] != null) return _cache[day];
            for (int seed = 0; seed < 200; seed++)
            {
                var l = LevelGenerator.FromMotif(LevelIdBase + day, Motifs[day], Tiers[day], seed);
                if (l != null) return _cache[day] = l;
            }
            return null;
        }
    }
}
