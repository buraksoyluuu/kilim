namespace Kilim.Core
{
    /// <summary>
    /// Sayıya gelen Türkçe ekler. Ek, sayının OKUNUŞUNA göre değişir ("%3'ünden", "%6'sından", "%20'sinden", "%40'ından");
    /// sabit "'inden" yazınca çoğu sayıda yanlış okunuyordu (17.12 videosu: "%23'inden", "%67'inden").
    /// </summary>
    public static class TrText
    {
        // Son okunan kelime: birler basamağı 0 değilse o rakam; 0 ise onlar basamağı; 100 "yüz".
        private static readonly string[] Ones = { "", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz" };
        private static readonly string[] Tens = { "", "on", "yirmi", "otuz", "kırk", "elli", "altmış", "yetmiş", "seksen", "doksan" };

        /// <summary>Sayının son okunan kelimesi ("23" → "üç", "40" → "kırk", "100" → "yüz", "0" → "sıfır").</summary>
        public static string LastWord(int n)
        {
            n = System.Math.Abs(n);
            if (n == 0) return "sıfır";
            if (n % 10 != 0) return Ones[n % 10];
            if (n % 100 != 0) return Tens[n / 10 % 10];
            if (n % 1000 != 0) return "yüz";
            if (n % 1000000 != 0) return "bin";
            return "milyon";
        }

        private static char LastVowel(string w)
        {
            for (int i = w.Length - 1; i >= 0; i--) if ("aeıioöuü".IndexOf(w[i]) >= 0) return w[i];
            return 'e';
        }

        private static bool EndsWithVowel(string w) => w.Length > 0 && "aeıioöuü".IndexOf(w[w.Length - 1]) >= 0;
        private static bool EndsVoiceless(string w) => w.Length > 0 && "fstkçşhp".IndexOf(w[w.Length - 1]) >= 0;

        /// <summary>Dar ünlü (ı/i/u/ü) büyük ünlü uyumuna göre.</summary>
        private static char Narrow(char v) => v == 'a' || v == 'ı' ? 'ı' : v == 'e' || v == 'i' ? 'i' : v == 'o' || v == 'u' ? 'u' : 'ü';
        private static char Wide(char v) => "aıou".IndexOf(v) >= 0 ? 'a' : 'e';

        /// <summary>"…'inden / 'sinden / 'ünden / 'undan / 'ından" (iyelik + çıkma): "Oyuncuların %23'ünden iyisin".</summary>
        public static string OfFrom(int n)
        {
            var w = LastWord(n);
            char nv = Narrow(LastVowel(w)), wv = Wide(LastVowel(w));
            return "'" + (EndsWithVowel(w) ? "s" : "") + nv + "nd" + wv + "n";
        }

        /// <summary>"…'desin / 'dasın / 'tesin / 'tasın" (bulunma + 2. tekil): "ilk %5'tesin".</summary>
        public static string InYouAre(int n)
        {
            var w = LastWord(n);
            char nv = Narrow(LastVowel(w)), wv = Wide(LastVowel(w));
            return "'" + (EndsVoiceless(w) ? "t" : "d") + wv + "s" + (wv == 'a' ? 'ı' : 'i') + "n";
        }
    }
}
