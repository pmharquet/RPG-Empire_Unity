using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>Une tuile de tileset. Une seule instance par (tileset, id) suffit.</summary>
    public sealed class TileDefinition
    {
        public TileDefinition(
            int tileset, int localId, TileKind kind, TileOpacity opacity = TileOpacity.Opaque,
            Sides lowSides = Sides.None, IReadOnlyList<int> frames = null, float frameDuration = 0)
        {
            Tileset = tileset;
            LocalId = localId;
            Kind = kind;
            Opacity = opacity;
            LowSides = lowSides;
            Frames = frames ?? new[] { localId };
            FrameDuration = frameDuration;
        }

        public int Tileset { get; }

        public int LocalId { get; }

        public TileKind Kind { get; }

        public TileOpacity Opacity { get; }

        /// <summary>Côtés au-delà desquels le sol est plus bas (liseré de plateau).</summary>
        public Sides LowSides { get; }

        /// <summary>Ids locaux des frames, l'id lui-même si la tuile est fixe.</summary>
        public IReadOnlyList<int> Frames { get; }

        /// <summary>Durée d'une frame, en secondes.</summary>
        public float FrameDuration { get; }
    }

    public readonly struct MapTile
    {
        public MapTile(TileDefinition definition, TileFlips flips = TileFlips.None)
        {
            Definition = definition;
            Flips = flips;
        }

        /// <summary>Null pour une case vide.</summary>
        public TileDefinition Definition { get; }

        public TileFlips Flips { get; }

        public bool IsEmpty => Definition == null;
    }

    public sealed class ReliefLayer
    {
        private readonly MapTile[] _tiles;

        public ReliefLayer(string name, bool aboveCharacters, int width, int height)
        {
            Name = name;
            AboveCharacters = aboveCharacters;
            Width = width;
            Height = height;
            _tiles = new MapTile[width * height];
        }

        public string Name { get; }

        /// <summary>Calque peint après les personnages dans le jeu d'origine (deco-3 et toit-*).</summary>
        public bool AboveCharacters { get; }

        public int Width { get; }

        public int Height { get; }

        /// <summary>Case à la colonne x et à la ligne donnée, comptée depuis le bas.</summary>
        public MapTile this[int x, int line]
        {
            get => _tiles[line * Width + x];
            set => _tiles[line * Width + x] = value;
        }
    }

    /// <summary>Carte peinte : calques du fond vers l'avant, tous de même taille.</summary>
    public sealed class ReliefMap
    {
        public ReliefMap(IReadOnlyList<ReliefLayer> layers)
        {
            if (layers == null || layers.Count == 0)
            {
                throw new ArgumentException("Au moins un calque est attendu.", nameof(layers));
            }

            Layers = layers;
            Width = layers[0].Width;
            Height = layers[0].Height;
            bool above = false;
            foreach (ReliefLayer layer in layers)
            {
                if (layer.Width != Width || layer.Height != Height)
                {
                    throw new ArgumentException($"Calque « {layer.Name} » : taille différente.", nameof(layers));
                }

                if (above && !layer.AboveCharacters)
                {
                    throw new ArgumentException(
                        $"Calque « {layer.Name} » : sous les personnages mais peint après un calque du dessus.",
                        nameof(layers));
                }

                above = layer.AboveCharacters;
            }
        }

        public IReadOnlyList<ReliefLayer> Layers { get; }

        public int Width { get; }

        public int Height { get; }
    }

    public enum ConflictKind
    {
        /// <summary>Falaise, mur ou escalier dont la hauteur peinte n'est pas celle retenue.</summary>
        StepMismatch,

        /// <summary>Deux cases de sol voisines à des hauteurs différentes, sans falaise ni liseré entre elles.</summary>
        Seam,
    }

    public readonly struct ReliefConflict
    {
        public ReliefConflict(ConflictKind kind, int x, int line, int expected, int actual)
        {
            Kind = kind;
            X = x;
            Line = line;
            Expected = expected;
            Actual = actual;
        }

        public ConflictKind Kind { get; }

        public int X { get; }

        public int Line { get; }

        /// <summary>Dénivelé (ou hauteur imposée) attendu.</summary>
        public int Expected { get; }

        public int Actual { get; }

        public override string ToString() => $"{Kind} ({X}, {Line}) : attendu {Expected}, retenu {Actual}";
    }
}
