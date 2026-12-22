using System.Collections.Generic;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.EditMode.Audio
{
    /// <summary>Rejoue des valeurs dans [0 ; 1[ en boucle.</summary>
    internal sealed class FakeRandom : IRandom
    {
        private readonly IReadOnlyList<double> _values;
        private int _index;

        public FakeRandom(params double[] values)
        {
            _values = values;
        }

        public int Draws => _index;

        public double NextDouble() => _values[_index++ % _values.Count];

        public int Next(int minInclusive, int maxExclusive) =>
            minInclusive + (int)(NextDouble() * (maxExclusive - minInclusive));
    }
}
