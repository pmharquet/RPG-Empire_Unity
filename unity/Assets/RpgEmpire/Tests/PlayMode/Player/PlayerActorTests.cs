using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Player
{
    [Timeout(60_000)]
    public sealed class PlayerActorTests
    {
        private const float GroundHeight = 2f;

        private static readonly TileVector Spawn = new TileVector(20f, 20f);

        private World _world = null!;
        private Material _material = null!;
        private CharacterSpriteAsset _arrow = null!;
        private Health _health = null!;
        private Transform _arrowParent = null!;
        private PlayerActor _actor = null!;

        [SetUp]
        public void SetUp()
        {
            _world = new World();
            _material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            _arrow = TestSprites.Create(_material, true);
            _arrowParent = new GameObject("Arrows").transform;
            _health = new Health(100);
            var simulation = new PlayerSimulation(
                new PlayerCombat(BowCatalog()), _health, _world, _world, _world, Spawn);
            _actor = new GameObject("Player").AddComponent<PlayerActor>();
            _actor.Initialize(simulation, _world, _world, new ArrowPool(_arrow, _arrowParent, 2));
        }

        [TearDown]
        public void TearDown()
        {
            // Un test détruit lui-même le joueur.
            if (_actor != null)
            {
                Object.Destroy(_actor.gameObject);
            }

            Object.Destroy(_arrowParent.gameObject);
            Object.Destroy(_arrow);
            Object.Destroy(_material);
        }

        [Test]
        public void FeetAreProjectedOnTheGround()
        {
            MapPosition shown = WorldProjection.ToMap(_actor.transform.position);

            Assert.That(shown.X, Is.EqualTo(Spawn.X).Within(1e-4f));
            Assert.That(shown.Row, Is.EqualTo(Spawn.Y).Within(1e-4f));
            Assert.That(_actor.transform.position.y, Is.EqualTo(GroundHeight).Within(1e-4f));
        }

        [Test]
        public void MovingKeepsAConstantOffsetToTheCamera()
        {
            var input = new PlayerInput(new TileVector(1f, 1f), run: true);
            for (int i = 0; i < 100; i++)
            {
                // Un pas toutes les trois images : la position affichée tombe entre deux pas.
                if (i % 3 == 0)
                {
                    _actor.Simulation.Step(FixedStepClock.StepSeconds, input);
                }

                _actor.Render(FixedStepClock.StepSeconds / 3f, i % 3 / 3f);
                MapPosition feet = WorldProjection.ToMap(_actor.transform.position);
                Assert.That((_actor.CameraFocus.Row - feet.Row) * 48f, Is.EqualTo(24f).Within(0.02f));
                Assert.That((_actor.CameraFocus.X - feet.X) * 48f, Is.EqualTo(0f).Within(0.02f));
            }

            Assert.That(_world.State, Is.EqualTo(PlayerState.Running));
        }

        [Test]
        public void ShootingShowsAnArrowFromThePool_ThenHidesIt()
        {
            PlayFrame(new PlayerInput(primaryPressed: true));
            Assert.That(_world.AttackId, Is.EqualTo("BOW"));
            Assert.That(_world.Restarts, Is.EqualTo(1));

            bool seen = false;
            for (int i = 0; i < 120; i++)
            {
                PlayFrame();
                if (VisibleArrows() == 1)
                {
                    seen = true;
                    AssertFliesAboveTheGround(
                        _arrowParent.Cast<Transform>().Single(arrow => arrow.gameObject.activeSelf));
                }
            }

            Assert.That(seen, Is.True);
            Assert.That(VisibleArrows(), Is.Zero);
            Assert.That(_arrowParent.childCount, Is.EqualTo(2));
            Assert.That(_world.AttackId, Is.Null);
        }

        [Test]
        public void HitFlashesThenStops()
        {
            _health.TakeDamage(10);
            _actor.Render(0f, 1f);
            Assert.That(_world.Flash, Is.True);

            for (int i = 0; i < 12; i++)
            {
                PlayFrame();
            }

            Assert.That(_world.Flash, Is.False);
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator DestroyingThePlayerReleasesWhatItShows()
        {
            Object.Destroy(_actor.gameObject);
            yield return null;
            yield return null;

            Assert.That(_arrowParent.childCount, Is.Zero);
            Assert.That(_world.Disposed, Is.True);
        }

        private void PlayFrame(PlayerInput input = default)
        {
            _actor.Simulation.Step(FixedStepClock.StepSeconds, input);
            _actor.Render(FixedStepClock.StepSeconds, 1f);
        }

        private int VisibleArrows() => _arrowParent.Cast<Transform>().Count(arrow => arrow.gameObject.activeSelf);

        /// <summary>L'origine reste au sol, d'où vient l'ordre d'affichage ; seul le maillage est en hauteur.</summary>
        private static void AssertFliesAboveTheGround(Transform arrow)
        {
            Assert.That(arrow.position.y, Is.EqualTo(GroundHeight).Within(1e-4f));
            float height = arrow.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;
            Assert.That(height, Is.EqualTo(PlayerPlacement.ArrowHeight).Within(0.05f));
        }

        private static CombatCatalog BowCatalog() => new CombatCatalog(new WeaponsData
        {
            PixelsPerTile = 48,
            ComboWindowSeconds = 0.5,
            Block = new BlockData { DefaultReductionPercent = 60, FrontHalfAngleDegrees = 45f },
            Attacks = new List<AttackData>
            {
                new AttackData
                {
                    Id = "BOW",
                    Kind = AttackKind.Projectile,
                    DurationSeconds = 0.4,
                    CooldownSeconds = 1.0,
                    HitboxPixels = new HitboxData(),
                    Projectile = new ProjectileData
                    {
                        Damage = 12,
                        RangeTiles = 8f,
                        SpeedTilesPerSecond = 16f,
                        RadiusTiles = 0.1f,
                        FrameDurationsSeconds = new List<double> { 0.2, 0.2 },
                        ReleaseFrame = 1,
                    },
                },
            },
            Tools = new List<ToolData>
            {
                new ToolData { Id = "BO", Style = WeaponStyle.Bow, Attacks = new List<string> { "BOW" } },
            },
            Sets = new List<WeaponSetData> { new WeaponSetData { Primary = "BO" } },
        });

        /// <summary>Tout ce que le joueur attend du jeu : terrain plat et vide, apparence observable.</summary>
        private sealed class World
            : IPlayerObstacles, IArrowObstacles, IPlayerTargets, IGroundHeight, IPlayerVisual
        {
            public PlayerState State { get; private set; }

            public string? AttackId { get; private set; }

            public int Restarts { get; private set; }

            public bool Flash { get; private set; }

            public bool Disposed { get; private set; }

            public IReadOnlyList<ArrowTarget> Living { get; } = new ArrowTarget[0];

            public bool IsBlocked(TileRect footprint) => false;

            public bool TryGetContact(TileVector from, TileVector to, float radius, out float distance)
            {
                distance = 0f;
                return false;
            }

            public void Hurt(int targetId, int damage)
            {
            }

            public float HeightAt(MapPosition ground) => GroundHeight;

            public void Show(PlayerState state, string? attackId, Facing facing, bool restart)
            {
                State = state;
                AttackId = attackId;
                Restarts += restart ? 1 : 0;
            }

            public void Animate(float deltaSeconds)
            {
            }

            public void SetFlash(bool visible) => Flash = visible;

            public void Dispose() => Disposed = true;
        }
    }
}
