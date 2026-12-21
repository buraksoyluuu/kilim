using System;
using System.Collections.Generic;

namespace Kilim.Core
{
    /// <summary>Bir bölüm denemesi: oturum + devam merdiveni + deneme bilgisi.</summary>
    public sealed class LevelRun
    {
        public LevelData Level { get; internal set; }
        public GameSession Session { get; internal set; }
        public ContinueLadder Ladder { get; internal set; }
        public int Attempt { get; internal set; }
        public bool IsDaily { get; internal set; }
        /// <summary>Serbest Dokuma: süre, can ve kayıp yok (günlük desenle aynı zen kuralları), küçük ilmek ödülü.</summary>
        public bool IsFree { get; internal set; }
        /// <summary>Kış Deseni (Nar Bereketi) günü; normal bölümde -1. Günlük desenle aynı zen kuralları.</summary>
        public int EventDay { get; internal set; } = -1;
        public bool IsTutorial { get; internal set; }
        public DateTime StartedUtc { get; internal set; }
        public readonly List<string> BoostersUsed = new List<string>();
        /// <summary>Bu denemede kullanılan ipucu (ücretli + ücretsiz): Usta Puanı "ipucusuz" bonusu için.</summary>
        public int HintsUsed;
        /// <summary>Uyarlanır yardım kademesi (0–3) bu deneme başında; hız görevi süresi (0 = yok).</summary>
        public int AssistLevel { get; internal set; }
        public int ChallengeSeconds { get; internal set; }
        /// <summary>Bölüm süreliydi ve süre doldu mu (ekran işaretler). Süre bonusu yalnız süre dolmadan bitirene.</summary>
        public bool Timed, TimeRanOut;
        public bool Completed { get; internal set; }
        public WinReport Report { get; internal set; }
    }

    public sealed class WinReport
    {
        public int Level;
        public int Stars;
        public double PatternPercent;
        /// <summary>Hız görevi tamamlandıysa verilen coin (Coins'e dahil).</summary>
        public int ChallengeCoins;
        /// <summary>Süreli bölümü süre dolmadan bitirme ödülü (Coins'e dahil).</summary>
        public int TimeCoins;
        public int Coins;
        /// <summary>Zor/zorlu bölüm bonusu (Coins'e dahil).</summary>
        public int TierBonusCoins;
        /// <summary>Bonuslardan önceki temel bölüm ödülü (yıldız + boss).</summary>
        public int BaseCoins;
        /// <summary>Tek bölüm üst sınırı yüzünden verilmeyen bonus (0 = kırpılmadı).</summary>
        public int CappedCoins;
        /// <summary>Bereket taşı bonusu (Coins'e dahil).</summary>
        public int BereketCoins;
        /// <summary>Altın ilmek ödülü (Sürpriz Desen) ve tutturulan altın ilmek sayısı.</summary>
        public int GoldCoins, GoldMatched;
        public int MothsCaught, CellsEaten;
        /// <summary>Kahvehane avantajı (Coins'e dahil) ve Değirmen bonus ilmeği (Ilmek'e dahil).</summary>
        /// <summary>Usta tarzı coin bonusu (Coins içinde).</summary>
        public int MasterCoins;
        public int PerkCoins, PerkIlmek;
        /// <summary>Kapadokya avantajı: peri bacaları coini, güvercinin getirdiği güçlendirici.</summary>
        public int KapCoins;
        public Booster? KapBooster;
        /// <summary>Kazançtan sonra sıradaki ilmek hedefi (null = yok).</summary>
        public SpendGoal Goal;
        public int Ilmek;
        public int Piggy;
        public bool RaceFlag;
        public int DailyCoins;
        /// <summary>Nar Bereketi: bu kazançla toplanan nar tanesi.</summary>
        public int EventTokens;
        public int PassLevelBefore, PassLevelAfter;
        public bool IsDaily;
        public bool CanDoubleCoins;
        /// <summary>Reklamla eklenen coin (tavanla sınırlı).</summary>
        public int DoubledExtra;
        public bool Doubled;
        public bool BoostersUnlockedNext;
        /// <summary>Daha önce kazanılmış bölümün tekrarı (ilerleme ilerlemez).</summary>
        public bool IsReplay;
        /// <summary>Önceki en iyi yıldız (tekrar oynamada "yeni rekor" için).</summary>
        public int PreviousBest;
        /// <summary>Sıradaki bölümde açılacak güçlendirici (yoksa null).</summary>
        public Booster? UnlocksNext;
        /// <summary>Bu kazançla ev görevi yapılabilir hale geldi.</summary>
        public bool TaskAffordable;
        public int DurationSeconds;
    }

