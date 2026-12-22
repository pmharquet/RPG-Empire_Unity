#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace RpgEmpire.Runtime.UI.Menus
{
    internal static class WindowsSession
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // SM_SHUTTINGDOWN, dans winuser.h.
        private const int ShuttingDown = 0x2000;

        /// <summary>Vrai pendant l'arrêt, le redémarrage ou la déconnexion de Windows.</summary>
        public static bool IsEnding() => GetSystemMetrics(ShuttingDown) != 0;

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);
#else
        /// <summary>Toujours faux hors du jeu construit pour Windows.</summary>
        public static bool IsEnding() => false;
#endif
    }
}
