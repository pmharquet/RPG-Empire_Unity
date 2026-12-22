using System;
using UnityEngine;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Écarte les clics qui visaient l'écran précédent. Des appuis rapprochés au même endroit forment une suite :
    /// elle est perdue dès qu'un écran s'ouvre ou se ferme. Sur un écran qui le demande, seul le premier clic
    /// d'une suite agit.
    /// </summary>
    public sealed class ClickFilter
    {
        /// <summary>Durée d'un double-clic sous Windows.</summary>
        private const long SeriesMilliseconds = 500;

        /// <summary>Bien moins qu'une ligne de menu : viser la ligne voisine commence une autre suite.</summary>
        private const float SeriesDistance = 10f;

        private readonly UiScreenStack _screens;
        private bool _isStarted;
        private bool _isRepeated;
        private long _lastPress;
        private Vector2 _lastPosition;
        private int _changeCount;

        public ClickFilter(UiScreenStack screens)
        {
            _screens = screens ?? throw new ArgumentNullException(nameof(screens));
        }

        /// <summary>À appeler à chaque appui, avant que l'écran ne le reçoive.</summary>
        /// <param name="milliseconds">Heure de l'appui, depuis une origine quelconque mais fixe.</param>
        /// <param name="position">En pixels de l'interface.</param>
        public void Press(long milliseconds, Vector2 position)
        {
            _isRepeated = _isStarted
                && milliseconds - _lastPress <= SeriesMilliseconds
                && (position - _lastPosition).sqrMagnitude <= SeriesDistance * SeriesDistance;
            if (!_isRepeated)
            {
                _changeCount = _screens.ChangeCount;
            }

            _isStarted = true;
            _lastPress = milliseconds;
            _lastPosition = position;
        }

        /// <summary>
        /// Perd l'appui en cours, qui n'a fait que rendre le focus à la fenêtre. Il ne compte dans aucune suite : le
        /// clic suivant agit, même aussitôt.
        /// </summary>
        public void Discard() => _isStarted = false;

        /// <summary>Vrai si le clic qui finit le dernier appui peut agir.</summary>
        public bool Accepts() =>
            _isStarted
            && _changeCount == _screens.ChangeCount
            && !(_isRepeated && _screens.Current is UiScreen { IgnoresRepeatedClicks: true });
    }
}
