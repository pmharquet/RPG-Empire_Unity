using System.Collections.Generic;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Combat
{
    public enum PlayerState
    {
        Standing,
        Walking,
        Running,
        Attacking
    }

    /// <summary>Entrées d'une frame. Les appuis ne valent que pour la frame où ils ont lieu.</summary>
    public readonly struct PlayerInput
    {
        /// <param name="move">Somme des touches de direction ; sa longueur est ignorée.</param>
        /// <param name="selectedSet">Index du set demandé, à partir de 0, ou nul.</param>
        /// <param name="interfaceOpen">Inventaire, boutique, dialogue ou diaporama ouvert : tout est ignoré.</param>
        public PlayerInput(TileVector move = default, bool run = false, bool primaryPressed = false,
            bool secondaryPressed = false, int? selectedSet = null, bool interfaceOpen = false)
        {
            Move = move;
            Run = run;
            PrimaryPressed = primaryPressed;
            SecondaryPressed = secondaryPressed;
            SelectedSet = selectedSet;
            InterfaceOpen = interfaceOpen;
        }

        public TileVector Move { get; }
        public bool Run { get; }
        public bool PrimaryPressed { get; }
        public bool SecondaryPressed { get; }
        public int? SelectedSet { get; }
        public bool InterfaceOpen { get; }
    }

    /// <summary>Résultat d'une frame. Les listes sont réutilisées : à lire avant le prochain appel.</summary>
    public readonly struct PlayerTick
    {
        internal PlayerTick(TileVector displacement, IReadOnlyList<ActiveAttack> started,
            IReadOnlyList<ActiveAttack> active, IReadOnlyList<ArrowFlight> arrows)
        {
            Displacement = displacement;
            StartedAttacks = started;
            ActiveAttacks = active;
            ReleasedArrows = arrows;
        }

        /// <summary>Déplacement souhaité en tuiles, avant collisions.</summary>
        public TileVector Displacement { get; }

        /// <summary>Attaques commencées pendant la frame : son et animation à lancer.</summary>
        public IReadOnlyList<ActiveAttack> StartedAttacks { get; }

        /// <summary>
        /// Attaques actives à un moment de la frame, même déjà finies : à tester contre les cibles.
        /// </summary>
        public IReadOnlyList<ActiveAttack> ActiveAttacks { get; }

        /// <summary>
        /// Flèches lâchées pendant la frame, à avancer dès cette frame du même delta que les autres :
        /// leur délai de départ interne compense l'instant exact du lâcher.
        /// </summary>
        public IReadOnlyList<ArrowFlight> ReleasedArrows { get; }
    }
}
