using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>Hauteur du sol donnée par le relief de la carte.</summary>
    public sealed class ReliefGround : IGroundHeight
    {
        private readonly GroundRelief _relief;

        public ReliefGround(GroundRelief relief)
        {
            _relief = relief ?? throw new ArgumentNullException(nameof(relief));
        }

        public float HeightAt(MapPosition ground) => _relief.HeightAt(ground.X, ground.Row);
    }
}
