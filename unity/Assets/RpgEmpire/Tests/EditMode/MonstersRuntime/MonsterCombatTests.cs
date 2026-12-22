using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.Combat;
using RpgEmpire.Tests.EditMode.Session;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    /// <summary>Monstres et joueur branchés l'un sur l'autre, avec les vraies règles de combat.</summary>
    public sealed class MonsterCombatTests
    {
        private static readonly PlayerInput Primary = new PlayerInput(primaryPressed: true);

        // Pieds du joueur, tourné vers le bas ; le milieu de sa boîte est 10 px plus haut.
        private static readonly TileVector Feet = new TileVector(10f, 10f);

        [Test]
        public void Target_ExposesTheBodyAndDeath()
        {
            GameSession session = SessionAtFeet();
            var target = new PlayerMonsterTarget(session.Health, session.DamagePlayer);
            Assert.That(target.IsAlive, Is.False, "pas encore de joueur");

            target.Player = PlayerOf(session);

            Assert.That(target.IsAlive, Is.True);
            Assert.That(target.BoxCenter.X, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(target.BoxCenter.Y, Is.EqualTo(10f + (10f / 48f)).Within(1e-4f));
            Assert.That(target.BoxSize.X, Is.EqualTo(30f / 48f).Within(1e-4f));
            Assert.That(target.BoxSize.Y, Is.EqualTo(20f / 48f).Within(1e-4f));

            target.TakeHit(500, new TileVector(10f, 9f));
            Assert.That(target.IsAlive, Is.False);
        }

        [Test]
        public void MonsterHit_KeepsTheSideItComesFrom()
        {
            GameSession session = SessionAtFeet();
            PlayerSimulation player = PlayerOf(session);
            var target = new PlayerMonsterTarget(session.Health, session.DamagePlayer) { Player = player };
            player.Step(FixedStepClock.StepSeconds, new PlayerInput(secondaryPressed: true));

            target.TakeHit(50, new TileVector(10f, 9f));
            int fromTheFront = session.Health.Max - session.Health.Current;
            target.TakeHit(50, new TileVector(10f, 12f));
            int fromBehind = session.Health.Max - session.Health.Current - fromTheFront;

            Assert.That(fromTheFront, Is.LessThan(fromBehind));
            Assert.That(fromBehind, Is.EqualTo(50));
        }

        // CBT-10 : ni invulnérabilité après un coup, ni recul.
        [Test]
        public void TwoHitsInTheSameFrame_BothHurtThePlayer_WithoutMovingHim()
        {
            GameSession session = SessionAtFeet();
            PlayerSimulation player = PlayerOf(session);
            var target = new PlayerMonsterTarget(session.Health, session.DamagePlayer) { Player = player };
            Assert.That(session.Health.Current, Is.EqualTo(100));

            target.TakeHit(10, new TileVector(10f, 9f));
            Assert.That(session.Health.Current, Is.EqualTo(90));
            target.TakeHit(15, new TileVector(10f, 12f));
            Assert.That(session.Health.Current, Is.EqualTo(75));

            for (int i = 0; i < 60; i++)
            {
                Assert.That(player.Position, Is.EqualTo(new TileVector(10f, 10f)), $"pas {i}");
                player.Step(FixedStepClock.StepSeconds, default);
            }
        }

        // Un lapin ignore le joueur même quand il est touché (MOB-12) : s'il bouge, c'est un recul.
        [Test]
        public void TwoHitsInTheSameFrame_BothHurtTheMonster_WithoutMovingIt()
        {
            Stage stage = CreateStage(Stage.At("rabbit", 5f, 5f));
            TileVector before = stage[0].Position;
            Assert.That(stage[0].Health, Is.EqualTo(40));

            stage.Simulation.Damage(0, 10);
            Assert.That(stage[0].Health, Is.EqualTo(30));
            stage.Simulation.Damage(0, 12);
            Assert.That(stage[0].Health, Is.EqualTo(18));

            Assert.That(stage[0].Position, Is.EqualTo(before));
            stage.Run(1f, () => Assert.That(stage[0].Position, Is.EqualTo(before)));
        }

        // CBT-10 : pas de critique. La fente tranchante retire 10 PV (CBT-03), le coup d'un gobelin aussi.
        [Test]
        public void HundredHits_GivenOrTaken_AllDealTheSameDamage()
        {
            Stage stage = CreateStage(Stage.At("goblin", 10f, 9.2f));
            PlayerSimulation attacker = PlayerOn(stage);
            var given = new List<int>();
            stage.Simulation.Damaged += (_, lost) => given.Add(lost);

            GameSession session = SessionAtFeet();
            var target = new PlayerMonsterTarget(session.Health, session.DamagePlayer) { Player = PlayerOf(session) };
            var taken = new List<int>();
            session.Health.Damaged += lost => taken.Add(lost);

            for (int hit = 0; hit < 100; hit++)
            {
                stage.Simulation.ResetAll();
                attacker.Step(FixedStepClock.StepSeconds, Primary);

                // 1,5 s : le coup dure 0,3 s et se recharge en 1 s.
                for (int i = 0; i < 90; i++)
                {
                    attacker.Step(FixedStepClock.StepSeconds, default);
                }

                target.TakeHit(10, new TileVector(10f, 9f));
                session.Health.Heal(10);
            }

            Assert.That(given, Is.EqualTo(Enumerable.Repeat(10, 100)));
            Assert.That(taken, Is.EqualTo(Enumerable.Repeat(10, 100)));
        }

        [Test]
        public void PlayerAttack_HitsEachMonsterInFrontOnce()
        {
            Stage stage = CreateStage(
                Stage.At("goblin", 9.8f, 9.2f), Stage.At("goblin", 10.3f, 9.2f), Stage.At("goblin", 10f, 12f));
            PlayerSimulation player = PlayerOn(stage);
            int[] before = HealthOf(stage);

            player.Step(FixedStepClock.StepSeconds, Primary);
            int damage = player.CurrentAttack!.Damage;
            player.Step(FixedStepClock.StepSeconds, default);

            Assert.That(damage, Is.GreaterThan(0));
            Assert.That(
                HealthOf(stage), Is.EqualTo(new[] { before[0] - damage, before[1] - damage, before[2] }));
        }

        [Test]
        public void PlayerAttack_KillsSeveralMonstersAtOnce()
        {
            Stage stage = CreateStage(Stage.At("goblin", 9.8f, 9.2f), Stage.At("goblin", 10.3f, 9.2f));
            var targets = new MonsterTargets(stage.Simulation);
            PlayerSimulation player = PlayerOn(stage, targets);
            stage.Simulation.Damage(0, stage[0].Health - 1);
            stage.Simulation.Damage(1, stage[1].Health - 1);
            Assert.That(targets.Living.Count, Is.EqualTo(2));

            player.Step(FixedStepClock.StepSeconds, Primary);

            Assert.That(targets.Living, Is.Empty);
        }

        [Test]
        public void Arrow_StopsOnTheFirstLivingMonster()
        {
            Stage stage = CreateStage(
                Stage.At("goblin", 10f, 8f), Stage.At("goblin", 10f, 6f), Stage.At("goblin", 10f, 4f));
            PlayerSimulation player = PlayerOn(stage);
            int[] before = HealthOf(stage);
            stage.Simulation.Damage(0, before[0]);

            player.Step(FixedStepClock.StepSeconds, new PlayerInput(primaryPressed: true, selectedSet: 2));
            int damage = player.CurrentAttack!.Damage;
            for (int i = 0; i < 240; i++)
            {
                player.Step(FixedStepClock.StepSeconds, default);
            }

            Assert.That(damage, Is.GreaterThan(0));
            Assert.That(HealthOf(stage), Is.EqualTo(new[] { 0, before[1] - damage, before[2] }));
        }

        [Test]
        public void Targets_FollowTheMonstersAndTheirDeaths()
        {
            Stage stage = CreateStage(Stage.At("rabbit", 5f, 5f), Stage.At("goblin", 12f, 5f));
            var targets = new MonsterTargets(stage.Simulation);
            Assert.That(targets.Living.Select(target => target.Id), Is.EqualTo(new[] { 0, 1 }));

            stage.Target.BoxCenter = new TileVector(12f, 9f);
            stage.Run(1f);
            TileVector shown = targets.Living[1].Bounds.Center;
            Assert.That(shown.Y, Is.EqualTo(stage[1].Position.Y).Within(1e-4f).And.GreaterThan(6f));

            targets.Hurt(0, 999);
            Assert.That(targets.Living.Select(target => target.Id), Is.EqualTo(new[] { 1 }));

            stage.Simulation.ResetAll();
            Assert.That(targets.Living.Select(target => target.Id), Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void Death_GivesTheLootToTheSessionOnce()
        {
            GameSession session = SessionFixtures.NewSession();
            var simulation = new MonsterSimulation(
                Stage.Catalog,
                new[] { Stage.At("goblin", 10f, 10f) },
                Maps.Open(20),
                new FakeTarget(),
                session.DamageMonster,
                new FixedRandom());
            var announced = new List<string>();
            session.MonsterLooted += looted => announced.Add(looted.MonsterId);
            simulation.Died += death => announced.Add(death.TypeId + " " + session.Inventory.Count("peau-gobelin"));

            simulation.Damage(0, 999);
            simulation.Damage(0, 999);

            Assert.That(announced, Is.EqualTo(new[] { "goblin", "goblin 1" }));
        }

        private static Stage CreateStage(params MonsterSpawn[] spawns) =>
            new Stage(Maps.Open(20), spawns);

        private static GameSession SessionAtFeet()
        {
            GameSession session = SessionFixtures.NewSession();
            session.MoveTo(Feet);
            return session;
        }

        private static PlayerSimulation PlayerOf(GameSession session)
        {
            Stage stage = CreateStage();
            var obstacles = new MapObstacles(stage.Map);
            return SessionPlayer.Create(session, obstacles, obstacles, new MonsterTargets(stage.Simulation));
        }

        private static PlayerSimulation PlayerOn(Stage stage, MonsterTargets? targets = null)
        {
            var obstacles = new MapObstacles(stage.Map);
            return new PlayerSimulation(
                new PlayerCombat(CombatTestData.LoadCatalog()),
                new Health(PlayerMetrics.MaxHealth),
                obstacles,
                obstacles,
                targets ?? new MonsterTargets(stage.Simulation),
                Feet);
        }

        private static int[] HealthOf(Stage stage) => stage.Simulation.Actors.Select(actor => actor.Health).ToArray();
    }
}
