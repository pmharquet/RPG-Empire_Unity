using System;

namespace RpgEmpire.Runtime.Input
{
    /// <summary>
    /// Attribue les entrées d'une frame au jeu ou à l'interface.
    /// Un changement de mode vide la frame en cours : la touche qui ferme un écran
    /// ne peut donc pas déclencher aussi une action de jeu, quel que soit l'ordre des lecteurs.
    /// </summary>
    public sealed class InputRouter
    {
        private const float PressThreshold = 0.5f;
        private const float ReleaseThreshold = 0.35f;

        private const InputButtons GameButtons =
            InputButtons.Attack | InputButtons.Block |
            InputButtons.Weapon1 | InputButtons.Weapon2 | InputButtons.Weapon3 |
            InputButtons.NextWeapon | InputButtons.PreviousWeapon |
            InputButtons.Interact | InputButtons.Inventory | InputButtons.Journal | InputButtons.Pause |
            InputButtons.DebugHeal | InputButtons.DebugHurt;

        private const InputButtons InterfaceButtons =
            InputButtons.Confirm | InputButtons.Use | InputButtons.Back |
            InputButtons.NextTab | InputButtons.PreviousTab |
            InputButtons.CloseInteract | InputButtons.CloseInventory | InputButtons.CloseJournal |
            InputButtons.Accept | InputButtons.Refuse | InputButtons.PreviousImage;

        private const InputButtons TextButtons = InputButtons.Confirm | InputButtons.Back;

        private int _tickedFrame = -1;
        private int _mutedFrame = -1;
        private bool _textEntry;
        private InputButtons _pressed;
        private NavigationDirection _heldDirection;

        public InputMode Mode { get; private set; } = InputMode.None;

        public ScreenToggle Toggle { get; private set; }

        public bool TextEntry => _textEntry;

        public float MoveX { get; private set; }

        public float MoveY { get; private set; }

        public bool Sprint { get; private set; }

        public NavigationDirection Navigation { get; private set; }

        /// <summary>Prend en compte une frame. Un second appel dans la même frame est ignoré.</summary>
        public void Tick(int frame, in InputSample sample)
        {
            if (frame == _tickedFrame)
            {
                return;
            }

            _tickedFrame = frame;
            Clear();

            // La direction tenue est suivie dans tous les modes : ouvrir un écran en marchant
            // ne déplace pas la sélection.
            NavigationDirection previous = _heldDirection;
            _heldDirection = ReadDirection(sample.NavigateX, sample.NavigateY, previous);

            if (frame == _mutedFrame)
            {
                return;
            }

            _pressed = sample.Pressed & AllowedButtons();

            if (Mode == InputMode.Game)
            {
                MoveX = sample.MoveX;
                MoveY = sample.MoveY;
                Sprint = sample.Sprint;
            }
            else if (Mode == InputMode.Interface && !_textEntry && _heldDirection != previous)
            {
                Navigation = _heldDirection;
            }
        }

        public void SwitchTo(InputMode mode, ScreenToggle toggle, int frame)
        {
            Mode = mode;
            Toggle = mode == InputMode.Interface ? toggle : ScreenToggle.None;
            _textEntry = false;
            Mute(frame);
        }

        /// <summary>Pendant une saisie de texte, seuls Entrée et Échap restent actifs.</summary>
        public void SetTextEntry(bool active, int frame)
        {
            if (active && Mode != InputMode.Interface)
            {
                throw new InvalidOperationException("La saisie de texte exige le mode Interface.");
            }

            if (_textEntry != active)
            {
                _textEntry = active;
                Mute(frame);
            }
        }

        /// <summary>Ignore les appuis et le déplacement de cette frame. Une touche tenue agit à la suivante.</summary>
        public void Mute(int frame)
        {
            _mutedFrame = frame;
            Clear();
        }

        public bool WasPressed(InputButtons anyOf) => (_pressed & anyOf) != 0;

        /// <summary>Échap, ou la touche qui a ouvert l'écran.</summary>
        public bool CancelPressed => WasPressed(InputButtons.Back | ToggleButton());

        /// <summary>E change d'onglet, sauf dans un écran que E referme.</summary>
        public bool NextTabPressed =>
            WasPressed(InputButtons.NextTab) &&
            !(Toggle == ScreenToggle.Inventory && WasPressed(InputButtons.CloseInventory));

        private InputButtons ToggleButton()
        {
            switch (Toggle)
            {
                case ScreenToggle.Interact: return InputButtons.CloseInteract;
                case ScreenToggle.Inventory: return InputButtons.CloseInventory;
                case ScreenToggle.Journal: return InputButtons.CloseJournal;
                default: return InputButtons.None;
            }
        }

        private InputButtons AllowedButtons()
        {
            switch (Mode)
            {
                case InputMode.Game: return GameButtons | InputButtons.DebugToggle;
                case InputMode.Interface: return (_textEntry ? TextButtons : InterfaceButtons) | InputButtons.DebugToggle;
                default: return InputButtons.DebugToggle;
            }
        }

        private void Clear()
        {
            _pressed = InputButtons.None;
            MoveX = 0f;
            MoveY = 0f;
            Sprint = false;
            Navigation = NavigationDirection.None;
        }

        private static NavigationDirection ReadDirection(float x, float y, NavigationDirection held)
        {
            // Hystérésis : un stick au bord du seuil ne répète pas l'appui.
            if (held != NavigationDirection.None && Along(x, y, held) >= ReleaseThreshold &&
                Math.Max(Math.Abs(x), Math.Abs(y)) - Along(x, y, held) < 0.2f)
            {
                return held;
            }

            if (Math.Max(Math.Abs(x), Math.Abs(y)) < PressThreshold)
            {
                return NavigationDirection.None;
            }

            if (Math.Abs(y) >= Math.Abs(x))
            {
                return y > 0f ? NavigationDirection.Up : NavigationDirection.Down;
            }

            return x > 0f ? NavigationDirection.Right : NavigationDirection.Left;
        }

        private static float Along(float x, float y, NavigationDirection direction)
        {
            switch (direction)
            {
                case NavigationDirection.Up: return y;
                case NavigationDirection.Down: return -y;
                case NavigationDirection.Left: return -x;
                case NavigationDirection.Right: return x;
                default: return 0f;
            }
        }
    }
}
