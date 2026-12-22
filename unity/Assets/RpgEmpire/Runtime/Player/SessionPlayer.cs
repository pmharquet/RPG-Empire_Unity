using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Session;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Crée le joueur d'une partie, qui reste seule propriétaire de ses PV, de son combat et de sa mort.
    /// </summary>
    public static class SessionPlayer
    {
        /// <summary>
        /// Place le joueur où la partie l'a laissé, puis à son point de réapparition après chaque mort. À chaque
        /// pas, l'appelant avance le joueur, rend sa position par <see cref="GameSession.MoveTo"/>, puis avance les
        /// monstres.
        /// </summary>
        public static PlayerSimulation Create(
            GameSession session, IPlayerObstacles obstacles, IArrowObstacles arrowObstacles, IPlayerTargets targets)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            var player = new PlayerSimulation(
                session.Combat, session.Health, obstacles, arrowObstacles, targets, session.Position);
            session.PlayerDied += _ => player.Place(session.Position);
            return player;
        }
    }
}
