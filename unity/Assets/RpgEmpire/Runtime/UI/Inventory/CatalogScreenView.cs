using System.Collections.Generic;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Inventory
{
    /// <summary>Vue à trois colonnes : catégories, objets, détail.</summary>
    public class CatalogScreenView : UiScreenView
    {
        private const int DetailWidth = 280;

        private readonly CatalogPresenter _presenter;
        private readonly Label _coins;
        private readonly VisualElement _detail;
        private readonly Label _detailName;
        private readonly Label _detailDescription;
        private readonly Label _detailValue;
        private readonly Label _effect;
        private readonly Label _refusal;
        private readonly SelectableListView _categories;
        private readonly SelectableListView _items;
        private readonly List<ListRowData> _rows = new List<ListRowData>();

        public CatalogScreenView(VisualElement root, CatalogPresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _coins = Root.Require<Label>("coins");
            _detail = Root.Require<VisualElement>("detail");
            _detailName = Root.Require<Label>("detail-name");
            _detailDescription = Root.Require<Label>("detail-description");
            _detailValue = Root.Require<Label>("detail-value");
            _effect = Root.Require<Label>("effect");
            _refusal = Root.Require<Label>("refusal");
            CloseOnClickOutside();

            _categories = new SelectableListView(Root.Require<VisualElement>("categories"));
            _categories.RowClicked += (index, _) => presenter.SelectCategory((ItemCategory)index);

            var items = Root.Require<VisualElement>("items");
            _items = new SelectableListView(items);
            _items.RowClicked += OnItemClicked;
            items.RegisterCallback<WheelEvent>(OnWheel);
        }

        protected override void Render()
        {
            _coins.text = MenuTexts.Coins(_presenter.Coins);
            RenderCategories();
            RenderItems();
            RenderDetail(_presenter.Detail);
        }

        // Un premier clic choisit l'objet, un double-clic sur l'objet déjà choisi agit.
        private void OnItemClicked(int row, int clickCount)
        {
            _presenter.ClickItem(_presenter.Rows[row].Index, clickCount);
        }

        private void OnWheel(WheelEvent evt)
        {
            if (evt.delta.y != 0f)
            {
                _presenter.Scroll(evt.delta.y > 0f ? 1 : -1);
            }

            evt.StopPropagation();
        }

        private void RenderCategories()
        {
            int current = (int)_presenter.Browser.Category;
            _rows.Clear();
            for (int i = 0; i < CatalogBrowser.CategoryCount; i++)
            {
                _rows.Add(new ListRowData(WindowText.Mark(MenuTexts.Category((ItemCategory)i), i == current)));
            }

            _categories.Render(_rows, current);
        }

        private void RenderItems()
        {
            int selected = ListSelection.None;
            _rows.Clear();
            foreach (CatalogRow row in _presenter.Rows)
            {
                if (row.IsSelected)
                {
                    selected = _rows.Count;
                }

                _rows.Add(new ListRowData(WindowText.Mark(row.Label, row.IsSelected)));
            }

            _items.Render(_rows, selected);
        }

        private void RenderDetail(ItemDetail? detail)
        {
            _detail.SetHidden(detail == null);
            if (detail == null)
            {
                return;
            }

            _detailName.text = $"Nom : {detail.Name}";

            // Sur une seule ligne, comme dans le Java : la valeur garde sa place.
            _detailDescription.text = detail.Description;
            _detailValue.text = $"Valeur : {detail.Value}";
            _detailValue.SetHidden(detail.Value <= 0);
            _effect.text = WindowText.Wrap(detail.Effect, DetailWidth);
            _effect.SetHidden(detail.Effect.Length == 0);
            _refusal.text = WindowText.Wrap(_presenter.Refusal, DetailWidth);
        }
    }
}
