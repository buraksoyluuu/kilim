using System;
using System.Collections.Generic;
using System.IO;
using Kilim.Core;
using UnityEngine;

namespace Kilim.Game
{
    // =====================================================================
    // Kayıt
    // =====================================================================

    public interface ISaveStore
    {
        string Load();
        void Save(string json);
        void Delete();
    }

    /// <summary>Atomik dosya kaydı: önce .tmp yazılır, sonra yer değiştirilir (yarıda kesilen yazma kaydı bozmaz).</summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private readonly string _path;
        public FileSaveStore(string fileName = "kilim_save.json")
        {
            _path = Path.Combine(Application.persistentDataPath, fileName);
        }

        public string Load()
        {
            try { return File.Exists(_path) ? File.ReadAllText(_path) : null; }
            catch (Exception e) { Debug.LogError($"[Kilim] Kayıt okunamadı: {e.Message}"); return null; }
        }

        public void Save(string json)
        {
            var tmp = _path + ".tmp";
            try
            {
                File.WriteAllText(tmp, json);
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch (Exception e) { Debug.LogError($"[Kilim] Kayıt yazılamadı: {e.Message}"); }
        }

        public void Delete()
        {
            try { if (File.Exists(_path)) File.Delete(_path); }
            catch (Exception e) { Debug.LogError($"[Kilim] Kayıt silinemedi: {e.Message}"); }
        }
    }

    // =====================================================================
    // Reklam
    // =====================================================================

    public interface IAdService
    {
        /// <summary>SDK'yı rıza sonrası başlatır. Genç profilinde kişiselleştirilmemiş istek (UAT PRV-05).</summary>
        void Initialize(bool personalized, bool childDirectedOrUnderAge);
        /// <summary>Gösterim başına gelir (AdMob OnAdPaid). Mock'ta hiç tetiklenmez.</summary>
        event Action<AdRevenue> Paid;
        bool RewardedReady { get; }
        /// <summary>done(true) yalnızca ödül kazanıldığında; erken kapatma/yükleme hatası = false (UAT ADS-12).</summary>
        void ShowRewarded(string placement, Action<bool> done);
        /// <summary>done(shown): reklam gerçekten gösterildiyse true (yüklenmemiş/hazır değilse false).</summary>
        void ShowInterstitial(string placement, Action<bool> done);
    }

    /// <summary>Editör/test reklamı: gerçek SDK yerine test penceresi açar. Gerçek ağ: AdMobAdService (KILIM_ADMOB).</summary>
    public sealed class MockAdService : IAdService
    {
        private readonly App _app;
        public bool Initialized { get; private set; }
        public bool Personalized { get; private set; }
        public MockAdService(App app) { _app = app; }
#pragma warning disable 67
        public event Action<AdRevenue> Paid;
#pragma warning restore 67

        public void Initialize(bool personalized, bool underAge)
        {
            Initialized = true;
            Personalized = personalized && !underAge;
            Debug.Log($"[Kilim][Ads] init personalized={Personalized} underAge={underAge}");
        }

        public bool RewardedReady => Initialized;

        public void ShowRewarded(string placement, Action<bool> done)
        {
            if (!Initialized) { done(false); return; }
            _app.Nav.Confirm("Test reklamı (ödüllü)", $"Yerleşim: {placement}\nGerçek cihazda burada reklam oynar.",
                "Sonuna kadar izle", () => done(true), "Erken kapat", () => done(false));
        }

        public void ShowInterstitial(string placement, Action<bool> done)
        {
            if (!Initialized) { done(false); return; }
            _app.Nav.Confirm("Test reklamı (tam ekran)", $"Yerleşim: {placement}", "Kapat", () => done(true), null, null);
        }
    }

    // =====================================================================
    // Satın alma
    // =====================================================================

    public enum IapStatus { Success, Cancelled, Pending, Failed }

    public interface IIapService
    {
        void Initialize(Action<string, string> onDeferredSuccess);
        string LocalizedPrice(string sku);
        /// <summary>Mağazanın verdiği sayısal fiyat ve ISO para birimi (gelir ölçümü). Bilinmiyorsa false.</summary>
        bool TryPrice(string sku, out decimal price, out string currency);
        /// <summary>done(status, transactionId). Bekleyen ödeme (Android ertelenmiş) sonradan onDeferredSuccess ile gelir.</summary>
        void Purchase(string sku, Action<IapStatus, string> done);
        void Restore(Action<List<(string sku, string tx)>> done);
    }