    public enum PurchaseOutcome { Granted, AlreadyProcessed, Unknown }

    /// <summary>
    /// Meta akış: bölüm başlat/kazan/pes et, satın alma teslimi ve iadesi. Tüm kurallar burada, tüm yazmalar profilde;
    /// çağıran her işlemden sonra profili kaydeder. Kazanma ödülü yalnızca bir kez uygulanır (UAT WIN-08).
    /// </summary>
    public sealed class Meta
    {
        public PlayerProfile Profile { get; }
        public GameConfig Config { get; }
        public IClock Clock { get; }
        public AdPolicy Ads { get; }
        public StarterOffer Starter { get; }
        public DailyPattern Daily { get; }
        public WeeklyChest Weekly { get; }
        public Race Race { get; }
        public SeasonPass Pass { get; }
        public Lives Lives { get; }

        public Meta(PlayerProfile profile, GameConfig config, IClock clock)
        {
            Profile = profile;
            Config = config;
            Clock = clock;
            Decor.Migrate(profile);   // eski kayıt: seçili dekor stilleri sahiplenilir (ilerleme kaybolmaz)
            Lives = new Lives(profile, clock, config.Lives);
            Ads = new AdPolicy(config, clock);
            Starter = new StarterOffer(config, clock);
            Daily = new DailyPattern(config, clock);
            Weekly = new WeeklyChest(config, clock);
            Race = new Race(config, clock);
            Pass = new SeasonPass(clock);
            Pass.Roll(profile);
        }

        public Wallet Wallet => Profile.Wallet;

        /// <summary>
        /// Serbest Dokuma: bilinen kolay/normal bölümlerden biri, her seferinde farklı yön ve renk düzeniyle (Variant).
        /// Zen kuralları (tıkanınca son hamle geri alınır; can, süre, düğüm, güve yok). İlerleme ve deneme sayılmaz.
        /// </summary>
        /// <summary>Kış Deseni: zen kuralları (süre, can ve kayıp yok); ödülü nar tanesi.</summary>
        public LevelRun StartEventPattern(int day)
        {
            var level = NarEvent.Pattern(day);
            if (level == null) return null;
            var run = StartLevel(level, isDaily: true);
            run.EventDay = day;
            return run;
        }

        /// <summary>Kış Deseni kazanıldı: günlük desen ödülü verilmez, yalnızca nar tanesi (gün başına bir kez).</summary>
        public int CompleteEventPattern(LevelRun run)
        {
            if (run.Completed || run.EventDay < 0) return 0;
            run.Completed = true;
            return NarEvent.OnPatternWin(Config.Event, Profile, Clock.UtcNow, run.EventDay);
        }

        public LevelRun StartFree(LevelData level, int variant)
        {
            var run = StartLevel(variant > 0 ? level.Variant(variant) : level, isDaily: true);
            run.IsFree = true;
            return run;
        }

