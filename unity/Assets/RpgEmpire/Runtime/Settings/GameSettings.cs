using System;

namespace RpgEmpire.Runtime.Settings
{
    /// <summary>Réglages du joueur, indépendants de la partie. Partir de <see cref="Default"/>.</summary>
    public struct GameSettings
    {
        public const int MaxVolume = 100;

        private int _masterVolume;
        private int _effectsVolume;
        private int _ambienceVolume;

        public static GameSettings Default => new GameSettings
        {
            MasterVolume = MaxVolume,
            EffectsVolume = MaxVolume,
            AmbienceVolume = MaxVolume,
            PermanentDay = false,
            ProgressiveText = false,
            Fullscreen = true
        };

        /// <summary>En pour cent, borné à [0 ; 100] comme les deux autres volumes.</summary>
        public int MasterVolume
        {
            get => _masterVolume;
            set => _masterVolume = ClampVolume(value);
        }

        public int EffectsVolume
        {
            get => _effectsVolume;
            set => _effectsVolume = ClampVolume(value);
        }

        public int AmbienceVolume
        {
            get => _ambienceVolume;
            set => _ambienceVolume = ClampVolume(value);
        }

        public bool PermanentDay { get; set; }

        public bool ProgressiveText { get; set; }

        /// <summary>Faux : fenêtré.</summary>
        public bool Fullscreen { get; set; }

        private static int ClampVolume(int value) => Math.Clamp(value, 0, MaxVolume);
    }
}
