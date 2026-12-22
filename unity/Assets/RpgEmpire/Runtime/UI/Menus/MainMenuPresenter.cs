using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Menus
{
    public sealed class MainMenuPresenter : UiScreen
    {
        public const int NewGame = 0;
        public const int LoadGame = 1;
        public const int Quit = 2;
        public const int Options = 3;

        public const int MaxNameLength = 24;

        /// <summary>Permet de commencer à la manette, sans clavier.</summary>
        public const string DefaultName = "Joueur";

        public const string EmptyNameMessage = "Entrez un nom pour commencer";
        public const string NoSaveMessage = "Aucune sauvegarde trouvée";

        private readonly GameFlow _flow;
        private readonly IGameStarter _starter;
        private readonly IApplicationQuitter _quitter;
        private readonly IMenuOverlays _overlays;
        private readonly ListSelection _selection = new ListSelection();

        public MainMenuPresenter(GameFlow flow, IGameStarter starter, IApplicationQuitter quitter, IMenuOverlays overlays)
            : base(flow.Screens)
        {
            _flow = flow;
            _starter = starter ?? throw new ArgumentNullException(nameof(starter));
            _quitter = quitter ?? throw new ArgumentNullException(nameof(quitter));
            _overlays = overlays ?? throw new ArgumentNullException(nameof(overlays));
        }

        /// <summary>Lignes du menu, dans l'ordre de leurs indices.</summary>
        public IReadOnlyList<ListRowData> Rows { get; private set; } = Array.Empty<ListRowData>();

        public int SelectedIndex => _selection.Index;

        public bool IsEnteringName { get; private set; }

        public override bool IsTextEntry => IsEnteringName;

        public override bool IgnoresRepeatedClicks => true;

        public string PlayerName { get; private set; } = DefaultName;

        public string Message { get; private set; } = string.Empty;

        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.Up:
                    Move(-1);
                    break;
                case UiAction.Down:
                    Move(1);
                    break;
                case UiAction.Submit:
                    Confirm();
                    break;
                case UiAction.Cancel:
                    CancelNameEntry();
                    break;
            }

            // Rien n'est ouvert sous le menu principal : Échap ne doit pas le fermer.
            return true;
        }

        public void Move(int direction)
        {
            if (IsEnteringName)
            {
                return;
            }

            _selection.Move(direction);
            NotifyChanged();
        }

        public void Hover(int index)
        {
            if (!IsEnteringName && _selection.TrySelect(index))
            {
                NotifyChanged();
            }
        }

        public void Click(int index)
        {
            if (!_selection.TrySelect(index))
            {
                return;
            }

            if (index != NewGame)
            {
                IsEnteringName = false;
            }

            Confirm();
        }

        public void Confirm()
        {
            Message = string.Empty;
            switch (_selection.Index)
            {
                case NewGame when IsEnteringName:
                    SubmitName();
                    break;
                case NewGame:
                    IsEnteringName = true;
                    break;
                case LoadGame:
                    Load();
                    break;
                case Quit:
                    _quitter.Quit();
                    break;
                case Options:
                    _overlays.OpenOptions();
                    break;
            }

            NotifyChanged();
        }

        public void SetName(string? name)
        {
            PlayerName = name ?? string.Empty;
            if (Message.Length > 0)
            {
                Message = string.Empty;
                NotifyChanged();
            }
        }

        public void CancelNameEntry()
        {
            if (!IsEnteringName)
            {
                return;
            }

            IsEnteringName = false;
            Message = string.Empty;
            NotifyChanged();
        }

        /// <summary>Remet le menu à neuf. « Charger » reste proposé sans sauvegarde, comme dans le jeu Java.</summary>
        protected override void OnOpened()
        {
            IsEnteringName = false;
            PlayerName = DefaultName;
            Message = string.Empty;
            Rows = new[]
            {
                new ListRowData("Nouvelle Partie"),
                new ListRowData("Charger la dernière partie"),
                new ListRowData("Quitter le jeu"),
                new ListRowData("Options", isEnabled: _overlays.CanOpenOptions)
            };
            _selection.SetRows(Rows.Select(row => row.IsEnabled));
            _selection.SelectNearest(NewGame);
        }

        private void SubmitName()
        {
            string name = PlayerName.Trim();
            if (name.Length == 0)
            {
                Message = EmptyNameMessage;
                return;
            }

            if (name.Length > MaxNameLength)
            {
                name = name.Substring(0, MaxNameLength).TrimEnd();
            }

            _starter.StartNewGame(name);
            _flow.StartPlaying();
        }

        private void Load()
        {
            if (_starter.TryLoadGame(out LoadFailure failure))
            {
                if (_starter.LoadedFrom == LoadSource.Backup)
                {
                    _overlays.AnnounceBackup();
                }
                else
                {
                    _flow.StartPlaying();
                }
            }
            else if (failure == LoadFailure.Missing)
            {
                Message = NoSaveMessage;
            }
            else
            {
                _overlays.ExplainLoadFailure(failure);
            }
        }
    }
}
