#nullable enable

using System.Collections.Generic;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>
    /// Choisit la seule cible active. La cible courante garde un léger avantage : un joueur immobile à mi-chemin
    /// de deux cibles, ou à la limite de portée, ne fait pas clignoter l'invite.
    /// </summary>
    public sealed class InteractionSelector
    {
        /// <summary>Avance, en tuiles, qu'une autre cible doit prendre pour remplacer la courante.</summary>
        public const float SwitchMargin = 0.2f;

        /// <summary>Distance, en tuiles, au-delà de la portée où la cible courante est encore gardée.</summary>
        public const float ExitMargin = 0.1f;

        private readonly IReadOnlyList<InteractionTarget> _targets;

        public InteractionSelector(IReadOnlyList<InteractionTarget> targets)
        {
            _targets = targets;
        }

        public InteractionTarget? Current { get; private set; }

        public InteractionTarget? Select(MapPosition player)
        {
            InteractionTarget? best = null;
            float bestDistance = 0f;
            // Appelé à chaque image : un foreach sur l'interface allouerait son énumérateur.
            for (int i = 0; i < _targets.Count; i++)
            {
                InteractionTarget target = _targets[i];
                bool isCurrent = target == Current;
                if (!target.IsReachedFrom(player, isCurrent ? ExitMargin : 0f) || !target.IsAvailable)
                {
                    continue;
                }

                float distance = target.Position.DistanceTo(player);
                if (isCurrent)
                {
                    distance -= SwitchMargin;
                }

                if (best == null
                    || target.Priority > best.Priority
                    || (target.Priority == best.Priority && distance < bestDistance))
                {
                    best = target;
                    bestDistance = distance;
                }
            }

            Current = best;
            return best;
        }

        public void Clear() => Current = null;
    }
}
