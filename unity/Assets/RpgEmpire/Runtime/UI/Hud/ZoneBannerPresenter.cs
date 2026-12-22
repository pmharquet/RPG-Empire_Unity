using System;

namespace RpgEmpire.Runtime.UI.Hud
{
    /// <summary>
    /// Nom de la zone, affiché 3 s à l'entrée seulement (HUD-04). La zone courante est retenue à part du
    /// nom affiché : l'original confondait les deux et relançait la bannière sans fin (BUG-13).
    /// </summary>
    public sealed class ZoneBannerPresenter
    {
        public const float Duration = 3f;
        public const float FadeIn = 0.25f;
        public const float FadeOut = 0.5f;

        private readonly IZoneBannerView _view;
        private string? _currentZone;
        private string? _shownZone;
        private float _elapsed;
        private float _opacity;
        private float _initialOpacity;

        public ZoneBannerPresenter(IZoneBannerView view)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
        }

        /// <summary>À appeler à chaque frame ou à chaque changement, indifféremment.</summary>
        /// <param name="name">Nom de la zone du joueur, nul ou vide hors de toute zone.</param>
        public void SetZone(string? name)
        {
            string? zone = string.IsNullOrEmpty(name) ? null : name;
            if (zone == _currentZone)
            {
                return;
            }

            _currentZone = zone;

            // Un aller-retour sur la frontière ne relance pas la bannière encore visible.
            if (zone == null || zone == _shownZone)
            {
                return;
            }

            _shownZone = zone;
            _elapsed = 0f;
            _initialOpacity = _opacity;
            _view.RenderZone(zone, _opacity);
        }

        /// <summary>Nouvelle partie : la zone où elle commence s'annonce, même si l'ancienne y finissait.</summary>
        public void Clear()
        {
            if (_shownZone != null)
            {
                _view.RenderZone(_shownZone, 0f);
            }

            _currentZone = null;
            _shownZone = null;
            _opacity = 0f;
        }

        public void Tick(float deltaSeconds)
        {
            if (_shownZone == null)
            {
                return;
            }

            _elapsed += deltaSeconds;
            _opacity = Fade.Opacity(_elapsed, Duration, FadeIn, FadeOut, _initialOpacity);
            _view.RenderZone(_shownZone, _opacity);
            if (_elapsed >= Duration)
            {
                _shownZone = null;
            }
        }
    }
}
