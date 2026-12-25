using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Kilim.Game
{
    /// <summary>
    /// 0.6.3: Gerçek oyuncu mu, bizim test kurulumumuz mu? Editör, batch (CI ekran görüntüsü/render), geliştirici derlemesi,
    /// emülatör test APK'sı (KILIM_QA) ve iOS TestFlight kurulumları ölçüm sayaçlarına yazmaz; huni ve tutunma kirlenmesin.
    /// </summary>
    public static class TestInstall
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern bool _KilimIsTestInstall();
#endif
        private static bool? _is;

        public static bool Is => _is ??= Detect();

        private static bool Detect()
        {
#if UNITY_EDITOR || KILIM_QA
            return true;
#else
            if (Application.isBatchMode || Debug.isDebugBuild) return true;
#if UNITY_IOS
            try { return _KilimIsTestInstall(); } catch { return false; }
#else
            return false;
#endif
#endif
        }
    }
}
