using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI.Hud;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    internal sealed class FakeHudView : IPlayerStatusView, IZoneBannerView, INotificationView
    {
        public float HealthRatio { get; private set; }

        public string Weapon { get; private set; } = "";

        public string Zone { get; private set; } = "";

        public float ZoneOpacity { get; private set; }

        public List<string> Notifications { get; private set; } = new List<string>();

        public void RenderHealth(float ratio) => HealthRatio = ratio;

        public void RenderWeapon(string weaponId) => Weapon = weaponId;

        public void RenderZone(string name, float opacity)
        {
            Zone = name;
            ZoneOpacity = opacity;
        }

        public void RenderNotifications(IReadOnlyList<NotificationData> notifications) =>
            Notifications = notifications.Select(item => $"{item.Heading} {item.Text}".Trim()).ToList();
    }
}
