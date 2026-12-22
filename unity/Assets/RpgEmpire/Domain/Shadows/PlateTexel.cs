namespace RpgEmpire.Domain.Shadows
{
    /// <summary>Coordonnées de texture d'un sommet dans sa tuile, pas dans la planche. V vers le haut.</summary>
    public readonly struct PlateTexel
    {
        public PlateTexel(float u, float v, int localId)
        {
            U = u;
            V = v;
            LocalId = localId;
        }

        /// <summary>Déjà retourné pour un motif en miroir.</summary>
        public float U { get; }

        public float V { get; }

        public int LocalId { get; }
    }
}
