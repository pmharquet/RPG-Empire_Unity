using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Menus
{
    public sealed class LeaveConfirmationView : UiScreenView
    {
        private readonly LeaveConfirmationPresenter _presenter;
        private readonly SelectableListView _choices;
        private readonly Label _question;
        private readonly Label _message;

        public LeaveConfirmationView(VisualElement root, LeaveConfirmationPresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _choices = new SelectableListView(Root.Require<VisualElement>("leave-choices"));
            _choices.RowHovered += presenter.Hover;
            _choices.RowClicked += (index, _) => presenter.Click(index);
            _question = Root.Require<Label>("leave-question");
            _message = Root.Require<Label>("leave-message");
        }

        protected override void Render()
        {
            _choices.Render(_presenter.Rows, _presenter.SelectedIndex);
            _question.text = _presenter.Question;
            _message.text = _presenter.Message;
        }
    }
}
