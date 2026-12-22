using System;

namespace RpgEmpire.Domain.Lighting
{
    /// <summary>Vacillement déterministe : même graine et même temps, même valeur.</summary>
    public static class Flicker
    {
        /// <summary>Multiplicateur d'intensité dans [1 - amplitude ; 1], continu dans le temps.</summary>
        /// <param name="speed">Variations par seconde.</param>
        public static float Evaluate(double timeSeconds, int seed, float amplitude, float speed)
        {
            if (amplitude <= 0f || speed <= 0f)
            {
                return 1f;
            }

            var position = timeSeconds * speed;
            var noise = 0.7f * Noise(position, seed) + 0.3f * Noise(position * 2.7, seed ^ 0x5F3759DF);
            return 1f - Math.Min(amplitude, 1f) * noise;
        }

        /// <summary>Graine stable d'une exécution à l'autre, contrairement à string.GetHashCode.</summary>
        public static int SeedFrom(string id)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var character in id)
                {
                    hash = (hash ^ character) * 16777619u;
                }

                return (int)hash;
            }
        }

        private static float Noise(double position, int seed)
        {
            var cell = Math.Floor(position);
            var t = (float)(position - cell);
            t = t * t * (3f - 2f * t);
            var index = (long)cell;
            var from = Hash(index, seed);
            return from + (Hash(index + 1, seed) - from) * t;
        }

        private static float Hash(long index, int seed)
        {
            unchecked
            {
                var h = (uint)index * 374761393u + (uint)seed * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}