    /// <summary>Editör/test mağazası. Gerçek mağaza: UnityIapService (KILIM_UNITY_IAP) + sunucu makbuz doğrulama.</summary>
    public sealed class MockIapService : IIapService
    {
        private readonly App _app;
        private Action<string, string> _deferred;
        private readonly List<(string, string)> _owned = new List<(string, string)>();
        public MockIapService(App app) { _app = app; }

        public void Initialize(Action<string, string> onDeferredSuccess) => _deferred = onDeferredSuccess;

        public string LocalizedPrice(string sku) => Skus.FallbackPrice(sku, Region.IsTurkey);
        public bool TryPrice(string sku, out decimal price, out string currency) { price = 0; currency = null; return false; }

        public void Purchase(string sku, Action<IapStatus, string> done)
        {
            var tx = "test-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            _app.Nav.Choice("Test satın alma", $"{sku}\n{LocalizedPrice(sku)}", new (string, Action)[]
            {
                ("Satın al", () =>
                {
                    if (!Skus.IsConsumable(sku)) _owned.Add((sku, tx));
                    done(IapStatus.Success, tx);
                }),
                ("Bekleyen ödeme (5 sn)", () =>
                {
                    done(IapStatus.Pending, null);
                    _app.DelayGlobal(5f, () => _deferred?.Invoke(sku, tx));
                }),
                ("İptal", () => done(IapStatus.Cancelled, null)),
            });
        }

