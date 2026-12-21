using System;
using System.Collections;
using System.Linq;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// 1 · Ana ekran (Spec 3 §1). Üst: coin, ilmek, ayarlar. Etkinlik kutucukları (Günlük, Yarış, Sezon, Kumbara).
    /// Orta: üzerinde çalışılan evin canlı görseli (onarıldıkça renklenir) ve Nine'nin sözü. Altta nefes alan
    /// "Bölüm N" butonu ve Harita / Ev / Mağaza.
    /// </summary>
    public sealed class HomeScreen : UiScreen
    {
        private Text _starterTimer, _raceTimer, _lives;
        private static bool _nineShown;
        public RectTransform SettingsButton { get; private set; }

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var m = app.Meta;
            // Ana ekranın ortasında açık renkli oda çizimi var: tam bloom onu "yakıp" beyaza çekiyordu (ev ekranı sakin
            // profildeydi, ana ekran değildi). Ana ekran da sakin profilde.
            PostFx.Calm = true;
            ClaimRaceIfEnded();
            // Haftalık Usta sıralaması ödülü (haftada bir sorulur)
            app.Score.ClaimWeekly((coins, top, frame) =>
                RewardPopup.Coins(app, coins, Loc.T($"Geçen hafta ilk %{top}{TrText.InYouAre(top)}!") + (frame ? "\n" + Loc.T("Usta çerçevesi kazandın") : ""), () => app.GoHome()));
            app.Score.Refresh();

            Ambient.Add(root, 1.6f);
            app.DelayGlobal(0.5f, () => { if (app.Nav.Current is HomeScreen) LifeFx.Sync(app); });   // can arttıysa kutla
            app.DelayGlobal(0.9f, app.HomeArrived);   // tarz sorusu / izin penceresi (yalnız gerekiyorsa açılır)
            // C tasarımı (12.12): oda tüm ekranın sahnesi. Arkada aynı odanın soluk, ekranı dolduran kopyası; önde oda
            // kadrajı tam (kesilmeden) görünür, arayüz üstüne biner.
            var houseB = Home.CurrentHouse(p);
            HouseView.Backdrop(root, app, houseB);
            var v = Ui.VStack(root, 22, 28).Stretch();
            Ui.Band(v);

            var top = Ui.HStack(v, 16, 0, TextAnchor.MiddleLeft, 96);
            top.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            _lives = LivesModal.Pill(top, app);
            Ui.CoinPill(top, app);
            Ui.IlmekPill(top, app);
            var gap = Ui.Rect(top, "Gap");
            Ui.Size(gap.gameObject, -1, 10, 1);
            // Oyun tarzı etiketi: seçim hep görünür, tek dokunuşla değişir (soru yalnız bir kez sorulur).
            if (false && (p.StyleAsked || p.CurrentLevel >= PlayStyles.AskFromLevel))   // tek zemin: tarz seçimi Ayarlar'da (ana ekranı kalabalıklaştırıyordu)
            {
                // Renkli ve iki satırlı: "Oyun tarzı" başlığı + seçim. Renk tarzı anlatır (Sakin yeşil, Dengeli altın, Usta kırmızı);
                // hafif nefes animasyonu göze çarpsın diye (düz krem düğme fark edilmiyordu).
                var style = PlayStyles.Of(p);
                Color sc = Theme.Panel;   // tek zemin kuralı: tarz rengi yerine sakin panel, adı altın
                Color fg = Theme.Ink;
                var sb = Ui.Button(top, "", () => app.ChoosePlayStyle("home_chip", () => app.Nav.Show(new HomeScreen())), sc, fg, 92, 30, 200);
                sb.name = "StyleChip";
                Ui.ButtonLabel(sb).text = "";
                var sv = Ui.VStack(sb.transform, 0, 0, TextAnchor.MiddleCenter);
                sv.Stretch(8, 8, 8, 14);
                var cap = Ui.Label(sv, "Oyun tarzı", 20, Theme.WithAlpha(fg, 0.85f), TextAnchor.MiddleCenter, false, 24);
                cap.raycastTarget = false;
                var nm = Ui.Label(sv, "", 32, Theme.Gold, TextAnchor.MiddleCenter, true, 38);
                nm.text = Loc.T(PlayStyles.Name(style)) + " ›";
                nm.raycastTarget = false;
            }
            SettingsButton = (RectTransform)IconButton(top, "settings", () => app.Nav.Show(new SettingsScreen()), 96).transform;

            // Rozet bütçesi: aynı anda en fazla 2 "!" (her şey önemliyse hiçbiri önemli görünmez). Öncelik sırası:
            // ev görevi > tezgâh > günlük > sezon ödülü > kumbara > yeni bölümler.
            var nextT = Home.NextTask(p);
            bool dailyDone = m.Daily.StampedToday(p);
            bool passReady = false;
            for (int l = 1; l <= m.Pass.Level(p) && !passReady; l++) passReady = m.Pass.CanClaim(p, l, false) || (p.GoldPass && m.Pass.CanClaim(p, l, true));
            passReady |= m.Pass.BonusAvailable(p) > 0;
            bool piggyFull = m.Wallet.Piggy >= app.Config.Economy.PiggyCap;
            int lvlNow = p.CurrentLevel;
            // Kademeli açılış: yeni oyuncu ilk saatte her sistemi birden görmesin
            // Bu sürümden önce 8. bölümü geçmiş oyuncu gördüğü etkinlikleri kaybetmez (eski eşikler); yeni oyuncuda hepsi 30'da.
            bool legacy = p.MetaGate == 1;
            int raceAt = legacy ? 15 : RaceFromLevel, passAt = legacy ? 20 : PassFromLevel;
            bool showRace = lvlNow >= raceAt, showPass = lvlNow >= passAt;
            bool showPiggy = PiggyVisible(app);
            int budget = 1;   // aynı anda tek kırmızı nokta (12.12): en önemlisi yanar
            bool B(bool want) { if (!want || budget <= 0) return false; budget--; return true; }
            bool bTask = B(nextT != null && m.Wallet.Ilmek >= Home.CostOf(nextT));
            bool bLoom = B(Loom.Unlocked(p) && Loom.CanWeave(p));
            bool bDaily = B(!dailyDone);
            bool bPass = B(showPass && passReady);
            bool bPiggy = B(showPiggy && piggyFull);
            bool bMap = B(app.Config.NewLevelsBadgeOn && app.Levels.PackVersion > p.SeenPackVersion);

            // Tek zemin kuralı (gece mavisi): renk yalnız sahnede (oda), arayüzde tek dolu buton ("Oyna").
            // Eskiden 7 kart üst üste 6 farklı vurgu rengiyle duruyordu (test geri bildirimi: "karmaşık, renkler çarpışıyor").
            var house = Home.CurrentHouse(p);
            if (!RoomAssets.HouseReady(house))
                RoomAssets.EnsureHouse(app, house, ok => { if (ok && app.Nav.Current == this && !app.Nav.HasModal) app.Nav.Show(new HomeScreen()); });
            else if (Home.Progress(p, house) >= 0.5f)
            {
                int hi = Home.Houses.IndexOf(house);
                if (hi + 1 < Home.Houses.Count) RoomAssets.EnsureHouse(app, Home.Houses[hi + 1], null);
            }
            var next = Home.NextTask(p);
            _house = house;
            _cardPending = !RoomView.HasArt(house, HouseView.CardArea(p, house));
            HouseView.Stage(v, app, house, () => app.Nav.Show(new DecorScreen()));

            // Nine'nin sözü: ayrı kart değil, sahnenin üstünde kısa baloncuk (oturumda bir kez, 6 sn)
            string upKey = Home.IsComplete(p, Village.House) ? Village.Upgradable(p) : null;
            string note = next != null ? next.NineNote
                : upKey != null ? "Köy büyüyor! Yapıları geliştirirsek avantajları da büyür."
                : Village.Keys.All(k => Village.Level(p, k) >= Village.MaxLevel) ? "Köyümüz bütün yörede dillere destan! Tezgâhta yeni kilimler dokuyalım."
                : "Bütün köy pırıl pırıl oldu! Coin biriktir, yapıları geliştirelim; tezgâhta da kilim dokuyalım.";
            if (next != null && next.House == Village.HouseId && Home.DoneInArea(p, Home.HouseOf(next), System.Array.IndexOf(Home.HouseOf(next).Areas, next.Area)) == 0)
                note = Village.PerkText[Home.HouseOf(next).AreaArt[System.Array.IndexOf(Home.HouseOf(next).Areas, next.Area)]];
            var hc = FindByName(v, "HouseCard");
            if (hc != null) { NineCorner(hc, note, true); _nineShown = true; }
            // Oda ilerlemesi (16.12): sahnenin üstünde "Oturma odası · %50" rozeti; bitirmeye ne kadar kaldığı görünsün
            if (hc != null && next != null)
            {
                var nh = Home.HouseOf(next);
                int ai = System.Array.IndexOf(nh.Areas, next.Area);
                int done = Home.DoneInArea(p, nh, ai), total = nh.Tasks.Count(t => t.Area == next.Area);
                if (ai >= 0 && total > 0)
                {
                    var pill = Ui.Box(hc, "AreaProgress", Theme.WithAlpha(Theme.NavyDeep, 0.78f), 0, 0);
                    Ui.Round(pill, 1f, Art.Pill);
                    pill.raycastTarget = false;
                    pill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    var prt = (RectTransform)pill.transform;
                    prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 1f);
                    prt.anchoredPosition = new Vector2(0, -14); prt.sizeDelta = new Vector2(520, 64);
                    var pl = Ui.Label(pill.transform, Loc.T(next.Area) + " · %" + (100 * done / total), 32, Color.white, TextAnchor.MiddleCenter, true);
                    ((RectTransform)pl.transform).Stretch(16, 4, 16, 4);
                    Ui.Fit(pl, 0.6f);
                }
            }
            // Yılbaşı / Nar Bereketi süresince sahneye hafif kar yağar (kış paleti); etkinlik yoksa hiçbir şey değişmez
            if (hc != null && NarEvent.Phase(app.Config.Event, p, app.Clock.UtcNow) != EventPhase.Off && Mats.Quality >= 1)
                Snowfall.Attach(hc);

            // Koşullu, nadir şeritler (aynı sakin panel dili)
            EventBanner(v);
            VillageGifts(v);
            if (upKey != null)
            {
                int ui = Village.AreaIndex(upKey);
                var vh = Village.House;
                Ui.Button(v, "★ " + Loc.T($"Köyü geliştir: {vh.Areas[ui]} seviye {Village.Level(p, upKey) + 1}"),
                    () => app.Nav.Show(new DecorScreen(vh, ui)), Theme.Panel, Theme.Gold, 84, 30);
            }

            // Ana buton: ekrandaki tek dolu renk
            int lvl = p.CurrentLevel;
            if (app.Levels.Get(lvl) != null)
            {
                var play = Ui.Button(v, "▶  " + Loc.T("Oyna") + " · " + Loc.T($"Bölüm {lvl}"), () => app.StartLevel(lvl), Theme.Primary, Theme.OnAccent, 170, 60);
                play.name = "PlayButton";
                Fx.Breathe(play.transform, 0.018f, 2.2f);
            }
            else
            {
                int replay = FirstNotPerfect();
                if (replay > 0) Ui.Button(v, $"Bölüm {replay}'i 3★ yap", () => app.StartLevel(replay), Theme.Primary, Theme.OnAccent, 170, 48);
                else Ui.Label(v, "Yeni desenler yakında", 40, Theme.Muted, TextAnchor.MiddleCenter, true, 90);
            }

            // Kademeli açılış (12.12): yeni oyuncu önce yalnız "Oyna" ve evi görür; sistemler oynadıkça birer birer gelir
            // (Ev/Harita/Mağaza 3, Serbest 5, Günlük 8, Tezgâh 12, Etkinlik 15). İleri bölümdeki oyuncu için hiçbir şey değişmez.
            bool roadOn = JourneyUi.RoadVisible(p);
            bool dailyOn = roadOn || lvlNow >= UnlockDaily, freeOn = lvlNow >= FreeWeave.FromLevel, eventsOn = lvlNow >= UnlockEvents;
            RectTransform tDaily = null, tFree = null, tEvents = null, nLoom = null;
            if (dailyOn || freeOn || eventsOn)
            {
                // Üç eşit kutu (ikincil; aynı panel, altın simge, krem yazı, dikkat = küçük kırmızı nokta)
                var row = Ui.HStack(v, 16, 0, TextAnchor.MiddleCenter, 196, "Tiles");
                if (roadOn) { Tile(row, "suyolu", Cappadocia.Unlocked(p) ? "Mektup" : "Yol", JourneyUi.RoadSub(p), () => JourneyUi.OpenRoad(app), B(Journey.Unread(p) > 0)); tDaily = Last(row); }
                else if (dailyOn) { Tile(row, "daily", "Günlük", dailyDone ? $"Seri {m.Daily.CurrentStreak(p)} ✓" : "Yeni desen", () => app.Nav.Show(new DailyScreen()), bDaily); tDaily = Last(row); }
                // Serbest hep ana ekranda (Etkinlik içinde kayboluyordu)
                if (freeOn) { Tile(row, "pattern", "Serbest", Loc.T("Süre yok, kayıp yok"), () => app.StartFreeWeave(), false); tFree = Last(row); }
                bool evAttention = (roadOn && bDaily) || bPass || bPiggy;
                if (eventsOn) { Tile(row, "bereket", "Etkinlik", Loc.T("Günlük, yarış…"), () => EventsSheet(app, roadOn, showRace, showPass, showPiggy, raceAt, passAt), evAttention); tEvents = Last(row); }
            }

            // Alt menü: Harita · Ev · Tezgâh · Mağaza
            if (lvlNow >= UnlockNav)
            {
                var bottom = Ui.HStack(v, 12, 0, TextAnchor.MiddleCenter, 140, "BottomNav");
                NavTile(bottom, "map", "Harita", () => app.Nav.Show(new LevelMapScreen()), bMap, true);
                NavTile(bottom, "home", next != null && next.House == Village.HouseId ? "Köy" : next != null && next.House == Cappadocia.HouseId ? "Kapadokya" : "Ev", () => app.Nav.Show(new DecorScreen()), bTask, true);
                if (Loom.Unlocked(p)) { NavTile(bottom, "kocboynuzu", "Tezgâh", () => app.Nav.Show(new LoomScreen()), bLoom, true); nLoom = (RectTransform)bottom.GetChild(bottom.childCount - 1); }
                NavTile(bottom, "shop", "Mağaza", () => app.Nav.Show(new ShopScreen()), false, true);   // mağazada satış noktası yok (çocuk dostu)
            }
            // Yeni açılan her bölüm bir kez tanıtılır (Nine'nin ağzından, tek adım)
            app.Delay(1.1f, () =>
            {
                if (app.Nav.Current != this || app.Nav.HasModal) return;
                void Intro(string key, RectTransform target, string title, string text)
                {
                    if (target == null || Coach.Seen(app, key)) return;
                    Coach.Run(app, key, new System.Collections.Generic.List<Coach.Step> { new Coach.Step(target, title, text) }, () => { });
                }
                Intro("unlock_free", tFree, Loc.T("Yeni: Serbest dokuma"), Loc.T("Süre yok, can gitmez. Canın sıkılınca rahatça desen doku."));
                Intro("unlock_daily", tDaily, Loc.T("Yeni: Günün Deseni"), Loc.T("Her gün yeni bir desen. Seriyi sürdür, damga topla."));
                Intro("unlock_loom", nLoom, Loc.T("Yeni: Kilim Tezgâhı"), Loc.T("Biriktirdiğin ilmeklerle Nine'yle birlikte gerçek kilimler dokursun."));
                Intro("unlock_events", tEvents, Loc.T("Yeni: Etkinlikler"), Loc.T("Yarışlar, Kumbara ve mevsim etkinlikleri burada."));
                // Nine'nin sandığı: günün ilk ana ekran ziyaretinde (rehber ya da başka pencere yoksa)
                app.Delay(0.6f, () =>
                {
                    if (app.Nav.Current == this && !Coach.Running && !Coach.Suppress && NineChest.Due(app)) NineChest.Show(app, () => app.Nav.Show(new HomeScreen()));
                });
            });
            Tick();

            // İlk açılış rehberi (17.12: üç adım tek seferde değil, işe yaradığı an). Videoda oyuncu ana ekrana ilk geldiğinde
            // 7 tamir yapmış ve sınırsız can almıştı; yine de "İlmek" ve "Nine'nin evi" anlatılıyor, üstüne sandık ve izin
            // soruları biniyordu (6 pencere). Artık:
            //  - "Canların": yalnız can sınırlıyken (sınırsız can sürerken değil; bittiği ilk gelişte anlatılır)
            //  - "İlmek" + "Nine'nin evi": oyuncu evde henüz hiç iş yapmadıysa (yaptıysa zaten biliyor)
            // Eski "home_basic" turunu görmüş oyuncuya hiçbiri yeniden gösterilmez.
            var houseRt = v.childCount > 0 ? FindByName(v, "HouseCard") : null;
            app.Delay(0.7f, () =>
            {
                if (app.Nav.Current != this || app.Nav.HasModal || Coach.Seen(app, "home_basic")) return;
                RectTransform C(Transform t, int i) => t != null && t.childCount > i ? (RectTransform)t.GetChild(i) : null;
                // 0.6.1: ilk gelişte tek adım (Nine'nin evi). "Canların" ancak ilk can gidince, "İlmek" ev adımının içinde anlatılır.
                bool livesDue = !Coach.Seen(app, "home_lives") && !m.Lives.Unlimited && !m.Lives.IsFull;
                bool houseDue = !Coach.Seen(app, "home_house") && p.HomeTasksDone.Count == 0;
                if (!houseDue && !Coach.Seen(app, "home_house")) { p.CoachSeen.Add("home_house"); app.Save(); }
                var steps = new System.Collections.Generic.List<Coach.Step>();
                if (livesDue) steps.Add(new Coach.Step(C(top, 0), "Canların", "Her bölüm 1 can. Kazanınca can geri gelir; her can 30 dakikada dolar."));
                if (houseDue)
                {
                    steps.Add(new Coach.Step(houseRt, "Nine'nin evi", "Her kazandığın bölüm ilmek verir. İlmeklerle odaları onar; dokununca ev açılır."));
                }
                if (steps.Count == 0) return;
                if (livesDue && houseDue) p.CoachSeen.Add("home_house");   // tek turda ikisi de anlatıldı
                Coach.Run(app, livesDue ? "home_lives" : "home_house", steps, () => { });
            });
        }

        public const int UnlockNav = 3, UnlockDaily = 8, UnlockEvents = 15;

        /// <summary>Sezon kartı oyuncuya açıldı mı (yeni oyuncuda 30. bölüm; eski kayıtlarda 20). Kazanç ekranı da bunu kullanır.</summary>
        public static bool PassVisible(App app) => app.Profile.CurrentLevel >= (app.Profile.MetaGate == 1 ? 20 : PassFromLevel);

        /// <summary>Kumbara oyuncuya açıldı mı (yeni oyuncuda 30. bölüm; eski kayıtlarda eski eşik). Kazanç ekranı da bunu kullanır.</summary>
        public static bool PiggyVisible(App app)
        {
            var p = app.Profile;
            return p.MetaGate == 1 ? p.CurrentLevel >= 8 || app.Meta.Wallet.Piggy > 0 : p.CurrentLevel >= PiggyFromLevel;
        }
        private static RectTransform Last(Transform t) => t.childCount > 0 ? (RectTransform)t.GetChild(t.childCount - 1) : null;

        /// <summary>Etkinliklerin kademeli açılışı (yeni oyuncuya ilk saatte tek seferde her sistem gösterilmez).</summary>
        public const int RaceFromLevel = 30, PassFromLevel = 30, PiggyFromLevel = 30;   // ilk 30 bölüm: yalnız bulmaca, ev, tezgâh

        /// <summary>
        /// Nar Bereketi şeridi: tane, kalan süre; alınacak ödül ya da bugünün Kış Deseni varsa "!" ve nefes alır.
        /// </summary>
        private void EventBanner(Transform v)
        {
            var app = App;
            var p = app.Profile;
            var c = app.Config.Event;
            var now = app.Clock.UtcNow;
            var phase = NarEvent.Phase(c, p, now);
            if (phase == EventPhase.Off) return;
            NarEvent.Ensure(c, p);
            int claim = NarEvent.Claimable(c, p, now);
            int open = NarEvent.OpenDays(c, p, now);
            bool todayNew = phase == EventPhase.Live && open > 0 && !NarEvent.PatternDone(p, open - 1);
            string sub = claim > 0 ? Loc.T($"{claim} ödül hazır!") : todayNew ? Loc.T("Bugünün Kış Deseni açıldı!")
                : phase == EventPhase.Claim ? Loc.T("Ödüllerini al") : Fmt.Span(NarEvent.Remaining(c, now));
            var b = Ui.Button(v, Loc.T("Nar Bereketi") + " · " + Fmt.N(p.EventTokens) + " · " + sub,
                () => { app.Analytics.Track("event_open", ("event", c.Id), ("tokens", p.EventTokens)); app.Nav.Show(new NarEventScreen()); },
                NarEventScreen.Nar, Color.white, 84, 30);
            Ui.Fit(Ui.ButtonLabel(b), 0.6f);
            if (claim > 0 || todayNew) { Ui.Badge(b.transform, "!", Theme.Gold); Fx.Breathe(b.transform, 0.025f, 1.5f); }
        }

        /// <summary>
        /// Köy Meydanı günlük hediyeleri (Fırın güçlendiricisi, Çeşme can doldurma): ana ekranda görünür bir şerit; dokununca alınır.
        /// Kendiliğinden verilip 3 sn'lik bildirimle geçmez — oyuncu ödülü kendi eliyle açar (ödül hissi).
        /// </summary>
        private void VillageGifts(Transform v)
        {
            var app = App;
            var p = app.Profile;
            var m = app.Meta;
            string today = m.Clock.LocalDate().ToString("yyyy-MM-dd");
            bool firin = Village.FirinReady(p, today);
            bool cesme = Village.CesmeReady(p, today) && (!m.Lives.IsFull || Village.CesmeUnlimitedMin(p) > 0);
            bool magara = Cappadocia.MagaraReady(p, today), balon = Cappadocia.BalonReady(p, today);
            int gifts = (firin ? 1 : 0) + (cesme ? 1 : 0) + (magara ? 1 : 0) + (balon ? 1 : 0);
            if (gifts == 0) return;
            string label = gifts > 1 ? Loc.T($"{gifts} hediye seni bekliyor!") : firin ? Loc.T("Fırından taze hediye var!") : cesme ? Loc.T("Çeşmeden su iç: canlar dolsun!")
                : magara ? Loc.T("Mağara evde bugünün ipucu hazır!") : Loc.T("Balon turu hazır: hadi uç!");
            var b = Ui.Button(v, label, null, Theme.Panel, Theme.Gold, 84, 30);
            Fx.Breathe(b.transform, 0.025f, 1.5f);
            b.onClick.AddListener(() =>
            {
                var gift = firin ? Village.ClaimFirin(p, today) : null;
                bool lives = cesme && Village.ClaimCesme(p, today, m.Lives);
                bool hint = magara && Cappadocia.ClaimMagara(p, today);
                bool ride = balon && Cappadocia.ClaimBalon(p, today);
                app.Save();
                if (gift != null) app.Analytics.Track("perk_claim", ("perk", Village.Firin));
                if (lives) app.Analytics.Track("perk_claim", ("perk", Village.Cesme));
                Audio.Play("unlock");
                Fx.Confetti(app.Nav.Overlay, Vector2.zero, 40, 0.8f);
                string msg = gift != null ? Loc.T($"Fırından taze hediye: {GameScreen.BoosterName(gift.Value)}") : "";
                if (lives) msg += (msg.Length > 0 ? "\n" : "") + Loc.T("Çeşmeden su içtin: canların doldu!");
                if (hint) msg += (msg.Length > 0 ? "\n" : "") + Loc.T("Mağara ev: +1 ücretsiz ipucu");
                if (ride) msg += (msg.Length > 0 ? "\n" : "") + Loc.T($"Balon turu: +{Cappadocia.BalonCoins} coin, +1 ilmek");
                if (lives && Village.CesmeUnlimitedMin(p) > 0) msg += "\n" + Loc.T($"+{Village.CesmeUnlimitedMin(p)} dk sınırsız can");
                if (gift != null && Village.Level(p, Village.Firin) > 1) msg += "\n" + Loc.T($"Fırın seviye {Village.Level(p, Village.Firin)}: +{Village.Level(p, Village.Firin) - 1} güçlendirici daha");
                app.Nav.Confirm(Loc.T("Köyden hediye"), msg, Loc.T("Teşekkürler Nine!"), () => app.GoHome(), null, null);
            });
        }

        /// <summary>Ana ekrandaki Usta Puanı şeridi: yıldız + puan + sıra/yüzdelik + ›.</summary>
        private void ScoreStrip(Transform v, App app)
        {
            var sm = app.Score.Summary;
            var strip = Ui.HStack(v, 14, 0, TextAnchor.MiddleLeft, 92, "ScoreStrip");
            var hg = strip.GetComponent<HorizontalLayoutGroup>();
            hg.childForceExpandWidth = false;
            hg.padding = new RectOffset(22, 22, 8, 8);
            var bg = strip.gameObject.AddComponent<Image>();
            bg.color = Theme.NavyDeep;
            Ui.Round(bg, 1f, Art.Pill);
            Ui.Icon(strip, Art.Star, 62, Theme.Gold);
            var col = Ui.VStack(strip, 0, 0, TextAnchor.MiddleLeft);
            Ui.Size(col.gameObject, -1, 76, 1);
            var t1 = Ui.Label(col, sm != null && sm.Total > 0 ? Loc.T($"Usta Puanı {Fmt.N(sm.Total)}") : Loc.T("Usta Puanı"), 32, Theme.Gold, TextAnchor.MiddleLeft, true, 40);
            Ui.Fit(t1, 0.6f);
            var t2 = Ui.Label(col, ScoreService.RankLine(sm), 26, Color.white, TextAnchor.MiddleLeft, false, 34);
            Ui.Fit(t2, 0.6f);
            Ui.Label(strip, "›", 56, Theme.Gold, TextAnchor.MiddleCenter, true);
            var b = strip.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            strip.gameObject.AddComponent<PressFx>();
            b.onClick.AddListener(() => { Audio.Click(); app.Nav.Show(new LeaderboardScreen()); });
            // Sunucudan yeni özet gelince yazıları tazele
            Action upd = null;
            upd = () =>
            {
                if (t1 == null) { app.Score.Changed -= upd; return; }
                var s2 = app.Score.Summary;
                t1.text = s2 != null && s2.Total > 0 ? Loc.T($"Usta Puanı {Fmt.N(s2.Total)}") : Loc.T("Usta Puanı");
                t2.text = ScoreService.RankLine(s2);
            };
            app.Score.Changed += upd;
        }

        private static RectTransform FindByName(Transform t, string name)
        {
            if (t.name == name) return (RectTransform)t;
            for (int i = 0; i < t.childCount; i++) { var r = FindByName(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }

        public static void NineSays(Transform parent, string note, float h = 150)
        {
            var nine = Ui.HStack(parent, 12, 0, TextAnchor.MiddleLeft, h);
            nine.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var face = Ui.Icon(nine, Art.NineFor(Loc.T(note)), h);
            Fx.PopIn(face.transform, 0.4f, 0.15f);
            var bubble = Ui.Box(nine, "Bubble", Theme.Panel);
            if (Art.Bubble != null) Ui.Round(bubble, 1f, Art.Bubble);
            Ui.Soft(bubble, 6);
            Ui.Size(bubble.gameObject, -1, h - 10, 1);
            var t = Ui.Label(bubble.transform, $"\"{Loc.T(note)}\"", 32, Theme.Ink, TextAnchor.MiddleLeft, false);
            ((RectTransform)t.transform).Stretch(44, 8, 24, 8);
            Fx.PopIn(bubble.transform, 0.4f, 0.25f);
        }

        private static Text Tile(Transform parent, string icon, string title, string sub, Action tap, bool attention, bool locked = false)
        {
            // Tek dil: aynı panel, altın simge, krem başlık, soluk alt yazı. Dikkat = küçük kırmızı nokta (dolgu rengi değişmez).
            var b = Ui.Button(parent, "", tap, locked ? Theme.WithAlpha(Theme.Panel, 0.55f) : Theme.Panel, Theme.Ink, 196, 28);
            foreach (Transform c in b.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
            var inner = Ui.VStack(b.transform, 2, 6, TextAnchor.MiddleCenter);
            inner.Stretch(4, 8, 4, 14);
            var ic = Ui.Icon(inner, Art.Icon(icon), 72, locked ? Theme.Muted : Theme.Gold);
            Ui.Size(ic.gameObject, 72, 72, 0);
            var t = Ui.Label(inner, title, 44, locked ? Theme.Muted : Theme.Ink, TextAnchor.MiddleCenter, true, 54);
            Ui.Fit(t, 0.6f);
            var s = Ui.Label(inner, sub, 32, Theme.Muted, TextAnchor.MiddleCenter, false, 44);
            Ui.Fit(s, 0.6f);
            if (attention) Dot(b.transform);
            return s;
        }

        /// <summary>Dikkat işareti: sağ üstte küçük kırmızı nokta (ünlem rozeti yerine; renk kalabalığı yapmaz).</summary>
        public static void Dot(Transform host)
        {
            var d = Ui.Box(host, "Dot", Theme.Heart, -1, -1);
            Ui.Round(d, 1f, Art.Pill);
            var rt = (RectTransform)d.transform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(26, 26);
            rt.anchoredPosition = new Vector2(-14, -14);
            d.raycastTarget = false;
            Fx.Breathe(rt, 0.12f, 1.4f);
        }

        /// <summary>
        /// Nine sahnede sabit (N1): sol altta yüzü hep durur; sözü balonda belirir, 7 sn sonra söner. Nine'ye dokununca
        /// söz yeniden gelir. Oyun içinde de aynı Nine konuşur (tutarlı karakter).
        /// </summary>
        private void NineCorner(RectTransform stage, string note, bool speakNow)
        {
            // Sözü olmayan görevde boş balon çıkmasın: Nine'nin genel sözlerinden biri
            if (string.IsNullOrWhiteSpace(note))
            {
                var stock = new[] { "Hadi bir desen daha dokuyalım evladım!", "Her ilmek bir dua, her desen bir hikâye.", "Acele etme, kilim sabırla dokunur." };
                note = stock[(System.DateTime.Now.Minute + App.Profile.CurrentLevel) % stock.Length];
            }
            var face = Ui.Icon(stage, Art.NineFor(Loc.T(note)), 150);
            var frt = (RectTransform)face.transform;
            frt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0, 0);
            frt.sizeDelta = new Vector2(150, 150);
            frt.anchoredPosition = new Vector2(18, 112);
            Fx.Breathe(frt, 0.04f, 1.8f);
            var bub = Ui.Box(stage, "NineBubble", Theme.WithAlpha(Theme.NavyDeep, 0.92f));
            Ui.Round(bub, 1.2f);
            var ol = bub.gameObject.AddComponent<Outline>();
            ol.effectColor = Theme.WithAlpha(Theme.Gold, 0.8f);
            ol.effectDistance = new Vector2(2, -2);
            var rt = (RectTransform)bub.transform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
            rt.pivot = new Vector2(0, 0);
            rt.anchoredPosition = new Vector2(176, 150);
            bub.raycastTarget = false;
            var t = Ui.Label(bub.transform, Loc.T(note), 30, Theme.Ink, TextAnchor.MiddleLeft, false);
            ((RectTransform)t.transform).Stretch(22, 10, 20, 10);
            // Balon söze göre: kısa sözde küçük, en fazla sahne genişliği kadar (12.12)
            // Sahne genişliği kurulum anında henüz hesaplanmamış olabilir: tuval referans genişliği (1080) esas
            float sw = Mathf.Max(stage.rect.width, 1000f);
            Ui.FitBubble(rt, t, sw - 176 - 18, 22, 20, 72);
            var cg = bub.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.alpha = 0;
            void Speak()
            {
                if (cg == null) return;
                Fx.Fade(cg, cg.alpha, 1, 0.3f);
                Fx.PopIn(rt, 0.3f);
                App.Delay(6f, () => { if (cg != null) Fx.Fade(cg, 1, 0, 0.5f); });
            }
            face.raycastTarget = true;
            var fb = face.gameObject.AddComponent<Button>();
            fb.targetGraphic = face;
            fb.onClick.AddListener(() => { Audio.Click(); Speak(); });
            int tries = 0;
            void SpeakWhenFree()
            {
                if (cg == null) return;
                if ((App.Nav.HasModal || Coach.Running) && tries++ < 60) { App.Delay(0.5f, SpeakWhenFree); return; }
                Speak();
            }
            if (speakNow) App.Delay(0.8f, SpeakWhenFree);
        }

        /// <summary>Nine'nin sözü sahnenin sağ üstünde kısa baloncuk: belirir, 6 sn sonra söner.</summary>
        private void SceneBubble(RectTransform card, string note)
        {
            var bub = Ui.Box(card, "NineBubble", Theme.WithAlpha(Theme.NavyDeep, 0.86f));
            Ui.Round(bub, 1.2f);
            var rt = (RectTransform)bub.transform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = new Vector2(0.30f, 1); rt.anchorMax = new Vector2(0.97f, 1);
            rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(0, 118);
            rt.anchoredPosition = new Vector2(0, -26);
            bub.raycastTarget = false;
            var face = Ui.Icon(bub.transform, Art.NineFor(Loc.T(note)), 92);
            var frt = (RectTransform)face.transform;
            frt.anchorMin = frt.anchorMax = new Vector2(0, 0.5f); frt.pivot = new Vector2(0, 0.5f);
            frt.sizeDelta = new Vector2(92, 92); frt.anchoredPosition = new Vector2(12, 0);
            var t = Ui.Label(bub.transform, $"\"{Loc.T(note)}\"", 28, Theme.Ink, TextAnchor.MiddleLeft, false);
            ((RectTransform)t.transform).Stretch(116, 8, 18, 8);
            Ui.Fit(t, 0.6f);
            var cg = bub.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            Fx.Fade(cg, 0, 1, 0.35f);
            App.Delay(6.5f, () => { if (cg != null) Fx.Fade(cg, 1, 0, 0.5f); });
        }

        /// <summary>Etkinlik kutusu: günlük, serbest, yarış, sezon, kumbara ve Usta Puanı tek bir listede.</summary>
        private void EventsSheet(App app, bool dailyHere, bool showRace, bool showPass, bool showPiggy, int raceAt, int passAt)
        {
            var p = app.Profile; var m = app.Meta;
            var card = app.Nav.Modal(true);
            Ui.Label(card, "Etkinlikler", 48, Theme.Ink, TextAnchor.MiddleCenter, true, 70);
            void Row(string icon, string title, string sub, Action go, bool dot, bool locked = false)
            {
                var b = Ui.Button(card, "", () => { app.Nav.Close(card); go(); }, Theme.WithAlpha(Theme.Sand, locked ? 0.6f : 1f), Theme.Ink, 118, 30);
                foreach (Transform c in b.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
                var h = Ui.HStack(b.transform, 20, 0, TextAnchor.MiddleLeft);
                h.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                ((RectTransform)h).Stretch(26, 6, 26, 12);
                var ic = Ui.Icon(h, Art.Icon(icon), 66, locked ? Theme.Muted : Theme.Gold);
                Ui.Size(ic.gameObject, 66, 66, 0);
                var col = Ui.VStack(h, 0, 0, TextAnchor.MiddleLeft);
                Ui.Size(col.gameObject, -1, 96, 1);
                Ui.Fit(Ui.Label(col, title, 34, locked ? Theme.Muted : Theme.Ink, TextAnchor.MiddleLeft, true, 44), 0.6f);
                Ui.Fit(Ui.Label(col, sub, 26, Theme.Muted, TextAnchor.MiddleLeft, false, 36), 0.6f);
                Ui.Label(h, "›", 50, Theme.Muted, TextAnchor.MiddleCenter, true).gameObject.AddComponent<LayoutElement>().preferredWidth = 40;
                if (dot) Dot(b.transform);
            }
            bool dailyDone = m.Daily.StampedToday(p);
            if (dailyHere) Row("daily", "Günün deseni", dailyDone ? Loc.T($"Seri {m.Daily.CurrentStreak(p)} ✓") : Loc.T("Yeni desen hazır"), () => app.Nav.Show(new DailyScreen()), !dailyDone);
            if (p.CurrentLevel >= FreeWeave.FromLevel) Row("pattern", "Serbest dokuma", Loc.T("Süre yok, kayıp yok"), () => app.StartFreeWeave(), false);
            if (showRace) Row("race", "Yarış", Loc.T(m.Race.IsActive ? "Kalan " + Fmt.Span(m.Race.Remaining) : "Cuma başlar"), () => app.Nav.Show(new RaceScreen()), false);
            else Row("race", "Yarış", Loc.T($"{raceAt}. bölümde açılır"), () => app.Nav.Toast(Loc.T($"{raceAt}. bölümde açılır")), false, true);
            if (showPass) Row("pass", m.Pass.Theme.Name, Loc.T($"Seviye {m.Pass.Level(p)}/{SeasonPass.Levels}"), () => app.Nav.Show(new PassScreen()), false);
            else Row("pass", m.Pass.Theme.Name, Loc.T($"{passAt}. bölümde açılır"), () => app.Nav.Toast(Loc.T($"{passAt}. bölümde açılır")), false, true);
            if (showPiggy) Row("piggy", "Kumbara", m.Wallet.Piggy >= app.Config.Economy.PiggyCap ? Loc.T("Dolu") : Fmt.N(m.Wallet.Piggy), () => app.Nav.Show(new PiggyScreen()), m.Wallet.Piggy >= app.Config.Economy.PiggyCap);
            if (app.Score.On)
            {
                var sm = app.Score.Summary;
                Row("kocboynuzu", sm != null && sm.Total > 0 ? Loc.T($"Usta Puanı {Fmt.N(sm.Total)}") : Loc.T("Usta Puanı"), ScoreService.RankLine(sm), () => app.Nav.Show(new LeaderboardScreen()), false);
            }
            Ui.Button(card, "Kapat", () => app.Nav.Close(card), Theme.Sand, Theme.Ink, 100, 36);
        }

        private static void NavTile(Transform parent, string icon, string title, Action tap, bool attention, bool compact, bool locked = false)
        {
            if (!compact) { NavTile(parent, icon, title, tap, attention); return; }
            // Dörtlü alt menü: simge üstte, ad altta (dar ekranda dört sekme sığsın)
            var b = Ui.Button(parent, "", tap, locked ? Theme.WithAlpha(Theme.Panel, 0.55f) : Theme.Panel, Theme.Ink, 140, 30);
            foreach (Transform c in b.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
            var inner = Ui.VStack(b.transform, 0, 0, TextAnchor.MiddleCenter);
            ((RectTransform)inner).Stretch(4, 6, 4, 14);
            var ic = Ui.Icon(inner, locked ? Art.Lock : Art.Icon(icon), 58, locked ? Theme.Muted : Theme.Gold);
            Ui.Size(ic.gameObject, 58, 58, 0);
            var t = Ui.Label(inner, title, 34, locked ? Theme.Muted : Theme.Ink, TextAnchor.MiddleCenter, true, 44);
            Ui.Fit(t, 0.6f);
            if (attention) Dot(b.transform);
        }

        private static void NavTile(Transform parent, string icon, string title, Action tap, bool attention)
        {
            // Alt menü lacivert çerçevenin parçası: açık lacivert sekme, altın simge, krem yazı
            var b = Ui.Button(parent, "", tap, Theme.Panel, Theme.Ink, 140, 30);
            foreach (Transform c in b.transform) if (c.name == "Gloss") c.gameObject.SetActive(false);
            var inner = Ui.HStack(b.transform, 14, 0, TextAnchor.MiddleCenter);
            inner.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            ((RectTransform)inner).Stretch(8, 4, 8, 14);
            var ic = Ui.Icon(inner, Art.Icon(icon), 70, Theme.Gold);
            Ui.Size(ic.gameObject, 70, 70, 0);
            var t = Ui.Label(inner, title, 42, Theme.Ink, TextAnchor.MiddleLeft, true);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Size(t.gameObject, 190, 100, 0);
            if (attention) Dot(b.transform);
        }

        public static Button IconButton(Transform parent, string icon, Action tap, float size)
        {
            var b = Ui.Button(parent, "", tap, Theme.Panel, Theme.Ink, size, 30, size);
            var ic = Ui.Icon(b.transform, Art.Icon(icon), size * 0.55f, Theme.Ink);
            var rt = ic.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0, 4);
            return b;
        }

        private int FirstNotPerfect()
        {
            for (int i = 1; i <= App.Levels.Count; i++) if (App.Meta.Wallet.BestStars(i) < 3) return i;
            return 0;
        }

        private void ClaimRaceIfEnded()
        {
            var m = App.Meta;
            if (m.Race.IsActive || App.Profile.RaceWeek != m.Race.WeekId || App.Profile.RaceRewardClaimedWeek == m.Race.WeekId) return;
            if (App.Backend.Online)
            {
                // Sunucu otoritatif: sıra ve ödül sunucudan (UAT RACE-05..07)
                var week = m.Race.WeekId;
                App.Profile.RaceRewardClaimedWeek = week;
                App.Save();
                App.Backend.RaceClaim(week, (r, c) =>
                {
                    if (c <= 0) return;
                    App.Meta.Wallet.AddCoins(c);
                    if (r == 1) App.Profile.Cosmetics.Add($"frame-race-{week}");
                    App.Save();
                    App.Nav.Confirm("Tezgâh Yarışı bitti", $"{r}. oldun! +{Fmt.N(c)} coin", "Harika", null, null, null);
                });
                return;
            }
            var (rank, coins) = m.Race.ClaimIfEnded(App.Profile, m.Race.BuildGroup(App.Profile));
            App.Save();
            App.Analytics.Track("race_result", ("week", m.Race.WeekId), ("rank", rank), ("flags", App.Profile.RaceFlags));
            if (coins > 0) App.Nav.Confirm("Tezgâh Yarışı bitti", $"{rank}. oldun! +{Fmt.N(coins)} coin", "Harika", null, null, null);
        }

        private House _house;
        private bool _cardPending;
        private float _cardCheck;

        public override void OnClose() { PostFx.Calm = false; }

        public override void Tick()
        {
            // Oda görseli sonradan indiyse (pencere açıkken indirme bitmiş olabilir) kartı yenile
            if (_cardPending && (_cardCheck += Tm.Dt) > 1f)
            {
                _cardCheck = 0;
                if (_house != null && RoomView.HasArt(_house, HouseView.CardArea(App.Profile, _house)) && !App.Nav.HasModal && !Coach.Running)
                {
                    _cardPending = false;
                    App.Nav.Show(new HomeScreen());
                    return;
                }
            }
            var m = App.Meta;
            if (_starterTimer != null) _starterTimer.text = Loc.T($"Kalan {Fmt.Span(m.Starter.Remaining(App.Profile))}");
            if (_lives != null) LivesModal.PillText(_lives, App);
            if (_raceTimer != null) _raceTimer.text = Loc.T(m.Race.IsActive ? Fmt.Span(m.Race.Remaining) : "Cuma");
        }
    }

    /// <summary>
    /// Ev görselleri: her alanın bakımsız (eski) ve onarılmış (yeni) illüstrasyonu üst üste; onarılmış katmanın
    /// opaklığı alandaki tamamlanan görev oranıdır. Görev bitince yumuşakça bir sonraki orana geçer.
    /// </summary>
    public static class HouseView
    {
        /// <summary>Ana ekran kartında gösterilen alan: sıradaki görevin alanı (ev bittiyse son alan).</summary>
        public static int CardArea(PlayerProfile p, House house)
        {
            var next = Home.NextTask(p);
            return next != null && next.House == house.Id ? Array.IndexOf(house.Areas, next.Area) : house.Areas.Length - 1;
        }

        /// <summary>
        /// Tam ekran sahnenin arka planı: aynı alan ekranı dolduracak kadar büyütülür ve gece mavisiyle karartılır;
        /// odanın kendisi (Stage) önde kesilmeden durur.
        /// </summary>
        public static void Backdrop(RectTransform root, App app, House house)
        {
            var p = app.Profile;
            int area = CardArea(p, house);
            var holder = Ui.Rect(root, "HomeBackdrop").Stretch();
            holder.gameObject.AddComponent<RectMask2D>();
            if (RoomView.HasArt(house, area))
            {
                var rv = RoomView.Create(holder, house, area, p, null, interactive: false);
                rv.Root.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            else Area(holder, house, area, Mathf.Max(0.55f, Home.DoneInArea(p, house, area) / 4f));
            var dim = Ui.Box(holder, "Dim", Theme.WithAlpha(Theme.Navy, 0.78f));
            dim.raycastTarget = false;
            ((RectTransform)dim.transform).Stretch();
        }

        /// <summary>
        /// Sahne: oda kadrajı esnek alanı doldurur, kare görsel kesilmeden sığar (EnvelopeParent köşeleri kesiyordu);
        /// altta ince altın kilim şeridi, ad ve ilerleme. Dokununca ev ekranı.
        /// </summary>
        public static void Stage(Transform parent, App app, House house, Action tap)
        {
            var p = app.Profile;
            int area = CardArea(p, house);
            var frame = Ui.Box(parent, "HouseCard", new Color(0, 0, 0, 0));
            Ui.Size(frame.gameObject, -1, 420, -1, 1);
            var pic = Ui.Rect(frame.transform, "Pic").Stretch(0, 0, 0, 104);
            var square = Ui.Rect(pic, "Square").Stretch();
            var fit = square.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            square.gameObject.AddComponent<RectMask2D>();
            if (RoomView.HasArt(house, area))
            {
                var rv = RoomView.Create(square, house, area, p, null, interactive: false);
                rv.Root.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            }
            else
            {
                Area(square, house, area, Mathf.Max(0.55f, Home.DoneInArea(p, house, area) / 4f));
                Light(square);
            }
            // Ad + ilerleme: yarı saydam lacivert şerit, üstünde ince altın kilim çizgisi (kilim motifi geri döndü, tek renk)
            var cap = Ui.Box(frame.transform, "Caption", Theme.WithAlpha(Theme.NavyDeep, 0.88f));
            Ui.Round(cap, 1.2f);
            var crt = (RectTransform)cap.transform;
            crt.anchorMin = new Vector2(0, 0); crt.anchorMax = new Vector2(1, 0);
            crt.pivot = new Vector2(0.5f, 0);
            crt.sizeDelta = new Vector2(0, 96);
            crt.anchoredPosition = new Vector2(0, 0);
            KilimStrip(cap.transform);
            var row = Ui.HStack(cap.transform, 14, 0, TextAnchor.MiddleLeft);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            ((RectTransform)row).Stretch(24, 8, 24, 14);
            var title = Ui.Label(row, house.Name, 40, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(title.gameObject, -1, 72, 1);
            Ui.Fit(title, 0.6f);
            var holder = Ui.Rect(row, "Bar");
            Ui.Size(holder.gameObject, 240, 28, 0);
            Ui.Bar(holder, 20, Theme.Gold, Theme.Navy)(Home.Progress(p, house));
            ((RectTransform)holder.GetChild(0)).Stretch();
            var pct = Ui.Label(row, Loc.Pct(Mathf.RoundToInt(Home.Progress(p, house) * 100)), 34, Theme.Ink, TextAnchor.MiddleRight, true);
            Ui.Size(pct.gameObject, 100, 72, 0);
            if (tap != null)
            {
                frame.raycastTarget = true;
                var b = frame.gameObject.AddComponent<Button>();
                b.targetGraphic = frame;
                frame.gameObject.AddComponent<PressFx>().Pressed = 0.98f;
                b.onClick.AddListener(() => { Audio.Click(); tap(); });
            }
        }

        /// <summary>İnce altın kilim şeridi: küçük baklava motifleri (tek vurgu rengi kuralına uyar).</summary>
        public static void KilimStrip(Transform host)
        {
            var strip = Ui.Rect(host, "KilimStrip");
            strip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            strip.anchorMin = new Vector2(0, 1); strip.anchorMax = new Vector2(1, 1);
            strip.pivot = new Vector2(0.5f, 0.5f);
            strip.sizeDelta = new Vector2(-60, 18);
            strip.anchoredPosition = Vector2.zero;
            var sp = Art.Motif("Z");
            for (int i = 0; i < 24; i++)
            {
                var d = Ui.Icon(strip, sp ?? Art.Pill, 16, Theme.WithAlpha(Theme.Gold, i % 2 == 0 ? 0.95f : 0.55f));
                var drt = (RectTransform)d.transform;
                drt.anchorMin = drt.anchorMax = new Vector2((i + 0.5f) / 24f, 0.5f);
                drt.sizeDelta = new Vector2(16, 16);
                d.raycastTarget = false;
            }
        }

        /// <summary>Ana ekrandaki mekân kartı: sıradaki görevin alanı büyük, başlık ve ilerleme.</summary>
        public static void Card(Transform parent, App app, House house, Action tap, bool flex)
        {
            var p = app.Profile;
            int area = CardArea(p, house);
            var frame = Ui.Box(parent, "HouseCard", Theme.Panel);
            Ui.Round(frame, 1.2f);
            Ui.Soft(frame, 10);
            if (flex) Ui.Size(frame.gameObject, -1, 420, -1, 1);
            else Ui.Size(frame.gameObject, -1, 520);
            var pic = Ui.Rect(frame.transform, "Pic").Stretch(14, 14, 14, 96);
            pic.gameObject.AddComponent<RectMask2D>();
            if (RoomView.HasArt(house, area))
            {
                var rv = RoomView.Create(pic, house, area, p, null, interactive: false);
                rv.Root.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            else
            {
                // Ana ekranda kasvetli görünmesin: onarılmış hâl ağırlıklı (bakımsız katman en fazla %45 görünür).
                Area(pic, house, area, Mathf.Max(0.55f, Home.DoneInArea(p, house, area) / 4f));
                Light(pic);
            }
            var cap = Ui.HStack(frame.transform, 14, 0, TextAnchor.MiddleLeft);
            cap.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var crt = (RectTransform)cap;
            crt.anchorMin = new Vector2(0, 0);
            crt.anchorMax = new Vector2(1, 0);
            crt.pivot = new Vector2(0.5f, 0);
            crt.sizeDelta = new Vector2(-40, 90);
            crt.anchoredPosition = new Vector2(0, 6);
            var title = Ui.Label(cap, house.Name, 40, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(title.gameObject, -1, 80, 1);
            var holder = Ui.Rect(cap, "Bar");
            Ui.Size(holder.gameObject, 240, 28, 0);
            Ui.Bar(holder, 20, Theme.Gold, Theme.NavyDeep)(Home.Progress(p, house));
            ((RectTransform)holder.GetChild(0)).Stretch();
            var pct = Ui.Label(cap, Loc.Pct(Mathf.RoundToInt(Home.Progress(p, house) * 100)), 34, Theme.Ink, TextAnchor.MiddleRight, true);
            Ui.Size(pct.gameObject, 100, 80, 0);
            if (tap != null)
            {
                var b = frame.gameObject.AddComponent<Button>();
                b.targetGraphic = frame;
                frame.gameObject.AddComponent<PressFx>().Pressed = 0.97f;
                b.onClick.AddListener(() => { Audio.Click(); tap(); });
            }
        }

        /// <summary>
        /// Sahne ışığı: sol üstten sıcak pencere ışığı, alttan ortam gölgesi ve kenar karartması — tüm mekânlarda aynı
        /// ışık yönü (düz çizim hissini kırar, derinlik verir). Toz zerrecikleri ışık huzmesinde süzülür.
        /// </summary>
        public static void Light(RectTransform pic)
        {
            if (pic == null) return;
            if (Art.Glow != null)
            {
                var sun = Ui.Icon(pic, Art.Glow, 0, new Color(1f, 0.86f, 0.55f, 0.42f));
                var srt = sun.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2(0.18f, 0.92f);
                srt.sizeDelta = new Vector2(900, 900);
                Fx.Breathe(sun.transform, 0.05f, 4.5f);
            }
            if (Art.Vignette != null)
            {
                var vig = Ui.Icon(pic, Art.Vignette, 0, new Color(1, 1, 1, 0.55f));
                vig.preserveAspect = false;
                vig.rectTransform.Stretch();
            }
            for (int i = 0; i < 6 && Art.Glow != null; i++)
            {
                var mote = Ui.Icon(pic, Art.Glow, 0, new Color(1f, 0.93f, 0.75f, 0.5f));
                var m = mote.rectTransform;
                m.anchorMin = m.anchorMax = new Vector2(0.15f + 0.12f * i, 0.55f + 0.05f * (i % 3));
                float sz = 14 + 5 * (i % 3);
                m.sizeDelta = new Vector2(sz, sz);
                float ph = i * 0.7f, dur = 5f + i * 0.9f;
                void Drift()
                {
                    if (m == null) return;
                    Fx.To(m, dur, Ease.Linear, k =>
                    {
                        m.anchoredPosition = new Vector2(Mathf.Sin((k + ph) * Mathf.PI * 2) * 24, Mathf.Lerp(-40, 60, k));
                        var c = mote.color; c.a = 0.5f * Mathf.Sin(k * Mathf.PI); mote.color = c;
                    }, Drift, 0, "mote");
                }
                Drift();
            }
        }

        /// <summary>Alan görseli (eski + yeni katman). Dönen: yeni katman (opaklığı animasyonla değiştirmek için).</summary>
        public static Image Area(RectTransform parent, House house, int area, float restored)
        {
            string key = house.AreaArt[Mathf.Clamp(area, 0, house.AreaArt.Length - 1)];
            var oldImg = Ui.Icon(parent, Art.Area(key, false), 0);
            oldImg.preserveAspect = false;
            oldImg.rectTransform.Stretch();
            var newImg = Ui.Icon(parent, Art.Area(key, true), 0);
            newImg.preserveAspect = false;
            newImg.rectTransform.Stretch();
            newImg.color = new Color(1, 1, 1, restored);
            if (oldImg.sprite == null) oldImg.color = Theme.Sand;
            return newImg;
        }
    }

    /// <summary>
    /// 5 · Ev: mekân seçici, alan sekmeleri, alanın canlı görseli ve o alanın görev kartları. Görev yapılınca görsel
    /// onarılmış hâline doğru renklenir; alan ve mekân tamamlanınca kutlama. Yeni mekân açılınca Nine tanıtır.
    /// </summary>
    public sealed class DecorScreen : UiScreen
    {
        private House _house;
        private int _area;
        private string _select;          // alt kartta seçili görev (stil önizleme / odak)
        private RoomView _room;
        private RectTransform _strip, _card, _sceneHolder;

        public DecorScreen(House house = null, int area = -1, string select = null) { _house = house; _area = area; _select = select; }

        public override void OnClose() { PostFx.Calm = false; }

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            if (_house == null) _house = Home.CurrentHouse(p);
            var next = Home.NextTask(p);
            if (_area < 0) _area = next != null && next.House == _house.Id ? Array.IndexOf(_house.Areas, next.Area) : 0;

            // Uzak oda görselleri: eksikse arka planda indir, bitince ekranı yenile (bu arada 2D çizim gösterilir)
            if (!RoomAssets.HouseReady(_house))
            {
                var hh = _house; int ar = _area;
                app.Nav.Toast("Oda görselleri hazırlanıyor…", 2f);
                RoomAssets.EnsureHouse(app, hh, ok =>
                {
                    if (ok && app.Nav.Current is DecorScreen ds && ds._house == hh) app.Nav.Show(new DecorScreen(hh, ar));
                });
            }

            PostFx.Calm = true;
            var v = Ui.VStack(root, 0, 0).Stretch();
            var header = Ui.Header(v, _house.Name, app.GoHome);
            if (app.Config.AlbumOn)
            {
                // albüm sayacı odanın kendi koleksiyonu (12) — toplam 60 ilk gün "çok uzun yol" dedirtiyordu
                int aIdx = Mathf.Clamp(_area, 0, _house.Areas.Length - 1);
                var roomTasks = _house.Tasks.Skip(aIdx * 4).Take(4).ToList();
                int ao = roomTasks.Sum(t => Enumerable.Range(0, 3).Count(i => Decor.Owns(p, t, i)));
                int at = roomTasks.Count * 3;
                var ab = Ui.Button(header, Loc.T($"Albüm {ao}/{at}"), () => app.Nav.Show(new AlbumScreen(_house)), Theme.Panel, Theme.Ink, 80, 26, 190);
                _albumLabel = Ui.ButtonLabel(ab);
                // Paylaş (16.12): odanın ekran görüntüsü sistem paylaşım sayfasıyla; 18 altı için önce ebeveyn onayı
                Ui.Button(header, Loc.T("Paylaş"), () =>
                {
                    void Go() => app.StartCoroutine(KilimShare.ShareScreen(Loc.T("Nine'nin evini kilimlerle canlandırıyorum! Kilim: Desen Bulmacası"),
                        ok => app.Analytics.Track("share_room", ("ok", ok ? "1" : "0"), ("level", p.CurrentLevel))));
                    if (p.Age == AgeBand.Adult) Go(); else app.ParentGate(Go, "share");
                }, Theme.Panel, Theme.Ink, 80, 26, 150);
            }
            // Coin bakiyesi de görünsün: 2./3. süs stilleri coinle alınıyor (geri bildirim: satın alırken toplam coin görünmüyordu).
            // Harcayınca sayaç akar ve "−300" süzülür (CoinPill).
            Ui.CoinPill(header, app, 230, 80);
            Ui.IlmekPill(header, app);
            app.Analytics.Track("decor_viewed", ("room", _house.Areas[Mathf.Clamp(_area < 0 ? 0 : _area, 0, _house.Areas.Length - 1)]), ("house", _house.Id));

            var body = Ui.VStack(v, 12, 18);
            Ui.Size(body.gameObject, -1, -1, -1, 1);

            // Mekân seçici (açılmış olanlar)
            // + merak: sıradaki kilitli mekân ve en sondaki Köy Meydanı kilitli olarak görünür (hedef göster, gizleme).
            var unlocked = Home.Houses.Where(h => Home.IsUnlocked(p, h)).ToList();
            var teased = new System.Collections.Generic.List<House>();
            if (unlocked.Count < Home.Houses.Count) teased.Add(Home.Houses[unlocked.Count]);
            var village = Home.Houses.FirstOrDefault(h => h.Id == Village.HouseId);
            if (village != null && !unlocked.Contains(village) && !teased.Contains(village)) teased.Add(village);
            {
                var hs = Ui.HStack(body, 10, 0, TextAnchor.MiddleCenter, 72);
                foreach (var h in unlocked)
                {
                    var hh = h;
                    var hb = Ui.Button(hs, Home.IsComplete(p, h) ? $"{h.Name} ✓" : h.Name, () => app.Nav.Show(new DecorScreen(hh)),
                        h == _house ? Theme.Gold : Theme.Panel, Theme.Ink, 72, 26);
                    Ui.Fit(Ui.ButtonLabel(hb), 0.6f);
                }
                foreach (var h in teased)
                {
                    var prev = Home.Houses[Home.Houses.IndexOf(h) - 1];
                    string why = Loc.T($"{h.Name}: {prev.Name} bitince açılır");
                    string hid = h.Id;
                    var lb = Ui.Button(hs, Loc.T(h.Name), () => { app.Analytics.Track("locked_tap", ("what", "house_" + hid), ("level", p.CurrentLevel)); app.Nav.Toast(why, 2.2f); }, Theme.Neutral, Theme.Muted, 72, 26);
                    Ui.Fit(Ui.ButtonLabel(lb), 0.6f);
                }
            }

            // Oda şeridi: küçük canlı oda resimleri + ilerleme
            _strip = Ui.HStack(body, 10, 0, TextAnchor.MiddleCenter, 150, "RoomStrip");
            BuildStrip();

            // Sahne: büyük 2.5D oda (kaydırınca oda değişir)
            _sceneHolder = Ui.Rect(body, "Scene");
            Ui.Size(_sceneHolder.gameObject, -1, 1000, -1, 0);   // kare sahne ekran genişliğinde; boş şerit yok
            var frame = _sceneHolder.gameObject.AddComponent<Image>();
            frame.color = Theme.WithAlpha(Theme.Cream, 0.0f);
            frame.raycastTarget = true;
            var swipe = _sceneHolder.gameObject.AddComponent<SwipeArea>();
            swipe.OnSwipe = dir =>
            {
                int to = Mathf.Clamp(_area + dir, 0, _house.Areas.Length - 1);
                if (to != _area) { Audio.Click(); app.Nav.Show(new DecorScreen(_house, to)); }
            };
            if (RoomView.HasArt(_house, _area)) _room = RoomView.Create(_sceneHolder, _house, _area, p, t => SelectTask(t, true));
            else HouseView.Area(Ui.Rect(_sceneHolder, "Pic").Stretch(), _house, _area, Home.DoneInArea(p, _house, _area) / 4f);
            // oda adı rozeti
            var tag = Ui.Box(_sceneHolder, "AreaTag", Theme.WithAlpha(Theme.NavyDeep, 0.78f));
            Ui.Round(tag, 1f, Art.Pill);
            tag.raycastTarget = false;
            var trt = (RectTransform)tag.transform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 1f);
            trt.sizeDelta = new Vector2(420, 64);
            trt.anchoredPosition = new Vector2(0, -6);
            int doneHere = Home.DoneInArea(p, _house, _area);
            var tt = Ui.Label(tag.transform, $"{_house.Areas[_area]} · {doneHere}/4", 32, Color.white, TextAnchor.MiddleCenter, true);
            _areaTag = tt;
            ((RectTransform)tt.transform).Stretch(0, 0, 0, 2);
            // 3B gezinti: odanın içinde dön, sağdan/soldan bak (ev 3. aşama)
            string key3 = _house.AreaArt[Mathf.Clamp(_area, 0, _house.AreaArt.Length - 1)];
            if (app.Config.Room3DOn && Room3D.Has(key3))
            {
                // 3B model odanın bitmiş hâli: yarım odada 2D (eski hâl) ile 3B (yeni hâl) farklı görünüyordu › oda bitince açılır
                bool ready3 = doneHere >= 4;
                var b3 = Ui.Button(_sceneHolder, ready3 ? "3B gez" : "3B · oda bitince",
                    () => { if (ready3) Room3DModal.Show(app, _house, _area); else app.Nav.Toast(Loc.T("Oda tamamlanınca 3B gezebilirsin."), 2f); },
                    ready3 ? Theme.Ink : Theme.WithAlpha(Theme.Ink, 0.55f), Theme.Gold, 74, ready3 ? 30 : 24);
                var brt3 = (RectTransform)b3.transform;
                var ble3 = b3.GetComponent<LayoutElement>() ?? b3.gameObject.AddComponent<LayoutElement>();
                ble3.ignoreLayout = true;
                brt3.anchorMin = brt3.anchorMax = brt3.pivot = new Vector2(1f, 0f);
                brt3.sizeDelta = new Vector2(ready3 ? 230 : 290, 74);
                brt3.anchoredPosition = new Vector2(-16, 16);
                if (ready3) Fx.Shimmer(b3.targetGraphic, 3f, 0.5f);
            }

            // Alt kart: seçili görev / sıradaki iş / stil önizleme
            _card = Ui.Card(body, 10, 22, Theme.Cream);
            Ui.Size(_card.gameObject, -1, 360, -1, 1);
            Ui.Soft(_card.GetComponent<Image>(), 10);
            Ui.Size(_card.gameObject, -1, 300);
            BuildCard();

            if (!p.HousesIntroduced.Contains(_house.Id) && Home.IsUnlocked(p, _house))
            {
                p.HousesIntroduced.Add(_house.Id);
                app.Save();
                App.Delay(0.35f, () => Intro(_house));
            }
        }

        private Text _areaTag, _albumLabel;

        /// <summary>Başlıktaki "Albüm 3/12": iş yapınca ya da süs alınca hemen güncellenir (eskiden ekrandan çıkıp girince).</summary>
        private void RefreshAlbum()
        {
            if (_albumLabel == null || _house == null) return;
            var p = App.Profile;
            int aIdx = Mathf.Clamp(_area, 0, _house.Areas.Length - 1);
            var roomTasks = _house.Tasks.Skip(aIdx * 4).Take(4).ToList();
            int ao = roomTasks.Sum(t => Enumerable.Range(0, 3).Count(i => Decor.Owns(p, t, i)));
            string txt = Loc.T($"Albüm {ao}/{roomTasks.Count * 3}");
            if (_albumLabel.text == txt) return;
            _albumLabel.text = txt;
            Fx.Pop(_albumLabel.transform.parent, 1.12f, 0.3f);
        }

        private void BuildStrip()
        {
            if (_areaTag != null) _areaTag.text = $"{Loc.T(_house.Areas[_area])} · {Home.DoneInArea(App.Profile, _house, _area)}/4";
            var app = App;
            var p = app.Profile;
            Ui.Clear(_strip);
            for (int i = 0; i < _house.Areas.Length; i++)
            {
                int idx = i;
                int done = Home.DoneInArea(p, _house, i);
                bool sel = i == _area;
                Button b = null;
                b = Ui.Button(_strip, "", () =>
                {
                    bool lockedNow = Home.DoneInArea(p, _house, idx) == 0 && Home.NextTask(p) is HomeTask nn && nn.House == _house.Id && idx > Array.IndexOf(_house.Areas, nn.Area);
                    if (lockedNow) { app.Nav.Toast(Loc.T($"{_house.Areas[Mathf.Max(0, idx - 1)]} bitince açılır.")); Fx.Shake((RectTransform)b.transform, 8, 0.25f); return; }
                    if (idx != _area) app.Nav.Show(new DecorScreen(_house, idx));
                }, sel ? Theme.Gold : Theme.Panel, Theme.Ink, 150, 20);
                var thumb = Ui.Rect(b.transform, "Thumb").Stretch(6, 6, 6, 40);
                thumb.gameObject.AddComponent<RectMask2D>();
                string key = _house.AreaArt[i];
                var nextT = Home.NextTask(p);
                int nextArea = nextT != null && nextT.House == _house.Id ? Array.IndexOf(_house.Areas, nextT.Area) : (Home.IsComplete(p, _house) ? 99 : -1);
                bool locked = done == 0 && i > nextArea;
                var tex = RoomView.Tex($"rooms/{key}/base_{(done > 0 ? "new" : "old")}");
                if (tex != null)
                {
                    var ri = Ui.Rect(thumb, "Img").gameObject.AddComponent<RawImage>();
                    ri.texture = tex;
                    ri.raycastTarget = false;
                    ri.uvRect = new Rect(0.08f, 0.06f, 0.84f, 0.84f);
                    var aspect = ri.gameObject.AddComponent<AspectRatioFitter>();
                    aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    aspect.aspectRatio = 1f;
                    if (locked) ri.color = new Color(0.25f, 0.2f, 0.17f, 0.55f);   // silüet
                }
                if (locked)
                {
                    var lk = Ui.Icon(thumb, Art.Lock, 54, Color.white);
                    var lkr = (RectTransform)lk.transform;
                    lkr.anchorMin = lkr.anchorMax = new Vector2(0.5f, 0.5f);
                    lkr.sizeDelta = new Vector2(54, 54);
                }
                var lbl = Ui.Label(b.transform, locked ? Loc.T("Kilitli") : done == 4 ? "✓" : $"{done}/4", 28, done == 4 ? Theme.Ok : locked ? Theme.Muted : Theme.Ink, TextAnchor.MiddleCenter, true);
                var lrt = (RectTransform)lbl.transform;
                lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 0);
                lrt.pivot = new Vector2(0.5f, 0); lrt.sizeDelta = new Vector2(0, 38); lrt.anchoredPosition = new Vector2(0, 4);
                bool hasNext = Home.NextTask(p) is HomeTask nt && nt.House == _house.Id && nt.Area == _house.Areas[i];
                if (hasNext && Home.CanDo(p, Home.NextTask(p))) Ui.Badge(b.transform, "!", Theme.Primary);
                if (sel) Fx.Pop(b.transform, 1.06f, 0.3f);
            }
        }

        private void SelectTask(HomeTask t, bool focus)
        {
            _select = t.Id;
            BuildCard();
            if (focus) _room?.Focus(t.Id, 1.18f, 1.0f);
            Haptic.Light();
        }

        private HomeTask _previewTask;   // satın alınmamış varyant önizlemesi açık olan eşya

        /// <summary>Açık önizlemeyi kapatır: eşya oyuncunun seçtiği varyanta döner (başka eşyaya geçince takılı kalmasın).</summary>
        private void EndPreview()
        {
            if (_previewTask == null) return;
            var t = _previewTask; _previewTask = null;
            _room?.PreviewStyle(t, Decor.SelectedIndex(App.Profile, t), quiet: true);
        }

        private void BuildCard()
        {
            var app = App;
            var p = app.Profile;
            EndPreview();
            RefreshAlbum();
            Ui.Clear(_card);
            var tasks = _house.Tasks.Skip(_area * 4).Take(4).ToList();
            var next = Home.NextTask(p);
            HomeTask focus = tasks.FirstOrDefault(t => t.Id == _select) ?? (tasks.Contains(next) ? next : tasks.LastOrDefault(t => p.HomeTasksDone.Contains(t.Id) && t.Styles != null) ?? tasks.Last());

            // Ev bitti: sıradaki eve kalıcı geçiş düğmesi (kutlama penceresinde "burada kal" seçilse de yol açık)
            if (Home.IsComplete(p, _house))
            {
                int hi = Home.Houses.IndexOf(_house);
                var nh = hi + 1 < Home.Houses.Count ? Home.Houses[hi + 1] : null;
                if (nh != null) Ui.Button(_card, Loc.T($"{nh.Name} ›"), () => app.Nav.Show(new DecorScreen(nh)), Theme.NavyDeep, Theme.Gold, 90, 34);
                else if (Loom.Unlocked(p)) Ui.Button(_card, Loc.T("Kilim Tezgâhı") + " ›", () => app.Nav.Show(new LoomScreen()), Theme.NavyDeep, Theme.Gold, 90, 34);
            }

            // görev ilerlemesi: biten dilimler yeşil ✓, sıradaki altın (nabız), kalanlar gri — tek bakışta "neredeyim"
            int doneCount = tasks.Count(t => p.HomeTasksDone.Contains(t.Id));
            var prog = Ui.HStack(_card, 8, 0, TextAnchor.MiddleCenter, 76);
            foreach (var t in tasks)
            {
                var task = t;
                bool done = p.HomeTasksDone.Contains(t.Id);
                bool isNext = t == next;
                var bg = done ? Theme.Ok : isNext ? Theme.Gold : Theme.Locked;
                var seg = Ui.Button(prog, done ? "✓" : isNext ? "Sıradaki" : "", () => SelectTask(task, done || isNext), bg, done || isNext ? Theme.OnAccent : Theme.Ink, 76, 34);
                if (t == focus) Ui.Gloss(seg.targetGraphic as Image, 0.8f);
                if (isNext) Fx.Pulse(seg.targetGraphic, Theme.Gold, Theme.Hex("F3D27A"), 0.9f);
            }
            Ui.Label(_card, Loc.T($"{doneCount}/4 tamamlandı"), 36, doneCount == 4 ? Theme.Ok : Theme.Muted, TextAnchor.MiddleCenter, true, 44);
            // Köy Meydanı: yapının kalıcı avantajı (kilitliyken de görünür: neden ilmek biriktireyim?)
            if (_house.Id == Village.HouseId && Village.PerkText.TryGetValue(_house.AreaArt[_area], out var perk))
            {
                string key = _house.AreaArt[_area];
                int lvl = Village.Level(p, key);
                string shown = lvl >= 1 ? Loc.T(Village.LevelText(key, lvl)) : Loc.T(perk);
                string head = lvl >= 1 ? "✓ " + Loc.T($"Seviye {lvl}") + " · " : Loc.T("Bitince açılır") + ": ";
                var pl = Ui.Label(_card, head + shown, 28, lvl >= 1 ? Theme.Ok : Theme.Primary, TextAnchor.MiddleCenter, true, 40);
                Ui.Fit(pl, 0.6f);
                // Köy bitince de hedef sürsün: yapı coinle seviye 3'e kadar gelişir
                int cost = Village.NextCost(p, key);
                if (cost > 0)
                {
                    var nl = Ui.Label(_card, Loc.T("Sonraki seviye") + ": " + Loc.T(Village.LevelText(key, lvl + 1)), 26, Theme.Muted, TextAnchor.MiddleCenter, false, 36);
                    Ui.Fit(nl, 0.6f);
                    bool can = Village.CanUpgrade(p, key);
                    var ub = Ui.Button(_card, Loc.T($"Geliştir · Seviye {lvl + 1}") + " · " + Fmt.N(cost) + " coin", () =>
                    {
                        if (!Village.CanUpgrade(p, key)) { app.Nav.Toast(Loc.T($"{Fmt.N(cost)} coin gerekli")); return; }
                        app.Nav.Confirm(Loc.T("Yapıyı geliştir"), Loc.T(Village.LevelText(key, lvl + 1)) + "\n" + Fmt.N(cost) + " coin", Loc.T("Geliştir"), () =>
                        {
                            if (!Village.Upgrade(p, key)) return;
                            app.Save();
                            app.Analytics.Track("village_upgrade", ("perk", key), ("level", Village.Level(p, key)), ("coins", cost));
                            Audio.Play("unlock");
                            Haptic.Light();
                            Fx.Confetti(app.Nav.Overlay, Vector2.zero, 50, 0.9f);
                            app.Nav.Toast(Loc.T($"Seviye {Village.Level(p, key)}") + "!");
                            BuildCard();
                        }, Loc.T("Vazgeç"), null);
                    }, can ? Theme.Gold : Theme.Locked, Theme.Ink, 84, 32);
                    if (can) Fx.Breathe(ub.transform, 0.02f, 1.6f);
                }
                else if (lvl >= Village.MaxLevel)
                    Ui.Label(_card, Loc.T("En yüksek seviye"), 26, Theme.Gold, TextAnchor.MiddleCenter, true, 34);
            }
            else if (_house.Id == Cappadocia.HouseId && Cappadocia.PerkText.TryGetValue(_house.AreaArt[_area], out var kperk))
            {
                var kl = Ui.Label(_card, (doneCount == 4 ? "✓ " : Loc.T("Bitince açılır") + ": ") + Loc.T(kperk), 28, doneCount == 4 ? Theme.Ok : Theme.Primary, TextAnchor.MiddleCenter, true, 40);
                Ui.Fit(kl, 0.6f);
            }

            bool fDone = p.HomeTasksDone.Contains(focus.Id);
            var row = Ui.HStack(_card, 12, 0, TextAnchor.MiddleLeft, 70);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var title = Ui.Label(row, focus.Title, 38, fDone ? Theme.Muted : Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(title.gameObject, -1, 70, 1);
            Ui.Fit(title, 0.6f);
            if (fDone)
            {
                Ui.Label(row, "✓", 52, Theme.Ok, TextAnchor.MiddleCenter, true);
                // Sıradaki iş (17.12): biten işin süs kartındayken sıradaki işe tek, belirgin düğmeyle geçilir. Eskiden yalnız
                // üstteki küçük "Sıradaki" dilimi vardı; oyuncu süs seçeneklerinde kalıyor, sıradaki işi arıyordu.
                if (next != null && next.House == _house.Id)
                {
                    bool can = Home.CanDo(p, next);
                    int nextArea = Array.IndexOf(_house.Areas, next.Area);
                    var nb = Ui.Button(row, Loc.T("Sıradaki iş") + " ›", () =>
                    {
                        if (nextArea != _area) app.Nav.Show(new DecorScreen(_house, nextArea));
                        else SelectTask(next, true);
                    }, can ? Theme.Primary : Theme.Panel, can ? Theme.OnAccent : Theme.Ink, 70, 30, 300);
                    if (can) Fx.Breathe(nb.transform, 0.03f, 1.4f);
                }
            }
            else
            {
                var ic = Ui.Icon(row, Art.Ilmek, 52);
                Ui.Size(ic.gameObject, 52, 52, 0);
                var c = Ui.Label(row, Home.CostOf(focus).ToString(), 42, Theme.Ink, TextAnchor.MiddleLeft, true);
                Ui.Size(c.gameObject, 56, 70, 0);
            }

            if (fDone)
            {
                // Dekor varyantları: sahip olunana geçiş ücretsiz, diğerleri coinle (önce önizleme, sonra onay)
                var variants = Decor.Variants(focus);
                var styles = Ui.HStack(_card, 10, 0, TextAnchor.MiddleCenter, 230);
                int selIdx = Decor.SelectedIndex(p, focus);
                for (int i = 0; i < variants.Length; i++)
                {
                    int si = i;
                    bool own = Decor.Owns(p, focus, i);
                    bool sel = own && i == selIdx;
                    int price = Decor.Price(app.Config, focus, i, p);
                    string label = "";
                    Button btn = null;
                    btn = Ui.Button(styles, label, () =>
                    {
                        if (Decor.Owns(p, focus, si) || price <= 0)   // bedava varyant da tek dokunuşla seçilir
                        {
                            if (Decor.Owns(p, focus, si) && Decor.SelectedIndex(p, focus) == si) { Fx.Pop(btn.transform, 1.06f, 0.2f); return; }
                            Decor.SelectOrBuy(p, app.Config, focus, si, out _);
                            app.Save();
                            _room?.PreviewStyle(focus, si);
                            Audio.Play("match", 0.7f);
                            Haptic.Light();
                            BuildCard();
                            return;
                        }
                        if (!app.Config.DecorOn) { app.Nav.Toast("Bu varyant şu an satışta değil."); return; }
                        if (_previewTask != null && _previewTask != focus) EndPreview();
                        _room?.PreviewStyle(focus, si);   // önce gör: sahne karartılmaz
                        _previewTask = focus;
                        ShowBuyBar(focus, si, variants[si], price);
                    }, sel ? Theme.Gold : own ? Theme.Panel : Theme.Neutral, Theme.Ink, 214, 26);
                    // Varyant kartı: eşyanın o varyanttaki resmi + ad + büyük fiyat (ne aldığını görsün)
                    var tex = RoomView.VariantTexture(_house, _area, focus, i, out var tint);
                    if (tex != null)
                    {
                        var im = Ui.Rect(btn.transform, "Thumb").Stretch(10, 52, 10, 58).gameObject.AddComponent<RawImage>();
                        im.texture = tex; im.color = tint; im.raycastTarget = false;
                        var af = im.gameObject.AddComponent<AspectRatioFitter>();
                        af.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                        af.aspectRatio = tex.width > 0 ? (float)tex.width / Mathf.Max(1, tex.height) : 1f;
                    }
                    // Ad üstte (kart içinde, sığmazsa küçülür), altta durum: seçili / sahipsin / fiyat (16.12: köşe rozeti
                    // dar Android ekranlarda "Yeşi'" diye kesiliyordu)
                    var nl = Ui.Label(btn.transform, Loc.T(variants[i]), 28, Theme.Ink, TextAnchor.MiddleCenter, true, 48);
                    var nrt = (RectTransform)nl.transform;
                    nrt.anchorMin = new Vector2(0, 1); nrt.anchorMax = new Vector2(1, 1); nrt.pivot = new Vector2(0.5f, 1);
                    nrt.sizeDelta = new Vector2(-16, 48); nrt.anchoredPosition = new Vector2(0, -6);
                    nl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    Ui.Fit(nl, 0.55f);
                    string under = sel ? "✓ " + Loc.T("Seçili") : own || price <= 0 ? Loc.T("Seç") : app.Config.DecorOn ? $"● {Fmt.N(price)}" : Loc.T("Kapalı");
                    var ul = Ui.Label(btn.transform, under, own ? 28 : 34, own ? Theme.Ink : Theme.Primary, TextAnchor.LowerCenter, true, 56);
                    var urt = (RectTransform)ul.transform;
                    urt.anchorMin = new Vector2(0, 0); urt.anchorMax = new Vector2(1, 0); urt.pivot = new Vector2(0.5f, 0);
                    urt.sizeDelta = new Vector2(-12, 56); urt.anchoredPosition = new Vector2(0, 6);
                    Ui.Fit(ul, 0.6f);
                }
            }
            else if (!fDone && focus == next)
            {
                if (Home.CanDo(p, focus))
                {
                    var b = Ui.Button(_card, "Yap", () => DoTask(focus), Theme.Primary, Theme.OnAccent, 104, 44);
                    Fx.Breathe(b.transform, 0.03f, 1.4f);
                    // İlk ev ziyareti (15.12): Nine ilk tamiri gösterir, bir kez
                    var brt = (RectTransform)b.transform;
                    // Yalnız evde henüz hiç iş yapılmadıysa (videoda 3 iş bittikten sonra "ilk işi birlikte yapalım" çıkıyordu)
                    if (p.HomeTasksDone.Count > 0 && !Coach.Seen(app, "decor_first")) { p.CoachSeen.Add("decor_first"); app.Save(); }
                    app.Delay(0.9f, () =>
                    {
                        if (app.Nav.Current != this || app.Nav.HasModal || brt == null || p.HomeTasksDone.Count > 0) return;
                        Coach.Run(app, "decor_first", new System.Collections.Generic.List<Coach.Step>
                        {
                            new Coach.Step(brt, Loc.T("Nine'nin evi"), Loc.T("Kazandığın ilmeklerle evi onarırsın. İlk işi birlikte yapalım: \"Yap\"a dokun.")),
                        }, () => { });
                    });
                }
                else
                {
                    var r2 = Ui.HStack(_card, 12, 0, TextAnchor.MiddleCenter, 100);
                    Ui.Label(r2, $"{Home.CostOf(focus) - p.Wallet.Ilmek} ilmek daha", 32, Theme.Muted);
                    Ui.Button(r2, "Oyna ▶", () => app.StartLevel(p.CurrentLevel), Theme.Primary, Theme.OnAccent, 100, 38);
                }
            }
            else if (!fDone) Ui.Label(_card, "Sırada bekliyor", 30, Theme.Muted, TextAnchor.MiddleCenter, false, 60);
            else Ui.Label(_card, $"Nine: \"{focus.NineNote}\"", 30, Theme.Muted, TextAnchor.MiddleCenter, false, 70);
        }

        private GameObject _buyBar;

        /// <summary>Karartmasız satın alma şeridi: sahne önizlemesi görünür kalır.</summary>
        private void ShowBuyBar(HomeTask focus, int si, string variant, int price)
        {
            var app = App;
            var p = app.Profile;
            if (_buyBar != null) UnityEngine.Object.Destroy(_buyBar);
            var bar = Ui.HStack(_card, 12, 10, TextAnchor.MiddleCenter, 110);
            bar.SetAsFirstSibling();
            _buyBar = bar.gameObject;
            var bg = bar.gameObject.AddComponent<Image>();
            bg.color = Theme.WithAlpha(Theme.Gold, 0.25f);
            Ui.Round(bg, 1.2f);
            var col = Ui.VStack(bar, 0, 0, TextAnchor.MiddleLeft);
            Ui.Size(col.gameObject, -1, 96, 1);
            var lab = Ui.Label(col, Loc.T($"{variant} · ● {Fmt.N(price)}"), 34, Theme.Ink, TextAnchor.MiddleLeft, true, 46);
            Ui.Fit(lab, 0.6f);
            // Bakiye: alırsan ne kalır / ne kadar eksik — karar anında görünsün
            int have = p.Wallet.Coins;
            var bal = Ui.Label(col, have >= price ? Loc.T($"Bakiyen ● {Fmt.N(have)} › kalan ● {Fmt.N(have - price)}") : Loc.T($"Bakiyen ● {Fmt.N(have)} · eksik ● {Fmt.N(price - have)}"),
                               26, have >= price ? Theme.Muted : Theme.Primary, TextAnchor.MiddleLeft, false, 36);
            Ui.Fit(bal, 0.6f);
            void Restore() { _previewTask = null; _room?.PreviewStyle(focus, Decor.SelectedIndex(p, focus)); if (_buyBar != null) UnityEngine.Object.Destroy(_buyBar); }
            Ui.Button(bar, "Vazgeç", Restore, Theme.Panel, Theme.Ink, 90, 30, 200);
            Ui.Button(bar, "Al", () =>
            {
                var r = Decor.SelectOrBuy(p, app.Config, focus, si, out var cost);
                if (r == Decor.BuyResult.NotEnoughCoins) { Restore(); CoinPacks.Show(app, price - p.Wallet.Coins, () => BuildCard()); return; }
                if (r != Decor.BuyResult.Bought) { Restore(); return; }
                _previewTask = null;   // alındı: önizleme artık seçim
                app.Analytics.Track("decor_purchased", ("room", focus.Area), ("slot", focus.Id), ("variant", si), ("cost", cost));
                app.Save();
                Audio.Play("unlock");
                Fx.Confetti(_sceneHolder, Vector2.zero, 30, 0.8f);
                CheckAlbum();
                BuildCard();
            }, Theme.Primary, Theme.OnAccent, 90, 34, 200);
            Fx.PopIn((RectTransform)bar, 0.25f);
        }

        private void CheckAlbum()
        {
            var app = App;
            var (o, tot) = Decor.Album(app.Profile, _house);
            app.Analytics.Track("album_progress", ("house", _house.Id), ("owned", o), ("total", tot));
            if (!app.Config.AlbumOn) return;
            int c = Decor.AlbumReward(app.Profile, app.Config, _house);
            if (c <= 0) return;
            app.Save();
            app.Nav.Confirm(Loc.T($"{_house.Name} albümü tamam!"), Loc.T($"Nine'nin Albümü rozeti ve ● {c} coin senin."), "Harika", null, null, null);
            Fx.Confetti(app.Nav.Overlay, Vector2.zero, 80, 1.2f);
        }

        private void Intro(House h)
        {
            var card = App.Nav.Modal();
            var pic = Ui.Rect(card, "Pic");
            Ui.Size(pic.gameObject, -1, 520);
            if (RoomView.HasArt(h, 0)) RoomView.Create(pic, h, 0, App.Profile, null, interactive: false, preview: true);
            else { pic.gameObject.AddComponent<RectMask2D>(); HouseView.Area(pic, h, 0, 1f); }
            Ui.Label(card, h.Name, 60, Theme.Primary, TextAnchor.MiddleCenter, true);
            HomeScreen.NineSays(card, h.Intro, 140);
            Ui.Button(card, "Başlayalım", () => App.Nav.Close(card));
            Audio.Play("unlock");
        }

        /// <summary>QA (tanıtım videosu): alandaki kalan görevleri sırayla, aynı kamera açısından yapar.</summary>
        public void QaRepairAll(float gap = 3.2f)
        {
            void Step()
            {
                if (Closed) return;
                if (App.Nav.HasModal) { App.Delay(0.5f, Step); return; }
                var t = _house.Tasks.Skip(_area * 4).Take(4).FirstOrDefault(x => !App.Profile.HomeTasksDone.Contains(x.Id));
                if (t == null) return;
                if (App.Meta.Wallet.Ilmek < Home.CostOf(t)) App.Meta.Wallet.AddIlmek(Home.CostOf(t) + 5);
                SelectTask(t, false);
                App.Delay(1.0f, () => { if (Closed) return; DoTask(t); App.Delay(gap, Step); });
            }
            App.Delay(2.5f, Step);
        }

        private void DoTask(HomeTask t)
        {
            var app = App;
            var p = app.Profile;
            if (!Home.Do(p, t, null)) return;
            app.Analytics.Track("task_done", ("house", t.House), ("area", t.Area), ("task", t.Id), ("style", p.HomeStyles.TryGetValue(t.Id, out var st) ? st : ""));
            app.Save();
            Audio.Play("unlock");
            Haptic.Medium();
            _room?.Reveal(t);
            // Ödül anı: kamera eşyaya yakınlaşır, konfeti, büyük "+1/4"
            app.Delay(0.35f, () =>
            {
                if (_room == null || _sceneHolder == null) return;
                _room.Focus(t.Id, 1.25f, 1.4f);
                Fx.Confetti(_sceneHolder, new Vector2(0, 80), 40, 0.9f);
                Fx.FloatText(_sceneHolder, new Vector2(0, -60), $"+1 · {Home.DoneInArea(app.Profile, _house, _area)}/4", Theme.Gold, 96);
                Juice.Impact(0.7f, new Color(1f, 0.92f, 0.72f));
            });
            _select = t.Id;
            BuildCard();
            BuildStrip();
            bool areaDone = Home.DoneInArea(p, _house, _area) == 4;
            bool houseDone = Home.IsComplete(p, _house);
            app.Delay(1.9f, () =>
            {
                if (houseDone)
                {
                    int i = Home.Houses.IndexOf(_house);
                    var nextHouse = i + 1 < Home.Houses.Count ? Home.Houses[i + 1] : null;
                    // İki seçenek: yeni eve geç ya da burada kal (varyantları almaya fırsat — coin harcanan an kaçmasın)
                    app.Nav.Confirm($"{_house.Name} tamamlandı!", nextHouse != null ? $"Sırada: {nextHouse.Name}. İstersen önce odaları dilediğin gibi süsle." : "Bütün evleri onardın. Nine seninle gurur duyuyor!",
                        nextHouse != null ? Loc.T($"{nextHouse.Name}'ne geç") : "Harika", () => { if (nextHouse != null) app.Nav.Show(new DecorScreen(nextHouse)); },
                        nextHouse != null ? "Burada kal, süslemeye devam" : null, null);
                    Fx.Confetti(app.Nav.Overlay, new Vector2(0, 200), 80, 1.2f);
                }
                else if (areaDone)
                {
                    Fx.Confetti(app.Nav.Overlay, Vector2.zero, 60, 1.2f);   // oda bitti: kutlama (16.12)
                    Haptic.Success();
                    Fx.Confetti(app.Nav.Overlay, new Vector2(0, 300), 50, 1f);
                    int mins = app.Config.AreaUnlimitedLivesMinutes;
                    if (mins > 0) { app.Meta.Lives.GrantUnlimited(System.TimeSpan.FromMinutes(mins)); app.Save(); }
                    var (rc, rb) = Decor.RoomReward(p, app.Config, _house, _area);
                    app.Analytics.Track("room_completed", ("room", _house.Areas[_area]), ("house", _house.Id), ("coins", rc));
                    app.Save();
                    string reward = rc > 0 ? Loc.T($"Ödül: ● {rc} coin") + (rb.HasValue ? " + " + GameScreen.BoosterName(rb.Value) : "") + "\n" : "";
                    // Oda bitti: bildirim izni için en doğru an (ilk soru burada; kutlama kapanınca, bir kez)
                    app.DelayGlobal(1.2f, () => NineVoice.Say("room", true));
                    RoomCompare.Show(app, _house, _area, p, () => app.Nav.Confirm($"{_house.Areas[_area]} tamamlandı!", reward + (mins > 0 ? Loc.T($"Hediye: {mins} dakika sınırsız can ∞") + "\n" : "") + $"Nine: \"{t.NineNote}\"",
                        "Sıradaki alan", () => { app.Nav.Show(new DecorScreen(_house, Mathf.Min(_area + 1, 4))); app.MaybeAskNotifications(afterRoom: true); StoreReview.TryAsk(app, "room", 2.2f); },
                        "Burada kal, süsle", () => { app.MaybeAskNotifications(afterRoom: true); StoreReview.TryAsk(app, "room", 2.2f); }));
                }
                else
                {
                    // Nine'nin sözü kartta yazıyor; adımların üstüne binen toast yerine sahnede balon
                    NineSpeech.Show(app, _sceneHolder, Loc.T(t.NineNote));
                }
            });
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>
    /// Bölüm haritası: bölgeler halinde tüm bölümler, her birinde kazanılan yıldızlar. Kazanılmış bölümler tekrar
    /// oynanabilir (3★ için); sıradaki bölüm nefes alır; kilitliler kilitli. Açılışta sıradaki bölüme kaydırır.
    /// </summary>
    /// <summary>
    /// Bölüm haritası (saga yolu): aşağıdan yukarı kıvrılan yol; tamamlanan bölümler altın madalyon + yıldız,
    /// sıradaki bölüm nabız gibi atan kırmızı madalyon + Nine işareti, kilitliler gri + kilit. Her bölgenin başında
    /// kilim göbeği dönüm noktası. Oynanabilirlik kuralı eskisiyle aynı: kazanılmış ya da sıradaki bölüm açılır.
    /// </summary>
    public sealed class LevelMapScreen : UiScreen
    {
        private const float Step = 200f, Amp = 290f, Milestone = 300f, Margin = 260f;
        private static readonly string[] RegionNames = { "Elibelinde", "Koçboynuzu", "Bereket", "Hayat Ağacı", "Yıldız", "Nazar", "Kurt İzi", "Pıtrak", "Su Yolu", "Akrep" };

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var w = app.Meta.Wallet;
            var v = Ui.VStack(root, 0, 0).Stretch();
            Ui.Header(v, "Bölümler", app.GoHome, app);
            int totalStars = 0;
            int known = app.Levels.KnownCount;
            for (int i = 1; i <= known; i++) totalStars += w.BestStars(i);
            // Özet satırı: sezon rozeti | bölge yıldızı | (varsa) yeni bölümler — yatay düzen, hiçbiri üst üste binmez
            // (eskiden üçü de mutlak konumluydu; dar ekranda "Yeni bölümler!" yıldız şeridinin üstüne biniyordu)
            var sumRow = Ui.HStack(v, 12, 0, TextAnchor.MiddleCenter, 84, "Summary");
            var hg = sumRow.GetComponent<HorizontalLayoutGroup>();
            hg.childForceExpandWidth = false;
            hg.padding = new RectOffset(20, 20, 10, 10);
            var sumBg = sumRow.gameObject.AddComponent<Image>();
            sumBg.color = Theme.Bg;          // kayan düğümler satırın altından geçerken içerik karışmasın
            sumBg.raycastTarget = false;
            int curRegion = (Mathf.Max(1, p.CurrentLevel) - 1) / Levels.PerRegion + 1;
            int rFirst = (curRegion - 1) * Levels.PerRegion + 1, rStars = 0;
            for (int i = rFirst; i < rFirst + Levels.PerRegion; i++) rStars += w.BestStars(i);
            // Sezon rozeti (dokununca sezon kartı)
            var th = app.Meta.Pass.Theme;
            var sb = Ui.Button(sumRow, $"{th.Name} · {Fmt.Span(app.Meta.Pass.Remaining)}".Trim(), () => app.Nav.Show(new PassScreen()), Theme.Panel, Theme.Gold, 60, 26);
            Ui.Size(sb.gameObject, 230, 60, 0);
            // Bölge yıldızı: bulunduğun bölgenin hedefi
            var sum = Ui.Box(sumRow, "StarPill", Theme.NavyDeep);
            Ui.Round(sum, 1f, Art.Pill);
            Ui.Size(sum.gameObject, -1, 64, 1);
            var sl = Ui.Label(sum.transform, $"{Loc.T(RegionNames[(curRegion - 1) % RegionNames.Length])}  ★ {rStars}/{Levels.PerRegion * 3}", 32, Theme.Gold, TextAnchor.MiddleCenter, true);
            ((RectTransform)sl.transform).Stretch(14, 0, 14, 2);
            Ui.Fit(sl, 0.6f);
            // "Yeni bölümler" rozeti: indirilen paket henüz görülmediyse (haritayı açınca görüldü sayılır)
            if (app.Config.NewLevelsBadgeOn && app.Levels.PackVersion > p.SeenPackVersion)
            {
                var nb = Ui.Box(sumRow, "NewLevels", Theme.Primary);
                Ui.Round(nb, 1f, Art.Pill);
                Ui.Size(nb.gameObject, 190, 60, 0);
                var nl = Ui.Label(nb.transform, "Yeni!", 30, Color.white, TextAnchor.MiddleCenter, true);
                ((RectTransform)nl.transform).Stretch();
                Fx.Breathe((RectTransform)nb.transform, 0.06f, 1.2f);
                p.SeenPackVersion = app.Levels.PackVersion;
                app.Save();
            }

            // Kaydırma alanı (kendi içeriği; düğümler mutlak konumlu)
            var view = Ui.Rect(v, "MapView");
            Ui.Size(view.gameObject, -1, -1, 1, 1);
            view.gameObject.AddComponent<RectMask2D>();
            // Boş alandan da kaydırılabilsin (görünmez dokunma yüzeyi; yoksa yalnızca düğümlerden tutuluyordu)
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.inertia = true;
            sr.decelerationRate = 0.135f;
            sr.elasticity = 0.12f;
            sr.scrollSensitivity = 30f;
            var content = Ui.Rect(view, "MapContent");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            sr.content = content;
            sr.viewport = view;

            int count = app.Levels.MapCount(p.CurrentLevel);
            int regions = (count + Levels.PerRegion - 1) / Levels.PerRegion;
            float height = Margin * 2 + count * Step + regions * Milestone;
            content.sizeDelta = new Vector2(0, height);

            // (harita kenarındaki gri ortam efekti kaldırıldı: anlamsız leke gibi görünüyordu)
            var layer = Ui.Rect(content, "Layers").Stretch();
            var bands = Ui.Rect(layer, "Bands").Stretch();
            var path = Ui.Rect(layer, "Path").Stretch();
            var nodes = Ui.Rect(layer, "Nodes").Stretch();

            var pos = new Vector2[count + 1];
            float y = Margin;
            for (int id = 1; id <= count; id++)
            {
                int k = (id - 1) % Levels.PerRegion;
                if (k == 0)
                {
                    int r = (id - 1) / Levels.PerRegion + 1;
                    RegionBand(bands, r, y, Levels.PerRegion * Step + Milestone);
                    MilestoneAt(nodes, r, id, y + Milestone * 0.45f, p.CurrentLevel > id - 1 || id == 1);
                    y += Milestone;
                }
                pos[id] = new Vector2(Mathf.Sin(id * 0.78f) * Amp, y);
                y += Step;
            }

            // Yol: düğümler arası noktalar (geçilen kısım altın)
            for (int id = 1; id < count; id++)
            {
                bool done = id < p.CurrentLevel;
                var a = pos[id]; var b2 = pos[id + 1];
                for (int d = 1; d <= 3; d++)
                {
                    float t = d / 4f;
                    var q = Vector2.Lerp(a, b2, t);
                    Dot(path, q, done ? Theme.Gold : Theme.WithAlpha(Theme.Muted, 0.45f), done ? 22 : 18);
                }
            }

            RectTransform currentNode = null;
            for (int id = 1; id <= count; id++)
            {
                // Bilinmeyen (sonsuz) bölüm haritada üretilmez: tier dalgadan okunur, bölüm oynanınca üretilir.
                var tier = id <= app.Levels.KnownCount ? app.Levels.Get(id)?.Tier : LevelGenerator.TierFor(id);
                if (tier == null) continue;
                var tv = tier.Value;
                var n = Node(nodes, pos[id], id, tv == LevelTier.Boss || tv == LevelTier.Ultra, w.BestStars(id), id < p.CurrentLevel, id == p.CurrentLevel,
                             app.Config.TierOn && tv != LevelTier.Easy && tv != LevelTier.Normal, app.Config.TierOn ? tv : LevelTier.Normal);
                if (id == p.CurrentLevel) currentNode = n;
                var lvd = id <= app.Levels.KnownCount ? app.Levels.Get(id) : null;
                if (lvd != null && lvd.IsSurprise) SurpriseBadge(n, lvd.SurprisePalette);
            }

            float curY = p.CurrentLevel >= 1 && p.CurrentLevel <= count ? pos[p.CurrentLevel].y : height - Margin;
            App.StartCoroutine(ScrollTo(sr, view, height, curY));

            // Aktif bölümden uzaklaşınca beliren "bölümüme dön" butonu
            var back = Ui.Button(root, "Bölüm " + p.CurrentLevel, () => App.StartCoroutine(ScrollTo(sr, view, height, curY)), Theme.Primary, Theme.OnAccent, 80, 30, 240);
            var brt = (RectTransform)back.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 0);   // köşede, düğümlerin üstüne binmez
            brt.sizeDelta = new Vector2(240, 80);
            brt.anchoredPosition = new Vector2(-24, 40);
            var backLabel = back.GetComponentInChildren<Text>();
            back.gameObject.SetActive(false);
            sr.onValueChanged.AddListener(_ =>
            {
                if (back == null || view == null) return;
                float viewH = view.rect.height;
                float range = Mathf.Max(1, height - viewH);
                float centerY = sr.verticalNormalizedPosition * range + viewH * 0.5f;
                bool far = Mathf.Abs(centerY - curY) > viewH * 0.75f;
                back.gameObject.SetActive(far);
                if (far && backLabel != null) backLabel.text = "▶ " + Loc.T($"Bölüm {p.CurrentLevel}");
            });
        }

        private static void RegionBand(Transform parent, int region, float y, float h)
        {
            // Mat kilim zemin (bölge renk ailesi; döşenir). Kaynak: Tools/gen_map_bg.py
            var tex = Resources.Load<Texture2D>($"art/map_kilim_{(region - 1) % 5}");
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                var kb = Ui.Rect(parent, "KilimBg").gameObject.AddComponent<RawImage>();
                kb.texture = tex;
                kb.raycastTarget = false;
                kb.color = new Color(1, 1, 1, 0.55f);   // desen yanlarda, soluk
                var krt = kb.rectTransform;
                krt.anchorMin = new Vector2(0, 0);
                krt.anchorMax = new Vector2(1, 0);
                krt.pivot = new Vector2(0.5f, 0);
                krt.sizeDelta = new Vector2(0, h);
                krt.anchoredPosition = new Vector2(0, y - Step * 0.4f - 8);
                kb.uvRect = new Rect(0, 0, 1080f / 380f, h / 380f);
                // Orta yolluk: düğümler krem kilim yolluğunun üstünde (göz yola gitsin)
                var run = Ui.Box(parent, "Runner", Theme.WithAlpha(Theme.Cream, 0.9f));
                run.raycastTarget = false;
                var rrt2 = (RectTransform)run.transform;
                rrt2.anchorMin = rrt2.anchorMax = new Vector2(0.5f, 0);
                rrt2.pivot = new Vector2(0.5f, 0);
                rrt2.sizeDelta = new Vector2(800, h);
                rrt2.anchoredPosition = new Vector2(0, y - Step * 0.4f - 8);
                foreach (float side in new[] { -1f, 1f })
                {
                    var edge = Ui.Box(parent, "RunnerEdge", Theme.WithAlpha(Theme.Hex("8E5A1E"), 0.45f));
                    edge.raycastTarget = false;
                    var ert = (RectTransform)edge.transform;
                    ert.anchorMin = ert.anchorMax = new Vector2(0.5f, 0);
                    ert.pivot = new Vector2(0.5f, 0);
                    ert.sizeDelta = new Vector2(10, h);
                    ert.anchoredPosition = new Vector2(side * 400, y - Step * 0.4f - 8);
                }
                // Bölge sınırı: kilim saçağı şeridi (bıçakla kesilmiş renk geçişi yerine)
                if (Art.Band != null)
                {
                    var fr = Ui.Box(parent, "Fringe", Color.white);
                    fr.sprite = Art.Band; fr.type = Image.Type.Tiled; fr.raycastTarget = false;
                    var frt2 = (RectTransform)fr.transform;
                    frt2.anchorMin = new Vector2(0, 0); frt2.anchorMax = new Vector2(1, 0);
                    frt2.pivot = new Vector2(0.5f, 0.5f);
                    frt2.sizeDelta = new Vector2(0, 44);
                    frt2.anchoredPosition = new Vector2(0, y - Step * 0.4f - 8);
                }
            }
            var band = Ui.Box(parent, "Band", region % 2 == 0 ? Theme.WithAlpha(Theme.Sand, 0.22f) : Theme.WithAlpha(Theme.Cream, 0.18f));
            band.raycastTarget = false;
            Ui.Round(band, 0.8f);
            var rt = (RectTransform)band.transform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(-48, h - 16);
            rt.anchoredPosition = new Vector2(0, y - Step * 0.4f);
            string[] codes = { "K", "L", "S", "Z", "M" };
            for (int i = 0; i < 4; i++)
            {
                var m = Ui.Icon(parent, Art.Motif(codes[(region + i) % codes.Length]), 90, Theme.WithAlpha(Theme.Motif(codes[(region + i) % codes.Length]), 0.22f));
                var mrt = (RectTransform)m.transform;
                mrt.anchorMin = mrt.anchorMax = new Vector2(i % 2 == 0 ? 0 : 1, 0);
                mrt.sizeDelta = new Vector2(90, 90);
                mrt.anchoredPosition = new Vector2(i % 2 == 0 ? 80 : -80, y + h * (0.22f + 0.22f * i));
                mrt.localRotation = Quaternion.Euler(0, 0, 45);
                Fx.Breathe(m.transform, 0.08f, 2.2f + i * 0.4f);
            }
        }

        private static void MilestoneAt(Transform parent, int region, int firstLevel, float y, bool reached)
        {
            bool rankGate = Mechanics.IsRankStart(firstLevel) || firstLevel == 1;
            var rank = Mechanics.RankOf(firstLevel);
            var holder = Ui.Rect(parent, "Milestone");
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0);
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(760, 200);
            holder.anchoredPosition = new Vector2(0, y);
            float ms = rankGate ? 210 : 170;
            if (rankGate && reached)
            {
                var halo = Ui.Icon(holder, Art.Glow, ms * 2f, Theme.WithAlpha(Theme.Gold, 0.7f));
                var hrt = (RectTransform)halo.transform;
                hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
                hrt.sizeDelta = new Vector2(ms * 2f, ms * 2f);
                hrt.anchoredPosition = new Vector2(0, 30);
                Fx.Breathe(halo.transform, 0.1f, 2f);
            }
            var med = Ui.Icon(holder, Art.Medallion, ms, reached ? Color.white : new Color(0.62f, 0.6f, 0.58f, 1));
            var mrt = (RectTransform)med.transform;
            mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.sizeDelta = new Vector2(ms, ms);
            mrt.anchoredPosition = new Vector2(0, 30);
            var rib = Ui.Box(holder, "Ribbon", !reached ? Theme.Hex("6E625A") : rankGate ? Theme.NavyDeep : Theme.Primary);
            if (Art.Ribbon != null) { rib.sprite = Art.Ribbon; rib.type = Image.Type.Sliced; rib.pixelsPerUnitMultiplier = 1.4f; }
            rib.raycastTarget = false;
            var rrt = (RectTransform)rib.transform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
            rrt.sizeDelta = new Vector2(600, 112);
            rrt.anchoredPosition = new Vector2(0, -70);
            Ui.Soft(rib, 6);
            string name = RegionNames[(region - 1) % RegionNames.Length];
            // İki satır: üstte rütbe/bölge (büyük), altta bölge adı (küçük) — tek satırda şeride sığmıyordu
            string top = rankGate ? Loc.T($"Rütbe: {rank.Name}") : Loc.T($"Bölge {region}");
            var ribText = reached && !rankGate ? Theme.OnAccent : Theme.Ink;
            var t1 = Ui.Label(rib.transform, top, 36, ribText, TextAnchor.MiddleCenter, true);
            ((RectTransform)t1.transform).Stretch(56, 10, 56, 52);
            var t2 = Ui.Label(rib.transform, Loc.T(name), 28, Theme.WithAlpha(ribText, 0.85f), TextAnchor.MiddleCenter, false);
            ((RectTransform)t2.transform).Stretch(56, 58, 56, 12);
            if (reached) Fx.Breathe(med.transform, 0.02f, 2.4f);
        }

        private static void Dot(Transform parent, Vector2 at, Color c, float size)
        {
            var d = Ui.Box(parent, "Dot", c);
            Ui.Round(d, 1f, Art.Pill);
            d.raycastTarget = false;
            var rt = (RectTransform)d.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = at;
        }

        /// <summary>Haritada Sürpriz Desen işareti: palet renginde küçük şerit + pırıltı (B3).</summary>
        private static void SurpriseBadge(RectTransform holder, string palette)
        {
            var tag = Ui.Box(holder, "Surprise", GameScreen.SurpriseTint(palette));
            Ui.Round(tag, 1f, Art.Pill);
            tag.raycastTarget = false;
            var rt = (RectTransform)tag.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(150, 42);
            rt.anchoredPosition = new Vector2(0, 30);
            var t = Ui.Label(tag.transform, Loc.T("Sürpriz"), 28, Theme.InkDark, TextAnchor.MiddleCenter, true);
            ((RectTransform)t.transform).Stretch();
            if (Art.Sparkle != null)
            {
                var sp = Ui.Icon(holder, Art.Sparkle, 60, Theme.Gold);
                var srt = (RectTransform)sp.transform;
                srt.anchorMin = srt.anchorMax = new Vector2(1f, 1f);
                srt.sizeDelta = new Vector2(60, 60);
                srt.anchoredPosition = new Vector2(-10, -10);
                sp.raycastTarget = false;
                Fx.Breathe(srt, 0.15f, 1.3f);
            }
        }

        private RectTransform Node(Transform parent, Vector2 at, int id, bool boss, int stars, bool won, bool current, bool hard = false, LevelTier tier = LevelTier.Normal)
        {
            var app = App;
            bool open = won || current;
            float size = boss ? 168 : current ? 160 : 132;
            var holder = Ui.Rect(parent, $"Node{id}");
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0);
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(size, size);
            holder.anchoredPosition = at;

            if (current)
            {
                var glow = Ui.Icon(holder, Art.Glow, size * 2.1f, Theme.WithAlpha(Theme.Gold, 0.85f));
                ((RectTransform)glow.transform).sizeDelta = new Vector2(size * 2.1f, size * 2.1f);
                Fx.Breathe(glow.transform, 0.12f, 1.4f);
            }

            var col = current ? Theme.Primary : won ? Theme.Gold : Theme.Neutral;
            var img = Ui.Box(holder, "Disc", col);
            if (Art.MapNode != null) { img.sprite = Art.MapNode; img.type = Image.Type.Simple; }
            ((RectTransform)img.transform).Stretch();
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            img.gameObject.AddComponent<PressFx>();
            btn.onClick.AddListener(() =>
            {
                Audio.Click();
                if (current) { Particles.Emit(Burst.Sparkle, holder, Vector2.zero, 10, Theme.Gold, 0.9f); app.StartLevel(id); }
                else if (open) LevelPopup(id, stars);
                else { app.Nav.Toast($"Önce Bölüm {app.Profile.CurrentLevel}'i bitir."); Fx.Shake(holder, 10, 0.25f); }
            });

            if (open)
            {
                var num = Ui.Label(img.transform, id.ToString(), boss ? 60 : 54, current || won ? Theme.OnAccent : Theme.Ink, TextAnchor.MiddleCenter, true);
                ((RectTransform)num.transform).Stretch(0, 0, 0, size * 0.1f);
                var sh = num.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, current ? 0.35f : 0.12f);
                sh.effectDistance = new Vector2(0, -3);
            }
            else
            {
                // Kilitli ama numaralı (merak): soluk numara + köşede küçük kilit
                var num = Ui.Label(img.transform, id.ToString(), boss ? 54 : 46, Theme.WithAlpha(Theme.Ink, 0.45f), TextAnchor.MiddleCenter, true);
                ((RectTransform)num.transform).Stretch(0, 0, 0, size * 0.1f);
                var lk = Ui.Icon(holder, Art.Lock, 40, Theme.Ink);
                var lrt = (RectTransform)lk.transform;
                lrt.anchorMin = lrt.anchorMax = new Vector2(1f, 0f);
                lrt.sizeDelta = new Vector2(40, 40);
                lrt.anchoredPosition = new Vector2(-14, 18);
            }
            // Zor/zorlu: kalın halka (zorlu koyu + düğüm simgesi), uzaktan fark edilsin
            if (boss || hard)
            {
                var ring = Ui.Icon(holder, Art.Glow, size * 1.35f, boss ? Theme.WithAlpha(Theme.Ink, 0.55f) : Theme.WithAlpha(Theme.Primary, 0.5f));
                ring.transform.SetAsFirstSibling();
                ((RectTransform)ring.transform).sizeDelta = new Vector2(size * 1.35f, size * 1.35f);
                if (boss && Art.Knot != null)
                {
                    var kn = Ui.Icon(holder, Art.Knot, 56, Color.white);
                    var krt = (RectTransform)kn.transform;
                    krt.anchorMin = krt.anchorMax = new Vector2(0f, 1f);
                    krt.sizeDelta = new Vector2(56, 56);
                    krt.anchoredPosition = new Vector2(18, -14);
                }
            }

            if (won)
            {
                // Üç yıldız yayı: kazanılan altın, eksik soluk
                for (int i = 0; i < 3; i++)
                {
                    var st = Ui.Icon(holder, Art.Star, 46, i < stars ? Theme.StarOn : Theme.StarOff);
                    var so = st.gameObject.AddComponent<Outline>();
                    so.effectColor = new Color(0.35f, 0.18f, 0.08f, 0.9f);
                    so.effectDistance = new Vector2(2.5f, -2.5f);
                    var stt = (RectTransform)st.transform;
                    stt.anchorMin = stt.anchorMax = new Vector2(0.5f, 1);
                    stt.sizeDelta = new Vector2(i == 1 ? 50 : 42, i == 1 ? 50 : 42);
                    stt.anchoredPosition = new Vector2((i - 1) * 44, i == 1 ? 14 : 4);
                }
            }

            if (boss || hard)
            {
                bool ultra = tier == LevelTier.Ultra, extreme = tier == LevelTier.Extreme;
                var tag = Ui.Box(holder, "Boss", ultra ? Theme.Hex("1A1010") : extreme ? Theme.Hex("6A2C7A") : boss ? Theme.NavyDeep : Theme.Primary);
                Ui.Round(tag, 1f, Art.Pill);
                tag.raycastTarget = false;
                var trt = (RectTransform)tag.transform;
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0);
                trt.sizeDelta = new Vector2(120, 40);
                trt.anchoredPosition = new Vector2(0, -4);
                trt.sizeDelta = new Vector2(ultra || extreme ? 200 : boss ? 150 : 120, 46);
                var tt = Ui.Label(tag.transform, ultra ? "Ultra Zor" : extreme ? "Ekstra Zor" : boss ? "Zorlu" : "Zor", 30,
                                  ultra ? Theme.Danger : boss || extreme ? Theme.Gold : Color.white, TextAnchor.MiddleCenter, true);   // rütbe "Usta" ile karışmasın
                ((RectTransform)tt.transform).Stretch();
            }

            if (current)
            {
                // Nine işareti + "Oyna" balonu
                var pin = Ui.Icon(holder, Art.Nine, 120);
                var prt = (RectTransform)pin.transform;
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1);
                prt.sizeDelta = new Vector2(120, 120);
                prt.anchoredPosition = new Vector2(at.x > 0 ? -150 : 150, 10);
                Fx.Breathe(pin.transform, 0.05f, 1.6f);
                NineBubble(holder, prt, id);
                var play = Ui.Box(holder, "PlayTag", Theme.Ok);
                Ui.Round(play, 1f, Art.Pill);
                play.raycastTarget = false;
                Ui.Gloss(play, 0.8f);
                var plt = (RectTransform)play.transform;
                plt.anchorMin = plt.anchorMax = new Vector2(0.5f, 0);
                plt.sizeDelta = new Vector2(150, 52);
                plt.anchoredPosition = new Vector2(0, -12);
                var pt = Ui.Label(play.transform, "Oyna", 30, Color.white, TextAnchor.MiddleCenter, true);
                ((RectTransform)pt.transform).Stretch(0, 0, 0, 3);
                Fx.Breathe(holder, 0.05f, 1.2f);
                Mats.ApplyShine(img);
                // Güncel düğüm (Nine, balon, "Oyna") sonraki düğümlerin ÜSTÜNDE çizilsin: balonu 8. düğüm örtüyordu
                App.Delay(0f, () => { if (holder != null) holder.SetAsLastSibling(); });
            }
            else if (won) Mats.ApplyShine(img);
            return holder;
        }

        private static readonly string[] NineLines =
        {
            "Hadi kuzum, Bölüm {0} seni bekliyor!",
            "Bir desen daha dokuyalım mı?",
            "Ellerine sağlık, çok güzel gidiyorsun!",
            "Bu desende 3 yıldız senin elinde!",
            "Evin onarımı ilmeklerine bakıyor, hadi!",
            "Tezgâh hazır, ipler hazır. Başlayalım!",
        };

        /// <summary>Haritada Nine konuşur: oyuna teşvik eden, sırayla değişen balon. Balona ya da Nine'ye dokununca oyun başlar.</summary>
        private void NineBubble(RectTransform holder, RectTransform pin, int id)
        {
            var app = App;
            var bubble = Ui.Box(holder, "NineBubble", Theme.NavyDeep);
            Ui.Round(bubble, 1.4f);
            Ui.Soft(bubble, 8);
            var bo = bubble.gameObject.AddComponent<Outline>();   // krem zeminde kayboluyordu: belirgin kenar
            bo.effectColor = Theme.WithAlpha(Theme.Gold, 0.9f);
            bo.effectDistance = new Vector2(3, -3);
            var brt = (RectTransform)bubble.transform;
            bool left = pin.anchoredPosition.x < 0;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1);
            brt.pivot = new Vector2(left ? 1f : 0f, 0f);
            brt.sizeDelta = new Vector2(440, 130);
            brt.anchoredPosition = new Vector2(pin.anchoredPosition.x + (left ? 60 : -60), 110);
            var t = Ui.Label(bubble.transform, "", 32, Theme.Ink, TextAnchor.MiddleCenter, true);
            ((RectTransform)t.transform).Stretch(16, 8, 16, 8);
            Ui.Fit(t, 0.7f);
            var btn = bubble.gameObject.AddComponent<Button>();
            btn.targetGraphic = bubble;
            btn.onClick.AddListener(() => { Audio.Click(); app.StartLevel(id); });
            var pbtn = pin.gameObject.AddComponent<Button>();
            pbtn.onClick.AddListener(() => { Audio.Click(); Fx.Pop(pin, 1.2f); app.StartLevel(id); });
            int i = UnityEngine.Random.Range(0, NineLines.Length);
            void Next()
            {
                if (t == null) return;
                t.text = Loc.T(string.Format(NineLines[i % NineLines.Length], id));
                Fx.PopIn(brt, 0.3f);
                i++;
                app.Delay(4.5f, Next);
            }
            Next();
        }

        /// <summary>Bitmiş bölüme dokununca: yıldızları göster, yeniden oynat.</summary>
        private void LevelPopup(int id, int stars)
        {
            var app = App;
            var card = app.Nav.Modal(dimTapCloses: true);
            Ui.Label(card, Loc.T($"Bölüm {id}"), 56, Theme.Ink, TextAnchor.MiddleCenter, true);
            var row = Ui.HStack(card, 10, 0, TextAnchor.MiddleCenter, 90);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            for (int k = 0; k < 3; k++)
            {
                var st = Ui.Icon(row, Art.Star, 80, k < stars ? Theme.StarOn : Theme.StarOff);
                Ui.Size(st.gameObject, 80, 80, 0);
                Fx.PopIn(st.transform, 0.3f, 0.08f * k);
            }
            Ui.Label(card, stars >= 3 ? "Kusursuz! İstersen yeniden oyna." : Loc.T($"En iyi: {stars} yıldız. 3★ için yeniden dene!"), 34, Theme.Muted);
            Ui.Button(card, "Yeniden oyna", () => { app.Nav.Close(card); app.StartLevel(id); }, Theme.Primary, Theme.OnAccent, 120, 42);
            Ui.Button(card, "Kapat", () => app.Nav.Close(card), Theme.Neutral, Theme.Ink, 100, 34);
        }

        private static IEnumerator ScrollTo(ScrollRect sr, RectTransform view, float height, float targetY)
        {
            yield return null;
            yield return null;
            if (sr == null) yield break;
            Canvas.ForceUpdateCanvases();
            float viewH = view.rect.height;
            float range = Mathf.Max(1, height - viewH);
            float pos = Mathf.Clamp01((targetY - viewH * 0.38f) / range); // 0 = alt; mevcut bölüm başlığın altında kalmasın
            sr.verticalNormalizedPosition = Mathf.Clamp01(pos - 0.08f);
            float from = sr.verticalNormalizedPosition;
            Fx.To(sr, 0.8f, Ease.OutCubic, k => { if (sr != null) sr.verticalNormalizedPosition = Mathf.Lerp(from, pos, k); });
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }

    /// <summary>
    /// Can kutusu ve "Canların bitti" penceresi. Can her saat 1 yenilenir (3 saatte tam). Hemen oynamak için:
    /// coin ile doldur, satın al ya da reklam izleyip +1 can.
    /// </summary>
    public static class LivesModal
    {
        public static Text Pill(Transform parent, App app)
        {
            var t = Ui.Pill(parent, Art.Icon("heart"), "", 210, 86);
            var pill = t.transform.parent;
            foreach (var i in pill.GetComponentsInChildren<Image>()) if (i.sprite == Art.Icon("heart")) i.color = Theme.Primary;
            PillText(t, app);
            var b = pill.gameObject.AddComponent<Button>();
            b.targetGraphic = pill.GetComponent<Image>();
            pill.gameObject.AddComponent<PressFx>();
            b.onClick.AddListener(() => { Audio.Click(); Show(app, null); });
            return t;
        }

        /// <param name="held">Oynanan bölüm için ayrılmış can (bölüm başında alınır, kayıpta kesinleşir): göstergede hâlâ sayılır.</param>
        public static void PillText(Text t, App app, int held = 0)
        {
            var l = app.Meta.Lives;
            int n = l.Count + held;
            bool full = n >= l.Config.Max;
            if (l.Unlimited)
            {
                var left = l.UnlimitedLeft;
                t.text = left > System.TimeSpan.Zero ? $"∞ {Clock(left)}" : "∞";
                t.fontSize = left > System.TimeSpan.Zero ? 28 : 44;
                t.resizeTextMaxSize = t.fontSize;
                return;
            }
            t.text = full ? $"{n}" : $"{n} · {Clock(l.NextIn)}";
            t.fontSize = full ? 40 : 28;
            t.resizeTextMaxSize = t.fontSize;
        }

        private static string Clock(System.TimeSpan s) =>
            s.TotalHours >= 1 ? $"{(int)s.TotalHours}:{s.Minutes:00}:{s.Seconds:00}" : $"{s.Minutes:00}:{s.Seconds:00}";

        public static void Show(App app, System.Action thenPlay)
        {
            var l = app.Meta.Lives;
            bool gift = l.Count == 0 && !l.Unlimited && !app.Profile.LivesGiftGiven;
            // Can penceresi: 20. bölümden sonraki olası bırakma noktası (source: play = bölüme girerken can yoktu, pill = göstergeye dokundu)
            app.Analytics.Track("lives_modal", ("lives", l.Count), ("empty", l.Count == 0 && !l.Unlimited), ("source", thenPlay != null ? "play" : "pill"),
                ("level", app.Profile.CurrentLevel), ("gift", gift), ("coins", app.Meta.Wallet.Coins));
            var card = app.Nav.Modal(dimTapCloses: true);
            var hearts = Ui.HStack(card, 14, 0, TextAnchor.MiddleCenter, 130);
            hearts.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            for (int i = 0; i < l.Config.Max; i++)
            {
                var h = Ui.Icon(hearts, Art.Icon("heart"), 110, i < l.Count ? Theme.Primary : Theme.Hex("D9C7A9"));
                Ui.Size(h.gameObject, 110, 110, 0);
                Fx.PopIn(h.transform, 0.35f, 0.08f * i);
            }
            bool empty = l.Count == 0 && !l.Unlimited;
            if (l.Unlimited)
            {
                Ui.Label(card, "Sınırsız can ∞", 56, Theme.Primary, TextAnchor.MiddleCenter, true);
                Ui.Label(card, Loc.T($"Sınırsız can {Clock(l.UnlimitedLeft)} daha sürecek."), 34, Theme.Muted);
                Ui.Button(card, thenPlay != null ? "Oyna" : "Tamam", () => { app.Nav.Close(card); thenPlay?.Invoke(); });
                return;
            }
            // İlk kez can biten oyuncuya ödeme ekranı yerine bir kerelik hediye.
            if (empty && !app.Profile.LivesGiftGiven)
            {
                app.Profile.LivesGiftGiven = true;
                l.Refill();
                app.Save();
                Ui.Label(card, "Hediye: canların doldu!", 56, Theme.Primary, TextAnchor.MiddleCenter, true);
                Ui.Label(card, "İlk seferine özel Nine'den. Canlar ayrıca her 30 dakikada bir kendiliğinden dolar.", 34, Theme.Muted);
                Fx.Confetti(app.Nav.Overlay, Vector2.zero, 50, 0.9f);
                Audio.Play("unlock");
                Ui.Button(card, thenPlay != null ? "Oyna" : "Harika", () => { app.Nav.Close(card); thenPlay?.Invoke(); }, Theme.Primary, Theme.OnAccent, 120, 40);
                return;
            }
            Ui.Label(card, empty ? "Canların bitti" : $"{l.Count} canın var", 56, Theme.Ink, TextAnchor.MiddleCenter, true);
            var timer = Ui.Label(card, "", 36, Theme.Muted);
            void Tick()
            {
                if (timer == null) return;
                timer.text = l.IsFull ? Loc.T("Canların dolu. Kazandığın bölümde can harcanmaz.")
                    : Loc.T($"Sıradaki can {Clock(l.NextIn)} sonra · hepsi {Clock(l.FullIn)}");
                if (thenPlay != null && empty && l.CanPlay) { app.Nav.Close(card); thenPlay(); return; }
                app.Delay(1f, Tick);
            }
            Tick();
            if (!l.IsFull)
            {
                var w = app.Meta.Wallet;
                bool coinsOk = w.Coins >= l.Config.RefillCoins;
                void Done() { app.Save(); app.Nav.Close(card); LifeFx.Sync(app); if (thenPlay != null) thenPlay(); }
                // 1) Reklam izle › +1 can (onaylı, kutlamalı). Her zaman görünür: reklam yüklenene kadar "hazırlanıyor".
                if (app.RewardedOffer(RvPlacement.Lives))
                {
                    Button ad = null;
                    ad = Ui.Button(card, "Reklam izle · +1 can", () =>
                    {
                        if (!app.Ads.RewardedReady) { app.Nav.Toast("Reklam hazırlanıyor, birkaç saniye sonra tekrar dene."); return; }
                        app.ShowRewarded(RvPlacement.Lives, () =>
                        {
                            l.Add(1);
                            app.Save();
                            app.Analytics.Track("lives_refill", ("source", "ad"), ("level", app.Profile.CurrentLevel));
                            app.Nav.Close(card);
                            Earned(app, thenPlay);
                        });
                    }, Theme.Gold, Theme.OnAccent, 120, 40);
                    Fx.Shimmer(ad.targetGraphic, 2.2f, 0.55f);
                    var adText = ad.GetComponentInChildren<Text>();
                    void AdState()
                    {
                        if (ad == null) return;
                        bool ready = app.Ads.RewardedReady;
                        if (adText != null) adText.text = ready ? "Reklam izle · +1 can" : "Reklam hazırlanıyor…";
                        ad.targetGraphic.color = ready ? Theme.Gold : Theme.WithAlpha(Theme.Gold, 0.55f);
                        if (!ready) app.Delay(1f, AdState);
                    }
                    AdState();
                }
                else if (!app.RewardedAllowed(RvPlacement.Lives)) Ui.Label(card, "Bugünkü reklam hakların doldu.", 30, Theme.Muted);
                // 2) 7 gün sınırsız can: düşük eşikli premium (Altın Yol'dan önce)
                Ui.Button(card, $"7 gün sınırsız can · {app.Iap.LocalizedPrice(Skus.Lives7)}", () => app.Buy(Skus.Lives7, "lives_7d", () =>
                {
                    app.Save();
                    app.Nav.Close(card);
                    app.Nav.Confirm("7 gün sınırsız can!", "Bir hafta boyunca can harcanmaz.", thenPlay != null ? "Oyna" : "Harika", () => thenPlay?.Invoke(), null, null);
                    Fx.Confetti(app.Nav.Overlay, Vector2.zero, 50, 1f);
                }), Theme.NavyDeep, Theme.Gold, 120, 40);
                // 3) 5 can paketi (mağaza fiyatı; TR'de ₺)
                Ui.Button(card, $"{l.Config.Max} can · {app.Iap.LocalizedPrice(Skus.Lives)}", () => app.Buy(Skus.Lives, "lives", Done), Theme.Primary, Theme.OnAccent, 120, 40);
                // 3) Coinle doldur
                if (coinsOk)
                    Ui.Button(card, $"Hepsini doldur · ● {Fmt.N(l.Config.RefillCoins)}", () => { if (l.TryRefillWithCoins(w)) { app.Analytics.Track("lives_refill", ("source", "coin"), ("level", app.Profile.CurrentLevel)); Done(); } }, Theme.Panel, Theme.Ink, 110, 36);
                // 4) Altın Yol: sezon ödülleri + süreli sınırsız can (kalıcı sınırsız can yok)
                if (!app.Profile.GoldPass)
                    Ui.Button(card, "Altın Yol: sezon boyunca 8 saat sınırsız can + ödüller", () => { app.Nav.Close(card); app.Nav.Show(new PassScreen()); }, Theme.Panel, Theme.Ink, 100, 30);
            }
            Ui.Button(card, "Tamam", () => { if (empty) app.Analytics.Track("lives_wait", ("level", app.Profile.CurrentLevel), ("source", thenPlay != null ? "play" : "pill")); app.Nav.Close(card); }, Theme.Neutral, Theme.Ink);
        }

        /// <summary>Reklamla can kazanıldı: kalp patlaması + onay ("Can aldın!").</summary>
        private static void Earned(App app, System.Action thenPlay)
        {
            var card = app.Nav.Modal();
            var heart = Ui.Icon(card, Art.Icon("heart"), 180, Theme.Primary);
            Ui.Size(heart.gameObject, 180, 180, 0);
            Fx.PopIn(heart.transform, 0.5f);
            app.Delay(0.25f, () => { if (heart != null) { Particles.Emit(Burst.Stars, heart.rectTransform, Vector2.zero, 16, Theme.Primary, 1.2f); Juice.Impact(0.7f); } });
            Audio.Play("unlock");
            Haptic.Success();
            Ui.Label(card, "Can kazandın!", 60, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(card, Loc.T($"Şu an {app.Meta.Lives.Count} canın var."), 36, Theme.Muted);
            Ui.Button(card, thenPlay != null ? "Oyna" : "Tamam", () => { app.Nav.Close(card); thenPlay?.Invoke(); });
        }
    }

    /// <summary>Nine'nin Albümü: evdeki tüm dekor varyantları; sahip olunmayanlar silüet. Tamamlanınca rozet.</summary>
    public sealed class AlbumScreen : UiScreen
    {
        private readonly House _house;
        public AlbumScreen(House h) { _house = h; }

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var v = Ui.VStack(root, 0, 0).Stretch();
            Ui.Header(v, "Nine'nin Albümü", () => app.Nav.Show(new DecorScreen(_house)));
            var (o, t) = Decor.Album(p, _house);
            bool badge = p.AlbumRewarded.Contains(_house.Id);
            Ui.Label(v, Loc.T($"{_house.Name} · {o}/{t}") + (badge ? "  · " + Loc.T("Rozet kazanıldı") : ""), 40, Theme.Primary, TextAnchor.MiddleCenter, true, 70);
            // Ne işe yaradığı: her eşyanın 3 modeli var; hepsini toplayınca rozet + coin. Kartlara dokununca o odaya gider.
            var info = Ui.Box(v, "AlbumInfo", Theme.Cream);
            Ui.Round(info, 1.2f);
            Ui.Soft(info, 6);
            Ui.Size(info.gameObject, -1, 150);
            var it = Ui.Label(info.transform, badge
                    ? Loc.T("Bu evin bütün modellerini topladın. Odalarda istediğin modeli seçip değiştirebilirsin.")
                    : Loc.T($"Odadaki her eşyanın 3 modeli var. Hepsini topla: rozet + ● {app.Config.AlbumRewardCoins} coin. Bir karta dokun, o odaya gidip modeli al."),
                30, Theme.Ink, TextAnchor.MiddleCenter, false);
            ((RectTransform)it.transform).Stretch(24, 24, 12, 12);
            Ui.Fit(it, 0.7f);
            var content = Ui.Scroll(v, 12, 24);
            for (int a = 0; a < _house.Areas.Length; a++)
            {
                Ui.Label(content, _house.Areas[a], 38, Theme.Ink, TextAnchor.MiddleLeft, true, 60);
                foreach (var task in _house.Tasks.Skip(a * 4).Take(4))
                {
                    var row = Ui.HStack(content, 10, 0, TextAnchor.MiddleLeft, 150);
                    row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                    var name = Ui.Label(row, task.Title, 28, Theme.Ink, TextAnchor.MiddleLeft, false, 150);
                    Ui.Size(name.gameObject, 260, 150, 0);
                    var vars = Decor.Variants(task);
                    for (int i = 0; i < 3; i++)
                    {
                        bool own = Decor.Owns(p, task, i);
                        var cell = Ui.Box(row, "Var", own ? Theme.Cream : Theme.Locked, 200, 150);
                        Ui.Size(cell.gameObject, 200, 150, 0);
                        Ui.Round(cell, 1.1f);
                        var tex = RoomView.VariantTexture(_house, a, task, i, out var tint);
                        if (tex != null)
                        {
                            var img = Ui.Rect(cell.transform, "Img").Stretch(10, 30, 10, 6).gameObject.AddComponent<RawImage>();
                            img.texture = tex;
                            img.raycastTarget = false;
                            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
                            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                            fit.aspectRatio = tex.width > 0 ? (float)tex.width / Mathf.Max(1, tex.height) : 1f;
                            img.color = own ? tint : new Color(0.22f, 0.15f, 0.11f, 0.8f);   // kayıp varyant: koyu silüet (eskisi çok soluktu)
                        }
                        var lab = Ui.Label(cell.transform, own ? vars[i] : Loc.T("Modeli al"), 24, own ? Theme.Ink : Theme.Primary, TextAnchor.LowerCenter, true, 28);
                        ((RectTransform)lab.transform).Stretch(4, 4, 4, 2);
                        // Dokununca o odaya, bu eşya seçili olarak git (modeller orada alınır/değiştirilir)
                        int area = a; string tid = task.Id;
                        var btn = cell.gameObject.AddComponent<Button>();
                        btn.targetGraphic = cell;
                        btn.onClick.AddListener(() => { Audio.Play("click", 0.6f); app.Nav.Show(new DecorScreen(_house, area, tid)); });
                    }
                }
            }
        }

        public override bool OnBack() { App.Nav.Show(new DecorScreen(_house)); return true; }
    }

    /// <summary>
    /// Nine konuşur: sahnenin üstünde Nine'nin yüzüyle konuşma balonu. Metin harf harf yazılır, en az birkaç saniye
    /// kalır (uzunluğa göre), dokununca kapanır. Uçup giden düz yazının yerine.
    /// </summary>
    public static class NineSpeech
    {
        private static GameObject _current;

        public static void Show(App app, RectTransform parent, string text, float minSeconds = 4f)
        {
            if (parent == null || string.IsNullOrEmpty(text)) return;
            if (_current != null) UnityEngine.Object.Destroy(_current);
            var box = Ui.Box(parent, "NineSpeech", Theme.Cream);
            Ui.Round(box, 1.4f);
            Ui.Soft(box, 12);
            _current = box.gameObject;
            var le = box.GetComponent<LayoutElement>() ?? box.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            var rt = (RectTransform)box.transform;
            // Sahnenin altında, kartın hemen üstünde (oda şeridini ve adını kapatmaz)
            rt.anchorMin = new Vector2(0.04f, 0f); rt.anchorMax = new Vector2(0.96f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0, 190);
            rt.anchoredPosition = new Vector2(0, 16);
            var face = Ui.Icon(box.transform, Art.Nine, 150, Color.white);
            var frt = (RectTransform)face.transform;
            frt.anchorMin = frt.anchorMax = new Vector2(0, 0.5f); frt.pivot = new Vector2(0, 0.5f);
            frt.sizeDelta = new Vector2(150, 150); frt.anchoredPosition = new Vector2(18, 0);
            var name = Ui.Label(box.transform, "Nine", 28, Theme.Primary, TextAnchor.UpperLeft, true, 36);
            var nrt = (RectTransform)name.transform;
            nrt.anchorMin = new Vector2(0, 1); nrt.anchorMax = new Vector2(1, 1); nrt.pivot = new Vector2(0, 1);
            nrt.offsetMin = new Vector2(186, -48); nrt.offsetMax = new Vector2(-20, -10);
            var t = Ui.Label(box.transform, "", 36, Theme.Ink, TextAnchor.UpperLeft, false);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(186, 14); trt.offsetMax = new Vector2(-24, -50);
            Ui.Fit(t, 0.7f);
            var btn = box.gameObject.AddComponent<Button>();
            btn.targetGraphic = box;
            var cg = box.gameObject.AddComponent<CanvasGroup>();
            Fx.PopIn(rt, 0.3f);
            Fx.Breathe(frt, 0.04f, 1.2f);
            Audio.Play("click", 0.5f);
            string full = "\u201C" + text + "\u201D";
            int shown = 0;
            bool closing = false;
            void Close()
            {
                if (closing || box == null) return;
                closing = true;
                Fx.Fade(cg, 1, 0, 0.3f);
                app.Delay(0.32f, () => { if (box != null) UnityEngine.Object.Destroy(box.gameObject); });
            }
            btn.onClick.AddListener(() => { if (shown < full.Length) { shown = full.Length; t.text = full; } else Close(); });
            void Type()
            {
                if (box == null || closing) return;
                if (shown < full.Length) { shown++; t.text = full.Substring(0, shown); app.Delay(0.03f, Type); return; }
                app.Delay(Mathf.Max(minSeconds, full.Length * 0.06f), Close);
            }
            Type();
        }
    }

    /// <summary>
    /// Can kaybı ve kazanımı ekranın ortasında, kaçırılmayacak biçimde gösterilir (testçi: "can geliştirmemizin önemi belli
    /// olmuyor, kullanıcı farkında değil"). Kayıpta kalp kırmızı çıkar ve düşer; kazanımda parlar ve can göstergesine uçar.
    /// Katman ekranlar arası kalıcıdır (Nav.Overlay): ekran değişse de animasyon yarıda kesilmez.
    /// </summary>
    public static class LifeFx
    {
        public static void Lost(App app)
        {
            Show(app, -1, false);
            app.Profile.LivesSeen = app.Meta.Lives.Count;
        }

        /// <summary>Son gösterilenden bu yana can arttıysa (süre doldu, çeşme, coin, hediye) kutlar. Azaldıysa sessizce eşitler.</summary>
        public static void Sync(App app)
        {
            var l = app.Meta.Lives;
            var p = app.Profile;
            if (l.Unlimited) return;
            int now = l.Count, seen = p.LivesSeen;
            if (now == seen) return;
            p.LivesSeen = now;
            app.Save();
            if (seen >= 0 && now > seen) Show(app, now - seen, now >= l.Config.Max);
        }

        private static void Show(App app, int delta, bool full)
        {
            var layer = app.Nav.Overlay;
            if (layer == null) return;
            bool loss = delta < 0;
            var holder = Ui.Rect(layer, "LifeFx");
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.6f);
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(640, 460);
            var cg = holder.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false; cg.interactable = false;
            var heart = Ui.Icon(holder, Art.Icon("heart"), 280, loss ? Theme.HeartLost : Theme.Heart);
            heart.raycastTarget = false;
            var hrt = heart.rectTransform;
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.anchoredPosition = new Vector2(0, 60);
            hrt.sizeDelta = new Vector2(280, 280);
            var num = Ui.Label(heart.transform, loss ? "−1" : "+" + delta, 110, Color.white, TextAnchor.MiddleCenter, true);
            num.raycastTarget = false;
            ((RectTransform)num.transform).Stretch(0, 0, 0, 14);
            var capBox = Ui.Box(holder, "Cap", new Color(0.17f, 0.12f, 0.09f, 0.9f));
            capBox.raycastTarget = false;
            Ui.Round(capBox, 1f, Art.Pill);
            var crt = (RectTransform)capBox.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0);
            crt.anchoredPosition = new Vector2(0, 10);
            crt.sizeDelta = new Vector2(560, 84);
            var cap = Ui.Label(capBox.transform, "", 40, Color.white, TextAnchor.MiddleCenter, true);
            cap.raycastTarget = false;
            cap.text = loss ? Loc.T($"Kalan can: {app.Meta.Lives.Count}") : full ? Loc.T("Canların doldu!") : Loc.T($"Can kazandın · {app.Meta.Lives.Count} can");
            ((RectTransform)cap.transform).Stretch(16, 0, 16, 2);

            Fx.PopIn(holder, loss ? 0.3f : 0.45f);
            if (loss) { Fx.Shake(hrt, 22, 0.45f); Haptic.Medium(); Audio.Play("invalid"); }
            else { Haptic.Success(); Audio.Play("unlock"); Particles.Emit(Burst.Stars, hrt, Vector2.zero, 18, Theme.Heart, 1.2f); }

            // Bekle, sonra: kayıpta kalp düşer ve solar; kazanımda sol üstteki can göstergesine doğru uçar.
            var lr = layer.rect;
            Vector2 from = Vector2.zero;
            Vector2 to = loss ? new Vector2(0, -lr.height * 0.25f) : new Vector2(-lr.width * 0.36f, lr.height * 0.32f);
            Fx.To(holder, loss ? 0.55f : 0.6f, loss ? Ease.OutQuad : Ease.OutCubic, k =>
            {
                if (holder == null) return;
                holder.anchoredPosition = Vector2.Lerp(from, to, k);
                holder.localScale = Vector3.one * Mathf.Lerp(1f, loss ? 0.8f : 0.25f, k);
                if (loss) holder.localRotation = Quaternion.Euler(0, 0, -18 * k);
                cg.alpha = 1 - k * k;
            }, () => { if (holder != null) UnityEngine.Object.Destroy(holder.gameObject); }, loss ? 1.0f : 1.2f, "lifefx");
        }
    }
}
