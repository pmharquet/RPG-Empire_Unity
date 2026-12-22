using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI.Menus;
using static RpgEmpire.Tests.EditMode.Adapters.TestDefinitions;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    public sealed class SavedGameAdapterTests
    {
        private readonly List<GameSession> _started = new List<GameSession>();
        private readonly List<string> _log = new List<string>();
        private string _directory = "";
        private HerbPatches _herbs = Herbs();
        private Action<GameSession>? _sessionStarted;

        [SetUp]
        public void SetUp()
        {
            _started.Clear();
            _log.Clear();
            _herbs = Herbs();
            _sessionStarted = null;
            _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
            else
            {
                File.Delete(_directory);
            }
        }

        [Test]
        public void SavedGame_IsLoadedBack_InANewSession()
        {
            var adapter = Create();
            Assert.That(adapter.HasSave, Is.False);
            adapter.StartNewGame("Pol");
            var game = new TestGame(_started[0]);
            game.Session.Inventory.Add(GoblinSkin, 4);
            game.Session.Quests.Accept(1, QuestPlace.Npc(Duke.Id));
            game.Shop.Buy(Sword);
            game.Items.Equip(Sword);

            Assert.That(adapter.TrySave(), Is.True);
            Assert.That(Create().HasSave, Is.True);
            Assert.That(adapter.TryLoadGame(out _), Is.True);

            var loaded = _started[1];
            Assert.That(adapter.Session, Is.SameAs(loaded));
            Assert.That(loaded, Is.Not.SameAs(game.Session));
            Assert.That(loaded.PlayerName, Is.EqualTo("Pol"));
            Assert.That(loaded.Inventory.Money, Is.EqualTo(105));
            Assert.That(loaded.Inventory.IsEquipped(Sword), Is.True);
            Assert.That(loaded.Quests.GetStatus(1).Progress, Is.EqualTo(4));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void HerbRegrowth_IsSaved_AndNewGameStartsWithGrownHerbs()
        {
            var adapter = Create();
            adapter.StartNewGame("Pol");
            _herbs.TryHarvest(TestGame.HerbSpotId, _started[0].Inventory);
            _herbs.Tick(20f);
            Assert.That(adapter.TrySave(), Is.True);

            adapter.StartNewGame("Autre");
            Assert.That(_herbs.IsGrown(TestGame.HerbSpotId), Is.True);

            Assert.That(adapter.TryLoadGame(out _), Is.True);
            _herbs.Tick(99f);
            Assert.That(_herbs.IsGrown(TestGame.HerbSpotId), Is.False);
            _herbs.Tick(1f);
            Assert.That(_herbs.IsGrown(TestGame.HerbSpotId), Is.True);
        }

        [Test]
        public void WithoutSave_LoadingFails_AndKeepsCurrentSession()
        {
            var adapter = Create();
            adapter.StartNewGame("Pol");

            Assert.That(adapter.TryLoadGame(out var failure), Is.False);

            Assert.That(failure, Is.EqualTo(LoadFailure.Missing));
            Assert.That(_started.Count, Is.EqualTo(1));
            Assert.That(adapter.Session, Is.SameAs(_started[0]));
            Assert.That(_log.Count, Is.EqualTo(1));
        }

        [Test]
        public void LockedSave_IsNotReplacedByTheBackup_UnlessThePlayerAsks()
        {
            var adapter = Create();
            adapter.StartNewGame("Ancienne");
            adapter.TrySave();
            Assert.That(adapter.HasBackup, Is.False, "première sauvegarde");
            adapter.StartNewGame("Récente");
            adapter.TrySave();
            _started.Clear();

            using (new FileStream(SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.That(adapter.TryLoadGame(out var failure), Is.False);
                Assert.That(failure, Is.EqualTo(LoadFailure.Unavailable));
                Assert.That(_started, Is.Empty);

                Assert.That(adapter.HasBackup, Is.True);
                Assert.That(adapter.TryLoadBackup(out failure), Is.True);
                Assert.That(failure, Is.EqualTo(LoadFailure.None));
                Assert.That(_started[0].PlayerName, Is.EqualTo("Ancienne"));
                Assert.That(adapter.LoadedFrom, Is.EqualTo(LoadSource.Backup));
            }

            Assert.That(adapter.TryLoadGame(out _), Is.True, "un nouvel essai suffit une fois le fichier libéré");
            Assert.That(_started[1].PlayerName, Is.EqualTo("Récente"));
            Assert.That(adapter.LoadedFrom, Is.EqualTo(LoadSource.Save));
        }

        [Test]
        public void MissingOrDamagedSave_LoadsTheBackup_AndSaysSo([Values] bool isDamaged)
        {
            var adapter = Create();
            Assert.That(adapter.LoadedFrom, Is.EqualTo(LoadSource.None), "avant la première partie");
            adapter.StartNewGame("Ancienne");
            adapter.TrySave();
            adapter.TrySave();
            File.Delete(SavePath);
            if (isDamaged)
            {
                File.WriteAllText(SavePath, "{");
            }

            var sourceAtStart = LoadSource.None;
            _sessionStarted = _ => sourceAtStart = adapter.LoadedFrom;
            Assert.That(adapter.TryLoadGame(out var failure), Is.True);
            Assert.That(failure, Is.EqualTo(LoadFailure.None));
            Assert.That(sourceAtStart, Is.EqualTo(LoadSource.Backup), "connue dès que la partie est reliée au monde");
            Assert.That(_log.Count, Is.EqualTo(1));

            File.Delete(Path.Combine(_directory, SaveRepository.BackupFileName));
            File.Delete(SavePath);
            Assert.That(adapter.TryLoadGame(out _), Is.False);
            Assert.That(adapter.LoadedFrom, Is.EqualTo(LoadSource.Backup), "un échec ne change pas la partie en cours");
            adapter.StartNewGame("Neuve");
            Assert.That(adapter.LoadedFrom, Is.EqualTo(LoadSource.None));
        }

        [TestCase("{", LoadFailure.Damaged)]
        [TestCase("{\"version\": 999}", LoadFailure.NewerVersion)]
        public void UnreadableSave_TellsTheMenuWhy(string content, LoadFailure expected)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(SavePath, content);

            Assert.That(Create().TryLoadGame(out var failure), Is.False);
            Assert.That(failure, Is.EqualTo(expected));
        }

        [TestCase(1000000)]
        [TestCase(int.MaxValue)]
        public void LargeStack_IsKeptWhole(int coins)
        {
            var adapter = Create();
            adapter.StartNewGame("Pol");
            _started[0].Inventory.Add(ItemIds.AstralCoin, coins - _started[0].Inventory.Money);

            Assert.That(adapter.TrySave(), Is.True);
            Assert.That(adapter.TryLoadGame(out _), Is.True);

            Assert.That(_started[1].Inventory.Money, Is.EqualTo(coins));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void RepairedValue_IsLogged_WhenSavingAndLoading()
        {
            var adapter = Create();
            adapter.StartNewGame("Pol");
            _started[0].MoveTo(new TileVector(-1f, 0f));
            Assert.That(adapter.TrySave(), Is.True);
            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(_log, Is.All.Contains("sauvegarde").And.All.Contains("position"));

            // Le bord de la carte, écrit ci-dessus, n'est pas une place libre : il serait corrigé aussi au chargement.
            _started[0].MoveTo(new TileVector(NewGame.SpawnPosition.X, NewGame.SpawnPosition.Line));
            Assert.That(adapter.TrySave(), Is.True);
            _log.Clear();
            File.WriteAllText(SavePath, File.ReadAllText(SavePath).Replace("\"health\": 100", "\"health\": 5000"));
            Assert.That(adapter.TryLoadGame(out _), Is.True);
            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(_log, Is.All.Contains("chargement").And.All.Contains("health"));
        }

        [Test]
        public void PositionInsideAWall_IsMovedToTheNearestFreePlace_AndLogged()
        {
            TileVector position = LoadFrom("100.2", "105.0");

            Assert.That(position.X, Is.InRange(99.4f, 99.6875f));
            Assert.That(position.Y, Is.EqualTo(105f).Within(0.126f));
            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(_log, Is.All.Contains("position"));
        }

        [Test]
        public void PositionOutsideTheMap_IsMovedToTheNearestFreePlace_AndLogged()
        {
            TileVector position = LoadFrom("250.0", "20.0");

            Assert.That(position.X, Is.InRange(199.4f, 199.6875f));
            Assert.That(position.Y, Is.EqualTo(20f).Within(0.126f));
            Assert.That(_log, Is.Not.Empty.And.All.Contains("position"));
        }

        [TestCase("NaN")]
        [TestCase("Infinity")]
        [TestCase("1e60")]
        public void PositionThatIsNotFinite_GoesToThePort_AndIsLogged(string x)
        {
            TileVector position = LoadFrom(x, "20.0");

            Assert.That(position, Is.EqualTo(new TileVector(NewGame.SpawnPosition.X, NewGame.SpawnPosition.Line)));
            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(_log, Is.All.Contains("position"));
        }

        [Test]
        public void PositionTouchingAWall_DoesNotMove()
        {
            Assert.That(LoadFrom("99.6875", "105.3"), Is.EqualTo(new TileVector(99.6875f, 105.3f)));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void WithoutSession_SavingFails()
        {
            Assert.That(Create().TrySave(), Is.False);
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [Test]
        public void NewGame_HasNothingToLose_UntilPurchase()
        {
            var adapter = Create();
            Assert.That(adapter.HasUnsavedProgress, Is.False, "avant la première partie");

            adapter.StartNewGame("Pol");
            Assert.That(adapter.HasUnsavedProgress, Is.False, "partie neuve");

            _started[0].Shop.Buy(Potion);
            Assert.That(adapter.HasUnsavedProgress, Is.True);
        }

        [Test]
        public void SavingOrLoading_LeavesNothingToLose()
        {
            var adapter = Create();
            adapter.StartNewGame("Pol");
            _started[0].Shop.Buy(Potion);
            adapter.TrySave();
            Assert.That(adapter.HasUnsavedProgress, Is.False, "après la sauvegarde");

            _started[0].Shop.Buy(Potion);
            Assert.That(adapter.HasUnsavedProgress, Is.True);
            adapter.TryLoadGame(out _);
            Assert.That(adapter.HasUnsavedProgress, Is.False, "après le chargement");
        }

        [Test]
        public void FailedSave_KeepsProgressUnsaved()
        {
            var adapter = Create();
            adapter.StartNewGame("Pol");
            _started[0].Shop.Buy(Potion);

            // Un fichier à la place du dossier de sauvegarde rend l'écriture impossible.
            File.WriteAllText(_directory, "");

            Assert.That(adapter.TrySave(), Is.False);
            Assert.That(adapter.HasUnsavedProgress, Is.True);
            Assert.That(_log.Count, Is.EqualTo(1));
        }

        [Test]
        public void OnlyRealProgress_Counts()
        {
            var adapter = Create();
            adapter.StartNewGame("Pol");
            var session = _started[0];
            session.Inventory.Add(Sword, 1);
            _herbs.TryHarvest(TestGame.HerbSpotId, session.Inventory);

            AssertProgress(() => session.Quests.Accept(3, QuestPlace.Board), true, "quête");
            AssertProgress(() => session.Inventory.Equip(Sword), true, "équipement");
            AssertProgress(() => session.Health.TakeDamage(1), true, "PV");
            AssertProgress(() => Walk(1.1f), true, "plus d'une tuile");
            AssertProgress(() => Walk(0.9f), false, "moins d'une tuile");
            AssertProgress(() => session.Tick(600f), false, "temps");
            AssertProgress(() => _herbs.Tick(60f), false, "repousse");

            void AssertProgress(Action change, bool expected, string name)
            {
                Assert.That(adapter.TrySave(), Is.True);
                change();
                Assert.That(adapter.HasUnsavedProgress, Is.EqualTo(expected), name);
            }

            void Walk(float tiles) =>
                session.MoveTo(new TileVector(session.Position.X + tiles, session.Position.Y));
        }

        private string SavePath => Path.Combine(_directory, SaveRepository.FileName);

        private SavedGameAdapter Create()
        {
            GameDefinitions definitions = TestDefinitions.Create();
            return new SavedGameAdapter(
                definitions,
                new SaveRepository(_directory, new SaveValidator(definitions.SaveCatalog)),
                _herbs,
                Map(new RectangleShape(TileRect.FromBounds(100, 100, 110, 110))),
                OnSessionStarted,
                _log.Add);
        }

        /// <summary>Charge la partie après avoir écrit cette position dans le fichier.</summary>
        private TileVector LoadFrom(string x, string line)
        {
            SavedGameAdapter adapter = Create();
            adapter.StartNewGame("Pol");
            adapter.TrySave();
            string text = File.ReadAllText(SavePath);
            text = Regex.Replace(text, "\"x\": [^,\r\n]+", "\"x\": " + x);
            text = Regex.Replace(text, "\"line\": [^,\r\n]+", "\"line\": " + line);
            File.WriteAllText(SavePath, text);

            Assert.That(adapter.TryLoadGame(out _), Is.True);
            Assert.That(adapter.LoadedFrom, Is.EqualTo(LoadSource.Save));
            return adapter.Session!.Position;
        }

        private void OnSessionStarted(GameSession session)
        {
            _started.Add(session);
            _sessionStarted?.Invoke(session);
        }

        private static HerbPatches Herbs() =>
            new HerbPatches(new[] { new HerbSpot(TestGame.HerbSpotId, default) });
    }
}
