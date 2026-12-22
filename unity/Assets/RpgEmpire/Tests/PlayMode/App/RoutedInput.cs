using RpgEmpire.Runtime.Input;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Vrai routage des entrées, comme PlayerInputReader, mais les touches et le numéro de l'image viennent du test.
    /// </summary>
    internal sealed class RoutedInput : IPlayerInput
    {
        private readonly InputRouter _router = new InputRouter();
        private int _frame;

        public InputMode Mode => _router.Mode;

        public bool TextEntry
        {
            get => _router.TextEntry;
            set => _router.SetTextEntry(value, _frame);
        }

        public Vector2 Move => new Vector2(_router.MoveX, _router.MoveY);

        public bool Sprint => _router.Sprint;

        public bool AttackPressed => _router.WasPressed(InputButtons.Attack);

        public bool BlockPressed => _router.WasPressed(InputButtons.Block);

        public int WeaponSetPressed => _router.WasPressed(InputButtons.Weapon3) ? 3 : 0;

        public int WeaponSetStep => 0;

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

        public bool DebugTogglePressed => false;

        public bool DebugHealPressed => false;

        public bool DebugHurtPressed => false;

        public void Tick(InputSample sample) => _router.Tick(++_frame, sample);

        public void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None) =>
            _router.SwitchTo(mode, toggle, _frame);

        /// <summary>Constante : écrire le nom du bouton allouerait, et fausserait la mesure du jeu.</summary>
        public string GetLabel(InputButtons button, bool gamepad = false) => "F";
    }
}
