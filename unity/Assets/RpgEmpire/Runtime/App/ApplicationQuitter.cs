using RpgEmpire.Runtime.UI.Menus;
using UnityEngine;

namespace RpgEmpire.Runtime.App
{
    /// <summary>Ferme le jeu, ou quitte le mode Play dans l'éditeur, où <see cref="Application.Quit()"/> ne fait rien.</summary>
    internal sealed class ApplicationQuitter : IApplicationQuitter
    {
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
