using System;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Marka dili: simgenin laciverdi zemin, krem yazı, dokuma karo işareti. Açılış › yaş › rıza boyunca aynı;
    /// oyun dünyası (krem kâğıt) ilk bölümle başlar. Kartlar krem, birincil eylem kiremit kırmızısı.
    /// </summary>
    public static class BrandUi
    {
        public static Color Blue => Theme.Navy;
        public static readonly Color BlueDeep = Theme.Hex("0B1E4F");
        public static readonly Color Text = Theme.Hex("F6EAD2");
        public static readonly Color Soft = Theme.Hex("C9D6F2");

        /// <summary>Dokuma karo işareti (3x3, son karo yerinde).</summary>
        public static Image Mark(Transform parent, float size)
        {
            var img = Ui.Icon(parent, Art.Get("brand_mark"), size);
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static readonly Color BlueLight = Theme.Hex("2B427E");
        /// <summary>Eski lacivert çerçeve + altın kenar (krem dünyada gerekliydi). Tek zemin kuralında kapalı.</summary>
        public static bool Framed = false;

        /// <summary>
        /// Lacivert çerçeve: ekran kenarına (üst ya da alt) taşan zemin; içerik kremde kalır. Yığının ilk çocuğu olur
        /// (her şeyin arkasında), düzene katılmaz; sınırı verilen öğenin altına/üstüne her karede hizalanır.
        /// </summary>
        public static RectTransform Chrome(RectTransform stack, RectTransform edge, bool top)
        {
            var rt = Ui.Rect(stack, top ? "ChromeTop" : "ChromeBottom");
            rt.SetAsFirstSibling();
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            if (!Framed) { rt.gameObject.SetActive(false); return rt; }   // tek zemin: tüm ekranlar zaten lacivert, çerçeve/geçiş yok
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Blue; img.raycastTarget = false;
            if (Art.Pattern != null)
            {
                var pat = Ui.Rect(rt, "Pattern").Stretch().gameObject.AddComponent<Image>();
                pat.sprite = Art.Pattern; pat.type = Image.Type.Tiled; pat.color = new Color(1f, 1f, 1f, 0.05f); pat.raycastTarget = false;
            }
            // iç kenarda ince altın çizgi (kilim kenarı hissi)
            var line = Ui.Rect(rt, "Edge");
            line.anchorMin = new Vector2(0, top ? 0 : 1); line.anchorMax = new Vector2(1, top ? 0 : 1);
            line.pivot = new Vector2(0.5f, top ? 1 : 0); line.sizeDelta = new Vector2(0, 5); line.anchoredPosition = Vector2.zero;
            var li = line.gameObject.AddComponent<Image>(); li.color = Theme.WithAlpha(Theme.Gold, 0.75f); li.raycastTarget = false;
            // Yumuşak geçiş: laciverdin gölgesi kremin üstüne hafifçe süzülür (sert kesim olmasın)
            var fade = Ui.Rect(rt, "Fade");
            fade.anchorMin = new Vector2(0, top ? 0 : 1); fade.anchorMax = new Vector2(1, top ? 0 : 1);
            fade.pivot = new Vector2(0.5f, 1); fade.sizeDelta = new Vector2(0, 64);
            fade.anchoredPosition = top ? new Vector2(0, -5) : new Vector2(0, 69);
            if (!top) fade.localScale = new Vector3(1, -1, 1);
            var fi = fade.gameObject.AddComponent<Image>(); fi.sprite = Art.Get("fade_down"); fi.color = Theme.WithAlpha(Blue, 0.28f); fi.raycastTarget = false;
            if (fi.sprite == null) fade.gameObject.SetActive(false);
            var c = rt.gameObject.AddComponent<ChromeFit>();
            c.Edge = edge; c.Top = top;
            return rt;
        }

        /// <summary>Lacivert zeminde cam seçim düğmesi (yarı saydam, ince açık kenar). Seçilince altın.</summary>
        public static Button Chip(Transform parent, string text, Action onClick, float h = 92, int fs = 34)
        {
            var b = Ui.Button(parent, text, onClick, new Color(1, 1, 1, 0.1f), Text, h, fs);
            foreach (Transform c in b.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
            var ol = b.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.79f, 0.84f, 0.95f, 0.35f); ol.effectDistance = new Vector2(2, -2);
            return b;
        }

        public static void ChipSelected(Button b, bool on)
        {
            b.targetGraphic.color = on ? Theme.Gold : new Color(1, 1, 1, 0.1f);
            var t = Ui.ButtonLabel(b); if (t != null) t.color = on ? Theme.Ink : Text;
        }

        /// <summary>Yazı gibi görünen bağlantı (çerçevesiz).</summary>
        public static Button Link(Transform parent, string text, Action onClick, float h = 64)
        {
            var b = Ui.Button(parent, text, onClick, new Color(1, 1, 1, 0), Soft, h, 30);
            foreach (Transform c in b.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
            var sh = b.GetComponent<Shadow>(); if (sh != null) sh.enabled = false;
            return b;
        }
    }

    /// <summary>
    /// 8.1 Açılış: uygulama simgesinin sahnesiyle başlar (aynı mavi, aynı 8 dokuma karo, havadaki son karo).
    /// Son karo yerine oturur › altın parıltı › "Kilim" yazısı. iOS açılış görseli de simgenin kendisidir;
    /// simge › sistem açılışı › oyun açılışı kesintisiz tek bir hikâye olur (~2,2 sn).
    /// </summary>
    public sealed class SplashScreen : UiScreen
    {
        public override bool Brand => true;

        private static void Place(RectTransform rt, float cx, float cy, float w, float h)
        {
            // simge pikseli (1024 kare, y aşağı) › sahne içi bağıl çapa; sahne hangi boyda olursa olsun ölçeklenir
            rt.anchorMin = new Vector2((cx - w / 2) / 1024f, 1 - (cy + h / 2) / 1024f);
            rt.anchorMax = new Vector2((cx + w / 2) / 1024f, 1 - (cy - h / 2) / 1024f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public override void Build(RectTransform root)
        {
            var stage = Ui.Rect(root, "Stage");
            stage.anchorMin = new Vector2(0.02f, 0.6f); stage.anchorMax = new Vector2(0.98f, 0.6f);
            stage.pivot = new Vector2(0.5f, 0.5f); stage.sizeDelta = Vector2.zero; stage.anchoredPosition = Vector2.zero;
            var fit = stage.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight; fit.aspectRatio = 1f;
            var stageGroup = stage.gameObject.AddComponent<CanvasGroup>();

            var baseSpr = Art.Get("splash_base");
            var tileSpr = Art.Get("splash_tile");
            if (baseSpr == null || tileSpr == null) { App.Delay(0.8f, Route); return; }
            var bi = Ui.Rect(stage, "Base").Stretch().gameObject.AddComponent<Image>();
            bi.sprite = baseSpr; bi.raycastTarget = false;

            // Son karo: simgedeki havadaki hâliyle başlar (merkez 814,732 · 30° · %110), boş yuvaya (773,740) oturur
            var tile = Ui.Rect(stage, "Tile");
            Place(tile, 814, 732, 254, 260);
            var ti = tile.gameObject.AddComponent<Image>();
            ti.sprite = tileSpr; ti.raycastTarget = false;
            tile.localEulerAngles = new Vector3(0, 0, 30f);
            tile.localScale = Vector3.one * 1.1f;

            // Yazı (karoların altında, başta görünmez)
            var words = Ui.Rect(stage, "Words");
            words.anchorMin = new Vector2(0, 0); words.anchorMax = new Vector2(1, 0); words.pivot = new Vector2(0.5f, 1);
            words.sizeDelta = new Vector2(0, 300); words.anchoredPosition = new Vector2(0, 10);
            var wg = words.gameObject.AddComponent<CanvasGroup>();
            wg.alpha = 0;
            var title = Ui.Label(words, "Kilim", 168, Theme.Hex("F6EAD2"), TextAnchor.UpperCenter, true, 200);
            var trt = (RectTransform)title.transform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(0, 200); trt.anchoredPosition = Vector2.zero;
            var sh = title.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.02f, 0.06f, 0.2f, 0.6f); sh.effectDistance = new Vector2(0, -6);
            var sub = Ui.Label(words, Loc.T("desen desen, ilmek ilmek"), 44, Theme.Hex("C9D6F2"), TextAnchor.UpperCenter, false, 60);
            var srt = (RectTransform)sub.transform;
            srt.anchorMin = new Vector2(0, 1); srt.anchorMax = new Vector2(1, 1); srt.pivot = new Vector2(0.5f, 1);
            srt.sizeDelta = new Vector2(0, 60); srt.anchoredPosition = new Vector2(0, -200);

            // 1) Son karo süzülüp yerine oturur
            Fx.To(tile, 0.62f, Ease.OutBack, k =>
            {
                Place(tile, Mathf.LerpUnclamped(814f, 773f, k), Mathf.LerpUnclamped(732f, 740f, k), 254, 260);
                tile.localEulerAngles = new Vector3(0, 0, Mathf.LerpUnclamped(30f, 0f, k));
                tile.localScale = Vector3.one * Mathf.LerpUnclamped(1.1f, 1f, k);
            }, () =>
            {
                // 2) Oturma: tık + altın parıltı + karo kümesi hafifçe nefes alır
                float w = stage.rect.width;
                var at = new Vector2((773f - 512f) / 1024f * w, (512f - 740f) / 1024f * w);
                Audio.Play("place", 0.8f);
                Haptic.Light();
                Fx.Flash(stage, at, w * 0.42f, new Color(1f, 0.82f, 0.38f, 0.85f), 0.55f);
                Fx.Sparkles(stage, at, 12, new Color(1f, 0.86f, 0.45f), w * 0.2f);
                Fx.Flash(stage, Vector2.zero, w * 1.1f, new Color(1f, 0.9f, 0.6f, 0.25f), 0.7f);
                Fx.To(stage, 0.4f, Ease.OutQuad, k => stage.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(k * Mathf.PI)));
                // 3) Ad ve alt yazı
                Fx.To(words, 0.5f, Ease.OutCubic, k =>
                {
                    wg.alpha = k;
                    words.anchoredPosition = new Vector2(0, 10 - 30f * (1 - k));
                }, null, 0.1f);
            }, 0.75f);   // ilk kareler yükleme takılmasında kaybolmasın: karo, ekran görünür olduktan sonra oturur

            // 4) Ana ekrana yumuşak geçiş
            App.Delay(2.6f, () => Fx.Fade(stageGroup, 1, 0, 0.28f, 0, Route));   // mavi zemin kalır: yaş ekranı aynı zeminde açılır
        }

        /// <summary>Yaş/rıza ekranları bitince yapılacak iş (ilk galibiyetten sonra sorulduğunda: oyuncu kaldığı yere döner).</summary>
        public static Action AfterGate;

        /// <summary>Önce oyun (15.12): yeni oyuncu hiçbir form görmeden 1. bölüme girer; yaş sorusu ilk galibiyetten sonra gelir.
        /// O ana kadar reklam ve analitik SDK'ları başlatılmaz (yalnız anonim sayaçlar).</summary>
        public static bool PlayFirst(PlayerProfile p) => !p.AgeChosen && p.Age != AgeBand.Adult && p.CurrentLevel <= 1;

        public static void Route()
        {
            var app = App.I;
            var p = app.Profile;
            if (PlayFirst(p)) { app.StartLevel(1); return; }
            // Nötr yaş sorusu (karma kitle): ilk açılışta bir kez doğum yılı. 0.5.4 test sürümünde sessizce "genç" sayılanlara da bir kez sorulur.
            // 13 altı engellenmez: 18 altı herkes aynı çocuk korumasıyla oynar (kişiselleştirilmemiş reklam, takip yok, analitik yok).
            if (p.Age == AgeBand.Unknown || (!p.AgeChosen && p.Age != AgeBand.Adult)) { app.Nav.Show(new AgeGateScreen()); return; }
            if (p.Age == AgeBand.Blocked) { p.Age = AgeBand.Teen; app.Save(); }
            if (!p.ConsentDone) { app.Nav.Show(new ConsentScreen()); return; }
            app.InitSdksAfterConsent(p.UmpDone);
            if (AfterGate != null) { var a = AfterGate; AfterGate = null; a(); return; }
            // Yeni oyuncu doğrudan 1. bölüme girer (ilk hamle öne alındı); tanıtım hikâyesi ilk kez ana ekrana
            // gelirken gösterilir (App.GoHome). Oynanışı 1. bölümdeki rehber anlatır.
            bool fresh = p.CurrentLevel == 1 && p.AttemptsOf(1) == 0;
            if (fresh) app.StartLevel(1);
            else app.GoHome();
        }
    }

    /// <summary>
    /// Tanıtım hikâyesi (ilk açılış, Ayarlar'dan yeniden izlenebilir): Nine, köydeki eski ev ve dokuma tezgâhı.
    /// 4 sayfa, kaydırmalı geçiş; "Geç" her sayfada.
    /// </summary>
    public sealed class IntroScreen : UiScreen
    {
        private static readonly (string art, string title, string body)[] Pages =
        {
            ("intro_1", "Nine seni çağırıyor", "Köydeki eski ev yıllardır bekliyor. Nine'nin dokuma tezgâhı tozlanmış, avlunun çeşmesi kurumuş."),
            ("intro_2", "İlmek ilmek dokuyacaksın", "Renkli parçaları tezgâha yerleştir. Tezgâhı tamamen doldurunca kilim biter."),
            ("intro_3", "Desen yıldız getirir", "Parçanın rengi desendeki izle eşleşirse altın çerçeve parlar. Tam desen = 3 yıldız."),
            ("intro_4", "Evi birlikte onaralım", "Her yıldız bir ilmek kazandırır. İlmeklerle evi, bağ evini, yaylayı… yeniden canlandır."),
        };

        private readonly Action _done;
        private int _page;
        private RectTransform _pageRoot;
        private RectTransform _dots;
        private Text _nextLabel;

        public IntroScreen(Action done) { _done = done; }

        public override void Build(RectTransform root)
        {
            var v = Ui.VStack(root, 24, 56).Stretch();
            var top = Ui.HStack(v, 0, 0, TextAnchor.MiddleRight, 90);
            top.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            Ui.Button(top, "Geç", Finish, Theme.Neutral, Theme.Ink, 84, 32, 180);
            _pageRoot = Ui.Rect(v, "Page");
            Ui.Size(_pageRoot.gameObject, -1, -1, -1, 1);
            _dots = Ui.HStack(v, 18, 0, TextAnchor.MiddleCenter, 40);
            _dots.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var next = Ui.Button(v, "İleri", Next, Theme.Primary, Theme.OnAccent, 150, 52);
            _nextLabel = Ui.ButtonLabel(next);
            Render(0);
        }

        private void Render(int dir)
        {
            Ui.Clear(_pageRoot);
            var (art, title, body) = Pages[_page];
            var page = Ui.VStack(_pageRoot, 28, 0, TextAnchor.MiddleCenter).Stretch();
            var pic = Ui.Box(page, "Art", Theme.Sand);
            Ui.Round(pic, 1.2f);
            Ui.Size(pic.gameObject, -1, 560);
            Ui.Soft(pic, 10);
            var img = Ui.Icon(pic.transform, Art.Get(art), 0);
            img.preserveAspect = true;
            img.rectTransform.Stretch(16, 16, 16, 16);
            if (img.sprite == null) { img.sprite = Art.Nine; }
            Ui.Label(page, title, 66, Theme.Primary, TextAnchor.MiddleCenter, true, 100);
            Ui.Label(page, body, 42, Theme.Ink, TextAnchor.UpperCenter, false, 260);
            if (dir != 0)
            {
                var rt = (RectTransform)page;
                Fx.To(rt, 0.35f, Ease.OutCubic, k => { if (rt != null) { float x = (1 - k) * 260 * dir; rt.offsetMin = new Vector2(x, 0); rt.offsetMax = new Vector2(x, 0); } });
            }
            var g = page.gameObject.AddComponent<CanvasGroup>();
            Fx.Fade(g, 0, 1, 0.3f);
            Fx.PopIn(pic.transform, 0.45f);

            Ui.Clear(_dots);
            for (int i = 0; i < Pages.Length; i++)
            {
                var d = Ui.Box(_dots, "Dot", i == _page ? Theme.Primary : Theme.Neutral, i == _page ? 56 : 24, 24);
                Ui.Round(d, 1f, Art.Pill);
            }
            _nextLabel.text = Loc.T(_page == Pages.Length - 1 ? "Başla" : "İleri");
        }

        private void Next()
        {
            if (_page >= Pages.Length - 1) { Finish(); return; }
            _page++;
            Render(1);
        }

        private void Finish()
        {
            if (!App.Profile.IntroSeen) App.Analytics.Track("intro_done", ("page", _page + 1), ("pages", Pages.Length), ("skipped", _page < Pages.Length - 1));
            App.Profile.IntroSeen = true;
            App.Save();
            _done?.Invoke();
        }

        public override bool OnBack() { if (_page > 0) { _page--; Render(-1); } return true; }
    }

    /// <summary>
    /// 8.2 Yaş + 8.3 Rıza tek ekranda: doğum yılı iki adımda seçilir (önce on yıl, sonra yıl); yıl seçilince altta rıza
    /// düğmeleri belirir (yetişkin: "Kabul et" / "Yalnızca gerekli"; 18 altı: analitik kapalı, tek "Devam").
    /// Varsayılan seçim ve önceden işaretli onay yok. Uzun liste kaydırma yok.
    /// </summary>
    public sealed class AgeGateScreen : UiScreen
    {
        private int _selected;
        private int _decade;
        private RectTransform _bottom;
        private RectTransform _years;
        private RectTransform _decades;
        private Text _display;
        private Text _displayHint;

        public override bool Brand => true;

        public override void Build(RectTransform root)
        {
            var v = Ui.VStack(root, 18, 48, TextAnchor.UpperCenter).Stretch();
            Ui.Spacer(v, 10);
            var mark = BrandUi.Mark(v, 250);
            Fx.PopIn(mark.transform, 0.45f);
            var hi = Ui.Label(v, App.Profile.CurrentLevel > 1 ? "İlk kilimin hazır!" : "Hoş geldin!", 76, BrandUi.Text, TextAnchor.MiddleCenter, true, 96);
            Fx.PopIn(hi.transform, 0.45f, 0.05f);
            Ui.Label(v, "Oyunu sana göre ayarlamak için doğum yılını seç. Yalnızca cihazında saklanır.", 34, BrandUi.Soft, TextAnchor.MiddleCenter, false, 96);

            // Kartsız seçim: yıl doğrudan laciverdin üstünde büyük; on yıl › yıl cam düğmeler
            var pick = Ui.VStack(v, 14, 0, TextAnchor.UpperCenter);
            _display = Ui.Label(pick, "— — — —", 108, BrandUi.Text, TextAnchor.MiddleCenter, true, 130);
            _displayHint = Ui.Label(pick, "Doğum yılın", 28, BrandUi.Soft, TextAnchor.MiddleCenter, false, 36);
            Ui.Spacer(pick, 10);
            _decades = Ui.VStack(pick, 14, 0);
            int thisYear = App.Clock.UtcNow.Year;
            int firstDecade = AgePolicy.MinYear / 10 * 10;
            RectTransform line = null;
            int n = 0;
            for (int d = thisYear / 10 * 10; d >= firstDecade; d -= 10, n++)
            {
                if (n % 4 == 0) line = Ui.HStack(_decades, 14, 0, TextAnchor.MiddleCenter, 92);
                int dec = d;
                var db = BrandUi.Chip(line, $"{dec}'ler", () => PickDecade(dec));
                db.name = "Dec" + dec;
            }
            while (n % 4 != 0) { Ui.Spacer(line, 92); n++; }
            Ui.Spacer(pick, 10);
            _years = Ui.VStack(pick, 14, 0, TextAnchor.MiddleCenter);
            Ui.Size(_years.gameObject, -1, 198);
            Ui.Label(_years, "Önce on yılı seç", 30, BrandUi.Soft, TextAnchor.MiddleCenter, false, 198);

            Ui.Spacer(v);
            Ui.Label(v, "İsteğe bağlı: oyunu geliştirmek için anonim kullanım verisi. Hiçbir seçim oyunu kısıtlamaz.", 28, BrandUi.Soft, TextAnchor.MiddleCenter, false, 72);
            BrandUi.Link(v, "KVKK aydınlatma metnini oku ›", () => ConsentScreen.KvkkText(App), 56);
            _bottom = Ui.VStack(v, 12, 0);
            Ui.Size(_bottom.gameObject, -1, 238);
            BuildBottom();
        }

        /// <summary>Alt düğmeler: yıl seçilmeden pasif "Devam"; yetişkinde iki belirgin rıza seçeneği; 18 altında tek "Devam".</summary>
        private void BuildBottom()
        {
            Ui.Clear(_bottom);
            var band = _selected == 0 ? AgeBand.Unknown : AgePolicy.BandFor(_selected, App.Clock.LocalDate());
            if (band == AgeBand.Adult)
            {
                var accept = Ui.Button(_bottom, "Kabul et ve devam et", () => Submit(true), Theme.Primary, Theme.OnAccent, 130, 44);
                Fx.Shimmer(accept.targetGraphic, 2.6f, 0.5f);
                BrandUi.Chip(_bottom, "Yalnızca gerekli olanlar", () => Submit(false), 96, 32);
            }
            else
            {
                Ui.Spacer(_bottom, 96);
                if (_selected == 0)
                {
                    // Pasif: laciverde gömülü, ince kenarlı yer tutucu (soluk kırmızı "bozuk düğme" görünmesin)
                    var go = Ui.Button(_bottom, "Doğum yılını seç", null, new Color(1, 1, 1, 0.08f), BrandUi.Soft, 130, 40);
                    go.interactable = false;
                    var ol = go.gameObject.AddComponent<Outline>();
                    ol.effectColor = new Color(0.79f, 0.84f, 0.95f, 0.35f); ol.effectDistance = new Vector2(2, -2);
                    foreach (Transform c in go.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
                }
                else Ui.Button(_bottom, "Devam", () => Submit(false), Theme.Primary, Theme.OnAccent, 130, 44);
            }
        }

        private void PickDecade(int dec)
        {
            bool first = _decade != dec;
            _decade = dec;
            foreach (var b in _decades.GetComponentsInChildren<Button>())
                BrandUi.ChipSelected(b, b.name == "Dec" + dec);
            Ui.Clear(_years);
            int thisYear = App.Clock.UtcNow.Year;
            RectTransform line = null;
            for (int i = 0; i < 10; i++)
            {
                if (i % 5 == 0) line = Ui.HStack(_years, 12, 0, TextAnchor.MiddleCenter, 92);
                int y = dec + i;
                bool valid = y >= AgePolicy.MinYear && y <= thisYear;
                var b = BrandUi.Chip(line, y.ToString(), () => Pick(y));
                BrandUi.ChipSelected(b, y == _selected);
                if (!valid) { b.interactable = false; Ui.ButtonLabel(b).color = Theme.WithAlpha(BrandUi.Soft, 0.35f); }
                if (first) Fx.PopIn(b.transform, 0.3f, i * 0.025f);
            }
        }

        private void Pick(int year)
        {
            _selected = year;
            _display.text = year.ToString();
            _display.color = Theme.Gold;
            _displayHint.text = Loc.T("Doğum yılın");
            Fx.Pop(_display.transform, 1.15f);
            PickDecade(_decade);
            BuildBottom();
        }

        private void Submit(bool analytics)
        {
            if (_selected == 0) return;
            var p = App.Profile;
            p.BirthYear = _selected;
            p.Age = AgePolicy.BandFor(_selected, App.Clock.LocalDate());
            App.Analytics.Track("age_gate", ("band", AgePolicy.AnalyticsBand(p.Age)));
            if (p.Age == AgeBand.Blocked) p.Age = AgeBand.Teen;   // 13 altı engellenmez; 18 altı ile aynı koruma
            p.AgeChosen = true;
            App.Save();
            if (p.Age == AgeBand.Unknown) { SplashScreen.Route(); return; }
            ConsentScreen.Complete(App, analytics && p.Age == AgeBand.Adult);
        }
    }

    /// <summary>13 yaş altı engel (UAT AGE-02). Değişiklik yalnızca Destek ile.</summary>
    public sealed class BlockedScreen : UiScreen
    {
        public override bool Brand => true;

        public override void Build(RectTransform root)
        {
            var v = Ui.VStack(root, 32, 80, TextAnchor.MiddleCenter).Stretch();
            BrandUi.Mark(v, 220);
            Ui.Label(v, "Bu oyun 13 yaş ve üzeri içindir", 60, BrandUi.Text, TextAnchor.MiddleCenter, true, 200);
            Ui.Label(v, "Yanlış seçim yaptıysan destek e-postamıza yazabilirsin: oyunkilim@gmail.com", 36, BrandUi.Soft, TextAnchor.MiddleCenter, false, 160);
        }
    }

    /// <summary>8.3 Rıza (yaşı önceki sürümde girmiş ama rızası eksik oyuncu için; yeni oyuncuda rıza yaş ekranındadır). Ardından UMP (AB/UK).</summary>
    public sealed class ConsentScreen : UiScreen
    {

        public override bool Brand => true;

        public override void Build(RectTransform root)
        {
            var v = Ui.VStack(root, 22, 56, TextAnchor.UpperCenter).Stretch();
            Ui.Spacer(v, 10);
            var mark = BrandUi.Mark(v, 200);
            Fx.PopIn(mark.transform, 0.45f);
            Ui.Label(v, "Gizlilik ve rıza", 64, BrandUi.Text, TextAnchor.MiddleCenter, true, 90);
            var card = Ui.Card(v, 12, 34, new Color(1, 1, 1, 0.08f));
            var col = card.gameObject.AddComponent<Outline>();
            col.effectColor = new Color(0.79f, 0.84f, 0.95f, 0.25f); col.effectDistance = new Vector2(2, -2);
            Ui.Label(card, "Zorunlu", 38, BrandUi.Text, TextAnchor.MiddleLeft, true, 50);
            Ui.Label(card, "Oyun ilerlemen ve satın alımların cihazında ve bulut kaydında saklanır.", 34, BrandUi.Soft, TextAnchor.MiddleLeft, false, 100);
            Ui.Label(card, "İsteğe bağlı", 38, BrandUi.Text, TextAnchor.MiddleLeft, true, 50);
            Ui.Label(card, "Oyunu geliştirmek için anonim kullanım verisi (analitik).", 34, BrandUi.Soft, TextAnchor.MiddleLeft, false, 100);
            BrandUi.Link(v, "KVKK aydınlatma metnini oku ›", () => KvkkText(App), 56);
            Ui.Spacer(v);
            Ui.Label(v, "Hiçbir seçim oyunu kısıtlamaz.", 30, BrandUi.Soft, TextAnchor.MiddleCenter, false, 44);
            // Belirgin onay (KVKK/GDPR: önceden işaretli değil; seçim açıkça oyuncunun). 18 yaş altında analitik kapalı kalır.
            bool minor = App.Profile.Age != AgeBand.Adult;
            if (!minor)
            {
                var accept = Ui.Button(v, "Kabul et ve devam et", () => Complete(App, true), Theme.Primary, Theme.OnAccent, 130, 44);
                Fx.Shimmer(accept.targetGraphic, 2.6f, 0.5f);
                BrandUi.Chip(v, "Yalnızca gerekli olanlar", () => Complete(App, false), 96, 32);
            }
            else Ui.Button(v, "Devam", () => Complete(App, false));
        }

        public static void KvkkText(App app)
        {
            app.Nav.Confirm("Aydınlatma metni",
                "Veri sorumlusu: Kilim Games. İşlenen veriler: oyun ilerlemesi, satın alma kayıtları, (rıza verirsen) anonim kullanım verisi. Amaç: oyunu sunmak ve geliştirmek. Haklarını Ayarlar › Verilerimi sil ve destek e-postası üzerinden kullanabilirsin.",
                "Kapat", null, null, null);
        }

        /// <summary>Açık/kapalı anahtar: solda etiket, sağda kayan düğme (iOS/Android tarzı).</summary>
        public static Button Toggle(Transform parent, string label, bool initial, Action<bool> changed)
        {
            bool state = initial;
            Button b = null;
            Image track = null;
            RectTransform krt = null;
            b = Ui.Button(parent, "", () =>
            {
                state = !state;
                Paint(true);
                changed(state);
            }, Theme.Panel, Theme.Ink, 110, 36);
            var text = Ui.ButtonLabel(b);
            text.alignment = TextAnchor.MiddleLeft;
            ((RectTransform)text.transform).Stretch(32, 0, 170, 6);
            text.text = Loc.T(label);
            track = Ui.Box(b.transform, "Track", Theme.Neutral);
            Ui.Round(track, 1f, Art.Pill);
            track.raycastTarget = false;
            var trt = track.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(1, 0.5f);
            trt.pivot = new Vector2(1, 0.5f);
            trt.sizeDelta = new Vector2(120, 64);
            trt.anchoredPosition = new Vector2(-28, 3);
            var knob = Ui.Box(track.transform, "Knob", Color.white);
            Ui.Round(knob, 1f, Art.Pill);
            Ui.Soft(knob, 3);
            knob.raycastTarget = false;
            krt = knob.rectTransform;
            krt.anchorMin = krt.anchorMax = new Vector2(0, 0.5f);
            krt.pivot = new Vector2(0.5f, 0.5f);
            krt.sizeDelta = new Vector2(52, 52);
            void Paint(bool anim)
            {
                track.color = state ? Theme.Ok : Theme.Neutral;
                float x = state ? 88 : 32;
                if (anim) { float from = krt.anchoredPosition.x; Fx.To(krt, 0.2f, Ease.OutBack, k => krt.anchoredPosition = new Vector2(Mathf.LerpUnclamped(from, x, k), 0)); }
                else krt.anchoredPosition = new Vector2(x, 0);
            }
            Paint(false);
            return b;
        }

        /// <summary>
        /// Rıza seçimini kaydeder ve akışı sürdürür. UMP (AB/UK) burada; iOS ATT izni ilk bölümden sonra, ana ekrana ilk
        /// gelişte sorulur — DEĞİŞTİ: ATT yine burada, rızadan hemen sonra sorulur (App Review 2.1).
        /// </summary>
        public static void Complete(App app, bool analytics)
        {
            var p = app.Profile;
            p.AnalyticsConsent = analytics;
            app.Analytics.Track("consent", ("kvkk_analytics", analytics));

            void Finish(bool umpPersonalized)
            {
                p.UmpDone = umpPersonalized;
                p.ConsentDone = true;
                app.Analytics.RefreshConsent();
                app.Save();
                // iOS izleme izni (ATT) yetişkinde burada, ilk açılışta ve hiçbir veri toplanmadan önce sorulur
                // (App Review 2.1: ilk bölümden sonraya alınınca incelemede bulunamamıştı). Sistem penceresi doğrudan açılır.
                if (p.Age == AgeBand.Adult && app.Consent.AttSupported && !p.AttAsked)
                {
                    p.AttAsked = true;
                    app.Save();
                    app.Consent.RequestAtt(_ => { app.Analytics.RefreshConsent(); SplashScreen.Route(); });
                    return;
                }
                SplashScreen.Route();
            }

            if (p.Age == AgeBand.Adult && app.Consent.UmpRequired) app.Consent.ShowUmpForm(Finish);
            else Finish(p.Age == AgeBand.Adult);
        }
    }

    /// <summary>Lacivert çerçeveyi sınır öğesine hizalar (düzen değiştikçe kendini günceller).</summary>
    public sealed class ChromeFit : MonoBehaviour
    {
        public RectTransform Edge;
        public bool Top;
        public float Margin = 16f;
        private readonly Vector3[] _c = new Vector3[4];
        private float _last = float.NaN;

        private void LateUpdate()
        {
            if (Edge == null) return;
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            Edge.GetWorldCorners(_c);
            float y = parent.InverseTransformPoint(Top ? _c[0] : _c[1]).y;
            if (y == _last) return;
            _last = y;
            var r = parent.rect;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            if (Top) { rt.offsetMin = new Vector2(-400, y - Margin - r.yMin); rt.offsetMax = new Vector2(400, 2400); }
            else { rt.offsetMin = new Vector2(-400, -2400); rt.offsetMax = new Vector2(400, y + Margin - r.yMax); }
        }
    }
}
