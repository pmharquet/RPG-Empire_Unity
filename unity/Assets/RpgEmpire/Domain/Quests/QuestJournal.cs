using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Domain.Quests
{
    /// <summary>
    /// Avancement des quêtes du joueur. L'appelant signale les morts de monstres et les changements
    /// d'inventaire ; le journal en déduit les transitions.
    /// </summary>
    public sealed class QuestJournal
    {
        private readonly QuestCatalog _catalog;
        private readonly IItemStore _items;
        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        private bool _exchanging;

        public QuestJournal(QuestCatalog catalog, IItemStore items)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _items = items ?? throw new ArgumentNullException(nameof(items));
            foreach (QuestDefinition quest in catalog.Quests)
            {
                _entries.Add(quest.Id, new Entry(quest));
            }
        }

        /// <summary>Émis une fois l'état entièrement à jour. Restore et Reset n'émettent rien.</summary>
        public event Action<QuestTransition>? Transitioned;

        public QuestStatus GetStatus(int questId)
        {
            if (!_entries.TryGetValue(questId, out Entry entry))
            {
                throw new ArgumentException($"Quête inconnue : {questId}.", nameof(questId));
            }

            return entry.ToStatus();
        }

        /// <summary>Quêtes que le tableau propose.</summary>
        public IReadOnlyList<QuestStatus> GetBoardQuests()
        {
            return Select(entry => entry.State == QuestState.Available && entry.Quest.Giver.Equals(QuestPlace.Board));
        }

        /// <summary>Quêtes en cours, prêtes ou non.</summary>
        public IReadOnlyList<QuestStatus> GetJournalQuests()
        {
            return Select(entry => entry.IsInProgress);
        }

        /// <summary>Quêtes prêtes à être rendues en ce lieu.</summary>
        public IReadOnlyList<QuestStatus> GetReadyQuests(QuestPlace place)
        {
            return Select(entry => entry.State == QuestState.Ready && entry.Quest.TurnIn.Equals(place));
        }

        public QuestAcceptResult Accept(int questId, QuestPlace place)
        {
            EnsureNotExchanging();
            if (!_entries.TryGetValue(questId, out Entry entry))
            {
                return QuestAcceptResult.UnknownQuest;
            }

            if (!entry.Quest.Giver.Equals(place))
            {
                return QuestAcceptResult.WrongPlace;
            }

            if (entry.State != QuestState.Available)
            {
                return QuestAcceptResult.NotAvailable;
            }

            var transitions = new List<QuestTransition>();
            entry.State = QuestState.Accepted;
            entry.Progress = 0;
            transitions.Add(new QuestTransition(entry.Quest, QuestTransitionKind.Accepted));
            RefreshItemQuest(entry, transitions);
            Publish(transitions);
            return QuestAcceptResult.Accepted;
        }

        public void OnMonsterKilled(string monsterId)
        {
            var transitions = new List<QuestTransition>();
            foreach (QuestDefinition quest in _catalog.Quests)
            {
                Entry entry = _entries[quest.Id];
                if (entry.State == QuestState.Accepted
                    && quest.Objective.Kind == QuestObjectiveKind.KillMonsters
                    && string.Equals(quest.Objective.TargetId, monsterId, StringComparison.Ordinal))
                {
                    SetProgress(entry, entry.Progress + 1, transitions);
                }
            }

            Publish(transitions);
        }

        public void OnInventoryChanged()
        {
            // Pendant un rendu, l'inventaire est dans un état intermédiaire : TurnIn rafraîchit à la fin.
            if (_exchanging)
            {
                return;
            }

            var transitions = new List<QuestTransition>();
            RefreshItemQuests(transitions);
            Publish(transitions);
        }

        /// <summary>
        /// Rend une quête : retire les objets demandés et verse la récompense, ou ne change rien.
        /// Si le versement lève une exception, les objets retirés sont restitués et la quête reste prête.
        /// </summary>
        public QuestTurnInResult TurnIn(int questId, QuestPlace place)
        {
            EnsureNotExchanging();
            if (!_entries.TryGetValue(questId, out Entry entry))
            {
                return QuestTurnInResult.UnknownQuest;
            }

            if (!entry.Quest.TurnIn.Equals(place))
            {
                return QuestTurnInResult.WrongPlace;
            }

            // L'inventaire fait foi, même si l'appelant a oublié de signaler un changement.
            OnInventoryChanged();
            if (!entry.IsInProgress)
            {
                return QuestTurnInResult.NotInProgress;
            }

            if (entry.State != QuestState.Ready || !TryExchange(entry.Quest))
            {
                return QuestTurnInResult.NotReady;
            }

            var transitions = new List<QuestTransition>
            {
                new QuestTransition(entry.Quest, QuestTransitionKind.TurnedIn)
            };
            entry.State = QuestState.TurnedIn;
            entry.Progress = 0;
            entry.TimesTurnedIn++;
            if (!entry.Quest.Unique)
            {
                entry.State = QuestState.Available;
                transitions.Add(new QuestTransition(entry.Quest, QuestTransitionKind.Reopened));
            }

            RefreshItemQuests(transitions);
            Publish(transitions);
            return QuestTurnInResult.TurnedIn;
        }

        /// <summary>Remet toutes les quêtes à disponible, pour une nouvelle partie.</summary>
        public void Reset()
        {
            Restore(new QuestJournalSnapshot());
        }

        public QuestJournalSnapshot Export()
        {
            var snapshot = new QuestJournalSnapshot();
            foreach (QuestDefinition quest in _catalog.Quests)
            {
                Entry entry = _entries[quest.Id];
                snapshot.Quests.Add(new QuestSnapshot
                {
                    Id = quest.Id,
                    State = entry.State,
                    Progress = entry.Progress,
                    TimesTurnedIn = entry.TimesTurnedIn
                });
            }

            return snapshot;
        }

        /// <summary>
        /// Remplace tout l'état. Une quête absente redevient disponible, une quête retirée du catalogue est ignorée.
        /// Les quêtes d'objets sont recalculées sur l'inventaire courant : le restaurer avant le journal.
        /// </summary>
        /// <exception cref="ArgumentException">Données invalides ; le journal est alors inchangé.</exception>
        public void Restore(QuestJournalSnapshot snapshot)
        {
            EnsureNotExchanging();
            Dictionary<int, QuestSnapshot> saved = Validate(snapshot);
            foreach (Entry entry in _entries.Values)
            {
                saved.TryGetValue(entry.Quest.Id, out QuestSnapshot data);
                entry.Load(data);
            }

            RefreshItemQuests(new List<QuestTransition>());
        }

        private static Dictionary<int, QuestSnapshot> Validate(QuestJournalSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.Quests == null)
            {
                throw new ArgumentException("La liste des quêtes est absente.", nameof(snapshot));
            }

            var saved = new Dictionary<int, QuestSnapshot>();
            foreach (QuestSnapshot data in snapshot.Quests)
            {
                if (data == null)
                {
                    throw new ArgumentException("Une quête sauvegardée est nulle.", nameof(snapshot));
                }

                if (!Enum.IsDefined(typeof(QuestState), data.State) || data.Progress < 0 || data.TimesTurnedIn < 0)
                {
                    throw new ArgumentException($"État invalide pour la quête {data.Id}.", nameof(snapshot));
                }

                if (!saved.TryAdd(data.Id, data))
                {
                    throw new ArgumentException($"La quête {data.Id} est sauvegardée deux fois.", nameof(snapshot));
                }
            }

            return saved;
        }

        private static void SetProgress(Entry entry, int value, List<QuestTransition> transitions)
        {
            entry.Progress = Math.Min(value, entry.Quest.Objective.Count);
            QuestState state = entry.StateFromProgress;
            if (state == entry.State)
            {
                return;
            }

            entry.State = state;
            transitions.Add(new QuestTransition(
                entry.Quest,
                state == QuestState.Ready ? QuestTransitionKind.BecameReady : QuestTransitionKind.LostReady));
        }

        private bool TryExchange(QuestDefinition quest)
        {
            QuestObjective objective = quest.Objective;
            bool consumesItems = objective.Kind == QuestObjectiveKind.OwnItems;
            _exchanging = true;
            try
            {
                if (consumesItems && !_items.TryRemove(objective.TargetId, objective.Count))
                {
                    return false;
                }

                try
                {
                    _items.Add(quest.Reward.ItemId, quest.Reward.Quantity);
                }
                catch
                {
                    if (consumesItems)
                    {
                        _items.Add(objective.TargetId, objective.Count);
                    }

                    throw;
                }

                return true;
            }
            finally
            {
                _exchanging = false;
            }
        }

        private void RefreshItemQuests(List<QuestTransition> transitions)
        {
            foreach (QuestDefinition quest in _catalog.Quests)
            {
                RefreshItemQuest(_entries[quest.Id], transitions);
            }
        }

        private void RefreshItemQuest(Entry entry, List<QuestTransition> transitions)
        {
            QuestObjective objective = entry.Quest.Objective;
            if (entry.IsInProgress && objective.Kind == QuestObjectiveKind.OwnItems)
            {
                SetProgress(entry, _items.Count(objective.TargetId), transitions);
            }
        }

        private IReadOnlyList<QuestStatus> Select(Predicate<Entry> predicate)
        {
            var result = new List<QuestStatus>();
            foreach (QuestDefinition quest in _catalog.Quests)
            {
                Entry entry = _entries[quest.Id];
                if (predicate(entry))
                {
                    result.Add(entry.ToStatus());
                }
            }

            return result;
        }

        private void Publish(List<QuestTransition> transitions)
        {
            foreach (QuestTransition transition in transitions)
            {
                Transitioned?.Invoke(transition);
            }
        }

        private void EnsureNotExchanging()
        {
            if (_exchanging)
            {
                throw new InvalidOperationException("Un rendu de quête est en cours.");
            }
        }

        private sealed class Entry
        {
            public Entry(QuestDefinition quest)
            {
                Quest = quest;
            }

            public QuestDefinition Quest { get; }

            public QuestState State { get; set; }

            public int Progress { get; set; }

            public int TimesTurnedIn { get; set; }

            public bool IsInProgress => State == QuestState.Accepted || State == QuestState.Ready;

            public QuestState StateFromProgress =>
                Progress >= Quest.Objective.Count ? QuestState.Ready : QuestState.Accepted;

            public QuestStatus ToStatus()
            {
                return new QuestStatus(Quest, State, Progress, TimesTurnedIn);
            }

            /// <summary>Charge un état sauvegardé, null valant « jamais commencée », en corrigeant les incohérences.</summary>
            public void Load(QuestSnapshot? data)
            {
                State = data?.State ?? QuestState.Available;
                TimesTurnedIn = data?.TimesTurnedIn ?? 0;
                Progress = 0;
                if (IsInProgress)
                {
                    Progress = Math.Min(data?.Progress ?? 0, Quest.Objective.Count);
                    State = StateFromProgress;
                }
                else if (State == QuestState.TurnedIn && !Quest.Unique)
                {
                    State = QuestState.Available;
                }
            }
        }
    }
}
