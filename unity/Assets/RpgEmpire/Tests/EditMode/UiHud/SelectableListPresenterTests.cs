using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    public class SelectableListPresenterTests
    {
        private FakeListView _view = null!;
        private List<string> _activated = null!;

        [SetUp]
        public void SetUp()
        {
            _view = new FakeListView();
            _activated = new List<string>();
        }

        // Une minuscule initiale désigne une ligne désactivée.
        private SelectableListPresenter<string> Create(
            ListPointerMode mode, bool wraps, params string[] items)
        {
            var presenter = new SelectableListPresenter<string>(
                _view, item => new ListRowData(item, isEnabled: char.IsUpper(item[0])), mode, wraps);
            presenter.Activated += _activated.Add;
            presenter.SetItems(items);
            return presenter;
        }

        private SelectableListPresenter<string> CreateMenu(params string[] items) =>
            Create(ListPointerMode.HoverSelects, true, items);

        [Test]
        public void FirstEnabledRowIsSelected()
        {
            SelectableListPresenter<string> list = CreateMenu("a", "B", "C");

            Assert.That(list.SelectedItem, Is.EqualTo("B"));
            Assert.That(_view.SelectedIndex, Is.EqualTo(1));
            Assert.That(_view.Rows.Select(row => row.Label), Is.EqualTo(new[] { "a", "B", "C" }));
        }

        [TestCase(UiAction.Down, "C")]
        [TestCase(UiAction.Up, "D")]
        public void MovingSkipsDisabledRowsAndWraps(UiAction action, string expected)
        {
            SelectableListPresenter<string> list = CreateMenu("A", "b", "C", "D");

            Assert.That(list.Handle(action), Is.True);

            Assert.That(list.SelectedItem, Is.EqualTo(expected));
        }

        [Test]
        public void MovingStopsAtTheEndsWithoutWrapping()
        {
            SelectableListPresenter<string> list = Create(ListPointerMode.ClickSelects, false, "A", "B", "c");

            list.Handle(UiAction.Up);
            Assert.That(list.SelectedItem, Is.EqualTo("A"));

            list.Handle(UiAction.Down);
            list.Handle(UiAction.Down);
            Assert.That(list.SelectedItem, Is.EqualTo("B"));
        }

        [Test]
        public void ItemReplacedAtTheSameIndex_RaisesSelectionChanged()
        {
            SelectableListPresenter<string> list = CreateMenu("Potion", "Bœuf");
            var shown = new List<string?>();
            list.SelectionChanged += () => shown.Add(list.SelectedItem);

            list.SetItems(new[] { "Bœuf" });
            list.SetItems(new[] { "Bœuf" });
            list.Refresh();

            Assert.That(shown, Is.EqualTo(new[] { "Bœuf" }));
        }

        [Test]
        public void SubmitActivatesTheSelection()
        {
            SelectableListPresenter<string> list = CreateMenu("A", "B");

            list.Handle(UiAction.Down);
            list.Handle(UiAction.Submit);

            Assert.That(_activated, Is.EqualTo(new[] { "B" }));
        }

        [Test]
        public void OtherActionsAreLeftToTheScreen()
        {
            Assert.That(CreateMenu("A").Handle(UiAction.Cancel), Is.False);
        }

        [Test]
        public void InMenusHoverSelectsAndClickActivates()
        {
            SelectableListPresenter<string> list = CreateMenu("A", "B", "c");

            _view.Hover(1);
            Assert.That(list.SelectedItem, Is.EqualTo("B"));

            _view.Hover(2);
            _view.Click(2);
            Assert.That(list.SelectedItem, Is.EqualTo("B"));
            Assert.That(_activated, Is.Empty);

            _view.Click(0);
            Assert.That(_activated, Is.EqualTo(new[] { "A" }));
        }

        [Test]
        public void InCatalogsClickSelectsAndDoubleClickActivates()
        {
            SelectableListPresenter<string> list = Create(ListPointerMode.ClickSelects, false, "A", "B");

            _view.Hover(1);
            Assert.That(list.SelectedItem, Is.EqualTo("A"));

            _view.Click(1);
            Assert.That(list.SelectedItem, Is.EqualTo("B"));
            Assert.That(_activated, Is.Empty);

            _view.Click(1, 2);
            Assert.That(_activated, Is.EqualTo(new[] { "B" }));
        }

        [Test]
        public void SelectionFallsBackWhenTheListShrinks()
        {
            SelectableListPresenter<string> list = CreateMenu("A", "B", "C");
            list.Select(2);

            list.SetItems(new[] { "A", "B" });
            Assert.That(list.SelectedItem, Is.EqualTo("B"));

            list.SetItems(new string[0]);
            Assert.That(list.HasSelection, Is.False);
            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));

            list.Handle(UiAction.Down);
            list.Handle(UiAction.Submit);
            Assert.That(_activated, Is.Empty);
        }

        [Test]
        public void SelectionChangedIsRaisedOnlyOnRealChanges()
        {
            SelectableListPresenter<string> list = CreateMenu("A", "B");
            int changes = 0;
            list.SelectionChanged += () => changes++;

            list.Select(0);
            list.Refresh();
            Assert.That(changes, Is.Zero);

            list.Select(1);
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void DisposedPresenterIgnoresThePointer()
        {
            SelectableListPresenter<string> list = CreateMenu("A", "B");
            list.Dispose();

            _view.Click(1);

            Assert.That(list.SelectedIndex, Is.Zero);
            Assert.That(_activated, Is.Empty);
        }
    }
}
