using System.Collections.Generic;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Nine'nin sesli sözleri (19.12, Gemini TTS "Teyze 1"; TR Ege ağzı, diğer dillerde EN).
    /// Yalnız duygunun yüksek olduğu anlarda konuşur; en fazla 2 dakikada bir (önemli anlar hariç), aynı söz arka arkaya gelmez.
    /// Dosyalar: Resources/voice/&lt;tr|en&gt;/&lt;olay&gt;_&lt;n&gt;.ogg
    /// </summary>
    public static class NineVoice
    {
        public static bool On = true;
        public const float Cooldown = 120f;
        private static float _last = -999f;
        private static bool _welcomed;
        private static readonly Dictionary<string, int> LastPick = new Dictionary<string, int>();
        private static readonly Dictionary<string, AudioClip[]> Cache = new Dictionary<string, AudioClip[]>();

        private static AudioClip[] Clips(string key)
        {
            string lang = Loc.Lang == "tr" ? "tr" : "en";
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

        /// <summary>Olay sözünü söyler. important: bekleme süresini aşar (oda bitti, süre doldu, yol gösterme).</summary>
        public static bool Say(string key, bool important = false)
        {
            if (!On || Audio.VoicePlaying) return false;
            if (!important && Tm.Now - _last < Cooldown) return false;
            var clips = Clips(key);
            if (clips.Length == 0) return false;
            int last = LastPick.TryGetValue(key, out var l) ? l : -1;
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == last) i = (i + 1) % clips.Length;
            LastPick[key] = i;
            _last = Tm.Now;
            Audio.Voice(clips[i]);
            return true;
        }

        /// <summary>Uygulama açılışında ana ekrana ilk gelişte bir kez "hoş geldin".</summary>
        public static void Welcome()
        {
            if (_welcomed) return;
            _welcomed = true;
            Say("welcome", true);
        }
    }
}
