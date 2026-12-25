using System;
using System.Collections.Generic;
using System.Linq;
using Kilim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// 2.5D izometrik oda (kesit diorama). Katmanlar: bakımsız kabuk + onarılmış kabuk (onarım oranında belirir) +
    /// görev başına eşya katmanı (Resources/rooms/{key}). Sıradaki görevin eşyası "hayalet" olarak görünür ve üstünde
    /// dokunulabilir "!" işareti vardır. Görev yapılınca eşya animasyonla yerine iner, kamera ona yaklaşır.
    /// </summary>
    public sealed class RoomView
    {
        public sealed class ObjMeta { public float X, Y, W, H, Depth; public string Anim; public int Styles; public string Idle; public float Amp = 1f; }

        public RectTransform Root;
        private RectTransform _cam;
        private RawImage _old, _new;
        private readonly Dictionary<string, RawImage> _objs = new Dictionary<string, RawImage>();
        private readonly Dictionary<string, ObjMeta> _meta = new Dictionary<string, ObjMeta>();
        private readonly Dictionary<string, Graphic> _glows = new Dictionary<string, Graphic>();
        private readonly List<RawImage> _ambs = new List<RawImage>();

        /// <summary>Sallanan ağaç/çiçek katmanı hiç saydamlaşmaz (hayalet görünmesin): onarılmamış odada soluk-gri, onarıldıkça canlı.</summary>
        private static Color AmbTint(float restored) => Color.Lerp(new Color(0.6f, 0.6f, 0.57f, 1f), Color.white, Mathf.Clamp01(restored));
        private Button _hotspot;
        private House _house;
        private int _area;
        private string _key;
        private PlayerProfile _p;
        private Action<HomeTask> _onTap;

        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();

        internal static Texture2D Tex(string path)
        {
            if (TexCache.TryGetValue(path, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>(path) ?? RoomAssets.LoadCached(path);
            TexCache[path] = t;
            return t;
        }

        public static bool HasArt(House h, int area)
        {
            var key = h.AreaArt[Mathf.Clamp(area, 0, h.AreaArt.Length - 1)];
            return Resources.Load<TextAsset>($"rooms/{key}/meta") != null || RoomAssets.IsCached(key);
        }

        public static Dictionary<string, ObjMeta> LoadMeta(string key, string section = "objects")
        {
            var res = new Dictionary<string, ObjMeta>();
            var ta = Resources.Load<TextAsset>($"rooms/{key}/meta");
            var text = ta != null ? ta.text : RoomAssets.CachedMeta(key);
            if (text == null) return res;
            if (!(MiniJson.Parse(text) is Dictionary<string, object> root) || !(root.TryGetValue(section, out var o) && o is Dictionary<string, object> objs)) return res;
            foreach (var kv in objs)
            {
                if (!(kv.Value is Dictionary<string, object> d)) continue;
                res[kv.Key] = new ObjMeta
                {
                    X = F(d, "x"), Y = F(d, "y"), W = F(d, "w"), H = F(d, "h"), Depth = F(d, "depth"),
                    Anim = d.TryGetValue("anim", out var a) ? a as string ?? "pop" : "pop",
                    Styles = (int)F(d, "styles", 1),
                    Idle = d.TryGetValue("idle", out var il) ? il as string ?? "" : "",
                    Amp = F(d, "amp", 1f),
                };
            }
            return res;
        }

        private static float F(Dictionary<string, object> d, string k, float def = 0)
        {
            if (!d.TryGetValue(k, out var v) || v == null) return def;
            try { return Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return def; }
        }

        /// <summary>
        /// Oda sahnesi kurar (kare, ebeveynine sığar). interactive=false: önizleme (işaret yok). preview=true: tamamlanmış hâl.
        /// </summary>
        public static RoomView Create(Transform parent, House house, int area, PlayerProfile p, Action<HomeTask> onTap, bool interactive = true, bool preview = false)
        {
            var v = new RoomView { _house = house, _area = Mathf.Clamp(area, 0, house.AreaArt.Length - 1), _p = p, _onTap = onTap };
            v._key = house.AreaArt[v._area];
            foreach (var kv in LoadMeta(v._key)) v._meta[kv.Key] = kv.Value;

            var holder = Ui.Rect(parent, "RoomHolder").Stretch();
            var fit = holder.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            v.Root = holder;
            holder.gameObject.AddComponent<RectMask2D>();

            v._cam = Ui.Rect(holder, "Camera").Stretch();
            v._old = Layer(v._cam, $"rooms/{v._key}/base_old", "Old");
            v._new = Layer(v._cam, $"rooms/{v._key}/base_new", "New");
            int done = Home.DoneInArea(p, house, v._area);
            v._new.color = new Color(1, 1, 1, preview ? 1f : RestoredAlpha(done));
            // Rüzgârda sallanan ağaç/çiçek katmanları (Blender'da tabandan ayrılır); onarıldıkça belirginleşir
            foreach (var kv in LoadMeta(v._key, "amb").OrderBy(kv => kv.Value.Depth))
            {
                var tex = Tex($"rooms/{v._key}/{kv.Key}");
                if (tex == null) continue;
                var am = kv.Value;
                var ai = Ui.Rect(v._cam, "Amb:" + kv.Key).gameObject.AddComponent<RawImage>();
                ai.raycastTarget = false;
                ai.texture = tex;
                var art = ai.rectTransform;
                art.anchorMin = new Vector2(am.X, am.Y);
                art.anchorMax = new Vector2(am.X + am.W, am.Y + am.H);
                art.offsetMin = art.offsetMax = Vector2.zero;
                ai.color = AmbTint(v._new.color.a);
                IdleAnim.Add(ai, string.IsNullOrEmpty(am.Idle) ? "sway_base" : am.Idle, am.Amp);
                v._ambs.Add(ai);
            }

            var tasks = house.Tasks.Skip(v._area * 4).Take(4).ToList();
            var next = Home.NextTask(p);
            foreach (var t in tasks.OrderBy(t => v._meta.TryGetValue(t.Id, out var m) ? m.Depth : 0))
            {
                if (!v._meta.TryGetValue(t.Id, out var m)) continue;
                var img = Ui.Rect(v._cam, "Obj:" + t.Id).gameObject.AddComponent<RawImage>();
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(m.X, m.Y);
                rt.anchorMax = new Vector2(m.X + m.W, m.Y + m.H);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.1f);
                v._objs[t.Id] = img;
                bool isDone = preview || p.HomeTasksDone.Contains(t.Id);
                img.texture = Tex(v.ObjPath(t, v.StyleIndex(t)));
                if (isDone)
                {
                    img.color = v.TintFor(t, v.StyleIndex(t));
                    v.AddGlow(t);
                    if (interactive) v.MakeTappable(t, img);
                    // hafif paralaks: derin (önde) eşyalar biraz daha fazla süzülür
                    var drift = img.gameObject.AddComponent<ParallaxDrift>();
                    drift.Amount = 3f + 4f * Mathf.Clamp01(m.Depth);
                    drift.Depth = Mathf.Clamp01(m.Depth);
                    IdleAnim.Add(img, m.Idle, m.Amp);
                }
                else if (interactive && t == next) v.Ghost(img);
                else img.gameObject.SetActive(false);
            }

            // Oda tamamlanınca köy evi süsleri (nazarlık, duvar tabağı, yastıklar, sini…; Kapadokya'da atlar, ağaçlar, güvercinler)
            if (preview || done >= tasks.Count) v.AddSection("bonus", preview);
            // Köy yapısı seviyesi görünür olsun: seviye 2 çiçek + bayrak dizisi, seviye 3 altın sancak + fenerler
            if (house.Id == Village.HouseId && p != null)
            {
                int lvl = Village.Level(p, v._key);
                if (lvl >= 2) v.AddSection("lv2", preview);
                if (lvl >= 3) v.AddSection("lv3", preview);
            }

            if (interactive && next != null && tasks.Contains(next)) v.ShowHotspot(next);
            // Taban katmanları da (az) kayar; sahneyi sürükleyerek etrafa bakılır
            foreach (var layer in new[] { v._old, v._new }) if (layer != null) layer.gameObject.AddComponent<ParallaxDrift>().Amount = 0;
            // Not: sürükleyerek bakma (RoomLook) oda değiştirme kaydırmasıyla çakışıyordu; yerini tam 3B gezinti aldı (Room3D).
            var amb = Ambient.Add(holder, 1.1f);
            if (amb != null) amb.transform.SetAsLastSibling();
            // yavaş "nefes alan kamera": sahne canlı dursun
            Fx.Breathe(v._cam, 0.008f, 6f);
            return v;
        }

        private void AddSection(string section, bool preview)
        {
            int bi = 0;
            foreach (var kv in LoadMeta(_key, section).OrderBy(kv => kv.Value.Depth))
            {
                var tex = Tex($"rooms/{_key}/{kv.Key}");
                if (tex == null) continue;
                var m = kv.Value;
                var bimg = Ui.Rect(_cam, section + ":" + kv.Key).gameObject.AddComponent<RawImage>();
                bimg.raycastTarget = false;
                bimg.texture = tex;
                var brt = bimg.rectTransform;
                brt.anchorMin = new Vector2(m.X, m.Y);
                brt.anchorMax = new Vector2(m.X + m.W, m.Y + m.H);
                brt.offsetMin = brt.offsetMax = Vector2.zero;
                brt.pivot = new Vector2(0.5f, 0.1f);
                // derinliğe göre doğru sıraya: önce gelen arkada kalır
                int idx = 0;
                for (int c = 0; c < _cam.childCount; c++)
                {
                    var ch = _cam.GetChild(c);
                    if (ch.name.StartsWith("Obj:") && _meta.TryGetValue(ch.name.Substring(4), out var om) && om.Depth > m.Depth) { idx = c; break; }
                    idx = c + 1;
                }
                bimg.transform.SetSiblingIndex(Mathf.Min(idx, _cam.childCount - 1));
                var dr = bimg.gameObject.AddComponent<ParallaxDrift>();
                dr.Amount = 2f; dr.Depth = Mathf.Clamp01(m.Depth);
                if (!preview) Fx.PopIn(brt, 0.4f, 0.12f * bi++);
            }
        }

        private static RawImage Layer(Transform parent, string path, string name)
        {
            var img = Ui.Rect(parent, name).Stretch().gameObject.AddComponent<RawImage>();
            img.texture = Tex(path);
            img.raycastTarget = false;
            if (img.texture == null) img.color = Theme.Sand;
            return img;
        }

        // Yıpranmış ama renkli: başlangıçta da yeni hâlden %28 sızar (ağır gri sis iç karartıyordu)
        public static float RestoredAlpha(int done) => done <= 0 ? 0.28f : Mathf.Min(1f, 0.42f + done * 0.145f);

        private string ObjPath(HomeTask t, int style)
        {
            var m = _meta.TryGetValue(t.Id, out var mm) ? mm : null;
            return m != null && m.Styles > 1 ? $"rooms/{_key}/{t.Id}_{Mathf.Clamp(style, 0, m.Styles - 1)}" : $"rooms/{_key}/{t.Id}";
        }

        private int StyleIndex(HomeTask t) => _p == null ? 0 : Decor.SelectedIndex(_p, t);

        /// <summary>3B gezinti için: bitmiş eşyanın seçili stili, bitmemişse -1 (gösterilmez).</summary>
        public static Func<string, int> StyleLookup(House house, PlayerProfile p, bool preview)
        {
            var map = house.Tasks.ToDictionary(t => t.Id, t => t);
            return id => !map.TryGetValue(id, out var t) ? 0 : preview || p.HomeTasksDone.Contains(id) ? Decor.SelectedIndex(p, t) : -1;
        }

        /// <summary>Varyant görseli yoksa (tek çizim) varyantlar renk tonuyla ayrışır: Klasik / Doğal / Renkli.</summary>
        private static readonly Color[] Tints = { Color.white, new Color(0.80f, 0.92f, 0.64f), new Color(1f, 0.62f, 0.72f) };   // Klasik / Doğal (yeşil) / Renkli (gül) — belirgin ayrışsın

        private Color TintFor(HomeTask t, int idx)
        {
            bool art = _meta.TryGetValue(t.Id, out var m) && m.Styles > 1;
            return art ? Color.white : Tints[Mathf.Clamp(idx, 0, Tints.Length - 1)];
        }

        /// <summary>Albüm için: görev varyantının dokusu ve tonu (oda görseli yoksa null).</summary>
        public static Texture2D VariantTexture(House h, int area, HomeTask t, int idx, out Color tint)
        {
            tint = Color.white;
            string key = h.AreaArt[Mathf.Clamp(area, 0, h.AreaArt.Length - 1)];
            var meta = LoadMeta(key);
            if (!meta.TryGetValue(t.Id, out var m)) return null;
            if (m.Styles > 1) return Tex($"rooms/{key}/{t.Id}_{Mathf.Clamp(idx, 0, m.Styles - 1)}");
            tint = Tints[Mathf.Clamp(idx, 0, Tints.Length - 1)];
            return Tex($"rooms/{key}/{t.Id}");
        }

        /// <summary>Eşyaya dokununca küçük canlanma (zıplama + ışıltı + ses).</summary>
        private void MakeTappable(HomeTask t, RawImage img)
        {
            img.raycastTarget = true;
            var b = img.gameObject.GetComponent<Button>() ?? img.gameObject.AddComponent<Button>();
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() =>
            {
                Juice.Squash(img.rectTransform, 0.16f, 0.45f);
                Particles.Emit(Burst.Sparkle, img.rectTransform, Vector2.zero, 8, Theme.Gold, 0.9f);
                Audio.Play("click", 0.6f);
                _onTap?.Invoke(t);
            });
        }

        private void Ghost(RawImage img)
        {
            img.color = new Color(1, 1, 1, 0.3f);
            Fx.Pulse(img, new Color(1, 1, 1, 0.18f), new Color(1, 1, 1, 0.42f), 1.6f);
        }

        private void AddGlow(HomeTask t)
        {
            if (!_meta.TryGetValue(t.Id, out var m) || m.Anim != "glow" || _glows.ContainsKey(t.Id) || Art.Glow == null) return;
            var g = Ui.Icon(_cam, Art.Glow, 0, new Color(1f, 0.82f, 0.45f, 0.28f));
            if (Mats.Additive != null) g.material = Mats.Additive;
            var rt = g.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(m.X + m.W * 0.5f, m.Y + m.H * 0.45f);
            rt.sizeDelta = new Vector2(320, 320);
            Fx.Breathe(g.transform, 0.12f, 1.1f + UnityEngine.Random.value * 0.6f);
            _glows[t.Id] = g;
        }

        private void ShowHotspot(HomeTask t)
        {
            if (!_meta.TryGetValue(t.Id, out var m)) return;
            if (_hotspot != null) UnityEngine.Object.Destroy(_hotspot.gameObject);
            var b = Ui.Button(_cam, "!", () => _onTap?.Invoke(t), Theme.Gold, Theme.OnAccent, 92, 56, 92);
            var rt = (RectTransform)b.transform;
            float ax = m.X + m.W * 0.5f, ay = Mathf.Min(0.94f, m.Y + m.H * 0.85f);
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(92, 92);
            if (Art.MapNode != null) { var img = (Image)b.targetGraphic; img.sprite = Art.MapNode; img.type = Image.Type.Simple; }
            Fx.Breathe(b.transform, 0.12f, 0.9f);
            _hotspot = b;
        }

        public RectTransform ObjRect(string id) => _objs.TryGetValue(id, out var o) ? o.rectTransform : null;

        /// <summary>Görev yapıldı: eşya animasyonla iner, kamera yaklaşır, renk yayılır, parçacık + vuruş.</summary>
        public void Reveal(HomeTask t)
        {
            if (!_objs.TryGetValue(t.Id, out var img)) return;
            if (_hotspot != null) { UnityEngine.Object.Destroy(_hotspot.gameObject); _hotspot = null; }
            Fx.Kill(img);
            img.gameObject.SetActive(true);
            img.texture = Tex(ObjPath(t, StyleIndex(t)));
            img.color = TintFor(t, StyleIndex(t));
            MakeTappable(t, img);
            var rt = img.rectTransform;
            string anim = _meta.TryGetValue(t.Id, out var m) ? m.Anim : "pop";
            switch (anim)
            {
                case "drop":
                    var to = rt.anchoredPosition;
                    Fx.Move(rt, to + new Vector2(0, 260), to, 0.55f, Ease.OutBack, 0.25f);
                    Juice.Squash(rt, 0.18f, 0.5f, 0.75f);
                    break;
                case "swing":
                    Fx.To(rt, 1.1f, Ease.Linear, k => rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * Mathf.PI * 5) * 14f * (1 - k)), () => rt.localRotation = Quaternion.identity, 0.25f);
                    Fx.PopIn(rt, 0.4f, 0.25f);
                    break;
                case "wall":
                case "floor":
                    rt.localScale = new Vector3(anim == "wall" ? 1f : 0.2f, anim == "wall" ? 0.05f : 0.2f, 1);
                    Fx.To(rt, 0.55f, Ease.OutBack, k => rt.localScale = Vector3.Lerp(new Vector3(anim == "wall" ? 1f : 0.2f, anim == "wall" ? 0.05f : 0.2f, 1), Vector3.one, k), null, 0.25f);
                    break;
                case "glow":
                    img.color = new Color(1, 1, 1, 0);
                    Fx.To(img, 0.6f, Ease.OutQuad, k => img.color = new Color(1, 1, 1, k), null, 0.25f);
                    Fx.PopIn(rt, 0.45f, 0.25f);
                    break;
                default:
                    Fx.PopIn(rt, 0.45f, 0.25f);
                    break;
            }
            // renk yayılması
            int done = Home.DoneInArea(_p, _house, _area);
            float from = _new.color.a, toA = RestoredAlpha(done);
            Fx.To(_new, 1.2f, Ease.InOutSine, k =>
            {
                if (_new == null) return;
                _new.color = new Color(1, 1, 1, Mathf.Lerp(from, toA, k));
                foreach (var a in _ambs) if (a != null) a.color = AmbTint(_new.color.a);
            }, null, 0.35f);
            var idleKind = m != null ? m.Idle : null;
            var idleAmp = m != null ? m.Amp : 1f;
            App.I.Delay(1.7f, () => { if (img != null) IdleAnim.Add(img, idleKind, idleAmp); });
            // kamera yaklaşması
            Focus(t.Id, 1.22f, 1.6f);
            App.I.Delay(0.75f, () =>
            {
                if (rt == null) return;
                Particles.Emit(Burst.Dust, rt, new Vector2(0, -rt.rect.height * 0.35f), 7, null, 1.2f);
                Particles.Emit(Burst.Sparkle, rt, Vector2.zero, 18, Theme.Gold, 1.6f);
                Particles.Emit(Burst.Ring, rt, Vector2.zero, 1, Theme.Gold, 1.4f);
                Juice.Impact(0.8f, new Color(1f, 0.95f, 0.82f));
                AddGlow(t);
            });
        }

        /// <summary>Kamerayı eşyaya yaklaştırır, hold saniye sonra geri döner.</summary>
        public void Focus(string id, float zoom = 1.2f, float hold = 1.2f)
        {
            if (!_meta.TryGetValue(id, out var m) || _cam == null) return;
            var size = Root.rect.size;
            var c = new Vector2((m.X + m.W * 0.5f - 0.5f) * size.x, (m.Y + m.H * 0.5f - 0.5f) * size.y);
            var target = -c * (zoom - 1f);
            Fx.Kill(_cam);
            Fx.To(_cam, 0.55f, Ease.OutCubic, k =>
            {
                float s = Mathf.Lerp(1f, zoom, k);
                _cam.localScale = new Vector3(s, s, 1);
                _cam.anchoredPosition = Vector2.Lerp(Vector2.zero, target, k);
            }, () => Fx.To(_cam, 0.7f, Ease.InOutSine, k =>
            {
                float s = Mathf.Lerp(zoom, 1f, k);
                _cam.localScale = new Vector3(s, s, 1);
                _cam.anchoredPosition = Vector2.Lerp(target, Vector2.zero, k);
            }, () => Fx.Breathe(_cam, 0.008f, 6f), hold, "cam"), 0, "cam");
        }

        /// <summary>Canlı stil önizleme: eşyanın dokusunu anında değiştirir.</summary>
        public void PreviewStyle(HomeTask t, int index, bool quiet = false)
        {
            if (!_objs.TryGetValue(t.Id, out var img)) return;
            img.texture = Tex(ObjPath(t, index));
            img.color = TintFor(t, index);
            if (quiet) return;
            Juice.Squash(img.rectTransform, 0.14f, 0.4f);
            Particles.Emit(Burst.Sparkle, img.rectTransform, Vector2.zero, 10, Theme.Gold, 1.1f);
        }
    }

    /// <summary>Sahnede yatay kaydırma ile alan değiştirme.</summary>
    public sealed class SwipeArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<int> OnSwipe;
        private Vector2 _start;
        public void OnBeginDrag(PointerEventData e) => _start = e.position;
        public void OnDrag(PointerEventData e) { }
        public void OnEndDrag(PointerEventData e)
        {
            var d = e.position - _start;
            if (Mathf.Abs(d.x) > Screen.width * 0.12f && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.3f) OnSwipe?.Invoke(d.x < 0 ? 1 : -1);
        }
    }

    /// <summary>Önce/Sonra: alan bitince eski hâl üstte, sürükleyerek (ya da kendiliğinden gidip gelen çizgiyle) yeni hâl açılır.</summary>
    public static class RoomCompare
    {
        public static void Show(App app, House house, int area, PlayerProfile p, Action then)
        {
            if (!RoomView.HasArt(house, area)) { then?.Invoke(); return; }
            var card = app.Nav.Modal();
            Ui.Label(card, "Odanın dönüşümü", 50, Theme.Ink, TextAnchor.MiddleCenter, true);
            var box = Ui.Rect(card, "Compare");
            Ui.Size(box.gameObject, -1, 760, 0);
            var view = RoomView.Create(box, house, area, p, null, interactive: false, preview: true);
            var root = view.Root;   // kare sahne: eski görüntü ve çizgi aynı karede hizalanır
            var mask = Ui.Rect(root, "OldMask");
            mask.anchorMin = Vector2.zero; mask.anchorMax = new Vector2(0.5f, 1f);
            mask.offsetMin = mask.offsetMax = Vector2.zero;
            mask.gameObject.AddComponent<RectMask2D>();
            var old = Ui.Rect(mask, "Old").gameObject.AddComponent<RawImage>();
            old.raycastTarget = false;
            old.texture = RoomView.Tex($"rooms/{house.AreaArt[Mathf.Clamp(area, 0, house.AreaArt.Length - 1)]}/base_old");
            var line = Ui.Box(root, "Line", Color.white, 8, -1);
            var lrt = (RectTransform)line.transform;
            lrt.anchorMin = new Vector2(0.5f, 0); lrt.anchorMax = new Vector2(0.5f, 1);
            lrt.sizeDelta = new Vector2(8, 0);
            var tags = Ui.HStack(card, 0, 0, TextAnchor.MiddleCenter, 50);
            Ui.Label(tags, "‹ Önce", 32, Theme.Muted, TextAnchor.MiddleLeft, true);
            Ui.Label(tags, "Sonra ▶", 32, Theme.Primary, TextAnchor.MiddleRight, true);
            var w = root.gameObject.AddComponent<CompareWipe>();
            w.Init(root, mask, old.rectTransform, lrt);
            Ui.Button(card, "Harika", () => { app.Nav.Close(card); then?.Invoke(); }, Theme.Primary, Theme.OnAccent, 120, 40);
            Audio.Play("unlock");
        }
    }

    public sealed class CompareWipe : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        private RectTransform _box, _mask, _old, _line;
        private float _t, _pos = 0.5f;
        private bool _user;

        public void Init(RectTransform box, RectTransform mask, RectTransform old, RectTransform line)
        {
            _box = box; _mask = mask; _old = old; _line = line;
            var hit = gameObject.GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            Apply();
        }

        private void Apply()
        {
            if (_box == null) return;
            _mask.anchorMax = new Vector2(_pos, 1f);
            // eski görüntü kutunun tamamı boyunda kalsın (maskeyle kırpılır, sıkışmaz)
            float w = _box.rect.width;
            _old.anchorMin = Vector2.zero; _old.anchorMax = new Vector2(0, 1);
            _old.pivot = new Vector2(0, 0.5f);
            _old.sizeDelta = new Vector2(w, 0);
            _old.anchoredPosition = Vector2.zero;
            _line.anchorMin = new Vector2(_pos, 0); _line.anchorMax = new Vector2(_pos, 1);
            _line.anchoredPosition = Vector2.zero;
        }

        private void Update()
        {
            if (_user) return;
            _t += Tm.Dt;
            _pos = 0.5f + 0.42f * Mathf.Sin(_t * 1.3f);
            Apply();
        }

        public void OnPointerDown(PointerEventData e) => Drag(e);
        public void OnDrag(PointerEventData e) => Drag(e);

        private void Drag(PointerEventData e)
        {
            _user = true;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_box, e.position, e.pressEventCamera, out var lp))
            {
                _pos = Mathf.Clamp01((lp.x - _box.rect.xMin) / Mathf.Max(1, _box.rect.width));
                Apply();
            }
        }
    }

    /// <summary>Hafif paralaks: eşya kendi derinliğine göre yavaşça süzülür (sahne 2.5D hissi).</summary>
    /// <summary>
    /// Odada sağa-sola kaydırarak "etrafına bakma": sahne hafifçe döner (Y ekseni), derindeki (öndeki) eşyalar
    /// tabandan daha fazla kayar › 2.5B derinlik. Bırakınca yaylanarak ortaya döner. Dikey sürüklemeler üstteki
    /// kaydırma listesine iletilir (sayfa kaydırması bozulmaz).
    /// </summary>
    public sealed class RoomLook : MonoBehaviour, UnityEngine.EventSystems.IBeginDragHandler, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IEndDragHandler
    {
        public RectTransform Cam;
        public static float Look;           // -1 … 1 (tüm ParallaxDrift'ler okur)
        private float _target;
        private bool _mine, _dragging;
        private ScrollRect _scroll;
        private const float MaxYaw = 16f;

        private void Start() { _scroll = GetComponentInParent<ScrollRect>(); Look = 0; }

        public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e)
        {
            var d = e.position - e.pressPosition;
            _mine = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
            if (!_mine) { if (_scroll != null) _scroll.OnBeginDrag(e); return; }
            _dragging = true;
        }

        public void OnDrag(UnityEngine.EventSystems.PointerEventData e)
        {
            if (!_mine) { if (_scroll != null) _scroll.OnDrag(e); return; }
            float w = Mathf.Max(200f, ((RectTransform)transform).rect.width);
            _target = Mathf.Clamp(_target + e.delta.x / (w * 0.6f), -1f, 1f);
        }

        public void OnEndDrag(UnityEngine.EventSystems.PointerEventData e)
        {
            if (!_mine) { if (_scroll != null) _scroll.OnEndDrag(e); return; }
            _dragging = false;
        }

        private void Update()
        {
            if (!_dragging) _target = Mathf.Lerp(_target, 0, 1 - Mathf.Exp(-3.5f * Tm.Dt));
            Look = Mathf.Lerp(Look, _target, 1 - Mathf.Exp(-12f * Tm.Dt));
            if (Cam != null) Cam.localRotation = Quaternion.Euler(0, -Look * MaxYaw, 0);
        }

        private void OnDestroy() { Look = 0; }
    }

    /// <summary>
    /// Odada sürekli, hafif canlılık: perde/fener/kafes üstten sallanır, ağaç/çiçek dipten rüzgârda salınır, ateş ve lamba
    /// titrer, su parıldar, balon/güvercin süzülür. Görsel üretiminde (Tools/blender/rooms_blender.py) meta.json "idle".
    /// </summary>
    public sealed class IdleAnim : MonoBehaviour
    {
        public string Kind;
        public float Amp = 1f;
        private RectTransform _rt;
        private Graphic _g;
        private Color _c;
        private float _ph, _sp;
        private Vector2 _lastBob;

        public static void Add(Graphic g, string kind, float amp = 1f)
        {
            if (g == null || string.IsNullOrEmpty(kind) || g.GetComponent<IdleAnim>() != null) return;
            var a = g.gameObject.AddComponent<IdleAnim>();
            a.Kind = kind; a.Amp = amp <= 0 ? 1f : amp;
        }

        private void Start()
        {
            _rt = (RectTransform)transform;
            _g = GetComponent<Graphic>();
            _c = _g != null ? _g.color : Color.white;
            _ph = UnityEngine.Random.value * 6.28f;
            _sp = 0.85f + UnityEngine.Random.value * 0.3f;
            // gerilmiş çapalarda pivot değişimi dikdörtgeni kaydırmaz; dönme noktası asıldığı/bittiği yer olur
            if (Kind == "sway_top") _rt.pivot = new Vector2(0.5f, 0.98f);
            else if (Kind == "sway_base") _rt.pivot = new Vector2(0.5f, 0.03f);
        }

        private void LateUpdate()
        {
            if (_rt == null) return;
            float t = Tm.Now * _sp + _ph;
            switch (Kind)
            {
                case "sway_top":
                    _rt.localRotation = Quaternion.Euler(0, 0, (Mathf.Sin(t * 1.25f) * 1.2f + Mathf.Sin(t * 2.7f + 1f) * 0.35f) * Amp);
                    break;
                case "sway_base":
                    // rüzgâr: yavaş ana salınım + hızlı yaprak kıpırtısı, ara sıra esinti
                    float gust = 0.6f + 0.4f * Mathf.PerlinNoise(t * 0.25f, _ph);
                    _rt.localRotation = Quaternion.Euler(0, 0, (Mathf.Sin(t * 1.05f) * 1.1f + Mathf.Sin(t * 3.1f + 2f) * 0.3f) * Amp * gust);
                    _rt.localScale = new Vector3(1f, 1f + Mathf.Sin(t * 1.7f) * 0.006f * Amp, 1f);
                    break;
                case "flicker":
                    if (_g == null) break;
                    float n = Mathf.PerlinNoise(t * 3.2f, _ph) - 0.5f;
                    float k = 1f + n * 0.16f * Amp;
                    _g.color = new Color(Mathf.Min(1f, _c.r * k), Mathf.Min(1f, _c.g * k), Mathf.Min(1f, _c.b * k), _c.a);
                    _rt.localScale = new Vector3(1f, 1f + n * 0.02f * Amp, 1f);
                    break;
                case "water":
                    if (_g == null) break;
                    float w = 1f + (Mathf.Sin(t * 4.1f) * 0.5f + Mathf.Sin(t * 6.7f + 1f) * 0.5f) * 0.045f * Amp;
                    _g.color = new Color(Mathf.Min(1f, _c.r * w), Mathf.Min(1f, _c.g * w), Mathf.Min(1f, _c.b * w), _c.a);
                    break;
                case "float":
                    var bob = new Vector2(0, Mathf.Sin(t * 0.9f) * 5f * Amp);
                    _rt.anchoredPosition = _rt.anchoredPosition - _lastBob + bob;
                    _lastBob = bob;
                    _rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.7f) * 0.8f * Amp);
                    break;
            }
        }
    }

    public sealed class ParallaxDrift : MonoBehaviour
    {
        public float Amount = 4f;
        /// <summary>0 = taban (duvar/zemin), 1 = en öndeki eşya. Etrafa bakarken kayma miktarı buna göre.</summary>
        public float Depth;
        private RectTransform _rt;
        private Vector2 _min, _max;
        private float _phase;

        private void Start()
        {
            _rt = (RectTransform)transform;
            _min = _rt.offsetMin; _max = _rt.offsetMax;
            _phase = UnityEngine.Random.value * 6.28f;
        }

        private void Update()
        {
            if (_rt == null) return;
            float t = Tm.Now * 0.45f + _phase;
            var o = new Vector2(Mathf.Sin(t) * Amount, Mathf.Cos(t * 0.8f) * Amount * 0.5f);
            o.x += RoomLook.Look * (8f + 46f * Depth);   // önde olan daha çok kayar
            _rt.offsetMin = _min + o;
            _rt.offsetMax = _max + o;
        }
    }

    /// <summary>
    /// Uzak oda görselleri (kurulum boyutu küçük kalsın): ilk ev uygulamada; diğer evler sunucudan (Worker statik
    /// /rooms/&lt;anahtar&gt;/index.json + dosyalar) indirilir, sha256 ile doğrulanır, cihazda saklanır. İnmezse 2D çizimle devam.
    /// </summary>
    public static class RoomAssets
    {
        private static string Dir(string key) => System.IO.Path.Combine(Application.persistentDataPath, "rooms", key);
        private static readonly HashSet<string> Busy = new HashSet<string>();

        /// <summary>Önbellek sürümü: 2 = 3B gezinti dosyaları (3d/…) eklendi. Eski önbellek yeniden doğrulanır (yalnız eksik/değişen dosya iner).</summary>
        private const string CacheVersion = "6";
        /// <summary>Uzak ayar rooms_version: değişince önbellek yeniden doğrulanır (yalnız değişen dosyalar iner).</summary>
        public static string RemoteVersion = "";
        private static string Stamp => string.IsNullOrEmpty(RemoteVersion) ? CacheVersion : CacheVersion + "." + RemoteVersion;

        public static bool IsCached(string key)
        {
            var f = System.IO.Path.Combine(Dir(key), ".ok");
            return System.IO.File.Exists(f) && System.IO.File.ReadAllText(f).Trim() == Stamp;
        }

        public static string CachedMeta(string key)
        {
            var f = System.IO.Path.Combine(Dir(key), "meta.json");
            return IsCached(key) && System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f) : null;
        }

        /// <summary>"rooms/&lt;anahtar&gt;/&lt;ad&gt;" › önbellekteki .png/.jpg dokusu (yoksa null).</summary>
        public static Texture2D LoadCached(string path)
        {
            var parts = path.Split('/');
            if (parts.Length < 3 || parts[0] != "rooms" || !IsCached(parts[1])) return null;
            string rel = string.Join("/", parts, 2, parts.Length - 2);   // "3d/floor" gibi alt klasörler
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                var f = System.IO.Path.Combine(Dir(parts[1]), rel + ext);
                if (!System.IO.File.Exists(f)) continue;
                var tex = new Texture2D(2, 2);
                if (tex.LoadImage(System.IO.File.ReadAllBytes(f))) return tex;
            }
            return null;
        }

        public static bool HouseReady(House h) => Enumerable.Range(0, h.AreaArt.Length).All(a => RoomView.HasArt(h, a));

        /// <summary>Evin eksik odalarını indirir; bitince done(true/false). Aynı oda için ikinci istek beklemez.</summary>
        public static void EnsureHouse(App app, House h, Action<bool> done)
        {
            var missing = h.AreaArt.Where(k => Resources.Load<TextAsset>($"rooms/{k}/meta") == null && !IsCached(k) && !Busy.Contains(k) && !Cooling(k)).ToList();
            if (missing.Count == 0 || app.Backend == null || string.IsNullOrEmpty(app.Backend.BaseUrl)) { done?.Invoke(HouseReady(h)); return; }
            app.StartCoroutine(Download(app, missing, done));
        }

        // 0.6.3: düşen oda 2 dk tekrar denenmez (22.12'de bir Android cihaz aynı gün 39 kez üst üste denedi)
        private static readonly Dictionary<string, float> FailedAt = new Dictionary<string, float>();
        private static bool Cooling(string key) => FailedAt.TryGetValue(key, out var t) && Time.realtimeSinceStartup - t < 120f;

        private static void Fail(App app, string key, string reason, long code)
        {
            FailedAt[key] = Time.realtimeSinceStartup;
            app.Analytics.Track("room_assets_failed", ("room", key), ("reason", reason), ("code", code));
        }

        private static System.Collections.IEnumerator Download(App app, List<string> keys, Action<bool> done)
        {
            bool ok = true;
            foreach (var key in keys)
            {
                Busy.Add(key);
                string baseUrl = app.Backend.BaseUrl + "/rooms6/" + key + "/";
                Dictionary<string, object> files = null;
                long idxCode = 0;
                for (int attempt = 0; attempt < 2 && files == null; attempt++)
                {
                    if (attempt > 0) yield return new WaitForSecondsRealtime(2f);
                    using (var req = UnityEngine.Networking.UnityWebRequest.Get(baseUrl + "index.json"))
                    {
                        req.timeout = 20;
                        yield return req.SendWebRequest();
                        idxCode = req.responseCode;
                        if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success
                            && MiniJson.Parse(req.downloadHandler.text) is Dictionary<string, object> idx)
                            files = Data.Dict(idx, "files");
                    }
                }
                if (files == null) { ok = false; Busy.Remove(key); Fail(app, key, "index", idxCode); continue; }
                var dir = Dir(key);
                System.IO.Directory.CreateDirectory(dir);
                bool roomOk = true;
                string why = "file"; long code = 0;
                foreach (var kv in files)
                {
                    var target = System.IO.Path.Combine(dir, kv.Key);
                    var tdir = System.IO.Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(tdir)) System.IO.Directory.CreateDirectory(tdir);
                    string sha = Data.Str(kv.Value as Dictionary<string, object>, "sha256", "");
                    if (System.IO.File.Exists(target) && LevelPacks.Sha256Hex(System.IO.File.ReadAllBytes(target)) == sha) continue;
                    byte[] data = null;
                    for (int attempt = 0; attempt < 2 && data == null; attempt++)   // yavaş/kopuk bağlantıda bir kez daha
                    {
                        if (attempt > 0) yield return new WaitForSecondsRealtime(2f);
                        using (var req = UnityEngine.Networking.UnityWebRequest.Get(baseUrl + kv.Key))
                        {
                            req.timeout = 45;
                            yield return req.SendWebRequest();
                            code = req.responseCode;
                            var got = req.result == UnityEngine.Networking.UnityWebRequest.Result.Success ? req.downloadHandler.data : null;
                            if (got == null) why = "file_net";
                            else if (LevelPacks.Sha256Hex(got) != sha) why = "file_sha";
                            else data = got;
                        }
                    }
                    if (data == null) { roomOk = false; break; }
                    try { System.IO.File.WriteAllBytes(target, data); }
                    catch (Exception e) { Debug.LogWarning("[rooms] " + e.Message); why = "file_io"; roomOk = false; break; }
                }
                if (roomOk) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, ".ok"), Stamp); app.Analytics.Track("room_assets_downloaded", ("room", key)); }
                else { ok = false; Fail(app, key, why, code); }
                Busy.Remove(key);
            }
            done?.Invoke(ok);
        }
    }
}
