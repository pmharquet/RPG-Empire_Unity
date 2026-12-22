using System;

namespace RpgEmpire.Runtime.Flow
{
    /// <summary>Ce que le reste du jeu voit du déroulement.</summary>
    public interface IGameFlow
    {
        GamePhase Phase { get; }

        /// <summary>Faux hors partie, en pause, et tant qu'un écran bloquant est ouvert.</summary>
        bool WorldAdvances { get; }

        /// <summary>
        /// Comme <see cref="WorldAdvances"/>, et faux aussi pendant la frame du retour en jeu : la touche qui
        /// ferme un écran ne déclenche pas aussi une action.
        /// </summary>
        bool GameplayInputEnabled { get; }

        event Action<GamePhase>? PhaseChanged;
    }
}
