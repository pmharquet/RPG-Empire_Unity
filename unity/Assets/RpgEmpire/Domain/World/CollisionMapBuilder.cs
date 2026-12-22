using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Domain.World
{
    /// <summary>
    /// Construit la carte de collision à partir des objets du calque Tiled « collision », en pixels Tiled.
    /// Les formes dégénérées sont écartées et signalées dans <see cref="Rejected"/>.
    /// </summary>
    public sealed class CollisionMapBuilder
    {
        private readonly MapCoordinates _coordinates;
        private readonly List<TileRect> _rectangles = new List<TileRect>();
        private readonly List<CollisionShape> _others = new List<CollisionShape>();
        private readonly List<RejectedShape> _rejected = new List<RejectedShape>();

        public CollisionMapBuilder(MapCoordinates coordinates)
        {
            _coordinates = coordinates;
        }

        public IReadOnlyList<RejectedShape> Rejected => _rejected;

        public CollisionMapBuilder AddRectangle(int id, double x, double y, double width, double height)
        {
            if (HasSurface(id, width, height))
            {
                _rectangles.Add(_coordinates.FromTiled(x, y, width, height));
            }

            return this;
        }

        /// <summary>Rectangle déjà en tuiles, axe vers le haut.</summary>
        public CollisionMapBuilder AddRectangle(int id, TileRect rect)
        {
            if (HasSurface(id, rect))
            {
                _rectangles.Add(rect);
            }

            return this;
        }

        public CollisionMapBuilder AddEllipse(int id, double x, double y, double width, double height)
        {
            if (HasSurface(id, width, height))
            {
                TilePoint center = _coordinates.FromTiled(x + width / 2, y + height / 2);
                double radiusX = MapCoordinates.ToTiles(width / 2);
                double radiusL = MapCoordinates.ToTiles(height / 2);
                _others.Add(width == height
                    ? new CircleShape(center, radiusX)
                    : (CollisionShape)new EllipseShape(center, radiusX, radiusL));
            }

            return this;
        }

        /// <summary>Ellipse déjà en tuiles, donnée par ses bords.</summary>
        public CollisionMapBuilder AddEllipse(int id, TileRect bounds)
        {
            if (HasSurface(id, bounds))
            {
                // Des bords arrondis à l'écriture ne doivent pas changer un cercle en ellipse.
                const double tolerance = 1e-5;
                var center = new TilePoint((bounds.MinX + bounds.MaxX) / 2, (bounds.MinL + bounds.MaxL) / 2);
                _others.Add(Math.Abs(bounds.Width - bounds.Depth) < tolerance
                    ? new CircleShape(center, bounds.Width / 2)
                    : (CollisionShape)new EllipseShape(center, bounds.Width / 2, bounds.Depth / 2));
            }

            return this;
        }

        /// <param name="points">Sommets relatifs à (x, y), comme dans le fichier TMX.</param>
        public CollisionMapBuilder AddPolygon(int id, double x, double y, IEnumerable<(double X, double Y)> points) =>
            AddPolygon(id, points.Select(p => _coordinates.FromTiled(x + p.X, y + p.Y)));

        /// <summary>Polygone déjà en tuiles, axe vers le haut.</summary>
        public CollisionMapBuilder AddPolygon(int id, IEnumerable<TilePoint> points)
        {
            TilePoint[] outline = points.ToArray();
            if (PolygonGeometry.TryDecompose(outline, out IReadOnlyList<ConvexPolygonShape> parts))
            {
                _others.AddRange(parts);
            }
            else
            {
                _rejected.Add(new RejectedShape(id, "polygone sans surface ou croisé"));
            }

            return this;
        }

        public CollisionMap Build() => new CollisionMap(
            _coordinates.Bounds,
            RectangleMerger.Merge(_rectangles).Select(rect => new RectangleShape(rect)).Concat(_others));

        private bool HasSurface(int id, TileRect rect) =>
            HasSurface(id, rect.Width * MapCoordinates.PixelsPerTile, rect.Depth * MapCoordinates.PixelsPerTile);

        private bool HasSurface(int id, double width, double height)
        {
            const double minimumInPixels = 1e-3;
            if (width > minimumInPixels && height > minimumInPixels)
            {
                return true;
            }

            _rejected.Add(new RejectedShape(id, FormattableString.Invariant($"dimensions nulles ({width} x {height})")));
            return false;
        }
    }

    public readonly struct RejectedShape
    {
        public RejectedShape(int id, string reason)
        {
            Id = id;
            Reason = reason;
        }

        /// <summary>Identifiant de l'objet dans le TMX.</summary>
        public int Id { get; }

        public string Reason { get; }
    }
}
