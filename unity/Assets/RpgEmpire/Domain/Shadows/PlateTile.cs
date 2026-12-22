namespace RpgEmpire.Domain.Shadows
{
    /// <summary>Tuile d'un motif d'objets.json : un élément de « tuiles », à sa place dans le motif.</summary>
    public readonly struct PlateTile
    {
        public PlateTile(int column, int row, string tileset, int localId)
        {
            Column = column;
            Row = row;
            Tileset = tileset;
            LocalId = localId;
        }

        /// <summary>« dx » : colonne depuis la gauche.</summary>
        public int Column { get; }

        /// <summary>« dy » : rangée depuis le haut.</summary>
        public int Row { get; }

        public string Tileset { get; }

        public int LocalId { get; }
    }
}
