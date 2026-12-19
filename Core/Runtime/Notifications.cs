using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    // Sıra önemli değil (kimlik artık gün/yuva ile verilir); yenileri sona eklenir.
    public enum NotifKind { LivesFull, Daily, Streak, RaceEnding, Piggy, Comeback3, Comeback7, Story, Evening, Letter, Loom, Village, Cappadocia, Event, Rank }

    public sealed class PlannedNotification
    {
        public NotifKind Kind;
        public DateTime FireLocal;     // oyuncunun yerel saati
        public string Title, Body;     // Türkçe kaynak metin (Loc.T ile çevrilir; {0}'lı kalıplar Loc'ta)
        public string Deeplink;        // dokununca açılacak yer: home, daily, race, shop, loom
        public int Variant;            // hangi metin (ölçüm için)
        public int Id;                 // sistem kimliği: gün*3 + yuva + 1; geri dönüşler 100+
    }

    /// <summary>
    /// Yerel bildirim planı (sunucusuz). Uygulama arka plana geçerken hepsi silinip bu plan yeniden kurulur.
    /// Ritim: her gün üç yuva — sabah (günün deseni), öğle (kaldığın yere göre hikâye), akşam (seri ya da akşam daveti).
    /// Canların dolması, yarışın bitmesi, kumbara gibi olaylar ayrı bildirim değil, en yakın yuvanın içeriğini alır;
    /// böylece günde en fazla N (varsayılan 3) kuralı hiç aşılmaz. Bugün + 2 gün planlanır; sonra 3. ve 7. gün birer çağrı.
    /// Kurallar: sessiz saat (22–09), az önce oynadıysa 2 saat sessiz, 18 yaş altına satış içerikli bildirim yok,
    /// üst üste N bildirim açılmadıysa günde 1'e düşer (açınca normale döner), her tür uzaktan kapatılabilir (notif_off).
    /// </summary>
    public static class NotificationPlanner
    {
        public const int Days = 3;

        public static List<PlannedNotification> Plan(Meta m)
        {
            var c = m.Config.Notif;
            var res = new List<PlannedNotification>();
            if (!c.Enabled || !m.Profile.Notifications) return res;
            var now = m.Clock.UtcNow + m.Clock.LocalOffset;
            var p = m.Profile;
            var teen = p.Age == AgeBand.Teen;
            var todayPlayed = p.LastDailyDay == m.Daily.Today;
            var streak = m.Daily.CurrentStreak(p);
            int perDay = Throttled(p, c) ? 1 : Math.Max(1, Math.Min(3, c.PerDay));
            var earliest = now.AddHours(c.QuietAfterPlayH);

            // Olay zamanları: ilgili yuva bunlardan birinin içeriğini alır (her olay bir kez)
            DateTime? livesAt = m.Lives.IsFull ? (DateTime?)null : now + m.Lives.FullIn;
            DateTime? raceEnd = m.Race.IsActive && m.Race.Flags(p) > 0 ? now + m.Race.Remaining : (DateTime?)null;
            bool piggy = !teen && p.Wallet.Piggy >= m.Config.Economy.PiggyCap;
            bool usedLives = false, usedRace = false, usedPiggy = false, usedRank = false;
            // Sıralama: oynamazsa rakibin oyuncuyu geçeceği an (sunucunun hesapladığı); o andan sonraki ilk yuva bunu söyler
            DateTime? rankAt = p.RankChaseAtMs > 0 && !string.IsNullOrEmpty(p.RankChaseNick)
                ? Data.FromMs(p.RankChaseAtMs) + m.Clock.LocalOffset : (DateTime?)null;

            for (int day = 0; day < Days; day++)
            {
                var date = now.Date.AddDays(day);
                var slots = new List<PlannedNotification>();
                for (int slot = 0; slot < 3; slot++)
                {
                    var at = date.AddHours(slot == 0 ? c.MorningHour : slot == 1 ? c.NoonHour : c.EveningHour);
                    if (at < earliest || at.Hour < c.QuietTo || at.Hour >= c.QuietFrom) continue;
                    int v = (date.DayOfYear + slot) % 4;
                    PlannedNotification n = null;
                    if (!usedLives && livesAt.HasValue && livesAt.Value <= at && slot > 0)
                    { usedLives = true; n = Make(NotifKind.LivesFull, "Canların doldu!", "Nine tezgâhta seni bekliyor, bir kilim daha dokuyalım.", "home", 0); }
                    else if (!usedRank && rankAt.HasValue && rankAt.Value <= at && at - rankAt.Value <= TimeSpan.FromHours(10))
                    { usedRank = true; n = Make(NotifKind.Rank, string.Format("{0} seni geçti!", p.RankChaseNick), "Sıralamada yerini geri al: bir desen yeter.", "lead", 0); }
                    else if (!usedRace && raceEnd.HasValue && raceEnd.Value > at && raceEnd.Value - at <= TimeSpan.FromHours(8))
                    { usedRace = true; n = Make(NotifKind.RaceEnding, "Yarış bitmek üzere!", "Son saatler: bir bayrak daha kap, sıranı yükselt.", "race", 0); }
                    else if (slot == 0) n = Morning(v, day == 0 && todayPlayed);
                    else if (slot == 1)
                    {
                        if (!usedPiggy && piggy && day == 1) { usedPiggy = true; n = Make(NotifKind.Piggy, "Kumbaran doldu", "Biriken altınlar kırılmayı bekliyor.", "shop", 0); }
                        else n = Story(m, day);
                    }
                    else n = day == 0 && streak >= 2 && !todayPlayed
                        ? Make(NotifKind.Streak, string.Format("{0} günlük serin bozulmasın!", streak), "Günün desenini dokuyarak serini koru.", "daily", 0)
                        : EveningCall(v);
                    if (n == null || c.Off.Contains(n.Kind)) continue;
                    n.FireLocal = at;
                    n.Id = day * 3 + slot + 1;
                    slots.Add(n);
                }
                // Günde perDay: frenlenince yalnızca öğle (hikâye) kalır; sonra akşam, sonra sabah
                foreach (var n in slots.OrderBy(n => Priority(n.Id)).Take(perDay).OrderBy(n => n.FireLocal)) res.Add(n);
            }

            // Uzun ara: 3. ve 7. gün öğle saatinde birer çağrı (plan penceresinin dışında kalır)
            void Far(NotifKind k, int d, string title, string body)
            {
                if (c.Off.Contains(k)) return;
                var at = now.Date.AddDays(d).AddHours(c.NoonHour);
                res.Add(new PlannedNotification { Kind = k, FireLocal = at, Title = title, Body = body, Deeplink = "home", Id = 100 + d });
            }
            Far(NotifKind.Comeback3, 3, "Avlunun çeşmesi seni bekliyor", "Nine'nin evi seni özledi, kaldığın yerden devam et.");
            Far(NotifKind.Comeback7, 7, "Tezgâh tozlanmasın", "Yeni desenler ve ödüller seni bekliyor.");
            return res;
        }

        /// <summary>Üst üste açılmayan bildirim sayısı eşiği geçti mi.</summary>
        public static bool Throttled(PlayerProfile p, NotifConfig c) => c.ThrottleAfter > 0 && p.NotifIgnored >= c.ThrottleAfter;

        // Frenlemede hangi yuva kalır: öğle (1) > akşam (2) > sabah (0)
        private static int Priority(int id) { int s = (id - 1) % 3; return s == 1 ? 0 : s == 2 ? 1 : 2; }

        private static PlannedNotification Make(NotifKind k, string title, string body, string link, int v) =>
            new PlannedNotification { Kind = k, Title = title, Body = body, Deeplink = link, Variant = v };

        private static readonly (string t, string b)[] MorningLines =
        {
            ("Günün deseni hazır", "Bugünün kilim deseni seni bekliyor."),
            ("Günaydın! Nine çayı demledi", "Bir fincan çay, bir günün deseni... Hadi başlayalım."),
            ("Sabah tezgâhı kuruldu", "Günün desenini ilk sen doku."),
            ("Günaydın", "Nine bugünün desenini hazırladı, seni bekliyor."),
            ("Nine'nin sandığı hazır", "Bugünün hediyesi seni bekliyor. Seriyi bozma, 7. gün büyük hediye!"),
        };

        private static PlannedNotification Morning(int v, bool dailyDoneToday)
        {
            if (dailyDoneToday) return null;   // bugünkü deseni zaten dokudu (bugünün sabahı zaten geçmiş olur)
            var l = MorningLines[v % MorningLines.Length];
            return Make(NotifKind.Daily, l.t, l.b, "daily", v);
        }

        private static readonly (string t, string b)[] EveningLines =
        {
            ("Akşam oldu, tezgâh başına", "Günün yorgunluğunu bir kilimle at."),
            ("Nine sedirde seni bekliyor", "Akşam çayı demlendi, bir desen dokuyalım mı?"),
            ("Bir desen, bir nefes", "Beş dakikalık sakin bir mola ister misin?"),
            ("Kandiller yandı", "Gün bitmeden bir kilim daha dokuyalım."),
        };

        private static PlannedNotification EveningCall(int v)
        {
            var l = EveningLines[v % EveningLines.Length];
            return Make(NotifKind.Evening, l.t, l.b, "home", v);
        }

        /// <summary>Öğle: oyuncunun kaldığı yere göre hikâye. Adaylar öncelik sırasıyla; günler arasında sırayla döner.</summary>
        public static PlannedNotification Story(Meta m, int day)
        {
            var p = m.Profile;
            var ev = EventLine(m, day);
            if (ev != null) return ev;
            var list = new List<PlannedNotification>();
            if (Journey.Unread(p) > 0)
                list.Add(Make(NotifKind.Letter, "Hatice teyzeden mektup var", "Kapadokya'dan yeni bir mektup geldi, okunmayı bekliyor.", "home", 0));
            if (Loom.CanWeave(p))
                list.Add(Make(NotifKind.Loom, string.Format("Tezgâhta {0} kilimin yarım kaldı", Loom.Current(p).Motif), "İlmeklerin hazır, bir sıra daha dokuyalım.", "loom", 0));
            var task = Home.NextTask(p);
            if (task != null)
            {
                var house = Home.HouseOf(task);
                if (house.Id == Cappadocia.HouseId)
                    list.Add(Make(NotifKind.Cappadocia, "Hatice teyze Kapadokya'da bekliyor", "Peri bacalarının arasındaki ev seni bekliyor.", "home", 0));
                else if (p.Language == "tr")   // ev/alan/iş adlarının İngilizcesi henüz eksik: yabancı dilde genel metin
                {
                    list.Add(Make(NotifKind.Story, string.Format("{0} toparlanmayı bekliyor", house.Name), string.Format("{0} hâlâ toz içinde, birlikte toparlayalım.", task.Area), "home", 1));
                    if (!string.IsNullOrEmpty(task.NineNote))
                        list.Add(Make(NotifKind.Story, "Nine seni çağırıyor", string.Format("Sıradaki iş: {0}", task.Title), "home", 2));
                }
            }
            if (Village.Upgradable(p) != null)
                list.Add(Make(NotifKind.Village, "Köyün büyümeye hazır", "Altınların yetiyor: köyde bir yapıyı geliştirebilirsin.", "home", 0));
            if (list.Count == 0)
                list.Add(Make(NotifKind.Story, "Nine seni çağırıyor", "Tezgâh boş kalmasın, bir bölüm daha oynayalım.", "home", 3));
            return list[day % list.Count];
        }

        /// <summary>
        /// Nar Bereketi öğle bildirimi (plan günü için): açılış, alınacak ödül, "ödüle az kaldı", yeni Kış Deseni, son gün.
        /// Etkinlik yoksa ya da o gün söyleyecek bir şey yoksa null (normal hikâye devam eder).
        /// </summary>
        public static PlannedNotification EventLine(Meta m, int day)
        {
            var c = m.Config.Event; var p = m.Profile;
            var at = m.Clock.UtcNow.AddDays(day);
            if (NarEvent.Phase(c, p, at) != EventPhase.Live) return null;
            var left = c.EndUtc - at;
            if (left < TimeSpan.FromHours(30)) return Make(NotifKind.Event, "Nar Bereketi bitiyor!", "Son saatler: ödüllerini almayı ve son tanelerini toplamayı unutma.", "event", 3);
            if (p.EventId != c.Id || p.EventTokens == 0) return Make(NotifKind.Event, "Nine narı kırdı!", "Nar Bereketi başladı: bölüm kazandıkça nar tanesi topla, kış ödüllerini aç.", "event", 0);
            if (NarEvent.Claimable(c, p, m.Clock.UtcNow) > 0) return Make(NotifKind.Event, "Bereket yolunda ödülün hazır", "Nar tanelerin yetti: ödülünü almayı unutma.", "event", 1);
            var (next, rest) = NarEvent.Next(c, p);
            if (next >= 0 && rest <= 6) return Make(NotifKind.Event, "Ödüle bir adım kaldı", string.Format("Bir sonraki ödüle {0} nar tanesi kaldı.", rest), "event", 2);
            if (day > 0) return Make(NotifKind.Event, "Yeni Kış Deseni açıldı", "Bugünün kış desenini dokuyup nar tanelerini topla.", "event", 4);
            return null;
        }

        /// <summary>
        /// Oturum başında: son plandan kaç bildirim tetiklendi (zamanı geçti) ve oyuncu bildirime dokunarak mı geldi?
        /// Dokunduysa sayaç sıfırlanır; dokunmadan geldiyse ya da hiç gelmediyse tetiklenenler "açılmadı" sayılır.
        /// </summary>
        public static void OnSessionStart(PlayerProfile p, DateTime nowLocal, bool openedFromNotification)
        {
            int fired = 0;
            foreach (var s in (p.NotifFires ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (long.TryParse(s, out var t) && new DateTime(t) <= nowLocal) fired++;
            if (openedFromNotification) p.NotifIgnored = 0;
            else p.NotifIgnored += fired;
            p.NotifFires = "";
        }

        public static void Remember(PlayerProfile p, List<PlannedNotification> plan) =>
            p.NotifFires = string.Join(",", plan.Select(n => n.FireLocal.Ticks));

        /// <summary>İzin ön sorusu: ilk kazanılan bölümden sonra; "Şimdi değil" diyene ReaskDays gün sonra tekrar, en çok MaxAsks kez.</summary>
        public static bool ShouldAsk(PlayerProfile p, NotifConfig c, string today)
        {
            if (p.NotifAskCount >= c.MaxAsks) return false;
            if (p.NotifAskCount == 0) return true;
            if (!DateTime.TryParse(p.NotifAskDay, out var last)) return true;
            return DateTime.TryParse(today, out var t) && (t - last).TotalDays >= c.ReaskDays;
        }
    }

    public sealed class NotifConfig
    {
        public bool Enabled = true;
        public int PerDay = 3, QuietFrom = 22, QuietTo = 9, MorningHour = 9, NoonHour = 13, EveningHour = 20;
        public int QuietAfterPlayH = 2, ThrottleAfter = 3, MaxAsks = 3, ReaskDays = 3;
        public HashSet<NotifKind> Off = new HashSet<NotifKind>();
    }
}
