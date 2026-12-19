using System;
using Kilim.Core;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Mağaza puanlama penceresi (0.6.0). Kendi sorumuz yok: Apple'ın (StoreKit) ve Google'ın (Play In-App Review)
    /// oyun içinde açılan kendi penceresi doğrudan istenir; gösterilip gösterilmeyeceğine mağaza karar verir (kota).
    /// Yalnız mutlu anlarda çağrılır (oda tamamlandı, sıralamada yükseldi) ve ReviewPolicy izin verirse.
    /// Ayarlardaki "Bizi puanla" düğmesi pencereyi değil mağaza sayfasını açar (kota dolunca düğme boşa basmasın).
    /// </summary>
    public static class StoreReview
    {
        public const string IosUrl = "itms-apps://itunes.apple.com/app/id6838868701?action=write-review";
        public const string AndroidUrl = "market://details?id=com.kilimgames.kilim";
        public const string WebAndroidUrl = "https://play.google.com/store/apps/details?id=com.kilimgames.kilim";

        /// <summary>Mutlu an: kurallar uygunsa kısa bir gecikmeyle (kutlama bitsin) sistem penceresini ister.</summary>
        public static void TryAsk(App app, string moment, float delay = 1.2f)
        {
            if (app?.Profile == null) return;
            app.DelayGlobal(delay, () =>
            {
                // O anda başka pencere (bildirim izni, sandık, teklif) açıksa bu sefer sorma; sayaç da işlemez
                if (app.Nav.HasModal || Coach.Running || Coach.Suppress) return;
                if (!ReviewPolicy.Due(app.Profile, app.Config, app.Clock.UtcNow, DateTime.UtcNow.ToString("yyyy-MM-dd"))) return;
                ReviewPolicy.MarkAsked(app.Profile, app.Clock.UtcNow);
                app.Save();
                app.Analytics.Track("review_request", ("moment", moment), ("level", app.Profile.CurrentLevel), ("n", app.Profile.ReviewAskCount));
                Request();
            });
        }

        private static void Request()
        {
#if UNITY_IOS && !UNITY_EDITOR
            try { UnityEngine.iOS.Device.RequestStoreReview(); } catch (Exception e) { Debug.LogWarning("[Kilim][Review] " + e.Message); }
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var factory = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory");
                var mgr = factory.CallStatic<AndroidJavaObject>("create", act);
                var req = mgr.Call<AndroidJavaObject>("requestReviewFlow");
                req.Call<AndroidJavaObject>("addOnCompleteListener", new TaskDone(t =>
                {
                    if (!t.Call<bool>("isSuccessful")) { Debug.Log("[Kilim][Review] istek olmadı"); return; }
                    var info = t.Call<AndroidJavaObject>("getResult");
                    var flow = mgr.Call<AndroidJavaObject>("launchReviewFlow", act, info);
                    flow.Call<AndroidJavaObject>("addOnCompleteListener", new TaskDone(_ => Debug.Log("[Kilim][Review] akış bitti")));
                }));
            }
            catch (Exception e) { Debug.LogWarning("[Kilim][Review] " + e.Message); }
#else
            Debug.Log("[Kilim][Review] (editör/test) puanlama penceresi istenirdi");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private sealed class TaskDone : AndroidJavaProxy
        {
            private readonly Action<AndroidJavaObject> _done;
            public TaskDone(Action<AndroidJavaObject> done) : base("com.google.android.gms.tasks.OnCompleteListener") { _done = done; }
            public void onComplete(AndroidJavaObject task) { try { _done(task); } catch (Exception e) { Debug.LogWarning("[Kilim][Review] " + e.Message); } }
        }
#endif

        /// <summary>Ayarlardaki "Bizi puanla": mağaza sayfası (yorum yazma bölümü).</summary>
        public static void OpenStorePage(App app)
        {
            app.Analytics.Track("review_store_page", ("level", app.Profile.CurrentLevel));
#if UNITY_IOS
            Application.OpenURL(IosUrl);
#else
            Application.OpenURL(AndroidUrl);
#endif
        }
    }
}
