namespace RpgEmpire.Runtime.Input
{
    /// <summary>
    /// Écarte l'appui qui ne fait que ramener le joueur dans la fenêtre : le clic qui lui rend le focus ne doit
    /// ni frapper, ni choisir une ligne.
    /// </summary>
    public sealed class FocusGuard
    {
        /// <summary>Trop court pour qu'un joueur revenu au clavier ait déjà voulu frapper.</summary>
        public const float MutedSeconds = 0.1f;

        // La première image après une absence peut être longue : le clic arrive alors à la suivante.
        private const int MutedFrames = 2;

        private bool _returned;
        private int _framesLeft;
        private double _mutedUntil = double.NegativeInfinity;

        /// <summary>À brancher sur <c>Application.focusChanged</c>.</summary>
        public void OnFocusChanged(bool hasFocus) => _returned = hasFocus;

        /// <summary>À appeler une fois par image. Vrai si les appuis de cette image sont à ignorer.</summary>
        /// <param name="now">Temps réel, en secondes. Le délai part de la première image après le retour.</param>
        public bool Mutes(double now)
        {
            if (_returned)
            {
                _returned = false;
                _framesLeft = MutedFrames;
                _mutedUntil = now + MutedSeconds;
            }

            if (_framesLeft > 0)
            {
                _framesLeft--;
                return true;
            }

            return now < _mutedUntil;
        }
    }
}
