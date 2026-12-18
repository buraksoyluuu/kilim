using System.Collections.Generic;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Görseller: Resources/art/*.png (Tools/gen_assets.py üretir). Dokular varsayılan içe aktarımla yüklenir,
    /// sprite çalışma anında kesilir (9-dilim kenarlarıyla) › .meta ayarı gerekmez.
    /// Final illüstrasyonlar geldiğinde aynı adlarla değiştirmek yeterli.
    /// </summary>
    public static class Art
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name, float border = 0)
        {
            if (Cache.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>("art/" + name);
            if (tex == null) { Cache[name] = null; return null; }
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            Cache[name] = s;
            return s;
        }

        public static Sprite Tile => Get("tile", 40);
        public static Sprite TileFlat => Get("tile_flat", 40);
        public static Sprite Pill => Get("pill", 52);
        public static Sprite Star => Get("star");
        public static Sprite Coin => Get("coin");
        public static Sprite Ilmek => Get("ilmek");
        public static Sprite Lock => Get("lock");
        public static Sprite Nine => Get("nine");

        /// <summary>Nine'nin ifadesi söze göre: övgü gururlu, soru düşünceli, uyarı endişeli, yenilik şaşkın, şaka göz kırpan.</summary>
        public static Sprite NineFor(string text)
        {
            string m = NineMood(text);
            return m == null ? Nine : (Get("nine_" + m) ?? Nine);
        }

        public static string NineMood(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string t = text.ToLowerInvariant();
            bool Has(params string[] ws) { foreach (var w in ws) if (t.Contains(w)) return true; return false; }
            if (Has("aferin", "harika", "bravo", "maşallah", "helal", "çok güzel", "well done", "great", "amazing", "proud", "gurur")) return "proud";
            if (Has("güve", "dikkat", "kaybet", "son hamle", "tükendi", "moth", "careful", "watch out", "hata")) return "worried";
            if (Has("yeni", "sürpriz", "açıldı", "new", "surprise", "unlocked")) return "wow";
            if (t.Contains("?") || Has("acaba", "bakalım", "düşün", "hangi", "which", "think")) return "think";
            if (Has("şşş", "aramızda", "sır", "secret", "ipucu", "tip")) return "wink";
            return null;
        }
        public static Sprite Pattern => Get("pattern_bg");
        public static Sprite Band => Get("band");
        public static Sprite Bubble => Get("bubble", 48);
        /// <summary>Dokuma karo (tahta hücresi ve parçalar; motif rengiyle boyanır).</summary>
        public static Sprite Weave => Get("weave");
        public static Sprite WeaveFlat => Get("weave_flat");
        /// <summary>Ahşap tezgâh çerçevesi (9-dilim).</summary>
        public static Sprite FrameWood => Get("frame_wood", 64);
        public static Sprite Vignette => Get("vignette");
        public static Sprite MapNode => Get("map_node");
        public static Sprite Glow => Get("glow");
        public static Sprite Sparkle => Get("sparkle");
        public static Sprite Shine => Get("shine");
        public static Sprite Ribbon => Get("ribbon", 44);
        public static Sprite Medallion => Get("medallion");
        public static Sprite Gloss => Get("gloss", 30);
        public static Sprite Knot => Get("knot");
        public static Sprite Moth => Get("moth");
        public static Sprite Sokuk => Get("sokuk");
        /// <summary>Motif taşı simgesi (beyaz; renk taşın zemininden gelir).</summary>
        public static Sprite Power(Kilim.Core.MotifPower p) => Get("icon_" + p.ToString().ToLowerInvariant());

        /// <summary>Arayüz simgesi (beyaz, çalışma anında renklendirilir): Resources/art/icon_{name}.png.</summary>
        public static Sprite Icon(string name) => Get("icon_" + name);

        /// <summary>Ev alanı illüstrasyonu: eski (bakımsız) ya da yeni (onarılmış) hâli.</summary>
        public static Sprite Area(string key, bool restored) => Get($"area_{key}_{(restored ? "new" : "old")}");

        /// <summary>Renk körlüğü için her motif renginin şekli (UAT A11Y-01).</summary>
        public static Sprite Motif(string code)
        {
            switch (code)
            {
                case "K": return Get("motif_circle");
                case "L": return Get("motif_square");
                case "S": return Get("motif_triangle");
                case "Z": return Get("motif_diamond");
                case "M": return Get("motif_cross");
                default: return null;
            }
        }
    }

    /// <summary>
    /// Ses: Resources/audio/*.wav (Tools/gen_assets.py; telli çalgı + çan sentezi, telifsiz).
    /// Müzik ve efekt ayrı kaynak; Ayarlar'daki anahtarlar anında uygulanır.
    /// </summary>
    public static class Audio
    {
        public static bool Sfx = true;
        public static bool Haptics = true;

        private static AudioSource _sfx, _music;
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        /// <summary>Katmanlı oyun müziği (Uşşak): dem+bas · ud · kanun · ney+def. Desen ilerledikçe katmanlar açılır.</summary>
        public const string LayeredGame = "music_game_layers";
        private static GameObject _host;
        private static AudioSource[] _layers;
        private static readonly float[] _layerTarget = new float[4];
        private static float _duckUntil, _duckLevel = 1f;
        private static bool _layersOn;

        public static void Init(GameObject host)
        {
            _host = host;
            _sfx = host.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _music = host.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.volume = 0.35f;
        }

        private static AudioClip Clip(string name)
        {
            if (!Clips.TryGetValue(name, out var c)) Clips[name] = c = Resources.Load<AudioClip>("audio/" + name);
            return c;
        }

        public static void Play(string name, float volume = 1f)
        {
            if (QaLog) Debug.Log($"[QaSfx] sfx {name} {volume:0.00} {Tm.Now:0.000} {(System.DateTime.UtcNow - new System.DateTime(1970, 1, 1)).TotalSeconds:0.000}");
            if (!Sfx || _sfx == null) return;
            var c = Clip(name);
            if (c != null) _sfx.PlayOneShot(c, volume);
        }

        /// <summary>QA: ses olaylarını zaman damgasıyla loglar (tanıtım videosuna sesi sonradan eşlemek için).</summary>
        public static bool QaLog;

        public const float MusicVolume = 0.38f;
        private static bool _musicOn = true;
        private static string _track = "music_menu";

        /// <summary>Müzik açık/kapalı (Ayarlar).</summary>
        public static void SetMusic(bool on)
        {
            _musicOn = on;
            if (_music == null) return;
            if (on) Track(_track);
            else { _music.Stop(); StopLayers(true); }
        }

        /// <summary>Desen yüzdesine göre katmanlar: %25 ud, %50 kanun, %75 ney ve def. Geçişler yumuşak (≈1,5 sn).</summary>
        /// <summary>Katman tabanı: boss bölümde 1 (dem + ostinato baştan açık, daha gergin).</summary>
        public static int LayerFloor;
        private static AudioClip[] _theme;

        /// <summary>Bölümün müzik teması (null: gömülü Uşşak). Tema değişirse katmanlar yeni seslerle baştan başlar.</summary>
        public static void UseTheme(AudioClip[] clips)
        {
            if (clips != null && clips.Length < 4) clips = null;
            if (ReferenceEquals(clips, _theme)) return;
            _theme = clips;
            if (_layers == null) return;
            bool was = _layersOn;
            StopLayers(true);
            for (int i = 0; i < 4; i++) _layers[i].clip = clips != null ? clips[i] : Clip("music_game_L" + i);
            if (was) StartLayers();
        }

        public static void Layer(float pct)
        {
            if (!_layersOn) return;
            _layerTarget[0] = 1f;
            _layerTarget[1] = pct >= 0.25f || LayerFloor >= 1 ? 1f : 0f;
            _layerTarget[2] = pct >= 0.5f ? 1f : 0f;
            _layerTarget[3] = pct >= 0.75f ? 1f : 0f;
        }

        private static void StartLayers()
        {
            if (_host == null) return;
            if (_layers == null)
            {
                _layers = new AudioSource[4];
                for (int i = 0; i < 4; i++)
                {
                    var a = _host.AddComponent<AudioSource>();
                    a.playOnAwake = false; a.loop = true; a.volume = 0;
                    a.clip = _theme != null ? _theme[i] : Clip("music_game_L" + i);
                    _layers[i] = a;
                }
                _host.AddComponent<LayerMixer>();
            }
            if (_music.isPlaying)
                Fx.To(_music, 0.35f, Ease.Linear, k => _music.volume = MusicVolume * (1 - k), () => _music.Stop(), 0, "vol");
            for (int i = 0; i < 4; i++) _layerTarget[i] = i == 0 || i <= LayerFloor ? 1f : 0f;
            if (!_layersOn)
            {
                double at = AudioSettings.dspTime + 0.15;
                foreach (var a in _layers) { if (a.clip == null) continue; a.volume = 0; a.PlayScheduled(at); }
            }
            _layersOn = true;
        }

        private static void StopLayers(bool now = false)
        {
            if (!_layersOn || _layers == null) return;
            _layersOn = false;
            for (int i = 0; i < 4; i++) _layerTarget[i] = 0f;
            if (now) foreach (var a in _layers) a.Stop();
        }

        /// <summary>Katman seslerini hedefe doğru yumuşakça taşır; kazanma ezgisinde müziği kısar.</summary>
        private sealed class LayerMixer : MonoBehaviour
        {
            private void Update()
            {
                if (_layers == null) return;
                float duck = Tm.Now < _duckUntil ? _duckLevel : 1f;
                float k = 1 - Mathf.Exp(-2.2f * Tm.Dt);
                bool any = false;
                for (int i = 0; i < _layers.Length; i++)
                {
                    var a = _layers[i];
                    float target = _layersOn && _musicOn ? _layerTarget[i] * MusicVolume * duck : 0f;
                    a.volume = Mathf.Lerp(a.volume, target, k);
                    if (a.volume > 0.002f) any = true;
                }
                if (!_layersOn && !any) foreach (var a in _layers) if (a.isPlaying) a.Stop();
            }
        }

        /// <summary>
        /// Parça değiştir: "music_menu" (Hüseyni, menüler) ya da "music_game" (Hicaz, oyun). Yumuşak geçiş.
        /// </summary>
        public static void Track(string name)
        {
            _track = name;
            if (name == LayeredGame) { if (_music != null && _musicOn) StartLayers(); return; }
            StopLayers();
            if (QaLog) Debug.Log($"[QaSfx] music {name} 1 {Tm.Now:0.000} {(System.DateTime.UtcNow - new System.DateTime(1970, 1, 1)).TotalSeconds:0.000}");
            if (_music == null || !_musicOn) return;
            var clip = Clip(name);
            if (clip == null) return;
            if (_music.clip == clip && _music.isPlaying) { Fx.To(_music, 0.4f, Ease.Linear, k => _music.volume = Mathf.Lerp(_music.volume, MusicVolume, k), null, 0, "vol"); return; }
            float from = _music.isPlaying ? _music.volume : 0;
            Fx.To(_music, 0.35f, Ease.Linear, k => _music.volume = from * (1 - k), () =>
            {
                _music.clip = clip;
                _music.volume = 0;
                _music.Play();
                Fx.To(_music, 0.8f, Ease.Linear, k => _music.volume = MusicVolume * k, null, 0, "vol");
            }, 0, "vol");
        }

        /// <summary>Kazanma/kaybetme ezgisi çalarken müzik kısılır, sonra kendi parçasına döner.</summary>
        public static void Stinger(string name, float seconds)
        {
            Play(name);
            if (_layersOn) { _duckLevel = 0.15f; _duckUntil = Tm.Now + seconds; return; }
            if (_music == null || !_musicOn || !_music.isPlaying) return;
            Fx.To(_music, 0.2f, Ease.Linear, k => _music.volume = MusicVolume * (1 - 0.85f * k), null, 0, "vol");
            Fx.To(_music, 0.8f, Ease.Linear, k => _music.volume = MusicVolume * (0.15f + 0.85f * k), null, seconds, "vol2");
        }

        private static AudioSource _voice;

        /// <summary>Nine'nin sözü: ayrı kaynaktan çalar, söz boyunca müzik %30'a iner (radyo gibi), sonra yerine döner.</summary>
        public static void Voice(AudioClip clip, float volume = 1f)
        {
            if (clip == null || _host == null) return;
            if (_voice == null) { _voice = _host.AddComponent<AudioSource>(); _voice.playOnAwake = false; }
            _voice.Stop();
            _voice.clip = clip; _voice.volume = volume; _voice.Play();
            float sec = clip.length + 0.3f;
            if (_layersOn) { _duckLevel = 0.3f; _duckUntil = Tm.Now + sec; return; }
            if (_music == null || !_musicOn || !_music.isPlaying) return;
            Fx.To(_music, 0.4f, Ease.Linear, k => _music.volume = MusicVolume * (1 - 0.7f * k), null, 0, "vol");
            Fx.To(_music, 0.8f, Ease.Linear, k => _music.volume = MusicVolume * (0.3f + 0.7f * k), null, sec, "vol2");
        }

        public static bool VoicePlaying => _voice != null && _voice.isPlaying;

        public static void Click() => Play("click", 0.6f);

        /// <summary>Yerleşim sesi (titreşim Haptic sınıfında, kısa ve hafif).</summary>
        // Desene uymayan yerleştirme cezalandırıcı duyulmasın: yumuşak, kısık "yerleşti" sesi.
        public static void Place(bool matched) { if (matched) Play("match"); else Play("place", 0.35f); }
    }
}
