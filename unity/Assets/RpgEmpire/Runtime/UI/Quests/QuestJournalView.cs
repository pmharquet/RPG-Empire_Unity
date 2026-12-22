using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests.Contracts;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Quests
{
    public sealed class QuestJournalView : QuestListView
    {
        private readonly VisualElement _steps;
        private readonly Label _step;

        public QuestJournalView(VisualElement root, QuestJournalPresenter presenter)
            : base(root, presenter, 410)
        {
            _steps = Root.Require<VisualElement>("steps");
            _step = Root.Require<Label>("step");
            Root.Require<Label>("close").RegisterCallback<ClickEvent>(_ => presenter.Close());
        }

        protected override string FormatRow(QuestEntry quest) => quest.Title;

        protected override string FormatReward(QuestEntry quest) => $"Astrales: {quest.Reward}";

        protected override void RenderDetails(QuestEntry quest)
        {
            string step = QuestTexts.Step(quest);
            _step.text = $" - {step}";
            _steps.SetHidden(step.Length == 0);
        }
    }
}
