using System;
using System.Collections.Generic;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Usta Sıralaması (0.6.0): Bugün / Bu hafta / Tüm zamanlar sekmeleri. Oyuncunun kartı en üstte (sıra, puan,
    /// bir üstteki oyuncu ve kalan puan), ilk üç kürsüde, ilk 10 listede, oyuncunun çevresi (5 üst 5 alt) altta;
    /// oyuncunun satırı altın renkte ve nefes alır. Takma adı seçilmediyse "Adını seç" kartı çıkar.
    /// Sunucu gerçek oyuncuları ve tabloyu dolduran rakipleri tek listede verir (Backend/worker/src/bots.ts).
    /// </summary>
    public sealed class LeaderboardScreen : UiScreen
    {
        private RectTransform _body, _tabs;
        private static string _tab = "week";   // ekrandan çıkıp gelince son seçilen sekme kalır

        public override void Build(RectTransform root)
        {
            var app = App;
            var v = Ui.VStack(root, 14, 28).Stretch();
            Ui.Band(v);
            Ui.Header(v, "Usta Sıralaması", app.GoHome, app);
            _tabs = Ui.HStack(v, 10, 0, TextAnchor.MiddleCenter, 96, "Tabs");
            _body = Ui.Scroll(v, 18, 24);
            Render();
            app.Score.Refresh(() => { if (!Closed) Render(); });
            app.Analytics.Track("leaderboard_viewed", ("tab", _tab));
        }

        private void Tabs()
        {
            Ui.Clear(_tabs);
            foreach (var (key, label) in new[] { ("day", "Bugün"), ("week", "Bu hafta"), ("all", "Tüm zamanlar") })
            {
                var k = key;
                bool on = _tab == k;
                var b = Ui.Button(_tabs, Loc.T(label), () => { if (_tab == k) return; _tab = k; App.Analytics.Track("leaderboard_tab", ("tab", k)); Render(); },
                    on ? Theme.Primary : Theme.Neutral, on ? Theme.OnAccent : Theme.Ink, 88, 32);
                Ui.Fit(Ui.ButtonLabel(b), 0.6f);
            }
        }

        private ScoreBoard Board(ScoreSummary s) => s == null ? null : _tab == "day" ? s.Day : _tab == "all" ? s.All : s.WeekBoard;

        private void Render()
        {
            var app = App;
            Tabs();
            Ui.Clear(_body);
            var s = app.Score.Summary;
            var b = Board(s);

            if (s != null && !s.NickSet) NickCard();
            MyCard(s, b);
            if (b != null && b.Top.Count > 0)
            {
                Podium(b);
                if (b.Top.Count > 3) List(Loc.T("İlk 10"), b.Top.GetRange(3, b.Top.Count - 3));
            }
            if (b != null && b.Rank > 10 && b.Around.Count > 0) List(Loc.T("Çevrendeki oyuncular"), b.Around);
            Footer(s);
        }

        private void NickCard()
        {
            var app = App;
            var c = Ui.Card(_body, 10, 26, Theme.WithAlpha(Theme.Gold, 0.18f));
            Ui.Label(c, Loc.T("Sıralamada adın görünsün"), 38, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(c, Loc.T("Diğer oyuncular seni bu adla görür."), 28, Theme.Muted);
            var btn = Ui.Button(c, Loc.T("Adını seç"), () => NickPrompt.Show(app, () => { if (!Closed) Render(); }), Theme.Primary, Theme.OnAccent, 92, 34);
            Fx.Breathe(btn.transform, 0.025f, 1.6f);
        }

        private void MyCard(ScoreSummary s, ScoreBoard b)
        {
            var app = App;
            var me = Ui.Card(_body, 8, 28, Theme.NavyDeep);
            var nameRow = Ui.HStack(me, 12, 0, TextAnchor.MiddleCenter, 56);
            nameRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var nm = Ui.Label(nameRow, s != null && !string.IsNullOrEmpty(s.Nick) ? s.Nick : Loc.T("Sen"), 34, Theme.WithAlpha(Color.white, 0.85f), TextAnchor.MiddleCenter, true);
            Ui.Size(nm.gameObject, -1, 56, 0);
            if (s != null && s.NickSet)
            {
                var ed = Ui.Button(nameRow, Loc.T("Adı değiştir"), () => NickPrompt.Show(app, () => { if (!Closed) Render(); }), Theme.WithAlpha(Color.white, 0.12f), Color.white, 56, 26, 170);
                Ui.Size(ed.gameObject, 170, 56, 0);
            }
            if (b != null && b.Rank > 0)
            {
                var rk = Ui.Label(me, "0", 96, Theme.Gold, TextAnchor.MiddleCenter, true, 110);
                Fx.Count(rk, Mathf.Min(b.Players, b.Rank + 12), b.Rank, 0.8f, n => Fmt.N(n) + ".");
                Ui.Label(me, Loc.T($"{Fmt.N(b.Players)} oyuncu arasında · {Fmt.N(b.Pts)} puan"), 32, Color.white, TextAnchor.MiddleCenter, true);
                if (b.Rank == 1) Ui.Label(me, Loc.T("Zirvedesin! Yerini koru."), 32, Theme.Gold, TextAnchor.MiddleCenter, true);
                else if (b.NextGap > 0 && !string.IsNullOrEmpty(b.NextNick))
                {
                    var nx = Ui.Label(me, Loc.T($"{b.NextNick} adlı oyuncuya {Fmt.N(b.NextGap)} puan"), 32, Theme.Gold, TextAnchor.MiddleCenter, true);
                    Ui.Fit(nx, 0.6f);
                }
            }
            else
            {
                Ui.Label(me, "–", 96, Theme.Gold, TextAnchor.MiddleCenter, true, 110);
                Ui.Label(me, _tab == "day" ? Loc.T("Bugün bir bölüm kazan, sıralamaya gir.") : _tab == "week" ? Loc.T("Bu hafta bir bölüm kazan, sıralamaya gir.")
                    : Loc.T("Bölüm kazandıkça Usta Puanı topla"), 30, Color.white, TextAnchor.MiddleCenter);
            }
            if (!app.Backend.Configured || !app.Backend.Online)
                Ui.Label(me, Loc.T("Çevrimdışı: son bilinen sıra gösteriliyor."), 26, Theme.WithAlpha(Color.white, 0.6f));
            Fx.PopIn(me.transform, 0.35f);
        }

        /// <summary>İlk üç: ortada 1. (en yüksek), solda 2., sağda 3.; altın, gümüş, bronz kartlar.</summary>
        private void Podium(ScoreBoard b)
        {
            var row = Ui.HStack(_body, 12, 0, TextAnchor.LowerCenter, 300, "Podium");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var order = new[] { 1, 0, 2 };
            Color[] medal = { Theme.Gold, Theme.Hex("C9D1E3"), Theme.Hex("D08A54") };
            float[] h = { 300, 260, 236 };
            foreach (int i in order)
            {
                if (i >= b.Top.Count) { var gap = Ui.Rect(row, "Empty"); Ui.Size(gap.gameObject, -1, 10, 1); continue; }
                var r = b.Top[i];
                var col = Ui.VStack(row, 4, 14, TextAnchor.UpperCenter, "P" + (i + 1));
                Ui.Size(col.gameObject, -1, h[i], 1);
                var bg = col.gameObject.AddComponent<Image>();
                bg.color = r.Me ? Theme.WithAlpha(Theme.Gold, 0.40f) : Theme.WithAlpha(medal[i], 0.20f);
                Ui.Round(bg, 0.35f);
                // Madalya: sabit boy daire (satır içinde ortalanır, sütun genişliğine yayılmaz)
                var mrow = Ui.HStack(col, 0, 0, TextAnchor.MiddleCenter, 88, "MedalRow");
                mrow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                var badge = Ui.Box(mrow, "Medal", medal[i], 88, 88);
                Ui.Size(badge.gameObject, 88, 88, 0);
                Ui.Round(badge, 1f, Art.Pill);
                var n = Ui.Label(badge.transform, (i + 1).ToString(), 46, Theme.OnAccent, TextAnchor.MiddleCenter, true);
                ((RectTransform)n.transform).Stretch(0, 0, 0, 0);
                var nm = Ui.Label(col, r.Nick, 30, r.Me ? Theme.Gold : Theme.Ink, TextAnchor.MiddleCenter, true, 44);
                Ui.Fit(nm, 0.55f);
                Ui.Label(col, Fmt.N(r.Total), 30, Theme.Muted, TextAnchor.MiddleCenter, false, 40);
                Fx.PopIn(col, 0.35f, 0.08f * (2 - i));
                if (r.Me) Fx.Breathe(col, 0.03f, 1.4f);
            }
        }

        private void List(string title, List<ScoreRow> rows)
        {
            var card = Ui.Card(_body, 6, 22, Theme.Panel);
            Ui.Label(card, title, 34, Theme.Ink, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var row = Ui.HStack(card, 12, 0, TextAnchor.MiddleLeft, 74);
                var hg = row.GetComponent<HorizontalLayoutGroup>();
                hg.childForceExpandWidth = false;
                hg.padding = new RectOffset(18, 18, 4, 4);
                var bg = row.gameObject.AddComponent<Image>();
                bg.color = r.Me ? Theme.WithAlpha(Theme.Gold, 0.30f) : Theme.WithAlpha(Theme.Neutral, 0.6f);
                Ui.Round(bg, 1f, Art.Pill);
                var rk = Ui.Label(row, r.Rank > 0 ? Fmt.N(r.Rank) + "." : "", 30, r.Me ? Theme.Gold : Theme.Muted, TextAnchor.MiddleLeft, true);
                Ui.Size(rk.gameObject, 110, 60, 0);
                var nm = Ui.Label(row, r.Me ? r.Nick + "  " + Loc.T("(sen)") : r.Nick, 30, Theme.Ink, TextAnchor.MiddleLeft, r.Me);
                Ui.Size(nm.gameObject, -1, 60, 1);
                Ui.Fit(nm, 0.6f);
                var pt = Ui.Label(row, Fmt.N(r.Total), 30, Theme.Ink, TextAnchor.MiddleRight, true);
                Ui.Size(pt.gameObject, 180, 60, 0);
                Fx.PopIn(row, 0.25f, 0.03f * i);
                if (r.Me) Fx.Breathe(row, 0.02f, 1.4f);
            }
        }

        private void Footer(ScoreSummary s)
        {
            var app = App;
            var now = app.Clock.LocalNow();
            var info = Ui.Card(_body, 6, 24, Theme.Cream);
            if (_tab == "day")
                Ui.Label(info, Loc.T($"Gün {Fmt.Span(now.Date.AddDays(1) - now)} sonra biter"), 30, Theme.Ink, TextAnchor.MiddleCenter, true);
            else if (_tab == "week")
            {
                var monday = now.Date.AddDays(7 - ((int)now.DayOfWeek + 6) % 7);
                Ui.Label(info, Loc.T($"Hafta {Fmt.Span(monday - now)} sonra biter"), 30, Theme.Ink, TextAnchor.MiddleCenter, true);
                if (app.Config.ScoreWeeklyPrizesOn)
                {
                    Prize(info, Loc.T("İlk %1"), Loc.T("1.000 coin + Usta çerçevesi"));
                    Prize(info, Loc.T("İlk %10"), Loc.T("500 coin"));
                    Prize(info, Loc.T("İlk %25"), Loc.T("250 coin"));
                    Ui.Label(info, Loc.T("Ödül pazartesi ana ekranda verilir."), 26, Theme.Muted);
                }
            }
            else Ui.Label(info, ScoreService.RankLine(s), 30, Theme.Ink, TextAnchor.MiddleCenter, true);

            var how = Ui.Card(_body, 6, 24, Theme.Cream);
            Ui.Label(how, Loc.T("Puan nasıl kazanılır?"), 34, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(how, Loc.T("Kolay 100 · Normal 150 · Zor 300 · Zorlu 450 · Ekstra 700 · Ultra 1.000"), 28, Theme.Muted);
            Ui.Label(how, Loc.T("3★ tam puan, 2★ %80, 1★ %60. İpucusuz +%20, ilk denemede +%20."), 28, Theme.Muted);
            Ui.Label(how, Loc.T("Her bölümün en iyi sonucu sayılır; tekrar oynayıp rekor kırarsan farkı eklenir."), 28, Theme.Muted);
        }

        private static void Prize(Transform parent, string who, string what)
        {
            var row = Ui.HStack(parent, 12, 0, TextAnchor.MiddleCenter, 52);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var a = Ui.Label(row, who, 30, Theme.Primary, TextAnchor.MiddleRight, true);
            Ui.Size(a.gameObject, 200, 50, 0);
            var b = Ui.Label(row, what, 30, Theme.Ink, TextAnchor.MiddleLeft);
            Ui.Size(b.gameObject, 520, 50, 0);
            Ui.Fit(b, 0.6f);
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>
    /// Takma ad penceresi. 18 yaş altı (ya da yaşı bilinmeyen) yalnız hazır önerilerden seçer (serbest metin yok:
    /// kişisel veri ve uygunsuz ad riski yok). Yetişkin kendi adını yazabilir ya da öneri seçebilir; son karar sunucuda
    /// (küfür süzgeci). "Sonra" ile geçilebilir; bir kez otomatik sorulur, sıralamadan her zaman değiştirilir.
    /// </summary>
    public static class NickPrompt
    {
        /// <summary>Kazanma sonrası bir kez: 4. bölümden sonra, ad seçilmemişse ve sunucu açıksa.</summary>
        public static bool Due(App app) =>
            app.Score.On && !app.Profile.NickAsked && app.Profile.CurrentLevel >= 5 && app.Backend.Configured && app.Backend.Online
            && !(app.Score.Summary?.NickSet ?? false);

        public static void Show(App app, Action then)
        {
            app.Profile.NickAsked = true;   // sonra dese de bir daha kendiliğinden sorulmaz
            app.Save();
            app.Analytics.Track("nick_prompt", ("level", app.Profile.CurrentLevel), ("minor", app.Score.Minor ? 1 : 0));
            // 0.6.1 (Burak, 21.12): öneri yok; herkes kendi adını yazar ve ad yalnız ona ait olur (sunucu "alınmış" der).
            var card = app.Nav.Modal();
            Ui.Icon(card, Art.NineFor("yeni") ?? Art.Nine, 130);
            Ui.Label(card, Loc.T("Sıralamada adın ne olsun?"), 46, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(card, Loc.T("Kullanıcı adını yaz. Her ad tek bir oyuncuya ait. Gerçek ad ve soyadını yazma."), 30, Theme.Muted, TextAnchor.MiddleCenter);
            var cur = app.Score.Summary;
            string chosen = cur != null && cur.NickSet ? cur.Nick : "";
            var field = Input(card, chosen, v => chosen = v);
            Ui.Label(card, Loc.T("3–16 karakter: harf, rakam, boşluk, _ . -"), 26, Theme.Muted, TextAnchor.MiddleCenter);
            var status = Ui.Label(card, "", 28, Theme.Danger, TextAnchor.MiddleCenter, true);

            Button save = null;
            save = Ui.Button(card, Loc.T("Kaydet"), () =>
            {
                string nick = Nicks.Clean(chosen);
                if (nick == null) { status.text = Loc.T("3–16 harf ya da rakam olmalı."); Audio.Play("invalid"); return; }
                Ui.SetEnabled(save, false);
                status.text = "";
                app.Nav.Busy(true, Loc.T("Kaydediliyor…"));
                app.Score.SetNick(nick, err =>
                {
                    app.Nav.Busy(false);
                    if (save != null) Ui.SetEnabled(save, true);
                    if (err != null)
                    {
                        status.text = err == "taken" ? Loc.T("Bu ad alınmış, başka bir ad dene.")
                            : err == "invalid" ? Loc.T("Bu ad kullanılamıyor, başka bir ad dene.")
                            : Loc.T("Bağlantı yok, biraz sonra tekrar dene.");
                        Audio.Play("invalid");
                        return;
                    }
                    Audio.Play("coin");
                    app.Nav.Close(card);
                    app.Nav.Toast(Loc.T($"Sıralamada artık {nick} olarak görüneceksin!"), 2.6f);
                    then?.Invoke();
                });
            }, Theme.Primary, Theme.OnAccent, 110, 40);
            var lift = card.gameObject.AddComponent<KeyboardLift>();
            lift.Field = field; lift.Card = card; lift.Keep = (RectTransform)save.transform; lift.Cam = app.UiCamera;
            Ui.Button(card, Loc.T("Şimdi değil"), () => { app.Nav.Close(card); then?.Invoke(); }, Theme.Neutral, Theme.Ink, 84, 32);
        }

        /// <summary>Tek satır ad kutusu (mobil klavye açılır).</summary>
        private static InputField Input(Transform parent, string initial, Action<string> changed)
        {
            var box = Ui.Box(parent, "NickInput", Theme.Ink, -1, 104);
            Ui.Size(box.gameObject, -1, 104, 1);
            Ui.Round(box, 0.5f);
            var txt = Ui.Label(box.transform, "", 40, Theme.InkDark, TextAnchor.MiddleCenter, true);
            ((RectTransform)txt.transform).Stretch(24, 6, 24, 6);
            txt.supportRichText = false;
            var ph = Ui.Label(box.transform, Loc.T("Adını yaz"), 40, Theme.WithAlpha(Theme.InkDark, 0.4f), TextAnchor.MiddleCenter);
            ((RectTransform)ph.transform).Stretch(24, 6, 24, 6);
            var f = box.gameObject.AddComponent<InputField>();
            f.textComponent = txt;
            f.placeholder = ph;
            f.characterLimit = 16;
            f.lineType = InputField.LineType.SingleLine;
            f.contentType = InputField.ContentType.Standard;
            f.targetGraphic = box;
            f.text = initial;
            f.onValueChanged.AddListener(v => changed(v));
            // 0.6.2 (21.12 video): iOS klavyenin üstündeki yerel giriş çubuğu siyah bir kutu olarak görünüyor ve
            // "Kaydet"i örtüyordu. Yazı doğrudan bizim kutumuza düşsün; kart klavyenin üstüne kalksın.
            f.shouldHideMobileInput = true;
            return f;
        }
    }

    /// <summary>Kutuya yazılırken pencereyi klavyenin üstüne kaldırır (Kaydet görünür kalsın, üst kenar ekranda kalsın).</summary>
    public sealed class KeyboardLift : MonoBehaviour
    {
        public InputField Field;
        public RectTransform Card, Keep;
        public Camera Cam;
        private float _y;
        private readonly Vector3[] _c = new Vector3[4];

        private void LateUpdate()
        {
            if (Field == null || Card == null || Keep == null) return;
            float target = 0f;
            var canvas = Card.GetComponentInParent<Canvas>();
            if (Field.isFocused && canvas != null && Screen.height > 0)
            {
                float kb = TouchScreenKeyboard.area.height;
                if (kb < 1f) kb = Screen.height * 0.42f;   // Android çoğu cihazda yükseklik vermez
                float units = ((RectTransform)canvas.transform).rect.height / Screen.height;
                Keep.GetWorldCorners(_c);
                float keepBottom = RectTransformUtility.WorldToScreenPoint(Cam, _c[0]).y - _y / units;
                Card.GetWorldCorners(_c);
                float cardTop = RectTransformUtility.WorldToScreenPoint(Cam, _c[1]).y - _y / units;
                float lift = Mathf.Max(0f, kb + 36f - keepBottom);
                lift = Mathf.Min(lift, Mathf.Max(0f, Screen.height - 40f - cardTop));
                target = lift * units;
            }
            _y = Mathf.Lerp(_y, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (Mathf.Abs(_y - target) < 0.5f) _y = target;
            Card.anchoredPosition = new Vector2(Card.anchoredPosition.x, _y);
        }
    }
}
