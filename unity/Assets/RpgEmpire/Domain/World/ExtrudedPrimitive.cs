using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.World
{
    public enum ExtrudedPrimitiveKind
    {
        Box,
        Cylinder,
        ConvexPrism,
    }

    /// <summary>
    /// Volume droit obtenu en élevant une forme du plan (x, L) entre <see cref="BaseHeight"/> et
    /// <see cref="BaseHeight"/> + <see cref="Height"/>. Au sol, L correspond à z dans Unity.
    /// </summary>
    public sealed class ExtrudedPrimitive
    {
        private ExtrudedPrimitive(
            ExtrudedPrimitiveKind kind, TileRect footprint, double radius, IReadOnlyList<TilePoint> outline, double baseHeight, double height)
        {
            if (!(height > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(height));
            }

            Kind = kind;
            Footprint = footprint;
            Radius = radius;
            Outline = outline;
            BaseHeight = baseHeight;
            Height = height;
        }

        public ExtrudedPrimitiveKind Kind { get; }

        /// <summary>Rectangle englobant au sol : centre et dimensions de la boîte ou du cylindre.</summary>
        public TileRect Footprint { get; }

        /// <summary>Rayon du cylindre, 0 pour les autres volumes.</summary>
        public double Radius { get; }

        /// <summary>Contour convexe du prisme, en sens trigonométrique dans (x, L). Vide pour les autres volumes.</summary>
        public IReadOnlyList<TilePoint> Outline { get; }

        public double BaseHeight { get; }

        public double Height { get; }

        internal static ExtrudedPrimitive Box(TileRect footprint, double baseHeight, double height) =>
            new ExtrudedPrimitive(ExtrudedPrimitiveKind.Box, footprint, 0, Array.Empty<TilePoint>(), baseHeight, height);

        internal static ExtrudedPrimitive Cylinder(TileRect footprint, double radius, double baseHeight, double height) =>
            new ExtrudedPrimitive(ExtrudedPrimitiveKind.Cylinder, footprint, radius, Array.Empty<TilePoint>(), baseHeight, height);

        internal static ExtrudedPrimitive Prism(TileRect footprint, IReadOnlyList<TilePoint> outline, double baseHeight, double height) =>
            new ExtrudedPrimitive(ExtrudedPrimitiveKind.ConvexPrism, footprint, 0, outline, baseHeight, height);
    }
}
