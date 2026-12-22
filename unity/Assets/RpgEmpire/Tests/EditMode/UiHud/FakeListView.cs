using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    internal sealed class FakeListView : ISelectableListView
    {
        public event Action<int>? RowHovered;

        public event Action<int, int>? RowClicked;

        public List<ListRowData> Rows { get; private set; } = new List<ListRowData>();

        public int SelectedIndex { get; private set; } = -1;

        public void Render(IReadOnlyList<ListRowData> rows, int selectedIndex)
        {
            Rows = rows.ToList();
            SelectedIndex = selectedIndex;
        }

        public void Hover(int index) => RowHovered?.Invoke(index);

        public void Click(int index, int clickCount = 1) => RowClicked?.Invoke(index, clickCount);
    }
}
