using System;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Écrans qui s'ouvrent par-dessus le menu principal et la pause.</summary>
    public interface IMenuOverlays
    {
        /// <summary>Faux tant qu'il n'y a pas d'écran d'options : la ligne est grisée.</summary>
        bool CanOpenOptions { get; }

        void OpenOptions();

        /// <summary>Pose la question ; <paramref name="onConfirmed"/> n'est appelé que si le joueur accepte.</summary>
        void Confirm(string question, Action onConfirmed);

        /// <summary>Explique un chargement manqué et propose ce qui peut encore l'être.</summary>
        void ExplainLoadFailure(LoadFailure failure);

        /// <summary>Prévient que la copie de secours a été chargée d'office, puis lance la partie.</summary>
        void AnnounceBackup();
    }
}
