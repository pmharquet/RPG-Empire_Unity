using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;

namespace RpgEmpire.Runtime.Input
{
    /// <summary>
    /// Lit RpgEmpire.inputactions. La boucle de jeu l'instancie, le transmet sous forme d'<see cref="IPlayerInput"/>
    /// et appelle <see cref="Tick"/> au début de chaque Update.
    /// </summary>
    public sealed class PlayerInputReader : IPlayerInput, IDisposable
    {
        public const string KeyboardGroup = "Clavier";
        public const string GamepadGroup = "Manette";

        private static readonly (InputButtons Button, string Path)[] ButtonPaths =
        {
            (InputButtons.Attack, "Jeu/Attaque"),
            (InputButtons.Block, "Jeu/Blocage"),
            (InputButtons.Weapon1, "Jeu/Arme1"),
            (InputButtons.Weapon2, "Jeu/Arme2"),
            (InputButtons.Weapon3, "Jeu/Arme3"),
            (InputButtons.NextWeapon, "Jeu/ArmeSuivante"),
            (InputButtons.PreviousWeapon, "Jeu/ArmePrecedente"),
            (InputButtons.Interact, "Jeu/Interagir"),
            (InputButtons.Inventory, "Jeu/Inventaire"),
            (InputButtons.Journal, "Jeu/Journal"),
            (InputButtons.Pause, "Jeu/Pause"),
            (InputButtons.Confirm, "Interface/Valider"),
            (InputButtons.Use, "Interface/Utiliser"),
            (InputButtons.Back, "Interface/Retour"),
            (InputButtons.NextTab, "Interface/OngletSuivant"),
            (InputButtons.PreviousTab, "Interface/OngletPrecedent"),
            (InputButtons.CloseInteract, "Interface/RefermerInteraction"),
            (InputButtons.CloseInventory, "Interface/RefermerInventaire"),
            (InputButtons.CloseJournal, "Interface/RefermerJournal"),
            (InputButtons.Accept, "Interface/Accepter"),
            (InputButtons.Refuse, "Interface/Refuser"),
            (InputButtons.PreviousImage, "Interface/ImagePrecedente"),
            (InputButtons.DebugToggle, "Debug/Basculer"),
            (InputButtons.DebugHeal, "Debug/AjouterVie"),
            (InputButtons.DebugHurt, "Debug/RetirerVie")
        };

        private readonly InputActionAsset _asset;
        private readonly InputAction[] _buttons = new InputAction[ButtonPaths.Length];
        private readonly InputAction _move;
        private readonly InputAction _sprint;
        private readonly InputAction _navigate;
        private readonly InputRouter _router = new InputRouter();
        private readonly StickGesture _stickGesture = new StickGesture();
        private readonly LastDevice _lastDevice = new LastDevice();
        private readonly FocusGuard _focus = new FocusGuard();
        private StickControl? _tiltedStick;

        public PlayerInputReader(InputActionAsset asset)
        {
            _asset = asset != null ? asset : throw new ArgumentNullException(nameof(asset));
            _move = asset.FindAction("Jeu/Deplacement", throwIfNotFound: true);
            _sprint = asset.FindAction("Jeu/Course", throwIfNotFound: true);
            _navigate = asset.FindAction("Interface/Naviguer", throwIfNotFound: true);

            for (int i = 0; i < ButtonPaths.Length; i++)
            {
                _buttons[i] = asset.FindAction(ButtonPaths[i].Path, throwIfNotFound: true);
            }

            // Les cartes restent toutes actives : c'est le routeur qui choisit le destinataire,
            // ce qui évite qu'une touche tenue soit relue comme un appui à l'activation d'une carte.
            asset.Enable();
            Application.focusChanged += OnFocusChanged;
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        public InputMode Mode => _router.Mode;

        public bool TextEntry
        {
            get => _router.TextEntry;
            set => _router.SetTextEntry(value, Time.frameCount);
        }

        public bool UsesGamepad => _lastDevice.UsesGamepad;

        public int LabelsVersion { get; private set; }

        public Vector2 Move => new Vector2(_router.MoveX, _router.MoveY);

        public bool Sprint => _router.Sprint;

        public bool AttackPressed => _router.WasPressed(InputButtons.Attack);

        public bool BlockPressed => _router.WasPressed(InputButtons.Block);

        public int WeaponSetPressed
        {
            get
            {
                if (_router.WasPressed(InputButtons.Weapon1)) return 1;
                if (_router.WasPressed(InputButtons.Weapon2)) return 2;
                return _router.WasPressed(InputButtons.Weapon3) ? 3 : 0;
            }
        }

        public int WeaponSetStep =>
            (_router.WasPressed(InputButtons.NextWeapon) ? 1 : 0) -
            (_router.WasPressed(InputButtons.PreviousWeapon) ? 1 : 0);

        public bool InteractPressed => _router.WasPressed(InputButtons.Interact);

        public bool InventoryPressed => _router.WasPressed(InputButtons.Inventory);

        public bool JournalPressed => _router.WasPressed(InputButtons.Journal);

        public bool PausePressed => _router.WasPressed(InputButtons.Pause);

        public NavigationDirection Navigation => _router.Navigation;

        public bool SubmitPressed => _router.WasPressed(InputButtons.Confirm | InputButtons.Use);

        public bool CancelPressed => _router.CancelPressed;

        public bool NextTabPressed => _router.NextTabPressed;

        public bool PreviousTabPressed => _router.WasPressed(InputButtons.PreviousTab);

        public bool AcceptPressed => _router.WasPressed(InputButtons.Accept);

        public bool RefusePressed => _router.WasPressed(InputButtons.Refuse);

        public bool PreviousImagePressed => _router.WasPressed(InputButtons.PreviousImage);

        public bool DebugTogglePressed => _router.WasPressed(InputButtons.DebugToggle);

        public bool DebugHealPressed => _router.WasPressed(InputButtons.DebugHeal);

        public bool DebugHurtPressed => _router.WasPressed(InputButtons.DebugHurt);

        public void Tick()
        {
            _lastDevice.Follow(KeyOrClickPressed(), GamepadButtonPressed(), StrongestTilt());

            InputButtons pressed = ReadButtons();
            Vector2 move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            Vector2 navigate = _navigate.ReadValue<Vector2>();
            if (_focus.Mutes(Time.unscaledTimeAsDouble))
            {
                _router.Mute(Time.frameCount);
            }

            _router.Tick(
                Time.frameCount,
                new InputSample(pressed, move.x, move.y, _sprint.IsPressed(), navigate.x, navigate.y));
        }

        public void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None) =>
            _router.SwitchTo(mode, toggle, Time.frameCount);

