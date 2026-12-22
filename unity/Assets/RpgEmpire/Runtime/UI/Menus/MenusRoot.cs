using System;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Options;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Assemble l'intro, le menu principal, la pause, les options et le diaporama, par-dessus le reste.</summary>
    [DisallowMultipleComponent]
    public sealed class MenusRoot : MonoBehaviour
    {
        [SerializeField] private UiHost _host = null!;
        [SerializeField] private VisualTreeAsset _template = null!;
        [SerializeField] private VisualTreeAsset _optionsTemplate = null!;
        [SerializeField] private VisualTreeAsset _leaveConfirmationTemplate = null!;
        [SerializeField] private VideoClip _introVideo = null!;

        private IntroPresenter? _intro;
        private QuitGuard? _quit;
        private IDisposable[] _parts = Array.Empty<IDisposable>();

        /// <summary>Disponible après <see cref="Initialize"/>.</summary>
        public SlideshowPresenter Slideshow { get; private set; } = null!;

        /// <summary>À appeler une seule fois au démarrage ; ouvre l'écran de la phase en cours.</summary>
        /// <param name="flow">Construit sur <see cref="UiHost.Screens"/> du même hôte.</param>
        /// <param name="quitter">Ferme le jeu ; <see cref="QuitGuard"/> passe avant lui.</param>
        public void Initialize(
            GameFlow flow,
            IGameStarter starter,
            IGameSaver saver,
            IUnsavedProgress progress,
            IApplicationQuitter quitter,
            SettingsService settings,
            IAudioService audio)
        {
            VisualElement root = _host.Add(_template, UiLayer.Menu);
            var introRoot = root.Require<VisualElement>("intro");
            var playback = new IntroPlayback(
                introRoot.Require<VisualElement>("intro-video"), _introVideo, gameObject, audio);

            _intro = new IntroPresenter(flow, playback);
            var options = new OptionsPresenter(flow.Screens, settings);
            var confirmation = new LeaveConfirmationPresenter(flow.Screens, progress, saver);
            bool isAttended = QuitGuard.IsAttended(
                Application.isEditor, Application.isBatchMode, Environment.GetCommandLineArgs());
            _quit = new QuitGuard(
                flow, progress, confirmation, settings, quitter, WindowsSession.IsEnding, isAttended);
            Application.wantsToQuit += _quit.AllowsQuit;
            var loadFailure = new LoadFailurePresenter(flow, starter);
            var overlays = new MenuOverlays(options, confirmation, loadFailure);
            var mainMenu = new MainMenuPresenter(flow, starter, _quit, overlays);
            var pause = new PausePresenter(flow, saver, _quit, overlays);
            Slideshow = new SlideshowPresenter(flow);

            _parts = new IDisposable[]
            {
                new IntroView(introRoot, _intro),
                new MainMenuView(root.Require<VisualElement>("main-menu"), mainMenu),
                new LoadFailureView(root.Require<VisualElement>("load-failure"), loadFailure),
                new PauseView(root.Require<VisualElement>("pause"), pause),
                new SlideshowView(root.Require<VisualElement>("slideshow"), Slideshow),
                new OptionsView(_host.Add(_optionsTemplate, UiLayer.Menu), options),
                new LeaveConfirmationView(_host.Add(_leaveConfirmationTemplate, UiLayer.Menu), confirmation),
                playback,
                new PhaseScreens(flow, _intro, mainMenu, pause)
            };
        }

        // Au retour d'un Alt+Tab, la première frame peut compter toute l'absence : l'intro finirait d'un coup.
        private void Update() => _intro?.Tick(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime));

        private void OnDestroy()
        {
            if (_quit != null)
            {
                Application.wantsToQuit -= _quit.AllowsQuit;
            }

            foreach (IDisposable part in _parts)
            {
                part.Dispose();
            }
        }
    }
}
