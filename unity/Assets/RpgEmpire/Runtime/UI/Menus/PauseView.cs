using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Menus
{
    public sealed class PauseView : UiScreenView
    {
        private readonly PausePresenter _presenter;
        private readonly SelectableListView _options;
        private readonly Label _message;

        public PauseView(VisualElement root, PausePresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _options = new SelectableListView(Root.Require<VisualElement>("pause-options"));
            _options.RowHovered += presenter.Hover;
            _options.RowClicked += (index, _) => presenter.Click(index);
            _message = Root.Require<Label>("pause-message");
        }

        protected override void Render()
        {
            _options.Render(_presenter.Rows, _presenter.SelectedIndex);
            _message.text = _presenter.Message;
        }
    }
}
