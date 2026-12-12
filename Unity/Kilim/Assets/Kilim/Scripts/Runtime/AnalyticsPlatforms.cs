// Analitik/atıf platformları. Varsayılan derlemede kapalı; yapılandırma dosyaları gelince BuildScript açar:
//   KILIM_FIREBASE → Firebase Analytics (google-services.json / GoogleService-Info.plist)
//   KILIM_META     → Facebook SDK for Unity (Meta App ID + Client Token)
// Kendi olay adlarımız aynen gider; reklam algoritmalarının tanıdığı olaylar ayrıca standart adla da gönderilir.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>Platformdan bağımsız olay adı eşlemesi (birim test edilebilir).</summary>
    public static class StandardEvents
    {
        public static bool IsSuccessfulPurchase(string name, Dictionary<string, object> p) =>
            name == "iap_result" && Str(p, "result") == "Success" && p.ContainsKey("value") && !string.IsNullOrEmpty(Str(p, "currency"));

        public static string Str(Dictionary<string, object> p, string k) => p != null && p.TryGetValue(k, out var v) && v != null ? v.ToString() : "";

        public static double Num(Dictionary<string, object> p, string k)
        {
            if (p == null || !p.TryGetValue(k, out var v) || v == null) return 0;
            try { return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return 0; }
        }

        /// <summary>Firebase kuralları: ad ≤ 40, parametre adı ≤ 40, metin değeri ≤ 100, en çok 25 parametre.</summary>
        public static string Clip(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n);
    }

