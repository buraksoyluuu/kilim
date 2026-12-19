using System.Collections.Generic;
using Kilim.Core;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Nine'nin sesli sözleri (19.12, Gemini TTS "Teyze 1"; TR Ege ağzı, diğer dillerde EN). Dosyalar oyunun içinde
    /// (Resources/voice/&lt;tr|en&gt;/&lt;olay&gt;_&lt;n&gt;.ogg, toplam ~1,3 MB): internetsiz de çalışır, indirme hatası/gecikme olmaz.
    /// Kurallar: yalnız duygusu yüksek anlarda; varsayılan 2 dakikada bir (önemli anlar hariç), oturumda en çok 8 söz;
    /// aynı söz arka arkaya gelmez; başka söz çalarken konuşmaz; söylediği her söz yazıyla da görünür (altyazı, senkron).
    /// Uzaktan: nine_voice=false tamamen kapatır (ayar da gizlenir); nine_voice_cooldown, nine_voice_max.
    /// </summary>
    public static class NineVoice
    {
        /// <summary>Oyuncunun ayarı.</summary>
        public static bool On = true;
        private static float _last = -999f;
        private static int _count;
        private static bool _welcomed;
        private static readonly Dictionary<string, int> LastPick = new Dictionary<string, int>();
        private static readonly Dictionary<string, AudioClip[]> Cache = new Dictionary<string, AudioClip[]>();

        /// <summary>Uzaktan açık mı (ayar satırı da buna göre görünür).</summary>
        // 0.5.9: ses beğenilmedi, dosyalar kaldırıldı. Uzaktan açılsa bile çalışmaz; ayar satırı görünmez.
        public static bool Available => false;

        /// <summary>Altyazı notunun yeri: üst bölüm (pencere düğmeleri ve alt menü altta kalır).</summary>
        public const float TopY = 0.86f;

        /// <summary>Yalnız emülatör testleri (QA): bekleme yok / uzaktan kapalı gibi.</summary>
        public static bool QaNoWait, QaOff;

        private static string Lang => Loc.Lang == "tr" ? "tr" : "en";

        private static AudioClip[] Clips(string lang, string key)
        {
            string k = lang + "/" + key;
            if (Cache.TryGetValue(k, out var c)) return c;
            var list = new List<AudioClip>();
            for (int i = 1; i <= 6; i++)
            {
                var clip = Resources.Load<AudioClip>("voice/" + lang + "/" + key + "_" + i);
                if (clip == null) break;
                list.Add(clip);
            }
            return Cache[k] = list.ToArray();
        }

        /// <summary>Olay sözünü söyler ve yazısını gösterir. important: bekleme süresini aşar (oda bitti, süre doldu, yol gösterme).</summary>
        public static bool Say(string key, bool important = false)
        {
            var app = App.I;
            if (!On || !Available || app == null || Audio.VoicePlaying) return false;
            var cfg = app.Config;
            if (_count >= cfg.NineVoiceMaxPerSession) return false;
            if (!important && !QaNoWait && Tm.Now - _last < cfg.NineVoiceCooldown) return false;
            string lang = Lang;
            var clips = Clips(lang, key);
            if (clips.Length == 0) return false;
            int last = LastPick.TryGetValue(key, out var l) ? l : -1;
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == last) i = (i + 1) % clips.Length;
            LastPick[key] = i;
            _last = Tm.Now;
            _count++;
            var clip = clips[i];
            Audio.Voice(clip);
            string text = NineLines.Text(lang, key, i);
            if (!string.IsNullOrEmpty(text)) Subtitle(app, text, Mathf.Max(2.5f, clip.length + 0.6f));
            app.Analytics.Track("nine_voice", ("key", key), ("n", i + 1));
            Debug.Log($"[Kilim][Voice] {lang}/{key}_{i + 1} {clip.length:0.0}sn #{_count}");
            return true;
        }

        /// <summary>Söz yazıyla da görünür: oyundaysa Nine'nin balonunda, başka ekranda kısa bir notta. Süre sesin süresi kadar.</summary>
        private static void Subtitle(App app, string text, float seconds)
        {
            if (app.Nav.Current is GameScreen g && !g.Closed) g.NineSubtitle(text, seconds);
            else app.Nav.Toast("Nine: " + text, seconds, TopY);
        }

        /// <summary>Uygulama açılışında ana ekrana ilk gelişte bir kez "hoş geldin".</summary>
        public static void Welcome()
        {
            if (_welcomed || QaNoWait) return;
            _welcomed = true;
            Say("welcome", true);
        }
    }
}
