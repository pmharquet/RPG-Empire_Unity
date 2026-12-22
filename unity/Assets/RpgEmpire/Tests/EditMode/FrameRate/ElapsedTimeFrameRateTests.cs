using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Tests.EditMode.Interaction;
using RpgEmpire.Tests.EditMode.MonstersRuntime;

namespace RpgEmpire.Tests.EditMode.FrameRate
{
    /// <summary>Durées longues, comptées image après image : elles ne doivent pas dériver avec la cadence.</summary>
    public sealed class ElapsedTimeFrameRateTests
    {
        [Test]
        public void Herb_RegrowsAfterTwoMinutes([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            var herbs = new HerbPatches(new[] { new HerbSpot("herbe", new MapPosition(1f, 1f)) });
            herbs.TryHarvest("herbe", new FakeItemStore());
            int frames = 0;
            while (!herbs.IsGrown("herbe") && frames < 200 * fps)
            {
                herbs.Tick(1f / fps);
                frames++;
            }

            // Une image de retard, plus un dixième de seconde : 0,1 % de la durée, invisible.
            Assert.That(frames / (double)fps, Is.EqualTo(HerbPatches.RegrowthSeconds).Within(0.1d + (1d / fps)));
        }

        [Test]
        public void DayNightCycle_KeepsTime([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            var clock = new GameClock();
            for (int i = 0; i < fps * 720; i++)
            {
                clock.Tick(1f / fps);
            }

            // Un demi-cycle : 9 h devient 21 h. Une minute de jeu dure une seconde.
            Assert.That(clock.Hour, Is.EqualTo(21f).Within(1f / 60f));
        }

        [Test]
        public void DeadMonster_ReturnsAfterTheSameDelay([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            // Mort hors de l'écran : le délai court sans attendre.
            var world = new WorldReplay(
                Maps.Open(256), new TileVector(20f, 20f), new FixedRandom(), Stage.At("goblin", 100f, 100f));
            world.Monsters.Damage(0, 1000);
            double back = 0d;
            world.Play(new InputScript(), Frames.Cut(fps, 130d), time =>
            {
                if (back == 0d && world.Monsters.Actors[0].IsAlive)
                {
                    back = time;
                }
            });

            Assert.That(back, Is.EqualTo(world.Monsters.Ai.RespawnSeconds).Within(0.1d + Frames.Tolerance(fps)));
        }
    }
}
