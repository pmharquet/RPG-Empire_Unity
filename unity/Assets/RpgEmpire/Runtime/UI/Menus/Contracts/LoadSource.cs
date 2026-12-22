namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>D'où vient la partie en cours.</summary>
    public enum LoadSource
    {
        /// <summary>Partie neuve, ou aucune partie.</summary>
        None,

        Save,

        /// <summary>Copie de secours, plus ancienne que la dernière sauvegarde.</summary>
        Backup
    }
}
