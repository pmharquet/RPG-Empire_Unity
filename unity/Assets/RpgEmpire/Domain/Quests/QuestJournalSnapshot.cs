using System.Collections.Generic;

namespace RpgEmpire.Domain.Quests
{
    /// <summary>État exporté du journal, destiné à la sauvegarde.</summary>
    public sealed class QuestJournalSnapshot
    {
        public List<QuestSnapshot> Quests { get; set; } = new List<QuestSnapshot>();
    }

    public sealed class QuestSnapshot
    {
        public int Id { get; set; }

        public QuestState State { get; set; }

        public int Progress { get; set; }

        public int TimesTurnedIn { get; set; }
    }
}
