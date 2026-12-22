using System;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.UI.Dialogue;

namespace RpgEmpire.Runtime.Settings
{
    /// <summary>Relie les réglages aux systèmes du jeu.</summary>
    public sealed class GameSettingsTarget : ISettingsTarget
    {
        private readonly IAudioService _audio;
        private readonly DialogueSettings _dialogue;
        private readonly IDisplayMode _display;
        private GameClock? _clock;
        private GameSettings? _applied;

        public GameSettingsTarget(IAudioService audio, DialogueSettings dialogue, IDisplayMode display)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _dialogue = dialogue ?? throw new ArgumentNullException(nameof(dialogue));
            _display = display ?? throw new ArgumentNullException(nameof(display));
        }

        /// <summary>
        /// Règle l'horloge de la partie qui commence, à la place de la précédente. À appeler à chaque partie :
        /// chacune a la sienne.
        /// </summary>
        public void Bind(GameClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            if (_applied.HasValue)
            {
                _clock.PermanentDay = _applied.Value.PermanentDay;
            }
        }

        public void Apply(GameSettings settings)
        {
            _audio.MasterVolume = ToUnit(settings.MasterVolume);
            _audio.EffectsVolume = ToUnit(settings.EffectsVolume);
            _audio.AmbienceVolume = ToUnit(settings.AmbienceVolume);
            _dialogue.ProgressiveText = settings.ProgressiveText;
            if (_clock != null)
            {
                _clock.PermanentDay = settings.PermanentDay;
            }

            // Seulement si ce réglage change : un autre ne doit pas défaire Alt+Entrée.
            if (settings.Fullscreen != _applied?.Fullscreen)
            {
                ApplyDisplay(settings.Fullscreen);
            }

            _applied = settings;
        }

        public GameSettings ReadBack(GameSettings settings)
        {
            settings.Fullscreen = _display.IsFullscreen;
            _applied = settings;
            return settings;
        }

        private static float ToUnit(int volume) => volume / (float)GameSettings.MaxVolume;

        // Une fenêtre redimensionnée par le joueur garde sa taille.
        private void ApplyDisplay(bool isFullscreen)
        {
            if (_display.IsFullscreen != isFullscreen)
            {
                _display.IsFullscreen = isFullscreen;
            }
        }
    }
}
