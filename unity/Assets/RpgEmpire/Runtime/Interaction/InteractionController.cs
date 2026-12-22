#nullable enable

using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>Relie la touche F à la cible sélectionnée, une fois par frame.</summary>
    public sealed class InteractionController
    {
        private readonly InteractionSelector _selector;
        private bool _wasWorldActive;

        public InteractionController(InteractionSelector selector)
        {
            _selector = selector;
        }

        /// <summary>Cible qui porte l'invite F, ou null.</summary>
        public InteractionTarget? Current => _selector.Current;

        /// <summary>
        /// Renvoie la cible activée par cet appui, ou null. L'appui est ignoré à la reprise du monde : c'est
        /// celui qui vient de fermer un cadre.
        /// </summary>
        public InteractionTarget? Tick(MapPosition player, bool worldActive, bool pressed)
        {
            bool resumed = worldActive && !_wasWorldActive;
            _wasWorldActive = worldActive;
            if (!worldActive)
            {
                _selector.Clear();
                return null;
            }

            InteractionTarget? target = _selector.Select(player);
            return pressed && !resumed ? target : null;
        }
    }
}
