using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Le vrai <see cref="GameWorld"/>, sur une carte plate, à chaque cadence. Les combats sont ceux dont l'issue
    /// changeait à 30 images par seconde quand tous les pas du joueur passaient avant ceux des monstres.
    /// </summary>
    [Timeout(180_000)]
    public sealed class GameWorldFrameRateTests
    {
        private const float Center = 60f;
        private const double FightSeconds = 8d;
        private const double Sixth = 1d / 6d;
        private const double Rounding = 1e-6;

        private static readonly int[] Rates = { 30, 60, 144, 240 };

        private GameDatabase _database = null!;
        private Material _material = null!;
        private CharacterSpriteLibrary _sprites = null!;
        private GameObject _camera = null!;
        private GameObject _sun = null!;

        [OneTimeSetUp]
        public void Load()
        {
            _database = ProjectData.LoadDatabase();
            _material = new Material(Shader.Find("RpgEmpire/GroundShadow"));
            _sprites = FakeSprites.CreateLibrary(_material);
        }

        [OneTimeTearDown]
        public void Unload()
        {
            FakeSprites.Destroy(_sprites);
            Object.Destroy(_material);
        }

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("World Camera", typeof(Camera), typeof(WorldCamera));
            _sun = new GameObject("Sun", typeof(Light), typeof(SunController));
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_camera);
            Object.Destroy(_sun);
        }

        [TestCase("goblin", "garde", 8)]
        [TestCase("goblin", "garde", 23)]
        [TestCase("goblin", "recul", 15)]
        [TestCase("goblin", "recul", 18)]
        [TestCase("ogre", "garde", 14)]
        [TestCase("ogre", "recul", 18)]
        [TestCase("orc", "epee", 20)]
        [TestCase("orc", "epee", 22)]
        [TestCase("orc", "garde", 9)]
        [TestCase("orc", "garde", 17)]
        [TestCase("orc", "recul", 20)]
        [TestCase("lucas", "garde", 20)]
        public void SameFight_GivesTheSameBlowsAndHealth(string type, string style, int start)
        {
            string reference = Fight(type, style, start, 60);

            Assert.That(reference, Does.Contain("reçu"), "le combat a bien lieu");
            foreach (int fps in Rates)
            {
                Assert.That(Fight(type, style, start, fps), Is.EqualTo(reference), $"{fps} images/s");
            }
        }

        [Test]
        public void ClickOfOneFrame_GivesExactlyOneBlow([ValueSource(nameof(Rates))] int fps)
        {
            for (int clickAt = 0; clickAt < fps / 10; clickAt++)
            {
                var input = new HeldInput();
                int attacks = 0;
                using GameWorld world = CreateWorld(input, out _);
                world.Player.Simulation.AttackStarted += _ => attacks++;
                for (int i = 0; i < fps; i++)
                {
                    input.AttackPressed = i == clickAt;
                    world.Tick(1f / fps, true);
                }

                Assert.That(attacks, Is.EqualTo(1), $"clic à l'image {clickAt}");
            }
        }

        [Test]
        public void ClickWaitingForAStep_IsForgottenWhenAScreenOpens([Values] bool screenOpens)
        {
            const float ShortFrame = FixedStepClock.StepSeconds / 4f;
            var input = new HeldInput { AttackPressed = true };
            int attacks = 0;
            using GameWorld world = CreateWorld(input, out _);
            world.Player.Simulation.AttackStarted += _ => attacks++;

            // Trop courte pour un pas : le clic attend le suivant.
            world.Tick(ShortFrame, true);
            Assert.That(attacks, Is.Zero, "aucun pas à la première image");
            input.AttackPressed = false;
            world.Tick(ShortFrame, !screenOpens);
            for (int i = 0; i < 60; i++)
            {
                world.Tick(FixedStepClock.StepSeconds, true);
            }

            Assert.That(attacks, Is.EqualTo(screenOpens ? 0 : 1));
        }

        [Test]
        public void HitFlashes_StopWhenAScreenOpens()
        {
            const float ShortFrame = FixedStepClock.StepSeconds / 4f;
            using GameWorld world = CreateWorld(
                new HeldInput(),
                out GameSession session,
                new MonsterSpawn("goblin", new TileVector(Center + 2f, Center)));
            session.Health.TakeDamage(1);
            world.Monsters.Simulation.Damage(0, 1);
            world.Tick(ShortFrame, true);
            Assert.That(CountFlashing(world), Is.EqualTo(2), "le joueur et le monstre");

            world.Tick(ShortFrame, false);
            Assert.That(CountFlashing(world), Is.Zero);

            world.Tick(ShortFrame, true);
            Assert.That(CountFlashing(world), Is.Zero, "les flashs ne reprennent pas");
        }

        private static int CountFlashing(GameWorld world) => world.Player.transform.root
            .GetComponentsInChildren<CharacterSpriteRenderer>()
            .Count(sprite => sprite.GetComponent<Renderer>().HasPropertyBlock());

        private string Fight(string type, string style, int start, int fps)
        {
            double angle = start * 2.39996d;
            float radius = 1.6f + (start * 0.18f);
            var offset = new Vector2((float)Math.Cos(angle) * radius, (float)Math.Sin(angle) * radius);
            Vector2 toward = Math.Abs(offset.x) >= Math.Abs(offset.y)
                ? new Vector2(Math.Sign(offset.x), 0f)
                : new Vector2(0f, Math.Sign(offset.y));

            // La carte donne un coin d'image, et le jeu y ajoute l'écart jusqu'aux pieds.
            Vector2 point = new Vector2(Center, Center) + offset - _sprites.Get(type).FeetOffset;
            var input = new HeldInput();
            var events = new List<string>();
            using GameWorld world = CreateWorld(
                input, out GameSession session, new MonsterSpawn(type, new TileVector(point.x, point.y)));
            session.Health.Damaged += lost => events.Add($"reçu {lost}");
            world.Monsters.Simulation.Damaged += (_, lost) => events.Add($"donné {lost}");

            // Les appuis tombent sur des instants communs à toutes les cadences, un rien après la limite d'un pas.
            world.Tick(0.001f, true);
            for (int i = 0; i < FightSeconds * fps; i++)
            {
                Press(input, style, toward, i / (double)fps, (i + 1) / (double)fps);
                world.Tick(1f / fps, true);
            }

            return $"{string.Join(", ", events)}, PV {session.Health.Current}, "
                + $"PV du monstre {world.Monsters.Simulation.Actors[0].Health}";
        }

        /// <summary>Touches de l'image qui va de <paramref name="from"/> à <paramref name="to"/>.</summary>
        private static void Press(HeldInput input, string style, Vector2 toward, double from, double to)
        {
            bool IsPressed(int first, int every)
            {
                int next = Math.Max(0, (int)Math.Ceiling(((from - Rounding) / Sixth - first) / every));
                return (first + (next * every)) * Sixth < to - Rounding;
            }

            input.Move = to <= Sixth + Rounding ? toward : Vector2.zero;
            switch (style)
            {
                case "epee":
                    input.AttackPressed = IsPressed(1, 4);
                    break;
                case "garde":
                    input.BlockPressed = IsPressed(1, 7);
                    break;
                default:
                    input.Move = (int)(from + Rounding) % 2 == 0 ? toward : -toward;
                    input.AttackPressed = IsPressed(2, 7);
                    break;
            }
        }

        private GameWorld CreateWorld(HeldInput input, out GameSession session, params MonsterSpawn[] monsters)
        {
            var map = new FlatMap(monsters);
            session = ProjectData.StartGame(_database, map.Zones);
            session.MoveTo(new TileVector(Center, Center));
            var interfaceStub = new SilentInterface();
            return new GameWorld(
                _database,
                session,
                map,
                new TileArea(30, 30, 60, 60),
                new WorldScene(
                    _camera.GetComponent<WorldCamera>(),
                    _sun.GetComponent<SunController>(),
                    _sprites,
                    _material,
                    _material,
                    _material,
                    ProjectData.LoadContent<Font>("UI/Common/Fonts/RpgEmpireSans-Regular.ttf")),
                new WorldServices(
                    input,
                    new StillRandom(),
                    new HerbPatches(new HerbSpot[0]),
                    interfaceStub,
                    interfaceStub,
                    session.DamagePlayer));
        }

        /// <summary>Errance figée : seul le combat fait bouger un monstre.</summary>
        private sealed class StillRandom : IRandom
        {
            public double NextDouble() => 0.99d;

            public int Next(int minInclusive, int maxExclusive) => 0;
        }

        private sealed class FlatMap : IWorldMap, IGroundHeight
        {
            public FlatMap(IReadOnlyList<MonsterSpawn> monsters)
            {
                Monsters = monsters;
            }

            public CollisionMap Collisions { get; } =
                new CollisionMap(TileRect.FromBounds(0f, 0f, 256f, 256f), new CollisionShape[0]);

            public IGroundHeight Ground => this;

            public ZoneMap Zones { get; } = new ZoneMap(new Zone[0]);

            public IReadOnlyList<MonsterSpawn> Monsters { get; }

            public void CreateDecor(Transform parent, TileArea? area)
            {
            }

            public float HeightAt(MapPosition ground) => 0f;
        }
    }
}