        /// <summary>Bölüm oturumu: zen/bağışlama kuralları, düğümler, motif güçleri ve güveler (StartLevel ve ResetBoard ortak).</summary>
        private GameSession NewSession(LevelData level, bool isDaily)
        {
            var session = new GameSession(level)
            {
                ZenMode = isDaily,
                // Usta tarzı: eğitim bölümleri dışında tıkanma bağışlanmaz (ne öğrenme dönemi ne 2 kayıp yardımı ne bölüm bağışı).
                AutoUndoOnStuck = !isDaily && (Profile.MasterMode ? level.Id <= Config.TutorialLastLevel
                    : level.Id <= Math.Min(Config.AutoUndoUntil, Config.Lives.FreeUntilLevel) || Profile.EasyMode || StuckAssist(level.Id)),   // 0.6.1: 12 → 5
                StuckForgive = isDaily || Profile.MasterMode ? 0 : Config.StuckForgive,   // ilk tıkanma kayıp değil: son hamle geri alınır
            };
            // Dengeli/Uzman: tahtayı rastgele doldurmak yetmez, desenin en az yarısı tutmalı (test geri bildirimi)
            if (!isDaily && !Profile.EasyMode && level.Id >= Config.WinMinPatternFrom && Config.WinMinPatternPct > 0)
                session.MinMatchToWin = Math.Min(level.Star3Cells, (int)Math.Ceiling(session.Board.PlayableCells * Config.WinMinPatternPct / 100.0));
            // Uyarlanır yardım: kademe 1 bir bağış fazla, kademe 2'den itibaren tıkanma hiç kayıp değil (sökülür, Nine gösterir)
            int assist = isDaily ? 0 : Assist.Level(Profile, Config, level.Id);
            if (assist >= 1) session.StuckForgive += 1;
            if (assist >= 2) session.AutoUndoOnStuck = true;
            // 40+ derinlik: düğümlü karolar (günlük desende yok; kolay mod düğümü 1'e indirir).
            if (!isDaily)
            {
                int knots = Mechanics.KnotCount(level);
                if (Profile.EasyMode) knots = Math.Min(knots, 1);
                session.Board.SetKnots(Mechanics.SelectKnots(level, knots));
                // Motif güçleri ve güve (kolay modda güve 1 ve daha seyrek).
                session.PowersEnabled = Config.MotifOn && level.Id >= Config.MotifFromLevel;
                session.MotifChain = Config.MotifChain;
                session.MotifMaxPerLevel = Config.MotifMaxPerLevel;
                session.SuYoluMoves = Config.SuYoluMoves;
                int moths = Moths.Count(level, Config);
                if (Profile.EasyMode) moths = Math.Min(moths, 1);
                session.MothAssist = Config.MothAssist;
                session.SetMoths(Moths.SelectStart(level, moths, session.Board.Knots), Config.MothEvery + (Profile.EasyMode ? 2 : 0));
            }
            return session;
        }

        /// <summary>Tezgâhı sıfırlamanın bedava olduğu hamle sayısı ("yanlış başladım" cezasız düzelsin).</summary>
        public const int FreeResetMoves = 3;

        /// <summary>
        /// Tezgâhı sıfırlamak can götürür mü: günlük/serbest, kaybın zaten bedava olduğu bölümler ve ilk
        /// <see cref="FreeResetMoves"/> yerleştirme bedava. Sonrası normal "yeniden başla" kuralı (1 can).
        /// </summary>
        /// <summary>
        /// Bölümden çıkış (haritaya, ana menüye ya da geri tuşuyla) tezgâhı sıfırlamayla AYNI kuralı izler (16.12):
        /// ilk <see cref="FreeResetMoves"/> yerleştirmeye kadar, öğrenme bölümlerinde, Sakin tarzda ve günlükte bedava.
        /// Bedavaysa ayrılan can geri verilir ve kayıp sayılmaz; değilse çağıran önce oyuncuya sorar, sonra GiveUp işler.
        /// </summary>
        public bool QuitIsFree(LevelRun run) => run.IsDaily || Lives.Unlimited || ResetIsFree(run);

        public bool ResetIsFree(LevelRun run) =>
            run.IsDaily || Profile.EasyMode || LossIsFree(run, false) || run.Session.PlacementCount <= FreeResetMoves;   // Sakin tarzda hep bedava

