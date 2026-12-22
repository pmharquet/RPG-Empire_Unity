using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.UI.Inventory
{
    public sealed class InventoryPresenter : CatalogPresenter
    {
        public const int RowCount = 11;

        private readonly IInventoryCommands _commands;

        public InventoryPresenter(UiScreenStack screens, IInventoryReader inventory, IInventoryCommands commands)
            : base(screens, inventory)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        }

        public override UiAction? ToggleAction => UiAction.Inventory;

        public override CatalogBrowser Browser { get; } = new CatalogBrowser(RowCount);

        protected override IReadOnlyList<ItemEntry> Source => Inventory.Items;

        protected override CommandResult Execute(ItemEntry item)
        {
            if (item.Category == ItemCategory.Consumable)
            {
                return _commands.Consume(item.Id);
            }

            if (!item.IsEquippable)
            {
                return CommandResult.NotUsable;
            }

            return item.IsEquipped ? _commands.Unequip(item.Id) : _commands.Equip(item.Id);
        }

        protected override CatalogRow CreateRow(ItemEntry item, int index, bool isSelected)
        {
            string label = MenuTexts.NameWithQuantity(item);
            return new CatalogRow(index, item.IsEquipped ? $"{label} <-" : label, isSelected);
        }

        protected override ItemDetail CreateDetail(ItemEntry item) =>
            new ItemDetail(item.Name, item.Description, item.BuyPrice, MenuTexts.Effect(item.Effect));
    }
}
