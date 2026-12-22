using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Clavier, souris et manette virtuels. Le jeu les lit avec son propre <c>IPlayerInput</c>, liaisons réelles
    /// comprises. Les vrais périphériques sont coupés pendant le parcours, puis tout est remis en état par
    /// <see cref="Dispose"/>.
    /// </summary>
    internal sealed class VirtualHands : IGameHands, IDisposable
    {
        private static readonly Dictionary<PhysicalKey, Key> Keys = new Dictionary<PhysicalKey, Key>
        {
            [PhysicalKey.W] = Key.W,
            [PhysicalKey.A] = Key.A,
            [PhysicalKey.S] = Key.S,
            [PhysicalKey.D] = Key.D,
            [PhysicalKey.ArrowUp] = Key.UpArrow,
            [PhysicalKey.ArrowDown] = Key.DownArrow,
            [PhysicalKey.LeftShift] = Key.LeftShift,
            [PhysicalKey.Backspace] = Key.Backspace,
            [PhysicalKey.Digit1] = Key.Digit1,
            [PhysicalKey.Digit2] = Key.Digit2,
            [PhysicalKey.Digit3] = Key.Digit3,
            [PhysicalKey.E] = Key.E,
            [PhysicalKey.F] = Key.F,
            [PhysicalKey.G] = Key.G,
            [PhysicalKey.N] = Key.N,
            [PhysicalKey.O] = Key.O,
            [PhysicalKey.Q] = Key.Q,
            [PhysicalKey.Space] = Key.Space,
            [PhysicalKey.Enter] = Key.Enter,
            [PhysicalKey.Escape] = Key.Escape
        };

        private static readonly Dictionary<PhysicalKey, GamepadButton> PadButtons =
            new Dictionary<PhysicalKey, GamepadButton>
            {
                [PhysicalKey.PadUp] = GamepadButton.DpadUp,
                [PhysicalKey.PadDown] = GamepadButton.DpadDown,
                [PhysicalKey.PadLeft] = GamepadButton.DpadLeft,
                [PhysicalKey.PadRight] = GamepadButton.DpadRight,
                [PhysicalKey.PadA] = GamepadButton.South,
                [PhysicalKey.PadB] = GamepadButton.East,
                [PhysicalKey.PadX] = GamepadButton.West
            };

        private static readonly Dictionary<PhysicalKey, MouseButton> MouseButtons =
            new Dictionary<PhysicalKey, MouseButton>
            {
                [PhysicalKey.MouseLeft] = MouseButton.Left,
                [PhysicalKey.MouseRight] = MouseButton.Right
            };

        private readonly List<InputDevice> _disabled;
        private readonly InputSettings.BackgroundBehavior _backgroundBehavior;
        private readonly bool _runInBackground;
#if UNITY_EDITOR
        private readonly InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
#endif
        private readonly Keyboard _keyboard;
        private readonly Mouse _mouse;
        private readonly Gamepad _pad;
        private KeyboardState _keys;
        private MouseState _buttons;
        private GamepadState _padState;
        private Key? _typed;

        public VirtualHands()
        {
            _backgroundBehavior = InputSystem.settings.backgroundBehavior;
            _runInBackground = Application.runInBackground;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
#if UNITY_EDITOR
            _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _disabled = InputSystem.devices.Where(device => device.enabled).ToList();
            foreach (InputDevice device in _disabled)
            {
                InputSystem.DisableDevice(device);
            }

            _keyboard = InputSystem.AddDevice<Keyboard>("Clavier du pilote");
            _mouse = InputSystem.AddDevice<Mouse>("Souris du pilote");
            _pad = InputSystem.AddDevice<Gamepad>("Manette du pilote");

            // Dans un coin : un clic d'attaque ne doit viser aucun bouton d'un écran.
            _buttons.position = Vector2.one;
            InputSystem.QueueStateEvent(_mouse, _buttons);
        }

        public bool CanType => FindFocusedPanel() != null;

        public void Press(PhysicalKey key)
        {
            ReleaseTyped();
            Set(key, true);
        }

        public void Release(PhysicalKey key) => Set(key, false);

        /// <summary>La touche du caractère reste enfoncée jusqu'à la frappe suivante, comme en saisie rapide.</summary>
        public void Type(char character)
        {
            IPanel panel = FindFocusedPanel()
                ?? throw new InvalidOperationException($"« {character} » est perdu : aucun champ n'a le clavier.");
            ReleaseTyped();
            if (FindKey(character) is Key key)
            {
                _typed = key;
                SetKey(key, true);
            }

            // Un clavier virtuel ne passe pas par Windows, d'où les champs de texte de Unity tirent leurs caractères.
            // Sans cible, comme une vraie touche : le panneau la donne à la zone de saisie. focusedElement est le
            // champ qui l'entoure, où les lettres se perdent.
            using (KeyDownEvent typed = KeyDownEvent.GetPooled(character, KeyCode.None, EventModifiers.None))
            {
                panel.visualTree.SendEvent(typed);
            }
        }

        public void Dispose()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.RemoveDevice(_pad);
            foreach (InputDevice device in _disabled.Where(device => device.added))
            {
                InputSystem.EnableDevice(device);
            }

#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
#endif
            InputSystem.settings.backgroundBehavior = _backgroundBehavior;
            Application.runInBackground = _runInBackground;
        }

        private static Key? FindKey(char character)
        {
            char lower = char.ToLowerInvariant(character);
            if (lower >= 'a' && lower <= 'z')
            {
                return Key.A + (lower - 'a');
            }

            if (lower >= '1' && lower <= '9')
            {
                return Key.Digit1 + (lower - '1');
            }

            return lower == ' ' ? Key.Space : (Key?)null;
        }

        private void Set(PhysicalKey key, bool pressed)
        {
            if (MouseButtons.TryGetValue(key, out MouseButton button))
            {
                _buttons = _buttons.WithButton(button, pressed);
                InputSystem.QueueStateEvent(_mouse, _buttons);
            }
            else if (PadButtons.TryGetValue(key, out GamepadButton padButton))
            {
                _padState = _padState.WithButton(padButton, pressed);
                InputSystem.QueueStateEvent(_pad, _padState);
            }
            else if (key == PhysicalKey.PadLeftTrigger || key == PhysicalKey.PadRightTrigger)
            {
                // Les gâchettes sont des axes, hors du masque de boutons.
                float pull = pressed ? 1f : 0f;
                if (key == PhysicalKey.PadLeftTrigger)
                {
                    _padState.leftTrigger = pull;
                }
                else
                {
                    _padState.rightTrigger = pull;
                }

                InputSystem.QueueStateEvent(_pad, _padState);
            }
            else
            {
                SetKey(Keys[key], pressed);
            }
        }

        private void ReleaseTyped()
        {
            if (_typed is Key key)
            {
                _typed = null;
                SetKey(key, false);
            }
        }

        private void SetKey(Key key, bool pressed)
        {
            _keys.Set(key, pressed);
            InputSystem.QueueStateEvent(_keyboard, _keys);
        }

        private static IPanel? FindFocusedPanel() =>
            Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
                .Select(document => document.rootVisualElement?.panel)
                .FirstOrDefault(panel => panel?.focusController.focusedElement != null);
    }
}
