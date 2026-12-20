using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>Günün Deseni (Spec 2 §4): herkese aynı, kayıpsız (zen), 3★'da 100 coin + damga, 7 gün seri = rozet.</summary>
    /// <summary>Haftalık sandık: ISO haftasında bir kez; reklamla ×2. Coin ve aç/kapa uzak ayardan.</summary>
    public sealed class WeeklyChest
    {
        private readonly GameConfig _cfg;
        private readonly IClock _clock;
        public WeeklyChest(GameConfig cfg, IClock clock) { _cfg = cfg; _clock = clock; }

        public string Week
        {
            get
            {
                var d = _clock.LocalDate();
                var cal = System.Globalization.CultureInfo.InvariantCulture.Calendar;
                int w = cal.GetWeekOfYear(d, System.Globalization.CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
                return $"{d:yyyy}-W{w:00}";
            }
        }

        public bool Available(PlayerProfile p) => _cfg.WeeklyChestOn && p.WeeklyChestWeek != Week;

        public int Open(PlayerProfile p, bool doubled)
        {
            if (!Available(p)) return 0;
            p.WeeklyChestWeek = Week;
            int coins = _cfg.WeeklyChestCoins * (doubled ? 2 : 1);
            p.Wallet.AddCoins(coins);
            return coins;
        }
    }

    public sealed class DailyPattern
    {
        private readonly GameConfig _cfg;
        private readonly IClock _clock;
        public DailyPattern(GameConfig cfg, IClock clock) { _cfg = cfg; _clock = clock; }

        public string Today => _clock.LocalDate().ToString("yyyy-MM-dd");

        /// <summary>Bugünün bölümü: havuzdan tarihe göre deterministik seçim (sunucu gelene kadar herkes aynı).</summary>
        public LevelData PickLevel(IReadOnlyList<LevelData> pool)
        {
            int day = (int)(_clock.LocalDate() - new DateTime(2026, 1, 1)).TotalDays;
            int idx = ((day % pool.Count) + pool.Count) % pool.Count;
            return pool[idx];
        }

        public bool StampedToday(PlayerProfile p) => p.DailyStamps.Contains(Today);

        /// <summary>Günün deseni kazanıldı. Dönen değer: verilen coin (0 = ödül yok ya da bugün zaten alındı).</summary>
        public int OnWin(PlayerProfile p, int stars)
        {
            if (stars < 3 || StampedToday(p)) return 0;
            var today = Today;
            var yesterday = _clock.LocalDate().AddDays(-1).ToString("yyyy-MM-dd");
            p.DailyStreak = p.LastDailyDay == yesterday ? p.DailyStreak + 1 : 1;
            p.LastDailyDay = today;
            p.DailyStamps.Add(today);
            if (p.DailyStreak > 0 && p.DailyStreak % 7 == 0) p.StreakBadges.Add($"streak7-{today}");
            p.Wallet.AddCoins(_cfg.DailyPatternReward);
            return _cfg.DailyPatternReward;
        }

        public int CurrentStreak(PlayerProfile p)
        {
            var yesterday = _clock.LocalDate().AddDays(-1).ToString("yyyy-MM-dd");
            return p.LastDailyDay == Today || p.LastDailyDay == yesterday ? p.DailyStreak : 0;
        }

        /// <summary>Nine'nin sandığı (16.12): 7 günlük takvim. Art arda gelen gün bir sonraki kutuyu açar; gün kaçarsa 1. güne döner.
        /// 7. gün büyük hediye, sonra yeniden başlar. (coin, ilmek, güçlendirici)</summary>
        public static readonly (int coins, int ilmek, Booster? booster, int n)[] ChestDays =
        {
            (50, 0, null, 0), (0, 0, Booster.SingleStitch, 1), (100, 0, null, 0), (0, 2, null, 0),
            (150, 0, null, 0), (0, 0, Booster.Undo, 2), (300, 3, Booster.Swap, 1),
        };

        /// <summary>Bugün açılacak kutunun günü (1–7).</summary>
        public int ChestDay(PlayerProfile p)
        {
            var yesterday = _clock.LocalDate().AddDays(-1).ToString("yyyy-MM-dd");
            if (p.DailyChestDay == Today) return Math.Max(1, p.ChestStreak);
            return p.DailyChestDay == yesterday ? p.ChestStreak % 7 + 1 : 1;
        }

        /// <summary>Takvim kutusunu açar; verilen ödülü döner (açılmışsa null).</summary>
        public (int coins, int ilmek, Booster? booster, int n)? OpenCalendar(PlayerProfile p)
        {
            if (!ChestAvailable(p)) return null;
            int day = ChestDay(p);
            p.ChestStreak = day;
            p.DailyChestDay = Today;
            var r = ChestDays[day - 1];
            if (r.coins > 0) p.Wallet.AddCoins(r.coins);
            if (r.ilmek > 0) p.Wallet.AddIlmek(r.ilmek);
            if (r.booster.HasValue) p.Wallet.AddBooster(r.booster.Value, r.n);
            return r;
        }

        /// <summary>Günlük sandık: günde 1 kez 50 coin; ödüllü reklamla ×2.</summary>
        public bool ChestAvailable(PlayerProfile p) => p.DailyChestDay != Today;

        public int OpenChest(PlayerProfile p, bool doubled)
        {
            if (!ChestAvailable(p)) return 0;
            p.DailyChestDay = Today;
            int coins = _cfg.DailyGiftCoins * (doubled ? 2 : 1);
            p.Wallet.AddCoins(coins);
            return coins;
        }
    }

    public sealed class RaceEntry
    {
        public string Name;
        public int Flags;
        public long ReachedMs;   // bu bayrak sayısına ulaşma zamanı (eşitlikte önce ulaşan üstte)
        public bool IsPlayer;
    }

    /// <summary>
    /// Tezgâh Yarışı (Spec 2 §4): Cuma 10:00 – Pazar 22:00 yerel; ilk denemede kazanılan bölüm = 1 bayrak;
    /// 30 kişilik grup; ödül 1.500/800/400 (+çerçeve 1.ye); 0 bayrak ödülsüz.
    /// Grup eşleşmesi sunucu işidir; sunucu yokken <see cref="BuildGroup"/> deterministik yerel rakipler üretir.
    /// </summary>
    public sealed class Race
    {
        public const int GroupSize = 30;
        public static readonly int[] Prizes = { 1500, 800, 400 };
        public static readonly string[] Nicknames =
        {
            "Safran Kuşu", "Gece Dokumacısı", "Mavi Boncuk", "Zeytin Dalı", "Sessiz İlmek", "Kırmızı Yün",
            "Nar Çiçeği", "Ay Işığı", "Lale Deseni", "Pamuk Bulut", "Çini Ustası", "Yayla Rüzgârı",
            "İnce Saçak", "Altın Mekik", "Kervan Yolu", "Göbek Motifi", "Bereket", "Kuş Gözü",
            "Elibelinde", "Koçboynuzu", "Hayat Ağacı", "Su Yolu", "Yıldız Göl", "Bukağı", "Muska",
            "Pıtrak", "Akrep Kuyruğu", "Saç Bağı", "Küpe Motifi", "Çengel", "Turna Teli", "Kervansaray",
        };

        private readonly GameConfig _cfg;
        private readonly IClock _clock;
        public Race(GameConfig cfg, IClock clock) { _cfg = cfg; _clock = clock; }

        /// <summary>İçinde bulunulan ya da en son yarışın (başlangıç, bitiş) yerel zamanı.</summary>
        public (DateTime start, DateTime end) CurrentWindow()
        {
            var now = _clock.LocalNow();
            int sinceFriday = ((int)now.DayOfWeek - (int)DayOfWeek.Friday + 7) % 7;
            var start = now.Date.AddDays(-sinceFriday).AddHours(10);
            if (start > now) start = start.AddDays(-7);
            return (start, start.AddDays(2).AddHours(12)); // Pazar 22:00
        }

        public bool IsActive
        {
            get
            {
                if (!_cfg.RaceEnabled) return false;
                var (s, e) = CurrentWindow();
                var now = _clock.LocalNow();
                return now >= s && now < e;
            }
        }

        public string WeekId => CurrentWindow().start.ToString("yyyy-MM-dd");

        public TimeSpan Remaining
        {
            get
            {
                var (s, e) = CurrentWindow();
                var now = _clock.LocalNow();
                if (now < s) return TimeSpan.Zero;
                return e > now ? e - now : TimeSpan.Zero;
            }
        }

        private void Roll(PlayerProfile p)
        {
            if (p.RaceWeek != WeekId) { p.RaceWeek = WeekId; p.RaceFlags = 0; p.RaceLastFlagMs = 0; }
        }

        /// <summary>Normal bölüm kazanıldı. İlk denemedeyse ve yarış aktifse +1 bayrak.</summary>
        public bool OnLevelWon(PlayerProfile p, int attempt)
        {
            if (!IsActive || attempt != 1 || string.IsNullOrEmpty(p.RaceNickname)) return false;
            Roll(p);
            p.RaceFlags++;
            p.RaceLastFlagMs = Data.ToMs(_clock.UtcNow);
            return true;
        }

        public int Flags(PlayerProfile p) => p.RaceWeek == WeekId ? p.RaceFlags : 0;

        /// <summary>Sunucu yokken yerel grup: haftaya ve oyuncuya göre sabit rakipler; bayraklar zamanla artar.</summary>
        public List<RaceEntry> BuildGroup(PlayerProfile p)
        {
            var (s, e) = CurrentWindow();
            double progress = Math.Max(0, Math.Min(1, (_clock.LocalNow() - s).TotalSeconds / (e - s).TotalSeconds));
            var rng = new Random(Data.StableHash(WeekId + p.PlayerId));   // string.GetHashCode her açılışta değişir: grup her açılışta yeniden karışıyordu
            var names = Nicknames.Where(n => n != p.RaceNickname).OrderBy(_ => rng.Next()).Take(GroupSize - 1).ToList();
            var list = new List<RaceEntry>();
            long startMs = Data.ToMs(s - _clock.LocalOffset);
            foreach (var n in names)
            {
                // Gerçek gruplardaki gibi: üçte biri neredeyse hiç oynamaz, üçte biri ara sıra, kalanı düzenli.
                // (Önce herkes 2–44 hedefliyordu; yeni katılan oyuncu 0 bayrakla hep en sonda kalıyordu.)
                int kind = rng.Next(100);
                int target = kind < 35 ? rng.Next(0, 2) : kind < 70 ? rng.Next(2, 11) : rng.Next(10, 31);
                int flags = (int)Math.Round(target * progress);
                list.Add(new RaceEntry { Name = n, Flags = flags, ReachedMs = startMs + rng.Next(1, 100000) * 1000L });
            }
            list.Add(new RaceEntry { Name = p.RaceNickname, Flags = Flags(p), ReachedMs = p.RaceLastFlagMs, IsPlayer = true });
            return Rank(list);
        }

        /// <summary>
        /// Sunucu grubu küçükse (az oyuncu) hazır rakiplerle GroupSize'a tamamlar: boş sıralama yarışı ölü gösteriyordu.
        /// Gerçek oyuncular korunur; eklenenler BuildGroup'un haftaya sabit rakipleridir.
        /// </summary>
        public List<RaceEntry> FillGroup(PlayerProfile p, List<RaceEntry> server)
        {
            if (server == null) return BuildGroup(p);
            if (server.Count >= GroupSize) return Rank(server);
            var list = new List<RaceEntry>(server);
            if (!list.Any(x => x.IsPlayer) && !string.IsNullOrEmpty(p.RaceNickname))
                list.Add(new RaceEntry { Name = p.RaceNickname, Flags = Flags(p), ReachedMs = p.RaceLastFlagMs, IsPlayer = true });
            var taken = new HashSet<string>(list.Select(x => x.Name));
            foreach (var bot in BuildGroup(p))
            {
                if (list.Count >= GroupSize) break;
                if (bot.IsPlayer || !taken.Add(bot.Name)) continue;
                list.Add(bot);
            }
            return Rank(list);
        }

        /// <summary>Sıralama: bayrak çok olan üstte; eşitlikte o sayıya önce ulaşan üstte (UAT RACE-06).</summary>
        public static List<RaceEntry> Rank(IEnumerable<RaceEntry> entries) =>
            entries.OrderByDescending(x => x.Flags).ThenBy(x => x.ReachedMs).ToList();

        /// <summary>Yarış bittiyse ve ödül alınmadıysa ödülü verir. 0 bayrak ödülsüz (UAT RACE-07).</summary>
        public (int rank, int coins) ClaimIfEnded(PlayerProfile p, List<RaceEntry> finalRanking)
        {
            if (IsActive || p.RaceWeek != WeekId || p.RaceRewardClaimedWeek == WeekId) return (0, 0);
            p.RaceRewardClaimedWeek = WeekId;
            if (p.RaceFlags == 0) return (0, 0);
            int rank = finalRanking.FindIndex(x => x.IsPlayer) + 1;
            if (rank < 1 || rank > Prizes.Length) return (rank, 0);
            p.Wallet.AddCoins(Prizes[rank - 1]);
            if (rank == 1) p.Cosmetics.Add($"frame-race-{WeekId}");
            return (rank, Prizes[rank - 1]);
        }
    }

    public sealed class PassReward
    {
        public int Coins;
        public Booster? Booster;
        public int BoosterCount;
        public string Cosmetic;
        /// <summary>Süreli sınırsız can (dakika). Altın Yol'un can avantajı buradan gelir.</summary>
        public int UnlimitedMinutes;
        public string Label;
    }

    /// <summary>Sezon teması: her 28 günlük sezon bir kilim coğrafyasına gider (oyuncu "Sezon 8" yerine "Mısır Sezonu" görür).</summary>
    public sealed class SeasonTheme
    {
        public string Key, Name, Costume20, Costume30, Color, Flag;
        public string Title => $"{Name} Sezonu";
    }

    /// <summary>Sezon kartı (Spec 2 §3, KumbaraPass 11.2): 28 gün, 30 seviye, kazanılan bölüm = 1 makara, 10 makara = 1 seviye.</summary>
    public sealed class SeasonPass
    {
        public const int Levels = 30;
        public const int SpoolsPerLevel = 10;
        public const int SeasonDays = 28;
        public static readonly DateTime Anchor = new DateTime(2026, 10, 27);   // Sezon 7 başlangıcı

        private readonly IClock _clock;
        public SeasonPass(IClock clock) { _clock = clock; }

        public int SeasonNumber => 7 + (int)Math.Floor((_clock.LocalDate() - Anchor).TotalDays / SeasonDays);
        public string SeasonKey => $"s{SeasonNumber}";

        /// <summary>Döngüdeki temalar (Sezon 7 = Fas). Liste uzak ayarla değiştirilebilir (season_themes: "anahtar:Ad:kostüm20:kostüm30:renk:bayrak;…").</summary>
        public static SeasonTheme[] Themes =
        {
            new SeasonTheme { Key = "fas", Name = "Fas", Costume20 = "Fes", Costume30 = "Kaftan", Color = "B8432F", Flag = "🇲🇦" },
            new SeasonTheme { Key = "misir", Name = "Mısır", Costume20 = "Nemes", Costume30 = "Keten Entari", Color = "C9A227", Flag = "🇪🇬" },
            new SeasonTheme { Key = "hindistan", Name = "Hindistan", Costume20 = "Türban", Costume30 = "Sari", Color = "D9622B", Flag = "🇮🇳" },
            new SeasonTheme { Key = "iran", Name = "İran", Costume20 = "Takke", Costume30 = "Abâ", Color = "1F6E8C", Flag = "🇮🇷" },
            new SeasonTheme { Key = "ortaasya", Name = "Orta Asya", Costume20 = "Börk", Costume30 = "Çapan", Color = "2E7D5B", Flag = "🏔" },
            new SeasonTheme { Key = "kafkasya", Name = "Kafkasya", Costume20 = "Papak", Costume30 = "Çerkeska", Color = "6A2C7A", Flag = "⛰" },
            new SeasonTheme { Key = "balkanlar", Name = "Balkanlar", Costume20 = "Fes", Costume30 = "Cepken", Color = "8C3B2E", Flag = "🌾" },
            new SeasonTheme { Key = "anadolu", Name = "Anadolu", Costume20 = "Yemeni", Costume30 = "Üçetek", Color = "C0392B", Flag = "🇹🇷" },
        };

        public static void ApplyThemes(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) return;
            var list = new List<SeasonTheme>();
            foreach (var part in spec.Split(';'))
            {
                var f = part.Split(':');
                if (f.Length < 5) continue;
                list.Add(new SeasonTheme { Key = f[0].Trim(), Name = f[1].Trim(), Costume20 = f[2].Trim(), Costume30 = f[3].Trim(), Color = f[4].Trim(), Flag = f.Length > 5 ? f[5].Trim() : "" });
            }
            if (list.Count > 0) Themes = list.ToArray();
        }

        public static SeasonTheme ThemeOf(int seasonNumber)
        {
            int n = Themes.Length, i = ((seasonNumber - 7) % n + n) % n;
            return Themes[i];
        }

        public SeasonTheme Theme => ThemeOf(SeasonNumber);
        public TimeSpan Remaining => Anchor.AddDays((SeasonNumber - 6) * SeasonDays) - _clock.LocalNow();

        /// <summary>Yeni sezona geçildiyse sıfırlar; alınmamış ödüller kaybolur (UAT PASS-04).</summary>
        public void Roll(PlayerProfile p)
        {
            if (p.SeasonId == SeasonKey) return;
            p.SeasonId = SeasonKey;
            p.SeasonSpools = 0;
            p.PassBonusClaimed = 0;
            p.PassRound = 0;
            p.PassRoundSeen = 0;
            p.GoldPass = false;
            p.PassClaimedFree.Clear();
            p.PassClaimedGold.Clear();
        }

        /// <summary>Son tur: 0 sezon yolu, 1 Usta Yolu. Usta Yolu da bitince her 10 bölüm bonus sandık.</summary>
        public const int MaxRound = 1;
        public static string RoundName(int round) => round >= 1 ? "Usta Yolu" : "Sezon Yolu";

        /// <summary>Bu turda sayılan makara (önceki turların 300'ü düşülür; fazlası yeni tura devreder).</summary>
        private static int Base(PlayerProfile p) => Math.Max(0, p.SeasonSpools - p.PassRound * Levels * SpoolsPerLevel);
        public int Level(PlayerProfile p) => Math.Min(Levels, Base(p) / SpoolsPerLevel);
        public int SpoolsInLevel(PlayerProfile p) => Level(p) >= Levels ? SpoolsPerLevel : Base(p) % SpoolsPerLevel;

        public void OnLevelWon(PlayerProfile p)
        {
            Roll(p);
            p.SeasonSpools++;   // 30. seviyeden sonra da sayılır: Usta Yolu'na devreder, o da bitince bonus sandık
            TryAdvanceRound(p);
        }

        /// <summary>Bu turda alınabilir ödül var mı (altın yalnızca açıksa sayılır).</summary>
        public bool AnyClaimable(PlayerProfile p)
        {
            for (int l = 1; l <= Level(p); l++)
                if (CanClaim(p, l, false) || (p.GoldPass && CanClaim(p, l, true))) return true;
            return false;
        }

        /// <summary>
        /// Sezon yolu 30'a ulaştı ve ödülleri alındıysa Usta Yolu açılır (ödül kaybolmasın diye alınmadan geçilmez).
        /// Fazla makara yeni tura sayılır. Açıldıysa true.
        /// </summary>
        public bool TryAdvanceRound(PlayerProfile p)
        {
            if (p.PassRound >= MaxRound || Level(p) < Levels || AnyClaimable(p)) return false;
            p.PassRound++;
            p.PassClaimedFree.Clear();
            p.PassClaimedGold.Clear();
            return true;
        }

        // ---------------------------------------------------------------- Bonus sandık (Usta Yolu sonrası)
        // Oyuncu iki yolu da erken bitirince ödül yolu boş kalmasın: her 10 bölüm 1 sandık; Altın Yol'da daha zengin.

        public int BonusEarned(PlayerProfile p) => p.PassRound < MaxRound ? 0 : Math.Max(0, (Base(p) - Levels * SpoolsPerLevel) / SpoolsPerLevel);
        public int BonusAvailable(PlayerProfile p) => p.PassRound >= MaxRound && Level(p) >= Levels ? Math.Max(0, BonusEarned(p) - p.PassBonusClaimed) : 0;
        /// <summary>Sıradaki bonus sandığa kazanılmış bölüm (0–9).</summary>
        public int BonusProgress(PlayerProfile p) => p.PassRound >= MaxRound && Level(p) >= Levels ? Math.Max(0, Base(p) - Levels * SpoolsPerLevel) % SpoolsPerLevel : 0;

        public static PassReward BonusReward(int index, bool gold)
        {
            var booster = new[] { Kilim.Core.Booster.Undo, Kilim.Core.Booster.Swap, Kilim.Core.Booster.SingleStitch }[index % 3];
            return gold
                ? new PassReward { Coins = 400, Booster = booster, BoosterCount = 1, Label = "Bonus sandık: 400 coin + 1 güçlendirici" }
                : new PassReward { Coins = 150, Label = "Bonus sandık: 150 coin" };
        }

        public PassReward ClaimBonus(PlayerProfile p)
        {
            Roll(p);
            if (BonusAvailable(p) <= 0) return null;
            var r = BonusReward(p.PassBonusClaimed, p.GoldPass);
            p.PassBonusClaimed++;
            if (r.Coins > 0) p.Wallet.AddCoins(r.Coins);
            if (r.Booster.HasValue) p.Wallet.AddBooster(r.Booster.Value, r.BoosterCount);
            return r;
        }

        /// <summary>Usta Yolu (2. tur) ücretsiz ödülleri: sezon yolundan belirgin büyük (yaklaşık 2 kat), 10/20/30 Usta sandığı.</summary>
        public static PassReward MasterFreeReward(int level)
        {
            if (level == 30) return new PassReward { Coins = 1000, Booster = Kilim.Core.Booster.SingleStitch, BoosterCount = 2, Label = "Usta sandığı: 1.000 coin + Yama ×2" };
            if (level % 10 == 0) return new PassReward { Coins = 500, Label = "Usta sandığı: 500 coin" };
            switch (level % 3)
            {
                case 0: return new PassReward { Coins = 200 + level * 8, Label = $"{200 + level * 8} coin" };
                case 1: return new PassReward { Booster = Kilim.Core.Booster.Swap, BoosterCount = 2, Label = "Değiştir ×2" };
                default: return new PassReward { Booster = Kilim.Core.Booster.Undo, BoosterCount = 2, Label = "Geri Al ×2" };
            }
        }

        /// <summary>Usta Yolu altın ödülleri: daha uzun sınırsız can, büyük coin sandıkları, sonunda Usta hazinesi.</summary>
        public static PassReward MasterGoldReward(int level)
        {
            if (level == 1) return new PassReward { UnlimitedMinutes = 120, Label = "Sınırsız can 2 saat" };
            if (level == 8 || level == 16) return new PassReward { UnlimitedMinutes = 180, Label = "Sınırsız can 3 saat" };
            if (level == 25) return new PassReward { UnlimitedMinutes = 240, Label = "Sınırsız can 4 saat" };
            if (level == 10) return new PassReward { Coins = 1500, Booster = Kilim.Core.Booster.SingleStitch, BoosterCount = 2, Label = "Usta sandığı: 1.500 coin + Yama ×2" };
            if (level == 20) return new PassReward { Coins = 2000, Booster = Kilim.Core.Booster.Undo, BoosterCount = 3, Label = "Usta sandığı: 2.000 coin + Geri Al ×3" };
            if (level == 30) return new PassReward { Coins = 3000, Booster = Kilim.Core.Booster.Swap, BoosterCount = 3, Label = "Usta hazinesi: 3.000 coin + Değiştir ×3" };
            switch (level % 3)
            {
                case 0: return new PassReward { Coins = 500 + level * 15, Label = $"{500 + level * 15} coin" };
                case 1: return new PassReward { Booster = Kilim.Core.Booster.Undo, BoosterCount = 3, Label = "Geri Al ×3" };
                default: return new PassReward { Booster = Kilim.Core.Booster.SingleStitch, BoosterCount = 2, Label = "Yama ×2" };
            }
        }

        public static PassReward FreeReward(int level, int round) => round >= 1 ? MasterFreeReward(level) : FreeReward(level);
        public static PassReward GoldReward(int level, SeasonTheme theme, int round) => round >= 1 ? MasterGoldReward(level) : GoldReward(level, theme);

        public static PassReward FreeReward(int level)
        {
            if (level % 10 == 0) return new PassReward { Coins = 250, Label = "Sandık: 250 coin" };
            switch (level % 3)
            {
                case 0: return new PassReward { Coins = 100 + level * 5, Label = $"{100 + level * 5} coin" };
                case 1: return new PassReward { Booster = Kilim.Core.Booster.Swap, BoosterCount = 1, Label = "Değiştir ×1" };
                default: return new PassReward { Booster = Kilim.Core.Booster.Undo, BoosterCount = 1, Label = "Geri Al ×1" };
            }
        }

        public static PassReward GoldReward(int level, SeasonTheme theme = null)
        {
            var th = theme ?? Themes[0];
            // Süreli sınırsız can: sezon boyunca 4 kez (toplam 8 saat) — kalıcı sınırsız can yerine.
            if (level == 1) return new PassReward { UnlimitedMinutes = 60, Label = "Sınırsız can 1 saat" };
            if (level == 8) return new PassReward { UnlimitedMinutes = 120, Label = "Sınırsız can 2 saat" };
            if (level == 16) return new PassReward { UnlimitedMinutes = 120, Label = "Sınırsız can 2 saat" };
            if (level == 25) return new PassReward { UnlimitedMinutes = 180, Label = "Sınırsız can 3 saat" };
            if (level == 10) return new PassReward { Cosmetic = $"frame-{th.Key}", Label = $"Çerçeve: {th.Name}" };
            if (level == 20) return new PassReward { Cosmetic = $"pamuk-{th.Key}-20", Label = $"Pamuk: {th.Costume20}" };
            if (level == 30) return new PassReward { Cosmetic = $"pamuk-{th.Key}-30", Coins = 1000, Label = $"Pamuk: {th.Costume30} + 1.000 coin" };
            switch (level % 3)
            {
                case 0: return new PassReward { Coins = 300 + level * 10, Label = $"{300 + level * 10} coin" };
                case 1: return new PassReward { Booster = Kilim.Core.Booster.Undo, BoosterCount = 2, Label = "Geri Al ×2" };
                default: return new PassReward { Booster = Kilim.Core.Booster.SingleStitch, BoosterCount = 1, Label = "Yama ×1" };
            }
        }

        public bool CanClaim(PlayerProfile p, int level, bool gold) =>
            level >= 1 && level <= Level(p) && (gold ? p.GoldPass && !p.PassClaimedGold.Contains(level)
                                                     : !p.PassClaimedFree.Contains(level));

        public PassReward Claim(PlayerProfile p, int level, bool gold)
        {
            if (!CanClaim(p, level, gold)) return null;
            var r = gold ? GoldReward(level, Theme, p.PassRound) : FreeReward(level, p.PassRound);
            (gold ? p.PassClaimedGold : p.PassClaimedFree).Add(level);
            if (r.Coins > 0) p.Wallet.AddCoins(r.Coins);
            if (r.Booster.HasValue) p.Wallet.AddBooster(r.Booster.Value, r.BoosterCount);
            if (r.Cosmetic != null) p.Cosmetics.Add(r.Cosmetic);
            if (r.UnlimitedMinutes > 0)
            {
                long now = Data.ToMs(_clock.UtcNow);
                p.UnlimitedLivesUntilMs = Math.Max(p.UnlimitedLivesUntilMs, now) + r.UnlimitedMinutes * 60_000L;
            }
            TryAdvanceRound(p);   // son ödül alınınca Usta Yolu açılır
            return r;
        }

        /// <summary>Altın yol açılınca geçmiş seviyelerin altın ödülleri alınabilir hale gelir (talep edilerek).</summary>
        public void UnlockGold(PlayerProfile p) { Roll(p); p.GoldPass = true; }
    }
}