#if KILIM_FIREBASE
    /// <summary>
    /// Firebase Analytics. Rıza yoksa Consent Mode: analytics_storage=denied → SDK kimliksiz, toplu ölçüm yapar (KVKK açık rıza
    /// gerektirmeyen anonim veri). 18 altı ve kişiselleştirme izni yoksa reklam sinyalleri kapalı. Satın alma geliri Firebase'de
    /// otomatik "in_app_purchase" ile ölçülür; ayrıca "purchase" gönderilmez (gelir iki kez sayılmasın).
    /// </summary>
    public sealed class FirebaseAnalyticsSink : IAnalyticsSink
    {
        private readonly Func<bool> _anonymousOn;
        private bool _ready, _failed;
        private readonly Queue<(string, Firebase.Analytics.Parameter[])> _pending = new Queue<(string, Firebase.Analytics.Parameter[])>();
        private AnalyticsContext? _ctx;

        public FirebaseAnalyticsSink(Func<bool> anonymousOn)
        {
            _anonymousOn = anonymousOn;
            Firebase.Extensions.TaskExtension.ContinueWithOnMainThread(Firebase.FirebaseApp.CheckAndFixDependenciesAsync(), t =>
            {
                {
                    if (t.Result != Firebase.DependencyStatus.Available) { _failed = true; Debug.LogWarning("[Firebase] " + t.Result); return; }
                    _ready = true;
                    if (_ctx.HasValue) Apply(_ctx.Value);
                    while (_pending.Count > 0) { var (n, ps) = _pending.Dequeue(); Firebase.Analytics.FirebaseAnalytics.LogEvent(n, ps); }
                }
            });
        }

        public bool AcceptsAnonymous => _anonymousOn();

        public void ConsentChanged(AnalyticsContext ctx)
        {
            _ctx = ctx;
            if (_ready) Apply(ctx);
        }

        private void Apply(AnalyticsContext c)
        {
#if KILIM_QA
            // Test APK'sı (CI emülatörü): SDK başlar ve tüm çağrılar çalışır (çökme kapsamı korunur) ama veri yüklenmez;
            // emülatör koşuları gerçek oyuncu gibi sayılıp raporları kirletmesin. AAB ve iOS'ta bu tanım yok.
            Firebase.Analytics.FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
#else
            Firebase.Analytics.FirebaseAnalytics.SetAnalyticsCollectionEnabled(c.AgeKnown && c.Consent);   // 12.12: yalnız Ayarlar'dan açık rızayla; huni ölçümü kendi anonim sayaçlarımızda
#endif
            Firebase.Analytics.FirebaseAnalytics.SetConsent(new Dictionary<Firebase.Analytics.ConsentType, Firebase.Analytics.ConsentStatus>
            {
                { Firebase.Analytics.ConsentType.AnalyticsStorage, c.Consent ? Firebase.Analytics.ConsentStatus.Granted : Firebase.Analytics.ConsentStatus.Denied },
                { Firebase.Analytics.ConsentType.AdStorage, c.AdPersonalization ? Firebase.Analytics.ConsentStatus.Granted : Firebase.Analytics.ConsentStatus.Denied },
                { Firebase.Analytics.ConsentType.AdUserData, c.AdPersonalization ? Firebase.Analytics.ConsentStatus.Granted : Firebase.Analytics.ConsentStatus.Denied },
                { Firebase.Analytics.ConsentType.AdPersonalization, c.AdPersonalization ? Firebase.Analytics.ConsentStatus.Granted : Firebase.Analytics.ConsentStatus.Denied },
            });
            Firebase.Analytics.FirebaseAnalytics.SetUserProperty("allow_personalized_ads", c.AdPersonalization ? "true" : "false");
            Firebase.Analytics.FirebaseAnalytics.SetUserProperty("age_band", c.Adult ? "adult" : "teen");
            if (!c.Consent) Firebase.Analytics.FirebaseAnalytics.SetUserId(null);
        }

        public void Send(string name, Dictionary<string, object> props, AnalyticsContext ctx)
        {
            if (_failed || !ctx.AgeKnown) return;
            if (ctx.Consent && props.TryGetValue("pid", out var pid) && _ready) Firebase.Analytics.FirebaseAnalytics.SetUserId(pid?.ToString());
            Log(name, props);
            switch (name)
            {
                case "level_start":
                    Log("level_start", new Dictionary<string, object> { { "level_name", "L" + StandardEvents.Str(props, "level") } }, raw: true); break;
                case "level_end":
                    Log("level_end", new Dictionary<string, object> { { "level_name", "L" + StandardEvents.Str(props, "level") },
                        { "success", StandardEvents.Str(props, "result") == "win" ? "true" : "false" } }, raw: true); break;
                case "ad_impression": break;        // zaten standart ad ve parametreler (aşağıda eşlenir)
            }
        }

        private void Log(string name, Dictionary<string, object> props, bool raw = false)
        {
            // Kendi "level_start/level_end" adlarımız standartla çakışır: özgün olay kilim_ önekiyle gider, standart sürüm ayrıca.
            if (!raw && (name == "level_start" || name == "level_end")) name = "kilim_" + name;
            var ps = new List<Firebase.Analytics.Parameter>();
            foreach (var kv in props)
            {
                if (kv.Key == "pid" || ps.Count >= 25) continue;
                var k = StandardEvents.Clip(Map(name, kv.Key), 40);
                switch (kv.Value)
                {
                    case int i: ps.Add(new Firebase.Analytics.Parameter(k, (long)i)); break;
                    case long l: ps.Add(new Firebase.Analytics.Parameter(k, l)); break;
                    case float f: ps.Add(new Firebase.Analytics.Parameter(k, (double)f)); break;
                    case double d: ps.Add(new Firebase.Analytics.Parameter(k, d)); break;
                    case bool b: ps.Add(new Firebase.Analytics.Parameter(k, b ? 1L : 0L)); break;
                    case null: break;
                    default: ps.Add(new Firebase.Analytics.Parameter(k, StandardEvents.Clip(kv.Value.ToString(), 100))); break;
                }
            }
            if (name == "ad_impression") ps.Add(new Firebase.Analytics.Parameter("ad_platform", "AdMob"));
            var arr = ps.ToArray();
            name = StandardEvents.Clip(name, 40);
            if (_ready) Firebase.Analytics.FirebaseAnalytics.LogEvent(name, arr);
            else if (_pending.Count < 200) _pending.Enqueue((name, arr));
        }

        /// <summary>ad_impression parametreleri Firebase'in tanıdığı adlara (gelir raporları ve ROAS için).</summary>
        private static string Map(string evt, string key)
        {
            if (evt != "ad_impression") return key;
            switch (key) { case "ad_unit": return "ad_unit_name"; default: return key; }
        }
    }
#endif

