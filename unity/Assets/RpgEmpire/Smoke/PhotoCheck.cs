using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RpgEmpire.Smoke
{
    /// <summary>Repère une image sans contenu, ou dessinée avec le magenta des shaders et textures en erreur.</summary>
    public static class PhotoCheck
    {
        // Une vidéo compressée ne rend pas un noir parfait.
        private const int DarkestVisible = 24;
        private const float VisibleShare = 0.001f;

        /// <param name="maxShare">Part de l'image, de 0 à 1, qu'une même couleur peut couvrir.</param>
        /// <returns>Le défaut en clair, ou null si l'image est bonne.</returns>
        public static string? FindProblem(IReadOnlyCollection<Color32> pixels, float maxShare)
        {
            if (pixels.Count == 0)
            {
                throw new ArgumentException("Image sans pixel.", nameof(pixels));
            }

            int magenta = 0;
            int largest = 0;
            var counts = new Dictionary<int, int>();
            foreach (Color32 pixel in pixels)
            {
                magenta += IsMagenta(pixel) ? 1 : 0;
                int key = (pixel.r << 16) | (pixel.g << 8) | pixel.b;
                counts.TryGetValue(key, out int count);
                counts[key] = count + 1;
                largest = Math.Max(largest, count + 1);
            }

            if (magenta > 0)
            {
                return $"{magenta} pixels magenta";
            }

            float share = (float)largest / pixels.Count;
            return share > maxShare ? $"image vide : une seule couleur sur {share:P1}" : null;
        }

        /// <summary>Vrai si le joueur ne verrait que du noir.</summary>
        public static bool IsBlack(IReadOnlyCollection<Color32> pixels)
        {
            int visible = pixels.Count(pixel => Math.Max(pixel.r, Math.Max(pixel.g, pixel.b)) > DarkestVisible);
            return visible < pixels.Count * VisibleShare;
        }

        private static bool IsMagenta(Color32 pixel) => pixel.r > 240 && pixel.g < 16 && pixel.b > 240;
    }
}
