using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    public enum AgeBand { Unknown, Blocked, Teen, Adult }

    /// <summary>
    /// Oyuncunun kalıcı durumu (tek kayıt dosyası). Kazanma ödülü tek işlemde yazılır (UAT WIN-08):
    /// sonuç uygulanır → Save() çağrılır; ödül animasyonu yalnızca görseldir.
    /// </summary>
    public sealed class PlayerProfile
    {
        public const int Version = 1;

        public string PlayerId = Guid.NewGuid().ToString("N");
        public Wallet Wallet = new Wallet(EconomyConfig.Default.StartingCoins);

        // Yaş ve rıza (Spec 2 §5)
        public int BirthYear;
        public AgeBand Age = AgeBand.Unknown;
        public bool ConsentDone;
        public bool AnalyticsConsent;     // KVKK açık rıza, varsayılan kapalı
        public bool AttAsked;
        public bool UmpDone;

        // İlerleme
        public int CurrentLevel = 1;      // sıradaki oynanacak bölüm
        public int MaxLevelReached = 1;
        public readonly Dictionary<int, int> Attempts = new Dictionary<int, int>();
        public readonly HashSet<int> FreeUndoGiftGiven = new HashSet<int>();
        public int ConsecutiveFails;

        // Ayarlar
        public bool Music = true, Sfx = true, Haptics = true, LeftHanded, DailyNotification, Notifications = true, NotifAsked, RotateLearned;
        /// <summary>Nine'nin sesli sözleri (19.12). Ayarlardan kapatılabilir.</summary>
        public bool NineVoice = true;
        /// <summary>Kolay mod: desen ipucu her bölümde tahtada (HintPolicy).</summary>
        public bool EasyMode;
        /// <summary>Can sayısı ve yenilenme sayacının başladığı an (UTC tick, 0 = dolu).</summary>
        public int Lives = 5;
        public long LivesSinceUtc;
        /// <summary>Tanıtım hikâyesi görüldü.</summary>
        public bool IntroSeen;
        /// <summary>Açılan mekânların giriş kartı gösterildi (House.Id).</summary>
        public readonly HashSet<string> HousesIntroduced = new HashSet<string>();
        public string Language = "tr";

        // Reklam ve satın alma
        public bool NoAds;
        public long NoAdsUntilMs;         // başlangıç paketi 24 saat reklamsız
        public long LastPurchaseMs;
        public long LastInterstitialMs;
        public int LevelsSinceInterstitial;
        public int InterstitialCount;
        /// <summary>Gösterilmiş son reklam kapısı (6, 9, 12…); aynı kapı bir daha gösterilmez.</summary>
        public int LastAdGate;
        /// <summary>Süreli sınırsız can bitişi (UTC ms).</summary>
        public long UnlimitedLivesUntilMs;
        /// <summary>İlk kez canı bitince bir kerelik hediye dolum verildi mi.</summary>
        public bool LivesGiftGiven;
        /// <summary>Töreni gösterilmiş en yüksek rütbe sırası.</summary>
        public int RankSeen;
        public bool NoAdsOfferShown;
        public string RewardedDay = "";
        /// <summary>Anonim ölçüm (12.12): kurulum günü ve en son "açıldı" sayılan gün. Kimlik değil, yalnız gün.</summary>
        public string InstallDay = "", MetricOpenDay = "";
        public int RewardedToday;
        public long LastRewardedMs;
        /// <summary>Bugün yer başına izlenen ödüllü reklam (RewardedDay ile sıfırlanır).</summary>
        public readonly Dictionary<string, int> RewardedByPlacement = new Dictionary<string, int>();
        /// <summary>Ödüllü reklam izlendi: sıradaki zorunlu reklam kapısı atlanacak.</summary>
        public bool SkipNextInterstitial;
        /// <summary>Bölüm başına kayıp sayısı (kazanınca silinir) ve churn önerisi gösterilen bölümler.</summary>
        public readonly Dictionary<int, int> FailsByLevel = new Dictionary<int, int>();
        public readonly HashSet<int> ChurnOffered = new HashSet<int>();
        // Uyarlanır yardım (Assist): bölüm başına zorlanma puanı, nefes bölümü, hız serisi, Uzman önerisi zamanı, atlananlar
        public readonly Dictionary<int, int> StruggleByLevel = new Dictionary<int, int>();
        public readonly HashSet<int> SkippedLevels = new HashSet<int>();
        public int BreatherLevel, FastWins, MasterNextOfferLevel;
        public string SkipDay = "";
        /// <summary>Ücretsiz ipucu hakkı (churn önerisi vb.).</summary>
        public int FreeHints;
        /// <summary>Haritada "Yeni bölümler" rozeti için görülen son paket sürümü.</summary>
        public int SeenPackVersion;
        /// <summary>Haftalık sandığın açıldığı hafta (yyyy-Www).</summary>
        public string WeeklyChestWeek = "";
        public bool FirstSessionDone;
        public readonly HashSet<string> OwnedNonConsumables = new HashSet<string>();
        public readonly HashSet<string> ProcessedTransactions = new HashSet<string>();
        public readonly Dictionary<string, int> GrantedCoinsBySku = new Dictionary<string, int>();
        public string SpendMonth = "";
        public int SpendMonthUsdCents;

        // Teklifler
        public long StarterOfferStartMs;
        public bool StarterBought;

        // Günlük desen
        public readonly HashSet<string> DailyStamps = new HashSet<string>();   // "yyyy-MM-dd"
        public int DailyStreak;
        public string LastDailyDay = "";
        public readonly HashSet<string> StreakBadges = new HashSet<string>();
        public string DailyChestDay = "";

        // Yarış
        public string RaceWeek = "";
        public int RaceFlags;
        public long RaceLastFlagMs;
        public string RaceNickname = "";
        public string RaceRewardClaimedWeek = "";

        // Usta Puanı (sunucudan son özet; çevrimdışı gösterim) + haftalık ödül
        public Dictionary<string, object> ScoreCache;
        public string ScoreClaimedWeek = "";
        /// <summary>0.6.0 takma ad: soruldu mu (bir kez otomatik sorulur; sıralamadan her zaman değişir).</summary>
        public bool NickAsked;
        /// <summary>Sıralama bildirimi: oynamazsa bu zamanda (UTC ms) bu rakip oyuncuyu geçer.</summary>
        public string RankChaseNick = "";
        public long RankChaseAtMs;
        /// <summary>Mağaza puanlama penceresi en son ne zaman istendi (UTC ms) ve kaç kez.</summary>
        public long ReviewAskedMs;
        public int ReviewAskCount;
        /// <summary>tutorial_complete olayı bir kez gönderildi.</summary>
        public bool TutorialTracked;

        // Sezon kartı
        public string SeasonId = "";
        public int SeasonSpools;
        /// <summary>30. seviyeden sonra alınan bonus sandık sayısı (sezon değişince sıfırlanır).</summary>
        public int PassBonusClaimed;
        /// <summary>Sezon yolu turu: 0 = sezon yolu, 1 = Usta Yolu (30 seviye bitince, ödüller alınınca açılır). PassRoundSeen: açılış kutlaması gösterildi.</summary>
        public int PassRound, PassRoundSeen;
        public bool GoldPass;
        public readonly HashSet<int> PassClaimedFree = new HashSet<int>();
        public readonly HashSet<int> PassClaimedGold = new HashSet<int>();

        // Ev meta
        public readonly HashSet<string> HomeTasksDone = new HashSet<string>();
        /// <summary>Gösterilmiş ilk açılış rehberi turları (her biri bir kez).</summary>
        public readonly HashSet<string> CoachSeen = new HashSet<string>();
        public readonly Dictionary<string, string> HomeStyles = new Dictionary<string, string>();
        /// <summary>Köy yapılarının ek seviyesi (0 = seviye 1).</summary>
        public readonly Dictionary<string, int> VillageLv = new Dictionary<string, int>();
        /// <summary>Sahip olunan dekor varyantları ("görev:index"), ödül alınan odalar ("ev:alan"), albümü biten evler, dekor kayıt sürümü.</summary>
        public readonly HashSet<string> DecorOwned = new HashSet<string>();
        public readonly HashSet<string> RoomRewarded = new HashSet<string>();
        public readonly HashSet<string> AlbumRewarded = new HashSet<string>();
        public int DecorVersion;
        // Köy Meydanı avantajları + Kilim Tezgâhı
        public string PerkCesmeDay = "", PerkFirinDay = "";
        /// <summary>Kapadokya avantajları (Cappadocia) ve Hatice teyzenin mektupları (Journey).</summary>
        public string PerkMagaraDay = "", PerkBalonDay = "";
        public int DoveWins, LettersRead, StorySeen;
        public bool ColorBlind, AgeChosen;
        public int ChestStreak;
        /// <summary>Günlük ücretsiz Geri Al'ın verildiği gün.</summary>
        public string FreeUndoDay = "";
        /// <summary>Sakin mod teklifi (ilk kayıpta bir kez) gösterildi mi.</summary>
        public bool CalmOffered;
        /// <summary>Oyuncuya en son gösterilen can sayısı (artış fark edilsin diye kutlanır). -1 = henüz yok.</summary>
        public int LivesSeen = -1;
        /// <summary>Bildirim: açılmadan geçen üst üste bildirim sayısı (frenleme), izin ön sorusu sayısı/günü, son planın tetik zamanları (yerel ticks).</summary>
        public int NotifIgnored, NotifAskCount;
        public string NotifAskDay = "", NotifFires = "";
        /// <summary>Etkinlik (Nar Bereketi): kimlik, toplanan tane, alınan basamaklar ve oynanan Kış Desenleri (bit maskesi).</summary>
        public string EventId = "";
        public int EventTokens, EventClaimed, EventDone;
        /// <summary>Usta tarzı (EasyMode ile birlikte oyun tarzını belirler: bkz. PlayStyles).</summary>
        public bool MasterMode;
        /// <summary>Oyun tarzı sorusu soruldu mu / Usta teklifi yapıldı mı; üst üste ilk denemede 3 yıldız sayısı.</summary>
        public bool StyleAsked, MasterOffered;
        public int ThreeStarStreak;
        /// <summary>Serbest Dokuma: günlük ödül sayacı ve toplam biten kilim.</summary>
        public string FreeWeaveDay = "";
        public int FreeWeaveToday, FreeWeaveTotal;
        /// <summary>Etkinlik kapısı (kayıt yüklenirken belirlenir): 1 = eski oyuncu (eski eşikler: 15/20/8), 2 = yeni oyuncu (hepsi 30. bölümde).</summary>
        public int MetaGate = 2;
        public int MillWins;
        public int LoomIndex, LoomStage;
        public readonly HashSet<string> Cosmetics = new HashSet<string>();

        public bool IsNoAdsActive(DateTime utcNow) => NoAds || Data.ToMs(utcNow) < NoAdsUntilMs;

        public int AttemptsOf(int level) => Attempts.TryGetValue(level, out var a) ? a : 0;

        // ---------- Kayıt ----------

        public string ToJson()
        {
            var d = new Dictionary<string, object>
            {
                { "v", Version }, { "id", PlayerId }, { "wallet", Wallet.Save() },
                { "birthYear", BirthYear }, { "age", Age.ToString() }, { "consentDone", ConsentDone },
                { "analytics", AnalyticsConsent }, { "attAsked", AttAsked }, { "umpDone", UmpDone },
                { "level", CurrentLevel }, { "maxLevel", MaxLevelReached },
                { "attempts", Attempts.ToDictionary(k => k.Key.ToString(), k => (object)k.Value) },
                { "undoGift", FreeUndoGiftGiven.Cast<object>().ToList() }, { "consecFails", ConsecutiveFails },
                { "music", Music }, { "nineVoice", NineVoice }, { "sfx", Sfx }, { "haptics", Haptics }, { "leftHanded", LeftHanded },
                { "dailyNotif", DailyNotification }, { "notif", Notifications }, { "notifAsked", NotifAsked }, { "rotLearned", RotateLearned }, { "lang", Language },
                { "easy", EasyMode }, { "lives", Lives }, { "livesSince", LivesSinceUtc }, { "intro", IntroSeen }, { "housesIntro", HousesIntroduced.Cast<object>().ToList() },
                { "noAds", NoAds }, { "noAdsUntil", NoAdsUntilMs }, { "lastPurchase", LastPurchaseMs },
                { "lastInter", LastInterstitialMs }, { "levelsSinceInter", LevelsSinceInterstitial },
                { "interCount", InterstitialCount }, { "adGate", LastAdGate }, { "livesInf", UnlimitedLivesUntilMs }, { "livesGift", LivesGiftGiven }, { "rankSeen", RankSeen }, { "noAdsOfferShown", NoAdsOfferShown },
                { "rewardedDay", RewardedDay }, { "installDay", InstallDay }, { "metricOpenDay", MetricOpenDay }, { "rewardedToday", RewardedToday }, { "lastRewarded", LastRewardedMs }, { "rvByPlace", RewardedByPlacement.ToDictionary(k => k.Key, k => (object)k.Value) }, { "skipNextInter", SkipNextInterstitial }, { "failsByLevel", FailsByLevel.ToDictionary(k => k.Key.ToString(), k => (object)k.Value) }, { "churnOffered", ChurnOffered.Cast<object>().ToList() }, { "struggle", StruggleByLevel.ToDictionary(k => k.Key.ToString(), k => (object)k.Value) }, { "skipped", SkippedLevels.Cast<object>().ToList() }, { "breather", BreatherLevel }, { "fastWins", FastWins }, { "masterNext", MasterNextOfferLevel }, { "skipDay", SkipDay }, { "freeHints", FreeHints }, { "seenPack", SeenPackVersion }, { "weeklyChest", WeeklyChestWeek },
                { "firstSessionDone", FirstSessionDone },
                { "owned", OwnedNonConsumables.Cast<object>().ToList() },
                { "tx", ProcessedTransactions.Cast<object>().ToList() },
                { "grantedBySku", GrantedCoinsBySku.ToDictionary(k => k.Key, k => (object)k.Value) },
                { "spendMonth", SpendMonth }, { "spendCents", SpendMonthUsdCents },
                { "starterStart", StarterOfferStartMs }, { "starterBought", StarterBought },
                { "dailyStamps", DailyStamps.Cast<object>().ToList() }, { "dailyStreak", DailyStreak },
                { "lastDaily", LastDailyDay }, { "badges", StreakBadges.Cast<object>().ToList() },
                { "chestDay", DailyChestDay },
                { "raceWeek", RaceWeek }, { "raceFlags", RaceFlags }, { "raceLastFlag", RaceLastFlagMs },
                { "nick", RaceNickname }, { "raceClaimed", RaceRewardClaimedWeek },
                { "score", ScoreCache != null ? (object)ScoreCache : null }, { "scoreClaimed", ScoreClaimedWeek }, { "nickAsked", NickAsked }, { "chaseNick", RankChaseNick }, { "chaseAt", RankChaseAtMs }, { "reviewAsked", ReviewAskedMs }, { "reviewCount", ReviewAskCount }, { "tutTracked", TutorialTracked },
                { "season", SeasonId }, { "spools", SeasonSpools }, { "passBonus", PassBonusClaimed }, { "passRound", PassRound }, { "passRoundSeen", PassRoundSeen }, { "gold", GoldPass },
                { "passFree", PassClaimedFree.Cast<object>().ToList() },
                { "passGold", PassClaimedGold.Cast<object>().ToList() },
                { "homeDone", HomeTasksDone.Cast<object>().ToList() },
                { "coach", CoachSeen.Cast<object>().ToList() },
                { "homeStyles", HomeStyles.ToDictionary(k => k.Key, k => (object)k.Value) },
                { "villageLv", VillageLv.ToDictionary(k => k.Key, k => (object)k.Value) },
                { "decorOwned", DecorOwned.Cast<object>().ToList() }, { "roomRewarded", RoomRewarded.Cast<object>().ToList() },
                { "albumRewarded", AlbumRewarded.Cast<object>().ToList() }, { "decorV", DecorVersion },
                { "cosmetics", Cosmetics.Cast<object>().ToList() },
                { "perkCesme", PerkCesmeDay }, { "perkFirin", PerkFirinDay }, { "freeUndo", FreeUndoDay }, { "calmOffered", CalmOffered }, { "livesSeen", LivesSeen }, { "master", MasterMode }, { "styleAsked", StyleAsked }, { "masterOffered", MasterOffered }, { "star3Streak", ThreeStarStreak }, { "fwDay", FreeWeaveDay }, { "fwToday", FreeWeaveToday }, { "fwTotal", FreeWeaveTotal }, { "metaGate", MetaGate }, { "millWins", MillWins }, { "perkMagara", PerkMagaraDay }, { "perkBalon", PerkBalonDay }, { "doveWins", DoveWins }, { "lettersRead", LettersRead }, { "storySeen", StorySeen }, { "cb", ColorBlind }, { "chestStreak", ChestStreak }, { "ageChosen", AgeChosen }, { "notifIgnored", NotifIgnored }, { "notifAskN", NotifAskCount }, { "notifAskDay", NotifAskDay }, { "notifFires", NotifFires }, { "evId", EventId }, { "evTok", EventTokens }, { "evClaim", EventClaimed }, { "evDone", EventDone },
                { "loomIdx", LoomIndex }, { "loomStage", LoomStage },
            };
            return MiniJson.Serialize(d);
        }

        /// <summary>Kaydı okur. Bozuk kayıt null döner (çağıran yeni profil başlatır ve hatayı loglar).</summary>
        public static PlayerProfile FromJson(string json)
        {
            Dictionary<string, object> d;
            try { d = MiniJson.Parse(json) as Dictionary<string, object>; }
            catch (FormatException) { return null; }
            if (d == null) return null;

            var p = new PlayerProfile
            {
                PlayerId = Data.Str(d, "id", Guid.NewGuid().ToString("N")),
                Wallet = Wallet.Load(Data.Dict(d, "wallet")),
                BirthYear = Data.Int(d, "birthYear"),
                Age = Enum.TryParse<AgeBand>(Data.Str(d, "age", "Unknown"), out var a) ? a : AgeBand.Unknown,
                ConsentDone = Data.Bool(d, "consentDone"),
                AnalyticsConsent = Data.Bool(d, "analytics"),
                AttAsked = Data.Bool(d, "attAsked"),
                UmpDone = Data.Bool(d, "umpDone"),
                CurrentLevel = Math.Max(1, Data.Int(d, "level", 1)),
                MaxLevelReached = Math.Max(1, Data.Int(d, "maxLevel", 1)),
                ConsecutiveFails = Data.Int(d, "consecFails"),
                Music = Data.Bool(d, "music", true), NineVoice = Data.Bool(d, "nineVoice", true), Sfx = Data.Bool(d, "sfx", true),
                Haptics = Data.Bool(d, "haptics", true), LeftHanded = Data.Bool(d, "leftHanded"),
                DailyNotification = Data.Bool(d, "dailyNotif"), Notifications = Data.Bool(d, "notif", true), NotifAsked = Data.Bool(d, "notifAsked"), RotateLearned = Data.Bool(d, "rotLearned"), Language = Data.Str(d, "lang", "tr"),
                EasyMode = Data.Bool(d, "easy"), Lives = Data.Int(d, "lives", 5), LivesSinceUtc = Data.Long(d, "livesSince"), IntroSeen = Data.Bool(d, "intro"),
                NoAds = Data.Bool(d, "noAds"), NoAdsUntilMs = Data.Long(d, "noAdsUntil"),
                LastPurchaseMs = Data.Long(d, "lastPurchase"), LastInterstitialMs = Data.Long(d, "lastInter"),
                LevelsSinceInterstitial = Data.Int(d, "levelsSinceInter"), InterstitialCount = Data.Int(d, "interCount"), LastAdGate = Data.Int(d, "adGate"), UnlimitedLivesUntilMs = Data.Long(d, "livesInf"), LivesGiftGiven = Data.Bool(d, "livesGift", false), RankSeen = Data.Int(d, "rankSeen"),
                NoAdsOfferShown = Data.Bool(d, "noAdsOfferShown"),
                RewardedDay = Data.Str(d, "rewardedDay", ""), InstallDay = Data.Str(d, "installDay", ""), MetricOpenDay = Data.Str(d, "metricOpenDay", ""), RewardedToday = Data.Int(d, "rewardedToday"),
                LastRewardedMs = Data.Long(d, "lastRewarded"), SkipNextInterstitial = Data.Bool(d, "skipNextInter"), WeeklyChestWeek = Data.Str(d, "weeklyChest", ""), FirstSessionDone = Data.Bool(d, "firstSessionDone"),
                SpendMonth = Data.Str(d, "spendMonth", ""), SpendMonthUsdCents = Data.Int(d, "spendCents"),
                StarterOfferStartMs = Data.Long(d, "starterStart"), StarterBought = Data.Bool(d, "starterBought"),
                DailyStreak = Data.Int(d, "dailyStreak"), LastDailyDay = Data.Str(d, "lastDaily", ""),
                DailyChestDay = Data.Str(d, "chestDay", ""),
                RaceWeek = Data.Str(d, "raceWeek", ""), RaceFlags = Data.Int(d, "raceFlags"),
                RaceLastFlagMs = Data.Long(d, "raceLastFlag"), RaceNickname = Data.Str(d, "nick", ""),
                ScoreCache = d.TryGetValue("score", out var sc) ? sc as Dictionary<string, object> : null, ScoreClaimedWeek = Data.Str(d, "scoreClaimed", ""), NickAsked = Data.Bool(d, "nickAsked"),
                RankChaseNick = Data.Str(d, "chaseNick", ""), RankChaseAtMs = Data.Long(d, "chaseAt"), ReviewAskedMs = Data.Long(d, "reviewAsked"), ReviewAskCount = Data.Int(d, "reviewCount"), TutorialTracked = Data.Bool(d, "tutTracked"),
                RaceRewardClaimedWeek = Data.Str(d, "raceClaimed", ""),
                SeasonId = Data.Str(d, "season", ""), SeasonSpools = Data.Int(d, "spools"), PassBonusClaimed = Data.Int(d, "passBonus"), PassRound = Data.Int(d, "passRound"), PassRoundSeen = Data.Int(d, "passRoundSeen"), GoldPass = Data.Bool(d, "gold"),
            };
            foreach (var kv in Data.Dict(d, "attempts")) p.Attempts[int.Parse(kv.Key)] = Convert.ToInt32(kv.Value);
            foreach (var kv in Data.Dict(d, "grantedBySku")) p.GrantedCoinsBySku[kv.Key] = Convert.ToInt32(kv.Value);
            foreach (var kv in Data.Dict(d, "homeStyles")) p.HomeStyles[kv.Key] = (string)kv.Value;
            foreach (var kv in Data.Dict(d, "villageLv")) p.VillageLv[kv.Key] = Math.Max(0, Math.Min(2, Convert.ToInt32(kv.Value)));
            AddInts(p.FreeUndoGiftGiven, Data.List(d, "undoGift"));
            AddInts(p.PassClaimedFree, Data.List(d, "passFree"));
            AddInts(p.PassClaimedGold, Data.List(d, "passGold"));
            AddStrs(p.OwnedNonConsumables, Data.List(d, "owned"));
            AddStrs(p.ProcessedTransactions, Data.List(d, "tx"));
            AddStrs(p.DailyStamps, Data.List(d, "dailyStamps"));
            AddStrs(p.StreakBadges, Data.List(d, "badges"));
            AddStrs(p.HomeTasksDone, Data.List(d, "homeDone"));
            AddStrs(p.CoachSeen, Data.List(d, "coach"));
            AddStrs(p.DecorOwned, Data.List(d, "decorOwned"));
            AddStrs(p.RoomRewarded, Data.List(d, "roomRewarded"));
            AddStrs(p.AlbumRewarded, Data.List(d, "albumRewarded"));
            p.DecorVersion = Data.Int(d, "decorV");
            p.PerkCesmeDay = Data.Str(d, "perkCesme", ""); p.PerkFirinDay = Data.Str(d, "perkFirin", ""); p.FreeUndoDay = Data.Str(d, "freeUndo", ""); p.CalmOffered = Data.Bool(d, "calmOffered"); p.LivesSeen = Data.Int(d, "livesSeen", -1); p.NotifIgnored = Data.Int(d, "notifIgnored", 0); p.NotifAskCount = Data.Int(d, "notifAskN", 0); p.NotifAskDay = Data.Str(d, "notifAskDay", ""); p.NotifFires = Data.Str(d, "notifFires", ""); p.EventId = Data.Str(d, "evId", ""); p.EventTokens = Data.Int(d, "evTok", 0); p.EventClaimed = Data.Int(d, "evClaim", 0); p.EventDone = Data.Int(d, "evDone", 0); p.MasterMode = Data.Bool(d, "master") && !p.EasyMode;
            p.StyleAsked = Data.Bool(d, "styleAsked"); p.MasterOffered = Data.Bool(d, "masterOffered"); p.ThreeStarStreak = Data.Int(d, "star3Streak");
            p.FreeWeaveDay = Data.Str(d, "fwDay", ""); p.FreeWeaveToday = Data.Int(d, "fwToday"); p.FreeWeaveTotal = Data.Int(d, "fwTotal"); p.MetaGate = Data.Int(d, "metaGate", p.CurrentLevel >= 8 ? 1 : 2);   // alan yoksa: eski kayıt
            p.MillWins = Data.Int(d, "millWins");
            p.PerkMagaraDay = Data.Str(d, "perkMagara", ""); p.PerkBalonDay = Data.Str(d, "perkBalon", "");
            p.DoveWins = Data.Int(d, "doveWins"); p.LettersRead = Data.Int(d, "lettersRead"); p.StorySeen = Data.Int(d, "storySeen"); p.ColorBlind = Data.Bool(d, "cb"); p.ChestStreak = Data.Int(d, "chestStreak"); p.AgeChosen = Data.Bool(d, "ageChosen", p.Age == AgeBand.Adult);
            p.LoomIndex = Data.Int(d, "loomIdx"); p.LoomStage = Data.Int(d, "loomStage");
            var fbl = Data.Dict(d, "failsByLevel");
            if (fbl != null) foreach (var kv in fbl) if (int.TryParse(kv.Key, out var lid)) p.FailsByLevel[lid] = Data.Int(fbl, kv.Key);
            var cof = Data.List(d, "churnOffered");
            if (cof != null) foreach (var o in cof) p.ChurnOffered.Add(Convert.ToInt32(o));
            var stg = Data.Dict(d, "struggle");
            if (stg != null) foreach (var kv in stg) if (int.TryParse(kv.Key, out var sid)) p.StruggleByLevel[sid] = Data.Int(stg, kv.Key);
            var skl = Data.List(d, "skipped");
            if (skl != null) foreach (var o in skl) p.SkippedLevels.Add(Convert.ToInt32(o));
            p.BreatherLevel = Data.Int(d, "breather"); p.FastWins = Data.Int(d, "fastWins"); p.MasterNextOfferLevel = Data.Int(d, "masterNext");
            p.SkipDay = Data.Str(d, "skipDay", "");
            p.FreeHints = Data.Int(d, "freeHints");
            p.SeenPackVersion = Data.Int(d, "seenPack");
            var rvp = Data.Dict(d, "rvByPlace");
            if (rvp != null) foreach (var kv in rvp) p.RewardedByPlacement[kv.Key] = Data.Int(rvp, kv.Key);
            AddStrs(p.Cosmetics, Data.List(d, "cosmetics"));
            AddStrs(p.HousesIntroduced, Data.List(d, "housesIntro"));
            return p;
        }

        private static void AddInts(HashSet<int> set, List<object> l) { foreach (var o in l) set.Add(Convert.ToInt32(o)); }
        private static void AddStrs(HashSet<string> set, List<object> l) { foreach (var o in l) if (o is string s) set.Add(s); }

        /// <summary>
        /// Bulut çakışması (UAT SAVE-03): daha ileri bölümdeki kayıt seçilir; coin kaybolmasın diye
        /// coin, satın alınan kalıcı ürünler ve işlenmiş işlemler birleştirilir.
        /// </summary>
        public static PlayerProfile Merge(PlayerProfile a, PlayerProfile b)
        {
            var main = a.MaxLevelReached >= b.MaxLevelReached ? a : b;
            var other = ReferenceEquals(main, a) ? b : a;
            if (other.Wallet.Coins > main.Wallet.Coins)
                main.Wallet.AddCoins(other.Wallet.Coins - main.Wallet.Coins);
            foreach (var s in other.OwnedNonConsumables) main.OwnedNonConsumables.Add(s);
            foreach (var t in other.ProcessedTransactions) main.ProcessedTransactions.Add(t);
            main.NoAds |= other.NoAds;
            main.GoldPass |= other.GoldPass && other.SeasonId == main.SeasonId;
            // Coinle alınmış dekor varyantları cihazlar arasında kaybolmasın
            foreach (var k in other.DecorOwned) main.DecorOwned.Add(k);
            foreach (var k in other.RoomRewarded) main.RoomRewarded.Add(k);
            foreach (var k in other.AlbumRewarded) main.AlbumRewarded.Add(k);
            // Coinle geliştirilen köy yapıları da kaybolmasın (yüksek olan kalır)
            foreach (var kv in other.VillageLv)
                if (!main.VillageLv.TryGetValue(kv.Key, out var v) || kv.Value > v) main.VillageLv[kv.Key] = kv.Value;
            return main;
        }
    }

    /// <summary>Yaş kapısı (Spec 2 §5, Spec 3 8.2).</summary>
    public static class AgePolicy
    {
        public const int MinYear = 1950;

        public static AgeBand BandFor(int birthYear, DateTime today)
        {
            if (birthYear < MinYear || birthYear > today.Year) return AgeBand.Unknown;
            // Yalnızca yıl soruluyor: yaş = bu yıl − doğum yılı (gün bilinmediği için muhafazakâr: −1).
            int age = today.Year - birthYear - 1;
            if (age < 13) return AgeBand.Blocked;
            if (age < 18) return AgeBand.Teen;
            return AgeBand.Adult;
        }

        public static string AnalyticsBand(AgeBand b) =>
            b == AgeBand.Teen ? "13_17" : b == AgeBand.Adult ? "18p" : "blocked";
    }
}
