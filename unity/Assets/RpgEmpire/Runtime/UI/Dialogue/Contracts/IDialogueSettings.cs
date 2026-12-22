namespace RpgEmpire.Runtime.UI.Dialogue.Contracts
{
    public interface IDialogueSettings
    {
        /// <summary>Faux : chaque réplique s'affiche d'un coup, comme dans le jeu d'origine.</summary>
        bool ProgressiveText { get; }

        float CharactersPerSecond { get; }
    }
}
