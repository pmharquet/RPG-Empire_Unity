using UnityEngine;

namespace RpgEmpire.Runtime.Input
{
    /// <summary>
    /// Entrées du joueur, à injecter. Les propriétés « Pressed » valent vrai pendant la seule frame de l'appui,
    /// et uniquement dans le mode concerné. À lire dans Update, pas dans FixedUpdate.
    /// </summary>
    public interface IPlayerInput
    {
        InputMode Mode { get; }

        /// <summary>Vrai pendant la saisie d'un nom : seuls Submit et Cancel (Entrée, Échap) restent actifs.</summary>
        bool TextEntry { get; set; }

        /// <summary>Change de destinataire et vide les entrées de la frame en cours.</summary>
        /// <param name="mode">Nouveau destinataire.</param>
        /// <param name="toggle">Touche de jeu qui doit aussi refermer l'écran ouvert.</param>
        void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None);

        /// <summary>
        /// Vrai si le dernier appui, ou geste franc d'un stick, vient d'une manette ; faux dès une touche ou un clic.
        /// Suivi dans tous les modes, à passer à <see cref="GetLabel"/>. Faux par défaut : une entrée simulée
        /// n'a pas à le définir.
        /// </summary>
        bool UsesGamepad => false;

        /// <summary>
        /// Change quand un périphérique est branché, débranché ou reconfiguré : les noms donnés par
        /// <see cref="GetLabel"/> sont alors à relire. Fixe par défaut, pour une entrée simulée.
        /// </summary>
        int LabelsVersion => 0;

        // Jeu

        /// <summary>Direction voulue, de norme 1 au plus.</summary>
        Vector2 Move { get; }

        bool Sprint { get; }

        bool AttackPressed { get; }

        bool BlockPressed { get; }

        /// <summary>Set demandé, 1 à 3 ; 0 si aucun.</summary>
        int WeaponSetPressed { get; }

        /// <summary>+1 set suivant, -1 set précédent, 0 sinon.</summary>
        int WeaponSetStep { get; }

        bool InteractPressed { get; }

        bool InventoryPressed { get; }

        bool JournalPressed { get; }

        bool PausePressed { get; }

        // Interface

        /// <summary>Direction du seul appui de cette frame, sans répétition.</summary>
        NavigationDirection Navigation { get; }

        /// <summary>Valider, équiper, acheter, réplique ou image suivante (Entrée ou Espace).</summary>
        bool SubmitPressed { get; }

        /// <summary>Fermer l'écran : Échap, ou la touche qui l'a ouvert.</summary>
        bool CancelPressed { get; }

        bool NextTabPressed { get; }

        bool PreviousTabPressed { get; }

        /// <summary>Accepter une quête en dialogue (O, bouton ouest).</summary>
        bool AcceptPressed { get; }

        /// <summary>Refuser une quête en dialogue (N, gâchette droite).</summary>
        bool RefusePressed { get; }

        /// <summary>Diaporama : image précédente (Retour arrière, gâchette gauche).</summary>
        bool PreviousImagePressed { get; }

        // Debug

        bool DebugTogglePressed { get; }

        /// <summary>P, transmis en mode Jeu. À ignorer si le debug est inactif.</summary>
        bool DebugHealPressed { get; }

        /// <summary>O, transmis en mode Jeu. À ignorer si le debug est inactif.</summary>
        bool DebugHurtPressed { get; }

        /// <summary>
        /// Nom de la touche ou du bouton selon la disposition active, pour les invites à l'écran : en français,
        /// 10 caractères au plus. Si l'action en a plusieurs, c'est la première.
        /// </summary>
        string GetLabel(InputButtons button, bool gamepad = false);
    }
}
