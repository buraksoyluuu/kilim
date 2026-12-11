using System;
using System.Collections.Generic;
using System.Linq;

namespace Kilim.Core
{
    public sealed class PieceDef
    {
        public Shape Shape { get; }
        public string Color { get; }
        public PieceDef(Shape shape, string color) { Shape = shape; Color = color ?? ""; }
    }

    public sealed class SolutionStep
    {
        public int QueueIndex { get; }
        public IReadOnlyList<Cell> Cells { get; }
        public SolutionStep(int queueIndex, IReadOnlyList<Cell> cells) { QueueIndex = queueIndex; Cells = cells; }
    }

    /// <summary>Zorluk dalgası sınıfı (Tools/tier_levels.py yazar).</summary>
    public enum LevelTier { Easy, Normal, Hard, Boss, Extreme, Ultra }

    /// <summary>Bölüm verisi. Şema: Spec 1 §6.</summary>
    public sealed class LevelData
    {
        public const int MinPieceCells = 2;
        public const int MaxPieceCells = 6;

        public int Id { get; set; }
        public int Region { get; set; }
        public int Size { get; set; }
        public bool Boss { get; set; }
        public bool Tutorial { get; set; }
        public LevelTier Tier { get; set; } = LevelTier.Normal;
        public bool IsHardTier => Tier == LevelTier.Hard || Tier == LevelTier.Boss || Tier == LevelTier.Extreme || Tier == LevelTier.Ultra;
        public double PlayerWinRate { get; set; }
        public bool PerfectPossible { get; set; }
        /// <summary>2★ için gereken eşleşen hücre sayısı (stars.2).</summary>
        public int Star2Cells { get; set; }
        /// <summary>3★ için gereken eşleşen hücre sayısı (stars.3 = oynanabilir hücre).</summary>
        public int Star3Cells { get; set; }
        public bool[,] Blocked { get; set; }
        /// <summary>Hücrenin motif rengi. "" = blocked. Bölge 2'nin çift motifi "K|L" biçimindedir.</summary>
        public string[,] Motif { get; set; }
        public IReadOnlyList<PieceDef> Queue { get; set; }
        public IReadOnlyList<SolutionStep> Solution { get; set; }
        /// <summary>Sürpriz Desen (her 10 bölümde bir): tür (shapes, gold, giant, hole) ve görsel palet; normal bölümde null.</summary>
        public string SurpriseKind { get; set; }
        public string SurprisePalette { get; set; }
        public bool IsSurprise => !string.IsNullOrEmpty(SurpriseKind);
        /// <summary>Altın ilmekler: üstüne desene uyan parça gelirse bölüm sonunda ek coin (kural değiştirmez).</summary>
        public IReadOnlyList<Cell> Gold { get; set; } = Array.Empty<Cell>();

        public int PlayableCells
        {
            get
            {
                int n = 0;
                for (int r = 0; r < Size; r++)
                    for (int c = 0; c < Size; c++)
                        if (!Blocked[r, c]) n++;
                return n;
            }
        }

        public bool InBounds(int r, int c) => r >= 0 && c >= 0 && r < Size && c < Size;
        public bool IsPlayable(int r, int c) => InBounds(r, c) && !Blocked[r, c];

        /// <summary>Parça rengi hücrenin motifiyle eşleşiyor mu (çift motif "K|L" desteklenir).</summary>
        public bool Matches(int r, int c, string color)
        {
            if (string.IsNullOrEmpty(color) || !IsPlayable(r, c)) return false;
            var m = Motif[r, c];
            if (m == color) return true;
            return m.IndexOf('|') >= 0 && m.Split('|').Contains(color);
        }

        public static LevelTier ParseTier(string s, bool boss)
        {
            switch (s)
            {
                case "easy": return LevelTier.Easy;
                case "normal": return LevelTier.Normal;
                case "hard": return LevelTier.Hard;
                case "boss": return LevelTier.Boss;
                case "extreme": return LevelTier.Extreme;
                case "ultra": return LevelTier.Ultra;
                default: return boss ? LevelTier.Boss : LevelTier.Normal;
            }
        }

        public static string TierName(LevelTier t) => t.ToString().ToLowerInvariant();

        private static readonly string[] Wave = { "easy", "easy", "easy", "normal", "hard", "easy", "easy", "normal", "hard", "boss" };

