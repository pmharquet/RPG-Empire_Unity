using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Tests.EditMode.MonstersRuntime;

namespace RpgEmpire.Tests.EditMode.FrameRate
{
    /// <summary>
    /// Mêmes coups et mêmes dégâts à chaque cadence. Les appuis évitent l'instant exact où une recharge se termine :
    /// là, un pas d'écart suffit à accepter ou refuser un clic, et aucun joueur n'est aussi précis.
    /// </summary>
    public sealed class CombatFrameRateTests
    {
        private const float Center = 60f;
        private const double FightSeconds = 8d;
        private const float ArrowRange = 8f;
        private const float ArrowSpeed = 16f;
        private const float ArrowRadius = 0.1f;
        private const double ArrowReleaseDelay = 0.88d;

        [Test]
        public void ComboOfTwoBlows_LastsTheSame([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            // Second clic pendant le premier coup : 0,3 s et 0,3 s sans marcher.
            InputScript script = new InputScript().Hold(0d, 2d, 1f, 0f).Primary(0.5d, 0.65d);
            WorldReplay world = NewWorld();
            double started = -1d;
            double ended = -1d;
            world.Play(script, Frames.Cut(fps, 2d), time =>
            {
                bool attacking = world.Player.CurrentAttack != null;
                started = attacking && started < 0d ? time : started;
                ended = !attacking && started >= 0d && ended < 0d ? time : ended;
            });

            Assert.That(world.AttacksStarted, Is.EqualTo(2));
            Assert.That(ended - started, Is.EqualTo(0.6d).Within(Frames.Tolerance(fps)));

            // La distance perdue mesure la même durée, au pas près.
            Assert.That(
                world.Player.Position.X - Center,
                Is.EqualTo(PlayerMetrics.WalkSpeed * 1.4f).Within(PlayerMetrics.WalkSpeed / 60f * 1.01f));
        }

        [Test]
        public void LateClick_RestartsTheComboAtEveryRate(
            [ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            // Le combo tient 0,5 s après un coup de 0,3 s : à 0,95 s, le premier coup est encore en recharge.
            WorldReplay kept = NewWorld().Play(new InputScript().Primary(0.02d, 0.72d), Frames.Cut(fps, 2d));
            WorldReplay lost = NewWorld().Play(new InputScript().Primary(0.02d, 0.95d), Frames.Cut(fps, 2d));

            Assert.That(kept.AttacksStarted, Is.EqualTo(2));
            Assert.That(lost.AttacksStarted, Is.EqualTo(1));
        }

        [Test]
        public void Arrow_HasTheSameRangeAndSpeed([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            // Le rayon de la flèche s'ajoute à sa portée : juste avant, puis juste après cette limite.
            const float Near = ArrowRange + ArrowRadius - 0.02f;
            WorldReplay reached = Shoot(fps, Near, null, out double hitAt);
            WorldReplay tooFar = Shoot(fps, ArrowRange + ArrowRadius + 0.02f, null, out _);

            Assert.That(reached.HitsDealt, Is.EqualTo(new[] { 12 }));
            Assert.That(tooFar.HitsDealt, Is.Empty);
            Assert.That(hitAt, Is.EqualTo(0.1d + ArrowReleaseDelay + ((Near - ArrowRadius) / ArrowSpeed)).Within(Frames.Tolerance(fps)));
        }

        [Test]
        public void HitchedArrow_NeverSkipsItsTarget([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            for (double hitch = 0d; hitch < 1.6d; hitch += 1d / 60d)
            {
                Assert.That(Shoot(fps, 7f, hitch, out _).HitsDealt, Is.EqualTo(new[] { 12 }), $"à-coup à {hitch} s");
            }
        }

        [TestCase("goblin", 10, 2d)]
        [TestCase("ogre", 15, 2d)]
        [TestCase("orc", 20, 2d)]
        [TestCase("lucas", 45, 1d)]
        public void MonsterBlows_KeepTheirRhythmAndDamage(string type, int damage, double cooldown)
        {
            int[]? reference = null;
            foreach (int fps in Frames.Rates)
            {
                WorldReplay world = NewWorld(Stage.At(type, Center + 3f, Center + 0.2f));
                var times = new List<double>();
                world.Play(new InputScript(), Frames.Cut(fps, 8d), time =>
                {
                    while (times.Count < world.HitsTaken.Count)
                    {
                        times.Add(time);
                    }
                });

                reference ??= world.HitsTaken.ToArray();
                Assert.That(world.HitsTaken, Is.EqualTo(reference), $"{fps} images/s");
                Assert.That(world.HitsTaken[0], Is.EqualTo(damage));
                Assert.That(times[1] - times[0], Is.EqualTo(cooldown).Within(Frames.Tolerance(fps) + (1d / 60d)));
            }
        }

        [Test]
        public void SameFight_GivesTheSameBlowsAndDamage(
            [Values("goblin", "ogre", "orc", "lucas")] string type,
            [Values("epee", "garde", "recul", "arc")] string style)
        {
            var failures = new List<string>();
            for (int i = 0; i < 24; i++)
            {
                double angle = i * 2.39996d;
                float radius = 1.6f + (i * 0.18f);
                var offset = new TileVector((float)Math.Cos(angle) * radius, (float)Math.Sin(angle) * radius);
                Fight reference = Play(type, offset, style, 60, null);
                foreach (int fps in Frames.Rates)
                {
                    Fight fight = Play(type, offset, style, fps, null);
                    if (!fight.SameAs(reference))
                    {
                        failures.Add($"départ {i} à {fps} images/s : {fight} au lieu de {reference}");
                    }
                }
            }

            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        [Test]
        public void HitchWithoutAnyKeyPress_ChangesNothing(
            [Values("goblin", "ogre", "orc", "lucas")] string type,
            [Values("epee", "garde", "recul", "arc")] string style)
        {
            var offset = new TileVector(2.5f, 0.3f);
            Fight reference = Play(type, offset, style, 60, null);
            InputScript script = Script(style, new TileVector(1f, 0f));
            int hitches = 0;
            for (int step = 0; step < 240; step++)
            {
                double at = step / 60d;
                if (script.IsQuiet(at, at + Frames.HitchSeconds))
                {
                    Fight fight = Play(type, offset, style, 60, at);
                    Assert.That(fight.SameAs(reference), Is.True, $"à-coup à {at} s : {fight} au lieu de {reference}");
                    hitches++;
                }
            }

            Assert.That(hitches, Is.GreaterThan(20));
        }

        [Test]
        public void Hitch_NeverCountsABlowTwice(
            [Values("goblin", "ogre", "orc", "lucas")] string type,
            [Values("epee", "garde", "recul", "arc")] string style)
        {
            for (double hitch = 0d; hitch < 4d; hitch += 1d / 30d)
            {
                WorldReplay world = NewWorld(Stage.At(type, Center + 2.5f, Center + 0.3f));
                world.Play(Script(style, new TileVector(1f, 0f)), Frames.Cut(60, 4d, hitch));

                // Un seul monstre : jamais plus d'une blessure par coup lancé, d'un côté comme de l'autre.
                Assert.That(world.HitsDealt.Count, Is.LessThanOrEqualTo(world.AttacksStarted), $"à-coup à {hitch} s");
                Assert.That(
                    world.HitsTaken.Count, Is.LessThanOrEqualTo(world.Monsters.Actors[0].AttackCount), $"à-coup à {hitch} s");
            }
        }

        private static Fight Play(string type, TileVector offset, string style, int fps, double? hitch)
        {
            WorldReplay world = NewWorld(Stage.At(type, Center + offset.X, Center + offset.Y));
            TileVector toward = Math.Abs(offset.X) >= Math.Abs(offset.Y)
                ? new TileVector(Math.Sign(offset.X), 0f)
                : new TileVector(0f, Math.Sign(offset.Y));
            world.Play(Script(style, toward), Frames.Cut(fps, FightSeconds, hitch));
            return new Fight(world.HitsDealt, world.HitsTaken, world.Session.Health.Current);
        }

        /// <summary>Entrées sur des instants communs à toutes les cadences : les multiples de 1/6 s.</summary>
        private static InputScript Script(string style, TileVector toward)
        {
            const double Sixth = 1d / 6d;
            var script = new InputScript();
            switch (style)
            {
                case "epee":
                    script.Hold(0d, Sixth, toward.X, toward.Y).Primary(Times(1, 4));
                    break;
                case "garde":
                    script.Hold(0d, Sixth, toward.X, toward.Y).Secondary(Times(1, 7));
                    break;
                case "recul":
                    for (int i = 0; i < 8; i++)
                    {
                        float sign = i % 2 == 0 ? 1f : -1f;
                        script.Hold(i, i + 1, toward.X * sign, toward.Y * sign);
                    }

                    script.Primary(Times(2, 7));
                    break;
                default:
                    script.Hold(0d, Sixth, toward.X, toward.Y).Select(0d, 2).Primary(Times(1, 14));
                    break;
            }

            return script;

            double[] Times(int first, int every) =>
                Enumerable.Range(0, 48).Where(k => k >= first && (k - first) % every == 0).Select(k => k * Sixth).ToArray();
        }

        /// <summary>
        /// Tire vers le bas sur un gobelin dont le bord est à cette distance de l'emprise du joueur, d'où part la
        /// flèche. Il ne bouge pas : il est au-delà de ses 6,25 tuiles d'alerte.
        /// </summary>
        private static WorldReplay Shoot(int fps, float distance, double? hitch, out double hitAt)
        {
            float halfHeight = Stage.Catalog.Get("goblin").BoxSize.Y / 2f;
            WorldReplay world = NewWorld(Stage.At("goblin", Center, Center - distance - halfHeight));
            InputScript script = new InputScript().Select(0d, 2).Primary(0.1d);
            double time = -1d;
            world.Play(script, Frames.Cut(fps, 2d, hitch), end => time = time < 0d && world.HitsDealt.Count > 0 ? end : time);
            hitAt = time;
            return world;
        }

        private static WorldReplay NewWorld(params MonsterSpawn[] spawns) =>
            new WorldReplay(Maps.Open(256), new TileVector(Center, Center), new FixedRandom(), spawns);

        private readonly struct Fight
        {
            private readonly int[] _dealt;
            private readonly int[] _taken;
            private readonly int _health;

            public Fight(IEnumerable<int> dealt, IEnumerable<int> taken, int health)
            {
                _health = health;
                _dealt = dealt.ToArray();
                _taken = taken.ToArray();
            }

            public bool SameAs(Fight other) => _health == other._health
                && _dealt.SequenceEqual(other._dealt)
                && _taken.SequenceEqual(other._taken);

            public override string ToString() =>
                $"donnés [{string.Join(" ", _dealt)}] reçus [{string.Join(" ", _taken)}] PV {_health}";
        }
    }
}
