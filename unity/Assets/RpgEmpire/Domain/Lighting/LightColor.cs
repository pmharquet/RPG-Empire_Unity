namespace RpgEmpire.Domain.Lighting
{
    /// <summary>Couleur en espace linéaire ; les composantes peuvent dépasser 1.</summary>
    public readonly struct LightColor
    {
        public LightColor(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public float R { get; }
        public float G { get; }
        public float B { get; }

        /// <summary>Luminance perçue (Rec. 709).</summary>
        public float Luminance => 0.2126f * R + 0.7152f * G + 0.0722f * B;

        public static LightColor Lerp(LightColor from, LightColor to, float t) => new LightColor(
            from.R + (to.R - from.R) * t,
            from.G + (to.G - from.G) * t,
            from.B + (to.B - from.B) * t);
    }
}
