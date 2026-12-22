using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace RpgEmpire.Tiled
{
    /// <summary>
    /// Lecteur TMX et TSX limité aux fonctionnalités utilisées par la carte du jeu. Tout le reste lève une
    /// <see cref="TiledFormatException"/>.
    /// </summary>
    public sealed class TiledReader
    {
        private const uint HorizontalBit = 0x80000000;
        private const uint VerticalBit = 0x40000000;
        private const uint DiagonalBit = 0x20000000;
        private const uint HexagonalBit = 0x10000000;
        private const uint IdMask = 0x0FFFFFFF;

        private readonly Func<string, Stream> _open;

        /// <summary>Lit depuis le disque.</summary>
        public TiledReader()
            : this(File.OpenRead)
        {
        }

        /// <summary>Lit via la fonction donnée, qui reçoit des chemins séparés par « / ».</summary>
        public TiledReader(Func<string, Stream> open) =>
            _open = open ?? throw new ArgumentNullException(nameof(open));

        public TiledMap ReadMap(string path)
        {
            path = Normalize(path);
            TiledNode root = Load(path, "map", null);
            root.AllowAttributes(
                "version", "tiledversion", "orientation", "renderorder", "width", "height", "tilewidth",
                "tileheight", "infinite", "nextlayerid", "nextobjectid");
            root.RequireValue("orientation", "orthogonal");
            root.RequireValue("renderorder", "right-down");
            root.RequireValue("infinite", "0");

            int width = root.Int("width", 1);
            int height = root.Int("height", 1);
            int tileWidth = root.Int("tilewidth", 1);
            int tileHeight = root.Int("tileheight", 1);

            var tilesets = new List<MapTileset>();
            var layers = new List<TiledLayer>();
            TiledProperties properties = TiledProperties.Empty;
            foreach (TiledNode child in root.Children)
            {
                switch (child.Tag)
                {
                    case "properties":
                        properties = ReadProperties(child);
                        break;
                    case "tileset":
                        tilesets.Add(ReadTilesetReference(child, tilesets, tileWidth, tileHeight));
                        break;
                    case "layer":
                        layers.Add(ReadTileLayer(child, width, height, tilesets));
                        break;
                    case "objectgroup":
                        layers.Add(ReadObjectLayer(child, height, tileWidth, tileHeight));
                        break;
                    default:
                        throw child.Unsupported();
                }
            }

            return new TiledMap(path, width, height, tileWidth, tileHeight, tilesets, layers, properties);
        }

        public Tileset ReadTileset(string path) => ReadTileset(Normalize(path), null);

        private MapTileset ReadTilesetReference(
            TiledNode node, List<MapTileset> previous, int tileWidth, int tileHeight)
        {
            if (node.OptionalString("source") == null)
            {
                throw node.Error("tileset intégré à la carte non géré, un fichier externe est attendu");
            }

            node.AllowAttributes("firstgid", "source");
            int firstGid = node.Int("firstgid", 1);
            if (previous.Count > 0)
            {
                MapTileset last = previous[previous.Count - 1];
                if (firstGid < last.FirstGid + last.Tileset.TileCount)
                {
                    throw node.Error($"firstgid={firstGid} chevauche le tileset « {last.Tileset.Name} »");
                }
            }

            Tileset tileset = ReadTileset(Resolve(node.File, node.String("source")), node);
            if (tileset.TileWidth != tileWidth || tileset.TileHeight != tileHeight)
            {
                throw node.Error(
                    $"tuiles de {tileset.TileWidth}x{tileset.TileHeight} px non gérées, "
                    + $"la carte est en {tileWidth}x{tileHeight}");
            }

            return new MapTileset(firstGid, tileset);
        }

        private Tileset ReadTileset(string path, TiledNode? reference)
        {
            TiledNode root = Load(path, "tileset", reference);
            root.AllowAttributes(
                "version", "tiledversion", "name", "tilewidth", "tileheight", "tilecount", "columns");
            int tileWidth = root.Int("tilewidth", 1);
            int tileHeight = root.Int("tileheight", 1);
            int tileCount = root.Int("tilecount", 1);
            int columns = root.Int("columns", 1);

            TiledNode? image = null;
            var animations = new Dictionary<int, TileAnimation>();
            var tileProperties = new Dictionary<int, TiledProperties>();
            TiledProperties properties = TiledProperties.Empty;
            foreach (TiledNode child in root.Children)
            {
                switch (child.Tag)
                {
                    case "properties":
                        properties = ReadProperties(child);
                        break;
                    case "image" when image == null:
                        image = child;
                        break;
                    case "tile":
                        ReadTile(child, tileCount, animations, tileProperties);
                        break;
                    case "wangsets":
                        // Pinceaux de terrain de l'éditeur : sans effet sur la carte enregistrée.
                        break;
                    default:
                        throw child.Unsupported();
                }
            }

            if (image == null)
            {
                throw root.Error("élément <image> manquant");
            }

            TiledNode source = image.Value;
            source.AllowAttributes("source", "width", "height");
            int imageWidth = source.Int("width", 1);
            int imageHeight = source.Int("height", 1);
            int rows = (tileCount + columns - 1) / columns;
            if ((long)columns * tileWidth > imageWidth || (long)rows * tileHeight > imageHeight)
            {
                throw source.Error(
                    $"image de {imageWidth}x{imageHeight} px trop petite pour {columns}x{rows} tuiles "
                    + $"de {tileWidth}x{tileHeight}");
            }

            return new Tileset(
                path, root.String("name"), tileWidth, tileHeight, tileCount, columns,
                Resolve(path, source.String("source")), imageWidth, imageHeight,
                animations, tileProperties, properties);
        }

        private static void ReadTile(
            TiledNode node, int tileCount,
            Dictionary<int, TileAnimation> animations, Dictionary<int, TiledProperties> tileProperties)
        {
            node.AllowAttributes("id");
            int id = ReadLocalId(node, "id", tileCount);
            foreach (TiledNode child in node.Children)
            {
                switch (child.Tag)
                {
                    case "properties":
                        tileProperties[id] = ReadProperties(child);
                        break;
                    case "animation":
                        animations[id] = ReadAnimation(child, tileCount);
                        break;
                    default:
                        throw child.Unsupported();
                }
            }
        }

        private static TileAnimation ReadAnimation(TiledNode node, int tileCount)
        {
            node.AllowAttributes();
            var frames = new List<TileFrame>();
            foreach (TiledNode child in node.Children)
            {
                if (child.Tag != "frame")
                {
                    throw child.Unsupported();
                }

                child.AllowAttributes("tileid", "duration");
                frames.Add(new TileFrame(ReadLocalId(child, "tileid", tileCount), child.Int("duration", 1)));
            }

            return frames.Count > 0 ? new TileAnimation(frames) : throw node.Error("animation sans image");
        }

        private static int ReadLocalId(TiledNode node, string attribute, int tileCount)
        {
            int id = node.Int(attribute, 0);
            return id < tileCount
                ? id
                : throw node.Error($"{attribute}={id} hors du tileset, qui contient {tileCount} tuiles");
        }

        private static TileLayer ReadTileLayer(
            TiledNode node, int mapWidth, int mapHeight, List<MapTileset> tilesets)
        {
            node.AllowAttributes("id", "name", "width", "height", "visible");
            int width = node.Int("width", 1);
            int height = node.Int("height", 1);
            if (width != mapWidth || height != mapHeight)
            {
                throw node.Error($"calque de {width}x{height} dans une carte de {mapWidth}x{mapHeight}");
            }

            TileRef[]? cells = null;
            TiledProperties properties = TiledProperties.Empty;
            foreach (TiledNode child in node.Children)
            {
                switch (child.Tag)
                {
                    case "properties":
                        properties = ReadProperties(child);
                        break;
                    case "data" when cells == null:
                        cells = ReadCsv(child, width, height, tilesets);
                        break;
                    default:
                        throw child.Unsupported();
                }
            }

            if (cells == null)
            {
                throw node.Error("élément <data> manquant");
            }

            return new TileLayer(
                node.Int("id", 0), node.OptionalString("name") ?? "", node.Visible(), properties,
                width, height, cells);
        }

        private static TileRef[] ReadCsv(TiledNode node, int width, int height, List<MapTileset> tilesets)
        {
            node.AllowAttributes("encoding", "compression");
            if (node.OptionalString("compression") is string compression)
            {
                throw node.Error($"compression \"{compression}\" non gérée");
            }

            node.RequireValue("encoding", "csv");
            foreach (TiledNode child in node.Children)
            {
                throw child.Unsupported();
            }

            string csv = node.Text;
            var cells = new TileRef[checked(width * height)];
            int position = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0)
                {
                    SkipBlanks(csv, ref position);
                    if (position == csv.Length)
                    {
                        throw node.Error($"{i} cases trouvées, {cells.Length} attendues");
                    }

                    if (csv[position++] != ',')
                    {
                        throw CellError(node, i, width, $"virgule attendue, « {csv[position - 1]} » trouvé");
                    }
                }

                SkipBlanks(csv, ref position);
                int start = position;
                ulong gid = 0;
                while (position < csv.Length && csv[position] >= '0' && csv[position] <= '9' && gid <= uint.MaxValue)
                {
                    gid = gid * 10 + (uint)(csv[position++] - '0');
                }

                if (position == start || gid > uint.MaxValue)
                {
                    throw CellError(node, i, width, "gid sur 32 bits attendu");
                }

                if (!TryDecode((uint)gid, tilesets, out cells[i], out string? reason))
                {
                    throw CellError(node, i, width, reason);
                }
            }

            SkipBlanks(csv, ref position);
            return position == csv.Length ? cells : throw node.Error($"plus de {cells.Length} cases");
        }

        private static TiledFormatException CellError(TiledNode node, int index, int width, string reason) =>
            node.Error($"case colonne {index % width}, ligne {index / width} depuis le haut : {reason}");

        private static void SkipBlanks(string text, ref int position)
        {
            while (position < text.Length && char.IsWhiteSpace(text[position]))
            {
                position++;
            }
        }

        private static bool TryDecode(
            uint gid, List<MapTileset> tilesets, out TileRef tile, [NotNullWhen(false)] out string? reason)
        {
            tile = default;
            reason = null;
            if (gid == 0)
            {
                return true;
            }

            if ((gid & HexagonalBit) != 0)
            {
                reason = $"gid {gid} : rotation hexagonale non gérée";
                return false;
            }

            int id = (int)(gid & IdMask);
            int low = 0;
            int high = tilesets.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                int localId = id - tilesets[middle].FirstGid;
                if (localId < 0)
                {
                    high = middle - 1;
                }
                else if (localId >= tilesets[middle].Tileset.TileCount)
                {
                    low = middle + 1;
                }
                else
                {
                    TileFlip flip = ((gid & HorizontalBit) != 0 ? TileFlip.Horizontal : TileFlip.None)
                        | ((gid & VerticalBit) != 0 ? TileFlip.Vertical : TileFlip.None)
                        | ((gid & DiagonalBit) != 0 ? TileFlip.Diagonal : TileFlip.None);
                    tile = new TileRef(middle, localId, flip);
                    return true;
                }
            }

            reason = $"gid {gid} (tuile {id}) absent des tilesets";
            return false;
        }

        private static ObjectLayer ReadObjectLayer(TiledNode node, int mapHeight, int tileWidth, int tileHeight)
        {
            node.AllowAttributes("id", "name", "visible");
            var objects = new List<TiledObject>();
            TiledProperties properties = TiledProperties.Empty;
            foreach (TiledNode child in node.Children)
            {
                switch (child.Tag)
                {
                    case "properties":
                        properties = ReadProperties(child);
                        break;
                    case "object":
                        objects.Add(ReadObject(child, mapHeight, tileWidth, tileHeight));
                        break;
                    default:
                        throw child.Unsupported();
                }
            }

            return new ObjectLayer(
                node.Int("id", 0), node.OptionalString("name") ?? "", node.Visible(), properties, objects);
        }

        private static TiledObject ReadObject(TiledNode node, int mapHeight, int tileWidth, int tileHeight)
        {
            node.AllowAttributes("id", "name", "x", "y", "width", "height", "visible");

            TiledNode? shapeNode = null;
            var shape = TiledShape.Rectangle;
            TiledProperties properties = TiledProperties.Empty;
            foreach (TiledNode child in node.Children)
            {
                if (child.Tag == "properties")
                {
                    properties = ReadProperties(child);
                    continue;
                }

                if (shapeNode != null)
                {
                    throw child.Error("l'objet a déjà une forme");
                }

                shapeNode = child;
                switch (child.Tag)
                {
                    case "ellipse":
                        child.AllowAttributes();
                        shape = TiledShape.Ellipse;
                        break;
                    case "point":
                        child.AllowAttributes();
                        shape = TiledShape.Point;
                        break;
                    case "polygon":
                        child.AllowAttributes("points");
                        shape = TiledShape.Polygon;
                        break;
                    default:
                        throw child.Unsupported();
                }
            }

            double x = node.Double("x");
            double y = node.Double("y");
            double width = node.OptionalSize("width");
            double height = node.OptionalSize("height");
            if ((shape == TiledShape.Point || shape == TiledShape.Polygon) && (width > 0 || height > 0))
            {
                throw node.Error("width et height non gérés pour un point ou un polygone");
            }

            TiledVector ToLogical(double pixelX, double pixelY) =>
                new TiledVector(pixelX / tileWidth, mapHeight - pixelY / tileHeight);

            TiledVector[] vertices = Array.Empty<TiledVector>();
            TiledRect bounds;
            if (shapeNode is TiledNode polygon && shape == TiledShape.Polygon)
            {
                vertices = ReadPoints(polygon)
                    .Select(point => ToLogical(x + point.X, y + point.Y))
                    .ToArray();
                double left = vertices.Min(vertex => vertex.X);
                double bottom = vertices.Min(vertex => vertex.Y);
                bounds = new TiledRect(
                    left, bottom, vertices.Max(vertex => vertex.X) - left, vertices.Max(vertex => vertex.Y) - bottom);
            }
            else
            {
                // Tiled place l'origine en haut à gauche de la forme.
                TiledVector corner = ToLogical(x, y + height);
                bounds = new TiledRect(corner.X, corner.Y, width / tileWidth, height / tileHeight);
            }

            return new TiledObject(
                node.Int("id", 0), node.OptionalString("name") ?? "", node.Visible(), shape, bounds, vertices,
                properties);
        }

        private static List<TiledVector> ReadPoints(TiledNode node)
        {
            var points = new List<TiledVector>();
            foreach (string pair in node.String("points").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = pair.Split(',');
                if (parts.Length != 2)
                {
                    throw node.Error($"points : couple x,y attendu, « {pair} » trouvé");
                }

                points.Add(new TiledVector(node.ParseDouble("points", parts[0]), node.ParseDouble("points", parts[1])));
            }

            return points.Count >= 3 ? points : throw node.Error($"{points.Count} sommets, 3 au minimum");
        }

        private static TiledProperties ReadProperties(TiledNode node)
        {
            node.AllowAttributes();
            var values = new Dictionary<string, object>();
            foreach (TiledNode child in node.Children)
            {
                if (child.Tag != "property")
                {
                    throw child.Unsupported();
                }

                child.AllowAttributes("name", "type", "value");
                if (!values.TryAdd(child.String("name"), ReadPropertyValue(child)))
                {
                    throw child.Error("propriété en double");
                }
            }

            return new TiledProperties(values);
        }

        private static object ReadPropertyValue(TiledNode node)
        {
            string type = node.OptionalString("type") ?? "string";
            switch (type)
            {
                case "string":
                    // Tiled écrit les textes de plusieurs lignes dans le corps de l'élément.
                    return node.OptionalString("value") ?? node.Text;
                case "int":
                    return node.ParseInt("value", node.String("value"));
                case "float":
                    return node.Double("value");
                case "bool":
                    string value = node.String("value");
                    return value == "true" || (value == "false"
                        ? false
                        : throw node.Error($"value : true ou false attendu, « {value} » trouvé"));
                default:
                    throw node.Error($"type de propriété \"{type}\" non géré");
            }
        }

        private TiledNode Load(string path, string expectedTag, TiledNode? reference)
        {
            Stream stream;
            try
            {
                stream = _open(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                string reason = $"lecture de {path} impossible : {e.Message}";
                throw reference?.Error(reason, e)
                    ?? new TiledFormatException(path, $"<{expectedTag}>", 0, reason, e);
            }

            using (stream)
            {
                return TiledNode.LoadRoot(path, stream, expectedTag);
            }
        }

        private static string Resolve(string fromFile, string relative) =>
            Normalize(Path.Combine(Path.GetDirectoryName(fromFile) ?? "", relative));

        /// <summary>Unifie les séparateurs et réduit les « .. » sans dépendre du dossier courant.</summary>
        private static string Normalize(string path)
        {
            var segments = new List<string>();
            foreach (string segment in path.Replace('\\', '/').Split('/'))
            {
                bool hasParent = segments.Count > 0 && segments[segments.Count - 1] != ".."
                    && segments[segments.Count - 1] != "";
                if (segment == ".." && hasParent)
                {
                    segments.RemoveAt(segments.Count - 1);
                }
                else if (segment != ".")
                {
                    segments.Add(segment);
                }
            }

            return string.Join("/", segments);
        }
    }
}
