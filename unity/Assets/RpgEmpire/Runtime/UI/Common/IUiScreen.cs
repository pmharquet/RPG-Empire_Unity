namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>Écran empilable, implémenté par son présentateur.</summary>
    public interface IUiScreen
    {
        /// <summary>Vrai si le joueur ne doit ni bouger ni attaquer tant que l'écran est ouvert.</summary>
        bool BlocksGameplay { get; }

        void OnOpened();

        void OnClosed();

        /// <returns>Vrai si l'action est consommée.</returns>
        bool Handle(UiAction action);
    }
}
