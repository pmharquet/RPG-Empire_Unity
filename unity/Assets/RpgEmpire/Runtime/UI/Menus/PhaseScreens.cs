using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>
    /// Garde ouvert l'écran de la phase en cours, et lui seul parmi l'intro, le menu et la pause. Le menu principal
    /// ferme aussi les écrans de la partie.
    /// </summary>
    public sealed class PhaseScreens : IDisposable
    {
        private readonly GameFlow _flow;
        private readonly Dictionary<GamePhase, IUiScreen> _screens;

        public PhaseScreens(GameFlow flow, IntroPresenter intro, MainMenuPresenter mainMenu, PausePresenter pause)
        {
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _screens = new Dictionary<GamePhase, IUiScreen>
            {
                [GamePhase.Intro] = intro ?? throw new ArgumentNullException(nameof(intro)),
                [GamePhase.MainMenu] = mainMenu ?? throw new ArgumentNullException(nameof(mainMenu)),
                [GamePhase.Paused] = pause ?? throw new ArgumentNullException(nameof(pause))
            };
            _flow.PhaseChanged += Show;
            Show(_flow.Phase);
        }

        public void Dispose() => _flow.PhaseChanged -= Show;

        private void Show(GamePhase phase)
        {
            if (phase == GamePhase.MainMenu)
            {
                CloseGameScreens();
            }

            _screens.TryGetValue(phase, out IUiScreen? current);
            foreach (IUiScreen screen in _screens.Values)
            {
                if (screen != current)
                {
                    _flow.Screens.Close(screen);
                }
            }

            if (current != null)
            {
                _flow.Screens.Open(current);
            }
        }

        // Fermer la fenêtre pose la pause par-dessus un dialogue ou un tableau, qui bloquerait la partie suivante.
        // Un par un : un dialogue qui se ferme peut ouvrir un autre écran. Pas de CloseAll, qui rend la main dans la
        // même frame : la touche qui a confirmé le retour agirait aussi sur le menu.
        private void CloseGameScreens()
        {
            while (_flow.Screens.Current is { } screen)
            {
                _flow.Screens.Close(screen);
            }
        }
    }
}
