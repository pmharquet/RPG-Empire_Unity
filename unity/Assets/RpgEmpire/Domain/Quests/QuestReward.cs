using System;

namespace RpgEmpire.Domain.Quests
{
    public sealed class QuestReward
    {
        public QuestReward(string itemId, int quantity)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                throw new ArgumentException("L'objet versé est obligatoire.", nameof(itemId));
            }

            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "La quantité doit être positive.");
            }

            ItemId = itemId;
            Quantity = quantity;
        }

        public string ItemId { get; }

        public int Quantity { get; }
    }
}
