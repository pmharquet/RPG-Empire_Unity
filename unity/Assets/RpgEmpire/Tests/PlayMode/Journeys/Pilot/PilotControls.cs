namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Touches des gestes que le pilote fait de lui-même. Changer de jeu de commandes change de périphérique.</summary>
    public sealed class PilotControls
    {
        public static readonly PilotControls Keyboard = new PilotControls
        {
            Up = PhysicalKey.W,
            Down = PhysicalKey.S,
            Left = PhysicalKey.A,
            Right = PhysicalKey.D,
            Run = PhysicalKey.LeftShift,
            Interact = PhysicalKey.F,
            SkipIntro = PhysicalKey.Space,
            MenuDown = PhysicalKey.ArrowDown,
            Confirm = PhysicalKey.Enter,
            Accept = PhysicalKey.O,
            Refuse = PhysicalKey.N,
            PreviousImage = PhysicalKey.Backspace
        };

        public static readonly PilotControls Gamepad = new PilotControls
        {
            Up = PhysicalKey.PadUp,
            Down = PhysicalKey.PadDown,
            Left = PhysicalKey.PadLeft,
            Right = PhysicalKey.PadRight,
            Run = PhysicalKey.PadB,
            Interact = PhysicalKey.PadA,
            SkipIntro = PhysicalKey.PadA,
            MenuDown = PhysicalKey.PadDown,
            Confirm = PhysicalKey.PadA,
            Accept = PhysicalKey.PadX,
            Refuse = PhysicalKey.PadRightTrigger,
            PreviousImage = PhysicalKey.PadLeftTrigger
        };

        private PilotControls()
        {
        }

        public PhysicalKey Up { get; private set; }

        public PhysicalKey Down { get; private set; }

        public PhysicalKey Left { get; private set; }

        public PhysicalKey Right { get; private set; }

        public PhysicalKey Run { get; private set; }

        public PhysicalKey Interact { get; private set; }

        public PhysicalKey SkipIntro { get; private set; }

        public PhysicalKey MenuDown { get; private set; }

        /// <summary>Valider, réplique suivante, image suivante.</summary>
        public PhysicalKey Confirm { get; private set; }

        public PhysicalKey Accept { get; private set; }

        public PhysicalKey Refuse { get; private set; }

        public PhysicalKey PreviousImage { get; private set; }

        public PhysicalKey Towards(LookDirection direction)
        {
            switch (direction)
            {
                case LookDirection.Up: return Up;
                case LookDirection.Left: return Left;
                case LookDirection.Right: return Right;
                default: return Down;
            }
        }
    }
}
