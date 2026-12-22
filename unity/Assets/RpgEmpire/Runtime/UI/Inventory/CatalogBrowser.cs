using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.UI.Inventory
{
    public enum BrowserFocus
    {
        Categories,
        Items
    }

    /// <summary>
    /// Navigation catégories / objets avec fenêtre de défilement : catégories en boucle,
    /// objets sans boucle (INV-03).
    /// </summary>
    public sealed class CatalogBrowser
    {
        public static readonly int CategoryCount = Enum.GetValues(typeof(ItemCategory)).Length;

        private readonly List<ItemEntry> _items = new List<ItemEntry>();
        private IReadOnlyList<ItemEntry> _source = Array.Empty<ItemEntry>();

        public CatalogBrowser(int visibleRows)
        {
            if (visibleRows <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(visibleRows));
            }

            VisibleRows = visibleRows;
        }

        public int VisibleRows { get; }

        public BrowserFocus Focus { get; private set; }

        public ItemCategory Category { get; private set; }

        /// <summary>Objets de la catégorie courante, quantités nulles exclues (INV-08).</summary>
        public IReadOnlyList<ItemEntry> Items => _items;

        public int SelectedIndex { get; private set; }

        public int ScrollOffset { get; private set; }

        /// <summary>Objet sélectionné, ou null tant que la liste n'a pas le focus.</summary>
        public ItemEntry? SelectedItem => Focus == BrowserFocus.Items ? _items[SelectedIndex] : null;

        private int MaxScrollOffset => Math.Max(0, _items.Count - VisibleRows);

        /// <summary>
        /// Remplace les données en gardant l'objet sélectionné ; s'il a disparu, son voisin
        /// prend sa place, et une liste vidée rend le focus aux catégories.
        /// </summary>
        public void SetSource(IReadOnlyList<ItemEntry> source)
        {
            string? selectedId = SelectedItem?.Id;
            _source = source ?? Array.Empty<ItemEntry>();
            FilterItems();

            if (selectedId == null)
            {
                ScrollOffset = Math.Min(ScrollOffset, MaxScrollOffset);
                return;
            }

            if (_items.Count == 0)
            {
                FocusCategories();
                return;
            }

            int index = _items.FindIndex(item => item.Id == selectedId);
            SelectedIndex = index >= 0 ? index : Math.Min(SelectedIndex, _items.Count - 1);
            RevealSelection();
        }

        public void Move(int step)
        {
            if (Focus == BrowserFocus.Categories)
            {
                int index = ((int)Category + step) % CategoryCount;
                SelectCategory((ItemCategory)((index + CategoryCount) % CategoryCount));
                return;
            }

            SelectedIndex = Math.Max(0, Math.Min(SelectedIndex + step, _items.Count - 1));
            RevealSelection();
        }

        public void SelectCategory(ItemCategory category)
        {
            Category = category;
            FilterItems();
            FocusCategories();
        }

        public void FocusCategories()
        {
            Focus = BrowserFocus.Categories;
            SelectedIndex = 0;
            ScrollOffset = 0;
        }

        /// <summary>Entre dans la liste, sauf si elle est vide.</summary>
        public void FocusItems()
        {
            if (Focus == BrowserFocus.Categories)
            {
                SelectItem(0);
            }
        }

        public void SelectItem(int index)
        {
            if (index < 0 || index >= _items.Count)
            {
                return;
            }

            Focus = BrowserFocus.Items;
            SelectedIndex = index;
            RevealSelection();
        }

        /// <summary>Défile sans changer la sélection (molette).</summary>
        public void Scroll(int rows)
        {
            ScrollOffset = Math.Max(0, Math.Min(ScrollOffset + rows, MaxScrollOffset));
        }

        private void FilterItems()
        {
            _items.Clear();
            foreach (ItemEntry item in _source)
            {
                if (item.Category == Category && item.Quantity > 0)
                {
                    _items.Add(item);
                }
            }
        }

        private void RevealSelection()
        {
            int lowest = Math.Max(0, SelectedIndex - VisibleRows + 1);
            int offset = Math.Max(lowest, Math.Min(ScrollOffset, SelectedIndex));
            ScrollOffset = Math.Min(offset, MaxScrollOffset);
        }
    }
}
