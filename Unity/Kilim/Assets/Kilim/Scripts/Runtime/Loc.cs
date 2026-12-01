using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Yerelleştirme. Kaynak dil Türkçe; anahtar = Türkçe metnin kendisi. Değişken içeren metinler {0},{1}… kalıbıyla
    /// eşleşir ve yakalanan parçalar da (ör. "Değiştir") ayrıca çevrilir. Eksik çeviri editörde bir kez uyarı verir.
    /// Yeni dil: <see cref="Tables"/>'a sözlük ekle, Ayarlar'daki dil listesine kodu ekle.
    /// </summary>
    public static class Loc
    {
        public static string Lang { get; private set; } = "tr";
        public static CultureInfo Culture { get; private set; } = new CultureInfo("tr-TR");
        public static readonly string[] Supported = { "tr", "en" };

        private static readonly Dictionary<string, Dictionary<string, string>> Tables = new Dictionary<string, Dictionary<string, string>>
        {
            { "en", En.Table },
        };

        private static readonly Dictionary<string, List<(Regex rx, string target)>> Templates = new Dictionary<string, List<(Regex, string)>>();
        private static readonly HashSet<string> Missing = new HashSet<string>();
        private static readonly Regex Placeholder = new Regex(@"\{\d+\}");
        private static readonly Regex Numberish = new Regex(@"^[\d\s.,:%+=\-−×/★✦●⚑…()]*$");

        public static string SystemDefault() => Application.systemLanguage == SystemLanguage.Turkish ? "tr" : "en";

        public static void Set(string lang)
        {
            Lang = System.Array.IndexOf(Supported, lang) >= 0 ? lang : "en";
            Culture = new CultureInfo(Lang == "tr" ? "tr-TR" : "en-US");
            if (Lang != "tr" && !Templates.ContainsKey(Lang)) BuildTemplates(Lang);
        }

        private static void BuildTemplates(string lang)
        {
            var list = new List<(Regex, string)>();
            var keys = new List<string>();
            foreach (var k in Tables[lang].Keys) if (Placeholder.IsMatch(k)) keys.Add(k);
            keys.Sort((a, b) => Placeholder.Replace(b, "").Length.CompareTo(Placeholder.Replace(a, "").Length)); // en özgül önce
            foreach (var k in keys)
            {
                var pattern = "^" + Placeholder.Replace(Regex.Escape(k).Replace(@"\{", "{"), "(.+?)") + "$";
                pattern = pattern.Replace(@"\n", "\n");
                list.Add((new Regex(pattern, RegexOptions.Singleline), Tables[lang][k]));
            }
            Templates[lang] = list;
        }

        public static string T(string s)
        {
            if (Lang == "tr" || string.IsNullOrEmpty(s) || Numberish.IsMatch(s)) return s;
            var table = Tables[Lang];
            if (table.TryGetValue(s, out var exact)) return exact;
            foreach (var (rx, target) in Templates[Lang])
            {
                var m = rx.Match(s);
                if (!m.Success) continue;
                var args = new object[m.Groups.Count - 1];
                for (int i = 1; i < m.Groups.Count; i++) args[i - 1] = T(m.Groups[i].Value);
                return string.Format(target, args);
            }
            if (Application.isEditor && Missing.Add(s)) Debug.LogWarning($"[Kilim][Loc] Çeviri yok ({Lang}): {s}");
            return s;
        }

        public static string F(string template, params object[] args) => T(string.Format(template, args));
    }

    /// <summary>İngilizce tablo. Anahtarlar koddaki Türkçe metinlerle birebir aynı olmalı.</summary>
    public static class En
    {
        public static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            // Genel
            // v0.5: his, harita, ev, tanıtım
            { "Kilim tamamlandı!", "Kilim complete!" }, { "Tekrar dene", "Try again" },
            { "Canların bitti", "Out of lives" }, { "{0} canın var", "You have {0} lives" }, { "Canlar doldu!", "Lives refilled!" },
            { "Canların dolu. Kazandığın bölümde can harcanmaz.", "Lives are full. Winning a level doesn't cost a life." },
            { "Sıradaki can {0} sonra · hepsi {1}", "Next life in {0} · all in {1}" },
            { "Hediye: canların doldu!", "Gift: lives refilled!" },
            { "İlk seferine özel Nine'den. Canlar ayrıca her 30 dakikada bir kendiliğinden dolar.", "A first-time gift from Grandma. Lives also refill one every 30 minutes." },
            { "7 gün sınırsız can · {0}", "7 days unlimited lives · {0}" },
            { "7 gün sınırsız can!", "7 days of unlimited lives!" },
            { "Bir hafta boyunca can harcanmaz.", "No lives are spent for a whole week." },
            { "Reklam hazırlanıyor…", "Preparing ad…" },
            { "Reklam hazırlanıyor, birkaç saniye sonra tekrar dene.", "Ad is loading, try again in a few seconds." },
            { "Bugünkü reklam hakların doldu.", "You've used today's ad rewards." },
            { "Süreli bölümler başladı", "Timed levels unlocked" },
            { "Artık her bölümün bir süresi var. Süre ilk dokunuşunda başlar; süre biterse ek süre alabilirsin.", "Every level now has a timer. It starts on your first touch; you can get extra time if it runs out." },
            { "YENİ RÜTBE", "NEW RANK" },
            { "Dokumaya devam", "Keep weaving" },
            { "Desenler büyüyor; daha az ipucuyla doku.", "Patterns grow; weave with fewer hints." },
            { "Desen %{0} tamam. Ek süre al ya da yeniden dene (bu bölümde can gitmez).", "Pattern {0}% done. Get extra time or retry (no life lost on this level)." },
            { "Tekrar dene · can gitmez", "Retry · no life lost" },
            { "Düğümlü karoların komşusundan başla; düğüm çözülünce yer açılır.", "Start next to knotted tiles; untying them frees space." },
            { "Az kaldı! Büyük parçaları önce köşelere yerleştir, küçükleri sona sakla.", "So close! Put big pieces in corners first, save small ones for last." },
            { "Parçayı koymadan önce dokunup döndür; desendeki rengi karonun rengiyle eşle.", "Tap to rotate before placing; match the pattern colour to the tile." },
            { "Önce kenar ve köşeleri doldur; ortası küçük parçalarla kolayca kapanır.", "Fill edges and corners first; the middle closes easily with small pieces." },
            { "Önce", "Before" },
            { "Sonra", "After" },
            { "Odanın dönüşümü", "Room makeover" },
            { "Bu parça {0}. Onu {1} izlerin üstüne koy; parlayan yeri dene.", "This piece is {0}. Put it on the {1} marks; try the glowing spot." },
            { "İpucu: parçaya dokunup döndür, sonra parlayan yere sürükle.", "Tip: tap the piece to rotate, then drag it to the glowing spot." },
            { "Nine: \"Her parçayı kendi renginin izine koy. Takılırsan doğru yer parlar.\"", "Grandma: \"Put each piece on its own colour. If you get stuck, the right spot glows.\"" },
            { "Nine: \"Büyük parçaları önce yerleştir, küçükleri sona sakla.\"", "Grandma: \"Place big pieces first, save small ones for last.\"" },
            { "kırmızı", "red" },
            { "lacivert", "navy" },
            { "safran sarısı", "saffron" },
            { "zeytin yeşili", "olive" },
            { "mürdüm", "plum" },
            { "aynı renkli", "matching" },
            { "Bu yerleşim kalan parçaların yolunu kapattı, geri aldık. Parlayan yere koy.", "That placement blocked the remaining pieces, so we undid it. Use the glowing spot." },
            { "Parçalar kalan izlere tam oturmuyor. Geri Al ile son hamleyi geri alıp başka yere dene.", "The pieces don't fit the remaining marks. Undo your last move and try elsewhere." },
            { "Hedef desen", "Target pattern" },
            { "Dokumak istediğin desen burada. Dokununca büyür.", "The pattern you're weaving. Tap to enlarge." },
            { "İlerleme ve yıldızlar", "Progress & stars" },
            { "Desene uyan her kare çubuğu doldurur. İşaretlere ulaşınca 2★ ve 3★ kazanırsın.", "Each matching tile fills the bar. Reach the marks for 2★ and 3★." },
            { "Parçaların", "Your pieces" },
            { "Parçayı tahtaya sürükle. Dokunursan döner. Aynı renkli izin üstüne koy.", "Drag a piece onto the board. Tap to rotate. Match the colour marks." },
            { "Yardımcılar", "Helpers" },
            { "İpucu doğru parçayı ve yerini gösterir. Geri Al, Değiştir ve Yama ilerleyen bölümlerde açılır.", "Hint shows the right piece and spot. Undo, Swap and Patch unlock later." },
            { "Durdur", "Pause" },
            { "Oyunu durdurur; ayarlar ve ana menü buradan.", "Pauses the game; settings and main menu are here." },
            { "Süre", "Timer" },
            { "İlk dokunuşunda başlar. Süre biterse ek süre alabilir ya da yeniden deneyebilirsin.", "Starts on your first touch. If it runs out, get extra time or retry." },
            { "Güçlendiriciler", "Boosters" },
            { "Güçlendirici", "Booster" },
            { "Geri Al son hamleyi geri alır. Yeşil rozet kalan hakkın; hak bitince fiyatı görünür, sorulmadan coin harcanmaz.", "Undo reverts your last move. The green badge is how many you have; when out, the price shows and coins are never spent without asking." },
            { "Değiştir parçayı sıranın sonuna yollar; Yama tek boş kareyi kapatır.", "Swap sends a piece to the back of the queue; Patch fills one empty tile." },
            { "Canların", "Your lives" },
            { "Her bölüm 1 can. Kazanınca can geri gelir; her can 30 dakikada dolar.", "Each level costs 1 life, returned when you win; one life refills every 30 minutes." },
            { "Coin", "Coins" },
            { "İpucu ve güçlendirici için. Bölüm kazanarak toplarsın.", "For hints and boosters. Earn them by winning levels." },
            { "İlmek", "Stitches" },
            { "Evi onarmak için harcanır. Her kazandığın bölüm ilmek verir.", "Spent to restore the house. Every level you win gives stitches." },
            { "Etkinlikler", "Events" },
            { "Günlük desen, haftalık yarış, sezon ödülleri ve kumbara.", "Daily pattern, weekly race, season rewards and piggy bank." },
            { "Nine'nin evi", "Grandma's house" },
            { "İlmeklerle odaları onar. Dokununca ev ekranı açılır.", "Restore rooms with stitches. Tap to open the house." },
            { "Harita · Ev · Mağaza", "Map · House · Shop" },
            { "Harita: tüm bölümler ve rütben. Ev: onarım. Mağaza: coin ve paketler.", "Map: all levels and your rank. House: restoration. Shop: coins and packs." },
            { "Tamam, anladım", "OK, got it" },
            { "Zorlu", "Hard" },
            { "{0} hakkın bitti. Coin al, hemen kullan.", "Out of {0}. Get coins to use it now." },
            { "{0} hakkın bitti", "Out of {0}" },
            { "● {0} coin ile kullanılsın mı? (Coinin: {1})", "Use it for ● {0} coins? (You have {1})" },
            { "Kullan · ● {0}", "Use · ● {0}" },
            { "Çırak", "Apprentice" },
            { "Baş Usta", "Head Master" },
            { "Efsane", "Legend" },
            { "Süreli bölümler başlıyor. Süre ilk dokunuşta başlar.", "Timed levels begin. The timer starts on your first touch." },
            { "Desenler büyüyor; tahtada daha az ipucu var.", "Patterns grow; fewer hints on the board." },
            { "Düğümler sıklaşıyor; zinciri korumaya çalış.", "Knots get denser; keep your chain going." },
            { "Köyün efsane dokumacısısın. Son desenler en zorları.", "You're the village's legendary weaver. The final patterns are the hardest." },
            { "{0}/4 tamamlandı", "{0}/4 done" },
            { "Tahta tıkandı; {0} hamleyi geri aldık. Parlayan hamleyi yap.", "Board blocked; we undid {0} moves. Make the glowing move." },
            { "Tezgâh tıkandı, son parçayı geri aldık. Parlayan hamleyi yap.", "Board blocked, we undid the last piece. Make the glowing move." },
            { "Yanlış giden {0} hamle geri alındı.", "Undid {0} wrong moves." },
            { "Şu an ipucu verilemiyor.", "No hint available right now." },
            { "Yol göster · ● {0}", "Show the way · ● {0}" },
            { "Hatalı hamleler geri alınır, doğru hamle parlar.", "Wrong moves are undone and the right move glows." },
            { "Hadi kuzum, Bölüm {0} seni bekliyor!", "Come on dear, Level {0} is waiting!" },
            { "Bir desen daha dokuyalım mı?", "Shall we weave one more pattern?" },
            { "Ellerine sağlık, çok güzel gidiyorsun!", "Well done, you're doing great!" },
            { "Bu desende 3 yıldız senin elinde!", "3 stars are yours on this one!" },
            { "Evin onarımı ilmeklerine bakıyor, hadi!", "The house needs your stitches, let's go!" },
            { "Tezgâh hazır, ipler hazır. Başlayalım!", "Loom and yarn are ready. Let's begin!" },
            { "Kusursuz! İstersen yeniden oyna.", "Perfect! Play again if you like." },
            { "En iyi: {0} yıldız. 3★ için yeniden dene!", "Best: {0} stars. Try again for 3★!" },
            { "Yeniden oyna", "Play again" },
            { "Günlük hediye: ● {0}", "Daily gift: ● {0}" },
            { "Reklam izle · ● {0}", "Watch ad · ● {0}" },
            { "Haftalık sandık hazır!", "Weekly chest is ready!" },
            { "Aç: ● {0}", "Open: ● {0}" },
            { "Doğru parçayı ve yerini gösterir.", "Shows the right piece and its spot." },
            { "Reklam izle · ücretsiz", "Watch ad · free" },
            { "● {0} ile al", "Buy for ● {0}" },
            { "Coin al · ● {0}", "Get coins · ● {0}" },
            { "Bölüm {0} zorladı mı?", "Is Level {0} tough?" },
            { "Sana yardım edelim: bir ücretsiz ipucu ya da kolay mod (daha uzun süre, daha az düğüm).", "Let us help: a free hint or easy mode (more time, fewer knots)." },
            { "Ücretsiz ipucu al", "Take a free hint" },
            { "Kolay modu aç", "Turn on easy mode" },
            { "Böyle devam", "Keep going" },
            { "ZORLU BÖLÜM", "BOSS LEVEL" },
            { "ZOR BÖLÜM", "HARD LEVEL" },
            { "Bölüm {0} · kazanırsan +%{1} coin", "Level {0} · win for +{1}% coins" },
            { "Güçlendiricini hazırla:", "Get your boosters ready:" },
            { "{0} +1 · ● {1}", "{0} +1 · ● {1}" },
            { "Zor", "Hard" },
            { "Bölüm {0} · Zorlu", "Level {0} · Boss" },
            { "Bölüm {0} · Zor", "Level {0} · Hard" },
            { "Yeni bölümler!", "New levels!" },
            { "Bu varyant şu an satışta değil.", "This variant isn't for sale right now." },
            { "{0} · {1}", "{0} · {1}" },
            { "Bu varyantı ● {0} coinle al? Sonra istediğin zaman ücretsiz değiştirirsin.", "Buy this variant for ● {0} coins? You can switch for free anytime after." },
            { "Al · ● {0}", "Buy · ● {0}" },
            { "Albüm {0}/{1}", "Album {0}/{1}" },
            { "Ödül: ● {0} coin", "Reward: ● {0} coins" },
            { "{0} albümü tamam!", "{0} album complete!" },
            { "Nine'nin Albümü rozeti ve ● {0} coin senin.", "Grandma's Album badge and ● {0} coins are yours." },
            { "Nine'nin Albümü", "Grandma's Album" },
            { "Klasik", "Classic" },
            { "Renkli", "Colourful" },
            { "Oda görselleri hazırlanıyor…", "Preparing room art…" },
            { "Yeniden başlat · 1 can", "Restart · 1 life" },
            { "Tekrar dene · 1 can", "Retry · 1 life" },
            { "1 can harcanır.", "Costs 1 life." },
            { "Kilitli", "Locked" },
            { "{0} bitince açılır.", "Unlocks after {0}." },
            { "Nine", "Grandma" },
            { "+1 · {0}/4", "+1 · {0}/4" },
            { "Başlangıç paketi", "Starter pack" },
            { "2.000 coin + 3'er güçlendirici", "2,000 coins + 3 of each booster" },
            { "Burada kal, süslemeye devam", "Stay and keep decorating" },
            { "Burada kal, süsle", "Stay and decorate" },
            { "{0}'ne geç", "Go to {0}" },
            { "{0} →", "{0} →" },
            { "Sırada: {0}. İstersen önce odaları dilediğin gibi süsle.", "Next: {0}. Decorate the rooms first if you like." },
            { "Tezgâh tıkandı", "Board blocked" },
            { "Devam et", "Continue" },
            { "Yeniden başla · ❤ 1 can", "Restart · ❤ 1 life" },
            { "Son hamleyi geri aldık. İlerlemen: %{0}. Yeniden başlarsan 1 can gider (şu an {1}).", "We undid your last move. Progress: {0}%. Restarting costs 1 life (you have {1})." },
            { "Son hamleyi geri aldık. İlerlemen: %{0}.", "We undid your last move. Progress: {0}%." },
            { "Takılırsan doğru parçayı ve yerini gösterir.", "If you're stuck, it shows the right piece and spot." },
            { "{0} · ● {1}", "{0} · ● {1}" },
            { "Kabul et ve devam et", "Accept and continue" },
            { "Yalnızca gerekli olanlar", "Only essential" },
            { "Ultra Zor", "Ultra Hard" },
            { "Ekstra Zor", "Extra Hard" },
            { "ULTRA ZOR BÖLÜM", "ULTRA HARD LEVEL" },
            { "EKSTRA ZOR BÖLÜM", "EXTRA HARD LEVEL" },
            { "Büyük tahta, 5 renk, çok düğüm, kısa süre. Gerçek ustalar için.", "Big board, 5 colours, many knots, short timer. For true masters." },
            { "Daha büyük tahta, daha çok renk ve düğüm, daha kısa süre.", "Bigger board, more colours and knots, less time." },
            { "Bölüm {0} · Ultra Zor", "Level {0} · Ultra Hard" },
            { "Bölüm {0} · Ekstra Zor", "Level {0} · Extra Hard" },
            { "Can gitmedi", "No life lost" },
            { "Bu bölümde can gitmedi", "No life lost on this level" },
            { "−1 ❤ · Kalan can: {0}", "−1 ❤ · Lives left: {0}" },
            { "Tekrar dene · ❤ 1 can", "Try again · ❤ 1 life" },
            { "Yeniden başlat · ❤ 1 can", "Restart · ❤ 1 life" },
            { "Bölüm haritası · ❤ 1 can", "Level map · ❤ 1 life" },
            { "Son hamleyi geri aldık. İlerlemen: %{0}. Yeniden başlarsan 1 can gider (kalan {1} olur).", "We undid your last move. Progress: {0}%. Restarting costs 1 life ({1} left)." },
            { "Canlar {0} sonra dolar", "Lives refill in {0}" }, { "Hepsini doldur · ● {0}", "Refill all · ● {0}" },
            { "Hepsini doldur · {0}", "Refill all · {0}" }, { "Reklam izle · +1 can", "Watch ad · +1 life" },
            { "Kalan {0} parça", "{0} pieces left" }, { "Parça kalmadı", "No pieces left" }, { "Desen kartı", "Pattern card" },
            { "Güzel!", "Nice!" }, { "Harika!", "Great!" }, { "Usta işi!", "Masterful!" }, { "Yeni rekor!", "New record!" },
            { "Tahtada artık ipucu yok. Parçaları bu desene göre yerleştir; eşleşen her hücre yıldıza yaklaştırır.", "No more hints on the board. Place pieces following this pattern; every matching cell gets you closer to a star." },
            { "Tahtada yalnızca şekiller var. Renkleri bu karttan oku.", "Only shapes on the board now. Read the colours from this card." },
            { "Desen kartına dokun: hedef deseni gör.", "Tap the pattern card to see the target." },
            { "Değiştirmek istediğin parçaya dokun.", "Tap the piece you want to swap." }, { "Yama değiştirilemez.", "A patch can't be swapped." },
            { "{0} {1}. bölümde açılır.", "{0} unlocks at level {1}." }, { "Bölüm {0}'da", "At level {0}" }, { "Bölüm {0}'de", "At level {0}" },
            { "Bölüm haritası", "Level map" }, { "Ana menü", "Main menu" }, { "Yeniden başla", "Restart" }, { "Bölümler", "Levels" },
            { "Bölge {0}", "Region {0}" }, { "Önce Bölüm {0}'i bitir.", "Finish level {0} first." }, { "Usta", "Master" },
            { "Usta dokumacı", "Master weaver" }, { "Ezbere dokuma", "Weaving by heart" },
            { "Tahtada renkler soldu, motifler duruyor. Renkleri sağ üstteki desen kartından oku. Bu bölümde can harcanmaz!", "No colours on the board now, only shapes. Read the colours from the pattern card at the top right." },
            { "Bundan sonra tahta boş. Desen kartına bak, deseni aklında tut ve doku!\n(Ayarlar › Kolay mod ipuçlarını geri getirir.)", "From now on the board is empty. Look at the pattern card, remember it and weave!\n(Settings › Easy mode brings hints back.)" },
            { "Yeni: {0}", "New: {0}" }, { "Son yerleşimi geri alır. Tezgâh dolduğunda da kurtarır.", "Undoes your last placement. Also rescues you when the loom is full." },
            { "Seçtiğin parçayı kuyruğun sonuna gönderir, yerine sıradaki gelir.", "Sends the chosen piece to the end of the queue and brings the next one." },
            { "Yama: tek bir boş kareyi kapatır. Hiçbir parça sığmadığında kalan deliği yamala.", "Adds a 1-cell piece to the tray to fill leftover holes (lowers the pattern percentage)." },
            { "Parçalar bitti ama {0} boş hücre kaldı.", "Out of pieces but {0} empty cells are left." },
            { "Kalan {0} parçanın hiçbiri boş yerlere sığmıyor.", "None of the {0} remaining pieces fit." },
            { "Güçlendiriciyle kurtar, kaldığın yerden devam et.", "Rescue with a booster and carry on." },
            { "Devam paketi: +2 Tek İlmek ve +1 Değiştir", "Continue pack: +2 Single Stitch and +1 Swap" },
            { "İnternet yok: reklamla devam şu an kullanılamıyor.", "No internet: continuing with an ad isn't available right now." },
            { "Bölümü yeniden başlat?", "Restart the level?" }, { "Ana menüye dön?", "Back to the main menu?" },
            { "Bu denemedeki ilerleme kaybolur.", "Progress in this attempt will be lost." }, { "Yeniden başlat", "Restart" },
            { "Desen %{0}", "Pattern {0}%" }, { "Bölüm {0} ▶", "Level {0} ▶" }, { "Bölüm {0}'e dön", "Back to level {0}" },
            { "Tekrar oyna", "Play again" }, { "Yeni desenler yakında!", "New patterns coming soon!" },
            { "Tekrar oynamada coin yarı, ilmek yalnızca yeni yıldız için.", "Replays pay half coins; knots only for new stars." },
            { "Yeni güçlendirici: {0}", "New booster: {0}" }, { "Sıradaki bölümde 3 tane hediye!", "3 free in the next level!" },
            { "Evde yeni görev yapılabilir!", "A new house task is ready!" },
            { "Günlük", "Daily" }, { "Yarış", "Race" }, { "Sezon", "Season" }, { "Kumbara", "Piggy bank" }, { "Dolu!", "Full!" },
            { "Yeni desen!", "New pattern!" }, { "Seri {0} ✓", "Streak {0} ✓" }, { "Seviye {0}", "Tier {0}" }, { "Cuma", "Friday" },
            { "Harita", "Map" }, { "Ev", "Home" }, { "Mağaza", "Shop" }, { "Yap", "Do it" }, { "Oyna ▶", "Play ▶" },
            { "Başlangıç paketi · 2.000 coin + 3'er güçlendirici", "Starter pack · 2,000 coins + 3 of each booster" },
            { "Bütün evler pırıl pırıl oldu, ellerine sağlık.", "Every house is spotless — well done, dear." },
            { "{0} ilmek daha", "{0} more knots" }, { "Sırada bekliyor", "Waiting its turn" }, { "Başlayalım", "Let's begin" },
            { "{0} tamamlandı!", "{0} complete!" }, { "Sırada: {0}", "Next: {0}" }, { "Hadi gidelim", "Let's go" }, { "Sıradaki alan", "Next area" },
            { "Bütün evleri onardın. Nine seninle gurur duyuyor!", "You've restored every house. Grandma is so proud of you!" },
            { "Nine seni çağırıyor", "Grandma is calling" }, { "İlmek ilmek dokuyacaksın", "Weave knot by knot" },
            { "Desen yıldız getirir", "Patterns earn stars" }, { "Evi birlikte onaralım", "Let's restore the house together" },
            { "Köydeki eski ev yıllardır bekliyor. Nine'nin dokuma tezgâhı tozlanmış, avlunun çeşmesi kurumuş.", "The old village house has waited for years. Grandma's loom is dusty and the courtyard fountain has run dry." },
            { "Renkli parçaları tezgâha yerleştir. Tezgâhı tamamen doldurunca kilim biter.", "Place the coloured pieces on the loom. Fill it completely to finish the kilim." },
            { "Parçanın rengi desendeki izle eşleşirse altın çerçeve parlar. Tam desen = 3 yıldız.", "When a piece matches the pattern a gold frame shines. Full pattern = 3 stars." },
            { "Her yıldız bir ilmek kazandırır. İlmeklerle evi, bağ evini, yaylayı… yeniden canlandır.", "Every star earns a knot. Use knots to bring the house, the vineyard, the highlands… back to life." },
            { "Geç", "Skip" }, { "İleri", "Next" }, { "Başla", "Start" }, { "On yıl", "Decade" }, { "Yıl", "Year" }, { "{0}'ler", "{0}s" },
            { "Deneyimini yaşına göre ayarlamak için doğum yılını seç. Bu bilgi yalnızca cihazında saklanır.", "Select your birth year so we can tailor the experience. It's stored only on your device." },
            { "Kolay mod (ipucu hep tahtada, tıkanınca son hamle geri alınır)", "Easy mode (hints always on the board, last move undone when stuck)" }, { "Hikâyeyi yeniden izle", "Watch the story again" },
            { "Nine'nin Evi", "Grandma's House" }, { "Bağ Evi", "Vineyard House" }, { "Yayla Evi", "Highland House" }, { "Kasaba Konağı", "Town Mansion" },
            { "Devam", "Continue" }, { "Tamam", "OK" }, { "Kapat", "Close" }, { "Vazgeç", "Cancel" }, { "Sil", "Delete" },
            { "Harika", "Great" }, { "Anladım", "Got it" }, { "Oyna", "Play" }, { "İptal", "Cancel" }, { "Geri dön", "Go back" },
            { "Şimdi değil", "Not now" }, { "AÇIK", "ON" }, { "KAPALI", "OFF" }, { "{0}:  {1}", "{0}:  {1}" },
            { "Kilim", "Kilim" }, { "desen desen, ilmek ilmek", "pattern by pattern, knot by knot" },
            { "Kalan {0}", "{0} left" }, { "{0} coin", "{0} coins" }, { "+{0} coin", "+{0} coins" }, { "● {0}", "● {0}" },
            { "{0} coin daha", "{0} more coins" }, { "{0} coin daha gerekli.", "You need {0} more coins." },
            { "{0} coin · {1}", "{0} coins · {1}" }, { "Coin yetmiyor", "Not enough coins" },
            { "Bölüm {0}", "Level {0}" }, { "Bölüm {0} · Usta", "Level {0} · Master" }, { "Günün Deseni", "Pattern of the Day" },

            // Açılış, yaş, rıza
            { "Hoş geldin!", "Welcome!" },
            { "Deneyimini yaşına göre ayarlamak için doğum yılını seç.\nBu bilgi yalnızca cihazında saklanır.", "Select your birth year so we can tailor the experience to your age.\nThis stays on your device." },
            { "Bu oyun 13 yaş ve üzeri içindir", "This game is for ages 13 and up" },
            { "Çocuklar için hazırladığımız Minik Yollar, Pofuduk ve Minik Kasaba oyunlarına göz atabilirsin.", "Check out our games for kids: Minik Yollar, Pofuduk and Minik Kasaba." },
            { "Minik oyunlarımız", "Our kids' games" }, { "Yanlış seçim yaptıysan: Destek", "Picked the wrong year? Contact Support" },
            { "Gizlilik ve rıza", "Privacy & consent" }, { "Zorunlu", "Required" }, { "İsteğe bağlı", "Optional" },
            { "Oyun ilerlemen ve satın alımların cihazında ve bulut kaydında saklanır.", "Your progress and purchases are stored on your device and in cloud save." },
            { "Oyunu geliştirmek için anonim kullanım verisi (analitik).", "Anonymous usage data to improve the game (analytics)." },
            { "Analitiğe izin ver", "Allow analytics" }, { "KVKK aydınlatma metnini oku", "Read the privacy notice" },
            { "Hiçbir seçim oyunu kısıtlamaz.", "None of these choices limit the game." }, { "Aydınlatma metni", "Privacy notice" },
            { "Veri sorumlusu: [Şirket]. İşlenen veriler: oyun ilerlemesi, satın alma kayıtları, (rıza verirsen) anonim kullanım verisi. Amaç: oyunu sunmak ve geliştirmek. Haklarını Ayarlar › Verilerimi sil ve destek e-postası üzerinden kullanabilirsin.",
              "Data controller: [Company]. Data processed: game progress, purchase records and (with your consent) anonymous usage data. Purpose: to provide and improve the game. Exercise your rights via Settings › Delete my data or the support email." },
            { "Reklam deneyimin", "Your ad experience" },
            { "Sana daha alakalı reklamlar gösterebilmemiz için bir sonraki adımda izin istenecek. Reddetmek hiçbir özelliği kapatmaz.", "Next, you'll be asked for permission so we can show you more relevant ads. Declining doesn't turn off any feature." },
            { "Reklam tercihleri (UMP test)", "Ad preferences (UMP test)" }, { "Kişiselleştirilmiş reklamlara izin?", "Allow personalised ads?" },
            { "İzin ver", "Allow" }, { "Reddet", "Decline" },

            // Oyun
            { "Tezgâh doldu", "No room on the loom" }, { "Tezgâh doldu, son parça geri alındı.", "No room left, so your last piece was undone." },
            { "2★", "2★" }, { "3★", "3★" }, { "Önce gösterilen hamleyi yap.", "Make the highlighted move first." },
            { "Geri Al", "Undo" }, { "Değiştir", "Swap" }, { "Yama", "Patch" },
            { "{0}\nBölüm {1}", "{0}\nLevel {1}" }, { "{0}\n● {1}", "{0}\n● {1}" }, { "{0}\n×{1}", "{0}\n×{1}" },
            { "Değiştirilecek parçaya dokun.", "Tap the piece to swap." }, { "Geri alınacak yerleşim yok.", "Nothing to undo." },
            { "Şu an kullanılamaz.", "Can't use this right now." }, { "Duraklatıldı", "Paused" },
            { "Günün deseni kaydedilmez, istediğin zaman yeniden başlayabilirsin.", "Today's pattern isn't saved mid-way; restart any time." },
                        { "Nine: \"Lacivert parçayı aynı renkli izin üstüne koy.\"", "Granny: \"Place the navy piece on the matching outline.\"" },
            { "Nine: \"Bu parçayı aynı renkli izin üstüne koy.\"", "Granny: \"Place this piece on the matching outline.\"" },
            { "Rengi motifle eşleşen parça desen yıldızı kazandırır.", "Pieces matching the motif colour earn pattern stars." },
            { "Parçaya dokun: saat yönünde döner.", "Tap a piece to rotate it clockwise." }, { "Süre yok, kaybetmek yok.", "No timer, no losing." },
            { "{0}\n3 tane hediye!", "{0}\n3 free to start!" },
            { "Son yerleşimi geri alır.", "Undoes your last placement." }, { "Seçtiğin parçayı kuyruğun sonuna gönderir.", "Sends the chosen piece to the back of the queue." },
            { "Tezgâha 1 hücrelik ek parça koyar (desen yüzdesini düşürür).", "Adds a 1-cell piece to the loom (lowers your pattern score)." },

            // Sonuç
            { "Muhteşem!", "Magnificent!" }, { "Çok güzel!", "Lovely!" }, { "Tamamlandı!", "Complete!" },             { "Günün deseni: +{0} coin ve damga", "Pattern of the Day: +{0} coins and a stamp" },
            { "Bugünün damgası zaten alındı.", "You've already earned today's stamp." },
            { "100 coin ve damga için 3★ gerekli.", "Get 3★ for 100 coins and a stamp." },
            { "+{0} ilmek", "+{0} knots" }, { "Kumbaraya +{0}", "Piggy bank +{0}" }, { "Tezgâh Yarışı: +1 bayrak", "Loom Race: +1 flag" },
            { "Sezon kartı seviye {0}!", "Season pass level {0}!" }, { "YENİ ÖDÜL · Sezon kartı seviye {0} ›", "NEW REWARD · Season pass level {0} ›" }, { "Reklam izle · coin ×2", "Watch ad · 2× coins" },
            { "Son şans", "Last chance" },
            { "Kalan {0} parçanın hiçbiri boş yerlere sığmıyor. Devam etmek ister misin?", "None of the {0} remaining pieces fit. Want to continue?" },
            { "+2 Tek İlmek ve +1 Değiştir eklenir, tahta olduğu gibi kalır.", "You'll get +2 Single Knots and +1 Swap; the board stays as it is." },
            { "Devam · ● {0}", "Continue · ● {0}" }, { "Devam · {0}", "Continue · {0}" },
            { "Coin {0} / {1} · {2} coin paketi alınır, {3} harcanır", "Coins {0} / {1} · buys the {2}-coin pack and spends {3}" },
            { "Reklam izle · ücretsiz devam", "Watch ad · continue free" }, { "Pes et", "Give up" },
            { "Zor bir bölüm! Sana 1 Geri Al hediye ediyoruz.", "Tough one! Here's a free Undo." },

            // Reklam / satın alma
            { "Şu an reklam yok, birazdan tekrar dene.", "No ad available right now. Try again shortly." },
            { "Reklam tamamlanmadı, ödül verilmedi.", "The ad wasn't finished, so no reward was given." },
            { "Reklamsız oyna", "Play ad-free" },
            { "Tam ekran reklamları kalıcı olarak kapat. Ödüllü reklamlar isteğe bağlı kalır.", "Remove full-screen ads for good. Rewarded ads stay optional." },
            { "Reklamsız · {0}", "Ad-free · {0}" }, { "Bu satın alma gerçek para", "This purchase uses real money" },
            { "{0} ödenecek. Emin misin?", "You'll be charged {0}. Are you sure?" }, { "Evet, satın al", "Yes, buy" },
            { "Ödeme onay bekliyor. Onaylanınca içerik eklenecek.", "Payment pending. Your items will be added once it's approved." },
            { "Satın alma tamamlanamadı. Ücret alınmadı.", "Purchase couldn't be completed. You weren't charged." },
            { "Bekleyen ödeme onaylandı, içerik eklendi.", "Pending payment approved, items added." },
            { "Satın alma tamamlandı.", "Purchase complete." },
            { "Satın alma doğrulanamadı. Destek ile iletişime geç.", "We couldn't verify this purchase. Please contact Support." },
            { "Bu satın alma zaten teslim edilmiş.", "This purchase has already been delivered." }, { "Bilgilendirme", "Heads up" },
            { "Bu ay 100 $ üzerinde harcama yaptın. Harcamalarını bir yetişkinle konuşmanı öneririz.", "You've spent over $100 this month. We suggest talking about your spending with an adult." },
            { "Satın alımlar geri yüklendi.", "Purchases restored." }, { "Geri yüklenecek satın alım bulunamadı.", "No purchases to restore." },
            { "Test reklamı (ödüllü)", "Test ad (rewarded)" }, { "Test reklamı (tam ekran)", "Test ad (interstitial)" },
            { "Yerleşim: {0}\nGerçek cihazda burada reklam oynar.", "Placement: {0}\nA real ad plays here on device." },
            { "Yerleşim: {0}", "Placement: {0}" }, { "Sonuna kadar izle", "Watch to the end" }, { "Erken kapat", "Close early" },
            { "Test satın alma", "Test purchase" }, { "Satın al", "Buy" }, { "Bekleyen ödeme (5 sn)", "Pending payment (5 s)" },

            // Ana ekran ve meta
            { "✦ {0} ilmek", "✦ {0} knots" }, { "Ayarlar", "Settings" },             { "Kumbara\n{0}", "Piggy bank\n{0}" }, { "Kumbara\n{0} · dolu!", "Piggy bank\n{0} · full!" },
            { "Sezon\nSeviye {0}", "Season\nLevel {0}" }, { "Günlük ✓\nSeri {0}", "Daily ✓\nStreak {0}" }, { "Günlük •\nSeri {0}", "Daily •\nStreak {0}" },
            { "Yarış\n{0}", "Race\n{0}" }, { "Yarış\nCuma", "Race\nFriday" },
            { "Başlangıç paketi · bir kez", "Starter pack · one time" },
            { "2.000 coin + 3'er güçlendirici + 24 sa reklamsız · {0}", "2,000 coins + 3 of each booster + 24 h ad-free · {0}" },
            { "2.000 coin + 3'er güçlendirici + 24 sa reklamsız", "2,000 coins + 3 of each booster + 24 h ad-free" },
            { "Nine: \"{0}\"", "Granny: \"{0}\"" }, { "Ev pırıl pırıl oldu, ellerine sağlık.", "The house is spotless. Bless your hands." },
            { "Yeni desenler yakında", "New patterns coming soon" },
            { "Bu arada Günün Deseni ve Tezgâh Yarışı açık.", "Meanwhile, Pattern of the Day and the Loom Race are open." },
            { "Bölüm {0}'i 3★ yap", "Get 3★ on level {0}" }, { "Ev •", "Home •" },             { "Tezgâh Yarışı bitti", "Loom Race finished" }, { "{0}. oldun! +{1} coin", "You placed #{0}! +{1} coins" },
            { "Reklamsız", "Ad-free" }, { "Tam ekran reklamlar kapanır; ödüllü reklamlar isteğe bağlı kalır.", "Full-screen ads turn off; rewarded ads stay optional." },
            { "En popüler", "Most popular" }, { "En avantajlı", "Best value" },
            { "Satın alımları geri yükle", "Restore purchases" }, { "Kullanım koşulları · Gizlilik", "Terms of use · Privacy" },
            { "Ganimet kutusu ve rastgele ödüllü satın alma yoktur.", "No loot boxes or randomised paid rewards." },
            { "Kazandığın her bölüm kumbaraya {0} coin atar. Dolunca {1} ile kırıp hepsini alabilirsin.", "Every level you win drops {0} coins in. When it's full, break it for {1} and keep them all." },
            { "Kır · {0}", "Break · {0}" }, { "Sezon {0} · Fas", "Season {0} · Morocco" },
            { "Seviye {0} / {1} · Makara {2}/{3} · {4} kaldı", "Level {0} / {1} · Spools {2}/{3} · {4} left" },
            { "Hedef", "Target" }, { "Süre doldu!", "Time's up!" }, { "Desen %{0} tamam. Ek süre al ya da 1 can harcayıp yeniden dene.", "Pattern {0}% done. Get extra time or spend 1 life to retry." }, { "+{0} sn · Reklam izle", "+{0}s · Watch ad" }, { "+{0} sn · ● {1}", "+{0}s · ● {1}" }, { "Tekrar dene · ∞ can", "Retry · ∞ lives" }, { "1 can harca · Tekrar dene", "Spend 1 life · Retry" }, { "+{0} sn", "+{0}s" }, { "Sınırsız can ∞", "Unlimited lives ∞" }, { "Altın Yol üyeliğin boyunca can harcanmaz.", "Lives are free while your Gold Track is active." }, { "Sınırsız can {0} daha sürecek.", "Unlimited lives for {0} more." }, { "{0} can · {1}", "{0} lives · {1}" }, { "Altın Yol · sınırsız can · {0}", "Gold Track · unlimited lives · {0}" }, { "Sınırsız can açıldı!", "Unlimited lives unlocked!" }, { "Altın Yol üyeliğin boyunca can harcanmaz; sezon ödüllerinin altın yolu da açıldı.", "Lives are free during your Gold Track; the gold reward track is unlocked too." }, { "Can kazandın!", "You got a life!" }, { "Şu an {0} canın var.", "You now have {0} lives." }, { "Hediye: {0} dakika sınırsız can ∞", "Gift: {0} minutes of unlimited lives ∞" }, { "Stilini aşağıdan seç: dokununca hemen değişir.", "Pick a style below: it changes instantly." }, { "Grafik: Düşük", "Graphics: Low" }, { "Grafik: Orta", "Graphics: Medium" }, { "Grafik: Yüksek", "Graphics: High" },
            { "Grafik ayarı uygulamayı yeniden açınca etkinleşir.", "Graphics setting applies after restarting the app." }, { "Sıradaki", "Next" },
            { "Rütbe: {0}", "Rank: {0}" }, { "Yeni rütbe: {0}", "New rank: {0}" }, { "Çaylak", "Novice" }, { "Kalfa", "Journeyman" }, { "Üstat", "Grandmaster" }, { "Pir", "Sage" },
            { "Bölüm {0}  ·  {1}", "Level {0}  ·  {1}" }, { "◉  Bölüm {0}", "◉  Level {0}" }, { "Düğüm çözüldü!", "Knot untied!" }, { "Zincir ×{0} · Desen ışığı!", "Chain ×{0} · Pattern light!" },
            { "Düğümlü karolar geldi: komşusuna parça koyunca çözülür. Art arda 3 tam eşleşme deseni bir hamleliğine aydınlatır.", "Knotted tiles arrive: they untie when you place a piece next to them. 3 perfect matches in a row light up the pattern for one move." },
            { "Daha çok düğüm: hangi komşuyu önce dokuyacağını planla.", "More knots: plan which neighbour to weave first." },
            { "Pir dokumacı: düğümler çoğaldı, zinciri koru.", "Sage weaver: more knots, keep your chain going." },
            { "Bu aşamada desenler büyüyor; daha az ipucuyla doku.", "Patterns grow from here; weave with fewer hints." }, { "Ücretsiz", "Free" }, { "Altın", "Gold" }, { "Altın ✓", "Gold ✓" }, { "Al", "Claim" },
            { "Seviye {0} / {1}", "Tier {0} / {1}" }, { "Makara {0}/{1}", "Spools {0}/{1}" },
            { "Altın yolu açınca alabilirsin.", "Unlock the gold track to claim." }, { "Seviye {0}'e ulaşınca açılır.", "Unlocks at tier {0}." },
            { "Elibelinde", "Hands on Hips" }, { "Koçboynuzu", "Ram's Horn" }, { "Bereket", "Fertility" }, { "Hayat Ağacı", "Tree of Life" },
            { "Yıldız", "Star" }, { "Nazar", "Evil Eye" }, { "Kurt İzi", "Wolf's Track" }, { "Pıtrak", "Burdock" }, { "Su Yolu", "Water Path" }, { "Akrep", "Scorpion" },
            { "Her kazanılan bölüm 1 makara, 10 makara 1 seviye. Sezon bitince alınmamış ödüller kaybolur.", "Each level won = 1 spool, 10 spools = 1 tier. Unclaimed rewards expire at season end." },
            { "Altın yolu aç · {0}", "Unlock gold track · {0}" }, { "Altın: {0}", "Gold: {0}" }, { "Altın: {0} ✓", "Gold: {0} ✓" }, { "{0} ✓", "{0} ✓" },
            { "Herkese aynı desen. Süre yok, kaybetmek yok: tezgâh dolarsa son parça kendiliğinden geri alınır.", "Same pattern for everyone. No timer, no losing: if the loom fills up, your last piece is undone." },
            { "{0} · Seri: {1} gün", "{0} · Streak: {1} days" }, { "Ödül: 3★'da 100 coin + damga · 7 gün seri = rozet", "Reward: 100 coins + a stamp for 3★ · 7-day streak = badge" },
            { "Bugünün desenini yeniden doku", "Weave today's pattern again" }, { "Bugünün desenini doku", "Weave today's pattern" },
            { "Günlük sandık: 50", "Daily chest: 50" }, { "Reklam izle · ×2", "Watch ad · ×2" }, { "Sandık yarın yine burada.", "The chest is back tomorrow." },
            { "Tezgâh Yarışı", "Loom Race" },
            { "İlk denemede kazandığın her bölüm 1 bayrak. 30 kişilik grubunda ilk 3'e ödül.", "Every level won on the first try = 1 flag. Top 3 in your group of 30 win prizes." },
            { "1. 1.500 coin + çerçeve · 2. 800 · 3. 400", "1st 1,500 coins + frame · 2nd 800 · 3rd 400" },
            { "Yarış Cuma 10:00'da başlar, Pazar 22:00'de biter.", "The race starts Friday 10:00 and ends Sunday 22:00." },
            { "Takma adını seç", "Choose your nickname" }, { "{0} (sen)", "{0} (you)" },
            { "Grup eşleşmesi sunucuda; çevrimdışı oynanan bölümler bağlantı gelince sayılır.", "Groups are matched on the server; levels played offline count once you reconnect." },
            { "{0} · {1}/4", "{0} · {1}/4" }, { "Tamam ✓", "Done ✓" },
            { "{0} ilmek · Yap", "{0} knots · Do it" }, { "{0} ilmek · sırada bekliyor", "{0} knots · up next" },
            { "Güzel olmuş", "Looks lovely" }, { "Stil seç", "Choose a style" }, { "Sonra ücretsiz değiştirebilirsin.", "You can change it later for free." },

            // Ayarlar
            { "Bildirimler", "Notifications" }, { "İpucu", "Hint" }, { "Dokun → döner ↻", "Tap → rotate ↻" }, { "Tezgâh tıkandı, son parçayı geri aldık. Parçaya dokunup döndürmeyi dene!", "The loom got stuck, we undid your last piece. Tap a piece to rotate it!" }, { "İpucu için {0} coin gerekli.", "You need {0} coins for a hint." },
            { "Önce bir hamleyi geri al, sonra ipucu iste.", "Undo a move first, then ask for a hint." }, { "Parlayan parçayı işaretli yere koy (gerekirse döndür).", "Place the glowing piece on the marked spot (rotate if needed)." }, { "Can, günlük desen ve yarış hatırlatmaları", "Lives, daily pattern and race reminders" },
            { "Canların doldu!", "Your lives are full!" }, { "Nine tezgâhta seni bekliyor, bir kilim daha dokuyalım.", "Grandma is waiting at the loom — let's weave another kilim." },
            { "Günün deseni hazır", "Today's pattern is ready" }, { "Bugünün kilim deseni seni bekliyor.", "Today's kilim pattern is waiting for you." },
            { "{0} günlük serin bozulmasın!", "Don't break your {0}-day streak!" }, { "Günün desenini dokuyarak serini koru.", "Weave today's pattern to keep your streak." },
            { "Yarış bitmek üzere!", "The race is ending soon!" }, { "Son saatler: bir bayrak daha kap, sıranı yükselt.", "Final hours: grab another flag and climb the ranks." },
            { "Kumbaran doldu", "Your piggy bank is full" }, { "Biriken altınlar kırılmayı bekliyor.", "Your saved coins are ready to collect." },
            { "Avlunun çeşmesi seni bekliyor", "The courtyard fountain misses you" }, { "Nine'nin evi seni özledi, kaldığın yerden devam et.", "Grandma's house misses you — pick up where you left off." },
            { "Tezgâh tozlanmasın", "Don't let the loom gather dust" }, { "Yeni desenler ve ödüller seni bekliyor.", "New patterns and rewards are waiting." },
            { "Müzik", "Music" }, { "Efektler", "Sound effects" }, { "Titreşim", "Vibration" }, { "Sol el modu", "Left-handed mode" },
            { "Günlük desen bildirimi", "Daily pattern reminder" }, { "Dil: Türkçe", "Language: Turkish" }, { "Dil: English", "Language: English" },
            { "Bulut kayıt (Game Center / Play Games)", "Cloud save (Game Center / Play Games)" },
            { "Bulut kayıt bu sürümde test modunda.", "Cloud save is in test mode in this build." }, { "Destek", "Support" }, { "Gizlilik", "Privacy" },
            { "Analitik (KVKK açık rıza)", "Analytics (explicit consent)" }, { "Reklam gizlilik seçenekleri", "Ad privacy options" }, { "Gizlilik politikası", "Privacy policy" },
            { "Verilerimi sil", "Delete my data" }, { "Verilerin silinsin mi?", "Delete your data?" },
            { "İlerlemen, coin'lerin ve ayarların bu cihazdan ve sunucudan (30 gün içinde) silinir. Satın alımlar mağazadan geri yüklenebilir.",
              "Your progress, coins and settings will be deleted from this device and our servers (within 30 days). Purchases can be restored from the store." },
            { "Sürüm {0} · Oyuncu ID: {1}…{2}", "Version {0} · Player ID: {1}…{2}" },

            // Ev görevleri (Core.Home)
            { "Oturma odası", "Living room" }, { "Mutfak", "Kitchen" }, { "Avlu", "Courtyard" }, { "Tezgâh odası", "Loom room" }, { "Bahçe", "Garden" },
            { "Pencereyi çini çerçeveyle yenile", "Frame the window with tiles" }, { "Pencereye perde as", "Hang curtains" },
            { "Sedire kilim yastık koy", "Add kilim cushions to the divan" }, { "Nine'nin sandığını onar", "Repair Granny's chest" },
            { "Ocak taşlarını temizle", "Clean the hearth stones" }, { "Bakır kapları as", "Hang the copper pots" },
            { "Sofra bezini ser", "Lay the tablecloth" }, { "Kiler rafını onar", "Fix the pantry shelf" },
            { "Avlu taşlarını döşe", "Pave the courtyard" }, { "Çeşmeyi akıt", "Get the fountain flowing" },
            { "Asma çardağı kur", "Build the vine arbour" }, { "Saksılara sardunya dik", "Plant geraniums" },
            { "Dokuma tezgâhını tamir et", "Repair the loom" }, { "Yün çilelerini as", "Hang the wool skeins" },
            { "Duvara eski kilimi as", "Hang the old kilim" }, { "Lambayı yak", "Light the lamp" },
            { "Bahçe kapısını boya", "Paint the garden gate" }, { "Ceviz ağacının dibini temizle", "Tidy under the walnut tree" },
            { "Kuyuyu onar", "Fix the well" }, { "Bahçeye sedir kur", "Set up a garden bench" },
            { "Bu pencereden bütün köy görünürdü.", "You could see the whole village from this window." },
            { "Pencereye bir perde yakışır, kızım.", "A curtain would suit this window, dear." },
            { "Dedenin en sevdiği köşeydi.", "This was Grandpa's favourite corner." }, { "Çeyizim hâlâ içinde duruyor.", "My dowry is still inside." },
            { "Tarhana kokusu buradan yayılırdı.", "The smell of tarhana soup came from here." }, { "Her biri bir düğünden kaldı.", "Each one is from a wedding." },
            { "Sofra kalabalık olsun.", "May the table always be full." }, { "Kışlık burada saklanırdı.", "We kept winter stores here." },
            { "Bayramlarda burada halay çekilirdi.", "We danced the halay here on holidays." }, { "Suyun sesi iyi gelir.", "The sound of water does you good." },
            { "Gölgesinde yün eğirirdik.", "We spun wool in its shade." }, { "Sardunyasız ev olmaz.", "A home needs geraniums." },
            { "İlk kilimimi bu tezgâhta dokudum.", "I wove my first kilim on this loom." }, { "Kökboya ile boyardık.", "We dyed them with madder root." },
            { "Bu kilim annemden kaldı.", "This kilim was my mother's." }, { "Geceleri de dokurduk.", "We wove at night too." },
            { "Kapı mavi olursa nazar değmez.", "A blue gate keeps the evil eye away." }, { "Bu ceviz senden yaşlı.", "This walnut tree is older than you." },
            { "Suyu buz gibidir.", "Its water is ice-cold." }, { "Akşam çayı burada içilir.", "Evening tea is had here." },
            { "Çiçekli", "Floral" }, { "Yanışlı", "Yanış motif" }, { "Düz keten", "Plain linen" }, { "Kırmızı", "Red" }, { "Pembe", "Pink" },
            { "Beyaz", "White" }, { "Mavi", "Blue" }, { "Yeşil", "Green" }, { "Doğal", "Natural" },

            // Sezon ödülleri (Core.SeasonPass)
            { "Sandık: 250 coin", "Chest: 250 coins" }, { "Değiştir ×1", "Swap ×1" }, { "Geri Al ×1", "Undo ×1" }, { "Geri Al ×2", "Undo ×2" },
            { "Tek İlmek ×1", "Single Knot ×1" }, { "Çerçeve: Fas", "Frame: Morocco" }, { "Pamuk: Fes", "Pamuk: Fez" },
            { "Pamuk: Kaftan + 1.000 coin", "Pamuk: Kaftan + 1,000 coins" },
        };
    }
}
