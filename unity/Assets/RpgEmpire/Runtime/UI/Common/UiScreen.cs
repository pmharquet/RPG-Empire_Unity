using System;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Base des présentateurs d'écran. Seule la pile sait s'il est ouvert : un écran qui se ferme seul s'en
    /// retire, et l'ouvrir par la pile ou par lui-même revient au même.
    /// </summary>
    public abstract class UiScreen : IUiScreen
    {
        private readonly UiScreenStack _screens;

        protected UiScreen(UiScreenStack screens)
        {
            _screens = screens ?? throw new ArgumentNullException(nameof(screens));
        }

        /// <summary>L'affichage doit être rafraîchi, ouverture et fermeture comprises.</summary>
        public event Action? Changed;

        public bool IsOpen => _screens.IsOpen(this);

        public virtual bool BlocksGameplay => true;

        /// <summary>Sans effet si l'écran est fermé.</summary>
        public void Close() => _screens.Close(this);

        /// <summary>
        /// Action de jeu qui ouvre cet écran, s'il y en a une : la même le referme. <see cref="UiAction.Interact"/>,
        /// <see cref="UiAction.Inventory"/> ou <see cref="UiAction.Journal"/>.
        /// </summary>
        public virtual UiAction? ToggleAction => null;

        /// <summary>Vrai pendant une saisie au clavier : seuls Entrée et Échap restent des actions.</summary>
        public virtual bool IsTextEntry => false;

        /// <summary>
        /// Vrai si le second clic d'un double-clic doit être perdu : un menu, où un clic suffit pour agir.
        /// </summary>
        public virtual bool IgnoresRepeatedClicks => false;

        public bool Handle(UiAction action)
        {
            if (action == ToggleAction)
            {
                Close();
                return true;
            }

            return HandleAction(action);
        }

        void IUiScreen.OnOpened()
        {
            OnOpened();
            NotifyChanged();
        }

        void IUiScreen.OnClosed()
        {
            OnClosed();
            NotifyChanged();
        }

        /// <returns>
        /// Vrai si l'action est consommée. Laisser <see cref="UiAction.Cancel"/> à la pile ferme l'écran.
        /// </returns>
        protected virtual bool HandleAction(UiAction action) => false;

        protected virtual void OnOpened()
        {
        }

        protected virtual void OnClosed()
        {
        }

        protected void OpenOnStack() => _screens.Open(this);

        protected void NotifyChanged() => Changed?.Invoke();
    }
}
