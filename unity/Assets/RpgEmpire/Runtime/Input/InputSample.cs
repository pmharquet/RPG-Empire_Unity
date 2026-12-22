namespace RpgEmpire.Runtime.Input
{
    /// <summary>État brut des périphériques pour une frame, toutes cartes confondues.</summary>
    public readonly struct InputSample
    {
        public InputSample(
            InputButtons pressed,
            float moveX = 0f,
            float moveY = 0f,
            bool sprint = false,
            float navigateX = 0f,
            float navigateY = 0f)
        {
            Pressed = pressed;
            MoveX = moveX;
            MoveY = moveY;
            Sprint = sprint;
            NavigateX = navigateX;
            NavigateY = navigateY;
        }

        /// <summary>Boutons enfoncés pendant cette frame (front montant).</summary>
        public InputButtons Pressed { get; }

        public float MoveX { get; }

        public float MoveY { get; }

        public bool Sprint { get; }

        public float NavigateX { get; }

        public float NavigateY { get; }
    }
}
