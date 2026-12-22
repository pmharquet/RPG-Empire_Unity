using System;
using System.Collections.Generic;

namespace RpgEmpire.Tiled
{
    /// <summary>Tileset externe : une image découpée en grille, sans marge ni espacement.</summary>
    public sealed class Tileset
    {
        internal Tileset(
            string path, string name, int tileWidth, int tileHeight, int tileCount, int columns,
            string imagePath, int imageWidth, int imageHeight,
            IReadOnlyDictionary<int, TileAnimation> animations,
            IReadOnlyDictionary<int, TiledProperties> tileProperties,
            TiledProperties properties)
        {
            Path = path;
            Name = name;
            TileWidth = tileWidth;
            TileHeight = tileHeight;
            TileCount = tileCount;
            Columns = columns;
            ImagePath = imagePath;
            ImageWidth = imageWidth;
            ImageHeight = imageHeight;
            Animations = animations;
            TileProperties = tileProperties;
            Properties = properties;
        }

        public string Path { get; }

        public string Name { get; }

        public int TileWidth { get; }

        public int TileHeight { get; }

        public int TileCount { get; }

        public int Columns { get; }

        /// <summary>Chemin de l'image, résolu par rapport au fichier TSX.</summary>
        public string ImagePath { get; }

        public int ImageWidth { get; }

        public int ImageHeight { get; }

        /// <summary>Animations par id local de tuile.</summary>
        public IReadOnlyDictionary<int, TileAnimation> Animations { get; }

        /// <summary>Propriétés par id local, uniquement pour les tuiles qui en ont.</summary>
        public IReadOnlyDictionary<int, TiledProperties> TileProperties { get; }

        public TiledProperties Properties { get; }

        /// <summary>Zone de la tuile dans l'image, en pixels, origine en bas à gauche (convention Unity).</summary>
        public TiledRect GetPixelRect(int localId)
        {
            if (localId < 0 || localId >= TileCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(localId), localId, $"Le tileset « {Name} » contient {TileCount} tuiles.");
            }

            int column = localId % Columns;
            int row = localId / Columns;
            return new TiledRect(
                column * TileWidth, ImageHeight - (row + 1) * TileHeight, TileWidth, TileHeight);
        }

        /// <summary>UV normalisées (origine en bas à gauche) à affecter à chaque coin du quad affiché.</summary>
        public TileCorners GetUvs(int localId, TileFlip flip)
        {
            TiledRect rect = GetPixelRect(localId);
            TileCorners source = flip.SourceCorners();
            return new TileCorners(
                ToUv(rect, source.BottomLeft),
                ToUv(rect, source.TopLeft),
                ToUv(rect, source.TopRight),
                ToUv(rect, source.BottomRight));
        }

        private TiledVector ToUv(TiledRect rect, TiledVector point) => new TiledVector(
            (rect.X + point.X * rect.Width) / ImageWidth,
            (rect.Y + point.Y * rect.Height) / ImageHeight);
    }

    public readonly struct TileFrame
    {
        public TileFrame(int localId, int durationMs)
        {
            LocalId = localId;
            DurationMs = durationMs;
        }

        public int LocalId { get; }

        public int DurationMs { get; }
    }

    public sealed class TileAnimation
    {
        internal TileAnimation(IReadOnlyList<TileFrame> frames)
        {
            Frames = frames;
            foreach (TileFrame frame in frames)
            {
                TotalDurationMs += frame.DurationMs;
            }
        }

        public IReadOnlyList<TileFrame> Frames { get; }

        public int TotalDurationMs { get; }
    }
}
