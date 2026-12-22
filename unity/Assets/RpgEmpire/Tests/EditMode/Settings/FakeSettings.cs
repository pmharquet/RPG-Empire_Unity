using System.Collections.Generic;
using RpgEmpire.Runtime.Settings;

namespace RpgEmpire.Tests.EditMode.Settings
{
    internal sealed class FakeSettings : ISettingsStore, ISettingsTarget
    {
        public GameSettings Stored { get; set; } = GameSettings.Default;

        public bool SaveSucceeds { get; set; } = true;

        public int SaveCount { get; private set; }

        /// <summary>Affichage choisi avec Alt+Entrée, ou null.</summary>
        public bool? ActualFullscreen { get; set; }

        public List<GameSettings> Applied { get; } = new List<GameSettings>();

        public GameSettings Load() => Stored;

        public bool TrySave(GameSettings settings)
        {
            SaveCount++;
            if (SaveSucceeds)
            {
                Stored = settings;
            }

            return SaveSucceeds;
        }

        public void Apply(GameSettings settings) => Applied.Add(settings);

        public GameSettings ReadBack(GameSettings settings)
        {
            settings.Fullscreen = ActualFullscreen ?? settings.Fullscreen;
            return settings;
        }
    }
}
