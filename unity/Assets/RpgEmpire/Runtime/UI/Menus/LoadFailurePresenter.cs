using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>
    /// Dit pourquoi la partie n'a pas été chargée et, selon la cause, propose de réessayer ou de charger la copie de
    /// secours. Prévient aussi quand cette copie a été chargée d'office.
    /// </summary>
    public sealed class LoadFailurePresenter : UiScreen
    {
        public const string RetryLabel = "Réessayer";
        public const string BackupLabel = "Charger la copie de secours";
        public const string CancelLabel = "Annuler";
        public const string ContinueLabel = "Continuer";

        public const string UnavailableText =
            "La sauvegarde ne peut pas être lue : un autre programme l'utilise, ou son accès est refusé.";
        public const string NewerVersionText = "La sauvegarde vient d'une version plus récente du jeu.";
        public const string DamagedText = "La sauvegarde est abîmée, et aucune copie de secours ne peut être lue.";

        public const string BackupLoadedText =
            "Sauvegarde abîmée ou absente : une copie plus ancienne a été chargée.";

        public const string BackupReplacesText =
            "La copie de secours est plus ancienne. Si vous la chargez, votre deuxième sauvegarde effacera la partie " +
            "la plus récente.";
        public const string BackupKeepsText =
            "La copie de secours est plus ancienne. La partie la plus récente restera gardée à part.";

        public const string RetryFailedMessage = "Toujours impossible";
        public const string BackupFailedMessage = "La copie de secours ne peut pas être lue non plus";

        private readonly GameFlow _flow;
        private readonly IGameStarter _starter;
        private readonly ListSelection _selection = new ListSelection();
        private readonly List<Action> _choices = new List<Action>();
        private bool _isLoaded;

        public LoadFailurePresenter(GameFlow flow, IGameStarter starter)
            : base(flow.Screens)
        {
            _flow = flow;
            _starter = starter ?? throw new ArgumentNullException(nameof(starter));
        }

        public override bool IgnoresRepeatedClicks => true;

        /// <summary>Choix proposés ; ils dépendent de la cause.</summary>
        public IReadOnlyList<ListRowData> Rows { get; private set; } = Array.Empty<ListRowData>();

        public int SelectedIndex => _selection.Index;

        /// <summary>Cause, puis avertissement si la copie de secours est proposée.</summary>
        public string Explanation { get; private set; } = string.Empty;

        /// <summary>Résultat du dernier essai fait ici.</summary>
        public string Message { get; private set; } = string.Empty;

        /// <param name="failure">Cause rendue par <see cref="IGameStarter.TryLoadGame"/>.</param>
        public void Explain(LoadFailure failure)
        {
            Message = string.Empty;
            SetFailure(failure);
            OpenOnStack();
        }

        /// <summary>
        /// Prévient que la partie chargée est la copie de secours, que le joueur n'a pas demandée. Tout choix, Échap
        /// compris, lance cette partie.
        /// </summary>
        public void AnnounceBackup()
        {
            Message = string.Empty;
            Explanation = BackupLoadedText;
            SetChoices(isLoaded: true, (ContinueLabel, Play));
            OpenOnStack();

            // Après « Réessayer », l'écran est déjà ouvert.
            NotifyChanged();
        }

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
                _choices[index]();
            }
        }

        /// <summary>Échap n'est traité qu'une fois la partie chargée ; sinon la pile ferme l'écran.</summary>
        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.Cancel when _isLoaded:
                    Play();
                    return true;
                case UiAction.Up:
                    Move(-1);
                    return true;
                case UiAction.Down:
                    Move(1);
                    return true;
                case UiAction.Submit:
                    _choices[SelectedIndex]();
                    return true;
                default:
                    return false;
            }
        }

        private void Move(int step)
        {
            if (_selection.Move(step))
            {
                NotifyChanged();
            }
        }

        private void Retry()
        {
            if (_starter.TryLoadGame(out LoadFailure failure))
            {
                if (_starter.LoadedFrom == LoadSource.Backup)
                {
                    AnnounceBackup();
                }
                else
                {
                    Play();
                }

                return;
            }

            Message = RetryFailedMessage;
            SetFailure(failure);
            NotifyChanged();
        }

        private void LoadBackup()
        {
            if (_starter.TryLoadBackup(out _))
            {
                Play();
                return;
            }

            Message = BackupFailedMessage;
            NotifyChanged();
        }

        private void Play()
        {
            Close();
            _flow.StartPlaying();
        }

        private void SetFailure(LoadFailure failure)
        {
            // Abîmée, la sauvegarde a déjà fait essayer la copie d'office.
            bool canRetry = failure == LoadFailure.Unavailable;
            bool offersBackup = (canRetry || failure == LoadFailure.NewerVersion) && _starter.HasBackup;

            var choices = new List<(string Label, Action Choose)>();
            if (canRetry)
            {
                choices.Add((RetryLabel, Retry));
            }

            if (offersBackup)
            {
                choices.Add((BackupLabel, LoadBackup));
            }

            choices.Add((CancelLabel, Close));
            SetChoices(isLoaded: false, choices.ToArray());
            Explanation = Describe(failure);
            if (offersBackup)
            {
                Explanation += "\n" + (canRetry ? BackupReplacesText : BackupKeepsText);
            }

            // Charger la copie n'est jamais le choix de départ : valider deux fois de suite ne doit pas y mener.
            _selection.SelectNearest(canRetry ? 0 : _choices.Count - 1);
        }

        private void SetChoices(bool isLoaded, params (string Label, Action Choose)[] choices)
        {
            _isLoaded = isLoaded;
            _choices.Clear();
            _choices.AddRange(choices.Select(choice => choice.Choose));
            Rows = choices.Select(choice => new ListRowData(choice.Label)).ToArray();
            _selection.SetRows(Rows.Select(row => row.IsEnabled));
            _selection.SelectNearest(0);
        }

        private static string Describe(LoadFailure failure)
        {
            switch (failure)
            {
                case LoadFailure.Unavailable: return UnavailableText;
                case LoadFailure.NewerVersion: return NewerVersionText;
                case LoadFailure.Missing: return MainMenuPresenter.NoSaveMessage;
                default: return DamagedText;
            }
        }
    }
}
