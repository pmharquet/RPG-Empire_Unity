using RpgEmpire.Runtime.Input;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    /// <summary>Un appui ne vaut que dans son mode et disparaît au changement de mode, comme en vrai.</summary>
    internal sealed class FakePlayerInput : IPlayerInput
    {
        private InputButtons _pressed;
        private NavigationDirection _navigation;
        private bool _textEntry;

        public InputMode Mode { get; private set; } = InputMode.None;

        public ScreenToggle Toggle { get; private set; }

        public bool UsesGamepad { get; set; }

        public int LabelsVersion { get; set; }

        public string KeyboardLabel { get; set; } = "clavier";

        public string GamepadLabel { get; set; } = "manette";

        /// <summary>Nombre de noms demandés.</summary>
        public int LabelReads { get; private set; }

        public bool TextEntry
        {
            get => _textEntry;
            set
            {
                _textEntry = value;
                Release();
            }
        }

        public NavigationDirection Navigation => Mode == InputMode.Interface ? _navigation : NavigationDirection.None;

        public bool SubmitPressed => InInterface(InputButtons.Confirm);

        public bool CancelPressed =>
            InInterface(InputButtons.Back)
            || (Toggle == ScreenToggle.Interact && InInterface(InputButtons.Interact))
            || (Toggle == ScreenToggle.Inventory && InInterface(InputButtons.Inventory))
            || (Toggle == ScreenToggle.Journal && InInterface(InputButtons.Journal));

        public bool NextTabPressed =>
            InInterface(InputButtons.NextTab)
            || (Toggle != ScreenToggle.Inventory && InInterface(InputButtons.Inventory));

        public bool PreviousTabPressed => InInterface(InputButtons.PreviousTab);

        public bool AcceptPressed => InInterface(InputButtons.Accept);

        public bool RefusePressed => InInterface(InputButtons.Refuse);

        public bool PreviousImagePressed => InInterface(InputButtons.PreviousImage);

        public bool InteractPressed => InGame(InputButtons.Interact);

        public bool InventoryPressed => InGame(InputButtons.Inventory);

        public bool JournalPressed => InGame(InputButtons.Journal);

        public bool PausePressed => InGame(InputButtons.Back);

        public Vector2 Move => default;

        public bool Sprint => false;

        public bool AttackPressed => false;

        public bool BlockPressed => false;

        public int WeaponSetPressed => 0;

        public int WeaponSetStep => 0;

        public bool DebugTogglePressed => false;

        public bool DebugHealPressed => false;

        public bool DebugHurtPressed => false;

        /// <summary>
        /// Touche physique : Back pour Échap, Interact pour F, Inventory pour E, NextTab pour RB, Journal pour G.
        /// </summary>
        public void Press(InputButtons button) => _pressed |= button;

        public void Press(NavigationDirection direction) => _navigation = direction;

        public void Release()
        {
            _pressed = InputButtons.None;
            _navigation = NavigationDirection.None;
        }

        public void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None)
        {
            Mode = mode;
            Toggle = toggle;
            _textEntry = false;
            Release();
        }

        public string GetLabel(InputButtons button, bool gamepad = false)
        {
            LabelReads++;
            return gamepad ? GamepadLabel : KeyboardLabel;
        }

        private bool InInterface(InputButtons button) => Mode == InputMode.Interface && (_pressed & button) != 0;

        private bool InGame(InputButtons button) => Mode == InputMode.Game && (_pressed & button) != 0;
    }
}
