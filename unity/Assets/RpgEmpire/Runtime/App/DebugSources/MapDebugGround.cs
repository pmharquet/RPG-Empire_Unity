using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.App.DebugSources
{
    /// <summary>Hauteur du sol lue là où le jeu la lit pour poser les personnages.</summary>
    public sealed class MapDebugGround : IDebugGround
    {
        private readonly IGroundHeight _ground;

        public MapDebugGround(IGroundHeight ground)
        {
            _ground = ground;
        }

        public float HeightAt(MapPosition position) => _ground.HeightAt(position);
    }
}
