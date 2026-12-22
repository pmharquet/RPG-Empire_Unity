using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Options
{
    /// <summary>Lignes « libellé, flèche, valeur, flèche ». Les flèches ne servent qu'à la souris.</summary>
    public sealed class OptionsView : UiScreenView
    {
        private const string SelectedClass = "rpg-list__row--selected";

        private readonly OptionsPresenter _presenter;
        private readonly VisualElement _container;
        private readonly Label _message;
        private readonly List<Row> _rows = new List<Row>();

        public OptionsView(VisualElement root, OptionsPresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _container = Root.Require<VisualElement>("options-rows");
            _message = Root.Require<Label>("options-message");
        }

        protected override void Render()
        {
            IReadOnlyList<ListRowData> rows = _presenter.Rows;
            while (_rows.Count < rows.Count)
            {
                AddRow();
            }

            for (int i = 0; i < rows.Count; i++)
            {
                _rows[i].Bind(rows[i]);
                _rows[i].EnableInClassList(SelectedClass, i == _presenter.SelectedIndex);
            }

            _message.text = _presenter.Message;
        }

        private void AddRow()
        {
            int index = _rows.Count;
            var row = new Row(direction => _presenter.Step(index, direction));
            row.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (evt.deltaPosition.sqrMagnitude > 0f)
                {
                    _presenter.Hover(index);
                }
            });
            row.RegisterCallback<ClickEvent>(_ => _presenter.Click(index));
            _rows.Add(row);
            _container.Add(row);
        }

        private sealed class Row : VisualElement
        {
            private readonly Label _label = new Label { pickingMode = PickingMode.Ignore };
            private readonly Label _value = new Label { pickingMode = PickingMode.Ignore };
            private readonly VisualElement _previous;
            private readonly VisualElement _next;

            public Row(Action<int> step)
            {
                _label.AddToClassList("rpg-list__label");
                _value.AddToClassList("rpg-options__value");
                _previous = CreateArrow("<", () => step(-1));
                _next = CreateArrow(">", () => step(1));

                AddToClassList("rpg-list__row");
                Add(_label);
                Add(_previous);
                Add(_value);
                Add(_next);
            }

            public void Bind(ListRowData data)
            {
                _label.text = data.Label;
                _value.text = data.Detail;
                bool isAdjustable = data.Detail.Length > 0;
                _previous.SetHidden(!isAdjustable);
                _next.SetHidden(!isAdjustable);
            }

            private static VisualElement CreateArrow(string text, Action clicked)
            {
                var arrow = new Label(text) { enableRichText = false };
                arrow.AddToClassList("rpg-button");
                arrow.AddToClassList("rpg-options__arrow");
                arrow.RegisterCallback<ClickEvent>(evt =>
                {
                    // Sinon la ligne serait aussi activée, et un choix à deux valeurs basculerait deux fois.
                    evt.StopPropagation();
                    clicked();
                });
                return arrow;
            }
        }
    }
}
