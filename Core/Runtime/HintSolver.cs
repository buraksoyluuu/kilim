using System.Linq;
using System;
using System.Collections.Generic;

namespace Kilim.Core
{
    /// <summary>
    /// İpucu çözücüsü: tahtanın MEVCUT hâlinden (oyuncunun koyduğu parçalar yerinde kalarak) deseni tamamlayan
    /// bir hamle dizisi arar ve ilk hamleyi döner. Kayıtlı çözümden farklı ama doğru bir dizilimde ilerleyen
    /// oyuncunun parçaları artık geri alınmaz (Bölüm 28 geri bildirimi).
    /// Kurallar oyunla aynı: tezgâhın 4 yuvası, yuva boşalınca kuyruktaki sıradaki parça gelir, düğümlü karo
    /// komşusuna parça konunca çözülür. Arama yalnızca deseni tutan yerleşimleri dener; düğüm bütçesiyle sınırlıdır.
    /// </summary>
    /// <summary>Bitiş planının bir adımı: kuyruktaki hangi parça hangi hücrelere.</summary>
    public sealed class PlanStep
    {
        public int QueueIndex;
        public IReadOnlyList<Cell> Cells;
    }

    public static class HintSolver
    {
        public const int DefaultBudget = 20000;


        private sealed class St
        {
            public LevelData L;
            public bool[,] Occ;
            public HashSet<Cell> Knots;
            public TrayItem[] Tray;
            public List<int> Pending;
            public int Free;
            public int Nodes, Budget;
            public System.Diagnostics.Stopwatch Clock; public long MaxMs;
            public bool Out => Nodes > Budget || (MaxMs > 0 && Clock.ElapsedMilliseconds > MaxMs);
            public HashSet<string> Dead = new HashSet<string>();
            /// <summary>Kurtarma araması: parça renge uymasa da konabilir (oyunun kuralı da böyle); bitişte desen eşiği aranır.</summary>
            public bool Any;
            public int Match, Need;
            /// <summary>Bulunan bitişin hamleleri (sondan başa eklenir); null ise yol tutulmaz.</summary>
            public List<PlanStep> Path;
        }

        private struct TrayItem { public int Q; public Shape[] Rots; public string Color; }

        /// <summary>Mevcut durumdan tamamlanabiliyorsa ilk hamle; değilse (ya da bütçe yetmezse) null.</summary>
        /// <param name="maxMs">Süre sınırı (telefonda ipucu düğmesi takılmasın); 0 = sınırsız.</param>
        public static NextMove Find(LevelData level, GameSession s, int budget = DefaultBudget, long maxMs = 120)
            => FindCore(level, s, budget, maxMs, out _);

        /// <summary>Mevcut dizilim tamamlanabilir mi: true/false kesin; null = bütçe/süre yetmedi (bilinmiyor).</summary>
        public static bool? Solvable(LevelData level, GameSession s, int budget = DefaultBudget, long maxMs = 150)
        {
            if (level == null || s == null) return null;
            if (s.State == SessionState.Won || s.Board.IsFull) return true;
            if (s.State != SessionState.Playing) return null;
            var mv = FindCore(level, s, budget, maxMs, out bool outOfBudget);
            if (mv != null) return true;
            return outOfBudget ? (bool?)null : false;
        }

        /// <summary>
        /// Son hamleler geri alınmış bir durum görüntüsü (GameSession.ViewAfterUndo) tamamlanabilir mi: oturuma dokunmadan
        /// "kaç hamle geri alınmalı" ön izlemesi. true/false kesin; null = bütçe/süre yetmedi.
        /// </summary>
        public static bool? Solvable(LevelData level, GameSession.View v, int budget = DefaultBudget, long maxMs = 150)
        {
            if (level == null || v == null) return null;
            if (v.Free == 0) return true;
            var mv = FindCore(level, v.Occ, v.Knots, v.Tray, v.Pending, budget, maxMs, out bool outOfBudget);
            if (mv != null) return true;
            return outOfBudget ? (bool?)null : false;
        }

