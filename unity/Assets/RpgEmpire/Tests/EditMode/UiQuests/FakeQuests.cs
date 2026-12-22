using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI.Quests.Contracts;

namespace RpgEmpire.Tests.EditMode.UiQuests
{
    /// <summary>Quêtes en mémoire ; signale ses changements pendant l'action, comme le ferait le domaine.</summary>
    internal sealed class FakeQuests : IQuestSource, IQuestBoardActions
    {
        private readonly List<QuestEntry> _quests;

        public FakeQuests(params QuestEntry[] quests)
        {
            _quests = quests.ToList();
        }

        public event Action? Changed;

        public List<int> Accepted { get; } = new List<int>();
        public List<int> TurnedIn { get; } = new List<int>();
        public bool Refuses { get; set; }

        public static QuestEntry Quest(
            int id,
            QuestUiStatus status = QuestUiStatus.Available,
            int current = 0,
            int target = 5,
            bool isGivenByNpc = false) =>
            new QuestEntry(id, $"Quête {id}", $"Description {id}", "Boucher", 150, status, current, target, isGivenByNpc);

        public IReadOnlyList<QuestEntry> GetQuests() => _quests;

        public bool TryAccept(int questId)
        {
            if (Refuses)
            {
                return false;
            }

            Accepted.Add(questId);
            Set(questId, QuestUiStatus.Accepted);
            return true;
        }

        public bool TryTurnIn(int questId)
        {
            if (Refuses)
            {
                return false;
            }

            TurnedIn.Add(questId);
            Set(questId, QuestUiStatus.Available);
            return true;
        }

        public void Set(int questId, QuestUiStatus status)
        {
            int index = _quests.FindIndex(quest => quest.Id == questId);
            _quests[index] = Quest(questId, status);
            Changed?.Invoke();
        }
    }
}
