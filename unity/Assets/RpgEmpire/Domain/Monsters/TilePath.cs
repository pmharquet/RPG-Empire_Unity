using System;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>
    /// Chemin réutilisable, de capacité fixe : départ, virages et arrivée, tous au centre d'une tuile.
    /// Un chemin trop long est tronqué ; il suffit d'en redemander un au bout.
    /// </summary>
    public sealed class TilePath
    {
        private readonly TileVector[] _points;
        private int _next;

        public TilePath(int capacity = 32)
        {
            if (capacity < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            _points = new TileVector[capacity];
        }

        public int Count { get; private set; }

        public bool IsDone => _next >= Count;

        /// <summary>Prochain point à atteindre. N'a de sens que si <see cref="IsDone"/> est faux.</summary>
        public TileVector Next => _points[_next];

        /// <summary>Points encore à atteindre, sans copie. À lire avant la prochaine modification du chemin.</summary>
        public ReadOnlySpan<TileVector> Remaining =>
            IsDone ? default : new ReadOnlySpan<TileVector>(_points, _next, Count - _next);

        public TileVector this[int index] => index < Count ? _points[index] : throw new ArgumentOutOfRangeException(nameof(index));

        public void Clear()
        {
            Count = 0;
            _next = 0;
        }

        public void Advance() => _next++;

        /// <summary>Faux si le chemin est plein.</summary>
        internal bool TryAdd(TileVector point)
        {
            if (Count == _points.Length)
            {
                return false;
            }

            _points[Count++] = point;
            return true;
        }
    }
}
