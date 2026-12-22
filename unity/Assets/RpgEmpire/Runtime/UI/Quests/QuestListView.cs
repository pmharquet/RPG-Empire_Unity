using System.Linq;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests.Contracts;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Quests
{
    /// <summary>Liste de quêtes à gauche, détail de la quête choisie à droite.</summary>
    public abstract class QuestListView : UiScreenView
    {
        private readonly QuestListPresenter _presenter;
        private readonly int _descriptionWidth;
        private readonly SelectableListView _list;
        private readonly VisualElement _details;
        private readonly Label _description;
        private readonly Label _reward;

        /// <param name="descriptionWidth">En pixels au corps 15, comme <see cref="WindowText.Wrap"/>.</param>
        protected QuestListView(VisualElement root, QuestListPresenter presenter, int descriptionWidth)
            : base(root, presenter)
        {
            _presenter = presenter;
            _descriptionWidth = descriptionWidth;
            _details = Root.Require<VisualElement>("details");
            _description = Root.Require<Label>("description");
            _reward = Root.Require<Label>("reward");
            _list = new SelectableListView(Root.Require<ScrollView>("list"));
            _list.RowClicked += presenter.Click;
            CloseOnClickOutside();
        }

        protected override void Render()
        {
            int selected = _presenter.SelectedIndex;
            _list.Render(
                _presenter.Quests
                    .Select((quest, index) => new ListRowData(WindowText.Mark(FormatRow(quest), index == selected)))
                    .ToList(),
                selected);

            QuestEntry? detailed = _presenter.Detailed;
            _details.SetHidden(detailed == null);
            if (detailed != null)
            {
                _description.text = WindowText.Wrap(detailed.Description, _descriptionWidth);
                _reward.text = FormatReward(detailed);
                RenderDetails(detailed);
            }
        }

        protected abstract string FormatRow(QuestEntry quest);

        protected abstract string FormatReward(QuestEntry quest);

        protected abstract void RenderDetails(QuestEntry quest);
    }
}
