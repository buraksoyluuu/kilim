using System;
using System.Linq;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>6 · Mağaza: başlangıç paketi › reklamsız › coin paketleri › kumbara; geri yükle altta.</summary>
    public sealed class ShopScreen : UiScreen
    {
        public override void Build(RectTransform root)
        {
            var app = App;
            var v = Ui.VStack(root, 0, 0).Stretch();
            Ui.Header(v, "Mağaza", app.GoHome, app);
            var list = Ui.Scroll(v);
            // Bütün satın alınabilir ürünler mağazada bulunur (App Review 2.1(b): can, sınırsız can, başlangıç paketi ve kumbara
            // yalnız belirli anlarda/ileri bölümlerde çıktığı için incelemede bulunamamıştı).
            if (!app.Profile.StarterBought)
                Item(list, "Başlangıç paketi · bir kez", "2.000 coin + 3'er güçlendirici + 24 sa reklamsız", Skus.Starter, "gift");
            if (!app.Profile.NoAds)
                Item(list, "Reklamsız", "Tam ekran reklamlar kapanır; ödüllü reklamlar isteğe bağlı kalır.", Skus.NoAds, "noads");
            Item(list, "Canları doldur", "Tüm canlar hemen dolar. Canların doluysa 1 saat sınırsız can verir.", Skus.Lives, "heart");
            Item(list, "7 gün sınırsız can", "7 gün boyunca can harcamadan oyna.", Skus.Lives7, "heart");
            int evBonus = NarEvent.CoinBonus(app.Config.Event, app.Profile, app.Clock.UtcNow, 100);   // yüzde (yetişkin + etkinlik canlıyken)
            foreach (var p in Skus.CoinPacks)
                Item(list, evBonus > 0 ? $"{Fmt.N(p.coins)} + {Fmt.N(p.coins * evBonus / 100)} coin" : $"{Fmt.N(p.coins)} coin",
                    evBonus > 0 ? Loc.T($"Nar Bereketi: +%{evBonus} coin") : Loc.T("Ev süsleri, güçlendiriciler, ipuçları"), p.sku, "coin", p.badge);
            Ui.Spacer(list, 10);
            Row(list, "pass", "Sezon kartı · Altın Yol", () => app.Nav.Show(new PassScreen()));
            Row(list, "piggy", Loc.T("Kumbara") + $" · {Fmt.N(app.Meta.Wallet.Piggy)}/{Fmt.N(app.Config.Economy.PiggyCap)}", () => app.Nav.Show(new PiggyScreen()));
            Row(list, "refresh", "Satın alımları geri yükle", app.RestorePurchases);
            Ui.Label(list, "Kullanım koşulları · Gizlilik", 30, Theme.Muted);
            Ui.Label(list, "Ganimet kutusu ve rastgele ödüllü satın alma yoktur.", 28, Theme.Muted);
        }

        private const string CoinUse = "Ev süsleri, güçlendiriciler ve ipuçları için.";

        /// <summary>
        /// Ürün kartı (12.12): solda simge, ortada ad ve kısa açıklama, sağda altın fiyat butonu. Kartın tamamı dokunulabilir;
        /// fiyat artık etiket değil, belli bir buton. "En popüler" yalnız rozetli pakette, altın çerçeveyle.
        /// </summary>
        private void Item(Transform parent, string title, string sub, string sku, string icon, string badge = null)
        {
            System.Action buy = () => App.Buy(sku, "shop", () => App.Nav.Show(new ShopScreen()));
            var card = Ui.Card(parent, 0, 22);
            if (!string.IsNullOrEmpty(badge))
            {
                var ol = card.GetComponent<Image>()?.gameObject.AddComponent<Outline>();
                if (ol != null) { ol.effectColor = Theme.Gold; ol.effectDistance = new Vector2(4, -4); }
            }
            var row = Ui.HStack(card, 18, 0, TextAnchor.MiddleLeft, 128);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var ic = Ui.Icon(row, icon == "coin" ? Art.Coin : Art.Icon(icon) ?? Art.Coin, 84, Color.white);
            Ui.Size(ic.gameObject, 84, 84, 0);
            var mid = Ui.VStack(row, 2, 0, TextAnchor.MiddleLeft);
            Ui.Size(mid.gameObject, -1, 120, 1);
            var tl = Ui.Label(mid, title, 40, Theme.Ink, TextAnchor.MiddleLeft, true, 54);
            Ui.Fit(tl, 0.6f);
            if (!string.IsNullOrEmpty(badge))
            {
                var bt = Ui.Label(mid, Loc.T(badge), 28, Theme.Gold, TextAnchor.MiddleLeft, true, 36);
                Ui.Fit(bt, 0.6f);
            }
            if (!string.IsNullOrEmpty(sub)) { var sl = Ui.Label(mid, sub, 28, Theme.Muted, TextAnchor.MiddleLeft, false, 64); Ui.Fit(sl, 0.6f); }
            var price = Ui.Button(row, App.Iap.LocalizedPrice(sku), buy, Theme.Gold, Theme.OnAccent, 104, 36);
            Ui.Size(price.gameObject, 280, 104, 0);
            // Kartın tamamı da dokunulabilir
            var img = card.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                var cb = card.gameObject.AddComponent<Button>();
                cb.targetGraphic = img;
                cb.onClick.AddListener(() => { Audio.Click(); buy(); });
            }
        }

        /// <summary>Liste satırı: simge + ad + "›" (düz yazı gibi görünmesin).</summary>
        private static void Row(Transform parent, string icon, string title, System.Action tap)
        {
            // Basılabilir hissi (12.12): kart renginden açık zemin, altın çerçeve, gölge ve sağda altın daire içinde ok
            var b = Ui.Button(parent, "", tap, Theme.Panel, Theme.Ink, 124, 34);
            foreach (Transform c in b.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
            var bol = b.gameObject.AddComponent<Outline>();
            bol.effectColor = Theme.WithAlpha(Theme.Gold, 0.75f);
            bol.effectDistance = new Vector2(3, -3);
            Ui.Soft(b.GetComponent<Image>(), 6);
            var row = Ui.HStack(b.transform, 18, 0, TextAnchor.MiddleLeft);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            ((RectTransform)row).Stretch(30, 0, 30, 0);
            var ic = Ui.Icon(row, Art.Icon(icon) ?? Art.Coin, 56, Theme.Gold);
            Ui.Size(ic.gameObject, 56, 56, 0);
            var t = Ui.Label(row, title, 36, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(t.gameObject, -1, 100, 1);
            Ui.Fit(t, 0.6f);
            var circ = Ui.Box(row, "Go", Theme.Gold, 64, 64);
            Ui.Round(circ, 1f, Art.Pill);
            Ui.Size(circ.gameObject, 64, 64, 0);
            circ.raycastTarget = false;
            var ch = Ui.Label(circ.transform, "›", 52, Theme.OnAccent, TextAnchor.MiddleCenter, true);
            ((RectTransform)ch.transform).Stretch(0, 0, 0, 6);
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>11.1 Kumbara: "Kır 2,99 $" yalnızca doluyken; değilse "X coin daha".</summary>
    public sealed class PiggyScreen : UiScreen
    {
        public override void Build(RectTransform root)
        {
            var app = App;
            var w = app.Meta.Wallet;
            int cap = app.Config.Economy.PiggyCap;
            var v = Ui.VStack(root, 28, 0).Stretch();
            Ui.Header(v, "Kumbara", app.GoHome, app);
            var c = Ui.Card(v, 24, 48);
            Ui.Label(c, $"{Fmt.N(w.Piggy)} / {Fmt.N(cap)}", 64, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Bar(c, 40, Theme.Gold, Theme.Neutral)((float)w.Piggy / cap);
            Ui.Label(c, $"Kazandığın her bölüm kumbaraya {app.Config.Economy.PiggyPerWin} coin atar. Dolunca {app.Iap.LocalizedPrice(Skus.Piggy)} ile kırıp hepsini alabilirsin.", 34, Theme.Muted, TextAnchor.MiddleCenter, false, 120);
            // İçinde coin varsa her zaman kırılabilir (dolmasını beklemek zorunlu değil); boşken kırılamaz.
            if (w.Piggy > 0)
            {
                var kb = Ui.Button(c, "", () => app.Buy(Skus.Piggy, "piggy", () => app.Nav.Show(new PiggyScreen())));
                Ui.ButtonLabel(kb).text = Loc.T("Kır") + " · " + app.Iap.LocalizedPrice(Skus.Piggy) + " (" + Fmt.N(w.Piggy) + " coin)";
                if (w.Piggy < cap) Ui.Label(c, Loc.T($"Dolmasına {Fmt.N(cap - w.Piggy)} coin kaldı; beklersen daha çok coin alırsın."), 28, Theme.Muted, TextAnchor.MiddleCenter, false, 70);
            }
            else
            {
                var b = Ui.Button(c, "Önce bir bölüm kazan", null, Theme.Neutral, Theme.Ink);
                Ui.SetEnabled(b, false);
            }
            App.Analytics.Track("piggy_state", ("coins", w.Piggy));
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>11.2 Sezon kartı: 30 seviye, ücretsiz/altın satırlar, kalan gün; altın yol geçmiş ödülleri de verir.</summary>
    public sealed class PassScreen : UiScreen
    {
        private ScrollRect _sr;

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var pass = app.Meta.Pass;
            pass.Roll(p);
            if (pass.TryAdvanceRound(p)) app.Save();
            int round = p.PassRound;
            bool master = round >= 1;
            int cur = pass.Level(p);
            var v = Ui.VStack(root, 0, 0).Stretch();
            var theme = pass.Theme;
            Ui.Header(v, master ? $"{theme.Name} · {Loc.T("Usta Yolu")}" : theme.Title, app.GoHome, app);

            // --- Banner: sezon + seviye + süre + makara çubuğu + altın yol ---
            var pad = Ui.VStack(v, 14, 0);
            pad.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(28, 28, 8, 12);
            var banner = Ui.VStack(pad, 10, 26, TextAnchor.UpperCenter, "Banner");
            var bimg = banner.gameObject.AddComponent<Image>();
            // Usta Yolu ayrı bir yol gibi görünsün: koyu lacivert zemin, altın yazı ("başa sardık" hissi olmasın)
            var tcol = Theme.NavyDeep;   // tek zemin: sezon rengi yalnız madalyon/çubukta (altın zeminde krem yazı okunmuyordu)
            bimg.color = tcol;
            Ui.Round(bimg, 1.2f);
            Ui.Depth(bimg, tcol, 10);   // parlama bandı kaldırıldı: kartın tepesinde boş şerit gibi görünüyordu
            var head = Ui.HStack(banner, 18, 0, TextAnchor.MiddleLeft, 128);
            head.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var med = Ui.Icon(head, Art.Medallion ?? Art.Icon("pass"), 120);
            Ui.Size(med.gameObject, 120, 120, 0);
            Fx.Breathe(med.transform, 0.03f, 2.2f);
            var titles = Ui.VStack(head, 2, 0, TextAnchor.MiddleLeft);
            Ui.Size(titles.gameObject, -1, 120, 1);
            Ui.Label(titles, master ? Loc.T($"Usta {cur} / {SeasonPass.Levels}") : $"Seviye {cur} / {SeasonPass.Levels}", 50, Theme.Gold, TextAnchor.MiddleLeft, true, 62);
            int spoolsLeft = SeasonPass.SpoolsPerLevel - pass.SpoolsInLevel(p);
            Ui.Label(titles, cur >= SeasonPass.Levels ? (master ? Loc.T("Usta Yolu tamamlandı!") : Loc.T("Ödüllerini al, Usta Yolu açılsın!")) : Loc.T($"Sıradaki seviyeye {spoolsLeft} bölüm kaldı"), 32, Color.white, TextAnchor.MiddleLeft, true, 40);
            var timer = Ui.Box(head, "Timer", Theme.WithAlpha(Theme.NavyDeep, 0.55f), 210, 64);
            Ui.Round(timer, 1f, Art.Pill);
            Ui.Size(timer.gameObject, 210, 64, 0);
            var tt = Ui.Label(timer.transform, Fmt.Span(pass.Remaining), 30, Color.white, TextAnchor.MiddleCenter, true);
            ((RectTransform)tt.transform).Stretch(0, 0, 0, 2);
            var setBar = Ui.Bar(banner, 32, Theme.Gold, Theme.Panel);
            setBar((float)pass.SpoolsInLevel(p) / SeasonPass.SpoolsPerLevel);
            // Sadeleştirme (12.12): uzun açıklama yerine tek kısa satır; ayrıntı "?" ile açılır
            var info = Ui.Button(banner, "", () => app.Nav.Confirm(Loc.T("Sezon Kartı"), Loc.T(master
                ? "Sezon yolunu bitirdin, şimdi Usta Yolu'ndasın: 30 yeni seviye, ödüller yaklaşık iki kat. Altın Yol'un burada da geçerli."
                : "Kazandığın her bölüm seni ilerletir: 10 bölüm 1 seviye. 30. seviyeden sonra Usta Yolu açılır. Sezon bitince alınmamış ödüller kaybolur."),
                Loc.T("Tamam"), null, null, null), Theme.WithAlpha(Theme.NavyDeep, 0.35f), Color.white, 56, 28);
            Ui.ButtonLabel(info).text = Loc.T(master ? "Usta Yolu · 30 yeni seviye" : "Her 10 bölüm = 1 seviye") + "  ›";
            // Sezonun büyük ödülü hep görünür (oyuncuyu sezon sonuna çeken hedef)
            var grand = SeasonPass.GoldReward(SeasonPass.Levels, theme, round);
            var grandRow = Ui.Box(banner, "Grand", Theme.WithAlpha(Theme.NavyDeep, 0.5f), 0, 64);
            Ui.Round(grandRow, 1f, Art.Pill);
            var gl = Ui.Label(grandRow.transform, "", 28, Theme.Gold, TextAnchor.MiddleCenter, true);
            gl.text = "★ " + Loc.T("Büyük ödül") + " (30): " + Loc.T(grand.Label);
            ((RectTransform)gl.transform).Stretch(16, 0, 16, 2);
            Ui.Fit(gl, 0.6f);
            if (!p.GoldPass)
            {
                // Düğme ne aldığını söyler: Altın Yol'un toplam değeri (ödül tablosundan hesaplanır, elle yazılmaz)
                int tCoins = 0, tBoost = 0, tMin = 0, tCos = 0;
                for (int i = 1; i <= SeasonPass.Levels; i++)
                {
                    var gr = SeasonPass.GoldReward(i, theme, round);
                    tCoins += gr.Coins; tBoost += gr.BoosterCount; tMin += gr.UnlimitedMinutes; if (!string.IsNullOrEmpty(gr.Cosmetic)) tCos++;
                }
                Ui.Fit(Ui.Label(pad, Loc.T($"Altın Yol: +{tCoins.ToString("N0")} coin · {tBoost} güçlendirici"), 28, Theme.Ink, TextAnchor.MiddleCenter, true, 40), 0.6f);
                var gold = Ui.Button(pad, Loc.T("Altın Yol'u aç") + " · " + app.Iap.LocalizedPrice(Skus.GoldPass), () => app.Buy(Skus.GoldPass, "pass", () => app.Nav.Show(new PassScreen())), Theme.Gold, Theme.OnAccent, 112, 40);
                Fx.Shimmer(gold.targetGraphic, 2.2f, 0.6f);
            }

            // --- Sütun başlıkları ---
            var cols = Ui.HStack(v, 12, 0, TextAnchor.MiddleCenter, 54);
            cols.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(28, 28, 0, 0);
            Ui.Label(cols, "Ücretsiz", 30, Theme.Muted, TextAnchor.MiddleCenter, true);
            var mid = Ui.Rect(cols, "Mid");
            Ui.Size(mid.gameObject, 110, 54, 0);
            Ui.Label(cols, p.GoldPass ? "Altın ✓" : "Altın", 30, Theme.Gold, TextAnchor.MiddleCenter, true);

            var list = Ui.Scroll(v, 14, 24);
            _sr = list.parent.GetComponent<ScrollRect>();
            for (int lvl = 1; lvl <= SeasonPass.Levels; lvl++)
            {
                int L = lvl;
                var row = Ui.HStack(list, 12, 0, TextAnchor.MiddleCenter, 170);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                RewardCell(row, L, false);
                LevelBadge(row, L, cur);
                RewardCell(row, L, true);
            }
            if (cur >= SeasonPass.Levels) { if (master) BonusCard(list); else MasterTeaser(list); }
            if (p.PassRound > p.PassRoundSeen)
            {
                // Usta Yolu açılışı: yeni bir yol başladığı belli olsun
                p.PassRoundSeen = p.PassRound;
                app.Save();
                app.Analytics.Track("pass_round", ("season", pass.SeasonKey), ("round", p.PassRound), ("gold", p.GoldPass));
                app.Delay(0.4f, () =>
                {
                    Audio.Play("unlock");
                    Fx.Confetti(app.Nav.Overlay, Vector2.zero, 90, 1.3f);
                    app.Nav.Confirm("Usta Yolu açıldı!", Loc.T($"{theme.Name} sezonunun bütün ödüllerini topladın. Şimdi sezonun ikinci yolu: 30 yeni seviye, ödüller yaklaşık iki kat, sonunda Usta hazinesi."),
                        "Hadi başlayalım", null, null, null);
                });
            }
            App.StartCoroutine(ScrollToLevel(cur >= SeasonPass.Levels ? SeasonPass.Levels + 2 : Mathf.Clamp(cur, 1, SeasonPass.Levels)));
            app.Analytics.Track("pass_level", ("season", pass.SeasonKey), ("level", pass.Level(p)), ("gold", p.GoldPass));
        }

        private System.Collections.IEnumerator ScrollToLevel(int lvl)
        {
            yield return null;
            yield return null;
            if (_sr == null) yield break;
            Canvas.ForceUpdateCanvases();
            float pos = 1f - Mathf.Clamp01((lvl - 2f) / (SeasonPass.Levels - 3f));
            float from = _sr.verticalNormalizedPosition;
            Fx.To(_sr, 0.6f, Ease.OutCubic, k => { if (_sr != null) _sr.verticalNormalizedPosition = Mathf.Lerp(from, pos, k); });
        }

        /// <summary>Sezon yolu 30'da, ödüller alınmamış: Usta Yolu'nun geleceği gösterilir (oyuncu ödüllerini alsın).</summary>
        private void MasterTeaser(Transform list)
        {
            var card = Ui.Card(list, 12, 26, Theme.NavyDeep);
            Ui.Label(card, "Sırada: Usta Yolu", 42, Theme.Gold, TextAnchor.MiddleCenter, true, 56);
            Ui.Label(card, "Bu yolun ödüllerini al, sezonun ikinci yolu açılsın: 30 yeni seviye, ödüller yaklaşık iki kat, sonunda Usta hazinesi (3.000 coin).", 28, Color.white, TextAnchor.MiddleCenter, false, 110);
        }

        /// <summary>Usta Yolu bitince: her 10 bölüm bir bonus sandık (sezon bitene kadar). Ödül yolu boş kalmasın.</summary>
        private void BonusCard(Transform list)
        {
            var app = App;
            var p = app.Profile;
            var pass = app.Meta.Pass;
            int avail = pass.BonusAvailable(p), prog = pass.BonusProgress(p);
            var card = Ui.Card(list, 12, 26, avail > 0 ? Theme.Gold : Theme.Cream);
            Ui.Label(card, "Bonus sandık", 42, Theme.Ink, TextAnchor.MiddleCenter, true, 56);
            Ui.Label(card, "Usta Yolu'nu da bitirdin! Sezon sonuna kadar her 10 bölüm bir bonus sandık açar.", 28, Theme.Ink, TextAnchor.MiddleCenter, false, 72);
            var bar = Ui.Bar(card, 30, Theme.Primary, Theme.WithAlpha(Theme.Ink, 0.15f));
            bar(avail > 0 ? 1f : prog / (float)SeasonPass.SpoolsPerLevel);
            var r = SeasonPass.BonusReward(p.PassBonusClaimed, p.GoldPass);
            Ui.Label(card, avail > 0 ? Loc.T(r.Label) : Loc.T($"Sıradaki sandığa {SeasonPass.SpoolsPerLevel - prog} bölüm"), 30, Theme.Ink, TextAnchor.MiddleCenter, true, 44);
            if (!p.GoldPass) Ui.Label(card, "Altın Yol'da sandıklar 400 coin + güçlendirici verir.", 24, Theme.Muted, TextAnchor.MiddleCenter, false, 36);
            if (avail <= 0) return;
            var b = Ui.Button(card, avail > 1 ? Loc.T($"Sandığı aç ({avail})") : Loc.T("Sandığı aç"), () =>
            {
                var got = pass.ClaimBonus(p);
                if (got == null) return;
                app.Save();
                app.Analytics.Track("pass_bonus_claim", ("season", pass.SeasonKey), ("n", p.PassBonusClaimed), ("gold", p.GoldPass));
                Audio.Play("unlock");
                Fx.Confetti(app.Nav.Overlay, Vector2.zero, 50, 0.9f);
                app.Nav.Show(new PassScreen());
            }, Theme.Primary, Theme.OnAccent, 100, 38);
            Fx.Breathe(b.transform, 0.04f, 1.4f);
        }

        private static void LevelBadge(Transform row, int lvl, int cur)
        {
            var holder = Ui.Rect(row, "Lvl");
            Ui.Size(holder.gameObject, 110, 170, 0);
            // dikey bağ çizgisi
            var line = Ui.Box(holder, "Line", lvl <= cur ? Theme.Gold : Theme.Neutral);
            line.sprite = null; line.type = Image.Type.Simple; line.raycastTarget = false;
            var lrt = (RectTransform)line.transform;
            lrt.anchorMin = new Vector2(0.5f, 0); lrt.anchorMax = new Vector2(0.5f, 1);
            lrt.sizeDelta = new Vector2(10, 14);
            var disc = Ui.Box(holder, "Disc", lvl <= cur ? Theme.Gold : Theme.Neutral);
            if (Art.MapNode != null) { disc.sprite = Art.MapNode; disc.type = Image.Type.Simple; }
            disc.raycastTarget = false;
            var drt = (RectTransform)disc.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(92, 92);
            var n = Ui.Label(disc.transform, lvl.ToString(), 38, lvl <= cur ? Theme.Ink : Theme.Muted, TextAnchor.MiddleCenter, true);
            ((RectTransform)n.transform).Stretch(0, 0, 0, 8);
            if (lvl == cur + 1) Fx.Breathe(disc.transform, 0.06f, 1.3f);
        }

        private void RewardCell(Transform row, int lvl, bool gold)
        {
            var app = App;
            var p = app.Profile;
            var pass = app.Meta.Pass;
            var r = gold ? SeasonPass.GoldReward(lvl, pass.Theme, p.PassRound) : SeasonPass.FreeReward(lvl, p.PassRound);
            bool claimed = (gold ? p.PassClaimedGold : p.PassClaimedFree).Contains(lvl);
            bool can = pass.CanClaim(p, lvl, gold);
            bool reached = lvl <= pass.Level(p);
            bool goldLocked = gold && !p.GoldPass;

            // Üç durum net ayrılır: alınan (yeşil, dolu) · alınabilir/sıradaki (parlak) · kilitli (gri, soluk değil)
            bool milestone = lvl % 10 == 0;
            Color bg = claimed ? Color.Lerp(Theme.Cream, Theme.Ok, 0.42f)
                     : can ? (gold ? Theme.Gold : Theme.Cream)
                     : gold ? (goldLocked && reached ? Color.Lerp(Theme.Cream, Theme.Gold, 0.75f) : Color.Lerp(Theme.Neutral, Theme.Gold, milestone ? 0.5f : 0.3f))
                     : Theme.Neutral;
            Button b = null;
            b = Ui.Button(row, "", () =>
            {
                if (pass.Claim(p, lvl, gold) != null)
                {
                    Audio.Play("unlock");
                    Haptic.Medium();
                    Particles.Emit(Burst.Coins, (RectTransform)b.transform, Vector2.zero, 18, Theme.Gold, 1f);
                    Juice.Impact(0.6f);
                    Fx.Confetti(app.Nav.Overlay, Vector2.zero, 30, 0.6f);
                    app.Save();
                    app.Nav.Show(new PassScreen());
                }
                else if (goldLocked) app.Nav.Toast("Altın yolu açınca alabilirsin.");
                else if (!reached) app.Nav.Toast($"Seviye {lvl}'e ulaşınca açılır.");
            }, bg, Theme.Ink, 160, 30);
            Ui.Size(b.gameObject, -1, 160, 1);
            Ui.ButtonLabel(b).text = "";
            var inner = Ui.HStack(b.transform, 14, 0, TextAnchor.MiddleLeft);
            inner.Stretch(20, 10, 16, 18);
            inner.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var icon = Ui.Icon(inner, RewardIcon(r), 84, !claimed && !reached && !can ? new Color(1, 1, 1, 0.7f) : Color.white);
            Ui.Size(icon.gameObject, 84, 84, 0);
            var t = Ui.Label(inner, r.Label, milestone ? 30 : 28, !claimed && !can && !reached ? Theme.WithAlpha(Theme.Ink, 0.7f) : Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(t.gameObject, -1, 120, 1);

            if (milestone && !claimed)
            {
                // 10/20/30: büyük ödül etiketi (kartın içinde, sağ altta)
                var mb = Ui.Badge(b.transform, "Büyük ödül", Theme.Primary);
                mb.fontSize = 20;
                var mbr = (RectTransform)mb.transform.parent;
                mbr.anchorMin = mbr.anchorMax = mbr.pivot = new Vector2(1, 0);
                mbr.sizeDelta = new Vector2(150, 36);
                mbr.anchoredPosition = new Vector2(-10, 12);
            }
            if (claimed) Ui.Badge(b.transform, "✓", Theme.Ok);
            else if (can)
            {
                Ui.Badge(b.transform, "Al", Theme.Primary);
                Fx.Shimmer(b.targetGraphic, 1.8f, 0.6f);
            }
            else if (lvl == pass.Level(p) + 1)
            {
                // Sıradaki adım: altın çerçeve + "Sıradaki" etiketi (kazanılan/aktif/kilitli ayrımı)
                var o = b.targetGraphic.gameObject.AddComponent<Outline>();
                o.effectColor = Theme.Gold; o.effectDistance = new Vector2(5, -5);
                var nb = Ui.Badge(b.transform, "Sıradaki", Theme.NavyDeep);
                nb.fontSize = 22;
                // Kartın İÇİNE, sol üste: kenardan taşınca kaydırma maskesi kesiyordu ("Sıradak")
                var nbr = (RectTransform)nb.transform.parent;
                nbr.anchorMin = nbr.anchorMax = nbr.pivot = new Vector2(0, 1);
                nbr.sizeDelta = new Vector2(140, 40);
                nbr.anchoredPosition = new Vector2(12, -10);
            }
            if (!claimed && !can && (goldLocked || !reached))
            {
                var lk = Ui.Icon(b.transform, Art.Lock, 40, Theme.WithAlpha(Theme.Ink, 0.55f));
                var lrt = (RectTransform)lk.transform;
                lrt.anchorMin = lrt.anchorMax = new Vector2(1, 1);
                lrt.anchoredPosition = new Vector2(-30, -30);
                lrt.sizeDelta = new Vector2(40, 40);
            }
        }

        private static Sprite RewardIcon(PassReward r)
        {
            if (!string.IsNullOrEmpty(r.Cosmetic)) return Art.Medallion ?? Art.Icon("pass");
            if (r.Booster.HasValue)
            {
                switch (r.Booster.Value)
                {
                    case Booster.Undo: return Art.Icon("undo");
                    case Booster.Swap: return Art.Icon("swap");
                    default: return Art.Icon("stitch");
                }
            }
            return Art.Coin;
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>12.1 Günün Deseni: ay takvimi, damgalı günler, seri; günlük sandık (ödüllü reklamla ×2).</summary>
    public sealed class DailyScreen : UiScreen
    {
        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var d = app.Meta.Daily;
            var v = Ui.VStack(root, 20, 0).Stretch();
            Ui.Header(v, "Günün Deseni", app.GoHome, app);
            var body = Ui.VStack(v, 20, 32);
            Ui.Label(body, "Herkese aynı desen. Süre yok, kaybetmek yok: tezgâh dolarsa son parça kendiliğinden geri alınır.", 34, Theme.Muted, TextAnchor.MiddleCenter, false, 110);
            var today = app.Clock.LocalDate();
            Ui.Label(body, $"{today.ToString("MMMM yyyy", Loc.Culture)} · Seri: {d.CurrentStreak(p)} gün", 40, Theme.Ink, TextAnchor.MiddleCenter, true);

            // 7 günlük seri ilerlemesi (rozet hedefi görünür olsun)
            int streak = d.CurrentStreak(p);
            var srow = Ui.HStack(body, 10, 0, TextAnchor.MiddleCenter, 44);
            int toBadge = streak > 0 && streak % 7 == 0 ? 0 : 7 - streak % 7;
            Ui.Label(srow, toBadge == 0 ? Loc.T("Rozet kazanıldı!") : Loc.T($"Rozete {toBadge} gün"), 28, Theme.Muted, TextAnchor.MiddleLeft, true);
            var sh = Ui.Rect(srow, "StreakBar");
            Ui.Size(sh.gameObject, 420, 26, 0);
            Ui.Bar(sh, 26, Theme.Gold, Theme.Neutral)(streak > 0 && streak % 7 == 0 ? 1f : (streak % 7) / 7f);
            ((RectTransform)sh.GetChild(0)).Stretch();

            var first = new DateTime(today.Year, today.Month, 1);
            int days = DateTime.DaysInMonth(today.Year, today.Month);
            int lead = ((int)first.DayOfWeek + 6) % 7; // Pazartesi başlangıç
            var grid = Ui.VStack(body, 8);
            // Gün başlıkları + eşit genişlikte hücreler (boş günler de aynı kutu: sütunlar kaymasın)
            var hdr = Ui.HStack(grid, 8, 0, TextAnchor.MiddleCenter, 44);
            foreach (var wd in new[] { "Pt", "Sa", "Ça", "Pe", "Cu", "Ct", "Pz" })
            {
                var hb = Ui.Box(hdr, "Wd", Color.clear, -1, 44);
                var ht = Ui.Label(hb.transform, Loc.T(wd), 26, Theme.Muted, TextAnchor.MiddleCenter, true);
                ((RectTransform)ht.transform).Stretch();
            }
            RectTransform week = null;
            int total = lead + days, cells = (total + 6) / 7 * 7;
            for (int i = 0; i < cells; i++)
            {
                if (i % 7 == 0) week = Ui.HStack(grid, 8, 0, TextAnchor.MiddleCenter, 100);
                int day = i - lead + 1;
                if (i < lead || day > days) { Ui.Box(week, "Empty", Color.clear, -1, 100); continue; }
                var date = new DateTime(today.Year, today.Month, day).ToString("yyyy-MM-dd");
                bool stamped = p.DailyStamps.Contains(date);
                bool isToday = day == today.Day;
                var cell = Ui.Box(week, "Day", stamped ? Theme.Gold : isToday ? Theme.Cream : Theme.Panel, -1, 100);
                Ui.Round(cell, 1.4f);
                if (isToday) { var o = cell.gameObject.AddComponent<Outline>(); o.effectColor = Theme.Primary; o.effectDistance = new Vector2(3, -3); }
                var t = Ui.Label(cell.transform, day.ToString(), 30, stamped ? Theme.Ink : day < today.Day ? Theme.Muted : Theme.Ink, TextAnchor.UpperCenter, isToday || stamped);
                ((RectTransform)t.transform).Stretch(0, 8, 0, 0);
                if (stamped)
                {
                    var st = Ui.Icon(cell.transform, Art.Star, 40);
                    var srt = (RectTransform)st.transform;
                    srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.3f);
                    srt.sizeDelta = new Vector2(40, 40);
                    Fx.PopIn(srt, 0.3f, 0.02f * day);
                }
            }

            Ui.Label(body, "Ödül: 3★'da 100 coin + damga · 7 gün seri = rozet", 32, Theme.Muted);
            Ui.Button(body, d.StampedToday(p) ? "Bugünün desenini yeniden doku" : "Bugünün desenini doku", app.StartDaily);

            if (d.ChestAvailable(p)) Ui.Button(body, Loc.T("Nine'nin sandığı: bugünün hediyesi ›"), () => NineChest.Show(app, () => app.Nav.Show(new DailyScreen())), Theme.Gold, Theme.OnAccent, 120, 36);
            if (false)
            {
                var chest = Ui.HStack(body, 16, 0, TextAnchor.MiddleCenter, 120);
                int gift = app.Config.DailyGiftCoins;
                Ui.Button(chest, Loc.T($"Günlük hediye: ● {gift}"), () => { int c0 = p.Wallet.Coins; d.OpenChest(p, false); app.Save(); RewardPopup.Coins(app, p.Wallet.Coins - c0, "Günlük hediye", () => app.Nav.Show(new DailyScreen())); }, Theme.Panel, Theme.Ink, 120, 36);
                if (app.RewardedOffer(RvPlacement.DailyGift))
                    Ui.Button(chest, Loc.T($"Reklam izle · ● {gift * 2}"), () => app.ShowRewarded(RvPlacement.DailyGift, () =>
                    {
                        int c0 = p.Wallet.Coins;
                        d.OpenChest(p, true);
                        app.Save();
                        RewardPopup.Coins(app, p.Wallet.Coins - c0, "Günlük hediye ×2", () => app.Nav.Show(new DailyScreen()));
                    }), Theme.Gold, Theme.OnAccent, 120, 36);
            }
            else Ui.Label(body, "Sandık yarın yine burada.", 32, Theme.Muted);

            // Haftalık sandık (haftada bir; reklamla ×2)
            var wk = app.Meta.Weekly;
            if (wk.Available(p))
            {
                int wc = app.Config.WeeklyChestCoins;
                Ui.Label(body, "Haftalık sandık hazır!", 40, Theme.Primary, TextAnchor.MiddleCenter, true);
                var wrow = Ui.HStack(body, 16, 0, TextAnchor.MiddleCenter, 120);
                Ui.Button(wrow, Loc.T($"Aç: ● {wc}"), () => { int c0 = p.Wallet.Coins; wk.Open(p, false); app.Save(); RewardPopup.Coins(app, p.Wallet.Coins - c0, "Haftalık sandık", () => app.Nav.Show(new DailyScreen())); }, Theme.Panel, Theme.Ink, 120, 36);
                if (app.RewardedOffer(RvPlacement.WeeklyChest))
                    Ui.Button(wrow, Loc.T($"Reklam izle · ● {wc * 2}"), () => app.ShowRewarded(RvPlacement.WeeklyChest, () =>
                    {
                        int c0 = p.Wallet.Coins;
                        wk.Open(p, true);
                        app.Save();
                        RewardPopup.Coins(app, p.Wallet.Coins - c0, "Haftalık sandık ×2", () => app.Nav.Show(new DailyScreen()));
                    }), Theme.Gold, Theme.OnAccent, 120, 36);
            }
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>12.2 Tezgâh Yarışı: 30 kişilik sıralama, kendi satırın vurgulu, kalan süre; takma ad listeden.</summary>
    public sealed class RaceScreen : UiScreen
    {
        private Text _timer;

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var race = app.Meta.Race;
            var v = Ui.VStack(root, 16, 0).Stretch();
            Ui.Header(v, "Tezgâh Yarışı", app.GoHome, app);
            app.Analytics.Track("race_viewed", ("active", race.IsActive), ("joined", !string.IsNullOrEmpty(p.RaceNickname)), ("flags", race.Flags(p)), ("level", p.CurrentLevel));
            var info = Ui.Card(v, 10, 28);
            Ui.Label(info, "İlk denemede kazandığın her bölüm 1 bayrak. 30 kişilik grubunda ilk 3'e ödül.", 32, Theme.Muted, TextAnchor.MiddleCenter, false, 90);
            Ui.Label(info, "1. 1.500 coin + çerçeve · 2. 800 · 3. 400", 34, Theme.Ink, TextAnchor.MiddleCenter, true);
            _timer = Ui.Label(info, "", 34, Theme.Ink);

            if (!race.IsActive)
            {
                Ui.Label(v, "Yarış Cuma 10:00'da başlar, Pazar 22:00'de biter.", 38, Theme.Muted, TextAnchor.MiddleCenter, false, 120);
                return;
            }
            if (string.IsNullOrEmpty(p.RaceNickname))
            {
                Ui.Label(v, "Takma adını seç", 44, Theme.Ink, TextAnchor.MiddleCenter, true);
                var list = Ui.VStack(v, 12, 28);
                var rnd = new System.Random();
                foreach (var n in Race.Nicknames.OrderBy(_ => rnd.Next()).Take(6))
                {
                    var name = n;
                    var nb = Ui.Button(list, name, () => { p.RaceNickname = name; app.Save(); app.Analytics.Track("race_join", ("level", p.CurrentLevel)); app.Backend.RaceJoin(name); app.Nav.Show(new RaceScreen()); }, Theme.Panel, Theme.Ink, 110, 40);
                    Ui.ButtonLabel(nb).text = name;   // takma adlar özel addır: çevrilmez (yarı çevrilmiş karışık liste oluyordu)
                }
                Ui.Button(list, "Başka öneriler", () => app.Nav.Show(new RaceScreen()), Theme.Neutral, Theme.Ink, 96, 34);
                return;
            }
            var rows = Ui.Scroll(v, 8, 24);
            if (app.Backend.Online)
                app.Backend.RaceStandings(list => { if (rows != null) Render(rows, race.FillGroup(p, list)); });
            else Render(rows, race.BuildGroup(p));
            Ui.Label(v, "Grup eşleşmesi sunucuda; çevrimdışı oynanan bölümler bağlantı gelince sayılır.", 26, Theme.Muted);
            Tick();
        }

        private static void Render(RectTransform rows, System.Collections.Generic.List<RaceEntry> group)
        {
            Ui.Clear(rows);
            for (int i = 0; i < group.Count; i++)
            {
                var e = group[i];
                var row = Ui.HStack(rows, 12, 16, TextAnchor.MiddleLeft, 90);
                row.gameObject.AddComponent<Image>().color = e.IsPlayer ? Theme.WithAlpha(Theme.Gold, 0.22f) : Theme.Panel;
                Ui.Label(row, $"{i + 1}", 36, Theme.Ink, TextAnchor.MiddleLeft, true);
                var nl = Ui.Label(row, "", 36, Theme.Ink, TextAnchor.MiddleLeft, e.IsPlayer);
                nl.text = e.IsPlayer ? e.Name + " " + Loc.T("(sen)") : e.Name;   // adlar çevrilmez
                Ui.Label(row, $"⚑ {e.Flags}", 36, Theme.Ink, TextAnchor.MiddleRight, true);
            }
        }

        public override void Tick()
        {
            if (_timer != null) _timer.text = App.Meta.Race.IsActive ? Loc.T($"Kalan {Fmt.Span(App.Meta.Race.Remaining)}") : "";
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>7 · Ayarlar.</summary>
    public sealed class SettingsScreen : UiScreen
    {
        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var v = Ui.VStack(root, 0, 0).Stretch();
            Ui.Header(v, "Ayarlar", app.GoHome);
            var list = Ui.Scroll(v, 14, 32);
            ConsentScreen.Toggle(list, "Müzik", p.Music, on => { p.Music = on; Audio.SetMusic(on); app.Save(); });
            ConsentScreen.Toggle(list, "Efektler", p.Sfx, on => { p.Sfx = on; app.ApplySettings(); app.Save(); });
            if (NineVoice.Available)   // uzaktan kapatılınca (nine_voice=false) satır da görünmez
                ConsentScreen.Toggle(list, "Nine'nin sesi", p.NineVoice, on => { p.NineVoice = on; app.ApplySettings(); app.Save(); app.Analytics.Track("nine_voice_toggle", ("on", on ? 1 : 0)); });
            ConsentScreen.Toggle(list, "Titreşim", p.Haptics, on => { p.Haptics = on; app.ApplySettings(); app.Save(); });
            ConsentScreen.Toggle(list, "Sol el modu", p.LeftHanded, on => { p.LeftHanded = on; app.Save(); });
            // Oyun tarzı (Sakin / Dengeli / Usta): eski "Kolay mod" anahtarının yerini aldı
            var styleBtn = Ui.Button(list, "", () => app.ChoosePlayStyle("settings", () => app.Nav.Show(new SettingsScreen())), Theme.Panel, Theme.Ink, 96, 32);
            Ui.ButtonLabel(styleBtn).text = Loc.T("Oyun tarzı") + ": " + Loc.T(PlayStyles.Name(PlayStyles.Of(p))) + " ›";
            string[] q = { "Grafik: Düşük", "Grafik: Orta", "Grafik: Yüksek" };
            Ui.Button(list, q[Mats.Quality], () =>
            {
                Mats.Quality = (Mats.Quality + 2) % 3; // Yüksek › Orta › Düşük › Yüksek
                app.Nav.Toast("Grafik ayarı uygulamayı yeniden açınca etkinleşir.", 2.6f);
                app.Nav.Show(new SettingsScreen());
            }, Theme.Neutral, Theme.Ink, 110, 36);
            Ui.Button(list, "Hikâyeyi yeniden izle", () => app.Nav.Show(new IntroScreen(() => app.Nav.Show(new SettingsScreen()))), Theme.Neutral, Theme.Ink, 110, 40);
            // Bildirim: oyundaki anahtar açık ama sistem izni yoksa bildirim gelmez; bunu açıkça göster ve düzeltme yolu ver
            var nst = Push.State(p);
            if (nst == "ask" || nst == "blocked")
            {
                var nb = Ui.Button(list, "", () =>
                {
                    if (nst == "blocked") Push.OpenSettings();
                    else app.StartCoroutine(Push.RequestPermission(ok =>
                    {
                        app.Analytics.Track("notif_permission", ("granted", ok ? "1" : "0"), ("n", 0));
                        if (ok) { Push.Reschedule(app.Meta); app.Nav.Toast(Loc.T("Nine artık seni çağırabilir.")); }
                        app.Nav.Show(new SettingsScreen());
                    }));
                }, Theme.Gold, Theme.Ink, 110, 34);
                Ui.ButtonLabel(nb).text = Loc.T(nst == "blocked" ? "Bildirimler telefonda kapalı · Aç ›" : "Bildirim izni yok · İzin ver ›");
            }
            ConsentScreen.Toggle(list, "Bildirimler", p.Notifications, on =>
            {
                p.Notifications = on;
                app.Save();
                if (on) app.StartCoroutine(Push.RequestPermission(_ => app.Nav.Show(new SettingsScreen())));
            });
            ConsentScreen.Toggle(list, "Renk körlüğü modu", p.ColorBlind, on =>
            {
                p.ColorBlind = on; Theme.ColorBlind = on;
                app.Analytics.Track("setting_changed", ("name", "color_blind"), ("value", on ? "1" : "0"), ("level", p.CurrentLevel));
                app.Save();
            });
            Ui.Button(list, Loc.Lang == "tr" ? "Dil: Türkçe" : "Dil: English", () =>
            {
                int i = System.Array.IndexOf(Loc.Supported, Loc.Lang);
                p.Language = Loc.Supported[(i + 1) % Loc.Supported.Length];
                app.Analytics.Track("setting_changed", ("name", "language"), ("value", p.Language), ("level", p.CurrentLevel));
                Loc.Set(p.Language);
                app.Save();
                app.Nav.Show(new SettingsScreen());
            }, Theme.Neutral, Theme.Ink, 110, 40);
            Ui.Button(list, "Bulut kayıt (Game Center / Play Games)", () => app.Nav.Toast("Bulut kayıt bu sürümde test modunda."), Theme.Neutral, Theme.Ink, 110, 36);
            Ui.Button(list, "Satın alımları geri yükle", app.RestorePurchases, Theme.Neutral, Theme.Ink, 110, 40);
            Ui.Button(list, "Bizi puanla", () => StoreReview.OpenStorePage(app), Theme.Neutral, Theme.Ink, 110, 40);
            Ui.Button(list, "Destek", () => Application.OpenURL("mailto:oyunkilim@gmail.com?subject=Kilim%20" + p.PlayerId.Substring(0, 8)), Theme.Neutral, Theme.Ink, 110, 40);
            Ui.Label(list, "Gizlilik", 40, Theme.Ink, TextAnchor.MiddleLeft, true);
            ConsentScreen.Toggle(list, "Analitik (KVKK açık rıza)", p.AnalyticsConsent, on =>
            {
                p.AnalyticsConsent = on;
                app.Analytics.Track("consent", ("kvkk_analytics", on));
                app.Analytics.RefreshConsent();
                app.Save();
            });
            if (p.Age == AgeBand.Adult && app.Consent.UmpRequired)
                Ui.Button(list, "Reklam gizlilik seçenekleri", () => app.Consent.ShowUmpForm(on => { p.UmpDone = on; app.InitSdksAfterConsent(on); app.Save(); }), Theme.Neutral, Theme.Ink, 110, 40);
            Ui.Button(list, "Aydınlatma metni", () => ConsentScreen.KvkkText(app), Theme.Neutral, Theme.Ink, 110, 40);
            Ui.Button(list, "Gizlilik politikası", () => Application.OpenURL("https://kilim-api.kilimgame.workers.dev/privacy?lang=" + Loc.Lang), Theme.Neutral, Theme.Ink, 110, 40);
            Ui.Button(list, "Verilerimi sil", () => app.Nav.Confirm("Verilerin silinsin mi?",
                "İlerlemen, coin'lerin ve ayarların bu cihazdan ve sunucudan (30 gün içinde) silinir. Satın alımlar mağazadan geri yüklenebilir.",
                "Sil", app.DeleteAllData, "Vazgeç", null), Theme.WithAlpha(Theme.Primary, 0.2f), Theme.Primary, 110, 40);
            Ui.Label(list, $"Sürüm {Application.version} · Oyuncu ID: {p.PlayerId.Substring(0, 4).ToUpper()}…{p.PlayerId.Substring(p.PlayerId.Length - 2).ToUpper()}", 30, Theme.Muted);
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }
}


namespace Kilim.Game
{
    using System;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Ortak ödül kutlaması: sandık/reklam ödülü gibi coin kazanımlarında ekran sessizce yenilenmesin.
    /// Büyük coin, 0'dan sayan miktar, coin patlaması; "Topla" ile kapanır (geri bildirim: reklam izledim, coin düşmedi).
    /// </summary>
    public static class RewardPopup
    {
        public static void Coins(App app, int amount, string title, Action then)
        {
            if (amount <= 0) { then?.Invoke(); return; }
            var card = app.Nav.Modal();
            Ui.Label(card, title, 44, Theme.Muted, TextAnchor.MiddleCenter, true);
            var holder = Ui.Rect(card, "CoinHolder");
            Ui.Size(holder.gameObject, -1, 220);
            var coin = Ui.Icon(holder, Art.Coin, 180);
            var crt = (RectTransform)coin.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(180, 180);
            Fx.PopIn(crt, 0.45f);
            Particles.Emit(Burst.Coins, crt, Vector2.zero, 26, Theme.Gold, 1.2f);
            var amt = Ui.Label(card, "+0", 84, Theme.Gold, TextAnchor.MiddleCenter, true, 100);
            Fx.Count(amt, 0, amount, 0.8f, n => "+" + Fmt.N(n));
            Audio.Play("unlock", 0.8f);
            Haptic.Medium();
            Juice.Impact(0.6f);
            Fx.Confetti(app.Nav.Overlay, Vector2.zero, 36, 0.7f);
            var b = Ui.Button(card, "Topla", () => { app.Nav.Close(card); then?.Invoke(); }, Theme.Primary, Theme.OnAccent, 120, 46);
            Fx.Shimmer(b.targetGraphic, 2f, 0.6f);
        }
    }

    /// <summary>Nine'nin sandığı (16.12): 7 günlük takvim kartı. Art arda gelen gün bir sonraki kutuyu açar; 7. gün büyük hediye.</summary>
    public static class NineChest
    {
        public static bool Due(App app) => app.Profile.CurrentLevel >= 3 && app.Meta.Daily.ChestAvailable(app.Profile) && !app.Nav.HasModal;

        private static string Text((int coins, int ilmek, Booster? booster, int n) r)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (r.coins > 0) parts.Add(r.coins + " " + Loc.T("coin"));
            if (r.ilmek > 0) parts.Add(r.ilmek + " " + Loc.T("ilmek"));
            if (r.booster.HasValue) parts.Add(r.n + " " + Loc.T(GameScreen.BoosterName(r.booster.Value)));
            return string.Join(" + ", parts);
        }

        public static void Show(App app, Action then)
        {
            var p = app.Profile;
            var d = app.Meta.Daily;
            int today = d.ChestDay(p);
            app.NoteHomePopup();   // sandıktan hemen sonra izin sorusu sıraya binmesin
            var card = app.Nav.Modal();   // dışarı dokununca kapanmaz: akış (sıradaki bölüm) yarıda kalmasın
            var face = Ui.Icon(card, Art.NineFor("yeni") ?? Art.Nine, 150);
            Fx.PopIn(face.transform, 0.4f, 0.05f);
            Ui.Label(card, Loc.T("Nine'nin sandığı"), 52, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(card, Loc.T("Her gün gel, sandık büyüsün. 7. gün büyük hediye!"), 32, Theme.Muted, TextAnchor.MiddleCenter, false);
            var row = Ui.HStack(card, 8, 0, TextAnchor.MiddleCenter, 132, "Days");
            for (int i = 1; i <= 7; i++)
            {
                bool done = i < today, now = i == today;
                var cell = Ui.Box(row, "D" + i, now ? Theme.Gold : done ? Theme.WithAlpha(Theme.Ok, 0.35f) : Theme.Panel, 0, 132);
                Ui.Round(cell, 0.25f);
                var col = Ui.VStack(cell.transform, 2, 4, TextAnchor.MiddleCenter);
                col.Stretch();
                Ui.Label(col, done ? "✓" : i.ToString(), now ? 40 : 34, now ? Theme.OnAccent : Theme.Ink, TextAnchor.MiddleCenter, true);
                var r = DailyPattern.ChestDays[i - 1];
                string small = r.ilmek > 0 ? "+" + r.ilmek + " " + Loc.T("ilmek") : r.coins > 0 ? "+" + r.coins : "+" + r.n + " " + Loc.T(GameScreen.BoosterName(r.booster.Value));
                Ui.Fit(Ui.Label(col, small, 20, now ? Theme.OnAccent : Theme.Muted, TextAnchor.MiddleCenter, false), 0.5f);
                if (now) Fx.Breathe(cell.transform, 0.04f, 1.3f);
            }
            var todayR = DailyPattern.ChestDays[today - 1];
            var open = Ui.Button(card, Loc.T("Aç") + " · " + Text(todayR), () =>
            {
                var got = d.OpenCalendar(p);
                app.Save();
                app.Nav.Close(card);
                app.Analytics.Track("chest_open", ("day", today));
                if (got.HasValue) app.Nav.Toast(Loc.T("Nine'den hediye:") + " " + Text(got.Value), 2.6f);
                Audio.Play("match");
                then?.Invoke();
            }, Theme.Primary, Theme.OnAccent);
            Fx.Breathe(open.transform, 0.03f, 1.4f);
        }
    }
}
