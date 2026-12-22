using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Quests;
using static RpgEmpire.Tests.EditMode.Quests.QuestFixtures;

namespace RpgEmpire.Tests.EditMode.Quests
{
    public sealed class QuestJournalTests
    {
        private FakeItemStore _items = null!;
        private QuestJournal _journal = null!;
        private List<string> _transitions = null!;

        [SetUp]
        public void SetUp()
        {
            _items = new FakeItemStore();
            _journal = Create(GameCatalog());
        }

        [Test]
        public void NewJournal_HasEverythingAvailable()
        {
            Assert.That(Ids(_journal.GetBoardQuests()), Is.EqualTo(new[] { 2, 3, 4, 5, 6, 7, 8 }));
            Assert.That(_journal.GetJournalQuests(), Is.Empty);
            Assert.That(_journal.GetStatus(1).State, Is.EqualTo(QuestState.Available));
        }

        [Test]
        public void GetStatus_UnknownQuest_Throws()
        {
            Assert.That(() => _journal.GetStatus(99), Throws.ArgumentException);
        }

        [Test]
        public void Accept_MovesQuestFromBoardToJournal()
        {
            Assert.That(_journal.Accept(3, QuestPlace.Board), Is.EqualTo(QuestAcceptResult.Accepted));

            Assert.That(Ids(_journal.GetBoardQuests()), Has.No.Member(3));
            Assert.That(Ids(_journal.GetJournalQuests()), Is.EqualTo(new[] { 3 }));
            Assert.That(_transitions, Is.EqualTo(new[] { "3:Accepted" }));
        }

