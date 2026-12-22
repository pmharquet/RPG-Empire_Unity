using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.MonstersRuntime;

namespace RpgEmpire.Tests.EditMode.FrameRate
{
    /// <summary>Boucle de pas : appuis brefs, images trop longues et mort au milieu d'une image.</summary>
    public sealed class WorldSimulationTests
    {
        private static readonly PlayerInput Click = new PlayerInput(primaryPressed: true);

        [Test]
        public void ClickOfOneFrame_GivesExactlyOneBlow([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            // À chaque image possible d'un quart de seconde : à 240 images/s, trois sur quatre ne simulent rien.
            for (int clickAt = 0; clickAt < fps / 4; clickAt++)
            {
                WorldReplay world = NewWorld();
                for (int i = 0; i < fps; i++)
                {
                    world.Tick(1f / fps, i == clickAt ? Click : default);
                }

                Assert.That(world.AttacksStarted, Is.EqualTo(1), $"clic à l'image {clickAt}");
            }
        }

        [Test]
        public void ClickDuringAHitch_GivesExactlyOneBlow()
        {
            // Douze pas dans l'image : un second service lancerait la suite du combo.
            WorldReplay world = NewWorld();
            world.Tick((float)Frames.HitchSeconds, Click);
            for (int i = 0; i < 60; i++)
            {
                world.Tick(1f / 60f, default);
            }

            Assert.That(world.AttacksStarted, Is.EqualTo(1));
        }

        [Test]
        public void TwoClicks_GiveTwoBlows([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            WorldReplay world = NewWorld();
            world.Play(new InputScript().Primary(0.1d, 0.25d), Frames.Cut(fps, 1d));

            Assert.That(world.AttacksStarted, Is.EqualTo(2));
        }

        [Test]
        public void ClickWaitingForAStep_IsForgottenWhenTheWorldStops()
        {
            WorldReplay world = NewWorld();
            world.Tick(1f / 240f, Click);
            Assert.That(world.AttacksStarted, Is.Zero, "aucun pas dans cette image");

            world.Stop();
            for (int i = 0; i < 240; i++)
            {
                world.Tick(1f / 240f, default);
            }

            Assert.That(world.AttacksStarted, Is.Zero);
        }

        [Test]
        public void VeryLongFrame_IsCutShort()
        {
            WorldReplay world = NewWorld();
            world.Tick(5f, new PlayerInput(new TileVector(1f, 0f)));

            float longest = PlayerMetrics.WalkSpeed * (FixedStepClock.MaxFrameSeconds + FixedStepClock.StepSeconds);
            Assert.That(world.Player.Position.X - 60f, Is.InRange(0.1f, longest));
        }

        [Test]
        public void DeathInTheMiddleOfALongFrame_EndsThere()
        {
            // Trois coups de Lucas, un par seconde, suffisent : l'à-coup commence juste avant chacun.
            WorldReplay reference = NewWorld(Stage.At("lucas", 61f, 60.2f));
            double diedAt = 0d;
            reference.Play(new InputScript(), Frames.Cut(60, 4d), time =>
                diedAt = diedAt == 0d && reference.Deaths > 0 ? time : diedAt);
            Assert.That(diedAt, Is.GreaterThan(0d));

            for (int before = 1; before < 12; before++)
            {
                WorldReplay world = NewWorld(Stage.At("lucas", 61f, 60.2f));
                world.Play(new InputScript(), Frames.Cut(60, 4d, diedAt - (before / 60d)));

                Assert.That(world.Deaths, Is.EqualTo(1));
                Assert.That(world.HitsTaken, Is.EqualTo(reference.HitsTaken));
                Assert.That(world.HitsTaken.Sum(), Is.EqualTo(world.Session.Health.Max), "aucun coup après la mort");
                Assert.That(world.Session.Health.Current, Is.EqualTo(world.Session.Health.Max));
                Assert.That(world.Player.Position.X, Is.EqualTo(NewGame.SpawnPosition.X));
                Assert.That(world.Player.Position.Y, Is.EqualTo(NewGame.SpawnPosition.Line));

                MonsterActor lucas = world.Monsters.Actors[0];
                Assert.That(lucas.Position, Is.EqualTo(lucas.SpawnPosition), "monstre remis à neuf");
            }
        }

        /// <summary>
        /// SYS-04 : le joueur avance avant les monstres. Un gobelin court donc dès le pas qui met le joueur à portée de
        /// sa vue, 6,25 tuiles, et non au suivant.
        /// </summary>
        [Test]
        public void Monster_ReactsToTheStepThePlayerJustTook()
        {
            WorldReplay world = NewWorld(Stage.At("goblin", 68f, 60f));
            MonsterActor goblin = world.Monsters.Actors[0];

            bool isSeen = false;
            for (int step = 0; step < 120 && !isSeen; step++)
            {
                world.Tick(1f / 60f, new PlayerInput(new TileVector(1f, 0f)));
                isSeen = goblin.PositionAt(0f).DistanceTo(world.Player.Body.Center) <= 6.25f;
                Assert.That(
                    goblin.Animation, Is.EqualTo(isSeen ? MonsterAnimation.Run : MonsterAnimation.Idle), $"pas {step}");
            }

            Assert.That(isSeen, Is.True);
        }

        private static WorldReplay NewWorld(params MonsterSpawn[] spawns) =>
            new WorldReplay(Maps.Open(256), new TileVector(60f, 60f), new FixedRandom(), spawns);
    }
}
