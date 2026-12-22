namespace RpgEmpire.Runtime.UI.Menus
{
    public interface IUnsavedProgress
    {
        /// <summary>Vrai si la progression a changé depuis la dernière sauvegarde ou le dernier chargement.</summary>
        bool HasUnsavedProgress { get; }
    }
}
