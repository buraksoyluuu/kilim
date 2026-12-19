using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>Ekran temel sınıfı. Build kökün içine kurar; Tick her karede (sayaçlar için).</summary>
    public abstract class UiScreen
    {
        protected App App => App.I;
        public RectTransform Root { get; internal set; }
        /// <summary>Ekran kapandı (yerine başka ekran geldi). Gecikmeli işler bu ekrana bağlıysa artık çalışmaz.</summary>
        public bool Closed { get; internal set; }
        public abstract void Build(RectTransform root);
        /// <summary>Marka ekranı: zemin simgenin mavisi (açılış, yaş, rıza). Oyun dünyası ekranları krem kalır.</summary>
        public virtual bool Brand => false;
        /// <summary>Tam parlama (bloom) yalnız oyun ve kazanç ekranında; menü/harita/ev sakin profilde (beyaz yanmasın).</summary>
        public virtual bool Glow => false;
        public virtual void Tick() { }
        public virtual void OnClose() { }
        /// <summary>Android geri tuşu. true = ele alındı.</summary>
        public virtual bool OnBack() => false;
    }

    /// <summary>Tek aktif ekran + üstünde modallar + toast. Ekran değişince eskisi yok edilir.</summary>
    public sealed class Navigator
    {
        private readonly App _app;
        private readonly RectTransform _screenLayer;
        private readonly RectTransform _modalLayer;
        private readonly RectTransform _toastLayer;
        private readonly RectTransform _overlay;
        private readonly List<RectTransform> _modals = new List<RectTransform>();
        public UiScreen Current { get; private set; }

        /// <summary>Sürüklenen parça gibi üst katman görselleri için (ekranın üstünde, modalın altında).</summary>
        public RectTransform Overlay => _overlay;
        /// <summary>Ekran katmanı (Juice.Shake bunu sarsar).</summary>
        public RectTransform ScreenLayer => _screenLayer;
        /// <summary>Her şeyin üstünde kalan, ekran geçişlerinde silinmeyen katman (zorunlu güncelleme kilidi).</summary>
        public RectTransform LockLayer => _lockLayer;
        private RectTransform _lockLayer;

        public Navigator(App app, RectTransform safeRoot, RectTransform canvasRoot)
        {
            _app = app;
            _screenLayer = Ui.Rect(safeRoot, "Screens").Stretch();
            _overlay = Ui.Rect(canvasRoot, "Overlay").Stretch();
            _modalLayer = Ui.Rect(canvasRoot, "Modals").Stretch();
            _toastLayer = Ui.Rect(canvasRoot, "Toasts").Stretch();
            _lockLayer = Ui.Rect(canvasRoot, "Lock").Stretch();   // en üstte; ekran değişince temizlenmez (zorunlu güncelleme)
            app.gameObject.AddComponent<NavigatorTicker>().Nav = this;
        }

        public bool HasModal => _modals.Count > 0;

        public void Show(UiScreen s)
        {
            CloseAllModals();
            if (Current != null)
            {
                Current.Closed = true;
                Current.OnClose();
                UnityEngine.Object.Destroy(Current.Root.gameObject);
            }
            Ui.Clear(_overlay);
            App.I?.SetBrandBackdrop(s.Brand);
            PostFx.Calm = !s.Glow;
            var root = Ui.Rect(_screenLayer, s.GetType().Name).Stretch();
            s.Root = root;
            Current = s;
            s.Build(root);
            // Geçiş: yeni ekran hafifçe aşağıdan kayarak ve belirerek gelir.
            var g = root.gameObject.AddComponent<CanvasGroup>();
            Fx.Fade(g, 0, 1, Theme.MotionBase);
            Fx.To(root, Theme.MotionSlow, Ease.OutCubic, k => { if (root != null) { root.offsetMin = new Vector2(0, -36 * (1 - k)); root.offsetMax = new Vector2(0, -36 * (1 - k)); } }, null, 0, "enter");
        }

        internal void Tick()
        {
            Current?.Tick();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (HasModal) return; // modal kendi butonlarıyla kapanır
                Current?.OnBack();
            }
        }

        /// <summary>Boş modal kartı açar; içeriği çağıran doldurur. Dönen kart kökü (VStack).</summary>
        public RectTransform Modal(bool dimTapCloses = false)
        {
            var dim = Ui.Panel(_modalLayer, "Modal", Theme.Dim);
            _modals.Add(dim);
            if (dimTapCloses)
            {
                // Ayrı kardeş "yakalayıcı": karta tıklama üst nesneye kabarıp modalı kapatmasın.
                var catcher = Ui.Box(dim, "Catcher", new Color(0, 0, 0, 0));
                ((RectTransform)catcher.transform).Stretch();
                catcher.gameObject.AddComponent<Button>().onClick.AddListener(() => Close(dim));
            }
            var card = Ui.Card(dim, 26, 48);
            card.anchorMin = new Vector2(0.06f, 0.5f);
            card.anchorMax = new Vector2(0.94f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            card.GetComponent<Image>().color = Theme.Cream;
            var fit = card.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // Açılış: karartma belirir, kart esneyerek büyür.
            var dg = dim.gameObject.AddComponent<CanvasGroup>();
            Fx.Fade(dg, 0, 1, 0.18f);
            card.localScale = new Vector3(0.92f, 0.92f, 1);
            Fx.Scale(card, 0.92f, 1f, Theme.MotionSlow * 0.8f, Ease.OutBack);
            // Üstte ince lacivert vurgu: tüm pencereler marka çerçevesiyle aynı dili konuşur
            var accent = Ui.Rect(card, "Accent");
            accent.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            accent.anchorMin = new Vector2(0.38f, 1); accent.anchorMax = new Vector2(0.62f, 1);
            accent.pivot = new Vector2(0.5f, 1); accent.sizeDelta = new Vector2(0, 8); accent.anchoredPosition = new Vector2(0, -14);
            var aimg = accent.gameObject.AddComponent<Image>(); aimg.color = Theme.WithAlpha(Theme.Gold, 0.9f); Ui.Round(aimg, 3f, Art.Pill); aimg.raycastTarget = false;
            return card;
        }

        public void Close(RectTransform modalOrCard)
        {
            var t = modalOrCard;
            while (t != null && !_modals.Contains(t)) t = t.parent as RectTransform;
            if (t == null) return;
            _modals.Remove(t);
            UnityEngine.Object.Destroy(t.gameObject);
        }

        public void CloseAllModals()
        {
            foreach (var m in _modals) if (m != null) UnityEngine.Object.Destroy(m.gameObject);
            _modals.Clear();
        }

        /// <summary>
        /// İki seçenekli onay. Etik kural (Spec 2 §7): ikinci buton (vazgeç/pes et) birinciyle eşit boyda.
        /// </summary>
        public void Confirm(string title, string body, string yes, Action onYes, string no, Action onNo)
        {
            var card = Modal();
            Ui.Label(card, title, 52, Theme.Ink, TextAnchor.MiddleCenter, true);
            if (!string.IsNullOrEmpty(body)) Ui.Label(card, body, 38, Theme.Muted, TextAnchor.MiddleCenter, false, -1);
            Ui.Button(card, yes, () => { Close(card); onYes?.Invoke(); });
            if (no != null) Ui.Button(card, no, () => { Close(card); onNo?.Invoke(); }, Theme.Neutral, Theme.Ink);
        }

        public void Choice(string title, string body, (string label, Action action)[] options)
        {
            var card = Modal();
            Ui.Label(card, title, 52, Theme.Ink, TextAnchor.MiddleCenter, true);
            if (!string.IsNullOrEmpty(body)) Ui.Label(card, body, 38, Theme.Muted);
            for (int i = 0; i < options.Length; i++)
            {
                var (label, action) = options[i];
                Ui.Button(card, label, () => { Close(card); action?.Invoke(); },
                    i == 0 ? Theme.Primary : Theme.Neutral, i == 0 ? Theme.OnAccent : Theme.Ink);
            }
        }

        /// <summary>
        /// Bildirimin dikey yeri (dünya Y). Oyun ekranı tahta ile tezgâh arasındaki boş alanı verir: bildirim alttaki
        /// güçlendirici düğmelerini kapatmasın. Ekran değişince sıfırlanır (varsayılan: alt kenarın biraz üstü).
        /// </summary>
        public Func<float?> ToastWorldY;

        private GameObject _busy;

        /// <summary>Satın alma penceresi gelene kadar ekranı kilitler ve "bağlanılıyor" gösterir (çift dokunmayı da engeller).</summary>
        public void Busy(bool on, string text = "Mağazaya bağlanılıyor…")
        {
            if (_busy != null) { UnityEngine.Object.Destroy(_busy); _busy = null; }
            if (!on) return;
            var bg = Ui.Box(_toastLayer, "Busy", new Color(0f, 0f, 0f, 0.45f));
            ((RectTransform)bg.transform).Stretch();
            bg.raycastTarget = true;
            var t = Ui.Label(bg.transform, text, 42, Color.white, TextAnchor.MiddleCenter, true);
            ((RectTransform)t.transform).Stretch(40, 0, 40, 0);
            var g = bg.gameObject.AddComponent<CanvasGroup>();
            Fx.Fade(g, 0, 1, 0.15f);
            var me = bg.gameObject;
            _busy = me;
            // güvenlik: mağaza hiç yanıt vermezse 20 sn sonra kilidi kaldır
            Fx.To(g, 0.01f, Ease.OutQuad, k => { }, () => { if (_busy == me) Busy(false); }, 20f, "busy");
        }

        /// <param name="at">Ekran yüksekliğine göre konum (0 alt, 1 üst); boşsa her zamanki yer. Nine'nin altyazısı üstte: pencere düğmelerini örtmesin.</param>
        public void Toast(string text, float seconds = 2.2f, float? at = null)
        {
            Ui.Clear(_toastLayer); // üst üste binmesin
            var box = Ui.Box(_toastLayer, "Toast", new Color(0.17f, 0.12f, 0.09f, 0.94f));
            var rt = (RectTransform)box.transform;
            float ay = 0.12f;
            try
            {
                float? wy = ToastWorldY?.Invoke();
                if (wy.HasValue)
                {
                    var c = new Vector3[4];
                    ((RectTransform)_toastLayer).GetWorldCorners(c);
                    float h = c[1].y - c[0].y;
                    if (h > 1f) ay = Mathf.Clamp((wy.Value - c[0].y) / h, 0.1f, 0.9f);
                }
            }
            catch (Exception) { ay = 0.12f; }
            if (at.HasValue) ay = at.Value;
            rt.anchorMin = new Vector2(0.08f, ay);
            rt.anchorMax = new Vector2(0.92f, ay);
            rt.sizeDelta = new Vector2(0, 130);
            box.raycastTarget = false;
            Ui.Soft(box, 8);
            var t = Ui.Label(box.transform, text, 36, Color.white);
            ((RectTransform)t.transform).Stretch(28, 0, 28, 0);
            var g = box.gameObject.AddComponent<CanvasGroup>();
            Fx.Fade(g, 0, 1, 0.18f);
            Fx.Move(rt, new Vector2(0, -60), Vector2.zero, 0.3f, Ease.OutBack);
            Fx.To(g, 0.25f, Ease.OutQuad, k => g.alpha = 1 - k, () => { if (box != null) UnityEngine.Object.Destroy(box.gameObject); }, seconds, "out");
        }
    }

    public sealed class NavigatorTicker : MonoBehaviour
    {
        public Navigator Nav;
        private void Update() => Nav?.Tick();
    }
}
