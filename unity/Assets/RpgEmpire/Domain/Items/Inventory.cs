using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Domain.Items
{
    /// <summary>
    /// Unique modèle des possessions du joueur : quantités, équipement et monnaie.
    /// Les événements partent une fois l'opération entièrement appliquée.
    /// Un objet équipé dont la quantité tombe à 0 est déséquipé.
    /// </summary>
    public sealed class Inventory : IItemStore
    {
        private readonly Dictionary<string, int> _quantities = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _ownedIds = new List<string>();
        private readonly Dictionary<EquipmentSlot, ItemDefinition> _equipped = new Dictionary<EquipmentSlot, ItemDefinition>();

        public Inventory(ItemCatalog catalog)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public event Action<ItemQuantityChange>? QuantityChanged;

        public event Action<EquipmentChange>? EquipmentChanged;

        public ItemCatalog Catalog { get; }

        /// <summary>
        /// Objets possédés, dans l'ordre où ils ont été obtenus. Une pile épuisée puis retrouvée repart à la fin.
        /// </summary>
        public IEnumerable<ItemStack> Stacks =>
            _ownedIds.Select(id => new ItemStack(Catalog.Get(id), Count(id), IsEquipped(id)));

        public int Money => Count(ItemIds.AstralCoin);

        /// <summary>Blocage de face en pourcentage, valable aussi sans bouclier équipé.</summary>
        public int BlockPercent => EquipmentRules.BlockPercent(EquippedTier(EquipmentSlot.Shield));

        public int ArmorReductionPercent => EquipmentRules.ArmorReductionPercent(EquippedTier(EquipmentSlot.Outfit));

        public int Count(string itemId)
        {
            return itemId != null && _quantities.TryGetValue(itemId, out var quantity) ? quantity : 0;
        }

        /// <summary>La pile s'arrête à <see cref="ItemLimits.MaxQuantity"/> : le surplus est perdu.</summary>
        /// <exception cref="ArgumentException">Objet absent du catalogue.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Quantité négative.</exception>
        public void Add(string itemId, int quantity)
        {
            Catalog.Get(itemId);
            RequireNotNegative(quantity, nameof(quantity));

            var changes = new ChangeSet();
            SetQuantity(itemId, (int)Math.Min((long)Count(itemId) + quantity, ItemLimits.MaxQuantity), changes);
            Publish(changes);
        }

        public bool TryRemove(string itemId, int quantity)
        {
            RequireNotNegative(quantity, nameof(quantity));

            var owned = Count(itemId);
            if (owned < quantity)
            {
                return false;
            }

            var changes = new ChangeSet();
            SetQuantity(itemId, owned - quantity, changes);
            Publish(changes);
            return true;
        }

        /// <summary>
        /// Échange indivisible : retire l'un et ajoute l'autre. S'il manque de quoi retirer, ou de la place pour tout
        /// ajouter, ne change rien et renvoie false.
        /// </summary>
        public bool TryExchange(string removedId, int removedQuantity, string addedId, int addedQuantity)
        {
            Catalog.Get(removedId);
            Catalog.Get(addedId);
            RequireNotNegative(removedQuantity, nameof(removedQuantity));
            RequireNotNegative(addedQuantity, nameof(addedQuantity));
            if (removedId == addedId)
            {
                throw new ArgumentException("Un échange porte sur deux objets différents.", nameof(addedId));
            }

            var remaining = Count(removedId) - removedQuantity;
            var total = (long)Count(addedId) + addedQuantity;
            if (remaining < 0 || total > ItemLimits.MaxQuantity)
            {
                return false;
            }

            var changes = new ChangeSet();
            SetQuantity(removedId, remaining, changes);
            SetQuantity(addedId, (int)total, changes);
            Publish(changes);
            return true;
        }

        /// <summary>Objets possédés d'une catégorie, dans l'ordre de <see cref="Stacks"/>.</summary>
        public IReadOnlyList<ItemStack> GetStacks(ItemCategory category) =>
            Stacks.Where(stack => stack.Item.Category == category).ToList();

        /// <summary>Objet équipé à cet emplacement, ou null.</summary>
        public ItemDefinition? GetEquipped(EquipmentSlot slot)
        {
            return _equipped.TryGetValue(slot, out var item) ? item : null;
        }

        public bool IsEquipped(string itemId)
        {
            return Catalog.TryGet(itemId, out var item) && item.Slot is EquipmentSlot slot && GetEquipped(slot) == item;
        }

        /// <summary>Équipe un objet possédé, à la place de celui qui occupe son emplacement.</summary>
        public EquipResult Equip(string itemId)
        {
            if (Count(itemId) == 0)
            {
                return EquipResult.NotOwned;
            }

            var item = Catalog.Get(itemId);
            if (!(item.Slot is EquipmentSlot slot))
            {
                return EquipResult.NotEquippable;
            }

            if (GetEquipped(slot) == item)
            {
                return EquipResult.AlreadyEquipped;
            }

            var changes = new ChangeSet();
            SetEquipped(slot, item, changes);
            Publish(changes);
            return EquipResult.Equipped;
        }

        /// <summary>Vide l'emplacement ; false s'il l'était déjà.</summary>
        public bool Unequip(EquipmentSlot slot)
        {
            var changes = new ChangeSet();
            SetEquipped(slot, null, changes);
            Publish(changes);
            return changes.Equipment.Count > 0;
        }

        /// <summary>Équipe l'objet, ou le retire s'il est déjà équipé.</summary>
        public EquipResult ToggleEquipped(string itemId)
        {
            if (IsEquipped(itemId) && Catalog.Get(itemId).Slot is EquipmentSlot slot)
            {
                Unequip(slot);
                return EquipResult.Unequipped;
            }

            return Equip(itemId);
        }

        /// <summary>
        /// Bonus de dégâts d'une attaque de ce style. L'arc cumule le bonus de l'arc et celui des flèches ;
        /// bouclier et carquois n'attaquent pas seuls et donnent 0.
        /// </summary>
        public int GetDamageBonus(ItemStyle attackStyle)
        {
            switch (attackStyle)
            {
                case ItemStyle.Spear:
                    return DamageBonusOf(EquipmentSlot.Spear);
                case ItemStyle.Sword:
                    return DamageBonusOf(EquipmentSlot.Sword);
                case ItemStyle.Bow:
                    return DamageBonusOf(EquipmentSlot.Bow) + DamageBonusOf(EquipmentSlot.Quiver);
                default:
                    return 0;
            }
        }

        /// <summary>Consomme un exemplaire et donne le soin à appliquer ; false si l'objet manque ou ne se consomme pas.</summary>
        public bool TryConsume(string itemId, out int healAmount)
        {
            healAmount = 0;
            if (Count(itemId) == 0)
            {
                return false;
            }

            var item = Catalog.Get(itemId);
            if (item.Category != ItemCategory.Consumable)
            {
                return false;
            }

            healAmount = item.HealAmount;
            return TryRemove(itemId, 1);
        }

        public InventoryState ExportState()
        {
            var state = new InventoryState();
            foreach (var stack in Stacks)
            {
                state.Items.Add(new ItemStackState { ItemId = stack.Item.Id, Quantity = stack.Quantity });
                if (stack.IsEquipped)
                {
                    state.EquippedItemIds.Add(stack.Item.Id);
                }
            }

            return state;
        }

        /// <summary>
        /// Remplace tout le contenu et reprend l'ordre de la liste. Les entrées invalides (objet inconnu ou en
        /// double, quantité non positive, équipement non possédé ou emplacement déjà pris) sont ignorées et décrites
        /// dans la liste renvoyée.
        /// </summary>
        public IReadOnlyList<string> RestoreState(InventoryState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var ignored = new List<string>();
            var quantities = new Dictionary<string, int>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var stack in state.Items ?? new List<ItemStackState>())
            {
                if (stack == null || stack.Quantity <= 0 || !Catalog.TryGet(stack.ItemId, out _)
                    || !quantities.TryAdd(stack.ItemId, stack.Quantity))
                {
                    ignored.Add($"objet « {stack?.ItemId} » x{stack?.Quantity}");
                    continue;
                }

                order.Add(stack.ItemId);
            }

            var equipped = new Dictionary<EquipmentSlot, ItemDefinition>();
            foreach (var itemId in state.EquippedItemIds ?? new List<string>())
            {
                if (!Catalog.TryGet(itemId, out var item) || !quantities.ContainsKey(itemId)
                    || !(item.Slot is EquipmentSlot slot) || !equipped.TryAdd(slot, item))
                {
                    ignored.Add($"équipement « {itemId} »");
                }
            }

            var changes = new ChangeSet();
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
            {
                SetEquipped(slot, equipped.TryGetValue(slot, out var item) ? item : null, changes);
            }

            foreach (var item in Catalog.Items)
            {
                SetQuantity(item.Id, quantities.TryGetValue(item.Id, out var quantity) ? quantity : 0, changes);
            }

            _ownedIds.Clear();
            _ownedIds.AddRange(order);
            Publish(changes);
            return ignored;
        }

        private int EquippedTier(EquipmentSlot slot) => GetEquipped(slot)?.Tier ?? 0;

        private int DamageBonusOf(EquipmentSlot slot) => EquipmentRules.DamageBonus(EquippedTier(slot));

        private void SetQuantity(string itemId, int quantity, ChangeSet changes)
        {
            var previous = Count(itemId);
            if (previous == quantity)
            {
                return;
            }

            if (quantity > 0)
            {
                if (previous == 0)
                {
                    _ownedIds.Add(itemId);
                }

                _quantities[itemId] = quantity;
            }
            else
            {
                if (IsEquipped(itemId) && Catalog.Get(itemId).Slot is EquipmentSlot slot)
                {
                    SetEquipped(slot, null, changes);
                }

                _quantities.Remove(itemId);
                _ownedIds.Remove(itemId);
            }

            changes.Quantities.Add(new ItemQuantityChange(itemId, previous, quantity));
        }

        private void SetEquipped(EquipmentSlot slot, ItemDefinition? item, ChangeSet changes)
        {
            var previous = GetEquipped(slot);
            if (previous == item)
            {
                return;
            }

            if (item == null)
            {
                _equipped.Remove(slot);
            }
            else
            {
                _equipped[slot] = item;
            }

            changes.Equipment.Add(new EquipmentChange(slot, previous?.Id, item?.Id));
        }

        private void Publish(ChangeSet changes)
        {
            foreach (var change in changes.Quantities)
            {
                QuantityChanged?.Invoke(change);
            }

            foreach (var change in changes.Equipment)
            {
                EquipmentChanged?.Invoke(change);
            }
        }

        private static void RequireNotNegative(int quantity, string parameter)
        {
            if (quantity < 0)
            {
                throw new ArgumentOutOfRangeException(parameter, quantity, "Quantité négative.");
            }
        }

        private sealed class ChangeSet
        {
            public readonly List<ItemQuantityChange> Quantities = new List<ItemQuantityChange>();
            public readonly List<EquipmentChange> Equipment = new List<EquipmentChange>();
        }
    }
}
