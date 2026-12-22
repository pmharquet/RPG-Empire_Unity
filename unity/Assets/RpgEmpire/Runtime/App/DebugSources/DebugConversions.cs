using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Diagnostics;

namespace RpgEmpire.Runtime.App.DebugSources
{
    internal static class DebugConversions
    {
        public static MapPosition ToMap(this TileVector position) => new MapPosition(position.X, position.Y);

        public static MapPosition ToMap(this TilePoint point) => new MapPosition((float)point.X, (float)point.L);

        public static MapArea ToArea(this TileRect rect) =>
            new MapArea((float)rect.MinX, (float)rect.MinL, (float)rect.Width, (float)rect.Depth);
    }
}
