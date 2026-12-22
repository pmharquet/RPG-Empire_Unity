using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Menus
{
    public sealed class LoadFailureView : UiScreenView
    {
        private readonly LoadFailurePresenter _presenter;
        private readonly SelectableListView _choices;
        private readonly Label _explanation;
        private readonly Label _message;

        public LoadFailureView(VisualElement root, LoadFailurePresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _choices = new SelectableListView(Root.Require<VisualElement>("load-failure-choices"));
            _choices.RowHovered += presenter.Hover;
            _choices.RowClicked += (index, _) => presenter.Click(index);
            _explanation = Root.Require<Label>("load-failure-explanation");
            _message = Root.Require<Label>("load-failure-message");
        }

        protected override void Render()
        {
            _choices.Render(_presenter.Rows, _presenter.SelectedIndex);
            _explanation.text = _presenter.Explanation;
            _message.text = _presenter.Message;
        }
    }
}