        /// <summary>
        /// Tezgâhı sıfırla: aynı bölüm, AYNI düzen (renk ve yön değişmez); parçalar ve tahta başa döner. Bölüm ilerlemesi
        /// silinmez. Bedavaysa can, deneme sayısı ve kayıp sayacı değişmez; değilse çağıran önce GiveUp ile kaybı işler,
        /// burada yeni deneme için can tutulur ve deneme sayısı artar. Devam merdiveni korunur (fiyat sıfırlanmaz).
        /// </summary>
        public LevelRun ResetBoard(LevelRun run, bool paid)
        {
            if (paid && !run.IsDaily)
            {
                Lives.TryConsume();
                Profile.Attempts[run.Level.Id] = Profile.AttemptsOf(run.Level.Id) + 1;
            }
            return new LevelRun
            {
                Level = run.Level,
                Session = NewSession(run.Level, run.IsDaily),
                Ladder = run.Ladder,
                Attempt = run.IsDaily ? 1 : Profile.AttemptsOf(run.Level.Id),
                IsDaily = run.IsDaily,
                IsFree = run.IsFree,
                EventDay = run.EventDay,
                IsTutorial = run.IsTutorial,
                StartedUtc = Clock.UtcNow,
            };
        }

        public LevelRun StartLevel(LevelData level, bool isDaily = false)
        {
            if (!isDaily)
            {
                Lives.TryConsume(); // can kontrolü uygulama katmanında (CanPlay); burada harcanır
                Profile.Attempts[level.Id] = Profile.AttemptsOf(level.Id) + 1;
                Wallet.UnlockBoostersUpTo(level.Id, Config.Economy);
                // Tekrar denemede ezber bozulsun: aynı bölüm, farklı yön ve renk düzeni (çözülebilirlik korunur).
                int attempt = Profile.AttemptsOf(level.Id);
                if (attempt > 1) level = level.Variant(attempt - 1);
            }
            var session = NewSession(level, isDaily);
            int target = isDaily ? 0 : LevelTimer.Seconds(level, session.Board.Knots.Count, Profile.EasyMode, Config.TimerMult);
            return new LevelRun
            {
                AssistLevel = isDaily ? 0 : Assist.Level(Profile, Config, level.Id),
                ChallengeSeconds = Assist.ChallengeSeconds(Profile, Config, target, isDaily),
                Level = level,
                Session = session,
                Ladder = new ContinueLadder(Config.Economy),
                Attempt = isDaily ? 1 : Profile.AttemptsOf(level.Id),
                IsDaily = isDaily,
                IsTutorial = !isDaily && level.Id <= Config.TutorialLastLevel,
                StartedUtc = Clock.UtcNow,
            };
        }

