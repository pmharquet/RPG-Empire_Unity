using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tiled
{
    /// <summary>
    /// Carte orthogonale finie. Toutes les positions exposées sont logiques : en tuiles, origine au coin bas
    /// gauche de la carte, axe vers le haut.
    /// </summary>
    public sealed class TiledMap
    {
        internal TiledMap(
            string path, int width, int height, int tileWidth, int tileHeight,
            IReadOnlyList<MapTileset> tilesets, IReadOnlyList<TiledLayer> layers, TiledProperties properties)
        {
            Path = path;
            Width = width;
            Height = height;
            TileWidth = tileWidth;
            TileHeight = tileHeight;
            Tilesets = tilesets;
            Layers = layers;
            TileLayers = layers.OfType<TileLayer>().ToArray();
            ObjectLayers = layers.OfType<ObjectLayer>().ToArray();
            Properties = properties;
        }

        public string Path { get; }

        /// <summary>Largeur en tuiles.</summary>
        public int Width { get; }

        /// <summary>Hauteur en tuiles.</summary>
        public int Height { get; }

        public int TileWidth { get; }

        public int TileHeight { get; }

        public IReadOnlyList<MapTileset> Tilesets { get; }

        /// <summary>Tous les calques, du fond vers l'avant.</summary>
        public IReadOnlyList<TiledLayer> Layers { get; }

        public IReadOnlyList<TileLayer> TileLayers { get; }

        public IReadOnlyList<ObjectLayer> ObjectLayers { get; }

        public TiledProperties Properties { get; }

        public TileLayer GetTileLayer(string name) => Find(TileLayers, name);

        public ObjectLayer GetObjectLayer(string name) => Find(ObjectLayers, name);

        private T Find<T>(IReadOnlyList<T> layers, string name) where T : TiledLayer =>
            layers.FirstOrDefault(layer => layer.Name == name)
            ?? throw new KeyNotFoundException($"{Path} : aucun {typeof(T).Name} nommé « {name} ».");
    }

    public sealed class MapTileset
    {
        internal MapTileset(int firstGid, Tileset tileset)
        {
            FirstGid = firstGid;
            Tileset = tileset;
        }

        public int FirstGid { get; }

        public Tileset Tileset { get; }
    }

    public abstract class TiledLayer
    {
        private protected TiledLayer(int id, string name, bool visible, TiledProperties properties)
        {
            Id = id;
            Name = name;
            Visible = visible;
            Properties = properties;
        }

        public int Id { get; }

        public string Name { get; }

        public bool Visible { get; }

        public TiledProperties Properties { get; }
    }
}
