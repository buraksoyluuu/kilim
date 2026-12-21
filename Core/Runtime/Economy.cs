using System;
using System.Collections.Generic;

namespace Kilim.Core
{
    public enum Booster { Undo, Swap, SingleStitch }

    /// <summary>Ekonomi sabitleri (Spec 2 §2–§3). Canlıda remote config ile ezilebilir.</summary>
    public sealed class EconomyConfig
    {
        public int StartingCoins = 500;
        // Ekonomi dengesi (0.5.1): ortalama oyuncu ~2 bölümde 1 ipucu (100), ~4 bölümde 1 devam (300) kazanır;
        // 1.000 coin paketi (0,99 $) ≈ 12–14 bölüm. Bonuslar temel ödüle TOPLANIR (çarpılmaz) ve tek bölüm üst sınırlıdır.
        // 0.6.1 (21.12 video analizi): cüzdan hiç daralmıyordu (16 bölümde 450–900 coin, harcama sebebi yok). Bölüm ödülü yarıya.
        public int WinBase = 20;
        public int WinPerExtraStar = 8;
        public int BossBonus = 80;
        /// <summary>Tek bölümden (reklam ×2 hariç) gelebilecek en çok coin. Uzak ayar: win_coin_cap.</summary>
        public int WinCoinCap = 350;
        public int PiggyPerWin = 20;
        public int PiggyCap = 2000;
        public int FreeBoostersOnUnlock = 1;   // 0.6.1: tanıtımda 1 tane (önce 3; envanter hep doluydu). Uzak ayar: free_boosters_unlock
        public int[] ContinueLadder = { 300, 900, 1800 };   // ilk devam ucuz (önce 600): ilk kayıpta bırakma azalsın
        public int ContinueGrantSingleStitch = 2;
        public int ContinueGrantSwap = 1;

        public readonly Dictionary<Booster, int> BoosterPrice = new Dictionary<Booster, int>
        {
            { Booster.Undo, 200 }, { Booster.Swap, 400 }, { Booster.SingleStitch, 500 },
        };

        public readonly Dictionary<Booster, int> BoosterUnlockLevel = new Dictionary<Booster, int>
        {
            { Booster.Undo, 6 }, { Booster.Swap, 9 }, { Booster.SingleStitch, 12 },
        };

        public static EconomyConfig Default => new EconomyConfig();

        public int WinCoins(int stars, bool boss)
        {
            if (stars < 1 || stars > 3) throw new ArgumentOutOfRangeException(nameof(stars));
            return WinBase + WinPerExtraStar * (stars - 1) + (boss ? BossBonus : 0);
        }

        /// <summary>n. devam teklifi (0 tabanlı) fiyatı; merdiven bitince son basamak tekrarlanır.</summary>
        public int ContinuePrice(int continueIndex) =>
            ContinueLadder[Math.Min(continueIndex, ContinueLadder.Length - 1)];
    }

    /// <summary>
    /// Oyuncu cüzdanı: coin, ilmek (yıldız), güçlendirici stokları, kumbara.
    /// Kural: bakiye asla negatif olmaz (iade dahil, UAT IAP-10).
    /// </summary>
    public sealed class Wallet
    {
        private readonly Dictionary<Booster, int> _boosters = new Dictionary<Booster, int>
        {
            { Booster.Undo, 0 }, { Booster.Swap, 0 }, { Booster.SingleStitch, 0 },
        };
        private readonly HashSet<Booster> _unlocked = new HashSet<Booster>();
        private readonly Dictionary<int, int> _bestStars = new Dictionary<int, int>();

        public int Coins { get; private set; }
        public int Ilmek { get; private set; }
        public int Piggy { get; private set; }

        public event Action Changed;

        public Wallet(int startingCoins) { Coins = startingCoins; }

        public IReadOnlyDictionary<int, int> AllBestStars => _bestStars;

        // ---------- Kayıt ----------

        public Dictionary<string, object> Save()
        {
            var boosters = new Dictionary<string, object>();
            foreach (var kv in _boosters) boosters[kv.Key.ToString()] = kv.Value;
            var unlocked = new List<object>();
            foreach (var b in _unlocked) unlocked.Add(b.ToString());
            var stars = new Dictionary<string, object>();
            foreach (var kv in _bestStars) stars[kv.Key.ToString()] = kv.Value;
            return new Dictionary<string, object>
            {
                { "coins", Coins }, { "ilmek", Ilmek }, { "piggy", Piggy },
                { "boosters", boosters }, { "unlocked", unlocked }, { "stars", stars },
            };
        }

