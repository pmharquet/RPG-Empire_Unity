namespace RpgEmpire.Runtime.Input
{
    /// <summary>Destinataire des entrées. Un seul à la fois.</summary>
    public enum InputMode
    {
        /// <summary>Rien n'est transmis, sauf la bascule de debug (intro, chargement).</summary>
        None,
        Interface,
        Game
    }

    /// <summary>Touche de jeu qui a ouvert l'écran : elle le referme aussi.</summary>
    public enum ScreenToggle
    {
        None,
        Interact,
        Inventory,
        Journal
    }

    public enum NavigationDirection
    {
        None,
        Up,
        Down,
        Left,
        Right
    }
}
