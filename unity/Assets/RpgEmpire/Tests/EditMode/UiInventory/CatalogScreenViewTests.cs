using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using RpgEmpire.Runtime.UI.Shop;
using UnityEditor;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.EditMode.UiInventory
{
    /// <summary>Vraies vues montées sur InventoryScreen.uxml et ShopScreen.uxml.</summary>
    public sealed class CatalogScreenViewTests
    {
        private const string Templates = "Assets/RpgEmpire/Content/UI/";

        /// <summary>Le Java n'affiche pas le solde (CHOIX-16) : aucune capture ne signale qu'il manque.</summary>
        [Test]
        public void OpenInventory_ShowsTheCoins()
        {
            var game = new FakeGame { Coins = 150 };
            VisualElement root = Load("Inventory/InventoryScreen.uxml");
            using var presenter = new InventoryPresenter(new UiScreenStack(), game, game);
            using var view = new CatalogScreenView(root, presenter);

            presenter.Open();

            Assert.That(root.Require<Label>("coins").text, Is.EqualTo("150 pièces"));
        }

        /// <summary>L'écran montre la description que <see cref="ShopPresenter"/> lui donne (SHP-06).</summary>
        [Test]
        public void SelectedArticle_ShowsItsDescription()
        {
            var game = new FakeGame();
            game.ForSale.Add(new ItemEntry("epee-fer", "Épée en fer", "Épée sobre.", ItemCategory.Weapon, 1));
            VisualElement root = Load("Shop/ShopScreen.uxml");
            using var presenter = new ShopPresenter(new UiScreenStack(), game, game, game);
            using var view = new ShopScreenView(root, presenter);

            presenter.Open();
            presenter.SelectItem(0);

            Assert.That(root.Require<Label>("detail-description").text, Is.EqualTo("Épée sobre."));
        }

        private static VisualElement Load(string template) =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Templates + template).CloneTree();
    }
}
