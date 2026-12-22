using UnityEngine;

namespace RpgEmpire.Runtime.Settings
{
    public sealed class ScreenDisplayMode : IDisplayMode
    {
        private const int WindowWidth = 1280;
        private const int WindowHeight = 720;

        private bool _requested;

        // L'éditeur n'a pas de plein écran : y relire l'écran écrirait « fenêtré » dans les réglages du joueur.
        public bool IsFullscreen
        {
            get => Application.isEditor ? _requested : Screen.fullScreen;
            set
            {
                _requested = value;
                if (value)
                {
                    Screen.SetResolution(
                        Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    Screen.SetResolution(WindowWidth, WindowHeight, FullScreenMode.Windowed);
                }
            }
        }
    }
}