        public string GetLabel(InputButtons button, bool gamepad = false)
        {
            for (int i = 0; i < ButtonPaths.Length; i++)
            {
                if (ButtonPaths[i].Button == button)
                {
                    return FirstLabel(_buttons[i], gamepad ? GamepadGroup : KeyboardGroup);
                }
            }

            throw new ArgumentOutOfRangeException(nameof(button), button, "Un seul bouton attendu.");
        }

        /// <summary>Branché sur <c>Application.focusChanged</c> ; public pour les tests, sans fenêtre à quitter.</summary>
        public void OnFocusChanged(bool hasFocus) => _focus.OnFocusChanged(hasFocus);

        public void Dispose()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            Application.focusChanged -= OnFocusChanged;
            _asset.Disable();
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change) => LabelsVersion++;

        private InputButtons ReadButtons()
        {
            InputButtons pressed = InputButtons.None;
            InputButtons tilted = InputButtons.None;
            float strongest = -1f;
            _stickGesture.Follow(StickTilt());

            for (int i = 0; i < _buttons.Length; i++)
            {
                if (!_buttons[i].WasPressedThisFrame())
                {
                    continue;
                }

                if (!(_buttons[i].activeControl?.parent is StickControl stick))
                {
                    pressed |= ButtonPaths[i].Button;
                    continue;
                }

                // Une diagonale franchit deux seuils à la fois : la direction la plus marquée l'emporte.
                float strength = _buttons[i].GetControlMagnitude();
                if (strength > strongest)
                {
                    strongest = strength;
                    tilted = ButtonPaths[i].Button;
                    _tiltedStick = stick;
                }
            }

            return tilted != InputButtons.None && _stickGesture.TryBegin() ? pressed | tilted : pressed;
        }

        private static string FirstLabel(InputAction action, string group)
        {
            InputBinding mask = InputBinding.MaskByGroup(group);
            for (int i = 0; i < action.bindings.Count; i++)
            {
                if (mask.Matches(action.bindings[i]))
                {
                    string name = action.GetBindingDisplayString(
                        i, out _, out string? controlPath, InputBinding.DisplayStringOptions.DontIncludeInteractions);
                    return BindingLabels.ToFrench(controlPath, name);
                }
            }

            return string.Empty;
        }

        private static bool KeyOrClickPressed()
        {
            Mouse? mouse = Mouse.current;
            if (mouse != null &&
                (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                 mouse.middleButton.wasPressedThisFrame || mouse.forwardButton.wasPressedThisFrame ||
                 mouse.backButton.wasPressedThisFrame))
            {
                return true;
            }

            Keyboard? keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.wasUpdatedThisFrame)
            {
                return false;
            }

            // Pas anyKey : il ne signale pas une seconde touche enfoncée pendant que la première est tenue.
            ReadOnlyArray<KeyControl> keys = keyboard.allKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] != null && keys[i].wasPressedThisFrame)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool GamepadButtonPressed()
        {
            ReadOnlyArray<Gamepad> gamepads = Gamepad.all;
            for (int i = 0; i < gamepads.Count; i++)
            {
                Gamepad pad = gamepads[i];
                if (pad.wasUpdatedThisFrame &&
                    (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                     pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                     pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                     pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame ||
                     pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
                     pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame ||
                     pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                     pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame))
                {
                    return true;
                }
            }

            return false;
        }

        private static float StrongestTilt()
        {
            float strongest = 0f;
            ReadOnlyArray<Gamepad> gamepads = Gamepad.all;
            for (int i = 0; i < gamepads.Count; i++)
            {
                strongest = Mathf.Max(strongest, gamepads[i].leftStick.ReadValue().magnitude);
                strongest = Mathf.Max(strongest, gamepads[i].rightStick.ReadValue().magnitude);
            }

            return strongest;
        }

        /// <summary>Une manette débranchée compte comme un stick au centre.</summary>
        private float StickTilt() =>
            _tiltedStick != null && _tiltedStick.device.added ? _tiltedStick.ReadValue().magnitude : 0f;
    }
}
