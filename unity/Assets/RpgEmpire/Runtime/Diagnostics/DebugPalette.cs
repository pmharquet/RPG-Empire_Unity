using UnityEngine;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>Couleurs du mode debug. Les quatre premières viennent du jeu Java.</summary>
    public static class DebugPalette
    {
        public static readonly Color32 Collision = new Color32(255, 0, 0, 255);
        public static readonly Color32 Direction = new Color32(255, 255, 0, 255);
        public static readonly Color32 Attack = new Color32(255, 165, 0, 255);
        public static readonly Color32 Text = new Color32(255, 255, 255, 255);
        public static readonly Color32 Path = new Color32(0, 255, 255, 255);
        public static readonly Color32 Chunk = new Color32(255, 0, 255, 255);
        public static readonly Color32 Zone = new Color32(210, 210, 210, 255);
        public static readonly Color32 Lamp = new Color32(255, 150, 200, 255);
        public static readonly Color32 ShadowVolume = new Color32(150, 110, 255, 255);

        private const float HighestGround = 8f;

        /// <summary>Du vert, juste au-dessus du sol, au bleu, à 8 tuiles et plus. Gris sous le niveau 0.</summary>
        public static Color32 Ground(float height)
        {
            if (height < 0f)
            {
                return new Color32(150, 150, 150, 255);
            }

            byte blue = (byte)(255f * Mathf.Min(1f, height / HighestGround));
            return new Color32(0, (byte)(255 - blue), blue, 255);
        }
    }
}
