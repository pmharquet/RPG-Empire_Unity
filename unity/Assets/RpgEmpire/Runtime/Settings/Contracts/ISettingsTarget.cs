namespace RpgEmpire.Runtime.Settings
{
    /// <summary>Applique les réglages au jeu.</summary>
    public interface ISettingsTarget
    {
        void Apply(GameSettings settings);

        /// <summary>Rend ces réglages avec ce que le joueur a changé sans passer par les options.</summary>
        GameSettings ReadBack(GameSettings settings);
    }
}
