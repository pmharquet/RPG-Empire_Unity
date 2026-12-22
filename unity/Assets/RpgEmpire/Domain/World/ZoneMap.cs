using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Domain.World
{
    /// <summary>Zone nommée. Son contour peut être concave ; deux zones peuvent porter le même nom.</summary>
    public sealed class Zone
    {
        private readonly TilePoint[] _outline;
        private readonly TileRect _bounds;

        public Zone(string name, IEnumerable<TilePoint> outline)
        {
            Name = name;
            _outline = outline.ToArray();
            _bounds = PolygonGeometry.BoundsOf(_outline);
        }

        public string Name { get; }

        public IReadOnlyList<TilePoint> Outline => _outline;

        public bool Contains(TilePoint point) => _bounds.Contains(point) && PolygonGeometry.Contains(_outline, point);
    }

    /// <summary>Zones dans l'ordre du calque Tiled : la première qui contient le point l'emporte (MAP-10).</summary>
    public sealed class ZoneMap
    {
        private readonly Zone[] _zones;

        public ZoneMap(IEnumerable<Zone> zones)
        {
            _zones = zones.ToArray();
        }

        public IReadOnlyList<Zone> Zones => _zones;

        /// <returns>La zone, ou null hors de toute zone.</returns>
        public Zone? FindAt(TilePoint point)
        {
            foreach (Zone zone in _zones)
            {
                if (zone.Contains(point))
                {
                    return zone;
                }
            }

            return null;
        }
    }
}
