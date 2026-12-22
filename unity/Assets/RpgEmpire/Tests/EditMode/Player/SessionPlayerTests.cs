using System;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.Combat;
using RpgEmpire.Tests.EditMode.Session;

namespace RpgEmpire.Tests.EditMode.Player
{
    /// <summary>Vraie partie et vraie simulation ensemble : une seule mort, un seul combat.</summary>
    public sealed class SessionPlayerTests
    {
        private const float Step = FixedStepClock.StepSeconds;

        private static readonly TileVector Right = new TileVector(1f, 0f);

        private GameSession _session = null!;
        private FakeMonsters _monsters = null!;
        private PlayerSimulation _player = null!;
        private TileVector _spawn;

        [SetUp]
        public void SetUp()
        {
            // Données de test de la partie, mais avec les vraies armes : il faut un arc qui tire.
            GameDefinitions data = SessionFixtures.Definitions();
            var definitions = new GameDefinitions(
                data.Items, data.Quests, CombatTestData.LoadCatalog(), data.Dialogues, data.Zones, data.ShopItemIds,
                data.NewGame);
            _session = GameSession.StartNew(definitions, "Pol", SessionFixtures.PlayerId);
            _spawn = _session.Position;
            _monsters = new FakeMonsters();
            var walls = new FakeWalls();
            _player = SessionPlayer.Create(_session, walls, walls, _monsters);
        }

        [Test]
        public void Death_BringsThePlayerBackToThePort_EveryTime()
        {
            for (int death = 0; death < 2; death++)
            {
                Run(120, new PlayerInput(Right, run: true, selectedSet: 2));
                Frame(new PlayerInput(primaryPressed: true));
                Run(54, default);
                Assert.That(_session.ZoneName, Is.Null, "hors du Port");
                Assert.That(_player.Arrows.Count, Is.EqualTo(1), "une flèche en vol");

                Frame(default, () =>
                {
                    Assert.That(_session.DamagePlayer(500, _spawn), Is.EqualTo(100));
                    Assert.That(_session.DamagePlayer(500, _spawn), Is.Zero, "second coup de la même image");
                });

                Assert.That(_player.Position, Is.EqualTo(_spawn));
                Assert.That(_player.PositionAt(0f), Is.EqualTo(_spawn), "sans glissement depuis le lieu de la mort");
                Assert.That(_player.Arrows, Is.Empty);
                Assert.That(_player.SetIndex, Is.Zero);
                Assert.That(_player.Facing, Is.EqualTo(Facing.Down));
                Assert.That(_player.IsFlashing, Is.False);
                Assert.That(_session.Health.Current, Is.EqualTo(100));
                Assert.That(_session.ZoneName, Is.EqualTo("Port"));

                Run(1, default);
                Assert.That(_session.Position, Is.EqualTo(_spawn), "la simulation ne ramène pas la partie en arrière");
            }
        }

        [TestCase(-1f, 8)]
        [TestCase(1f, 20)]
        public void Block_ReducesOnlyFrontHits(float attackerSide, int expected)
        {
            Frame(new PlayerInput(secondaryPressed: true));

            int lost = _session.DamagePlayer(20, _player.Body.Center + new TileVector(0f, attackerSide));

            Assert.That(lost, Is.EqualTo(expected));
            Assert.That(_session.Health.Current, Is.EqualTo(100 - expected));
            Assert.That(_player.IsFlashing, Is.True);
        }

        [Test]
        public void Attack_UsesWhatTheInventoryHasEquipped()
        {
            _session.Inventory.Add("epee-acier", 1);
            _session.Inventory.Equip("epee-acier");
            _monsters.Add(1, TileRect.FromSize(_spawn.X - 0.3f, _spawn.Y - 1.1f, 0.6f, 1f));

            Frame(new PlayerInput(primaryPressed: true));

            Assert.That(_monsters.Hits, Is.EqualTo(new[] { (1, 15) }));
        }

        private void Run(int frames, PlayerInput input)
        {
            for (int i = 0; i < frames; i++)
            {
                Frame(input);
            }
        }

        /// <summary>Une image du jeu, dans l'ordre : joueur, position rendue, monstres, partie.</summary>
        private void Frame(PlayerInput input, Action? monsters = null)
        {
            _player.Step(Step, input);
            _session.MoveTo(_player.Position);
            monsters?.Invoke();
            _session.Tick(Step);
        }
    }
}
