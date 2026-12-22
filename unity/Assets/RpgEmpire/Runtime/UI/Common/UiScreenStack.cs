using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Seule autorité sur l'interface : quel écran est ouvert, si le jeu est coupé, à qui va chaque action.
    /// Une frame sert au plus une action, et un écran qui s'ouvre ou se ferme la termine : une même touche
    /// n'agit jamais sur deux écrans, ni sur un écran et sur le jeu.
    /// </summary>
    public sealed class UiScreenStack
    {
        // Du plus ancien au plus récent.
        private readonly List<IUiScreen> _screens = new List<IUiScreen>();
        private bool _isFrameSpent;

        public event Action? Changed;

        /// <summary>Écran du dessus, seul à recevoir les actions.</summary>
        public IUiScreen? Current => _screens.Count == 0 ? null : _screens[_screens.Count - 1];

        /// <summary>Nombre d'ouvertures et de fermetures depuis le début.</summary>
        public int ChangeCount { get; private set; }

        /// <summary>Vrai si un écran ouvert arrête le monde, monstres compris.</summary>
        public bool BlocksGameplay => _screens.Exists(screen => screen.BlocksGameplay);

        /// <summary>
        /// Faux aussi jusqu'à la fin de la frame où un écran se ferme : la touche ou le clic qui l'a fermé
        /// n'agit pas en jeu.
        /// </summary>
        public bool GameplayInputEnabled => !_isFrameSpent && !BlocksGameplay;

        public bool IsOpen(IUiScreen screen) => _screens.Contains(screen);

        /// <summary>Ouvre l'écran au-dessus des autres. Sans effet s'il est déjà ouvert.</summary>
        public void Open(IUiScreen screen)
        {
            if (screen == null)
            {
                throw new ArgumentNullException(nameof(screen));
            }

            if (IsOpen(screen))
            {
                return;
            }

            _screens.Add(screen);
            ChangeCount++;
            SpendFrame();
            screen.OnOpened();
            Changed?.Invoke();
        }

        /// <summary>Ferme l'écran et tous ceux ouverts par-dessus. Sans effet s'il est fermé.</summary>
        public void Close(IUiScreen screen)
        {
            int index = _screens.IndexOf(screen);
            if (index < 0)
            {
                return;
            }

            List<IUiScreen> closed = _screens.GetRange(index, _screens.Count - index);
            _screens.RemoveRange(index, closed.Count);
            ChangeCount++;
            SpendFrame();
            for (int i = closed.Count - 1; i >= 0; i--)
            {
                closed[i].OnClosed();
            }

            Changed?.Invoke();
        }

        /// <summary>Ferme tout et rend aussitôt la main au jeu, par exemple à la mort du joueur.</summary>
        public void CloseAll()
        {
            if (_screens.Count > 0)
            {
                Close(_screens[0]);
            }

            EndFrame();
        }

        /// <summary>
        /// Transmet l'action à l'écran du dessus. S'il ignore <see cref="UiAction.Cancel"/>, il est fermé.
        /// </summary>
        /// <returns>
        /// Faux si l'action revient au jeu. Vrai si elle a servi, ou si elle est perdue : frame déjà
        /// utilisée, ou écran bloquant qui n'en fait rien.
        /// </returns>
        public bool Handle(UiAction action)
        {
            if (_isFrameSpent)
            {
                return true;
            }

            IUiScreen? current = Current;
            if (current == null)
            {
                return false;
            }

            if (current.Handle(action))
            {
                SpendFrame();
                return true;
            }

            if (action == UiAction.Cancel)
            {
                Close(current);
                return true;
            }

            return current.BlocksGameplay;
        }

        /// <summary>Ignore les actions restantes de la frame, après un changement décidé hors de la pile.</summary>
        public void SpendFrame() => _isFrameSpent = true;

        /// <summary>
        /// À appeler une fois par frame, après toutes les lectures d'entrées ; <see cref="UiHost"/> s'en charge.
        /// </summary>
        public void EndFrame() => _isFrameSpent = false;
    }
}
