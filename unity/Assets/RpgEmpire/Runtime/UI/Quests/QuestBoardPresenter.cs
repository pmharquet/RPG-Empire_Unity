using System;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests.Contracts;

namespace RpgEmpire.Runtime.UI.Quests
{
    public enum QuestBoardAction
    {
        None,
        Accept,
        TurnIn
    }

    /// <summary>Tableau de quêtes : accepter une quête disponible, rendre une quête prête.</summary>
    public sealed class QuestBoardPresenter : QuestListPresenter
    {
        private readonly IQuestBoardActions _actions;

        public QuestBoardPresenter(UiScreenStack screens, IQuestSource source, IQuestBoardActions actions)
            : base(screens, source)
        {
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        }

        public override UiAction? ToggleAction => UiAction.Interact;

        /// <summary>Action qu'Entrée effectuerait sur la sélection.</summary>
        public QuestBoardAction CurrentAction
        {
            get
            {
                if (!IsOpen || Selected == null)
                {
                    return QuestBoardAction.None;
                }

                return Selected.Status == QuestUiStatus.ReadyToTurnIn
                    ? QuestBoardAction.TurnIn
                    : QuestBoardAction.Accept;
            }
        }

        /// <summary>
        /// Accepte ou rend la quête sélectionnée. La sélection est ensuite retirée, pour que des
        /// appuis répétés n'agissent pas sur la quête voisine.
        /// </summary>
        public override void Confirm()
        {
            QuestEntry? quest = Selected;
            if (!IsOpen || quest == null)
            {
                return;
            }

            bool done = CurrentAction == QuestBoardAction.TurnIn
                ? _actions.TryTurnIn(quest.Id)
                : _actions.TryAccept(quest.Id);
            if (done)
            {
                ClearSelection();
            }
        }

        protected override bool IsListed(QuestEntry quest) =>
            !quest.IsGivenByNpc
            && (quest.Status == QuestUiStatus.Available || quest.Status == QuestUiStatus.ReadyToTurnIn);
    }
}
