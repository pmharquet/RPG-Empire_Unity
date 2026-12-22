using System;

namespace RpgEmpire.Runtime.UI.Hud
{
    /// <summary>Apparition et disparition linéaires, comprises dans la durée totale.</summary>
    internal static class Fade
    {
        /// <param name="initialOpacity">Opacité au départ de l'apparition.</param>
        public static float Opacity(
            float elapsed, float duration, float fadeIn, float fadeOut, float initialOpacity = 0f)
        {
            float appearing = initialOpacity + (1f - initialOpacity) * Clamp01(elapsed / fadeIn);
            float disappearing = Clamp01((duration - elapsed) / fadeOut);
            return Math.Min(appearing, disappearing);
        }

        public static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
    }
}
