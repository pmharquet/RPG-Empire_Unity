using System;
using UnityEngine;

namespace RpgEmpire.Runtime.UI
{
    /// <summary>Place et taille d'une image agrandie dans un écran, sur des pixels entiers.</summary>
    public readonly struct PixelScale
    {
        private PixelScale(int factor, Vector2Int size, Vector2Int offset, bool isWhole)
        {
            Factor = factor;
            Size = size;
            Offset = offset;
            IsWhole = isWhole;
        }

        /// <summary>
        /// Pixels par pixel d'image, au moins 1 : à l'écran si <see cref="IsWhole"/>, sinon dans l'image
        /// intermédiaire de <see cref="WorldImageScaler"/>.
        /// </summary>
        public int Factor { get; }

        /// <summary>Taille de l'image à l'écran, en pixels.</summary>
        public Vector2Int Size { get; }

        /// <summary>Coin haut gauche de l'image, en pixels d'écran. Négatif si l'écran est trop petit.</summary>
        public Vector2Int Offset { get; }

        /// <summary>Vrai si chaque pixel d'image couvre exactement <see cref="Factor"/> pixels d'écran.</summary>
        public bool IsWhole { get; }

        /// <summary>
        /// Plus grand agrandissement aux proportions de l'image. Les bandes sont égales de part et d'autre, et
        /// absentes si l'écran a ces proportions à un pixel près, comme 1366×768 pour du 16:9.
        /// </summary>
        public static PixelScale Fill(Vector2Int screen, Vector2Int image)
        {
            // Une fenêtre réduite dans la barre des tâches peut annoncer une taille nulle.
            screen = Vector2Int.Max(screen, new Vector2Int(2, 2));
            bool fillsWidth = (long)screen.x * image.y <= (long)screen.y * image.x;
            int available = fillsWidth ? screen.x : screen.y;
            int source = fillsWidth ? image.x : image.y;
            if (available % source == 0)
            {
                return Whole(available / source, screen, image);
            }

            int factor = (available / source) + 1;
            Vector2Int size = fillsWidth
                ? new Vector2Int(screen.x, WithEqualBands(screen.y, (double)screen.x * image.y / image.x))
                : new Vector2Int(WithEqualBands(screen.x, (double)screen.y * image.x / image.y), screen.y);
            return new PixelScale(factor, size, (screen - size) / 2, false);
        }

        private static PixelScale Whole(int factor, Vector2Int screen, Vector2Int image)
        {
            Vector2Int size = image * factor;
            return new PixelScale(factor, size, new Vector2Int(
                Mathf.FloorToInt((screen.x - size.x) / 2f),
                Mathf.FloorToInt((screen.y - size.y) / 2f)), true);
        }

        /// <summary>Taille entière la plus proche qui laisse deux bandes égales, donc à un pixel près.</summary>
        private static int WithEqualBands(int screen, double ideal) =>
            screen - (2 * (int)Math.Floor(((screen - ideal) / 2) + 0.5));
    }
}
