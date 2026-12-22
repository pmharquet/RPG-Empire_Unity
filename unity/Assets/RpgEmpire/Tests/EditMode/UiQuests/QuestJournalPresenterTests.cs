using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Quests.Contracts;
using static RpgEmpire.Tests.EditMode.UiQuests.FakeQuests;

namespace RpgEmpire.Tests.EditMode.UiQuests
{
    public sealed class QuestJournalPresenterTests
    {
        [Test]
        public void Journal_ListsQuestsInProgress_NpcQuestsIncluded()
        {
            var journal = new QuestJournalPresenter(new UiScreenStack(), new FakeQuests(
                Quest(1, QuestUiStatus.Accepted, isGivenByNpc: true),
                Quest(2),
                Quest(3, QuestUiStatus.ReadyToTurnIn),
                Quest(4, QuestUiStatus.TurnedIn)));

            journal.Open();

            Assert.That(journal.Quests.Select(quest => quest.Id), Is.EqualTo(new[] { 1, 3 }));
        }

        [Test]
        public void EmptyJournal_NavigationKeepsNoSelection()
        {
            var journal = new QuestJournalPresenter(new UiScreenStack(), new FakeQuests());
            journal.Open();

            journal.SelectPrevious();
            journal.SelectNext();

            Assert.That(journal.SelectedIndex, Is.EqualTo(-1));
        }

        [Test]
        public void DoubleClick_LeavesTheDetailOpen()
        {
            var journal = new QuestJournalPresenter(
                new UiScreenStack(), new FakeQuests(Quest(1, QuestUiStatus.Accepted)));
            journal.Open();

            journal.Click(0);
            journal.Click(0, 2);

            Assert.That(journal.Detailed?.Id, Is.EqualTo(1));
        }

        [Test]
        public void Reopening_KeepsTheQuestAndItsDetail()
        {
            var journal = OpenJournal(QuestsInProgress());
            Select(journal, 2);

            journal.Close();
            journal.Open();
            Assert.That(journal.Detailed?.Id, Is.EqualTo(2));

            journal.SelectNext();
            Assert.That(journal.Detailed?.Id, Is.EqualTo(3));
        }

        [TestCase(1, 2)]
        [TestCase(2, 3)]
        [TestCase(3, 2)]
        public void Reopening_WithoutTheSelectedQuest_SelectsItsNeighbour(int turnedIn, int neighbour)
        {
            var quests = QuestsInProgress();
            var journal = OpenJournal(quests);
            Select(journal, turnedIn);

            journal.Close();
            quests.Set(turnedIn, QuestUiStatus.TurnedIn);
            journal.Open();

            Assert.That(journal.Detailed?.Id, Is.EqualTo(neighbour));
        }

        [Test]
        public void Reopening_WithoutAnyQuestLeft_HasNoSelection()
        {
            var quests = new FakeQuests(Quest(1, QuestUiStatus.Accepted));
            var journal = OpenJournal(quests);
            Select(journal, 1);

            journal.Close();
            quests.Set(1, QuestUiStatus.TurnedIn);
            journal.Open();

            Assert.That(journal.SelectedIndex, Is.EqualTo(-1));
            Assert.That(journal.Detailed, Is.Null);
        }

        [Test]
        public void DisposedJournal_IgnoresSourceChanges()
        {
            var quests = new FakeQuests(Quest(2));
            var journal = new QuestJournalPresenter(new UiScreenStack(), quests);
            journal.Open();

            journal.Dispose();
            quests.Set(2, QuestUiStatus.Accepted);

            Assert.That(journal.Quests, Is.Empty);
        }

        [TestCase(3, 10, "3/10")]
        [TestCase(12, 10, "10/10")]
        [TestCase(-1, 10, "0/10")]
        [TestCase(4, 0, "")]
        public void Progress_IsCappedToTarget(int current, int target, string expected)
        {
            var quest = Quest(1, QuestUiStatus.Accepted, current, target);

            Assert.That(QuestTexts.Progress(quest), Is.EqualTo(expected));
        }

        [TestCase(QuestUiStatus.Accepted, 0, "")]
        [TestCase(QuestUiStatus.Accepted, 3, "3/10")]
        [TestCase(QuestUiStatus.ReadyToTurnIn, 10, "Prête à rendre")]
        public void Step_AppearsOnceTheQuestAdvances(QuestUiStatus status, int current, string expected) =>
            Assert.That(QuestTexts.Step(Quest(1, status, current, 10)), Is.EqualTo(expected));

        [Test]
        public void JournalKey_ClosesTheJournal()
        {
            var screens = new UiScreenStack();
            var journal = new QuestJournalPresenter(screens, new FakeQuests());
            journal.Open();
            Assert.That(screens.BlocksGameplay, Is.True);
            screens.EndFrame();

            screens.Handle(UiAction.Journal);

            Assert.That(screens.Current, Is.Null);
        }

        private static FakeQuests QuestsInProgress() => new FakeQuests(
            Quest(1, QuestUiStatus.Accepted), Quest(2, QuestUiStatus.Accepted), Quest(3, QuestUiStatus.Accepted));

        private static QuestJournalPresenter OpenJournal(FakeQuests quests)
        {
            var journal = new QuestJournalPresenter(new UiScreenStack(), quests);
            journal.Open();
            return journal;
        }

        /// <summary>Descend jusqu'à cette ligne, comptée à partir de 1, puis ouvre son détail.</summary>
        private static void Select(QuestJournalPresenter journal, int row)
        {
            for (int i = 0; i < row; i++)
            {
                journal.SelectNext();
            }

            journal.ToggleDetails();
        }
    }
}
