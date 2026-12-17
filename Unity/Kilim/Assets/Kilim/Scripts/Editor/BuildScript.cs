using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace Kilim.EditorTools
{
    /// <summary>
    /// Tek tık build: proje ayarlarını (paket kimliği, ikon, yön, IL2CPP, giriş sistemi) koddan uygular,
    /// sahne yoksa oluşturur, APK/AAB ya da Xcode projesi üretir. CI (GameCI buildMethod) ve menü aynı yolu kullanır.
    /// Menü: Kilim › Build …
    /// </summary>
    public static class BuildScript
    {
        public const string BundleId = "app.kilim.game";            // iOS (App Store'da kayıtlı)
        public const string AndroidPackage = "com.kilimgames.kilim"; // Google Play (app.kilim.game Play'de başkasında)
        public const string ProductName = "Kilim";
        public const string Company = "Burak Soylu";
        private const string ScenePath = "Assets/Kilim/Scenes/Main.unity";

        [MenuItem("Kilim/Proje ayarlarını uygula")]
        public static void Configure()
        {
            PlayerSettings.companyName = Company;
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, AndroidPackage);
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, BundleId);
            var version = Environment.GetEnvironmentVariable("KILIM_VERSION");
            PlayerSettings.bundleVersion = string.IsNullOrEmpty(version) ? "0.5.8" : version;   // 0.5.6 incelemede: yeni yüklemeler 0.5.7
            int build = int.TryParse(Environment.GetEnvironmentVariable("KILIM_BUILD"), out var b) ? b : 1;
            PlayerSettings.Android.bundleVersionCode = build;
            PlayerSettings.iOS.buildNumber = build.ToString();

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.statusBarHidden = true;

            // Android: IL2CPP + ARM64 (Play zorunluluğu), min API 24
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Boyut (13.12): IL2CPP kodu boyuta göre üretilir, kullanılmayan kod "Low" seviyede ayıklanır (SDK'lar link.xml ile korunur)
            foreach (var nt in new[] { UnityEditor.Build.NamedBuildTarget.Android, UnityEditor.Build.NamedBuildTarget.iOS })
            {
                PlayerSettings.SetIl2CppCodeGeneration(nt, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
                PlayerSettings.SetManagedStrippingLevel(nt, ManagedStrippingLevel.Low);
            }
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36; // Play: hedef API ≥ 36
            ConfigureAndroidSymbols();
            // iOS
            PlayerSettings.iOS.targetOSVersionString = "15.0";   // Firebase iOS 12+ en az iOS 15 ister
            // Yalnızca iPhone: iPad'de uyumluluk modunda çalışır, App Store iPad ekran görüntüsü istemez.
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            var team = Environment.GetEnvironmentVariable("APPLE_TEAM_ID");
            PlayerSettings.iOS.appleDeveloperTeamID = string.IsNullOrEmpty(team) ? "3UTU4G8NGA" : team;

            ConfigureAds();
            ConfigureFacebook();
            ConfigureNotifications();
            SetActiveInputHandlingBoth();
            SetIcon();
            SetSplash();
            EnsureScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[Kilim] Proje ayarları uygulandı");
        }

        public const string MetaAppId = "1822939382264357";

        /// <summary>Meta SDK (CI'da Tools/fb_sdk.py ile açılır). App ID sabit; Client Token CI secret'ından
        /// Unity/Kilim/meta_sdk.txt'ye yazılır (depoda yok). SDK yoksa sessizce atlanır. Otomatik olay kaydı ve reklam kimliği
        /// toplama kapalı: rızadan sonra MetaAnalyticsSink açar.</summary>
        private static void ConfigureFacebook()
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Facebook.Unity.Settings.FacebookSettings")).FirstOrDefault(x => x != null);
            if (t == null) { Debug.Log("[Kilim] Facebook SDK yok, Meta atlandı"); return; }
            var tokenFile = Path.Combine(Directory.GetCurrentDirectory(), "meta_sdk.txt");
            var token = File.Exists(tokenFile) ? File.ReadAllText(tokenFile).Trim() : "";
            void Set(string name, object v)
            {
                var pr = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (pr != null && pr.CanWrite) pr.SetValue(null, v); else Debug.LogWarning("[Kilim] FacebookSettings." + name + " yok");
            }
            Set("AppIds", new System.Collections.Generic.List<string> { MetaAppId });
            Set("AppLabels", new System.Collections.Generic.List<string> { "Kilim" });
            Set("ClientTokens", new System.Collections.Generic.List<string> { token });
            Set("AutoLogAppEventsEnabled", false);
            Set("AdvertiserIDCollectionEnabled", false);
            var inst = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as UnityEngine.Object;
            if (inst != null) EditorUtility.SetDirty(inst);
            Debug.Log($"[Kilim] Meta SDK ayarlandı (token {(token.Length > 0 ? "var" : "YOK")})");
        }

        /// <summary>Play "yerel hata ayıklama sembolü yok" uyarısı: sembol tablosunu AAB içine koy (Unity 6, yansıma ile; API yoksa atla).</summary>
        private static void ConfigureAndroidSymbols()
        {
            try
            {
                var ubs = Type.GetType("UnityEditor.Android.UserBuildSettings, UnityEditor.Android.Extensions");
                var ds = ubs?.GetNestedType("DebugSymbols");
                var lvl = ds?.GetProperty("level");
                var fmt = ds?.GetProperty("format");
                if (lvl != null) lvl.SetValue(null, Enum.Parse(lvl.PropertyType, "SymbolTable"));
                if (fmt != null) fmt.SetValue(null, Enum.Parse(fmt.PropertyType, "IncludeInBundle"));
                Debug.Log($"[Build] Android symbols: {(lvl != null ? "ok" : "api yok")}");
            }
            catch (Exception e) { Debug.LogWarning("[Build] Android symbols atlandı: " + e.Message); }
        }

        /// <summary>
        /// AdMob uygulama kimliği (GoogleMobileAdsSettings, internal → yansıma). Kaynak: Resources/ads.json
        /// (CI, ADMOB_* secret'larından yazar; android_app, ios_app, *_rewarded, *_interstitial). Yoksa Google test kimlikleri.
        /// </summary>
        private static void ConfigureAds()
        {
            const string path = "Assets/Kilim/Resources/ads.json";
            var json = File.Exists(path) ? File.ReadAllText(path) : "";
            string Get(string k, string test)
            {
                var m = System.Text.RegularExpressions.Regex.Match(json, "\"" + k + "\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value : test;
            }
            var t = Type.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings, GoogleMobileAds.Editor");
            var inst = t?.GetMethod("LoadInstance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.Invoke(null, null);
            if (inst == null) { Debug.LogWarning("[Kilim] GoogleMobileAdsSettings bulunamadı"); return; }
            t.GetProperty("GoogleMobileAdsAndroidAppId").SetValue(inst, Get("android_app", "ca-app-pub-3940256099942544~3347511713"));
            t.GetProperty("GoogleMobileAdsIOSAppId").SetValue(inst, Get("ios_app", "ca-app-pub-3940256099942544~1458002511"));
            EditorUtility.SetDirty((UnityEngine.Object)inst);
            Debug.Log($"[Kilim] AdMob: {(json.Contains("android_app") ? "gerçek kimlikler" : "test kimlikleri")}");
        }

        /// <summary>iOS bildirim izni açılışta değil, ilk kazanılan bölümden sonra istenir (Push.RequestPermission).</summary>
        private static void ConfigureNotifications()
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
                .FirstOrDefault(x => x.FullName == "Unity.Notifications.NotificationSettings+iOSSettings");
            var prop = t?.GetProperty("RequestAuthorizationOnAppLaunch");
            if (prop == null) { Debug.LogWarning("[Kilim] Bildirim ayarı bulunamadı"); return; }
            prop.SetValue(null, false);
            Debug.Log("[Kilim] iOS bildirim izni: açılışta sorulmaz");
        }

        /// <summary>UI olay sistemi eski giriş modülünü kullanıyor: Active Input Handling = Both (2).</summary>
        private static void SetActiveInputHandlingBoth()
        {
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps == null) return;
            var so = new SerializedObject(ps);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue == 2) return;
            prop.intValue = 2;
            so.ApplyModifiedProperties();
        }

        private static void SetIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Kilim/Art/icon_1024.png");
            if (icon == null) return;
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        /// <summary>
        /// Açılış: "Made with Unity" kapalı (Unity 6'da her lisansta serbest). Arka plan simgenin mavisi;
        /// iOS sistem açılış ekranı simgenin kendisi (kenarları maviye eritilmiş) → oyun içi açılış aynı sahneden sürer.
        /// </summary>
        private static void SetSplash()
        {
            var blue = new Color(18 / 255f, 44 / 255f, 108 / 255f, 1f);
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = blue;
            var launch = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Kilim/Art/launch_ios.png");
            try
            {
                if (launch != null)
                {
                    PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
                    PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhonePortraitImage);
                    // Unity ikisini de ister; yoksa varsayılan (siyah) açılışa düşer. Oyun dikey: yatay için aynı görsel.
                    PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhoneLandscapeImage);
                }
                var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
                if (ps != null && ps.Length > 0)
                {
                    var so = new SerializedObject(ps[0]);
                    foreach (var n in new[] { "iOSLaunchScreenBackgroundColor", "iOSLaunchScreeniPhoneBackgroundColor" })
                    {
                        var pr = so.FindProperty(n);
                        if (pr != null) { pr.colorValue = blue; Debug.Log("[Kilim] açılış rengi: " + n); }
                    }
                    foreach (var n in new[] { "iOSLaunchScreenFillPct", "iOSLaunchScreeniPhoneFillPct" })
                    {
                        var pr = so.FindProperty(n);
                        if (pr != null) pr.floatValue = 100f;
                    }
                    so.ApplyModifiedProperties();
                }
            }
            catch (Exception e) { Debug.LogWarning("[Kilim] iOS açılış ekranı ayarlanamadı: " + e.Message); }
        }

        /// <summary>Oyun App.Boot ile kendini kurar; build için boş bir sahne yeterli.</summary>
        private static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("Kilim/Build Android APK (telefona doğrudan kurulum)")]
        public static void BuildAndroidApk() => BuildAndroid(false);

        [MenuItem("Kilim/Build Android AAB (Google Play)")]
        public static void BuildAndroidAab() => BuildAndroid(true);

        [MenuItem("Kilim/Build iOS (Xcode projesi)")]
        public static void BuildIos() => Build(BuildTarget.iOS, "build/iOS/Kilim");

        private static void BuildAndroid(bool aab)
        {
            EditorUserBuildSettings.buildAppBundle = aab;
            var ks = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH");
            if (!string.IsNullOrEmpty(ks))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ks;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_NAME");
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_PASS");
            }
            Build(BuildTarget.Android, aab ? "build/Android/Kilim.aab" : "build/Android/Kilim.apk");
        }

        /// <summary>CI giriş noktası: -customBuildTarget ya da GameCI'nin -buildTarget argümanına göre.</summary>
        public static void BuildFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            var target = Arg("-buildTarget") ?? Arg("-customBuildTarget") ?? "Android";
            var output = Arg("-customBuildPath");
            if (target.Equals("iOS", StringComparison.OrdinalIgnoreCase)) Build(BuildTarget.iOS, output ?? "build/iOS/Kilim");
            else
            {
                // GameCI: -androidExportType androidAppBundle → AAB; imza anahtarı -androidKeystore* argümanlarıyla gelir.
                bool aab = (Arg("-androidExportType") ?? "").Equals("androidAppBundle", StringComparison.OrdinalIgnoreCase)
                           || Environment.GetEnvironmentVariable("KILIM_AAB") == "1";
                EditorUserBuildSettings.buildAppBundle = aab;
                var ks = Arg("-androidKeystoreName");
                if (!string.IsNullOrEmpty(ks) && File.Exists(ks))
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = Path.GetFullPath(ks);
                    PlayerSettings.Android.keystorePass = Arg("-androidKeystorePass");
                    PlayerSettings.Android.keyaliasName = Arg("-androidKeyaliasName");
                    PlayerSettings.Android.keyaliasPass = Arg("-androidKeyaliasPass");
                    Debug.Log("[Kilim] Kalıcı yükleme anahtarıyla imzalanıyor");
                }
                else if (aab) throw new Exception("AAB için imza anahtarı gerekli (ANDROID_SIGNING secret'ı)");
                Build(BuildTarget.Android, output ?? (aab ? "build/Android/Kilim.aab" : "build/Android/Kilim.apk"));
            }
        }

        private static void Build(BuildTarget target, string path)
        {
            Configure();
            // CI: GameCI -androidVersionCode verir (her build'de artan sayı, Play aynı kodu iki kez kabul etmez).
            var cl = Environment.GetCommandLineArgs();
            int vi = Array.IndexOf(cl, "-androidVersionCode");
            if (vi >= 0 && vi + 1 < cl.Length && int.TryParse(cl[vi + 1], out var vcode) && vcode > 0)
                PlayerSettings.Android.bundleVersionCode = vcode;
            // Test APK'sı (Play'e gitmez) emülatörde de çalışsın diye x86_64 de içerir; AAB yalnız ARM64.
            if (target == BuildTarget.Android && !EditorUserBuildSettings.buildAppBundle)
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
            // Oyun kendi build numarasını bilsin (zorunlu güncelleme). iOS'ta CFBundleVersion'ı fastlane TestFlight
            // sırasına göre değiştirdiği için oradan okunmaz; CI sıra numarası iki platformda da aynıdır.
            int ciBuild = int.TryParse(Environment.GetEnvironmentVariable("KILIM_BUILD"), out var kb) ? kb : PlayerSettings.Android.bundleVersionCode;
            File.WriteAllText("Assets/Kilim/Resources/build_info.txt", ciBuild.ToString());
            AssetDatabase.ImportAsset("Assets/Kilim/Resources/build_info.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
                // Test APK'sı (Play'e gitmez): emülatör testleri için QA kancası (KILIM_QA). AAB ve iOS'ta yok.
                extraScriptingDefines = target == BuildTarget.Android && !EditorUserBuildSettings.buildAppBundle ? new[] { "KILIM_QA" } : null,
            });
            Debug.Log($"[Kilim] Build {target}: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB → {path}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

#if UNITY_IOS
        /// <summary>Info.plist: şifreleme beyanı (TestFlight her yüklemede sormasın) ve ATT açıklaması.</summary>
        [PostProcessBuild(100)]
        public static void OnPostprocess(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            // İzin metinleri uygulama diliyle aynı olmalı (App Review 4.0): temel dil İngilizce, Türkçe InfoPlist.strings ile.
            plist.root.SetString("CFBundleDevelopmentRegion", "en");
            var locs = plist.root.CreateArray("CFBundleLocalizations");
            locs.AddString("en"); locs.AddString("tr");
            plist.root.SetString("NSUserTrackingUsageDescription", AttTextEn);
            // Firebase: yaş kapısı ve rıza ekranından önce hiçbir şey toplanmaz; uygulama açar (FirebaseAnalyticsSink).
            plist.root.SetBoolean("FIREBASE_ANALYTICS_COLLECTION_ENABLED", false);
            // Meta: rızadan önce otomatik olay ve reklam kimliği yok (FB SDK'sı bu anahtarları okur).
            plist.root.SetBoolean("FacebookAutoLogAppEventsEnabled", false);
            // Meta iOS SDK'sı App ID ve Client Token yoksa açılışta bilerek çöker: ikisi de Info.plist'e yazılır.
            var fbToken = File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "meta_sdk.txt"))
                ? File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "meta_sdk.txt")).Trim() : "";
            plist.root.SetString("FacebookAppID", MetaAppId);
            plist.root.SetString("FacebookClientToken", fbToken);
            plist.root.SetString("FacebookDisplayName", "Kilim");
            var urlTypes = plist.root["CFBundleURLTypes"] as PlistElementArray ?? plist.root.CreateArray("CFBundleURLTypes");
            urlTypes.AddDict().CreateArray("CFBundleURLSchemes").AddString("fb" + MetaAppId);
            var schemes = plist.root["LSApplicationQueriesSchemes"] as PlistElementArray ?? plist.root.CreateArray("LSApplicationQueriesSchemes");
            foreach (var sc in new[] { "fbapi", "fb-messenger-share-api" }) schemes.AddString(sc);
            plist.root.SetBoolean("FacebookAdvertiserIDCollectionEnabled", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_ANALYTICS_STORAGE", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_STORAGE", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_USER_DATA", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS", false);
            plist.WriteToFile(plistPath);

            var projPath = PBXProject.GetPBXProjectPath(path);
            var proj = new PBXProject();
            proj.ReadFromFile(projPath);
            var main = proj.GetUnityMainTargetGuid();
            foreach (var (lang, text) in new[] { ("en", AttTextEn), ("tr", AttTextTr) })
            {
                var dir = Path.Combine(path, lang + ".lproj");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "InfoPlist.strings"),
                    "\"NSUserTrackingUsageDescription\" = \"" + text + "\";\n", new System.Text.UTF8Encoding(false));
                var rel = lang + ".lproj/InfoPlist.strings";
                var guid = proj.FindFileGuidByProjectPath(rel) ?? proj.AddFile(rel, rel);
                proj.AddFileToBuild(main, guid);
            }
            proj.WriteToFile(projPath);
        }

        private const string AttTextEn = "This lets us show you more relevant ads. Declining does not turn off any feature.";
        private const string AttTextTr = "Sana daha alakalı reklamlar gösterebilmemiz için. Reddetmek hiçbir özelliği kapatmaz.";
#endif
    }
}
