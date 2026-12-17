using System;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Merkezi tema (tek kaynak). Atmosfer: sıcak toprak, doğal dokuma, yumuşak krem — göz yormayan sakin zemin.
    /// Logodaki canlılık (lacivert, kiremit, altın) yalnız odakta: ana eylem, seçili öğe, ilerleme, ödül.
    /// Renk körlüğü için her motif renginin bir şekli var (UAT A11Y-01).
    /// </summary>
    /// <summary>
    /// Arayüz zamanı. Normalde gerçek zaman; tanıtım videosu kaydında (QA) her kare tam 1/60 sn sayılır, böylece yavaş
    /// cihazda da kare kare 60 fps kayıt alınır (animasyonlar ve gecikmeler oyun zamanıyla ilerler).
    /// </summary>
    public static class Tm
    {
        public static bool Capture;
        public static int StartFrame;
        public static float Dt => Capture ? 1f / 60f : Time.unscaledDeltaTime;
        public static float Now => Capture ? (Time.frameCount - StartFrame) / 60f : Time.unscaledTime;
    }

    public static class Theme
    {
        // Yüzeyler (zeminden öne): kâğıt › krem kart › sıcak beyaz panel
        public static readonly Color Bg = Hex("1E2F5C");
        public static readonly Color Sand = Hex("26396D");
        public static readonly Color Cream = Hex("2B427E");
        public static readonly Color Panel = Hex("2B427E");
        public static readonly Color Neutral = Hex("26396D");
        public static readonly Color Line = Hex("3D5596");
        // Metin hiyerarşisi
        public static readonly Color Ink = Hex("FFF4E2");
        public static readonly Color Muted = Hex("AFBBD8");
        // Vurgu (logo enerjisi; yalnız odakta)
        public static readonly Color Primary = Hex("F2A93B");
        public static readonly Color PrimaryDark = Hex("C9832A");
        public static readonly Color Gold = Hex("F2A93B");
        public static readonly Color Ok = Hex("7DBA7A");
        public static readonly Color Navy = Hex("1E2F5C");   // simgenin laciverdi (açılış görseliyle aynı)
        // Durum ve oyun içi vurgular (tek yerden)
        public static readonly Color Heart = Hex("D9483B");
        public static readonly Color HeartLost = Hex("B8352F");
        public static readonly Color Danger = Hex("E8574A");
        public static readonly Color StarOn = Hex("F2B63C");
        public static readonly Color StarOff = Hex("4A5E96");
        public static readonly Color Locked = Hex("1A2A55");
        public static readonly Color Mat = Hex("2B427E");
        /// <summary>Altın/turuncu dolgunun üstündeki yazı (krem yazı altında okunmuyor).</summary>
        public static readonly Color OnAccent = Hex("3A2406");
        /// <summary>Açık çizimlerin (hücre, güve, madalyon) üstündeki koyu yazı/işaret.</summary>
        public static readonly Color InkDark = Hex("33291F");
        public static readonly Color NavyDeep = Hex("16244A");
        // Oyun alanı
        public static readonly Color BoardBg = Hex("5B4636");
        public static readonly Color CellEmpty = Hex("EADFCB");
        // Katman
        public static readonly Color Dim = new Color(0.04f, 0.07f, 0.16f, 0.62f);
        public static readonly Color ShadowCol = new Color(0.03f, 0.06f, 0.16f, 0.30f);

        // Köşe yarıçapı (9-dilim çarpanı: büyüdükçe köşe küçülür) ve aralıklar
        public const float RadiusCard = 1.15f, RadiusButton = 1.35f, RadiusChip = 1.6f;
        public const float SpaceS = 12f, SpaceM = 20f, SpaceL = 32f;
        // Hareket süreleri
        public const float MotionFast = 0.16f, MotionBase = 0.26f, MotionSlow = 0.4f;

        /// <summary>Rengin koyu tonu (buton gölgesi, basılı hâl).</summary>
        public static Color Darker(Color c, float k = 0.72f) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        /// <summary>Renk körlüğü modu (12.12): renk ayrımı güçlü palet + her karoda belirgin motif işareti.</summary>
        public static bool ColorBlind;

        /// <summary>Motif işaretinin opaklığı: renk körlüğü modunda hep belirgin.</summary>
        public static float MarkAlpha(float a) => ColorBlind ? Mathf.Max(a, 0.9f) : a;

        public static Color Motif(string code)
        {
            if (ColorBlind)
                switch (code)
                {
                    case "K": return Hex("D55E00");   // turuncu-kırmızı
                    case "L": return Hex("0072B2");   // mavi
                    case "S": return Hex("E8C547");   // sarı
                    case "Z": return Hex("009E73");   // mavimsi yeşil
                    case "M": return Hex("CC79A7");   // pembe-mor
                }
            switch (code)
            {
                case "K": return Hex("B23A2E");   // kırmızı
                case "L": return Hex("1FA2A6");   // turkuaz (gece mavisi zeminde lacivert kayboluyordu)
                case "S": return Hex("D9A23A");   // safran
                case "Z": return Hex("6B7A2E");   // zeytin
                case "M": return Hex("9B4F8A");   // mürdüm (koyu zeminde ayırt edilsin diye açıldı)
                default: return Hex("9C948A");    // Tek İlmek / bilinmeyen
            }
        }

        public static string Glyph(string code)
        {
            switch (code)
            {
                case "K": return "●";
                case "L": return "■";
                case "S": return "▲";
                case "Z": return "◆";
                case "M": return "✚";
                default: return "·";
            }
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }

    /// <summary>Koddan uGUI kurma yardımcıları. Tüm ekranlar bunlarla kurulur; sahne/prefab gerekmez.</summary>
    public static class Ui
    {
        /// <summary>
        /// Konuşma balonu metne göre boyutlanır (12.12): kısa sözde küçük, uzunda en fazla maxW genişlik ve 3 satır.
        /// Balonun sol kenarı sabit kalır (Nine'nin yanında), sağa doğru büyür.
        /// </summary>
        public static void FitBubble(RectTransform bubble, Text t, float maxW, float leftPad, float rightPad, float minH = 84f)
        {
            if (bubble == null || t == null) return;
            t.resizeTextForBestFit = false;
            // Satır yüksekliği yazı tipinin kendi ölçüsünden (Kilim Sans: 1,5 em × satır aralığı). Eskiden 1,25 varsayılıyordu:
            // iki satırlık söz balona sığmıyor, ikinci satır hiç çizilmiyordu ("…küçükleri", "…desen yıldızı" diye kesiliyordu).
            float em = t.font != null && t.font.fontSize > 0 && t.font.lineHeight > 0 ? (float)t.font.lineHeight / t.font.fontSize : 1.5f;
            float lineH = t.fontSize * Mathf.Clamp(em, 1.25f, 1.8f) * Mathf.Max(0.8f, t.lineSpacing);
            t.verticalOverflow = VerticalWrapMode.Overflow;   // ölçü biraz şaşsa da satır atlanmaz
            float maxText = Mathf.Max(420f, maxW - leftPad - rightPad);   // asla kelime bölecek kadar daralmaz
            // preferredWidth yerleşim kurulmadan küçük dönebiliyor: karakter sayısından tahminle birlikte büyüğü alınır
            float est = (t.text ?? "").Length * t.fontSize * 0.56f;
            float one = Mathf.Max(t.preferredWidth, est);
            int lines = Mathf.Clamp(Mathf.CeilToInt(one / maxText), 1, 3);
            float textW = lines == 1 ? one + 6 : maxText;
            if (lines == 3 && one > maxText * 3) { t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(24, t.fontSize - 6); t.resizeTextMaxSize = t.fontSize; }
            bubble.sizeDelta = new Vector2(leftPad + textW + rightPad, Mathf.Max(minH, lines * lineH + 28));
        }

        private static Font _font, _bold;
        /// <summary>Kilim Sans (Poppins + semboller, Resources/fonts). Yoksa Unity'nin varsayılanı.</summary>
        public static Font Font => _font != null ? _font : (_font = Resources.Load<Font>("fonts/KilimSans-Medium") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        public static Font Bold => _bold != null ? _bold : (_bold = Resources.Load<Font>("fonts/KilimSans-Bold") ?? Font);

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float l = 0, float t = 0, float r = 0, float b = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            // Sabit kutuya gerilen yazı taşmasın: sığmazsa %60'a kadar küçülür (genel sığma düzeltmesi)
            var txt = rt.GetComponent<Text>();
            if (txt != null && !txt.resizeTextForBestFit) Fit(txt, 0.6f);
            return rt;
        }

        public static RectTransform Panel(Transform parent, string name, Color color)
        {
            var rt = Rect(parent, name).Stretch();
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return rt;
        }

        /// <summary>Yuvarlatılmış kilim karosu (9-dilim). mult büyüdükçe köşe küçülür.</summary>
        public static Image Round(Image img, float mult = 1.5f, Sprite sprite = null)
        {
            img.sprite = sprite ?? Art.Tile;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = mult;
            return img;
        }

        /// <summary>Kilim kenar bandı (ekran üstü süsü).</summary>
        public static void Band(Transform parent, float h = 44)
        {
            return;   // tek zemin kuralı: başlık üstündeki kilim şeridi kaldırıldı (renk yalnız sahnede)
#pragma warning disable CS0162
            var img = Box(parent, "Band", Color.white, -1, h);
            img.sprite = Art.Band;
            img.color = new Color(1f, 1f, 1f, 0.82f);   // kilim şeridi: ekranı boğmayan ölçülü canlılık
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 64f / h;
            img.raycastTarget = false;
#pragma warning restore CS0162
        }

        public static Image Icon(Transform parent, Sprite s, float size, Color? tint = null)
        {
            var rt = Rect(parent, "Icon");
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            img.enabled = s != null;   // eksik görsel beyaz/renkli kutu olarak görünmesin (köşe kareleri hatası)
            img.color = tint ?? Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            Size(rt.gameObject, size, size, 0);
            return img;
        }

        public static Image Box(Transform parent, string name, Color color, float w = -1, float h = -1)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            Round(img);
            if (w >= 0 || h >= 0) Size(rt.gameObject, w, h);
            return img;
        }

        public static Text Label(Transform parent, string text, int size = 40, Color? color = null,
                                 TextAnchor align = TextAnchor.MiddleCenter, bool bold = false, float h = -1)
        {
            var rt = Rect(parent, "Text");
            var t = rt.gameObject.AddComponent<Text>();
            var boldFont = Bold;
            t.font = bold ? boldFont : Font;
            t.text = Loc.T(text);
            // Küçük metinler telefonda okunmuyordu (oyuncu videosu): 40 altı boyutlar %12 büyütülür.
            t.fontSize = size < 40 ? Mathf.RoundToInt(size * 1.12f) : size;
            t.color = color ?? Theme.Ink;
            t.alignment = align;
            // Kalın font dosyası varsa sentetik kalın kullanılmaz (daha temiz kenar).
            t.fontStyle = bold && boldFont == Font ? FontStyle.Bold : FontStyle.Normal;
            t.lineSpacing = 0.92f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            // h > 0: sabit yükseklik; aksi halde Text kendi tercih edilen yüksekliğini verir (çok satırlı metin taşmaz).
            if (h > 0) { Size(rt.gameObject, -1, h); Fit(t); }
            if (CoinGlyph.HasCoin(t.text)) rt.gameObject.AddComponent<CoinGlyph>();
            return t;
        }

        /// <summary>
        /// Kabartmalı buton: alt kenarda koyu gölge (3B his), basınca küçülür (PressFx), tıklama sesi + hafif titreşim.
        /// </summary>
        public static Button Button(Transform parent, string text, Action onClick, Color? bg = null,
                                    Color? fg = null, float h = 130, int fontSize = 44, float w = -1)
        {
            var color = bg ?? Theme.Primary;
            var img = Box(parent, "Button:" + text, color, w, h);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(1, 1, 1, 0.55f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            Ui.Round(img, Theme.RadiusButton);
            Depth(img, color, 5);
            if (color == Theme.Primary || color == Theme.Gold || color == Theme.Ok) { Gloss(img, 0.55f); Mats.ApplyShine(img); }
            img.gameObject.AddComponent<PressFx>();
            var label = Label(img.transform, text, fontSize, fg ?? (color == Theme.Primary || color == Theme.Gold || color == Theme.StarOn ? Theme.OnAccent : Theme.Ink), TextAnchor.MiddleCenter, true);
            ((RectTransform)label.transform).Stretch(16, 0, 16, 6);
            Fit(label);
            btn.onClick.AddListener(() => { Audio.Click(); onClick?.Invoke(); });
            return btn;
        }

        /// <summary>Üst yarıda yumuşak cam parlaklığı (dokunsal, şekerli buton hissi). Metnin arkasında kalır.</summary>
        public static Image Gloss(Image host, float alpha = 1f)
        {
            if (host == null || Art.Gloss == null) return null;
            var g = Rect(host.transform, "Gloss").Stretch();
            g.SetSiblingIndex(0);
            var img = g.gameObject.AddComponent<Image>();
            img.sprite = Art.Gloss;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = host.pixelsPerUnitMultiplier > 0 ? host.pixelsPerUnitMultiplier : 1.5f;
            img.color = new Color(1, 1, 1, alpha);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Alt kenar gölgesi: rengin koyu tonu 8 px aşağıda (kabartma hissi).</summary>
        public static Shadow Depth(Graphic g, Color baseColor, float dist = 9)
        {
            var sh = g.gameObject.AddComponent<Shadow>();
            // Modern, yumuşak kabartma: rengin koyu tonu yarı saydam (sert koyu şerit değil)
            sh.effectColor = baseColor.a < 0.5f ? new Color(0, 0, 0, 0.06f) : Theme.WithAlpha(Theme.Darker(baseColor, 0.72f), 0.42f);
            sh.effectDistance = new Vector2(0, -dist);
            return sh;
        }

        /// <summary>Yumuşak kart gölgesi.</summary>
        public static void Soft(Graphic g, float dist = 10)
        {
            var sh = g.gameObject.AddComponent<Shadow>();
            sh.effectColor = Theme.ShadowCol;
            sh.effectDistance = new Vector2(0, -dist);
        }

        /// <summary>Simge + metin hap (coin, ilmek, kalan parça).</summary>
        public static Text Pill(Transform parent, Sprite icon, string text, float w = 230, float h = 86, Color? bg = null)
        {
            var pill = Box(parent, "Pill", bg ?? Theme.Panel, w, h);
            Round(pill, 1f, Art.Pill);
            Soft(pill, 5);
            var ic = Icon(pill.transform, icon, h - 22);
            var irt = (RectTransform)ic.transform;
            irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f);
            irt.pivot = new Vector2(0, 0.5f);
            irt.sizeDelta = new Vector2(h - 22, h - 22);
            irt.anchoredPosition = new Vector2(10, 0);
            var t = Label(pill.transform, text, (int)(h * 0.46f), Theme.Ink, TextAnchor.MiddleCenter, true);
            ((RectTransform)t.transform).Stretch(h - 8, 0, 14, 0);
            Fit(t, 0.55f);
            return t;
        }

        /// <summary>Küçük sayaç rozeti (sağ üst köşe).</summary>
        public static Text Badge(Transform parent, string text, Color? bg = null)
        {
            var b = Box(parent, "Badge", bg == null || bg == Theme.Primary ? Theme.Heart : bg.Value);
            Round(b, 1f, Art.Pill);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.75f, 0.75f);
            rt.sizeDelta = new Vector2(70, 52);
            b.raycastTarget = false;
            var t = Label(b.transform, text, 30, Color.white, TextAnchor.MiddleCenter, true);
            ((RectTransform)t.transform).Stretch();
            return t;
        }

        /// <summary>Sabit kutudaki metin taşmasın: sığmazsa %65'e kadar küçülür (uzun çeviriler, dar ekranlar).</summary>
        public static Text Fit(Text t, float min = 0.65f)
        {
            if (t == null) return t;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = Mathf.Max(14, Mathf.RoundToInt(t.fontSize * min));
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        public static Text ButtonLabel(Button b) => b.GetComponentInChildren<Text>();

        public static void SetEnabled(Button b, bool on)
        {
            b.interactable = on;
            var c = b.targetGraphic.color;
            b.targetGraphic.color = new Color(c.r, c.g, c.b, on ? 1f : 0.5f);
            var label = b.GetComponentInChildren<Text>();
            if (label != null) { var lc = label.color; label.color = new Color(lc.r, lc.g, lc.b, on ? 1f : 0.6f); }
        }

        public static LayoutElement Size(GameObject go, float w, float h, float flexW = -1, float flexH = -1)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            if (w >= 0) le.preferredWidth = w;
            if (h >= 0) le.preferredHeight = h;
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }

        public static RectTransform VStack(Transform parent, float spacing = 24, int pad = 0,
                                           TextAnchor align = TextAnchor.UpperCenter, string name = "VStack")
        {
            var rt = Rect(parent, name);
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(pad, pad, pad, pad);
            g.childAlignment = align;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            return rt;
        }

        public static RectTransform HStack(Transform parent, float spacing = 24, int pad = 0,
                                           TextAnchor align = TextAnchor.MiddleCenter, float h = -1, string name = "HStack")
        {
            var rt = Rect(parent, name);
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(pad, pad, pad, pad);
            g.childAlignment = align;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = true;
            // Sabit yükseklikli satır esnemez: HorizontalLayoutGroup forceExpand yüzünden kendini esnek bildirir,
            // dikey yığında boş alanı paylaşıp uzuyordu (başlıkta dev beyaz sütunlar, uzun noktalar).
            if (h >= 0) Size(rt.gameObject, -1, h, -1, 0);
            return rt;
        }

        public static RectTransform Card(Transform parent, float spacing = 16, int pad = 32, Color? bg = null)
        {
            var rt = VStack(parent, spacing, pad, TextAnchor.UpperCenter, "Card");
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bg ?? Theme.Panel;
            Round(img, Theme.RadiusCard);
            Soft(img, 8);
            var ol = rt.gameObject.AddComponent<Outline>();   // ince sıcak kenar: kart zeminden temiz ayrılır
            ol.effectColor = Theme.WithAlpha(Theme.Line, 0.55f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            return rt;
        }

        /// <summary>Dikey kaydırılabilir liste; içerik VStack döner.</summary>
        public static RectTransform Scroll(Transform parent, float spacing = 24, int pad = 32)
        {
            var view = Rect(parent, "Scroll");
            Size(view.gameObject, -1, -1, 1, 1);
            view.gameObject.AddComponent<RectMask2D>();
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            var content = VStack(view, spacing, pad, TextAnchor.UpperCenter, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = content;
            sr.viewport = view;
            return content;
        }

        /// <summary>Üst başlık çubuğu: geri butonu + başlık + sağda coin.</summary>
        public static RectTransform Header(Transform parent, string title, Action onBack, App app = null)
        {
            Band(parent);
            var bar = HStack(parent, 16, 24, TextAnchor.MiddleLeft, 150, "Header");
            var g = bar.GetComponent<HorizontalLayoutGroup>();
            g.childForceExpandWidth = false;
            if (parent is RectTransform prt) BrandUi.Chrome(prt, bar, true);   // marka çerçevesi: başlık laciverdin üstünde
            if (onBack != null) Button(bar, "‹", onBack, Theme.Panel, Theme.Ink, 100, 72, 100);
            var t = Label(bar, title, 52, BrandUi.Text, TextAnchor.MiddleLeft, true);
            Size(t.gameObject, -1, 100, 1);
            if (t.text.Length > 13) t.fontSize = 40;   // uzun başlık ("Village Square", "Kilim Tezgâhı") tek satırda kalsın
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fit(t, 0.5f);   // dar başlıkta (albüm + coin + ilmek) "Cappadoci/a" gibi bölünmesin: tek satıra küçülür
            if (app != null) CoinPill(bar, app);
            return bar;
        }

        public static Text CoinPill(Transform parent, App app, float width = 260, float height = 86)
        {
            var t = Pill(parent, Art.Coin, Fmt.N(app.Meta.Wallet.Coins), width, height);
            int shown = app.Meta.Wallet.Coins;
            void Refresh()
            {
                if (t == null) return;
                int now = app.Meta.Wallet.Coins;
                if (now == shown) return;
                // Harcama/kazanç görünür olsun: sayaç akar, yanında "-100" / "+50" süzülür.
                int diff = now - shown;
                Fx.Count(t, shown, now, 0.6f, Fmt.N);
                Fx.Pop(t.transform.parent, diff < 0 ? 1.15f : 1.08f);
                var pr = (RectTransform)t.transform.parent;
                Fx.FloatText(pr, new Vector2(0, -60), (diff > 0 ? "+" : "−") + Fmt.N(Math.Abs(diff)), diff > 0 ? Theme.Ok : Theme.Primary, 44);
                if (diff < 0) Audio.Play("click", 0.5f);
                shown = now;
            }
            app.Meta.Wallet.Changed += Refresh;
            t.gameObject.AddComponent<OnDestroyHook>().Action = () => app.Meta.Wallet.Changed -= Refresh;
            return t;
        }

        public static Text IlmekPill(Transform parent, App app)
        {
            var t = Pill(parent, Art.Ilmek, app.Meta.Wallet.Ilmek.ToString(), 190, 86);
            int shown = app.Meta.Wallet.Ilmek;
            void Refresh()
            {
                if (t == null) return;
                int now = app.Meta.Wallet.Ilmek;
                if (now == shown) return;
                Fx.Count(t, shown, now, 0.5f, v => v.ToString());
                Fx.Pop(t.transform.parent, 1.1f);
                shown = now;
            }
            app.Meta.Wallet.Changed += Refresh;
            t.gameObject.AddComponent<OnDestroyHook>().Action = () => app.Meta.Wallet.Changed -= Refresh;
            return t;
        }

        public static void Spacer(Transform parent, float h = -1, float flex = 1)
        {
            var rt = Rect(parent, "Spacer");
            Size(rt.gameObject, -1, h >= 0 ? h : 0, -1, h >= 0 ? -1 : flex);
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        /// <summary>İlerleme çubuğu; Set(0..1).</summary>
        public static Action<float> Bar(Transform parent, float h, Color fill, Color bg)
        {
            var back = Box(parent, "Bar", bg, -1, h);
            // Kenar yarıçapı çubuk yüksekliğine göre: sabit 1 çarpanında ince çubukta dolgu yuvarlak "top" gibi taşıyordu (ev ilerlemesi %30)
            float mult = Mathf.Max(1f, 64f / Mathf.Max(8f, h));
            Round(back, mult, Art.Pill);
            var f = Box(back.transform, "Fill", fill);
            Round(f, mult, Art.Pill);
            var frt = (RectTransform)f.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0, 1);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            float shown = 0;
            return v =>
            {
                if (frt == null) return;
                float from = shown, to = Mathf.Clamp01(v);
                shown = to;
                // İnce doluluk: hücre kadar kısa çubuk görünmesin diye en az yükseklik kadar genişlik.
                f.enabled = to > 0.001f;
                Fx.To(frt, 0.45f, Ease.OutCubic, k => frt.anchorMax = new Vector2(Mathf.Lerp(from, to, k), 1), null, 0, "bar");
            };
        }
    }

    public sealed class OnDestroyHook : MonoBehaviour
    {
        public Action Action;
        private void OnDestroy() => Action?.Invoke();
    }

    public static class Fmt
    {
        public static string N(int n) => n.ToString("N0", Loc.Culture);

        public static string Span(TimeSpan t)
        {
            bool tr = Loc.Lang == "tr";
            if (t.TotalDays >= 1) return tr ? $"{(int)t.TotalDays}g {t.Hours}s" : $"{(int)t.TotalDays}d {t.Hours}h";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
            return $"{t.Minutes:00}:{t.Seconds:00}";
        }
    }
}

namespace Kilim.Game
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Metindeki "●" coin işaretini gerçek coin görseliyle değiştirir. iOS yazı tipinde ● yok (görünmüyordu),
    /// Android'de siyah nokta çıkıyordu. İşaret 3 boşlukla yer tutar; görsel o boşluğun ortasına, satırın ortasına konur.
    /// Metin sonradan değişse de (ör. "Reklam hazırlanıyor…") kendini günceller.
    /// </summary>
    public sealed class CoinGlyph : MonoBehaviour
    {
        public const char Mark = '●';
        private const string Hole = "   ";
        private Text _t;
        private string _seen;
        private readonly List<int> _holes = new List<int>();
        private readonly List<Image> _icons = new List<Image>();
        private Vector2 _lastSize;

        /// <summary>Coin işareti mi (ardından rakam gelir)? Renk körlüğü motifi "●" tek başına kalır.</summary>
        public static bool HasCoin(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = s.IndexOf(Mark); i >= 0; i = s.IndexOf(Mark, i + 1))
            {
                int j = i + 1;
                while (j < s.Length && s[j] == ' ') j++;
                if (j < s.Length && char.IsDigit(s[j])) return true;
            }
            return false;
        }

        private void Awake() { _t = GetComponent<Text>(); }

        private void LateUpdate()
        {
            if (_t == null) return;
            var size = ((RectTransform)transform).rect.size;
            if (!ReferenceEquals(_t.text, _seen))
            {
                string s = _t.text ?? "";
                _holes.Clear();
                if (s.IndexOf(Mark) >= 0)
                {
                    var sb = new System.Text.StringBuilder(s.Length + 8);
                    foreach (char ch in s)
                    {
                        if (ch == Mark) { _holes.Add(sb.Length); sb.Append(Hole); }
                        else sb.Append(ch);
                    }
                    s = sb.ToString();
                    _t.text = s;
                }
                _seen = _t.text;
                if (_holes.Count == 0) { foreach (var ic in _icons) if (ic != null) ic.enabled = false; return; }
                _lastSize = Vector2.zero;   // konumları yeniden hesapla
            }
            if (_holes.Count == 0 || size == _lastSize) return;
            var gen = _t.cachedTextGenerator;
            if (gen == null || gen.characterCount == 0) return;
            _lastSize = size;
            float ppu = _t.pixelsPerUnit <= 0 ? 1 : _t.pixelsPerUnit;
            int fs = gen.fontSizeUsedForBestFit > 0 ? gen.fontSizeUsedForBestFit : _t.fontSize;
            float px = fs / ppu;
            var chars = gen.characters;
            var lines = gen.lines;
            for (int k = 0; k < _holes.Count; k++)
            {
                while (_icons.Count <= k)
                {
                    var go = new GameObject("Coin", typeof(RectTransform));
                    go.transform.SetParent(transform, false);
                    var img = go.AddComponent<Image>();
                    img.sprite = Art.Coin;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                    _icons.Add(img);
                }
                var icon = _icons[k];
                int a = _holes[k], b = a + Hole.Length - 1;
                if (b >= chars.Count || icon == null) { if (icon != null) icon.enabled = false; continue; }
                float x0 = chars[a].cursorPos.x, x1 = chars[b].cursorPos.x + chars[b].charWidth;
                float top = chars[a].cursorPos.y, lh = px * 1.1f;
                for (int li = lines.Count - 1; li >= 0; li--)
                    if (lines[li].startCharIdx <= a) { top = lines[li].topY; lh = lines[li].height; break; }
                var rt = (RectTransform)icon.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                var pv = ((RectTransform)transform).pivot;
                var off = new Vector2((0.5f - pv.x) * size.x, (0.5f - pv.y) * size.y);
                rt.sizeDelta = new Vector2(px * 0.92f, px * 0.92f);
                rt.anchoredPosition = new Vector2((x0 + x1) / 2f / ppu, (top - lh / 2f) / ppu) - off;
                icon.enabled = Art.Coin != null;
            }
            for (int k = _holes.Count; k < _icons.Count; k++) if (_icons[k] != null) _icons[k].enabled = false;
        }
    }
}
