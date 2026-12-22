using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Passage obligé pour quitter une partie : demande confirmation si la progression serait perdue.</summary>
    public sealed class LeaveConfirmationPresenter : UiScreen
    {
        public const int SaveAndLeave = 0;
        public const int LeaveWithoutSaving = 1;
        public const int Cancel = 2;

        public const string SaveFailedMessage = "Échec de la sauvegarde";

        private readonly IUnsavedProgress _progress;
        private readonly IGameSaver _saver;
        private readonly ListSelection _selection = new ListSelection();
        private Action? _leave;

        public LeaveConfirmationPresenter(UiScreenStack screens, IUnsavedProgress progress, IGameSaver saver)
            : base(screens)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _saver = saver ?? throw new ArgumentNullException(nameof(saver));
        }

        public override bool IgnoresRepeatedClicks => true;

        /// <summary>Choix proposés, dans l'ordre de leurs indices.</summary>
        public IReadOnlyList<ListRowData> Rows { get; } = new[]
        {
            new ListRowData("Sauvegarder et quitter"),
            new ListRowData("Quitter sans sauvegarder"),
            new ListRowData("Annuler")
        };

        public int SelectedIndex => _selection.Index;

        public string Question { get; private set; } = string.Empty;

        public string Message { get; private set; } = string.Empty;

        /// <param name="leave">Départ demandé : quitter le jeu ou revenir au menu.</param>
        public void Request(string question, Action leave)
        {
            if (leave == null)
            {
                throw new ArgumentNullException(nameof(leave));
            }

            if (!_progress.HasUnsavedProgress)
            {
                leave();
                return;
            }

            Question = question;
            _leave = leave;
            OpenOnStack();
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
                Confirm();
            }
        }

        /// <summary>Échap n'est pas traité : la pile ferme l'écran, ce qui annule le départ.</summary>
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
                case UiAction.Submit:
                    Confirm();
                    return true;
                default:
                    return false;
            }
        }

        protected override void OnOpened()
        {
            Message = string.Empty;
            _selection.SetRows(Rows.Select(row => row.IsEnabled));
            _selection.SelectNearest(SaveAndLeave);
        }

        protected override void OnClosed() => _leave = null;

        private void Move(int step)
        {
            if (_selection.Move(step))
            {
                NotifyChanged();
            }
        }

        private void Confirm()
        {
            if (SelectedIndex == SaveAndLeave && !_saver.TrySave())
            {
                Message = SaveFailedMessage;
                NotifyChanged();
                return;
            }

            Action? leave = SelectedIndex == Cancel ? null : _leave;
            Close();
            leave?.Invoke();
        }
    }
}
