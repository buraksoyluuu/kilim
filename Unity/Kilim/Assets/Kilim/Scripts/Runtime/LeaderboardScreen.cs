using System;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Usta Sıralaması: toplam puan + sıra (az oyuncuda yüzdelik), bir üstteki oyuncuya kalan puan, çevrendeki
    /// 11 oyuncu (sen ortada), bu haftanın sırası ve dilim ödülleri, puanın nasıl kazanıldığı.
    /// Takma adlar sunucu tarafından atanır; 18 yaş altı oyuncuların adı "Gizli oyuncu" görünür.
    /// </summary>
    public sealed class LeaderboardScreen : UiScreen
    {
        private RectTransform _body;

        public override void Build(RectTransform root)
        {
            var app = App;
            var v = Ui.VStack(root, 18, 28).Stretch();
            Ui.Band(v);
            Ui.Header(v, "Usta Sıralaması", app.GoHome, app);
            _body = Ui.Scroll(v, 18, 24);
            Render();
            app.Score.Refresh(() => { if (!Closed) Render(); });
        }

        private void Render()
        {
            var app = App;
            Ui.Clear(_body);
            var s = app.Score.Summary;

            // Benim kartım
            var me = Ui.Card(_body, 10, 30, Theme.NavyDeep);
            Ui.Label(me, s != null && !string.IsNullOrEmpty(s.Nick) ? s.Nick : Loc.T("Sen"), 34, Theme.WithAlpha(Color.white, 0.8f), TextAnchor.MiddleCenter, true);
            var tot = Ui.Label(me, "0", 96, Theme.Gold, TextAnchor.MiddleCenter, true, 110);
            Fx.Count(tot, 0, s?.Total ?? 0, 0.8f, n => Fmt.N(n));
            Ui.Label(me, Loc.T("Usta Puanı"), 30, Theme.WithAlpha(Color.white, 0.75f), TextAnchor.MiddleCenter);
            var rl = Ui.Label(me, ScoreService.RankLine(s), 40, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Fit(rl, 0.6f);
            if (s != null && s.NextGap > 0)
                Ui.Label(me, Loc.T($"Bir üstündeki oyuncuya {Fmt.N(s.NextGap)} puan"), 32, Theme.Gold, TextAnchor.MiddleCenter, true);
            if (!app.Backend.Configured || !app.Backend.Online)
                Ui.Label(me, Loc.T("Çevrimdışı: son bilinen sıra gösteriliyor."), 26, Theme.WithAlpha(Color.white, 0.6f));
            Fx.PopIn(me.transform, 0.35f);

            // Bu hafta
            var wk = Ui.Card(_body, 8, 26, Theme.Cream);
            Ui.Label(wk, Loc.T("Bu hafta"), 40, Theme.Ink, TextAnchor.MiddleCenter, true);
            if (s != null && s.WeekPoints > 0)
            {
                string wr = s.WeekPlayers >= 20 ? Loc.T($"{Fmt.N(s.WeekPoints)} puan · {Fmt.N(s.WeekPlayers)} oyuncu arasında {Fmt.N(s.WeekRank)}.")
                                                : Loc.T($"{Fmt.N(s.WeekPoints)} puan");
                Ui.Label(wk, wr, 34, Theme.Ink, TextAnchor.MiddleCenter);
            }
            else Ui.Label(wk, Loc.T("Bu hafta bir bölüm kazan, haftalık sıralamaya gir."), 32, Theme.Muted);
            var now = app.Clock.LocalNow();
            var monday = now.Date.AddDays(7 - ((int)now.DayOfWeek + 6) % 7);
            Ui.Label(wk, Loc.T($"Hafta {Fmt.Span(monday - now)} sonra biter"), 28, Theme.Muted);
            if (app.Config.ScoreWeeklyPrizesOn)
            {
                var pr = Ui.VStack(wk, 6, 0, TextAnchor.MiddleCenter);
                Prize(pr, Loc.T("İlk %1"), Loc.T("1.000 coin + Usta çerçevesi"));
                Prize(pr, Loc.T("İlk %10"), Loc.T("500 coin"));
                Prize(pr, Loc.T("İlk %25"), Loc.T("250 coin"));
                Ui.Label(wk, Loc.T("Ödül pazartesi ana ekranda verilir."), 26, Theme.Muted);
            }

            // Çevren
            if (s != null && s.Around.Count > 0)
            {
                var ar = Ui.Card(_body, 6, 22, Theme.Panel);
                Ui.Label(ar, Loc.T("Çevrendeki oyuncular"), 36, Theme.Ink, TextAnchor.MiddleCenter, true);
                int myIdx = s.Around.FindIndex(r => r.Me);
                for (int i = 0; i < s.Around.Count; i++)
                {
                    var r = s.Around[i];
                    int rank = s.Rank > 0 && myIdx >= 0 ? s.Rank + (i - myIdx) : 0;
                    var row = Ui.HStack(ar, 12, 0, TextAnchor.MiddleLeft, 72);
                    var hg = row.GetComponent<HorizontalLayoutGroup>();
                    hg.childForceExpandWidth = false;
                    hg.padding = new RectOffset(18, 18, 4, 4);
                    var bg = row.gameObject.AddComponent<Image>();
                    bg.color = r.Me ? Theme.WithAlpha(Theme.Gold, 0.45f) : Theme.WithAlpha(Color.white, 0.5f);
                    Ui.Round(bg, 1f, Art.Pill);
                    var rk = Ui.Label(row, s.ShowRank && rank > 0 ? Fmt.N(rank) + "." : "", 30, Theme.Muted, TextAnchor.MiddleLeft, true);
                    Ui.Size(rk.gameObject, 140, 60, 0);
                    var nm = Ui.Label(row, r.Me ? r.Nick + "  " + Loc.T("(sen)") : r.Nick, 30, Theme.Ink, TextAnchor.MiddleLeft, r.Me);
                    Ui.Size(nm.gameObject, -1, 60, 1);
                    Ui.Fit(nm, 0.6f);
                    var pt = Ui.Label(row, Fmt.N(r.Total), 30, Theme.Ink, TextAnchor.MiddleRight, true);
                    Ui.Size(pt.gameObject, 180, 60, 0);
                    Fx.PopIn(row, 0.25f, 0.03f * i);
                }
            }

            // Kurallar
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
}