        [Test]
        public void Accept_Refusals_ChangeNothing()
        {
            _journal.Accept(3, QuestPlace.Board);
            _transitions.Clear();

            Assert.That(_journal.Accept(3, QuestPlace.Board), Is.EqualTo(QuestAcceptResult.NotAvailable));
            Assert.That(_journal.Accept(1, QuestPlace.Board), Is.EqualTo(QuestAcceptResult.WrongPlace));
            Assert.That(_journal.Accept(2, Duke), Is.EqualTo(QuestAcceptResult.WrongPlace));
            Assert.That(_journal.Accept(99, QuestPlace.Board), Is.EqualTo(QuestAcceptResult.UnknownQuest));
            Assert.That(_transitions, Is.Empty);
            Assert.That(Ids(_journal.GetJournalQuests()), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void Accept_WithItemsAlreadyOwned_IsReadyAtOnce()
        {
            _items.Add("pioche", 6);

            _journal.Accept(8, QuestPlace.Board);

            Assert.That(_transitions, Is.EqualTo(new[] { "8:Accepted", "8:BecameReady" }));
            Assert.That(_journal.GetStatus(8).Progress, Is.EqualTo(5));
        }

        [Test]
        public void Kills_CountOnlyMatchingMonstersAfterAcceptance()
        {
            Kill("rabbit", 3);
            _journal.Accept(3, QuestPlace.Board);
            Kill("rabbit-horned", 5);
            Kill("inconnu", 5);
            Kill("rabbit", 4);

            Assert.That(_journal.GetStatus(3).Progress, Is.EqualTo(4));
            Assert.That(_journal.GetStatus(3).State, Is.EqualTo(QuestState.Accepted));

            Kill("rabbit", 3);

            Assert.That(_journal.GetStatus(3).Progress, Is.EqualTo(5));
            Assert.That(_journal.GetStatus(3).State, Is.EqualTo(QuestState.Ready));
            Assert.That(_transitions, Is.EqualTo(new[] { "3:Accepted", "3:BecameReady" }));
        }

        [Test]
        public void Kill_AdvancesEveryQuestOnThatMonster()
        {
            _journal.Accept(3, QuestPlace.Board);
            _journal.Accept(7, QuestPlace.Board);

            Kill("rabbit", 5);

            Assert.That(_journal.GetStatus(3).State, Is.EqualTo(QuestState.Ready));
            Assert.That(_journal.GetStatus(7).Progress, Is.EqualTo(5));
            Assert.That(_journal.GetStatus(7).State, Is.EqualTo(QuestState.Accepted));
        }

        [Test]
        public void KillQuest_IgnoresInventoryChanges()
        {
            _journal.Accept(3, QuestPlace.Board);
            Kill("rabbit", 5);

            _journal.OnInventoryChanged();

            Assert.That(_journal.GetStatus(3).State, Is.EqualTo(QuestState.Ready));
        }

        [Test]
        public void ItemQuest_LosesReadyWhenItemsAreSold()
        {
            _journal.Accept(8, QuestPlace.Board);
            _items.Changed = _journal.OnInventoryChanged;
            _items.Add("pioche", 5);
            _items.TryRemove("pioche", 1);

            Assert.That(_journal.GetStatus(8).State, Is.EqualTo(QuestState.Accepted));
            Assert.That(_journal.GetStatus(8).Progress, Is.EqualTo(4));

            _items.Add("pioche", 1);

            Assert.That(
                _transitions,
                Is.EqualTo(new[] { "8:Accepted", "8:BecameReady", "8:LostReady", "8:BecameReady" }));
        }

        // BUG-02
        [TestCase(1, GoblinHide, 10, 180)]
        [TestCase(2, "herbe-soin", 5, 100)]
        [TestCase(5, "oreille-gobelin", 5, 380)]
        [TestCase(6, "peau-orc", 5, 850)]
        [TestCase(8, "pioche", 5, 200)]
        public void ItemQuest_FullCycle(int questId, string itemId, int required, int coins)
        {
            QuestPlace place = questId == 1 ? Duke : QuestPlace.Board;
            _journal.Accept(questId, place);
            _items.Add(itemId, required + 2);

            Assert.That(_journal.TurnIn(questId, place), Is.EqualTo(QuestTurnInResult.TurnedIn));

            Assert.That(_items.Count(itemId), Is.EqualTo(2));
            Assert.That(_items.Count(Coin), Is.EqualTo(coins));
            Assert.That(_journal.GetJournalQuests(), Is.Empty);
        }

        // BUG-02
        [TestCase(3, "rabbit", 5, 150)]
        [TestCase(4, "rabbit-horned", 5, 250)]
        [TestCase(7, "rabbit", 10, 50)]
        public void KillQuest_FullCycle(int questId, string monsterId, int required, int coins)
        {
            _journal.Accept(questId, QuestPlace.Board);
            Kill(monsterId, required - 1);
            Assert.That(_journal.TurnIn(questId, QuestPlace.Board), Is.EqualTo(QuestTurnInResult.NotReady));
            Kill(monsterId, 1);

            Assert.That(_journal.TurnIn(questId, QuestPlace.Board), Is.EqualTo(QuestTurnInResult.TurnedIn));
            Assert.That(_items.Count(Coin), Is.EqualTo(coins));
        }

        [Test]
        public void TurnIn_UniqueQuest_StaysTurnedIn()
        {
            CompleteDukeQuest();

            Assert.That(_journal.GetStatus(1).State, Is.EqualTo(QuestState.TurnedIn));
            Assert.That(_transitions.Last(), Is.EqualTo("1:TurnedIn"));
            Assert.That(_journal.Accept(1, Duke), Is.EqualTo(QuestAcceptResult.NotAvailable));
            Assert.That(_journal.TurnIn(1, Duke), Is.EqualTo(QuestTurnInResult.NotInProgress));
            Assert.That(_items.Count(Coin), Is.EqualTo(180));
        }

        [Test]
        public void PickaxeQuest_CannotBeRepeated()
        {
            _items.Add("pioche", 10);
            _journal.Accept(8, QuestPlace.Board);
            _journal.TurnIn(8, QuestPlace.Board);

            Assert.That(Ids(_journal.GetBoardQuests()), Has.No.Member(8));
            Assert.That(_journal.Accept(8, QuestPlace.Board), Is.EqualTo(QuestAcceptResult.NotAvailable));
            Assert.That(_items.Count(Coin), Is.EqualTo(200));
        }

        [Test]
        public void TurnIn_RepeatableQuest_ReopensFromZero()
        {
            _journal.Accept(3, QuestPlace.Board);
            Kill("rabbit", 5);
            _journal.TurnIn(3, QuestPlace.Board);

            Assert.That(
                _transitions,
                Is.EqualTo(new[] { "3:Accepted", "3:BecameReady", "3:TurnedIn", "3:Reopened" }));
            Assert.That(Ids(_journal.GetBoardQuests()), Does.Contain(3));

            _journal.Accept(3, QuestPlace.Board);
            Assert.That(_journal.GetStatus(3).Progress, Is.Zero);
            Kill("rabbit", 5);
            _journal.TurnIn(3, QuestPlace.Board);

            Assert.That(_journal.GetStatus(3).TimesTurnedIn, Is.EqualTo(2));
            Assert.That(_items.Count(Coin), Is.EqualTo(300));
        }

        [Test]
        public void TurnIn_Refusals_ChangeNothing()
        {
            _items.Add("pioche", 5);
            Assert.That(_journal.TurnIn(8, QuestPlace.Board), Is.EqualTo(QuestTurnInResult.NotInProgress));
            _journal.Accept(8, QuestPlace.Board);

            Assert.That(_journal.TurnIn(8, Duke), Is.EqualTo(QuestTurnInResult.WrongPlace));
            Assert.That(_journal.TurnIn(8, null!), Is.EqualTo(QuestTurnInResult.WrongPlace));
            Assert.That(_journal.TurnIn(99, QuestPlace.Board), Is.EqualTo(QuestTurnInResult.UnknownQuest));
            Assert.That(_items.Count("pioche"), Is.EqualTo(5));
            Assert.That(_items.Count(Coin), Is.Zero);
            Assert.That(_journal.GetStatus(8).State, Is.EqualTo(QuestState.Ready));
        }

        [Test]
        public void TurnIn_ChecksInventoryEvenWithoutNotification()
        {
            _items.Add("pioche", 5);
            _journal.Accept(8, QuestPlace.Board);
            _items.TryRemove("pioche", 1);

            Assert.That(_journal.TurnIn(8, QuestPlace.Board), Is.EqualTo(QuestTurnInResult.NotReady));

            Assert.That(_transitions.Last(), Is.EqualTo("8:LostReady"));
            Assert.That(_items.Count("pioche"), Is.EqualTo(4));
            Assert.That(_items.Count(Coin), Is.Zero);
        }

        [Test]
        public void TurnIn_WhenRemovalIsRefused_PaysNothing()
        {
            _items.Add("pioche", 5);
            _journal.Accept(8, QuestPlace.Board);
            _items.RefuseRemoval = true;

            Assert.That(_journal.TurnIn(8, QuestPlace.Board), Is.EqualTo(QuestTurnInResult.NotReady));

            Assert.That(_items.Count(Coin), Is.Zero);
            Assert.That(_journal.GetStatus(8).State, Is.EqualTo(QuestState.Ready));
        }

        [Test]
        public void TurnIn_WhenRewardFails_GivesItemsBackAndCanBeRetried()
        {
            _items.Add("pioche", 5);
            _journal.Accept(8, QuestPlace.Board);
            _items.RejectedItemId = Coin;

            Assert.That(() => _journal.TurnIn(8, QuestPlace.Board), Throws.InvalidOperationException);

            Assert.That(_items.Count("pioche"), Is.EqualTo(5));
            Assert.That(_journal.GetStatus(8).State, Is.EqualTo(QuestState.Ready));
            Assert.That(_journal.GetStatus(8).TimesTurnedIn, Is.Zero);

            _items.RejectedItemId = null;
            Assert.That(_journal.TurnIn(8, QuestPlace.Board), Is.EqualTo(QuestTurnInResult.TurnedIn));
        }

        [Test]
        public void TurnIn_WithStoreNotifyingSynchronously_EmitsNoSpuriousTransition()
        {
            _items.Changed = _journal.OnInventoryChanged;
            _journal.Accept(6, QuestPlace.Board);
            _items.Add("peau-orc", 5);

            _journal.TurnIn(6, QuestPlace.Board);

            Assert.That(
                _transitions,
                Is.EqualTo(new[] { "6:Accepted", "6:BecameReady", "6:TurnedIn", "6:Reopened" }));
        }

        [Test]
        public void TurnIn_CalledAgainDuringExchange_Throws()
        {
            _items.Add("pioche", 10);
            _journal.Accept(8, QuestPlace.Board);
            int refused = 0;
            _items.Changed = () =>
            {
                Assert.That(() => _journal.TurnIn(8, QuestPlace.Board), Throws.InvalidOperationException);
                refused++;
            };

            _journal.TurnIn(8, QuestPlace.Board);

            Assert.That(refused, Is.EqualTo(2));
            Assert.That(_items.Count(Coin), Is.EqualTo(200));
        }

        [Test]
        public void TurnIn_ConsumingSharedItems_UpdatesOtherQuests()
        {
            _journal = Create(new QuestCatalog(new[]
            {
                Quest(1, QuestObjective.OwnItems("pioche", 5), 10),
                Quest(2, QuestObjective.OwnItems("pioche", 3), 10)
            }));
            _items.Add("pioche", 6);
            _journal.Accept(1, QuestPlace.Board);
            _journal.Accept(2, QuestPlace.Board);

            _journal.TurnIn(1, QuestPlace.Board);

            Assert.That(_journal.GetStatus(2).State, Is.EqualTo(QuestState.Accepted));
            Assert.That(_journal.GetStatus(2).Progress, Is.EqualTo(1));
            Assert.That(_transitions.Last(), Is.EqualTo("2:LostReady"));
        }

        [Test]
        public void GetReadyQuests_FiltersByPlace()
        {
            _items.Add(GoblinHide, 10);
            _items.Add("pioche", 5);
            _journal.Accept(1, Duke);
            _journal.Accept(3, QuestPlace.Board);
            _journal.Accept(8, QuestPlace.Board);

            Assert.That(Ids(_journal.GetReadyQuests(QuestPlace.Board)), Is.EqualTo(new[] { 8 }));
            Assert.That(Ids(_journal.GetReadyQuests(Duke)), Is.EqualTo(new[] { 1 }));
            Assert.That(_journal.GetReadyQuests(QuestPlace.Npc("damien")), Is.Empty);
        }

        [Test]
        public void Transition_ExposesStates()
        {
            var steps = new List<(QuestState, QuestState)>();
            _journal.Transitioned += t => steps.Add((t.From, t.To));
            _items.Add("peau-orc", 5);
            _journal.Accept(6, QuestPlace.Board);
            _items.TryRemove("peau-orc", 1);
            _journal.OnInventoryChanged();
            _items.Add("peau-orc", 1);
            _journal.TurnIn(6, QuestPlace.Board);

            Assert.That(steps, Is.EqualTo(new[]
            {
                (QuestState.Available, QuestState.Accepted),
                (QuestState.Accepted, QuestState.Ready),
                (QuestState.Ready, QuestState.Accepted),
                (QuestState.Accepted, QuestState.Ready),
                (QuestState.Ready, QuestState.TurnedIn),
                (QuestState.TurnedIn, QuestState.Available)
            }));
        }

        [Test]
        public void ExportThenRestore_KeepsEverything()
        {
            CompleteDukeQuest();
            _journal.Accept(3, QuestPlace.Board);
            _journal.Accept(8, QuestPlace.Board);
            Kill("rabbit", 2);
            _items.Add("pioche", 5);
            _journal.OnInventoryChanged();
            QuestJournalSnapshot snapshot = _journal.Export();

            QuestJournal restored = Create(GameCatalog());
            restored.Restore(snapshot);

            Assert.That(_transitions, Is.Empty);
            foreach (QuestDefinition quest in GameCatalog().Quests)
            {
                QuestStatus expected = _journal.GetStatus(quest.Id);
                QuestStatus actual = restored.GetStatus(quest.Id);
                Assert.That(actual.State, Is.EqualTo(expected.State), quest.Title);
                Assert.That(actual.Progress, Is.EqualTo(expected.Progress), quest.Title);
                Assert.That(actual.TimesTurnedIn, Is.EqualTo(expected.TimesTurnedIn), quest.Title);
            }

            Kill(restored, "rabbit", 3);
            Assert.That(restored.GetStatus(3).State, Is.EqualTo(QuestState.Ready));
        }

        [Test]
        public void Export_IsIndependentFromTheJournal()
        {
            _journal.Accept(3, QuestPlace.Board);
            QuestJournalSnapshot snapshot = _journal.Export();
            Kill("rabbit", 2);

            Assert.That(snapshot.Quests.Single(q => q.Id == 3).Progress, Is.Zero);
        }

        [Test]
        public void Restore_RepairsInconsistentStates()
        {
            _journal.Restore(Snapshot(
                new QuestSnapshot { Id = 2, State = QuestState.TurnedIn },
                new QuestSnapshot { Id = 3, State = QuestState.Ready, Progress = 1 },
                new QuestSnapshot { Id = 4, State = QuestState.Accepted, Progress = 50 },
                new QuestSnapshot { Id = 5, State = QuestState.Available, Progress = 4 },
                new QuestSnapshot { Id = 8, State = QuestState.Ready, Progress = 5 },
                new QuestSnapshot { Id = 99, State = QuestState.Ready }));

            Assert.That(_journal.GetStatus(2).State, Is.EqualTo(QuestState.Available));
            Assert.That(_journal.GetStatus(3).State, Is.EqualTo(QuestState.Accepted));
            Assert.That(_journal.GetStatus(4).State, Is.EqualTo(QuestState.Ready));
            Assert.That(_journal.GetStatus(4).Progress, Is.EqualTo(5));
            Assert.That(_journal.GetStatus(5).Progress, Is.Zero);
            Assert.That(_journal.GetStatus(8).State, Is.EqualTo(QuestState.Accepted), "inventaire vide");
        }

        [Test]
        public void Restore_InvalidData_ThrowsAndChangesNothing()
        {
            _journal.Accept(3, QuestPlace.Board);
            var valid = new QuestSnapshot { Id = 4, State = QuestState.Accepted };
            QuestJournalSnapshot[] invalid =
            {
                null!,
                new QuestJournalSnapshot { Quests = null! },
                Snapshot(valid, null!),
                Snapshot(valid, valid),
                Snapshot(valid, new QuestSnapshot { Id = 5, State = (QuestState)7 }),
                Snapshot(valid, new QuestSnapshot { Id = 5, Progress = -1 }),
                Snapshot(valid, new QuestSnapshot { Id = 5, TimesTurnedIn = -1 })
            };

            foreach (QuestJournalSnapshot snapshot in invalid)
            {
                Assert.That(() => _journal.Restore(snapshot), Throws.InstanceOf<ArgumentException>());
                Assert.That(Ids(_journal.GetJournalQuests()), Is.EqualTo(new[] { 3 }));
            }
        }

        [Test]
        public void Reset_ReturnsToNewGame()
        {
            CompleteDukeQuest();
            _journal.Accept(3, QuestPlace.Board);

            _journal.Reset();

            Assert.That(_journal.GetJournalQuests(), Is.Empty);
            Assert.That(_journal.GetStatus(1).State, Is.EqualTo(QuestState.Available));
            Assert.That(_journal.GetStatus(1).TimesTurnedIn, Is.Zero);
        }

        private static int[] Ids(IEnumerable<QuestStatus> quests)
        {
            return quests.Select(status => status.Quest.Id).ToArray();
        }

        private static QuestJournalSnapshot Snapshot(params QuestSnapshot[] quests)
        {
            return new QuestJournalSnapshot { Quests = quests.ToList() };
        }

        private static void Kill(QuestJournal journal, string monsterId, int count)
        {
            for (int i = 0; i < count; i++)
            {
                journal.OnMonsterKilled(monsterId);
            }
        }

        private void Kill(string monsterId, int count)
        {
            Kill(_journal, monsterId, count);
        }

        private void CompleteDukeQuest()
        {
            _journal.Accept(1, Duke);
            _items.Add(GoblinHide, 10);
            Assert.That(_journal.TurnIn(1, Duke), Is.EqualTo(QuestTurnInResult.TurnedIn));
        }

        private QuestJournal Create(QuestCatalog catalog)
        {
            var transitions = new List<string>();
            _transitions = transitions;
            var journal = new QuestJournal(catalog, _items);
            journal.Transitioned += t => transitions.Add(t.Quest.Id + ":" + t.Kind);
            return journal;
        }
    }
}
