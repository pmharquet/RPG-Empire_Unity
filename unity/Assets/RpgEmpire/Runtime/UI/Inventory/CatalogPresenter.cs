using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.UI.Inventory
{
    /// <summary>
    /// Base sans dépendance à Unity des écrans à trois colonnes. La vue relit tout l'état
    /// à chaque <see cref="UiScreen.Changed"/>.
    /// </summary>
    public abstract class CatalogPresenter : UiScreen, IDisposable
    {
        private readonly List<CatalogRow> _rows = new List<CatalogRow>();
        private string? _clickedId;

        protected CatalogPresenter(UiScreenStack screens, IInventoryReader inventory)
            : base(screens)
        {
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            Inventory.Changed += OnInventoryChanged;
        }

        /// <summary>Place du joueur dans la liste affichée.</summary>
        public abstract CatalogBrowser Browser { get; }

        public int Coins => Inventory.Coins;

        /// <summary>Raison du dernier refus, effacée à la navigation suivante.</summary>
        public string Refusal { get; private set; } = string.Empty;

        /// <summary>Lignes de la fenêtre visible.</summary>
        public IReadOnlyList<CatalogRow> Rows => _rows;

        /// <summary>Détail de l'objet sélectionné, ou null.</summary>
        public ItemDetail? Detail { get; private set; }

        protected IInventoryReader Inventory { get; }

        protected abstract IReadOnlyList<ItemEntry> Source { get; }

        public void Open() => OpenOnStack();

        public void SelectCategory(ItemCategory category)
        {
            Navigate(() => Browser.SelectCategory(category));
        }

        public void SelectItem(int index)
        {
            Navigate(() => Browser.SelectItem(index));
        }

        /// <summary>Un premier clic choisit l'objet, chaque double-clic agit sur lui.</summary>
        /// <param name="clickCount">
        /// Rang du clic dans une série rapide. UI Toolkit compte au-delà de 2 : six clics font trois doubles-clics.
        /// </param>
        public void ClickItem(int index, int clickCount)
        {
            string id = Browser.Items[index].Id;
            if (clickCount == 1)
            {
                _clickedId = id;
            }

            // Une pile épuisée laisse sa ligne à l'objet suivant : la fin de la série ne doit pas agir sur lui.
            if (clickCount % 2 == 0 && id == _clickedId && id == Browser.SelectedItem?.Id)
            {
                Activate();
            }
            else
            {
                SelectItem(index);
            }
        }

        public void Scroll(int rows)
        {
            Browser.Scroll(rows);
            ReadBrowser();
            NotifyChanged();
        }

        /// <summary>Applique l'action principale à l'objet sélectionné.</summary>
        public void Activate()
        {
            ItemEntry? item = Browser.SelectedItem;
            if (!IsOpen || item == null)
            {
                return;
            }

            CommandResult result = Execute(item);
            Refusal = result == CommandResult.Success ? string.Empty : DescribeRefusal(result, item);
            Refresh();
            NotifyChanged();
        }

        public void Dispose()
        {
            Inventory.Changed -= OnInventoryChanged;
        }

        /// <summary>Rouvre l'écran là où il a été quitté, comme le Java.</summary>
        protected override void OnOpened()
        {
            Refusal = string.Empty;
            Refresh();
        }

        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.Up:
                    Navigate(() => Browser.Move(-1));
                    return true;
                case UiAction.Down:
                    Navigate(() => Browser.Move(1));
                    return true;
                case UiAction.Left:
                    Navigate(Browser.FocusCategories);
                    return true;
                case UiAction.Right:
                    Navigate(Browser.FocusItems);
                    return true;
                case UiAction.Submit:
                case UiAction.Use:
                    Activate();
                    return true;
                default:
                    return false;
            }
        }

        protected abstract CommandResult Execute(ItemEntry item);

        protected virtual string DescribeRefusal(CommandResult result, ItemEntry item)
        {
            return MenuTexts.Refusal(result);
        }

        protected abstract CatalogRow CreateRow(ItemEntry item, int index, bool isSelected);

        protected abstract ItemDetail CreateDetail(ItemEntry item);

        protected void Navigate(Action move)
        {
            move();
            Refusal = string.Empty;
            ReadBrowser();
            NotifyChanged();
        }

        private void Refresh()
        {
            Browser.SetSource(Source);
            ReadBrowser();
        }

        private void OnInventoryChanged()
        {
            if (IsOpen)
            {
                Refresh();
                NotifyChanged();
            }
        }

        private void ReadBrowser()
        {
            ItemEntry? selected = Browser.SelectedItem;
            int end = Math.Min(Browser.ScrollOffset + Browser.VisibleRows, Browser.Items.Count);

            _rows.Clear();
            for (int i = Browser.ScrollOffset; i < end; i++)
            {
                _rows.Add(CreateRow(Browser.Items[i], i, selected != null && i == Browser.SelectedIndex));
            }

            Detail = selected == null ? null : CreateDetail(selected);
        }
    }
}
