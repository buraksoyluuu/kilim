using System;
using System.Collections.Generic;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// İlk açılış rehberi (coachmark): ekrandaki öğeyi parlak çerçeveyle işaretler, ne işe yaradığını tek cümleyle anlatır.
    /// Her tur (anahtar) bir kez gösterilir; "Anladım" ile sıradakine geçer, "Geç" turu bitirir. Görülen turlar kayıtta tutulur.
    /// </summary>
    public static class Coach
    {
        public struct Step
        {
            public RectTransform Target;
            public string Title, Body;
            public Step(RectTransform target, string title, string body) { Target = target; Title = title; Body = body; }
        }

        private static bool _running;
        /// <summary>Rehber ekrandayken süre ve otomatik ipucu bekler.</summary>
        public static bool Active => _running;

        public static bool Seen(App app, string key) => app.Profile.CoachSeen.Contains(key);

        /// <summary>Tur daha önce görülmediyse (ve ekranda başka pencere yoksa) gösterir.</summary>
        public static void Run(App app, string key, List<Step> steps, Action done = null)
        {
            if (_running || Seen(app, key) || steps == null || steps.Count == 0) { done?.Invoke(); return; }
            _running = true;
            void Finish()
            {
                _running = false;
                app.Profile.CoachSeen.Add(key);
                app.Save();
                done?.Invoke();
            }
            ShowStep(app, steps, 0, Finish);
        }

        private static void ShowStep(App app, List<Step> steps, int i, Action finish)
        {
            while (i < steps.Count && (steps[i].Target == null || !steps[i].Target.gameObject.activeInHierarchy)) i++;
            if (i >= steps.Count) { finish(); return; }
            var st = steps[i];
            var overlay = app.Nav.Overlay;

            var dim = Ui.Box(overlay, "Coach", new Color(0.12f, 0.08f, 0.05f, 0.62f));
            var drt = (RectTransform)dim.transform;
            drt.Stretch();
            var le = dim.GetComponent<LayoutElement>() ?? dim.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            dim.transform.SetAsLastSibling();
            var cg = dim.gameObject.AddComponent<CanvasGroup>();
            Fx.Fade(cg, 0, 1, 0.2f);

            // Hedefin ekrandaki dikdörtgeni → overlay yerel koordinatı
            var corners = new Vector3[4];
            st.Target.GetWorldCorners(corners);
            var cam = app.UiCamera;
            Vector2 Local(Vector3 world)
            {
                var sp = RectTransformUtility.WorldToScreenPoint(cam, world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(drt, sp, cam, out var lp);
                return lp;
            }
            var min = Local(corners[0]);
            var max = Local(corners[2]);
            var center = (min + max) / 2;
            var size = new Vector2(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y));

            // Parlak çerçeve (hedefin üstünde, hafif nabız)
            var ring = Ui.Box(dim.transform, "Ring", new Color(1f, 0.9f, 0.6f, 0.22f));
            Ui.Round(ring, 1.2f);
            var ol = ring.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(1f, 0.78f, 0.2f, 1f);
            ol.effectDistance = new Vector2(6, -6);
            var ol2 = ring.gameObject.AddComponent<Outline>();
            ol2.effectColor = new Color(1f, 0.78f, 0.2f, 1f);
            ol2.effectDistance = new Vector2(-6, 6);
            ring.raycastTarget = false;
            var rrt = (RectTransform)ring.transform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
            rrt.sizeDelta = size + new Vector2(28, 28);
            rrt.anchoredPosition = center;
            Fx.Breathe(rrt, 0.05f, 1.1f);

            // Açıklama balonu: hedef ekranın altındaysa üstte, değilse altta
            var bubble = Ui.Card(dim.transform, 16, 36);
            bubble.GetComponent<Image>().color = Theme.Cream;
            var ble = bubble.GetComponent<LayoutElement>() ?? bubble.gameObject.AddComponent<LayoutElement>();
            ble.ignoreLayout = true;
            bubble.anchorMin = new Vector2(0.06f, 0.5f);
            bubble.anchorMax = new Vector2(0.94f, 0.5f);
            bubble.pivot = new Vector2(0.5f, center.y < 0 ? 0f : 1f);
            var fit = bubble.gameObject.GetComponent<ContentSizeFitter>() ?? bubble.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            float gap = size.y / 2 + 40;
            bubble.anchoredPosition = new Vector2(0, center.y < 0 ? center.y + gap : center.y - gap);
            Ui.Label(bubble, $"{i + 1}/{steps.Count}", 26, Theme.Muted, TextAnchor.MiddleCenter, false, 32);
            Ui.Label(bubble, st.Title, 46, Theme.Primary, TextAnchor.MiddleCenter, true);
            Ui.Label(bubble, st.Body, 34, Theme.Ink);
            var row = Ui.HStack(bubble, 16, 0, TextAnchor.MiddleCenter, 96);
            bool last = i == steps.Count - 1;
            Ui.Button(row, "Geç", () => { UnityEngine.Object.Destroy(dim.gameObject); finish(); }, Theme.Neutral, Theme.Ink, 90, 32);
            Ui.Button(row, last ? "Tamam, anladım" : "Anladım", () =>
            {
                UnityEngine.Object.Destroy(dim.gameObject);
                Audio.Play("click", 0.6f);
                ShowStep(app, steps, i + 1, finish);
            }, Theme.Primary, Color.white, 90, 34);
            Fx.PopIn(bubble, 0.3f);
        }
    }
}
