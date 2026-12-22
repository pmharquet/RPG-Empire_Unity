namespace RpgEmpire.Runtime.Input
{
    /// <summary>
    /// Retient si le joueur se sert de la manette ou du clavier et de la souris.
    /// Un stick ne compte que poussé franchement depuis le centre : au repos, son tremblement ne change rien.
    /// </summary>
    public sealed class LastDevice
    {
        /// <summary>Inclinaison d'un geste franc, égale au seuil d'appui d'Input System.</summary>
        public const float PushThreshold = 0.5f;

        private readonly StickGesture _push = new StickGesture();

        public bool UsesGamepad { get; private set; }

        /// <param name="keyOrClick">Une touche ou un bouton de souris vient d'être enfoncé.</param>
        /// <param name="gamepadButton">Un bouton de manette vient d'être enfoncé.</param>
        /// <param name="stickTilt">Inclinaison du stick le plus poussé, de 0 à 1.</param>
        public void Follow(bool keyOrClick, bool gamepadButton, float stickTilt)
        {
            _push.Follow(stickTilt);
            bool pushed = stickTilt >= PushThreshold && _push.TryBegin();

            if (keyOrClick)
            {
                UsesGamepad = false;
            }
            else if (gamepadButton || pushed)
            {
                UsesGamepad = true;
            }
        }
    }
}
