using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Text;
using Kilim.Core;

// Haftalık paket aracı (Core.Tests içinde: dotnet run --project Core.Tests -- pack <sürüm>)
//: sürüm v → bölümler 161 + 50·(v−1) … (dalga deseni korunur), üretici + çözücü doğrulaması,
// Backend/worker/public/levels/pack/{v}.json ve manifest.json (sha256, sürüm). Python çözücüyle ikinci doğrulama CI'da.
public static class PackTool
{
    public static int Run(string[] args)
    {
        // "hard <çıktı.json> id..." : gömülü ekstra/ultra bölümleri üretici ile yeniden üret (8×8 / 9×9, çok renk, düğüm)
        if (args.Length > 1 && args[0] == "hard")
        {
            var ids = args.Skip(2).Select(int.Parse).ToList();
            var list = ids.Select(id => (object)LevelPacks.ToJson(LevelGenerator.Endless(id, 10000))).ToList();
            File.WriteAllText(args[1], MiniJson.Serialize(list));
            Console.WriteLine($"{ids.Count} zor bölüm üretildi");
            return 0;
        }
        int v = args.Length > 0 ? int.Parse(args[0]) : 1;
        int per = args.Length > 1 ? int.Parse(args[1]) : 50;
        int embedded = args.Length > 2 ? int.Parse(args[2]) : 160;
        string outDir = args.Length > 3 ? args[3] : "Backend/worker/public/levels";
        int first = embedded + 1 + per * (v - 1);
        var levels = Enumerable.Range(first, per).Select(id =>
        {
            var l = LevelGenerator.Endless(id, 5000);
            if (l == null) throw new Exception($"bölüm {id} üretilemedi");
            return l;
        }).ToList();
        var json = MiniJson.Serialize(levels.Select(l => (object)LevelPacks.ToJson(l)).ToList());
        var bytes = new UTF8Encoding(false).GetBytes(json);
        var sha = LevelPacks.Sha256Hex(bytes);
        Directory.CreateDirectory(Path.Combine(outDir, "pack"));
        File.WriteAllBytes(Path.Combine(outDir, "pack", $"{v}.json"), bytes);
        var manifest = MiniJson.Serialize(new System.Collections.Generic.Dictionary<string, object>
        {
            { "version", v }, { "firstId", first }, { "count", per }, { "sha256", sha }, { "url", $"/levels/pack/{v}" },
            { "tiers", levels.GroupBy(l => LevelData.TierName(l.Tier)).ToDictionary(g => g.Key, g => (object)g.Count()) },
        });
        File.WriteAllText(Path.Combine(outDir, "manifest.json"), manifest);
        Console.WriteLine($"paket {v}: {first}–{first + per - 1}, sha256 {sha}");
        return 0;
    }
}
