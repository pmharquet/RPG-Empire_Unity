using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RpgEmpire.Runtime.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Chaque touche du pilote ressort du vrai <see cref="IPlayerInput"/>, par les liaisons du jeu.</summary>
    public sealed class VirtualHandsTests
    {
        private static readonly Dictionary<PhysicalKey, Func<IPlayerInput, bool>> InGame =
            new Dictionary<PhysicalKey, Func<IPlayerInput, bool>>
            {
                [PhysicalKey.W] = input => input.Move == Vector2.up,
                [PhysicalKey.A] = input => input.Move == Vector2.left,
                [PhysicalKey.S] = input => input.Move == Vector2.down,
                [PhysicalKey.D] = input => input.Move == Vector2.right,
                [PhysicalKey.LeftShift] = input => input.Sprint,
                [PhysicalKey.MouseLeft] = input => input.AttackPressed,
                [PhysicalKey.MouseRight] = input => input.BlockPressed,
                [PhysicalKey.Digit1] = input => input.WeaponSetPressed == 1,
                [PhysicalKey.Digit2] = input => input.WeaponSetPressed == 2,
                [PhysicalKey.Digit3] = input => input.WeaponSetPressed == 3,
                [PhysicalKey.F] = input => input.InteractPressed,
                [PhysicalKey.E] = input => input.InventoryPressed,
                [PhysicalKey.G] = input => input.JournalPressed,
                [PhysicalKey.Escape] = input => input.PausePressed,
                [PhysicalKey.PadUp] = input => input.Move == Vector2.up,
                [PhysicalKey.PadDown] = input => input.Move == Vector2.down,
                [PhysicalKey.PadLeft] = input => input.Move == Vector2.left,
                [PhysicalKey.PadRight] = input => input.Move == Vector2.right,
                [PhysicalKey.PadB] = input => input.Sprint,
                [PhysicalKey.PadA] = input => input.InteractPressed
            };

        private static readonly Dictionary<PhysicalKey, Func<IPlayerInput, bool>> InScreens =
            new Dictionary<PhysicalKey, Func<IPlayerInput, bool>>
            {
                [PhysicalKey.W] = input => input.Navigation == NavigationDirection.Up,
                [PhysicalKey.A] = input => input.Navigation == NavigationDirection.Left,
                [PhysicalKey.S] = input => input.Navigation == NavigationDirection.Down,
                [PhysicalKey.D] = input => input.Navigation == NavigationDirection.Right,
                [PhysicalKey.ArrowUp] = input => input.Navigation == NavigationDirection.Up,
                [PhysicalKey.ArrowDown] = input => input.Navigation == NavigationDirection.Down,
                [PhysicalKey.Enter] = input => input.SubmitPressed,
                [PhysicalKey.Space] = input => input.SubmitPressed,
                [PhysicalKey.Escape] = input => input.CancelPressed,
                [PhysicalKey.E] = input => input.NextTabPressed,
                [PhysicalKey.Q] = input => input.PreviousTabPressed,
                [PhysicalKey.O] = input => input.AcceptPressed,
                [PhysicalKey.N] = input => input.RefusePressed,
                [PhysicalKey.Backspace] = input => input.PreviousImagePressed,
                [PhysicalKey.PadUp] = input => input.Navigation == NavigationDirection.Up,
                [PhysicalKey.PadDown] = input => input.Navigation == NavigationDirection.Down,
                [PhysicalKey.PadA] = input => input.SubmitPressed,
                [PhysicalKey.PadX] = input => input.AcceptPressed,
                [PhysicalKey.PadRightTrigger] = input => input.RefusePressed,
                [PhysicalKey.PadLeftTrigger] = input => input.PreviousImagePressed
            };

        private InputActionAsset _asset = null!;
        private PlayerInputReader _reader = null!;
        private VirtualHands _hands = null!;

        private static IEnumerable<PhysicalKey> GameKeys => InGame.Keys;

        private static IEnumerable<PhysicalKey> ScreenKeys => InScreens.Keys;

        [SetUp]
        public void SetUp()
        {
            string bindings = Path.Combine(Application.dataPath, "RpgEmpire/Runtime/Input/RpgEmpire.inputactions");
            _asset = InputActionAsset.FromJson(File.ReadAllText(bindings));
            _reader = new PlayerInputReader(_asset);
            _hands = new VirtualHands();
        }

        [TearDown]
        public void TearDown()
        {
            _hands.Dispose();
            _reader.Dispose();
            Object.Destroy(_asset);
        }

        [UnityTest]
        public IEnumerator Key_IsReadInGame([ValueSource(nameof(GameKeys))] PhysicalKey key) =>
            CheckPress(InputMode.Game, key, InGame[key]);

        [UnityTest]
        public IEnumerator Key_IsReadInScreens([ValueSource(nameof(ScreenKeys))] PhysicalKey key) =>
            CheckPress(InputMode.Interface, key, InScreens[key]);

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator Letters_FillTheFieldThatHasTheKeyboard()
        {
            PanelSettings panel = Object.Instantiate(
                UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/Settings/GamePanel.asset"));
            var host = new GameObject("Champs");
            host.SetActive(false);
            UIDocument document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            host.SetActive(true);
            var field = new TextField();
            var other = new TextField();
            document.rootVisualElement.Add(other);
            document.rootVisualElement.Add(field);
            yield return null;
            Assert.That(_hands.CanType, Is.False, "avant que le champ prenne le clavier");
            Assert.That(() => _hands.Type('W'), Throws.InvalidOperationException);
            field.Focus();
            yield return null;
            Assert.That(_hands.CanType, Is.True, "une fois le clavier pris");

            foreach (char letter in "Wade 1")
            {
                _hands.Type(letter);
                yield return null;
            }

            string written = field.value;
            string elsewhere = other.value;
            Object.Destroy(host);
            Object.Destroy(panel);
            Assert.That(written, Is.EqualTo("Wade 1"));
            Assert.That(elsewhere, Is.Empty);
        }
#endif

        private IEnumerator CheckPress(InputMode mode, PhysicalKey key, Func<IPlayerInput, bool> isRead)
        {
            _reader.SwitchTo(mode);
            yield return null;
            _reader.Tick();
            Assert.That(isRead(_reader), Is.False, "avant l'appui");

            _hands.Press(key);
            yield return null;
            _reader.Tick();
            Assert.That(isRead(_reader), Is.True, "pendant l'appui");

            _hands.Release(key);
            yield return null;
            _reader.Tick();
            Assert.That(isRead(_reader), Is.False, "après le relâchement");
        }
    }
}
