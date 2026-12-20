using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>
    /// Dekor derinliği (PR4): her oda görevi bir dekor noktasıdır ve 3 varyantı vardır. Görev yapılırken seçilen varyant
    /// ilmekle (mevcut akış) gelir; diğer varyantlar coinle alınır (fiyat oda ilerledikçe artar). Sahip olunan varyantlar
    /// arasında geçiş ücretsizdir. Oda tamamlanınca coin + sandık; evin albümü tamamlanınca rozet + ödül. Paralı (IAP) varyant yok.
    /// Kayıt: PlayerProfile (DecorOwned, HomeStyles, RoomRewarded, AlbumRewarded); eski kayıtlar Migrate ile taşınır.
    /// </summary>
    public static class Decor
    {
        public const int CurrentVersion = 1;
        public static readonly string[] DefaultVariants = { "Klasik", "Doğal", "Renkli" };

        public static string[] Variants(HomeTask t) => t.Styles != null && t.Styles.Length >= 3 ? t.Styles.Take(3).ToArray() : DefaultVariants;

        public static string Key(HomeTask t, int i) => $"{t.Id}:{i}";

        public static int SelectedIndex(PlayerProfile p, HomeTask t)
        {
            var v = Variants(t);
            return p.HomeStyles.TryGetValue(t.Id, out var s) ? Math.Max(0, Array.IndexOf(v, s)) : 0;
        }

        public static bool Owns(PlayerProfile p, HomeTask t, int i) => p.DecorOwned.Contains(Key(t, i));

        /// <summary>Odanın tüm evler içindeki sırası (fiyat basamağı).</summary>
        public static int GlobalAreaIndex(HomeTask t)
        {
            int idx = 0;
            foreach (var h in Home.Houses)
            {
                for (int a = 0; a < h.Areas.Length; a++, idx++)
                    if (h.Id == t.House && h.Areas[a] == t.Area) return idx;
            }
            return idx;
        }

        public static int Price(GameConfig cfg, HomeTask t, int i) =>
            i <= 0 ? 0 : cfg.DecorCoinBase + cfg.DecorCoinStep * GlobalAreaIndex(t) + (i - 1) * cfg.DecorCoinStep;

        /// <summary>Oyuncuya özel fiyat (Köy Meydanı Pazar indirimi).</summary>
        public static int Price(GameConfig cfg, HomeTask t, int i, PlayerProfile p) => Village.DecorPrice(p, Price(cfg, t, i));

        /// <summary>Görev yapılınca seçilen varyant (ilmekle) sahiplenilir.</summary>
        public static void OnTaskDone(PlayerProfile p, HomeTask t)
        {
            int i = SelectedIndex(p, t);
            p.HomeStyles[t.Id] = Variants(t)[i];
            p.DecorOwned.Add(Key(t, i));
        }

        public enum BuyResult { Selected, Bought, NotDone, NotEnoughCoins, Disabled }

        /// <summary>Varyantı seç; sahip değilse coinle satın al. Sahip olunan varyanta geçiş ücretsiz.</summary>
        public static BuyResult SelectOrBuy(PlayerProfile p, GameConfig cfg, HomeTask t, int i, out int cost)
        {
            cost = 0;
            if (!p.HomeTasksDone.Contains(t.Id)) return BuyResult.NotDone;
            var v = Variants(t);
            if (i < 0 || i >= v.Length) return BuyResult.NotDone;
            if (Owns(p, t, i)) { p.HomeStyles[t.Id] = v[i]; return BuyResult.Selected; }
            if (!cfg.DecorOn) return BuyResult.Disabled;
            cost = Price(cfg, t, i, p);
            if (!p.Wallet.TrySpend(cost)) return BuyResult.NotEnoughCoins;
            p.DecorOwned.Add(Key(t, i));
            p.HomeStyles[t.Id] = v[i];
            return BuyResult.Bought;
        }

        /// <summary>Oda bitti ödülü (bir kez): coin + sandık (rastgele güçlendirici, deterministik oda anahtarıyla).</summary>
        public static (int coins, Booster? booster) RoomReward(PlayerProfile p, GameConfig cfg, House h, int area)
        {
            string key = $"{h.Id}:{area}";
            if (!h.Tasks.Skip(area * 4).Take(4).All(t => p.HomeTasksDone.Contains(t.Id)) || !p.RoomRewarded.Add(key)) return (0, null);
            int coins = cfg.RoomCompleteCoins;
            p.Wallet.AddCoins(coins);
            Booster? b = null;
            if (cfg.RoomChestOn)
            {
                var all = (Booster[])Enum.GetValues(typeof(Booster));
                b = all[(int)(Data.StableHash(key) & 0x7fffffff) % all.Length];
                p.Wallet.AddBooster(b.Value, 1);
            }
            return (coins, b);
        }

        public static (int owned, int total) Album(PlayerProfile p, House h)
        {
            int total = h.Tasks.Count * 3;
            int owned = h.Tasks.Sum(t => Enumerable.Range(0, 3).Count(i => Owns(p, t, i)));
            return (owned, total);
        }

        /// <summary>Albüm tamamlandı ödülü (bir kez): coin. Rozet = AlbumRewarded içinde ev kimliği.</summary>
        public static int AlbumReward(PlayerProfile p, GameConfig cfg, House h)
        {
            var (o, tot) = Album(p, h);
            if (o < tot || !p.AlbumRewarded.Add(h.Id)) return 0;
            p.Wallet.AddCoins(cfg.AlbumRewardCoins);
            return cfg.AlbumRewardCoins;
        }

        /// <summary>
        /// Eski kayıt taşıma (v0 → v1): yapılmış her görevin seçili stili (yoksa ilk varyant) sahiplenilir.
        /// Daha önce ücretsiz değiştirilebilen diğer stiller artık coinli (karar: 30.11). İlerleme kaybolmaz.
        /// </summary>
        public static void Migrate(PlayerProfile p)
        {
            if (p.DecorVersion >= CurrentVersion) return;
            foreach (var t in Home.All)
            {
                if (!p.HomeTasksDone.Contains(t.Id)) continue;
                int i = SelectedIndex(p, t);
                p.HomeStyles[t.Id] = Variants(t)[i];
                p.DecorOwned.Add(Key(t, i));
            }
            p.DecorVersion = CurrentVersion;
        }
    }
}
