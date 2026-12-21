using System.Collections.Generic;
using Kilim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// 2 · Oyun ekranı (Spec 1 §1–§5, Spec 3 §1 ekran 2 ve 9). Üst: duraklat, bölüm, desen çubuğu (yıldız eşikleri
    /// çubuğun altında), desen kartı. Orta: tahta. Alt: kalan parça, 4'lü tezgâh (+ Tek İlmek yuvaları), güçlendiriciler.
    /// His: yerleşen hücreler zıplar, eşleşenler altın parlar, yıldız eşiği geçilince kutlama, geçersiz bırakmada titreme.
    /// </summary>
    public sealed class GameScreen : UiScreen
    {
        public override bool Glow => true;
        public const float BoardSize = 1000f;
        public const float BoardPad = 38f;
        public const float CellGap = 6f;
        public const float DragLift = 180f;

        private bool _undoneThisMove;
        private static readonly string[] Praise = { "Güzel!", "Harika!", "Muhteşem!", "Usta işi!" };

        private readonly LevelRun _run;
        private GameSession S => _run.Session;
        private LevelData L => _run.Level;
        private HintLevel _hint;

        private RectTransform _board;
        private Image[,] _cells;
        private Image[,] _glyphs;
        private Outline[,] _outlines;
        private float _pitch;
        private readonly HashSet<Cell> _ghost = new HashSet<Cell>();
        private string _ghostColor;

        private RectTransform _trayRow, _bonusRow;
        private float _traySize = 228;
        private readonly List<TraySlotView> _slots = new List<TraySlotView>();
        private Text _remaining, _percent, _star2, _star3;
        private bool _light;                       // zincir ödülü: bir hamle boyunca desen tahtada aydınlık
        // Bölüm süresi (ilk dokunuşta başlar; modal/duraklatmada durur)
        private bool _timerOn, _timerStarted, _timeUpShown, _softTimer;
        private float _timeLeft;
        private int _timeTotal, _extendsAd, _lastWholeSec = -1;
        private Text _timerText;
        private Image _timerBg;
        private Rank _rank;
        private HintLevel EffHint => _traceOn || (_light && S.Chain > 0) || S.LightMoves > 0 ? HintLevel.Full : _hint;
        /// <summary>"Nine yol göstersin" kullanıldı: desen izi bu denemenin sonuna kadar tahtada tam görünür.</summary>
        private bool _traceOn;
        /// <summary>Nine'nin kurtarma planı: bölüm bitene kadar sıradaki hamle tahtada ve tezgâhta parlar.</summary>
        private HintPolicy.Rescue _rescue;
        private RectTransform _powerRow, _mothLayer;
        private readonly List<Image> _mothViews = new List<Image>();
        private System.Action<float> _bar;
        private RectTransform _boosterRow;
        private Text _hintText;
        private bool _swapMode;
        private bool _ending;
        private int _streak;
        private int _starsShown = 1;
        private BoosterService _boosters;

        public GameScreen(LevelRun run) { _run = run; }
        /// <summary>Tezgâh sıfırlandıktan sonra: hedef kartı yeniden gösterilmez.</summary>
        public GameScreen(LevelRun run, bool skipGoalIntro) { _run = run; _goalShown = skipGoalIntro; }

        /// <summary>Bölüm başında ayrılan can henüz "kaybedilmedi": gösterge tam sayıyı gösterir, can kayıp anında görünür şekilde düşer.</summary>
        private bool _lifeHeld, _lifeInit;

        /// <summary>Kayıp anı (süre doldu / yeniden başla / çık): can göstergesinde −1 ya da "can gitmedi" geri bildirimi.</summary>
        public void OnLifeResolved(bool free)
        {
            _lifeHeld = false;
            if (_livesText == null) return;
            var pill = (RectTransform)_livesText.transform.parent;
            if (free)
            {
                Fx.FloatText(pill, new Vector2(0, 70), Loc.T("Can gitmedi"), Theme.Ok, 44);
                Fx.Pop(pill, 1.12f);
            }
            else
            {
                UpdateLives();
                Fx.FloatText(pill, new Vector2(0, 70), "−1 ♥", Theme.Heart, 64);
                Particles.Emit(Burst.Sparkle, pill, Vector2.zero, 10, Theme.Heart, 0.8f);
                Haptic.Medium();
            }
        }

        public bool SwapMode => _swapMode;

        public override void Build(RectTransform root)
        {
            if (App.QaAutoDemo) App.Delay(3f, () => QaDemo());
            if (!_lifeInit) { _lifeInit = true; _lifeHeld = !_run.IsDaily && !App.Meta.Lives.Unlimited; }
            _boosters = new BoosterService(App.Meta.Wallet, App.Config.Economy);
            // Müzik: 10 bölümde bir değişen makam teması; boss bölümünde katmanlar daha dolu başlar (eski sentez boss parçası kalktı)
            Audio.LayerFloor = L.Boss && !_run.IsDaily ? 1 : 0;
            Audio.UseTheme(MusicThemes.ClipsFor(L.Id));
            MusicThemes.Prefetch(App, L.Id);
            Audio.Track(MusicFor(L, _run.IsDaily));
            bool master = App.Profile.MasterMode && !_run.IsDaily;
            // Uzman: iz Dengeli'den bir kademe az (5–15 yalnız şekil, 16+ boş tahta). Eskiden 5. bölümde tahta bir anda boşalıyordu.
            _hint = HintPolicy.For(L.Id, App.Profile.EasyMode, _run.IsDaily, master, App.Config.TutorialLastLevel);
            _rank = Mechanics.RankOf(L.Id);
            // Süre 6. bölümden (17.12; eskiden 21): ilk 5 bölümde, Sakin tarzda ve Günün Deseni'nde süre yok.
            // 6–10 bol süre; 20. bölüme kadar süre dolarsa bölüm kaybedilmez (yalnız süre bonusu gider).
            _timerOn = App.Config.TimedLevel(L.Id, App.Profile.EasyMode, _run.IsDaily);
            _softTimer = _timerOn && App.Config.SoftTimer(L.Id);
            _run.Timed = _timerOn;
            _timeTotal = LevelTimer.Seconds(L, S.Board.Knots.Count, App.Profile.EasyMode, App.Config.TimerMult * App.Config.EarlyTimerMult(L.Id) * (App.Config.TierOn ? App.Config.TierTimerMult[L.Tier] : 1.0) * (master ? PlayStyles.MasterTimerMult : 1.0)
                * (_run.AssistLevel >= 1 ? 1 + App.Config.AssistTimePct / 100.0 : 1.0));   // uyarlanır yardım: sessizce daha uzun süre
            _timeLeft = _timeTotal;
            S.StateChanged += OnState;
            S.AutoUndone += _ =>
            {
                _streak = 0; _undoneThisMove = true;   // sökülen hamle için "Harika!" gibi övgü çıkmasın
                // Parça sığsa da desen tamamlanamıyorsa oyuncu aynı çıkmaza döner: tamamlanabilir hâle kadar sök.
                // Tüm modlarda (Günün Deseni dahil): tamamlanabildiği kanıtlanamıyorsa en az geri almayla çözülebilir hâle dön.
                // Eskiden Günün Deseni ve 31+ bölümler hariçti; oyuncu %81'de aynı sökülen hamleyle sonsuz döngüye giriyordu.
                int extraUndo = _rescue == null && S.State == SessionState.Playing && HintSolver.Solvable(L, S) != true ? HintPolicy.RewindUntilSolvable(L, S) : 0;
                Refresh();
                Audio.Play("rotate", 0.7f);
                App.Analytics.Track("stuck_undo", ("level", L.Id), ("count", S.AutoUndoCount), ("daily", _run.IsDaily));
                // Tıkanma artık bir pencereyle bölünmez: son ilmek sessizce sökülür, kısa bir not çıkar, oyun sürer.
                // Aynı bölümde üçüncü kez olursa yardım seçenekleri sunulur.
                // Uyarlanır yardım: tıkanma zorlanma puanı sayılır (Sakin'de kayıp olmadığı için asıl sinyal bu).
                int assist = Assisted ? App.Meta.Struggle(L.Id, StruggleReason.Stuck) : 0;
                App.Save();
                if (Assisted && App.Meta.ShouldOfferChurnHelp(L.Id))
                {
                    ToastWhenFree(Loc.T("Desen tıkanmıştı, son hamleleri söktük."), 2f);
                    App.AssistOffer(L.Id, () => { if (!Closed) { Refresh(); ShowNextMoveGhost(4f); } }, inLevel: true);
                    return;
                }
                if (_run.IsDaily || App.Profile.EasyMode || S.AutoUndoCount < 3 || assist >= 2)   // Sakin tarzda pencere hiç açılmaz
                {
                    int undoSteps = S.LastAutoUndoSteps + extraUndo;
                    ToastWhenFree(undoSteps > 1
                        ? Loc.T("Desen tıkanmıştı, son {0} hamleyi söktük. Kalan parçalar artık sığıyor.").Replace("{0}", undoSteps.ToString())
                        : Loc.T("Bir ilmek söktük. Parçayı başka bir yere dene."), 3f);
                    if (assist >= 2) NineHelp();
                    else if (extraUndo > 0 || _run.IsDaily || L.Id <= App.Config.Lives.FreeUntilLevel || App.Profile.EasyMode) ShowNextMoveGhost(3f);
                    return;
                }
                StuckDecision();
            };

            Ambient.Add(root, 1.2f);
            var v = Ui.VStack(root, 14, 20).Stretch();
            BuildTop(v);
            BuildBoard(v);
            BuildHintZone(v);   // tahta ile tezgâh arasındaki boşluk: Nine'nin ipucu balonu (eskiden tepede düz yazıydı)
            var remRow = Ui.Rect(v, "RemainingRow");
            Ui.Size(remRow.gameObject, -1, 50);
            var remPill = Ui.Box(remRow, "RemainingPill", Theme.Cream);
            Ui.Round(remPill, 1f, Art.Pill);
            Ui.Soft(remPill, 4);
            var remRt = (RectTransform)remPill.transform;
            remRt.anchorMin = remRt.anchorMax = remRt.pivot = new Vector2(0.5f, 0.5f);
            remRt.sizeDelta = new Vector2(440, 48);
            _remaining = Ui.Label(remPill.transform, "", 32, Theme.Ink, TextAnchor.MiddleCenter, true);
            ((RectTransform)_remaining.transform).Stretch(16, 0, 16, 2);
            // Coin: ipucu/güçlendirici harcadıkça sayaç akarak düşer
            var coinT = Ui.CoinPill(remRow, App);
            var cpr = (RectTransform)coinT.transform.parent;
            var cle = cpr.GetComponent<LayoutElement>() ?? cpr.gameObject.AddComponent<LayoutElement>();
            cle.ignoreLayout = true;
            cpr.anchorMin = cpr.anchorMax = cpr.pivot = new Vector2(1f, 0.5f);
            cpr.sizeDelta = new Vector2(210, 58);
            cpr.anchoredPosition = new Vector2(-24, 0);
            coinT.fontSize = 30;
            // Can: soldaki eş pill (coin sağda) — kayıp/kazançta sayı değişimi oyun içinde görünür
            if (!_run.IsDaily)
            {
                _livesText = Ui.Pill(remRow, Art.Icon("heart"), "", 210, 58);
                var lpr = (RectTransform)_livesText.transform.parent;
                foreach (var i in lpr.GetComponentsInChildren<Image>()) if (i.sprite == Art.Icon("heart")) i.color = Theme.Primary;
                var lle = lpr.GetComponent<LayoutElement>() ?? lpr.gameObject.AddComponent<LayoutElement>();
                lle.ignoreLayout = true;
                lpr.anchorMin = lpr.anchorMax = lpr.pivot = new Vector2(0f, 0.5f);
                lpr.sizeDelta = new Vector2(210, 58);
                lpr.anchoredPosition = new Vector2(24, 0);
                _livesShown = -1;
                UpdateLives();
            }
            // Uzun telefonlar (iPhone 1170×2532 › ~2340 birim): fazla yükseklik tezgâha gider, parçalar irileşir.
            float extra = Mathf.Clamp(1080f * Screen.height / Mathf.Max(1, Screen.width) - 2000f, 0, 420);
            // 4 yuva + 3 boşluk ekran genişliğine (1080) sığmalı; uzun telefonda yükseklik kazancı genişliği aşmasın.
            _traySize = Mathf.Min(228 + extra * 0.4f, (1080f - 120f - 3 * 14f) / GameSession.TraySlots);
            if (S.PowersEnabled) _powerRow = Ui.HStack(v, 16, 0, TextAnchor.MiddleCenter, 112, "Powers");
            _trayRow = Ui.HStack(v, 14, 0, TextAnchor.MiddleCenter, _traySize + 8, "Tray");
            _bonusRow = Ui.HStack(v, 14, 0, TextAnchor.MiddleCenter, 120, "Bonus");
            _boosterRow = Ui.HStack(v, 16, 0, TextAnchor.MiddleCenter, 160, "Boosters");
            // Düğmeler sabit genişlikte ve ortada (17.12): tek başına kalan İpucu bütün satırı kaplayıp ekranın en büyük,
            // en parlak düğmesi oluyordu (ilk 3 bölümde oyuncuyu coin harcamaya çağırıyordu).
            _boosterRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            // Alt boşluk: ana çubuğu olan telefonlarda (iPhone, hareketle gezinen Android) güvenli alan zaten boşluk bırakır;
            // üstüne 60 birim daha eklenince altta geniş boş bant kalıyordu.
            var bottomPad = Ui.Rect(v, "BottomPad");
            Ui.Size(bottomPad.gameObject, -1, Screen.safeArea.yMin > 1f ? 16 : 60);

            BuildTray();
            App.Delay(0.8f, () => ShowRotateCoach());
            BuildBoosters();
            Refresh();
            _starsShown = CurrentStars();
            IntroBoard();
            ShowIntroHints();
            _rootRt = root;
            if (App.Config.GoalIntroOn && !_goalShown) { _goalShown = true; ShowGoalIntro(); }
            App.Delay(1.2f, () => AssistIntro(0));
            App.Delay(0.9f, () => CoachTours(root));   // hedef ekranı açıkken bekler (HasModal)
            TierCoinBadge(0);   // hedef ekranı açıkken bekler (HasModal)
        }

        private bool _goalShown;

        /// <summary>
        /// Bölüm başı hedef ekranı: dokunacağın desen ortada büyük gelir ("Bu deseni doku" + renk/parça/düğüm/süre).
        /// "Başla" deyince kart küçülerek sağ üstteki hedef kartının yerine uçar; süre ancak sonra işler.
        /// Zor/ekstra/ultra bölümlerin şeridi, coin bonusu ve güçlendirici teklifi de burada (eskiden ayrı pencereydi).
        /// Tekrar denemede ve ileri bölümlerde kısa gösterim: dokununca ya da kendiliğinden geçer.
        /// </summary>
        private System.Action _goalBegin;

        private void ShowGoalIntro()
        {
            var app = App;
            var cfg = app.Config;
            bool hard = cfg.TierOn && L.IsHardTier && !_run.IsDaily;
            bool quick = !hard && (_run.Attempt > 1 || L.Id > cfg.GoalIntroFullUntil);
            var card = app.Nav.Modal(dimTapCloses: false);
            bool begun = false;
            RectTransform bigRt = null;

            if (hard)
            {
                bool boss = L.Tier == LevelTier.Boss, extreme = L.Tier == LevelTier.Extreme, ultra = L.Tier == LevelTier.Ultra;
                var rib = Ui.Box(card, "HardRibbon", ultra ? Theme.Hex("1A1010") : extreme ? Theme.Hex("6A2C7A") : boss ? Theme.NavyDeep : Theme.Primary, -1, 84);
                Ui.Round(rib, 1f, Art.Pill);
                var rt = Ui.Label(rib.transform, ultra ? "ULTRA ZOR BÖLÜM" : extreme ? "EKSTRA ZOR BÖLÜM" : boss ? "ZORLU BÖLÜM" : "ZOR BÖLÜM", 48,
                                  ultra ? Theme.Danger : boss || extreme ? Theme.Gold : Color.white, TextAnchor.MiddleCenter, true);
                ((RectTransform)rt.transform).Stretch();
                Fx.PopIn(rib.transform, 0.4f);
                if (ultra || extreme) Juice.Shake(8f, 0.25f);
            }
            if (L.IsSurprise && !_run.IsDaily)
            {
                var rib = Ui.Box(card, "SurpriseRibbon", SurpriseTint(L.SurprisePalette), -1, hard ? 64 : 84);
                Ui.Round(rib, 1f, Art.Pill);
                var rt = Ui.Label(rib.transform, Loc.T($"SÜRPRİZ DESEN · {SurpriseName(L.SurprisePalette)}").ToUpper(), hard ? 36 : 44, Theme.InkDark, TextAnchor.MiddleCenter, true);
                ((RectTransform)rt.transform).Stretch();
                Ui.Fit(rt, 0.6f);
                Fx.PopIn(rib.transform, 0.4f);
                Particles.Emit(Burst.Stars, (RectTransform)card, Vector2.zero, 14, Theme.Gold, 1f);
            }
            // Her 5 bölümde yeni tezgâh havası (15.12): yeni bloğun ilk bölümünde küçük şerit (oyuncu ilerlediğini görsün)
            string chap = ChapterPalette(L.Id);
            if (chap != null && !L.IsSurprise && !_run.IsDaily && L.Id % 5 == 1 && !hard)
            {
                var rib = Ui.Box(card, "ChapterRibbon", ChapterTint(L.Id), -1, 72);
                Ui.Round(rib, 1f, Art.Pill);
                var rt = Ui.Label(rib.transform, (Loc.T("Yeni tezgâh") + " · " + SurpriseName(chap)).ToUpper(), 38, Theme.InkDark, TextAnchor.MiddleCenter, true);
                ((RectTransform)rt.transform).Stretch();
                Ui.Fit(rt, 0.6f);
                Fx.PopIn(rib.transform, 0.4f);
            }
            Ui.Label(card, _run.EventDay >= 0 ? "Kış Deseni" : _run.IsFree ? "Serbest dokuma" : _run.IsDaily ? "Günün deseni" : "Bu deseni doku", 52, Theme.Ink, TextAnchor.MiddleCenter, true);

            // Büyük hedef (sağ üstteki kartın aynısı: ahşap çerçeve + açık paspas)
            const float Big = 520f;
            var holder = Ui.Rect(card, "GoalHolder");
            Ui.Size(holder.gameObject, -1, Big + 20);
            var big = Ui.Box(holder, "GoalBig", Color.white);
            if (Art.FrameWood != null) { big.sprite = Art.FrameWood; big.type = Image.Type.Sliced; big.pixelsPerUnitMultiplier = 1.2f; }
            else big.color = Theme.BoardBg;
            Ui.Soft(big, 10);
            bigRt = (RectTransform)big.transform;
            bigRt.anchorMin = bigRt.anchorMax = bigRt.pivot = new Vector2(0.5f, 0.5f);
            bigRt.sizeDelta = new Vector2(Big, Big);
            var mat = Ui.Box(big.transform, "Mat", Theme.Mat);
            mat.raycastTarget = false;
            ((RectTransform)mat.transform).Stretch(30, 30, 30, 30);
            DrawPattern(big.transform, Big, 44);
            Fx.PopIn(bigRt, 0.4f);

            // Kısa bilgi: renk, parça, düğüm, süre
            int colors = System.Linq.Enumerable.Count(System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(L.Queue, q => q.Color)));
            var info = new List<string> { Loc.T($"{colors} renk"), Loc.T($"{L.Queue.Count} parça") };
            if (S.Board.Knots.Count > 0) info.Add(Loc.T($"{S.Board.Knots.Count} düğüm"));
            if (S.Moths.Count > 0) info.Add(Loc.T($"{S.Moths.Count} güve"));
            if (L.Gold.Count > 0 && !_run.IsDaily) info.Add(Loc.T($"{L.Gold.Count} altın ilmek"));
            if (_timerOn) info.Add(Loc.T($"{Clock(_timeTotal)} süre"));
            Ui.Label(card, string.Join("  ·  ", info), 34, Theme.Muted, TextAnchor.MiddleCenter, true);

            if (hard)
            {
                int pct = cfg.TierBonusPct(L.Tier);
                if (pct > 0) Ui.Label(card, Loc.T($"Kazanırsan +%{pct} coin"), 34, Theme.Ink, TextAnchor.MiddleCenter, true);
                if (cfg.TierBoosterOfferOn) StrongStartOffer(card);
            }

            void Begin()
            {
                if (begun || Closed) return;
                begun = true;
                app.Analytics.Track("goal_intro_start", ("level", L.Id), ("quick", quick ? 1 : 0));
                var target = FindRt(Root, "PatternCard");
                // Büyük kartı en üst katmana taşı, pencereyi kapat, kartı hedef yerine uçur
                if (bigRt != null && target != null)
                {
                    bigRt.SetParent(app.Nav.Overlay, true);
                    var from = bigRt.position;
                    var to = target.position;
                    float s1 = target.rect.width / Mathf.Max(1f, bigRt.rect.width);
                    app.Nav.Close(card);
                    Audio.Play("rotate", 0.7f);
                    Fx.To(bigRt, 0.45f, Ease.InOutSine, k =>
                    {
                        bigRt.position = Vector3.Lerp(from, to, k);
                        float s = Mathf.Lerp(1f, s1, k);
                        bigRt.localScale = new Vector3(s, s, 1);
                    }, () =>
                    {
                        if (bigRt != null) UnityEngine.Object.Destroy(bigRt.gameObject);
                        if (Closed || target == null) return;
                        Fx.Pop(target, 1.18f);
                        Particles.Emit(Burst.Sparkle, target, Vector2.zero, 10, Theme.Gold, 0.8f);
                        // İlk bölümlerde: hedef kartının yeri ve dokununca büyüdüğü öğretilsin.
                        // Etiket kartın sol altında ve EN ÜST katmanda (17.12): kart sağ üst köşede olduğu için ortalanmış yazı ekran
                        // kenarında kesiliyordu; kartın çocuğu olarak çizilince de üstüne tahta çerçevesi biniyor, yarısı görünmüyordu.
                        if (L.Id <= 5 && !_run.IsDaily)
                        {
                            var ov = app.Nav.Overlay;
                            if (ov != null)
                            {
                                Vector2 at = (Vector2)ov.InverseTransformPoint(target.TransformPoint(target.rect.center)) - ov.rect.center;
                                Fx.FloatText(ov, at + new Vector2(-150, -176), Loc.T("Dokun, büyüt"), Theme.Primary, 34);
                            }
                        }
                    });
                }
                else app.Nav.Close(card);
            }

            _goalBegin = Begin;
            Ui.Button(card, "Başla", Begin, Theme.Primary, Theme.OnAccent, 130, 46);
            if (hard) Ui.Button(card, "Vazgeç", () =>
            {
                begun = true;
                app.AbandonBeforePlay(_run);
            }, Theme.Neutral, Theme.Ink, 96, 32);
            if (quick)
            {
                // Tekrar denemede/ileri bölümlerde yavaşlatmasın: kendiliğinden ya da dokununca geçer
                var tap = card.gameObject.GetComponent<Button>() ?? card.gameObject.AddComponent<Button>();
                tap.onClick.AddListener(Begin);
                app.Delay(cfg.GoalIntroQuickSec, Begin);
            }
            Audio.Play(hard ? "unlock" : "click", 0.6f);
        }

        private RectTransform _hintBubble;
        private CanvasGroup _hintGroup;
        private RectTransform _hintZone;
        private string _hintShown;

        /// <summary>
        /// Tahtanın altındaki esnek alan: ipucu varsa Nine'nin yüzüyle birlikte balon olarak belirir, hafifçe nefes alır;
        /// yoksa alan boş kalır. Uzun telefonlarda alttaki beyaz boşluk böylece işe yarar.
        /// </summary>
        private void BuildHintZone(Transform v)
        {
            var zone = Ui.Rect(v, "HintZone");
            var zle = zone.gameObject.AddComponent<LayoutElement>();
            zle.flexibleHeight = 1; zle.minHeight = 128; zle.preferredHeight = 128;
            var bub = Ui.Box(zone, "HintBubble", Theme.Cream);
            Ui.Round(bub, 1.1f);
            Ui.Soft(bub, 6);
            var ol = bub.gameObject.AddComponent<Outline>();
            ol.effectColor = Theme.WithAlpha(Theme.Gold, 0.9f);
            ol.effectDistance = new Vector2(3, -3);
            _hintBubble = (RectTransform)bub.transform;
            // Balon metne göre boyutlanır (sol kenar sabit, Nine'nin yüzü solda); kısa sözde küçük kalır
            _hintBubble.anchorMin = _hintBubble.anchorMax = new Vector2(0.03f, 0.5f);
            _hintBubble.pivot = new Vector2(0f, 0.5f);
            _hintBubble.sizeDelta = new Vector2(600, 96);
            _hintZone = zone;
            _hintGroup = bub.gameObject.AddComponent<CanvasGroup>();
            _hintGroup.alpha = 0;
            // Bildirimler bu boş alanda çıksın (altta güçlendirici düğmelerini kapatıyordu)
            var zoneRt = zone;
            App.Nav.ToastWorldY = () => zoneRt != null && !Closed ? zoneRt.position.y : (float?)null;
            var face = Ui.Icon(bub.transform, Art.Nine, 88);
            _hintFace = face;
            var frt = (RectTransform)face.transform;
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0, 0.5f);
            frt.anchoredPosition = new Vector2(14, 0);
            frt.sizeDelta = new Vector2(88, 88);
            _hintText = Ui.Label(bub.transform, "", 34, Theme.Ink, TextAnchor.MiddleLeft, false);
            ((RectTransform)_hintText.transform).Stretch(Art.Nine != null ? 116 : 24, 10, 26, 10);
            _hintText.resizeTextForBestFit = false;
            _hintShown = "";
        }

        /// <summary>İpucu metni değiştiyse balonu göster/gizle; yeni ipucu zıplayarak gelir.</summary>
        private void SyncHintBubble()
        {
            if (_hintText == null || _hintBubble == null) return;
            string raw = _hintText.text ?? "";
            if (raw == _hintShown) return;
            // "Nine: \"…\"" biçimi: yüz zaten balonda, ön eki ve tırnakları at
            string clean = raw.StartsWith("Nine: ") ? raw.Substring(6).Trim('"', '“', '”', ' ') : raw;
            if (clean != raw) { _hintText.text = clean; }
            _hintShown = _hintText.text;
            bool on = !string.IsNullOrEmpty(_hintShown);
            if (_hintFace != null && on) _hintFace.sprite = Art.NineFor(_hintShown) ?? _hintFace.sprite;
            Fx.Fade(_hintGroup, _hintGroup.alpha, on ? 1 : 0, 0.25f);
            if (on)
            {
                // Genişlik ölçümü yerleşim kurulmadan (ör. Günün Deseni açılışı) 100 px dönüyordu ve balon daralıp kelimeleri
                // bölüyordu: tuval genişliği (1080) esas alınır, yazı boyutu eskisi gibi kalır, yalnız mavi alan söze göre daralır.
                float zw = Mathf.Max(_hintZone != null ? _hintZone.rect.width : 0f, 1000f);
                Ui.FitBubble(_hintBubble, _hintText, zw * 0.94f, Art.Nine != null ? 116 : 24, 26, 104);
                Fx.PopIn(_hintBubble, 0.35f);
                Audio.Play("click", 0.35f);
            }
        }

        private static RectTransform FindRt(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return (RectTransform)t;
            for (int i = 0; i < t.childCount; i++) { var r = FindRt(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }

        /// <summary>İlk açılış rehberi: oyun ekranı öğeleri (bir kez), süre ilk geldiğinde sayaç, güçlendiriciler açılınca alt sıra.</summary>
        private void CoachTours(RectTransform root)
        {
            if (Closed || root == null || _run.IsDaily) return;
            if (S.State != SessionState.Playing || _ending) return;
            if (App.Nav.HasModal) { App.Delay(1f, () => CoachTours(root)); return; }
            var steps = new System.Collections.Generic.List<Coach.Step>();
            // Zamanında rehber: ilk bölümde önce yalnızca tezgâh (sürüklemeden önce); hedef ve ilerleme ilk yerleşimden
            // sonra (CoachAfterPlace); yardımcılar 3. bölümde. "Durdur" anlatılmaz. Eski "game_basic" görenler atlanır.
            if (!Coach.Seen(App, "game_basic") && !Coach.Seen(App, "game_tray"))
            {
                steps.Add(new Coach.Step(_trayRow, "Parçaların", "Parçayı tahtaya sürükle. Dokunursan döner. Aynı renkli izin üstüne koy."));
                Coach.Run(App, "game_tray", steps);
                return;
            }
            // İpucu rehberi ilk yerleşimden sonra (17.12): "Bu deseni doku" kartının hemen ardından ikinci pencere oluyordu.
            if (L.Id >= 3 && S.PlacementCount >= 1 && !Coach.Seen(App, "game_basic") && !Coach.Seen(App, "game_hint") && _hintBtn != null)
            {
                steps.Add(new Coach.Step((RectTransform)_hintBtn.transform, "İpucu", "Takılırsan doğru parçayı ve yerini gösterir."));
                Coach.Run(App, "game_hint", steps);
                return;
            }
            if (_timerOn && _timerBg != null && !Coach.Seen(App, "game_timer"))
            {
                steps.Add(new Coach.Step((RectTransform)_timerBg.transform, "Süre", _softTimer
                    ? "İlk dokunuşunda başlar. Süre içinde bitirirsen bonus coin kazanırsın; süre dolarsa bölüm kaybolmaz."
                    : "İlk dokunuşunda başlar. Süre biterse ek süre alabilir ya da yeniden deneyebilirsin."));
                Coach.Run(App, "game_timer", steps);
                return;
            }
            if (_boosterRow != null && !Coach.Seen(App, "game_boosters"))
            {
                // Her düğme kendi adıyla anlatılır (17.12): eskiden ilk düğme hep "Geri Al" diye anlatılıyordu; oyuncunun elinde
                // yalnız sandıktan gelen Değiştir varken balon Değiştir'i gösterip Geri Al'ı anlatıyordu.
                for (int i = 0; i < _boosterRow.childCount && steps.Count < 2; i++)
                {
                    var b = (RectTransform)_boosterRow.GetChild(i);
                    if (b == null || !b.name.StartsWith("B_") || !b.gameObject.activeInHierarchy) continue;
                    string what = b.name == "B_" + Booster.Undo ? Loc.T("Geri Al son hamleyi geri alır.")
                        : b.name == "B_" + Booster.Swap ? Loc.T("Değiştir, dokunduğun parçayı sıranın sonuna yollar; yerine sıradaki gelir.")
                        : Loc.T("Yama tek boş kareyi kapatır.");
                    steps.Add(steps.Count == 0
                        ? new Coach.Step(b, "Güçlendiriciler", what + " " + Loc.T("Yeşil rozet kalan hakkın; hak bitince fiyatı görünür, sorulmadan coin harcanmaz."))
                        : new Coach.Step(b, "Güçlendirici", what));
                }
                if (steps.Count > 0) Coach.Run(App, "game_boosters", steps);
            }
        }

        public override void OnClose()
        {
            S.StateChanged -= OnState;
            Audio.Track("music_menu");
        }

        public override bool OnBack() { Pause(); return true; }

        // -----------------------------------------------------------------
        // Üst çubuk
        // -----------------------------------------------------------------

        private void BuildTop(Transform parent)
        {
            var top = Ui.HStack(parent, 18, 0, TextAnchor.MiddleCenter, 146, "Top");
            if (parent is RectTransform prt) BrandUi.Chrome(prt, top, true);
            var tg = top.GetComponent<HorizontalLayoutGroup>();
            tg.childForceExpandWidth = false;
            tg.padding = new RectOffset(14, 14, 7, 7);
            var topBg = top.gameObject.AddComponent<Image>();
            topBg.color = Theme.WithAlpha(Theme.Cream, 0.96f);
            Ui.Round(topBg, 1.2f);
            Ui.Soft(topBg, 8);
            var pause = Ui.Button(top, "", Pause, Theme.Panel, Theme.Ink, 112, 40, 112);
            pause.name = "Pause";
            Ui.Icon(pause.transform, Art.Icon("pause"), 52, Theme.Ink);
            // Tezgâhı sıfırla: menüye girmeden görünür düğme (testçi isteği). İlk 3 hamlede can götürmez.
            var reset = Ui.Button(top, "", () => ResetBoard(true), Theme.Panel, Theme.Ink, 112, 40, 92);
            reset.name = "Reset";
            Ui.Icon(reset.transform, Art.Icon("replay"), 46, Theme.Ink);
            if (_timerOn)
            {
                _timerBg = Ui.Box(top, "Timer", Theme.NavyDeep, 150, 112);
                Ui.Size(_timerBg.gameObject, 150, 112, 0);
                Ui.Gloss(_timerBg, 0.6f);
                var tv = Ui.VStack(_timerBg.transform, 0, 0, TextAnchor.MiddleCenter);
                tv.Stretch(4, 6, 4, 10);
                var clk = Art.Icon("clock");   // ⏱ yazı tipinde yok (boş çıkıyordu): çizilmiş simge
                if (clk != null) { var ci = Ui.Icon(tv, clk, 30); ci.color = Theme.Gold; Ui.Size(ci.gameObject, 30, 34, 0); }
                _timerText = Ui.Label(tv, Clock(_timeTotal), 40, Color.white, TextAnchor.MiddleCenter, true, 48);
            }

            var mid = Ui.VStack(top, 8, 0, TextAnchor.MiddleCenter);
            Ui.Size(mid.gameObject, -1, 132, 1);
            string title = _run.EventDay >= 0 ? Loc.T($"Kış Deseni · {_run.EventDay + 1}. gün") : _run.IsFree ? "Serbest Dokuma" : _run.IsDaily ? "Günün Deseni"
                : App.Config.TierOn && App.Config.TierBadgeOn && L.Tier == LevelTier.Ultra ? $"Bölüm {L.Id} · Ultra Zor"
                : App.Config.TierOn && App.Config.TierBadgeOn && L.Tier == LevelTier.Extreme ? $"Bölüm {L.Id} · Ekstra Zor"
                : App.Config.TierOn && App.Config.TierBadgeOn && L.Tier == LevelTier.Boss ? $"Bölüm {L.Id} · Zorlu"
                : App.Config.TierOn && App.Config.TierBadgeOn && L.Tier == LevelTier.Hard ? $"Bölüm {L.Id} · Zor"
                : L.IsSurprise ? Loc.T($"Bölüm {L.Id} · Sürpriz")
                : $"Bölüm {L.Id}";
            // Başlık kısa kalsın: zorluk etiketi varsa rütbe yazılmaz (3 parçalı başlık sığmıyordu); zorluk renkli.
            bool tierTag = title.Contains(" · ");
            if (tierTag)
            {
                int k = title.IndexOf(" · ");
                string tierHex = L.Tier == LevelTier.Ultra ? "C0392B" : L.Tier == LevelTier.Extreme ? "6A2C7A" : "B8432F";
                title = title.Substring(0, k) + $" · <color=#{tierHex}>{title.Substring(k + 3)}</color>";
            }
            else if (!_run.IsDaily && _rank.Index > 0) title += $"  ·  {Loc.T(_rank.Name)}";
            Ui.Label(mid, title, 44, Theme.Ink, TextAnchor.MiddleCenter, true, 54);

            var barRow = Ui.HStack(mid, 12, 0, TextAnchor.MiddleCenter, 70);
            barRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var barHolder = Ui.Rect(barRow, "BarHolder");
            Ui.Size(barHolder.gameObject, -1, 70, 1);
            var barArea = Ui.Rect(barHolder, "BarArea");
            barArea.anchorMin = new Vector2(0, 1);
            barArea.anchorMax = new Vector2(1, 1);
            barArea.pivot = new Vector2(0.5f, 1);
            barArea.sizeDelta = new Vector2(0, 38);
            _bar = Ui.Bar(barArea, 38, Theme.Gold, Theme.Neutral);
            ((RectTransform)barArea.GetChild(0)).Stretch();
            var barFill = barArea.GetChild(0).Find("Fill");
            if (barFill != null) Fx.Shimmer(barFill.GetComponent<Image>(), 2.4f, 0.7f);
            // Yıldız eşikleri çubuğun ALTINDA (başlıkla çakışmaz).
            float t2 = (float)L.Star2Cells / L.Star3Cells;
            _star2 = Marker(barHolder, t2, "★★");
            if (S.MinMatchToWin > 0 && S.MinMatchToWin < L.Star2Cells) Marker(barHolder, (float)S.MinMatchToWin / L.Star3Cells, "★");   // geçme eşiği
            _star3 = Marker(barHolder, 1f, "★★★");
            var pctBox = Ui.Box(barRow, "Percent", Theme.NavyDeep, 112, 52);
            Ui.Round(pctBox, 1f, Art.Pill);
            Ui.Size(pctBox.gameObject, 112, 52, 0);
            _percent = Ui.Label(pctBox.transform, "%0", 32, Color.white, TextAnchor.MiddleCenter, true);
            ((RectTransform)_percent.transform).Stretch(0, 0, 0, 2);

            PatternCard(top, 136);   // her modda: kolay modda da referans kaybolmasın
        }

        private static Text Marker(RectTransform holder, float t, string label)
        {
            var m = Ui.Box(holder, "Marker", Theme.NavyDeep);
            m.sprite = null;
            m.type = Image.Type.Simple;
            m.raycastTarget = false;
            var rt = (RectTransform)m.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(t, 1);
            rt.pivot = new Vector2(t >= 1 ? 1 : 0.5f, 1);
            rt.sizeDelta = new Vector2(4, 42);
            var lbl = Ui.Label(holder, label, 28, Theme.Muted, t >= 1 ? TextAnchor.UpperRight : TextAnchor.UpperCenter, true);
            var lrt = (RectTransform)lbl.transform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(t, 1);
            lrt.pivot = new Vector2(t >= 1 ? 1 : 0.5f, 1);
            lrt.anchoredPosition = new Vector2(0, -42);
            lrt.sizeDelta = new Vector2(120, 32);
            return lbl;
        }

        /// <summary>Desen kartı: hedef desenin küçük önizlemesi. Dokununca büyür (ipucu azaldıkça desen buradan okunur).</summary>
        private void PatternCard(Transform parent, float size)
        {
            var card = Ui.Box(parent, "PatternCard", Color.white, size, size);
            if (Art.FrameWood != null) { card.sprite = Art.FrameWood; card.type = Image.Type.Sliced; card.pixelsPerUnitMultiplier = 3.2f; }
            else card.color = Theme.BoardBg;
            Ui.Size(card.gameObject, size, size, 0);
            Ui.Soft(card, 6);
            // Açık renk paspas: koyu ahşap çerçevede kırmızı/kahverengi desen kayboluyordu (Bölüm 25 geri bildirimi)
            var mat = Ui.Box(card.transform, "Mat", Theme.Mat);
            mat.raycastTarget = false;
            ((RectTransform)mat.transform).Stretch(9, 9, 9, 9);
            DrawPattern(card.transform, size, 14);
            var tag = Ui.Box(card.transform, "Tag", Theme.Primary);
            Ui.Round(tag, 1f, Art.Pill);
            tag.raycastTarget = false;
            var tagRt = (RectTransform)tag.transform;
            tagRt.anchorMin = tagRt.anchorMax = tagRt.pivot = new Vector2(0.5f, 0);
            tagRt.sizeDelta = new Vector2(96, 30);
            tagRt.anchoredPosition = new Vector2(0, -12);
            var tagT = Ui.Label(tag.transform, "Hedef", 20, Color.white, TextAnchor.MiddleCenter, true);
            ((RectTransform)tagT.transform).Stretch();
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            card.gameObject.AddComponent<PressFx>();
            btn.onClick.AddListener(() => { Audio.Click(); ShowPatternLarge(); });
        }

        private void DrawPattern(Transform root, float size, float pad)
        {
            int n = L.Size;
            float pitch = (size - 2 * pad) / n;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!L.IsPlayable(r, c)) continue;
                    var img = Ui.Box(root, "P", Theme.Motif(L.Motif[r, c].Split('|')[0]));
                    img.sprite = Art.TileFlat;
                    img.raycastTarget = false;
                    var rt = (RectTransform)img.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                    rt.sizeDelta = new Vector2(pitch - 2, pitch - 2);
                    rt.anchoredPosition = new Vector2(pad + c * pitch + 1, -(pad + r * pitch + 1));
                }
        }

        private void ShowPatternLarge()
        {
            var card = App.Nav.Modal(dimTapCloses: true);
            Ui.Label(card, "Desen kartı", 52, Theme.Ink, TextAnchor.MiddleCenter, true);
            var holder = Ui.Rect(card, "Holder");
            Ui.Size(holder.gameObject, -1, 700);
            var board = Ui.Box(holder, "Big", Theme.BoardBg);
            var rt = (RectTransform)board.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(700, 700);
            DrawPattern(board.transform, 700, 14);
            Ui.Label(card, _hint == HintLevel.None
                ? "Tahtada artık ipucu yok. Parçaları bu desene göre yerleştir; eşleşen her hücre yıldıza yaklaştırır."
                : "Tahtada yalnızca şekiller var. Renkleri bu karttan oku.", 34, Theme.Muted);
            Ui.Button(card, "Tamam", () => App.Nav.Close(card));
        }

        // -----------------------------------------------------------------
        // Tahta
        // -----------------------------------------------------------------

        private void BuildBoard(Transform parent)
        {
            var holder = Ui.Rect(parent, "BoardHolder");
            Ui.Size(holder.gameObject, -1, BoardSize);
            if (L.IsSurprise && !_run.IsDaily)
            {
                // Sürpriz Desen: tablanın çevresinde palet renginde kalın halka (uzaktan fark edilsin; parça renkleri aynı)
                var ring = Ui.Box(holder, "SurpriseRing", SurpriseTint(L.SurprisePalette));
                Ui.Round(ring, 1.3f);
                ring.raycastTarget = false;
                var rrt = (RectTransform)ring.transform;
                rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f, 1f);
                rrt.sizeDelta = new Vector2(BoardSize + 34, BoardSize + 34);
                rrt.anchoredPosition = new Vector2(0, 17);
                Fx.Breathe(rrt, 0.008f, 2.4f);
            }
            var bg = Ui.Box(holder, "Board", Color.white);
            if (Art.FrameWood != null) { bg.sprite = Art.FrameWood; bg.type = Image.Type.Sliced; }
            else { bg.color = Theme.BoardBg; Ui.Round(bg, 1.4f); }
            if (L.IsSurprise && !_run.IsDaily && Art.FrameWood != null)
            {
                bg.color = Color.Lerp(Color.white, SurpriseTint(L.SurprisePalette), 0.5f);
            }
            else if (!_run.IsDaily && Art.FrameWood != null && ChapterPalette(L.Id) != null)
            {
                bg.color = ChapterTint(L.Id);   // tezgâh çerçevesi her 5 bölümde hafif renk değiştirir; parça renkleri aynı kalır
            }
            Ui.Soft(bg, 14);
            _board = (RectTransform)bg.transform;
            _board.anchorMin = _board.anchorMax = new Vector2(0.5f, 1);
            _board.pivot = new Vector2(0, 1);
            _board.sizeDelta = new Vector2(BoardSize, BoardSize);
            _board.anchoredPosition = new Vector2(-BoardSize / 2, 0);

            int n = L.Size;
            _pitch = (BoardSize - 2 * BoardPad + CellGap) / n;
            float cell = _pitch - CellGap;
            _cells = new Image[n, n];
            _glyphs = new Image[n, n];
            _outlines = new Outline[n, n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    var img = Ui.Box(_board, $"C{r}_{c}", Theme.CellEmpty);
                    if (Art.WeaveFlat != null) { img.sprite = Art.WeaveFlat; img.type = Image.Type.Simple; }
                    var rt = (RectTransform)img.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(cell, cell);
                    rt.anchoredPosition = new Vector2(BoardPad + c * _pitch + cell / 2, -(BoardPad + r * _pitch + cell / 2));
                    img.raycastTarget = false;
                    var g = Ui.Icon(img.transform, null, 0);
                    ((RectTransform)g.transform).Stretch(cell * 0.28f, cell * 0.28f, cell * 0.28f, cell * 0.28f);
                    var o = img.gameObject.AddComponent<Outline>();
                    o.effectColor = Theme.Gold;
                    o.effectDistance = new Vector2(5, -5);
                    o.enabled = false;
                    _cells[r, c] = img;
                    _glyphs[r, c] = g;
                    _outlines[r, c] = o;
                    if (!L.IsPlayable(r, c)) img.color = new Color(0, 0, 0, 0);
                }
            // Güveler hücrelerin üstünde ayrı katmanda (hücre çizimine karışmaz).
            _mothLayer = Ui.Rect(_board, "Moths");
            _mothLayer.anchorMin = _mothLayer.anchorMax = _mothLayer.pivot = new Vector2(0.5f, 0.5f);
            _mothLayer.sizeDelta = new Vector2(BoardSize, BoardSize);
            _mothLayer.anchoredPosition = Vector2.zero;
            foreach (var m in S.Moths) _mothViews.Add(NewMothView(m.At));
        }

        /// <summary>Açılış: hücreler köşegen dalga halinde belirir.</summary>
        private void IntroBoard()
        {
            int n = L.Size;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                    if (L.IsPlayable(r, c))
                    {
                        var crt = (RectTransform)_cells[r, c].transform;
                        var to = crt.anchoredPosition;
                        float d = 0.025f * (r + c);
                        Fx.Move(crt, to + new Vector2(0, 120), to, 0.5f, Ease.OutBack, d);
                        Fx.PopIn(crt, 0.36f, d);
                    }
        }

        private void RefreshBoard()
        {
            // Ekran kapandıysa (ya da tahta henüz/artık yoksa) dokunma: geç gelen ipucu/hayalet işleri çökme üretmesin.
            if (Closed || Root == null || _cells == null) return;
            int n = L.Size;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!L.IsPlayable(r, c)) continue;
                    var img = _cells[r, c];
                    var g = _glyphs[r, c];
                    string motif = L.Motif[r, c].Split('|')[0];
                    var here = new Cell(r, c);
                    if (S.Board.OwnerAt(r, c) != Board.Empty)
                    {
                        string col = S.Board.ColorAt(r, c);
                        if (Art.Weave != null) img.sprite = Art.Weave;
                        if (img.material != Mats.Shine && Mats.Shine != null) img.material = Mats.Shine;
                        img.color = Theme.Motif(col);
                        Mark(g, string.IsNullOrEmpty(col) ? "" : col, new Color(1, 1, 1, Theme.MarkAlpha(0.5f)));
                        _outlines[r, c].enabled = S.Board.IsMatchAt(r, c);
                        if (S.Board.IsEaten(r, c))
                        {
                            // Güve söküğü: renk solar, sökük izi; Nazarlık onarana kadar desene sayılmaz.
                            img.color = Color.Lerp(Theme.Motif(col), Theme.CellEmpty, 0.5f);
                            g.sprite = Art.Sokuk;
                            g.color = Theme.WithAlpha(Theme.InkDark, 0.55f);
                            g.enabled = Art.Sokuk != null;
                        }
                    }
                    else if (_ghost.Contains(here))
                    {
                        if (img.material == Mats.Shine && Mats.Shine != null) img.material = null;
                        if (Art.WeaveFlat != null) img.sprite = Art.WeaveFlat;
                        img.color = Theme.WithAlpha(Theme.Motif(_ghostColor), 0.5f);
                        Mark(g, "", Color.clear);
                        // İpucu yoksa sürüklerken eşleşme gösterilmez (desen kartından okunmalı).
                        _outlines[r, c].enabled = EffHint != HintLevel.None && L.Matches(r, c, _ghostColor);
                    }
                    else if (S.Board.IsKnot(r, c))
                    {
                        if (img.material == Mats.Shine && Mats.Shine != null) img.material = null;
                        // Düğümlü karo: koyu, altın düğüm işaretli; komşusuna parça konunca çözülür.
                        if (Art.WeaveFlat != null) img.sprite = Art.WeaveFlat;
                        _outlines[r, c].enabled = false;
                        img.color = Color.Lerp(Theme.BoardBg, Theme.Motif(motif), EffHint == HintLevel.Full ? 0.35f : 0.12f);
                        g.sprite = Art.Knot;
                        g.color = Color.white;
                        g.enabled = Art.Knot != null;
                    }
                    else
                    {
                        if (img.material == Mats.Shine && Mats.Shine != null) img.material = null;
                        if (Art.WeaveFlat != null) img.sprite = Art.WeaveFlat;
                        _outlines[r, c].enabled = false;
                        switch (EffHint)
                        {
                            case HintLevel.Full:
                                var mc = Theme.Motif(motif);
                                // Aynı renkli komşu parçalar tek leke gibi görünmesin: her çözüm parçası kendi tonunda.
                                img.color = Color.Lerp(Theme.CellEmpty, mc, PieceShade(r, c));
                                Mark(g, motif, Theme.ColorBlind ? new Color(1, 1, 1, 0.95f) : Theme.WithAlpha(mc, 0.55f));
                                break;
                            case HintLevel.Glyph:
                                img.color = Theme.CellEmpty;
                                Mark(g, motif, Theme.WithAlpha(Theme.ColorBlind ? Theme.InkDark : Theme.Muted, Theme.ColorBlind ? 0.75f : 0.32f));
                                break;
                            default:
                                img.color = Theme.CellEmpty;
                                Mark(g, "", Color.clear);
                                break;
                        }
                    }
                }
        }

        private static void Mark(Image g, string code, Color c)
        {
            var s = Art.Motif(code);
            g.sprite = s;
            g.color = c;
            g.enabled = s != null;
        }

        /// <summary>Ekran noktasını, sürüklenen şekil için tahta hücre çapasına çevirir (mıknatıs dahil).</summary>
        public Cell? AnchorFor(Vector2 screenPos, Shape shape)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_board, screenPos, App.UiCamera, out var local)) return null;
            float w = shape.Width * _pitch, h = shape.Height * _pitch;
            float tlx = local.x - w / 2f;
            float tly = local.y + DragLift + h;
            int col = Mathf.RoundToInt((tlx - BoardPad) / _pitch);
            int row = Mathf.RoundToInt((-tly - BoardPad) / _pitch);
            return S.Board.SnapAnchor(shape, new Cell(row, col));
        }

        public float Pitch => _pitch;

        private int[,] _shade;

        /// <summary>Çözüm parçalarına açgözlü 3 ton boyama (komşu iki parça aynı tonu almaz).</summary>
        private float PieceShade(int r, int c)
        {
            if (_shade == null)
            {
                int n = L.Size;
                var owner = new int[n, n];
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) owner[i, j] = -1;
                int k = 0;
                if (L.Solution != null) foreach (var st in L.Solution) { foreach (var cell in st.Cells) owner[cell.Row, cell.Col] = k; k++; }
                var tone = new int[k];
                for (int p = 0; p < k; p++)
                {
                    var used = new HashSet<int>();
                    for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                    {
                        if (owner[i, j] != p) continue;
                        foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int a = i + di, b = j + dj;
                            if (a < 0 || b < 0 || a >= n || b >= n) continue;
                            int q = owner[a, b];
                            if (q >= 0 && q < p) used.Add(tone[q]);
                        }
                    }
                    int t = 0; while (used.Contains(t)) t++;
                    tone[p] = t % 3;
                }
                _shade = new int[n, n];
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) _shade[i, j] = owner[i, j] >= 0 ? tone[owner[i, j]] : 0;
            }
            return new[] { 0.16f, 0.30f, 0.44f }[_shade[r, c]];
        }

        private GameObject _coach;

        /// <summary>Coachmark: "Dokun › döner". Oyuncu bir kez döndürene kadar ilk parçanın üstünde, parça arada kendini döndürür.</summary>
        private void ShowRotateCoach(bool force = false)
        {
            // İlk 4 bölümde döndürme gerekmez; balon 5. bölümde (ilk döndürmeli bölüm) ya da tıkanınca çıkar.
            if (Closed || _coach != null || _run.IsDaily || (!force && (App.Profile.RotateLearned || L.Id < 5))) return;
            int slot = -1;
            for (int i = 0; i < GameSession.TraySlots; i++)
                if (S.Tray[i] != null && S.Tray[i].Shape.DistinctRotations().Count > 1) { slot = i; break; }
            if (slot < 0) return;
            var host = (RectTransform)_slots[slot].transform;
            var bubble = Ui.Box(host, "RotateCoach", Theme.NavyDeep);
            var rt = (RectTransform)bubble.transform;
            // Balon yuvanın İÇİNDE, alt kenarda (17.12): yuvanın üstündeki motif gücü kartının adını ("Su Yolu") kapatıyordu
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(-12, 50);
            rt.anchoredPosition = new Vector2(0, 6);
            bubble.color = Theme.WithAlpha(Theme.NavyDeep, 0.92f);
            Ui.Round(bubble, 1f, Art.Pill);
            var t = Ui.Label(bubble.transform, "Dokun › döner ↻", 26, Color.white, TextAnchor.MiddleCenter, true, 50);
            ((RectTransform)t.transform).Stretch(6, 0, 6, 0);
            Ui.Fit(t, 0.6f);
            var le = bubble.GetComponent<LayoutElement>() ?? bubble.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            _coach = bubble.gameObject;
            if (_remaining != null) _remaining.transform.parent.gameObject.SetActive(false);   // balon "Kalan N parça" yazısının üstüne binmesin
            Fx.PopIn(rt, 0.3f);
            void Loop()
            {
                if (Closed || _coach == null) return;
                _slots[slot].Spin();
                Fx.PopIn(rt, 0.25f);
                App.Delay(2.4f, Loop);
            }
            App.Delay(0.6f, Loop);
        }

        private void HideRotateCoach()
        {
            if (_coach != null) UnityEngine.Object.Destroy(_coach);
            _coach = null;
            if (_remaining != null) _remaining.transform.parent.gameObject.SetActive(true);
        }

        /// <summary>Coinle ipucu: doğru parçayı ve yerini 3 sn gösterir.</summary>
        private int _rvHints;

        private void OnHintTap()
        {
            StartTimer();
            if (!IsPlaying || App.Nav.HasModal) return;
            if (_rescue != null)
            {
                Refresh();
                if (_guideSlot >= 0 && _guideSlot < _slots.Count) _slots[_guideSlot].PopIn();
                App.Nav.Toast(Loc.T("Nine yol gösteriyor: parlayan parçayı parlayan yere koy."), 2.2f);
                return;
            }
            var cost = App.Config.HintCoins;
            // Bölüm başına reklamla ücretsiz ek ipucu (uzak ayar rv_hint_per_level); seçim oyuncuda.
            if (!_run.IsDaily && _rvHints < App.Config.RewardedHintsPerLevel && App.RewardedOffer(RvPlacement.Hint))
            {
                bool rich = App.Meta.Wallet.Coins >= cost;
                App.Nav.Choice("İpucu", "Doğru parçayı ve yerini gösterir.", new (string, System.Action)[]
                {
                    ("Reklam izle · ücretsiz", () => App.ShowRewarded(RvPlacement.Hint, () => { _rvHints++; GiveHint(paid: false); })),
                    (rich ? Loc.T($"● {cost} ile al") : Loc.T($"Coin al · ● {cost}"), () => PaidHint(cost)),
                    ("Vazgeç", null),
                });
                return;
            }
            PaidHint(cost);
        }

        private void PaidHint(int cost)
        {
            if (App.Meta.Wallet.Coins < cost)
            {
                App.Nav.Toast(Loc.T($"İpucu için {cost} coin gerekli."), 1.8f);
                CoinPacks.Show(App, cost - App.Meta.Wallet.Coins, Refresh);
                return;
            }
            GiveHint(paid: true);
        }

        /// <summary>İpucu: yanlış yoldaysa önce hatalı hamleleri geri alır, sonra doğru parçayı/yeri 3 sn gösterir.</summary>
        private void GiveHint(bool paid)
        {
            if (Closed || S.State != SessionState.Playing) return;
            // Parçalar sessizce geri alınmaz: önce mevcut dizilimden çözüm aranır (HintPolicy › HintSolver).
            var pre = HintPolicy.NextMove(L, S);
            if (pre == null && !S.IsOnSolutionPath())
            {
                // Kaç hamlenin gideceği onaydan ÖNCE yazılır (eskiden oyuncu ancak geri alındıktan sonra görüyordu)
                int will = HintPolicy.PreviewRewind(L, S, 1500);
                App.Nav.Choice(Loc.T("Bu dizilimle desen tamamlanmıyor"),
                    will > 0 ? Loc.T($"Doğru yolu göstermem için son {will} hamlenin geri alınması gerekiyor. Geri alayım mı?")
                             : Loc.T("Yanlış giden hamleleri geri alıp doğru yolu göstereyim mi?"), new (string, System.Action)[]
                {
                    (paid ? Loc.T($"Evet, geri al ve göster · {App.Config.HintCoins} coin") : Loc.T("Evet, geri al ve göster (ücretsiz)"), () =>
                    {
                        int rewound = will > 0 ? HintPolicy.Rewind(S, will) : HintPolicy.RewindUntilSolvable(L, S);
                        if (rewound > 0) { Refresh(); App.Nav.Toast(Loc.T($"{rewound} hamle geri alındı."), 2f); }
                        ShowHintMove(paid, null);
                    }),
                    (Loc.T("Hayır, kendim deneyeceğim"), null),
                });
                return;
            }
            ShowHintMove(paid, pre);
        }

        private void ShowHintMove(bool paid, NextMove known)
        {
            if (Closed || S.State != SessionState.Playing) return;
            NextMove mv;
            if (paid) mv = App.Meta.BuyHint(_run, known);
            else mv = known ?? HintPolicy.NextMove(L, S);
            if (mv == null) { App.Nav.Toast("Şu an ipucu verilemiyor."); return; }
            _run.HintsUsed++;
            App.Analytics.Track("hint_bought", ("level", L.Id), ("coins", paid ? App.Config.HintCoins : 0), ("source", paid ? "coin" : "rewarded"));
            App.Save();
            var piece = S.Tray[mv.Slot];
            _ghost.Clear();
            _ghostColor = piece.Color;
            foreach (var c in mv.Cells) _ghost.Add(c);
            RefreshBoard();
            _slots[mv.Slot].PopIn();
            _hintText.text = Loc.T("Parlayan parçayı işaretli yere koy (gerekirse döndür).");
            Audio.Play("match", 0.6f);
            App.Delay(3f, () => { if (Closed) return; _ghost.Clear(); RefreshBoard(); UpdateTutorialHint(); });
            BuildBoosters();
        }

        public void SetGhost(Shape shape, Cell? anchor, string color)
        {
            _ghost.Clear();
            _ghostColor = color;
            if (anchor.HasValue && shape != null)
                foreach (var c in shape.Cells) _ghost.Add(anchor.Value.Offset(c));
            RefreshBoard();
        }

        /// <summary>Hücrenin tahta merkezine göre konumu (yüzen yazılar için).</summary>
        private Vector2 CellCenter(Cell c)
        {
            float cell = _pitch - CellGap;
            return new Vector2(BoardPad + c.Col * _pitch + cell / 2 - BoardSize / 2, -(BoardPad + c.Row * _pitch + cell / 2) + BoardSize / 2);
        }

        // -----------------------------------------------------------------
        // Tezgâh
        // -----------------------------------------------------------------

        private void BuildTray()
        {
            for (int i = 0; i < GameSession.TraySlots; i++) _slots.Add(TraySlotView.Create(_trayRow, this, i, _traySize));
            for (int i = 0; i < GameSession.BonusSlots; i++)
                _slots.Add(TraySlotView.Create(_bonusRow, this, GameSession.TraySlots + i, 112));
            if (App.Profile.LeftHanded) // sol el modu: tezgâh ve güçlendiriciler aynalanır (şekiller değil, sıra)
            {
                _trayRow.GetComponent<HorizontalLayoutGroup>().reverseArrangement = true;
                _boosterRow.GetComponent<HorizontalLayoutGroup>().reverseArrangement = true;
            }
        }

        public TrayPiece PieceAt(int slot) => S.Tray[slot];
        public bool IsPlaying => S.State == SessionState.Playing && !_ending && !App.Nav.HasModal;

        /// <summary>Tezgâh parçasına dokunuş: döndür (ya da Değiştir modunda değiştir).</summary>
        public void OnSlotTap(int slot)
        {
            StartTimer();
            if (_swapMode)
            {
                // Değiştir kayıp anında da (kurtarma) çalışır.
                if (S.State == SessionState.Won || App.Nav.HasModal || S.Tray[slot] == null) return;
                if (slot >= GameSession.TraySlots) { App.Nav.Toast("Yama değiştirilemez."); return; }
                ExitSwapMode();
                UseBooster(Booster.Swap, slot);
                _slots[slot].PopIn();
                return;
            }
            if (!IsPlaying || S.Tray[slot] == null) return;
            if (!TutorialAllowsRotate()) return;
            S.Rotate(slot);
            if (!App.Profile.RotateLearned) { App.Profile.RotateLearned = true; App.Save(); }
            HideRotateCoach();
            Audio.Play("rotate");
            Haptic.Tick();
            Refresh();
            _slots[slot].Spin();
        }

        /// <summary>Bırakma. Geçerliyse yerleşir; değilse parça yuvasına döner (ceza yok).</summary>
        public bool OnDrop(int slot, Cell? anchor)
        {
            SetGhost(null, null, null);
            if (!IsPlaying) return false;
            if (!anchor.HasValue) { Invalid(slot); return false; }
            if (_rescue == null && !TutorialAllowsMove(slot, anchor.Value)) { Invalid(slot); ExplainWrong(slot, anchor.Value); return false; }
            var piece = S.Tray[slot];
            bool rotated = piece.Rotation != 0;
            int starsBefore = CurrentStars();
            var res = S.Place(slot, anchor.Value);
            if (!res.Success) { Invalid(slot); return false; }
            Audio.Place(res.MatchedCells > 0);
            Haptic.Light();
            if (S.PlacementCount % 5 == 1)
                App.Analytics.Track("piece_placed", ("level", L.Id), ("index", S.PlacementCount), ("rotated", rotated), ("motif_match_cells", res.MatchedCells));
            bool lightBefore = _light;
            _light = _rank.ChainLight && !_run.IsDaily && S.Chain > 0 && S.Chain % 3 == 0 && _hint != HintLevel.Full;
            Refresh();
            Celebrate(res, piece, starsBefore);
            Unknot();
            if (_light && !lightBefore) ChainLight();
            MothAndMotifFx();
            if (slot < GameSession.TraySlots && S.Tray[slot] != null) _slots[slot].PopIn(0.12f);
            if (_rescue == null && !GuardUnsolvable()) GuardDeadEnd();
            if (S.PlacementCount == 1) App.Delay(0.8f, CoachAfterPlace);
            return true;
        }

        /// <summary>İlk yerleşimden sonra: hedef desen ve ilerleme (bir kez).</summary>
        private void CoachAfterPlace()
        {
            if (Closed || _run.IsDaily || Coach.Seen(App, "game_basic") || App.Nav.HasModal) return;
            if (L.Id >= 3 && !Coach.Seen(App, "game_hint")) { CoachTours(_rootRt); return; }
            if (Coach.Seen(App, "game_goal")) return;
            var root = _rootRt;
            Coach.Run(App, "game_goal", new System.Collections.Generic.List<Coach.Step>
            {
                // Hedef deseni bölüm başındaki büyük kart zaten anlatıyor (ve "Dokun, büyüt" etiketi); ilk bölümde tek adım yeter.
                new Coach.Step(FindRt(root, "BarHolder"), "İlerleme ve yıldızlar", "Desene uyan her kare çubuğu doldurur. İşaretlere ulaşınca 2★ ve 3★ kazanırsın."),
            });
        }

        /// <summary>
        /// Rehberli bölümlerde: hamle deseni KESİN tamamlanamaz kıldıysa
        /// hemen, o hamlede geri alınır ve doğru yer gösterilir. Eskiden çıkmaz ancak parçalar bitince fark ediliyor,
        /// oyuncu %80–90'da takılıp tekrar tekrar sökülen hamlelerle döngüye giriyordu (Bölüm 5 videosu).
        /// </summary>
        private int _guardUndos;

        private bool GuardUnsolvable()
        {
            if (S.State != SessionState.Playing || S.Board.IsFull) return false;
            // Rehberli bölümler: kanıtlanamayan her dizilim geri alınır. Kaybın olmadığı modlar (Günün Deseni, Sakin, sınırsız
            // sökme): yalnızca KESİN çıkmaz geri alınır; yoksa oyuncu %80'lerde tıkanıp sökülen hamleyle döngüye giriyordu.
            bool zen = _run.IsDaily || App.Profile.EasyMode || S.ZenMode || S.AutoUndoOnStuck;
            if (!Guided && !zen) return false;
            var ok = HintSolver.Solvable(L, S);
            if (ok == true || (!Guided && ok != false)) return false;
            App.Delay(0.6f, () =>
            {
                if (Closed || S.State != SessionState.Playing) return;
                int n = Guided ? HintPolicy.RewindDeadEnd(L, S) : HintPolicy.RewindUntilSolvable(L, S);
                if (n == 0) return;
                _streak = 0; _undoneThisMove = true;
                Refresh();
                Audio.Play("rotate");
                App.Analytics.Track("deadend_undo", ("level", L.Id), ("steps", n));
                // Aynı bölümde bildirim bir kez (17.12): videoda üst üste 3 kez çıkıp oyuncuyu azarlar gibiydi.
                // Sonrakilerde yazı yok; doğru yer daha uzun parlar, Nine kısa bir söz söyler.
                _guardUndos++;
                if (_guardUndos == 1)
                    App.Nav.Toast(n > 1
                        ? Loc.T("Son {0} hamle deseni kapatıyordu, geri aldık. Parlayan yere koy.").Replace("{0}", n.ToString())
                        : Loc.T("Bu yerleşimle desen tamamlanmıyor, geri aldık. Parlayan yere koy."), 3f);
                else if (_guardUndos == 2) NineSay(Loc.T("Bak, parlayan yer tam ona göre. Oraya koy, gerisi kolay."), 6f);
                NineReact("dikkat");
                _idle = 0;
                ShowNextMoveGhost(_guardUndos == 1 ? 3f : 6f);
            });
            return true;
        }

        /// <summary>Rehberli bölümde son hamle kalan parçaların hiçbirine renge uyan yer bırakmadıysa geri al ve doğru yeri göster.</summary>
        private void GuardDeadEnd()
        {
            if (!Guided || S.State != SessionState.Playing || S.PlacementCount == 0) return;
            bool anyPiece = false;
            for (int i = 0; i < GameSession.TraySlots; i++)
            {
                if (S.Tray[i] == null) continue;
                anyPiece = true;
                if (FindFullMatch(S.Tray[i], out _, out _)) return;
            }
            if (!anyPiece) return;
            App.Delay(0.7f, () =>
            {
                if (Closed || S.State != SessionState.Playing) return;
                if (!S.Undo()) return;
                Refresh();
                Audio.Play("rotate");
                if (++_guardUndos == 1) App.Nav.Toast("Bu yerleşim kalan parçaların yolunu kapattı, geri aldık. Parlayan yere koy.", 3f);
                _idle = 0;
                ShowGuide(-1);
            });
        }

        // -----------------------------------------------------------------
        // Süre
        // -----------------------------------------------------------------

        private static string Clock(float sec)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(sec));
            return $"{s / 60}:{s % 60:00}";
        }

        /// <summary>Müzik: her 10 bölümde makam/tempo değişir; usta bölümünde gergin parça, günlükte sakin ney.</summary>
        public static string MusicFor(LevelData l, bool daily)
        {
            return Audio.LayeredGame;   // desen ilerledikçe açılan katmanlı müzik
        }

        /// <summary>Süre ilk dokunuşta başlar (okuma/öğretici sırasında süre gitmez).</summary>
        public void StartTimer()
        {
            _idle = 0; _assistIdle = 0;
            HintActivity();
            if (!_timerOn || _timerStarted) return;
            _timerStarted = true;
            if (_timerBg != null) Juice.Squash(_timerBg.transform, 0.2f, 0.4f);
        }

        private float _stuck;
        private RectTransform _rootRt;
        private Text _livesText;
        private int _livesShown = -1;
        private float _livesTick;

        /// <summary>Oyun içi can göstergesi: sayı değişince zıplar; doluysa sayı, değilse sayı · sayaç, sınırsızsa ∞.</summary>
        private void UpdateLives()
        {
            if (_livesText == null) return;
            var l = App.Meta.Lives;
            int held = _lifeHeld && !l.Unlimited ? 1 : 0;
            int n = l.Unlimited ? -2 : l.Count + held;
            // Oyun içinde can sayacı geri sayım göstermez (17.12): "∞ 27:25" bölüm süresi sanılıyordu. Sayaç ana ekranda.
            _livesText.text = l.Unlimited ? Loc.T("∞ can") : Loc.T($"{n} can");
            _livesText.fontSize = 30;
            _livesText.resizeTextMaxSize = 30;
            if (_livesShown >= 0 && n != _livesShown) Fx.Pop(_livesText.transform.parent, n < _livesShown ? 1.25f : 1.12f);
            _livesShown = n;
        }

        // "Bana göster" öğreticisi (1. bölüm, ilk hamle): dokunma göstergesi parçadan doğru yere kayar, oyuncu koyana kadar tekrar eder.
        private Image _tap, _hintFace;
        private float _nineReactAt = -10f;

        /// <summary>Nine'nin tepkisi (16.12): tahtanın sağ üst köşesinde kısa süre beliren yüz (gurur, şaşkınlık, endişe).
        /// Seyrek: en fazla 6 sn'de bir; dokunmayı engellemez.</summary>
        private void NineReact(string mood, bool force = false)
        {
            if (_board == null || (!force && Time.unscaledTime - _nineReactAt < 6f)) return;
            var sp = Art.NineFor(mood);
            if (sp == null) return;
            _nineReactAt = Time.unscaledTime;
            var img = Ui.Icon(Root, sp, 150);
            img.raycastTarget = false;
            var rt = (RectTransform)img.transform;
            var r = _board.rect;
            rt.position = _board.TransformPoint(new Vector3(r.xMax - 40, r.yMax + 30, 0));
            rt.SetAsLastSibling();
            Fx.PopIn(rt, 0.35f);
            App.Delay(1.6f, () => { if (rt != null) Fx.Scale(rt, 1f, 0f, 0.25f, Ease.InQuad, 0, () => { if (rt != null) Object.Destroy(rt.gameObject); }); });
        }
        private float _tapT = -1f;

        private void TickShowMe()
        {
            bool want = FirstMoveForced && !Closed && S.State == SessionState.Playing && !App.Nav.HasModal && !Coach.Running && !_swapMode;
            if (!want)
            {
                if (_tap != null) { Object.Destroy(_tap.gameObject); _tap = null; }
                _tapT = -1f;
                return;
            }
            var step = L.Solution[0];
            int slot = -1;
            for (int k = 0; k < GameSession.TraySlots; k++) if (S.Tray[k] != null && S.Tray[k].QueueIndex == step.QueueIndex) { slot = k; break; }
            if (slot < 0 || slot >= _slots.Count || _cells == null) return;
            if (_tap == null)
            {
                var sp = Art.Icon("tap");
                if (sp == null) return;
                _tap = Ui.Icon(Root, sp, 120);
                _tap.raycastTarget = false;
                _tap.transform.SetAsLastSibling();
                _tapT = Time.unscaledTime + 0.6f;   // ekran oturunca başlasın
            }
            float t = Time.unscaledTime - _tapT;
            if (t < 0) { _tap.color = new Color(1, 1, 1, 0); return; }
            const float cycle = 2.4f;
            t %= cycle;
            Vector3 from = _slots[slot].transform.position, to = Vector3.zero;
            foreach (var c in step.Cells) to += _cells[c.Row, c.Col].transform.position;
            to = to * (1f / step.Cells.Count);
            // 0–0.35 bas (küçül), 0.35–1.35 sürükle, 1.35–1.7 bırak (büyü, sön), sonra bekle
            float a, sc; Vector3 pos;
            if (t < 0.35f) { pos = from; sc = Mathf.Lerp(1.15f, 0.9f, t / 0.35f); a = t / 0.35f; }
            else if (t < 1.35f) { float u = (t - 0.35f) / 1f; u = u * u * (3f - 2f * u); pos = Vector3.Lerp(from, to, u); sc = 0.9f; a = 1f; }
            else if (t < 1.7f) { pos = to; float u = (t - 1.35f) / 0.35f; sc = Mathf.Lerp(0.9f, 1.25f, u); a = 1f - u; }
            else { pos = to; sc = 1f; a = 0f; }
            _tap.transform.position = pos;
            _tap.transform.localScale = Vector3.one * sc;
            _tap.color = new Color(1, 1, 1, a);
        }

        public override void Tick()
        {
            TickShowMe();
            if (_mothNinePending && !Closed)
            {
                bool free = !App.Nav.HasModal && !Coach.Running && S.State == SessionState.Playing;
                if (!free) _freeSince = -1f;
                else if (_freeSince < 0) _freeSince = Time.unscaledTime;
                else if (Time.unscaledTime - _freeSince > 1.2f) { _mothNinePending = false; NineSay(MothExplain(), 8f); }
            }
            if (!string.IsNullOrEmpty(_nineLine) && Time.unscaledTime >= _nineUntil && _hintText != null)
            {
                if (_hintText.text == _nineLine) _hintText.text = "";
                _nineLine = null;
            }
            SyncHintBubble();
            // Bekçi: bölüm bitti/süre doldu ama açık pencere yoksa (ör. kullanıcı kapattı) ekran kilitli kalmasın.
            if ((_ending || (_timeUpShown && !_softTimer)) && S.State != SessionState.Won && !App.Nav.HasModal && App.Nav.Current == this)
            {
                _stuck += Tm.Dt;
                if (_stuck > 1.2f)
                {
                    _stuck = 0;
                    if (_timeUpShown && !_ending) { _timeUpShown = false; OnTimeUp(); }
                    else App.GoHome();
                }
                return;
            }
            _stuck = 0;
            _livesTick += Tm.Dt;
            if (_livesTick >= 1f) { _livesTick = 0; UpdateLives(); }
            GuideTick();
            AssistIdleTick();
            HintIdleTick();
            if (!_timerOn || !_timerStarted || _timeUpShown || _ending || S.State != SessionState.Playing || App.Nav.HasModal || Coach.Active) return;
            _timeLeft -= Tm.Dt;
            int whole = Mathf.CeilToInt(Mathf.Max(0, _timeLeft));
            if (whole != _lastWholeSec)
            {
                _lastWholeSec = whole;
                if (_timerText != null) _timerText.text = Clock(_timeLeft);
                if (_timerBg != null)
                {
                    float frac = _timeLeft / Mathf.Max(1, _timeTotal);
                    // Renk akışı: koyu › bakır (%35) › kırmızı (son 5 sn); %35'ten sonra her saniye hafif nabız.
                    _timerBg.color = whole <= 5 ? Theme.Primary
                        : frac < 0.35f ? Color.Lerp(Theme.Primary, Theme.Hex("8E5A1E"), Mathf.InverseLerp(5f / Mathf.Max(1, _timeTotal), 0.35f, frac))
                          : Theme.NavyDeep;
                    if (whole <= 5 && whole > 0)
                    {
                        Juice.Squash(_timerBg.transform, 0.16f, 0.35f);
                        Audio.Play("click", 0.5f);
                        Haptic.Tick();
                    }
                    else if (frac < 0.35f && whole > 0) Juice.Squash(_timerBg.transform, 0.07f, 0.3f);
                }
            }
            if (_timeLeft <= 0) { if (_softTimer) SoftTimeUp(); else OnTimeUp(); }
        }

        /// <summary>Yumuşak süre (6–20. bölüm): süre dolunca bölüm sürer, can gitmez; yalnız süre bonusu kaybedilir.</summary>
        private void SoftTimeUp()
        {
            _timerOn = false;      // sayaç durur (pencere yok, oyun sürer)
            _timeLeft = 0;
            _run.TimeRanOut = true;
            if (_timerText != null) { _timerText.text = "0:00"; _timerText.color = Theme.WithAlpha(Color.white, 0.6f); }
            if (_timerBg != null) { _timerBg.color = Theme.NavyDeep; Juice.Squash(_timerBg.transform, 0.12f, 0.3f); }
            Audio.Play("click", 0.5f);
            Haptic.Tick();
            App.Analytics.Track("time_up_soft", ("level", L.Id));
            if (!NineVoice.Say("timeup", true)) NineSay(Loc.T("Süre doldu, dert etme! Bitirmeye devam et; yalnız süre bonusu kaçtı."), 8f);
        }

        private void OnTimeUp()
        {
            _timeUpShown = true;
            _run.TimeRanOut = true;
            _timeLeft = 0;
            Audio.Play("invalid");
            Haptic.Medium();
            Juice.Shake(16f, 0.4f);
            PostFx.Flash(new Color(0.8f, 0.2f, 0.15f), 0.18f);
            var app = App;
            var cfg = app.Config;
            var w = app.Meta.Wallet;
            var card = app.Nav.Modal();
            var clkHolder = Ui.Rect(card, "Clock"); Ui.Size(clkHolder.gameObject, -1, 130);
            var clk2 = Art.Icon("clock");
            if (clk2 != null)
            {
                var ic = Ui.Icon(clkHolder, clk2, 110); ic.color = Theme.Primary;
                var irt = (RectTransform)ic.transform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f); irt.sizeDelta = new Vector2(110, 110);
                Fx.PopIn(ic.transform, 0.4f);
            }
            Ui.Label(card, "Süre doldu!", 60, Theme.Ink, TextAnchor.MiddleCenter, true);
            int matched = Mathf.RoundToInt((float)S.PatternPercent * 100);
            bool free = app.Meta.LossIsFree(_run, true);
            Ui.Label(card, free ? $"Desen %{matched} tamam. Ek süre al ya da yeniden dene (bu bölümde can gitmez)."
                                : $"Desen %{matched} tamam. Ek süre al ya da 1 can harcayıp yeniden dene.", 34, Theme.Muted);
            Ui.Label(card, LossTip(matched), 30, Theme.Primary);
            void Extend()
            {
                app.Nav.Close(card);
                _timeLeft = cfg.TimeExtendSeconds;
                _lastWholeSec = -1;
                _timeUpShown = false;
                Fx.FloatText(_board, new Vector2(0, 120), $"+{cfg.TimeExtendSeconds} sn", Theme.Gold, 84);
                Particles.Emit(Burst.Sparkle, _timerBg != null ? (RectTransform)_timerBg.transform : _board, Vector2.zero, 14, Theme.Gold, 1f);
                Audio.Play("unlock", 0.7f);
            }
            if (_extendsAd == 0 && app.RewardedOffer(RvPlacement.TimeExtend))
            {
                Button ad = null;
                ad = Ui.Button(card, $"+{cfg.TimeExtendSeconds} sn · Reklam izle", () =>
                {
                    if (!app.Ads.RewardedReady) { app.Nav.Toast("Reklam hazırlanıyor, birkaç saniye sonra tekrar dene."); return; }
                    app.ShowRewarded(RvPlacement.TimeExtend, () => { _extendsAd++; Extend(); });
                }, Theme.Gold, Theme.OnAccent, 120, 40);
                Fx.Shimmer(ad.targetGraphic, 2f, 0.6f);
                var adText = ad.GetComponentInChildren<Text>();
                void AdState()
                {
                    if (ad == null) return;
                    bool ready = app.Ads.RewardedReady;
                    if (adText != null) adText.text = ready ? $"+{cfg.TimeExtendSeconds} sn · Reklam izle" : "Reklam hazırlanıyor…";
                    ad.targetGraphic.color = ready ? Theme.Gold : Theme.WithAlpha(Theme.Gold, 0.55f);
                    if (!ready) app.Delay(1f, AdState);
                }
                AdState();
            }
            if (cfg.TimeExtendCoins > 0)
            {
                bool ok = w.Coins >= cfg.TimeExtendCoins;
                var cb = Ui.Button(card, $"+{cfg.TimeExtendSeconds} sn · ● {Fmt.N(cfg.TimeExtendCoins)}", () =>
                {
                    if (w.TrySpend(cfg.TimeExtendCoins)) { app.Save(); Extend(); }
                    else CoinPacks.Show(app, cfg.TimeExtendCoins - w.Coins, null);
                }, ok ? Theme.Primary : Theme.Neutral, ok ? Theme.OnAccent : Theme.Ink, 120, 40);
            }
            bool inf = app.Meta.Lives.Unlimited;
            Ui.Button(card, inf ? "Tekrar dene · ∞ can" : free ? "Tekrar dene · can gitmez" : "Tekrar dene · ♥ 1 can", () =>
            {
                app.Nav.Close(card);
                _ending = true;
                app.GiveUp(_run, "timeout", timedOut: true);
                app.Analytics.Track("level_timeout", ("level", L.Id), ("percent", matched), ("lives", app.Meta.Lives.Count));
                app.Save();
                app.StartLevel(L.Id);
            }, Theme.Panel, Theme.Ink, 110, 36);
            Ui.Button(card, "Ana menü", () =>
            {
                app.Nav.Close(card);
                _ending = true;
                app.GiveUp(_run, "timeout", timedOut: true);
                app.Save();
                app.GoHome();
            }, Theme.Neutral, Theme.Ink, 100, 32);
        }

        /// <summary>Kayıp anında kısa taktik: oyuncu öfkelenmeden öğrensin.</summary>
        private string LossTip(int matched)
        {
            if (S.Board.Knots.Count > 0) return "Düğümlü karoların komşusundan başla; düğüm çözülünce yer açılır.";
            if (matched >= 70) return "Az kaldı! Büyük parçaları önce köşelere yerleştir, küçükleri sona sakla.";
            if (matched >= 40) return "Parçayı koymadan önce dokunup döndür; desendeki rengi karonun rengiyle eşle.";
            return "Önce kenar ve köşeleri doldur; ortası küçük parçalarla kolayca kapanır.";
        }

        /// <summary>
        /// Tezgâh tıkandı: sessiz geri sarma yerine oyuncu karar verir. Son hamle zaten geri alındı (ücretsiz).
        /// Seçenekler: devam / yol göster (coin, hatalı hamleleri geri sarar) / yeniden başla (1 can — açıkça yazılır).
        /// </summary>
        private void StuckDecision()
        {
            var app = App;
            int cost = app.Config.HintCoins;
            bool lifeCost = !app.Meta.LossIsFree(_run, false);
            var opts = new System.Collections.Generic.List<(string, System.Action)>
            {
                ("Devam et", () => { ShowNextMoveGhost(3f); }),
            };
            if (!S.IsOnSolutionPath()) opts.Add((GuideCost > 0 ? Loc.T($"Nine yol göstersin · ● {GuideCost}") : Loc.T("Nine yol göstersin · ücretsiz"), () => OfferGuide(null)));
            opts.Add((app.Meta.ResetIsFree(_run) ? "Tezgâhı sıfırla" : "Tezgâhı sıfırla · ♥ 1 can", () => ResetBoard(false)));   // aynı düzen, "Tezgâhı sıfırla" ile aynı akış
            app.Nav.Choice("Biraz yardım ister misin?", lifeCost
                ? Loc.T($"Son ilmeği söktük, kaldığın yerden sürdürebilirsin. İlerlemen: %{MatchedPercent()}. Yeniden başlarsan 1 can gider (kalan {app.Meta.Lives.Count} olur).")
                : Loc.T($"Son ilmeği söktük, kaldığın yerden sürdürebilirsin. İlerlemen: %{MatchedPercent()}."), opts.ToArray());
        }

        private int MatchedPercent() => Mathf.RoundToInt((float)S.PatternPercent * 100);

        /// <summary>Uyarlanır yardım ve hız görevi geçerli mi (normal bölüm; günlük/serbest/etkinlik deseni değil).</summary>
        private bool Assisted => !_run.IsDaily && !_run.IsFree && _run.EventDay < 0;

        private float _assistIdle;
        private bool _assistIdleCounted, _assistIntroDone;

        /// <summary>Bölüm başı: kademe 1 ilk hamleyi sessizce gösterir, kademe 2 Nine konuşur; hız görevi varsa Nine söyler.</summary>
        /// <summary>Zor/Zorlu bölüm başında: "Zorlu bölüm · coin +%50" rozeti (oyuncu zorluğun ödülü artırdığını bilsin).</summary>
        private void TierCoinBadge(int tries)
        {
            if (_run.IsDaily || _run.IsFree || _run.EventDay >= 0) return;
            int pct = App.Config.TierBonusPct(L.Tier);
            if (pct <= 0) return;
            App.Delay(tries == 0 ? 1.6f : 0.8f, () =>
            {
                if (Closed) return;
                if (App.Nav.HasModal || Coach.Active) { if (tries < 15) TierCoinBadge(tries + 1); return; }
                string tier = L.Tier == LevelTier.Ultra ? Loc.T("Ultra Zor") : L.Tier == LevelTier.Extreme ? Loc.T("Ekstra Zor") : L.Tier == LevelTier.Boss ? Loc.T("Zorlu") : Loc.T("Zor");
                App.Nav.Toast(Loc.T($"{tier} bölüm · kazanınca coin +%{pct}"), 2.6f);
                Audio.Play("coin", 0.4f);
            });
        }

        private void AssistIntro(int tries)
        {
            if (Closed || _assistIntroDone || !Assisted) return;
            if (App.Nav.HasModal || Coach.Active) { if (tries < 20) App.Delay(0.8f, () => AssistIntro(tries + 1)); return; }
            _assistIntroDone = true;
            if (_run.ChallengeSeconds > 0)
            {
                App.Analytics.Track("challenge_start", ("level", L.Id), ("seconds", _run.ChallengeSeconds));
                NineSpeech.Show(App, Root, Loc.T($"Hız görevi: bu deseni {_run.ChallengeSeconds} saniyede doku, ● {App.Config.ChallengeCoins} coin senin!"));
                return;
            }
            if (_run.AssistLevel >= 2) { NineHelp(); return; }
            if (_run.AssistLevel == 1) App.Delay(0.6f, () => { if (!Closed && S.PlacementCount == 0) ShowNextMoveGhost(2.5f); });
        }

        /// <summary>Kademe 2: Nine sıradaki hamleyi gösterir (pencere yok, ücretsiz).</summary>
        private void NineHelp()
        {
            if (Closed) return;
            App.Analytics.Track("assist_nine", ("level", L.Id), ("score", Assist.Score(App.Profile, L.Id)));
            NineSpeech.Show(App, Root, Loc.T("Gel, birlikte bakalım: parlayan parça tam buraya yakışır."));
            App.Delay(0.4f, () => { if (!Closed) ShowNextMoveGhost(5f); });
        }

        /// <summary>Uzun süre hamle yoksa (oyuncu düşünüyor/takıldı) bir kez zorlanma puanı; kademe 2'deyse Nine yardım eder.</summary>
        private void AssistIdleTick()
        {
            if (!Assisted || _assistIdleCounted || !IsPlaying || Coach.Active) { _assistIdle = 0; return; }
            _assistIdle += Tm.Dt;
            if (_assistIdle < App.Config.AssistIdleSeconds) return;
            _assistIdleCounted = true;
            int lv = App.Meta.Struggle(L.Id, StruggleReason.Idle);
            App.Save();
            App.Analytics.Track("assist_idle", ("level", L.Id), ("assist", lv));
            if (lv >= 2) NineHelp();
            else ShowNextMoveGhost(3f);
        }

        /// <summary>Sıradaki doğru hamleyi (ücretsiz) bir süre parlat.</summary>
        private void ShowNextMoveGhost(float seconds)
        {
            if (_rescue != null) { Refresh(); return; }   // Nine zaten sıradaki hamleyi kalıcı olarak gösteriyor
            var mv = HintPolicy.NextMove(L, S);
            if (mv == null || S.Tray[mv.Slot] == null) return;
            _ghost.Clear();
            _ghostColor = S.Tray[mv.Slot].Color;
            foreach (var c in mv.Cells) _ghost.Add(c);
            RefreshBoard();
            _slots[mv.Slot].PopIn();
            App.Delay(seconds, () => { if (Closed) return; _ghost.Clear(); RefreshBoard(); });
        }

        /// <summary>QA (tanıtım videosu): kalan hamleleri sırayla, parçayı tezgâhtan tahtaya uçurarak oynar.</summary>
        public void QaDemo(float gap = 1.0f)
        {
            App.Profile.RotateLearned = true;
            HideRotateCoach();
            float waited = 0;
            void Next()
            {
                if (!Closed && App.Nav.HasModal)
                {
                    // Desen kartı 3 sn görünür, sonra "Başla"; başka pencere (rütbe vb.) kapatılır
                    waited += 0.5f;
                    if (waited >= 3f)
                    {
                        waited = 0;
                        if (_goalBegin != null) { var b = _goalBegin; _goalBegin = null; b(); }
                        else App.Nav.CloseAllModals();
                    }
                    App.Delay(0.5f, Next); return;
                }
                if (Closed || S.State != SessionState.Playing) return;
                var mv = HintPolicy.NextMove(L, S);
                if (mv == null || S.Tray[mv.Slot] == null) return;
                int slot = mv.Slot;
                var target = Shape.From(mv.Cells);
                for (int k = 0; k < 4 && !S.Tray[slot].Shape.Equals(target); k++) { S.Rotate(slot); _slots[slot].Spin(); }
                Refresh();
                int r0 = int.MaxValue, c0 = int.MaxValue; float sr = 0, sc = 0;
                foreach (var c in mv.Cells) { r0 = System.Math.Min(r0, c.Row); c0 = System.Math.Min(c0, c.Col); sr += c.Row; sc += c.Col; }
                sr /= mv.Cells.Count; sc /= mv.Cells.Count;
                float cell = _pitch - CellGap;
                var world = _board.TransformPoint(new Vector2(BoardPad + sc * _pitch + cell / 2, -(BoardPad + sr * _pitch + cell / 2)));
                var anchor = new Cell(r0, c0);
                App.Delay(0.35f, () => _slots[slot].QaFly(world, 0.5f, () =>
                {
                    if (Closed) return;
                    OnDrop(slot, anchor);
                    Refresh();
                    App.Delay(gap, Next);
                }));
            }
            App.Delay(0.8f, Next);
        }

        /// <summary>QA (mağaza görüntüsü): kayıtlı çözümün ilk n adımını yerleştirir.</summary>
        public void QaFill(int n)
        {
            if (L.Solution == null) return;
            for (int i = 0; i < n && i < L.Solution.Count; i++)
            {
                var st = L.Solution[i];
                int slot = -1;
                for (int k = 0; k < GameSession.TraySlots; k++) if (S.Tray[k] != null && S.Tray[k].QueueIndex == st.QueueIndex) { slot = k; break; }
                if (slot < 0) break;
                var target = Shape.From(st.Cells);
                for (int k = 0; k < 4 && !S.Tray[slot].Shape.Equals(target); k++) S.Rotate(slot);
                int r0 = int.MaxValue, c0 = int.MaxValue;
                foreach (var c in st.Cells) { r0 = System.Math.Min(r0, c.Row); c0 = System.Math.Min(c0, c.Col); }
                S.Place(slot, new Cell(r0, c0));
            }
            Refresh();
        }

        /// <summary>
        /// Devam (reklam ya da coin) sonrası: tahta çözülemez hâldeyse hatalı hamleler ücretsiz geri alınır ve doğru yer
        /// gösterilir. Eskiden reklam izleyen oyuncu aynı tıkalı tahtaya dönüyor, hemen ardından 100 coin isteniyordu.
        /// 17.12: kurtarma planıyla (en az geri alma; Nine bölüm bitene kadar gösterir). Plan kurulamazsa eski yol.
        /// </summary>
        public void GuideAfterContinue()
        {
            if (S.State != SessionState.Playing) return;
            if (!S.Board.IsFull && HintSolver.Solvable(L, S) == true) return;
            var plan = PlanGuide();
            if (plan != null)
            {
                int k = HintPolicy.Rewind(S, plan.Undo);
                _rescue = plan; _traceOn = true; _suNoPath = false;
                _streak = 0; _undoneThisMove = true;
                Refresh();
                if (k > 0) App.Nav.Toast(Loc.T("Hatalı hamleleri geri aldık. Parlayan yere koy."), 2.6f);
                return;
            }
            int n = HintPolicy.RewindUntilSolvable(L, S);
            Refresh();
            if (n > 0) App.Nav.Toast(Loc.T("Hatalı hamleleri geri aldık. Parlayan yere koy."), 2.6f);
            ShowNextMoveGhost(4f);
        }

