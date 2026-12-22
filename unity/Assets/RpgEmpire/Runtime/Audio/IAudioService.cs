namespace RpgEmpire.Runtime.Audio
{
    /// <summary>Lecture des sons, à injecter. Les positions sont logiques, en tuiles (x, L).</summary>
    public interface IAudioService
    {
        /// <summary>Volume général, 0 à 1.</summary>
        float MasterVolume { get; set; }

        /// <summary>Volume des effets, intro comprise, 0 à 1.</summary>
        float EffectsVolume { get; set; }

        /// <summary>Volume des ambiances, 0 à 1.</summary>
        float AmbienceVolume { get; set; }

        /// <summary>Ambiances localisées : à activer en jeu, à couper en pause et dans les menus.</summary>
        bool AmbienceActive { get; set; }

        /// <summary>Suspend les effets en cours, repris là où ils en étaient. Un son lancé pendant ce temps joue quand même.</summary>
        bool EffectsPaused { get; set; }

        /// <summary>Position du joueur, à fournir à chaque frame de jeu.</summary>
        void SetListener(float x, float l);

        /// <summary>Joue un événement de audio.json. Faux s'il est inconnu, sans clip ou trop rapproché du précédent.</summary>
        bool Play(string eventId);

        /// <summary>Même chose, atténué et placé en stéréo selon la distance à l'auditeur.</summary>
        bool PlayAt(string eventId, float x, float l);

        /// <summary>
        /// Arrête toutes les lectures en cours de cet effet, avec un court fondu. Sans effet s'il ne joue pas.
        /// Les ambiances se coupent par <see cref="AmbienceActive"/>.
        /// </summary>
        void Stop(string eventId);

        /// <summary>Arrête tous les effets, même suspendus : la partie est quittée.</summary>
        void StopEffects();
    }
}