        /// <summary>Bölüm kazanıldı: coin, ilmek, kumbara, makara, bayrak, günlük, ilerleme. İkinci çağrı aynı raporu döner.</summary>
        public WinReport CompleteWin(LevelRun run)
        {
            if (run.Completed) return run.Report;
            if (run.Session.State != SessionState.Won) throw new InvalidOperationException("Bölüm kazanılmadı");
            int stars = run.Session.Stars;
            var r = new WinReport
            {
                Level = run.Level.Id,
                Stars = stars,
                PatternPercent = run.Session.PatternPercent,
                IsDaily = run.IsDaily,
                DurationSeconds = (int)(Clock.UtcNow - run.StartedUtc).TotalSeconds,
                PassLevelBefore = Pass.Level(Profile),
            };

            if (run.IsDaily)
            {
                r.DailyCoins = Daily.OnWin(Profile, stars);
                if (!run.IsFree) r.EventTokens = NarEvent.OnDailyWin(Config.Event, Profile, Clock.UtcNow);
            }
            else
            {
                r.IsReplay = run.Level.Id < Profile.CurrentLevel;
                Lives.Refund();
                r.PreviousBest = Wallet.BestStars(run.Level.Id);
                var (coins, ilmek, piggy) = Wallet.ApplyWin(run.Level.Id, stars, run.Level.Boss, Config.Economy, r.IsReplay);
                // Bonuslar temel ödüle TOPLANIR (zinciri çarpmaz): zorluk + Bereket + Uzman + Kahvehane yüzdeleri temelin üstüne eklenir.
                int baseCoins = coins;
                r.BaseCoins = baseCoins;
                int tierPct = Config.TierBonusPct(run.Level.Tier);
                int berPct = run.Session.BereketActive ? Math.Max(0, Config.MotifBereketPct) : 0;
                int masPct = Profile.MasterMode ? Math.Max(0, Config.MasterCoinBonusPct) : 0;
                int perkPct = Village.CoinBonusPct(Profile);
                r.TierBonusCoins = tierPct > 0 ? baseCoins * tierPct / 100 : 0;
                r.BereketCoins = berPct > 0 ? Math.Max(1, baseCoins * berPct / 100) : 0;
                r.MasterCoins = masPct > 0 ? Math.Max(1, baseCoins * masPct / 100) : 0;
                int perkCoins = perkPct > 0 ? Math.Max(1, baseCoins * perkPct / 100) : 0;
                int extras = r.TierBonusCoins + r.BereketCoins + r.MasterCoins + perkCoins;
                // Tek bölüm üst sınırı: fazlası bonuslardan orantılı kırpılır (temel ödüle dokunulmaz).
                int cap = Config.Economy.WinCoinCap;
                if (cap > 0 && baseCoins + extras > cap && extras > 0)
                {
                    int room = Math.Max(0, cap - baseCoins);
                    r.TierBonusCoins = r.TierBonusCoins * room / extras;
                    r.BereketCoins = r.BereketCoins * room / extras;
                    r.MasterCoins = r.MasterCoins * room / extras;
                    perkCoins = room - r.TierBonusCoins - r.BereketCoins - r.MasterCoins;
                    r.CappedCoins = extras - room;
                    extras = room;
                }
                if (extras > 0) Wallet.AddCoins(extras);
                coins += extras;
                // Usta teklifi için: üst üste ilk denemede 3 yıldız (tekrar oynamalar sayılmaz)
                if (!r.IsReplay) Profile.ThreeStarStreak = stars >= 3 && run.Attempt <= 1 ? Profile.ThreeStarStreak + 1 : 0;
                r.PerkCoins = perkCoins;
                if (!r.IsReplay) { int mill = Village.OnNewLevelWon(Profile); ilmek += mill; r.PerkIlmek = mill; }
                if (!r.IsReplay)
                {
                    var kap = Cappadocia.OnNewLevelWon(Profile, stars);
                    coins += kap.coins; r.KapCoins = kap.coins; r.KapBooster = kap.booster;
                }
                // Hız görevi: süre içinde bitirene ek coin
                if (run.ChallengeSeconds > 0 && r.DurationSeconds <= run.ChallengeSeconds && Config.ChallengeCoins > 0)
                {
                    Wallet.AddCoins(Config.ChallengeCoins); coins += Config.ChallengeCoins; r.ChallengeCoins = Config.ChallengeCoins;
                }
                // Süre bonusu: süreli bölümü süre dolmadan bitiren (tekrar oynamada yok)
                if (run.Timed && !run.TimeRanOut && !r.IsReplay && Config.TimeBonusCoins > 0)
                {
                    Wallet.AddCoins(Config.TimeBonusCoins); coins += Config.TimeBonusCoins; r.TimeCoins = Config.TimeBonusCoins;
                }
                Assist.OnWin(Profile, Config, run.Level.Id, run.Attempt, r.DurationSeconds,
                    LevelTimer.Seconds(run.Level, run.Session.Board.Knots.Count, Profile.EasyMode, Config.TimerMult), stars,
                    run.HintsUsed > 0 || run.BoostersUsed.Count > 0 || run.AssistLevel > 0, r.IsReplay);
                r.GoldMatched = run.Session.GoldMatched;
                if (!r.IsReplay && r.GoldMatched > 0 && Config.GoldCoin > 0)
                {
                    r.GoldCoins = r.GoldMatched * Config.GoldCoin;
                    Wallet.AddCoins(r.GoldCoins); coins += r.GoldCoins;
                }
                r.MothsCaught = run.Session.MothsCaught;
                r.CellsEaten = run.Session.CellsEaten;
                Profile.FailsByLevel.Remove(run.Level.Id);
                r.Coins = coins;
                r.Ilmek = ilmek;
                r.Piggy = piggy;
                r.RaceFlag = Race.OnLevelWon(Profile, run.Attempt);
                r.EventTokens = NarEvent.OnLevelWin(Config.Event, Profile, Clock.UtcNow, stars, r.IsReplay);
                Pass.OnLevelWon(Profile);
                Starter.OnLevelWon(Profile, run.Level.Id);
                Ads.OnLevelCompleted(Profile);
                r.CanDoubleCoins = run.Level.Id >= Config.WinDoubleFromLevel && Ads.CanShowRewarded(Profile, RvPlacement.WinDouble);
                if (run.Level.Id >= Profile.CurrentLevel)
                {
                    Profile.CurrentLevel = run.Level.Id + 1;
                    Profile.MaxLevelReached = Math.Max(Profile.MaxLevelReached, Profile.CurrentLevel);
                }
                Profile.ConsecutiveFails = 0;
                foreach (var kv in Config.Economy.BoosterUnlockLevel)
                    if (kv.Value == Profile.CurrentLevel && !r.IsReplay) { r.BoostersUnlockedNext = true; r.UnlocksNext = kv.Key; }
                var task = Home.NextTask(Profile);
                r.TaskAffordable = ilmek > 0 && task != null && Wallet.Ilmek >= Home.CostOf(task) && Wallet.Ilmek - ilmek < Home.CostOf(task);
                r.Goal = Goals.Next(Profile);
            }
            r.PassLevelAfter = Pass.Level(Profile);
            run.Completed = true;
            run.Report = r;
            return r;
        }

