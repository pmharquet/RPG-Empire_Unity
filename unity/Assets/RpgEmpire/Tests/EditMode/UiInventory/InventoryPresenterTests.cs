using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Tests.EditMode.UiInventory
{
    public sealed class InventoryPresenterTests
    {
        private FakeGame _game = null!;
        private InventoryPresenter _presenter = null!;

        [SetUp]
        public void SetUp()
        {
            _game = new FakeGame { Coins = 150 };
            _presenter = new InventoryPresenter(new UiScreenStack(), _game, _game);
        }

        [TearDown]
        public void TearDown() => _presenter.Dispose();

        [Test]
        public void Categories_AreTheSixOriginalOnes()
        {
            string[] names = Enumerable.Range(0, CatalogBrowser.CategoryCount)
                .Select(i => MenuTexts.Category((ItemCategory)i))
                .ToArray();

            Assert.AreEqual(
                new[] { "Armes", "Tenue", "Consommable", "Outil", "Objet de quête", "Divers" }, names);
        }

        [Test]
        public void Categories_WrapInBothDirections()
        {
            _presenter.Open();

            Press(UiAction.Up);
            Assert.AreEqual(ItemCategory.Misc, _presenter.Browser.Category);

            Press(UiAction.Down);
            Assert.AreEqual(ItemCategory.Weapon, _presenter.Browser.Category);
        }

        [Test]
        public void Items_StopAtBothEnds()
        {
            _game.AddWeapons(_game.Owned, 2);
            _presenter.Open();

            Press(UiAction.Right, UiAction.Up);
            Assert.AreEqual(0, _presenter.Browser.SelectedIndex);

            Press(UiAction.Down, UiAction.Down, UiAction.Down);
            Assert.AreEqual(1, _presenter.Browser.SelectedIndex);
        }

        [Test]
        public void Left_ReturnsToCategories()
        {
            _game.AddWeapons(_game.Owned, 2);
            _presenter.Open();

            Press(UiAction.Right, UiAction.Down, UiAction.Left);

            Assert.AreEqual(BrowserFocus.Categories, _presenter.Browser.Focus);
            Assert.IsNull(_presenter.Detail);
        }

        [Test]
        public void List_ScrollsAfterElevenRows()
        {
            _game.AddWeapons(_game.Owned, 14);
            _presenter.Open();
            Press(UiAction.Right);
            Assert.AreEqual(11, _presenter.Rows.Count);

            Press(Enumerable.Repeat(UiAction.Down, 11).ToArray());
            Assert.AreEqual(1, _presenter.Browser.ScrollOffset);
            Assert.IsTrue(_presenter.Rows[10].IsSelected);

            Press(Enumerable.Repeat(UiAction.Up, 11).ToArray());
            Assert.AreEqual(0, _presenter.Browser.ScrollOffset);
        }

        [Test]
        public void Wheel_ScrollsWithinBoundsWithoutMovingSelection()
        {
            _game.AddWeapons(_game.Owned, 14);
            _presenter.Open();
            Press(UiAction.Right);

            _presenter.Scroll(50);
            Assert.AreEqual(3, _presenter.Browser.ScrollOffset);
            Assert.AreEqual(0, _presenter.Browser.SelectedIndex);

            Press(UiAction.Down);
            Assert.AreEqual(1, _presenter.Browser.ScrollOffset, "la sélection redevient visible");
        }

        [Test]
        public void EmptyCategory_CannotBeEntered()
        {
            _presenter.Open();

            Press(UiAction.Right, UiAction.Down, UiAction.Up, UiAction.Right, UiAction.Submit);

            Assert.AreEqual(BrowserFocus.Categories, _presenter.Browser.Focus);
            Assert.IsEmpty(_presenter.Rows);
            Assert.IsEmpty(_game.Calls);
        }

        [Test]
        public void Row_ShowsQuantityAndEquippedState()
        {
            _game.Owned.Add(FakeGame.Item("Lance", ItemCategory.Weapon, 7, 30, isEquipped: true));
            _game.Owned.Add(FakeGame.Item("Épée", ItemCategory.Weapon));
            _presenter.Open();

            Assert.AreEqual("Lance (x7) <-", _presenter.Rows[0].Label);
            Assert.AreEqual("Épée (x1)", _presenter.Rows[1].Label);
        }

        [Test]
        public void Activate_TogglesEquipment()
        {
            _game.Owned.Add(FakeGame.Item("Lance", ItemCategory.Weapon));
            _presenter.Open();

            Press(UiAction.Right, UiAction.Submit, UiAction.Submit);

            Assert.AreEqual(new[] { "equip Lance", "unequip Lance" }, _game.Calls);
        }

        [Test]
        public void Space_ActivatesLikeEnter()
        {
            _game.Owned.Add(FakeGame.Item("Lance", ItemCategory.Weapon));
            _presenter.Open();

            Press(UiAction.Right, UiAction.Use);

            Assert.AreEqual(new[] { "equip Lance" }, _game.Calls);
        }

        [Test]
        public void ConsumingLastUnit_SelectsNeighbour()
        {
            _game.Owned.Add(FakeGame.Item("Boeuf", ItemCategory.Consumable, 3));
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable, 1));
            _presenter.Open();
            _presenter.SelectCategory(ItemCategory.Consumable);
            _presenter.SelectItem(1);

            Press(UiAction.Submit);

            Assert.AreEqual(1, _presenter.Rows.Count);
            Assert.AreEqual("Boeuf", _presenter.Detail!.Name);
        }

        [Test]
        public void ConsumingFirstItem_ShowsTheOneTakingItsPlace()
        {
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable, 1));
            _game.Owned.Add(FakeGame.Item("Boeuf", ItemCategory.Consumable, 3));
            _presenter.Open();
            _presenter.SelectCategory(ItemCategory.Consumable);
            _presenter.SelectItem(0);
            string? shown = null;
            _presenter.Changed += () => shown = _presenter.Detail?.Name;

            Press(UiAction.Submit);

            Assert.AreEqual(0, _presenter.Browser.SelectedIndex);
            Assert.AreEqual("Boeuf", shown);
        }

        [Test]
        public void ConsumingOnlyItem_ReturnsToCategories()
        {
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable, 1, 25));
            _presenter.Open();
            _presenter.SelectCategory(ItemCategory.Consumable);

            Press(UiAction.Right, UiAction.Submit);

            Assert.AreEqual(BrowserFocus.Categories, _presenter.Browser.Focus);
            Assert.IsEmpty(_presenter.Rows);
            Assert.IsEmpty(_presenter.Refusal);
        }

        [Test]
        public void Refusal_IsShownThenClearedByNavigation()
        {
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable, 2));
            _game.NextResult = CommandResult.HealthFull;
            _presenter.Open();
            _presenter.SelectCategory(ItemCategory.Consumable);

            Press(UiAction.Right, UiAction.Submit);
            Assert.AreEqual("Les PV sont déjà au maximum.", _presenter.Refusal);

            Press(UiAction.Down);
            Assert.IsEmpty(_presenter.Refusal);
        }

        [Test]
        public void UnusableItem_IsRefusedWithoutCallingTheDomain()
        {
            _game.Owned.Add(FakeGame.Item("Hache", ItemCategory.Tool));
            _presenter.Open();
            _presenter.SelectCategory(ItemCategory.Tool);

            Press(UiAction.Right, UiAction.Submit);

            Assert.AreEqual("Cet objet ne s'utilise pas ici.", _presenter.Refusal);
            Assert.IsEmpty(_game.Calls);
        }

        [Test]
        public void ExternalChange_KeepsSelectionOnTheSameItem()
        {
            _game.AddWeapons(_game.Owned, 3);
            _presenter.Open();
            _presenter.SelectItem(2);

            _game.Owned.RemoveAt(0);
            _game.RaiseChanged();

            Assert.AreEqual("arme-2", _presenter.Detail!.Name);
            Assert.AreEqual(1, _presenter.Browser.SelectedIndex);
        }

        [Test]
        public void Reopening_KeepsThePlace()
        {
            _game.AddWeapons(_game.Owned, 14);
            _presenter.Open();
            Press(UiAction.Right);
            Press(Enumerable.Repeat(UiAction.Down, 12).ToArray());

            Reopen();

            Assert.AreEqual("arme-12", _presenter.Detail!.Name);
            Assert.AreEqual(2, _presenter.Browser.ScrollOffset);
        }

        [Test]
        public void Reopening_KeepsTheCategoryWithoutEnteringIt()
        {
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable));
            _presenter.Open();
            Press(UiAction.Down, UiAction.Down);

            Reopen();

            Assert.AreEqual(ItemCategory.Consumable, _presenter.Browser.Category);
            Assert.AreEqual(BrowserFocus.Categories, _presenter.Browser.Focus);
        }

        [TestCase(0, "arme-2", 1)]
        [TestCase(1, "arme-2", 1)]
        [TestCase(2, "arme-1", 1)]
        public void Reopening_FollowsTheItem_OrTakesItsNeighbour(int removed, string expected, int index)
        {
            _game.AddWeapons(_game.Owned, 3);
            _presenter.Open();
            _presenter.SelectItem(removed == 1 ? 1 : 2);

            _presenter.Close();
            _game.Owned.RemoveAt(removed);
            _presenter.Open();

            Assert.AreEqual(expected, _presenter.Detail!.Name);
            Assert.AreEqual(index, _presenter.Browser.SelectedIndex);
        }

        [Test]
        public void Reopening_OnACategoryEmptiedMeanwhile_ReturnsToCategories()
        {
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable));
            _presenter.Open();
            _presenter.SelectCategory(ItemCategory.Consumable);
            _presenter.SelectItem(0);

            _presenter.Close();
            _game.Owned.Clear();
            _presenter.Open();

            Assert.AreEqual(ItemCategory.Consumable, _presenter.Browser.Category);
            Assert.AreEqual(BrowserFocus.Categories, _presenter.Browser.Focus);
            Assert.IsNull(_presenter.Detail);
        }

        [TestCase(ItemEffectKind.DamageBonus, 5, "+5 dégâts")]
        [TestCase(ItemEffectKind.DamageBonus, 0, "Dégâts de base")]
        [TestCase(ItemEffectKind.Heal, 50, "Rend 50 PV")]
        [TestCase(ItemEffectKind.FrontalBlockPercent, 75, "Bloque 75 % des dégâts de face")]
        [TestCase(ItemEffectKind.DamageReductionPercent, 20, "-20 % de dégâts subis")]
        [TestCase(ItemEffectKind.None, 0, "")]
        public void Detail_ShowsTheEffectInPlainText(ItemEffectKind kind, int amount, string expected)
        {
            _game.Owned.Add(FakeGame.Item("Lance", ItemCategory.Weapon, 1, 30, new ItemEffect(kind, amount)));
            _presenter.Open();
            _presenter.SelectItem(0);

            Assert.AreEqual(expected, _presenter.Detail!.Effect);
            Assert.AreEqual(30, _presenter.Detail!.Value);
        }

        private void Reopen()
        {
            _presenter.Close();
            _presenter.Open();
        }

        private void Press(params UiAction[] keys)
        {
            foreach (UiAction key in keys)
            {
                _presenter.Handle(key);
            }
        }
    }
}
