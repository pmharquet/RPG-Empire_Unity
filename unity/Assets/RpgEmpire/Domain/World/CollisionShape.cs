namespace RpgEmpire.Domain.World
{
    /// <summary>Forme convexe et immuable du plan logique, en tuiles.</summary>
    public abstract class CollisionShape
    {
        private protected CollisionShape(TileRect bounds)
        {
            Bounds = bounds;
        }

        public TileRect Bounds { get; }

        public abstract double Area { get; }

        /// <summary>Vrai si les intérieurs se coupent ; un simple contact ne compte pas.</summary>
        public abstract bool Overlaps(in TileRect rect);

        public abstract bool Contains(TilePoint point);

        public abstract ExtrudedPrimitive Extrude(double height, double baseHeight = 0);
    }
}
