using System;

namespace RpgEmpire.Domain.Common
{
    /// <summary>Hasard reproductible (SplitMix64) : une même graine donne la même suite sur toute plateforme.</summary>
    public sealed class SeededRandom : IRandom
    {
        private ulong _state;

        public SeededRandom(int seed)
        {
            _state = unchecked((ulong)seed);
        }

        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }

        public int Next(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "La borne haute doit dépasser la borne basse.");
            }

            var range = (ulong)((long)maxExclusive - minInclusive);
            var offset = ((NextUInt64() >> 32) * range) >> 32;
            return (int)(minInclusive + (long)offset);
        }

        private ulong NextUInt64()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                var z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
