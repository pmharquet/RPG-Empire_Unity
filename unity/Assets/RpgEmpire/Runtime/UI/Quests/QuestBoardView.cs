using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests.Contracts;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Quests
{
    public sealed class QuestBoardView : QuestListView
    {
        private readonly QuestBoardPresenter _presenter;
        private readonly KeyHints _hints;
        private readonly Label _author;
        private readonly Label _action;

        public QuestBoardView(VisualElement root, QuestBoardPresenter presenter, KeyHints hints)
            : base(root, presenter, 280)
        {
            _presenter = presenter;
            _hints = hints;
            _author = Root.Require<Label>("author");
            _action = Root.Require<Label>("action");
            _action.RegisterCallback<ClickEvent>(_ => presenter.Confirm());
        }

        protected override void Render()
        {
            base.Render();
            _hints.SetText(_action, QuestTexts.BoardAction(_presenter.CurrentAction));
        }

        protected override string FormatRow(QuestEntry quest) => QuestTexts.BoardRow(quest);

        protected override string FormatReward(QuestEntry quest) => $"Récompenses : Astrales: {quest.Reward}";

        protected override void RenderDetails(QuestEntry quest) => _author.text = $"Auteur : {quest.Author}";
    }
}
