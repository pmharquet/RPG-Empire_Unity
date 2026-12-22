using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Options
{
    /// <summary>
    /// Écran des réglages. Chaque changement s'applique aussitôt ; l'écriture a lieu à la fermeture.
    /// </summary>
    public sealed class OptionsPresenter : UiScreen
    {
        public const int VolumeStep = 10;

        public const string SaveFailedMessage =
            "Réglages non enregistrés : ils seront perdus en quittant le jeu. Retour pour fermer quand même.";

        private readonly SettingsService _settings;
        private readonly ListSelection _selection = new ListSelection();
        private bool _saveFailureShown;

        public OptionsPresenter(UiScreenStack screens, SettingsService settings)
            : base(screens)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Lignes de l'écran ; <see cref="ListRowData.Detail"/> est vide si rien n'y est réglable.</summary>
        public IReadOnlyList<ListRowData> Rows =>
            Options.Select(option => new ListRowData(option.Label, option.Format(_settings.Current))).ToArray();

        public int SelectedIndex => _selection.Index;

        public string Message { get; private set; } = string.Empty;

        public void Open() => OpenOnStack();

        public void Hover(int index)
        {
            if (index != SelectedIndex && _selection.TrySelect(index))
            {
                NotifyChanged();
            }
        }

        public void Click(int index)
        {
            if (_selection.TrySelect(index))
            {
                Confirm();
            }
        }

        /// <summary>Clic sur une flèche de la ligne.</summary>
        /// <param name="direction">-1 pour la valeur précédente, +1 pour la suivante.</param>
        public void Step(int index, int direction)
        {
            if (_selection.TrySelect(index))
            {
                Adjust(direction);
            }
        }

        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.Up:
                    Move(-1);
                    return true;
                case UiAction.Down:
                    Move(1);
                    return true;
                case UiAction.Left:
                    Adjust(-1);
                    return true;
                case UiAction.Right:
                    Adjust(1);
                    return true;
                case UiAction.Submit:
                    Confirm();
                    return true;
                case UiAction.Cancel:
                    Leave();
                    return true;
                default:
                    return false;
            }
        }

        protected override void OnOpened()
        {
            _settings.Refresh();
            _saveFailureShown = false;
            Message = string.Empty;
            _selection.SetRows(Options.Select(_ => true));
            _selection.SelectNearest(0);
        }

        // Couvre aussi une fermeture décidée ailleurs ; sans effet si tout est déjà écrit.
        protected override void OnClosed() => _settings.TrySave();

        private static IReadOnlyList<Option> Options { get; } = new[]
        {
            Option.Volume("Volume général", s => s.MasterVolume, (s, v) => { s.MasterVolume = v; return s; }),
            Option.Volume("Effets", s => s.EffectsVolume, (s, v) => { s.EffectsVolume = v; return s; }),
            Option.Volume("Ambiance", s => s.AmbienceVolume, (s, v) => { s.AmbienceVolume = v; return s; }),
            Option.Toggle("Jour permanent", "Oui", "Non",
                s => s.PermanentDay, (s, v) => { s.PermanentDay = v; return s; }),
            Option.Toggle("Texte progressif", "Oui", "Non",
                s => s.ProgressiveText, (s, v) => { s.ProgressiveText = v; return s; }),
            Option.Toggle("Affichage", "Plein écran", "Fenêtré",
                s => s.Fullscreen, (s, v) => { s.Fullscreen = v; return s; }),
            Option.Back("Retour")
        };

        private void Move(int step)
        {
            if (_selection.Move(step))
            {
                NotifyChanged();
            }
        }

        private void Confirm()
        {
            Option option = Options[SelectedIndex];
            if (option.IsBack)
            {
                Leave();
            }
            else if (option.IsToggle)
            {
                Adjust(1);
            }
            else
            {
                NotifyChanged();
            }
        }

        private void Adjust(int direction)
        {
            _settings.Change(Options[SelectedIndex].Adjust(_settings.Current, direction));
            NotifyChanged();
        }

        private void Leave()
        {
            if (!_settings.TrySave() && !_saveFailureShown)
            {
                _saveFailureShown = true;
                Message = SaveFailedMessage;
                NotifyChanged();
                return;
            }

            Close();
        }

        private sealed class Option
        {
            private Option(
                string label,
                Func<GameSettings, string> format,
                Func<GameSettings, int, GameSettings> adjust,
                bool isToggle = false,
                bool isBack = false)
            {
                Label = label;
                Format = format;
                Adjust = adjust;
                IsToggle = isToggle;
                IsBack = isBack;
            }

            public string Label { get; }

            public Func<GameSettings, string> Format { get; }

            public Func<GameSettings, int, GameSettings> Adjust { get; }

            public bool IsToggle { get; }

            public bool IsBack { get; }

            public static Option Volume(
                string label, Func<GameSettings, int> get, Func<GameSettings, int, GameSettings> set) =>
                new Option(
                    label,
                    settings => $"{get(settings)} %",
                    (settings, direction) => set(settings, NextVolume(get(settings), direction)));

            public static Option Toggle(
                string label,
                string on,
                string off,
                Func<GameSettings, bool> get,
                Func<GameSettings, bool, GameSettings> set) =>
                new Option(
                    label,
                    settings => get(settings) ? on : off,
                    (settings, _) => set(settings, !get(settings)),
                    isToggle: true);

            public static Option Back(string label) =>
                new Option(label, _ => string.Empty, (settings, _) => settings, isBack: true);

            // Une valeur hors palier, écrite à la main dans le fichier, rejoint le palier voisin.
            private static int NextVolume(int volume, int direction) =>
                direction > 0
                    ? (volume / VolumeStep + 1) * VolumeStep
                    : ((volume + VolumeStep - 1) / VolumeStep - 1) * VolumeStep;
        }
    }
}
