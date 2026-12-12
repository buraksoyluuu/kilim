using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Görsel kalite seviyesi ve paylaşılan materyaller (shader'lar Resources/shaders altında; desteklenmezse
    /// null döner ve her şey varsayılan UI çizimine düşer — işlev bozulmaz).
    /// </summary>
    public static class Mats
    {
        private static Material _shine, _add, _bg;
        private static bool _init;

        /// <summary>0 = düşük (efektsiz), 1 = orta (shader + parçacık), 2 = yüksek (+ post-processing).</summary>
        public static int Quality
        {
            get
            {
                int def = SystemInfo.systemMemorySize >= 3000 && SystemInfo.graphicsShaderLevel >= 30 ? 2
                        : SystemInfo.systemMemorySize >= 1800 ? 1 : 0;
                return PlayerPrefs.GetInt("fx_quality", def);
            }
            set { PlayerPrefs.SetInt("fx_quality", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }

        private static void Init()
        {
            if (_init) return;
            _init = true;
            if (Quality < 1) return;
            _shine = Make("shaders/KilimUIShine");
            _add = Make("shaders/KilimUIAdditive");
            _bg = Make("shaders/KilimUIBackground");
        }

        private static Material Make(string path)
        {
            var sh = Resources.Load<Shader>(path);
            if (sh == null || !sh.isSupported) return null;
            return new Material(sh) { hideFlags = HideFlags.DontSave };
        }

        public static Material Shine { get { Init(); return _shine; } }
        public static Material Additive { get { Init(); return _add; } }
        public static Material Background { get { Init(); return _bg; } }

        /// <summary>Parlama süpürmesi uygula (dokuma parça, altın buton). Shader yoksa dokunmaz.</summary>
        public static void ApplyShine(Graphic g)
        {
            if (g != null && Shine != null) g.material = Shine;
        }
    }

    /// <summary>
    /// Post-processing (UI kamerasında): HDR bloom, sıcak renk tonlama, vinyet, film greni + anlık "punch" (pozlama,
    /// kromatik sapma) ve "flash". Yalnızca kalite 2'de ve cihaz destekliyorsa açılır.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PostFx : MonoBehaviour
    {
        public static PostFx I { get; private set; }
        private Material _m;
        private bool _hdr;
        private float _punch, _flash;
        private Color _flashColor = Color.white;
        private readonly RenderTexture[] _chain = new RenderTexture[6];

        private static readonly int PThreshold = Shader.PropertyToID("_Threshold"), PKnee = Shader.PropertyToID("_Knee"),
            PIntensity = Shader.PropertyToID("_Intensity"), PVignette = Shader.PropertyToID("_Vignette"),
            PGrain = Shader.PropertyToID("_Grain"), PSat = Shader.PropertyToID("_Saturation"), PFlash = Shader.PropertyToID("_Flash"),
            PFlashColor = Shader.PropertyToID("_FlashColor"), PChroma = Shader.PropertyToID("_Chroma"), PExposure = Shader.PropertyToID("_Exposure"),
            PLift = Shader.PropertyToID("_Lift"), PGain = Shader.PropertyToID("_Gain"), PBloom = Shader.PropertyToID("_BloomTex");

        private void Awake()
        {
            I = this;
            var sh = Resources.Load<Shader>("shaders/KilimPost");
            if (Mats.Quality >= 2 && sh != null && sh.isSupported) _m = new Material(sh) { hideFlags = HideFlags.DontSave };
            var cam = GetComponent<Camera>();
            _hdr = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR);
            cam.allowHDR = _hdr && _m != null;
            enabled = _m != null;
        }

        /// <summary>Sakin profil (ev/oda ekranları): bloom ve pozlama düşük, sahne yanmasın.</summary>
        public static bool Calm;

        public static void Punch(float k = 1f) { if (I != null) I._punch = Mathf.Max(I._punch, k); }

        public static void Flash(Color c, float k = 0.35f)
        {
            if (I == null) return;
            I._flashColor = c;
            I._flash = Mathf.Max(I._flash, k);
        }

        private void Update()
        {
            float dt = Tm.Dt;
            _punch = Mathf.MoveTowards(_punch, 0, dt * 3.2f);
            _flash = Mathf.MoveTowards(_flash, 0, dt * 2.4f);
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (_m == null) { Graphics.Blit(src, dst); return; }
            int n = 0;
            if (_hdr)
            {
                _m.SetFloat(PThreshold, Calm ? 1.2f : 1.0f);
                _m.SetFloat(PKnee, 0.35f);
                int w = src.width / 2, h = src.height / 2;
                var fmt = src.format;
                var cur = RenderTexture.GetTemporary(w, h, 0, fmt);
                _chain[0] = cur;
                Graphics.Blit(src, cur, _m, 0);
                for (n = 1; n < _chain.Length; n++)
                {
                    w /= 2; h /= 2;
                    if (w < 16 || h < 16) break;
                    _chain[n] = RenderTexture.GetTemporary(w, h, 0, fmt);
                    Graphics.Blit(cur, _chain[n], _m, 1);
                    cur = _chain[n];
                }
                for (int i = n - 2; i >= 0; i--) Graphics.Blit(_chain[i + 1], _chain[i], _m, 2);
                _m.SetTexture(PBloom, _chain[0]);
                _m.SetFloat(PIntensity, (Calm ? 0.35f : 0.85f) + _punch * (Calm ? 0.4f : 0.8f));
            }
            else
            {
                _m.SetTexture(PBloom, Texture2D.blackTexture);
                _m.SetFloat(PIntensity, 0);
            }
            _m.SetFloat(PVignette, 1.35f);
            _m.SetFloat(PGrain, 0.022f);
            _m.SetFloat(PSat, (Calm ? 1.14f : 1.06f) + _punch * 0.12f);
            _m.SetFloat(PExposure, (Calm ? 0.93f : 1f) + _punch * 0.06f);
            _m.SetFloat(PChroma, _punch * 0.012f);
            _m.SetVector(PLift, new Vector4(0.035f, 0.018f, 0.0f, 0));
            _m.SetVector(PGain, new Vector4(1.02f, 1.0f, 0.95f, 1));
            _m.SetFloat(PFlash, _flash);
            _m.SetColor(PFlashColor, _flashColor);
            Graphics.Blit(src, dst, _m, 3);
            for (int i = 0; i < _chain.Length; i++)
            {
                if (_chain[i] != null) RenderTexture.ReleaseTemporary(_chain[i]);
                _chain[i] = null;
            }
        }

        private void OnDestroy() { if (_m != null) Destroy(_m); if (I == this) I = null; }
    }

    /// <summary>
    /// UI parçacık sistemi: tek Graphic, tek draw call, havuzlanmış CPU simülasyonu (yerçekimi, sürtünme, dönüş,
    /// boyut/renk eğrisi, kağıt çırpınması). Kenney Particle Pack (CC0) dokularıyla.
    /// </summary>
    public sealed class UiParticles : MaskableGraphic
    {
        public struct P
        {
            public Vector2 Pos, Vel;
            public float Age, Life, Size0, Size1, Rot, Spin, Drag, Grav, Flutter, Aspect;
            public Color C0, C1;
        }

        public Texture Tex;
        private readonly List<P> _ps = new List<P>(256);
        public int Count => _ps.Count;
        public const int Max = 700;

        public override Texture mainTexture => Tex != null ? Tex : s_WhiteTexture;

        public void Add(P p)
        {
            if (_ps.Count >= Max) _ps.RemoveAt(0);
            _ps.Add(p);
            SetVerticesDirty();
        }

        private void Update()
        {
            if (_ps.Count == 0) return;
            float dt = Mathf.Min(Tm.Dt, 0.05f);
            for (int i = _ps.Count - 1; i >= 0; i--)
            {
                var p = _ps[i];
                p.Age += dt;
                if (p.Age >= p.Life) { _ps.RemoveAt(i); continue; }
                p.Vel.y -= p.Grav * dt;
                p.Vel *= 1f / (1f + p.Drag * dt);
                p.Pos += p.Vel * dt;
                p.Rot += p.Spin * dt;
                _ps[i] = p;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var v = UIVertex.simpleVert;
            for (int i = 0; i < _ps.Count; i++)
            {
                var p = _ps[i];
                float k = p.Age / p.Life;
                float s = Mathf.Lerp(p.Size0, p.Size1, k) * 0.5f;
                // ilk %12'de büyüyerek doğar
                if (k < 0.12f) s *= k / 0.12f;
                float sx = s * p.Aspect, sy = s;
                if (p.Flutter > 0) sx *= Mathf.Abs(Mathf.Cos((p.Age * p.Flutter) + i));
                var col = Color.Lerp(p.C0, p.C1, k);
                col.a *= k > 0.7f ? (1 - k) / 0.3f : 1f;
                float cs = Mathf.Cos(p.Rot * Mathf.Deg2Rad), sn = Mathf.Sin(p.Rot * Mathf.Deg2Rad);
                int b = vh.currentVertCount;
                v.color = col;
                Vert(vh, ref v, p.Pos, -sx, -sy, cs, sn, 0, 0);
                Vert(vh, ref v, p.Pos, -sx, sy, cs, sn, 0, 1);
                Vert(vh, ref v, p.Pos, sx, sy, cs, sn, 1, 1);
                Vert(vh, ref v, p.Pos, sx, -sy, cs, sn, 1, 0);
                vh.AddTriangle(b, b + 1, b + 2);
                vh.AddTriangle(b + 2, b + 3, b);
            }
        }

        private static void Vert(VertexHelper vh, ref UIVertex v, Vector2 c, float x, float y, float cs, float sn, float u, float w)
        {
            v.position = new Vector3(c.x + x * cs - y * sn, c.y + x * sn + y * cs, 0);
            v.uv0 = new Vector4(u, w, 0, 0);
            vh.AddVert(v);
        }
    }

    public enum Burst { Sparkle, Confetti, Ring, Dust, Coins, Stars, Swirl, Embers }

    /// <summary>Parçacık emitörleri ve ön ayarlar. Katmanlar ekranın en üstündeki Fx katmanında yaşar (ekran geçişinde silinmez).</summary>
    public static class Particles
    {
        private static RectTransform _root;
        private static readonly Dictionary<string, UiParticles> Layers = new Dictionary<string, UiParticles>();

        public static void Init(RectTransform root) { _root = root; Layers.Clear(); }

        public static bool Enabled => _root != null && Mats.Quality >= 1;

        public static Texture Tex(string name)
        {
            if (name == "white") return null;
            return Resources.Load<Texture2D>("fx/" + name) ?? Resources.Load<Texture2D>("art/" + name);
        }

        private static UiParticles Layer(string tex, bool additive)
        {
            string key = tex + (additive ? "+" : "");
            if (Layers.TryGetValue(key, out var l) && l != null) return l;
            var rt = Ui.Rect(_root, "Fx:" + key).Stretch();
            l = rt.gameObject.AddComponent<UiParticles>();
            l.raycastTarget = false;
            l.Tex = Tex(tex);
            if (additive && Mats.Additive != null) l.material = Mats.Additive;
            Layers[key] = l;
            return l;
        }

        /// <summary>space içindeki merkez-göreli konumu (anchoredPosition gibi) Fx katmanı yerel konumuna çevirir.</summary>
        public static Vector2 ToFx(RectTransform space, Vector2 centerRelative)
        {
            if (space == null || _root == null) return centerRelative;
            var local = space.rect.center + centerRelative;
            var world = space.TransformPoint(local);
            return _root.InverseTransformPoint(world);
        }

        private static float R(float a, float b) => UnityEngine.Random.Range(a, b);

        /// <summary>Hazır patlama. origin: space'in merkezine göre konum. scale: boyut/güç çarpanı.</summary>
        public static void Emit(Burst kind, RectTransform space, Vector2 origin, int count, Color? tint = null, float scale = 1f)
        {
            if (!Enabled) return;
            var at = ToFx(space, origin);
            var c = tint ?? new Color(1f, 0.9f, 0.6f, 1f);
            switch (kind)
            {
                case Burst.Sparkle:
                {
                    var glint = Layer("glint", true);
                    var spark = Layer("sparkle4", true);
                    for (int i = 0; i < count; i++)
                    {
                        float ang = R(0, Mathf.PI * 2), sp = R(180, 520) * scale;
                        (i % 3 == 0 ? glint : spark).Add(new UiParticles.P
                        {
                            Pos = at, Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp, Life = R(0.45f, 0.8f),
                            Size0 = R(70, 130) * scale, Size1 = R(10, 30) * scale, Rot = R(0, 90), Spin = R(-260, 260),
                            Drag = 4.5f, Grav = 120, Aspect = 1, C0 = Color.white, C1 = c,
                        });
                    }
                    break;
                }
                case Burst.Confetti:
                {
                    var l = Layer("white", false);
                    string[] codes = { "K", "L", "S", "Z", "M" };
                    for (int i = 0; i < count; i++)
                    {
                        float ang = R(Mathf.PI * 0.12f, Mathf.PI * 0.88f), sp = R(900, 1750) * scale;
                        var col = Theme.Motif(codes[i % codes.Length]);
                        if (i % 7 == 0) col = Theme.Gold;
                        l.Add(new UiParticles.P
                        {
                            Pos = at + new Vector2(R(-30, 30), R(-20, 20)), Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp,
                            Life = R(1.6f, 2.6f), Size0 = R(22, 36), Size1 = R(20, 32), Rot = R(0, 360), Spin = R(-540, 540),
                            Drag = 1.6f, Grav = 1900, Flutter = R(6, 12), Aspect = R(0.5f, 0.8f), C0 = col, C1 = col,
                        });
                    }
                    break;
                }
                case Burst.Ring:
                {
                    var l = Layer("ring", true);
                    l.Add(new UiParticles.P
                    {
                        Pos = at, Life = 0.55f, Size0 = 40 * scale, Size1 = 420 * scale, Aspect = 1,
                        C0 = new Color(c.r, c.g, c.b, 0.9f), C1 = new Color(c.r, c.g, c.b, 0f),
                    });
                    break;
                }
                case Burst.Swirl:
                {
                    var l = Layer("swirl", true);
                    l.Add(new UiParticles.P
                    {
                        Pos = at, Life = 0.7f, Size0 = 80 * scale, Size1 = 300 * scale, Spin = 420, Aspect = 1,
                        C0 = new Color(c.r, c.g, c.b, 0.95f), C1 = new Color(c.r, c.g, c.b, 0f),
                    });
                    break;
                }
                case Burst.Dust:
                {
                    var l = Layer("puff", false);
                    for (int i = 0; i < count; i++)
                    {
                        float ang = R(0, Mathf.PI * 2), sp = R(60, 200) * scale;
                        l.Add(new UiParticles.P
                        {
                            Pos = at + new Vector2(R(-40, 40), R(-40, 40)) * scale, Vel = new Vector2(Mathf.Cos(ang) * sp, Mathf.Abs(Mathf.Sin(ang)) * sp * 0.6f),
                            Life = R(0.5f, 0.85f), Size0 = R(60, 110) * scale, Size1 = R(140, 220) * scale, Rot = R(0, 360), Spin = R(-60, 60),
                            Drag = 3.5f, Grav = -40, Aspect = 1,
                            C0 = new Color(1f, 0.97f, 0.9f, 0.55f), C1 = new Color(0.95f, 0.88f, 0.75f, 0f),
                        });
                    }
                    break;
                }
                case Burst.Coins:
                {
                    var l = Layer("glint", true);
                    for (int i = 0; i < count; i++)
                    {
                        float ang = R(Mathf.PI * 0.2f, Mathf.PI * 0.8f), sp = R(500, 1100) * scale;
                        l.Add(new UiParticles.P
                        {
                            Pos = at, Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp, Life = R(0.7f, 1.1f),
                            Size0 = R(50, 90), Size1 = 10, Spin = R(-200, 200), Drag = 2.2f, Grav = 1400, Aspect = 1,
                            C0 = new Color(1f, 0.86f, 0.4f, 1f), C1 = new Color(1f, 0.6f, 0.2f, 0.6f),
                        });
                    }
                    break;
                }
                case Burst.Stars:
                {
                    var l = Layer("star", false);
                    var glint = Layer("glint", true);
                    for (int i = 0; i < count; i++)
                    {
                        float ang = R(0, Mathf.PI * 2), sp = R(300, 800) * scale;
                        l.Add(new UiParticles.P
                        {
                            Pos = at, Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp, Life = R(0.7f, 1.1f),
                            Size0 = R(40, 70) * scale, Size1 = 8, Rot = R(0, 360), Spin = R(-300, 300), Drag = 2.8f, Grav = 900, Aspect = 1,
                            C0 = Theme.Gold, C1 = new Color(1f, 0.95f, 0.7f, 1f),
                        });
                    }
                    glint.Add(new UiParticles.P { Pos = at, Life = 0.5f, Size0 = 260 * scale, Size1 = 60, Spin = 90, Aspect = 1, C0 = Color.white, C1 = c });
                    break;
                }
                case Burst.Embers:
                {
                    var l = Layer("dot", true);
                    for (int i = 0; i < count; i++)
                    {
                        l.Add(new UiParticles.P
                        {
                            Pos = at + new Vector2(R(-200, 200), R(-60, 60)) * scale, Vel = new Vector2(R(-40, 40), R(80, 220)),
                            Life = R(1.2f, 2.2f), Size0 = R(10, 22), Size1 = 2, Drag = 0.6f, Grav = -30, Aspect = 1,
                            C0 = new Color(1f, 0.8f, 0.4f, 0.9f), C1 = new Color(1f, 0.5f, 0.2f, 0f),
                        });
                    }
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Ortam parçacıkları: bir alanın içinde yavaşça süzülen ışık zerrecikleri (ana ekran, oyun, harita). Alanla
    /// birlikte yok olur. Kalite 0'da kendini kapatır.
    /// </summary>
    public sealed class Ambient : MonoBehaviour
    {
        private UiParticles _l;
        private float _t;
        public float Rate = 3f;
        public Color Tint = new Color(1f, 0.92f, 0.7f, 0.55f);

        public static Ambient Add(RectTransform area, float rate = 3f, Color? tint = null)
        {
            if (area == null || Mats.Quality < 1) return null;
            var rt = Ui.Rect(area, "Ambient").Stretch();
            rt.SetAsFirstSibling();
            var a = rt.gameObject.AddComponent<Ambient>();
            a._l = rt.gameObject.AddComponent<UiParticles>();
            a._l.raycastTarget = false;
            a._l.Tex = Particles.Tex("dot");
            if (Mats.Additive != null) a._l.material = Mats.Additive;
            a.Rate = rate;
            if (tint.HasValue) a.Tint = tint.Value;
            for (int i = 0; i < 8; i++) a.Spawn(UnityEngine.Random.Range(0.2f, 0.9f));
            return a;
        }

        private void Update()
        {
            _t += Tm.Dt * Rate;
            while (_t >= 1f) { _t -= 1f; Spawn(0); }
        }

        private void Spawn(float preAge)
        {
            var r = ((RectTransform)transform).rect;
            float life = UnityEngine.Random.Range(5f, 9f);
            var p = new UiParticles.P
            {
                Pos = new Vector2(UnityEngine.Random.Range(r.xMin, r.xMax), UnityEngine.Random.Range(r.yMin, r.yMax * 0.6f)),
                Vel = new Vector2(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(14f, 40f)),
                Life = life, Age = life * preAge, Size0 = UnityEngine.Random.Range(10f, 26f), Size1 = UnityEngine.Random.Range(4f, 12f),
                Aspect = 1, C0 = Tint, C1 = new Color(Tint.r, Tint.g, Tint.b, 0f),
            };
            _l.Add(p);
        }
    }

    /// <summary>Juice: ekran sarsıntısı, ezilip-esneme, vuruş (punch) birleşik çağrıları.</summary>
    public static class Juice
    {
        private static RectTransform _screen;
        public static void Init(RectTransform screenLayer) { _screen = screenLayer; }

        /// <summary>Tüm ekranı sarsar (azalan, çok frekanslı). amp: canvas birimi.</summary>
        public static void Shake(float amp = 14f, float dur = 0.3f)
        {
            if (_screen == null || Mats.Quality < 1) return;
            var start = Vector2.zero;
            float seed = UnityEngine.Random.Range(0f, 100f);
            Fx.To(_screen, dur, Ease.Linear, k =>
            {
                float a = amp * (1 - k) * (1 - k);
                _screen.anchoredPosition = new Vector2(
                    (Mathf.PerlinNoise(seed, k * 18f) - 0.5f) * 2f * a,
                    (Mathf.PerlinNoise(seed + 7f, k * 18f) - 0.5f) * 2f * a);
                _screen.localRotation = Quaternion.Euler(0, 0, (Mathf.PerlinNoise(seed + 3f, k * 10f) - 0.5f) * a * 0.06f);
            }, () => { if (_screen != null) { _screen.anchoredPosition = start; _screen.localRotation = Quaternion.identity; } }, 0, "shake");
        }

        /// <summary>Ezilip-esneme: önce yassılır, sonra uzar, yaylanarak oturur (yerleşen parça hissi).</summary>
        public static void Squash(Transform t, float amount = 0.22f, float dur = 0.42f, float delay = 0)
        {
            if (t == null) return;
            Fx.To(t, dur, Ease.Linear, k =>
            {
                float w = Mathf.Sin(k * Mathf.PI * 2.5f) * Mathf.Exp(-k * 4.2f) * amount;
                t.localScale = new Vector3(1 + w, 1 - w, 1);
            }, () => { if (t != null) t.localScale = Vector3.one; }, delay, "squash");
        }

        /// <summary>Büyük an: ekran sarsıntısı + post punch + isteğe bağlı flaş.</summary>
        public static void Impact(float strength = 1f, Color? flash = null)
        {
            Shake(10f * strength, 0.28f + 0.1f * strength);
            PostFx.Punch(strength);
            if (flash.HasValue) PostFx.Flash(flash.Value, 0.18f * strength);
        }
    }

    /// <summary>Kış etkinliğinde ana sahneye hafif kar: 22 küçük, yarı saydam tane; dokunmayı engellemez, ekran kapanınca yok olur.</summary>
    public sealed class Snowfall : MonoBehaviour
    {
        private RectTransform[] _f;
        private float[] _speed, _sway, _phase;
        private RectTransform _rt;

        public static void Attach(RectTransform host)
        {
            var layer = Ui.Rect(host, "Snow");
            layer.Stretch();
            layer.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            layer.gameObject.AddComponent<Snowfall>();
        }

        private void Start()
        {
            _rt = (RectTransform)transform;
            int n = 22;
            _f = new RectTransform[n]; _speed = new float[n]; _sway = new float[n]; _phase = new float[n];
            var rnd = new System.Random(12);
            for (int i = 0; i < n; i++)
            {
                float size = 8 + (float)rnd.NextDouble() * 10;
                var img = Ui.Box(_rt, "F", new Color(1, 1, 1, 0.45f + (float)rnd.NextDouble() * 0.35f), size, size);
                Ui.Round(img, 4f);
                img.raycastTarget = false;
                var r = (RectTransform)img.transform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(size, size);
                _f[i] = r;
                _speed[i] = 40 + (float)rnd.NextDouble() * 60;
                _sway[i] = 10 + (float)rnd.NextDouble() * 24;
                _phase[i] = (float)rnd.NextDouble() * 10f;
                r.anchoredPosition = new Vector2(((float)rnd.NextDouble() - 0.5f) * 1000f, ((float)rnd.NextDouble() - 0.5f) * 1200f);
            }
        }

        private void Update()
        {
            if (_f == null || _rt == null) return;
            float w = Mathf.Max(200, _rt.rect.width), h = Mathf.Max(200, _rt.rect.height), dt = Time.unscaledDeltaTime, tm = Time.unscaledTime;
            for (int i = 0; i < _f.Length; i++)
            {
                var p = _f[i].anchoredPosition;
                p.y -= _speed[i] * dt;
                p.x += Mathf.Sin(tm * 0.8f + _phase[i]) * _sway[i] * dt;
                if (p.y < -h / 2 - 20) { p.y = h / 2 + 20; float u = _phase[i] * 137f + tm * 31f; p.x = (u - (float)System.Math.Floor(u) - 0.5f) * w; }
                _f[i].anchoredPosition = p;
            }
        }
    }
}
