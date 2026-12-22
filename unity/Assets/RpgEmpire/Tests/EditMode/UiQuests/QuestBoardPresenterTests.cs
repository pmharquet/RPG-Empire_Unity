using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Quests.Contracts;
using static RpgEmpire.Tests.EditMode.UiQuests.FakeQuests;

namespace RpgEmpire.Tests.EditMode.UiQuests
{
    public sealed class QuestBoardPresenterTests
    {
        [Test]
        public void EmptyBoard_NavigationKeepsNoSelection()
        {
            var board = OpenBoard(new FakeQuests());

            board.SelectNext();
            board.SelectPrevious();
            board.ToggleDetails();
            board.Confirm();

            Assert.That(board.SelectedIndex, Is.EqualTo(-1));
            Assert.That(board.Detailed, Is.Null);
            Assert.That(board.CurrentAction, Is.EqualTo(QuestBoardAction.None));
        }

        [Test]
        public void Board_ListsOnlyAvailableAndReadyBoardQuests()
        {
            var board = OpenBoard(new FakeQuests(
                Quest(1, isGivenByNpc: true),
                Quest(2),
                Quest(3, QuestUiStatus.Accepted),
                Quest(4, QuestUiStatus.ReadyToTurnIn),
                Quest(5, QuestUiStatus.TurnedIn),
                Quest(6, QuestUiStatus.ReadyToTurnIn, isGivenByNpc: true)));

            Assert.That(board.Quests.Select(quest => quest.Id), Is.EqualTo(new[] { 2, 4 }));
        }

        [Test]
        public void SelectPrevious_WithoutSelection_SelectsLastQuest()
        {
            var board = OpenBoard(new FakeQuests(Quest(2), Quest(3), Quest(8)));

            board.SelectPrevious();

            Assert.That(board.Selected!.Id, Is.EqualTo(8));
        }

        [Test]
        public void Navigation_Wraps()
        {
            var board = OpenBoard(new FakeQuests(Quest(2), Quest(3)));

            board.SelectNext();
            Assert.That(board.Selected!.Id, Is.EqualTo(2));
            board.SelectPrevious();
            Assert.That(board.Selected!.Id, Is.EqualTo(3));
            board.SelectNext();
            Assert.That(board.Selected!.Id, Is.EqualTo(2));
        }

        [Test]
        public void AcceptingLastQuest_LeavesEmptyNavigableBoard()
        {
            var quests = new FakeQuests(Quest(2));
            var board = OpenBoard(quests);
            board.SelectNext();

            board.Confirm();
            board.SelectNext();
            board.SelectPrevious();

            Assert.That(quests.Accepted, Is.EqualTo(new[] { 2 }));
            Assert.That(board.Quests, Is.Empty);
            Assert.That(board.SelectedIndex, Is.EqualTo(-1));
        }