        public static Wallet Load(Dictionary<string, object> d)
        {
            var w = new Wallet(Data.Int(d, "coins"));
            w.Ilmek = Data.Int(d, "ilmek");
            w.Piggy = Data.Int(d, "piggy");
            foreach (var kv in Data.Dict(d, "boosters"))
                if (Enum.TryParse<Booster>(kv.Key, out var b)) w._boosters[b] = Convert.ToInt32(kv.Value);
            foreach (var o in Data.List(d, "unlocked"))
                if (Enum.TryParse<Booster>((string)o, out var b)) w._unlocked.Add(b);
            foreach (var kv in Data.Dict(d, "stars"))
                w._bestStars[int.Parse(kv.Key)] = Convert.ToInt32(kv.Value);
            return w;
        }

        /// <summary>Ev görevine ilmek harcar.</summary>
        public void AddIlmek(int amount)
        {
            if (amount <= 0) return;
            Ilmek += amount;
            Changed?.Invoke();
        }

        public bool TrySpendIlmek(int amount)
        {
            if (amount < 0 || Ilmek < amount) return false;
            Ilmek -= amount;
            Changed?.Invoke();
            return true;
        }

        public int BoosterCount(Booster b) => _boosters[b];
        public bool IsUnlocked(Booster b) => _unlocked.Contains(b);
        public int BestStars(int levelId) => _bestStars.TryGetValue(levelId, out var s) ? s : 0;

        public void AddCoins(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Coins += amount;
            Changed?.Invoke();
        }

