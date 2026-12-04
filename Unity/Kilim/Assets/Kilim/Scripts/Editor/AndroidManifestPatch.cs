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
        }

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
