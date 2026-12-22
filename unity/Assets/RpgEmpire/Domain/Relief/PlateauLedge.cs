namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Rebord de plateau dessiné au-dessus d'un sol où l'on marche. À l'écran les deux sont au même endroit ; au monde,
    /// le rebord est en z = ligne − DrawnLevel et le sol, derrière lui, en z = ligne − WalkedLevel.
    /// </summary>
    public readonly struct PlateauLedge
    {
        public PlateauLedge(int x, int line, float walkedLevel, float drawnLevel, bool isArch)
        {
            X = x;
            Line = line;
            WalkedLevel = walkedLevel;
            DrawnLevel = drawnLevel;
            IsArch = isArch;
        }

        public int X { get; }

        public int Line { get; }

        /// <summary>Niveau du sol, celui que rend GroundRelief.</summary>
        public float WalkedLevel { get; }

        public float DrawnLevel { get; }

        /// <summary>Dessus d'une arche : le passage continue dessous.</summary>
        public bool IsArch { get; }
    }
}
