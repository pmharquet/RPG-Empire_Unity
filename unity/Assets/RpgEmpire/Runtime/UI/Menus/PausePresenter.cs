using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Menus
{
    public sealed class PausePresenter : UiScreen
    {
        // Les entrées du jeu Java gardent leur place à l'écran : les deux ajoutées les entourent.
        public const int Options = 0;
        public const int Resume = 1;
        public const int Save = 2;
        public const int Quit = 3;
        public const int BackToMenu = 4;

        public const string SavedMessage = "Partie sauvegardée !";
        public const string SaveFailedMessage = "Échec de la sauvegarde";
        public const string BackToMenuQuestion =
            "Retourner au menu ? Ce qui n'est pas sauvegardé sera perdu.";
        public const string QuitQuestion = "Quitter le jeu ? Ce qui n'est pas sauvegardé sera perdu.";

        private readonly GameFlow _flow;
        private readonly IGameSaver _saver;
        private readonly IApplicationQuitter _quitter;
        private readonly IMenuOverlays _overlays;
        private readonly ListSelection _selection = new ListSelection();

        public PausePresenter(GameFlow flow, IGameSaver saver, IApplicationQuitter quitter, IMenuOverlays overlays)
            : base(flow.Screens)
        {
            _flow = flow;
            _saver = saver ?? throw new ArgumentNullException(nameof(saver));
            _quitter = quitter ?? throw new ArgumentNullException(nameof(quitter));
            _overlays = overlays ?? throw new ArgumentNullException(nameof(overlays));
        }

        public override bool IgnoresRepeatedClicks => true;

        /// <summary>Lignes du menu, dans l'ordre de leurs indices.</summary>
        public IReadOnlyList<ListRowData> Rows { get; private set; } = Array.Empty<ListRowData>();

        public int SelectedIndex => _selection.Index;

        public string Message { get; private set; } = string.Empty;

        /// <summary>Échap n'est pas traité : la pile ferme la pause, ce qui reprend la partie.</summary>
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

        public void Move(int direction)
        {
            _selection.Move(direction);
            NotifyChanged();
        }

        public void Hover(int index)
        {
            _selection.TrySelect(index);
            NotifyChanged();
        }

        public void Click(int index)
        {
            if (_selection.TrySelect(index))
            {
                Confirm();
            }
        }

        public void Confirm()
        {
            Message = string.Empty;
            switch (_selection.Index)
            {
                case Options:
                    _overlays.OpenOptions();
                    break;
                case Resume:
                    Close();
                    break;
                case Save:
                    Message = _saver.TrySave() ? SavedMessage : SaveFailedMessage;
                    break;
                case Quit:
                    _overlays.Confirm(QuitQuestion, _quitter.Quit);
                    break;
                case BackToMenu:
                    _overlays.Confirm(BackToMenuQuestion, () => _flow.ReturnToMenu());
                    break;
            }

            NotifyChanged();
        }

        protected override void OnOpened()
        {
            Message = string.Empty;
            Rows = new[]
            {
                new ListRowData("Options", isEnabled: _overlays.CanOpenOptions),
                new ListRowData("Reprendre"),
                new ListRowData("Sauvegarder"),
                new ListRowData("Quitter"),
                new ListRowData("Retour au menu")
            };
            _selection.SetRows(Rows.Select(row => row.IsEnabled));
            _selection.SelectNearest(Resume);
        }

        // Sans effet si la pause se ferme parce que la phase a déjà changé.
        protected override void OnClosed() => _flow.Resume();
    }
}
