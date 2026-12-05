using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>
    /// Köy Meydanı yapılarının kalıcı avantajları. Bir yapı (alan) 4 görevi bitince avantajı açılır.
    /// Alan anahtarları <see cref="Home"/>'daki köy mekânının AreaArt dizisiyle aynıdır.
    /// </summary>
    public static class Village
    {
        public const string HouseId = "koy";
        public const string Cesme = "cesme", Firin = "firin", Degirmen = "degirmen", Kahve = "kahve", Pazar = "pazar", Dugun = "dugun";

        /// <summary>Avantaj açıklaması (oyuncuya, kilitliyken de gösterilir: merak).</summary>
        public static readonly Dictionary<string, string> PerkText = new Dictionary<string, string>
        {
            { Cesme, "Çeşme: her gün canların ücretsiz dolar" },
            { Firin, "Fırın: her gün bir güçlendirici hediye" },
            { Degirmen, "Değirmen: her 3 yeni bölümde +1 ilmek" },
            { Kahve, "Kahvehane: bölüm coinine +%10" },
            { Pazar, "Pazar: dekor stilleri %20 indirimli" },
            { Dugun, "Düğün meydanı: kilim dokuma %20 ucuz" },
        };

        public static House House => Home.Houses.FirstOrDefault(h => h.Id == HouseId);

        public static int AreaIndex(string key)
        {
            var h = House;
            return h == null ? -1 : Array.IndexOf(h.AreaArt, key);
        }

        /// <summary>Yapının 4 görevi bitti mi.</summary>
        public static bool Has(PlayerProfile p, string key)
        {
            var h = House;
            int i = AreaIndex(key);
            return h != null && i >= 0 && Home.DoneInArea(p, h, i) >= 4;
        }

        public static IEnumerable<string> Keys => House?.AreaArt ?? Array.Empty<string>();

        // --- Günlük avantajlar (yerel gün anahtarı "yyyy-MM-dd") ---

        public static bool CesmeReady(PlayerProfile p, string today) => Has(p, Cesme) && p.PerkCesmeDay != today;

        public static bool ClaimCesme(PlayerProfile p, string today, Lives lives)
        {
            if (!CesmeReady(p, today) || lives.IsFull) return false;
            p.PerkCesmeDay = today;
            lives.Refill();
            return true;
        }

        public static bool FirinReady(PlayerProfile p, string today) => Has(p, Firin) && p.PerkFirinDay != today;

        /// <summary>Günün güçlendiricisi (gün anahtarına göre sırayla): Undo, Swap, SingleStitch.</summary>
        public static Booster? ClaimFirin(PlayerProfile p, string today)
        {
            if (!FirinReady(p, today)) return null;
            p.PerkFirinDay = today;
            var all = (Booster[])Enum.GetValues(typeof(Booster));
            int seed = 0;
            foreach (var ch in today) seed = seed * 31 + ch;
            var b = all[Math.Abs(seed) % all.Length];
            p.Wallet.AddBooster(b, 1);
            return b;
        }

        // --- Bölüm kazanınca uygulanan avantajlar (GameFlow.CompleteWin) ---

        /// <summary>Değirmen: yeni bölüm kazanışlarında her 3'üncüde +1 ilmek. Dönen: eklenen ilmek.</summary>
        public static int OnNewLevelWon(PlayerProfile p)
        {
            if (!Has(p, Degirmen)) return 0;
            p.MillWins++;
            if (p.MillWins % 3 != 0) return 0;
            p.Wallet.AddIlmek(1);
            return 1;
        }

        /// <summary>Kahvehane: bölüm coinine +%10 (en az 1). Dönen: eklenen coin.</summary>
        public static int CoinBonus(PlayerProfile p, int coins)
        {
            if (!Has(p, Kahve) || coins <= 0) return 0;
            int extra = Math.Max(1, coins / 10);
            p.Wallet.AddCoins(extra);
            return extra;
        }

        /// <summary>Pazar: dekor fiyat çarpanı.</summary>
        public static int DecorPrice(PlayerProfile p, int price) => p != null && Has(p, Pazar) ? price * 80 / 100 : price;

        /// <summary>Düğün meydanı: dokuma maliyet çarpanı.</summary>
        public static int LoomCost(PlayerProfile p, int cost) => Has(p, Dugun) ? Math.Max(1, cost * 80 / 100) : cost;
    }

    public sealed class KilimDef
    {
        public string Id, Region, Motif, Meaning;
        public KilimDef(string id, string region, string motif, string meaning) { Id = id; Region = region; Motif = motif; Meaning = meaning; }
    }

    public sealed class LoomStep
    {
        public bool Ok;
        public bool Completed;
        public int Coins;
        public Booster[] Boosters = Array.Empty<Booster>();
        public KilimDef Kilim;
    }

    /// <summary>
    /// Kilim Tezgâhı: Kasaba Konağı bitince açılır, hiç bitmeyen ilmek harcama alanı. Her kilim birkaç aşamada dokunur;
    /// her aşama ilmek ister. Biten kilim müzeye asılır, ödül verir. 12 desenden sonra aynı desenler yeni renklerle (tur) gelir.
    /// </summary>
    public static class Loom
    {
        public static readonly KilimDef[] Kilims =
        {
            new KilimDef("elibelinde", "Uşak", "Elibelinde", "Bereketin ve analığın simgesi."),
            new KilimDef("kocboynuzu", "Kars", "Koçboynuzu", "Güç ve kahramanlık demek."),
            new KilimDef("goz", "Milas", "Göz", "Nazardan korur."),
            new KilimDef("pitrak", "Bergama", "Pıtrak", "Kötülük yapışmasın diye dokunur."),
            new KilimDef("yildiz", "Konya", "Yıldız", "Mutluluk ve yol göstericilik."),
            new KilimDef("hayatagaci", "Yahyalı", "Hayat ağacı", "Ölümsüzlüğün ve soyun devamı."),
            new KilimDef("suyolu", "Kapadokya", "Su yolu", "Hayatın akışı, bolluk."),
            new KilimDef("kurtizi", "Sivas", "Kurt izi", "Sürüyü kurttan korur."),
            new KilimDef("akrep", "Malatya", "Akrep", "Kötülüğe karşı kalkan."),
            new KilimDef("muska", "Aydın", "Muska", "Uğur getirir, korur."),
            new KilimDef("sacbagi", "Ayvacık", "Saç bağı", "Evlenme isteği, sevgi."),
            new KilimDef("bukagi", "Denizli", "Bukağı", "Ailenin birliği, beraberlik."),
        };

        /// <summary>Tezgâhın açıldığı bölüm (ilmek harcama merakı erken hissedilsin; önce yalnız Konak'tan sonraydı).</summary>
        public const int OpenFromLevel = 12;

        /// <summary>Kasaba Konağı (4. mekân) bitti mi: tezgâh sınırsız dokur.</summary>
        public static bool Free(PlayerProfile p)
        {
            var konak = Home.Houses.FirstOrDefault(h => h.Id == "konak");
            return konak != null && Home.IsComplete(p, konak);
        }

        /// <summary>12. bölümde (ya da Konak bitince) açılır.</summary>
        public static bool Unlocked(PlayerProfile p) =>
            p.CurrentLevel >= OpenFromLevel || p.LoomIndex > 0 || p.LoomStage > 0 || Free(p);

        /// <summary>
        /// Konak bitene kadar tezgâh evlerin önüne geçmez: biten her mekân bir kilim daha açar (ilk kilim hemen).
        /// Kilitliyse sıradaki kilimi açacak mekânı döndürür; değilse null.
        /// </summary>
        public static House GatedBy(PlayerProfile p)
        {
            if (Free(p)) return null;
            int done = Home.Houses.Count(h => Home.IsComplete(p, h));
            if (p.LoomIndex <= done) return null;
            return Home.Houses.FirstOrDefault(h => !Home.IsComplete(p, h));
        }

        public static KilimDef Current(PlayerProfile p) => Kilims[p.LoomIndex % Kilims.Length];

        /// <summary>Kaçıncı tur (0 = ilk renkler).</summary>
        public static int Round(PlayerProfile p) => p.LoomIndex / Kilims.Length;

        /// <summary>Kilimin aşama sayısı: 4 → 5 (ilerledikçe artar).</summary>
        public static int Stages(int index) => index < 2 ? 3 : Math.Min(5, 4 + index / 6);   // ilk iki kilim kısa (erken tat)

        /// <summary>Aşama maliyeti (Düğün meydanı indirimi öncesi): 5 → 10 ilmek.</summary>
        public static int BaseCost(int index) => index == 0 ? 2 : index == 1 ? 3 : Math.Min(10, 5 + index / 3);   // kilim başına en çok 50 ilmek (~17–20 bölüm); önce 72

        public static int StageCost(PlayerProfile p) => Village.LoomCost(p, BaseCost(p.LoomIndex));

        public static int CompletedCount(PlayerProfile p) => p.LoomIndex;

        public static bool CanWeave(PlayerProfile p) => Unlocked(p) && GatedBy(p) == null && p.Wallet.Ilmek >= StageCost(p);

        /// <summary>Bir aşama dokur. Kilim biterse ödül verir ve sıradaki kilime geçer.</summary>
        public static LoomStep Weave(PlayerProfile p, int completeCoins = 200)
        {
            var r = new LoomStep { Kilim = Current(p) };
            if (!Unlocked(p) || GatedBy(p) != null || !p.Wallet.TrySpendIlmek(StageCost(p))) return r;
            r.Ok = true;
            p.LoomStage++;
            if (p.LoomStage < Stages(p.LoomIndex)) return r;
            // Kilim bitti
            r.Completed = true;
            int idx = p.LoomIndex;
            r.Coins = completeCoins + 25 * Math.Min(idx, 20);
            p.Wallet.AddCoins(r.Coins);
            var all = (Booster[])Enum.GetValues(typeof(Booster));
            r.Boosters = idx % 4 == 3 ? all : new[] { all[idx % all.Length] };   // her 4. kilimde tam set
            foreach (var b in r.Boosters) p.Wallet.AddBooster(b, 1);
            p.LoomIndex++;
            p.LoomStage = 0;
            return r;
        }
    }

    /// <summary>Oyuncunun sıradaki ilmek hedefi (bölüm sonu çubuğu ve ana ekran için).</summary>
    public sealed class SpendGoal
    {
        public string Kind;     // "task" | "loom"
        public string Title;    // görev başlığı ya da "{Motif} kilimi"
        public string Place;    // mekân/alan adı ya da "Kilim Tezgâhı"
        public int Cost;
        public int Have;
        public float Progress => Cost <= 0 ? 1f : Math.Min(1f, (float)Have / Cost);
        public bool Affordable => Have >= Cost;
    }

    public static class Goals
    {
        public static SpendGoal Next(PlayerProfile p)
        {
            var t = Home.NextTask(p);
            if (t != null)
                return new SpendGoal { Kind = "task", Title = t.Title, Place = t.Area, Cost = Home.CostOf(t), Have = p.Wallet.Ilmek };
            if (Loom.Unlocked(p) && Loom.GatedBy(p) == null)
                return new SpendGoal { Kind = "loom", Title = Loom.Current(p).Motif, Place = "Kilim Tezgâhı", Cost = Loom.StageCost(p), Have = p.Wallet.Ilmek };
            return null;
        }
    }
}
