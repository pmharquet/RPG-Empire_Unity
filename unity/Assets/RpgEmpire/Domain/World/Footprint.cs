using System;

namespace RpgEmpire.Domain.World
{
    /// <summary>
    /// Boîte de collision au sol d'une entité, décalée par rapport à sa position logique. Les recherches sur une
    /// grille (<see cref="FitsTile"/>, <see cref="CanSweep"/>, <see cref="TryFindNearest"/>) raisonnent sur le centre
    /// de la boîte.
    /// </summary>
    public readonly struct Footprint
    {
        /// <summary>
        /// Jeu retiré de chaque côté de la boîte face à une grille, pour qu'une boîte d'une tuile tienne dans un
        /// couloir d'une tuile malgré les arrondis. Le déplacement réel doit retirer le même, sinon un chemin jugé
        /// libre coincerait.
        /// </summary>
        public const float Slack = 0.02f;

        private readonly float _halfWidth;
        private readonly float _halfHeight;
        private readonly int _reachX;
        private readonly int _reachY;

        /// <param name="offsetX">Écart du bord gauche à la position.</param>
        /// <param name="offsetL">Écart du bord bas à la position.</param>
        public Footprint(double offsetX, double offsetL, double width, double depth)
        {
            if (!(width > 0) || !(depth > 0))
            {
                throw new ArgumentException("L'empreinte doit avoir une surface.");
            }

            OffsetX = offsetX;
            OffsetL = offsetL;
            Width = width;
            Depth = depth;
            _halfWidth = HalfOf(width);
            _halfHeight = HalfOf(depth);
            _reachX = ReachOf(_halfWidth);
            _reachY = ReachOf(_halfHeight);
        }

        /// <summary>Boîte centrée sur la position logique. Une taille nulle est admise.</summary>
        public Footprint(TileVector size)
        {
            Width = size.X;
            Depth = size.Y;
            OffsetX = -Width / 2;
            OffsetL = -Depth / 2;
            _halfWidth = HalfOf(Width);
            _halfHeight = HalfOf(Depth);
            _reachX = ReachOf(_halfWidth);
            _reachY = ReachOf(_halfHeight);
        }

        /// <summary>
        /// Joueur : 30×20 px à partir des pieds, sa position logique. C'est la hitbox de JOU-04, mesurée dans le
        /// jeu Java depuis le centre du sprite, 24 px plus haut.
        /// </summary>
        public static Footprint Player => FromPixels(-15, 0, 30, 20);

        public double OffsetX { get; }

        public double OffsetL { get; }

        public double Width { get; }

        public double Depth { get; }

        public static Footprint FromPixels(double offsetX, double offsetL, double width, double depth) => new Footprint(
            MapCoordinates.ToTiles(offsetX), MapCoordinates.ToTiles(offsetL), MapCoordinates.ToTiles(width), MapCoordinates.ToTiles(depth));

        /// <summary>Empreinte dont la position logique est le centre.</summary>
        public static Footprint Centered(double width, double depth) => new Footprint(-width / 2, -depth / 2, width, depth);

        public TileRect At(TilePoint position)
        {
            double minX = position.X + OffsetX;
            double minL = position.L + OffsetL;
            return TileRect.FromBounds(minX, minL, minX + Width, minL + Depth);
        }

        public static TileVector CenterOf(int x, int y) => new TileVector(x + 0.5f, y + 0.5f);

        public static int TileOf(float coordinate) => (int)MathF.Floor(coordinate);

        /// <summary>Vrai si la boîte, posée au centre de la tuile, ne touche aucune tuile bloquée.</summary>
        public bool FitsTile(IWalkabilityGrid grid, int x, int y)
        {
            for (int tileY = y - _reachY; tileY <= y + _reachY; tileY++)
            {
                for (int tileX = x - _reachX; tileX <= x + _reachX; tileX++)
                {
                    if (!grid.IsWalkable(tileX, tileY))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>Vrai si la boîte peut glisser en ligne droite sans toucher une tuile bloquée.</summary>
        public bool CanSweep(IWalkabilityGrid grid, TileVector from, TileVector to)
        {
            int minX = TileOf(Math.Min(from.X, to.X) - _halfWidth);
            int maxX = TileOf(Math.Max(from.X, to.X) + _halfWidth);
            int minY = TileOf(Math.Min(from.Y, to.Y) - _halfHeight);
            int maxY = TileOf(Math.Max(from.Y, to.Y) + _halfHeight);
            TileVector delta = to - from;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (!grid.IsWalkable(x, y) && Touches(from, delta, x, y))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>Centre de la tuile libre la plus proche de <paramref name="position"/>.</summary>
        public bool TryFindNearest(IWalkabilityGrid grid, TileVector position, int radius, out TileVector nearest)
        {
            int originX = TileOf(position.X);
            int originY = TileOf(position.Y);
            float best = float.PositiveInfinity;
            nearest = position;
            for (int y = originY - radius; y <= originY + radius; y++)
            {
                for (int x = originX - radius; x <= originX + radius; x++)
                {
                    TileVector center = CenterOf(x, y);
                    float distance = position.DistanceTo(center);
                    if (distance < best && FitsTile(grid, x, y))
                    {
                        best = distance;
                        nearest = center;
                    }
                }
            }

            return !float.IsPositiveInfinity(best);
        }

        // Le balayage d'une boîte contre une tuile équivaut à un segment contre la tuile élargie de la boîte.
        private bool Touches(TileVector from, TileVector delta, int x, int y)
        {
            float enter = 0f;
            float exit = 1f;
            return Clip(from.X, delta.X, x - _halfWidth, x + 1 + _halfWidth, ref enter, ref exit)
                && Clip(from.Y, delta.Y, y - _halfHeight, y + 1 + _halfHeight, ref enter, ref exit);
        }

        private static bool Clip(float origin, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (MathF.Abs(delta) < 1e-6f)
            {
                return origin > min && origin < max;
            }

            float first = (min - origin) / delta;
            float second = (max - origin) / delta;
            enter = Math.Max(enter, Math.Min(first, second));
            exit = Math.Min(exit, Math.Max(first, second));
            return enter < exit;
        }

        private static float HalfOf(double size) => Math.Max(0f, ((float)size * 0.5f) - Slack);

        private static int ReachOf(float half) => Math.Max(0, (int)MathF.Ceiling(half - 0.5f));
    }
}
