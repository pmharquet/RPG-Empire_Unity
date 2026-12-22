using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Player
{
    // Ce que le joueur attend du reste du jeu. Une position désigne les pieds, en tuiles. L'arrêt des flèches par le
    // décor passe par IArrowObstacles, du domaine de combat.

    /// <summary>Entrées du joueur, lues une fois par image affichée.</summary>
    public interface IPlayerCommands
    {
        /// <summary>Les appuis ne valent que pour l'image où ils ont lieu.</summary>
        PlayerInput Read();
    }

    /// <summary>Murs et décor de la carte.</summary>
    public interface IPlayerObstacles
    {
        /// <summary>Vrai si cette emprise au sol recouvre un obstacle ; la toucher ne suffit pas.</summary>
        bool IsBlocked(TileRect footprint);
    }

    /// <summary>Monstres : ils arrêtent le joueur, et ses coups les blessent.</summary>
    public interface IPlayerTargets
    {
        /// <summary>
        /// Monstres vivants. <see cref="Hurt"/> peut en retirer la cible visée, mais aucune autre.
        /// </summary>
        IReadOnlyList<ArrowTarget> Living { get; }

        void Hurt(int targetId, int damage);
    }

    /// <summary>Relief : hauteur du sol, en tuiles.</summary>
    public interface IGroundHeight
    {
        float HeightAt(MapPosition ground);
    }

    /// <summary>Apparence du joueur, origine aux pieds. Libérée avec lui.</summary>
    public interface IPlayerVisual : IDisposable
    {
        /// <param name="attackId">Attaque en cours, ou null.</param>
        /// <param name="restart">Une attaque vient de commencer, même identique à la précédente.</param>
        void Show(PlayerState state, string? attackId, Facing facing, bool restart);

        void Animate(float deltaSeconds);

        void SetFlash(bool visible);
    }
}
