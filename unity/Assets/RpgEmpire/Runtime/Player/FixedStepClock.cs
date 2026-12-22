using System;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>Découpe le temps des images en pas fixes et garde le reste pour lisser l'affichage.</summary>
    public sealed class FixedStepClock
    {
        public const float StepSeconds = 1f / 60f;

        /// <summary>Au-delà, une image trop longue ralentit le jeu au lieu de multiplier les pas.</summary>
        public const float MaxFrameSeconds = 0.25f;

        private double _pending;

        /// <summary>Avancée entre l'avant-dernier pas (0) et le dernier (1).</summary>
        public float Alpha => (float)(_pending / StepSeconds);

        /// <summary>Nombre de pas à simuler pour cette image.</summary>
        public int Advance(float deltaSeconds)
        {
            if (!(deltaSeconds >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            }

            _pending += Math.Min(deltaSeconds, MaxFrameSeconds);
            int steps = (int)(_pending / StepSeconds);
            _pending -= steps * (double)StepSeconds;
            return steps;
        }
    }
}
