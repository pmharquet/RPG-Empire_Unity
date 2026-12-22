using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Diagnostics;

namespace RpgEmpire.Runtime.App.DebugSources
{
    /// <summary>Obstacles et zones nommées de la carte.</summary>
    public sealed class MapDebugSource : IDebugSource
    {
        private readonly List<MapArea> _rectangles = new List<MapArea>();
        private readonly List<MapArea> _ellipses = new List<MapArea>();
        private readonly List<MapPosition[]> _polygons = new List<MapPosition[]>();
        private readonly (string Name, MapPosition[] Outline)[] _zones;

        public MapDebugSource(CollisionMap collisions, ZoneMap zones)
        {
            _rectangles.Add(collisions.Bounds.ToArea());
            foreach (CollisionShape shape in collisions.Shapes)
            {
                switch (shape)
                {
                    case RectangleShape _:
                        _rectangles.Add(shape.Bounds.ToArea());
                        break;
                    case ConvexPolygonShape polygon:
                        _polygons.Add(polygon.Vertices.Select(vertex => vertex.ToMap()).ToArray());
                        break;
                    default:
                        _ellipses.Add(shape.Bounds.ToArea());
                        break;
                }
            }

            _zones = zones.Zones.Select(zone => (zone.Name, zone.Outline.Select(point => point.ToMap()).ToArray())).ToArray();
        }

        public void Draw(DebugCanvas canvas)
        {
            foreach ((string name, MapPosition[] outline) in _zones)
            {
                canvas.Polyline(outline, DebugPalette.Zone, closed: true);
                canvas.Label(name, outline[0], DebugPalette.Zone);
            }

            foreach (MapArea rectangle in _rectangles)
            {
                canvas.Rectangle(rectangle, DebugPalette.Collision);
            }

            foreach (MapArea ellipse in _ellipses)
            {
                canvas.Ellipse(ellipse, DebugPalette.Collision);
            }

            foreach (MapPosition[] polygon in _polygons)
            {
                canvas.Polyline(polygon, DebugPalette.Collision, closed: true);
            }
        }
    }
}