        /// <summary>Aynı bölümde eşik kadar kayıp → ücretsiz ipucu / kolay mod önerisi (bölüm başına bir kez).</summary>
        public bool ShouldOfferChurnHelp(int levelId) =>
            Config.ChurnOfferOn && !Profile.ChurnOffered.Contains(levelId)
            && (Profile.FailsByLevel.TryGetValue(levelId, out var f) && f >= Config.ChurnFailThreshold || Assist.ShouldOffer(Profile, Config, levelId));

        /// <summary>Zorlanma puanı ekler (kayıp, yeniden başlatma, tıkanma, bekleme, yarıda çıkma); yeni kademeyi döner.</summary>
        public int Struggle(int levelId, StruggleReason why) => Assist.Add(Profile, Config, levelId, why);

        /// <summary>Deseni atla (kademe 3): bölüm geçilmiş sayılır, yıldız/ödül yok.</summary>
        public bool SkipLevel(int levelId)
        {
            Profile.ChurnOffered.Add(levelId);
            return Assist.Skip(Profile, levelId);
        }

        /// <summary>Churn önerisi kabul: "hint" → 1 ücretsiz ipucu, "easy" → kolay mod açılır.</summary>
        public void AcceptChurnHelp(int levelId, string choice)
        {
            Profile.ChurnOffered.Add(levelId);
            if (choice == "hint") Profile.FreeHints++;
            else if (choice == "easy") PlayStyles.Set(Profile, PlayStyle.Calm);
        }

        /// <summary>Kazandın "coin ×2" (ödüllü reklam izlendi). Bölüm başına bir kez.</summary>
        public bool DoubleWinCoins(LevelRun run)
        {
            var r = run.Report;
            if (r == null || r.Doubled || !r.CanDoubleCoins) return false;
            r.Doubled = true;
            int extra = r.Coins * (Math.Max(2, Config.WinAdMult) - 1);   // 0.6.1: ×3 (dolu cüzdana ×2 kimseyi reklama çekmiyordu)
            if (Config.WinDoubleMax > 0) extra = Math.Min(extra, Config.WinDoubleMax);
            Wallet.AddCoins(extra);
            r.DoubledExtra = extra;
            // Ödüllü reklam sayımı reklamı gösteren katmanda (App.ShowRewarded) tek yerden yapılır.
            return true;
        }

