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
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Butin des monstres (MOB-21, CHOIX-35) dans le vrai <see cref="GameWorld"/>, avec les données et le hasard du
    /// jeu. La graine est fixée : chaque exécution donne les mêmes tirages.
    /// </summary>
    [Timeout(180_000)]
    public sealed class MonsterLootTests
    {
        private const int Seed = 20261222;
        private const int Goblins = 200;
        private const int StepsPerSecond = 60;
        private const float Center = 60f;

        // Un couloir de 8 tuiles sur 2 : le lapin cornu, plus rapide que le joueur, finit au mur.
        private static readonly TileRect[] Corridor =
        {
            TileRect.FromBounds(54, 57, 66, 59),
            TileRect.FromBounds(54, 61, 66, 63),
            TileRect.FromBounds(54, 59, 56, 61),
            TileRect.FromBounds(64, 59, 66, 61)
        };

        private readonly List<string> _drops = new List<string>();
        private GameDatabase _database = null!;
        private CharacterSpriteLibrary _sprites = null!;
        private GameObject _camera = null!;
        private GameObject _sun = null!;
        private HeldInput _input = null!;
        private GameSession _session = null!;

        [OneTimeSetUp]
        public void Load()
        {
            _database = ProjectData.LoadDatabase();
            _sprites =
                ProjectData.LoadContent<CharacterSpriteLibrary>("Sprites/Characters/CharacterSprites.spritelibrary");
        }

        [SetUp]
        public void SetUp()
        {
            _drops.Clear();
            _input = new HeldInput();
            _camera = new GameObject("World Camera", typeof(Camera), typeof(WorldCamera));
            _sun = new GameObject("Sun", typeof(Light), typeof(SunController));
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_camera);
            Object.Destroy(_sun);
        }

        /// <summary>
        /// L'attendu refait les tirages à part : une chance de 45 ou 55 %, ou un tirage de trop, ne donnerait pas les
        /// mêmes oreilles.
        /// </summary>
        [Test]
        public void GoblinEar_DropsEveryOtherTime()
        {
            using GameWorld world = CreateWorld(
                Enumerable.Range(0, Goblins)
                    .Select(i => Spawn("goblin", 100f + (5 * (i % 20)), 100f + (5 * (i / 20)))));
            Dictionary<string, int> expected = Items();
            for (int i = 0; i < Goblins; i++)
            {
                world.Monsters.Targets.Hurt(i, _database.Monsters.Get("goblin").MaxHealth);
            }

            var draws = new SeededRandom(Seed);
            bool[] ears = Enumerable.Range(0, Goblins).Select(_ => draws.NextDouble() < 0.5).ToArray();
            Assert.That(
                _drops,
                Is.EqualTo(ears.Select(hasEar => hasEar
                    ? "goblin : 1 peau-gobelin, 1 oreille-gobelin"
                    : "goblin : 1 peau-gobelin")));
            Assert.That(ears.Count(hasEar => hasEar), Is.InRange(80, 120));
            expected["peau-gobelin"] += Goblins;
            expected["oreille-gobelin"] += ears.Count(hasEar => hasEar);
            Assert.That(Items(), Is.EquivalentTo(expected));
        }

        /// <summary>Tué à l'épée, puis frappé encore : sa peau une seule fois, et rien d'autre.</summary>
        [TestCase("ogre", "peau-ogre")]
        [TestCase("lucas", "peau-lucas")]
        [TestCase("rabbit-horned", "peau-lapin-cornu")]
        public void MonsterKilledBySword_DropsOnlyItsSkin(string type, string skin)
        {
            using GameWorld world = CreateWorld(new[] { Spawn(type, 62f, Center) }, Corridor);
            Dictionary<string, int> expected = Items();
            MonsterActor monster = world.Monsters.Simulation.Actors[0];
            Assert.That(_database.Monsters.Get(type).MaxHealth, Is.EqualTo(monster.Health), "intact");
            for (int i = 0; i < 60 * StepsPerSecond && monster.IsAlive; i++)
            {
                StrikeToward(world, monster, i);
            }

            Assert.That(monster.IsAlive, Is.False, $"{type} tué en une minute");
            for (int i = 0; i < 3 * StepsPerSecond; i++)
            {
                StrikeToward(world, monster, i);
            }

            Assert.That(_drops, Is.EqualTo(new[] { $"{type} : 1 {skin}" }));
            expected[skin]++;
            Assert.That(Items(), Is.EquivalentTo(expected));
        }

        /// <summary>Suit le monstre dans le couloir et clique six fois par seconde.</summary>
        private void StrikeToward(GameWorld world, MonsterActor monster, int step)
        {
            _input.Move = new Vector2(Mathf.Sign(monster.Position.X - _session.Position.X), 0f);
            _input.AttackPressed = step % (StepsPerSecond / 6) == 0;
            world.Tick(1f / StepsPerSecond, true);
        }

        private MonsterSpawn Spawn(string type, float x, float y)
        {
            // La carte donne un coin d'image, et le jeu y ajoute l'écart jusqu'aux pieds.
            Vector2 feet = _sprites.Get(type).FeetOffset;
            return new MonsterSpawn(type, new TileVector(x - feet.x, y - feet.y));
        }

        private Dictionary<string, int> Items() =>
            _database.Items.Items.ToDictionary(item => item.Id, item => _session.Inventory.Count(item.Id));

        private GameWorld CreateWorld(IEnumerable<MonsterSpawn> monsters, params TileRect[] walls)
        {
            var map = new FlatWorldMap(monsters.ToArray(), walls);
            _session = ProjectData.StartGame(_database, map.Zones);
            _session.MoveTo(new TileVector(Center, Center));
            _session.MonsterLooted += looted => _drops.Add(
                $"{looted.MonsterId} : "
                + string.Join(", ", looted.Drops.Select(drop => $"{drop.Quantity} {drop.ItemId}")));
            var interfaceStub = new SilentInterface();
            return new GameWorld(
                _database,
                _session,
                map,
                null,
                new WorldScene(
                    _camera.GetComponent<WorldCamera>(),
                    _sun.GetComponent<SunController>(),
                    _sprites,
                    ProjectData.LoadContent<Material>("World/ground-shadow.mat"),
                    ProjectData.LoadContent<Material>("World/monster-health-frame.mat"),
                    ProjectData.LoadContent<Material>("World/monster-health-gauge.mat"),
                    ProjectData.LoadContent<Font>("UI/Common/Fonts/RpgEmpireSans-Regular.ttf")),
                new WorldServices(
                    _input,
                    new SeededRandom(Seed),
                    new HerbPatches(new HerbSpot[0]),
                    interfaceStub,
                    interfaceStub,

                    // Lucas tue en trois coups : le joueur est ici invulnérable, seul le butin est jugé.
                    (_, _) => 0));
        }
    }
}
