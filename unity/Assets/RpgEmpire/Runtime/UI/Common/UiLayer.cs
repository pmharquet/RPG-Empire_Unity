namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Couches du panneau, de l'arrière vers l'avant. Ce qui suit un point du monde est un sprite, pas de l'interface.
    /// </summary>
    public enum UiLayer
    {
        Hud,

        /// <summary>Dialogue, inventaire, boutique, quêtes.</summary>
        Screen,

        /// <summary>Pause, menu principal, intro.</summary>
        Menu
    }
}
