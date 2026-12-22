using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Le champ du nom est le seul élément de l'interface qui prend le focus.</summary>
    public sealed class MainMenuView : UiScreenView
    {
        private readonly MainMenuPresenter _presenter;
        private readonly SelectableListView _options;
        private readonly TextField _name;
        private readonly Label _message;
        private bool _isNameShown;

        public MainMenuView(VisualElement root, MainMenuPresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _options = new SelectableListView(Root.Require<VisualElement>("main-menu-options"));
            _options.RowHovered += presenter.Hover;
            _options.RowClicked += (index, _) => presenter.Click(index);
            _message = Root.Require<Label>("main-menu-message");
            _name = Root.Require<TextField>("player-name");
            _name.maxLength = MainMenuPresenter.MaxNameLength;
            _name.RegisterValueChangedCallback(change => presenter.SetName(change.newValue));

            // Un clic à côté retire le clavier au champ, même quand le nom reste demandé.
            _name.RegisterCallback<FocusOutEvent>(_ => _name.schedule.Execute(() => GiveKeyboardToName(selectsAll: false)));
            _name.RegisterCallback<KeyDownEvent>(IgnoreEnter, TrickleDown.TrickleDown);
        }

        protected override void Render()
        {
            _options.Render(_presenter.Rows, _presenter.SelectedIndex);
            _message.text = _presenter.Message;
            _name.SetValueWithoutNotify(_presenter.PlayerName);
            ShowName(_presenter.IsEnteringName);
        }

        // Sans cela, le champ garderait le clavier pendant la partie.
        protected override void OnHidden() => ShowName(false);

        // Le jeu valide le nom lui-même. Dans le champ, chaque répétition d'Entrée tenue lui retirerait le clavier,
        // et le nom proposé ne serait plus sélectionné.
        private static void IgnoreEnter(KeyDownEvent press)
        {
            if (press.character == '\n' || press.character == '\r')
            {
                press.StopImmediatePropagation();
            }
        }

        private void GiveKeyboardToName(bool selectsAll)
        {
            if (_isNameShown)
            {
                _name.Focus();
                _name.SelectRange(_name.text.Length, selectsAll ? 0 : _name.text.Length);
            }
        }

        private void ShowName(bool isShown)
        {
            if (isShown == _isNameShown)
            {
                return;
            }

            _isNameShown = isShown;
            _name.visible = isShown;
            if (isShown)
            {
                // La zone de saisie reste cachée jusqu'au calcul des styles, qui suit les tâches prévues de l'image :
                // Unity refuse le premier essai sans le dire.
                _name.schedule.Execute(() => GiveKeyboardToName(selectsAll: true))
                    .Every(0)
                    .Until(() => !_isNameShown || _name.focusController?.focusedElement == _name);
            }
            else
            {
                _name.Blur();
            }
        }
    }
}
