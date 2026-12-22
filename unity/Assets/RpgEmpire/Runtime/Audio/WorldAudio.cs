namespace RpgEmpire.Runtime.Audio
{
    /// <summary>Ce qui s'entend du monde selon le déroulement du jeu.</summary>
    public enum WorldAudio
    {
        /// <summary>Hors partie (intro, menu principal) : ni ambiance, ni reste de la partie quittée.</summary>
        Silent,

        /// <summary>En jeu.</summary>
        Playing,

        /// <summary>Écran ouvert en jeu (inventaire, boutique, dialogue) : ambiances seules, effets suspendus.</summary>
        Frozen,

        /// <summary>Pause : tout est suspendu.</summary>
        Paused
    }
}
