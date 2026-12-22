using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiDevices
{
    /// <summary>Manette débranchée et touches propres au clavier.</summary>
    public sealed class DeviceChangeTests
    {
        [TestCaseSource(nameof(Screens))]
        public void UnpluggingTheGamepad_ChangesNothing_AndTheKeyboardTakesOver(Place place)
        {
            using var game = new DeviceGame(Device.Gamepad);
            game.GoTo(place);
            game.Hold(Key.Down);
            game.Frame();
            string state = game.State;

            game.Unplug();
            game.Frame(5);
            Assert.That(game.State, Is.EqualTo(state));

            game.Device = Device.Keyboard;
            game.Tap(Key.Back);

            using var keyboardOnly = new DeviceGame(Device.Keyboard);
            keyboardOnly.GoTo(place);
            keyboardOnly.Tap(Key.Down, Key.Back);
            Assert.That(game.State, Is.EqualTo(keyboardOnly.State));
        }

        [Test]
        public void ReplugingTheGamepad_WithTheStickHeld_MovesOnce()
        {
            using var game = new DeviceGame(Device.Gamepad);
            game.GoTo(Place.Pause);
            game.Hold(Key.Down);
            game.Frame();
            game.Unplug();
            game.Frame();

            game.Hold(Key.Down);
            game.Frame(5);

            Assert.That(game.SelectedRow, Is.EqualTo(PausePresenter.Quit), "deux lignes sous « Reprendre »");
        }

        // Retour arrière efface une lettre dans le champ et recule aussi d'une image dans le diaporama.
        [Test]
        public void Backspace_WhileTypingTheName_ReachesNoScreen()
        {
            using var game = new DeviceGame(Device.Keyboard);
            game.GoTo(Place.Name);
            game.MainMenu.SetName("Aldric");
            string state = game.State;

            game.Hold(Key.PreviousImage);
            game.Frame();

            Assert.That(game.LastActions, Is.Empty);
            Assert.That(game.State, Is.EqualTo(state));
            Assert.That(game.MainMenu.PlayerName, Is.EqualTo("Aldric"));
        }

        // À la manette, A valide dans ces écrans : seul B les ferme.
        [TestCase(Place.Shop)]
        [TestCase(Place.QuestBoard)]
        [TestCase(Place.Slideshow)]
        public void OnTheKeyboard_InteractClosesWhatItOpened(Place place)
        {
            using var game = new DeviceGame(Device.Keyboard);
            game.GoTo(place);

            game.Hold(Key.Interact);
            game.Frame(5);

            Assert.That(game.Flow.WorldAdvances, Is.True);
        }

        private static IEnumerable<Place> Screens() =>
            Enum.GetValues(typeof(Place)).Cast<Place>().Where(place => place != Place.World);
    }
}