        /// <summary>
        /// Pes et onaylandı. Ardışık 3. kayıpta bölüm başına bir kez ücretsiz 1 Geri Al hediye edilir (Spec 3 §1).
        /// Dönen değer: hediye verildi mi.
        /// </summary>
        /// <summary>
        /// Bu kayıp can götürmez mi? Öğrenme dönemi (FreeUntilLevel) ve mod geçiş bölümlerinde süre dolması (ya da
        /// restart_costs_life kapalıyken her kayıp) bedava; sınırsız can ve günün deseninde zaten can harcanmaz.
        /// Arayüz metinleri de bu tek kuralı kullanır (yazı ile davranış ayrışmasın).
        /// </summary>
        public bool LossIsFree(LevelRun run, bool timedOut)
        {
            if (run.IsDaily || Lives.Unlimited) return true;
            bool learning = run.Level.Id <= Config.Lives.FreeUntilLevel || run.Level.Id == HintPolicy.GlyphFrom || run.Level.Id == HintPolicy.NoneFrom;
            return learning && (timedOut || !Config.RestartCostsLife);
        }

        /// <summary>Aynı bölüm 2 kez kaybedilince o bölümde "tıkanınca son hamle geri alınır" yardımı açılır (oyuncu duvara toslamasın).</summary>
        public bool StuckAssist(int levelId) => Profile.FailsByLevel.TryGetValue(levelId, out var f) && f >= 2;

        public bool GiveUp(LevelRun run, bool timedOut = false, StruggleReason why = StruggleReason.Fail)
        {
            if (run.IsDaily) return false;
            Assist.Add(Profile, Config, run.Level.Id, why);
            if (!Lives.Unlimited && LossIsFree(run, timedOut)) Lives.Refund();
            Profile.ConsecutiveFails++;
            Profile.FailsByLevel[run.Level.Id] = (Profile.FailsByLevel.TryGetValue(run.Level.Id, out var f) ? f : 0) + 1;
            if (Profile.ConsecutiveFails >= 3 && !Profile.FreeUndoGiftGiven.Contains(run.Level.Id)
                && Wallet.IsUnlocked(Booster.Undo))
            {
                Profile.FreeUndoGiftGiven.Add(run.Level.Id);
                Wallet.AddBooster(Booster.Undo, 1);
                return true;
            }
            return false;
        }

        /// <summary>Coinle ipucu: coin düşer, sıradaki doğru hamle döner (yoksa coin düşmez).</summary>
        public NextMove BuyHint(LevelRun run, NextMove known = null)
        {
            var m = known ?? HintPolicy.NextMove(run.Level, run.Session);
            if (m == null) return null;
            if (Profile.FreeHints > 0) { Profile.FreeHints--; return m; }   // churn önerisinden gelen ücretsiz ipucu önce
            if (!Wallet.TrySpend(Config.HintCoins)) return null;
            return m;
        }

        public bool WillGiftUndoOnGiveUp(LevelRun run) =>
            !run.IsDaily && Profile.ConsecutiveFails + 1 >= 3 && !Profile.FreeUndoGiftGiven.Contains(run.Level.Id)
            && Wallet.IsUnlocked(Booster.Undo);

        // ---------- Satın alma ----------

