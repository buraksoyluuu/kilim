// AdMob + UMP + ATT adaptörü (KILIM_ADMOB). Kimlikler: BuildScript.ConfigureAds / Resources/ads.json.
#if KILIM_ADMOB
using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>AdMob (mediation). Test ID'leri Google'ın herkese açık test birimleridir; yayında değiştir.</summary>
    public sealed class AdMobAdService : IAdService
    {
// Birim kimlikleri build anında Resources/ads.json'a yazılır (BuildScript.ConfigureAds, CI secret'ları);
        // yoksa Google'ın herkese açık test birimleri kullanılır.
        private static string RewardedId => Unit("rewarded",
#if UNITY_ANDROID
            "ca-app-pub-3940256099942544/5224354917");
#else
            "ca-app-pub-3940256099942544/1712485313");
#endif
        private static string InterstitialId => Unit("interstitial",
#if UNITY_ANDROID
            "ca-app-pub-3940256099942544/1033173712");
#else
            "ca-app-pub-3940256099942544/4411468910");
#endif

        /// <summary>Beta/test döneminde gerçek birim yerine Google test birimi (uzaktan ayar ads_test_mode=1).
        /// Kendi gerçek reklamına tıklamak AdMob politikasına aykırı; yayına kadar açık kalır.</summary>
        public static Func<bool> TestMode = () => false;

        private static string Unit(string kind, string test)
        {
            if (TestMode()) return test;
            var t = Resources.Load<TextAsset>("ads");
#if UNITY_ANDROID
            var key = "android_" + kind;
#else
            var key = "ios_" + kind;
#endif
            var m = t == null ? null : System.Text.RegularExpressions.Regex.Match(t.text, "\"" + key + "\"\\s*:\\s*\"([^\"]+)\"");
            return m != null && m.Success ? m.Groups[1].Value : test;
        }
        private RewardedAd _rewarded;
        private InterstitialAd _inter;
        private bool _personalized;

        public event Action<AdRevenue> Paid;

        private void Report(string format, string placement, string unit, AdValue v, ResponseInfo info)
        {
            if (v == null) return;
            string network = null;
            try { network = info?.GetLoadedAdapterResponseInfo()?.AdSourceName; } catch { }
            Paid?.Invoke(new AdRevenue
            {
                Format = format, Placement = placement, AdUnit = unit, Network = network ?? "admob",
                Value = v.Value / 1_000_000.0, Currency = v.CurrencyCode,
                Precision = v.Precision.ToString().ToLowerInvariant(),
            });
        }

        public void Initialize(bool personalized, bool underAge)
        {
            _personalized = personalized && !underAge;   // yalnız 18+ ve rıza
#pragma warning disable 618
            MobileAds.RaiseAdEventsOnUnityMainThread = true;   // geri çağrılar UI'ye dokunuyor
#pragma warning restore 618
            // Karma kitle: 18 altı (yaş bilinmiyorsa da) çocuk korumalı, kişiselleştirilmemiş, "G" içerik; 18+ normal (rızaya göre)
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                TagForChildDirectedTreatment = underAge ? TagForChildDirectedTreatment.True : TagForChildDirectedTreatment.False,
                TagForUnderAgeOfConsent = underAge ? TagForUnderAgeOfConsent.True : TagForUnderAgeOfConsent.False,
                MaxAdContentRating = underAge ? MaxAdContentRating.G : MaxAdContentRating.PG,
            });
            if (_inited) { EnsureUnits(); return; }
            if (_initStarted) return;
            _initStarted = true;
            MobileAds.Initialize(_ => { _inited = true; LoadRewarded(); LoadInterstitial(); });
        }

        private AdRequest Request()
        {
            var r = new AdRequest();
            if (!_personalized) r.Extras.Add("npa", "1");
            return r;
        }

        // Yükleme hatasında sessizce vazgeçme: artan aralıkla yeniden dene (5›60 sn); test modu değişirse birim yenilenir.
        private bool _loadingR, _loadingI, _inited, _initStarted;
        private int _failR, _failI;
        private string _unitR, _unitI;
        private static float Backoff(int n) => Mathf.Min(60f, 5f * (1 << Mathf.Min(n, 4)));

        private void LoadRewarded()
        {
            if (!_inited || _loadingR) return;
            _loadingR = true;
            _unitR = RewardedId;
            RewardedAd.Load(_unitR, Request(), (ad, err) =>
            {
                _loadingR = false;
                if (err == null && ad != null) { _rewarded = ad; _failR = 0; return; }
                Debug.LogWarning("[Ads] rewarded load failed: " + err?.GetMessage());
                App.I?.DelayGlobal(Backoff(_failR++), LoadRewarded);
            });
        }

        private void LoadInterstitial()
        {
            if (!_inited || _loadingI) return;
            _loadingI = true;
            _unitI = InterstitialId;
            InterstitialAd.Load(_unitI, Request(), (ad, err) =>
            {
                _loadingI = false;
                if (err == null && ad != null) { _inter = ad; _failI = 0; return; }
                Debug.LogWarning("[Ads] interstitial load failed: " + err?.GetMessage());
                App.I?.DelayGlobal(Backoff(_failI++), LoadInterstitial);
            });
        }

        /// <summary>Uzaktan ayar (test modu) sonradan gelirse yanlış birimle yüklenen reklamı at, doğrusunu yükle.</summary>
        private void EnsureUnits()
        {
            if (!_inited) return;
            if (_unitR != null && _unitR != RewardedId && !_loadingR) { _rewarded?.Destroy(); _rewarded = null; LoadRewarded(); }
            if (_unitI != null && _unitI != InterstitialId && !_loadingI) { _inter?.Destroy(); _inter = null; LoadInterstitial(); }
            if (_rewarded == null) LoadRewarded();
            if (_inter == null) LoadInterstitial();
        }

        public bool RewardedReady
        {
            get { EnsureUnits(); return _rewarded != null && _rewarded.CanShowAd(); }
        }

        public void ShowRewarded(string placement, Action<bool> done)
        {
            if (!RewardedReady) { done(false); return; }
            bool earned = false;
            var ad = _rewarded;
            _rewarded = null;
            var unit = _unitR;
            ad.OnAdPaid += v => Report("rewarded", placement, unit, v, ad.GetResponseInfo());
            ad.OnAdFullScreenContentClosed += () => { done(earned); ad.Destroy(); LoadRewarded(); };
            ad.OnAdFullScreenContentFailed += _ => { done(false); ad.Destroy(); LoadRewarded(); };
            ad.Show(_ => earned = true);
        }

        public void ShowInterstitial(string placement, Action<bool> done)
        {
            EnsureUnits();
            if (_inter == null || !_inter.CanShowAd()) { done(false); return; }
            var ad = _inter;
            _inter = null;
            var unit = _unitI;
            ad.OnAdPaid += v => Report("interstitial", placement, unit, v, ad.GetResponseInfo());
            ad.OnAdFullScreenContentClosed += () => { done(true); ad.Destroy(); LoadInterstitial(); };
            ad.OnAdFullScreenContentFailed += _ => { done(false); ad.Destroy(); LoadInterstitial(); };
            ad.Show();
        }
    }

    /// <summary>Google UMP (IAB TCF v2.2) + iOS ATT.</summary>
    public sealed class UmpConsentService : IConsentService
    {
        private bool _required;

        public UmpConsentService()
        {
            ConsentInformation.Update(new ConsentRequestParameters(), err =>
            {
                // AEA/İngiltere: rıza verildikten sonra da geri çekme girişi (gizlilik seçenekleri) gösterilmeli.
                _required = err == null && (ConsentInformation.ConsentStatus == ConsentStatus.Required
                    || ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required);
            });
        }

        public bool UmpRequired => _required;

        public void ShowUmpForm(Action<bool> personalizedAllowed)
        {
            if (ConsentInformation.ConsentStatus == ConsentStatus.Required)
                ConsentForm.LoadAndShowConsentFormIfRequired(err => App.Post(() => personalizedAllowed(err == null && ConsentInformation.CanRequestAds())));
            else
                ConsentForm.ShowPrivacyOptionsForm(err => App.Post(() => personalizedAllowed(err == null && ConsentInformation.CanRequestAds())));
        }

#if UNITY_IOS
        public bool AttSupported => true;
        public void RequestAtt(Action<bool> granted)
        {
            // Unity iOS 14 Advertising Support paketi: Unity.Advertisement.IosSupport
            // Geri çağrı iOS'un arka iş parçacığında gelir; doğrudan arayüze dokunmak çöktürüyordu (App Review 2.1).
            Unity.Advertisement.IosSupport.ATTrackingStatusBinding.RequestAuthorizationTracking(status =>
                App.Post(() => granted(status == (int)Unity.Advertisement.IosSupport.ATTrackingStatusBinding.AuthorizationTrackingStatus.AUTHORIZED)));
        }
#else
        public bool AttSupported => false;
        public void RequestAtt(Action<bool> granted) => granted(false);
#endif
    }
}
#endif
