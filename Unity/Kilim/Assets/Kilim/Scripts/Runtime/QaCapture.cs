using System.Collections;
using System.IO;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// QA: tanıtım videosu için kare kare kayıt. Oyun zamanı her karede 1/60 sn ilerler (Time.captureFramerate + Tm.Capture);
    /// atla_sn sonra süre_sn boyunca her kare JPG olarak kaydedilir (persistentDataPath/cap/&lt;ad&gt;/), bitince uygulama kapanır.
    /// Gerçek oyuncuda hiç çalışmaz (yalnız qa niyet parametresiyle).
    /// </summary>
    public sealed class QaCapture : MonoBehaviour
    {
        private string _dir;
        private int _skip, _len;

        public static void Begin(string name, float skipSec, float lenSec)
        {
            Time.captureFramerate = 60;
            Tm.Capture = true;
            Tm.StartFrame = Time.frameCount;
            var go = new GameObject("QaCapture");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<QaCapture>();
            c._dir = Path.Combine(Application.persistentDataPath, "cap", name);
            if (Directory.Exists(c._dir)) Directory.Delete(c._dir, true);
            Directory.CreateDirectory(c._dir);
            c._skip = Mathf.RoundToInt(skipSec * 60); c._len = Mathf.RoundToInt(lenSec * 60);
            c.StartCoroutine(c.Run());
        }

        private IEnumerator Run()
        {
            for (int i = 0; i < _skip; i++) yield return null;
            Debug.Log($"[QaSfx] capstart {Tm.Now:0.000}");
            var wait = new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            for (int i = 0; i < _len; i++)
            {
                yield return wait;
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
                File.WriteAllBytes(Path.Combine(_dir, $"f{i:00000}.jpg"), tex.EncodeToJPG(90));
            }
            Destroy(tex);
            File.WriteAllText(Path.Combine(_dir, "done.txt"), _len.ToString());
            Debug.Log("[QaSfx] capdone " + Path.GetFileName(_dir) + " " + _dir);
            yield return null;
            Application.Quit();
        }
    }
}
