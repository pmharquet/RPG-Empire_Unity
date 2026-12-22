using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.Combat;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class PlayerSimulationTests
    {
        private const float Step = FixedStepClock.StepSeconds;

        private static readonly TileVector Spawn = new TileVector(20f, 20f);
        private static readonly TileVector Right = new TileVector(1f, 0f);
        private static readonly PlayerInput Primary = new PlayerInput(primaryPressed: true);

        private PlayerCombat _combat = null!;
        private FakeWalls _walls = null!;
        private FakeMonsters _monsters = null!;
        private Health _health = null!;
        private PlayerSimulation _player = null!;

        [SetUp]
        public void SetUp()
        {
            _combat = new PlayerCombat(CombatTestData.LoadCatalog());
            _walls = new FakeWalls();
            _monsters = new FakeMonsters();
            _health = new Health(PlayerMetrics.MaxHealth);
            _player = new PlayerSimulation(_combat, _health, _walls, _walls, _monsters, Spawn);
        }

        [TestCase(false, 3.125f, PlayerState.Walking)]
        [TestCase(true, 6.25f, PlayerState.Running)]
        public void OneSecond_CoversTheExpectedDistance(bool run, float tiles, PlayerState state)
        {
            Run(60, new PlayerInput(new TileVector(1f, 1f), run));

            Assert.That((_player.Position - Spawn).Length, Is.EqualTo(tiles).Within(1e-3f));
            Assert.That(_player.State, Is.EqualTo(state));
        }

        [Test]
        public void SmoothedPosition_GoesFromThePreviousStepToTheLast()
        {
            _player.Step(Step, new PlayerInput(Right));

            Assert.That(_player.PositionAt(0f), Is.EqualTo(Spawn));
            Assert.That(_player.PositionAt(1f).X, Is.EqualTo(_player.Position.X).Within(1e-5f));
            Assert.That(_player.PositionAt(0.5f).X, Is.EqualTo(Spawn.X + (3.125f * Step / 2f)).Within(1e-5f));
        }

        // JOU-06 et CHOIX-41. La hitbox déborde des pieds de 15 px : contre un monstre à x = 21, ils restent à 20,6875.
        [Test]
        public void Monster_StopsThePlayer_WhoSlidesAlongIt_NoFasterThanHeWalks()
        {
            const float Contact = 20.6875f;
            const float HalfPixel = 0.5f / 48f;
            _monsters.Add(1, TileRect.FromSize(21f, 19.5f, 0.7f, 2.5f));

            Run(60, new PlayerInput(Right));

            Assert.That(_player.Position.X, Is.EqualTo(Contact).Within(HalfPixel), "arrêté au contact");
            Assert.That(_player.Position.Y, Is.EqualTo(20f));

            // En marche, 150 px/s : 2,5 px par pas, dont 1,77 le long du monstre en diagonale.
            for (int i = 0; i < 30; i++)
            {
                TileVector before = _player.Position;
                _player.Step(Step, new PlayerInput(new TileVector(1f, 1f)));
                Assert.That((_player.Position - before).Length * 48f, Is.LessThan(2.51f), "pas plus vite qu'en marchant");
                Assert.That(_player.Position.X, Is.EqualTo(Contact).Within(HalfPixel), "ne traverse pas");
            }

            Assert.That((_player.Position.Y - 20f) * 48f, Is.EqualTo(53.03f).Within(0.5f), "glisse le long du monstre");
        }

        [Test]
        public void OpenInterface_StopsThePlayer()
        {
            Run(30, new PlayerInput(Right, primaryPressed: true, interfaceOpen: true));

            Assert.That(_player.Position, Is.EqualTo(Spawn));
            Assert.That(_player.CurrentAttack, Is.Null);
        }

        [Test]
        public void Slash_HitsEachMonsterOnce_WithTheBonus_AndRoots()
        {
            _combat.Modifiers = new CombatModifiers(oneHandedBonus: 5);
            AddMonstersBelow();
            var started = new List<string>();
            _player.AttackStarted += attack => started.Add(attack.Definition.Id);

            _player.Step(Step, Primary);
            Run(10, new PlayerInput(Right));

            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1" }));
            Assert.That(_monsters.Hits, Is.EquivalentTo(new[] { (1, 15), (2, 15) }));
            Assert.That(_player.Position, Is.EqualTo(Spawn));
        }

        [Test]
        public void KillingATarget_DoesNotSkipTheOthers()
        {
            _monsters.DieOnHit = true;
            AddMonstersBelow();

            _player.Step(Step, Primary);

            Assert.That(_monsters.Hits.Select(hit => hit.Id), Is.EquivalentTo(new[] { 1, 2 }));
            Assert.That(_monsters.Living, Is.Empty);
        }

        [Test]
        public void SecondClick_ChainsTheCombo()
        {
            var started = new List<string>();
            _player.AttackStarted += attack => started.Add(attack.Definition.Id);

            _player.Step(Step, Primary);
            Run(5, default);
            _player.Step(Step, Primary);
            Run(20, default);

            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1", "ONE_SLASH2" }));
        }

        [Test]
        public void Arrow_FliesThenHitsOnce_WithTheBonus()
        {
            _combat.Modifiers = new CombatModifiers(bowBonus: 15);
            TileVector center = PlayerBody.At(Spawn).Center;
            _monsters.Add(7, TileRect.FromCenter(center + new TileVector(5f, 0f), 0.7f, 1f));
            Aim(Right, 2);

            _player.Step(Step, Primary);
            Run(54, default);

            Assert.That(_player.Arrows.Count, Is.EqualTo(1));
            FlyingArrow arrow = _player.Arrows[0];
            Assert.That(arrow.PositionAt(1f).X, Is.GreaterThan(arrow.PositionAt(0f).X));
            Assert.That(_monsters.Hits, Is.Empty);

            Run(60, default);
            Assert.That(_monsters.Hits, Is.EqualTo(new[] { (7, 27) }));
            Assert.That(_player.Arrows, Is.Empty);
        }

        [Test]
        public void Arrow_StopsOnAWall()
        {
            _walls.ArrowContact = 0f;
            _monsters.Add(7, TileRect.FromSize(23f, 19f, 1f, 3f));
            Aim(Right, 2);

            _player.Step(Step, Primary);
            Run(90, default);

            Assert.That(_monsters.Hits, Is.Empty);
            Assert.That(_player.Arrows, Is.Empty);
        }

        [Test]
        public void LostHealth_FlashesBriefly()
        {
            _health.TakeDamage(18);
            Assert.That(_player.IsFlashing, Is.True);

            Run(8, default);
            Assert.That(_player.IsFlashing, Is.False);
        }

        [TestCase(1, 6)]
        [TestCase(2, 12)]
        public void TenHitsInOneSecond_FlashTwice_ButAllHurt(int hitsTogether, int stepsBetween)
        {
            int flashes = 0;
            bool wasFlashing = false;
            for (int step = 0; step < 60; step++)
            {
                for (int hit = 0; step % stepsBetween == 0 && hit < hitsTogether; hit++)
                {
                    _health.TakeDamage(5);
                }

                flashes += _player.IsFlashing && !wasFlashing ? 1 : 0;
                wasFlashing = _player.IsFlashing;
                _player.Step(Step, default);
            }

            Assert.That(flashes, Is.EqualTo(2));
            Assert.That(_health.Current, Is.EqualTo(PlayerMetrics.MaxHealth - 50));
        }

        [Test]
        public void StopFlash_LeavesTheAttackInProgress()
        {
            Aim(Right, 0);
            _player.Step(Step, Primary);
            _health.TakeDamage(18);
            ActiveAttack? attack = _player.CurrentAttack;
            Assert.That(attack, Is.Not.Null);

            _player.StopFlash();

            Assert.That(_player.IsFlashing, Is.False);
            Assert.That(_player.CurrentAttack, Is.SameAs(attack));
        }

        [Test]
        public void Place_CancelsEverythingInProgress_ButKeepsFacingAndSet()
        {
            Aim(Right, 2);
            _player.Step(Step, Primary);
            Run(54, default);
            Assert.That(_player.Arrows.Count, Is.EqualTo(1), "une flèche en vol");
            Aim(Right, 0);
            _player.Step(Step, new PlayerInput(Right));
            _player.Step(Step, Primary);
            _health.TakeDamage(1);
            Assert.That(_player.CurrentAttack, Is.Not.Null);
            var destination = new TileVector(3f, 4f);

            _player.Place(destination);

            Assert.That(_player.Position, Is.EqualTo(destination));
            Assert.That(_player.PositionAt(0f), Is.EqualTo(destination), "sans glissement");
            Assert.That(_player.CurrentAttack, Is.Null);
            Assert.That(_player.Arrows, Is.Empty);
            Assert.That(_player.IsFlashing, Is.False);
            Assert.That(_player.State, Is.EqualTo(PlayerState.Standing));
            Assert.That(_player.Facing, Is.EqualTo(Facing.Right));
            Assert.That(_player.SetIndex, Is.Zero);
        }

        [Test]
        public void Place_DuringAnAttack_KeepsTheWeaponSet()
        {
            Aim(Right, 2);
            _player.Step(Step, Primary);

            _player.Place(Spawn);

            Assert.That(_player.CurrentAttack, Is.Null);
            Assert.That(_player.SetIndex, Is.EqualTo(2));
            Assert.That(_player.Facing, Is.EqualTo(Facing.Right));
        }

        /// <summary>Tourne le joueur et change son set, sans faire passer de temps.</summary>
        private void Aim(TileVector direction, int setIndex) =>
            _combat.Tick(0f, new PlayerInput(direction, selectedSet: setIndex), _player.Body);

        private void Run(int steps, PlayerInput input)
        {
            for (int i = 0; i < steps; i++)
            {
                _player.Step(Step, input);
            }
        }

        /// <summary>Deux monstres devant le joueur, qui regarde vers le bas, sans le toucher.</summary>
        private void AddMonstersBelow()
        {
            _monsters
                .Add(1, TileRect.FromSize(Spawn.X - 0.7f, Spawn.Y - 1.1f, 0.6f, 1f))
                .Add(2, TileRect.FromSize(Spawn.X + 0.1f, Spawn.Y - 1.1f, 0.6f, 1f));
        }
    }
}
