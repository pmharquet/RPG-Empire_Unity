using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI.Hud;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    internal sealed class FakeHudView : IPlayerStatusView, IZoneBannerView, INotificationView
    {
        public List<float> HealthRatios { get; } = new List<float>();

        public List<string> Weapons { get; } = new List<string>();

        public string? Zone { get; private set; }

        public float ZoneOpacity { get; private set; }

        public List<NotificationData> Notifications { get; private set; } = new List<NotificationData>();

        public void RenderHealth(float ratio) => HealthRatios.Add(ratio);

        public void RenderWeapon(string weaponId) => Weapons.Add(weaponId);

        public void RenderZone(string name, float opacity)
        {
            Zone = name;
            ZoneOpacity = opacity;
        }

        public void RenderNotifications(IReadOnlyList<NotificationData> notifications) =>
            Notifications = notifications.ToList();
    }
}
