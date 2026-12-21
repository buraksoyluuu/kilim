using System.Collections.Generic;
using System;
using System.Collections;
using System.Linq;
using Kilim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Uygulama kökü. Boş bir sahnede Play'e basınca kendini kurar (sahne/prefab gerekmez).
    /// Akış: Açılış › Yaş › Rıza › (Öğretici) Ana. Spec 3 §1.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public static App I { get; private set; }

        // Yerel SDK geri çağrıları (ATT, UMP) arka iş parçacığında gelebilir: Unity/arayüz işi ana iş parçacığına taşınır.
        private static readonly System.Collections.Concurrent.ConcurrentQueue<Action> _mainQueue = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        /// <summary>İşi bir sonraki karede ana iş parçacığında çalıştırır (hangi iş parçacığından çağrılırsa çağrılsın).</summary>
        public static void Post(Action a) { if (a != null) _mainQueue.Enqueue(a); }
        private float _lastFrame;

        private void Update()
        {
            while (_mainQueue.TryDequeue(out var a))
            {
                try { a(); } catch (Exception e) { Debug.LogException(e); }
            }
            Metrics?.Tick();
            // Donma izi: 1,5 sn'den uzun kare (arka plandan dönüş hariç) hangi ekranda olduğuyla kaydedilir
            float now = Time.realtimeSinceStartup;
            float gap = now - _lastFrame;
            if (_lastFrame > 0 && gap > 1.5f && Application.isFocused)
            {
                string scr = Nav?.Current?.GetType().Name ?? "-";
                Debug.LogWarning($"[Kilim] takılma {gap:0.0} sn · {scr}");
                Analytics?.Track("hitch", ("sec", (int)gap), ("screen", scr));
            }
            _lastFrame = now;
        }

        public Meta Meta { get; private set; }
        public PlayerProfile Profile => Meta.Profile;
        public GameConfig Config { get; private set; }
        public TrustedClock Clock { get; private set; }
        public Levels Levels { get; private set; }
        public Navigator Nav { get; private set; }
        public Analytics Analytics { get; private set; }
        public Metrics Metrics { get; private set; }
        public IAdService Ads { get; private set; }
        public IIapService Iap { get; private set; }
        public IConsentService Consent { get; private set; }
        public ISaveStore Store { get; private set; }
        public Backend Backend { get; private set; }
        public ScoreService Score { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("Kilim.App");
            DontDestroyOnLoad(go);
            go.AddComponent<App>();
        }

        /// <summary>Bu oturum QA komutuyla (emülatör/CI) açıldı.</summary>
        public static bool QaSession;
        /// <summary>QA ("~ads"): gerçek reklam SDK'sı yerine test penceresi; ödüllü reklam akışları emülatörde uçtan uca sınanır.</summary>
        public static bool QaMockAds;

        private static bool? _emu;
        /// <summary>Android emülatörü mü (gerçek reklam gösterilmez).</summary>
        public static bool IsEmulator
        {
            get
            {
                if (_emu.HasValue) return _emu.Value;
                bool e = false;
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using var b = new AndroidJavaClass("android.os.Build");
                    string fp = (b.GetStatic<string>("FINGERPRINT") ?? "").ToLowerInvariant();
                    string hw = (b.GetStatic<string>("HARDWARE") ?? "").ToLowerInvariant();
                    string model = (b.GetStatic<string>("MODEL") ?? "").ToLowerInvariant();
                    e = fp.Contains("generic") || fp.Contains("emulator") || fp.Contains("sdk_gphone") || hw.Contains("goldfish")
                        || hw.Contains("ranchu") || model.Contains("emulator") || model.Contains("android sdk built for");
                }
                catch { }
#endif
                _emu = e;
                return e;
            }
        }

        private void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Audio.Init(gameObject);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            BuildCanvas();

            Config = GameConfig.Default;
            var remote = Resources.Load<TextAsset>("remote_config_default");
            if (remote != null) Config.Apply(remote.text);   // gerçek: Remote Config, 500 ms zaman aşımı
            Clock = new TrustedClock(new SystemClock());       // gerçek: sunucu zamanıyla Sync()
            Levels = new Levels();
            Levels.LoadAll();
            Store = new FileSaveStore();
            LoadProfile();
#if KILIM_QA && UNITY_ANDROID && !UNITY_EDITOR
            QaHook();
#endif
            Analytics = new Analytics(() => Meta?.Profile, new DebugAnalyticsSink());
            Metrics = new Metrics(this);
            Analytics.TrackedProps += (n, pr) => Metrics.FromEvent(n, pr);
            Analytics.SetAdPersonalization(() => _adsPersonalized);
#if KILIM_FIREBASE
            try { Analytics.AddSink(new FirebaseAnalyticsSink(() => Meta == null || Meta.Config.AnalyticsAnonymousOn)); }
            catch (Exception e) { Debug.LogWarning("[Firebase] kapalı: " + e); }
#endif
#if KILIM_META
            try { Analytics.AddSink(new MetaAnalyticsSink()); }
            catch (Exception e) { Debug.LogWarning("[Meta] kapalı: " + e); }
#endif
#if KILIM_ADMOB
            // Test reklamı: uzaktan ayar, emülatör ya da QA ile açılmış oturum (CI testleri gerçek reklam göstermesin: AdMob geçersiz trafik riski)
            AdMobAdService.TestMode = () => (Meta != null && Meta.Config.AdsTestMode) || IsEmulator || QaSession;
            if (QaMockAds) { var mock = new MockAdService(this); mock.Initialize(false, true); Ads = mock; }
            else Ads = new AdMobAdService();
            Consent = new UmpConsentService();
#else
            Ads = new MockAdService(this);
            Consent = new MockConsentService(this);
#endif
#if KILIM_UNITY_IAP
            Iap = new UnityIapService(new MockIapService(this), () => Meta != null && Meta.Config.IapTestStore);
#else
            Iap = new MockIapService(this);
#endif
            Iap.Initialize(OnDeferredPurchase);
            Ads.Paid += r => Analytics.Track("ad_impression", ("ad_format", r.Format), ("placement", r.Placement), ("ad_unit", r.AdUnit),
                ("ad_source", r.Network), ("value", r.Value), ("currency", r.Currency), ("precision", r.Precision));
            Backend = new Backend(this);
            Score = new ScoreService(this);
            ApplyLevelConfig();
            Backend.LoadCachedPacks();
            Levels.OnEndlessGenerated = (id, ms) => Analytics.Track("endless_level_generated", ("level", id), ("ms", (int)ms));
        }

        private void Start()
        {
            Analytics.Track("app_start", ("version", Application.version));
            Nav.Show(new SplashScreen());
            StartCoroutine(Backend.Startup());
            MusicThemes.Init(this);
            Metrics.Open();   // 10 bölümde bir değişen müzik temaları: liste ve sıradaki tema arkada iner
            Application.logMessageReceived += OnLog;
            Push.Init();
            Push.ClearDelivered();
            StartCoroutine(Push.ConsumeOpened(OnNotifSession));
        }

        /// <summary>Oturum başı: açılmayan bildirimleri say (frenleme); bildirimden gelindiyse ölç ve ilgili ekrana git.</summary>
        private void OnNotifSession(string data)
        {
            if (Profile == null || Clock == null) return;
            NotificationPlanner.OnSessionStart(Profile, Clock.UtcNow + Clock.LocalOffset, data != null);
            if (string.IsNullOrEmpty(data)) return;
            var parts = data.Split('|');
            var link = parts[0];
            Analytics.Track("notif_open", ("link", link), ("kind", parts.Length > 1 ? parts[1] : ""), ("variant", parts.Length > 2 ? parts[2] : ""));
            StartCoroutine(OpenWhenReady(link));
        }

        private System.Collections.IEnumerator OpenWhenReady(string link)
        {
            while (Nav.Current is SplashScreen || !(Profile.IntroSeen)) yield return null;
            switch (link)
            {
                case "daily": Nav.Show(new DailyScreen()); break;
                case "race": Nav.Show(new RaceScreen()); break;
                case "shop": Nav.Show(new ShopScreen()); break;
                case "loom": if (Loom.Unlocked(Profile)) Nav.Show(new LoomScreen()); else GoHome(); break;
                case "event": if (NarEvent.Phase(Config.Event, Profile, Clock.UtcNow) != EventPhase.Off) Nav.Show(new NarEventScreen()); else GoHome(); break;
                default: GoHome(); break;
            }
        }

        /// <summary>
        /// Bildirim izni: kazanılan bölümden sonra önce oyunun kendi sorusu ("Nine seni çağırsın mı?").
        /// Evet › sistem penceresi (daha önce sistemde reddettiyse ayarlar açılır). Şimdi değil › birkaç gün sonra tekrar, en çok 3 kez.
        /// </summary>
        /// <summary>
        /// İlk soru için doğru an (17.12): ilk oda bittiğinde (oyuncu emeğinin karşılığını gördü, "Nine haber versin" anlamlı)
        /// ya da 10. bölümü geçtiğinde. Eskiden ilk galibiyetten sonraki ilk ana ekranda, sandık ve rehber balonlarının
        /// arasında soruluyordu. Tekrar soruları (birkaç gün sonra) eskisi gibi.
        /// </summary>
        private bool NotifMomentReady() =>
            Profile.NotifAskCount > 0 || Profile.CurrentLevel > 10 || (Home.Houses.Count > 0 && Home.DoneInArea(Profile, Home.Houses[0], 0) >= 4);

        public void MaybeAskNotifications(bool afterRoom = false)
        {
            if (!Profile.Notifications || Push.Permitted) return;
            var c = Config.Notif;
            var today = Clock.LocalDate().ToString("yyyy-MM-dd");
            if (!NotificationPlanner.ShouldAsk(Profile, c, today)) return;
            if (!NotifMomentReady()) return;
            DelayGlobal(0.8f, () =>
            {
                if (Nav.HasModal || Coach.Running) return;   // başka pencere açıksa bu sefer sorma (sayaç artmaz)
                // hikâye/tanıtım ya da oyun ekranının üstüne binmesin; ana ekranda (ve oda bitince ev ekranında) sorulur
                if (!(Nav.Current is HomeScreen) && !(afterRoom && Nav.Current is DecorScreen)) return;
                if (!afterRoom && HomePopupRecently) return;
                Profile.NotifAskCount++;
                Profile.NotifAskDay = today;
                Profile.NotifAsked = true;
                Save();
                int n = Profile.NotifAskCount;
                Analytics.Track("notif_preprompt", ("n", n));
                Nav.Confirm("Nine seni çağırsın mı?",
                    "Kilimin yarım kalınca, canların dolunca ve günün deseni hazır olunca Nine haber versin. Günde en fazla 3 kez, gece hiç.",
                    "Evet, çağırsın", () =>
                    {
                        Analytics.Track("notif_preprompt_yes", ("n", n));
                        if (Push.Denied) { Push.OpenSettings(); return; }   // sistem bir daha sormaz: ayarlardan açılır
                        StartCoroutine(Push.RequestPermission(ok =>
                        {
                            Analytics.Track("notif_permission", ("granted", ok ? "1" : "0"), ("n", n));
                            if (ok) Push.Reschedule(Meta);   // plan hemen kurulsun (arka plana geçişi beklemesin)
                        }));
                    },
                    "Şimdi değil", () => Analytics.Track("notif_preprompt_no", ("n", n)));
            });
        }

        /// <summary>Bulut kaydı yereldekinden ilerideyse profil değiştirilir; açık ekran yeniden kurulur.</summary>
        public void ReplaceProfile(PlayerProfile p)
        {
            p.FirstSessionDone = Profile.FirstSessionDone;
            Meta = new Meta(p, Config, Clock);
            ApplySettings();
            Save();
            if (Nav.Current is HomeScreen) GoHome();
        }

