using System;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>Règles de mixage pures.</summary>
    public static class AudioRules
    {
        /// <summary>Demi-largeur de la vue, en tuiles : au-delà, la stéréo est à son maximum.</summary>
        private const float PanWidth = 9f;

        private const float MaxPan = 0.6f;

        /// <summary>Gain d'un réglage de volume de 0 à 1. Le carré suit mieux l'oreille qu'une loi linéaire.</summary>
        public static float SliderGain(float slider)
        {
            float value = Clamp01(slider);
            return value * value;
        }

        /// <summary>Gain selon la distance : 1 jusqu'à near, 0 à partir de far.</summary>
        public static float Attenuation(float dx, float dl, float near, float far)
        {
            if (far <= 0f)
            {
                return 1f;
            }

            float distance = (float)Math.Sqrt((dx * dx) + (dl * dl));
            float remaining = Clamp01((far - distance) / (far - near));
            return remaining * remaining;
        }

        /// <summary>Position stéréo d'un son situé à dx tuiles à droite de l'auditeur.</summary>
        public static float Pan(float dx) => Math.Max(-1f, Math.Min(1f, dx / PanWidth)) * MaxPan;

        /// <summary>Tire une variante différente de la précédente (-1 : aucune précédente).</summary>
        public static int PickVariation(int count, int previous, IRandom random)
        {
            if (count <= 1)
            {
                return 0;
            }

            if (previous < 0 || previous >= count)
            {
                return random.Next(0, count);
            }

            int pick = random.Next(0, count - 1);
            return pick >= previous ? pick + 1 : pick;
        }

        /// <summary>Valeur uniforme entre deux bornes, sans tirage si elles sont égales.</summary>
        public static float Range(float min, float max, IRandom random) =>
            max <= min ? min : min + ((max - min) * (float)random.NextDouble());

        private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
    }
}
