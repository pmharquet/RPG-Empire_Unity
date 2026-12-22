namespace RpgEmpire.Runtime.Settings
{
    /// <summary>Affichage du jeu. Le joueur peut aussi le changer sans passer par les options, avec Alt+Entrée.</summary>
    public interface IDisplayMode
    {
        /// <summary>Faux : fenêtré.</summary>
        bool IsFullscreen { get; set; }
    }
}
