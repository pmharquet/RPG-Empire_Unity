using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Scénarios de la boucle de jeu sur le vrai <see cref="GameWorld"/> : vraie partie, vraies entrées et vrais
    /// écrans, sur une carte plate.
    /// </summary>
    public sealed class GameWorldLoopTests
    {
        private const float Frame60 = 1f / 60f;
        private const float Frame240 = 1f / 240f;
        private const float SlowFrame = 0.25f;
        private const int RabbitQuest = 3;

        private GameDatabase _database = null!;
        private Material _material = null!;
        private CharacterSpriteLibrary _sprites = null!;
        private GameObject _camera = null!;
        private GameObject _sun = null!;
        private RoutedInput _input = null!;
        private GameFlow _flow = null!;
        private UiInput _ui = null!;
        private Window _window = null!;
        private GameSession _session = null!;
        private GameWorld _world = null!;
        private Vector2 _move;

        private PlayerSimulation Player => _world.Player.Simulation;

        private static TileVector Spawn => new TileVector(
            NewGame.SpawnPosition.X, NewGame.SpawnPosition.Line);

        [OneTimeSetUp]
        public void LoadData()
        {
            _database = ProjectData.LoadDatabase();
            _material = new Material(Shader.Find("RpgEmpire/GroundShadow"));
            _sprites = FakeSprites.CreateLibrary(_material);
        }

        [OneTimeTearDown]
        public void UnloadData()
        {
            FakeSprites.Destroy(_sprites);
            Object.Destroy(_material);
        }

        [SetUp]
        public void SetUp()
        {
            _move = Vector2.zero;
            _input = new RoutedInput();
            _camera = new GameObject("World Camera", typeof(Camera), typeof(WorldCamera));
            _sun = new GameObject("Sun", typeof(Light), typeof(SunController));
            var screens = new UiScreenStack();
            _window = new Window(screens);
            _flow = new GameFlow(screens);
            _ui = new UiInput(_input, _flow, action => screens.Handle(action) || _window.TryOpen(action), _ => { });
            _flow.FinishIntro();
            _flow.StartPlaying();
            screens.EndFrame();
        }

        [TearDown]
        public void TearDown()
        {
            _world?.Dispose();
            _world = null!;
            _ui.Dispose();
            Object.Destroy(_camera);
            Object.Destroy(_sun);
        }

        [Test]
        public void PartieEtCamera_SuiventLeJoueurDansLaMemeImage()
        {
            StartNew();
            _move = new Vector2(0.8f, 0.4f);

            for (int i = 0; i < 90; i++)
            {
                Frame();

                Assert.That(_session.Position, Is.EqualTo(Player.Position));
                Vector3 expected = WorldProjection.CameraPosition(_world.Player.CameraFocus);
                Assert.That(Vector3.Distance(_camera.transform.position, expected), Is.LessThan(1e-3f));
            }

            Assert.That(Player.Position.X, Is.GreaterThan(Spawn.X + 1f));
        }

        [Test]
        public void MortEnPleinTir_RienNeSuitLeJoueurAuPort([Values(Frame60, Frame240, SlowFrame)] float delta)
        {
            StartNew(monsters: Monster("goblin", Spawn.X, Spawn.Y - 3f));
            _move = Vector2.right;
            Run(2f, delta);
            _move = Vector2.zero;
            ShootUntil(() => Player.Arrows.Count > 0 && Player.CurrentAttack != null, Frame60);
            _world.Monsters.Targets.Hurt(0, 10_000);
            Assert.That(_world.Monsters.Targets.Living, Is.Empty);
            int deaths = 0;
            _session.PlayerDied += _ => deaths++;

            _session.DamagePlayer(10_000, Player.Position);
            Frame(delta: delta);

            Assert.That(deaths, Is.EqualTo(1));
            Assert.That(_session.Health.Current, Is.EqualTo(_session.Health.Max));
            Assert.That(_session.Position, Is.EqualTo(Spawn), "partie");
            Assert.That(Player.Position, Is.EqualTo(Spawn), "simulation");
            Assert.That(Player.CurrentAttack, Is.Null);
            Assert.That(Player.Arrows, Is.Empty);

            Frame(delta: delta);

            Assert.That(ShownArrows(), Is.Zero);
            Assert.That(_session.Position, Is.EqualTo(Spawn), "la mort ne laisse aucun élan");
            Assert.That(_world.Monsters.Targets.Living, Has.Count.EqualTo(1), "les monstres sont remis à neuf");
            MapPosition shown = WorldProjection.ToMap(_world.Player.transform.position);
            Assert.That(shown.DistanceTo(new MapPosition(Spawn.X, Spawn.Y)), Is.LessThan(1f / 48f));
        }

        [Test]
        public void MonstreTue_DonneSonButinEtCompteDansLesQuetes()
        {
            StartNew(monsters: new[]
            {
                Monster("goblin", Spawn.X + 3f, Spawn.Y),
                Monster("rabbit", Spawn.X - 3f, Spawn.Y),
            });
            _session.Quests.Accept(RabbitQuest, QuestPlace.Board);
            var looted = new List<string>();
            _session.MonsterLooted += kill => looted.Add(kill.MonsterId);

            foreach (int id in _world.Monsters.Targets.Living.Select(target => target.Id).ToArray())
            {
                _world.Monsters.Targets.Hurt(id, 10_000);
            }

            Frame();

            Assert.That(looted, Is.EqualTo(new[] { "goblin", "rabbit" }), "annonce au HUD");
            Assert.That(_session.Inventory.Count("peau-gobelin"), Is.EqualTo(1));
            Assert.That(_session.Quests.GetStatus(RabbitQuest).Progress, Is.EqualTo(1));
        }

        [Test]
        public void ChargerEnPleinCombat_NeGardeRienDeLaPartiePrecedente()
        {
            // Trop loin pour attaquer : seuls les dégâts du test comptent.
            MonsterSpawn goblin = Monster("goblin", Spawn.X, Spawn.Y - 9f);
            StartNew(monsters: goblin);
            _move = Vector2.right;
            Run(1f);
            _move = Vector2.zero;
            ShootUntil(() => Player.Arrows.Count > 0 && Player.CurrentAttack != null, Frame60);
            _session.DamagePlayer(30, Player.Position);
            _world.Monsters.Targets.Hurt(0, 10_000);
            GameSession before = _session;
            TileVector position = _session.Position;

            Start(GameSession.Restore(CreateDefinitions(), before.Export()), goblin);

            Assert.That(Player.Position, Is.EqualTo(position));
            Assert.That(Player.SetIndex, Is.EqualTo(2));
            Assert.That(Player.CurrentAttack, Is.Null);
            Assert.That(Player.Arrows, Is.Empty);
            Assert.That(_session.Health.Current, Is.EqualTo(_session.Health.Max - 30));
            Assert.That(_world.Monsters.Targets.Living, Has.Count.EqualTo(1));

            Run(0.5f);
            Assert.That(Player.CurrentAttack, Is.Null, "aucun tir ne passe d'une partie à l'autre");
            Assert.That(Player.Position, Is.EqualTo(position));

            before.DamagePlayer(10_000, position);
            before.Tick(Frame60);
            Frame();
            Assert.That(_session.Health.Current, Is.EqualTo(_session.Health.Max - 30));
            Assert.That(Player.Position, Is.EqualTo(position), "l'ancienne partie ne déplace plus personne");
        }

        [UnityTest]
        public IEnumerator PartiesSuccessives_NeLaissentAucunObjet()
        {
            StartNew(monsters: Monster("goblin", Spawn.X, Spawn.Y - 3f));
            _world.Dispose();
            yield return null;
            (int Objects, int Meshes) empty = CountObjects();

            for (int game = 0; game < 3; game++)
            {
                StartNew(monsters: Monster("goblin", Spawn.X, Spawn.Y - 3f));
                ShootUntil(() => Player.Arrows.Count > 0, Frame60);
                Assert.That(CountObjects().Objects, Is.GreaterThan(empty.Objects));
                _world.Dispose();
                yield return null;
            }

            Assert.That(CountObjects(), Is.EqualTo(empty));
        }

        [Test]
        public void EcranBloquant_ArreteLeMonde_PuisLeRendIntact()
        {
            StartNew(monsters: Monster("goblin", Spawn.X, Spawn.Y - 3f));
            _move = Vector2.right;
            Run(0.5f);
            TileVector position = _session.Position;
            double playTime = _session.PlayTimeSeconds;
            float timeOfDay = _session.Clock.TimeOfDay;

            Frame(InputButtons.Inventory);
            Assert.That(_window.IsOpen, Is.True);
            for (int i = 0; i < 120; i++)
            {
                Frame(InputButtons.Attack | InputButtons.Block | InputButtons.Weapon3);
            }

            Assert.That(_session.Position, Is.EqualTo(position), "direction tenue");
            Assert.That(_session.PlayTimeSeconds, Is.EqualTo(playTime));
            Assert.That(_session.Clock.TimeOfDay, Is.EqualTo(timeOfDay));

            _move = Vector2.zero;
            Frame(InputButtons.CloseInventory | InputButtons.Inventory);
            Assert.That(_window.IsOpen, Is.False);
            Run(0.5f);

            Assert.That(Player.CurrentAttack, Is.Null);
            Assert.That(Player.SetIndex, Is.Zero, "le changement d'arme de l'écran ne ressort pas");
            Assert.That(_session.Position, Is.EqualTo(position));
        }

        /// <summary>
        /// À 240 images par seconde, trois images sur quatre ne simulent rien : l'appui y attend le pas suivant. Si un
        /// écran s'ouvre avant, il ne doit pas ressortir à la fermeture.
        /// </summary>
        [Test]
        public void AppuiJusteAvantUnEcran_NeRessortPasASaFermeture([Values(false, true)] bool opensScreen)
        {
            StartNew();
            int attacks = 0;
            Player.AttackStarted += _ => attacks++;

            // La première image donne les touches au jeu et les vide : l'appui vient à la deuxième.
            Frame(delta: Frame240);
            Frame(InputButtons.Attack, delta: Frame240);
            Assert.That(attacks, Is.Zero, "aucun pas dans cette image");
            if (opensScreen)
            {
                Frame(InputButtons.Inventory, Frame240);
                Run(1f, Frame240);
                Frame(InputButtons.CloseInventory, delta: Frame240);
                Assert.That(_window.IsOpen, Is.False);
            }

            Run(1f, Frame240);

            Assert.That(attacks, Is.EqualTo(opensScreen ? 0 : 1));
        }

        [Test]
        public void MurMince_NArreteJoueurEtFlechesATouteCadence([Values(Frame60, SlowFrame)] float delta)
        {
            float wall = Spawn.X + 3f;
            Start(CreateSession(), new FlatWorldMap(
                new MonsterSpawn[0], TileRect.FromBounds(wall, Spawn.Y - 20f, wall + 0.05f, Spawn.Y + 20f)));
            _move = Vector2.right;
            Run(3f, delta);
            Assert.That(Player.Body.Right, Is.EqualTo(wall).Within(0.02f));

            _move = Vector2.left;
            Run(0.25f, delta);
            _move = Vector2.right;
            Frame(delta: delta);
            _move = Vector2.zero;
            bool flew = false;
            for (float time = 0f; time < 6f; time += delta)
            {
                Frame(InputButtons.Attack | InputButtons.Weapon3, delta: delta);
                foreach (FlyingArrow arrow in Player.Arrows)
                {
                    flew = true;
                    Assert.That(arrow.PositionAt(1f).X, Is.LessThanOrEqualTo(wall));
                }
            }

            Assert.That(flew || delta == SlowFrame, "au moins une flèche vue en vol");
        }

        [Test]
        public void ChaqueCoup_ToucheUneSeuleFois([Values(Frame60, SlowFrame)] float delta)
        {
            StartNew(monsters: Monster("goblin", Spawn.X, Spawn.Y - 0.9f));
            int health = _database.Monsters.Get("goblin").MaxHealth;
            var damages = new List<int>();
            Player.AttackStarted += attack =>
            {
                if (_world.Monsters.Targets.Living.Count > 0)
                {
                    damages.Add(attack.Damage);
                }
            };

            for (float time = 0f; time < 20f && _world.Monsters.Targets.Living.Count > 0; time += delta)
            {
                Frame(InputButtons.Attack, delta: delta);
            }

            Assert.That(_world.Monsters.Targets.Living, Is.Empty);
            Assert.That(damages.Sum(), Is.GreaterThanOrEqualTo(health), "aucun coup ne compte double");
            Assert.That(damages.Sum() - damages[damages.Count - 1], Is.LessThan(health), "aucun coup n'est perdu");
        }

        [Test]
        public void Image_NAllouePas()
        {
            StartNew(monsters: Monster("goblin", Spawn.X, Spawn.Y - 9f));
            Turn(600);

            // Une flèche et une attaque sont des objets : le combat est mesuré à part.
            Assert.That(() => Turn(600), Is.Not.AllocatingGCMemory());
        }

        private static (int Objects, int Meshes) CountObjects() => (
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length,
            Resources.FindObjectsOfTypeAll<Mesh>().Length);

        /// <summary>Monstre dont les pieds sont à cet endroit : la carte, elle, donne le coin de son image.</summary>
        private MonsterSpawn Monster(string typeId, float x, float line)
        {
            Vector2 feet = _sprites.Get(typeId).FeetOffset;
            return new MonsterSpawn(typeId, new TileVector(x - feet.x, line - feet.y));
        }

        private int ShownArrows() =>
            _world.Player.transform.parent.GetComponentsInChildren<CharacterSpriteRenderer>(false)
                .Count(sprite => sprite.Asset.CharacterId == WorldSpriteIds.Arrow);

        private void Turn(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _move = i % 40 < 20 ? Vector2.right : Vector2.left;
                Frame();
            }
        }

        private void ShootUntil(Func<bool> condition, float delta)
        {
            for (int i = 0; i < 600 && !condition(); i++)
            {
                Frame(InputButtons.Attack | InputButtons.Weapon3, delta: delta);
            }

            Assert.That(condition(), Is.True, "aucune flèche partie");
        }

        private void Run(float seconds, float delta = Frame60)
        {
            for (float time = 0f; time < seconds; time += delta)
            {
                Frame(delta: delta);
            }
        }

        /// <summary>Une image, dans l'ordre du montage : touches, interface, puis monde s'il est en marche.</summary>
        private void Frame(InputButtons pressed = InputButtons.None, float delta = Frame60)
        {
            _input.Tick(new InputSample(pressed, _move.x, _move.y));
            _ui.Tick();
            _world.Tick(delta, _flow.WorldAdvances);
            _flow.Screens.EndFrame();
        }

        private void StartNew(params MonsterSpawn[] monsters) => Start(CreateSession(), monsters);

        private void Start(GameSession session, params MonsterSpawn[] monsters) =>
            Start(session, new FlatWorldMap(monsters));

        private void Start(GameSession session, IWorldMap map)
        {
            _world?.Dispose();
            _session = session;
            var interfaceStub = new SilentInterface();
            _world = new GameWorld(
                _database,
                session,
                map,
                null,
                new WorldScene(
                    _camera.GetComponent<WorldCamera>(),
                    _sun.GetComponent<SunController>(),
                    _sprites,
                    _material,
                    _material,
                    _material,
                    ProjectData.LoadContent<Font>("UI/Common/Fonts/RpgEmpireSans-Regular.ttf")),
                new WorldServices(
                    _input,
                    new SeededRandom(1),
                    new HerbPatches(_database.HerbSpots),
                    interfaceStub,
                    interfaceStub,
                    session.DamagePlayer));
        }

        private GameSession CreateSession() => GameSession.StartNew(CreateDefinitions(), "Test", Guid.Empty);

        private GameDefinitions CreateDefinitions() => _database.CreateDefinitions(new ZoneMap(new Zone[0]));

        /// <summary>Écran bloquant, refermé par la touche de l'inventaire.</summary>
        private sealed class Window : UiScreen
        {
            public Window(UiScreenStack screens)
                : base(screens)
            {
            }

            public override UiAction? ToggleAction => UiAction.Inventory;

            public bool TryOpen(UiAction action)
            {
                if (action != ToggleAction)
                {
                    return false;
                }

                OpenOnStack();
                return true;
            }
        }
    }
}
