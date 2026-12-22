using System;

namespace RpgEmpire.Domain.Quests
{
    /// <summary>
    /// Définition immuable d'une quête. Les paramètres du constructeur portent le nom des propriétés,
    /// ce qui permet de la lire directement depuis le JSON.
    /// </summary>
    public sealed class QuestDefinition
    {
        public QuestDefinition(
            int id,
            string title,
            string description,
            string author,
            bool unique,
            QuestPlace giver,
            QuestPlace turnIn,
            QuestObjective objective,
            QuestReward reward)
        {
            if (id <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(id), id, "L'identifiant doit être positif.");
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException("Le titre est obligatoire.", nameof(title));
            }

            Id = id;
            Title = title;
            Description = description ?? string.Empty;
            Author = author ?? string.Empty;
            Unique = unique;
            Giver = giver ?? throw new ArgumentNullException(nameof(giver));
            TurnIn = turnIn ?? throw new ArgumentNullException(nameof(turnIn));
            Objective = objective ?? throw new ArgumentNullException(nameof(objective));
            Reward = reward ?? throw new ArgumentNullException(nameof(reward));
        }

        public int Id { get; }

        public string Title { get; }

        public string Description { get; }

        /// <summary>Commanditaire affiché. Il peut n'avoir aucun PNJ.</summary>
        public string Author { get; }

        /// <summary>Vrai si la quête ne se fait qu'une fois, faux si elle est répétable.</summary>
        public bool Unique { get; }

        /// <summary>Donneur : lieu où la quête s'accepte.</summary>
        public QuestPlace Giver { get; }

        public QuestPlace TurnIn { get; }

        public QuestObjective Objective { get; }

        public QuestReward Reward { get; }
    }
}
