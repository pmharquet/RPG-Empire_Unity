using System;

namespace RpgEmpire.Domain.World
{
    /// <summary>Cercle du plan logique, en tuiles.</summary>
    public readonly struct TileCircle
    {
        public TileCircle(TileVector center, float radius)
        {
            if (!(radius >= 0f)) throw new ArgumentOutOfRangeException(nameof(radius));
            Center = center;
            Radius = radius;
        }

        public TileVector Center { get; }
        public float Radius { get; }
    }
}
