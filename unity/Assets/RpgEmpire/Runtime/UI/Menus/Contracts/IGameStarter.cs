namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Prépare la partie. Le menu lance ensuite le jeu lui-même.</summary>
    public interface IGameStarter
    {
        void StartNewGame(string playerName);

        /// <summary>
        /// Charge la dernière partie, ou d'office la copie de secours si le fichier principal manque ou est abîmé :
        /// <see cref="LoadedFrom"/> dit alors lequel a été lu.
        /// </summary>
        bool TryLoadGame(out LoadFailure failure);

        /// <summary>Fichier réellement lu pour la partie en cours. Un chargement manqué ne le change pas.</summary>
        LoadSource LoadedFrom { get; }

        /// <summary>Vrai si la copie de secours existe, même illisible.</summary>
        bool HasBackup { get; }

        /// <summary>
        /// Charge la copie de secours, plus ancienne, à la demande du joueur après un échec de <see cref="TryLoadGame"/>.
        /// </summary>
        bool TryLoadBackup(out LoadFailure failure);
    }
}
