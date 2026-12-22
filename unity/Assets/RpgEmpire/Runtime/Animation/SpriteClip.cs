using System;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>Orientation affichée d'un personnage. Les planches n'utilisent aucun miroir.</summary>
    public enum SpriteDirection
    {
        Down = 0,
        Up = 1,
        Left = 2,
        Right = 3,
    }

    /// <summary>Cellule d'une planche, ligne 0 en haut.</summary>
    public readonly struct SpriteCell : IEquatable<SpriteCell>
    {
        public SpriteCell(int row, int column)
        {
            Row = row;
            Column = column;
        }

        public int Row { get; }

        public int Column { get; }

        public bool Equals(SpriteCell other) => Row == other.Row && Column == other.Column;

        public override bool Equals(object? obj) => obj is SpriteCell other && Equals(other);

        public override int GetHashCode() => (Row * 397) ^ Column;

        public override string ToString() => $"({Row}, {Column})";
    }

    /// <summary>Clip immuable, partagé par tous les personnages du même type.</summary>
    public sealed class SpriteClip
    {
        public const int DirectionCount = 4;

        private readonly double[] _frameEnds;
        private readonly SpriteCell[][] _cells;

        /// <param name="cellsByDirection">
        /// Une suite de cellules par <see cref="SpriteDirection"/>. Une orientation absente (null)
        /// reprend la vue de face, seule obligatoire : c'est le cas des PNJ.
        /// </param>
        public SpriteClip(string id, bool loop, float[] durations, SpriteCell[]?[] cellsByDirection)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("Identifiant de clip vide.", nameof(id));
            }

            if (durations == null || durations.Length == 0)
            {
                throw new ArgumentException($"{id} : aucune durée.", nameof(durations));
            }

            if (cellsByDirection == null || cellsByDirection.Length != DirectionCount
                || !(cellsByDirection[0] is SpriteCell[] front))
            {
                throw new ArgumentException($"{id} : vue de face absente.", nameof(cellsByDirection));
            }

            Id = id;
            Loop = loop;

            _frameEnds = new double[durations.Length];
            double end = 0;
            for (int i = 0; i < durations.Length; i++)
            {
                if (!(durations[i] > 0f))
                {
                    throw new ArgumentException($"{id} : durée nulle ou négative.", nameof(durations));
                }

                end += durations[i];
                _frameEnds[i] = end;
            }

            _cells = new SpriteCell[DirectionCount][];
            for (int d = 0; d < DirectionCount; d++)
            {
                SpriteCell[] source = cellsByDirection[d] ?? front;
                if (source.Length != durations.Length)
                {
                    throw new ArgumentException($"{id} : cellules et durées différentes.", nameof(cellsByDirection));
                }

                _cells[d] = (SpriteCell[])source.Clone();
            }
        }

        public string Id { get; }

        public bool Loop { get; }

        public int FrameCount => _frameEnds.Length;

        /// <summary>Durée d'un passage complet, en secondes.</summary>
        public double Duration => _frameEnds[_frameEnds.Length - 1];

        /// <summary>Ramène un temps écoulé dans le clip : modulo la durée s'il boucle, borné à la fin sinon.</summary>
        public double Normalize(double elapsed)
        {
            if (elapsed < Duration)
            {
                return elapsed;
            }

            return Loop ? elapsed % Duration : Duration;
        }

        /// <summary>Frame affichée. Un clip non bouclé reste sur sa dernière frame.</summary>
        public int FrameIndexAt(double elapsed)
        {
            double time = Normalize(elapsed);
            for (int i = 0; i < _frameEnds.Length; i++)
            {
                if (time < _frameEnds[i])
                {
                    return i;
                }
            }

            return _frameEnds.Length - 1;
        }

        public SpriteCell CellAt(SpriteDirection direction, int frameIndex) => _cells[(int)direction][frameIndex];
    }
}
