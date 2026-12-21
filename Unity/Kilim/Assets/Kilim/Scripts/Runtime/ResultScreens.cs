using System;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// 3 · Kazandın: başlık zıplar, yıldızlar sırayla uçarak oturur (3★'da konfeti), desen yüzdesi ve coin sayarak artar,
    /// ilmek/açılan şeyler kart olarak görünür. Butonlar: Sonraki bölüm (birincil), Tekrar oyna, Ana menü.
    /// </summary>
    public sealed class WinScreen : UiScreen
    {
        public override bool Glow => true;
        private readonly LevelRun _run;
        private readonly WinReport _r;
        private Text _coins;
        private Button _double;
        private int _coinsShown;

        public WinScreen(LevelRun run, WinReport report) { _run = run; _r = report; }

        private LevelData L => _run.Level;

        /// <summary>Tamamlanan kilimin küçük resmi: ahşap çerçevede desen (oyun ekranındaki hedef kartıyla aynı çizim).</summary>
        internal static void Kilim(Transform parent, LevelData level, float size)
        {
            var holder = Ui.Rect(parent, "KilimHolder");
            Ui.Size(holder.gameObject, -1, size);
            var card = Ui.Box(holder, "Kilim", Color.white);
            if (Art.FrameWood != null) { card.sprite = Art.FrameWood; card.type = Image.Type.Sliced; card.pixelsPerUnitMultiplier = 3.2f; }
            else card.color = Theme.BoardBg;
            card.raycastTarget = false;
            var crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(size, size);
            var mat = Ui.Box(card.transform, "Mat", Theme.Mat);
            mat.raycastTarget = false;
            ((RectTransform)mat.transform).Stretch(12, 12, 12, 12);
            int n = level.Size;
            float pad = 18, pitch = (size - 2 * pad) / n;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!level.IsPlayable(r, c)) continue;
                    var img = Ui.Box(card.transform, "P", Theme.Motif(level.Motif[r, c].Split('|')[0]));
                    img.sprite = Art.TileFlat;
                    img.raycastTarget = false;
                    var rt = (RectTransform)img.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                    rt.sizeDelta = new Vector2(pitch - 2, pitch - 2);
                    rt.anchoredPosition = new Vector2(pad + c * pitch + 1, -(pad + r * pitch + 1));
                }
            Fx.PopIn(card.transform, 0.5f);
            Fx.Breathe(card.transform, 0.02f, 2.4f);
        }

        public override void Build(RectTransform root)
        {
            var app = App;
            var v = Ui.VStack(root, 22, 56, TextAnchor.MiddleCenter).Stretch();
            // 0.6.1 ölçüm: ekonominin nerede daraldığı (cüzdan ve envanter her kazanışta)
            var w0 = app.Meta.Wallet;
            app.Analytics.Track("wallet_snapshot", ("level", L.Id), ("coins", w0.Coins), ("ilmek", w0.Ilmek), ("undo", w0.BoosterCount(Booster.Undo)),
                ("swap", w0.BoosterCount(Booster.Swap)), ("stitch", w0.BoosterCount(Booster.SingleStitch)), ("lives", app.Meta.Lives.Count), ("stars", _r.Stars));
            Ui.Spacer(v);
            // Dokunan kilim, kazanma anının ortasında (yalnız uzun ekranlarda: kısa ekranda düğmelere yer kalmıyor)
            if ((float)Screen.height / Mathf.Max(1, Screen.width) >= 1.95f) Kilim(v, L, 230);
            bool record = _r.IsReplay && _r.Stars > _r.PreviousBest;
            string title = record ? "Yeni rekor!" : _r.Stars == 3 ? "Muhteşem!" : _r.Stars == 2 ? "Çok güzel!" : "Tamamlandı!";
            var t = Ui.Label(v, title, 96, Theme.Primary, TextAnchor.MiddleCenter, true, 130);
            Fx.PopIn(t.transform, 0.5f);
            Ui.Label(v, _r.IsDaily ? "Günün Deseni" : $"Bölüm {L.Id}{(L.Boss ? " · Zorlu" : "")}", 40, Theme.Muted, TextAnchor.MiddleCenter, true, 56);

            // Yıldızlar: ortadaki biraz büyük ve yukarıda (klasik podyum).
            var stars = Ui.HStack(v, 18, 0, TextAnchor.MiddleCenter, 230);
            stars.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            for (int i = 0; i < 3; i++)
            {
                float size = i == 1 ? 200 : 160;
                var holder = Ui.Rect(stars, "StarHolder");
                Ui.Size(holder.gameObject, size, 230, 0);
                var bgStar = Ui.Icon(holder, Art.Star, size, Theme.Neutral);
                Place(bgStar.rectTransform, size, i == 1 ? 20 : -10);
                if (i >= _r.Stars) continue;
                var s = Ui.Icon(holder, Art.Star, size, Theme.Gold);
                Place(s.rectTransform, size, i == 1 ? 20 : -10);
                s.transform.localScale = new Vector3(0.001f, 0.001f, 1);
                int idx = i;
                float delay = 0.45f + 0.35f * idx;
                Fx.To(s, 0.45f, Ease.OutBack, k =>
                {
                    float sc = Mathf.LerpUnclamped(2.2f, 1f, k);
                    s.transform.localScale = new Vector3(sc, sc, 1);
                    s.transform.localRotation = Quaternion.Euler(0, 0, (1 - k) * -40);
                    var c = s.color; c.a = Mathf.Clamp01(k * 2); s.color = c;
                }, () =>
                {
                    Audio.Play($"star{idx + 1}");
                    Haptic.Light();
                    Fx.Pop(holder, 1.12f, 0.25f);
                    Particles.Emit(Burst.Stars, holder, new Vector2(0, idx == 1 ? 20 : -10), 10 + idx * 6, Theme.Gold, 1f + idx * 0.2f);
                    Juice.Impact(0.5f + idx * 0.3f, idx == 2 ? new Color(1f, 0.93f, 0.72f) : (Color?)null);
                    if (idx == 2) Fx.Confetti(App.Nav.Overlay, new Vector2(0, 300), 70, 1.1f);
                }, delay);
            }

            var pct = Ui.Label(v, "Desen %0", 48, Theme.Ink, TextAnchor.MiddleCenter, true, 64);
            int target = Mathf.RoundToInt((float)_r.PatternPercent * 100);
            Fx.Count(pct, 0, target, 1.0f, n => Loc.T($"Desen %{n}"), 0.3f);
            // Az farkla kaçan 3. yıldız: neyin eksik olduğunu söyle (yoksa %97 ile 2 yıldız haksız hissettiriyor)
            if (_r.Stars == 2 && !_r.IsDaily && target >= 85 && target < 100)
            {
                int miss = Mathf.Max(1, Mathf.RoundToInt((1f - (float)_r.PatternPercent) * L.Star3Cells));
                // Okunur boyutta ve nötr renkte (küçük kırmızı satır fark edilmiyordu)
                var hint = Ui.Box(v, "Star3Hint", Theme.Cream, 0, 64);
                Ui.Round(hint, 1f, Art.Pill);
                var ht = Ui.Label(hint.transform, Loc.T($"3. yıldıza {miss} hücre kaldı: her parça kendi renginin izine"), 34, Theme.Ink, TextAnchor.MiddleCenter, true);
                ((RectTransform)ht.transform).Stretch(20, 0, 20, 2);
                Ui.Fit(ht, 0.6f);
            }

            var card = Ui.Card(v, 14, 36, Theme.Cream);
            if (_r.IsDaily)
            {
                Ui.Label(card, _r.DailyCoins > 0 ? $"Günün deseni: +{_r.DailyCoins} coin ve damga" :
                    App.Meta.Daily.StampedToday(App.Profile) ? "Bugünün damgası zaten alındı." : "100 coin ve damga için 3★ gerekli.", 40);
            }
            else
            {
                var row = Ui.HStack(card, 40, 0, TextAnchor.MiddleCenter, 96);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                _coins = Reward(row, Art.Coin, "+0");
                _coinsShown = _r.Coins;
                CoinBreakdown(card);
                if (_r.Ilmek > 0)
                {
                    var il = Reward(row, Art.Ilmek, $"+{_r.Ilmek}");
                    Fx.PopIn(il.transform.parent, 0.4f, 1.6f);
                }
                // Sadeleştirme (12.12): küçük ödüller alt alta 5–6 satır yerine tek satırda, kısa etiketlerle
                var extras = new System.Collections.Generic.List<string>();
                // Kumbara 30. bölümde açılır: oyuncu daha görmediği bir şeyin "+20"sini okumasın (birikim sürer, açılınca sürpriz olur)
                if (_r.Piggy > 0 && HomeScreen.PiggyVisible(app)) extras.Add(Loc.T("Kumbara") + " +" + _r.Piggy);
                if (_r.RaceFlag) extras.Add(Loc.T("Yarış") + " +1 ★");
                if (_r.EventTokens > 0) extras.Add(Loc.T("Nar") + " +" + _r.EventTokens);
                if (_r.KapBooster != null) extras.Add(Loc.T("Güvercin") + ": " + GameScreen.BoosterName(_r.KapBooster.Value));
                if (_r.PerkIlmek > 0) extras.Add(Loc.T("Değirmen") + " +" + _r.PerkIlmek);
                if (extras.Count > 0) Ui.Fit(Ui.Label(card, string.Join("  ·  ", extras), 30, Theme.Ok, TextAnchor.MiddleCenter, true, 44), 0.6f);
                if (_r.IsReplay) Ui.Label(card, Loc.T("Tekrar: coin yarı"), 26, Theme.Muted);
                if (_r.PassLevelAfter > _r.PassLevelBefore && HomeScreen.PassVisible(app))
                {
                    var nb = Ui.Button(card, $"YENİ ÖDÜL · Sezon kartı seviye {_r.PassLevelAfter} ›", () => app.Nav.Show(new PassScreen()), Theme.Ok, Theme.OnAccent, 70, 30);
                    Fx.Pulse(nb.targetGraphic, Theme.Ok, Theme.WithAlpha(Theme.Gold, 0.9f), 1.2f);
                }
                Fx.PopIn(card, 0.4f, 0.5f);   // önce 1,0 sn: ekranın ortası uzun süre boş kalıyordu

                if (_r.UnlocksNext.HasValue)
                {
                    // Elinde zaten varsa (oda ödülü) "Yeni" denmez (17.12)
                    bool known = app.Meta.Wallet.BoosterCount(_r.UnlocksNext.Value) > 0;
                    Unlock(v, Art.Icon(_r.UnlocksNext.Value == Booster.Undo ? "undo" : _r.UnlocksNext.Value == Booster.Swap ? "swap" : "stitch"),
                        known ? $"{GameScreen.BoosterName(_r.UnlocksNext.Value)} hediyesi" : $"Yeni güçlendirici: {GameScreen.BoosterName(_r.UnlocksNext.Value)}",
                        FreeBoosterLine(app, known), null);
                }
                if (HouseCta(app) != 0) { }   // eve yönlendirme ana düğmede; ilerleme çubuğu tekrar gösterilmez
                else if (_r.Goal != null) GoalStrip(v, _r.Goal);
                else if (_r.TaskAffordable)
                {
                    var task = Home.NextTask(App.Profile);
                    if (task != null) Unlock(v, Art.Icon("home"), "Evde yeni görev yapılabilir!", task.Title, () => App.Nav.Show(new DecorScreen()));
                }
                JourneyUi.WinCard(v, App);   // Hatice teyzeden mektup (Kapadokya yolculuğu)
            }

            if (app.Score.On) ScoreCard(v);

            // Sıradaki ev/tezgâh işine tam 1 ilmek kaldıysa (17.12): "coin ×2" yerine "+1 ilmek" reklamı. Oyuncu o an en çok
            // bunu ister (iş hemen yapılır); ekranda tek reklam düğmesi kalır.
            var ig = _r.Goal;
            bool ilmekAd = !_r.IsDaily && !_r.IsReplay && ig != null && !ig.Affordable && ig.Cost - ig.Have == 1
                           && app.Ads.RewardedReady && app.RewardedOffer(RvPlacement.WinIlmek);
            if (ilmekAd)
            {
                Button ib = null;
                ib = Ui.Button(v, Loc.T("Reklam izle · +1 ilmek"), () =>
                    app.ShowRewarded(RvPlacement.WinIlmek, () =>
                    {
                        app.Meta.Wallet.AddIlmek(1);
                        app.Save();
                        app.Analytics.Track("win_ilmek_ad", ("level", L.Id), ("goal", ig.Kind));
                        Audio.Play("coin");
                        if (ib != null) ib.gameObject.SetActive(false);
                        bool loom = ig.Kind == "loom";
                        app.Nav.Toast(Loc.T("+1 ilmek! İş hazır."), 2.2f);
                        // İş artık yapılabilir: doğrudan eve/tezgâha (reklam izleyen oyuncu işi hemen bitirsin; araya başka reklam girmez)
                        if (loom) app.LeaveWin(L.Id, () => app.Nav.Show(new LoomScreen()), calm: true);
                        else app.LeaveWinToHouse(L.Id);
                    }), Theme.Panel, Theme.Gold, 104, 36);
                var iol = ib.gameObject.AddComponent<Outline>();
                iol.effectColor = Theme.WithAlpha(Theme.Gold, 0.85f);
                iol.effectDistance = new Vector2(3, -3);
                foreach (Transform c in ib.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
            }
            else if (!_r.IsDaily && _r.CanDoubleCoins && !_r.Doubled && app.Ads.RewardedReady && app.RewardedOffer(RvPlacement.WinDouble))
            {
                int mult = Mathf.Max(2, app.Config.WinAdMult);
                int adExtra = _r.Coins * (mult - 1);
                bool capped = app.Config.WinDoubleMax > 0 && adExtra > app.Config.WinDoubleMax;
                _double = Ui.Button(v, capped ? Loc.T($"Reklam izle · +{app.Config.WinDoubleMax} coin") : Loc.T($"Reklam izle · coin ×{mult}"), () =>
                    app.ShowRewarded(RvPlacement.WinDouble, () =>
                    {
                        if (App.Meta.DoubleWinCoins(_run))
                        {
                            App.Save();
                            Fx.Count(_coins, _coinsShown, _r.Coins + _r.DoubledExtra, 0.6f, n => $"+{n}");
                            Fx.Pop(_coins.transform.parent, 1.2f);
                            Audio.Play("coin");
                            _double.gameObject.SetActive(false);
                        }
                    }), Theme.Panel, Theme.Gold, 104, 36);
                // Reklam butonu ikincil: çerçeveli, ana "Bölüm N" butonuyla yarışmasın (12.12)
                var dol = _double.gameObject.AddComponent<Outline>();
                dol.effectColor = Theme.WithAlpha(Theme.Gold, 0.85f);
                dol.effectDistance = new Vector2(3, -3);
                foreach (Transform c in _double.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
                // 0.6.1: ikincil ama görünür (sönük çerçeve gözden kaçıyordu): yavaş altın parıltı
                app.Delay(1.6f, () => { if (_double != null) Fx.Pulse(_double.targetGraphic, Theme.Panel, Theme.WithAlpha(Theme.Gold, 0.35f), 1.6f); });
            }

            Ui.Spacer(v);
            if (_r.IsDaily)
            {
                Ui.Button(v, "Devam", () => App.Nav.Show(new DailyScreen()));
                return;
            }
            bool hasNext = app.Levels.Get(app.Profile.CurrentLevel) != null;
            int next = _r.IsReplay ? app.Profile.CurrentLevel : L.Id + 1;
            // Eve yumuşak yönlendirme (15.12): ilk ev ziyareti ya da sıradaki ev işine yetecek ilmek birikince ana düğme ev olur,
            // "Bölüm N" ikincil düğmeye iner. Aynı iş en fazla 2 kez önerilir; oyuncu isterse oyuna devam eder.
            int cta = HouseCta(app);
            if (cta != 0)
            {
                var g = _r.Goal;
                if (cta == 2) app.Profile.CoachSeen.Add(CtaKey(app, 1));
                else if (cta == 3) app.Profile.CoachSeen.Add(CtaKey(app, 2));
                app.Save();
                var say = Ui.Box(v, "NineSay", Theme.Cream, 0, 110);
                Ui.Round(say, 1f, Art.Pill);
                var face = Ui.Icon(say.transform, Art.NineFor("yeni"), 92);
                var frt = (RectTransform)face.transform;
                frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0, 0.5f); frt.anchoredPosition = new Vector2(14, 0);
                var st = Ui.Label(say.transform, cta == 1 ? Loc.T("Evim seni bekliyor! İlk ilmeklerinle bir köşesini onaralım mı?")
                    : Loc.T("İlmeklerin yetti! Hadi şunu yapalım: ") + Loc.T(g.Title), 32, Theme.Ink, TextAnchor.MiddleLeft, false);
                ((RectTransform)st.transform).Stretch(122, 6, 24, 6);
                Ui.Fit(st, 0.6f);
                Fx.PopIn(say.transform, 0.3f, 0f);
                var go = Ui.Button(v, cta == 1 ? Loc.T("Nine'nin evine git ▶") : Loc.T(g.Title) + " ›", () => app.LeaveWinToHouse(L.Id), Theme.Primary, Theme.OnAccent, 150, 52);
                Fx.PopIn(go.transform, 0.3f, 0f);   // ana düğme ilk andan itibaren yerinde (eskiden 0,9 sn sonra beliriyordu)
                App.Delay(1.8f, () => { if (go != null) Fx.Breathe(go.transform, 0.03f, 1.5f); });
                app.Analytics.Track("house_cta", ("level", L.Id), ("kind", cta == 1 ? "first" : "soft"));
            }
            if (app.Levels.Get(next) != null)
            {
                var play = Ui.Button(v, _r.IsReplay ? $"Bölüm {next}'e dön" : $"Bölüm {next} ▶", () => app.LeaveWin(L.Id, () => app.StartLevel(next)),
                    cta != 0 ? Theme.Panel : Theme.Primary, cta != 0 ? Theme.Ink : Theme.OnAccent, cta != 0 ? 120 : 150, cta != 0 ? 42 : 52);
                Fx.PopIn(play.transform, 0.3f, 0f);
                if (cta == 0) App.Delay(1.8f, () => { if (play != null) Fx.Breathe(play.transform, 0.03f, 1.5f); });
            }
            // "Tekrar oyna" yalnız kazanılacak yıldız varken (3 yıldızda tekrarın anlamı yok; ekranda bir düğme eksilir)
            var row2 = Ui.HStack(v, 16, 0, TextAnchor.MiddleCenter, 112);
            if (_r.Stars < 3) Ui.Button(row2, "Tekrar oyna", () => app.LeaveWin(L.Id, () => app.StartLevel(L.Id)), Theme.Panel, Theme.Ink, 112, 38);
            Ui.Button(row2, "Ana menü", () => app.LeaveWin(L.Id, app.GoHome), Theme.Panel, Theme.Ink, 112, 38);
            if (!hasNext && !_r.IsReplay) Ui.Label(v, "Yeni desenler yakında!", 32, Theme.Muted);
        }

        private static string FreeBoosterLine(App app, bool known)
        {
            int n = app.Config.Economy.FreeBoostersOnUnlock;
            if (n <= 0) return Loc.T("Sıradaki bölümde açılıyor!");
            if (n == 1) return known ? Loc.T("Sıradaki bölümde 1 tane daha!") : Loc.T("Sıradaki bölümde 1 tane hediye!");
            return known ? Loc.T($"Sıradaki bölümde {n} tane daha!") : Loc.T($"Sıradaki bölümde {n} tane hediye!");
        }

        /// <summary>
        /// Coin dökümü: her kalem (bölüm ödülü, zorluk, Bereket, Uzman, Kahvehane, hız görevi, peri bacaları) sırayla belirir ve
        /// toplam sayılarak artar (en çok ~2 sn; ekrana dokununca hemen tamamlanır). Kaçırılan Uzman bonusu soluk satırda
        /// gösterilir: oyuncu tarzın coin'i etkilediğini burada öğrenir.
        /// </summary>
        private void CoinBreakdown(Transform card)
        {
            var lines = new System.Collections.Generic.List<(string label, int coins, bool faded)>();
            int baseC = _r.BaseCoins > 0 ? _r.BaseCoins : _r.Coins;
            lines.Add((_r.IsReplay ? Loc.T($"Bölüm ödülü ({_r.Stars}★, tekrar)") : Loc.T($"Bölüm ödülü ({_r.Stars}★)"), baseC, false));
            if (_r.TierBonusCoins > 0) lines.Add((Loc.T($"{TierName(L.Tier)} bölüm bonusu"), _r.TierBonusCoins, false));
            if (_r.BereketCoins > 0) lines.Add((Loc.T("Bereket motifi"), _r.BereketCoins, false));
            if (_r.MasterCoins > 0) lines.Add((Loc.T("Uzman bonusu (%25)"), _r.MasterCoins, false));
            if (_r.PerkCoins > 0) lines.Add((Loc.T("Kahvehane"), _r.PerkCoins, false));
            if (_r.ChallengeCoins > 0) lines.Add((Loc.T("Hız görevi"), _r.ChallengeCoins, false));
            if (_r.TimeCoins > 0) lines.Add((Loc.T("Süre bonusu"), _r.TimeCoins, false));
            if (_r.GoldCoins > 0) lines.Add((Loc.T($"Altın ilmek ×{_r.GoldMatched}"), _r.GoldCoins, false));
            if (_r.KapCoins > 0) lines.Add((Loc.T("Peri bacaları"), _r.KapCoins, false));
            // "Uzman tarzında +%25 olurdu" satırı kaldırıldı (17.12): yeni oyuncuyu her bölüm sonunda zor tarza özendiriyordu.
            if (_r.CappedCoins > 0) lines.Add((Loc.T("Bölüm üst sınırı"), -_r.CappedCoins, true));

            var box = Ui.VStack(card, 4, 0, TextAnchor.MiddleCenter);
            var rows = new System.Collections.Generic.List<Transform>();
            foreach (var (label, c, faded) in lines)
            {
                var row = Ui.HStack(box, 12, 0, TextAnchor.MiddleCenter, 46);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                var col = faded ? Theme.WithAlpha(Theme.Muted, 0.7f) : Theme.Ink;
                var l = Ui.Label(row, label, 30, col, TextAnchor.MiddleLeft, false, 44);
                Ui.Size(l.gameObject, 520, 44, 0);
                var v = Ui.Label(row, faded && c > 0 ? $"(+{c})" : c < 0 ? $"{c}" : $"+{c}", 32, faded ? col : Theme.Primary, TextAnchor.MiddleRight, true, 44);
                Ui.Size(v.gameObject, 160, 44, 0);
                // Satır yerini baştan tutar, yalnız görünmez başlar: eskiden satırlar belirdikçe kart uzuyor, alttaki
                // düğmeler kayıyordu (oyuncu "Bölüm N"e basarken düğme yer değiştiriyordu).
                row.gameObject.AddComponent<CanvasGroup>().alpha = 0;
                rows.Add(row);
            }
            // Kalemler sırayla: her biri ~0,22 sn; toplam sayaç kalemlerle birlikte artar (en çok 2 sn)
            float step = Mathf.Min(0.28f, 1.6f / Mathf.Max(1, rows.Count));
            int shown = 0;
            bool done = false;
            System.Action finish = null;
            finish = () =>
            {
                if (done) return;
                done = true;
                foreach (var r in rows) if (r != null) { var g = r.GetComponent<CanvasGroup>(); if (g != null) g.alpha = 1; }
                if (_coins != null) _coins.text = $"+{_r.Coins}";
            };
            for (int i = 0; i < rows.Count; i++)
            {
                int k = i;
                App.Delay(0.9f + step * k, () =>
                {
                    if (done || rows[k] == null) return;
                    var g = rows[k].GetComponent<CanvasGroup>();
                    if (g != null) g.alpha = 1;
                    Fx.PopIn(rows[k], 0.25f, 0f);
                    var (_, c, faded) = lines[k];
                    if (!faded && c > 0)
                    {
                        int from = shown;
                        shown = Math.Min(_r.Coins, shown + c);
                        Fx.Count(_coins, from, shown, step * 0.9f, n => $"+{n}", 0f, n => { if (n % 5 == 0) Audio.Play("coin", 0.25f); });
                    }
                    if (k == rows.Count - 1) App.Delay(step, finish);
                });
            }
            if (rows.Count == 0) finish();
            // Dokununca atla
            var skip = card.gameObject.GetComponent<Button>() ?? card.gameObject.AddComponent<Button>();
            skip.onClick.AddListener(() => finish());
        }

        private static string TierName(LevelTier t) =>
            t == LevelTier.Ultra ? Loc.T("Ultra Zor") : t == LevelTier.Extreme ? Loc.T("Ekstra Zor") : t == LevelTier.Boss ? Loc.T("Zorlu") : t == LevelTier.Hard ? Loc.T("Zor") : "";

        private string CtaKey(App app, int n) => "house_cta_" + (Home.NextTask(app.Profile)?.Id ?? "x") + "_" + n;

        /// <summary>0: yönlendirme yok · 1: ilk ev ziyareti · 2/3: sıradaki ev işi için 1./2. yumuşak öneri.</summary>
        private int _cta = -1;
        private int HouseCta(App app)
        {
            if (_cta >= 0) return _cta;
            _cta = 0;
            var p = app.Profile;
            var g = _r.Goal;
            if (_r.IsDaily || _r.IsReplay || g == null || g.Kind != "task" || !g.Affordable || Coach.Suppress) return 0;
            if (StoryBeats.Due(p, L.Id)) return 0;   // hikâye anıyla aynı ekranda değil
            if (!p.CoachSeen.Contains("first_home"))
            {
                if (L.Id <= 15) return _cta = L.Id >= 2 ? 1 : 0;
                p.CoachSeen.Add("first_home");   // eski oyuncu: evi zaten biliyor, "ilk ziyaret" yerine yumuşak öneri
            }
            if (!app.Config.WinHouseSoftCta) return 0;   // 0.6.1: tek ana düğme; "ilmeklerin yetti" ana ekranda ve hedef çubuğunda
            if (!p.CoachSeen.Contains(CtaKey(app, 1))) return _cta = 2;
            if (!p.CoachSeen.Contains(CtaKey(app, 2))) return _cta = 3;
            return 0;
        }

        /// <summary>
        /// Sıradaki ilmek hedefi: "Fırını yak · 7/9 ilmek" çubuğu. Hedefe ulaşıldıysa dokununca ev/köy ya da tezgâh açılır.
        /// Her bölüm sonunda hedefe ne kadar yaklaştığı görünür (ilmek kazanma motivasyonu).
        /// </summary>
        private void GoalStrip(Transform v, SpendGoal g)
        {
            var app = App;
            var row = Ui.HStack(v, 16, 0, TextAnchor.MiddleLeft, 142, "GoalStrip");
            var hg = row.GetComponent<HorizontalLayoutGroup>();
            hg.childForceExpandWidth = false;
            hg.padding = new RectOffset(24, 24, 12, 12);
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = Theme.Panel;
            Ui.Round(bg, 1f, Art.Pill);
            Ui.Icon(row, g.Kind == "loom" ? Art.Ilmek : Art.Icon("home"), 72, Theme.Primary);
            var col = Ui.VStack(row, 2, 0, TextAnchor.MiddleLeft);
            Ui.Size(col.gameObject, 640, 118, 0);
            string place = g.Kind == "loom" ? Loc.T("Kilim Tezgâhı") : Loc.T(g.Place);
            string what = g.Kind == "loom" ? Loc.T("Sıradaki dokuma aşaması") : Loc.T(g.Title);
            var t1 = Ui.Label(col, place + " · " + what, 30, Theme.Ink, TextAnchor.MiddleLeft, true, 46);
            Ui.Fit(t1, 0.6f);
            var set = Ui.Bar(col, 22, Theme.Primary, Theme.Locked);
            var t2 = Ui.Label(col, g.Affordable ? Loc.T("Hazır! Hemen yap ›") : (g.Cost - g.Have == 1 ? Loc.T("1 ilmek kaldı!") : Loc.T($"{g.Cost - g.Have} ilmek kaldı ({g.Have}/{g.Cost})")), 28, g.Affordable ? Theme.Primary : Theme.Muted, TextAnchor.MiddleLeft, true, 44);
            app.Delay(1.5f, () => set(g.Progress));
            if (g.Affordable)
            {
                var b = row.gameObject.AddComponent<Button>();
                b.targetGraphic = bg;
                row.gameObject.AddComponent<PressFx>();
                b.onClick.AddListener(() => { Audio.Click(); app.LeaveWin(L.Id, () => app.Nav.Show(g.Kind == "loom" ? (UiScreen)new LoomScreen() : new DecorScreen())); });
                App.Delay(1.8f, () => { if (row != null) Fx.Breathe(row, 0.02f, 1.6f); });
            }
            Fx.PopIn(row, 0.4f, 1.2f);
        }

        // ---------------------------------------------------------- Usta Puanı
        private Text _scoreGain, _scoreRank;
        private bool _scoreDone;
        private float _scoreWait;

        /// <summary>Kazanma ekranında Usta Puanı: "+340" sayar, sunucu cevabı gelince sıra akar (1.034. › 987.).</summary>
        private void ScoreCard(Transform v)
        {
            var row = Ui.HStack(v, 16, 0, TextAnchor.MiddleCenter, 120, "ScoreCard");
            var hg = row.GetComponent<HorizontalLayoutGroup>();
            hg.childForceExpandWidth = false;
            hg.padding = new RectOffset(26, 26, 10, 10);
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = Theme.NavyDeep;
            Ui.Round(bg, 1f, Art.Pill);
            Ui.Icon(row, Art.Star, 76, Theme.Gold);
            var col = Ui.VStack(row, 0, 0, TextAnchor.MiddleLeft);
            Ui.Size(col.gameObject, 620, 104, 0);
            int est = App.Score.LastEstimate;
            _scoreGain = Ui.Label(col, Loc.T("Usta Puanı +0"), 40, Theme.Gold, TextAnchor.MiddleLeft, true, 50);
            Fx.Count(_scoreGain, 0, est, 0.8f, n => Loc.T($"Usta Puanı +{n}"), 1.4f);
            _scoreRank = Ui.Label(col, App.Score.Pending ? Loc.T("Sıran hesaplanıyor…") : ScoreService.RankLine(App.Score.Summary), 30, Color.white, TextAnchor.MiddleLeft, false, 42);
            Ui.Fit(_scoreRank, 0.6f);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            row.gameObject.AddComponent<PressFx>();
            b.onClick.AddListener(() => { Audio.Click(); App.LeaveWin(L.Id, () => App.Nav.Show(new LeaderboardScreen())); });
            Fx.PopIn(row, 0.4f, 1.3f);
        }

        public override void Tick()
        {
            base.Tick();
            if (_scoreDone || _scoreRank == null) return;
            var res = App.Score.LastResult;
            if (res == null)
            {
                _scoreWait += Tm.Dt;
                if (!App.Score.Pending || _scoreWait > 8f) { _scoreDone = true; _scoreRank.text = ScoreService.RankLine(App.Score.Summary); }
                return;
            }
            _scoreDone = true;
            // Gerçek kazanç (tekrar oynamada yalnız fark sayılır)
            int shown = App.Score.LastEstimate;
            if (res.Gained != shown) Fx.Count(_scoreGain, shown, res.Gained, 0.5f, n => Loc.T($"Usta Puanı +{n}"));
            var wb = res.WeekBoard;
            if (wb != null && wb.Rank > 0)
            {
                // 0.6.0: haftalık sıralama (rakiplerle dolu tablo): yükseldiyse sayarak akar, geçtiğin oyuncunun adı uçar
                if (res.PrevWeekRank > wb.Rank)
                {
                    int up = res.PrevWeekRank - wb.Rank;
                    Fx.Count(_scoreRank, res.PrevWeekRank, wb.Rank, 1.2f, n => Loc.T($"Bu hafta {Fmt.N(n)}. sıradasın"), 0.2f);
                    string who = res.Passed.Count > 0 ? res.Passed[0] : null;
                    App.Delay(1.5f, () =>
                    {
                        if (_scoreRank == null) return;
                        Fx.FloatText((RectTransform)_scoreRank.transform.parent.parent, new Vector2(0, 90),
                            who != null ? Loc.T($"{who} adlı oyuncuyu geçtin!") : Loc.T($"{Fmt.N(up)} sıra yükseldin!"), Theme.Gold, 44);
                        Audio.Play("star3", 0.6f);
                        Haptic.Light();
                    });
                    // Mutlu an: sıralamada yükseldi (kutlama bitince; kurallar ReviewPolicy'de)
                    StoreReview.TryAsk(App, "rank", 3.4f);
                }
                else _scoreRank.text = Loc.T($"Bu hafta {Fmt.N(wb.Rank)}. sıradasın");
                if (wb.NextGap > 0 && !string.IsNullOrEmpty(wb.NextNick))
                    App.Delay(2.9f, () => { if (_scoreRank != null) _scoreRank.text = Loc.T($"{wb.NextNick} adlı oyuncuya {Fmt.N(wb.NextGap)} puan"); });
                return;
            }
            if (res.ShowRank && res.PrevRank > res.Rank)
            {
                // Sıra akışı: eski sıradan yeni sıraya sayar, yükselişi kutlar
                int up = res.PrevRank - res.Rank;
                Fx.Count(_scoreRank, res.PrevRank, res.Rank, 1.2f, n => Loc.T($"{Fmt.N(res.Players)} oyuncu arasında {Fmt.N(n)}."), 0.2f);
                App.Delay(1.5f, () =>
                {
                    if (_scoreRank == null) return;
                    Fx.FloatText((RectTransform)_scoreRank.transform.parent.parent, new Vector2(0, 90), Loc.T($"{Fmt.N(up)} sıra yükseldin!"), Theme.Gold, 44);
                    Audio.Play("star3", 0.6f);
                    Haptic.Light();
                });
            }
            else
            {
                _scoreRank.text = ScoreService.RankLine(res);
                if (res.NextGap > 0) App.Delay(1.6f, () => { if (_scoreRank != null) _scoreRank.text = Loc.T($"Bir üstündeki oyuncuya {Fmt.N(res.NextGap)} puan"); });
            }
        }

        private static void Place(RectTransform rt, float size, float y)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(0, y);
        }

        private static Text Reward(Transform row, Sprite icon, string text)
        {
            var g = Ui.HStack(row, 12, 0, TextAnchor.MiddleCenter, 96);
            g.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            Ui.Icon(g, icon, 80);
            var t = Ui.Label(g, text, 60, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(t.gameObject, 200, 96, 0);
            return t;
        }

        /// <summary>"Açıldı" kartı: simge + başlık + alt metin; isteğe bağlı dokunma eylemi.</summary>
        private void Unlock(Transform parent, Sprite icon, string title, string sub, Action tap)
        {
            var row = Ui.HStack(parent, 20, 24, TextAnchor.MiddleLeft, 150);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = Theme.WithAlpha(Theme.Gold, 0.28f);
            Ui.Round(bg, 1.2f);
            Ui.Icon(row, icon, 100, Theme.Primary);
            var txt = Ui.VStack(row, 2, 0, TextAnchor.MiddleLeft);
            Ui.Size(txt.gameObject, -1, 110, 1);
            Ui.Label(txt, title, 38, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Label(txt, sub, 30, Theme.Muted, TextAnchor.MiddleLeft);
            if (tap != null)
            {
                var b = row.gameObject.AddComponent<Button>();
                b.targetGraphic = bg;
                row.gameObject.AddComponent<PressFx>();
                b.onClick.AddListener(() => { Audio.Click(); App.LeaveWin(L.Id, tap); });
                Ui.Label(row, "›", 64, Theme.Ink, TextAnchor.MiddleCenter, true);
            }
            Fx.PopIn(row, 0.4f, 2.0f);
        }

        public override bool OnBack() { if (!_r.IsDaily) App.LeaveWin(L.Id, App.GoHome); else App.GoHome(); return true; }
    }

    /// <summary>
    /// 4 + 10 · Tezgâh doldu. Önce kurtarma (elindeki güçlendiricilerle, internet gerekmez), sonra devam merdiveni
    /// (Spec 2 §3: coin / satın alma / ödüllü reklam), en altta her zaman Yeniden başla ve Ana menü.
    /// Çevrimdışıyken reklam seçeneği gösterilmez; isteğe bağlı bölümler hata verse bile çıkış butonları kurulur.
    /// </summary>
    public static class FailFlow
    {
        public static void Show(LevelRun run, GameScreen game)
        {
            var app = App.I;
            var s = run.Session;
            if (s.State != SessionState.Failed) return;
            var ladder = run.Ladder;
            var wallet = app.Meta.Wallet;
            var cfg = app.Config.Economy;
            int price = ladder.CurrentPrice;
            int step = ladder.ContinuesTaken + 1;
            app.Analytics.Track("continue_offer", ("level", run.Level.Id), ("step", step), ("price", price));

            var card = app.Nav.Modal();
            card.GetComponent<VerticalLayoutGroup>().spacing = 20;
            // Nine teselli eder (15.12): kayıp anı suçlayıcı değil, sıcak; ardından kurtarma seçenekleri
            var icon = Ui.Icon(card, Art.NineFor("dikkat") ?? Art.Icon("stuck"), 124);
            Fx.PopIn(icon.transform, 0.4f, 0.05f);
            Ui.Label(card, s.PatternShort ? "Desen tutmadı" : "Az kaldı!", 60, Theme.Ink, TextAnchor.MiddleCenter, true);
            string[] comfort = { "Üzülme, en güzel kilimler de sökülüp yeniden dokunur.", "Az kaldı evladım, bir ilmek daha!", "Acele yok. Bir nefes al, birlikte bakalım." };
            Ui.Label(card, Loc.T(comfort[(run.Level.Id + ladder.ContinuesTaken) % comfort.Length]), 34, Theme.Primary, TextAnchor.MiddleCenter, true);
            if (ladder.IsLastChance) Ui.Label(card, "Son şans", 36, Theme.Primary, TextAnchor.MiddleCenter, true);
            int holes = s.Board.PlayableCells - s.Board.FilledCount;
            if (s.PatternShort)
            {
                int pctNow = (int)Math.Round(s.PatternPercent * 100), need = (int)Math.Ceiling(100.0 * s.MinMatchToWin / Math.Max(1, s.Board.PlayableCells));
                Ui.Label(card, Loc.T($"Tahta doldu ama desen %{pctNow}. Geçmek için en az %{need} gerekli. Hatalı hamleleri geri alıp düzeltebilirsin."), 36, Theme.Muted);
            }
            else Ui.Label(card, s.RemainingPieces > 0
                ? $"Kalan {s.RemainingPieces} parça şimdilik sığmıyor. Bir hamle geri alıp sürdürebilirsin."
                : $"Parçalar bitti, {holes} boş hücre kaldı. Bir hamle geri alıp sürdürebilirsin.", 36, Theme.Muted);

            void Close() => app.Nav.Close(card);

            // ---------------------------------------------------------------------------------------------------------
            // 0.6.1 (21.12 video analizi): kart 8 seçenekten 3'e indi. Eskiden en büyük altın düğme bedava "Geri Al" idi,
            // para teklifi en üstte sönük kalıyordu; oyuncu her seferinde bedavayı seçti. Artık (öğrenme bölümleri hariç):
            //   1) Ana düğme: coin yetiyorsa "Devam · ● 300", yetmiyorsa büyük Nine'nin hediyesi kartı ya da paketle devam
            //   2) Reklamla devam (ikincil, parlak çerçeve)
            //   3) Baştan dene / Ana menü
            // Elindeki güçlendiriciler küçük bir satırda kalır (kazanılmış hak elden alınmaz, ama öne de çıkarılmaz).
            // ---------------------------------------------------------------------------------------------------------
            var pr = app.Profile;
            bool early = run.Level.Id <= 10;
            bool gold = false;
            string primaryKind = "";
            Button Main(string label, Action tap)
            {
                gold = true;
                var b = Ui.Button(card, label, tap, Theme.Gold, Theme.OnAccent, 128, 44);
                app.Delay(0.9f, () => { if (b != null) Fx.Breathe(b.transform, 0.03f, 1.4f); });
                return b;
            }
            Button Side(string label, Action tap, float h = 104, int font = 38) => Ui.Button(card, label, tap, Theme.Neutral, Theme.Ink, h, font);
            void Note(string text) => Ui.Fit(Ui.Label(card, text, 30, Theme.Muted, TextAnchor.MiddleCenter, false, 44), 0.75f);
            void Choice(string kind) => app.Analytics.Track("fail_choice", ("level", run.Level.Id), ("choice", kind), ("coins", wallet.Coins), ("step", step));

            BoosterService boosters = null;
            try { boosters = new BoosterService(wallet, cfg); } catch (Exception e) { Debug.LogWarning(e); }

            if (early)
            {
                // Öğrenme bölümleri: bedava kurtarma öne (elindeki Geri Al ya da ücretsiz Nine), ücretli devam yok.
                try
                {
                    if (boosters != null && wallet.BoosterCount(Booster.Undo) > 0 && Applicable(s, boosters, Booster.Undo))
                    {
                        Main(Loc.T(GameScreen.BoosterName(Booster.Undo)) + " · " + Loc.T($"{wallet.BoosterCount(Booster.Undo)} hakkın var"), () => { Choice("undo"); Close(); game.Rescue(Booster.Undo); });
                        primaryKind = "undo";
                    }
                }
                catch (Exception e) { Debug.LogWarning(e); }
                if (s.HistoryCount > 0)
                {
                    int gc = game.GuideCost;
                    string gl2 = gc == 0 ? Loc.T("Nine yol göstersin · ücretsiz") : Loc.T($"Nine yol göstersin · ● {gc}");
                    void Guide() { Choice("guide"); Close(); game.OfferGuide(() => Show(run, game), game.Resume); }
                    if (!gold && gc == 0) { Main(gl2, Guide); primaryKind = "guide"; }
                    else Side(gl2, Guide);
                    Note("Hatalı hamleleri geri alır, sonuna kadar yol gösterir.");
                }
            }
            else
            try
            {
                // İlk gerçek kayıp: başlangıç paketi 48 saatlik sayacı burada başlar (bir kez).
                if (app.Config.StarterOnFirstFail && app.Meta.Starter.OnNeed(pr))
                {
                    app.Save();
                    app.Analytics.Track("starter_offer_start", ("why", "first_fail"), ("level", run.Level.Id));
                }
                void Done(string how)
                {
                    app.Analytics.Track("continue_result", ("level", run.Level.Id), ("step", step), ("price", price), ("result", how));
                    app.Save();
                    Close();
                    game.Resume();
                    game.GuideAfterContinue();
                }
                string pack = "<size=28>" + Loc.T("+2 Yama ve +1 Değiştir") + "</size>";
                bool adPossible = app.Config.ContinueAdEnabled && ladder.CanUseAd && app.RewardedAllowed(RvPlacement.Continue);
                bool adShown = adPossible && app.Ads.RewardedReady && app.RewardedOffer(RvPlacement.Continue);
                void Ad() { Choice("ad"); app.ShowRewarded(RvPlacement.Continue, () => { if (ladder.ContinueWithRewardedAd(wallet, run.Session)) Done("ad"); }); }

                if (wallet.Coins >= price)
                {
                    var mb = Main(Loc.T($"Devam · ● {Fmt.N(price)}") + "\n" + pack, () => { Choice("coin"); if (ladder.TryContinueWithCoins(wallet, run.Session)) Done("coin"); });
                    Ui.Size(mb.gameObject, -1, 140);
                    primaryKind = "coin";
                }
                else
                {
                    string starterPrice = app.Iap.LocalizedPrice(Skus.Starter);
                    if (!pr.StarterBought && app.Meta.Starter.IsVisible(pr) && !string.IsNullOrEmpty(starterPrice))
                    {
                        StarterCard(app, card, run.Level.Id, starterPrice, () => { Choice("starter"); app.Buy(Skus.Starter, "fail_offer", () => { Close(); app.Nav.Toast(Loc.T("Nine'nin hediyesi geldi! Güçlendiricilerle devam et.")); Show(run, game); }); });
                        gold = true; primaryKind = "starter";
                    }
                    else
                    {
                        string sku = Skus.SmallestPackCovering(price - wallet.Coins);
                        var mb = Main(Loc.T($"Devam · {app.Iap.LocalizedPrice(sku)}") + "\n" + pack, () =>
                        {
                            Choice("iap");
                            app.Buy(sku, "continue", () => { if (ladder.TryContinueWithCoins(wallet, run.Session)) Done("iap"); });
                        });
                        Ui.Size(mb.gameObject, -1, 140);
                        Note(Loc.T($"Coin {Fmt.N(wallet.Coins)} / {Fmt.N(price)} · {Fmt.N(Skus.CoinsOf(sku))} coin paketi alınır, {Fmt.N(price)} harcanır"));
                        primaryKind = "iap";
                    }
                }
                if (adShown)
                {
                    var ab = Ui.Button(card, Loc.T("Reklam izle · ücretsiz devam"), Ad, Theme.Panel, Theme.Gold, 108, 38);
                    var aol = ab.gameObject.AddComponent<Outline>();
                    aol.effectColor = Theme.WithAlpha(Theme.Gold, 0.9f);
                    aol.effectDistance = new Vector2(3, -3);
                    Fx.Pulse(ab.targetGraphic, Theme.Panel, Theme.WithAlpha(Theme.Gold, 0.35f), 1.6f);
                }
                else if (adPossible && !app.Backend.Online) Note("İnternet yok: reklamla devam şu an kullanılamıyor.");
            }
            catch (Exception e) { Debug.LogWarning(e); }

            // Elindekiler: kazanılmış güçlendiriciler küçük satırda (yalnız işe yarayanlar; coin'le alınanlar burada yok)
            if (!early)
            try
            {
                var rescue = Ui.HStack(card, 14, 0, TextAnchor.MiddleCenter, 84, "Rescue");
                int shown = 0;
                foreach (Booster b in new[] { Booster.Undo, Booster.SingleStitch, Booster.Swap })
                {
                    if (wallet.BoosterCount(b) <= 0 || boosters == null || !Applicable(s, boosters, b)) continue;
                    var bb = b;
                    Ui.Button(rescue, Loc.T(GameScreen.BoosterName(b)) + $" ×{wallet.BoosterCount(b)}", () => { Choice("owned_" + bb); Close(); game.Rescue(bb); }, Theme.Neutral, Theme.Ink, 84, 30);
                    shown++;
                }
                if (shown == 0) UnityEngine.Object.Destroy(rescue.gameObject);
            }
            catch (Exception e) { Debug.LogWarning(e); }

            app.Analytics.Track("fail_shown", ("level", run.Level.Id), ("primary", primaryKind), ("coins", wallet.Coins), ("step", step),
                ("undo", wallet.BoosterCount(Booster.Undo)), ("swap", wallet.BoosterCount(Booster.Swap)), ("stitch", wallet.BoosterCount(Booster.SingleStitch)),
                ("ilmek", wallet.Ilmek), ("lives", app.Meta.Lives.Count));

            // 5) Her zaman: baştan dene ve ana menü (etik kural: eşit boy, her durumda görünür; ikisi de sakin renkte).
            bool lifeCost = !app.Meta.LossIsFree(run, false);
            var exits = Ui.HStack(card, 16, 0, TextAnchor.MiddleCenter, 108);
            Ui.Button(exits, lifeCost ? "Baştan dene · 1 can" : "Baştan dene", () =>
            {
                app.Analytics.Track("fail_choice", ("level", run.Level.Id), ("choice", "restart"), ("coins", wallet.Coins), ("step", step));
                Close();
                if (early) { app.GiveUp(run, "fail"); app.Save(); app.StartLevel(run.Level.Id); }
                else GiveUpConfirm(run, game, restart: true);
            }, Theme.Neutral, Theme.Ink, 108, 36);
            Ui.Button(exits, "Ana menü", () => { app.Analytics.Track("fail_choice", ("level", run.Level.Id), ("choice", "home"), ("coins", wallet.Coins), ("step", step)); Close(); GiveUpConfirm(run, game, restart: false); }, Theme.Neutral, Theme.Ink, 108, 36);
        }

        /// <summary>Nine'nin hediyesi: görsel kart (içerik ikonları, fiyat, sayaç). Ana teklif; sönük bir satır değil.</summary>
        internal static void StarterCard(App app, Transform parent, int level, string price, Action buy)
        {
            var left = app.Meta.Starter.Remaining(app.Profile);
            var box = Ui.Card(parent, 10, 24, Theme.Cream);
            var ol = box.gameObject.AddComponent<Outline>();
            ol.effectColor = Theme.WithAlpha(Theme.Gold, 0.95f);
            ol.effectDistance = new Vector2(4, -4);
            Ui.Label(box, Loc.T("Nine'nin hediyesi"), 44, Theme.Primary, TextAnchor.MiddleCenter, true);
            var row = Ui.HStack(box, 26, 0, TextAnchor.MiddleCenter, 92);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            void Item(Sprite icon, string text)
            {
                var it = Ui.HStack(row, 8, 0, TextAnchor.MiddleCenter, 92);
                it.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                Ui.Icon(it, icon, 64);
                Ui.Label(it, text, 36, Theme.Ink, TextAnchor.MiddleLeft, true);
            }
            Item(Art.Coin, "2.000");
            Item(Art.Icon("undo"), "×3");
            Item(Art.Icon("swap"), "×3");
            Item(Art.Icon("stitch"), "×3");
            Ui.Label(box, Loc.T("24 saat reklamsız · tek seferlik teklif") + $" · {(int)left.TotalHours}:{left.Minutes:00}", 28, Theme.Muted, TextAnchor.MiddleCenter);
            var b = Ui.Button(box, Loc.T("Al ve devam et") + " · " + price, buy, Theme.Gold, Theme.OnAccent, 120, 42);
            app.Delay(0.9f, () => { if (b != null) Fx.Breathe(b.transform, 0.03f, 1.4f); });
            Fx.PopIn(box, 0.4f, 0.2f);
            app.Analytics.Track("starter_offer_shown", ("where", "fail"), ("level", level));
        }

        private static bool Applicable(GameSession s, BoosterService boosters, Booster b) =>
            b == Booster.Swap ? !s.Board.IsFull && s.RemainingInQueue > 0 && FirstSlot(s) >= 0 : boosters.IsApplicable(s, b);

        private static int FirstSlot(GameSession s)
        {
            for (int i = 0; i < GameSession.TraySlots; i++) if (s.Tray[i] != null) return i;
            return -1;
        }

        /// <summary>10.3 "Bölümü bırak?" — ardışık 3. kayıpta ücretsiz 1 Geri Al hediyesi.</summary>
        private static void GiveUpConfirm(LevelRun run, GameScreen game, bool restart)
        {
            var app = App.I;
            bool gift = app.Meta.WillGiftUndoOnGiveUp(run);
            app.Nav.Confirm(restart ? "Bölümü yeniden başlat?" : "Ana menüye dön?", Loc.T(gift ? "Zor bir bölüm! Sana 1 Geri Al hediye ediyoruz." : "Bu denemedeki ilerleme kaybolur.") + (app.Config.RestartCostsLife && !app.Meta.Lives.Unlimited ? " " + Loc.T("1 can harcanır.") : ""),
                restart ? "Yeniden başlat" : "Ana menü", () =>
                {
                    app.GiveUp(run, restart ? "restart" : "quit");
                    app.Analytics.Track("continue_result", ("level", run.Level.Id), ("step", run.Ladder.ContinuesTaken + 1), ("price", run.Ladder.CurrentPrice), ("result", "giveup"));
                    app.Save();
                    if (restart) app.StartLevel(run.Level.Id);
                    else app.GoHome();
                },
                "Geri dön", () => Show(run, game));
        }
    }

    /// <summary>Coin yetmediğinde küçük paket seçici (oyundan çıkmadan).</summary>
    public static class CoinPacks
    {
        public static void Show(App app, int missing, Action after)
        {
            // Coin yetmedi: ekonominin nerede sıkıştığını gösteren ana sinyal
            app.Analytics.Track("coin_short", ("missing", missing), ("coins", app.Meta.Wallet.Coins), ("level", app.Profile.CurrentLevel),
                ("screen", app.Nav.Current != null ? app.Nav.Current.GetType().Name : ""));
            var pr = app.Profile;
            var cfg = app.Config;
            // Başlangıç paketi ihtiyaç anında açılır (17.12): eskiden yalnız 8. bölüm kazanılınca başlıyordu; 8. bölümde takılıp
            // coin'i biten oyuncuya en uygun paket hiç görünmüyor, en ucuz seçenek 49,99 TL oluyordu.
            if (app.Meta.Starter.OnNeed(pr)) { app.Save(); app.Analytics.Track("starter_offer_start", ("why", "coin_short"), ("level", pr.CurrentLevel)); }
            var card = app.Nav.Modal(dimTapCloses: true);
            card.GetComponent<VerticalLayoutGroup>().spacing = 20;
            Ui.Icon(card, Art.Coin, 104);
            Ui.Label(card, "Coin yetmiyor", 56, Theme.Ink, TextAnchor.MiddleCenter, true);
            if (missing > 0) Ui.Label(card, $"{Fmt.N(missing)} coin daha gerekli.", 36, Theme.Muted);

            // 1) Küçük eksik: reklamla kapat (ücretsiz, günde 3). Kayıp anında 42 coin için para istemek oyuncuyu kaçırıyordu.
            int adCoins = Skus.CoinShortAdReward(missing, cfg.CoinShortAdStep, cfg.CoinShortAdMax);
            if (adCoins > 0 && app.Ads.RewardedReady && app.RewardedOffer(RvPlacement.CoinShort))
            {
                var ab = Ui.Button(card, Loc.T($"Reklam izle · +{adCoins} coin"), () =>
                    app.ShowRewarded(RvPlacement.CoinShort, () =>
                    {
                        app.Meta.Wallet.AddCoins(adCoins);
                        app.Save();
                        app.Analytics.Track("coin_short_ad", ("coins", adCoins), ("missing", missing), ("level", pr.CurrentLevel));
                        app.Nav.Close(card);
                        Audio.Play("coin");
                        app.Nav.Toast(Loc.T($"+{adCoins} coin eklendi"), 2f);
                        after?.Invoke();
                    }), Theme.Gold, Theme.OnAccent, 124, 44);
                app.Delay(0.9f, () => { if (ab != null) Fx.Breathe(ab.transform, 0.03f, 1.4f); });
                Ui.Fit(Ui.Label(card, "Ücretsiz. Eksiğin kapanır, kaldığın yerden devam edersin.", 30, Theme.Muted, TextAnchor.MiddleCenter, false, 44), 0.75f);
            }

            // 2) Nine'nin hediyesi (başlangıç paketi): en çok değer, bir kez alınır, süreli
            string sp = app.Iap.LocalizedPrice(Skus.Starter);
            if (!pr.StarterBought && app.Meta.Starter.IsVisible(pr) && !string.IsNullOrEmpty(sp))
            {
                var left = app.Meta.Starter.Remaining(pr);
                var gift = Ui.Button(card, "", () => { app.Nav.Close(card); app.Buy(Skus.Starter, "coin_short", after); }, Theme.Cream, Theme.Ink, 124, 30);
                Ui.ButtonLabel(gift).text = Loc.T("Nine'nin hediyesi") + " · " + sp + "\n<size=26>" +
                    Loc.T("2.000 coin + 3'er güçlendirici · bitişe") + $" {(int)left.TotalHours}:{left.Minutes:00}</size>";
                var gol = gift.gameObject.AddComponent<Outline>();
                gol.effectColor = Theme.WithAlpha(Theme.Gold, 0.85f);
                gol.effectDistance = new Vector2(3, -3);
                app.Analytics.Track("starter_offer_shown", ("where", "coin_short"), ("level", pr.CurrentLevel));
            }

            // 3) Coin paketleri: eksiği kapatan en küçükten başlayarak en çok 3 paket; "En popüler / En avantajlı" görünür
            int shown = 0;
            foreach (var p in Skus.CoinPacks)
            {
                var sku = p.sku;
                if (p.coins < missing && sku != Skus.Coins5) continue;
                if (shown >= 3) break;
                shown++;
                var pb = Ui.Button(card, "", () =>
                {
                    app.Nav.Close(card);
                    app.Buy(sku, "booster", after);
                }, Theme.Neutral, Theme.Ink, p.badge != null ? 124 : 104, p.badge != null ? 32 : 40);
                Ui.ButtonLabel(pb).text = Loc.T($"{Fmt.N(p.coins)} coin · {app.Iap.LocalizedPrice(sku)}") + (p.badge != null ? "\n<size=26><color=#E8B64C>" + Loc.T(p.badge) + "</color></size>" : "");
            }
            Ui.Button(card, "Vazgeç", () => { app.Nav.Close(card); after?.Invoke(); }, Theme.Neutral, Theme.Ink);
        }
    }
}
