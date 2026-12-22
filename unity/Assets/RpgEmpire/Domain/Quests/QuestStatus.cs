namespace RpgEmpire.Domain.Quests
{
    /// <summary>Vue figée de l'avancement d'une quête, pour l'affichage.</summary>
    public sealed class QuestStatus
    {
        public QuestStatus(QuestDefinition quest, QuestState state, int progress, int timesTurnedIn)
        {
            Quest = quest;
            State = state;
            Progress = progress;
            TimesTurnedIn = timesTurnedIn;
        }

        public QuestDefinition Quest { get; }

        public QuestState State { get; }

        /// <summary>Entre 0 et <see cref="Required"/>. Toujours 0 si la quête n'est pas en cours.</summary>
        public int Progress { get; }

        public int Required => Quest.Objective.Count;

        public int TimesTurnedIn { get; }
    }
}
