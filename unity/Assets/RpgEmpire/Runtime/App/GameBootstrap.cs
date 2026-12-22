using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.DebugSources;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RpgEmpire.Runtime.App
{
    /// <summary>
    /// Racine de composition : le seul endroit qui crée les services et relie les couches. Les autres composants
    /// reçoivent leurs dépendances d'ici, par une méthode explicite, et n'en cherchent aucune.
    /// <para>
    /// Au démarrage : carte, données, entrées, son, sauvegarde, réglages, puis menus. À chaque partie, commencée ou
    /// chargée : l'interface, puis le monde ; le retour au menu les libère. L'ordre d'une image est celui de
    /// <see cref="Update"/>.
    /// </para>
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Données")]
        [SerializeField] private GameDataAssets _data = null!;
        [SerializeField] private WorldMapAsset _map = null!;
        [SerializeField] private TextAsset _audioTable = null!;
        [SerializeField] private AudioClipCatalog _audioClips = null!;
        [SerializeField] private InputActionAsset _inputActions = null!;

        [Header("Monde")]
        [SerializeField] private WorldScene _scene = null!;
        [SerializeField] private PointLightPool _lights = null!;

        [Header("Interface")]
        [SerializeField] private GameScreen _screen = null!;
        [SerializeField] private UiHost _host = null!;
        [SerializeField] private HudController _hud = null!;
        [SerializeField] private WindowsRoot _windows = null!;
        [SerializeField] private MenusRoot _menus = null!;

        [Header("Services")]
        [SerializeField] private AudioRoot _audio = null!;
        [SerializeField] private AudioListener _listener = null!;
        [SerializeField] private SaveRoot _saves = null!;

        // Déclaré obligatoire pour que son oubli soit signalé, mais le jeu tourne sans lui.
        [SerializeField] private DebugRoot _debug = null!;

        private readonly DialogueSettings _dialogueSettings = new DialogueSettings();

        private GameDatabase _database = null!;
        private HerbPatches _herbs = null!;
        private PlayerInputReader _input = null!;
        private UiInput _uiInput = null!;
        private GameSettingsTarget _settingsTarget = null!;
        private SessionScreens? _sessionScreens;
        private bool _returnsToWindow;

        /// <summary>Vrai une fois la carte lue et l'intro ouverte. Rien d'autre n'est utilisable avant.</summary>
        public bool IsReady { get; private set; }

        public GameFlow Flow { get; private set; } = null!;

        /// <summary>Écrans ouverts, celui du dessus compris.</summary>
        public UiScreenStack Screens => _host.Screens;

        public IWorldMap Map { get; private set; } = null!;

        /// <summary>Partie en cours, ou null au menu.</summary>
        public GameSession? Session { get; private set; }

        /// <summary>Monde de la partie en cours, ou null au menu.</summary>
        public GameWorld? World { get; private set; }

        /// <summary>
        /// Action d'interface, comme si sa touche venait d'être pressée. Échap passe par
        /// <see cref="GameFlow.HandleEscape"/>.
        /// </summary>
        /// <returns>Faux si l'action revient au monde.</returns>
        public bool Handle(UiAction action) => _sessionScreens?.Handle(action) ?? Screens.Handle(action);

        // Start et non Awake : WorldCamera, UIDocument et HudController sont alors initialisés.
        private async void Start()
        {
            _hud.enabled = false;
            _screen.Show(_scene.Camera.Image);
            IWorldMap map = await ImportedWorldMap.LoadAsync(_map);

            // La scène a pu être quittée pendant la lecture.
            if (this != null)
            {
                Compose(map);
            }
        }

        private void Compose(IWorldMap map)
        {
            Map = map;
            _lights.Bind((x, line) => map.Ground.HeightAt(new MapPosition(x, line)));
            _database = GameDatabase.Load(_data.Read());
            _herbs = new HerbPatches(_database.HerbSpots);

            // Abonné avant les menus : la partie est libérée quand le menu principal s'ouvre.
            Flow = new GameFlow(Screens);
            Flow.PhaseChanged += OnPhaseChanged;
            _input = new PlayerInputReader(_inputActions);
            _uiInput = new UiInput(_input, Flow, Handle, _host.Hints.Use);

            _audio.Initialize(_audioTable, _audioClips, _database.Combat, Flow, _listener);
            _saves.Initialize(
                _database.CreateDefinitions(map.Zones), _herbs, new MapObstacles(map.Collisions), StartSession);

            _settingsTarget = new GameSettingsTarget(_audio.Service, _dialogueSettings, new ScreenDisplayMode());
            _menus.Initialize(
                Flow,
                _saves.Game,
                _saves.Game,
                _saves.Game,
                new ApplicationQuitter(),
                new SettingsService(new SettingsRepository(_saves.Directory), _settingsTarget),
                _audio.Service);
            IsReady = true;
        }

        /// <summary>
        /// Une image : entrées, puis écrans, qui peuvent commencer ou finir une partie ; monde ; interface ;
        /// son ; mode debug.
        /// </summary>
        private void Update()
        {
            if (!IsReady)
            {
                return;
            }

            float deltaSeconds = _returnsToWindow ? 0f : Time.deltaTime;
            _returnsToWindow = false;
            _input.Tick();
            _uiInput.Tick();
            World?.Tick(deltaSeconds, Flow.WorldAdvances);
            _sessionScreens?.Tick();
            _audio.Tick(World?.Player.Simulation, Session, World?.Monsters.Simulation);
            if (_debug != null)
            {
                _debug.Tick();
            }
        }

        // Le jeu s'arrête hors de la fenêtre : la première image du retour compterait l'absence, et les monstres
        // frapperaient avant que le joueur ne voie quoi que ce soit.
        private void OnApplicationFocus(bool hasFocus) => _returnsToWindow |= hasFocus;

        private void OnDestroy()
        {
            if (!IsReady)
            {
                return;
            }

            Flow.PhaseChanged -= OnPhaseChanged;
            EndSession();
            _uiInput.Dispose();
            _input.Dispose();
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.MainMenu)
            {
                EndSession();
                _hud.enabled = false;
            }
        }

        private void StartSession(GameSession session)
        {
            EndSession();
            Session = session;
            _settingsTarget.Bind(session.Clock);
            _sessionScreens = new SessionScreens(
                session, _database, Flow, _hud, _windows, _menus.Slideshow, _dialogueSettings);
            World = new GameWorld(
                _database,
                session,
                Map,
                null,
                _scene,
                new WorldServices(
                    _input,
                    new SeededRandom(Environment.TickCount),
                    _herbs,
                    _sessionScreens.Interactions,
                    _sessionScreens.Interactions,
                    _audio.HitsOn(session)));
            _hud.enabled = true;
            if (_debug != null)
            {
                _debug.Initialize(
                    WorldDebug.Describe(World, session, Map, _input, _scene.Camera, _lights, _screen.Frame));
            }
        }

        private void EndSession()
        {
            if (_debug != null)
            {
                _debug.Clear();
            }

            World?.Dispose();
            World = null;
            _sessionScreens?.Dispose();
            _sessionScreens = null;
            Session = null;
        }
    }
}