        /// <summary>Durum görüntüsünden ilk doğru hamle (yoksa null).</summary>
        public static NextMove Find(LevelData level, GameSession.View v, int budget = DefaultBudget, long maxMs = 120)
            => level == null || v == null ? null : FindCore(level, v.Occ, v.Knots, v.Tray, v.Pending, budget, maxMs, out _);

        // ---------------------------------------------------------------------------------------------------------
        // Kurtarma araması ("Nine yol göstersin"): tahta, oyuncunun desene uymayan parçaları yerinde kalarak
        // DOLDURULABİLİR mi ve bitişte desen eşiği (MinMatchToWin) tutuyor mu. Katı arama (yukarıdaki) yalnızca
        // desene tam uyan bitişi kabul eder; oyuncu erken bir parçayı yanlış renge koyduysa o hamleye kadar her şeyi
        // geri aldırır (ölçüm: kayıpların %86'sında hamlelerin yarısından fazlası). Kurtarma araması en az geri
        // almayla bitirilebilir hâli bulur; hamleler desene en çok uyandan başlayarak denenir.
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Görüntüden bitişe giden hamle dizisi (oynanış sırasıyla). any = false: desene tam uyan bitiş; true: kurtarma bitişi
        /// (bitişte en az needMatch hücre desene uymalı). Yoksa ya da bütçe yetmediyse null.
        /// </summary>
        public static List<PlanStep> Plan(LevelData level, GameSession.View v, bool any, int needMatch, int budget, long maxMs)
        {
            if (level == null || v == null || v.Free == 0) return null;
            var path = new List<PlanStep>();
            var mv = FindCore(level, v.Occ, v.Knots, v.Tray, v.Pending, budget, maxMs, out _, any, v.Match, any ? needMatch : 0, path);
            if (mv == null) return null;
            path.Reverse();
            return path;
        }

        private static NextMove FindCore(LevelData level, GameSession s, int budget, long maxMs, out bool outOfBudget)
        {
            outOfBudget = false;
            if (level == null || s == null || s.State == SessionState.Won) return null;
            var occ = new bool[level.Size, level.Size];
            for (int r = 0; r < level.Size; r++)
                for (int c = 0; c < level.Size; c++) occ[r, c] = s.Board.OwnerAt(r, c) != Board.Empty;
            return FindCore(level, occ, s.Board.Knots, s.Tray, s.PendingQueue, budget, maxMs, out outOfBudget);
        }

        private static NextMove FindCore(LevelData level, bool[,] occ, IEnumerable<Cell> knots, IReadOnlyList<TrayPiece> tray, IEnumerable<int> pending,
                                         int budget, long maxMs, out bool outOfBudget, bool any = false, int match = 0, int need = 0, List<PlanStep> path = null)
        {
            outOfBudget = false;
            var st = new St { L = level, Budget = budget, Occ = (bool[,])occ.Clone(), Knots = new HashSet<Cell>(knots), Pending = new List<int>(pending), MaxMs = maxMs, Clock = System.Diagnostics.Stopwatch.StartNew(),
                              Any = any, Match = match, Need = need, Path = path };
            for (int r = 0; r < level.Size; r++)
                for (int c = 0; c < level.Size; c++)
                    if (level.IsPlayable(r, c) && !st.Occ[r, c]) st.Free++;
            st.Tray = new TrayItem[GameSession.TraySlots];
            for (int i = 0; i < GameSession.TraySlots; i++)
            {
                var p = tray[i];
                st.Tray[i] = p == null || p.IsSingleStitch ? new TrayItem { Q = -1 } : Item(p.QueueIndex, p.BaseShape, p.Color);
            }
            foreach (var mv in Moves(st))
            {
                int q = st.Tray[mv.Slot].Q;
                var undo = Apply(st, mv);
                bool ok = Solve(st);
                Revert(st, mv, undo);
                if (ok)
                {
                    var cells = new List<Cell>();
                    foreach (var c in mv.Shape.Cells) cells.Add(mv.Anchor.Offset(c));
                    st.Path?.Add(new PlanStep { QueueIndex = q, Cells = cells });
                    return new NextMove { Slot = mv.Slot, Cells = cells };
                }
                if (st.Out) { outOfBudget = true; return null; }
            }
            outOfBudget = st.Out;
            return null;
        }

