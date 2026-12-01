using System.Collections.Generic;
using System;
using System.Collections;
using Kilim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Uygulama kökü. Boş bir sahnede Play'e basınca kendini kurar (sahne/prefab gerekmez).
    /// Akış: Açılış → Yaş → Rıza → (Öğretici) Ana. Spec 3 §1.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public static App I { get; private set; }

        public Meta Meta { get; private set; }
        public PlayerProfile Profile => Meta.Profile;
        public GameConfig Config { get; private set; }
        public TrustedClock Clock { get; private set; }
        public Levels Levels { get; private set; }
        public Navigator Nav { get; private set; }
        public Analytics Analytics { get; private set; }
        public IAdService Ads { get; private set; }
        public IIapService Iap { get; private set; }
        public IConsentService Consent { get; private set; }
        public ISaveStore Store { get; private set; }
        public Backend Backend { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("Kilim.App");
            DontDestroyOnLoad(go);
            go.AddComponent<App>();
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
            Analytics = new Analytics(new DebugAnalyticsSink(), () => Meta?.Profile);
#if KILIM_ADMOB
            AdMobAdService.TestMode = () => Meta != null && Meta.Config.AdsTestMode;
            Ads = new AdMobAdService();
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
            Backend = new Backend(this);
            ApplyLevelConfig();
            Backend.LoadCachedPacks();
            Levels.OnEndlessGenerated = (id, ms) => Analytics.Track("endless_level_generated", ("level", id), ("ms", (int)ms));
        }

        private void Start()
        {
            Analytics.Track("app_start", ("version", Application.version));
            Nav.Show(new SplashScreen());
            StartCoroutine(Backend.Startup());
            Application.logMessageReceived += OnLog;
            Push.Init();
            Push.ClearDelivered();
            StartCoroutine(Push.ConsumeOpened(OpenFromNotification));
        }

        /// <summary>Bildirimden açılış: splash/backend bittikten sonra ilgili ekrana gider.</summary>
        private void OpenFromNotification(string link)
        {
            if (string.IsNullOrEmpty(link)) return;
            Analytics.Track("notif_open", ("link", link));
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
                default: GoHome(); break;
            }
        }

        /// <summary>İlk kazanılan bölümden sonra bildirim izni bir kez istenir (açılışta değil).</summary>
        private void MaybeAskNotifications()
        {
            if (Profile.NotifAsked) return;
            Profile.NotifAsked = true;
            Save();
            StartCoroutine(Push.RequestPermission(ok => { Analytics.Track("notif_permission", ("granted", ok ? "1" : "0")); }));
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
            Loc.Set(Profile.Language);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && Meta != null) { Save(); Backend?.CloudSave(force: true); Push.Reschedule(Meta); }
            else if (!paused) Push.ClearDelivered();
            if (!paused && Backend != null && Backend.Online) StartCoroutine(Backend.SyncRefunds());
        }

        private void OnApplicationQuit() { if (Meta != null) { Profile.FirstSessionDone = true; Save(); Backend?.CloudSave(force: true); Push.Reschedule(Meta); } }

        // ---------------------------------------------------------------
        // Kanvas
        // ---------------------------------------------------------------

        /// <summary>UI kamerası (kalite ≥1); Overlay modunda null. Ekran→UI dönüşümlerinde kullanılır.</summary>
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
            var safe = Ui.Rect(canvasGo.transform, "SafeArea").Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            Nav = new Navigator(this, safe, (RectTransform)canvasGo.transform);
            var fxLayer = Ui.Rect(canvasGo.transform, "Fx").Stretch();   // en üstte: parçacıklar modal/toast üstünde de görünür
            Particles.Init(fxLayer);
            Juice.Init(Nav.ScreenLayer);
            vig.SetAsFirstSibling();
            bg.SetAsFirstSibling();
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
            yield return new WaitForSecondsRealtime(s);
            if (owner != null && owner.Closed) yield break;
            try { a?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }   // bir gecikmeli iş hata verirse oyun akışı sürsün (rapor yine gider)
        }

        /// <summary>Rıza tamamlanınca SDK'ları başlatır (UAT PRV-02: rızadan önce başlamaz).</summary>
        public void InitSdksAfterConsent(bool umpPersonalized)
        {
            bool personalized = AdPolicy.PersonalizedAdsAllowed(Profile, umpPersonalized);
            Ads.Initialize(personalized, Profile.Age != AgeBand.Adult);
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

        public void GoHome() => Nav.Show(new HomeScreen());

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
            Analytics.Track("level_start", ("level", level.Id), ("tier", LevelData.TierName(level.Tier)), ("attempt", run.Attempt), ("region", level.Region));
            Nav.Show(new GameScreen(run));
        }

        /// <summary>
        /// Bölüm öncesi: (1) aynı bölümde eşik kadar kayıp → ücretsiz ipucu / kolay mod önerisi (churn önleme),
        /// (2) zor/zorlu bölümde rozet + güçlendirici teklifi. Bir pencere açtıysa true; seçimden sonra then() çağrılır.
        /// </summary>
        private bool PreLevel(LevelData level, Action then)
        {
            var cfg = Config;
            if (Meta.ShouldOfferChurnHelp(level.Id))
            {
                Analytics.Track("churn_offer", ("level", level.Id), ("tier", LevelData.TierName(level.Tier)));
                Nav.Choice(Loc.T($"Bölüm {level.Id} zorladı mı?"), "Sana yardım edelim: bir ücretsiz ipucu ya da kolay mod (daha uzun süre, daha az düğüm).", new (string, Action)[]
                {
                    ("Ücretsiz ipucu al", () => { Meta.AcceptChurnHelp(level.Id, "hint"); Save(); Analytics.Track("churn_accept", ("level", level.Id), ("choice", "hint")); then(); }),
                    ("Kolay modu aç", () => { Meta.AcceptChurnHelp(level.Id, "easy"); Save(); Analytics.Track("churn_accept", ("level", level.Id), ("choice", "easy")); then(); }),
                    ("Böyle devam", () => { Meta.AcceptChurnHelp(level.Id, "none"); Save(); then(); }),
                });
                return true;
            }
            if (cfg.TierOn && level.IsHardTier && (cfg.TierBadgeOn || cfg.TierBoosterOfferOn))
            {
                bool boss = level.Tier == LevelTier.Boss, extreme = level.Tier == LevelTier.Extreme, ultra = level.Tier == LevelTier.Ultra;
                var card = Nav.Modal();
                var rib = Ui.Box(card, "HardRibbon", ultra ? Theme.Hex("1A1010") : extreme ? Theme.Hex("6A2C7A") : boss ? Theme.Ink : Theme.Primary, -1, 92);
                Ui.Round(rib, 1f, Art.Pill);
                var rt = Ui.Label(rib.transform, ultra ? "ULTRA ZOR BÖLÜM" : extreme ? "EKSTRA ZOR BÖLÜM" : boss ? "ZORLU BÖLÜM" : "ZOR BÖLÜM", 52,
                                  ultra ? Theme.Hex("FF5A4A") : boss || extreme ? Theme.Gold : Color.white, TextAnchor.MiddleCenter, true);
                if (ultra || extreme)
                {
                    Ui.Label(card, ultra ? "Büyük tahta, 5 renk, çok düğüm, kısa süre. Gerçek ustalar için." : "Daha büyük tahta, daha çok renk ve düğüm, daha kısa süre.", 32, Theme.Muted);
                    Juice.Shake(10f, 0.3f);
                }
                ((RectTransform)rt.transform).Stretch();
                Fx.PopIn(rib.transform, 0.4f);
                int pct = cfg.TierBonusPct(level.Tier);
                Ui.Label(card, Loc.T($"Bölüm {level.Id} · kazanırsan +%{pct} coin"), 38, Theme.Ink, TextAnchor.MiddleCenter, true);
                if (cfg.TierBoosterOfferOn)
                {
                    Ui.Label(card, "Güçlendiricini hazırla:", 32, Theme.Muted);
                    var row = Ui.HStack(card, 12, 0, TextAnchor.MiddleCenter, 120);
                    var w = Meta.Wallet;
                    foreach (var b in new[] { Booster.Undo, Booster.SingleStitch })
                    {
                        if (!w.IsUnlocked(b)) continue;
                        var bb = b;
                        int price = cfg.Economy.BoosterPrice[b];
                        Button btn = null;
                        btn = Ui.Button(row, Loc.T($"{GameScreen.BoosterName(b)} +1 · ● {price}"), () =>
                        {
                            if (!w.TrySpend(price)) { CoinPacks.Show(this, price - w.Coins, null); return; }
                            w.AddBooster(bb, 1);
                            Save();
                            Audio.Play("coin");
                            Analytics.Track("booster_preoffer_bought", ("level", level.Id), ("type", bb.ToString()), ("coins", price));
                            Fx.Pop(btn.transform, 1.15f);
                        }, Theme.Panel, Theme.Ink, 110, 32);
                    }
                    if (row.childCount == 0) UnityEngine.Object.Destroy(row.gameObject);
                }
                Ui.Button(card, "Başla", () => { Nav.Close(card); then(); }, Theme.Primary, Color.white, 130, 44);
                Ui.Button(card, "Vazgeç", () => Nav.Close(card), Theme.Neutral, Theme.Ink, 100, 32);
                Audio.Play("unlock");
                return true;
            }
            return false;
        }

        /// <summary>Uzak ayardaki paket/sonsuz mod ayarlarını bölüm kaydına uygular.</summary>
        public void ApplyLevelConfig()
        {
            Levels.EndlessOn = Config.EndlessOn;
            Levels.EndlessBudgetMs = Config.EndlessBudgetMs;
        }

        /// <summary>Bölümden vazgeçme/kayıp: can kuralı + level_end olayı tek yerden.</summary>
        public void GiveUp(LevelRun run, string result, bool timedOut = false)
        {
            bool free = Meta.LossIsFree(run, timedOut);
            Meta.GiveUp(run, timedOut);
            TrackLevelEnd(run, result);
            if (run.IsDaily || Meta.Lives.Unlimited) return;
            // Can kaybı görünür olsun: oyun ekranında −1 animasyonu + her yoldan (sonuç ekranı dahil) kısa bildirim
            if (Nav.Current is GameScreen g) g.OnLifeResolved(free);
            Nav.Toast(free ? Loc.T("Bu bölümde can gitmedi") : Loc.T($"−1 ❤ · Kalan can: {Meta.Lives.Count}"));
        }

        public void TrackLevelEnd(LevelRun run, string result)
        {
            if (run == null || run.IsDaily) return;
            Analytics.Track("level_end", ("level", run.Level.Id), ("tier", LevelData.TierName(run.Level.Tier)), ("attempt", run.Attempt),
                ("result", result), ("boosters_used", run.BoostersUsed.Count), ("continues", run.Ladder.ContinuesTaken));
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
        public void LeaveWin(int levelWon, Action then)
        {
            var next = then;
            then = () => { next?.Invoke(); MaybeAskNotifications(); };
            var block = Meta.Ads.CanShowInterstitial(Profile, levelWon, cameFromFail: false);
            if (block == InterstitialBlock.AfterRewarded)
            {
                Meta.Ads.OnInterstitialSkipped(Profile);
                Analytics.Track("ad_interstitial", ("placement", "win_exit"), ("result", "skipped_after_rewarded"), ("gate", Meta.Ads.GateFor(Profile.CurrentLevel)));
                Save();
            }
            if (block != InterstitialBlock.None) { then?.Invoke(); return; }
            Ads.ShowInterstitial("win_exit", shown =>
            {
                Analytics.Track("ad_interstitial", ("placement", "win_exit"), ("result", shown ? "shown" : "not_ready"), ("gate", Meta.Ads.GateFor(Profile.CurrentLevel)));
                if (!shown) { then?.Invoke(); return; } // kapı açık kalır; sonraki çıkışta yeniden denenir
                Meta.Ads.OnInterstitialShown(Profile);
                Save();
                then?.Invoke();
                if (Meta.Ads.ShouldOfferNoAds(Profile))
                {
                    Profile.NoAdsOfferShown = true;
                    Save();
                    Nav.Confirm("Reklamsız oyna", "Tam ekran reklamları kalıcı olarak kapat. Ödüllü reklamlar isteğe bağlı kalır.",
                        $"Reklamsız · {Iap.LocalizedPrice(Skus.NoAds)}", () => Buy(Skus.NoAds, "noads_offer"), "Şimdi değil", null);
                }
            });
        }

        public void LeaveWinToHome(int levelWon) => LeaveWin(levelWon, GoHome);

        // ---------------------------------------------------------------
        // Satın alma
        // ---------------------------------------------------------------

        /// <summary>Genç profilinde ek "gerçek para" onayı (Spec 2 §5), sonra mağaza.</summary>
        public void Buy(string sku, string source, Action onGranted = null)
        {
            Analytics.Track("iap_view", ("sku", sku), ("source", source));
            if (Profile.Age == AgeBand.Teen)
            {
                Nav.Confirm("Bu satın alma gerçek para", $"{Iap.LocalizedPrice(sku)} ödenecek. Emin misin?",
                    "Evet, satın al", () => DoBuy(sku, source, onGranted), "Vazgeç", null);
            }
            else DoBuy(sku, source, onGranted);
        }

        private bool _purchaseInFlight;

        private void DoBuy(string sku, string source, Action onGranted)
        {
            if (_purchaseInFlight) return; // çift dokunma (UAT IAP-11)
            _purchaseInFlight = true;
            Iap.Purchase(sku, (status, tx) =>
            {
                _purchaseInFlight = false;
                Analytics.Track("iap_result", ("sku", sku), ("source", source), ("result", status.ToString()));
                switch (status)
                {
                    case IapStatus.Success:
                        Grant(sku, tx);
                        onGranted?.Invoke();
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

        /// <summary>Sunucu doğrulaması (backend varsa) → teslim. Doğrulanamayan makbuz teslim edilmez.</summary>
        private void Grant(string sku, string tx)
        {
            Backend.VerifyPurchase(sku, tx, (valid, granted) =>
            {
                if (!valid) { Nav.Toast("Satın alma doğrulanamadı. Destek ile iletişime geç."); return; }
                if (!granted) { Nav.Toast("Bu satın alma zaten teslim edilmiş."); return; }
                GrantLocal(sku, tx);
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
