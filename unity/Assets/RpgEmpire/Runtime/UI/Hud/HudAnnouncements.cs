using System;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Hud
{
    /// <summary>
    /// Fait avancer la bannière et les notifications tant qu'aucun écran ne les couvre : une annonce ne vieillit que
    /// lorsqu'elle est lisible. Celle d'une quête acceptée au tableau paraît donc à sa fermeture ; d'ici là, comme
    /// dans le Java, la quête quitte la liste aussitôt.
    /// </summary>
    public sealed class HudAnnouncements
    {
        private readonly UiScreenStack _screens;
        private readonly ZoneBannerPresenter _zoneBanner;
        private readonly NotificationPresenter _notifications;

        public HudAnnouncements(
            UiScreenStack screens, ZoneBannerPresenter zoneBanner, NotificationPresenter notifications)
        {
            _screens = screens ?? throw new ArgumentNullException(nameof(screens));
            _zoneBanner = zoneBanner ?? throw new ArgumentNullException(nameof(zoneBanner));
            _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
        }

        /// <summary>À appeler à chaque frame, écran ouvert ou non.</summary>
        public void Tick(float deltaSeconds)
        {
            if (_screens.Current != null)
            {
                return;
            }

            _zoneBanner.Tick(deltaSeconds);
            _notifications.Tick(deltaSeconds);
        }
    }
}
