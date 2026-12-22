using System;

namespace RpgEmpire.Runtime.UI.Quests.Contracts
{
    /// <summary>Instantané d'une quête, tel que les écrans l'affichent.</summary>
    public sealed class QuestEntry
    {
        public QuestEntry(
            int id,
            string title,
            string description,
            string author,
            int reward,
            QuestUiStatus status,
            int current,
            int target,
            bool isGivenByNpc = false)
        {
            Id = id;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Description = description ?? string.Empty;
            Author = author ?? string.Empty;
            Reward = reward;
            Status = status;
            Current = current;
            Target = target;
            IsGivenByNpc = isGivenByNpc;
        }

        public int Id { get; }
        public string Title { get; }
        public string Description { get; }
        public string Author { get; }

        /// <summary>Récompense en pièces astrales.</summary>
        public int Reward { get; }

        public QuestUiStatus Status { get; }

        /// <summary>Quantité obtenue ; peut dépasser <see cref="Target"/>.</summary>
        public int Current { get; }

        public int Target { get; }

        /// <summary>Quête donnée par un PNJ, jamais proposée ni rendue au tableau.</summary>
        public bool IsGivenByNpc { get; }
    }
}
