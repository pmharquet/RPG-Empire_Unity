using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;

namespace RpgEmpire.Domain.Save
{
    /// <summary>Objets et quêtes du jeu, seuls acceptés dans une sauvegarde : tout autre identifiant est ignoré.</summary>
    public sealed class SaveCatalog
    {
        private readonly ItemCatalog items;
        private readonly QuestCatalog quests;

        public SaveCatalog(ItemCatalog items, QuestCatalog quests)
        {
            this.items = items ?? throw new ArgumentNullException(nameof(items));
            this.quests = quests ?? throw new ArgumentNullException(nameof(quests));
            QuestIds = quests.Quests.Select(quest => quest.Id).OrderBy(id => id).ToArray();
        }

        /// <summary>Identifiants des quêtes, en ordre croissant.</summary>
        public IReadOnlyList<int> QuestIds { get; }

        /// <param name="slot">Emplacement d'équipement, null si l'objet ne s'équipe pas.</param>
        /// <returns>Faux si l'objet n'existe pas dans le jeu.</returns>
        public bool TryGetItemSlot([NotNullWhen(true)] string? itemId, out EquipmentSlot? slot)
        {
            bool known = items.TryGet(itemId, out var item);
            slot = item?.Slot;
            return known;
        }

        /// <param name="objective">Quantité à atteindre.</param>
        /// <returns>Faux si la quête n'existe pas dans le jeu.</returns>
        public bool TryGetQuestObjective(int questId, out int objective)
        {
            bool known = quests.TryGet(questId, out var quest);
            objective = quest?.Objective.Count ?? 0;
            return known;
        }
    }
}
