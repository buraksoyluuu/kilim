using System;
using System.Collections;
using System.IO;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Kilim.Game
{
    /// <summary>
    /// Ekran görüntüsünü sistem paylaşım sayfasıyla paylaşır (16.12: oda/albüm paylaşımı).
    /// Android: FileProvider (authority = paket + ".kilimshare", önbellek/share klasörü); iOS: UIActivityViewController.
    /// Kişisel veri yok: yalnız oyun ekranı ve sabit bir metin.
    /// </summary>
    public static class KilimShare
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void _KilimShare(string path, string text);
#endif

        public static IEnumerator ShareScreen(string text, Action<bool> done = null)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = null;
            bool ok = false;
            try
            {
                // ScreenCapture modülü projede kapalı: kare sonunda ekran tamponundan okunur
                tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
                tex.Apply(false);
                var dir = Path.Combine(Application.temporaryCachePath, "share");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, "kilim.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                ok = Share(path, text);
            }
            catch (Exception e) { Debug.LogWarning("[share] " + e.Message); }
            finally { if (tex != null) UnityEngine.Object.Destroy(tex); }
            done?.Invoke(ok);
        }

        private static bool Share(string path, string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var file = new AndroidJavaObject("java.io.File", path);
            string auth = Application.identifier + ".kilimshare";
            using var fp = new AndroidJavaClass("androidx.core.content.FileProvider");
            using var uri = fp.CallStatic<AndroidJavaObject>("getUriForFile", act, auth, file);
            using var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND");
            intent.Call<AndroidJavaObject>("setType", "image/png");
            intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.STREAM", uri);
            intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
            intent.Call<AndroidJavaObject>("addFlags", 1);   // FLAG_GRANT_READ_URI_PERMISSION
            using var intentClass = new AndroidJavaClass("android.content.Intent");
            using var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, Loc.T("Paylaş"));
            act.Call("startActivity", chooser);
            return true;
#elif UNITY_IOS && !UNITY_EDITOR
            _KilimShare(path, text);
            return true;
#else
            Debug.Log("[share] " + path);
            return false;
#endif
        }
    }
}