#if KILIM_QA || UNITY_EDITOR
        /// <summary>
        /// QA: oyuncu parçaları şekline göre düzgün ama RENGE BAKMADAN yerleştirir (videodaki Uzman oyuncu); tıkanınca kayıp
        /// kartı açılır. Öğrenme bölümlerinin "tıkanınca geri al" yardımı bu oturumda kapatılır.
        /// </summary>
        public void QaStuck(int seed)
        {
            _goalBegin?.Invoke();
            App.Delay(1.2f, () =>
            {
                if (Closed) return;
                S.AutoUndoOnStuck = false; S.StuckForgive = 0;
                var rng = new System.Random(seed);
                int guard = 0;
                while (S.State == SessionState.Playing && guard++ < 200)
                {
                    var cands = new List<(int slot, IReadOnlyList<Cell> cells)>();
                    for (int i = 0; i < GameSession.TraySlots; i++)
                    {
                        var p = S.Tray[i];
                        if (p == null || L.Solution == null) continue;
                        foreach (var st in L.Solution)
                        {
                            if (st.Cells.Count != p.BaseShape.Count) continue;
                            bool free = true;
                            foreach (var c in st.Cells) if (!S.Board.IsFree(c.Row, c.Col)) { free = false; break; }
                            if (!free) continue;
                            var target = Shape.From(st.Cells);
                            foreach (var rot in p.BaseShape.DistinctRotations()) if (rot.Equals(target)) { cands.Add((i, st.Cells)); break; }
                        }
                    }
                    if (cands.Count > 0 && rng.Next(100) < 80)
                    {
                        var (slot, cells) = cands[rng.Next(cands.Count)];
                        var target = Shape.From(cells);
                        for (int k = 0; k < 4 && !S.Tray[slot].Shape.Equals(target); k++) S.Rotate(slot);
                        S.Place(slot, new Cell(MinRow(cells), MinCol(cells)));
                        continue;
                    }
                    var opts = new List<(int, Cell)>();
                    for (int i = 0; i < GameSession.TraySlots; i++)
                        for (int r = 0; r < L.Size; r++)
                            for (int c = 0; c < L.Size; c++)
                                if (S.Tray[i] != null && S.CanPlace(i, new Cell(r, c))) opts.Add((i, new Cell(r, c)));
                    if (opts.Count == 0) { for (int i = 0; i < GameSession.TraySlots; i++) if (S.Tray[i] != null) S.Rotate(i); if (guard > 150) break; continue; }
                    var (os, oa) = opts[rng.Next(opts.Count)];
                    S.Place(os, oa);
                }
                Debug.Log($"[Kilim][QA] stuck L{L.Id}: durum={S.State} yerleşim={S.PlacementCount} desen=%{Mathf.RoundToInt((float)S.PatternPercent * 100)}");
                Refresh();
            });
        }

        /// <summary>
        /// QA: kayıp kartındaki "Nine yol göstersin" uçtan uca: plan kurulur ve uygulanır, sonra gösterilen her hamle gerçek
        /// bırakma yolundan (OnDrop) oynanır; bölüm kazanılana kadar sürer. Her adım logcat'e yazılır.
        /// </summary>
        public void QaGuideFollow()
        {
            App.Nav.CloseAllModals();
            int before = S.PlacementCount, coins = App.Meta.Wallet.Coins;
            var plan = PlanGuide();
            Debug.Log($"[Kilim][QA] guide plan: {(plan == null ? "yok" : $"geri={plan.Undo} adım={plan.Plan.Count} tam={plan.Exact}")} ücret={GuideCost} yerleşim={before}");
            if (plan == null || !ApplyGuide(plan)) { Debug.Log("[Kilim][QA] guide uygulanamadı"); return; }
            Resume();
            Debug.Log($"[Kilim][QA] guide uygulandı: yerleşim={S.PlacementCount} coin {coins}›{App.Meta.Wallet.Coins} durum={S.State} sonraki ücret={GuideCost}");
            void Step()
            {
                if (Closed || S.State != SessionState.Playing) { Debug.Log("[Kilim][QA] guide bitti: " + S.State + " yıldız=" + S.Stars); return; }
                var mv = _rescue != null ? _rescue.Next(S) : null;
                if (mv == null) { Debug.Log("[Kilim][QA] guide: hamle yok"); return; }
                var target = Shape.From(mv.Cells);
                for (int k = 0; k < 4 && !S.Tray[mv.Slot].Shape.Equals(target); k++) S.Rotate(mv.Slot);
                bool ok = OnDrop(mv.Slot, new Cell(MinRow(mv.Cells), MinCol(mv.Cells)));
                Debug.Log($"[Kilim][QA] guide hamle yuva={mv.Slot} ok={ok} kalan={S.RemainingPieces} rehber={_suGuide}");
                App.Delay(1.8f, Step);
            }
            App.Delay(3.5f, Step);
        }
