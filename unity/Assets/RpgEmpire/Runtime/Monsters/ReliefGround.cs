using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Hauteur du sol lue sur le terrain résolu.</summary>
    public sealed class ReliefGround : IGroundHeight
    {
        private readonly GroundRelief _relief;

        public ReliefGround(GroundRelief relief)
        {
            _relief = relief;
        }

        public float HeightAt(MapPosition ground) => _relief.HeightAt(ground.X, ground.Row);
    }
}
