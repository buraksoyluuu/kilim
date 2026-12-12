// Yerel bildirimler (com.unity.mobile.notifications, birleşik API). Plan Core'da: NotificationPlanner.
// Arka plana geçerken tüm planlı bildirimler silinip yeniden kurulur; açılışta bildirim kaynaklı derin bağlantı okunur.
using System;
using System.Collections;
using Kilim.Core;
using UnityEngine;
#if KILIM_NOTIF
using Unity.Notifications;
#if UNITY_ANDROID
using Unity.Notifications.Android;
#elif UNITY_IOS
using Unity.Notifications.iOS;
#endif
#endif

namespace Kilim.Game
{
    public static class Push
    {
        private static bool _init;

        public static void Init()
        {
#if KILIM_NOTIF
            if (_init) return;
            var args = NotificationCenterArgs.Default;
            args.AndroidChannelId = "kilim";
            args.AndroidChannelName = "Kilim";
            args.AndroidChannelDescription = Loc.T("Can, günlük desen ve yarış hatırlatmaları");
            NotificationCenter.Initialize(args);
            _init = true;
#endif
        }

        /// <summary>Sistem izni (Android 13+, iOS). İlk kazanılan bölümden sonra bir kez sorulur.</summary>
        public static IEnumerator RequestPermission(Action<bool> done)
        {
#if KILIM_NOTIF
            Init();
            var r = NotificationCenter.RequestPermission();
            if (r.Status == NotificationsPermissionStatus.RequestPending) yield return r;
            done?.Invoke(r.Status == NotificationsPermissionStatus.Granted);
#else
            done?.Invoke(false);
            yield break;
#endif
        }

        /// <summary>Sistem izni şu an verili mi (Android 12 ve altı: her zaman).</summary>
        public static bool Permitted
        {
            get
            {
#if KILIM_NOTIF && UNITY_ANDROID && !UNITY_EDITOR
                Init();
                return AndroidNotificationCenter.UserPermissionToPost == PermissionStatus.Allowed;
#elif KILIM_NOTIF && UNITY_IOS && !UNITY_EDITOR
                Init();
                var st = iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus;
                return st == AuthorizationStatus.Authorized || st == AuthorizationStatus.Provisional || st == AuthorizationStatus.Ephemeral;
#else
                return false;
#endif
            }
        }

        /// <summary>Sistem izni daha önce reddedildi mi (sistem bir daha sormaz; ayarlara yönlendirilir).</summary>
        public static bool Denied
        {
            get
            {
#if KILIM_NOTIF && UNITY_ANDROID && !UNITY_EDITOR
                var st = AndroidNotificationCenter.UserPermissionToPost;
                return st == PermissionStatus.DeniedDontAskAgain || st == PermissionStatus.NotificationsBlockedForApp;
#elif KILIM_NOTIF && UNITY_IOS && !UNITY_EDITOR
                return iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus == AuthorizationStatus.Denied;
#else
                return false;
#endif
            }
        }

        public static void OpenSettings()
        {
#if KILIM_NOTIF && UNITY_ANDROID && !UNITY_EDITOR
            AndroidNotificationCenter.OpenNotificationSettings();
#elif KILIM_NOTIF && UNITY_IOS && !UNITY_EDITOR
            iOSNotificationCenter.OpenNotificationSettings();
#endif
        }

        /// <summary>Durum metni (ayarlar ekranı): açık, izin bekliyor ya da sistemden kapalı.</summary>
        public static string State(PlayerProfile p) =>
            !p.Notifications ? "off" : Permitted ? "on" : Denied ? "blocked" : "ask";

        /// <summary>QA/destek: birkaç saniye sonra Nine'den deneme bildirimi (izin varsa).</summary>
        public static void Test(int seconds = 6)
        {
#if KILIM_NOTIF
            Init();
            NotificationCenter.ScheduleNotification(new Notification
            {
                Identifier = 999,
                Title = "🧶 " + Loc.T("Nine seni çağırıyor"),
                Text = Loc.T("Tezgâh boş kalmasın, bir bölüm daha oynayalım."),
                Data = "home|Story|9",
            }, new NotificationDateTimeSchedule(DateTime.Now.AddSeconds(seconds)));
#endif
        }

        /// <summary>Planı kurar ve tetik zamanlarını profile yazar (açılmayanları saymak için). İzin yoksa plan kurulmaz.</summary>
        public static void Reschedule(Meta m)
        {
#if KILIM_NOTIF
            if (m == null) return;
            Init();
            NotificationCenter.CancelAllScheduledNotifications();
            if (!Permitted) { m.Profile.NotifFires = ""; return; }
            var gameNow = m.Clock.UtcNow + m.Clock.LocalOffset;
            var plan = NotificationPlanner.Plan(m);
            foreach (var n in plan)
            {
                var when = DateTime.Now + (n.FireLocal - gameNow);   // oyun yerel saati → cihaz saati
                NotificationCenter.ScheduleNotification(new Notification
                {
                    Identifier = n.Id,
                    Title = "🧶 " + Loc.T(n.Title),
                    Text = Loc.T(n.Body),
                    Data = n.Deeplink + "|" + n.Kind + "|" + n.Variant,   // açılınca ölçüm: hangi tür, hangi metin
                }, new NotificationDateTimeSchedule(when));
            }
            NotificationPlanner.Remember(m.Profile, plan);
#endif
        }

        public static void ClearDelivered()
        {
#if KILIM_NOTIF
            if (!_init) return;
            NotificationCenter.CancelAllDeliveredNotifications();
#endif
        }

        private static string _lastHandled;

        /// <summary>
        /// Oturum başında (açılış ya da arka plandan dönüş) çağrılır. Bildirime dokunularak gelindiyse verisini
        /// (link|tür|metin) verir, gelinmediyse null. Aynı bildirim aynı süreçte iki kez işlenmez.
        /// </summary>
        public static IEnumerator ConsumeOpened(Action<string> done)
        {
#if KILIM_NOTIF
            Init();
            var q = NotificationCenter.QueryLastRespondedNotification();
            yield return q;
            string data = null;
            if (q.State == Unity.Notifications.QueryLastRespondedNotificationState.HaveRespondedNotification)
            {
                var key = q.Notification.Identifier + ":" + q.Notification.Data;
                if (key != _lastHandled) { _lastHandled = key; data = q.Notification.Data; }
            }
            done?.Invoke(data);
#else
            done?.Invoke(null);
            yield break;
#endif
        }
    }
}