        /// <summary>
        /// Mağaza onayladıktan (ve sunucu doğruladıktan) sonra içeriği verir. Aynı işlem ikinci kez gelirse
        /// hiçbir şey vermez (UAT IAP-04, IAP-11). Kalıcı ürünler geri yüklemede de buradan geçer.
        /// </summary>
        public PurchaseOutcome ApplyPurchase(string sku, string transactionId, int priceUsdCents = 0, bool isRestore = false)
        {
            if (!string.IsNullOrEmpty(transactionId) && !Profile.ProcessedTransactions.Add(transactionId))
                return PurchaseOutcome.AlreadyProcessed;

            int coins = Skus.CoinsOf(sku);
            switch (sku)
            {
                case Skus.Lives:
                    // Canlar zaten doluyken alınırsa boşa gitmez: 1 saat sınırsız can (mağazadan her zaman alınabilir)
                    if (Lives.IsFull && !Lives.Unlimited) Lives.GrantUnlimited(TimeSpan.FromHours(1));
                    else Lives.Refill();
                    break;
                case Skus.Lives7:
                    Lives.GrantUnlimited(TimeSpan.FromDays(7));
                    break;
                case Skus.NoAds:
                    Profile.NoAds = true;
                    Profile.OwnedNonConsumables.Add(sku);
                    break;
                case Skus.Starter:
                    if (Profile.OwnedNonConsumables.Contains(sku) && isRestore) return PurchaseOutcome.AlreadyProcessed;
                    Profile.StarterBought = true;
                    Profile.OwnedNonConsumables.Add(sku);
                    if (!isRestore)
                    {
                        coins = 2000;
                        foreach (Booster b in Enum.GetValues(typeof(Booster))) Wallet.AddBooster(b, 3);
                        Profile.NoAdsUntilMs = Data.ToMs(Clock.UtcNow.AddHours(24));
                    }
                    break;
                case Skus.Piggy:
                    coins = Wallet.BreakPiggy();
                    Profile.GrantedCoinsBySku[sku] = coins;
                    coins = 0; // BreakPiggy zaten ekledi
                    break;
                case Skus.GoldPass:
                    Pass.UnlockGold(Profile);
                    break;
                default:
                    if (coins == 0) return PurchaseOutcome.Unknown;
                    if (!isRestore) coins += NarEvent.CoinBonus(Config.Event, Profile, Clock.UtcNow, coins);   // Nar Bereketi: coin paketlerine +%20
                    break;
            }
            if (coins > 0)
            {
                Wallet.AddCoins(coins);
                Profile.GrantedCoinsBySku[sku] = coins;
            }
            if (!isRestore)
            {
                Profile.LastPurchaseMs = Data.ToMs(Clock.UtcNow);
                TrackSpend(priceUsdCents);
            }
            return PurchaseOutcome.Granted;
        }

        /// <summary>İade/chargeback (UAT IAP-10): kalıcı ürün kaldırılır, coin düşülür (bakiye 0'ın altına inmez).</summary>
        public void ApplyRefund(string sku)
        {
            switch (sku)
            {
                case Skus.Lives:
                case Skus.Lives7:
                    break;
                case Skus.NoAds: Profile.NoAds = false; Profile.OwnedNonConsumables.Remove(sku); break;
                case Skus.GoldPass: Profile.GoldPass = false; break;
                case Skus.Starter:
                    Profile.OwnedNonConsumables.Remove(sku);
                    Wallet.Revoke(2000);
                    break;
                default:
                    Wallet.Revoke(Profile.GrantedCoinsBySku.TryGetValue(sku, out var c) ? c : Skus.CoinsOf(sku));
                    break;
            }
        }

        /// <summary>Genç profilinde ayda 100 $ üstü harcamada bilgilendirme kartı (Spec 2 §7).</summary>
        public bool TeenSpendNoticeDue { get; private set; }

        private void TrackSpend(int cents)
        {
            var month = Clock.LocalDate().ToString("yyyy-MM");
            if (Profile.SpendMonth != month) { Profile.SpendMonth = month; Profile.SpendMonthUsdCents = 0; }
            int before = Profile.SpendMonthUsdCents;
            Profile.SpendMonthUsdCents += Math.Max(0, cents);
            int limit = Config.TeenMonthlySpendNoticeUsd * 100;
            TeenSpendNoticeDue = Profile.Age == AgeBand.Teen && before <= limit && Profile.SpendMonthUsdCents > limit;
        }
    }
}
