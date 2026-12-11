using System;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Nar Bereketi (yılbaşı etkinliği) ekranı: kalan süre, toplanan nar tanesi, 8 basamaklı bereket yolu ve 10 Kış Deseni.
    /// Etkinlik bitince ClaimDays gün yalnızca ödül alınır (Kış Desenleri kapanır).
    /// </summary>
    public sealed class NarEventScreen : UiScreen
    {
        public static readonly Color Nar = Theme.Hex("A8322B");

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var c = app.Config.Event;
            var now = app.Clock.UtcNow;
            NarEvent.Ensure(c, p);
            var phase = NarEvent.Phase(c, p, now);
            var v = Ui.VStack(root, 0, 0).Stretch();
            Ui.Header(v, "Nar Bereketi", app.GoHome, app);
            if (phase == EventPhase.Off) { Ui.Label(v, "Etkinlik sona erdi. Bir sonrakinde görüşmek üzere!", 36, Theme.Muted, TextAnchor.MiddleCenter, false, 200); return; }

            var list = Ui.Scroll(v, 20, 28);

            // --- Banner: süre + tane + sıradaki ödüle ilerleme ---
            var banner = Ui.VStack(list, 10, 26, TextAnchor.UpperCenter, "Banner");
            var bimg = banner.gameObject.AddComponent<Image>();
            bimg.color = Nar;
            Ui.Round(bimg, 1.2f);
            Ui.Depth(bimg, Nar, 10);
            Ui.Label(banner, phase == EventPhase.Live ? Loc.T("Nine kış gecesi narı kırdı: bereket herkese!") : Loc.T("Etkinlik bitti: ödüllerini almayı unutma!"),
                32, Color.white, TextAnchor.MiddleCenter, true, 44);
            var head = Ui.HStack(banner, 18, 0, TextAnchor.MiddleCenter, 90);
            var ticon = Ui.Icon(head, Art.Icon("nar"), 76, Color.white);
            Ui.Size(ticon.gameObject, 76, 76, 0);
            Fx.Breathe(ticon.transform, 0.04f, 2f);
            var tok = Ui.Label(head, Fmt.N(p.EventTokens), 56, Color.white, TextAnchor.MiddleLeft, true, 80);
            Ui.Size(tok.gameObject, 170, 80, 0);
            var timer = Ui.Box(head, "Timer", Theme.WithAlpha(Theme.NavyDeep, 0.5f), 230, 64);
            Ui.Round(timer, 1f, Art.Pill);
            Ui.Size(timer.gameObject, 230, 64, 0);
            var span = phase == EventPhase.Live ? NarEvent.Remaining(c, now) : c.EndUtc.AddDays(c.ClaimDays) - now;
            var tt = Ui.Label(timer.transform, Fmt.Span(span), 30, Color.white, TextAnchor.MiddleCenter, true);
            ((RectTransform)tt.transform).Stretch(0, 0, 0, 2);
            var (next, left) = NarEvent.Next(c, p);
            var bar = Ui.Bar(banner, 36, Theme.Gold, Theme.WithAlpha(Theme.Ink, 0.45f));
            if (next >= 0)
            {
                int from = next == 0 ? 0 : c.Steps[next - 1];
                bar((float)(p.EventTokens - from) / Math.Max(1, c.Steps[next] - from));
                Ui.Label(banner, Loc.T($"Sıradaki ödüle {left} nar tanesi"), 28, Color.white, TextAnchor.MiddleCenter, false, 36);
            }
            else { bar(1f); Ui.Label(banner, "Bütün bereket yolu tamam!", 28, Color.white, TextAnchor.MiddleCenter, true, 36); }
            Ui.Label(banner, "Kazandığın her bölüm yıldızı kadar, Kış Deseni 5, günün deseni 2 nar tanesi verir.", 24, Color.white, TextAnchor.MiddleCenter, false, 60);

            // --- Kış Desenleri ---
            if (phase == EventPhase.Live)
            {
                Ui.Label(list, "Kış Desenleri", 40, Theme.Ink, TextAnchor.MiddleLeft, true, 56);
                Ui.Label(list, "Her gün yeni bir desen açılır; kaçırdığını sonra da dokuyabilirsin. Süre ve can yok.", 26, Theme.Muted, TextAnchor.MiddleLeft, false, 64);
                int open = NarEvent.OpenDays(c, p, now);
                for (int row = 0; row < 2; row++)
                {
                    var hs = Ui.HStack(list, 12, 0, TextAnchor.MiddleCenter, 230);
                    for (int i = row * 5; i < row * 5 + 5; i++) DayCard(hs, app, i, open);
                }
            }

            // --- Bereket yolu ---
            Ui.Label(list, "Bereket yolu", 40, Theme.Ink, TextAnchor.MiddleLeft, true, 56);
            for (int i = 0; i < NarEvent.Rewards.Length && i < c.Steps.Length; i++) StepRow(list, app, i);
            if (phase == EventPhase.Live && p.Age != AgeBand.Teen && c.CoinBonusPct > 0)
                Ui.Label(list, Loc.T($"Etkinlik boyunca mağazadaki coin paketlerinde +%{c.CoinBonusPct} coin."), 26, Theme.Muted, TextAnchor.MiddleCenter, false, 60);
        }

        private static void DayCard(Transform parent, App app, int day, int open)
        {
            var p = app.Profile;
            bool done = NarEvent.PatternDone(p, day), isOpen = day < open;
            var card = Ui.Box(parent, "Day", isOpen ? (done ? Theme.WithAlpha(Theme.Gold, 0.22f) : Theme.Panel) : Theme.Locked, -1, 220);
            Ui.Round(card, 1f);
            var col = Ui.VStack(card.transform, 4, 8, TextAnchor.MiddleCenter);
            ((RectTransform)col).Stretch();
            Ui.Label(col, Loc.T($"{day + 1}. gün"), 24, Theme.Muted, TextAnchor.MiddleCenter, true, 30);
            if (isOpen && !done) { var ic = Ui.Icon(col, Art.Icon("nar"), 70, Nar); Ui.Size(ic.gameObject, 70, 76, 0); }
            else Ui.Label(col, done ? "✓" : "?", 54, done ? Theme.Primary : Theme.Muted, TextAnchor.MiddleCenter, true, 76);
            var name = Ui.Label(col, NarEvent.Names[day], 22, Theme.Ink, TextAnchor.MiddleCenter, false, 56);
            Ui.Fit(name, 0.6f);
            if (!isOpen) return;
            var b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = card;
            b.onClick.AddListener(() => app.StartEventPattern(day));
            if (!done) Fx.Breathe(card.transform, 0.02f, 1.8f);
        }

        private static void StepRow(Transform parent, App app, int step)
        {
            var p = app.Profile;
            var c = app.Config.Event;
            var r = NarEvent.Rewards[step];
            bool claimed = NarEvent.Claimed(p, step), can = NarEvent.CanClaim(c, p, app.Clock.UtcNow, step);
            var row = Ui.HStack(parent, 16, 18, TextAnchor.MiddleLeft, 110);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = can ? Theme.WithAlpha(Theme.Gold, 0.22f) : claimed ? Theme.WithAlpha(Theme.Panel, 0.6f) : Theme.Panel;
            Ui.Round(bg, 1f);
            var ni = Ui.Icon(row, Art.Icon("nar"), 46, Nar);
            Ui.Size(ni.gameObject, 46, 46, 0);
            var need = Ui.Label(row, c.Steps[step].ToString(), 32, Nar, TextAnchor.MiddleLeft, true, 90);
            Ui.Size(need.gameObject, 100, 90, 0);
            var lbl = Ui.Label(row, Loc.T(r.Label), 30, Theme.Ink, TextAnchor.MiddleLeft, step == NarEvent.Rewards.Length - 1, 90);
            Ui.Size(lbl.gameObject, -1, 90, 1);
            Ui.Fit(lbl, 0.6f);
            if (claimed) { Ui.Label(row, "✓", 44, Theme.Primary, TextAnchor.MiddleCenter, true, 90); return; }
            if (!can) return;
            var b = Ui.Button(row, "Al", () =>
            {
                var got = NarEvent.Claim(app.Meta, step);
                if (got == null) return;
                app.Save();
                app.Analytics.Track("event_claim", ("event", c.Id), ("step", step + 1), ("tokens", p.EventTokens));
                Audio.Play("unlock");
                Fx.Confetti(app.Nav.Overlay, Vector2.zero, 50, 0.9f);
                string msg = Loc.T(got.Label) + (got.Cosmetic != null ? "\n" + Loc.T("Nar Kilimi müzende sergileniyor!") : "");
                app.Nav.Confirm(Loc.T("Bereket!"), msg, Loc.T("Teşekkürler Nine!"), () => app.Nav.Show(new NarEventScreen()), null, null);
            }, Theme.Primary, Theme.OnAccent, 80, 34, 150);
            Fx.Breathe(b.transform, 0.04f, 1.4f);
        }
    }
}