        public void Restore(Action<List<(string sku, string tx)>> done) => done(new List<(string, string)>(_owned));
    }

    // =====================================================================
    // Analitik (rıza kapısı)
    // =====================================================================

    /// <summary>Olayın gönderildiği bağlam: sink'ler rıza ve yaşa göre kendisi karar verir.</summary>
    public struct AnalyticsContext
    {
        /// <summary>KVKK açık rızası (analitik). false ise olay anonim (kimliksiz) gelir.</summary>
        public bool Consent;
        /// <summary>Yaş kapısı geçildi (genç ya da yetişkin). Bilinmiyor/engelli (13 altı) iken hiçbir ölçüm yapılmaz.</summary>
        public bool AgeKnown;
        /// <summary>Yetişkin (18+). Reklam/atıf platformları (Meta) yalnızca yetişkinlerde çalışır.</summary>
        public bool Adult;
        /// <summary>Kişiselleştirilmiş reklam izni (UMP/ATT sonucu, yalnızca yetişkin).</summary>
        public bool AdPersonalization;
    }

    public interface IAnalyticsSink
    {
        /// <summary>Rıza yokken de (kimliksiz, toplu ölçüm) olay kabul eder mi. Firebase Consent Mode: evet; Meta: hayır.</summary>
        bool AcceptsAnonymous { get; }
        void Send(string name, Dictionary<string, object> props, AnalyticsContext ctx);
        /// <summary>Rıza/yaş değişti (onboarding sonu, ayarlar).</summary>
        void ConsentChanged(AnalyticsContext ctx);
    }

    public sealed class DebugAnalyticsSink : IAnalyticsSink
    {
        public bool AcceptsAnonymous => true;
        public void Send(string name, Dictionary<string, object> props, AnalyticsContext ctx) =>
            Debug.Log($"[Kilim][Analytics] {name}{(ctx.Consent ? "" : " (anonim)")} {MiniJson.Serialize(props)}");
        public void ConsentChanged(AnalyticsContext ctx) =>
            Debug.Log($"[Kilim][Analytics] consent analytics={ctx.Consent} adult={ctx.Adult} ads={ctx.AdPersonalization}");
    }

    /// <summary>
    /// KVKK açık rızası yoksa olaylar yalnızca anonim kabul eden sink'lere, oyuncu kimliği olmadan gider (Firebase Consent Mode:
    /// analytics_storage=denied › kimliksiz toplu ölçüm). Yaş kapısı geçilmeden (Unknown/Blocked) hiçbir şey gönderilmez,
    /// yalnızca teknik olaylar hariç. Olay adları Spec 3 §2; platform standart adlarına eşleme sink'lerde.
    /// </summary>
    public sealed class Analytics
    {
        private static readonly HashSet<string> Technical = new HashSet<string> { "app_start", "crash", "iap_result", "age_gate" };
        private readonly List<IAnalyticsSink> _sinks = new List<IAnalyticsSink>();
        private readonly Func<PlayerProfile> _profile;
        private Func<bool> _adPersonalized = () => false;

        public Analytics(Func<PlayerProfile> profile, params IAnalyticsSink[] sinks) { _profile = profile; _sinks.AddRange(sinks); }

        public void AddSink(IAnalyticsSink sink) { _sinks.Add(sink); Safe(() => sink.ConsentChanged(Context()), sink); }

        /// <summary>Analitik asla oyun akışını kesmez: bir SDK hata fırlatırsa yutulur ve o sink devre dışı kalır.</summary>
        private void Safe(Action a, IAnalyticsSink s)
        {
            try { a(); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Analytics] " + s.GetType().Name + " kapatıldı: " + e); _sinks.Remove(s); }
        }
        public void SetAdPersonalization(Func<bool> f) { _adPersonalized = f ?? (() => false); }

        public AnalyticsContext Context()
        {
            var p = _profile();
            bool adult = p != null && p.Age == AgeBand.Adult;
            return new AnalyticsContext
            {
                Consent = p != null && p.ConsentDone && p.AnalyticsConsent,
                Adult = adult,
                AgeKnown = p != null && (p.Age == AgeBand.Adult || p.Age == AgeBand.Teen),
                AdPersonalization = adult && _adPersonalized(),
            };
        }

        /// <summary>Rıza ekranı/ayarlar sonrası çağrılır: SDK'lar rıza durumunu günceller.</summary>
        public void RefreshConsent()
        {
            var c = Context();
            foreach (var s in _sinks.ToArray()) Safe(() => s.ConsentChanged(c), s);
        }

        /// <summary>Her olayda çağrılır (para akışı kaydı, harcamanın nedenini aynı karedeki olaydan okur).</summary>
        public event Action<string> Tracked;

        /// <summary>Anonim sayaçlar için (Metrics): olay adı + özellikler; kimlik ve rıza durumundan bağımsız, kişisel veri yok.</summary>
        public event Action<string, (string k, object v)[]> TrackedProps;

        public void Track(string name, params (string k, object v)[] props)
        {
            try { Tracked?.Invoke(name); } catch (Exception) { }
            try { TrackedProps?.Invoke(name, props); } catch (Exception) { }
            var p = _profile();
            var ctx = Context();
            bool ageKnown = p != null && (p.Age == AgeBand.Adult || p.Age == AgeBand.Teen);
            if (!ageKnown && !Technical.Contains(name)) return;
            foreach (var s in _sinks.ToArray())
            {
                if (!ctx.Consent && !s.AcceptsAnonymous && !Technical.Contains(name)) continue;
                var d = new Dictionary<string, object>();
                foreach (var (k, v) in props) d[k] = v;
                if (ctx.Consent && p != null) d["pid"] = p.PlayerId;
                Safe(() => s.Send(name, d, ctx), s);
            }
        }
    }

    /// <summary>Reklam gösterim geliri (AdMob OnAdPaid). Value: para birimi cinsinden (mikro değil).</summary>
    public struct AdRevenue
    {
        public string Format;      // rewarded | interstitial
        public string Placement;
        public string AdUnit;
        public string Network;     // mediation ağı (varsa)
        public double Value;
        public string Currency;
        public string Precision;   // estimated | publisher_provided | precise | unknown
    }

    // =====================================================================
    // Rıza (UMP / ATT)
    // =====================================================================

    /// <summary>Cihaz bölgesi: Türkiye'de fiyatlar her yerde TL gösterilir.</summary>
    public static class Region
    {
        public static bool IsTurkey
        {
            get
            {
                try { if (System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName == "TR") return true; } catch { }
                return Application.systemLanguage == SystemLanguage.Turkish;
            }
        }
    }

    public interface IConsentService
    {
        /// <summary>AB/İngiltere'de UMP formu gerekir mi (cihaz bölgesi / UMP isteği).</summary>
        bool UmpRequired { get; }
        void ShowUmpForm(Action<bool> personalizedAllowed);
        bool AttSupported { get; }
        void RequestAtt(Action<bool> granted);
    }

    public sealed class MockConsentService : IConsentService
    {
        private readonly App _app;
        public MockConsentService(App app) { _app = app; }

        public bool UmpRequired => false; // gerçek: UMP ConsentInformation.Update sonucu
        public void ShowUmpForm(Action<bool> done) =>
            _app.Nav.Confirm("Reklam tercihleri (UMP test)", "Kişiselleştirilmiş reklamlara izin?", "İzin ver",
                () => done(true), "Reddet", () => done(false));

#if UNITY_IOS
        public bool AttSupported => true;
#else
        public bool AttSupported => false;
#endif
        public void RequestAtt(Action<bool> granted) => granted(false); // gerçek: ATTrackingStatusBinding
    }

    // =====================================================================
    // Bölümler
    // =====================================================================

    /// <summary>Bölümler: Resources/levels/region{n}.json (Addressables'a geçiş Spec 1 §6 — aynı arayüz).</summary>
    public sealed class Levels
    {
        public const int PerRegion = 20;
        private readonly Dictionary<int, List<LevelData>> _regions = new Dictionary<int, List<LevelData>>();

        public int Count { get; private set; }

        public void LoadAll()
        {
            for (int r = 1; r <= 10; r++)
            {
                var asset = Resources.Load<TextAsset>($"levels/region{r}");
                if (asset == null) break;
                var list = LevelParser.ParseMany(asset.text);
                foreach (var l in list)
                {
                    var errs = l.Validate();
                    if (errs.Count > 0) Debug.LogError($"[Kilim] Bölüm {l.Id} geçersiz: {string.Join("; ", errs)}");
                }
                _regions[r] = list;
                Count += list.Count;
            }
            Debug.Log($"[Kilim] {Count} bölüm yüklendi");
        }

        /// <summary>Zorluk testeresi (0.6.1): bu bölümler en az Zor sayılır (uzak ayar saw_levels).</summary>
        public HashSet<int> Saw = new HashSet<int>();

        public LevelData Get(int id)
        {
            int region = (id - 1) / PerRegion + 1;
            var l = id <= Count ? (_regions.TryGetValue(region, out var list) ? list.Find(x => x.Id == id) : null) : GetExtended(id);
            if (l != null && Saw != null && Saw.Contains(id) && l.Tier < LevelTier.Hard) l.Tier = LevelTier.Hard;
            return l;
        }

        public IReadOnlyList<LevelData> Region(int r) => _regions.TryGetValue(r, out var l) ? l : new List<LevelData>();

        // ---------- Haftalık paketler + sonsuz mod ----------
        private readonly Dictionary<int, LevelData> _extra = new Dictionary<int, LevelData>();
        private readonly Dictionary<int, LevelData> _endless = new Dictionary<int, LevelData>();
        public int EmbeddedCount => Count;
        public int PackVersion { get; private set; }
        /// <summary>Gömülü + paket bölüm sayısı (sonsuz mod hariç).</summary>
        public int KnownCount => Count + _extra.Count;
        public bool EndlessOn = true;
        public int EndlessBudgetMs = 2000;
        public Action<int, long> OnEndlessGenerated;

        /// <summary>Doğrulanmış paketi ekler (gömülü bölümlerin üstüne yazmaz).</summary>
        public void AddPack(int version, List<LevelData> levels)
        {
            foreach (var l in levels) if (l.Id > Count) _extra[l.Id] = l;
            PackVersion = Math.Max(PackVersion, version);
        }

        /// <summary>Haritada gösterilecek bölüm sayısı: bilinenler; sonsuz modda oyuncunun 10 ilerisi.</summary>
        /// <summary>Haritada gösterilecek bölüm sayısı. Sonsuz modda önde uzun bir yol görünür (geri bildirim: 10'ar açılınca "bitti" sanılıyordu).</summary>
        public int MapCount(int currentLevel) => EndlessOn ? Math.Max(KnownCount, currentLevel + MapAhead) : KnownCount;
        public const int MapAhead = 60;

        private LevelData GetExtended(int id)
        {
            if (_extra.TryGetValue(id, out var p)) return p;
            if (!EndlessOn || id <= KnownCount) return null;
            if (_endless.TryGetValue(id, out var e)) return e;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            e = LevelGenerator.Endless(id, EndlessBudgetMs);
            if (e != null) { _endless[id] = e; OnEndlessGenerated?.Invoke(id, sw.ElapsedMilliseconds); }
            return e;
        }
    }
}