        private static TrayItem Item(int q, Shape baseShape, string color)
        {
            var rots = new List<Shape>();
            var sh = baseShape;
            for (int k = 0; k < 4; k++) { if (!rots.Contains(sh)) rots.Add(sh); sh = sh.RotateCW(); }
            return new TrayItem { Q = q, Rots = rots.ToArray(), Color = color };
        }

        private struct Mv { public int Slot; public Shape Shape; public Cell Anchor; public int Matched; public bool Stored, First; }
        private sealed class Undo { public TrayItem Was; public bool Drew; public List<Cell> Unlocked = new List<Cell>(); }

        private static bool Solve(St st)
        {
            if (st.Free == 0) return !st.Any || st.Match >= st.Need;
            ++st.Nodes;
            if (st.Out) return false;
            if (st.Any && st.Match + st.Free < st.Need) return false;   // kalan her hücre uysa da eşik tutmaz
            string key = Key(st);
            if (st.Any ? !RegionsFillableAny(st) : !RegionsFillable(st)) return false;
            if (st.Dead.Contains(key)) return false;
            // Hızlı budama: düğümsüz boş bir hücreyi kapatabilecek hiçbir yerleşim yoksa ve tezgâh boşsa çıkmaz.
            foreach (var mv in Moves(st))
            {
                int q = st.Tray[mv.Slot].Q;
                var u = Apply(st, mv);
                bool ok = Solve(st);
                Revert(st, mv, u);
                if (ok)
                {
                    if (st.Path != null)
                    {
                        var cells = new List<Cell>();
                        foreach (var c in mv.Shape.Cells) cells.Add(mv.Anchor.Offset(c));
                        st.Path.Add(new PlanStep { QueueIndex = q, Cells = cells });
                    }
                    return true;
                }
                if (st.Out) return false;
            }
            if (!st.Out) st.Dead.Add(key);
            return false;
        }

        private static string Key(St st)
        {
            var sb = new System.Text.StringBuilder(st.L.Size * st.L.Size + 16);
            for (int r = 0; r < st.L.Size; r++)
                for (int c = 0; c < st.L.Size; c++) sb.Append(st.Occ[r, c] ? '1' : '0');
            sb.Append('|').Append(st.Pending.Count).Append('|');
            var qs = new List<int>();
            foreach (var t in st.Tray) qs.Add(t.Q);
            qs.Sort();
            foreach (var q in qs) sb.Append(q).Append(',');
            if (st.Any && st.Need > 0) sb.Append('m').Append(st.Match);
            return sb.ToString();
        }

        private static IEnumerable<Mv> Moves(St st)
        {
            int n = st.L.Size;
            // Sıralama: kuyruğa en önce giren parça önce (çözümler kuyruk sırasını izler), aynı parçada ilk boş hücreyi
            // kapatan yerleşim önce. Hiç yeri olmayan bir tezgâh parçası varsa bu durum çıkmazdır (o parça asla çıkamaz).
            Cell? first = null;
            for (int r = 0; r < n && first == null; r++)
                for (int c = 0; c < n; c++)
                    if (st.L.IsPlayable(r, c) && !st.Occ[r, c] && !st.Knots.Contains(new Cell(r, c))) { first = new Cell(r, c); break; }
            var order = new List<int>();
            for (int i = 0; i < st.Tray.Length; i++) if (st.Tray[i].Q >= 0) order.Add(i);
            order.Sort((x, y) => st.Tray[x].Q.CompareTo(st.Tray[y].Q));
            var all = new List<Mv>();
            foreach (int i in order)
            {
                var t = st.Tray[i];
                var mine = new List<Mv>(); int cut = 0;
                foreach (var sh in t.Rots)
                    for (int r = 0; r <= n - sh.Height; r++)
                        for (int c = 0; c <= n - sh.Width; c++)
                        {
                            var a = new Cell(r, c);
                            if (!Fits(st, sh, a, t.Color, out bool coversFirst, first, out int matched)) continue;
                            var mv = new Mv { Slot = i, Shape = sh, Anchor = a, Matched = matched, First = coversFirst };
                            if (st.Any) { mv.Stored = matched == sh.Count && IsStoredStep(st, t.Q, sh, a); mine.Add(mv); continue; }
                            // Kayıtlı çözümdeki adım en önce: ipucunu izleyen oyuncu çözüm yolunda kalır, arama anında biter.
                            if (IsStoredStep(st, t.Q, sh, a)) { mine.Insert(0, mv); cut++; }
                            else if (coversFirst) mine.Insert(cut++, mv); else mine.Add(mv);
                        }
                // Kurtarma: desene en çok uyan yerleşim önce (kayıtlı adım, sonra tam uyan, sonra ilk boş hücreyi kapatan)
                if (st.Any && mine.Count > 1)
                    mine = mine.OrderByDescending(m => m.Stored).ThenByDescending(m => m.Matched * 100 / m.Shape.Count).ThenByDescending(m => m.First).ToList();
                // Düğümlü karolar ileride açılabilir: parçanın şu an yeri yoksa ama düğüm varsa çıkmaz sayma.
                // Fazla parça yoksa (kalan parça hücresi = boş hücre) her parça bir gün konmalı: yeri yoksa çıkmaz.
                if (mine.Count == 0 && st.Knots.Count == 0 && Exact(st)) return new List<Mv>();
                all.AddRange(mine);
            }
            return all;
        }

