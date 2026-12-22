using System;

namespace RpgEmpire.Domain.Monsters
{
    internal static class DataCheck
    {
        public static void That(bool condition, string owner, string problem)
        {
            if (!condition)
            {
                throw new ArgumentException($"Monstres, « {owner} » : {problem}.");
            }
        }

        // Écrit ainsi pour refuser aussi NaN.
        public static void Positive(float value, string owner, string field) =>
            That(value > 0f && !float.IsInfinity(value), owner, $"{field} doit être positif");
    }
}
