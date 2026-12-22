using System;
using System.Collections.Generic;

namespace RpgEmpire.Tiled
{
    /// <summary>Contenu d'une case. La valeur par défaut est une case vide.</summary>
    public readonly struct TileRef
    {
        private readonly int _tilesetNumber;

        internal TileRef(int tilesetIndex, int localId, TileFlip flip)
        {
            _tilesetNumber = tilesetIndex + 1;
            LocalId = localId;
            Flip = flip;
        }

        public bool IsEmpty => _tilesetNumber == 0;

        /// <summary>Indice dans <see cref="TiledMap.Tilesets"/>, -1 pour une case vide.</summary>
        public int TilesetIndex => _tilesetNumber - 1;

        public int LocalId { get; }

        public TileFlip Flip { get; }
    }

    public readonly struct PlacedTile
    {
        internal PlacedTile(int column, int line, TileRef tile)
        {
            Column = column;
            Line = line;
            Tile = tile;
        }

        public int Column { get; }

        /// <summary>Ligne comptée depuis le bas : la tuile couvre [Line, Line + 1].</summary>
        public int Line { get; }

        public TileRef Tile { get; }
    }

    public sealed class TileLayer : TiledLayer
    {
        // Ordre du fichier : ligne du haut en premier.
        private readonly TileRef[] _cells;

        internal TileLayer(
            int id, string name, bool visible, TiledProperties properties, int width, int height, TileRef[] cells)
            : base(id, name, visible, properties)
        {
            Width = width;
            Height = height;
            _cells = cells;
        }

        public int Width { get; }

        public int Height { get; }

        /// <summary>Case à la colonne et à la ligne données, ligne 0 en bas de la carte.</summary>
        public TileRef this[int column, int line]
        {
            get
            {
                if (column < 0 || column >= Width)
                {
                    throw new ArgumentOutOfRangeException(nameof(column), column, $"Largeur : {Width}.");
                }

                if (line < 0 || line >= Height)
                {
                    throw new ArgumentOutOfRangeException(nameof(line), line, $"Hauteur : {Height}.");
                }

                return _cells[(Height - 1 - line) * Width + column];
            }
        }

        /// <summary>Cases non vides, de haut en bas puis de gauche à droite (ordre de rendu right-down).</summary>
        public IEnumerable<PlacedTile> EnumerateTiles()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (!_cells[i].IsEmpty)
                {
                    yield return new PlacedTile(i % Width, Height - 1 - i / Width, _cells[i]);
                }
            }
        }
    }
}
