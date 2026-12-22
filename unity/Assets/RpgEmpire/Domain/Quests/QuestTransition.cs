namespace RpgEmpire.Domain.Quests
{
    public enum QuestTransitionKind
    {
        /// <summary>Disponible vers acceptée.</summary>
        Accepted,

        /// <summary>Acceptée vers prête.</summary>
        BecameReady,

        /// <summary>Prête vers acceptée : des objets ont quitté l'inventaire.</summary>
        LostReady,

        /// <summary>Prête vers rendue.</summary>
        TurnedIn,

        /// <summary>Rendue vers disponible, pour une quête répétable.</summary>
        Reopened
    }

    public readonly struct QuestTransition
    {
        public QuestTransition(QuestDefinition quest, QuestTransitionKind kind)
        {
            Quest = quest;
            Kind = kind;
        }

        public QuestDefinition Quest { get; }

        public QuestTransitionKind Kind { get; }

        public QuestState From
        {
            get
            {
                switch (Kind)
                {
                    case QuestTransitionKind.Accepted: return QuestState.Available;
                    case QuestTransitionKind.BecameReady: return QuestState.Accepted;
                    case QuestTransitionKind.Reopened: return QuestState.TurnedIn;
                    default: return QuestState.Ready;
                }
            }
        }

        public QuestState To
        {
            get
            {
                switch (Kind)
                {
                    case QuestTransitionKind.BecameReady: return QuestState.Ready;
                    case QuestTransitionKind.TurnedIn: return QuestState.TurnedIn;
                    case QuestTransitionKind.Reopened: return QuestState.Available;
                    default: return QuestState.Accepted;
                }
            }
        }
    }
}