        /// <summary>
        /// Bölge budaması: her renkte birbirine bağlı boş hücre adası, o renkte kalan parçaların bazılarının boyut
        /// toplamı olarak yazılabilmeli (desene uyan parça tek renkli adanın içinde kalır). Yanlış yerleşim adaları
        /// doldurulamaz boyutlara böler; bu kontrol aramayı kat kat hızlandırır.
        /// </summary>
        private static bool RegionsFillable(St st)
        {
            int n = st.L.Size;
            var sizes = new Dictionary<string, List<int>>();
            void Add(string col, int k) { if (!sizes.TryGetValue(col, out var l)) sizes[col] = l = new List<int>(); l.Add(k); }
            foreach (var t in st.Tray) if (t.Q >= 0) Add(t.Color, t.Rots[0].Count);
            foreach (var q in st.Pending) { var d = st.L.Queue[q]; Add(d.Color, d.Shape.Count); }
            var reach = new Dictionary<string, bool[]>();
            bool[] Sums(string col)
            {
                if (reach.TryGetValue(col, out var b)) return b;
                b = new bool[n * n + 1]; b[0] = true;
                if (sizes.TryGetValue(col, out var l))
                    foreach (int k in l) for (int x = n * n; x >= k; x--) if (b[x - k]) b[x] = true;
                return reach[col] = b;
            }
            var seen = new bool[n, n];
            var stack = new Stack<Cell>();
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (seen[r, c] || !st.L.IsPlayable(r, c) || st.Occ[r, c]) continue;
                    string col = st.L.Motif[r, c];
                    if (col == null || col.IndexOf('|') >= 0) return true;
                    int size = 0;
                    seen[r, c] = true; stack.Push(new Cell(r, c));
                    while (stack.Count > 0)
                    {
                        var x = stack.Pop(); size++;
                        foreach (var nb in Mechanics.Neighbors(x))
                        {
                            if (nb.Row < 0 || nb.Col < 0 || nb.Row >= n || nb.Col >= n || seen[nb.Row, nb.Col]) continue;
                            if (!st.L.IsPlayable(nb.Row, nb.Col) || st.Occ[nb.Row, nb.Col] || st.L.Motif[nb.Row, nb.Col] != col) continue;
                            seen[nb.Row, nb.Col] = true; stack.Push(nb);
                        }
                    }
                    if (!Sums(col)[size]) return false;
                }
            return true;
        }

        private static bool IsStoredStep(St st, int q, Shape sh, Cell a)
        {
            if (st.L.Solution == null) return false;
            foreach (var step in st.L.Solution)
            {
                if (step.QueueIndex != q || step.Cells.Count != sh.Count) continue;
                foreach (var d in sh.Cells) if (!step.Cells.Contains(a.Offset(d))) goto next;
                return true;
                next:;
            }
            return false;
        }

