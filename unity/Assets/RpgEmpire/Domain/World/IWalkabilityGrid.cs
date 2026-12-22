namespace RpgEmpire.Domain.World
{
    /// <summary>Carte vue par les monstres. La tuile (x, y) couvre [x ; x+1[ × [y ; y+1[, y vers le haut.</summary>
    public interface IWalkabilityGrid
    {
        /// <summary>Faux si un obstacle touche la tuile, et pour toute tuile hors de la carte.</summary>
        bool IsWalkable(int x, int y);
    }
}
