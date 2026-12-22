using RpgEmpire.Runtime.Input;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>Touches tenues par un test, en mode Jeu.</summary>
    internal sealed class HeldInput : IPlayerInput
    {
        public InputMode Mode { get; private set; } = InputMode.Game;

        public bool TextEntry { get; set; }

        public Vector2 Move { get; set; }

        public bool Sprint { get; set; }

        public bool AttackPressed { get; set; }

        public bool BlockPressed { get; set; }

        public int WeaponSetPressed => 0;

        public int WeaponSetStep => 0;

        public bool InteractPressed => false;

        public bool InventoryPressed => false;

        public bool JournalPressed => false;

        public bool PausePressed => false;

        public NavigationDirection Navigation => NavigationDirection.None;

        public bool SubmitPressed => false;

        public bool CancelPressed => false;

        public bool NextTabPressed => false;

        public bool PreviousTabPressed => false;

        public bool AcceptPressed => false;

        public bool RefusePressed => false;

        public bool PreviousImagePressed => false;

        public bool DebugTogglePressed => false;

        public bool DebugHealPressed => false;

        public bool DebugHurtPressed => false;

        public void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None) => Mode = mode;

        public string GetLabel(InputButtons button, bool gamepad = false) => button.ToString();
    }
}
