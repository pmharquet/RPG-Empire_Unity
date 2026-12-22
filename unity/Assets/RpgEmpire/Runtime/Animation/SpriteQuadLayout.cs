using System;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>
    /// Géométrie d'une cellule posée au sol, pivot aux pieds en (0, 0, 0). Au-dessus des pieds le
    /// sprite est vertical ; ce qui dessine sous les pieds (pas de face, lames basses) est rabattu à
    /// plat vers la caméra. Avec y_écran = y + z l'image est identique, mais le sol ne la coupe pas. Un calque
    /// à plat (motte de terre, flèche en vol) est entièrement horizontal.
    /// </summary>
    public readonly struct SpriteQuadLayout
    {
        /// <summary>Bas du rabat, ligne des pieds, haut : deux sommets chacun, gauche puis droite.</summary>
        public const int VerticesPerLayer = 6;

        public const int IndicesPerLayer = 12;

        /// <summary>
        /// Niveau de tri constant d'un calque qui fait partie du sol : devant les calques du bas, derrière les ombres
        /// rondes (niveau 1) et les personnages.
        /// </summary>
        public const float GroundLevel = 0.5f;

        /// <param name="cellWidth">Largeur de la case d'atlas, en pixels d'art.</param>
        /// <param name="cellHeight">Hauteur de la case d'atlas, en pixels d'art.</param>
        /// <param name="pivotX">Pieds depuis le bord gauche, en pixels d'art.</param>
        /// <param name="pivotY">Pieds depuis le bord bas, en pixels d'art.</param>
        /// <param name="unitsPerPixel">Taille d'un pixel d'art dans le monde.</param>
        /// <param name="hasFlatLayer">Vrai si le calque 0 est posé à plat.</param>
        public SpriteQuadLayout(int cellWidth, int cellHeight, float pivotX, float pivotY, float unitsPerPixel,
            bool hasFlatLayer = false)
        {
            if (cellWidth <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cellWidth));
            }

            if (cellHeight <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cellHeight));
            }

            if (!(unitsPerPixel > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(unitsPerPixel));
            }

            if (!(pivotY >= 0f && pivotY <= cellHeight))
            {
                throw new ArgumentOutOfRangeException(nameof(pivotY));
            }

            Left = -pivotX * unitsPerPixel;
            Right = (cellWidth - pivotX) * unitsPerPixel;
            Top = (cellHeight - pivotY) * unitsPerPixel;
            Fold = pivotY * unitsPerPixel;
            FeetRatio = pivotY / cellHeight;
            HasFlatLayer = hasFlatLayer;
        }

        public float Left { get; }

        public float Right { get; }

        public float Top { get; }

        /// <summary>Longueur du rabat au sol.</summary>
        public float Fold { get; }

        /// <summary>Hauteur des pieds dans la cellule, de 0 (bas) à 1 (haut).</summary>
        public float FeetRatio { get; }

        public bool HasFlatLayer { get; }

        /// <summary>
        /// Position d'un sommet. Tous les calques ont la même place à l'image, donc la même profondeur dans le shader
        /// RpgEmpire/Character : le dernier dessiné est devant.
        /// </summary>
        public void GetPosition(int layer, int vertex, out float x, out float y, out float z)
        {
            x = (vertex & 1) == 0 ? Left : Right;
            float above = vertex >= 4 ? Top : 0f;
            float below = vertex < 2 ? Fold : 0f;
            bool flat = HasFlatLayer && layer == 0;
            y = flat ? 0f : above;
            z = flat ? above - below : -below;
        }

        /// <summary>Coordonnées de texture d'un sommet, v vers le haut.</summary>
        public void GetUv(SpriteCell cell, float cellWidthUv, float cellHeightUv, int vertex, out float u, out float v)
        {
            float bottom = 1f - ((cell.Row + 1) * cellHeightUv);
            u = (cell.Column + (vertex & 1)) * cellWidthUv;
            v = vertex < 2 ? bottom : vertex < 4 ? bottom + (FeetRatio * cellHeightUv) : bottom + cellHeightUv;
        }

        /// <summary>Écrit les triangles d'un calque à sa place, dans le sens horaire vu de la caméra.</summary>
        public static void WriteIndices(int layer, ushort[] target)
        {
            int o = layer * IndicesPerLayer;
            for (int strip = 0; strip < 2; strip++)
            {
                int v = (layer * VerticesPerLayer) + (strip * 2);
                target[o++] = (ushort)v;
                target[o++] = (ushort)(v + 2);
                target[o++] = (ushort)(v + 1);
                target[o++] = (ushort)(v + 1);
                target[o++] = (ushort)(v + 2);
                target[o++] = (ushort)(v + 3);
            }
        }
    }
}
