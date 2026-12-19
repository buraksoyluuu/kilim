using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    public enum SessionState { Playing, Won, Failed }

    /// <summary>Tezgâhtaki bir parça. Kuyruk parçası ya da Tek İlmek (QueueIndex = -1).</summary>
    public sealed class TrayPiece
    {
        public int QueueIndex { get; }
        public Shape BaseShape { get; }
        public Shape Shape { get; internal set; }
        public string Color { get; }
        public bool IsSingleStitch => QueueIndex < 0;
        /// <summary>Kaç kez döndürüldü (0–3); analytics ve geri al için.</summary>
        public int Rotation { get; internal set; }

        internal TrayPiece(int queueIndex, Shape shape, string color)
        {
            QueueIndex = queueIndex;
            BaseShape = shape;
            Shape = shape;
            Color = color;
        }
    }

    public readonly struct PlaceResult
    {
        public readonly bool Success;
        public readonly IReadOnlyList<Cell> Cells;
        public readonly int MatchedCells;
        public PlaceResult(bool success, IReadOnlyList<Cell> cells, int matched)
        { Success = success; Cells = cells; MatchedCells = matched; }
        public static PlaceResult Fail => new PlaceResult(false, Array.Empty<Cell>(), 0);
    }

    /// <summary>
    /// Bir bölüm oturumu: tezgâh, kuyruk, yerleştirme, kazanma/kaybetme, yıldız ve güçlendirici mekanikleri.
    /// Coin/fiyat bilgisi burada yok (Economy). Saf C#; Unity'den bağımsız ve deterministik.
    /// Kurallar: Spec 1 §2–§5, Spec 2 §3 (devam).
    /// </summary>
    public sealed class GameSession
    {
        public const int TraySlots = 4;
        /// <summary>Tek İlmek parçaları için ek yuva sayısı (devam paketi +2 Tek İlmek verir).</summary>
        public const int BonusSlots = 2;

        private readonly LevelData _level;
        private readonly TrayPiece[] _tray = new TrayPiece[TraySlots + BonusSlots];
        private readonly List<int> _pending = new List<int>();          // tezgâha henüz gelmemiş kuyruk indeksleri
        private readonly Stack<Move> _history = new Stack<Move>();
        private int _nextOwnerId;
        private bool _lastActionWasPlacement;

        public LevelData Level => _level;
        public Board Board { get; }
        public SessionState State { get; private set; } = SessionState.Playing;
        public IReadOnlyList<TrayPiece> Tray => _tray;
        public int RemainingInQueue => _pending.Count;
        /// <summary>Kuyrukta bekleyen parçaların sırası (ipucu çözücüsü için, salt okunur).</summary>
        public IReadOnlyList<int> PendingQueue => _pending;
        /// <summary>Tezgâh üstünde yazan "Kalan N": kuyruktaki + tezgâhtaki kuyruk parçaları.</summary>
        public int RemainingPieces => _pending.Count + _tray.Count(p => p != null && !p.IsSingleStitch);
        public int PlacementCount { get; private set; }
        /// <summary>Art arda tam eşleşen (≥2 hücre) yerleşim sayısı; yarım eşleşme, Geri Al ya da Değiştir sıfırlar.</summary>
        public int Chain { get; private set; }
        public int FailCount { get; private set; }
        public bool UsedSingleStitch { get; private set; }

        /// <summary>Durum değişince (Won/Failed/Playing) tetiklenir.</summary>
        public event Action<SessionState> StateChanged;

        /// <summary>Zen modu (Günün Deseni): tezgâh dolarsa son yerleşim kendiliğinden geri alınır, kayıp yok.</summary>
        public bool ZenMode { get; set; }
        /// <summary>Tıkanınca kaybetmek yerine son parça geri alınır (öğrenme bölümleri, Kolay mod).</summary>
        public bool AutoUndoOnStuck { get; set; }
        /// <summary>
        /// Bölüm başına bağışlanan tıkanma sayısı: tezgâh tıkanınca kayıp yerine son hamle geri alınır ve hak 1 azalır
        /// (AutoUndoOnStuck/ZenMode sınırsızdır, hak harcamaz). Hak bitince tıkanma kayıptır.
        /// </summary>
        public int StuckForgive { get; set; }

        /// <summary>
        /// Geçmek için gereken en az desen eşleşmesi (hücre). 0 = tahtayı doldurmak yeter (Sakin, günlük, ilk bölümler).
        /// Dolu tahta bu eşiğin altındaysa bölüm kazanılmaz: "desen tutmadı" kaybı (geri alıp düzeltilebilir).
        /// </summary>
        public int MinMatchToWin { get; set; }

        /// <summary>Tahta doldu ama desen eşiğin altında kaldı (kayıp nedeni).</summary>
        public bool PatternShort => State == SessionState.Failed && Board.IsFull;
        /// <summary>Bu oturumda kendiliğinden geri alınan tıkanma sayısı.</summary>
        public int AutoUndoCount { get; private set; }
        /// <summary>Son kendiliğinden sökmede kaç hamle geri alındı (1 = yalnızca son hamle).</summary>
        public int LastAutoUndoSteps { get; private set; }
        private int _lastAutoUndoMoves;
        private const int MaxAutoUndoSteps = 8;

        /// <summary>Tezgâhtaki parçalardan kaçı şu an tahtaya sığıyor (uyarı ve soluk gösterim için).</summary>
        public (int fit, int total) TrayFit()
        {
            int fit = 0, total = 0;
            foreach (var p in _tray)
            {
                if (p == null) continue;
                total++;
                if (Board.FitsAnyRotation(p.Shape)) fit++;
            }
            return (fit, total);
        }

        /// <summary>Kayıp bağışlandı (Sakin mod kabulü): son hamle geri alınır, oyun sürer.</summary>
        public bool ForgiveFail()
        {
            if (State != SessionState.Failed || _history.Count == 0) return false;
            var m = _history.Peek();
            _lastActionWasPlacement = true;
            if (!Undo()) return false;
            AutoUndoCount++;
            AutoUndone?.Invoke(m.Cells);
            return true;
        }

        /// <summary>Zen modunda otomatik geri alma olunca tetiklenir (geri alınan hücreler).</summary>
        public event Action<IReadOnlyList<Cell>> AutoUndone;

        // ---------- Motif güçleri ve güve (MotifPowers.cs) ----------

        /// <summary>Bu oturumda motif taşı kazanılabilir mi (bölüm eşiği + uzak ayar; günlükte kapalı).</summary>
        public bool PowersEnabled { get; set; }
        /// <summary>Taş için gereken art arda tam eşleşme sayısı.</summary>
        public int MotifChain { get; set; } = 3;
        /// <summary>Bir bölümde kazanılabilecek en çok taş (0 = sınırsız). Taşlar seyrek ve değerli kalsın.</summary>
        public int MotifMaxPerLevel { get; set; }
        /// <summary>Su Yolu kaç yerleşim yol gösterir.</summary>
        public int SuYoluMoves { get; set; } = 3;
        /// <summary>Bu bölümde kazanılan taş sayısı.</summary>
        public int StonesEarned { get; private set; }
        private readonly List<MotifPower> _powers = new List<MotifPower>();
        public IReadOnlyList<MotifPower> Powers => _powers;
        /// <summary>Son yerleşimde kazanılan taş (yoksa null) ve kazanıldığı hücre (animasyon çıkış noktası).</summary>
        public MotifPower? LastEarned { get; private set; }
        public Cell LastEarnedAt { get; private set; }
        private int _lastEarnAt;
        /// <summary>Su Yolu: desenin tahtada aydınlık kalacağı kalan yerleşim sayısı.</summary>
        public int LightMoves { get; private set; }
        /// <summary>Bereket taşı kullanıldı: kazanınca coin bonusu (Meta.CompleteWin).</summary>
        public bool BereketActive { get; private set; }

        private readonly List<Moth> _moths = new List<Moth>();
        public IReadOnlyList<Moth> Moths => _moths;
        /// <summary>Güve kaç yerleşimde bir hareket eder.</summary>
        public int MothEvery { get; private set; } = 3;
        private int _mothActedAt;
        /// <summary>Son yerleşimde güvelerin yaptığı (yeme/gezinme) ve yakalananlar (animasyon için).</summary>
        public List<MothStep> LastMothSteps { get; } = new List<MothStep>();
        public List<Cell> LastCaught { get; } = new List<Cell>();
        public int MothsCaught { get; private set; }
        public int CellsEaten { get; private set; }
        /// <summary>Sıradaki güve turuna kalan yerleşim (gösterge için; güve yoksa 0).</summary>
        public int MothTurnIn => _moths.Count == 0 ? 0 : MothEvery - PlacementCount % MothEvery;

        public void SetMoths(IEnumerable<Cell> cells, int every)
        {
            _moths.Clear();
            MothEvery = Math.Max(1, every);
            foreach (var c in cells)
                if (Board.IsFree(c.Row, c.Col) && _moths.All(m => !m.At.Equals(c))) _moths.Add(new Moth(c));
            EnsureMothCoverable();
        }

        // ---------- Güve penceresi garantisi (geri bildirim B2) ----------
        // Her güve turu penceresinde (MothEvery hamle) güveyi desene uygun örtebilecek bir parça tepside ya da sıradaki
        // olmalı. Kural değişmez, parça eklenmez: yalnızca bekleyen kuyruğun sırası değişir ve bu YALNIZCA çözücü yeni
        // sırayla tahtanın hâlâ tamamlanabildiğini kanıtlarsa yapılır (kanıt yoksa hiçbir şey değişmez).

        /// <summary>Güvenin sıradaki turunda sökebileceği ilmekler: komşu, desene uyan dokunmuş hücreler (yalnız okur).</summary>
        public List<Cell> MothThreats(Moth m)
        {
            var res = new List<Cell>();
            if (m == null || m.Sleep > 0) return res;
            foreach (var n in Mechanics.Neighbors(m.At))
                if (n.Row >= 0 && n.Col >= 0 && n.Row < Board.Size && n.Col < Board.Size && Board.IsMatchAt(n.Row, n.Col)) res.Add(n);
            return res;
        }

        /// <summary>Güve garantisi açık mı (varsayılan açık; uzak ayar moth_assist).</summary>
        public bool MothAssist { get; set; } = true;
        /// <summary>Bu oturumda garanti için kaç kez sıra değişti (test/analitik).</summary>
        public int MothAssistCount { get; private set; }
        public const int MothAssistTries = 3;

        /// <summary>Parça (herhangi bir döndürmeyle) hedef hücreyi, kapladığı tüm hücreler desene uyacak şekilde örtebilir mi.</summary>
        public bool CanCoverMatched(Shape baseShape, string color, Cell target)
        {
            if (baseShape == null || string.IsNullOrEmpty(color) || !Board.IsFree(target.Row, target.Col)) return false;
            foreach (var rot in baseShape.DistinctRotations())
                foreach (var o in rot.Cells)
                {
                    var anchor = new Cell(target.Row - o.Row, target.Col - o.Col);
                    if (!Board.CanPlace(rot, anchor)) continue;
                    bool all = true;
                    foreach (var c in rot.Cells)
                        if (!_level.Matches(anchor.Row + c.Row, anchor.Col + c.Col, color)) { all = false; break; }
                    if (all) return true;
                }
            return false;
        }

        /// <summary>Güveyi örtebilen tepsi parçası var mı (tepside, kuyruk yuvalarında).</summary>
        public bool TrayCanCover(Cell target)
        {
            for (int i = 0; i < TraySlots; i++)
                if (_tray[i] != null && !_tray[i].IsSingleStitch && CanCoverMatched(_tray[i].BaseShape, _tray[i].Color, target)) return true;
            return false;
        }

        private bool PendingCovers(int pendingPos, Cell target)
        {
            var d = _level.Queue[_pending[pendingPos]];
            return CanCoverMatched(d.Shape, d.Color, target);
        }

        /// <summary>
        /// Kayıtlı çözüm (ipucu yedeği, Su Yolu, çözüm yoluna dönüş) yeni sırayla da adım adım oynanabilir kalmalı:
        /// çözümün k. adımındaki parça en geç (4 + k). çekilişte tezgâha gelmeli. Öne alma 0..j-1'deki parçaları bir geri
        /// iter; bunlardan biri sınırı aşacaksa öne alma yapılmaz.
        /// </summary>
        private bool KeepsRecordedSolution(int j)
        {
            if (_level.Solution == null || _level.Solution.Count == 0) return true;
            if (_solIndex == null)
            {
                _solIndex = new Dictionary<int, int>();
                for (int k = 0; k < _level.Solution.Count; k++) _solIndex[_level.Solution[k].QueueIndex] = k;
            }
            int drawn = _level.Queue.Count - _pending.Count;
            for (int p = 0; p < j; p++)
            {
                if (!_solIndex.TryGetValue(_pending[p], out int k)) return false;
                if (drawn + p + 1 > TraySlots - 1 + k) return false;
            }
            return true;
        }
        private Dictionary<int, int> _solIndex;

        /// <summary>Pencere başında: güveyi örtecek parça tepside ya da sıradakiyse dokunma; değilse çözücü onaylı öne al.</summary>
        public void EnsureMothCoverable()
        {
            if (!MothAssist || _moths.Count == 0 || State != SessionState.Playing || Board.IsFull) return;
            foreach (var m in _moths.ToList())
            {
                if (m.Sleep > 0) continue;
                var t = m.At;
                if (TrayCanCover(t) || (_pending.Count > 0 && PendingCovers(0, t))) continue;
                int tries = 0;
                for (int j = 1; j < _pending.Count && tries < MothAssistTries; j++)
                {
                    if (!PendingCovers(j, t) || !KeepsRecordedSolution(j)) continue;
                    tries++;
                    int q = _pending[j];
                    _pending.RemoveAt(j);
                    _pending.Insert(0, q);
                    if (HintSolver.Solvable(_level, this, 60000, 250) == true) { MothAssistCount++; break; }
                    _pending.RemoveAt(0);
                    _pending.Insert(j, q);
                }
            }
        }

        public GameSession(LevelData level)
        {
            _level = level ?? throw new ArgumentNullException(nameof(level));
            Board = new Board(level);
            for (int i = 0; i < level.Queue.Count; i++) _pending.Add(i);
            for (int s = 0; s < TraySlots; s++) _tray[s] = DrawNext();
            EvaluateFail();
        }

        // ---------- Sorgular ----------

        /// <summary>Desene uygun dokunmuş altın ilmek sayısı (sökülen sayılmaz).</summary>
        public int GoldMatched
        {
            get
            {
                int n = 0;
                foreach (var g in _level.Gold) if (Board.IsMatchAt(g.Row, g.Col)) n++;
                return n;
            }
        }

        public double PatternPercent => Board.PlayableCells == 0 ? 0 : (double)Board.MatchCount / Board.PlayableCells;

        /// <summary>Spec 1 §4: 1★ bitir · 2★ eşleşen ≥ stars.2 · 3★ eşleşen = tüm hücreler.</summary>
        public int Stars
        {
            get
            {
                if (State != SessionState.Won) return 0;
                if (Board.MatchCount >= _level.Star3Cells) return 3;
                if (Board.MatchCount >= _level.Star2Cells) return 2;
                return 1;
            }
        }

        // Güçlendiriciler "Tezgâh doldu" durumunda da kullanılabilir (kurtarma): başarılı olursa oyun kaldığı yerden sürer.
        private bool Live => State != SessionState.Won;
        public bool CanUndo => Live && _lastActionWasPlacement && _history.Count > 0;
        public bool CanSwap(int slot) => Live && _pending.Count > 0 && IsQueueSlot(slot) && _tray[slot] != null;
        public bool CanAddSingleStitch => Live && FirstFreeBonusSlot() >= 0 && !Board.IsFull;

        /// <summary>Kayıp anında en az bir güçlendirici durumu kurtarabilir mi (Geri Al, Değiştir ya da Tek İlmek).</summary>
        public bool HasRescue => State == SessionState.Failed &&
                                 (CanUndo || CanAddSingleStitch || Enumerable.Range(0, TraySlots).Any(CanSwap));

        // ---------- Oyuncu eylemleri ----------

        /// <summary>Tezgâhtaki parçaya dokunuş: saat yönünde 90°.</summary>
        public bool Rotate(int slot)
        {
            if (State != SessionState.Playing || !ValidSlot(slot) || _tray[slot] == null) return false;
            var p = _tray[slot];
            p.Shape = p.Shape.RotateCW();
            p.Rotation = (p.Rotation + 1) % 4;
            return true;
        }

        public bool CanPlace(int slot, Cell anchor) =>
            State == SessionState.Playing && ValidSlot(slot) && _tray[slot] != null && Board.CanPlace(_tray[slot].Shape, anchor);

        /// <summary>Parçayı sol-üstü anchor'a gelecek şekilde yerleştirir. Geçersizse hiçbir şey değişmez.</summary>
        public PlaceResult Place(int slot, Cell anchor)
        {
            if (!CanPlace(slot, anchor)) return PlaceResult.Fail;
            var piece = _tray[slot];
            int matchedBefore = Board.MatchCount;
            var side = new Side
            {
                Knots = Board.KnotSet, Eaten = Board.EatenSet, Caught = MothsCaught, Ate = CellsEaten, MothAt = _mothActedAt,
                Moths = _moths.Select(x => (x.At, x.Sleep, x.Trapped)).ToList(),
            };
            var cells = Board.Place(piece.Shape, anchor, piece.Color, _nextOwnerId++);

            _tray[slot] = null;
            TrayPiece refill = null;
            if (IsQueueSlot(slot))
            {
                refill = DrawNext();
                _tray[slot] = refill;
            }

            _history.Push(new Move(slot, piece, cells, refill) { Before = side });
            _lastActionWasPlacement = true;
            PlacementCount++;
            if (piece.IsSingleStitch) UsedSingleStitch = true;
            int matchedNow = Board.MatchCount - matchedBefore;
            Chain = !piece.IsSingleStitch && cells.Count >= 2 && matchedNow == cells.Count ? Chain + 1 : 0;

            AfterPlacement(piece, cells);

            if (Board.IsFull)
            {
                if (Board.MatchCount >= MinMatchToWin) SetState(SessionState.Won);
                else { FailCount++; SetState(SessionState.Failed); }
            }
            else EvaluateFail();

            return new PlaceResult(true, cells, matchedNow);
        }

        /// <summary>Yerleşim sonrası: güve yakalama, motif taşı, su yolu sayacı, güve turu.</summary>
        private void AfterPlacement(TrayPiece piece, List<Cell> cells)
        {
            LastEarned = null;
            LastCaught.Clear();
            LastMothSteps.Clear();
            if (LightMoves > 0) LightMoves--;

            // Üstüne parça konan güve yakalanır.
            for (int i = _moths.Count - 1; i >= 0; i--)
                if (cells.Contains(_moths[i].At)) { LastCaught.Add(_moths[i].At); _moths.RemoveAt(i); MothsCaught++; }

            // Motif taşı: zincir eşiği; geri al + yeniden koy aynı taşı ikinci kez vermez (yüksek su işareti).
            if (PowersEnabled && Chain > 0 && Chain % Math.Max(1, MotifChain) == 0 && PlacementCount > _lastEarnAt
                && _powers.Count < MotifRules.MaxHeld && (MotifMaxPerLevel <= 0 || StonesEarned < MotifMaxPerLevel))
            {
                var p = MotifRules.Effective(MotifRules.FromColor(piece.Color), Board.Knots.Count, _moths.Count, Board.Eaten.Count);
                // Boşa giden taş verilmez: Bereket zaten işliyorsa (ya da elde bir Bereket varsa) Su Yolu'na döner;
                // Su Yolu yol gösterecek hamle kalmadıysa (son parça) Bereket'e döner, o da olmuyorsa taş verilmez.
                int left = RemainingPieces;
                bool bereketUseless = BereketActive || _powers.Contains(MotifPower.Bereket);
                if (p == MotifPower.Bereket && bereketUseless) p = MotifPower.SuYolu;
                if (p == MotifPower.SuYolu && left < 2 && !bereketUseless) p = MotifPower.Bereket;
                bool useless = left < 1 || (p == MotifPower.SuYolu && left < 2);
                if (!useless)
                {
                    _powers.Add(p);
                    StonesEarned++;
                    LastEarned = p;
                    LastEarnedAt = cells[cells.Count / 2];
                }
                _lastEarnAt = PlacementCount;
            }

            NormalizePowers();

            // Güve turu (tahta dolduysa güve kalmamıştır: hep boş hücrededir).
            if (_moths.Count > 0 && PlacementCount % MothEvery == 0 && PlacementCount > _mothActedAt && !Board.IsFull)
            {
                _mothActedAt = PlacementCount;
                foreach (var m in _moths) LastMothSteps.Add(MothTurn(m));
                EnsureMothCoverable();
            }
        }

        private MothStep MothTurn(Moth m)
        {
            var from = m.At;
            if (m.Sleep > 0) { m.Sleep--; return new MothStep(from, from, null, true); }
            // Ye: komşu, desene uyan dokunmuş hücrelerden (deterministik sıra).
            Cell? ate = null;
            foreach (var n in Mechanics.Neighbors(from).OrderBy(c => Kilim.Core.Moths.Hash(_level.Id + PlacementCount, c)))
            {
                if (n.Row < 0 || n.Col < 0 || n.Row >= Board.Size || n.Col >= Board.Size) continue;
                if (Board.Eat(n)) { ate = n; CellsEaten++; break; }
            }
            // Gez: desene uyan dokunmuş hücreye en yakın boş komşuya (başka güve olmayan). Yoksa kapana kısıldı.
            Cell? best = null;
            int bestD = int.MaxValue;
            foreach (var n in Mechanics.Neighbors(from))
            {
                if (!Board.IsFree(n.Row, n.Col) || _moths.Any(o => o != m && o.At.Equals(n))) continue;
                int d = DistToMatched(n);
                if (d < bestD || (d == bestD && best.HasValue && n.CompareTo(best.Value) < 0)) { best = n; bestD = d; }
            }
            m.Trapped = !best.HasValue;
            if (best.HasValue && !ate.HasValue) m.At = best.Value;   // yediği turda yerinde kalır, aç kalınca ilerler
            return new MothStep(from, m.At, ate, false);
        }

        private int DistToMatched(Cell from)
        {
            int best = int.MaxValue;
            for (int r = 0; r < Board.Size; r++)
                for (int c = 0; c < Board.Size; c++)
                    if (Board.IsMatchAt(r, c)) best = Math.Min(best, Math.Abs(r - from.Row) + Math.Abs(c - from.Col));
            return best;
        }

        /// <summary>Elde tutulan taşı kullanır. Başarılıysa taş harcanır ve etkisi uygulanır.</summary>
        /// <summary>
        /// Eldeki taşlardan o an tahtada işi olmayanı işe yarar bir taşa çevirir (Koçboynuzu düğüm/güve yokken, Nazarlık
        /// güve/sökük yokken → Su Yolu; Su Yolu için hamle kalmadıysa → Bereket). Oyuncu elinde "işi yok" diyen taş görmez.
        /// </summary>
        public void NormalizePowers()
        {
            for (int i = 0; i < _powers.Count; i++)
            {
                var p = _powers[i];
                bool useless = (p == MotifPower.Kocboynuzu && Board.Knots.Count == 0 && _moths.Count == 0)
                            || (p == MotifPower.Nazarlik && _moths.Count == 0 && Board.Eaten.Count == 0);
                if (useless) p = MotifPower.SuYolu;
                if (p == MotifPower.SuYolu && RemainingPieces < 2 && !BereketActive && !_powers.Contains(MotifPower.Bereket)) p = MotifPower.Bereket;
                _powers[i] = p;
            }
        }

        public bool UsePower(int index)
        {
            if (State == SessionState.Won || index < 0 || index >= _powers.Count) return false;
            NormalizePowers();
            var p = _powers[index];
            LastCaught.Clear();
            switch (p)
            {
                case MotifPower.Kocboynuzu:
                    if (Board.Knots.Count == 0 && _moths.Count == 0) return false;
                    Board.UntieAll();
                    foreach (var m in _moths) LastCaught.Add(m.At);
                    MothsCaught += _moths.Count;
                    _moths.Clear();
                    break;
                case MotifPower.Nazarlik:
                    if (_moths.Count == 0 && Board.Eaten.Count == 0) return false;
                    Board.RepairAll();
                    foreach (var m in _moths) m.Sleep = MotifRules.NazarSleepTurns;
                    break;
                case MotifPower.SuYolu:
                    LightMoves = Math.Max(1, SuYoluMoves);
                    break;
                case MotifPower.Bereket:
                    if (BereketActive) return false;
                    BereketActive = true;
                    break;
            }
            _powers.RemoveAt(index);
            // Düğüm çözülünce ya da güve kaçınca kayıp durumu düzelebilir.
            Revive();
            EvaluateFail();
            return true;
        }

        /// <summary>
        /// Oyuncu kayıtlı çözüm yolunda mı: yaptığı her yerleşim, çözümde o parçanın gittiği hücrelerle birebir aynı.
        /// Yoldaysa bölüm kesin bitirilebilir; değilse tıkanma riski var.
        /// </summary>
        public bool IsOnSolutionPath()
        {
            if (_level.Solution == null || _level.Solution.Count == 0) return true;
            foreach (var m in _history)
            {
                if (m.Piece == null || m.Piece.IsSingleStitch) return false;
                bool ok = false;
                foreach (var st in _level.Solution)
                {
                    if (st.QueueIndex != m.Piece.QueueIndex || st.Cells.Count != m.Cells.Count) continue;
                    var set = new HashSet<Cell>(st.Cells);
                    ok = m.Cells.All(set.Contains);
                    if (ok) break;
                }
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>Çözüm yoluna dönene kadar geri alır (ücretsiz kurtarma / ipucu öncesi). Kaç hamle geri alındığını döner.</summary>
        public int RewindToSolutionPath()
        {
            int n = 0;
            while (!IsOnSolutionPath() && _history.Count > 0 && RewindOne()) n++;
            return n;
        }

        /// <summary>
        /// İç geri sarma (yol gösterme, kurtarma): son yerleşimi, araya Değiştir ya da Tek İlmek girmiş olsa da geri alır.
        /// Oyuncunun Geri Al güçlendiricisi kuralı değişmez (yalnızca son eylem yerleştirmeyse kullanılabilir).
        /// </summary>
        public bool RewindOne()
        {
            if (!Live || _history.Count == 0) return false;
            _lastActionWasPlacement = true;
            return Undo();
        }

        /// <summary>Tahtadaki yerleşim sayısı (geri alınabilecek hamle).</summary>
        public int HistoryCount => _history.Count;

        /// <summary>Hücreyi kapatan parçanın kuyruk sırası (Tek İlmek −1, boş hücre −2).</summary>
        public int PieceAt(int r, int c)
        {
            if (Board.OwnerAt(r, c) == Board.Empty) return -2;
            var cell = new Cell(r, c);
            foreach (var m in _history) if (m.Cells.Contains(cell)) return m.Piece.QueueIndex;
            return -2;
        }

        /// <summary>Çözücü için salt-okunur durum: şu anki hâl ya da son <paramref name="undone"/> yerleşim geri alınmış hâl.</summary>
        public sealed class View
        {
            public bool[,] Occ;
            public HashSet<Cell> Knots;
            public TrayPiece[] Tray;
            public List<int> Pending;
            public int Free, Undone;
            /// <summary>Tahtada desene uyan hücre sayısı (Board.MatchCount'un bu görüntüdeki karşılığı; sökük hücreler sayılmaz).</summary>
            public int Match;
            /// <summary>Kalan yerleşimlerin hepsi kayıtlı çözümle birebir mi (IsOnSolutionPath ile aynı kural).</summary>
            public bool OnPath;
        }

        /// <summary>
        /// Son k yerleşim geri alınsaydı durum ne olurdu: oturuma DOKUNMADAN hesaplar (Undo ile aynı kurallar: yuvadaki
        /// parça kuyruğun başına döner, düğümler hamle öncesine gelir). "Kaç hamle geri alınacak" ön izlemesi için.
        /// k, yerleşim sayısından büyükse null.
        /// </summary>
        public View ViewAfterUndo(int k)
        {
            if (k < 0 || k > _history.Count) return null;
            int n = _level.Size;
            var v = new View { Occ = new bool[n, n], Tray = (TrayPiece[])_tray.Clone(), Pending = new List<int>(_pending), Knots = Board.KnotSet, Undone = k };
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++) v.Occ[r, c] = Board.OwnerAt(r, c) != Board.Empty;
            var moves = _history.ToArray();   // [0] = en son hamle
            var eaten = Board.EatenSet;
            for (int i = 0; i < k; i++)
            {
                var m = moves[i];
                foreach (var c in m.Cells) v.Occ[c.Row, c.Col] = false;
                if (m.Before != null)
                {
                    eaten = m.Before.Eaten;
                    v.Knots = new HashSet<Cell>();
                    foreach (var kn in m.Before.Knots) if (!v.Occ[kn.Row, kn.Col]) v.Knots.Add(kn);
                }
                int back = m.Slot;
                if (!IsQueueSlot(m.Slot) && v.Tray[m.Slot] != null)
                {
                    back = -1;
                    for (int s = TraySlots; s < TraySlots + BonusSlots; s++) if (v.Tray[s] == null) { back = s; break; }
                    if (back < 0) return null;   // gerçek Undo da burada durur
                }
                if (IsQueueSlot(m.Slot) && v.Tray[m.Slot] != null) v.Pending.Insert(0, v.Tray[m.Slot].QueueIndex);
                v.Tray[back] = m.Piece;
            }
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!_level.IsPlayable(r, c)) continue;
                    if (!v.Occ[r, c]) v.Free++;
                    else if (_level.Matches(r, c, Board.ColorAt(r, c)) && !eaten.Contains(new Cell(r, c))) v.Match++;
                }
            v.OnPath = true;
            if (_level.Solution != null && _level.Solution.Count > 0)
                for (int i = k; i < moves.Length && v.OnPath; i++) v.OnPath = MatchesSolution(moves[i]);
            return v;
        }

        private bool MatchesSolution(Move m)
        {
            if (m.Piece == null || m.Piece.IsSingleStitch) return false;
            foreach (var st in _level.Solution)
            {
                if (st.QueueIndex != m.Piece.QueueIndex || st.Cells.Count != m.Cells.Count) continue;
                var set = new HashSet<Cell>(st.Cells);
                if (m.Cells.All(set.Contains)) return true;
            }
            return false;
        }

        /// <summary>Geri Al (Spec 1 §5): son yerleşimi geri alır; parça eski yuvasına, kuyruk eski haline döner.
        /// Yalnızca son eylem yerleştirme ise kullanılabilir (Değiştir/Tek İlmek sonrası pasif).</summary>
        public bool Undo()
        {
            if (!CanUndo) return false;
            var m = _history.Peek();
            // Ek yuvadan konmuş Tek İlmek geri gelirken yuvası başka bir Tek İlmek'le dolmuşsa öbür ek yuvaya döner
            // (üstüne yazılıp kaybolmasın); iki ek yuva da doluysa bu hamle geri alınamaz.
            int back = m.Slot;
            if (!IsQueueSlot(m.Slot) && _tray[m.Slot] != null)
            {
                back = FirstFreeBonusSlot();
                if (back < 0) return false;
            }
            Chain = 0;
            _history.Pop();
            Board.Remove(m.Cells);
            // Hamleyle yakalanan güve, yenen ilmek ve çözülen düğüm de geri gelir (yanlış parçayla güve "bedava" yakalanmasın).
            if (m.Before != null)
            {
                Board.RestoreSide(m.Before.Knots, m.Before.Eaten);
                _moths.Clear();
                foreach (var (at, sleep, trapped) in m.Before.Moths) _moths.Add(new Moth(at) { Sleep = sleep, Trapped = trapped });
                MothsCaught = m.Before.Caught;
                CellsEaten = m.Before.Ate;
                _mothActedAt = m.Before.MothAt;
            }
            // Yuvada o an duran parça kuyruğun başına döner. Çoğu zaman bu, hamleyle çekilen parçadır; araya Değiştir
            // girdiyse onun getirdiği parçadır (eskiden hep "çekilen parça" geri konuyordu: Değiştir'den sonraki çoklu geri
            // almada bir parça çoğalıyor, biri kayboluyordu).
            if (IsQueueSlot(m.Slot))
            {
                var cur = _tray[m.Slot];
                if (cur != null) _pending.Insert(0, cur.QueueIndex);
            }
            // Parça yerleştiği andaki döndürmesiyle geri gelir.
            _tray[back] = m.Piece;
            PlacementCount--;
            _lastActionWasPlacement = _history.Count > 0;
            if (m.Piece.IsSingleStitch) UsedSingleStitch = _history.Any(h => h.Piece.IsSingleStitch);
            Revive();
            return true;
        }

        /// <summary>Değiştir (Spec 1 §5): parçayı kuyruğun sonuna gönderir, yuvaya sıradaki gelir. Kuyruk boşsa pasif.</summary>
        public bool Swap(int slot)
        {
            if (!CanSwap(slot)) return false;
            Chain = 0;
            var p = _tray[slot];
            _pending.Add(p.QueueIndex);
            _tray[slot] = DrawNext();
            _lastActionWasPlacement = false;
            Revive();
            EvaluateFail();
            return true;
        }

        /// <summary>Tek İlmek (Spec 1 §5): tezgâha 1 hücrelik, motifle eşleşmeyen ek parça koyar.</summary>
        public bool AddSingleStitch()
        {
            int s = FirstFreeBonusSlot();
            if (!CanAddSingleStitch) return false;
            _tray[s] = new TrayPiece(-1, Shape.Single(), "");
            _lastActionWasPlacement = false;
            Revive();
            EvaluateFail();
            return true;
        }

        /// <summary>
        /// Devam kabul edildi (Spec 2 §3). Oturum yeniden oynanır hale gelir; ödül (2 Tek İlmek + 1 Değiştir)
        /// cüzdana Economy tarafından eklenir. Kayıp kontrolü bir sonraki yerleşimde tekrar çalışır.
        /// </summary>
        public bool ContinueAfterFail()
        {
            if (State != SessionState.Failed) return false;
            SetState(SessionState.Playing);
            return true;
        }

        // ---------- İç ----------

        /// <summary>Kurtarma: kayıptayken güçlendirici uygulandıysa oyun sürer (kayıp kontrolü yeniden yapılır).</summary>
        private void Revive()
        {
            if (State == SessionState.Failed) SetState(SessionState.Playing);
        }

        private TrayPiece DrawNext()
        {
            if (_pending.Count == 0) return null;
            int qi = _pending[0];
            _pending.RemoveAt(0);
            var def = _level.Queue[qi];
            return new TrayPiece(qi, def.Shape, def.Color);
        }

        private void EvaluateFail()
        {
            if (State != SessionState.Playing || Board.IsFull) return;
            foreach (var p in _tray)
                if (p != null && Board.FitsAnyRotation(p.Shape)) return;
            bool unlimited = ZenMode || AutoUndoOnStuck;
            if ((unlimited || StuckForgive > 0) && _history.Count > 0)
            {
                if (!unlimited) StuckForgive--;
                AutoUndoCount++;
                var cells = new List<Cell>();
                // Son hamleyi sök; tezgâhta hâlâ hiçbir yere sığmayan parça varsa çıkmaz sürer (yerleşim yalnızca yer
                // daraltır), o yüzden o parça sığana kadar daha geriye sök. Yoksa oyuncu aynı tek hamleyi sonsuza dek dener.
                for (int step = 0; step < MaxAutoUndoSteps && _history.Count > 0; step++)
                {
                    var m = _history.Peek();
                    _lastActionWasPlacement = true;
                    if (!Undo()) break;
                    cells.AddRange(m.Cells);
                    _lastAutoUndoMoves = step + 1;
                    if (!_tray.Any(p => p != null && !Board.FitsAnyRotation(p.Shape))) break;
                }
                LastAutoUndoSteps = cells.Count == 0 ? 0 : Math.Max(1, _lastAutoUndoMoves);
                AutoUndone?.Invoke(cells);
                return;
            }
            FailCount++;
            SetState(SessionState.Failed);
        }

        private void SetState(SessionState s)
        {
            if (State == s) return;
            State = s;
            StateChanged?.Invoke(s);
        }

        private static bool ValidSlot(int slot) => slot >= 0 && slot < TraySlots + BonusSlots;
        private static bool IsQueueSlot(int slot) => slot >= 0 && slot < TraySlots;

        private int FirstFreeBonusSlot()
        {
            for (int s = TraySlots; s < TraySlots + BonusSlots; s++) if (_tray[s] == null) return s;
            return -1;
        }

        private sealed class Side
        {
            public HashSet<Cell> Knots, Eaten;
            public List<(Cell, int, bool)> Moths;
            public int Caught, Ate, MothAt;
        }

        private sealed class Move
        {
            public Side Before;
            public readonly int Slot;
            public readonly TrayPiece Piece;
            public readonly List<Cell> Cells;
            public readonly TrayPiece Refill;
            public Move(int slot, TrayPiece piece, List<Cell> cells, TrayPiece refill)
            { Slot = slot; Piece = piece; Cells = cells; Refill = refill; }
        }
    }
}
