using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Runtime.UI.Quests.Contracts;

namespace RpgEmpire.Runtime.App.Adapters
{
    /// <summary>Présente le journal de quêtes au tableau et au journal de l'interface.</summary>
    public sealed class QuestAdapter : IQuestSource, IQuestBoardActions, IDisposable
    {
        private readonly QuestCatalog _catalog;
        private readonly QuestJournal _journal;

        public QuestAdapter(QuestCatalog catalog, QuestJournal journal)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _journal = journal ?? throw new ArgumentNullException(nameof(journal));
            _journal.Transitioned += OnTransitioned;
        }

        // Un simple pas de progression n'émet rien : le monde est en pause tant qu'un écran est ouvert,
        // et les écrans relisent les quêtes à l'ouverture.
        public event Action? Changed;

        public IReadOnlyList<QuestEntry> GetQuests() =>
            _catalog.Quests.Select(quest => ToEntry(_journal.GetStatus(quest.Id))).ToList();

        public bool TryAccept(int questId) =>
            _journal.Accept(questId, QuestPlace.Board) == QuestAcceptResult.Accepted;

        public bool TryTurnIn(int questId) =>
            _journal.TurnIn(questId, QuestPlace.Board) == QuestTurnInResult.TurnedIn;

        public void Dispose() => _journal.Transitioned -= OnTransitioned;

        private static QuestEntry ToEntry(QuestStatus status)
        {
            var quest = status.Quest;
            return new QuestEntry(
                quest.Id,
                quest.Title,
                quest.Description,
                quest.Author,
                quest.Reward.Quantity,
                ToUiStatus(status.State),
                status.Progress,
                status.Required,
                quest.Giver.Kind == QuestPlaceKind.Npc);
        }

        private static QuestUiStatus ToUiStatus(QuestState state)
        {
            switch (state)
            {
                case QuestState.Available: return QuestUiStatus.Available;
                case QuestState.Accepted: return QuestUiStatus.Accepted;
                case QuestState.Ready: return QuestUiStatus.ReadyToTurnIn;
                case QuestState.TurnedIn: return QuestUiStatus.TurnedIn;
                default: throw new ArgumentOutOfRangeException(nameof(state), state, null);
            }
        }

        private void OnTransitioned(QuestTransition transition) => Changed?.Invoke();
    }
}
