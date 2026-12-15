using System;

namespace Kilim.Core
{
    public sealed class LivesConfig
    {
        public int Max = 5;
        /// <summary>Her can ayrı dolar: bir canın dolma süresi (dakika). Uzak ayar: lives_refill_min.</summary>
        public double RefillMinutes = 30;
        /// <summary>Canları coin ile hemen doldurma bedeli.</summary>
        public int RefillCoins = 900;
        /// <summary>Bu bölüme kadar (dahil) kaybetmek can götürmez (öğrenme dönemi; config: lives_free_until).</summary>
        public int FreeUntilLevel = 12;   // ilk 12 bölüm koruma altında (15.12: 20'den indi; 13–20 arası ilk gerçek "az kaldı" anları, ilk tıkanma yine bağışlanır)
    }

    /// <summary>
    /// Can sistemi (Candy Crush mantığı): bölüme başlamak 1 can harcar, kazanınca can geri verilir. Böylece
    /// kaybetmek, pes etmek ya da oyundan çıkmak 1 cana mal olur (uygulamayı kapatıp kaçmak da). Can 0 ise
    /// bölüm başlamaz; her can RefillMinutes dakikada bir dolar. Hemen oynamak için: coin, satın alma ya da ödüllü reklam (+1).
    /// Günün Deseni can harcamaz. Saat geri alınırsa sayaç baştan başlar (hile koruması; saat sunucudan doğrulanır).
    /// </summary>
    public sealed class Lives
    {
        private readonly PlayerProfile _p;
        private readonly IClock _clock;
        public LivesConfig Config { get; }

        public Lives(PlayerProfile p, IClock clock, LivesConfig cfg)
        {
            _p = p;
            _clock = clock;
            Config = cfg;
        }

        private DateTime Now => _clock.UtcNow;
        private TimeSpan RefillSpan => TimeSpan.FromMinutes(Math.Max(1, Config.RefillMinutes));

        /// <summary>Geçen süre kadar can ekler (her RefillSpan'de 1). LivesSinceUtc = sıradaki canın sayacının başlangıcı.</summary>
        private void Tick()
        {
            if (_p.Lives >= Config.Max) { _p.Lives = Config.Max; _p.LivesSinceUtc = 0; return; }
            var now = Now;
            if (_p.LivesSinceUtc <= 0 || _p.LivesSinceUtc > now.Ticks) { _p.LivesSinceUtc = now.Ticks; return; } // saat geri alındıysa baştan
            long span = RefillSpan.Ticks;
            long gained = (now.Ticks - _p.LivesSinceUtc) / span;
            if (gained <= 0) return;
            _p.Lives = (int)Math.Min(Config.Max, _p.Lives + gained);
            _p.LivesSinceUtc = _p.Lives >= Config.Max ? 0 : _p.LivesSinceUtc + gained * span;
        }

        public int Count { get { Tick(); return _p.Lives; } }
        public bool IsFull => Count >= Config.Max || Unlimited;
        public bool CanPlay => Unlimited || Count > 0;

        /// <summary>Sınırsız can: yalnızca süreli (Altın Yol ödülü, 7 gün paketi, alan tamamlama hediyesi).</summary>
        // Altın Yol artık sezon boyu sınırsız can vermez (ekonomi zararı); sınırsız can yalnızca süreli (ödül/7 gün paketi).
        public bool Unlimited => _p.UnlimitedLivesUntilMs > Data.ToMs(Now);

        public TimeSpan UnlimitedLeft => _p.UnlimitedLivesUntilMs > Data.ToMs(Now) ? Data.FromMs(_p.UnlimitedLivesUntilMs) - Now : TimeSpan.Zero;

        /// <summary>Süreli sınırsız can verir (var olan süreye eklenir).</summary>
        public void GrantUnlimited(TimeSpan span)
        {
            var start = _p.UnlimitedLivesUntilMs > Data.ToMs(Now) ? Data.FromMs(_p.UnlimitedLivesUntilMs) : Now;
            _p.UnlimitedLivesUntilMs = Data.ToMs(start + span);
        }

        /// <summary>Sıradaki canın dolmasına kalan süre (dolu ise sıfır).</summary>
        public TimeSpan NextIn
        {
            get
            {
                Tick();
                if (_p.Lives >= Config.Max) return TimeSpan.Zero;
                var left = new DateTime(_p.LivesSinceUtc, DateTimeKind.Utc) + RefillSpan - Now;
                return left < TimeSpan.Zero ? TimeSpan.Zero : left;
            }
        }

        /// <summary>Tüm canların dolmasına kalan süre.</summary>
        public TimeSpan FullIn
        {
            get
            {
                var next = NextIn;
                if (next == TimeSpan.Zero) return TimeSpan.Zero;
                return next + TimeSpan.FromTicks(RefillSpan.Ticks * Math.Max(0, Config.Max - _p.Lives - 1));
            }
        }

        /// <summary>Bölüm başı: 1 can harcar. Can yoksa false.</summary>
        public bool TryConsume()
        {
            Tick();
            if (Unlimited) return true;   // sınırsız canda harcanmaz
            if (_p.Lives <= 0) return false;
            if (_p.Lives >= Config.Max || _p.LivesSinceUtc <= 0) _p.LivesSinceUtc = Now.Ticks; // sayaç ilk eksilmede başlar
            _p.Lives--;
            return true;
        }

        /// <summary>Kazanınca harcanan can iade edilir (sınırsız canda zaten harcanmadı).</summary>
        public void Refund() { if (!Unlimited) Add(1); }

        public void Add(int n)
        {
            Tick();
            _p.Lives = Math.Min(Config.Max, _p.Lives + n);
            if (_p.Lives >= Config.Max) _p.LivesSinceUtc = 0;
        }

        public void Refill() { _p.Lives = Config.Max; _p.LivesSinceUtc = 0; }

        public bool TryRefillWithCoins(Wallet w)
        {
            if (IsFull || !w.TrySpend(Config.RefillCoins)) return false;
            Refill();
            return true;
        }
    }
}
