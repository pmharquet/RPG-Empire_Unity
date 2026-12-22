using System.Collections.Generic;
using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Hud
{
    /// <summary>Partie du HUD fixe à l'écran (Hud.uxml).</summary>
    public sealed class HudView : IPlayerStatusView, IZoneBannerView, INotificationView
    {
        private const string WeaponClassPrefix = "rpg-hud__weapon--";
        private const string QuestClass = "rpg-toast--quest";

        private readonly VisualElement _healthFill;
        private readonly VisualElement _weapon;
        private readonly VisualElement _banner;
        private readonly Label _bannerName;
        private readonly VisualElement _notifications;
        private readonly List<Toast> _toasts = new List<Toast>();
        private string? _weaponClass;

        public HudView(VisualElement root)
        {
            _healthFill = root.Require<VisualElement>("health-fill");
            _weapon = root.Require<VisualElement>("weapon");
            _banner = root.Require<VisualElement>("zone-banner");
            _bannerName = root.Require<Label>("zone-name");
            _notifications = root.Require<VisualElement>("notifications");
        }

        public void RenderHealth(float ratio) => _healthFill.style.width = Length.Percent(100f * ratio);

        public void RenderWeapon(string weaponId)
        {
            if (_weaponClass != null)
            {
                _weapon.RemoveFromClassList(_weaponClass);
            }

            _weaponClass = weaponId.Length == 0 ? null : WeaponClassPrefix + weaponId;
            if (_weaponClass != null)
            {
                _weapon.AddToClassList(_weaponClass);
            }
        }

        public void RenderZone(string name, float opacity)
        {
            _bannerName.text = name;
            _banner.style.opacity = opacity;
            _banner.SetHidden(opacity <= 0f);
        }

        public void RenderNotifications(IReadOnlyList<NotificationData> notifications)
        {
            while (_toasts.Count < notifications.Count)
            {
                var toast = new Toast();
                _toasts.Add(toast);
                _notifications.Add(toast);
            }

            for (int i = 0; i < _toasts.Count; i++)
            {
                bool isUsed = i < notifications.Count;
                _toasts[i].SetHidden(!isUsed);
                if (isUsed)
                {
                    _toasts[i].Bind(notifications[i]);
                }
            }
        }

        private sealed class Toast : VisualElement
        {
            private readonly Label _heading = CreateLabel("rpg-toast__heading");
            private readonly Label _text = CreateLabel("rpg-toast__text");

            public Toast()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("rpg-toast");
                Add(_heading);
                Add(_text);
            }

            public void Bind(NotificationData data)
            {
                _heading.text = data.Heading;
                _heading.SetHidden(data.Heading.Length == 0);
                _text.text = data.Text;
                style.opacity = data.Opacity;
                EnableInClassList(QuestClass, data.Kind == NotificationKind.Quest);
            }

            private static Label CreateLabel(string className)
            {
                var label = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                label.AddToClassList(className);
                return label;
            }
        }
    }
}