#if KILIM_META
    /// <summary>
    /// Meta (Facebook) SDK: yalnızca yetişkin + KVKK rızası olan oyuncuda başlar ve olay gönderir. Otomatik olay kaydı ve reklam
    /// kimliği toplama build'de kapalı (BuildScript), rızadan sonra açılır. iOS'ta reklam izleme ATT iznine bağlı.
    /// </summary>
    public sealed class MetaAnalyticsSink : IAnalyticsSink
    {
        private bool _allowed, _initStarted;
        private const string AppId = "1822939382264357";

        public bool AcceptsAnonymous => false;

        public void ConsentChanged(AnalyticsContext ctx)
        {
            _allowed = ctx.Adult && ctx.Consent;
            if (!_allowed)
            {
                if (Facebook.Unity.FB.IsInitialized) { Facebook.Unity.FB.Mobile.SetAutoLogAppEventsEnabled(false); Facebook.Unity.FB.Mobile.SetAdvertiserIDCollectionEnabled(false); }
                return;
            }
            void Configure()
            {
                Facebook.Unity.FB.Mobile.SetAutoLogAppEventsEnabled(false);   // satın almaları biz gönderiyoruz (çift sayılmasın)
                Facebook.Unity.FB.Mobile.SetAdvertiserIDCollectionEnabled(ctx.AdPersonalization);
                // iOS'ta izleme izni SDK tarafından ATT durumundan okunur (SetAdvertiserTrackingEnabled SDK 17+ yok).
#if !KILIM_QA
                Facebook.Unity.FB.ActivateApp();     // test APK'sında kurulum/oturum Meta'ya bildirilmez
#endif
            }
            if (Facebook.Unity.FB.IsInitialized) { Configure(); return; }
            if (_initStarted) return;
            // App ID ve Client Token doğrudan verilir (ayar dosyasına güvenilmez): token yoksa iOS SDK'sı açılışta çöker,
            // o yüzden token yoksa Meta hiç başlatılmaz.
            var t = Resources.Load<TextAsset>("meta_sdk");
            var token = t != null ? t.text.Trim() : "";
            if (token.Length == 0) { Debug.LogWarning("[Meta] client token yok, Meta kapalı"); return; }
            _initStarted = true;
            Facebook.Unity.FB.Init(AppId, token, true, true, true, false, true, null, "en_US", null, Configure);
        }

        public void Send(string name, Dictionary<string, object> props, AnalyticsContext ctx)
        {
            if (!_allowed || !ctx.Adult || !ctx.Consent || !Facebook.Unity.FB.IsInitialized) return;
#if KILIM_QA
            return;     // test APK'sı: Meta SDK başlar (çökme kapsamı) ama olay gönderilmez
#else
            if (StandardEvents.IsSuccessfulPurchase(name, props))
            {
                Facebook.Unity.FB.LogPurchase((decimal)StandardEvents.Num(props, "value"), StandardEvents.Str(props, "currency"),
                    new Dictionary<string, object> { { Facebook.Unity.AppEventParameterName.ContentID, StandardEvents.Str(props, "sku") } });
                return;
            }
            switch (name)
            {
                case "level_win":
                    Facebook.Unity.FB.LogAppEvent(Facebook.Unity.AppEventName.AchievedLevel, null,
                        new Dictionary<string, object> { { Facebook.Unity.AppEventParameterName.Level, StandardEvents.Str(props, "level") } });
                    break;
                case "tutorial_complete":
                    Facebook.Unity.FB.LogAppEvent(Facebook.Unity.AppEventName.CompletedTutorial, null,
                        new Dictionary<string, object> { { Facebook.Unity.AppEventParameterName.Success, "1" } });
                    break;
                case "ad_impression":
                    Facebook.Unity.FB.LogAppEvent("AdImpression", (float)StandardEvents.Num(props, "value"),
                        new Dictionary<string, object> { { Facebook.Unity.AppEventParameterName.Currency, StandardEvents.Str(props, "currency") },
                            { "ad_type", StandardEvents.Str(props, "ad_format") } });
                    break;
                case "level_start": case "level_fail": case "iap_view": case "rv_completed": case "room_completed": case "decor_purchased":
                    var d = new Dictionary<string, object>();
                    foreach (var kv in props) if (kv.Key != "pid" && kv.Value != null) d[kv.Key] = kv.Value.ToString();
                    Facebook.Unity.FB.LogAppEvent(name, null, d);    // kitle ve optimizasyon için seçili özel olaylar
                    break;
            }
#endif
        }
    }
#endif
}
