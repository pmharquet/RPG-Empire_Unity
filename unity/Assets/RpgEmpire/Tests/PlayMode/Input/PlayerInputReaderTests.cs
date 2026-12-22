using System;
using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using Is = UnityEngine.TestTools.Constraints.Is;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RpgEmpire.Tests.PlayMode.Input
{
    /// <summary>
    /// Le vrai .inputactions importé, lu à travers un clavier, une souris et une manette simulés.
    /// Dans un [UnityTest], Press, Set et Release ne sont pris en compte qu'à l'image suivante.
    /// </summary>
    public sealed class PlayerInputReaderTests : InputTestFixture
    {
        private const int TimeLimitMs = 30000;

        private const string AssetPath = "Assets/RpgEmpire/Runtime/Input/RpgEmpire.inputactions";
        private const string JournalPath = "Assets/RpgEmpire/Content/UI/Quests/QuestJournal.uxml";

        private InputActionAsset _asset = null!;
        private PlayerInputReader _reader = null!;
        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private Gamepad _gamepad = null!;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _asset = LoadAsset();
            _reader = new PlayerInputReader(_asset);
        }

        public override void TearDown()
        {
            _reader?.Dispose();
            UnityEngine.Object.Destroy(_asset);
            base.TearDown();
        }

        [Test]
        [Timeout(TimeLimitMs)]
        public void LeFichierImporteContientLesTroisCartes()
        {
            Assert.That(_asset.FindActionMap("Jeu"), Is.Not.Null);
            Assert.That(_asset.FindActionMap("Interface"), Is.Not.Null);
            Assert.That(_asset.FindActionMap("Debug"), Is.Not.Null);
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LesQuatreTouchesDeDeplacementSontAuxPositionsWasd()
        {
            _reader.SwitchTo(InputMode.Game);
            var expected = new (KeyControl Key, Vector2 Move)[]
            {
                (_keyboard.wKey, Vector2.up), (_keyboard.aKey, Vector2.left),
                (_keyboard.sKey, Vector2.down), (_keyboard.dKey, Vector2.right),
                (_keyboard.upArrowKey, Vector2.up), (_keyboard.leftArrowKey, Vector2.left),
                (_keyboard.downArrowKey, Vector2.down), (_keyboard.rightArrowKey, Vector2.right)
            };

            foreach ((KeyControl key, Vector2 move) in expected)
            {
                yield return PressAndTick(key);
                Assert.That(_reader.Move, Is.EqualTo(move), key.name);
            }
        }

        /// <summary>Course tant que l'une des deux Maj est tenue, comme dans le Java (JOU-01).</summary>
        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator ChaqueMajFaitCourirTantQuElleEstTenue()
        {
            _reader.SwitchTo(InputMode.Game);
            foreach (KeyControl key in new[] { _keyboard.leftShiftKey, _keyboard.rightShiftKey })
            {
                Press(key);
                for (int frame = 0; frame < 2; frame++)
                {
                    yield return null;
                    _reader.Tick();
                    Assert.That(_reader.Sprint, Is.True, key.name);
                }

                Release(key);
                yield return null;
                _reader.Tick();
                Assert.That(_reader.Sprint, Is.False, key.name);
            }
        }

        /// <summary>L'état du clavier fait foi à chaque image, même si tout change entre deux d'entre elles.</summary>
        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator PasserDUneToucheALAutreNeLaisseRienDEnfonce([Values] bool overlapping)
        {
            _reader.SwitchTo(InputMode.Game);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.A));
            yield return null;
            _reader.Tick();
            Assert.That(_reader.Move, Is.EqualTo(Vector2.left));

            InputSystem.QueueStateEvent(_keyboard, overlapping ? new KeyboardState(Key.A, Key.S) : new KeyboardState());
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S));
            yield return null;
            _reader.Tick();
            Assert.That(_reader.Move, Is.EqualTo(Vector2.down));

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            _reader.Tick();
            Assert.That(_reader.Move, Is.EqualTo(Vector2.zero));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator EnAzertyLesPositionsRestentEtLesLibellesChangent()
        {
            UseAzerty();
            _reader.SwitchTo(InputMode.Game);

            yield return PressAndTick(_keyboard.wKey);
            Assert.That(_keyboard.wKey.displayName, Is.EqualTo("Z"));
            Assert.That(_reader.Move, Is.EqualTo(Vector2.up));

            Assert.That(_reader.GetLabel(InputButtons.PreviousTab), Is.EqualTo("A"));
            Assert.That(_reader.GetLabel(InputButtons.Weapon1), Is.EqualTo("&"));
            Assert.That(_reader.GetLabel(InputButtons.Interact), Is.EqualTo("F"));
        }

        [Test]
        [Timeout(TimeLimitMs)]
        public void EnQwertyLesLibellesSontCeuxDesTouches()
        {
            SetKeyInfo(Key.Q, "Q");
            SetKeyInfo(Key.E, "E");

            Assert.That(_reader.GetLabel(InputButtons.PreviousTab), Is.EqualTo("Q"));
            Assert.That(_reader.GetLabel(InputButtons.Inventory), Is.EqualTo("E"));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator UnAppuiNeVautQueLeTempsDUneFrame()
        {
            _reader.SwitchTo(InputMode.Game);
            Press(_mouse.leftButton);
            yield return null;
            _reader.Tick();
            Assert.That(_reader.AttackPressed, Is.True);

            yield return null;
            _reader.Tick();
            Assert.That(_reader.AttackPressed, Is.False);
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LaToucheQuiFermeUnEcranNAgitPasEnJeu()
        {
            _reader.SwitchTo(InputMode.Interface, ScreenToggle.Inventory);
            Press(_keyboard.eKey);
            yield return null;
            _reader.Tick();
            Assert.That(_reader.CancelPressed, Is.True);
            Assert.That(_reader.NextTabPressed, Is.False);

            _reader.SwitchTo(InputMode.Game);
            Assert.That(_reader.InventoryPressed, Is.False);

            // Toujours tenue à la frame suivante : ce n'est pas un nouvel appui.
            yield return null;
            _reader.Tick();
            Assert.That(_reader.InventoryPressed, Is.False);

            Release(_keyboard.eKey);
            yield return null;
            Press(_keyboard.eKey);
            yield return null;
            _reader.Tick();
            Assert.That(_reader.InventoryPressed, Is.True);
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LesTouchesTenuesALOuvertureDUnEcranNAgissentPasASaFermeture([Values] bool stillHeld)
        {
            _reader.SwitchTo(InputMode.Game);
            Press(_keyboard.wKey);
            Press(_mouse.leftButton);
            yield return null;
            _reader.Tick();
            Assume.That(_reader.Move, Is.EqualTo(Vector2.up));
            Assume.That(_reader.AttackPressed, Is.True);

            _reader.SwitchTo(InputMode.Interface, ScreenToggle.Inventory);
            Assert.That(_reader.Move, Is.EqualTo(Vector2.zero));
            yield return null;
            _reader.Tick();
            Assert.That(_reader.Move, Is.EqualTo(Vector2.zero));
            Assert.That(_reader.Navigation, Is.EqualTo(NavigationDirection.None));

            if (!stillHeld)
            {
                Release(_keyboard.wKey);
                Release(_mouse.leftButton);
                yield return null;
                _reader.Tick();
            }

            _reader.SwitchTo(InputMode.Game);
            yield return null;
            _reader.Tick();
            Assert.That(_reader.AttackPressed, Is.False);

            // Une touche encore enfoncée fait marcher, comme dans le Java, qui lit l'état du clavier.
            Assert.That(_reader.Move, Is.EqualTo(stillHeld ? Vector2.up : Vector2.zero));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LesTouchesRelacheesHorsDeLaFenetreNAgissentPlusAuRetour()
        {
            _reader.SwitchTo(InputMode.Game);
            Press(_keyboard.wKey);
            Press(_mouse.leftButton);
            yield return null;
            _reader.Tick();
            Assume.That(_reader.Move, Is.EqualTo(Vector2.up));

            // Relâchées dehors : le jeu n'en sait rien, il n'a que la perte puis le retour du focus.
            ChangeFocus(false);
            ChangeFocus(true);
            yield return new WaitForSecondsRealtime(FocusGuard.MutedSeconds + 0.05f);
            _reader.Tick();
            yield return new WaitForSecondsRealtime(FocusGuard.MutedSeconds + 0.05f);
            _reader.Tick();
            yield return null;
            _reader.Tick();
            Assert.That(_reader.Move, Is.EqualTo(Vector2.zero));
            Assert.That(_reader.AttackPressed, Is.False);

            yield return PressAndTick(_keyboard.wKey);
            Assert.That(_reader.Move, Is.EqualTo(Vector2.up), "le clavier répond de nouveau");
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LeClicQuiRendLeFocusNAttaquePas()
        {
            _reader.SwitchTo(InputMode.Game);
            ChangeFocus(false);
            yield return null;
            ChangeFocus(true);
            Press(_mouse.leftButton);
            yield return null;
            Assume.That(_mouse.leftButton.wasPressedThisFrame, Is.True, "le clic arrive bien au jeu");
            _reader.Tick();
            Assert.That(_reader.AttackPressed, Is.False);

            yield return new WaitForSecondsRealtime(FocusGuard.MutedSeconds + 0.05f);
            _reader.Tick();
            yield return null;
            _reader.Tick();
            Assert.That(_reader.AttackPressed, Is.False, "le bouton toujours tenu n'est pas un nouvel appui");

            Release(_mouse.leftButton);
            yield return null;
            _reader.Tick();
            yield return PressAndTick(_mouse.leftButton);
            Assert.That(_reader.AttackPressed, Is.True, "le clic suivant frappe");
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LaManetteJoue()
        {
            _reader.SwitchTo(InputMode.Game);

            Set(_gamepad.leftStick, Vector2.right);
            Press(_gamepad.buttonEast);
            Press(_gamepad.rightTrigger);
            yield return null;
            _reader.Tick();
            Assert.That(_reader.Move, Is.EqualTo(Vector2.right));
            Assert.That(_reader.Sprint, Is.True);
            Assert.That(_reader.AttackPressed, Is.True);

            yield return PressAndTick(_gamepad.leftTrigger);
            Assert.That(_reader.BlockPressed, Is.True);
            yield return PressAndTick(_gamepad.buttonSouth);
            Assert.That(_reader.InteractPressed, Is.True);
            yield return PressAndTick(_gamepad.buttonNorth);
            Assert.That(_reader.InventoryPressed, Is.True);
            yield return PressAndTick(_gamepad.selectButton);
            Assert.That(_reader.JournalPressed, Is.True);
            yield return PressAndTick(_gamepad.rightShoulder);
            Assert.That(_reader.WeaponSetStep, Is.EqualTo(1));
            yield return PressAndTick(_gamepad.leftShoulder);
            Assert.That(_reader.WeaponSetStep, Is.EqualTo(-1));
            yield return PressAndTick(_gamepad.rightStick.up);
            Assert.That(_reader.WeaponSetPressed, Is.EqualTo(2));
            yield return PressAndTick(_gamepad.startButton);
            Assert.That(_reader.PausePressed, Is.True);
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator UnGesteDuStickDroitNeChoisitQuUneArme()
        {
            _reader.SwitchTo(InputMode.Game);

            // Deux seuils franchis à la fois : la direction la plus marquée l'emporte.
            yield return TiltAndTick(new Vector2(-0.65f, 0.75f));
            Assert.That(_reader.WeaponSetPressed, Is.EqualTo(2));

            var roll = new[]
            {
                Vector2.up, new Vector2(0.7f, 0.7f), Vector2.right, Vector2.down, Vector2.left,
                new Vector2(-0.5f, 0f), Vector2.left
            };
            foreach (Vector2 tilt in roll)
            {
                yield return TiltAndTick(tilt);
                Assert.That(_reader.WeaponSetPressed, Is.Zero, tilt.ToString());
            }

            yield return TiltAndTick(Vector2.zero);
            yield return TiltAndTick(Vector2.left);
            Assert.That(_reader.WeaponSetPressed, Is.EqualTo(1));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LeDernierPeripheriqueUtiliseEstSuivi()
        {
            yield return PressAndTick(_gamepad.buttonNorth);
            Assert.That(_reader.UsesGamepad, Is.True);

            // Une seconde touche compte même si la première est encore tenue.
            Press(_keyboard.wKey);
            yield return null;
            _reader.Tick();
            Assert.That(_reader.UsesGamepad, Is.False);
            yield return TiltAndTick(Vector2.left);
            Assert.That(_reader.UsesGamepad, Is.True);
            yield return PressAndTick(_keyboard.fKey);
            Assert.That(_reader.UsesGamepad, Is.False);

            // Le stick revient au centre et y tremble.
            foreach (Vector2 rest in new[] { Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0f, -0.1f), new Vector2(0.3f, 0f) })
            {
                yield return TiltAndTick(rest);
                Assert.That(_reader.UsesGamepad, Is.False, rest.ToString());
            }

            yield return PressAndTick(_gamepad.dpad.up);
            Assert.That(_reader.UsesGamepad, Is.True);
            yield return PressAndTick(_mouse.rightButton);
            Assert.That(_reader.UsesGamepad, Is.False);
        }

        [Test]
        [Timeout(TimeLimitMs)]
        public void LesLibellesPortentLeNomGraveSurLaManette()
        {
            Assert.That(_reader.GetLabel(InputButtons.Accept, gamepad: true), Is.EqualTo("X"));
            Assert.That(_reader.GetLabel(InputButtons.Refuse, gamepad: true), Is.EqualTo("RT"));
            Assert.That(_reader.GetLabel(InputButtons.Attack, gamepad: true), Is.EqualTo("X"));
            Assert.That(_reader.GetLabel(InputButtons.Weapon1, gamepad: true), Is.EqualTo("SD gauche"));
            Assert.That(_reader.GetLabel(InputButtons.Weapon2, gamepad: true), Is.EqualTo("SD haut"));
            Assert.That(_reader.GetLabel(InputButtons.Weapon3, gamepad: true), Is.EqualTo("SD droite"));

            InputSystem.RemoveDevice(_gamepad);
            InputSystem.AddDevice<DualShockGamepad>();
            Assert.That(_reader.GetLabel(InputButtons.Accept, gamepad: true), Is.EqualTo("Carré"));
            Assert.That(_reader.GetLabel(InputButtons.Refuse, gamepad: true), Is.EqualTo("R2"));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LaPhraseDuJournalSuitUnChangementDeManette()
        {
            var hints = new KeyHints();
            VisualElement journal = LoadJournal();
            hints.Attach(journal);
            Label close = journal.Q<Label>("close");
            using var input = new UiInput(_reader, new GameFlow(new UiScreenStack()), _ => false, hints.Use);

            yield return PressAndTick(_gamepad.buttonNorth);
            input.Tick();
            Assert.That(close.text, Is.EqualTo("APPUYEZ SUR \"SELECT\" POUR FERMER"));

            // Ni touche ni clic entre les deux manettes : le dernier périphérique reste une manette.
            InputSystem.RemoveDevice(_gamepad);
            yield return null;
            _reader.Tick();
            input.Tick();
            InputSystem.AddDevice<DualShockGamepad>();
            yield return null;
            _reader.Tick();
            input.Tick();
            Assert.That(_reader.UsesGamepad, Is.True);
            Assert.That(close.text, Is.EqualTo("APPUYEZ SUR \"SHARE\" POUR FERMER"));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LaManetteNavigueDansLesEcrans()
        {
            _reader.SwitchTo(InputMode.Interface);

            yield return PressAndTick(_gamepad.dpad.down);
            Assert.That(_reader.Navigation, Is.EqualTo(NavigationDirection.Down));
            yield return PressAndTick(_gamepad.buttonSouth);
            Assert.That(_reader.SubmitPressed, Is.True);
            yield return PressAndTick(_gamepad.buttonWest);
            Assert.That(_reader.AcceptPressed, Is.True);
            yield return PressAndTick(_gamepad.rightTrigger);
            Assert.That(_reader.RefusePressed, Is.True);
            yield return PressAndTick(_gamepad.leftTrigger);
            Assert.That(_reader.PreviousImagePressed, Is.True);
            yield return PressAndTick(_gamepad.rightShoulder);
            Assert.That(_reader.NextTabPressed, Is.True);
            yield return PressAndTick(_gamepad.buttonEast);
            Assert.That(_reader.CancelPressed, Is.True);
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LireLesEntreesNAllouePas()
        {
            _reader.SwitchTo(InputMode.Game);
            Action read = ReadEverything;
            read();

            for (int frame = 0; frame < 10; frame++)
            {
                if (frame % 2 == 0)
                {
                    Press(_keyboard.wKey);
                    Press(_mouse.leftButton);
                }
                else
                {
                    Release(_keyboard.wKey);
                    Release(_mouse.leftButton);
                }

                yield return null;

                // Le premier passage de chaque chemin compile et remplit les caches d'Input System.
                if (frame >= 2)
                {
                    Assert.That(() => read(), Is.Not.AllocatingGCMemory(), $"frame {frame}");
                }
                else
                {
                    read();
                }
            }
        }

        private void ReadEverything()
        {
            _reader.Tick();
            _ = _reader.Move;
            _ = _reader.Sprint;
            _ = _reader.AttackPressed;
            _ = _reader.WeaponSetPressed;
            _ = _reader.WeaponSetStep;
            _ = _reader.Navigation;
            _ = _reader.CancelPressed;
            _ = _reader.NextTabPressed;
            _ = _reader.UsesGamepad;
        }

        /// <summary>Ce que Windows envoie à l'Input System et au jeu quand la fenêtre perd ou retrouve le focus.</summary>
        private void ChangeFocus(bool hasFocus)
        {
            ScheduleFocusChangedEvent(hasFocus);
            _reader.OnFocusChanged(hasFocus);
        }

        private IEnumerator PressAndTick(ButtonControl button)
        {
            Press(button);
            yield return null;
            _reader.Tick();
            Release(button);

            // Press recopie l'état des touches voisines : sans cette image, l'appui suivant renfoncerait celle-ci.
            yield return null;
        }

        private IEnumerator TiltAndTick(Vector2 tilt)
        {
            Set(_gamepad.rightStick, tilt);
            yield return null;
            _reader.Tick();
        }

        private void UseAzerty()
        {
            SetKeyInfo(Key.Q, "A");
            SetKeyInfo(Key.A, "Q");
            SetKeyInfo(Key.W, "Z");
            SetKeyInfo(Key.Z, "W");
            SetKeyInfo(Key.F, "F");
            SetKeyInfo(Key.Digit1, "&");
        }

        private static InputActionAsset LoadAsset()
        {
#if UNITY_EDITOR
            var imported = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.That(imported, Is.Not.Null, "Import de " + AssetPath);

            // Une copie : activer l'original laisserait ses cartes actives après le test.
            return UnityEngine.Object.Instantiate(imported);
#else
            Assert.Ignore("L'import se vérifie dans l'éditeur.");
            return null!;
#endif
        }

        private static VisualElement LoadJournal()
        {
#if UNITY_EDITOR
            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(JournalPath);
            Assert.That(template, Is.Not.Null, "Import de " + JournalPath);
            return template.Instantiate();
#else
            Assert.Ignore("L'import se vérifie dans l'éditeur.");
            return null!;
#endif
        }
    }
}
