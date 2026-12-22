using System.Collections.Generic;

namespace RpgEmpire.Runtime.UI.Hud
{
    public interface IPlayerStatusView
    {
        /// <param name="ratio">De 0 à 1.</param>
        void RenderHealth(float ratio);

        /// <param name="weaponId">Identifiant d'outil en minuscules, vide pour aucune icône.</param>
        void RenderWeapon(string weaponId);
    }

    public interface IZoneBannerView
    {
        /// <param name="opacity">0 masque la bannière.</param>
        void RenderZone(string name, float opacity);
    }

    public interface INotificationView
    {
        /// <summary>Notifications affichées, de la plus ancienne à la plus récente.</summary>
        void RenderNotifications(IReadOnlyList<NotificationData> notifications);
    }
}
