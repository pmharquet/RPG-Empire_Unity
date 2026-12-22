namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Plaque verticale à projeter avec le dessin de l'objet (alpha clip) : l'ombre ne dépasse jamais du dessin. Elle
    /// couvre tout le motif de tuiles et porte déjà le retrait.
    /// </summary>
    public sealed class CutoutPlate
    {
        public CutoutPlate(string objectId, float x, float bottom, float z, int width, int height, bool mirrored)
        {
            ObjectId = objectId;
            X = x;
            Bottom = bottom;
            Z = z;
            Width = width;
            Height = height;
            Mirrored = mirrored;
        }

        public string ObjectId { get; }

        /// <summary>Bord gauche.</summary>
        public float X { get; }

        /// <summary>Hauteur du bord bas du motif : sous le sol si le dessin a du vide sous les pieds.</summary>
        public float Bottom { get; }

        public float Z { get; }

        public int Width { get; }

        public int Height { get; }

        public bool Mirrored { get; }
    }
}
