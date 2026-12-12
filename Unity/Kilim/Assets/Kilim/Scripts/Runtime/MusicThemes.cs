using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kilim.Core;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Oyun müziği temaları (12.12): her 10 bölümde bir makam değişir (Uşşak → Hicaz → Nihavend → Rast → Hüseyni → Kürdi → Saba → …).
    /// Uşşak uygulamaya gömülüdür ve her zaman yedektir; diğerleri sunucudan (/music/index.json + &lt;tema&gt;/L0..L3.wav) iner,
    /// SHA-256 ile doğrulanıp cihazda saklanır. Sıra ve liste sunucudaki index.json'dan gelir: uygulama güncellemeden
    /// tema eklenir/çıkarılır. Tema hazır değilse sessizce Uşşak çalar, arkada iner; bir sonraki temayı önceden indirir.
    /// WAV dosyası elle çözülür (PCM16): platform kod çözücüsüne bağımlılık yok, döngü kesintisiz.
    /// </summary>
    public static class MusicThemes
    {
        public const string Bundled = "ussak";
        private static readonly List<string> Order = new List<string> { "ussak", "hicaz", "nihavend", "rast", "huseyni", "kurdi", "saba" };
        private static int _every = 10;
        private static readonly Dictionary<string, List<Dictionary<string, object>>> Files = new Dictionary<string, List<Dictionary<string, object>>>();
        private static readonly Dictionary<string, AudioClip[]> Loaded = new Dictionary<string, AudioClip[]>();
        private static readonly HashSet<string> Busy = new HashSet<string>();
        private static bool _indexBusy;

        private static string Root => Path.Combine(Application.persistentDataPath, "music");
        private static string Dir(string id) => Path.Combine(Root, id);

        /// <summary>Bölümün teması: (bölüm-1)/10. blok, listede döner.</summary>
        public static string ThemeFor(int levelId)
        {
            if (Order.Count == 0) return Bundled;
            int block = Math.Max(0, levelId - 1) / Math.Max(1, _every);
            return Order[block % Order.Count];
        }

        public static bool Ready(string id) => id == Bundled || File.Exists(Path.Combine(Dir(id), ".ok"));

        /// <summary>Bölümün katman sesleri; tema hazır değilse null (gömülü Uşşak çalar).</summary>
        public static AudioClip[] ClipsFor(int levelId)
        {
            var id = ThemeFor(levelId);
            if (id == Bundled || !Ready(id)) return null;
            if (Loaded.TryGetValue(id, out var c)) return c;
            try
            {
                var clips = new AudioClip[4];
                for (int i = 0; i < 4; i++)
                {
                    clips[i] = LoadWav(Path.Combine(Dir(id), $"L{i}.wav"), $"{id}_L{i}");
                    if (clips[i] == null) return null;
                }
                // Bellekte en fazla iki tema dursun
                if (Loaded.Count >= 2)
                    foreach (var k in new List<string>(Loaded.Keys)) { foreach (var a in Loaded[k]) if (a != null) UnityEngine.Object.Destroy(a); Loaded.Remove(k); break; }
                Loaded[id] = clips;
                Debug.Log("[Kilim] müzik teması açıldı: " + id);
                return clips;
            }
            catch (Exception e) { Debug.LogWarning("[Kilim] müzik teması açılamadı " + id + ": " + e.Message); return null; }
        }

        /// <summary>Açılışta: önbellekteki listeyi oku, sunucudan tazele.</summary>
        public static void Init(App app)
        {
            try
            {
                var f = Path.Combine(Root, "index.json");
                if (File.Exists(f)) Parse(File.ReadAllText(f));
            }
            catch { }
            if (app.Backend == null || string.IsNullOrEmpty(app.Backend.BaseUrl) || _indexBusy) return;
            app.StartCoroutine(FetchIndex(app));
        }

        /// <summary>Bu bölümün ve bir sonraki 10'luk bloğun temasını arkada indir.</summary>
        public static void Prefetch(App app, int levelId)
        {
            if (app == null || app.Backend == null || string.IsNullOrEmpty(app.Backend.BaseUrl)) return;
            foreach (var id in new[] { ThemeFor(levelId), ThemeFor(levelId + _every) })
                if (!Ready(id) && !Busy.Contains(id) && Files.ContainsKey(id)) app.StartCoroutine(Download(app, id));
        }

        private static IEnumerator FetchIndex(App app)
        {
            _indexBusy = true;
            using (var req = UnityEngine.Networking.UnityWebRequest.Get(app.Backend.BaseUrl + "/music/index.json"))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success && Parse(req.downloadHandler.text))
                {
                    try { Directory.CreateDirectory(Root); File.WriteAllText(Path.Combine(Root, "index.json"), req.downloadHandler.text); } catch { }
                    Prefetch(app, app.Profile.CurrentLevel);
                }
            }
            _indexBusy = false;
        }

        private static bool Parse(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return false;
            var order = d.TryGetValue("order", out var o) ? o as List<object> : null;
            var themes = d.TryGetValue("themes", out var t) ? t as List<object> : null;
            if (order == null || themes == null || order.Count == 0) return false;
            _every = Math.Max(1, Data.Int(d, "every", 10));
            Order.Clear();
            foreach (var x in order) if (x is string s) Order.Add(s);
            if (!Order.Contains(Bundled)) Order.Insert(0, Bundled);
            Files.Clear();
            foreach (var x in themes)
            {
                if (!(x is Dictionary<string, object> th)) continue;
                var id = Data.Str(th, "id", "");
                if (string.IsNullOrEmpty(id) || id == Bundled) continue;
                var list = new List<Dictionary<string, object>>();
                if (th.TryGetValue("layers", out var ls) && ls is List<object> ll)
                    foreach (var l in ll) if (l is Dictionary<string, object> ld) list.Add(ld);
                if (list.Count == 4) Files[id] = list;
            }
            // Listede olup dosyası tanımlanmamış tema atlanır (yedek Uşşak çalar)
            Order.RemoveAll(id => id != Bundled && !Files.ContainsKey(id));
            return true;
        }

        private static IEnumerator Download(App app, string id)
        {
            Busy.Add(id);
            var dir = Dir(id);
            Directory.CreateDirectory(dir);
            bool ok = true;
            foreach (var f in Files[id])
            {
                var name = Data.Str(f, "file", "");
                var sha = Data.Str(f, "sha", "");
                var target = Path.Combine(dir, name);
                if (File.Exists(target) && LevelPacks.Sha256Hex(File.ReadAllBytes(target)) == sha) continue;
                using (var req = UnityEngine.Networking.UnityWebRequest.Get($"{app.Backend.BaseUrl}/music/{id}/{name}"))
                {
                    req.timeout = 60;
                    yield return req.SendWebRequest();
                    var data = req.result == UnityEngine.Networking.UnityWebRequest.Result.Success ? req.downloadHandler.data : null;
                    if (data == null || LevelPacks.Sha256Hex(data) != sha) { ok = false; break; }
                    File.WriteAllBytes(target, data);
                }
            }
            if (ok) { File.WriteAllText(Path.Combine(dir, ".ok"), id); app.Analytics.Track("music_theme_downloaded", ("theme", id)); Debug.Log("[Kilim] müzik teması indi: " + id); }
            else app.Analytics.Track("music_theme_failed", ("theme", id));
            Busy.Remove(id);
        }

        /// <summary>PCM16 WAV (tek/çift kanal) → AudioClip.</summary>
        public static AudioClip LoadWav(string path, string name)
        {
            var b = File.ReadAllBytes(path);
            if (b.Length < 44 || b[0] != 'R' || b[8] != 'W') return null;
            int ch = 1, rate = 24000, bits = 16, pos = 12, dataAt = -1, dataLen = 0;
            while (pos + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                int len = BitConverter.ToInt32(b, pos + 4);
                if (id == "fmt ")
                {
                    ch = BitConverter.ToInt16(b, pos + 10);
                    rate = BitConverter.ToInt32(b, pos + 12);
                    bits = BitConverter.ToInt16(b, pos + 22);
                }
                else if (id == "data") { dataAt = pos + 8; dataLen = Math.Min(len, b.Length - dataAt); break; }
                pos += 8 + len + (len & 1);
            }
            if (dataAt < 0 || bits != 16 || ch < 1) return null;
            int n = dataLen / 2;
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = BitConverter.ToInt16(b, dataAt + i * 2) / 32768f;
            var clip = AudioClip.Create(name, n / ch, ch, rate, false);
            clip.SetData(s, 0);
            return clip;
        }
    }
}
