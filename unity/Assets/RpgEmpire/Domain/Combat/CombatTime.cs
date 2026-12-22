using System;

namespace RpgEmpire.Domain.Combat
{
    internal static class CombatTime
    {
        /// <summary>Absorbe l'erreur d'accumulation des pas de temps.</summary>
        public const double Tolerance = 1e-6;

        public static void RequireValid(float deltaSeconds)
        {
            if (!(deltaSeconds >= 0f) || float.IsInfinity(deltaSeconds))
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
        }
    }
}
