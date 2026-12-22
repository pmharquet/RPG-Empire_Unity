using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Liste posée sur un élément de l'UXML, défilante si c'est un <see cref="ScrollView"/>. Rien n'y prend le
    /// focus : le clavier passe par <see cref="UiAction"/>, sinon UI Toolkit déplacerait aussi la sélection.
    /// </summary>
    public sealed class SelectableListView : ISelectableListView
    {
        private const string SelectedClass = "rpg-list__row--selected";
        private const string DisabledClass = "rpg-list__row--disabled";

        private readonly VisualElement _container;
        private readonly ScrollView? _scrollView;
        private readonly List<Row> _rows = new List<Row>();
        private int _selectedIndex = -1;

        public SelectableListView(VisualElement container)
        {
            _container = container ?? throw new ArgumentNullException(nameof(container));
            _container.AddToClassList("rpg-list");
            _scrollView = container as ScrollView;
            if (_scrollView == null)
            {
                return;
            }

            _scrollView.focusable = false;
            _scrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _scrollView.verticalScroller.Query().ForEach(element => element.focusable = false);
        }

        public event Action<int>? RowHovered;

        public event Action<int, int>? RowClicked;

        public void Render(IReadOnlyList<ListRowData> rows, int selectedIndex)
        {
            while (_rows.Count < rows.Count)
            {
                AddRow();
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                bool isUsed = i < rows.Count;
                _rows[i].SetVisible(isUsed);
                if (isUsed)
                {
                    _rows[i].Bind(rows[i], i == selectedIndex);
                }
            }

            if (selectedIndex != _selectedIndex)
            {
                _selectedIndex = selectedIndex;
                _scrollView?.schedule.Execute(ScrollToSelection);
            }
        }

        private void AddRow()
        {
            int index = _rows.Count;
            var row = new Row();

            // PointerEnter partirait aussi quand la liste défile sous un pointeur immobile.
            row.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (evt.deltaPosition.sqrMagnitude > 0f)
                {
                    RowHovered?.Invoke(index);
                }
            });
            row.RegisterCallback<ClickEvent>(evt => RowClicked?.Invoke(index, evt.clickCount));
            _rows.Add(row);
            _container.Add(row);
        }

        private void ScrollToSelection()
        {
            if (_scrollView == null || _selectedIndex < 0 || _selectedIndex >= _rows.Count)
            {
                return;
            }

            Row row = _rows[_selectedIndex];
            if (row.panel != null && row.layout.height > 0f)
            {
                _scrollView.ScrollTo(row);
            }
        }

        private sealed class Row : VisualElement
        {
            private readonly Label _label = CreateLabel("rpg-list__label");
            private readonly Label _detail = CreateLabel("rpg-list__detail");

            public Row()
            {
                AddToClassList("rpg-list__row");
                Add(_label);
                Add(_detail);
            }

            public void SetVisible(bool isVisible) => this.SetHidden(!isVisible);

            public void Bind(ListRowData data, bool isSelected)
            {
                _label.text = data.Label;
                _detail.text = data.Detail;
                EnableInClassList(SelectedClass, isSelected);
                EnableInClassList(DisabledClass, !data.IsEnabled);
            }

            private static Label CreateLabel(string className)
            {
                var label = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                label.AddToClassList(className);
                return label;
            }
        }
    }
}
