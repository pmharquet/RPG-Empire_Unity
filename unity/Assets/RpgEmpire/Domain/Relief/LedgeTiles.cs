namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Côtés bas des liserés de plateau : le classement dit « top », seule l'image dit de quel côté est le vide.
    /// Disposition vérifiée sur Fantasy_Outside_A5 et sa variante rouge, et sur les tuiles de la carte pour les autres.
    /// </summary>
    public static class LedgeTiles
    {
        private const Sides All = Sides.North | Sides.East | Sides.South | Sides.West;

        /// <summary>À passer à TileDefinition.LowSides pour une tuile de nature Top.</summary>
        public static Sides LowSidesOf(string tileset, int localId)
        {
            // Dessus d'une arche de falaise : la frange du bord nord, puis le dessus lui-même.
            if (tileset == "Fantasy_Outside_D_Red" && localId >= 200 && localId <= 202)
            {
                return Sides.North;
            }

            if (tileset == "Fantasy_Outside_D_Red" && localId >= 216 && localId <= 218)
            {
                return Sides.South;
            }

            // Créneaux en biais au nord-est de la cour du château.
            if (tileset == "Diagonal_Walls_Top" && localId == 60)
            {
                return Sides.North | Sides.East;
            }

            if (tileset != "Fantasy_Outside_A5" && tileset != "Fantasy_Outside_A5_Red")
            {
                // Dessus de mur, de tour ou de terrasse : isolé du sol de tous les côtés.
                return All;
            }

            switch (localId)
            {
                case 88: case 93: return Sides.North | Sides.West;
                case 89: case 94: return Sides.North;
                case 90: case 95: return Sides.North | Sides.East;
                case 96: case 101: return Sides.West;
                case 98: case 103: return Sides.East;
                case 104: case 109: return Sides.South | Sides.West;
                case 105: case 110: return Sides.South;
                case 106: case 111: return Sides.South | Sides.East;
                default: return Sides.None;
            }
        }
    }
}
