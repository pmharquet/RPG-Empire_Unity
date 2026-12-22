using System;

namespace RpgEmpire.Domain.Quests
{
    public enum QuestObjectiveKind
    {
        /// <summary>Posséder n objets ; ils sont retirés au rendu.</summary>
        OwnItems = 0,

        /// <summary>Tuer n monstres après avoir accepté la quête.</summary>
        KillMonsters = 1
    }

    public sealed class QuestObjective
    {
        public QuestObjective(QuestObjectiveKind kind, string targetId, int count)
        {
            if (!Enum.IsDefined(typeof(QuestObjectiveKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Type d'objectif inconnu.");
            }

            if (string.IsNullOrWhiteSpace(targetId))
            {
                throw new ArgumentException("La cible est obligatoire.", nameof(targetId));
            }

            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "La quantité doit être positive.");
            }

            Kind = kind;
            TargetId = targetId;
            Count = count;
        }

        public QuestObjectiveKind Kind { get; }

        /// <summary>Identifiant d'objet ou de monstre, selon <see cref="Kind"/>.</summary>
        public string TargetId { get; }

        public int Count { get; }

        public static QuestObjective OwnItems(string itemId, int count)
        {
            return new QuestObjective(QuestObjectiveKind.OwnItems, itemId, count);
        }

        public static QuestObjective KillMonsters(string monsterId, int count)
        {
            return new QuestObjective(QuestObjectiveKind.KillMonsters, monsterId, count);
        }
    }
}
