using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Kilim.Core
{
    /// <summary>
    /// Bölüm üretici (haftalık paketler ve sonsuz mod aynı kodu kullanır). Desen kilim gibi simetrik halkalardır
    /// (elmas / kare / çapraz); her renk bölgesi 2–5 hücrelik parçalara bölünür. Parçaların kendi yerleri kayıtlı
    /// çözümdür; kuyruk sırasıyla yerleştirildiğinde tahta tam dolar, bu yüzden her üretilen bölüm çözülebilir.
    /// Doğrulama: LevelData.Validate + çözüm oynatma (GameSession). Deterministik: aynı (id, seed) aynı bölüm.
    /// </summary>
    public static class LevelGenerator
    {
        private static readonly string[] Palette = { "K", "L", "S", "Z", "M" };

        public static LevelTier TierFor(int id) => LevelData.TierForId(id);

        /// <summary>Tek deneme: üretemezse null.</summary>
        public static LevelData TryGenerate(int id, int seed)
        {
            var rng = new Random(unchecked(id * 7919 + seed * 104729));
            var tier = TierFor(id);
            int size = tier == LevelTier.Ultra ? 9 : tier == LevelTier.Extreme || tier == LevelTier.Boss ? 8 : tier == LevelTier.Hard ? 7 : rng.Next(6, 8);
            var blocked = new bool[size, size];
            // köşeler kapalı (kilim çerçevesi); tek boyda bazen merkez de
            blocked[0, 0] = blocked[0, size - 1] = blocked[size - 1, 0] = blocked[size - 1, size - 1] = true;
            if (size % 2 == 1 && rng.Next(3) == 0) blocked[size / 2, size / 2] = true;

            int ncol = tier == LevelTier.Easy ? 2 : tier == LevelTier.Normal ? 3 : tier == LevelTier.Ultra ? 5 : tier == LevelTier.Extreme ? rng.Next(4, 6) : rng.Next(3, 5);
            var colors = Palette.OrderBy(_ => rng.Next()).Take(ncol).ToArray();
            int kind = rng.Next(3);
            double c0 = (size - 1) / 2.0;
            int band = tier == LevelTier.Ultra || tier == LevelTier.Extreme ? 1 : rng.Next(1, 3);   // ince halkalar: daha çok renk sınırı
            var motif = new string[size, size];
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                {
                    if (blocked[r, c]) { motif[r, c] = ""; continue; }
                    double dr = Math.Abs(r - c0), dc = Math.Abs(c - c0);
                    double d = kind == 0 ? dr + dc : kind == 1 ? Math.Max(dr, dc) : Math.Min(dr, dc) * 2 + Math.Abs(dr - dc) * 0.5;
                    int ring = (int)Math.Floor(d / band);
                    motif[r, c] = colors[ring % ncol];
                }

            return Build(id, size, blocked, motif, tier, rng);
        }

        /// <summary>
        /// Elle çizilmiş desenden bölüm (etkinlik bölümleri): satırlar eşit uzunlukta kare; '.' kapalı hücre, harf renk.
        /// Aynı parçalama ve doğrulama kullanılır; üretemezse null (başka tohum denenir).
        /// </summary>
        public static LevelData FromMotif(int id, string[] rows, LevelTier tier, int seed)
        {
            int size = rows.Length;
            if (size < 5 || rows.Any(r => r.Length != size)) return null;
            var blocked = new bool[size, size];
            var motif = new string[size, size];
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                {
                    blocked[r, c] = rows[r][c] == '.';
                    motif[r, c] = blocked[r, c] ? "" : rows[r][c].ToString();
                }
            var rng = new Random(unchecked(id * 7919 + seed * 104729));
            var level = Build(id, size, blocked, motif, tier, rng);
            if (level != null) level.Region = 1;   // görsel ve müzik ilk bölgeninki
            return level;
        }

        private static LevelData Build(int id, int size, bool[,] blocked, string[,] motif, LevelTier tier, Random rng)
        {
            // renk bölgelerini parçalara böl
            int maxPiece = tier == LevelTier.Easy ? 4 : tier == LevelTier.Ultra || tier == LevelTier.Extreme ? 6 : 5;
            var owner = new int[size, size];
            for (int r = 0; r < size; r++) for (int c = 0; c < size; c++) owner[r, c] = -1;
            var pieces = new List<List<Cell>>();
            var order = new List<Cell>();
            for (int r = 0; r < size; r++) for (int c = 0; c < size; c++) if (!blocked[r, c]) order.Add(new Cell(r, c));
            order = order.OrderBy(_ => rng.Next()).ToList();
            IEnumerable<Cell> Nb(Cell x)
            {
                if (x.Row > 0) yield return new Cell(x.Row - 1, x.Col);
                if (x.Row < size - 1) yield return new Cell(x.Row + 1, x.Col);
                if (x.Col > 0) yield return new Cell(x.Row, x.Col - 1);
                if (x.Col < size - 1) yield return new Cell(x.Row, x.Col + 1);
            }
            foreach (var start in order)
            {
                if (owner[start.Row, start.Col] >= 0) continue;
                string col = motif[start.Row, start.Col];
                int target = rng.Next(2, maxPiece + 1);
                var piece = new List<Cell> { start };
                owner[start.Row, start.Col] = pieces.Count;
                while (piece.Count < target)
                {
                    var cand = piece.SelectMany(Nb).Where(n => !blocked[n.Row, n.Col] && owner[n.Row, n.Col] < 0 && motif[n.Row, n.Col] == col).Distinct().ToList();
                    if (cand.Count == 0) break;
                    var pick = cand[rng.Next(cand.Count)];
                    owner[pick.Row, pick.Col] = pieces.Count;
                    piece.Add(pick);
                }
                pieces.Add(piece);
            }
            // tek hücreli parçaları aynı renkli komşu parçaya kat (≤ 6)
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].Count != 1) continue;
                var cell = pieces[i][0];
                int into = Nb(cell).Where(n => !blocked[n.Row, n.Col] && motif[n.Row, n.Col] == motif[cell.Row, cell.Col])
                                   .Select(n => owner[n.Row, n.Col]).Where(o => o != i && pieces[o].Count > 0 && pieces[o].Count < LevelData.MaxPieceCells)
                                   .DefaultIfEmpty(-1).First();
                if (into < 0) return null;
                pieces[into].Add(cell);
                owner[cell.Row, cell.Col] = into;
                pieces[i].Clear();
            }
            // Kuyruk sırası: tahtayı satır satır izler, komşu parçalar rastgele yer değiştirir (en fazla 1 adım).
            // Böylece en üstteki boş hücreyi kapatan parça hep tezgâhta (4) olur — ezber değil, okuma gerektirir.
            pieces = pieces.Where(p => p.Count > 0)
                .OrderBy(p => p.Min(c => c.Row * size + c.Col)).ToList();
            // Ekstra/ultra: 2 adımlık karıştırma (tezgâh 4 olduğundan çözülebilirlik korunur) — sıra daha az tahmin edilir
            int win = tier == LevelTier.Ultra || tier == LevelTier.Extreme ? 2 : 1;
            for (int i = 0; i + win < pieces.Count; i++)
                if (rng.Next(2) == 0) { var t = pieces[i]; pieces[i] = pieces[i + win]; pieces[i + win] = t; i += win; }

            var queue = pieces.Select(p => new PieceDef(Shape.From(p), motif[p[0].Row, p[0].Col])).ToList();
            var sol = pieces.Select((p, i) => new SolutionStep(i, p.ToList())).ToList();
            var level = new LevelData
            {
                Id = id, Region = (id - 1) / 20 + 1, Size = size, Blocked = blocked, Motif = motif, Queue = queue, Solution = sol,
                Tier = tier, Boss = tier == LevelTier.Boss || tier == LevelTier.Ultra, PerfectPossible = true,
            };
            level.Star3Cells = level.PlayableCells;
            level.Star2Cells = (int)Math.Ceiling(level.PlayableCells * 0.6);
            return Verify(level) ? level : null;
        }

        /// <summary>Çözücü doğrulaması: veri tutarlı ve kayıtlı çözüm oynatılınca kazanılıyor.</summary>
        public static bool Verify(LevelData level)
        {
            if (level == null || level.Validate().Count > 0 || level.Queue.Count < 3) return false;
            var s = new GameSession(level);
            foreach (var step in level.Solution)
            {
                int slot = -1;
                for (int i = 0; i < GameSession.TraySlots; i++) if (s.Tray[i] != null && s.Tray[i].QueueIndex == step.QueueIndex) { slot = i; break; }
                if (slot < 0) return false;
                var target = Shape.From(step.Cells);
                int guard = 0;
                while (!s.Tray[slot].Shape.Equals(target) && guard++ < 4) s.Rotate(slot);
                if (!s.Tray[slot].Shape.Equals(target)) return false;
                int mr = step.Cells.Min(c => c.Row), mc = step.Cells.Min(c => c.Col);
                if (!s.Place(slot, new Cell(mr, mc)).Success) return false;
            }
            return s.State == SessionState.Won;
        }

        /// <summary>Sonsuz mod: seed = bölüm no; başarısızsa sonraki seed, toplam süre sınırı (ms).</summary>
        public static LevelData Endless(int id, int budgetMs = 2000)
        {
            var sw = Stopwatch.StartNew();
            for (int seed = 0; sw.ElapsedMilliseconds < budgetMs; seed++)
            {
                var l = TryGenerate(id, seed);
                if (l != null) return l;
            }
            return null;
        }
    }

    /// <summary>Haftalık bölüm paketi: manifest (sürüm, sha256) ve paket gövdesi; doğrulama ve okuma.</summary>
    public static class LevelPacks
    {
        public sealed class Manifest
        {
            public int Version;
            public int FirstId;
            public int Count;
            public string Sha256 = "";
            public string Url = "";
        }

        public static Manifest ParseManifest(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return null;
            return new Manifest
            {
                Version = Data.Int(d, "version"), FirstId = Data.Int(d, "firstId"), Count = Data.Int(d, "count"),
                Sha256 = Data.Str(d, "sha256", ""), Url = Data.Str(d, "url", ""),
            };
        }

        public static string Sha256Hex(byte[] data)
        {
            using (var h = SHA256.Create())
                return string.Concat(h.ComputeHash(data).Select(b => b.ToString("x2")));
        }

        /// <summary>Paket baytları manifestteki özetle aynı mı ve içerik geçerli mi; değilse null (gömülü bölümlerle devam).</summary>
        public static List<LevelData> VerifyAndParse(Manifest m, byte[] data)
        {
            if (m == null || data == null || data.Length == 0) return null;
            if (!string.Equals(Sha256Hex(data), m.Sha256, StringComparison.OrdinalIgnoreCase)) return null;
            try
            {
                var list = LevelParser.ParseMany(Encoding.UTF8.GetString(data));
                if (list.Count != m.Count) return null;
                for (int i = 0; i < list.Count; i++)
                    if (list[i].Id != m.FirstId + i || !LevelGenerator.Verify(list[i])) return null;
                return list;
            }
            catch (Exception) { return null; }
        }

        /// <summary>Bölümü oyunun okuduğu JSON şemasına yazar (paket aracı için).</summary>
        public static Dictionary<string, object> ToJson(LevelData l)
        {
            var blocked = new List<object>();
            var motif = new List<object>();
            for (int r = 0; r < l.Size; r++)
            {
                var row = new List<object>();
                for (int c = 0; c < l.Size; c++) { row.Add(l.Motif[r, c] ?? ""); if (l.Blocked[r, c]) blocked.Add(new List<object> { r, c }); }
                motif.Add(row);
            }
            return new Dictionary<string, object>
            {
                { "id", l.Id }, { "region", l.Region }, { "size", l.Size }, { "blocked", blocked }, { "motif", motif },
                { "queue", l.Queue.Select(q => (object)new Dictionary<string, object> {
                    { "shape", q.Shape.Cells.Select(c => (object)new List<object> { c.Row, c.Col }).ToList() }, { "color", q.Color } }).ToList() },
                { "solution", l.Solution.Select(s => (object)new List<object> { s.QueueIndex, s.Cells.Select(c => (object)new List<object> { c.Row, c.Col }).ToList() }).ToList() },
                { "stars", new Dictionary<string, object> { { "2", l.Star2Cells }, { "3", l.Star3Cells } } },
                { "boss", l.Boss }, { "tier", LevelData.TierName(l.Tier) }, { "tutorial", false }, { "perfectPossible", true },
            };
        }
    }
}
