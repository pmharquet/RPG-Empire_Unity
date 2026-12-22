using NUnit.Framework;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI.Common;
using static RpgEmpire.Tests.EditMode.Adapters.TestDefinitions;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    public sealed class ScreenRouterTests
    {
        [Test]
        public void MashingSubmitOnBoard_AcceptsOneQuest_AndWorldStaysPausedUntilClosed()
        {
            var game = new TestGame { Nearby = TestGame.Target(InteractionKind.QuestBoard) };
            Assert.That(game.Flow.WorldAdvances, Is.True);

            game.Press(UiAction.Interact, UiAction.Down, UiAction.Submit, UiAction.Submit, UiAction.Submit);
            Assert.That(game.Flow.WorldAdvances, Is.False);
            Assert.That(game.Session.Quests.GetStatus(3).State, Is.EqualTo(QuestState.Accepted));
            Assert.That(game.Session.Quests.GetStatus(8).State, Is.EqualTo(QuestState.Available));

            game.Press(UiAction.Interact);
            Assert.That(game.Flow.WorldAdvances, Is.True);
            Assert.That(game.Board.IsOpen, Is.False);
        }

        [Test]
        public void Merchant_OpensShop_AndSameKeyClosesIt()
        {
            var game = new TestGame();

            game.TalkTo(Merchant.Id);
            Assert.That(game.Screens.Current, Is.SameAs(game.ShopMenu));
            Assert.That(game.Dialogue.IsOpen, Is.False);
            game.Press(UiAction.Interact);

            Assert.That(game.ShopMenu.IsOpen, Is.False);
            Assert.That(game.Screens.Current, Is.Null);
        }

        [TestCase(UiAction.Journal)]
        [TestCase(UiAction.Interact)]
        public void OpenInventory_KeepsOtherScreensClosed(UiAction action)
        {
            var game = new TestGame { Nearby = TestGame.Target(InteractionKind.QuestBoard) };

            game.Press(UiAction.Inventory, action);

            Assert.That(game.Screens.Current, Is.SameAs(game.InventoryMenu));
            Assert.That(game.QuestLog.IsOpen || game.Board.IsOpen, Is.False);
            game.Press(UiAction.Inventory);
            Assert.That(game.Screens.Current, Is.Null);
        }

        [Test]
        public void Escape_ClosesOpenScreen_BeforeOpeningPause()
        {
            var game = new TestGame();

            game.Press(UiAction.Journal, UiAction.Cancel);
            Assert.That(game.QuestLog.IsOpen, Is.False);
            Assert.That(game.Flow.Phase, Is.EqualTo(GamePhase.Playing));

            game.Press(UiAction.Cancel);
            Assert.That(game.Flow.Phase, Is.EqualTo(GamePhase.Paused));
        }

        [Test]
        public void Pause_StopsWorld_AndKeepsScreensClosed()
        {
            var game = new TestGame();

            game.Press(UiAction.Cancel, UiAction.Inventory, UiAction.Journal);

            Assert.That(game.Flow.WorldAdvances, Is.False);
            Assert.That(game.Screens.Current, Is.Null);
            game.Press(UiAction.Cancel);
            Assert.That(game.Flow.WorldAdvances, Is.True);
        }

        [Test]
        public void Slideshow_IsOpenedFromWorld()
        {
            var game = new TestGame { Nearby = TestGame.Target(InteractionKind.Slideshow) };

            game.Press(UiAction.Interact);

            Assert.That(game.Slideshow.IsOpen, Is.True);
            Assert.That(game.Flow.WorldAdvances, Is.False);
        }
    }
}
