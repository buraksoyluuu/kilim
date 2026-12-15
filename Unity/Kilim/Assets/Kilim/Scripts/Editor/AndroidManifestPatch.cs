// Firebase varsayılanları: yaş kapısı ve rıza ekranından önce Analytics toplamaz (FirebaseAnalyticsSink açar).
#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Kilim.EditorTools
{
    public sealed class AndroidManifestPatch : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;
        private const string Ns = "http://schemas.android.com/apk/res/android";

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var file = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(file)) return;
            var doc = new XmlDocument();
            doc.Load(file);
            var app = doc.SelectSingleNode("/manifest/application") as XmlElement;
            if (app == null) return;
            Meta(doc, app, "firebase_analytics_collection_enabled", "false");
            Meta(doc, app, "google_analytics_default_allow_analytics_storage", "false");
            Meta(doc, app, "google_analytics_default_allow_ad_storage", "false");
            Meta(doc, app, "google_analytics_default_allow_ad_user_data", "false");
            Meta(doc, app, "google_analytics_default_allow_ad_personalization_signals", "false");
            // Meta: rızadan önce otomatik olay kaydı ve reklam kimliği toplama yok.
            Meta(doc, app, "com.facebook.sdk.AutoLogAppEventsEnabled", "false");
            Meta(doc, app, "com.facebook.sdk.AutoInitEnabled", "false");   // FB.Init rızadan sonra
            var tokenFile = Path.Combine(Directory.GetCurrentDirectory(), "meta_sdk.txt");
            var token = File.Exists(tokenFile) ? File.ReadAllText(tokenFile).Trim() : "";
            if (token.Length > 0)
            {
                Meta(doc, app, "com.facebook.sdk.ApplicationId", "fb" + BuildScript.MetaAppId);   // "fb" öneki: sayı değil metin okunsun
                Meta(doc, app, "com.facebook.sdk.ClientToken", token);
            }
            Meta(doc, app, "com.facebook.sdk.AdvertiserIDCollectionEnabled", "false");
            // Bildirimler: Android 13+ izni, telefon yeniden başlayınca planın korunması (Unity Mobile Notifications bunu okur)
            Perm(doc, "android.permission.POST_NOTIFICATIONS");
            Perm(doc, "android.permission.RECEIVE_BOOT_COMPLETED");
            Meta(doc, app, "reschedule_notifications_on_restart", "true");
            // Paylaşım (16.12): önbellekteki ekran görüntüsünü diğer uygulamalara güvenle vermek için FileProvider
            SharePaths(path);
            if (doc.SelectSingleNode("/manifest/application/provider[@*[local-name()='authorities' and contains(., 'kilimshare')]]") == null)
            {
                var prov = doc.CreateElement("provider");
                prov.SetAttribute("name", Ns, "androidx.core.content.FileProvider");
                prov.SetAttribute("authorities", Ns, "${applicationId}.kilimshare");
                prov.SetAttribute("exported", Ns, "false");
                prov.SetAttribute("grantUriPermissions", Ns, "true");
                var md = doc.CreateElement("meta-data");
                md.SetAttribute("name", Ns, "android.support.FILE_PROVIDER_PATHS");
                md.SetAttribute("resource", Ns, "@xml/kilim_share_paths");
                prov.AppendChild(md);
                app.AppendChild(prov);
            }
            // Android 11+ paket görünürlüğü: Facebook SDK'nın uyardığı <queries> tanımı.
            var root = doc.DocumentElement;
            if (root.SelectSingleNode("queries") == null)
            {
                var q = doc.CreateElement("queries");
                foreach (var pkg in new[] { "com.facebook.katana", "com.facebook.orca" })
                {
                    var pe = doc.CreateElement("package");
                    pe.SetAttribute("name", Ns, pkg);
                    q.AppendChild(pe);
                }
                root.AppendChild(q);
            }
            doc.Save(file);
            WriteFirebaseResources(path);
        }

        private static void SharePaths(string path)
        {
            var dir = Path.Combine(path, "src", "main", "res", "xml");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "kilim_share_paths.xml"),
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<paths>\n  <cache-path name=\"share\" path=\"share/\" />\n  <external-cache-path name=\"share_ext\" path=\"share/\" />\n</paths>\n");
        }

        private static void Perm(XmlDocument doc, string name)
        {
            var root = doc.DocumentElement;
            foreach (XmlNode n in root.SelectNodes("uses-permission"))
                if (n is XmlElement e && e.GetAttribute("name", Ns) == name) return;
            var p = doc.CreateElement("uses-permission");
            p.SetAttribute("name", Ns, name);
            root.PrependChild(p);
        }

        /// <summary>
        /// google-services.json → res/values/google-services.xml (Gradle google-services eklentisinin yaptığı iş).
        /// Firebase Unity bunu editörde üretir; CI'da üretilmediği için Android'de "Default FirebaseApp failed to initialize" oluyordu.
        /// Uygulamanın paket adına uyan istemci seçilir.
        /// </summary>
        private static void WriteFirebaseResources(string path)
        {
            var json = Path.Combine(UnityEngine.Application.dataPath, "google-services.json");
            if (!File.Exists(json)) return;
            var pkg = UnityEditor.PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            var cfg = UnityEngine.JsonUtility.FromJson<GServices>(File.ReadAllText(json));
            GClient client = null;
            foreach (var c in cfg.client) if (c.client_info.android_client_info.package_name == pkg) client = c;
            if (client == null) throw new System.Exception("google-services.json içinde " + pkg + " paketi yok");
            var key = client.api_key != null && client.api_key.Length > 0 ? client.api_key[0].current_key : "";
            var dir = Path.Combine(path, "src", "main", "res", "values");
            Directory.CreateDirectory(dir);
            string Esc(string v) => System.Security.SecurityElement.Escape(v ?? "");
            File.WriteAllText(Path.Combine(dir, "google-services.xml"),
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n" +
                $"  <string name=\"google_app_id\" translatable=\"false\">{Esc(client.client_info.mobilesdk_app_id)}</string>\n" +
                $"  <string name=\"gcm_defaultSenderId\" translatable=\"false\">{Esc(cfg.project_info.project_number)}</string>\n" +
                $"  <string name=\"google_api_key\" translatable=\"false\">{Esc(key)}</string>\n" +
                $"  <string name=\"google_crash_reporting_api_key\" translatable=\"false\">{Esc(key)}</string>\n" +
                $"  <string name=\"project_id\" translatable=\"false\">{Esc(cfg.project_info.project_id)}</string>\n" +
                $"  <string name=\"google_storage_bucket\" translatable=\"false\">{Esc(cfg.project_info.storage_bucket)}</string>\n" +
                "</resources>\n");
            UnityEngine.Debug.Log("[Build] google-services.xml yazıldı: " + pkg);
        }

        [System.Serializable] private class GServices { public GProject project_info; public GClient[] client; }
        [System.Serializable] private class GProject { public string project_number; public string project_id; public string storage_bucket; }
        [System.Serializable] private class GClient { public GInfo client_info; public GKey[] api_key; }
        [System.Serializable] private class GInfo { public string mobilesdk_app_id; public GAndroid android_client_info; }
        [System.Serializable] private class GAndroid { public string package_name; }
        [System.Serializable] private class GKey { public string current_key; }

        private static void Meta(XmlDocument doc, XmlElement app, string name, string value)
        {
            foreach (XmlNode n in app.SelectNodes("meta-data"))
                if (n is XmlElement e && e.GetAttribute("name", Ns) == name) { e.SetAttribute("value", Ns, value); return; }
            var m = doc.CreateElement("meta-data");
            m.SetAttribute("name", Ns, name);
            m.SetAttribute("value", Ns, value);
            app.AppendChild(m);
        }
    }
}
#endif