        private static bool Exact(St st)
        {
            int cells = 0;
            foreach (var t in st.Tray) if (t.Q >= 0) cells += t.Rots[0].Count;
            foreach (var q in st.Pending) cells += st.L.Queue[q].Shape.Count;
            return cells == st.Free;
        }

        private static bool Fits(St st, Shape sh, Cell a, string color, out bool coversFirst, Cell? first, out int matched)
        {
            coversFirst = false; matched = 0;
            foreach (var d in sh.Cells)
            {
                int r = a.Row + d.Row, c = a.Col + d.Col;
                if (!st.L.IsPlayable(r, c) || st.Occ[r, c]) return false;
                var cell = new Cell(r, c);
                if (st.Knots.Contains(cell)) return false;
                if (st.L.Matches(r, c, color)) matched++;
                else if (!st.Any) return false;
                if (first.HasValue && first.Value.Equals(cell)) coversFirst = true;
            }
            return true;
        }

        /// <summary>
        /// Kurtarma budaması (renk yok): her bağlı boş ada, kalan parçaların bazılarının boyut toplamı olarak yazılabilmeli.
        /// Düğümlü karo adayı böler gibi görünse de sonradan açılır: düğüm varsa budama yapılmaz.
        /// </summary>
        private static bool RegionsFillableAny(St st)
        {
            if (st.Knots.Count > 0) return true;
            int n = st.L.Size;
            var b = new bool[n * n + 1]; b[0] = true;
            void Add(int k) { for (int x = n * n; x >= k; x--) if (b[x - k]) b[x] = true; }
            foreach (var t in st.Tray) if (t.Q >= 0) Add(t.Rots[0].Count);
            foreach (var q in st.Pending) Add(st.L.Queue[q].Shape.Count);
            var seen = new bool[n, n];
            var stack = new Stack<Cell>();
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (seen[r, c] || !st.L.IsPlayable(r, c) || st.Occ[r, c]) continue;
                    int size = 0;
                    seen[r, c] = true; stack.Push(new Cell(r, c));
                    while (stack.Count > 0)
                    {
                        var x = stack.Pop(); size++;
                        foreach (var nb in Mechanics.Neighbors(x))
                        {
                            if (nb.Row < 0 || nb.Col < 0 || nb.Row >= n || nb.Col >= n || seen[nb.Row, nb.Col]) continue;
                            if (!st.L.IsPlayable(nb.Row, nb.Col) || st.Occ[nb.Row, nb.Col]) continue;
                            seen[nb.Row, nb.Col] = true; stack.Push(nb);
                        }
                    }
                    if (!b[size]) return false;
                }
            return true;
        }

        private static Undo Apply(St st, Mv mv)
        {
            var u = new Undo { Was = st.Tray[mv.Slot] };
            st.Match += mv.Matched;
            foreach (var d in mv.Shape.Cells)
            {
                var t = mv.Anchor.Offset(d);
                st.Occ[t.Row, t.Col] = true;
                st.Free--;
                if (st.Knots.Count > 0)
                    foreach (var nb in Mechanics.Neighbors(t))
                        if (st.Knots.Remove(nb)) u.Unlocked.Add(nb);
            }
            if (st.Pending.Count > 0)
            {
                int q = st.Pending[0];
                st.Pending.RemoveAt(0);
                var def = st.L.Queue[q];
                st.Tray[mv.Slot] = Item(q, def.Shape, def.Color);
                u.Drew = true;
            }
            else st.Tray[mv.Slot] = new TrayItem { Q = -1 };
            return u;
        }

        private static void Revert(St st, Mv mv, Undo u)
        {
            if (u.Drew) st.Pending.Insert(0, st.Tray[mv.Slot].Q);
            st.Tray[mv.Slot] = u.Was;
            st.Match -= mv.Matched;
            foreach (var d in mv.Shape.Cells)
            {
                var t = mv.Anchor.Offset(d);
                st.Occ[t.Row, t.Col] = false;
                st.Free++;
            }
            foreach (var k in u.Unlocked) st.Knots.Add(k);
        }
    }
}