        [Test]
        public void RepeatedConfirm_AcceptsOnlySelectedQuest()
        {
            var quests = new FakeQuests(Quest(2), Quest(3), Quest(4));
            var board = OpenBoard(quests);
            board.SelectNext();

            for (var i = 0; i < 10; i++)
            {
                board.Confirm();
            }

            Assert.That(quests.Accepted, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void ReadyQuest_IsTurnedInOnce_ThenListedAsAvailable()
        {
            var quests = new FakeQuests(Quest(2, QuestUiStatus.ReadyToTurnIn));
            var board = OpenBoard(quests);
            board.SelectNext();
            Assert.That(board.CurrentAction, Is.EqualTo(QuestBoardAction.TurnIn));

            board.Confirm();
            board.Confirm();

            Assert.That(quests.TurnedIn, Is.EqualTo(new[] { 2 }));
            Assert.That(quests.Accepted, Is.Empty);
            Assert.That(board.Quests.Single().Status, Is.EqualTo(QuestUiStatus.Available));
        }

        [Test]
        public void FailedAction_KeepsSelection()
        {
            var board = OpenBoard(new FakeQuests(Quest(2)) { Refuses = true });
            board.SelectNext();

            board.Confirm();

            Assert.That(board.Selected!.Id, Is.EqualTo(2));
        }

        [Test]
        public void SourceChange_KeepsSelectionOnSameQuest()
        {
            var quests = new FakeQuests(Quest(2), Quest(3));
            var board = OpenBoard(quests);
            board.SelectPrevious();

            quests.Set(2, QuestUiStatus.Accepted);

            Assert.That(board.SelectedIndex, Is.EqualTo(0));
            Assert.That(board.Selected!.Id, Is.EqualTo(3));
        }

        [Test]
        public void Click_SelectsWithDetails_ThenTogglesThem()
        {
            var board = OpenBoard(new FakeQuests(Quest(2), Quest(3)));

            board.Click(1);
            Assert.That(board.Detailed!.Id, Is.EqualTo(3));
            board.Click(1);
            Assert.That(board.Detailed, Is.Null);
            board.Click(7);
            Assert.That(board.Selected!.Id, Is.EqualTo(3));
        }

        [TestCase(QuestUiStatus.Available)]
        [TestCase(QuestUiStatus.ReadyToTurnIn)]
        public void DoubleClick_ActsOnTheQuest(QuestUiStatus status)
        {
            var quests = new FakeQuests(Quest(2), Quest(3, status));
            var board = OpenBoard(quests);

            board.Click(1);
            board.Click(1, 2);

            Assert.That(
                status == QuestUiStatus.Available ? quests.Accepted : quests.TurnedIn, Is.EqualTo(new[] { 3 }));
            Assert.That(quests.Accepted.Count + quests.TurnedIn.Count, Is.EqualTo(1));

            board.Click(0, 3);
            Assert.That(quests.Accepted.Count + quests.TurnedIn.Count, Is.EqualTo(1), "la voisine n'est que choisie");
        }

        [Test]
        public void ClosedBoard_IgnoresInput()
        {
            var quests = new FakeQuests(Quest(2));
            var board = OpenBoard(quests);
            board.SelectNext();
            board.Close();

            board.Confirm();

            Assert.That(board.IsOpen, Is.False);
            Assert.That(quests.Accepted, Is.Empty);
        }

        [Test]
        public void Reopening_KeepsTheSelectedQuest()
        {
            var quests = new FakeQuests(Quest(2), Quest(3), Quest(4), Quest(5), Quest(6), Quest(7), Quest(8));
            var board = OpenBoard(quests);
            Press(board, UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Interact);

            board.Open();
            Assert.That(board.Selected?.Id, Is.EqualTo(4));
            Assert.That(board.ShowDetails, Is.False);

            Press(board, UiAction.Down, UiAction.Submit);
            Assert.That(quests.Accepted, Is.EqualTo(new[] { 5 }));
        }

        [Test]
        public void Reopening_KeepsTheDetailOpen()
        {
            var board = OpenBoard(new FakeQuests(Quest(2), Quest(3), Quest(4)));
            Press(board, UiAction.Down, UiAction.Down, UiAction.Right, UiAction.Interact);

            board.Open();
            Assert.That(board.Detailed?.Id, Is.EqualTo(3));

            Press(board, UiAction.Down);
            Assert.That(board.Detailed?.Id, Is.EqualTo(4));
        }

        [TestCase(QuestUiStatus.Available)]
        [TestCase(QuestUiStatus.ReadyToTurnIn)]
        public void Reopening_AfterActing_HasNoSelection(QuestUiStatus status)
        {
            var board = OpenBoard(new FakeQuests(Quest(2), Quest(3, status), Quest(4)));
            Press(board, UiAction.Down, UiAction.Down, UiAction.Submit, UiAction.Interact);

            board.Open();
            Assert.That(board.SelectedIndex, Is.EqualTo(-1));

            Press(board, UiAction.Up);
            Assert.That(board.Selected?.Id, Is.EqualTo(4));
        }

        [Test]
        public void Keys_SelectConfirmAndClose()
        {
            var quests = new FakeQuests(Quest(2), Quest(3));
            var board = OpenBoard(quests);

            board.Handle(UiAction.Down);
            board.Handle(UiAction.Right);
            Assert.That(board.Detailed!.Id, Is.EqualTo(2));

            board.Handle(UiAction.Submit);
            Assert.That(quests.Accepted, Is.EqualTo(new[] { 2 }));

            board.Handle(UiAction.Interact);
            Assert.That(board.IsOpen, Is.False);
        }

        private static void Press(QuestBoardPresenter board, params UiAction[] actions)
        {
            foreach (UiAction action in actions)
            {
                board.Handle(action);
            }
        }

        private static QuestBoardPresenter OpenBoard(FakeQuests quests)
        {
            var board = new QuestBoardPresenter(new UiScreenStack(), quests, quests);
            board.Open();
            return board;
        }
    }
}
