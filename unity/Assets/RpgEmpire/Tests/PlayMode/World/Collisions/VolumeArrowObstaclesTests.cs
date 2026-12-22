using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>
    /// Une flèche du jeu, avancée image par image sur les volumes de la vraie carte, ne traverse aucun obstacle de
    /// <see cref="CollisionMap"/> et ne s'arrête trop tôt qu'à portée de la marge de PhysX (<see cref="SweepRule"/>).
    /// </summary>
    [Timeout(180_000)]
    public sealed class VolumeArrowObstaclesTests : RealMapFixture
    {
        private const int Shots = 3000;
        private const float Pixel = 1f / 48f;
        private const float StepSeconds = 1f / 60f;

        private static readonly Facing[] Facings = { Facing.Up, Facing.Down, Facing.Left, Facing.Right };

        private ProjectileDefinition _arrow = null!;

        [OneTimeSetUp]
        public void LoadArrow()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "RpgEmpire", "Data", "weapons.json"));
            _arrow = new CombatCatalog(JsonConvert.DeserializeObject<WeaponsData>(json)!).GetAttack("BOW_SHOOT1").Projectile!;
        }

        [TestCase("rectangles", 201)]
        [TestCase("cercles", 202)]
        [TestCase("ellipses", 203)]
        [TestCase("polygones", 204)]
        public void Tirs_ArretsJustes_RasantsEtCoinsCompris(string family, int seed)
        {
            CollisionShape[] shapes = Map.Shapes.Where(shape => FamilyOf(shape) == family).ToArray();
            var random = new System.Random(seed);
            CheckShots(Map, Volumes, family, 0.5, i => AimAt(shapes[random.Next(shapes.Length)].Bounds, Facings[i % 4], random));
        }

        [Test]
        public void Tirs_ArretsJustes_PartoutSurLaCarte()
        {
            var random = new System.Random(205);
            CheckShots(
                Map, Volumes, "partout", 0.1, i => new TileVector((float)Between(random, 0.5, 199.5), (float)Between(random, 0.5, 199.5)));
        }

        [Test]
        public void Tirs_ArretsJustes_VersLesBordsDeLaCarte() => OnEmptyMap((map, volumes) =>
        {
            var random = new System.Random(206);
            CheckShots(
                map, volumes, "bords", 0.2, i => new TileVector((float)Between(random, 0.2, 29.8), (float)Between(random, 0.2, 29.8)));
        });

        [Test]
        public void Requete_NAllouePas()
        {
            var from = new TileVector(100f, 100f);
            var to = new TileVector(108f, 100f);
            var obstacles = new VolumeArrowObstacles(Volumes);
            obstacles.TryGetContact(from, to, _arrow.Radius, out _);

            Assert.That(() => { GC.KeepAlive(new byte[64]); }, Is.AllocatingGCMemory(), "la mesure ne voit pas les allocations");
            Assert.That(() => { obstacles.TryGetContact(from, to, _arrow.Radius, out _); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>Un tir sur deux frôle un côté ou un coin de la cible, à moins de 2 px dedans ou dehors.</summary>
        private TileVector AimAt(TileRect target, Facing facing, System.Random random)
        {
            bool isVertical = facing == Facing.Up || facing == Facing.Down;
            double min = (isVertical ? target.MinX : target.MinL) - _arrow.Radius;
            double max = (isVertical ? target.MaxX : target.MaxL) + _arrow.Radius;
            double across = Between(random, min, max);
            if (random.Next(2) == 0)
            {
                across = (random.Next(2) == 0 ? min : max) + Between(random, -2 * Pixel, 2 * Pixel);
            }

            double before = _arrow.Radius + Between(random, 0.1, 4);
            return facing switch
            {
                Facing.Up => new TileVector((float)across, (float)(target.MinL - before)),
                Facing.Down => new TileVector((float)across, (float)(target.MaxL + before)),
                Facing.Left => new TileVector((float)(target.MaxX + before), (float)across),
                _ => new TileVector((float)(target.MinX - before), (float)across),
            };
        }

        /// <summary>
        /// Juge <see cref="Shots"/> tirs partis d'un point libre, et ceux partis d'un obstacle, qui doivent s'arrêter sur
        /// place. Aucun tir ne part de l'extérieur de la carte.
        /// </summary>
        /// <param name="minimumStopped">Part de tirs arrêtés sous laquelle le test ne prouverait rien.</param>
        private void CheckShots(
            CollisionMap map, ObstacleVolumes volumes, string name, double minimumStopped, Func<int, TileVector> pickOrigin)
        {
            var report = new SweepReport(name, map);
            var obstacles = new VolumeArrowObstacles(volumes);
            for (int i = 0; report.Count < Shots; i++)
            {
                CheckTime();
                Facing facing = Facings[i % 4];
                TileVector origin = pickOrigin(i);
                TileRect body = TileRect.FromCenter(origin.X, origin.Y, 2d * _arrow.Radius, 2d * _arrow.Radius);
                if (map.Bounds.Contains(body))
                {
                    TileVector forward = facing.ToVector();
                    report.Add(
                        body, _arrow.Radius, new TilePoint(forward.X, forward.Y), _arrow.Range, StopOf(origin, facing, obstacles));
                }
            }

            report.AssertRight(minimumStopped);
        }

        /// <summary>Distance où un obstacle arrête la flèche, ou l'infini si elle va au bout de sa portée.</summary>
        private double StopOf(TileVector origin, Facing facing, IArrowObstacles obstacles)
        {
            var flight = new ArrowFlight(origin, facing, _arrow, 1);
            while (flight.Advance(StepSeconds, Array.Empty<ArrowTarget>(), obstacles) == ArrowStatus.Flying)
            {
            }

            return flight.Status == ArrowStatus.HitObstacle ? flight.Travelled : double.PositiveInfinity;
        }
    }
}