#if KILIM_QA && UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>
        /// Yalnız test APK'sında (Play'e giden AAB'de derlenmez): emülatör testi "adb shell am start ... --es qa konak"
        /// ile ileri bir oyun durumuna atlar. early = 12. bölüm (tezgâh yeni açık); konak = ilk 4 ev bitti + 60 ilmek; koy = köy de bitti.
        /// </summary>
        private void QaHook()
        {
            try
            {
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = act.Call<AndroidJavaObject>("getIntent");
                var qa = intent.Call<string>("getStringExtra", "qa");
                if (string.IsNullOrEmpty(qa)) return;
                QaSession = true;
                var p = Meta.Profile;
                // "~coach": rehber balonları açık kalsın · "~ads": test reklam penceresi (ödüllü reklam akışları emülatörde sınanır)
                // "~inf": 30 dk sınırsız can (ana ekran rehberinin "Canların" adımı sınaması)
                bool qCoach = qa.Contains("~coach"), qAds = qa.Contains("~ads"), qInf = qa.Contains("~inf");
                // "~nv": Nine'nin sesi beklemesiz, açılış selamı yok (her anın sözü sınanır) · "~nvoff": uzaktan kapalı gibi
                if (qa.Contains("~nvoff")) NineVoice.QaOff = true; else if (qa.Contains("~nv")) NineVoice.QaNoWait = true;
                qa = qa.Replace("~coach", "").Replace("~ads", "").Replace("~inf", "").Replace("~nvoff", "").Replace("~nv", "");
                if (qa.StartsWith("fresh:"))   // fresh:<bölüm> › yeni oyuncu akışı (yaş/rıza/rehber açık): bölüm açılır ve çözülür
                {
                    int flv = int.Parse(qa.Substring(6));
                    intent.Call("removeExtra", "qa");
                    p.CurrentLevel = System.Math.Max(p.CurrentLevel, flv); Save();
                    Delay(5f, () => StartLevel(flv));
                    Delay(11f, () => { if (Nav.Current is GameScreen gs) gs.QaFill(99); });
                    return;
                }
                // "<durum>|cap:<ad>:<atla_sn>:<süre_sn>": kare kare 60 fps kayıt (tanıtım videosu), bitince uygulama kapanır
                int cp = qa.IndexOf("|cap:");
                if (cp > 0)
                {
                    var cparts = qa.Substring(cp + 5).Split(':'); qa = qa.Substring(0, cp);
                    QaCapture.Begin(cparts[0], float.Parse(cparts[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(cparts[2], System.Globalization.CultureInfo.InvariantCulture));
                }
                // "<durum>@tr" / "@en": mağaza görüntüleri için dil
                int at = qa.IndexOf('@');
                if (at > 0) { var lg = qa.Substring(at + 1); qa = qa.Substring(0, at); p.Language = lg; Loc.Set(lg); }
                Audio.QaLog = true; Coach.Suppress = !qCoach;
                // "<durum>#<ekran>": durum kurulduktan sonra o ekranı aç (görsel denetim)
                int hs = qa.IndexOf('#');
                if (hs > 0)
                {
                    var scr = qa.Substring(hs + 1); qa = qa.Substring(0, hs);
                    Delay(7f, () =>
                    {
                        switch (scr)
                        {
                            case "shop": Nav.Show(new ShopScreen()); break;
                            case "settings": Nav.Show(new SettingsScreen()); break;
                            case "daily": Nav.Show(new DailyScreen()); break;
                            case "loom": Nav.Show(new LoomScreen()); break;
                            case "decor": Nav.Show(new DecorScreen()); break;
                            case "race": Nav.Show(new RaceScreen()); break;
                            case "pass": Nav.Show(new PassScreen()); break;
                            case "lead": Nav.Show(new LeaderboardScreen()); break;
                            case "event": Nav.Show(new NarEventScreen()); break;
                        }
                    });
                }
                // early = yeni oyuncunun 12. bölümü (tezgâh yeni açıldı, etkinlikler kilitli); ev ilerlemesi yok.
                bool early = qa == "early";
                // kap = köy bitti, Kapadokya yeni açık (+ coin: yapı geliştirme); kapdone = Kapadokya da bitti (canlı sahneler)
                int vi = Home.Houses.IndexOf(Village.House);
                int houses = early ? 0 : qa == "koy" ? vi + 1 : qa == "kap" ? vi + 1 : qa == "kapdone" ? Home.Houses.Count : 4;
                foreach (var h in Home.Houses.Take(houses)) foreach (var t in h.Tasks) p.HomeTasksDone.Add(t.Id);
                if (qa == "koy") { foreach (var t in Village.House.Tasks.Take(4)) p.HomeTasksDone.Remove(t.Id); }
                if (qa == "kap" || qa == "kapdone") { p.Wallet.AddCoins(45000); p.VillageLv[Village.Cesme] = 1; }
                if (qa == "nar")
                {
                    // Etkinliği bugün açık say: 4. gün, 40 tane (ilk 3 ödül alınabilir), ilk Kış Deseni oynanmış
                    var now = Clock.UtcNow;
                    Config.Event.StartUtc = now.AddDays(-3.5); Config.Event.EndUtc = now.AddDays(6.5);
                    NarEvent.Ensure(Config.Event, p); p.EventTokens = 40; p.EventDone = 1;
                }
                if (qa != "early")
                {
                    // ileri durum testleri yaş/izin/tanıtım/rehber ekranlarına takılmasın (bunlar ayrı adımlarda sınanır)
                    p.BirthYear = 1990; p.Age = AgeBand.Adult; p.ConsentDone = true; p.StyleAsked = true; p.MasterOffered = true; p.FirstSessionDone = true;
                    foreach (var c in new[] { "home_basic", "loom_intro" }) p.CoachSeen.Add(c);
                    foreach (var h in Home.Houses) if (!(qa == "kap" && h.Id == Cappadocia.HouseId)) p.HousesIntroduced.Add(h.Id);   // kap: Kapadokya karşılaması görünsün
                }
                p.Wallet.AddIlmek(early ? 10 : 60);
                p.CurrentLevel = System.Math.Max(p.CurrentLevel, early ? Loom.OpenFromLevel : qa == "kap" || qa == "kapdone" ? 210 : 150);
                p.IntroSeen = true;     // tanıtım ayrı adımda sınanır; atlanan durumda ana ekranı kapatmasın
                p.MaxLevelReached = System.Math.Max(p.MaxLevelReached, p.CurrentLevel);
                Save();
                intent.Call("removeExtra", "qa");
                if (qAds) QaMockAds = true;   // servisler bu kancadan sonra kurulur: bayrak orada okunur
                if (qa.StartsWith("homecoach"))   // homecoach[:t0] › ana ekran rehberi sıfırlanır (t0: evde hiç iş yapılmamış)
                {
                    foreach (var k in new[] { "home_basic", "home_lives", "home_house" }) p.CoachSeen.Remove(k);
                    if (qa.Contains(":t0")) p.HomeTasksDone.Clear();
                    Save();
                    Delay(4f, GoHome);   // ana ekran sıfırlamadan önce kurulmuş olabilir: yeniden aç ki rehber başlasın
                }
                if (qInf) { Meta.Lives.GrantUnlimited(System.TimeSpan.FromMinutes(30)); Save(); }
                if (qa == "winshot") Delay(6f, () => QaWinShot(false));
                if (qa == "winilmek") Delay(6f, () => QaWinShot(true));   // kazanç ekranı, sıradaki işe tam 1 ilmek kala ("+1 ilmek" reklamı)
                if (qa == "styleask") { p.StyleAsked = false; Save(); Delay(7f, () => ChoosePlayStyle("first_ask", null)); }   // ilk tarz sorusu (iki seçenek)
                if (qa.StartsWith("coinshort:")) { int miss = int.Parse(qa.Substring(10)); Delay(7f, () => CoinPacks.Show(this, miss, null)); }   // coin yetmiyor penceresi
                if (qa.StartsWith("stuck:"))   // stuck:<bölüm>[:m][:u<n>][:c<coin>][:s<tohum>][:nob] › renge bakmadan oynanır, kayıp kartı açılır
                {
                    var sp = qa.Substring(6).Split(':');
                    int slv = int.Parse(sp[0]), seed = 7;
                    p.CalmOffered = true;
                    foreach (var f in sp.Skip(1))
                    {
                        if (f == "m") p.MasterMode = true;
                        else if (f == "nob") { foreach (var b in new[] { Booster.Undo, Booster.Swap, Booster.SingleStitch }) while (p.Wallet.TryConsumeBooster(b)) { } }
                        else if (f.StartsWith("u")) { while (p.Wallet.TryConsumeBooster(Booster.Undo)) { } int n = int.Parse(f.Substring(1)); if (n > 0) p.Wallet.AddBooster(Booster.Undo, n); }
                        else if (f.StartsWith("c")) { p.Wallet.TrySpend(p.Wallet.Coins); p.Wallet.AddCoins(int.Parse(f.Substring(1))); }
                        else if (f.StartsWith("s")) seed = int.Parse(f.Substring(1));
                    }
                    Save();
                    Delay(6f, () => StartLevel(slv));
                    Delay(12f, () => { if (Nav.Current is GameScreen gs) gs.QaStuck(seed); });
                    // ":follow" › kayıp kartı açıldıktan sonra Nine'nin planı uygulanır ve hamleler sırayla oynanır
                    if (sp.Contains("follow")) Delay(18f, () => { if (Nav.Current is GameScreen gs) gs.QaGuideFollow(); });
                }
                if (qa == "share") Delay(8f, () => StartCoroutine(KilimShare.ShareScreen("Kilim QA", ok => Debug.Log("[share] ok=" + ok))));
                if (qa == "chest") { p.DailyChestDay = System.DateTime.Parse(Meta.Daily.Today).AddDays(-1).ToString("yyyy-MM-dd"); p.ChestStreak = 3; Save(); Delay(7f, () => NineChest.Show(this, null)); }   // kazanç ekranı (coin dökümü) sınaması
                if (qa.StartsWith("decor:"))   // decor:<ev>:<alan>:<stil> › o odanın tüm eşyaları o stilde, oda ekranı açık
                {
                    var parts = qa.Split(':');
                    int hi = int.Parse(parts[1]), ai = int.Parse(parts[2]), si = int.Parse(parts[3]);
                    var qh = Home.Houses[System.Math.Min(hi, Home.Houses.Count - 1)];
                    foreach (var t in qh.Tasks.Skip(ai * 4).Take(4)) { p.DecorOwned.Add(Decor.Key(t, si)); p.HomeStyles[t.Id] = Decor.Variants(t)[si]; }
                    Save();
                    Delay(6f, () => RoomAssets.EnsureHouse(this, qh, ok => Nav.Show(new DecorScreen(qh, ai))));
                }
                if (qa.StartsWith("play:"))   // play:<bölüm> › o bölüm doğrudan açılır (mağaza görüntüsü)
                {
                    var pp = qa.Substring(5).Split(':');
                    int lv = int.Parse(pp[0]), fill = pp.Length > 1 ? int.Parse(pp[1]) : 0;
                    p.CurrentLevel = System.Math.Max(p.CurrentLevel, lv); Save();
                    Coach.Suppress = true;
                    Delay(6f, () => StartLevel(lv));
                    if (fill > 0) Delay(12f, () => { if (Nav.Current is GameScreen gs) gs.QaFill(fill); });
                    if (pp.Length > 2 && pp[2] == "demo") QaAutoDemo = true;   // play:<bölüm>:<dolu>:demo › kalan hamleler kendiliğinden
                    if (pp.Length > 2 && pp[2] == "nob")   // play:<bölüm>:<dolu>:nob › Geri Al ve Yama sıfır (zor bölüm teklifi sınaması)
                    {
                        while (p.Wallet.TryConsumeBooster(Booster.Undo)) { }
                        while (p.Wallet.TryConsumeBooster(Booster.SingleStitch)) { }
                        Save();
                    }
                }
                if (qa == "map") Delay(6f, () => Nav.Show(new LevelMapScreen()));
                if (qa == "notif")   // bildirim uçtan uca: izin › deneme bildirimi (6 sn) › plan kurulur
                    Delay(4f, () => StartCoroutine(Push.RequestPermission(ok => { Push.Reschedule(Meta); Push.Test(6); Debug.Log("[notif] permitted=" + Push.Permitted + " plan=" + NotificationPlanner.Plan(Meta).Count); })));
                if (qa == "autodemo") QaAutoDemo = true;   // açılan her bölüm kendiliğinden oynanır (günlük akış videosu)
                if (qa == "dailyflow")   // ana ekran › Günün Deseni › kendiliğinden çözüm › kazanç › seri sayacı
                {
                    QaAutoDemo = true;
                    Delay(9f, () => Nav.Show(new DailyScreen()));
                    Delay(13f, StartDaily);
                    bool shown = false;
                    void Watch()
                    {
                        if (shown) return;
                        if (Nav.Current is WinScreen) { shown = true; DelayGlobal(4.5f, () => { Nav.CloseAllModals(); Nav.Show(new DailyScreen()); }); return; }
                        DelayGlobal(1f, Watch);
                    }
                    DelayGlobal(15f, Watch);
                }
                if (qa.StartsWith("repair:"))   // repair:<ev>:<alan>[:lv<n>] › alan tozlu hâline döner, 4 görev sırayla yapılır
                {
                    var parts = qa.Split(':');
                    int hi = int.Parse(parts[1]), ai = int.Parse(parts[2]);
                    // lv<n>: oyuncu n. bölümde sayılır (ilk oda bitince sorulan bildirim sorusu: 10. bölümden önce yalnız orada çıkar)
                    if (parts.Length > 3 && parts[3].StartsWith("lv")) { p.CurrentLevel = int.Parse(parts[3].Substring(2)); p.MaxLevelReached = p.CurrentLevel; }
                    var qh = Home.Houses[System.Math.Min(hi, Home.Houses.Count - 1)];
                    for (int k = 0; k < hi; k++) foreach (var t in Home.Houses[k].Tasks) p.HomeTasksDone.Add(t.Id);
                    foreach (var t in qh.Tasks.Skip(ai * 4)) p.HomeTasksDone.Remove(t.Id);
                    foreach (var t in qh.Tasks.Take(ai * 4)) p.HomeTasksDone.Add(t.Id);
                    p.HousesIntroduced.Add(qh.Id);
                    if (hi >= Home.Houses.Count - 1) p.CurrentLevel = System.Math.Max(p.CurrentLevel, 210);
                    p.Wallet.AddIlmek(200);
                    Save();
                    Delay(6f, () => RoomAssets.EnsureHouse(this, qh, ok => { var ds = new DecorScreen(qh, ai); Nav.Show(ds); ds.QaRepairAll(); }));
                }
                if (qa == "loomdemo") { p.Wallet.AddIlmek(200); Save(); Delay(6f, () => { var ls = new LoomScreen(); Nav.Show(ls); ls.QaWeaveAll(); }); }
                if (qa == "loomlow") { p.Wallet.TrySpendIlmek(p.Wallet.Ilmek - 1); Save(); Delay(6f, () => Nav.Show(new LoomScreen())); }
                if (qa.StartsWith("room3d"))   // gerçek 3B oda modeli: room3d / room3d:<ev>:<alan>
                {
                    Config.Room3DOn = true;
                    var parts = qa.Split(':');
                    int hi = parts.Length > 1 && int.TryParse(parts[1], out var h1) ? h1 : 0, ai = parts.Length > 2 && int.TryParse(parts[2], out var a1) ? a1 : 0;
                    var qh = Home.Houses[System.Math.Min(hi, Home.Houses.Count - 1)];
                    Delay(6f, () => RoomAssets.EnsureHouse(this, qh, ok => { Debug.Log("[Kilim][QA] room3d ev hazır: " + ok); Room3DModal.Show(this, qh, ai); }));
                }
                Debug.Log("[Kilim][QA] durum: " + qa);
            }
            catch (Exception e) { Debug.LogWarning("[Kilim][QA] " + e.Message); }
        }
#endif

#if KILIM_QA || UNITY_EDITOR
        /// <summary>QA: zorlu bir bölümü çözümüyle bitirip kazanç ekranını açar (coin dökümü, rozetler).</summary>
        private void QaWinShot(bool oneIlmekShort)
        {
            LevelData lv = null;
            for (int id = Profile.CurrentLevel; id < Profile.CurrentLevel + 60 && lv == null; id++)
            {
                var c = Levels.Get(id);
                if (c != null && (c.Tier == LevelTier.Boss || c.Tier == LevelTier.Hard) && c.Solution != null) lv = c;
            }
            if (lv == null) return;
            Profile.MasterMode = false;
            var run = Meta.StartLevel(lv);
            var s = run.Session;
            foreach (var step in lv.Solution)
            {
                int slot = -1;
                for (int i = 0; i < s.Tray.Count; i++) if (s.Tray[i] != null && s.Tray[i].QueueIndex == step.QueueIndex) slot = i;
                if (slot < 0) break;
                var target = Shape.From(step.Cells);
                for (int i = 0; i < 4 && !s.Tray[slot].Shape.Equals(target); i++) s.Rotate(slot);
                int r0 = int.MaxValue, c0 = int.MaxValue;
                foreach (var c in step.Cells) { r0 = System.Math.Min(r0, c.Row); c0 = System.Math.Min(c0, c.Col); }
                s.Place(slot, new Cell(r0, c0));
            }
            if (s.State != SessionState.Won) { Debug.LogWarning("[Kilim][QA] winshot çözülemedi"); return; }
            var report = Meta.CompleteWin(run);
            if (oneIlmekShort)
            {
                var g = Goals.Next(Profile);
                if (g != null)
                {
                    int want = g.Cost - 1, have = Profile.Wallet.Ilmek;
                    if (have > want) Profile.Wallet.TrySpendIlmek(have - want); else if (have < want) Profile.Wallet.AddIlmek(want - have);
                    report.Goal = Goals.Next(Profile);
                    report.TaskAffordable = false;
                }
            }
            Debug.Log($"[Kilim][QA] winshot L{lv.Id} {lv.Tier} coins={report.Coins} base={report.BaseCoins} tier={report.TierBonusCoins} cap={report.CappedCoins}");
            Nav.Show(new WinScreen(run, report));
        }
#endif

        private void LoadProfile()
        {
            var json = Store.Load();
            var profile = json != null ? PlayerProfile.FromJson(json) : null;
            if (json != null && profile == null) Debug.LogError("[Kilim] Kayıt bozuk; yeni profil başlatıldı");
            if (profile != null) profile.FirstSessionDone = true; // ikinci açılıştan itibaren (ilk oturumda tam ekran reklam yok)
            if (profile == null) profile = new PlayerProfile { Language = Loc.SystemDefault() };
            Meta = new Meta(profile, Config, Clock);
            ApplySettings();
        }

        public void Save()
        {
            Store.Save(Profile.ToJson());
            Backend?.CloudSave();
        }

        public void ApplySettings()
        {
            Audio.Sfx = Profile.Sfx;
            Audio.Haptics = Profile.Haptics;
            Audio.SetMusic(Profile.Music);
            NineVoice.On = Profile.NineVoice;
            Loc.Set(Profile.Language);
            Theme.ColorBlind = Profile.ColorBlind;
        }

        // Sistem satın alma penceresi açılınca uygulama odağı kaybeder: bekleme katmanını kaldır.
        private void OnApplicationFocus(bool focused) { if (!focused && Nav != null) Nav.Busy(false); }

        private void OnApplicationPause(bool paused)
        {
            _lastFrame = 0;   // arka plandan dönüş takılma sayılmasın
            if (paused && Meta != null) { Push.Reschedule(Meta); Save(); Backend?.CloudSave(force: true); Metrics?.Flush(); }
            if (!paused && Meta != null) Metrics?.Open();
            else if (!paused) { Push.ClearDelivered(); StartCoroutine(Push.ConsumeOpened(OnNotifSession)); }
            if (!paused && Backend != null && Backend.Online) StartCoroutine(Backend.SyncRefunds());
        }

        private void OnApplicationQuit() { if (Meta != null) { Profile.FirstSessionDone = true; Push.Reschedule(Meta); Save(); Backend?.CloudSave(force: true); } }

        // ---------------------------------------------------------------
        // Kanvas
        // ---------------------------------------------------------------

        /// <summary>UI kamerası (kalite ≥1); Overlay modunda null. Ekran›UI dönüşümlerinde kullanılır.</summary>
        public Camera UiCamera { get; private set; }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            // UI kamerası: post-processing (bloom, tonlama, vinyet, grenli film) için kanvas kameraya bağlanır.
            // Kalite 0'da (zayıf cihaz) eskisi gibi Overlay.
            if (Mats.Quality >= 1)
            {
                var camGo = new GameObject("UiCamera", typeof(Camera));
                camGo.transform.SetParent(transform, false);
                camGo.transform.position = new Vector3(0, 0, -100);
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Theme.Bg;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 1000f;
                cam.depth = 10;
                cam.allowMSAA = false;
                foreach (var other in Camera.allCameras) if (other != cam) other.enabled = false; // sahnedeki boş Main Camera
                camGo.AddComponent<PostFx>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 100f;
                UiCamera = cam;
            }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0f;
            canvasGo.AddComponent<ScreenFit>(); // geniş/kısa ekranlarda (tablet, katlanabilir) yüksekliğe göre ölçekler

            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }

            var bg = Ui.Panel(canvasGo.transform, "Background", Color.white);
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = Art.Pattern;
            bgImg.type = Image.Type.Tiled;
            if (Mats.Background != null && bgImg.sprite != null) { bgImg.type = Image.Type.Simple; bgImg.material = Mats.Background; }
            if (bgImg.sprite == null) bgImg.color = Theme.Bg;
            // Işık: üstte sıcak parıltı, kenarlarda yumuşak kararma (düz kâğıt görünümünü kırar).
            var vig = Ui.Panel(canvasGo.transform, "Vignette", Color.white);
            var vigImg = vig.GetComponent<Image>();
            vigImg.sprite = Art.Vignette;
            vigImg.raycastTarget = false;
            if (vigImg.sprite == null) vig.gameObject.SetActive(false);
            // Krem zemini biraz sıcak ve tok: lacivert çerçeveyle aradaki ton farkı yumuşasın (soluk/parlak kâğıt görünmesin)
            var warm = Ui.Panel(canvasGo.transform, "Warm", new Color(0.82f, 0.62f, 0.36f, 0.12f));
            warm.GetComponent<Image>().raycastTarget = false;
            // Marka zemini: simgenin mavisi + çok silik kilim deseni (krem zeminin ve ışığın üstünde, ekranların altında)
            var brand = Ui.Panel(canvasGo.transform, "BrandBackdrop", BrandUi.Blue);
            brand.GetComponent<Image>().raycastTarget = false;
            if (Art.Pattern != null)
            {
                var pat = Ui.Rect(brand.transform, "Pattern").Stretch().gameObject.AddComponent<Image>();
                pat.sprite = Art.Pattern; pat.type = Image.Type.Tiled; pat.color = new Color(1f, 1f, 1f, 0.05f); pat.raycastTarget = false;
            }
            _brandBackdrop = brand.gameObject;
            _brandBackdrop.SetActive(false);
            var safe = Ui.Rect(canvasGo.transform, "SafeArea").Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            Nav = new Navigator(this, safe, (RectTransform)canvasGo.transform);
            var fxLayer = Ui.Rect(canvasGo.transform, "Fx").Stretch();   // en üstte: parçacıklar modal/toast üstünde de görünür
            Particles.Init(fxLayer);
            Juice.Init(Nav.ScreenLayer);
            brand.SetAsFirstSibling();
            warm.SetAsFirstSibling();
            vig.SetAsFirstSibling();
            bg.SetAsFirstSibling();
        }

        /// <summary>QA: açılan bölüm kendiliğinden oynanır (tanıtım videoları).</summary>
        public static bool QaAutoDemo;

        private GameObject _brandBackdrop;
        private bool _brandOn;

        /// <summary>Marka ekranlarında (açılış, yaş, rıza) mavi zemin; diğerlerinde krem dünya.</summary>
        public void SetBrandBackdrop(bool on)
        {
            on = true;   // tek zemin kuralı: her ekran gece mavisi (krem dünya kaldırıldı)
            if (_brandBackdrop == null || _brandOn == on) return;
            _brandOn = on;
            _brandBackdrop.SetActive(on);
        }

        // ---------------------------------------------------------------
        // Yardımcılar
        // ---------------------------------------------------------------

        /// <summary>
        /// Ekrana bağlı gecikmeli iş: çağrıldığı andaki ekran kapandıysa (kullanıcı başka ekrana geçtiyse) çalışmaz.
        /// Kök neden düzeltmesi: ipucu/hayalet/koç gibi işler silinmiş tahtaya dokunup çökme raporu üretiyordu.
        /// Ekrandan bağımsız işler (reklam yükleme, mağaza teslimi) için DelayGlobal.
        /// </summary>
        public void Delay(float seconds, Action a)
        {
            var owner = Nav?.Current;
            StartCoroutine(DelayCo(seconds, a, owner));
        }

        public void DelayGlobal(float seconds, Action a) => StartCoroutine(DelayCo(seconds, a, null));

        private static IEnumerator DelayCo(float s, Action a, UiScreen owner)
        {
            if (Tm.Capture) { float t = 0; while (t < s) { yield return null; t += Tm.Dt; } }
            else yield return new WaitForSecondsRealtime(s);
            if (owner != null && owner.Closed) yield break;
            try { a?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }   // bir gecikmeli iş hata verirse oyun akışı sürsün (rapor yine gider)
        }

        private bool _adsPersonalized;

        /// <summary>Rıza tamamlanınca SDK'ları başlatır (UAT PRV-02: rızadan önce başlamaz).</summary>
        public void InitSdksAfterConsent(bool umpPersonalized)
        {
            bool personalized = AdPolicy.PersonalizedAdsAllowed(Profile, umpPersonalized);
            _adsPersonalized = personalized && Profile.Age == AgeBand.Adult;
            Ads.Initialize(personalized, Profile.Age != AgeBand.Adult);
            Analytics.RefreshConsent();
        }

        // Çökme raporu: oturum başına en çok 5 farklı hata, aynı mesaj bir kez.
        private readonly HashSet<string> _reported = new HashSet<string>();
        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Assert) return;
            if (_reported.Count >= 5 || !_reported.Add(message)) return;
            var scene = Nav?.Current != null ? Nav.Current.GetType().Name : "";
            StartCoroutine(Backend.ReportCrash(message, stack, scene));
        }

        // ---------------------------------------------------------------------------------------------
        // Para akışı: coin ve ilmek bakiyesindeki her değişim tek yerden kaydedilir (Firebase standart olayları
        // earn_virtual_currency / spend_virtual_currency). Neden = değişimden sonra aynı karede gönderilen ilk olay
        // (booster_used, decor_purchased, level_end…); yoksa o an açık olan ekran.
        // ---------------------------------------------------------------------------------------------
        private PlayerProfile _econProfile;
        private int _econCoins, _econIlmek, _econFrame = -1;
        private bool _econAwait, _econHooked, _econEmitting;
        private string _econReason, _econLast;

        private void LateUpdate()
        {
            if (Meta == null || Analytics == null) return;
            var p = Profile;
            if (!_econHooked) { _econHooked = true; Analytics.Tracked += n => { if (_econEmitting) return; if (_econAwait && _econReason == null) _econReason = n; _econLast = n; _econFrame = Time.frameCount; }; }
            if (p != _econProfile)
            {
                // Yeni/yüklenen profil (ilk açılış, buluttan geri yükleme, sıfırlama): fark kazanç sayılmaz
                _econProfile = p; _econCoins = p.Wallet.Coins; _econIlmek = p.Wallet.Ilmek; _econAwait = false; _econReason = null;
                p.Wallet.Changed += () => { if (!_econAwait) { _econAwait = true; _econReason = null; } };
                return;
            }
            int dc = p.Wallet.Coins - _econCoins, di = p.Wallet.Ilmek - _econIlmek;
            if (dc == 0 && di == 0) { _econAwait = false; return; }
            string why = _econReason ?? (_econFrame == Time.frameCount ? _econLast : null) ?? (Nav?.Current != null ? Nav.Current.GetType().Name : "unknown");
            _econCoins = p.Wallet.Coins; _econIlmek = p.Wallet.Ilmek; _econAwait = false; _econReason = null;
            _econEmitting = true;
            try
            {
                if (dc != 0) Analytics.Track(dc > 0 ? "earn_virtual_currency" : "spend_virtual_currency", ("virtual_currency_name", "coin"), ("value", System.Math.Abs(dc)), ("item_name", why), ("balance", p.Wallet.Coins), ("level", p.CurrentLevel));
                if (di != 0) Analytics.Track(di > 0 ? "earn_virtual_currency" : "spend_virtual_currency", ("virtual_currency_name", "ilmek"), ("value", System.Math.Abs(di)), ("item_name", why), ("balance", p.Wallet.Ilmek), ("level", p.CurrentLevel));
            }
            finally { _econEmitting = false; }
        }

        public void GoHome()
        {
            // Tanıtım hikâyesi ilk bölümden sonra, ana ekrana ilk gelişte (önce: ilk bölümden önce 4 sayfa)
            if (!Profile.IntroSeen && Profile.ConsentDone) { Nav.Show(new IntroScreen(GoHome)); return; }
            Nav.Show(new HomeScreen());
        }

        /// <summary>
        /// Ana ekran kurulduktan kısa süre sonra (HomeScreen.Build çağırır): tarz sorusu / Usta teklifi, yoksa iOS izin
        /// penceresi. Ana ekran ilk saniyede yeniden kurulabildiği için (oda görselleri inince) ekrana bağlı gecikme
        /// iptal oluyordu; bu yüzden genel gecikme + içeride durum kontrolü.
        /// </summary>
        // ------------------------------------------------------------ güncelleme (zorunlu / isteğe bağlı)

        /// <summary>CI build numarası (BuildScript yazar). Bilinmiyorsa 0: hiçbir güncelleme sorulmaz.</summary>
        public static int BuildNumber
        {
            get
            {
                if (_buildNumber < 0)
                {
                    var t = Resources.Load<TextAsset>("build_info");
                    _buildNumber = t != null && int.TryParse(t.text.Trim(), out var n) ? n : 0;
                }
                return _buildNumber;
            }
        }
        private static int _buildNumber = -1;
        private bool _softUpdatePending, _forceShown;
        private const string SoftUpdateDayKey = "soft_update_day";

        private bool IsIos => Application.platform == RuntimePlatform.IPhonePlayer;
        private string StoreUrl => IsIos ? Config.StoreUrlIos : Config.StoreUrlAndroid;

        /// <summary>Sunucu config'i geldikten sonra çağrılır. Zorunluysa kapatılamayan kilit; isteğe bağlıysa ana ekranda günde bir pencere.</summary>
        public void CheckUpdate()
        {
            var need = AppUpdate.Decide(BuildNumber, Config, IsIos);
            if (need == UpdateNeed.Force) ShowForceUpdate();
            else if (need == UpdateNeed.Soft) _softUpdatePending = true;
        }

        private void ShowForceUpdate()
        {
            if (_forceShown) return;
            _forceShown = true;
            Analytics.Track("update_prompt", ("kind", "force"), ("build", BuildNumber));
            var dim = Ui.Panel(Nav.LockLayer, "ForceUpdate", Theme.Dim);   // Image dokunuşları yutar: alttaki oyun oynanmaz
            var card = Ui.Card(dim, 28, 52, Theme.Cream);
            card.anchorMin = new Vector2(0.06f, 0.5f);
            card.anchorMax = new Vector2(0.94f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Ui.Label(card, "Güncelleme gerekli", 52, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(card, "Kilim'in yeni sürümü hazır. Oynamaya devam etmek için lütfen güncelle; ilerlemen korunur.", 38, Theme.Muted, TextAnchor.MiddleCenter, false, -1);
            Ui.Button(card, "Güncelle", OpenStore);
        }

        private bool SoftUpdatePrompt()
        {
            if (!_softUpdatePending) return false;
            var today = Clock.LocalDate().ToString("yyyy-MM-dd");
            if (!AppUpdate.SoftDue(PlayerPrefs.GetString(SoftUpdateDayKey, null), today)) { _softUpdatePending = false; return false; }
            _softUpdatePending = false;
            PlayerPrefs.SetString(SoftUpdateDayKey, today);
            PlayerPrefs.Save();
            Analytics.Track("update_prompt", ("kind", "soft"), ("build", BuildNumber));
            Nav.Confirm("Yeni sürüm hazır", "Kilim'e yeni bölümler ve düzeltmeler geldi. Şimdi güncellemek ister misin?",
                "Güncelle", OpenStore, "Sonra", () => Analytics.Track("update_later", ("build", BuildNumber)));
            return true;
        }

        private void OpenStore()
        {
            Analytics.Track("update_tap", ("build", BuildNumber));
            Application.OpenURL(StoreUrl);
        }

        public void HomeArrived() => HomeArrived(0);

        private void HomeArrived(int tries)
        {
            if (!(Nav.Current is HomeScreen)) return;
            // Rehber ya da başka pencere açıksa bitmesini bekle (en çok ~30 sn), sonra sor
            if ((Coach.Running || Nav.HasModal) && tries < 15) { DelayGlobal(2f, () => HomeArrived(tries + 1)); return; }
            NineVoice.Welcome();
            if (SoftUpdatePrompt()) return;
            if (StylePrompts()) return;
            if (AskAttOnce()) return;   // iOS izleme izni eskisi gibi (yaş ekranından sonraki ilk ana ekran); bildirim sonraki gelişte
            // Bildirim sorusu: bu gelişte zaten bir pencere/rehber gösterildiyse (sandık, tanıtım balonu) sıraya binmez; bir
            // sonraki sakin gelişte sorulur (video: ilk ana ekranda üst üste 6 pencere).
            if (tries > 0 || HomePopupRecently) return;
            MaybeAskNotifications();
        }

        private float _homePopupAt = -999f;
        /// <summary>Ana ekranda bir pencere/rehber gösterildi (sandık, tanıtım): izin soruları bu gelişte çıkmaz.</summary>
        public void NoteHomePopup() => _homePopupAt = Time.unscaledTime;
        private bool HomePopupRecently => Time.unscaledTime - _homePopupAt < 30f;

        /// <summary>iOS reklam izleme izni (yalnız yetişkin): kendi açıklamamız, sonra sistem penceresi. Bir kez sorulur.</summary>
        private bool AskAttOnce()
        {
            var p = Profile;
            if (p.Age != AgeBand.Adult || !p.ConsentDone || p.AttAsked || !Consent.AttSupported) return false;
            // Ana ekran yerleşsin; başka pencere (ev tanıtımı, ödül) açıksa bu gelişte sorma, sonrakinde sor.
            DelayGlobal(1.2f, () =>
            {
                if (!(Nav.Current is HomeScreen) || Nav.HasModal || Coach.Running || p.AttAsked) return;
                p.AttAsked = true;
                Save();
                Nav.Confirm("Reklam deneyimin", "Sana daha alakalı reklamlar gösterebilmemiz için bir sonraki adımda izin istenecek. Reddetmek hiçbir özelliği kapatmaz.",
                    "Devam", () => Consent.RequestAtt(_ => { Analytics.RefreshConsent(); }), null, null);
            });
            return true;
        }

        public void StartLevel(int levelId) => StartLevel(levelId, false);

        public void StartLevel(int levelId, bool preDone)
        {
            var level = Levels.Get(levelId);
            if (level == null) { Nav.Show(new HomeScreen()); return; }
            if (!Meta.Lives.CanPlay)
            {
                // Oyun ekranında can biterse tahtada asılı kalma: önce ana ekrana dön, can penceresini orada aç.
                if (Nav.Current is GameScreen) Nav.Show(new HomeScreen());
                LivesModal.Show(this, () => StartLevel(levelId));
                return;
            }
            if (!preDone && PreLevel(level, () => StartLevel(levelId, true))) return;
            var run = Meta.StartLevel(level);
            Save();
            bool freeUndo = DailyUndo.Grant(Profile, Clock.LocalDate().ToString("yyyy-MM-dd"));
            if (freeUndo) { Save(); Analytics.Track("free_undo_granted", ("level", level.Id)); }
            Analytics.Track("level_start", ("level", level.Id), ("tier", LevelData.TierName(level.Tier)), ("attempt", run.Attempt), ("region", level.Region),
                ("style", PlayStyles.Key(PlayStyles.Of(Profile))));
            Nav.Show(new GameScreen(run));
            if (freeUndo) Nav.Toast(Loc.T("Günün ücretsiz Geri Al hakkı eklendi"), 2.2f);
        }

        /// <summary>
        /// Uyarlanır yardım kademe 3 (bölüm başına bir kez): ücretsiz ipucu / Sakin tarz / deseni atla. Bölüm öncesinde ya da
        /// bölüm içinde (Sakin'de kayıp olmadığı için tıkanma puanı dolunca) sunulur. then: seçimden sonra oyun sürer.
        /// </summary>
        public void AssistOffer(int levelId, Action then, bool inLevel)
        {
            Analytics.Track("churn_offer", ("level", levelId), ("in_level", inLevel), ("score", Assist.Score(Profile, levelId)), ("style", PlayStyles.Key(PlayStyles.Of(Profile))));
            bool calm = Profile.EasyMode;
            var opts = new List<(string, Action)>
            {
                ("Ücretsiz ipucu al", () => { Meta.AcceptChurnHelp(levelId, "hint"); Save(); Analytics.Track("churn_accept", ("level", levelId), ("choice", "hint")); then?.Invoke(); }),
            };
            if (!calm) opts.Add(("Sakin tarza geç", () => { Meta.AcceptChurnHelp(levelId, "easy"); Save(); Analytics.Track("churn_accept", ("level", levelId), ("choice", "easy")); then?.Invoke(); }));
            if (Config.SkipOn && levelId >= Profile.CurrentLevel)
            {
                bool free = Assist.FreeSkipAvailable(Profile, Clock.UtcNow + Clock.LocalOffset);
                if (free || RewardedAllowed(RvPlacement.Skip))
                    opts.Add((free ? "Bu deseni atla (bugün ücretsiz)" : "Bu deseni atla · reklam izle", () => SkipLevel(levelId, free, inLevel)));
            }
            opts.Add(("Böyle devam", () => { Meta.AcceptChurnHelp(levelId, "none"); Save(); then?.Invoke(); }));
            Nav.Choice(Loc.T($"Bölüm {levelId} zorladı mı?"), calm
                ? "Nine yanında: ücretsiz bir ipucu al ya da bu deseni şimdilik atla, sonra dönersin."
                : "Sana yardım edelim: ücretsiz bir ipucu, Sakin tarz (süre yok, takılınca geri alınır) ya da bu deseni şimdilik atla.", opts.ToArray());
        }

        /// <summary>Deseni atla: günde bir ücretsiz, sonrası ödüllü reklamla. Bölüm içindeyse harcanan can geri verilir.</summary>
        private void SkipLevel(int levelId, bool free, bool inLevel)
        {
            void Do()
            {
                if (free) Assist.UseFreeSkip(Profile, Clock.UtcNow + Clock.LocalOffset);
                if (inLevel && !Meta.Lives.Unlimited) Meta.Lives.Refund();
                Meta.SkipLevel(levelId);
                Analytics.Track("level_skip", ("level", levelId), ("free", free), ("in_level", inLevel));
                Save();
                Nav.Toast(Loc.T($"Bölüm {levelId} atlandı. İstediğin zaman haritadan dönebilirsin."), 2.6f);
                StartLevel(levelId + 1);
            }
            if (free) Do();
            else ShowRewarded(RvPlacement.Skip, Do, () => Nav.Toast(Loc.T("Reklam şu an yok, biraz sonra tekrar dene.")));
        }

        /// <summary>
        /// Bölüm öncesi: (1) aynı bölümde eşik kadar kayıp › ücretsiz ipucu / kolay mod önerisi (churn önleme),
        /// (2) zor/zorlu bölümde rozet + güçlendirici teklifi. Bir pencere açtıysa true; seçimden sonra then() çağrılır.
        /// </summary>
        private bool PreLevel(LevelData level, Action then)
        {
            var cfg = Config;
            if (Meta.ShouldOfferChurnHelp(level.Id))
            {
                AssistOffer(level.Id, then, inLevel: false);
                return true;
            }
            // Zor bölüm şeridi + güçlendirici teklifi artık oyun ekranındaki hedef ekranında (GameScreen.ShowGoalIntro).
            return false;
        }

        /// <summary>
        /// Bölümden çıkış — tek kapı (16.12). Haritaya, ana menüye ve Android geri tuşuyla çıkış aynı kuralı izler:
        /// bedavaysa (ilk 3 hamle, öğrenme bölümü, Sakin, günlük) can geri verilir ve kısa not düşülür; can gidecekse
        /// önce açıkça sorulur ("Çıkarsan 1 can gider: 5 › 4"), varsayılan büyük buton "Oyuna devam" olur.
        /// Eskiden "Ana menü" yolu can'ı sessizce yakıyordu (ayrılan can geri verilmiyor, uyarı da yoktu).
        /// </summary>
        public void QuitLevel(LevelRun run, bool toHome)
        {
            void Go() { if (toHome) GoHome(); else Nav.Show(new LevelMapScreen()); }
            if (run.IsDaily) { TrackLevelEnd(run, "quit"); Go(); return; }
            if (Meta.QuitIsFree(run))
            {
                if (!Meta.Lives.Unlimited) Meta.Lives.Refund();
                TrackLevelEnd(run, "quit_free");
                Save();
                Go();
                // Bildirim yeni ekran kurulduktan sonra (geçişte söndürülmesin)
                if (!Meta.Lives.Unlimited) DelayGlobal(0.45f, () => Nav.Toast(Loc.T("Erken çıktın, can gitmedi")));
                return;
            }
            int now = Meta.Lives.Count;   // bölüm başında ayrılan can düşülmüş hâli = çıkınca kalacak sayı
            Nav.Choice(Loc.T("Bölümden çık?"), Loc.T($"Çıkarsan 1 can gider: ♥ {now + 1} › {now}"),
                new (string, Action)[]
                {
                    (Loc.T("Oyuna devam"), null),
                    (Loc.T("Çık · ♥ 1 can"), () =>
                    {
                        GiveUp(run, toHome ? "quit_home" : "quit"); Save(); Go();
                        DelayGlobal(0.45f, () => Nav.Toast(Loc.T($"−1 ♥ · Kalan can: {Meta.Lives.Count}")));
                    }),
                });
        }

        /// <summary>Hedef ekranında "Vazgeç": hiç oynanmadı, ayrılan can geri verilir.</summary>
        public void AbandonBeforePlay(LevelRun run)
        {
            if (!run.IsDaily && !Meta.Lives.Unlimited) Meta.Lives.Refund();
            TrackLevelEnd(run, "quit_intro");
            Save();
            Nav.Show(new LevelMapScreen());
        }

        /// <summary>Uzak ayardaki paket/sonsuz mod ayarlarını bölüm kaydına uygular.</summary>
        public void ApplyLevelConfig()
        {
            Levels.EndlessOn = Config.EndlessOn;
            Levels.Saw = Config.SawLevels;
            Levels.EndlessBudgetMs = Config.EndlessBudgetMs;
        }

        /// <summary>Bölümden vazgeçme/kayıp: can kuralı + level_end olayı tek yerden.</summary>
        public void GiveUp(LevelRun run, string result, bool timedOut = false)
        {
            bool free = Meta.LossIsFree(run, timedOut);
            Meta.GiveUp(run, timedOut, result == "restart" ? StruggleReason.Restart : result.StartsWith("quit") ? StruggleReason.Quit : StruggleReason.Fail);
            TrackLevelEnd(run, result);
            if (run.IsDaily || Meta.Lives.Unlimited) return;
            // Can kaybı görünür olsun: oyun ekranında −1 animasyonu + her yoldan (sonuç ekranı dahil) kısa bildirim
            if (Nav.Current is GameScreen g) g.OnLifeResolved(free);
            if (!free) LifeFx.Lost(this);
            Nav.Toast(free ? Loc.T("Bu bölümde can gitmedi") : Loc.T($"−1 ♥ · Kalan can: {Meta.Lives.Count}"));
        }

        public void TrackLevelEnd(LevelRun run, string result)
        {
            if (run == null || run.IsDaily) return;
            Analytics.Track("level_end", ("level", run.Level.Id), ("tier", LevelData.TierName(run.Level.Tier)), ("attempt", run.Attempt), ("style", PlayStyles.Key(PlayStyles.Of(Profile))),
                ("result", result), ("boosters_used", run.BoostersUsed.Count), ("continues", run.Ladder.ContinuesTaken));
        }

        // ---------------------------------------------------------------------------------------------
        // Oyun tarzı (Sakin / Dengeli / Usta): bölümler aynı, kurallar değişir. 3. bölümden sonra bir kez sorulur,
        // ana ekrandaki etiketten ve Ayarlar'dan her zaman değişir. Değişiklik bir sonraki bölümden itibaren geçerlidir.
        // ---------------------------------------------------------------------------------------------
        public void SetPlayStyle(PlayStyle s, string source)
        {
            PlayStyles.Set(Profile, s);
            Profile.StyleAsked = true;
            Save();
            Analytics.Track("play_style_set", ("style", PlayStyles.Key(s)), ("source", source), ("level", Profile.CurrentLevel));
        }

        public void ChoosePlayStyle(string source, Action then = null)
        {
            var cur = PlayStyles.Of(Profile);
            Analytics.Track("play_style_ask", ("source", source), ("current", PlayStyles.Key(cur)), ("level", Profile.CurrentLevel));
            string Mark(PlayStyle s, string label) => (s == cur && Profile.StyleAsked ? "✓ " : "") + Loc.T(label);
            void Pick(PlayStyle s) { SetPlayStyle(s, source); Nav.Toast(Loc.T($"Oyun tarzı: {Loc.T(PlayStyles.Name(s))}"), 2f); then?.Invoke(); }
            int pct = Config.MasterCoinBonusPct;
            // İlk soru (17.12): yalnız Sakin ve Dengeli, kısa ve tek bakışta. Uzman, oyuncu hızlı/3 yıldızlı seriyle kanıtlayınca
            // ayrıca önerilir ve Ayarlar'dan her zaman seçilir. Eskiden 4. bölümden sonra "Uzman · coin +%25" seçeneği yeni
            // oyuncuyu bilmeden zor tarza çekiyordu (video: 8. bölümde üst üste 4 kayıp).
            if (source != null && source.StartsWith("first_ask"))
            {
                Nav.Choice("Nasıl oynamak istersin?",
                    Loc.T("Bölümler aynı, kurallar değişir. Seçimini istediğin zaman Ayarlar'dan değiştirebilirsin."),
                    new (string, Action)[]
                    {
                        (Loc.T("Sakin · süre yok, kayıp yok"), () => Pick(PlayStyle.Calm)),
                        (Loc.T("Dengeli · süreli (6. bölümden), bir tıkanma affedilir"), () => Pick(PlayStyle.Balanced)),
                    });
                return;
            }
            Nav.Choice("Nasıl oynamak istersin?",
                Loc.T("Bölümler aynı, kurallar değişir. Seçimini istediğin zaman Ayarlar'dan değiştirebilirsin.") + "\n\n"
                + Loc.T("Sakin: süre yok, tıkanınca son ilmek sökülür, ipucu hep tahtada.") + "\n"
                + Loc.T("Dengeli: süre var, bölüm başına bir tıkanma bağışlanır.") + "\n"
                + (pct > 0 ? Loc.T($"Uzman: tahtadaki iz azalır, tıkanma bağışlanmaz, süre daha sıkı; kazanılan coin +%{pct}.") : Loc.T("Uzman: tahtadaki iz azalır, tıkanma bağışlanmaz, süre daha sıkı.")),
                new (string, Action)[]
                {
                    (Mark(PlayStyle.Calm, "Sakin"), () => Pick(PlayStyle.Calm)),
                    (Mark(PlayStyle.Balanced, "Dengeli"), () => Pick(PlayStyle.Balanced)),
                    (Mark(PlayStyle.Master, "Uzman") + (pct > 0 ? Loc.T($" · coin +%{pct}") : ""), () => Pick(PlayStyle.Master)),
                });
        }

        /// <summary>İlk tarz seçiminden sonra bir kez: ayarlar düğmesi vurgulanır ("Oyun tarzını buradan değiştirebilirsin").</summary>
        private void ShowStyleWhere()
        {
            if (!(Nav.Current is HomeScreen hs)) return;
            var gear = hs.SettingsButton;
            if (gear == null) return;
            Coach.Run(this, "style_where", new System.Collections.Generic.List<Coach.Step>
            {
                new Coach.Step(gear, "Oyun tarzını buradan değiştirebilirsin", "Ayarlar › Oyun tarzı: istediğin zaman Sakin, Dengeli ya da Uzman'a geçebilirsin."),
            });
        }

        /// <summary>Ana ekrana gelişte: tarz sorusu (bir kez, 3. bölümden sonra) ya da Usta teklifi (üst üste 3 yıldız). Pencere açtıysa true.</summary>
        private bool _styleAskedNow;

        private bool StylePrompts()
        {
            var p = Profile;
            if (Nav.HasModal || Coach.Running || !(Nav.Current is HomeScreen)) return false;
            // Soruldu sayılması için seçim şart (pencere bir ekran yenilemesiyle kapanırsa soru kaybolmasın);
            // aynı oturumda ikinci kez üstüne gidilmez.
            if (!p.StyleAsked && !_styleAskedNow && p.CurrentLevel >= PlayStyles.AskFromLevel)
            {
                _styleAskedNow = true;
                ChoosePlayStyle("first_ask", () => Nav.Show(new HomeScreen()));   // 0.6.1: ayarlar rehberi kalktı (seçim metni zaten "Ayarlar'dan değiştirebilirsin" diyor)
                return true;
            }
            if (p.StyleAsked && Assist.MasterOfferDue(p, Config, PlayStyles.MasterOfferStreak))
            {
                bool fast = p.FastWins >= Config.FastStreak;
                int streak = fast ? p.FastWins : p.ThreeStarStreak;
                Assist.MasterOffered(p, Config); Save();
                Analytics.Track("master_offer", ("level", p.CurrentLevel), ("streak", p.ThreeStarStreak), ("fast", p.FastWins));
                int pct = Config.MasterCoinBonusPct;
                string lead = fast ? Loc.T($"Son {streak} deseni çok hızlı ve ipucusuz dokudun!") : Loc.T($"Üst üste {streak} bölümü 3 yıldızla geçtin!");
                Nav.Choice("Uzman tarzını denemek ister misin?",
                    lead + " " + (pct > 0 ? Loc.T($"Uzman tarzda tahtadaki iz azalır, tıkanma bağışlanmaz, süre daha sıkı; kazandığın coin +%{pct}.")
                            : Loc.T("Uzman tarzda tahtadaki iz azalır, tıkanma bağışlanmaz, süre daha sıkı.")),
                    new (string, Action)[]
                    {
                        ("Uzman oyna", () => { SetPlayStyle(PlayStyle.Master, "master_offer"); Nav.Show(new HomeScreen()); }),
                        ("Böyle devam edeyim", null),
                    });
                return true;
            }
            return false;
        }

        private bool WinStylePrompt(int levelWon, Action then)
        {
            var p = Profile;
            if (Nav.HasModal || Coach.Running) return false;
            if (!p.StyleAsked && levelWon >= 3)
            {
                _styleAskedNow = true;
                ChoosePlayStyle("first_ask_win", then);
                return true;
            }
            if (p.StyleAsked && !p.MasterMode && Assist.MasterOfferDue(p, Config, PlayStyles.MasterOfferStreak))
            {
                bool fast = p.FastWins >= Config.FastStreak;
                int streak = fast ? p.FastWins : p.ThreeStarStreak;
                Assist.MasterOffered(p, Config); Save();
                Analytics.Track("master_offer", ("level", p.CurrentLevel), ("streak", p.ThreeStarStreak), ("fast", p.FastWins), ("where", "win"));
                int pct = Config.MasterCoinBonusPct;
                string lead = fast ? Loc.T($"Son {streak} deseni çok hızlı ve ipucusuz dokudun!") : Loc.T($"Üst üste {streak} bölümü 3 yıldızla geçtin!");
                Nav.Choice("Uzman tarzını denemek ister misin?",
                    lead + " " + (pct > 0 ? Loc.T($"Uzman tarzda tahtadaki iz azalır, tıkanma bağışlanmaz, süre daha sıkı; kazandığın coin +%{pct}.")
                            : Loc.T("Uzman tarzda tahtadaki iz azalır, tıkanma bağışlanmaz, süre daha sıkı.")),
                    new (string, Action)[]
                    {
                        ("Uzman oyna", () => { SetPlayStyle(PlayStyle.Master, "master_offer"); then?.Invoke(); }),
                        ("Böyle devam edeyim", () => then?.Invoke()),
                    });
                return true;
            }
            return false;
        }

        private readonly System.Random _freeRng = new System.Random();
        private int _freeLast = -1;

        /// <summary>Serbest Dokuma: kolay/normal bir deseni rastgele yön ve renklerle açar. Süre, can, kayıp yok.</summary>
        public void StartFreeWeave()
        {
            var pool = new List<LevelData>();
            foreach (var r in new[] { 1, 2 })
                foreach (var l in Levels.Region(r))
                    if (l.Id >= 4 && (l.Tier == LevelTier.Easy || l.Tier == LevelTier.Normal) && l.Id != _freeLast) pool.Add(l);
            if (pool.Count == 0) { foreach (var l in Levels.Region(1)) pool.Add(l); }
            if (pool.Count == 0) { GoHome(); return; }
            var level = pool[_freeRng.Next(pool.Count)];
            _freeLast = level.Id;
            var run = Meta.StartFree(level, _freeRng.Next(1, 8));
            Analytics.Track("free_weave_start", ("pattern", level.Id), ("total", Profile.FreeWeaveTotal), ("level", Profile.CurrentLevel));
            Nav.Show(new GameScreen(run));
        }

        /// <summary>Nar Bereketi: Kış Deseni (gün 0–9).</summary>
        public void StartEventPattern(int day)
        {
            var run = Meta.StartEventPattern(day);
            if (run == null) { GoHome(); return; }
            Analytics.Track("event_pattern_start", ("event", Config.Event.Id), ("day", day + 1), ("level", Profile.CurrentLevel));
            Nav.Show(new GameScreen(run));
        }

        public void StartDaily()
        {
            var level = Meta.Daily.PickLevel(Levels.Region(1));
            var run = Meta.StartLevel(level, isDaily: true);
            Nav.Show(new GameScreen(run));
        }

        /// <summary>Ödüllü reklam: kural kontrolü + SDK. onEarned yalnızca ödül kazanılınca.</summary>
        public void ShowRewarded(string placement, Action onEarned, Action onNotEarned = null)
        {
            int level = Profile.CurrentLevel;
            if (!Meta.Ads.CanShowRewarded(Profile, placement) || !Ads.RewardedReady)
            {
                Analytics.Track("rv_failed", ("placement", placement), ("level", level), ("reason", Ads.RewardedReady ? "policy" : "not_loaded"));
                if (!Config.RewardedHideUnloaded) Nav.Toast("Şu an reklam yok, birazdan tekrar dene.");
                onNotEarned?.Invoke();
                return;
            }
            Analytics.Track("rv_started", ("placement", placement), ("level", level));
            Ads.ShowRewarded(placement, earned =>
            {
                if (earned)
                {
                    Meta.Ads.OnRewardedEarned(Profile, placement);   // genel + yer başı sayaç, sıradaki zorunlu reklam atlanır
                    Analytics.Track("rv_completed", ("placement", placement), ("level", level));
                    onEarned?.Invoke();
                }
                else
                {
                    Analytics.Track("rv_failed", ("placement", placement), ("level", level), ("reason", "closed"));
                    Nav.Toast("Reklam tamamlanmadı, ödül verilmedi.");
                    onNotEarned?.Invoke();
                }
                Save();
            });
        }

        /// <summary>Ödüllü reklam bu yerde kurallara göre sunulabilir mi (sınır, bekleme, aç/kapa). NoAds'ı etkilemez.</summary>
        public bool RewardedAllowed(string placement) => Meta.Ads.CanShowRewarded(Profile, placement);

        /// <summary>Düğme gösterilsin mi: kurallar uygun ve (reklam hazır ya da "hazırlanıyor" gösterimi açık). Gösterilince rv_offer_shown.</summary>
        public bool RewardedOffer(string placement)
        {
            if (!RewardedAllowed(placement)) return false;
            if (Config.RewardedHideUnloaded && !Ads.RewardedReady) return false;
            Analytics.Track("rv_offer_shown", ("placement", placement), ("level", Profile.CurrentLevel));
            return true;
        }

        /// <summary>Kazandın ekranından çıkış (sonraki bölüm, tekrar, ana menü); kural uygunsa önce tam ekran reklam (UAT ADS-01..09).</summary>
        public void LeaveWin(int levelWon, Action then, bool calm = false)
        {
            // 0.6.1 hata (21.12 video): geçiş sürerken ikinci dokunuş (ör. "Bölüm 2"den hemen sonra Usta Puanı satırı)
            // ilk seçimi eziyordu; yaş sorusundan sonra oyuncu istemediği sıralama ekranına düşüyordu. İlk seçim geçerli.
            if (levelWon == _leftWinLevel && Time.unscaledTime - _leftWinAt < 3f) { Analytics.Track("win_double_tap", ("level", levelWon)); return; }
            _leftWinLevel = levelWon;
            _leftWinAt = Time.unscaledTime;
            LeaveWinCore(levelWon, then, calm);
        }

        private int _leftWinLevel = -1;
        private float _leftWinAt = -10f;

        private void LeaveWinCore(int levelWon, Action then, bool calm)
        {
            // Önce oyun (15.12): yaş sorusu ilk galibiyetten sonra; bitince oyuncu seçtiği yere (sıradaki bölüm/ev) döner, reklam yok
            if (!Profile.AgeChosen && Profile.Age != AgeBand.Adult && !Coach.Suppress)
            {
                SplashScreen.AfterGate = then;
                Analytics.Track("age_gate_after_win", ("level", levelWon));
                Nav.Show(new AgeGateScreen());
                return;
            }
            // Seri oynayan (ana ekrana hiç uğramayan) oyuncu da tarz sorusunu ve Uzman teklifini görsün (15.12):
            // önceden yalnız ana ekranda çıkıyordu. Tarz bir kez (3. bölümden sonra); Uzman teklifi hızlı seride, reddedilirse 10 bölümde bir.
            if (!calm && !Coach.Suppress && WinStylePrompt(levelWon, then)) return;
            if (!calm && !Coach.Suppress && NineChest.Due(this)) { var t0 = then; NineChest.Show(this, () => LeaveWinCore(levelWon, t0, calm)); return; }
            // Takma ad (0.6.0): bir kez, 5. bölümden sonra; seçince/sonra deyince oyuncu gideceği yere devam eder
            if (!calm && !Coach.Suppress && NickPrompt.Due(this)) { var t1 = then; NickPrompt.Show(this, () => LeaveWinCore(levelWon, t1, calm)); return; }
            var next = then;
            then = () => { next?.Invoke(); MaybeAskNotifications(); };   // yalnız ana ekrana dönüldüyse ve uygun andaysa sorar
            // Her 10 bölümde Nine'nin hikâye anı (ev, tezgâh, mektup ve müzik aynı hikâyede); bir kez, reklamdan önce
            var beat = Coach.Suppress ? null : StoryBeats.At(Profile, levelWon);
            if (beat.HasValue)
            {
                StoryBeats.MarkSeen(Profile, levelWon);
                Save();
                Analytics.Track("story_beat", ("level", levelWon));
                var after = then;
                var lw = levelWon;
                then = null;
                // Hikâye anından hemen sonra reklam yok (15.12): reklam silinmez, sıradaki bölüm çıkışına kayar
                // Kısa kart (15.12): büyük Nine yüzü, tek cümle hikâye + tek satır bağlantı (5–9 yaş okusun)
                var card = Nav.Modal();   // dışarı dokununca kapanmaz: "Devam" sıradaki bölüme götürür
                var face = Ui.Icon(card, Art.NineFor("aferin") ?? Art.Nine, 190);
                Fx.PopIn(face.transform, 0.45f, 0.05f);
                Ui.Label(card, Loc.T("Nine'nin hikâyesi") + " · " + lw, 44, Theme.Ink, TextAnchor.MiddleCenter, true, 64);
                Ui.Label(card, ShortStory(beat.Value.body), 38, Theme.Ink, TextAnchor.MiddleCenter, false);
                Ui.Button(card, Loc.T("Devam"), () => { Nav.Close(card); after?.Invoke(); }, Theme.Primary, Theme.OnAccent);
                return;
            }
            if (calm || (Levels.Get(levelWon)?.IsSurprise ?? false)) { then?.Invoke(); return; }   // ev ziyareti / sürpriz desen: reklam yok
            LeaveWinAds(levelWon, then);
        }

        /// <summary>Hikâyenin ilk cümlesi + bağlantılardan yalnız ilki (ev işi ya da mektup).</summary>
        private string ShortStory(string body)
        {
            var full = StoryText(body);
            var parts = full.Split(new[] { "\n\n" }, StringSplitOptions.None);
            string First(string t) { int i = t.IndexOf(". "); return i > 0 ? t.Substring(0, i + 1) : t; }
            string main = parts[0];   // hikâye satırı zaten 1–2 kısa cümle (makam bağlantısı kalsın)
            return parts.Length < 2 || string.IsNullOrEmpty(parts[1]) ? main : main + "\n\n" + First(parts[1]);
        }

        private string StoryText(string body)
        {
            // Yazılı satır ve kuyruk ayrı çevrilir (kuyruk dinamik: EN'de genel kalıplar)
            var parts = body.Split(new[] { "\n\n" }, StringSplitOptions.None);
            string main = Loc.T(parts[0]);
            if (parts.Length < 2) return main;
            return main + "\n\n" + (Loc.Lang == "tr" ? parts[1] : StoryBeats.TailEn(Profile));
        }

        private void LeaveWinAds(int levelWon, Action then)
        {
            var block = Meta.Ads.CanShowInterstitial(Profile, levelWon, cameFromFail: false);
            if (block == InterstitialBlock.AfterRewarded)
            {
                Meta.Ads.OnInterstitialSkipped(Profile);
                Analytics.Track("ad_interstitial", ("placement", "win_exit"), ("result", "skipped_after_rewarded"), ("gate", Meta.Ads.GateFor(Profile.CurrentLevel)));
                Save();
            }
            if (block != InterstitialBlock.None) { then?.Invoke(); return; }
            if (_adPending) return;   // uyarı sürerken ikinci dokunuş ikinci reklam açmasın
            _adPending = true;
            var after = then;
            then = () => { _adPending = false; after?.Invoke(); };
            // Önce haber ver (sürpriz reklam yok), sonra göster; dönüşte teşekkür.
            Nav.Toast(Loc.T("Kısa bir ara · reklamdan sonra devam"), 1.4f);
            Delay(1.2f, () => Ads.ShowInterstitial("win_exit", shown =>
            {
                Analytics.Track("ad_interstitial", ("placement", "win_exit"), ("result", shown ? "shown" : "not_ready"), ("gate", Meta.Ads.GateFor(Profile.CurrentLevel)));
                if (!shown) { then?.Invoke(); return; } // kapı açık kalır; sonraki çıkışta yeniden denenir
                Meta.Ads.OnInterstitialShown(Profile);
                Save();
                then?.Invoke();
                Delay(0.4f, () => Nav.Toast(Loc.T("Teşekkürler! Reklamlar Kilim'i ücretsiz tutuyor."), 2f));
                if (Meta.Ads.ShouldOfferNoAds(Profile))
                {
                    Profile.NoAdsOfferShown = true;
                    Save();
                    Nav.Confirm("Reklamsız oyna", "Tam ekran reklamları kalıcı olarak kapat. Ödüllü reklamlar isteğe bağlı kalır.",
                        $"Reklamsız · {Iap.LocalizedPrice(Skus.NoAds)}", () => Buy(Skus.NoAds, "noads_offer"), "Şimdi değil", null);
                }
            }));
        }

        private bool _adPending;

        public void LeaveWinToHome(int levelWon) => LeaveWin(levelWon, GoHome);

        /// <summary>Kazanç ekranından eve: tanıtım hikâyesi görülmediyse önce o, sonra ev ekranı. Duygusal an: reklam araya girmez.</summary>
        public void LeaveWinToHouse(int levelWon)
        {
            Profile.CoachSeen.Add("first_home");
            Save();
            LeaveWin(levelWon, () =>
            {
                if (!Profile.IntroSeen && Profile.ConsentDone) Nav.Show(new IntroScreen(() => Nav.Show(new DecorScreen())));
                else Nav.Show(new DecorScreen());
            }, calm: true);
        }

        // ---------------------------------------------------------------
        // Satın alma
        // ---------------------------------------------------------------

        /// <summary>Genç profilinde ek "gerçek para" onayı (Spec 2 §5), sonra mağaza.</summary>
        public void Buy(string sku, string source, Action onGranted = null)
        {
            Analytics.Track("iap_view", ("sku", sku), ("source", source));
            // 18+ (doğum yılı ekranında yetişkin): ebeveyn sorusu ve ek "emin misin" yok; fiyatı mağazanın kendi ödeme
            // penceresi gösterir ve onaylatır (video: yetişkin oyuncu Apple penceresine 17 saniyede, iki ek adımla ulaştı).
            // 18 altı ve yaşı bilinmeyen profilde iki adım da aynen sürer (çocuk koruması; uygulama Çocuk kategorisinde değil).
            if (Profile.Age == AgeBand.Adult) { DoBuy(sku, source, onGranted); return; }
            // Ebeveyn kapısı (12.12): gerçek para öncesi yetişkin sorusu; geçilince 5 dk geçerli, sonra fiyat onayı
            ParentGate(() => Nav.Confirm("Bu satın alma gerçek para", $"{Iap.LocalizedPrice(sku)} ödenecek. Emin misin?",
                "Evet, satın al", () => DoBuy(sku, source, onGranted), "Vazgeç", null), "iap");
        }

        private float _gateUntil = -1f;

        /// <summary>Yetişkin doğrulaması: çarpma sorusu, üç seçenek (yazıyla). Yanlışta kapanır; satın alma olmaz.</summary>
        public void ParentGate(Action ok, string why)
        {
            if (Time.unscaledTime < _gateUntil) { ok(); return; }
            var rng = new System.Random();
            int a = rng.Next(6, 10), b = rng.Next(6, 10), right = a * b;
            var opts = new List<int> { right };
            foreach (var d in new[] { a, b + 2, 10, -a, -(b + 2), -10 })
                if (opts.Count < 3 && !opts.Contains(right + d) && rng.Next(3) > 0) opts.Add(right + d);
            foreach (var d in new[] { 11, -11, 12 }) if (opts.Count < 3 && !opts.Contains(right + d)) opts.Add(right + d);   // her zaman üç seçenek
            opts = opts.OrderBy(_ => rng.Next()).ToList();
            var card = Nav.Modal(true);
            Ui.Label(card, Loc.T("Ebeveyn onayı"), 50, Theme.Ink, TextAnchor.MiddleCenter, true, 70);
            Ui.Label(card, Loc.T("Devam etmek için bir yetişkin cevaplasın:") + "\n" + a + " × " + b + " = ?", 38, Theme.Muted, TextAnchor.MiddleCenter, false, 130);
            var row = Ui.HStack(card, 16, 0, TextAnchor.MiddleCenter, 120);
            foreach (var o in opts)
            {
                int v = o;
                Ui.Button(row, v.ToString(), () =>
                {
                    Nav.Close(card);
                    Analytics.Track("parent_gate", ("why", why), ("ok", v == right ? "1" : "0"));
                    if (v == right) { _gateUntil = Time.unscaledTime + 300f; ok(); }
                    else Nav.Toast(Loc.T("Bir yetişkinden yardım iste."));
                }, Theme.Panel, Theme.Ink, 110, 44);
            }
            Ui.Button(card, Loc.T("Vazgeç"), () => Nav.Close(card), Theme.Neutral, Theme.Ink);
        }

        private bool _purchaseInFlight;

        private void DoBuy(string sku, string source, Action onGranted)
        {
            if (_purchaseInFlight) return; // çift dokunma (UAT IAP-11)
            _purchaseInFlight = true;
            Nav.Busy(true);
            Iap.Purchase(sku, (status, tx) =>
            {
                _purchaseInFlight = false;
                Nav.Busy(false);
                if (status == IapStatus.Success && Iap.TryPrice(sku, out var price, out var cur))
                    Analytics.Track("iap_result", ("sku", sku), ("source", source), ("result", status.ToString()),
                        ("value", (double)price), ("currency", cur), ("tx", tx ?? ""));
                else
                    Analytics.Track("iap_result", ("sku", sku), ("source", source), ("result", status.ToString()));
                switch (status)
                {
                    case IapStatus.Success:
                        Grant(sku, tx, onGranted); // ekran, içerik gerçekten eklendikten SONRA yenilenir
                        break;
                    case IapStatus.Pending:
                        Nav.Toast("Ödeme onay bekliyor. Onaylanınca içerik eklenecek.");
                        break;
                    case IapStatus.Failed:
                        Nav.Toast("Satın alma tamamlanamadı. Ücret alınmadı.");
                        break;
                }
            });
        }

        private void OnDeferredPurchase(string sku, string tx)
        {
            Grant(sku, tx);
            Nav.Toast("Bekleyen ödeme onaylandı, içerik eklendi.");
        }

        /// <summary>Sunucu doğrulaması (backend varsa) › teslim. Doğrulanamayan makbuz teslim edilmez.</summary>
        private void Grant(string sku, string tx, Action onGranted = null)
        {
            Backend.VerifyPurchase(sku, tx, (valid, granted) =>
            {
                if (!valid) { Nav.Toast("Satın alma doğrulanamadı. Destek ile iletişime geç."); return; }
                if (!granted) { Nav.Toast("Bu satın alma zaten teslim edilmiş."); return; }
                GrantLocal(sku, tx);
                onGranted?.Invoke();
            });
        }

        private void GrantLocal(string sku, string tx)
        {
            int cents = PriceCents(sku);
            if (Meta.ApplyPurchase(sku, tx, cents) == PurchaseOutcome.Granted)
            {
                Save();
                Audio.Play("coin");
                Nav.Toast("Satın alma tamamlandı.");
                if (Meta.TeenSpendNoticeDue)
                    Nav.Confirm("Bilgilendirme", "Bu ay 100 $ üzerinde harcama yaptın. Harcamalarını bir yetişkinle konuşmanı öneririz.", "Tamam", null, null, null);
            }
        }

        public void RestorePurchases()
        {
            Iap.Restore(list =>
            {
                foreach (var (sku, tx) in list) Meta.ApplyPurchase(sku, tx, 0, isRestore: true);
                Save();
                Nav.Toast(list.Count > 0 ? "Satın alımlar geri yüklendi." : "Geri yüklenecek satın alım bulunamadı.");
            });
        }

        private static int PriceCents(string sku)
        {
            var s = Skus.UsdPrice(sku).Replace(" $", "").Replace(",", ".");
            return double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var d) ? (int)Math.Round(d * 100) : 0;
        }

        /// <summary>Ayarlar › Verilerimi sil (UAT PRV-07): yerel kayıt silinir, sunucuya silme isteği, ilk açılış akışı.</summary>
        public void DeleteAllData() => StartCoroutine(DeleteAllDataCo());

        private IEnumerator DeleteAllDataCo()
        {
            yield return Backend.DeleteAccount();
            Store.Delete();
            Meta = new Meta(new PlayerProfile { Language = Loc.SystemDefault() }, Config, Clock);
            ApplySettings();
            Nav.Show(new SplashScreen());
        }
    }

    /// <summary>Ekranı güvenli alana (çentik, ana çubuk) sığdırır.</summary>
    /// <summary>
    /// Duyarlı ölçek: 9:16'dan uzun telefonlarda genişlik esas (yatay taşma yok), daha geniş/kısa ekranlarda
    /// (tablet 3:4, katlanabilir) yükseklik esas alınır; böylece dikey yığınlar ekrandan taşmaz.
    /// </summary>
    public sealed class ScreenFit : MonoBehaviour
    {
        private int _w, _h;
        private CanvasScaler _s;
        private void Awake() => _s = GetComponent<CanvasScaler>();
        private void Update()
        {
            if (_s == null || (Screen.width == _w && Screen.height == _h) || Screen.height == 0) return;
            _w = Screen.width; _h = Screen.height;
            float aspect = (float)_w / _h;
            // 0.5625 = 9:16. Daha genişse yükseklik ağırlığı kademeli artar (0.62 ve üstünde tamamen yükseklik).
            _s.matchWidthOrHeight = Mathf.Clamp01((aspect - 0.5625f) / (0.62f - 0.5625f));
        }
    }

    public sealed class SafeArea : MonoBehaviour
    {
        private Rect _last;
        private void Update()
        {
            var sa = Screen.safeArea;
            if (sa == _last || Screen.width == 0) return;
            _last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
