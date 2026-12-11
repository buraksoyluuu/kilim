using System;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Kapadokya yolculuğu arayüzü: Hatice teyzenin mektupları (kartpostallı), ana ekrandaki "Kapadokya yolu" şeridi
    /// ve kazanma ekranındaki "mektup geldi" kartı. Oyuncu bölümler boyunca Kapadokya'ya gitmeyi hedefler.
    /// </summary>
    public static class JourneyUi
    {
        /// <summary>Mektubu kartpostalıyla açar; okununca sayaç ilerler.</summary>
        public static void ShowLetter(App app, Letter l, Action onClose = null)
        {
            if (l == null) return;
            var p = app.Profile;
            var card = app.Nav.Modal();
            Ui.Label(card, Loc.T(l.Title), 46, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(card, Loc.T("Hatice teyzeden mektup"), 28, Theme.Primary, TextAnchor.MiddleCenter, false, 34);
            var tex = Resources.Load<Texture2D>($"art/postcard_{l.Place}");
            if (tex != null)
            {
                var frame = Ui.Rect(card, "Postcard");
                frame.gameObject.AddComponent<LayoutElement>().preferredHeight = 430;
                var bg = frame.gameObject.AddComponent<Image>();
                bg.color = Color.white;
                Ui.Round(bg, 0.6f);
                var img = Ui.Rect(frame, "Img").Stretch(14, 14, 14, 14).gameObject.AddComponent<RawImage>();
                img.texture = tex;
                img.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                img.GetComponent<AspectRatioFitter>().aspectRatio = 4f / 3f;
                frame.localRotation = Quaternion.Euler(0, 0, -2f);
            }
            Ui.Label(card, Loc.T(l.Body), 34, Theme.Ink, TextAnchor.MiddleLeft, false, -1);
            int left = Cappadocia.TasksLeft(p);
            if (left > 0)
            {
                var g = Ui.Label(card, Loc.T($"Kapadokya'ya {left} görev kaldı"), 30, Theme.Primary, TextAnchor.MiddleCenter, true, 40);
                Ui.Fit(g, 0.7f);
            }
            Ui.Button(card, Loc.T("Okudum"), () =>
            {
                app.Nav.Close(card);
                onClose?.Invoke();
            });
            Journey.MarkRead(p);
            app.Save();
            app.Analytics.Track("letter_read", ("no", l.No));
            Audio.Play("unlock", 0.6f);
        }

        private static void Thumb(Transform row, string place, float w, float h)
        {
            var tex = Resources.Load<Texture2D>($"art/postcard_{place}");
            var r = Ui.Rect(row, "Thumb");
            Ui.Size(r.gameObject, w, h, 0);
            if (tex == null) return;
            var img = r.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            r.localRotation = Quaternion.Euler(0, 0, -4f);
        }

        /// <summary>Ana ekran şeridi: Kapadokya açılana kadar yol ilerlemesi + okunmamış mektup.</summary>
        /// <summary>Ana ekrandaki "Yol" kutusu gösterilsin mi (mektup kazanılmışsa; Kapadokya'dayken yalnız okunmamış mektup varsa).</summary>
        public static bool RoadVisible(PlayerProfile p) =>
            Cappadocia.House != null && Journey.Earned(p).Count > 0 && (!Cappadocia.Unlocked(p) || Journey.Unread(p) > 0);

        public static string RoadSub(PlayerProfile p)
        {
            int un = Journey.Unread(p);
            if (un > 0) return Loc.T($"{un} mektup");
            return Loc.T($"{Cappadocia.TasksLeft(p)} görev");
        }

        public static void OpenRoad(App app)
        {
            var p = app.Profile;
            var l = Journey.NextUnread(p);
            if (l != null) { ShowLetter(app, l, () => app.GoHome()); return; }
            var e = Journey.Earned(p);
            if (e.Count == 0) return;
            int at = Journey.NextLetterLevel(p);
            ShowLetter(app, e[e.Count - 1]);
            if (at > 0) app.Nav.Toast(Loc.T($"Sıradaki mektup {at}. bölümde"));
        }

        public static void RoadStrip(Transform v, App app)
        {
            var p = app.Profile;
            if (Cappadocia.House == null || Journey.Earned(p).Count == 0) return;
            if (Cappadocia.Unlocked(p))
            {
                // Kapadokya'dayken de teyzenin mektupları kaybolmasın: okunmamış varsa küçük bir mektup düğmesi
                int un = Journey.Unread(p);
                if (un <= 0) return;
                var lb = Ui.Button(v, Loc.T("Hatice teyzeden mektup") + " · " + Loc.T($"{un} mektup"), () => { var l = Journey.NextUnread(p); if (l != null) ShowLetter(app, l, () => app.GoHome()); },
                    Theme.WithAlpha(Theme.Gold, 0.95f), Theme.OnAccent, 84, 30);
                Fx.Breathe(lb.transform, 0.02f, 1.6f);
                return;
            }
            int unread = Journey.Unread(p);
            var row = Ui.HStack(v, 14, 0, TextAnchor.MiddleLeft, 100, "KapadokyaRoad");
            var hg = row.GetComponent<HorizontalLayoutGroup>();
            hg.childForceExpandWidth = false;
            hg.padding = new RectOffset(22, 22, 8, 8);
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = unread > 0 ? Theme.WithAlpha(Theme.Gold, 0.95f) : Theme.Cream;
            Ui.Round(bg, 1f, Art.Pill);
            Thumb(row, "balon", 112, 84);
            var col = Ui.VStack(row, 4, 0, TextAnchor.MiddleLeft);
            Ui.Size(col.gameObject, -1, 84, 1);
            int left = Cappadocia.TasksLeft(p);
            var t1 = Ui.Label(col, Loc.T("Kapadokya yolu") + " · " + Loc.T($"{left} görev kaldı"), 30, Theme.Ink, TextAnchor.MiddleLeft, true, 38);
            Ui.Fit(t1, 0.6f);
            var set = Ui.Bar(col, 18, Theme.Primary, Theme.Locked);
            app.Delay(0.4f, () => set(Cappadocia.RoadProgress(p)));
            if (unread > 0)
            {
                var badge = Ui.Label(row, Loc.T($"{unread} mektup"), 28, Theme.Primary, TextAnchor.MiddleCenter, true);
                Ui.Size(badge.gameObject, 130, 84, 0);
                Ui.Fit(badge, 0.6f);
                Fx.Breathe(row, 0.02f, 1.5f);
            }
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            row.gameObject.AddComponent<PressFx>();
            b.onClick.AddListener(() =>
            {
                Audio.Click();
                var l = Journey.NextUnread(p);
                if (l != null) ShowLetter(app, l, () => app.GoHome());
                else
                {
                    var e = Journey.Earned(p);
                    int at = Journey.NextLetterLevel(p);
                    ShowLetter(app, e[e.Count - 1]);
                    if (at > 0) app.Nav.Toast(Loc.T($"Sıradaki mektup {at}. bölümde"));
                }
            });
        }

        /// <summary>Kazanma ekranı: bu kazanımla okunmamış mektup varsa "Mektup geldi!" kartı.</summary>
        public static void WinCard(Transform v, App app)
        {
            var p = app.Profile;
            var l = Journey.NextUnread(p);
            if (l == null) return;
            var row = Ui.HStack(v, 16, 0, TextAnchor.MiddleLeft, 110, "LetterCard");
            var hg = row.GetComponent<HorizontalLayoutGroup>();
            hg.childForceExpandWidth = false;
            hg.padding = new RectOffset(24, 24, 10, 10);
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = Theme.WithAlpha(Theme.Gold, 0.95f);
            Ui.Round(bg, 1f, Art.Pill);
            Thumb(row, l.Place, 120, 90);
            var col = Ui.VStack(row, 4, 0, TextAnchor.MiddleLeft);
            Ui.Size(col.gameObject, -1, 90, 1);
            var t1 = Ui.Label(col, Loc.T("Kapadokya'dan mektup geldi!"), 32, Theme.Ink, TextAnchor.MiddleLeft, true, 40);
            Ui.Fit(t1, 0.6f);
            var t2 = Ui.Label(col, Loc.T("Hatice teyze") + " · " + Loc.T(l.Title), 26, Theme.Primary, TextAnchor.MiddleLeft, false, 32);
            Ui.Fit(t2, 0.6f);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            row.gameObject.AddComponent<PressFx>();
            b.onClick.AddListener(() => { Audio.Click(); ShowLetter(app, l, () => { if (row != null) row.gameObject.SetActive(false); }); });
            Fx.PopIn(row, 0.4f, 1.0f);
            app.Delay(1.6f, () => { if (row != null) Fx.Breathe(row, 0.02f, 1.6f); });
        }
    }
}