        /// <summary>
        /// Dalga deseni (10'luk blok: E E E N H E E N H B); 1–15'te zor yok. Üstüne: her 20'nin 5'i (25, 45, 65…) EKSTRA ZOR,
        /// her 50'nin katı (50, 100, 150…) ULTRA ZOR. Tools/tier_levels.py ile aynı kural.
        /// </summary>
        public static LevelTier TierForId(int id)
        {
            if (id >= 50 && id % 50 == 0) return LevelTier.Ultra;
            if (id >= 45 && id % 20 == 5) return LevelTier.Extreme;   // ilk "aşırı zor" 45. bölümde (25 çok erkendi)
            var t = ParseTier(Wave[(id - 1) % 10], false);
            if (id <= 15 && (t == LevelTier.Hard || t == LevelTier.Boss)) t = LevelTier.Normal;
            return t;
        }

        /// <summary>
        /// Ezber bozucu varyant: aynı bölüm (zorluk, parça sayısı, çözülebilirlik aynı) farklı görünür. Tahta 8 simetriden
        /// biriyle döndürülür/aynalanır, renkler kendi aralarında yer değiştirir; parçalar ve kayıtlı çözüm aynı dönüşümle
        /// taşınır, yani bölüm her zaman çözülebilir kalır. variant = 0 → özgün bölüm.
        /// </summary>
        public LevelData Variant(int variant)
        {
            if (variant <= 0) return this;
            int t = 1 + (variant - 1) % 7;          // 1..7: özdeşlik hariç simetriler
            int n = Size;
            Cell Map(Cell c)
            {
                int r = c.Row, k = c.Col;
                if ((t & 4) != 0) k = n - 1 - k;     // aynala
                for (int i = 0; i < (t & 3); i++) { int nr = k; k = n - 1 - r; r = nr; }   // 90° döndür
                return new Cell(r, k);
            }
            // renk permütasyonu: bölümde geçen renkler döngüsel kaydırılır
            var colors = Queue.Select(q => q.Color).Where(c => !string.IsNullOrEmpty(c)).Distinct().OrderBy(c => c).ToList();
            var cmap = new Dictionary<string, string>();
            int shift = colors.Count > 1 ? 1 + (variant / 7) % (colors.Count - 1) : 0;
            for (int i = 0; i < colors.Count; i++) cmap[colors[i]] = colors[(i + shift) % colors.Count];
            string Col(string c) => string.IsNullOrEmpty(c) ? c : string.Join("|", c.Split('|').Select(x => cmap.TryGetValue(x, out var y) ? y : x));

            var blocked = new bool[n, n];
            var motif = new string[n, n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    var m = Map(new Cell(r, c));
                    blocked[m.Row, m.Col] = Blocked[r, c];
                    motif[m.Row, m.Col] = Col(Motif[r, c]);
                }
            var queue = Queue.Select(q => new PieceDef(Shape.From(q.Shape.Cells.Select(Map)), Col(q.Color))).ToList();
            var sol = Solution?.Select(st => new SolutionStep(st.QueueIndex, st.Cells.Select(Map).ToList())).ToList();
            return new LevelData
            {
                Id = Id, Region = Region, Size = Size, Boss = Boss, Tutorial = Tutorial, Tier = Tier, PlayerWinRate = PlayerWinRate,
                PerfectPossible = PerfectPossible, Star2Cells = Star2Cells, Star3Cells = Star3Cells,
                Blocked = blocked, Motif = motif, Queue = queue, Solution = sol,
                SurpriseKind = SurpriseKind, SurprisePalette = SurprisePalette, Gold = Gold.Select(Map).ToList(),
            };
        }

