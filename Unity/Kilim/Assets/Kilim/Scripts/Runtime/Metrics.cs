using System;
using System.Collections;
using System.Collections.Generic;
using Kilim.Core;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Anonim ölçüm (12.12): kişisel veri ve kimlik YOK. Sunucuya yalnız sayaç gider: "kurulum günü X olan biri bugün açtı",
    /// "bölüm 12 başladı/kazanıldı/kaybedildi/bırakıldı". Tutunma (1/7/30. gün) ve bölüm hunisi bu sayaçlardan hesaplanır.
    /// Kuyruk 60 sn'de bir ya da uygulama arka plana geçince gönderilir; ağ yoksa sessizce bekler.
    /// </summary>
    public sealed class Metrics
    {
        private readonly App _app;
        private readonly Dictionary<string, int> _q = new Dictionary<string, int>();
        private float _next;
        private bool _sending;

        public Metrics(App app) { _app = app; }

        private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

        public void Count(string key, int level = 0)
        {
            if (string.IsNullOrEmpty(key)) return;
            string k = key + "|" + level;
            _q[k] = (_q.TryGetValue(k, out var n) ? n : 0) + 1;
        }

        /// <summary>Günde bir kez: kurulum kohortu + kaçıncı gün (tutunma).</summary>
        public void Open()
        {
            var p = _app.Profile;
            if (string.IsNullOrEmpty(p.InstallDay)) p.InstallDay = Today;
            if (p.MetricOpenDay == Today) return;
            p.MetricOpenDay = Today;
            int d = (int)Math.Max(0, (DateTime.UtcNow.Date - DateTime.Parse(p.InstallDay)).TotalDays);
            Count("open:" + p.InstallDay, d);
            _app.Save();
        }

        /// <summary>Analitik olaylarından huniye: başla / kazan / kaybet / bırak, öğretici, satın alma, reklam.</summary>
        public void FromEvent(string name, (string k, object v)[] props)
        {
            int Lvl()
            {
                foreach (var (k, v) in props) if (k == "level") { try { return Convert.ToInt32(v); } catch { return 0; } }
                return 0;
            }
            string Str(string key)
            {
                foreach (var (k, v) in props) if (k == key) return v?.ToString() ?? "";
                return "";
            }
            switch (name)
            {
                case "level_start": Count("ls", Lvl()); break;
                case "level_end":
                    var r = Str("result");
                    Count(r == "win" ? "lw" : r.StartsWith("quit") ? "lq" : "lf", Lvl()); break;
                case "tutorial_complete": Count("tut", Lvl()); break;
                case "iap_purchase": Count("iap"); break;
                case "ad_impression": Count(Str("ad_format") == "rewarded" ? "adr" : "adi"); break;
                // 0.6.3: bildirim izni hunisi (GA4 yalnız rızalı yetişkinden veri alır; çocuk kitlesi burada sayılır)
                case "notif_preprompt": Count("np"); break;
                case "notif_preprompt_yes": Count("npy"); break;
                case "notif_permission": Count(Str("granted") == "1" ? "ng" : "nd"); break;
                // 0.6.3: oda görseli indirme sonucu
                case "room_assets_downloaded": Count("rd"); break;
                case "room_assets_failed": Count(Str("reason") == "index" ? "rfi" : "rff"); break;
            }
        }

        public void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 60f;
            Flush();
        }

        public void Flush()
        {
            // Test kurulumu (editör, CI, emülatör APK'sı, TestFlight, geliştirici derlemesi) gerçek oyuncu sayacını kirletmesin
            if (TestInstall.Is) { _q.Clear(); return; }
            if (_sending || _q.Count == 0 || _app.Backend == null || string.IsNullOrEmpty(_app.Backend.BaseUrl)) return;
            _app.StartCoroutine(Send());
        }

        private IEnumerator Send()
        {
            _sending = true;
            var batch = new Dictionary<string, int>(_q);
            _q.Clear();
            var items = new List<object>();
            foreach (var kv in batch)
            {
                int bar = kv.Key.LastIndexOf('|');
                items.Add(new Dictionary<string, object> { { "k", kv.Key.Substring(0, bar) }, { "l", int.Parse(kv.Key.Substring(bar + 1)) }, { "n", kv.Value } });
            }
            var body = MiniJson.Serialize(new Dictionary<string, object> { { "d", Today }, { "v", Application.version }, { "i", items } });
            using (var req = new UnityEngine.Networking.UnityWebRequest(_app.Backend.BaseUrl + "/m", "POST"))
            {
                req.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                    foreach (var kv in batch) _q[kv.Key] = (_q.TryGetValue(kv.Key, out var n) ? n : 0) + kv.Value;   // sonra yeniden dene
            }
            _sending = false;
        }
    }
}
