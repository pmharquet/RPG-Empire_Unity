using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests;
using static RpgEmpire.Tests.EditMode.Adapters.TestDefinitions;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    public sealed class QuestJourneyTests
    {
        [Test]
        public void DukeQuest_FromOfferToReward()
        {
            var game = new TestGame();

            game.TalkTo(Duke.Id);
            Assert.That(game.Dialogue.Speaker, Is.EqualTo("Duc_Michel"));
            game.Press(UiAction.Accept);
            Assert.That(StateOf(game, 1), Is.EqualTo(QuestState.Available), "accepter avant la question");
            game.Press(UiAction.Submit, UiAction.Accept);
            Assert.That(StateOf(game, 1), Is.EqualTo(QuestState.Accepted));

            game.Session.Inventory.Add(GoblinSkin, 3);
            game.Press(UiAction.Journal);
            Assert.That(QuestTexts.Progress(game.QuestLog.Quests.Single()), Is.EqualTo("3/10"));
            game.Press(UiAction.Journal);
            game.TalkTo(Duke.Id);
            Assert.That(game.Dialogue.VisibleText, Is.EqualTo("Dix peaux."));
            game.Press(UiAction.Submit);

            game.Session.Inventory.Add(GoblinSkin, 8);
            game.TalkTo(Duke.Id);
            game.Press(UiAction.Submit);
            Assert.That(StateOf(game, 1), Is.EqualTo(QuestState.Ready), "avant la fin du dialogue");
            game.Press(UiAction.Submit);

            Assert.That(StateOf(game, 1), Is.EqualTo(QuestState.TurnedIn));
            Assert.That(game.Items.Coins, Is.EqualTo(330));
            Assert.That(game.Session.Inventory.Count(GoblinSkin), Is.EqualTo(1));
            game.TalkTo(Duke.Id);
            Assert.That(game.Dialogue.VisibleText, Is.EqualTo("Bonne route."));
        }

        [Test]
        public void EscapeDuringTurnInDialogue_GivesNothing()
        {
            var game = new TestGame();
            game.Session.Quests.Accept(1, QuestPlace.Npc(Duke.Id));
            game.Session.Inventory.Add(GoblinSkin, 10);

            game.TalkTo(Duke.Id);
            game.Press(UiAction.Submit, UiAction.Cancel);

            Assert.That(game.Dialogue.IsOpen, Is.False);
            Assert.That(StateOf(game, 1), Is.EqualTo(QuestState.Ready));
            Assert.That(game.Items.Coins, Is.EqualTo(150));
        }

        [TestCase(UiAction.Refuse)]
        [TestCase(UiAction.Submit)]
        [TestCase(UiAction.Cancel)]
        public void UnacceptedOffer_LeavesQuestAvailable(UiAction answer)
        {
            var game = new TestGame();

            game.TalkTo(Duke.Id);
            game.Press(UiAction.Submit, answer);

            Assert.That(game.Screens.Current, Is.Null);
            Assert.That(StateOf(game, 1), Is.EqualTo(QuestState.Available));
        }

        [Test]
        public void AnsweringAnotherNpc_NeverAcceptsQuest()
        {
            var game = new TestGame();

            game.TalkTo(Villager.Id);
            game.Press(UiAction.Accept, UiAction.Submit, UiAction.Accept, UiAction.Submit, UiAction.Accept);

            Assert.That(StateOf(game, 1), Is.EqualTo(QuestState.Available));
        }

        [Test]
        public void BoardQuest_IsRepeatable()
        {
            var game = new TestGame { Nearby = TestGame.Target(InteractionKind.QuestBoard) };
            game.Press(UiAction.Interact, UiAction.Down, UiAction.Submit, UiAction.Interact);
            for (var i = 0; i < 5; i++)
            {
                game.Session.Quests.OnMonsterKilled("rabbit");
            }

            game.Press(UiAction.Interact, UiAction.Down);
            Assert.That(game.Board.CurrentAction, Is.EqualTo(QuestBoardAction.TurnIn));
            game.Press(UiAction.Submit);

            Assert.That(game.Items.Coins, Is.EqualTo(300));
            Assert.That(StateOf(game, 3), Is.EqualTo(QuestState.Available));
            Assert.That(game.Board.Quests.Select(quest => quest.Id), Is.EqualTo(new[] { 3, 8 }));
        }

        [Test]
        public void UniqueBoardQuest_IsListed_ThenDisappearsOnceTurnedIn()
        {
            var game = new TestGame();
            game.Session.Inventory.Add(Pickaxe, 5);
            game.Board.Open();

            game.Board.SelectPrevious();
            game.Board.Confirm();
            game.Board.SelectPrevious();
            game.Board.Confirm();

            Assert.That(StateOf(game, 8), Is.EqualTo(QuestState.TurnedIn));
            Assert.That(game.Items.Coins, Is.EqualTo(350));
            Assert.That(game.Board.Quests.Select(quest => quest.Id), Is.EqualTo(new[] { 3 }));
        }

        private static QuestState StateOf(TestGame game, int questId) =>
            game.Session.Quests.GetStatus(questId).State;
    }
}
