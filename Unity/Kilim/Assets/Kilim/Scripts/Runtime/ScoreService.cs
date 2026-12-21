using System;
using System.Collections.Generic;
using Kilim.Core;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Usta Puanı istemcisi: bölüm kazanınca sonucu sunucuya yollar (puanı sunucu hesaplar), son özeti profilde
    /// önbellekler, ekranlara "değişti" haberi verir. Çevrimdışıyken aynı formülle tahmini puan gösterilir.
    /// Haftalık ödül ana ekranda bir kez istenir. Uzak ayar: score_on.
    /// </summary>
    public sealed class ScoreService
    {
        private readonly App _app;
        /// <summary>Son bilinen özet (profil önbelleğinden; profil yeniden yüklenince/silinince doğru kalır).</summary>
        public ScoreSummary Summary => _app.Profile == null ? null : ScoreSummary.From(_app.Profile.ScoreCache);
        /// <summary>Son gönderimin sonucu (kazanma ekranı dinler). null: bekleniyor / çevrimdışı.</summary>
        public ScoreSummary LastResult { get; private set; }
        public int LastEstimate { get; private set; }
        public bool Pending { get; private set; }
        public event Action Changed;

        public ScoreService(App app) { _app = app; }

        public bool On => _app.Config.ScoreOn;
        /// <summary>18 yaş altı ya da yaşı bilinmeyen: takma adı yalnız hazır listeden seçer.</summary>
        public bool Minor => _app.Profile.Age != AgeBand.Adult;

        private void Store(ScoreSummary s)
        {
            if (s == null || _app.Profile == null) return;
            _app.Profile.ScoreCache = s.ToJson();
            // Sıralama bildirimi: oynamazsa rakibin geçeceği an (bildirim planı arka plana geçerken bunu kullanır)
            _app.Profile.RankChaseNick = s.ChaseNick ?? "";
            _app.Profile.RankChaseAtMs = s.ChaseInMin > 0 && !string.IsNullOrEmpty(s.ChaseNick)
                ? Data.ToMs(_app.Clock.UtcNow) + s.ChaseInMin * 60_000L : 0;
            _app.Save();
            Changed?.Invoke();
        }

        /// <summary>Bölüm kazanıldı: tahmini puan hemen, gerçek sonuç sunucudan.</summary>
        public void SubmitWin(LevelRun run, int stars)
        {
            if (!On) return;
            LastResult = null;
            LastEstimate = run.IsDaily ? (int)Math.Round(120.0 * stars / 3) : ScoreRules.LevelPoints(run.Level.Id, stars, run.HintsUsed, run.Attempt);
            Pending = true;
            var body = new Dictionary<string, object>
            {
                { "level", run.Level.Id }, { "stars", stars }, { "hints", run.HintsUsed }, { "attempt", run.Attempt },
                { "minor", Minor }, { "tz", _app.Backend.Tz },
            };
            if (run.IsDaily) body["daily"] = _app.Clock.LocalNow().ToString("yyyy-MM-dd");
#if KILIM_QA
            body["qa"] = true;   // emülatör/test APK'sı gerçek sıralamaya yazmaz
#endif
            _app.Backend.Score("POST", "/score", body, r =>
            {
                Pending = false;
                var s = ScoreSummary.From(r);
                if (Data.Str(r, "status") != "ok") s.Gained = 0;
                LastResult = s;
                Store(s);
                _app.Analytics.Track("score_submit", ("level", run.Level.Id), ("gained", s.Gained), ("rank", s.Rank), ("players", s.Players));
            }, () => { Pending = false; Changed?.Invoke(); });
        }

        /// <summary>Takma ad kaydet. done(true) kabul edildi; done(false) uygunsuz ya da bağlantı yok.</summary>
        /// <summary>Adı kaydeder. done(null) = oldu; aksi hâlde "taken" (başkasının), "invalid" (süzgeç) ya da "net".</summary>
        public void SetNick(string nick, Action<string> done)
        {
            if (!On) { done?.Invoke("net"); return; }
            _app.Backend.Score("POST", "/score/nick", new Dictionary<string, object> { { "nick", nick }, { "minor", Minor } }, r =>
            {
                string st = Data.Str(r, "status");
                bool ok = st == "ok";
                _app.Analytics.Track("nick_set", ("ok", ok ? 1 : 0), ("status", st ?? ""));
                if (ok) { _app.Profile.NickAsked = true; ApplyNickLocally(Data.Str(r, "nick") ?? nick); _app.Save(); Refresh(() => done?.Invoke(null)); }
                else done?.Invoke(st == "taken" ? "taken" : st == "invalid" ? "invalid" : "net");
            }, () => done?.Invoke("net"));
        }

        /// <summary>Yeni ad sunucu cevabını beklemeden önbellekteki tabloya da yazılır (kart ve satırlar hemen güncellenir).</summary>
        private void ApplyNickLocally(string nick)
        {
            var raw = _app.Profile.ScoreCache;
            if (raw == null) return;
            raw["nick"] = nick;
            raw["nickSet"] = true;
            void Rows(object list) { if (list is List<object> l) foreach (var o in l) if (o is Dictionary<string, object> r && Data.Bool(r, "me")) r["nick"] = nick; }
            Rows(raw.TryGetValue("around", out var a) ? a : null);
            if (raw.TryGetValue("boards", out var bs) && bs is Dictionary<string, object> boards)
                foreach (var b in boards.Values)
                    if (b is Dictionary<string, object> bd) { Rows(bd.TryGetValue("around", out var x) ? x : null); Rows(bd.TryGetValue("top", out var y) ? y : null); }
            Changed?.Invoke();
        }

        public void Refresh(Action done = null)
        {
            if (!On) { done?.Invoke(); return; }
#if KILIM_QA
            // Test APK'sı sıralamaya yazmadığından sunucu onu tanımaz: son "yazılsaydı" özeti ekranda kalsın (görsel sınama)
            if (Summary != null && Summary.Total > 0) { done?.Invoke(); return; }
#endif
            _app.Backend.Score("GET", $"/score?tz={_app.Backend.Tz}", null, r => { Store(ScoreSummary.From(r)); done?.Invoke(); }, () => done?.Invoke());
        }

        /// <summary>Geçen haftanın ödülü (ana ekranda, haftada bir kez sorulur).</summary>
        public void ClaimWeekly(Action<int, int, bool> granted)
        {
            if (!On || !_app.Config.ScoreWeeklyPrizesOn) return;
            string thisWeek = WeekId(_app.Clock.LocalNow());
            if (_app.Profile.ScoreClaimedWeek == thisWeek) return;
            _app.Backend.Score("POST", "/score/claim", new Dictionary<string, object> { { "tz", _app.Backend.Tz } }, r =>
            {
                _app.Profile.ScoreClaimedWeek = thisWeek;   // sonuç ne olursa olsun bu hafta tekrar sorma
                if (Data.Str(r, "status") == "ok")
                {
                    int coins = Data.Int(r, "coins");
                    _app.Meta.Wallet.AddCoins(coins);
                    if (Data.Bool(r, "frame")) _app.Profile.Cosmetics.Add("frame-usta");
                    _app.Analytics.Track("score_week_prize", ("coins", coins), ("top", Data.Int(r, "top")));
                    granted?.Invoke(coins, Data.Int(r, "top"), Data.Bool(r, "frame"));
                }
                _app.Save();
            }, null);
        }

        public static string WeekId(DateTime local)
        {
            int dow = ((int)local.DayOfWeek + 6) % 7;
            return local.Date.AddDays(-dow).ToString("yyyy-MM-dd");
        }

        /// <summary>"12.480 oyuncu arasında 1.034." ya da az oyuncuda "Oyuncuların %80'inden iyisin".</summary>
        public static string RankLine(ScoreSummary s)
        {
            if (s == null || s.Total <= 0) return Loc.T("Bölüm kazandıkça Usta Puanı topla");
            if (s.ShowRank) return Loc.T($"{Fmt.N(s.Players)} oyuncu arasında {Fmt.N(s.Rank)}.");
            int better = Mathf.Clamp(100 - s.Percentile, 0, 99);
            // Ek sayının okunuşuna göre: "%23'ünden", "%67'sinden", "%40'ından" (eskiden hep "'inden" yazıyordu)
            return better > 0 ? Loc.T($"Oyuncuların %{better}{TrText.OfFrom(better)} iyisin") : Loc.T("Sıralamaya girdin, yukarı tırman!");
        }
    }
}
