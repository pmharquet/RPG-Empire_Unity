using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Relevé manuel des hauteurs (clé « niveaux » de Data/relief/relief.json). Il prime sur ce que le solveur
    /// déduit des tuiles ; une case marquée d'un autre symbole que ceux de la légende est laissée au solveur.
    /// </summary>
    public sealed class ReliefSurvey
    {
        private readonly IReadOnlyList<string> _levels;

        /// <param name="levels">Une chaîne par ligne, celle du bas de la carte en premier.</param>
        /// <param name="waterRecess">
        /// Creux de l'eau sous sa berge. Il ne s'applique pas aux cases de niveau négatif, déjà en contrebas.
        /// </param>
        public ReliefSurvey(IReadOnlyList<string> levels, float waterRecess = 0.25f)
        {
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            WaterRecess = waterRecess;
        }

        public float WaterRecess { get; }

        public int Width => _levels[0].Length;

        public int Height => _levels.Count;

        internal char this[int x, int line] => _levels[line][x];

        /// <summary>Niveau relevé, null sur une face, une pente ou une case non relevée.</summary>
        public int? LevelAt(int x, int line)
        {
            char symbol = this[x, line];
            return symbol == '-' ? -1 : symbol >= '0' && symbol <= '9' ? symbol - '0' : (int?)null;
        }
    }

    /// <summary>
    /// Objet peint de plusieurs tuiles (arbre, colonne, cheminée…), relevé dans objets.json : toutes ses tuiles
    /// se dressent dans un même plan vertical, au-dessus de sa ligne de pied.
    /// </summary>
    public sealed class PaintedObject
    {
        public PaintedObject(int footLine, bool lying, IReadOnlyList<PaintedObjectTile> tiles)
        {
            FootLine = footLine;
            Lying = lying;
            Tiles = tiles;
        }

        /// <summary>Ligne de la rangée des pieds, comptée depuis le bas de la carte.</summary>
        public int FootLine { get; }

        /// <summary>Objet couché : il épouse ce qu'il recouvre.</summary>
        public bool Lying { get; }

        public IReadOnlyList<PaintedObjectTile> Tiles { get; }
    }

    public readonly struct PaintedObjectTile : IEquatable<PaintedObjectTile>
    {
        public PaintedObjectTile(int x, int line, int tileset, int localId)
        {
            X = x;
            Line = line;
            Tileset = tileset;
            LocalId = localId;
        }

        public int X { get; }

        public int Line { get; }

        public int Tileset { get; }

        public int LocalId { get; }

        public bool Equals(PaintedObjectTile other) =>
            X == other.X && Line == other.Line && Tileset == other.Tileset && LocalId == other.LocalId;

        public override bool Equals(object obj) => obj is PaintedObjectTile other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Line, Tileset, LocalId);
    }
}