        public bool TrySpend(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (Coins < amount) return false;
            Coins -= amount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>İade edilen coin'i düşer; bakiye 0'ın altına inmez (UAT IAP-10).</summary>
        public void Revoke(int amount)
        {
            Coins = Math.Max(0, Coins - Math.Max(0, amount));
            Changed?.Invoke();
        }

        public void AddBooster(Booster b, int n)
        {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
            _boosters[b] += n;
            Changed?.Invoke();
        }

        public bool TryConsumeBooster(Booster b)
        {
            if (_boosters[b] <= 0) return false;
            _boosters[b]--;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Bölüm kazanılınca çağrılır; güçlendirici açılışlarını uygular.</summary>
        public void UnlockBoostersUpTo(int levelReached, EconomyConfig cfg)
        {
            foreach (var kv in cfg.BoosterUnlockLevel)
                if (levelReached >= kv.Value && _unlocked.Add(kv.Key))
                    _boosters[kv.Key] += cfg.FreeBoostersOnUnlock;
            Changed?.Invoke();
        }

        /// <summary>
        /// Bölüm kazancı. Coin her kazanışta verilir; ilmek yalnızca en iyi yıldız farkı kadar eklenir (Spec 1 §4).
        /// Dönen değer: (coin, eklenen ilmek, kumbaraya eklenen).
        /// </summary>
        public (int coins, int ilmek, int piggy) ApplyWin(int levelId, int stars, bool boss, EconomyConfig cfg, bool replay = false)
        {
            // Tekrar oynanan bölüm: coin yarı, kumbara yok; ilmek yine yalnızca yeni yıldız kadar.
            int coins = replay ? cfg.WinCoins(stars, boss) / 2 : cfg.WinCoins(stars, boss);
            int prev = BestStars(levelId);
            int ilmek = Math.Max(0, stars - prev);
            if (stars > prev) _bestStars[levelId] = stars;
            int piggyAdd = replay ? 0 : Math.Max(0, Math.Min(cfg.PiggyPerWin, cfg.PiggyCap - Piggy));
            Coins += coins;
            Ilmek += ilmek;
            Piggy += piggyAdd;
            Changed?.Invoke();
            return (coins, ilmek, piggyAdd);
        }

        /// <summary>Kumbara kırıldı (IAP onayı sonrası): içerik coin'e geçer.</summary>
        public int BreakPiggy()
        {
            int v = Piggy;
            Coins += v;
            Piggy = 0;
            Changed?.Invoke();
            return v;
        }
    }

    /// <summary>
    /// Bir bölümdeki devam merdiveni (Spec 2 §3). Reklamla devam bölüm başına 1 kez ve yalnızca 1. basamakta.
    /// Reklam ödülü gelmezse hak harcanmaz (UAT ADS-12).
    /// </summary>
    public sealed class ContinueLadder
    {
        private readonly EconomyConfig _cfg;
        public int ContinuesTaken { get; private set; }
        public bool AdContinueUsed { get; private set; }

        public ContinueLadder(EconomyConfig cfg) { _cfg = cfg; }

        public int CurrentPrice => _cfg.ContinuePrice(ContinuesTaken);
        public bool IsLastChance => ContinuesTaken >= _cfg.ContinueLadder.Length - 1;
        public bool CanUseAd => !AdContinueUsed && ContinuesTaken == 0;

        public bool TryContinueWithCoins(Wallet w, GameSession s)
        {
            if (s.State != SessionState.Failed) return false;
            if (!w.TrySpend(CurrentPrice)) return false;
            Grant(w, s);
            return true;
        }

        /// <summary>Reklam SDK'sı "ödül kazanıldı" dediğinde çağrılır; erken kapatmada çağrılmaz.</summary>
        public bool ContinueWithRewardedAd(Wallet w, GameSession s)
        {
            if (s.State != SessionState.Failed || !CanUseAd) return false;
            AdContinueUsed = true;
            Grant(w, s);
            return true;
        }

        private void Grant(Wallet w, GameSession s)
        {
            w.AddBooster(Booster.SingleStitch, _cfg.ContinueGrantSingleStitch);
            w.AddBooster(Booster.Swap, _cfg.ContinueGrantSwap);
            ContinuesTaken++;
            s.ContinueAfterFail();
        }
    }

    /// <summary>
    /// Günlük ücretsiz Geri Al: Geri Al açıksa ve hak kalmadıysa günde bir kez 1 hak verilir (bölüm başında).
    /// Stoğu olan oyuncuya verilmez; birikmez.
    /// </summary>
    public static class DailyUndo
    {
        public static bool Grant(PlayerProfile p, string today)
        {
            if (p.FreeUndoDay == today) return false;
            if (!p.Wallet.IsUnlocked(Booster.Undo) || p.Wallet.BoosterCount(Booster.Undo) > 0) return false;
            p.FreeUndoDay = today;
            p.Wallet.AddBooster(Booster.Undo, 1);
            return true;
        }
    }

    /// <summary>
    /// Serbest Dokuma ödülü: biten her kilim 1 ilmek, günde en çok <see cref="DailyIlmek"/> (ana bölümlerin yerini almasın;
    /// oyuncu ödül için değil rahatlamak için oynar). Sınırdan sonra dokumaya devam edilir, ödül verilmez.
    /// </summary>
    public static class FreeWeave
    {
        public const int DailyIlmek = 3;
        public const int FromLevel = 5;

        public static int LeftToday(PlayerProfile p, string today) => p.FreeWeaveDay == today ? Math.Max(0, DailyIlmek - p.FreeWeaveToday) : DailyIlmek;

        public static int OnWin(PlayerProfile p, string today)
        {
            if (p.FreeWeaveDay != today) { p.FreeWeaveDay = today; p.FreeWeaveToday = 0; }
            p.FreeWeaveTotal++;
            if (p.FreeWeaveToday >= DailyIlmek) return 0;
            p.FreeWeaveToday++;
            p.Wallet.AddIlmek(1);
            return 1;
        }
    }

    /// <summary>Oyun tarzı: bölümler ve ilerleme herkes için aynı, yalnız kurallar değişir.</summary>
    public enum PlayStyle { Calm, Balanced, Master }

    /// <summary>
    /// Sakin: süre yok, tıkanınca hep geri alınır, ipucu tahtada, daha az düğüm/güve (eski Kolay mod).
    /// Dengeli: varsayılan; süre var, bölüm başına tıkanma bağışı.
    /// Usta: bağışlama ve ipucu yok, süre daha sıkı; karşılığında kazanılan coin'e bonus.
    /// </summary>
    public static class PlayStyles
    {
        public const int AskFromLevel = 2;          // ilk (öğretici) bölümden hemen sonra, ana ekrana ilk gelişte sorulur
        public const int MasterOfferStreak = 5;     // üst üste ilk denemede 3 yıldız → Usta teklifi
        public const double MasterTimerMult = 0.85;

        public static PlayStyle Of(PlayerProfile p) => p.EasyMode ? PlayStyle.Calm : p.MasterMode ? PlayStyle.Master : PlayStyle.Balanced;

        public static void Set(PlayerProfile p, PlayStyle s)
        {
            p.EasyMode = s == PlayStyle.Calm;
            p.MasterMode = s == PlayStyle.Master;
        }

        public static string Key(PlayStyle s) => s == PlayStyle.Calm ? "calm" : s == PlayStyle.Master ? "master" : "balanced";
        // "Usta" bölüm kademesinin de adı (Bölüm 42 · Usta); "Zorlu" da zorlu (boss) bölümlerin etiketi; karışmasın diye zor tarzın adı "Uzman".
        public static string Name(PlayStyle s) => s == PlayStyle.Calm ? "Sakin" : s == PlayStyle.Master ? "Uzman" : "Dengeli";
    }
}
