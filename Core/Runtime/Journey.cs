using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    /// <summary>
    /// Kapadokya (köyden sonraki mekân) yapılarının kalıcı avantajları. Bir alan 4 görevi bitince avantajı açılır;
    /// böylece Kapadokya yalnız süs değil, oyunu da güçlendirir (oraya gitmek için bir sebep daha).
    /// </summary>
    public static class Cappadocia
    {
        public const string HouseId = "kapadokya";
        public const string Peri = "peri", Magara = "magara", Comlek = "comlek", Guvercin = "guvercin", Balon = "balon";

        public static readonly Dictionary<string, string> PerkText = new Dictionary<string, string>
        {
            { Peri, "Peri bacaları: 3 yıldızlı her yeni bölümde +15 coin" },
            { Magara, "Mağara ev: her gün 1 ücretsiz ipucu" },
            { Comlek, "Avanos: biten her kilime +%50 coin" },
            { Guvercin, "Güvercinlik: her 5 yeni bölümde güvercin bir güçlendirici getirir" },
            { Balon, "Balon tepesi: her gün balon turu (100 coin + 1 ilmek)" },
        };

        public const int PeriCoins = 15, BalonCoins = 100;

        public static House House => Home.Houses.FirstOrDefault(h => h.Id == HouseId);

        public static bool Has(PlayerProfile p, string key)
        {
            var h = House;
            int i = h == null ? -1 : Array.IndexOf(h.AreaArt, key);
            return p != null && i >= 0 && Home.DoneInArea(p, h, i) >= 4;
        }

        public static bool Unlocked(PlayerProfile p) => House != null && Home.IsUnlocked(p, House);

        /// <summary>Kapadokya açılana kadar kalan ev görevi sayısı (0 = açık).</summary>
        public static int TasksLeft(PlayerProfile p) =>
            Home.Houses.TakeWhile(h => h.Id != HouseId).Sum(h => h.Tasks.Count(t => !p.HomeTasksDone.Contains(t.Id)));

        /// <summary>Kapadokya'ya giden yolun ilerlemesi (0..1): önceki mekânların görevleri.</summary>
        public static float RoadProgress(PlayerProfile p)
        {
            int total = Home.Houses.TakeWhile(h => h.Id != HouseId).Sum(h => h.Tasks.Count);
            return total == 0 ? 1f : 1f - (float)TasksLeft(p) / total;
        }

        /// <summary>Yeni bölüm kazanılınca: peri bacaları (3 yıldızda coin) ve güvercinlik (her 5 bölümde güçlendirici).</summary>
        public static (int coins, Booster? booster) OnNewLevelWon(PlayerProfile p, int stars)
        {
            int coins = 0;
            Booster? gift = null;
            if (Has(p, Peri) && stars >= 3) { coins = PeriCoins; p.Wallet.AddCoins(coins); }
            if (Has(p, Guvercin))
            {
                p.DoveWins++;
                if (p.DoveWins % 5 == 0)
                {
                    var all = (Booster[])Enum.GetValues(typeof(Booster));
                    var b = all[(p.DoveWins / 5) % all.Length];
                    p.Wallet.AddBooster(b, 1);
                    gift = b;
                }
            }
            return (coins, gift);
        }

        /// <summary>Avanos: kilim bitince ek coin.</summary>
        public static int LoomBonus(PlayerProfile p, int coins) => Has(p, Comlek) ? coins / 2 : 0;

        public static bool MagaraReady(PlayerProfile p, string today) => Has(p, Magara) && p.PerkMagaraDay != today;

        public static bool ClaimMagara(PlayerProfile p, string today)
        {
            if (!MagaraReady(p, today)) return false;
            p.PerkMagaraDay = today;
            p.FreeHints++;
            return true;
        }

        public static bool BalonReady(PlayerProfile p, string today) => Has(p, Balon) && p.PerkBalonDay != today;

        public static bool ClaimBalon(PlayerProfile p, string today)
        {
            if (!BalonReady(p, today)) return false;
            p.PerkBalonDay = today;
            p.Wallet.AddCoins(BalonCoins);
            p.Wallet.AddIlmek(1);
            return true;
        }
    }

    public sealed class Letter
    {
        public int No;
        public string Title, Body, Place;
        public Letter(int no, string place, string title, string body) { No = no; Place = place; Title = title; Body = body; }
    }

    /// <summary>
    /// Kapadokya yolculuğu: Nine'nin kız kardeşi Hatice teyzeden mektuplar. Bölümler ilerledikçe (önce) ve Kapadokya'da
    /// alanlar bittikçe (sonra) gelir; oyuncuya uzun vadeli bir hedef ve bölüm aralarında küçük hikâye mesajları verir.
    /// Okunmamış mektup varsa kazanma ekranında bir tanesi gösterilir (biriken mektuplar tek tek akar).
    /// </summary>
    public static class Journey
    {
        public const int FirstLevel = 25, Every = 15;

        public static readonly Letter[] Road =
        {
            new Letter(1, "balon", "Kapadokya'dan ilk mektup", "Sevgili ablam ve torunum, Kapadokya'dan selamlar! Sabahları vadinin üstünde rengârenk balonlar uçuyor. Evim peri bacalarının arasında ama yıllardır bakan yok... Bir gün gelirsiniz diye kapımı açık bırakıyorum. — Hatice teyzen"),
            new Letter(2, "peri", "Peri bacalarının masalı", "Rüzgâr ve yağmur binlerce yılda yumuşak tüfü oymuş, tepesine de kara bir bazalt şapka koymuş. Benim evim de işte böyle bir bacanın içinde! — Hatice teyzen"),
            new Letter(3, "magara", "Mağara evden selam", "Mağara evler yazın serin, kışın sıcak olur. Tandırın başında oturup senin dokuduğun kilimleri hayal ediyorum. — Hatice teyzen"),
            new Letter(4, "comlek", "Avanos'tan bir testi", "Avanos'a gittim; çömlekçiler Kızılırmak'ın kırmızı kiliyle testi yapıyor. Sana bir testi ayırdım, gelince alırsın. — Hatice teyzen"),
            new Letter(5, "guvercin", "Güvercinler", "Güvercinlikler kayaların içinde; beyaz boyalı delikler güvercinleri çağırır, onlar da bağlarımızı bereketlendirir. — Hatice teyzen"),
            new Letter(6, "peri", "Vadide kandiller", "Göreme'de akşam olunca vadiye kandiller yakılır. Senin köyün de canlanıyormuş, ablam yazdı. Aferin sana! — Hatice teyzen"),
            new Letter(7, "balon", "Bir balon sözü", "Bir gün seninle balona bineceğiz, söz! Yukarıdan bütün vadi koca bir kilim gibi görünüyor. — Hatice teyzen"),
            new Letter(8, "magara", "Kilimsiz seki", "Evimin taş sekileri kilimsiz kaldı... Senin dokuduğun bir kilim oraya çok yakışırdı. — Hatice teyzen"),
            new Letter(9, "comlek", "Avanos ustası", "Avanos'taki çömlek ustası kilimlerini görmek istiyor: 'Böyle eli hünerli torun kimde var?' diyor. — Hatice teyzen"),
            new Letter(10, "guvercin", "Bağ bozumu", "Bağlarda üzümler olgunlaştı: Emir, Narince, Öküzgözü... Pekmezini birlikte kaynatırız. — Hatice teyzen"),
            new Letter(11, "balon", "Yola çık!", "Köy meydanını bitirdiğinde yola çık! Seni Kapadokya'da bekliyorum, kapım hep açık. — Hatice teyzen"),
            new Letter(12, "peri", "Çok az kaldı", "Her gün yolu gözlüyorum. Çok az kaldı, biliyorum! — Hatice teyzen"),
        };

        public static readonly Letter Arrived = new Letter(13, "peri", "Kapadokya yolu açıldı!", "Geldiniz mi? Hoş geldiniz! Peri bacalarına patikayı birlikte açalım, sonra mağara evin tandırını yakarız. — Hatice teyzen");

        public static readonly Dictionary<string, Letter> AreaDone = new Dictionary<string, Letter>
        {
            { Cappadocia.Peri, new Letter(14, "peri", "Komşular duydu", "Patika açıldı, kandiller yandı. Komşular 'Hatice'nin torunu geldi' diye konuşuyor! — Hatice teyzen") },
            { Cappadocia.Magara, new Letter(15, "magara", "Ev ev oldu", "Tandırın ateşi yine yanıyor. Ev ev oldu, evladım. — Hatice teyzen") },
            { Cappadocia.Comlek, new Letter(16, "comlek", "Raf dolusu testi", "Avanos ustası raf dolusu testi gönderdi. Senin kilimlerine bir de testi ekledik! — Hatice teyzen") },
            { Cappadocia.Guvercin, new Letter(17, "guvercin", "Güvercinler döndü", "Güvercinler geri döndü, bağlarımız şenlendi. — Hatice teyzen") },
            { Cappadocia.Balon, new Letter(18, "balon", "Yarın uçuyoruz!", "Yarın sabah balonla uçuyoruz! Bütün Kapadokya senin emeğinle güzelleşti. — Hatice teyzen") },
        };

        /// <summary>Kazanılmış mektuplar (sıralı). Kapadokya açıksa yol mektuplarının hepsi kazanılmış sayılır.</summary>
        public static List<Letter> Earned(PlayerProfile p)
        {
            var list = new List<Letter>();
            if (Cappadocia.House == null) return list;
            bool open = Cappadocia.Unlocked(p);
            int lvl = Math.Max(p.CurrentLevel, p.MaxLevelReached);
            foreach (var l in Road)
                if (open || lvl >= FirstLevel + (l.No - 1) * Every) list.Add(l);
            if (open)
            {
                list.Add(Arrived);
                foreach (var key in Cappadocia.House.AreaArt)
                    if (Cappadocia.Has(p, key) && AreaDone.TryGetValue(key, out var l)) list.Add(l);
            }
            return list;
        }

        public static int Unread(PlayerProfile p) => Math.Max(0, Earned(p).Count - p.LettersRead);

        /// <summary>Sıradaki okunmamış mektup (yoksa null).</summary>
        public static Letter NextUnread(PlayerProfile p)
        {
            var e = Earned(p);
            return p.LettersRead < e.Count ? e[p.LettersRead] : null;
        }

        public static void MarkRead(PlayerProfile p) => p.LettersRead = Math.Min(Earned(p).Count, p.LettersRead + 1);

        /// <summary>Bir sonraki yol mektubunun geleceği bölüm (yoksa 0).</summary>
        public static int NextLetterLevel(PlayerProfile p)
        {
            if (Cappadocia.Unlocked(p)) return 0;
            int lvl = Math.Max(p.CurrentLevel, p.MaxLevelReached);
            foreach (var l in Road)
            {
                int at = FirstLevel + (l.No - 1) * Every;
                if (at > lvl) return at;
            }
            return 0;
        }
    }
}
