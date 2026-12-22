using RpgEmpire.Runtime.UI.Common;
using UnityEngine;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Hud
{
    /// <summary>
    /// Assemble le HUD et le fait avancer. Le jeu lui parle uniquement par ses présentateurs, utilisables
    /// dès la fin de <c>Awake</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudController : MonoBehaviour
    {
        [SerializeField] private UiHost _host = null!;
        [SerializeField] private VisualTreeAsset _hudTemplate = null!;

        private TemplateContainer? _hud;
        private HudAnnouncements _announcements = null!;

        public PlayerStatusPresenter PlayerStatus { get; private set; } = null!;

        public ZoneBannerPresenter ZoneBanner { get; private set; } = null!;

        public NotificationPresenter Notifications { get; private set; } = null!;

        private void Awake()
        {
            _hud = _host.Add(_hudTemplate, UiLayer.Hud);

            var hudView = new HudView(_hud);
            PlayerStatus = new PlayerStatusPresenter(hudView);
            ZoneBanner = new ZoneBannerPresenter(hudView);
            Notifications = new NotificationPresenter(hudView);
            _announcements = new HudAnnouncements(_host.Screens, ZoneBanner, Notifications);
        }

        private void OnEnable() => SetVisible(true);

        private void OnDisable() => SetVisible(false);

        private void Update() => _announcements.Tick(Time.deltaTime);

        private void OnDestroy() => _hud?.RemoveFromHierarchy();

        private void SetVisible(bool isVisible) => _hud?.SetHidden(!isVisible);
    }
}