#endif

        // -----------------------------------------------------------------
        // Kayıp kartı › "Nine yol göstersin" (17.12)
        // Eski "Yol göster": 100 coin alıp desene TAM uyan hâle kadar geri sarıyor (çoğu zaman tahtanın tamamına yakını),
        // tek hamleyi 4 sn gösterip bırakıyordu; oyuncu iki kez ödeyip iki kez kaybetti (video). Şimdi:
        //  - plan önce kurulur, oyuncu kaç hamlenin geri alınacağını ÖDEMEDEN görür;
        //  - en az geri alma: renge uymayan parçalar yerinde kalsa da tahta bitirilebiliyorsa onlar sökülmez;
        //  - Nine bölüm bitene kadar her hamleyi gösterir (plandan çıkılırsa plan yeniden kurulur), desen izi tahtada kalır;
        //  - ilk bölümlerde ücretsiz; aynı bölümde ikinci kez ücret alınmaz.
        // -----------------------------------------------------------------

        private string GuidePaidKey => "guide_paid_" + L.Id;
        /// <summary>Kurtarma şu an ücretsiz mi: ilk bölümler, günün deseni ya da bu bölümde daha önce ödendi.</summary>
        public bool GuideFree => _run.IsDaily || L.Id <= App.Config.GuideFreeUntilLevel || App.Profile.CoachSeen.Contains(GuidePaidKey);
        public int GuideCost => GuideFree ? 0 : App.Config.HintCoins;

        /// <summary>Kurtarma planı (oturuma dokunmaz): kaç hamle geri alınacak + bitişe giden hamleler. Yol yoksa null.</summary>
        public HintPolicy.Rescue PlanGuide()
        {
            if (Closed || S.State == SessionState.Won) return null;
            var plan = HintPolicy.PlanRescue(L, S);
            return plan != null && plan.Plan != null && plan.Plan.Count > 0 && (plan.Undo > 0 || S.State == SessionState.Playing) ? plan : null;
        }

        /// <summary>
        /// "Nine yol göstersin" akışı: plan kurulur; ücretsizse hemen uygulanır, ücretliyse kaç hamlenin geri alınacağı
        /// gösterilip onay istenir (coin yetmiyorsa önce coin penceresi). onBack: vazgeçildi ya da yol yok (kayıp kartı
        /// yeniden açılır); onApplied: plan uygulandı, oyun sürüyor.
        /// </summary>
        public void OfferGuide(System.Action onBack, System.Action onApplied = null)
        {
            if (Closed) return;
            var plan = PlanGuide();
            if (plan == null)
            {
                App.Nav.Toast(Loc.T("Bu dizilimde yol gösterilemiyor. Baştan denemek en iyisi."), 2.8f);
                onBack?.Invoke();
                return;
            }
            int cost = GuideCost;
            void Go() { if (ApplyGuide(plan)) onApplied?.Invoke(); else onBack?.Invoke(); }
            if (cost == 0) { Go(); return; }
            if (App.Meta.Wallet.Coins < cost)
            {
                CoinPacks.Show(App, cost - App.Meta.Wallet.Coins, () => { Refresh(); onBack?.Invoke(); });
                return;
            }
            string what = plan.Undo > 1 ? Loc.T($"Son {plan.Undo} hamle geri alınacak.") : plan.Undo == 1 ? Loc.T("Yalnızca son hamle geri alınacak.") : Loc.T("Hiçbir hamle geri alınmayacak.");
            App.Nav.Choice(Loc.T("Nine yol göstersin"),
                what + " " + Loc.T("Sonra Nine bölüm bitene kadar her hamleyi gösterir. Bu bölümde yeniden ücret alınmaz."),
                new (string, System.Action)[]
                {
                    (Loc.T($"Tamam · ● {cost}"), Go),
                    (Loc.T("Vazgeç"), onBack),
                });
        }

        /// <summary>
        /// Planı uygular: ücret (varsa) düşer, hamleler geri alınır, iz açılır ve Nine sıradaki hamleyi göstermeye başlar.
        /// Coin yetmezse hiçbir şey değişmez ve false döner.
        /// </summary>
        public bool ApplyGuide(HintPolicy.Rescue plan)
        {
            if (plan == null || Closed || S.State == SessionState.Won) return false;
            int cost = GuideCost;
            if (cost > 0 && !App.Meta.Wallet.TrySpend(cost)) return false;
            if (cost > 0) App.Profile.CoachSeen.Add(GuidePaidKey);
            int n = HintPolicy.Rewind(S, plan.Undo);
            _rescue = plan;
            _traceOn = true;
            _suNoPath = false;
            _streak = 0; _undoneThisMove = true;
            _run.HintsUsed++;   // yardım alındı: hız serisine (Uzman önerisi) sayılmaz
            App.Save();
            App.Analytics.Track("rewind_guide", ("level", L.Id), ("coins", cost), ("undo", n), ("exact", plan.Exact), ("steps", plan.Plan.Count));
            Refresh();
            Audio.Play("rotate", 0.7f);
            NineReact("dikkat");
            // Nine sesli söylerse yazısı da onun sözü olur (ses ve yazı aynı); sessizse eski yazı
            if (!NineVoice.Say("guide", true)) NineSay(Loc.T("Parlayan parçayı parlayan yere koy, sonuna kadar yanındayım."), 7f);
            return true;
        }

        /// <summary>Plandaki sıradaki hamle. Oyuncu planın dışına çıktıysa plan bulunduğu yerden yeniden kurulur; hamlesi yolu kapattıysa geri alınır.</summary>
        private NextMove RescueMove()
        {
            if (_rescue == null || S.State != SessionState.Playing || S.Board.IsFull) return null;
            var mv = _rescue.Next(S);
            if (mv != null) return mv;
            var again = HintPolicy.PlanRescue(L, S, 800);
            if (again == null || again.Plan == null || again.Plan.Count == 0) { _rescue = null; return null; }
            if (again.Undo > 0)
            {
                int n = HintPolicy.Rewind(S, again.Undo);
                _streak = 0; _undoneThisMove = true;
                Audio.Play("rotate", 0.7f);
                App.Analytics.Track("guide_replan", ("level", L.Id), ("undo", n));
                ToastWhenFree(n > 1
                    ? Loc.T("Son {0} hamle deseni kapatıyordu, geri aldık. Parlayan yere koy.").Replace("{0}", n.ToString())
                    : Loc.T("Bu yerleşimle desen tamamlanmıyor, geri aldık. Parlayan yere koy."), 3f);
            }
            _rescue = again;
            return _rescue.Next(S);
        }

        /// <summary>Komşusu dokunan düğümler çözülür: patlama, ışık, ses.</summary>
        private void Unknot()
        {
            var list = S.Board.LastUnlocked;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                var at = CellCenter(c);
                Fx.Pop(_cells[c.Row, c.Col].transform, 1.3f, 0.36f, 0.1f + i * 0.08f);
                Fx.Flash(_board, at, _pitch * 2.4f, Theme.WithAlpha(Theme.Gold, 0.9f), 0.5f);
                Fx.Sparkles(_board, at, 8, Theme.Gold, _pitch * 1.2f);
            }
            if (list.Count > 0)
            {
                Audio.Play("unlock", 0.7f);
                Haptic.Medium();
                Fx.FloatText(_board, CellCenter(list[0]) + new Vector2(0, 40), "Düğüm çözüldü!", Theme.Gold, 52);
                foreach (var c in list) Particles.Emit(Burst.Swirl, _board, CellCenter(c), 1, Theme.Gold, _pitch / 110f);
                Juice.Impact(0.6f);
            }
        }

        /// <summary>Zincir ödülü: 3 tam eşleşme art arda › desen bir hamleliğine tahtada aydınlanır.</summary>
        private void ChainLight()
        {
            Fx.Flash(_board, Vector2.zero, BoardSize * 1.2f, Theme.WithAlpha(Theme.Gold, 0.55f), 0.7f);
            Fx.FloatText(_board, new Vector2(0, 80), $"Zincir ×{S.Chain} · Desen ışığı!", Theme.Gold, 64);
            Audio.Play("star2", 0.8f);
            Haptic.Medium();
            Particles.Emit(Burst.Embers, _board, new Vector2(0, -BoardSize * 0.35f), 40, Theme.Gold, 2.2f);
            Juice.Impact(1f, new Color(1f, 0.9f, 0.6f));
        }

        // -----------------------------------------------------------------
        // Motif taşları ve güve
        // -----------------------------------------------------------------

        public static string PowerName(MotifPower p) =>
            p == MotifPower.Kocboynuzu ? "Koçboynuzu" : p == MotifPower.Nazarlik ? "Nazarlık" : p == MotifPower.SuYolu ? "Su Yolu" : "Bereket";

        private static Color PowerColor(MotifPower p) =>
            Theme.Motif(p == MotifPower.Kocboynuzu ? "K" : p == MotifPower.Nazarlik ? "L" : p == MotifPower.SuYolu ? "Z" : "S");

        /// <summary>Tezgâhın üstündeki taş şeridi: elde tutulan taşlar (dokun = kullan) + boş yuvalar.</summary>
        private void BuildPowers()
        {
            if (_powerRow == null) return;
            Ui.Clear(_powerRow);
            bool live = S.State == SessionState.Playing || S.State == SessionState.Failed;
            for (int i = 0; i < MotifRules.MaxHeld; i++)
            {
                if (i < S.Powers.Count)
                {
                    int idx = i;
                    var p = S.Powers[i];
                    var btn = Ui.Button(_powerRow, "", () => OnPowerTap(idx), PowerColor(p), Color.white, 104, 30);
                    Ui.Size(btn.gameObject, 300, 104, 0);
                    Ui.ButtonLabel(btn).text = "";
                    var row = Ui.HStack(btn.transform, 10, 0, TextAnchor.MiddleCenter, 104);
                    ((RectTransform)row).Stretch(14, 0, 14, 6);
                    var ic = Ui.Icon(row, Art.Power(p), 72, Color.white);
                    Ui.Size(ic.gameObject, 72, 72, 0);
                    Ui.Label(row, PowerName(p), 32, Color.white, TextAnchor.MiddleLeft, true, 104);
                    Ui.SetEnabled(btn, live);
                }
                else
                {
                    var slot = Ui.Box(_powerRow, "PowerSlot", Theme.WithAlpha(Theme.Sand, 0.45f), 300, 104);
                    Ui.Size(slot.gameObject, 300, 104, 0);
                    Ui.Round(slot, 1.2f);
                    var t = Ui.Label(slot.transform, S.Powers.Count == 0 && i == 0 ? Loc.T($"Taş için art arda {S.MotifChain} tam eşleşme") : "Boş taş yuvası", 30, Theme.Ink, TextAnchor.MiddleCenter, false, 104);
                    ((RectTransform)t.transform).Stretch(12, 0, 12, 0);
                }
            }
        }

        private void OnPowerTap(int index)
        {
            StartTimer();
            if (index >= S.Powers.Count) return;
            S.NormalizePowers();    // işi olmayan taş kullanılmadan önce işe yarar taşa döner
            var p = S.Powers[index];
            var usedAs = p;
            int knots = S.Board.Knots.Count, moths = S.Moths.Count, eaten = S.Board.Eaten.Count;
            if (!S.UsePower(index))
            {
                App.Nav.Toast(p == MotifPower.Bereket ? "Bereket bu bölümde zaten işliyor." : "Bu taşın şu an tahtada işi yok.");
                Audio.Play("invalid");
                return;
            }
            App.Analytics.Track("motif_used", ("level", L.Id), ("type", p.ToString()), ("knots", knots), ("moths", moths), ("eaten", eaten));
            Audio.Play("unlock");
            Haptic.Medium();
            Juice.Impact(0.8f, Color.Lerp(PowerColor(p), Color.white, 0.6f));
            Fx.Flash(_board, Vector2.zero, BoardSize * 1.2f, Theme.WithAlpha(PowerColor(p), 0.45f), 0.6f);
            p = usedAs;
            if (p == MotifPower.SuYolu)
            {
                // Su Yolu ücretli "Yol göster"in yaptığını yapar: dizilim çözülemiyorsa yanlış giden parçaları kendisi geri alır,
                // sonra yolu gösterir (eskiden "yol bulamadım, geri al" deyip oyuncuyu 100 coin'lik ipucuna bırakıyordu).
                int undone = HintPolicy.NextMove(L, S) == null ? HintPolicy.RewindUntilSolvable(L, S) : 0;
                if (undone > 0) App.Analytics.Track("suyolu_rewind", ("level", L.Id), ("undone", undone));
                // Uzun not tahtanın üstünde kenarlardan taşıyordu: tahta ile tezgâh arasındaki bildirim alanında, iki satıra sığar
                if (undone > 0) App.Nav.Toast(Loc.T($"Su Yolu yanlış giden {undone} parçayı geri aldı ve yolu gösteriyor."), 3.2f);
                else if (OnceOf("su_toast", 2)) App.Nav.Toast(Loc.T("Su Yolu: parlayan parçayı parlayan yere koy"), 3.2f);
            }
            else
            {
                string msg = p == MotifPower.Kocboynuzu ? "Koçboynuzu: düğümler çözüldü!"
                    : p == MotifPower.Nazarlik ? "Nazarlık: sökükler onarıldı!"
                    : $"Bereket: kazanınca +%{App.Config.MotifBereketPct} coin!";
                Fx.FloatText(_board, new Vector2(0, 80), msg, Theme.Gold, 56);
            }
            if (p == MotifPower.Kocboynuzu) { Unknot(); CatchFx(); }
            Refresh();
        }

        /// <summary>Sürpriz Desen paleti: yalnızca çerçeve ve şerit rengi (parça renkleri ve kurallar aynı).</summary>
        /// <summary>5'erli bloklara tezgâh havası: 1–5 doğal ahşap, sonra bahar, kış, bayram, gece sırayla (yalnız çerçeve rengi).</summary>
        public static string ChapterPalette(int level)
        {
            if (level <= 5) return null;
            string[] cyc = { "bahar", "kis", "bayram", "gece" };
            return cyc[((level - 1) / 5 - 1) % cyc.Length];
        }

        public static Color ChapterTint(int level) => Color.Lerp(Color.white, SurpriseTint(ChapterPalette(level)), 0.35f);

        public static Color SurpriseTint(string palette)
        {
            switch (palette)
            {
                case "bayram": return Theme.Hex("F6C96B");
                case "kis": return Theme.Hex("BFD9F4");
                case "bahar": return Theme.Hex("BFE6A8");
                case "gece": return Theme.Hex("D2B4EE");
                default: return Color.white;
            }
        }

        public static string SurpriseName(string palette)
        {
            switch (palette)
            {
                case "bayram": return Loc.T("Bayram");
                case "kis": return Loc.T("Kış");
                case "bahar": return Loc.T("Bahar");
                case "gece": return Loc.T("Gece Pazarı");
                default: return Loc.T("Sürpriz");
            }
        }

        private string SurpriseLine()
        {
            switch (L.SurpriseKind)
            {
                case "gold": return Loc.T($"Altın ilmekleri desene uygun doku evladım, her biri +{App.Config.GoldCoin} coin!");
                case "giant": return Loc.T("Bu desende dev bir parça var. Yerini önceden düşün, sonra koy!");
                case "hole": return Loc.T("Tablanın ortası motif biçiminde boş. Kenarlardan başla, içe doğru doku.");
                default: return Loc.T("Bu desende yeni biçimli parçalar var. Dokun, döndür, yerini bul!");
            }
        }

        private readonly List<Image> _goldViews = new List<Image>();
        private int _goldShown = -1;

        /// <summary>Altın ilmek işaretleri: boşken nefes alır, desene uygun dokununca parlar.</summary>
        private void SyncGold()
        {
            if (_mothLayer == null || L.Gold == null || L.Gold.Count == 0 || _run.IsDaily) return;
            if (_goldViews.Count == 0)
                foreach (var g in L.Gold)
                {
                    var o = Ui.Icon(_mothLayer, Art.Sparkle ?? Art.Star, (_pitch - CellGap) * 0.62f, Theme.Gold);
                    var rt = (RectTransform)o.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = CellCenter(g);
                    rt.SetAsFirstSibling();
                    o.raycastTarget = false;
                    Fx.Breathe(rt, 0.1f, 1.1f);
                    _goldViews.Add(o);
                }
            int n = 0;
            for (int i = 0; i < L.Gold.Count && i < _goldViews.Count; i++)
            {
                var g = L.Gold[i];
                bool ok = S.Board.IsMatchAt(g.Row, g.Col);
                if (ok) n++;
                bool filled = S.Board.OwnerAt(g.Row, g.Col) != Board.Empty;
                _goldViews[i].color = ok ? Theme.Gold : filled ? Theme.WithAlpha(Theme.Muted, 0.5f) : Theme.WithAlpha(Theme.Gold, 0.85f);
            }
            if (_goldShown >= 0 && n > _goldShown)
            {
                Fx.FloatText(_board, new Vector2(BoardSize / 2f, -BoardSize / 2f), Loc.T($"Altın ilmek +{App.Config.GoldCoin}"), Theme.Gold, 54);
                Audio.Play("star2", 0.7f);
            }
            _goldShown = n;
        }

        /// <summary>Bir bilgi notunu toplamda en fazla n kez göster (profilde sayılır).</summary>
        private bool OnceOf(string key, int n)
        {
            for (int k = 1; k <= n; k++)
            {
                string id = key + "_" + k;
                if (Coach.Seen(App, id)) continue;
                App.Profile.CoachSeen.Add(id);
                App.Save();
                return true;
            }
            return false;
        }

        /// <summary>Açık pencere varken bildirim düğmelerin üstüne binmesin: pencere kapanınca gösterilir.</summary>
        private void ToastWhenFree(string text, float seconds, int tries = 0)
        {
            if (Closed) return;
            if (App.Nav.HasModal && tries < 40) { App.Delay(0.5f, () => ToastWhenFree(text, seconds, tries + 1)); return; }
            App.Nav.Toast(text, seconds);
        }

        private static string ShapeKey(Shape sh)
        {
            string best = null;
            foreach (var r in sh.DistinctRotations()) { var k = r.ToString(); if (best == null || string.CompareOrdinal(k, best) < 0) best = k; }
            return best;
        }

        private static bool IsBasicShape(Shape sh)
        {
            int h = sh.Height, w = sh.Width;
            return sh.Count == h * w && (h == 1 || w == 1 || (h == 2 && w == 2) || (h * w == 6));
        }

        private Image NewMothView(Cell at)
        {
            var img = Ui.Icon(_mothLayer, Art.Moth, (_pitch - CellGap) * 0.92f, Color.white);
            var rt = (RectTransform)img.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = CellCenter(at);
            img.raycastTarget = false;
            // Sayaç rozeti: koyu daire içinde kıpırdamaya kalan hamle (B1: tek başına sayı anlaşılmıyordu)
            var disc = Ui.Box(img.transform, "MothBadge", Theme.NavyDeep, 46, 46);
            Ui.Round(disc, 1f, Art.Pill);
            var drt = (RectTransform)disc.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(1, 1);
            drt.sizeDelta = new Vector2(46, 46);
            drt.anchoredPosition = new Vector2(-4, -4);
            disc.raycastTarget = false;
            var badge = Ui.Label(disc.transform, "", 30, Theme.Ink, TextAnchor.MiddleCenter, true, 46);
            ((RectTransform)badge.transform).Stretch();
            badge.raycastTarget = false;
            // Hamle noktaları: güvenin altında, her yerleşimde biri söner (kum saati gibi)
            var pips = Ui.Rect(img.transform, "MothPips");
            pips.anchorMin = pips.anchorMax = new Vector2(0.5f, 0f);
            pips.pivot = new Vector2(0.5f, 1f);
            pips.sizeDelta = new Vector2(90, 16);
            pips.anchoredPosition = new Vector2(0, 2);
            // Güveye dokununca Nine ne olduğunu anlatır (sürükle-bırak hesapla çalışır, dokunma onu engellemez)
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => { if (!Closed) NineSay(MothExplain(), 6f); });
            return img;
        }

        /// <summary>Nine güveyi oyun tarzına göre anlatır (N2).</summary>
        private string MothExplain()
        {
            var m = S.Moths.Count > 0 ? S.Moths[0] : null;
            if (m != null && m.Sleep > 0) return Loc.T("Nazarlık güveyi uyuttu evladım. Uyanmadan üstüne bir parça koy, yakala!");
            if (App.Profile.EasyMode)
                return Loc.T($"Güve uyuşuk, {S.MothEvery} hamlede bir kıpırdar. Üstüne bir parça koy, yakala!");
            if (App.Profile.MasterMode)
                return Loc.T($"Güve {S.MothEvery} hamlede bir kıpırdar; dokunmuş ilmeğe yanaşınca söker. Önce onu kıstır.");
            return Loc.T("Üstündeki sayı, güvenin kıpırdamasına kalan hamle. Sayı bitince yanındaki ilmeği söker ya da ilerler. Üstüne parça koy, yakala!");
        }

        private readonly List<Image> _threatViews = new List<Image>();

        /// <summary>Güvenin bir sonraki turda sökebileceği ilmekler kırmızı kesikli çerçeveyle yanıp söner (yalnızca son hamlede).</summary>
        private void SyncThreats()
        {
            foreach (var v in _threatViews) if (v != null) Object.Destroy(v.gameObject);
            _threatViews.Clear();
            if (_mothLayer == null || S.State != SessionState.Playing) return;
            foreach (var m in S.Moths)
            {
                if (m.Sleep > 0 || S.MothTurnIn != 1) continue;
                foreach (var c in S.MothThreats(m))
                {
                    var o = Ui.Icon(_mothLayer, Art.Get("tile_outline", 40) ?? Art.TileFlat, (_pitch - CellGap) * 1.02f, Theme.Heart);
                    var rt = (RectTransform)o.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = CellCenter(c);
                    rt.SetAsFirstSibling();
                    o.raycastTarget = false;
                    Fx.Breathe(rt, 0.06f, 0.8f);
                    _threatViews.Add(o);
                }
            }
        }

        private bool _mothMoveExplained, _mothAteExplained, _mothNinePending;
        private float _freeSince = -1f;
        private string _nineLine;
        private float _nineUntil;

        /// <summary>Nine oyunda konuşur: tahtanın altındaki balonda kısa süre (oyunu durdurmaz, dokunuşu engellemez).</summary>
        /// <summary>Nine'nin sesli sözünün yazısı (NineVoice): metin zaten oyuncunun dilinde.</summary>
        /// Pencere açıksa beklemez (ses şimdi çalıyor): yazı en üstte kısa not olarak çıkar, böylece ses ve yazı hep aynı anda.
        public void NineSubtitle(string text, float seconds)
        {
            if (Closed || _hintText == null || App.Nav.HasModal || Coach.Running) { App.Nav.Toast("Nine: " + text, seconds, NineVoice.TopY); return; }
            _nineLine = text;
            _nineUntil = Time.unscaledTime + seconds;
            _hintText.text = text;
        }

        private void NineSay(string text, float seconds = 5f, int waited = 0)
        {
            if (Closed || _hintText == null || string.IsNullOrEmpty(text)) return;
            // Açık pencere (hedef ekranı, yeni rütbe, güve tanıtımı) varken söz kaybolmasın: kapanınca söylenir
            if ((App.Nav.HasModal || Coach.Running) && waited < 120) { App.Delay(0.5f, () => NineSay(text, seconds, waited + 1)); return; }
            _nineLine = text;
            _nineUntil = Time.unscaledTime + seconds;
            _hintText.text = text;
        }

        /// <summary>Güve görünümlerini oturumdaki güvelere eşitler (animate: hareketi kaydırarak göster).</summary>
        private void SyncMoths(bool animate)
        {
            if (_mothLayer == null) return;
            while (_mothViews.Count > S.Moths.Count) { var last = _mothViews[_mothViews.Count - 1]; _mothViews.RemoveAt(_mothViews.Count - 1); Object.Destroy(last.gameObject); }
            for (int i = 0; i < S.Moths.Count; i++)
            {
                var m = S.Moths[i];
                if (i >= _mothViews.Count) _mothViews.Add(NewMothView(m.At));
                var img = _mothViews[i];
                var rt = (RectTransform)img.transform;
                var to = CellCenter(m.At);
                var cur = rt.anchoredPosition;
                if (animate && (Mathf.Abs(cur.x - to.x) + Mathf.Abs(cur.y - to.y)) > 1f) Fx.Move(rt, cur, to, 0.45f, Ease.OutBack);
                else rt.anchoredPosition = to;
                img.color = m.Sleep > 0 ? Theme.WithAlpha(Color.white, 0.55f) : Color.white;
                var badge = img.GetComponentInChildren<Text>();
                bool last = S.MothTurnIn == 1 && m.Sleep == 0;
                if (badge != null)
                {
                    badge.text = m.Sleep > 0 ? "z" : S.MothTurnIn.ToString();
                    badge.color = Theme.Ink;
                    var disc = badge.transform.parent.GetComponent<Image>();
                    if (disc != null) disc.color = last ? Theme.Heart : Theme.NavyDeep;
                }
                var pips = FindRt(img.transform, "MothPips");
                if (pips != null)
                {
                    for (int k = pips.childCount - 1; k >= 0; k--) Object.Destroy(pips.GetChild(k).gameObject);
                    int total = Mathf.Clamp(S.MothEvery, 1, 6), left = m.Sleep > 0 ? 0 : Mathf.Clamp(S.MothTurnIn, 0, total);
                    float w = 14f, gap = 5f, x0 = -(total * w + (total - 1) * gap) / 2f + w / 2f;
                    for (int k = 0; k < total; k++)
                    {
                        var d = Ui.Box(pips, "Pip", k < left ? (last ? Theme.Heart : Theme.Gold) : Theme.WithAlpha(Theme.Ink, 0.25f), w, w);
                        Ui.Round(d, 1f, Art.Pill);
                        var drt = (RectTransform)d.transform;
                        drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 0.5f);
                        drt.sizeDelta = new Vector2(w, w);
                        drt.anchoredPosition = new Vector2(x0 + k * (w + gap), 0);
                        d.raycastTarget = false;
                    }
                }
                if (last && animate) Fx.Shake(rt, 6, 0.3f);
            }
            SyncThreats();
            SyncGold();
        }

        private void CatchFx()
        {
            foreach (var c in S.LastCaught)
            {
                var at = CellCenter(c);
                Fx.Flash(_board, at, _pitch * 2.6f, Theme.WithAlpha(Theme.Gold, 0.9f), 0.5f);
                Fx.Sparkles(_board, at, 10, Theme.Gold, _pitch * 1.3f);
                Particles.Emit(Burst.Swirl, _board, at, 1, Theme.Gold, _pitch / 110f);
            }
            if (S.LastCaught.Count > 0)
            {
                Fx.FloatText(_board, CellCenter(S.LastCaught[0]) + new Vector2(0, 50), "Güve yakalandı!", Theme.Gold, 56);
                Audio.Play("star2", 0.8f);
                Haptic.Medium();
                App.Analytics.Track("moth_caught", ("level", L.Id), ("count", S.LastCaught.Count), ("placement", S.PlacementCount));
            }
        }

        /// <summary>Yerleşim sonrası: yakalanan güve, kazanılan taş, güve turu (yeme + ilerleme).</summary>
        private void MothAndMotifFx()
        {
            CatchFx();
            if (S.LastEarned.HasValue)
            {
                var p = S.LastEarned.Value;
                var from = CellCenter(S.LastEarnedAt);
                Fx.Flash(_board, from, _pitch * 3f, Theme.WithAlpha(PowerColor(p), 0.8f), 0.5f);
                Particles.Emit(Burst.Stars, _board, from, 10, PowerColor(p), 0.9f);
                Fx.FloatText(_board, from + new Vector2(0, 70), Loc.T($"{PowerName(p)} taşı!"), PowerColor(p), 60);
                Audio.Play("star2");
                Haptic.Medium();
                App.Analytics.Track("motif_earned", ("level", L.Id), ("type", p.ToString()), ("chain", S.Chain));
                if (_powerRow != null) App.Delay(0.25f, () => { if (!Closed && _powerRow.childCount > 0) Fx.Pop(_powerRow.GetChild(S.Powers.Count - 1), 1.25f, 0.4f); });
            }
            Cell? firstAte = null;
            foreach (var st in S.LastMothSteps)
            {
                if (!st.Ate.HasValue) continue;
                if (!firstAte.HasValue) firstAte = st.Ate;
                var c = st.Ate.Value;
                Fx.Shake((RectTransform)_cells[c.Row, c.Col].transform, 12, 0.35f);
                Particles.Emit(Burst.Dust, _board, CellCenter(c), 8, Theme.Muted, _pitch / 120f);
            }
            if (!firstAte.HasValue && S.LastMothSteps.Count > 0)
            {
                // Tur sonunda ne olduğu açıkça söylenir (B1: "3 bitti, yemedi, yine 3 oldu" bug sanılıyordu)
                var st0 = S.LastMothSteps[0];
                string what = st0.Slept ? "Güve uyuyor" : !st0.From.Equals(st0.To) ? "Güve kıpırdadı" : "Güve kıstırıldı";
                Fx.FloatText(_board, CellCenter(st0.To) + new Vector2(0, 50), Loc.T(what), Theme.Ink, 44);
                if (!_mothMoveExplained && !st0.Slept)
                {
                    _mothMoveExplained = true;
                    NineSay(Loc.T(!st0.From.Equals(st0.To) ? "Güve yanında sökecek ilmek bulamadı, desene doğru yürüdü. Yanına ilmek dokununca söker!" : "Güve kıstırıldı, kıpırdayamıyor. Şimdi üstüne bir parça koy!"), 6f);
                }
            }
            if (firstAte.HasValue)
            {
                Fx.FloatText(_board, CellCenter(firstAte.Value) + new Vector2(0, 50), "Güve söktü!", Theme.Heart, 52);
                if (!_mothAteExplained) { _mothAteExplained = true; NineSay(Loc.T("Güve bir ilmek söktü. Nazarlık taşı söküğü onarır; güveyi yakalamak için üstüne parça koy."), 6f); }
                Audio.Play("invalid", 0.6f);
                Haptic.Light();
                App.Analytics.Track("moth_ate", ("level", L.Id), ("total", S.CellsEaten), ("placement", S.PlacementCount));
            }
            SyncMoths(true);
        }

        private void Invalid(int slot)
        {
            Audio.Play("invalid");
            Fx.Shake((RectTransform)_slots[slot].transform, 16, 0.32f);
        }

        /// <summary>Yerleşim kutlaması: hücreler zıplar, eşleşenler altın parlar, ardışık tam eşleşmede övgü, yıldız eşiği.</summary>
        private void Celebrate(PlaceResult res, TrayPiece piece, int starsBefore)
        {
            for (int i = 0; i < res.Cells.Count; i++)
            {
                var c = res.Cells[i];
                var img = _cells[c.Row, c.Col];
                Juice.Squash(img.transform, 0.2f, 0.45f, i * 0.03f);
                if (S.Board.IsMatchAt(c.Row, c.Col))
                    Fx.Tint(img, Color.Lerp(Theme.Motif(piece.Color), Color.white, 0.55f), Theme.Motif(piece.Color), 0.45f, Ease.OutQuad, i * 0.035f);
            }
            bool full = !piece.IsSingleStitch && res.MatchedCells == res.Cells.Count;
            if (_undoneThisMove) { _undoneThisMove = false; _streak = 0; full = false; }
            _streak = full ? _streak + 1 : 0;
            var center = CellCenter(res.Cells[res.Cells.Count / 2]);
            Fx.Flash(_board, center, _pitch * 2.6f, Theme.WithAlpha(Color.Lerp(Theme.Motif(piece.Color), Color.white, 0.6f), 0.4f), 0.35f);
            Particles.Emit(Burst.Dust, _board, center, 5, null, _pitch / 140f);
            if (full) Juice.Impact(0.35f);
            else Juice.Shake(4f, 0.16f);
            // Ödül gürültüsü azaltıldı: tek yerleşimde yalnızca küçük ışıltı; konfeti 3'lü seride, yazı kazanma anında yok
            bool won = S.State == SessionState.Won;
            if (res.MatchedCells > 0) Fx.Sparkles(_board, center, 4 + res.MatchedCells, null, _pitch * 1.2f);
            if (_streak >= 3 && !won) Fx.Confetti(_board, center, 18, 0.5f);
            // Seyrek övgü (15.12): her ikinci hamlede değil, yalnız seri kilometre taşlarında (3, 5, 8, sonra her 4'te bir); değeri düşmesin
            int pi = _streak == 3 ? 0 : _streak == 5 ? 1 : _streak == 8 ? 2 : _streak > 8 && _streak % 4 == 0 ? 3 : -1;
            if (pi >= 0 && !won)
            {
                Fx.Headline(_board, new Vector2(0, 60), Praise[pi], Theme.Primary, 96);
                NineReact(pi >= 2 ? "harika" : pi == 1 ? "yeni" : "aferin");
                Audio.Play("star1", 0.7f);
            }

            int starsNow = CurrentStars();
            if (starsNow > starsBefore && starsNow > _starsShown)
            {
                _starsShown = starsNow;
                var lbl = starsNow >= 3 ? _star3 : _star2;
                if (lbl != null)
                {
                    lbl.color = Theme.Gold;
                    Fx.Pop(lbl.transform, 1.6f, 0.5f);
                    var lrt = (RectTransform)lbl.transform;
                    Particles.Emit(Burst.Stars, lrt, Vector2.zero, 12, Theme.Gold, 0.8f);
                }
                Juice.Impact(0.8f, new Color(1f, 0.92f, 0.7f));
                Audio.Play(starsNow >= 3 ? "star3" : "star2");
                Haptic.Medium();
            }
        }

        /// <summary>Şu anki eşleşmeye göre kazanılacak yıldız (çubuk işaretleri için).</summary>
        private int CurrentStars()
        {
            int m = S.Board.MatchCount;
            return m >= L.Star3Cells ? 3 : m >= L.Star2Cells ? 2 : 1;
        }

        // -----------------------------------------------------------------
        // Güçlendiriciler
        // -----------------------------------------------------------------

        private void BuildBoosters()
        {
            Ui.Clear(_boosterRow);
            if (_run.IsDaily) return; // zen modunda güçlendirici yok
            BoosterButton(Booster.Undo, "Geri Al", "undo");
            BoosterButton(Booster.Swap, _swapMode ? "Vazgeç" : "Değiştir", "swap");
            BoosterButton(Booster.SingleStitch, "Yama", "stitch");
            // İpucu 3. bölümde açılır (rehber balonu da orada tanıtır); ilk iki bölümde yol zaten kendiliğinden gösterilir.
            _hintBtn = null;
            if (L.Id >= HintFromLevel) HintButton();
            _boosterRow.gameObject.SetActive(_boosterRow.childCount > 0);
        }

        private const int HintFromLevel = 3;
        private const float BoosterW = 250f, HintIdleSeconds = 10f;
        private Button _hintBtn;
        private float _hintIdle;
        private bool _hintShimmer;

        /// <summary>İpucu düğmesi yalnız oyuncu bir süre hamle yapmayınca parlar (eskiden sürekli parlıyordu).</summary>
        private void HintIdleTick()
        {
            if (_hintBtn == null || !IsPlaying || Coach.Active) { _hintIdle = 0; return; }
            _hintIdle += Tm.Dt;
            if (_hintShimmer || _hintIdle < HintIdleSeconds) return;
            _hintShimmer = true;
            Fx.Shimmer(_hintBtn.targetGraphic, 3.2f, 0.45f);
        }

        private void HintActivity()
        {
            _hintIdle = 0;
            if (!_hintShimmer) return;
            _hintShimmer = false;
            if (_hintBtn == null) return;
            var sh = _hintBtn.transform.Find("Shimmer");
            if (sh != null) UnityEngine.Object.Destroy(sh.gameObject);
        }

        private void HintButton()
        {
            var btn = Ui.Button(_boosterRow, "", OnHintTap, Theme.Gold, Theme.OnAccent, 140, 30);
            btn.name = "Hint";
            Ui.Size(btn.gameObject, BoosterW, 140, 0);
            _hintBtn = btn;
            // Altın düğmelerin ortak "ışık geçişi" malzemesi burada kapalı: İpucu yalnız oyuncu durunca parlar (HintIdleTick)
            if (Mats.Shine != null && btn.targetGraphic.material == Mats.Shine) btn.targetGraphic.material = null;
            var label = Ui.ButtonLabel(btn);
            label.text = "";
            var inner = Ui.VStack(btn.transform, 2, 6, TextAnchor.MiddleCenter);
            inner.Stretch(8, 8, 8, 14);
            // Ampul simgesi: yazı tipinde emoji yok (💡 boş kare/boşluk çıkıyordu), çizilmiş simge kullanılır
            var bulb = Art.Icon("hint");
            if (bulb != null) { var bi = Ui.Icon(inner, bulb, 56); bi.color = Theme.Ink; Ui.Size(bi.gameObject, 56, 60, 0); }
            else Ui.Label(inner, "?", 52, Theme.Ink, TextAnchor.MiddleCenter, true, 64);
            Ui.Label(inner, "İpucu", 30, Theme.Ink, TextAnchor.MiddleCenter, true, 36);
            var price = Ui.HStack(inner, 4, 0, TextAnchor.MiddleCenter, 30);
            price.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var coin = Ui.Icon(price, Art.Coin, 26);
            Ui.Size(coin.gameObject, 26, 26, 0);
            var pl = Ui.Label(price, App.Config.HintCoins.ToString(), 24, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(pl.gameObject, -1, 30, 0);
            if (_hintShimmer) Fx.Shimmer(btn.targetGraphic, 3.2f, 0.45f);   // sıra yeniden kurulduysa parıltı sürer
        }

        private static readonly int[] FunnelLevels = { 1, 3, 5, 10, 15, 20, 30, 50, 80 };

        private void BoosterButton(Booster b, string name, string icon)
        {
            var w = App.Meta.Wallet;
            var cfg = App.Config.Economy;
            bool unlocked = w.IsUnlocked(b) || w.BoosterCount(b) > 0;
            // Kilitli güçlendirici gösterilmez (oyuncu: "oyunun yarısı kapalı"); açıldığı bölümde tanıtılır.
            if (!unlocked) return;
            bool active = b == Booster.Swap && _swapMode;
            var bg = active ? Theme.Gold : unlocked ? Theme.Panel : Theme.Neutral;
            var btn = Ui.Button(_boosterRow, "", () => OnBoosterTap(b), bg, Theme.Ink, 140, 30);
            btn.name = "B_" + b;
            Ui.Size(btn.gameObject, BoosterW, 140, 0);
            var label = Ui.ButtonLabel(btn);
            var inner = Ui.VStack(btn.transform, 2, 6, TextAnchor.MiddleCenter);
            inner.Stretch(8, 8, 8, 14);
            var ic = Ui.Icon(inner, unlocked ? Art.Icon(icon) : Art.Lock, 64, unlocked ? Theme.Ink : Theme.Muted);
            Ui.Size(ic.gameObject, 64, 64, 0);
            Ui.Label(inner, name, 34, unlocked ? Theme.Ink : Theme.Muted, TextAnchor.MiddleCenter, true, 40);
            label.text = "";
            if (!unlocked)
            {
                Ui.Label(inner, $"Bölüm {cfg.BoosterUnlockLevel[b]}'da", 24, Theme.Muted, TextAnchor.MiddleCenter, false, 28);
                return;
            }
            if (w.BoosterCount(b) > 0) Ui.Badge(btn.transform, w.BoosterCount(b).ToString(), Theme.Ok);
            else
            {
                // Hak bitti: fiyat net okunsun (dar rozette "●150" taşıp silik görünüyordu).
                var pb = Ui.Badge(btn.transform, $"● {cfg.BoosterPrice[b]}", Theme.Gold);
                pb.color = Theme.NavyDeep;
                Ui.Fit(pb, 0.6f);
                ((RectTransform)pb.transform.parent).sizeDelta = new Vector2(118, 52);
            }
            bool applicable = active || _boosters.IsApplicable(S, b, FirstOccupiedSlot()) || b == Booster.Swap && S.RemainingInQueue > 0;
            bool live = S.State == SessionState.Playing || S.State == SessionState.Failed && _swapMode;
            Ui.SetEnabled(btn, applicable && live);
            if (active) Fx.Pulse(btn.targetGraphic, Theme.Gold, Theme.Cream, 0.8f);
        }

        private int FirstOccupiedSlot()
        {
            for (int i = 0; i < GameSession.TraySlots; i++) if (S.Tray[i] != null) return i;
            return -1;
        }

        private void OnBoosterTap(Booster b)
        {
            StartTimer();
            var w = App.Meta.Wallet;
            if (!w.IsUnlocked(b) && w.BoosterCount(b) == 0)
            {
                App.Nav.Toast($"{BoosterName(b)} {App.Config.Economy.BoosterUnlockLevel[b]}. bölümde açılır.");
                return;
            }
            if (b == Booster.Swap)
            {
                if (_swapMode) { ExitSwapMode(); if (S.State == SessionState.Failed) FailFlow.Show(_run, this); return; }
                if (!IsPlaying) return;
                EnterSwapMode();
                return;
            }
            if (!IsPlaying) return;
            if (w.BoosterCount(b) == 0) { ConfirmBuyBooster(b, () => UseBooster(b, -1)); return; }
            UseBooster(b, -1);
        }

        /// <summary>Hak yokken güçlendiriciye dokunmak sessizce coin harcamasın: önce sor, coin yetmezse mağazaya yönlendir.</summary>
        private void ConfirmBuyBooster(Booster b, System.Action use)
        {
            int price = App.Config.Economy.BoosterPrice[b];
            var w = App.Meta.Wallet;
            if (w.Coins < price)
            {
                App.Nav.Toast(Loc.T($"{BoosterName(b)} hakkın bitti. Coin al, hemen kullan."), 2.2f);
                CoinPacks.Show(App, price - w.Coins, Refresh);
                return;
            }
            App.Nav.Confirm(Loc.T($"{BoosterName(b)} hakkın bitti"), Loc.T($"● {price} coin ile kullanılsın mı? (Coinin: {w.Coins})"),
                Loc.T($"Kullan · ● {price}"), use, "Vazgeç", null);
        }

        private void EnterSwapMode()
        {
            _swapMode = true;
            Haptic.Tick();
            foreach (var s in _slots) s.SetSwapHighlight(true);
            Refresh();
        }

        private void ExitSwapMode()
        {
            _swapMode = false;
            foreach (var s in _slots) s.SetSwapHighlight(false);
            Refresh();
        }

        /// <summary>
        /// "Güçlü başla" (0.6.0, Burak 19.12): zor ve üstü bölümün hedef ekranında tek teklif kartı.
        /// Joker Paketi (Geri Al ×2 + Yama ×1, coin'le, tek tek almaktan ucuz) ve reklamla +1 Geri Al. Coin yetmezse
        /// coin paketleri açılır. Her biri bu ekranda bir kez alınır (çift dokunuşla iki kez coin gitmesin).
        /// </summary>
        private void StrongStartOffer(RectTransform card)
        {
            var app = App;
            var cfg = app.Config;
            var w = app.Meta.Wallet;
            if (!w.IsUnlocked(Booster.Undo)) return;   // güçlendiriciler henüz tanıtılmadıysa teklif yok
            bool stitch = w.IsUnlocked(Booster.SingleStitch);
            int full = 2 * cfg.Economy.BoosterPrice[Booster.Undo] + (stitch ? cfg.Economy.BoosterPrice[Booster.SingleStitch] : 0);
            int price = Mathf.Max(100, Mathf.RoundToInt(full * (100 - cfg.JokerDiscountPct) / 100f / 10f) * 10);
            string what = stitch ? Loc.T("Geri Al ×2 + Yama ×1") : Loc.T("Geri Al ×2");
            app.Analytics.Track("strong_start_shown", ("level", L.Id), ("tier", LevelData.TierName(L.Tier)), ("coins", w.Coins));

            var box = Ui.Card(card, 8, 20, Theme.WithAlpha(Theme.Gold, 0.16f));
            var head = Ui.Label(box, Loc.T("Güçlü başla!"), 40, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Fit(head, 0.6f);
            var bal = Ui.Label(box, Loc.T($"Bakiyen ● {Fmt.N(w.Coins)}"), 28, Theme.Muted, TextAnchor.MiddleCenter, true);

            Button joker = null;
            joker = Ui.Button(box, Loc.T($"Joker Paketi · {what} · ● {price}"), () =>
            {
                if (joker == null || !joker.interactable) return;
                if (!w.TrySpend(price))
                {
                    app.Analytics.Track("strong_start_short", ("level", L.Id), ("missing", price - w.Coins));
                    CoinPacks.Show(app, price - w.Coins, () => bal.text = Loc.T($"Bakiyen ● {Fmt.N(w.Coins)}"));
                    return;
                }
                w.AddBooster(Booster.Undo, 2);
                if (stitch) w.AddBooster(Booster.SingleStitch, 1);
                app.Save();
                Audio.Play("coin");
                app.Analytics.Track("strong_start_bought", ("level", L.Id), ("kind", "joker"), ("coins", price));
                joker.interactable = false;
                var t = joker.GetComponentInChildren<Text>();
                if (t != null) t.text = "✓ " + Loc.T("Joker Paketi eklendi");
                Fx.Pop(joker.transform, 1.12f);
                bal.text = Loc.T($"Bakiyen ● {Fmt.N(w.Coins)}");
                BuildBoosters();
            }, Theme.Gold, Theme.Ink, 96, 30);
            var jt = joker.GetComponentInChildren<Text>();
            if (jt != null) Ui.Fit(jt, 0.55f);
            if (cfg.JokerDiscountPct > 0)
                Ui.Label(box, Loc.T($"Tek tek almaktan %{cfg.JokerDiscountPct} ucuz"), 26, Theme.Primary, TextAnchor.MiddleCenter, true);

            if (app.RewardedOffer(RvPlacement.PreBoost))
            {
                Button ad = null;
                ad = Ui.Button(box, "▶ " + Loc.T("Reklam izle · +1 Geri Al"), () =>
                {
                    if (ad == null || !ad.interactable) return;
                    app.ShowRewarded(RvPlacement.PreBoost, () =>
                    {
                        w.AddBooster(Booster.Undo, 1);
                        app.Save();
                        Audio.Play("coin");
                        if (ad != null)
                        {
                            ad.interactable = false;
                            var t = ad.GetComponentInChildren<Text>();
                            if (t != null) t.text = "✓ " + Loc.T("+1 Geri Al eklendi");
                        }
                        BuildBoosters();
                    });
                }, Theme.Neutral, Theme.Ink, 88, 30);
                var at = ad.GetComponentInChildren<Text>();
                if (at != null) Ui.Fit(at, 0.6f);
            }
        }

        public static string BoosterName(Booster b) => b == Booster.Undo ? "Geri Al" : b == Booster.Swap ? "Değiştir" : "Yama";

        /// <summary>Kayıp kartından kurtarma: güçlendirici uygulanır, oyun kaldığı yerden sürer.</summary>
        public void Rescue(Booster b)
        {
            if (b == Booster.Swap) { EnterSwapMode(); App.Nav.Toast("Değiştirmek istediğin parçaya dokun."); return; }
            UseBooster(b, -1);
        }

        private void UseBooster(Booster b, int slot)
        {
            var w = App.Meta.Wallet;
            bool fromStock = w.BoosterCount(b) > 0;
            var res = _boosters.Use(S, b, slot);
            switch (res)
            {
                case BoosterUseResult.Applied:
                    _run.BoostersUsed.Add(b.ToString());
                    App.Analytics.Track("booster_used", ("type", b.ToString()), ("level", L.Id), ("source", fromStock ? "free" : "coin"));
                    App.Save();
                    Audio.Play(b == Booster.Undo ? "rotate" : "unlock");
                    Haptic.Medium();
                    if (b == Booster.SingleStitch) App.Delay(0.05f, () => { foreach (var s in _slots) if (s.Slot >= GameSession.TraySlots) s.PopIn(); });
                    break;
                case BoosterUseResult.NotEnoughCoins:
                    CoinPacks.Show(App, App.Config.Economy.BoosterPrice[b] - w.Coins, Refresh);
                    break;
                case BoosterUseResult.NotApplicable:
                    App.Nav.Toast(b == Booster.Undo ? "Geri alınacak yerleşim yok." : "Şu an kullanılamaz.");
                    break;
            }
            Refresh();
        }

        // -----------------------------------------------------------------
        // Durum
        // -----------------------------------------------------------------

        public void Refresh()
        {
            if (_board == null) return;
            // Su Yolu: SuYoluMoves hamle boyunca sıradaki doğru yer tahtada parlar (desen zaten görünürken "aydınlatma" hiçbir şey
            // yapmıyordu; 31. bölümden önce ve Sakin tarzda taş işe yaramıyordu).
            if (S.LightMoves > 0 && S.State == SessionState.Playing)
            {
                var mv = HintPolicy.NextMove(L, S);
                _ghost.Clear();
                _guideSlot = -1;
                if (mv != null && S.Tray[mv.Slot] != null) { _ghostColor = S.Tray[mv.Slot].Color; foreach (var c in mv.Cells) _ghost.Add(c); _guideSlot = mv.Slot; }
                else if (!_suNoPath && HintPolicy.RewindUntilSolvable(L, S) > 0)
                {
                    // Rehber sürerken oyuncu yoldan çıktıysa: yanlış parça geri alınır, yol yeniden gösterilir
                    _suNoPath = true;
                    mv = HintPolicy.NextMove(L, S);
                    if (mv != null && S.Tray[mv.Slot] != null) { _ghostColor = S.Tray[mv.Slot].Color; foreach (var c in mv.Cells) _ghost.Add(c); _guideSlot = mv.Slot; }
                    if (OnceOf("su_toast", 2)) App.Nav.Toast(Loc.T("Su Yolu: parlayan parçayı parlayan yere koy"), 2.6f);
                }
                _suGuide = true;
            }
            else if (_rescue != null && S.State == SessionState.Playing)
            {
                // Nine yol gösteriyor: plandaki sıradaki hamle (Su Yolu ile aynı görünüm: altın hedef + parlayan parça)
                var mv = RescueMove();
                _ghost.Clear();
                _guideSlot = -1;
                if (mv != null && S.Tray[mv.Slot] != null) { _ghostColor = S.Tray[mv.Slot].Color; foreach (var c in mv.Cells) _ghost.Add(c); _guideSlot = mv.Slot; }
                _suGuide = _guideSlot >= 0;
            }
            else if (_suGuide) { _suGuide = false; _guideSlot = -1; _ghost.Clear(); }
            RefreshBoard();
            foreach (var s in _slots) s.Render();
            // Su Yolu: yalnız yer değil, oraya konacak parça da tezgâhta altın çerçeveyle yanıp söner
            if (!_swapMode) foreach (var s in _slots) s.SetGuide(_suGuide && s.Slot == _guideSlot);
            DrawGuide();
            int left = S.RemainingPieces;
            _remaining.text = Loc.T(left == 0 ? "Parça kalmadı" : $"Kalan {left} parça");
            float pct = (float)S.PatternPercent;
            _bar(pct);
            _percent.text = Loc.Pct(Mathf.RoundToInt(pct * 100));
            Audio.Layer(pct);
            _bonusRow.gameObject.SetActive(S.Tray[GameSession.TraySlots] != null || S.Tray[GameSession.TraySlots + 1] != null);
            BuildBoosters();
            BuildPowers();
            SyncMoths(true);
            UpdateTutorialHint();
            TightCheck();
        }

        /// <summary>Serbest Dokuma bitti: yıldız, puan, sıralama yok. Küçük ilmek ödülü (günde sınırlı) ve "bir tane daha".</summary>
        /// <summary>Kış Deseni kazanıldı: nar tanesi (gün başına bir kez) ve etkinlik ekranına dönüş.</summary>
        private void EventWin()
        {
            int got = App.Meta.CompleteEventPattern(_run);
            App.Save();
            var p = App.Profile;
            App.Analytics.Track("event_pattern_win", ("event", App.Config.Event.Id), ("day", _run.EventDay + 1), ("tokens", got), ("total", p.EventTokens));
            var (next, left) = NarEvent.Next(App.Config.Event, p);
            string body = (got > 0 ? Loc.T($"+{got} nar tanesi") : Loc.T("Bu deseni zaten dokumuştun; tanesini almıştın."))
                + "\n" + (next >= 0 ? Loc.T($"Sıradaki ödüle {left} nar tanesi") : Loc.T("Bütün bereket yolu tamam!"));
            App.Nav.Choice("Kış Deseni tamam!", body, new (string, System.Action)[]
            {
                ("Nar Bereketi", () => App.Nav.Show(new NarEventScreen())),
                ("Ana ekran", () => App.GoHome()),
            });
        }

        private void FreeWin()
        {
            string today = App.Clock.LocalDate().ToString("yyyy-MM-dd");
            int got = FreeWeave.OnWin(App.Profile, today);
            int left = FreeWeave.LeftToday(App.Profile, today);
            App.Save();
            App.Analytics.Track("free_weave_win", ("pattern", L.Id), ("ilmek", got), ("total", App.Profile.FreeWeaveTotal), ("level", App.Profile.CurrentLevel));
            string body = got > 0
                ? Loc.T("+1 ilmek") + " · " + (left > 0 ? Loc.T($"Bugün {left} ilmek daha kazanabilirsin.") : Loc.T("Bugünün ilmeklerini topladın."))
                : Loc.T("Bugünün ilmeklerini topladın. Dokumaya istediğin kadar devam edebilirsin.");
            App.Nav.Choice("Kilim tamamlandı!", body, new (string, System.Action)[]
            {
                ("Bir tane daha", () => App.StartFreeWeave()),
                ("Ana ekran", () => App.GoHome()),
            });
        }

        private bool _tightWarned;
        private bool _suGuide;
        private readonly List<GameObject> _guideFx = new List<GameObject>();

        /// <summary>
        /// Su Yolu hedefi: hedef hücreler altın renkte yanıp söner ve parçadan hedefe altın bir çizgi iner ("mat bir ton"
        /// fark edilmiyordu). Hayalet hücrelerden bağımsız bir katmandır: oyuncu parçayı sürüklerken de hedef görünür kalır.
        /// </summary>
        private void DrawGuide()
        {
            foreach (var go in _guideFx) if (go != null) UnityEngine.Object.Destroy(go);
            _guideFx.Clear();
            if (!_suGuide || _guideSlot < 0 || _ghost.Count == 0 || _board == null || S.State != SessionState.Playing) return;
            float cell = _pitch - CellGap;
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var c in _ghost)
            {
                var box = Ui.Box(_board, "Guide", Theme.WithAlpha(Theme.Gold, 0.9f));
                if (Art.WeaveFlat != null) { box.sprite = Art.WeaveFlat; box.type = Image.Type.Simple; }
                box.raycastTarget = false;
                var rt = (RectTransform)box.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(cell, cell);
                rt.anchoredPosition = new Vector2(BoardPad + c.Col * _pitch + cell / 2, -(BoardPad + c.Row * _pitch + cell / 2));
                var o = box.gameObject.AddComponent<Outline>();
                o.effectColor = Color.white; o.effectDistance = new Vector2(4, -4);
                Fx.Pulse(box, Theme.WithAlpha(Theme.Gold, 0.35f), Theme.WithAlpha(Theme.Gold, 0.95f), 0.9f);
                _guideFx.Add(box.gameObject);
                sum += rt.position; n++;
            }
            // Ok/çizgi kaldırıldı (12.12, Burak): parlayan parça ve parlayan yer yeterli.
        }
        private int _guideSlot = -1;
        private bool _suNoPath;

        /// <summary>
        /// İlk kayıpta bir kez: Sakin mod teklifi. Kabul edilirse kayıp bağışlanır (son hamle geri alınır) ve bundan sonra
        /// süre olmaz, tıkanma hep geri alınır. Reddedilirse normal kayıp kartı açılır.
        /// </summary>
        private bool CalmOffer()
        {
            var p = App.Profile;
            if (_run.IsDaily || p.CalmOffered || p.EasyMode || p.MasterMode) return false;
            p.CalmOffered = true;
            App.Save();
            App.Analytics.Track("calm_offer", ("level", L.Id));
            App.Nav.Choice("Sakin oynamak ister misin?",
                "Sakin modda süre olmaz, tezgâh tıkanınca son ilmek kendiliğinden sökülür ve ipucu hep tahtada kalır. Ayarlar'dan istediğin zaman kapatabilirsin.",
                new (string, System.Action)[]
                {
                    ("Sakin oyna", () =>
                    {
                        App.SetPlayStyle(PlayStyle.Calm, "calm_offer");
                        App.Analytics.Track("calm_accept", ("level", L.Id));
                        S.AutoUndoOnStuck = true;
                        _timerOn = false;
                        if (_timerBg != null) _timerBg.gameObject.SetActive(false);
                        if (!S.ForgiveFail()) FailFlow.Show(_run, this); else Resume();
                    }),
                    ("Böyle devam edeyim", () => { App.Analytics.Track("calm_decline", ("level", L.Id)); FailFlow.Show(_run, this); }),
                });
            return true;
        }

        /// <summary>
        /// Tıkanma sürpriz olmasın: şu an hiçbir yere sığmayan parçalar soluk görünür; sığan parça bire düşünce bölümde bir kez
        /// kısa bir not çıkar. Ceza yok, yalnızca bilgi.
        /// </summary>
        private void TightCheck()
        {
            bool playing = S.State == SessionState.Playing && !_ending;
            foreach (var s in _slots)
            {
                var p = PieceAt(s.Slot);
                s.SetDim(playing && p != null && !S.Board.FitsAnyRotation(p.Shape));
            }
            if (!playing || _tightWarned || L.Id <= 3) return;
            var (fit, total) = S.TrayFit();
            if (total < 2 || fit != 1) return;
            _tightWarned = true;
            App.Nav.Toast(Loc.T("Yer daralıyor: soluk parçalar şu an sığmıyor."), 2.6f);
            App.Analytics.Track("tight_warning", ("level", L.Id), ("pieces_left", S.RemainingPieces));
        }

        private void OnState(SessionState st)
        {
            if (st == SessionState.Won)
            {
                _ending = true;
                if (_swapMode) ExitSwapMode();
                Audio.Stinger(S.Stars >= 3 ? "win3" : "win1", 4.2f);
                { bool three = S.Stars >= 3; App.DelayGlobal(2.2f, () => NineVoice.Say(three ? "stars3" : "win")); }   // kutlama ezgisinin ardından
                Haptic.Success();
                NineReact(S.Stars >= 3 ? "harika" : "aferin", true);
                Refresh();
                // 9.3 son parça oturunca dokuma dalgası + konfeti, sonra Kazandın
                WeaveAnim();
                App.Delay(1.5f, () =>
                {
                    if (_run.IsFree) { FreeWin(); return; }
                    if (_run.EventDay >= 0) { EventWin(); return; }
                    var report = App.Meta.CompleteWin(_run);
                    App.Profile.CoachSeen.Remove(GuidePaidKey);
                    App.Save();   // ödül tek işlemde kalıcı (UAT WIN-08)
                    if (report.RaceFlag) App.Backend.RaceFlag(L.Id, _run.Attempt);
                    App.Score.SubmitWin(_run, report.Stars);
                    App.TrackLevelEnd(_run, "win");
                    // Huni: ilk kez geçilen kilometre taşı bölümleri ayrı olay adıyla (Firebase'de huni tek tıkla kurulsun)
                    if (!report.IsReplay && !_run.IsDaily && System.Array.IndexOf(FunnelLevels, L.Id) >= 0) App.Analytics.Track("reach_l" + L.Id);
                    App.Analytics.Track("level_win", ("level", L.Id), ("stars", report.Stars), ("motif_pct", Mathf.RoundToInt((float)report.PatternPercent * 100)),
                        ("duration_s", report.DurationSeconds), ("attempts", _run.Attempt), ("boosters_used", _run.BoostersUsed.Count),
                        ("moths_caught", report.MothsCaught), ("cells_eaten", report.CellsEaten), ("bereket_coins", report.BereketCoins));
                    if (!_run.IsDaily && L.Id == App.Config.TutorialLastLevel && _run.Attempt >= 1 && !App.Profile.TutorialTracked)
                    {
                        App.Profile.TutorialTracked = true;   // eğitim bölümlerinin sonuncusu ilk kez kazanıldı
                        App.Analytics.Track("tutorial_complete", ("level", L.Id), ("duration_s", report.DurationSeconds));
                        App.Save();
                    }
                    if (_run.IsDaily) App.Analytics.Track("daily_pattern", ("date", App.Meta.Daily.Today), ("stars", report.Stars));
                    App.Nav.Show(new WinScreen(_run, report));
                });
            }
            else if (st == SessionState.Failed)
            {
                if (_swapMode) ExitSwapMode();
                Refresh();
                Audio.Stinger("fail", 3.2f);
                App.DelayGlobal(1.6f, () => NineVoice.Say("stuck"));
                Haptic.Light();
                Fx.Shake(_board, 6, 0.3f);     // sert sarsıntı "ceza" gibi hissettiriyordu
                App.Analytics.Track("level_fail", ("level", L.Id), ("attempt", _run.Attempt), ("pieces_left", S.RemainingPieces),
                    ("cells_left", S.Board.PlayableCells - S.Board.FilledCount));
                App.Delay(0.6f, () =>
                {
                    if (S.State != SessionState.Failed || App.Nav.Current != this) return;
                    if (CalmOffer()) return;
                    FailFlow.Show(_run, this);
                }); // 600 ms tahta görünür
            }
            else if (st == SessionState.Playing)
            {
                Refresh();
            }
        }

        private void WeaveAnim()
        {
            int n = L.Size;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!L.IsPlayable(r, c)) continue;
                    var img = _cells[r, c];
                    float d = 0.045f * (r + c);
                    Fx.Pop(img.transform, 1.14f, 0.34f, d);
                    var col = img.color;
                    Fx.Tint(img, Color.Lerp(col, Color.white, 0.6f), col, 0.5f, Ease.OutQuad, d);
                }
            App.Delay(0.045f * 2 * n, () =>
            {
                Fx.Confetti(App.Nav.Overlay, new Vector2(0, -100), 70);
                Fx.Headline(_board, new Vector2(0, 40), "Kilim tamamlandı!", Theme.Primary, 92);
            });
        }

        /// <summary>Devam alındıktan sonra oyuna dönüş.</summary>
        public void Resume()
        {
            _ending = false;
            Refresh();
        }

        /// <summary>
        /// Tezgâhı sıfırla: parçalar ve tahta başa döner, desen ve düzen aynı kalır; bölüm ilerlemesi silinmez.
        /// İlk 3 yerleştirmede (ve canın zaten gitmediği bölümlerde) bedava; sonrası 1 can.
        /// </summary>
        private void ResetBoard(bool confirm)
        {
            if (_ending || S.State == SessionState.Won) return;
            var app = App;
            if (S.PlacementCount == 0 && S.State == SessionState.Playing) { app.Nav.Toast(Loc.T("Tezgâh zaten boş.")); return; }
            bool free = app.Meta.ResetIsFree(_run);
            void Do()
            {
                app.Analytics.Track("board_reset", ("level", L.Id), ("free", free), ("placements", S.PlacementCount), ("daily", _run.IsDaily));
                if (free && Assisted) app.Meta.Struggle(L.Id, StruggleReason.Restart);   // ücretlide GiveUp sayar
                if (!free)
                {
                    app.GiveUp(_run, "restart");
                    app.Save();
                    if (!app.Meta.Lives.CanPlay) { app.StartLevel(L.Id); return; }   // can kalmadı: can penceresi
                }
                var run = app.Meta.ResetBoard(_run, !free);
                app.Save();
                app.Nav.Show(new GameScreen(run, true));
            }
            if (!confirm) { Do(); return; }
            app.Nav.Choice("Tezgâhı sıfırla?", free
                ? Loc.T("Parçalar başa döner, desen aynı kalır. Can gitmez.")
                : Loc.T($"Parçalar başa döner, desen aynı kalır. 1 can gider (kalan {System.Math.Max(0, app.Meta.Lives.Count)} olur)."),
                new (string, System.Action)[] { (free ? "Sıfırla" : "Sıfırla · ♥ 1 can", Do), ("Vazgeç", null) });
        }

        private void Pause()
        {
            if (_ending) return;
            bool quitFree = App.Meta.QuitIsFree(_run);
            string note = _run.IsFree ? "Serbest dokumada süre ve kayıp yok; istediğin zaman bırakabilirsin."
                : _run.IsDaily ? "Günün deseni kaydedilmez, istediğin zaman yeniden başlayabilirsin."
                : quitFree ? (App.Meta.Lives.Unlimited ? null : "Şimdi çıkarsan can gitmez.")
                : "Şimdi çıkarsan ya da sıfırlarsan 1 can gider.";
            App.Nav.Choice("Duraklatıldı", note, new (string, System.Action)[]
            {
                ("Devam", null),
                // Ücretliyse sıfırlama da sorulur (eskiden menüden tek dokunuşla can gidiyordu)
                (App.Meta.ResetIsFree(_run) ? "Tezgâhı sıfırla" : "Tezgâhı sıfırla · ♥ 1 can", () => ResetBoard(!App.Meta.ResetIsFree(_run))),
                // Çıkış: harita ve ana menü aynı kural (App.QuitLevel) — can gidecekse önce sorulur, ilk 3 hamle bedava
                ("Bölüm haritası", () => App.QuitLevel(_run, false)),
                ("Ana menü", () => App.QuitLevel(_run, true)),
            });
        }

        // -----------------------------------------------------------------
        // Öğretici (Spec 3 8.4): Bölüm 1 ilk hamle zorunlu; 2: desen; 4: döndürme. Güçlendirici ve zorluk açılışları.
        // -----------------------------------------------------------------

        private bool FirstMoveForced => !_run.IsDaily && L.Id == 1 && L.Tutorial && S.PlacementCount == 0 && L.Solution.Count > 0;

        /// <summary>Rehberli bölümler (1–5): yanlış renge koymak engellenir ve nedeni anlatılır; oyuncu takılırsa yol gösterilir.</summary>
        private bool Guided => !_run.IsDaily && L.Id <= GuidedUntil;
        private const int GuidedUntil = 5;
        private float _idle;
        private bool _guideShowing;

        private static string ColorName(string code)
        {
            switch (code)
            {
                case "K": return "kırmızı";
                case "L": return "turkuaz";
                case "S": return "safran sarısı";
                case "Z": return "zeytin yeşili";
                case "M": return "mürdüm";
                default: return "aynı renkli";
            }
        }

        /// <summary>Parça bu konumda desenle tam eşleşiyor mu (her karesi kendi renginin izine).</summary>
        private bool FullyMatches(TrayPiece piece, Cell anchor)
        {
            if (piece == null || piece.IsSingleStitch) return true;
            foreach (var c in piece.Shape.Cells)
            {
                var at = anchor.Offset(c);
                if (at.Row < 0 || at.Col < 0 || at.Row >= L.Size || at.Col >= L.Size) return false;
                if (!L.Matches(at.Row, at.Col, piece.Color)) return false;
            }
            return true;
        }

        private bool FullyMatches(Shape shape, string color, Cell anchor)
        {
            foreach (var c in shape.Cells)
            {
                var at = anchor.Offset(c);
                if (at.Row < 0 || at.Col < 0 || at.Row >= L.Size || at.Col >= L.Size) return false;
                if (!L.Matches(at.Row, at.Col, color)) return false;
            }
            return true;
        }

        /// <summary>Parçanın (herhangi bir dönüşüyle) renge tam oturacağı boş bir yer var mı.</summary>
        private bool FindFullMatch(TrayPiece piece, out Shape shape, out Cell anchor)
        {
            shape = null; anchor = default;
            if (piece == null || piece.IsSingleStitch) return false;
            foreach (var sh in piece.Shape.DistinctRotations())
                for (int r = 0; r < L.Size; r++)
                    for (int c = 0; c < L.Size; c++)
                    {
                        var a = new Cell(r, c);
                        if (S.Board.CanPlace(sh, a) && FullyMatches(sh, piece.Color, a)) { shape = sh; anchor = a; return true; }
                    }
            return false;
        }

        private bool TutorialAllowsMove(int slot, Cell anchor)
        {
            // İlk hamle dahil: aynı renkli ize tam oturan HER yerleşim kabul (gösterilen yer tek doğru değil).
            // Tahtada bu parçaya tam uyan yer kalmadıysa kilitleme: serbest bırak (yoksa oyuncu çıkmaza düşer).
            if (!Guided) return true;
            var piece = S.Tray[slot];
            if (FullyMatches(piece, anchor)) return true;
            return !FindFullMatch(piece, out _, out _);
        }

        /// <summary>Yanlış bırakmada neden olduğunu söyle ve doğru yeri göster.</summary>
        private void ExplainWrong(int slot, Cell anchor)
        {
            var piece = S.Tray[slot];
            if (piece == null) return;
            App.Nav.Toast(Loc.T($"Bu parça {ColorName(piece.Color)}. Onu {ColorName(piece.Color)} izlerin üstüne koy; parlayan yeri dene."), 2.6f);
            ShowGuide(preferSlot: slot);
        }

        /// <summary>Rehberli bölümde oyuncu 5 sn (2. bölümden sonra 8 sn) bir şey yapmazsa sıradaki doğru hamle parlar.</summary>
        private void GuideTick()
        {
            if (!Guided || _rescue != null || _guideShowing || !IsPlaying || Coach.Active) { _idle = 0; return; }
            _idle += Tm.Dt;
            if (_idle >= (L.Id <= 2 ? 5f : 8f)) { _idle = 0; ShowGuide(-1); }
        }

        private void ShowGuide(int preferSlot)
        {
            // Tezgâhtaki bir parçanın çözümdeki yeri hâlâ boşsa onu göster; yoksa tam eşleşen herhangi bir yer bul.
            int slot = -1; Shape shape = null; Cell at = default;
            for (int pass = 0; pass < 2 && slot < 0; pass++)
                for (int i = 0; i < GameSession.TraySlots && slot < 0; i++)
                {
                    if (pass == 0 && preferSlot >= 0 && i != preferSlot) continue;
                    var p = S.Tray[i];
                    if (p == null) continue;
                    foreach (var st in L.Solution)
                    {
                        if (st.QueueIndex != p.QueueIndex) continue;
                        bool free = true;
                        foreach (var c in st.Cells) if (!S.Board.IsFree(c.Row, c.Col)) { free = false; break; }
                        if (!free) continue;
                        slot = i; shape = Shape.From(st.Cells); at = new Cell(MinRow(st.Cells), MinCol(st.Cells));
                        break;
                    }
                }
            if (slot < 0)
            {
                // Çözüm sırası bozulduysa: tam uyan herhangi bir yer; o da yoksa Geri Al öner.
                for (int i = 0; i < GameSession.TraySlots && slot < 0; i++)
                    if (FindFullMatch(S.Tray[i], out var sh, out var a)) { slot = i; shape = sh; at = a; }
                if (slot < 0)
                {
                    if (S.PlacementCount > 0) App.Nav.Toast("Parçalar kalan izlere tam oturmuyor. Geri Al ile son hamleyi geri alıp başka yere dene.", 3f);
                    return;
                }
            }
            _guideShowing = true;
            SetGhost(shape, at, S.Tray[slot].Color);
            _slots[slot].Spin();
            Juice.Squash(_slots[slot].transform, 0.12f, 0.4f);
            if (S.Tray[slot] != null && !S.Tray[slot].Shape.Equals(shape) && S.Tray[slot].Shape.DistinctRotations().Count > 1)
                App.Nav.Toast("İpucu: parçaya dokunup döndür, sonra parlayan yere sürükle.", 2.4f);
            App.Delay(2.6f, () => { if (Closed) return; _guideShowing = false; SetGhost(null, null, null); RefreshBoard(); });
        }

        private bool TutorialAllowsRotate() => !FirstMoveForced;

        private void UpdateTutorialHint()
        {
            if (_hintText == null) return;
            if (_swapMode) { _hintText.text = Loc.T("Değiştirmek istediğin parçaya dokun."); return; }
            if (FirstMoveForced)
            {
                var step = L.Solution[0];
                string colorName = L.Queue[step.QueueIndex].Color == "L" ? "Turkuaz" : "Bu";
                _hintText.text = Loc.T($"Nine: \"{colorName} parçayı aynı renkli izin üstüne koy.\"");
                SetGhostSilently(Shape.From(step.Cells), new Cell(MinRow(step.Cells), MinCol(step.Cells)), L.Queue[step.QueueIndex].Color);
            }
            else if (!_run.IsDaily && L.Id == 2 && S.PlacementCount < 2) _hintText.text = Loc.T("Rengi motifle eşleşen parça desen yıldızı kazandırır.");
            else if (!_run.IsDaily && L.Id == 3 && S.PlacementCount < 2) _hintText.text = Loc.T("Nine: \"Her parçayı kendi renginin izine koy. Takılırsan doğru yer parlar.\"");
            else if (!_run.IsDaily && L.Id == 4 && S.PlacementCount < 2) _hintText.text = Loc.T("Nine: \"Büyük parçaları önce yerleştir, küçükleri sona sakla.\"");
            else if (!_run.IsDaily && L.Id == 5 && S.PlacementCount == 0) _hintText.text = Loc.T("Parçaya dokun: saat yönünde döner.");
            else if (_run.IsDaily) _hintText.text = Loc.T("Süre yok, kaybetmek yok.");
            else if (_hint != HintLevel.Full && S.PlacementCount == 0 && L.Id <= 30) _hintText.text = Loc.T("Desen kartına dokun: hedef deseni gör.");
            else _hintText.text = NineLineActive ? _nineLine : "";
        }

        private bool NineLineActive => !string.IsNullOrEmpty(_nineLine) && Time.unscaledTime < _nineUntil;

        /// <summary>Öğretici hayaleti bir kez çizer (Refresh döngüsüne girmeden).</summary>
        private void SetGhostSilently(Shape shape, Cell anchor, string color)
        {
            _ghost.Clear();
            _ghostColor = color;
            foreach (var c in shape.Cells) _ghost.Add(anchor.Offset(c));
            RefreshBoard();
            _ghost.Clear();
        }

        private static int MinRow(IReadOnlyList<Cell> cs) { int m = int.MaxValue; foreach (var c in cs) m = Mathf.Min(m, c.Row); return m; }
        private static int MinCol(IReadOnlyList<Cell> cs) { int m = int.MaxValue; foreach (var c in cs) m = Mathf.Min(m, c.Col); return m; }

        private void ShowIntroHints()
        {
            if (_run.IsDaily || _run.Attempt != 1) return;
            foreach (var kv in App.Config.Economy.BoosterUnlockLevel)
                if (kv.Value == L.Id)
                {
                    string what = kv.Key == Booster.Undo ? "Son yerleşimi geri alır. Tezgâh dolduğunda da kurtarır."
                        : kv.Key == Booster.Swap ? "Seçtiğin parçayı kuyruğun sonuna gönderir, yerine sıradaki gelir."
                        : "Yama: tek bir boş kareyi kapatır. Hiçbir parça sığmadığında kalan deliği yamala.";
                {
                    // Oyuncu bu güçlendiriciyi oda ödülüyle önceden almış ve tanımışsa (17.12) "Yeni" denmez, yalnız hediye söylenir
                    if (App.Meta.Wallet.BoosterCount(kv.Key) > App.Config.Economy.FreeBoostersOnUnlock)
                        App.Nav.Toast(Loc.T($"{BoosterName(kv.Key)} hediyesi: +{App.Config.Economy.FreeBoostersOnUnlock}"), 2.6f, 0.86f);   // 0.6.1: tanıtım kartının üstüne binmesin
                    else
                        NewThing($"Yeni: {BoosterName(kv.Key)}", App.Config.Economy.FreeBoostersOnUnlock > 0 ? $"{what}\n{App.Config.Economy.FreeBoostersOnUnlock} tane hediye!" : what, Art.Icon(kv.Key == Booster.Undo ? "undo" : kv.Key == Booster.Swap ? "swap" : "stitch"));
                }
                }
            if (_rank.Index > 0 && App.Profile.RankSeen < _rank.Index)
            {
                App.Profile.RankSeen = _rank.Index;
                App.Save();
                RankCeremony();
            }
            // İlk süreli bölüm (17.12): bir kez, açıkça söylenir. Süreyi zaten tanıyan eski oyuncuya (21+) gösterilmez.
            if (_timerOn && !Coach.Seen(App, "timer_intro"))
            {
                App.Profile.CoachSeen.Add("timer_intro");
                App.Save();
                if (App.Profile.MaxLevelReached <= App.Config.TimerSoftUntil + 1)
                    NewThing("Bu bölüm süreli!", $"Süre ilk dokunuşunda başlar. Süre içinde bitirirsen +{App.Config.TimeBonusCoins} coin bonus!\nYetişemezsen dert etme: {App.Config.TimerSoftUntil}. bölüme kadar süre dolunca bölüm kaybolmaz.", Art.Icon("clock") ?? Art.Icon("pattern"));
            }
            if (!App.Profile.EasyMode && !App.Profile.MasterMode && L.Id == HintPolicy.GlyphFrom)
                NewThing("Usta dokumacı", "Tahtada renkler soldu, motifler duruyor. Renkleri sağ üstteki desen kartından oku. Bu bölümde can harcanmaz!", Art.Icon("pattern"));
            if (S.Moths.Count > 0 && !Coach.Seen(App, "moth_intro"))
            {
                App.Profile.CoachSeen.Add("moth_intro");
                App.Save();
                NewThing("Güve geldi!", Loc.T($"Güvenin üstündeki sayı ve altındaki noktalar, kıpırdamasına kalan hamle.\nSayı bitince yanındaki desene uyan ilmeği söker; sökecek ilmek yoksa desene doğru yürür.\nÜstüne parça koyarak yakala!"), Art.Moth);
            }
            // Sürpriz Desen ve yeni parça biçimi: Nine bir cümleyle karşılar (B3)
            if (!_run.IsDaily && L.IsSurprise) App.Delay(0.9f, () => NineSay(SurpriseLine(), 7f));
            else if (!_run.IsDaily && L.Id > 25)
            {
                foreach (var q in L.Queue)
                {
                    string key = "shape_" + ShapeKey(q.Shape);
                    if (q.Shape.Count < 3 || Coach.Seen(App, key)) continue;
                    bool basic = IsBasicShape(q.Shape);
                    App.Profile.CoachSeen.Add(key);
                    if (basic) continue;
                    App.Save();
                    // Toplamda ilk 3 kez söyler; sonrası dırdır olur (yeni biçimler artık sık)
                    if (OnceOf("shape_line", 3)) App.Delay(0.9f, () => NineSay(Loc.T("Bu desende yeni biçimli bir parça var. Dokunup döndür, yerini bul!"), 6f));
                    break;
                }
            }
            // Nine ilk 3 güveli bölümde tarzına göre anlatır (N2)
            if (S.Moths.Count > 0 && !_run.IsDaily)
                for (int k = 1; k <= 3; k++)
                {
                    string key = "moth_nine_" + k;
                    if (Coach.Seen(App, key)) continue;
                    App.Profile.CoachSeen.Add(key);
                    App.Save();
                    _mothNinePending = true;   // Tick'te, açık pencere kalmayınca söylenir
                    break;
                }
            if (S.PowersEnabled && L.Id == App.Config.MotifFromLevel && !Coach.Seen(App, "motif_intro"))
            {
                App.Profile.CoachSeen.Add("motif_intro");
                App.Save();
                NewThing("Motif taşları", "Art arda 5 tam eşleşme bir motif taşı kazandırır (bölümde en çok 2). Taşa dokununca gücü işler:\nKoçboynuzu düğümleri çözer, Nazarlık söküğü onarır, Su Yolu 2 hamle yol gösterir, Bereket coin kazandırır.", Art.Power(MotifPower.Kocboynuzu));
            }
            if (!App.Profile.EasyMode && !App.Profile.MasterMode && L.Id == HintPolicy.NoneFrom)
                NewThing("Ezbere dokuma", "Bundan sonra tahta boş. Desen kartına bak, deseni aklında tut ve doku!\n(Ayarlar › Sakin mod ipuçlarını geri getirir.)", Art.Icon("pattern"));
        }

        /// <summary>Rütbe töreni: tam ekran madalya, rütbe zinciri, konfeti; yeni mekanik bir cümleyle.</summary>
        private void RankCeremony()
        {
            var card = App.Nav.Modal();
            Ui.Label(card, "YENİ RÜTBE", 34, Theme.Gold, TextAnchor.MiddleCenter, true);
            var md = Ui.Icon(card, Art.Medallion ?? Art.Icon("pattern"), 220, Color.white);
            Ui.Size(md.gameObject, 220, 220, 0);
            Fx.PopIn(md.transform, 0.6f, 0.15f);
            Ui.Label(card, Loc.T(_rank.Name), 84, Theme.Primary, TextAnchor.MiddleCenter, true, 100);
            var chain = Ui.HStack(card, 10, 0, TextAnchor.MiddleCenter, 60);
            chain.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            foreach (var r in Mechanics.Ranks)
            {
                if (r.Index < _rank.Index - 1 || r.Index > _rank.Index + 1) continue;
                bool done = r.Index <= _rank.Index;
                var pill = Ui.Box(chain, "Rank", done ? (r.Index == _rank.Index ? Theme.Primary : Theme.Gold) : Theme.Locked, 0, 56);
                Ui.Size(pill.gameObject, 220, 56, 0);
                Ui.Round(pill, 1.2f);
                var t = Ui.Label(pill.transform, Loc.T(r.Name), 26, done ? Color.white : Theme.Muted, TextAnchor.MiddleCenter, true, 56);
                ((RectTransform)t.transform).Stretch();
            }
            Ui.Label(card, string.IsNullOrEmpty(_rank.Intro) ? "Desenler büyüyor; daha az ipucuyla doku." : _rank.Intro, 34, Theme.Muted);
            Ui.Button(card, "Dokumaya devam", () => App.Nav.Close(card), Theme.Primary, Theme.OnAccent, 120, 40);
            Audio.Stinger("win", 2.5f);
            Haptic.Success();
            Juice.Impact(1f, new Color(1f, 0.92f, 0.7f));
            Fx.Confetti(App.Nav.Overlay, Vector2.zero, 70, 1f);
        }

        private void NewThing(string title, string body, Sprite icon)
        {
            var card = App.Nav.Modal();
            var ic = Ui.Icon(card, icon, 150, Theme.Primary);
            Fx.PopIn(ic.transform, 0.45f, 0.1f);
            Ui.Label(card, title, 54, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(card, body, 36, Theme.Muted);
            Ui.Button(card, "Anladım", () => App.Nav.Close(card));
            Audio.Play("unlock");
        }
    }

    /// <summary>Tezgâh yuvası: dokun = döndür, sürükle = yerleştir (Spec 1 §2–§3).</summary>
    public sealed class TraySlotView : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private GameScreen _game;
        private int _slot;
        private float _size;
        private Image _bg;
        private RectTransform _content;
        private RectTransform _floating;
        private bool _dragging;
        private int _pointerId = int.MinValue;
        private TrayPiece _last;
        private float _tilt;

        public int Slot => _slot;

        public static TraySlotView Create(Transform parent, GameScreen game, int slot, float size)
        {
            var bg = Ui.Box(parent, $"Slot{slot}", Theme.WithAlpha(Theme.Sand, 0.85f), size, size);
            if (Art.WeaveFlat != null) { bg.sprite = Art.WeaveFlat; bg.type = Image.Type.Simple; }
            Ui.Soft(bg, 6);
            var v = bg.gameObject.AddComponent<TraySlotView>();
            v._game = game;
            v._slot = slot;
            v._size = size;
            v._bg = bg;
            v._content = Ui.Rect(bg.transform, "Piece");
            v._content.anchorMin = v._content.anchorMax = v._content.pivot = new Vector2(0.5f, 0.5f);
            return v;
        }

        public void Render()
        {
            Ui.Clear(_content);
            var p = _game.PieceAt(_slot);
            if (p == null || _dragging) { _last = p; return; }
            // Yerleşim yuvayı daralttıysa gerçek genişlik esas: parça asla yuvadan taşmaz.
            float w = ((RectTransform)transform).rect.width;
            float size = w > 1 ? Mathf.Min(_size, w) : _size;
            // Parça yuvanın ~%75'ini doldursun (küçük parçalar okunmuyordu)
            float cell = Mathf.Min((size - 24) / Mathf.Max(p.Shape.Width, p.Shape.Height), size / 2.5f);
            _renderedW = w;
            if (p.IsSingleStitch)
            {
                // Yama parçası: minik gri kare ne olduğu anlaşılmıyordu › daha büyük, yanında ne yapılacağını söyleyen etiket
                cell = Mathf.Min(size - 36, 76);
                PieceRenderer.Draw(_content, p.Shape, p.Color, cell, cell * 0.08f);
                var tip = Ui.Label(_content, Loc.T("Yama parçası: boş hücreye sürükle"), 24, Theme.Ink, TextAnchor.MiddleLeft, true);
                tip.raycastTarget = false;
                var trt = (RectTransform)tip.transform;
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
                trt.pivot = new Vector2(0, 0.5f);
                trt.sizeDelta = new Vector2(Mathf.Max(120, w / 2 - cell / 2 - 16), 80);
                trt.anchoredPosition = new Vector2(cell / 2 + 12, 0);
                var tle = tip.gameObject.GetComponent<LayoutElement>() ?? tip.gameObject.AddComponent<LayoutElement>();
                tle.ignoreLayout = true;
                Ui.Fit(tip, 0.6f);
            }
            else
            PieceRenderer.Draw(_content, p.Shape, p.Color, cell, cell * 0.08f);
            if (_last != null && !ReferenceEquals(_last, p)) PopIn(); // yeni gelen parça
            _last = p;
        }

        public void PopIn(float delay = 0) => Fx.PopIn(_content, 0.34f, delay);

        private float _renderedW = -1;

        // Yerleşim hesaplanmadan çizilen parça küçük kalıyordu: yuva genişliği değişince yeniden çiz.
        private void OnRectTransformDimensionsChange()
        {
            float w = ((RectTransform)transform).rect.width;
            if (_content != null && !_dragging && Mathf.Abs(w - _renderedW) > 4f) Render();
        }

        public void Spin()
        {
            _content.localRotation = Quaternion.Euler(0, 0, 90);
            Fx.To(_content, 0.22f, Ease.OutBack, k => _content.localRotation = Quaternion.Euler(0, 0, 90 * (1 - k)), null, 0, "spin");
        }

        /// <summary>Şu an tahtada hiçbir yere sığmayan parça soluk görünür (tıkanma sürpriz olmasın).</summary>
        public void SetDim(bool dim)
        {
            if (_content == null) return;
            var cg = _content.GetComponent<CanvasGroup>();
            if (cg == null) { if (!dim) return; cg = _content.gameObject.AddComponent<CanvasGroup>(); }
            cg.alpha = dim ? 0.42f : 1f;
            // Açık renkli parçada solukluk fark edilmiyordu: yuvanın köşesine küçük "sığmıyor" işareti
            if (dim && _noFit == null)
            {
                var badge = Ui.Box(transform, "NoFit", new Color(0.17f, 0.12f, 0.09f, 0.82f), 46, 46);
                badge.raycastTarget = false;
                Ui.Round(badge, 1f, Art.Pill);
                var brt = (RectTransform)badge.transform;
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1, 1);
                brt.anchoredPosition = new Vector2(-6, -6);
                brt.sizeDelta = new Vector2(46, 46);
                var le = badge.gameObject.GetComponent<LayoutElement>() ?? badge.gameObject.AddComponent<LayoutElement>();
                le.ignoreLayout = true;
                var x = Ui.Label(badge.transform, "✕", 28, Color.white, TextAnchor.MiddleCenter, true);
                x.raycastTarget = false;
                ((RectTransform)x.transform).Stretch(0, 0, 0, 2);
                _noFit = badge.gameObject;
            }
            if (_noFit != null) _noFit.SetActive(dim);
        }

        private GameObject _noFit;

        private bool _guide;

        /// <summary>Su Yolu rehberi: bu yuvadaki parça sıradaki doğru hamle; yuva altın renkte yanıp söner.</summary>
        public void SetGuide(bool on)
        {
            if (_bg == null || on == _guide) return;
            _guide = on;
            Fx.Kill(_bg);
            if (on) Fx.Pulse(_bg, Theme.WithAlpha(Theme.Sand, 0.85f), Theme.Gold, 0.7f);
            else _bg.color = Theme.WithAlpha(Theme.Sand, 0.85f);
        }

        public void SetSwapHighlight(bool on)
        {
            if (_bg == null) return;
            Fx.Kill(_bg);
            if (on && _slot < GameSession.TraySlots && _game.PieceAt(_slot) != null) Fx.Pulse(_bg, Theme.WithAlpha(Theme.Sand, 0.85f), Theme.WithAlpha(Theme.Gold, 0.9f), 0.8f);
            else _bg.color = Theme.WithAlpha(Theme.Sand, 0.85f);
        }

        /// <summary>QA: parçayı sürükleniyormuş gibi tahtadaki hedefe uçurur (tanıtım videosu).</summary>
        public void QaFly(Vector3 worldTarget, float dur, System.Action done)
        {
            var p = _game.PieceAt(_slot);
            if (p == null) { done?.Invoke(); return; }
            var overlay = App.I.Nav.Overlay;
            Vector2 ToLocal(Vector3 w)
            {
                var sp = RectTransformUtility.WorldToScreenPoint(App.I.UiCamera, w);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, sp, App.I.UiCamera, out var l);
                var size = overlay.rect.size;
                return new Vector2(l.x + size.x * overlay.pivot.x, l.y + size.y * overlay.pivot.y);
            }
            var from = ToLocal(transform.position);
            var to = ToLocal(worldTarget);
            var fl = Ui.Rect(overlay, "QaFly");
            fl.anchorMin = fl.anchorMax = new Vector2(0, 0);
            fl.pivot = new Vector2(0.5f, 0.5f);
            fl.anchoredPosition = from;
            float cell = _game.Pitch - GameScreen.CellGap;
            PieceRenderer.Draw(fl, p.Shape, p.Color, cell, GameScreen.CellGap, topLeftOrigin: false, lifted: true);
            _content.gameObject.SetActive(false);
            Fx.Scale(fl, 0.6f, 1.06f, 0.2f, Ease.OutBack);
            var lift = new Vector2(0, 120);
            Fx.To(fl, dur, Ease.OutCubic, k =>
            {
                if (fl == null) return;
                var a = Vector2.Lerp(from, to, k) + lift * Mathf.Sin(k * Mathf.PI) * 0.6f;
                fl.anchoredPosition = a;
                fl.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * Mathf.PI) * -6f);
            }, () =>
            {
                if (fl != null) Destroy(fl.gameObject);
                if (_content != null) _content.gameObject.SetActive(true);
                done?.Invoke();
            });
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_dragging) return;
            _game.OnSlotTap(_slot);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            var p = _game.PieceAt(_slot);
            if (p == null || !_game.IsPlaying || _game.SwapMode || _pointerId != int.MinValue) return; // ikinci parmak yok sayılır
            _pointerId = e.pointerId;
            _dragging = true;
            _game.StartTimer();
            Render();
            _floating = Ui.Rect(App.I.Nav.Overlay, "Dragging");
            _floating.anchorMin = _floating.anchorMax = new Vector2(0, 0);
            _floating.pivot = new Vector2(0.5f, 0);
            float cell = _game.Pitch - GameScreen.CellGap;
            PieceRenderer.Draw(_floating, p.Shape, p.Color, cell, GameScreen.CellGap, topLeftOrigin: true, lifted: true);
            Fx.Scale(_floating, 0.6f, 1.06f, 0.22f, Ease.OutBack);
            Haptic.Tick();
            Move(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!_dragging || e.pointerId != _pointerId) return;
            Move(e);
        }

        private void Move(PointerEventData e)
        {
            var p = _game.PieceAt(_slot);
            if (p == null || _floating == null) return;
            var overlay = App.I.Nav.Overlay;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, e.position, App.I.UiCamera, out var local);
            var size = overlay.rect.size;
            var target = new Vector2(local.x + size.x * overlay.pivot.x, local.y + size.y * overlay.pivot.y + GameScreen.DragLift);
            // Juice: hızla orantılı eğilme (parça "taşınıyor" hissi)
            float dx = _floating.anchoredPosition == Vector2.zero ? 0 : target.x - _floating.anchoredPosition.x;
            _tilt = Mathf.Lerp(_tilt, Mathf.Clamp(-dx * 0.35f, -14f, 14f), 0.35f);
            _floating.localRotation = Quaternion.Euler(0, 0, _tilt);
            _floating.anchoredPosition = target;
            var anchor = _game.AnchorFor(e.position, p.Shape);
            _game.SetGhost(p.Shape, anchor, p.Color);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!_dragging || e.pointerId != _pointerId) return;
            var p = _game.PieceAt(_slot);
            var anchor = p != null ? _game.AnchorFor(e.position, p.Shape) : null;
            EndDrag();
            bool placed = _game.OnDrop(_slot, anchor);
            _game.Refresh();
            if (!placed) PopIn();
        }

        /// <summary>Uygulama arka plana giderse parça tezgâha döner (Spec 1 §3).</summary>
        private void OnApplicationPause(bool paused) { if (paused && _dragging) { EndDrag(); _game.SetGhost(null, null, null); } }

        private void OnDisable() { if (_dragging) EndDrag(); }

        private void EndDrag()
        {
            _dragging = false;
            _pointerId = int.MinValue;
            if (_floating != null) Destroy(_floating.gameObject);
            _floating = null;
            _last = null; // geri dönüşte "yeni parça" zıplaması olmasın
            Render();
            _last = _game.PieceAt(_slot);
        }
    }

    public static class PieceRenderer
    {
        /// <summary>Şekli hücre kutularıyla çizer. topLeftOrigin=false: kök merkezine ortalar. lifted: sürüklenirken gölge.</summary>
        public static void Draw(RectTransform root, Shape shape, string color, float cell, float gap, bool topLeftOrigin = false, bool lifted = false)
        {
            float pitch = cell + gap;
            float w = shape.Width * pitch - gap, h = shape.Height * pitch - gap;
            root.sizeDelta = new Vector2(w, h);
            var baseColor = Theme.Motif(color);
            foreach (var c in shape.Cells)
            {
                var img = Ui.Box(root, "P", baseColor);
                if (Art.Weave != null) { img.sprite = Art.Weave; img.type = Image.Type.Simple; }
                Mats.ApplyShine(img);
                img.raycastTarget = false;
                var sh = img.gameObject.AddComponent<Shadow>();
                sh.effectColor = lifted ? new Color(0.1f, 0.05f, 0.02f, 0.32f) : new Color(0.1f, 0.05f, 0.02f, 0.18f);
                sh.effectDistance = lifted ? new Vector2(cell * 0.06f, -cell * 0.24f) : new Vector2(0, -cell * 0.05f);
                var rt = (RectTransform)img.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0, 1);
                rt.sizeDelta = new Vector2(cell, cell);
                rt.anchoredPosition = new Vector2(c.Col * pitch, -c.Row * pitch);
                var s = Art.Motif(color);
                if (s != null)
                {
                    var g = Ui.Icon(img.transform, s, 0, new Color(1, 1, 1, Theme.MarkAlpha(0.55f)));
                    ((RectTransform)g.transform).Stretch(cell * 0.28f, cell * 0.28f, cell * 0.28f, cell * 0.28f);
                }
            }
        }
    }
}
