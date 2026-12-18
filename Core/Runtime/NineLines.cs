using System.Collections.Generic;

namespace Kilim.Core
{
    /// <summary>Nine'nin sesli sözlerinin yazısı (altyazı). Tools/nine_voice/game_lines.json ile birebir aynı olmalı (test: VOICE-LINES).</summary>
    public static class NineLines
    {
        public static readonly Dictionary<string, Dictionary<string, string[]>> All = new Dictionary<string, Dictionary<string, string[]>>
        {
            ["tr"] = new Dictionary<string, string[]>
            {
                ["welcome"] = new[] { "Hoş geldin evladım! Gel hele, tezgâh seni bekliyo.", "Ooo, geldin mi guzum? Hadi bakalım, bugün ne dokuyak?", "Hoş geldin yavrum. Bi çay koydum, gel otur hele." },
                ["win"] = new[] { "Aferin sana be! Ne güzel dokumuşun.", "Hah şöyle! Elinden geliyo valla." },
                ["stars3"] = new[] { "Eyvallah be! Üç yıldız ha? Benim torunum işte!", "Maşallah guzum, maşallah! Gözüm gönlüm açıldı.", "Ay ay ay! Şu desene bak hele, tıpkı benim gençliğimdekiler gibi." },
                ["stuck"] = new[] { "Hiç üzülme evladım, Nine burda, birlikte yaparık.", "Dur hele, telaş etme. Bi daha bakak, olur o.", "Olur böyle şeyler guzum, kilim de bi günde dokunmaz." },
                ["room"] = new[] { "Oda pırıl pırıl oldu! Ellerine sağlık evladım.", "Ooo, ne güzel olmuş burası! Allah razı olsun guzum." },
                ["timeup"] = new[] { "Süre bitti ama dert etme, sen bitir onu, acele yok.", "Saat doldu ama olsun, yavaş yavaş bitir hele." },
                ["guide"] = new[] { "Gel hele, ben göstereyim. Parlayan yere koy bakıyım.", "Bak guzum, şuraya koyacan, gerisi kolay." },
            },
            ["en"] = new Dictionary<string, string[]>
            {
                ["welcome"] = new[] { "Welcome back, sweetheart! Come, the loom is waiting for you.", "Oh, there you are, dear! What shall we weave today?", "Welcome, my dear. I've just made some tea, come and sit with me." },
                ["win"] = new[] { "Well done, dear! Such lovely weaving.", "That's it! You've got the knack for it." },
                ["stars3"] = new[] { "Three stars? Oh my, that's my grandchild!", "Oh, well done, dear! That warms my heart.", "Oh my, look at that pattern! Just like the ones I wove when I was young." },
                ["stuck"] = new[] { "Don't you worry, dear. Grandma's here, we'll do it together.", "Easy now, no rush. Let's take another look.", "These things happen, sweetheart. A kilim isn't woven in a day." },
                ["room"] = new[] { "The room is sparkling! Bless your hands, dear.", "Oh, how lovely it looks in here! Thank you, sweetheart." },
                ["timeup"] = new[] { "Time's up, but never mind. Finish it, there's no hurry.", "The clock ran out, but that's alright. Take it slowly." },
                ["guide"] = new[] { "Come, let me show you. Put it on the glowing spot.", "Look, dear, it goes right there. The rest is easy." },
            },
        };

        public static string Text(string lang, string key, int index)
        {
            if (!All.TryGetValue(lang == "tr" ? "tr" : "en", out var d) || !d.TryGetValue(key, out var a) || index < 0 || index >= a.Length) return null;
            return a[index];
        }
    }
}
