using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Tests.EditMode.UiDevices
{
    /// <summary>Tout se fait avec un seul périphérique, sans souris. Prouve la matrice de docs/interface.md.</summary>
    [TestFixture(Device.Keyboard)]
    [TestFixture(Device.Gamepad)]
    public sealed class SingleDeviceTests
    {
        private readonly Device _device;
        private DeviceGame _game = null!;

        public SingleDeviceTests(Device device)
        {
            _device = device;
        }

        [SetUp]
        public void SetUp() => _game = new DeviceGame(_device);

        [TearDown]
        public void TearDown() => _game.Dispose();

        [Test]
        public void NewGame_StartsWithoutTypingAName()
        {
            _game.Tap(Key.Submit, Key.Submit);
            Assert.That(_game.MainMenu.IsEnteringName, Is.True);

            _game.Tap(Key.Submit);

            Assert.That(_game.Saves.StartedName, Is.EqualTo(MainMenuPresenter.DefaultName));
            Assert.That(_game.Flow.WorldAdvances, Is.True);
        }

        [Test]
        public void MainMenu_LoadsAndQuits()
        {
            _game.GoTo(Place.MainMenu);
            _game.Choose(MainMenuPresenter.Quit);
            Assert.That(_game.Saves.QuitCount, Is.EqualTo(1));

            _game.Choose(MainMenuPresenter.LoadGame);
            Assert.That(_game.Saves.LoadCount, Is.EqualTo(1));
            Assert.That(_game.Flow.WorldAdvances, Is.True);
        }

        [Test]
        public void WithoutSave_LoadingExplainsWhy()
        {
            using var game = new DeviceGame(_device, hasSave: false);
            game.GoTo(Place.MainMenu);

            game.Choose(MainMenuPresenter.LoadGame);

            Assert.That(game.MainMenu.Message, Is.EqualTo(MainMenuPresenter.NoSaveMessage));
            Assert.That(game.Flow.Screens.Current, Is.SameAs(game.MainMenu));
        }

        [Test]
        public void FailedLoad_CanTakeTheBackup()
        {
            _game.GoTo(Place.LoadFailure);

            _game.Tap(Key.Down, Key.Submit);

            Assert.That(_game.Saves.BackupLoadCount, Is.EqualTo(1));
            Assert.That(_game.Flow.WorldAdvances, Is.True);
        }

        [TestCase(Place.MainMenu, 0)]
        [TestCase(Place.MenuOptions, 0)]
        [TestCase(Place.Pause, PausePresenter.Resume)]
        [TestCase(Place.PauseOptions, 0)]
        [TestCase(Place.LeaveConfirmation, 0)]
        [TestCase(Place.LoadFailure, 0)]
        public void AMenu_OpensOnItsUsualRow_AndWrapsBothWays(Place place, int usual)
        {
            _game.GoTo(place);
            Assert.That(_game.SelectedRow, Is.EqualTo(usual));

            while (_game.SelectedRow > 0)
            {
                _game.Tap(Key.Up);
            }

            _game.Tap(Key.Up);
            Assert.That(_game.SelectedRow, Is.GreaterThan(1));

            _game.Tap(Key.Down);
            Assert.That(_game.SelectedRow, Is.Zero);
        }

        [TestCase(Place.Intro, Place.MainMenu)]
        [TestCase(Place.MainMenu, Place.MainMenu)]
        [TestCase(Place.Name, Place.MainMenu)]
        [TestCase(Place.MenuOptions, Place.MainMenu)]
        [TestCase(Place.LoadFailure, Place.MainMenu)]
        [TestCase(Place.BackupNotice, Place.World)]
        [TestCase(Place.Pause, Place.World)]
        [TestCase(Place.PauseOptions, Place.Pause)]
        [TestCase(Place.LeaveConfirmation, Place.Pause)]
        [TestCase(Place.Inventory, Place.World)]
        [TestCase(Place.Shop, Place.World)]
        [TestCase(Place.QuestBoard, Place.World)]
        [TestCase(Place.Journal, Place.World)]
        [TestCase(Place.Dialogue, Place.World)]
        [TestCase(Place.Slideshow, Place.World)]
        public void Back_LeavesOneScreen(Place place, Place expected)
        {
            _game.GoTo(place);

            _game.Tap(Key.Back);

            Assert.That(_game.Flow.Screens.Current, Is.SameAs(_game.ScreenAt(expected)));
            Assert.That(_game.MainMenu.IsOpen && _game.MainMenu.IsEnteringName, Is.False);
            Assert.That(_game.Flow.WorldAdvances, Is.EqualTo(expected == Place.World));
        }

        [TestCase(Place.Name, MainMenuPresenter.NewGame)]
        [TestCase(Place.MenuOptions, MainMenuPresenter.Options)]
        [TestCase(Place.LoadFailure, MainMenuPresenter.LoadGame)]
        [TestCase(Place.PauseOptions, PausePresenter.Options)]
        [TestCase(Place.LeaveConfirmation, PausePresenter.BackToMenu)]
        public void Back_ReturnsToTheRowThatOpenedTheScreen(Place place, int row)
        {
            _game.GoTo(place);

            _game.Tap(Key.Down, Key.Back);

            Assert.That(_game.SelectedRow, Is.EqualTo(row));
        }

        [TestCase(Place.Pause, Key.Pause)]
        [TestCase(Place.Inventory, Key.Inventory)]
        [TestCase(Place.Journal, Key.Journal)]
        public void TheKeyThatOpenedAScreen_ClosesIt(Place place, Key key)
        {
            _game.GoTo(place);

            _game.Tap(key);

            Assert.That(_game.Flow.WorldAdvances, Is.True);
        }

        [Test]
        public void Pause_ResumesAndSaves()
        {
            _game.GoTo(Place.Pause);
            _game.Choose(PausePresenter.Save);

            Assert.That(_game.Saves.SaveCount, Is.EqualTo(1));
            Assert.That(_game.Pause.Message, Is.EqualTo(PausePresenter.SavedMessage));
            Assert.That(_game.SelectedRow, Is.EqualTo(PausePresenter.Save));

            _game.Choose(PausePresenter.Resume);
            Assert.That(_game.Flow.WorldAdvances, Is.True);
        }

        [Test]
        public void Options_ChangeEverySetting_ThenCloseByTheirLastRow()
        {
            _game.GoTo(Place.PauseOptions);
            string[] before = Values();
            int last = before.Length - 1;

            for (int i = 0; i < last; i++)
            {
                _game.Tap(Key.Left, Key.Down);
            }

            Assert.That(before.Zip(Values(), (old, value) => old != value).Take(last), Is.All.True);
            Assert.That(_game.SelectedRow, Is.EqualTo(last));

            _game.Tap(Key.Submit);
            Assert.That(_game.Flow.Screens.Current, Is.SameAs(_game.Pause));
        }

        [Test]
        public void Leaving_CanSaveOrNot()
        {
            _game.GoTo(Place.LeaveConfirmation);
            _game.Choose(LeaveConfirmationPresenter.LeaveWithoutSaving);
            Assert.That(_game.Flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_game.Saves.SaveCount, Is.Zero);

            _game.Tap(Key.Submit, Key.Submit);
            _game.Tap(_game.Approach(Place.Pause));
            _game.Choose(PausePresenter.Quit);
            _game.Choose(LeaveConfirmationPresenter.SaveAndLeave);
            Assert.That(_game.Saves.SaveCount, Is.EqualTo(1));
            Assert.That(_game.Saves.QuitCount, Is.EqualTo(1));
        }

        [Test]
        public void Inventory_BrowsesCategoriesAndEquips()
        {
            _game.GoTo(Place.Inventory);
            Assert.That(_game.Inventory.Browser.Focus, Is.EqualTo(BrowserFocus.Categories));

            _game.Tap(Key.Right, Key.Down, Key.Submit);
            Assert.That(_game.Items.Calls, Is.EqualTo(new[] { "equip arme-1" }));

            _game.Tap(Key.Left, Key.Down);
            Assert.That(_game.Inventory.Browser.Category, Is.EqualTo(ItemCategory.Outfit));
        }

        [Test]
        public void Shop_BuysThenSells()
        {
            _game.GoTo(Place.Shop);
            _game.Tap(Key.Right, Key.Submit, Key.NextTab);
            Assert.That(_game.Shop.Tab, Is.EqualTo(ShopTab.Sell));

            _game.Tap(Key.Right, Key.Submit, Key.PreviousTab);
            Assert.That(_game.Shop.Tab, Is.EqualTo(ShopTab.Buy));
            Assert.That(_game.Items.Calls, Is.EqualTo(new[] { "buy arme-0", "sell arme-0" }));
        }

        [Test]
        public void QuestBoard_OpensWithoutSelection_ThenAcceptsAndTurnsIn()
        {
            _game.GoTo(Place.QuestBoard);
            _game.Tap(Key.Submit);
            Assert.That(_game.SelectedRow, Is.EqualTo(ListSelection.None));
            Assert.That(_game.Quests.Accepted, Is.Empty);

            _game.Tap(Key.Down, Key.Right);
            Assert.That(_game.Board.Detailed!.Id, Is.EqualTo(1));

            _game.Tap(Key.Submit);
            Assert.That(_game.Quests.Accepted, Is.EqualTo(new[] { 1 }));

            _game.Tap(Key.Up, Key.Submit);
            Assert.That(_game.Quests.TurnedIn, Is.EqualTo(new[] { 4 }));
        }

        [Test]
        public void Journal_ShowsAndHidesTheDetail()
        {
            _game.GoTo(Place.Journal);

            _game.Tap(Key.Down, Key.Down, Key.Right);
            Assert.That(_game.Journal.Detailed!.Id, Is.EqualTo(4));

            _game.Tap(Key.Right);
            Assert.That(_game.Journal.Detailed, Is.Null);
        }

        [TestCase(Key.Accept, true)]
        [TestCase(Key.Refuse, false)]
        public void Dialogue_AdvancesThenAnswers(Key answer, bool isAccepted)
        {
            _game.GoTo(Place.Dialogue);
            _game.Tap(answer);
            Assert.That(_game.Dialogue.VisibleText, Is.EqualTo(FakeConversation.Greeting), "rien à répondre ici");

            _game.Tap(Key.Submit);
            Assert.That(_game.Dialogue.VisibleText, Is.EqualTo(FakeConversation.Offer));

            _game.Tap(answer);
            Assert.That(_game.Conversation.IsAccepted, Is.EqualTo(isAccepted));
            Assert.That(_game.Flow.WorldAdvances, Is.True);
        }

        [Test]
        public void Slideshow_GoesBothWays_AndItsLastImageDoesNotReopenIt()
        {
            _game.GoTo(Place.Slideshow);
            _game.Tap(Key.Submit, Key.Right, Key.Left, Key.PreviousImage);
            Assert.That(_game.SelectedRow, Is.Zero);

            for (int i = 1; i < SlideshowPresenter.SlideCount; i++)
            {
                _game.Tap(Key.Right);
            }

            // À la manette, A passe la dernière image et ouvre aussi le diaporama.
            _game.Hold(Key.Submit);
            _game.Frame(5);
            Assert.That(_game.Flow.WorldAdvances, Is.True);
        }

        [TestCase(Place.Inventory)]
        [TestCase(Place.Shop)]
        [TestCase(Place.QuestBoard)]
        [TestCase(Place.Journal)]
        public void AnEmptyList_CanBeCrossedAndLeft(Place place)
        {
            using var game = new DeviceGame(_device, isEmpty: true);
            game.GoTo(place);

            game.Tap(Key.Right, Key.Submit, Key.Down, Key.Submit, Key.Up, Key.Submit, Key.Left, Key.Submit);
            Assert.That(game.Flow.Screens.Current, Is.SameAs(game.ScreenAt(place)));
            Assert.That(game.Items.Calls, Is.Empty);
            Assert.That(game.Quests.Accepted, Is.Empty);

            game.Tap(Key.Back);
            Assert.That(game.Flow.WorldAdvances, Is.True);
        }

        /// <summary>
        /// Essaie toutes les touches du périphérique : l'appui agit une fois, sur l'écran du dessus, et ni le garder
        /// ni le relâcher n'ajoute rien.
        /// </summary>
        [Test]
        public void AnyKey_ActsOnce_AndOnlyOnTheTopScreen([ValueSource(nameof(Places))] Place place)
        {
            var failures = new List<string>();
            foreach (string control in DeviceInput.ControlsOf(_device))
            {
                using var game = new DeviceGame(_device);
                game.GoTo(place);
                string? top = game.CurrentName;
                Dictionary<string, string> before = game.OpenScreens();

                game.Hold(control);
                game.Frame();
                string once = game.State;
                Dictionary<string, string> after = game.OpenScreens();
                game.Frame(5);
                game.Release(control);
                game.Frame(2);

                if (game.State != once)
                {
                    failures.Add($"{control} agit encore après l'appui.\nAvant :\n{once}\nAprès :\n{game.State}");
                }

                failures.AddRange(before.Keys
                    .Where(name => name != top && after.ContainsKey(name) && after[name] != before[name])
                    .Select(name => $"{control} agit aussi sur l'écran du dessous, {name} : {after[name]}"));

                if (place != Place.World && game.GameActions > 0)
                {
                    failures.Add($"{control} agit aussi en jeu.");
                }
            }

            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        [Test]
        public void TwoKeysAtOnce_OnlyOneActs()
        {
            _game.GoTo(Place.Pause);
            _game.Tap(Key.Up);

            _game.Hold(Key.Submit);
            _game.Hold(Key.Back);
            _game.Frame(5);

            Assert.That(_game.Options.IsOpen, Is.True, "Valider ouvre les options");
            Assert.That(_game.Pause.IsOpen, Is.True, "Retour, au même instant, est perdu");
        }

        [Test]
        public void TheKeyThatEndsTheMerchantDialogue_DoesNothingInTheShop()
        {
            _game.GoTo(Place.World);
            _game.ApproachMerchant();
            _game.Tap(Key.Interact, Key.Submit);

            _game.Hold(Key.Submit);
            _game.Frame(5);

            Assert.That(_game.Shop.IsOpen, Is.True);
            Assert.That(_game.Dialogue.IsOpen, Is.False);
            Assert.That(_game.Shop.Browser.Focus, Is.EqualTo(BrowserFocus.Categories));
            Assert.That(_game.Items.Calls, Is.Empty);
        }

        [TestCaseSource(nameof(PlacesOpenedFromTheWorld))]
        public void ADirectionHeldWhileOpening_DoesNothing(Place place)
        {
            _game.GoTo(place);

            foreach (Key direction in new[] { Key.Up, Key.Down, Key.Left, Key.Right })
            {
                using var game = new DeviceGame(_device);
                game.GoTo(Place.World);
                game.Hold(direction);
                game.Frame(3);
                game.Tap(game.Approach(place));
                game.Frame(5);
                Assert.That(game.State, Is.EqualTo(_game.State), $"{direction} tenue");

                game.Release(direction);
                game.Frame();
                Assert.That(game.State, Is.EqualTo(_game.State), $"{direction} relâchée");
            }
        }

        [TestCaseSource(nameof(PlacesOpenedFromTheWorld))]
        public void TheKeyThatOpensAScreen_DoesNothingInItWhileHeld(Place place)
        {
            _game.GoTo(place);

            using var game = new DeviceGame(_device);
            game.GoTo(Place.World);
            Key opener = game.Approach(place);
            game.Hold(opener);
            game.Frame(10);
            Assert.That(game.State, Is.EqualTo(_game.State), "tenue");

            game.Release(opener);
            game.Frame();
            Assert.That(game.State, Is.EqualTo(_game.State), "relâchée");
        }

        [Test]
        public void ADirectionHeldIntoASubscreen_WaitsForANewPress()
        {
            _game.GoTo(Place.Pause);
            _game.Tap(Key.Down, Key.Down, Key.Down);
            _game.Hold(Key.Down);
            _game.Frame();

            _game.Tap(Key.Submit);
            _game.Frame(5);
            Assert.That(_game.Options.IsOpen, Is.True);
            Assert.That(_game.SelectedRow, Is.Zero);

            _game.Release(Key.Down);
            _game.Frame();
            _game.Tap(Key.Down);
            Assert.That(_game.SelectedRow, Is.EqualTo(1));
        }

        private static IEnumerable<Place> Places() => Enum.GetValues(typeof(Place)).Cast<Place>();

        private static IEnumerable<Place> PlacesOpenedFromTheWorld() => new[]
        {
            Place.Pause, Place.Inventory, Place.Shop, Place.QuestBoard, Place.Journal, Place.Dialogue, Place.Slideshow
        };

        private string[] Values() => _game.Options.Rows.Select(row => row.Detail).ToArray();
    }
}
