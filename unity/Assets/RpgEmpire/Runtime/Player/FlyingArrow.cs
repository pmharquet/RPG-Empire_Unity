using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>Flèche en vol, avec sa position au pas précédent pour lisser l'affichage.</summary>
    public readonly struct FlyingArrow
    {
        private readonly TileVector _previous;

        public FlyingArrow(ArrowFlight flight, TileVector previous)
        {
            Flight = flight;
            _previous = previous;
        }

        public ArrowFlight Flight { get; }

        public TileVector PositionAt(float alpha) => _previous + ((Flight.Position - _previous) * alpha);
    }
}
