using System;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.Flow
{
    /// <summary>
    /// Phases du jeu : intro, menu, partie, pause. Les écrans ouverts appartiennent à
    /// <see cref="UiScreenStack"/>, consultée ici. Une transition illégale est ignorée et renvoie faux.
    /// </summary>
    public sealed class GameFlow : IGameFlow
    {
        public GameFlow(UiScreenStack screens)
        {
            Screens = screens ?? throw new ArgumentNullException(nameof(screens));
        }

        public event Action<GamePhase>? PhaseChanged;

        public UiScreenStack Screens { get; }

        public GamePhase Phase { get; private set; } = GamePhase.Intro;

        public bool WorldAdvances => Phase == GamePhase.Playing && !Screens.BlocksGameplay;

        public bool GameplayInputEnabled => Phase == GamePhase.Playing && Screens.GameplayInputEnabled;

        public bool FinishIntro() => TryMove(GamePhase.Intro, GamePhase.MainMenu);

        public bool StartPlaying() => TryMove(GamePhase.MainMenu, GamePhase.Playing);

        public bool Pause() => TryMove(GamePhase.Playing, GamePhase.Paused);

        public bool Resume() => TryMove(GamePhase.Paused, GamePhase.Playing);

        public bool ReturnToMenu() => TryMove(GamePhase.Paused, GamePhase.MainMenu);

        /// <summary>
        /// Seul destinataire d'Échap, à appeler une fois par appui : l'écran du dessus d'abord, sinon la pause.
        /// </summary>
        /// <returns>Faux si la touche n'a pas servi.</returns>
        public bool HandleEscape()
        {
            if (Screens.Handle(UiAction.Cancel))
            {
                return true;
            }

            return Phase == GamePhase.Paused ? Resume() : Pause();
        }

        private bool TryMove(GamePhase from, GamePhase to)
        {
            if (Phase != from)
            {
                return false;
            }

            Phase = to;
            Screens.SpendFrame();
            PhaseChanged?.Invoke(to);
            return true;
        }
    }
}
