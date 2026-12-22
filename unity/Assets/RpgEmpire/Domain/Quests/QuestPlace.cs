using System;

namespace RpgEmpire.Domain.Quests
{
    public enum QuestPlaceKind
    {
        Board = 0,
        Npc = 1
    }

    /// <summary>Lieu où une quête se prend ou se rend : le tableau, ou un PNJ précis.</summary>
    public sealed class QuestPlace : IEquatable<QuestPlace>
    {
        public static readonly QuestPlace Board = new QuestPlace(QuestPlaceKind.Board, null);

        public QuestPlace(QuestPlaceKind kind, string? npcId)
        {
            if (!Enum.IsDefined(typeof(QuestPlaceKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Type de lieu inconnu.");
            }

            if (kind == QuestPlaceKind.Npc && string.IsNullOrWhiteSpace(npcId))
            {
                throw new ArgumentException("Le PNJ est obligatoire.", nameof(npcId));
            }

            if (kind == QuestPlaceKind.Board && npcId != null)
            {
                throw new ArgumentException("Le tableau n'a pas de PNJ.", nameof(npcId));
            }

            Kind = kind;
            NpcId = npcId;
        }

        public QuestPlaceKind Kind { get; }

        /// <summary>Identifiant du PNJ, null pour le tableau.</summary>
        public string? NpcId { get; }

        public static QuestPlace Npc(string npcId)
        {
            return new QuestPlace(QuestPlaceKind.Npc, npcId);
        }

        public bool Equals(QuestPlace? other)
        {
            return !(other is null) && Kind == other.Kind && string.Equals(NpcId, other.NpcId, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as QuestPlace);
        }

        public override int GetHashCode()
        {
            return NpcId == null ? 0 : StringComparer.Ordinal.GetHashCode(NpcId);
        }

        public override string ToString()
        {
            return NpcId ?? "tableau";
        }
    }
}
