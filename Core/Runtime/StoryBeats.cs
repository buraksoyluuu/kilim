using System;

namespace Kilim.Core
{
    /// <summary>
    /// Her 10 bölümde bir Nine'nin hikâye anı. Yazılı bölüm (yeni makam/bölüm havası) + oyuncunun kendi durumuna bağlanan
    /// kuyruk: sıradaki ev işi, tezgâhtaki kilim, Hatice teyzenin bir sonraki mektubu. Böylece bulmaca, ev, kilim ve mektuplar
    /// tek hikâyede birleşir. Bir kez gösterilir (StorySeen).
    /// </summary>
    public static class StoryBeats
    {
        public const int Every = 10;

        // 10, 20 … 160 (müzik makamı her 10 bölümde değişir: uşşak, hicaz, nihavend, rast, hüseyni, kürdi, saba, …)
        private static readonly string[] Lines =
        {
            "Avlunun tozu kalktı, ocağı yaktık. Şimdi tezgâhta Hicaz çalıyor: uzak yolların, özlemin havası.",
            "Annemden kalan ilk motifi hatırladım: elibelinde. Bereket ve analık demek. Nihavend gibi, hem hüzünlü hem sıcak.",
            "Köyden ses geliyor: ilmeklerin işe yarıyor. Rast başladı, düz ve sağlam bir yol gibi.",
            "Hatice teyzen sık sık yazıyor; senin dokuduklarını ona anlatıyorum. Hüseyni çalarken yayla aklıma geliyor.",
            "Kürdi derin bir havadır; bu bölümlerde desenler biraz daha ince. Acele yok, bir ilmek, bir nefes.",
            "Saba'yı sabah namazında dinlerdim. Şimdi kilimlerin bir duvarı dolduruyor, gurur duyuyorum.",
            "Yeniden Uşşak: başladığımız yere döndük ama sen artık çırak değilsin. Kalfa ellerin var.",
            "Kapadokya yolu kilim gibi kıvrılıyor. Her desen bir adım; teyzen kapıda bekliyor.",
            "Nihavend yine çalıyor. Bir kilimin hikâyesi motiflerinde saklı; sen de kendi hikâyeni dokuyorsun.",
            "Köyün meydanı şenlendi. Komşular kilimlerini görmeye geliyor, ben çay demliyorum.",
            "Bu kez desenler zor ama ellerin hızlı. Ustalık sabırla gelir, sen sabırlısın.",
            "Kürdi'nin derinliği gibi, bu bölümlerde her parça bir sır. Önce büyükleri yerleştir, unutma.",
            "Saba yine çalıyor. Teyzenle aynı göğe bakıyoruz; balonlar kilim gibi uçuyor.",
            "Uşşak'a döndük; bu sefer usta gibi. Hangi motif hangi anlama gelir, artık sen bana anlat.",
            "Az kaldı. Tezgâhın tozu hiç kalkmadı, çünkü sen hiç bırakmadın.",
            "Bütün desenleri dokudun. Bu ev, bu kilimler, bu hikâye artık senin. Sıradaki desen bende, hazır olunca seslen.",
        };

        public static bool Due(PlayerProfile p, int levelWon) =>
            p != null && levelWon > 0 && levelWon % Every == 0 && levelWon > p.StorySeen;

        /// <summary>Kazanılan bölüm 10'un katıysa ve daha önce gösterilmediyse hikâye anı; değilse null.</summary>
        public static (string title, string body)? At(PlayerProfile p, int levelWon)
        {
            if (!Due(p, levelWon)) return null;
            int i = Math.Min(Lines.Length - 1, levelWon / Every - 1);
            string body = Lines[i];
            var tail = Tail(p);
            if (tail.Length > 0) body += "\n\n" + tail;
            return ($"Nine'nin hikâyesi · {levelWon}. bölüm", body);
        }

        public static void MarkSeen(PlayerProfile p, int levelWon) => p.StorySeen = Math.Max(p.StorySeen, levelWon);

        /// <summary>Kuyruğun İngilizcesi (ev/iş adlarının çevirisi eksik olduğundan genel ifade).</summary>
        public static string TailEn(PlayerProfile p)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (Home.NextTask(p) != null) parts.Add("A new job is waiting at home.");
            if (Loom.Unlocked(p) && Loom.Current(p) != null) parts.Add("Your kilim is waiting on the loom.");
            int letter = Journey.NextLetterLevel(p);
            if (letter > 0) parts.Add("Aunt Hatice's next letter arrives at level " + letter + ".");
            else if (Journey.Unread(p) > 0) parts.Add("You have an unread letter.");
            return string.Join(" ", parts);
        }

        /// <summary>Oyuncunun kendi durumuna bağlanan satır(lar): ev işi, tezgâh, mektup.</summary>
        public static string Tail(PlayerProfile p)
        {
            var parts = new System.Collections.Generic.List<string>();
            var task = Home.NextTask(p);
            if (task != null && !string.IsNullOrEmpty(task.Title)) parts.Add("Evde sıradaki iş: " + task.Title + ".");
            if (Loom.Unlocked(p)) { var k = Loom.Current(p); if (k != null) parts.Add("Tezgâhta " + k.Motif + " kilimi seni bekliyor."); }
            int letter = Journey.NextLetterLevel(p);
            if (letter > 0) parts.Add("Hatice teyzenin mektubu " + letter + ". bölümde gelir.");
            else if (Journey.Unread(p) > 0) parts.Add("Okunmamış bir mektubun var.");
            return string.Join(" ", parts);
        }
    }
}
