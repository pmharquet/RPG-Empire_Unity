using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests.Contracts;

namespace RpgEmpire.Runtime.UI.Quests
{
    /// <summary>Journal : quêtes en cours, prêtes à rendre comprises.</summary>
    public sealed class QuestJournalPresenter : QuestListPresenter
    {
        public QuestJournalPresenter(UiScreenStack screens, IQuestSource source)
            : base(screens, source)
        {
        }

        public override UiAction? ToggleAction => UiAction.Journal;

        protected override bool IsListed(QuestEntry quest) =>
            quest.Status == QuestUiStatus.Accepted || quest.Status == QuestUiStatus.ReadyToTurnIn;
    }
}
