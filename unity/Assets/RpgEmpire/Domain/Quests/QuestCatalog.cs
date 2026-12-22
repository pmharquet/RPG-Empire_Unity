using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace RpgEmpire.Domain.Quests
{
    /// <summary>Ensemble des définitions, en lecture seule et dans l'ordre d'affichage.</summary>
    public sealed class QuestCatalog
    {
        private readonly Dictionary<int, QuestDefinition> _byId = new Dictionary<int, QuestDefinition>();

        public QuestCatalog(IEnumerable<QuestDefinition> quests)
        {
            if (quests == null)
            {
                throw new ArgumentNullException(nameof(quests));
            }

            var ordered = new List<QuestDefinition>();
            foreach (QuestDefinition quest in quests)
            {
                if (quest == null)
                {
                    throw new ArgumentException("Une définition est nulle.", nameof(quests));
                }

                if (!_byId.TryAdd(quest.Id, quest))
                {
                    throw new ArgumentException($"La quête {quest.Id} est définie deux fois.", nameof(quests));
                }

                ordered.Add(quest);
            }

            Quests = ordered.AsReadOnly();
        }

        public IReadOnlyList<QuestDefinition> Quests { get; }

        public bool TryGet(int questId, [NotNullWhen(true)] out QuestDefinition? quest)
        {
            return _byId.TryGetValue(questId, out quest);
        }
    }
}
