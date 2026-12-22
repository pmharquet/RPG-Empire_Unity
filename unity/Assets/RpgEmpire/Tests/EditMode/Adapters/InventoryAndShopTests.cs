using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using static RpgEmpire.Tests.EditMode.Adapters.TestDefinitions;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    public sealed class InventoryAndShopTests
    {
        [Test]
        public void SwordBoughtAtMerchant_IsPaid_Equipped_ThenSoldAtHalfPrice()
        {
            var game = new TestGame();

            game.TalkTo(Merchant.Id);
            game.Press(UiAction.Right, UiAction.Use);
            Assert.That(game.ShopMenu.Coins, Is.EqualTo(105));
            game.Press(UiAction.Interact);
            Assert.That(game.Screens.Current, Is.Null);

            game.Press(UiAction.Inventory, UiAction.Right, UiAction.Use);
            Assert.That(Entry(game, Sword).IsEquipped, Is.True);
            Assert.That(game.Session.Combat.Modifiers.OneHandedBonus, Is.EqualTo(5));

            Assert.That(game.Shop.Sell(Sword), Is.EqualTo(CommandResult.Success));
            Assert.That(game.Items.Coins, Is.EqualTo(127));
            Assert.That(game.Items.Items.Any(item => item.Id == Sword), Is.False);
            Assert.That(game.Session.Combat.Modifiers.OneHandedBonus, Is.Zero);
        }

        /// <summary>L'onglet Vente lit la même liste.</summary>
        [Test]
        public void NewItem_IsListedLast()
        {
            var game = new TestGame();

            game.Session.Inventory.Add(GoblinSkin, 1);

            Assert.That(
                game.Items.Items.Select(item => item.Id),
                Is.EqualTo(new[] { ItemIds.AstralCoin, Potion, GoblinSkin }));
        }

        [Test]
        public void Refusals_AreTranslated()
        {
            var game = new TestGame();
            game.Session.Inventory.TryRemove(ItemIds.AstralCoin, 140);

            Assert.That(game.Shop.Buy(Sword), Is.EqualTo(CommandResult.NotEnoughCoins));
            Assert.That(game.Shop.Buy(Armor), Is.EqualTo(CommandResult.Refused));
            Assert.That(game.Shop.Sell(Sword), Is.EqualTo(CommandResult.NotOwned));
            Assert.That(game.Shop.Sell(ItemIds.AstralCoin), Is.EqualTo(CommandResult.NotSellable));
            Assert.That(game.Items.Equip(Sword), Is.EqualTo(CommandResult.NotOwned));
            Assert.That(game.Items.Equip(ItemIds.AstralCoin), Is.EqualTo(CommandResult.NotUsable));
            Assert.That(game.Items.Unequip(Sword), Is.EqualTo(CommandResult.Refused));
            Assert.That(game.Items.Consume(ItemIds.AstralCoin), Is.EqualTo(CommandResult.NotUsable));
        }

        [Test]
        public void Potion_IsKeptAtFullHealth_AndHealsOtherwise()
        {
            var game = new TestGame();

            Assert.That(game.Items.Consume(Potion), Is.EqualTo(CommandResult.HealthFull));
            Assert.That(game.Session.Inventory.Count(Potion), Is.EqualTo(1));

            game.Session.Health.TakeDamage(70);
            Assert.That(game.Items.Consume(Potion), Is.EqualTo(CommandResult.Success));
            Assert.That(game.Session.Health.Current, Is.EqualTo(80));
            Assert.That(game.Session.Inventory.Count(Potion), Is.Zero);
        }

        [Test]
        public void Potion_IsRefusedOnceDead()
        {
            var game = new TestGame();
            game.Session.Health.TakeDamage(100);

            Assert.That(game.Items.Consume(Potion), Is.EqualTo(CommandResult.Refused));
            Assert.That(game.Session.Inventory.Count(Potion), Is.EqualTo(1));
        }

        [TestCase(Sword, ItemEffectKind.DamageBonus, 5)]
        [TestCase(Shield, ItemEffectKind.FrontalBlockPercent, 90)]
        [TestCase(Armor, ItemEffectKind.DamageReductionPercent, 20)]
        [TestCase(Potion, ItemEffectKind.Heal, 50)]
        [TestCase(Pickaxe, ItemEffectKind.None, 0)]
        public void Effect_MatchesDomainRules(string itemId, ItemEffectKind kind, int amount)
        {
            var game = new TestGame();
            game.Session.Inventory.Add(itemId, 1);

            var effect = Entry(game, itemId).Effect;

            Assert.That(effect.Kind, Is.EqualTo(kind));
            Assert.That(effect.Amount, Is.EqualTo(amount));
        }

        private static ItemEntry Entry(TestGame game, string itemId) =>
            game.Items.Items.Single(item => item.Id == itemId);
    }
}
