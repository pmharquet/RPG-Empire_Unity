using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.App.Adapters
{
    /// <summary>
    /// Inventaire du joueur pour l'interface. L'écran d'inventaire et la boutique partagent cette
    /// instance (BUG-16).
    /// </summary>
    public sealed class InventoryAdapter : IInventoryReader, IInventoryCommands, IDisposable
    {
        private readonly GameSession _session;
        private readonly Inventory _inventory;
        private IReadOnlyList<ItemEntry>? _items;

        public InventoryAdapter(GameSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _inventory = session.Inventory;
            _inventory.QuantityChanged += OnQuantityChanged;
            _inventory.EquipmentChanged += OnEquipmentChanged;
        }

        public event Action? Changed;

        public int Coins => _inventory.Money;

        public IReadOnlyList<ItemEntry> Items => _items ??= _inventory.Stacks
            .Select(stack => ItemEntries.Create(stack.Item, stack.Quantity, stack.IsEquipped))
            .ToList();

        public CommandResult Equip(string itemId)
        {
            switch (_inventory.Equip(itemId))
            {
                case EquipResult.Equipped:
                case EquipResult.AlreadyEquipped:
                    return CommandResult.Success;
                case EquipResult.NotOwned:
                    return CommandResult.NotOwned;
                case EquipResult.NotEquippable:
                    return CommandResult.NotUsable;
                default:
                    return CommandResult.Refused;
            }
        }

        public CommandResult Unequip(string itemId)
        {
            if (!_inventory.IsEquipped(itemId) || !(_inventory.Catalog.Get(itemId).Slot is EquipmentSlot slot))
            {
                return CommandResult.Refused;
            }

            _inventory.Unequip(slot);
            return CommandResult.Success;
        }

        public CommandResult Consume(string itemId)
        {
            switch (_session.UseItem(itemId))
            {
                case UseItemResult.Used: return CommandResult.Success;
                case UseItemResult.HealthFull: return CommandResult.HealthFull;
                case UseItemResult.NotUsable: return CommandResult.NotUsable;
                default: return CommandResult.Refused;
            }
        }

        public void Dispose()
        {
            _inventory.QuantityChanged -= OnQuantityChanged;
            _inventory.EquipmentChanged -= OnEquipmentChanged;
        }

        private void OnQuantityChanged(ItemQuantityChange change) => Invalidate();

        private void OnEquipmentChanged(EquipmentChange change) => Invalidate();

        private void Invalidate()
        {
            _items = null;
            Changed?.Invoke();
        }
    }
}