        /// <summary>Bölüm verisinin iç tutarlılığını kontrol eder; hata listesi döner (boş = geçerli).</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (Size < 3 || Size > 10) errors.Add($"size {Size} aralık dışı");
            int pieceCells = Queue.Sum(p => p.Shape.Count);
            if (pieceCells != PlayableCells) errors.Add($"parça hücresi {pieceCells} ≠ oynanabilir {PlayableCells}");
            if (Star3Cells != PlayableCells) errors.Add($"stars.3 {Star3Cells} ≠ oynanabilir {PlayableCells}");
            if (Star2Cells <= 0 || Star2Cells > Star3Cells) errors.Add($"stars.2 {Star2Cells} geçersiz");
            foreach (var p in Queue)
                // Spec 1 §2 "2–5" diyordu; bölüm 11, 12, 15'te 2×3 dikdörtgen (6) var → kural 2–6 olarak güncellendi.
                if (p.Shape.Count < MinPieceCells || p.Shape.Count > MaxPieceCells) errors.Add($"parça boyu {p.Shape.Count} geçersiz");
            for (int r = 0; r < Size; r++)
                for (int c = 0; c < Size; c++)
                    if (Blocked[r, c] != (Motif[r, c] == "")) errors.Add($"motif/blocked uyuşmuyor {r},{c}");
            foreach (var g in Gold)
                if (!IsPlayable(g.Row, g.Col)) errors.Add($"altın ilmek oynanamaz hücrede {g}");
            return errors;
        }
    }

    public static class LevelParser
    {
        /// <summary>Tek bölüm nesnesi ya da bölüm dizisi içeren JSON'u okur.</summary>
        public static List<LevelData> ParseMany(string json)
        {
            var root = MiniJson.Parse(json);
            if (root is List<object> arr) return arr.Select(o => FromObject((Dictionary<string, object>)o)).ToList();
            if (root is Dictionary<string, object> obj)
            {
                if (obj.TryGetValue("levels", out var lv) && lv is List<object> la)
                    return la.Select(o => FromObject((Dictionary<string, object>)o)).ToList();
                return new List<LevelData> { FromObject(obj) };
            }
            throw new FormatException("Bölüm JSON'u dizi ya da nesne olmalı");
        }

        public static LevelData FromObject(Dictionary<string, object> o)
        {
            int size = Int(o, "size");
            var blocked = new bool[size, size];
            if (o.TryGetValue("blocked", out var b) && b is List<object> bl)
                foreach (var cell in bl) { var c = ToCell(cell); blocked[c.Row, c.Col] = true; }

            var motif = new string[size, size];
            var mrows = (List<object>)o["motif"];
            if (mrows.Count != size) throw new FormatException("motif satır sayısı size ile uyuşmuyor");
            for (int r = 0; r < size; r++)
            {
                var row = (List<object>)mrows[r];
                if (row.Count != size) throw new FormatException("motif sütun sayısı size ile uyuşmuyor");
                for (int c = 0; c < size; c++) motif[r, c] = (string)row[c] ?? "";
            }

            var queue = ((List<object>)o["queue"]).Select(q =>
            {
                var qd = (Dictionary<string, object>)q;
                var shape = Shape.From(((List<object>)qd["shape"]).Select(ToCell));
                return new PieceDef(shape, (string)qd["color"]);
            }).ToList();

            var solution = new List<SolutionStep>();
            if (o.TryGetValue("solution", out var s) && s is List<object> sl)
                foreach (var step in sl)
                {
                    var st = (List<object>)step;
                    solution.Add(new SolutionStep(Convert.ToInt32(st[0]), ((List<object>)st[1]).Select(ToCell).ToList()));
                }

            var stars = o.TryGetValue("stars", out var so) ? (Dictionary<string, object>)so : new Dictionary<string, object>();
            var level = new LevelData
            {
                Id = Int(o, "id"),
                Region = o.ContainsKey("region") ? Int(o, "region") : 1,
                Size = size,
                Blocked = blocked,
                Motif = motif,
                Queue = queue,
                Solution = solution,
                Boss = o.TryGetValue("boss", out var bo) && bo is bool bb && bb,
                Tier = LevelData.ParseTier(o.TryGetValue("tier", out var tr) ? tr as string : null, o.TryGetValue("boss", out var bo2) && bo2 is bool bb2 && bb2),
                Tutorial = o.TryGetValue("tutorial", out var to) && to is bool tb && tb,
                PerfectPossible = o.TryGetValue("perfectPossible", out var pp) && pp is bool pb && pb,
                PlayerWinRate = o.TryGetValue("playerWinRate", out var wr) && wr is double wd ? wd : 0,
            };
            if (o.TryGetValue("surprise", out var su) && su is Dictionary<string, object> sd)
            {
                level.SurpriseKind = sd.TryGetValue("kind", out var sk) ? sk as string : null;
                level.SurprisePalette = sd.TryGetValue("palette", out var sp) ? sp as string : null;
            }
            if (o.TryGetValue("gold", out var go) && go is List<object> gl) level.Gold = gl.Select(ToCell).ToList();
            level.Star3Cells = stars.ContainsKey("3") ? Convert.ToInt32(stars["3"]) : level.PlayableCells;
            level.Star2Cells = stars.ContainsKey("2") ? Convert.ToInt32(stars["2"]) : (int)Math.Ceiling(level.PlayableCells * 0.6);
            return level;
        }

        private static int Int(Dictionary<string, object> o, string k) => Convert.ToInt32(o[k]);
        private static Cell ToCell(object o)
        {
            var l = (List<object>)o;
            return new Cell(Convert.ToInt32(l[0]), Convert.ToInt32(l[1]));
        }
    }
}
