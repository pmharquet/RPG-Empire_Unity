using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>Liste à sélection unique, pilotée au clavier et à la souris.</summary>
    public sealed class SelectableListPresenter<T> : IDisposable
    {
        private readonly ISelectableListView _view;
        private readonly Func<T, ListRowData> _toRow;
        private readonly ListPointerMode _pointerMode;
        private readonly ListSelection _selection;
        private readonly List<T> _items = new List<T>();
        private readonly List<ListRowData> _rows = new List<ListRowData>();

        /// <param name="wraps">Vrai si la sélection passe de la dernière ligne à la première.</param>
        public SelectableListPresenter(
            ISelectableListView view,
            Func<T, ListRowData> toRow,
            ListPointerMode pointerMode = ListPointerMode.HoverSelects,
            bool wraps = true)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _toRow = toRow ?? throw new ArgumentNullException(nameof(toRow));
            _pointerMode = pointerMode;
            _selection = new ListSelection(wraps);
            _view.RowHovered += OnRowHovered;
            _view.RowClicked += OnRowClicked;
        }

        /// <summary>L'indice ou l'élément sélectionné a changé.</summary>
        public event Action? SelectionChanged;

        public event Action<T>? Activated;

        public IReadOnlyList<T> Items => _items;

        /// <summary>-1 si la liste est vide ou entièrement désactivée.</summary>
        public int SelectedIndex => _selection.Index;

        public bool HasSelection => _selection.HasSelection;

        public T? SelectedItem => HasSelection ? _items[SelectedIndex] : default;

        public void Dispose()
        {
            _view.RowHovered -= OnRowHovered;
            _view.RowClicked -= OnRowClicked;
        }

        /// <summary>
        /// Remplace le contenu. L'indice sélectionné est conservé, ou ramené à la ligne active la plus proche.
        /// </summary>
        public void SetItems(IEnumerable<T> items)
        {
            T? previous = SelectedItem;
            var copy = new List<T>(items);
            _items.Clear();
            _items.AddRange(copy);
            Refresh(previous);
        }

        /// <summary>Relit les lignes, après un changement de quantité ou de prix par exemple.</summary>
        public void Refresh() => Refresh(SelectedItem);

        public void Select(int index)
        {
            if (index != SelectedIndex && _selection.TrySelect(index))
            {
                OnSelectionMoved();
            }
        }

        /// <param name="step">+1 pour la ligne suivante, -1 pour la précédente.</param>
        public void Move(int step)
        {
            if (_selection.Move(step))
            {
                OnSelectionMoved();
            }
        }

        public void Activate()
        {
            if (HasSelection)
            {
                Activated?.Invoke(_items[SelectedIndex]);
            }
        }

        /// <summary>Traite haut, bas et valider.</summary>
        /// <returns>Vrai si l'action est consommée.</returns>
        public bool Handle(UiAction action)
        {
            switch (action)
            {
                case UiAction.Up:
                    Move(-1);
                    return true;
                case UiAction.Down:
                    Move(1);
                    return true;
                case UiAction.Submit:
                    Activate();
                    return true;
                default:
                    return false;
            }
        }

        private void Refresh(T? previousItem)
        {
            _rows.Clear();
            foreach (T item in _items)
            {
                _rows.Add(_toRow(item));
            }

            int previousIndex = SelectedIndex;
            _selection.SetRows(_rows.Select(row => row.IsEnabled));
            _selection.SelectNearest(previousIndex);
            _view.Render(_rows, SelectedIndex);
            if (SelectedIndex != previousIndex || !EqualityComparer<T?>.Default.Equals(SelectedItem, previousItem))
            {
                SelectionChanged?.Invoke();
            }
        }

        private void OnSelectionMoved()
        {
            _view.Render(_rows, SelectedIndex);
            SelectionChanged?.Invoke();
        }

        private void OnRowHovered(int index)
        {
            if (_pointerMode == ListPointerMode.HoverSelects)
            {
                Select(index);
            }
        }

        private void OnRowClicked(int index, int clickCount)
        {
            if (!_selection.IsEnabled(index))
            {
                return;
            }

            Select(index);
            if (_pointerMode == ListPointerMode.HoverSelects || clickCount == 2)
            {
                Activate();
            }
        }
    }
}
