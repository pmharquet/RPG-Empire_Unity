using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>
    /// Les volumes physiques et <see cref="CollisionMap"/> doivent décrire les mêmes obstacles : la physique n'en
    /// traverse aucun, et ne s'arrête trop tôt que contre un obstacle à portée de sa marge (<see cref="SweepRule"/>).
    /// </summary>
    [Timeout(180_000)]
    public sealed class ObstacleVolumesTests : RealMapFixture
    {
        private const int Trips = 1000;
        private const float HalfHeight = 0.25f;
        private const int ObstacleMask = 1 << PhysicsLayers.Obstacle;

        [Test]
        public void Volumes_UnParForme_PlusLesQuatreBords()
        {
            Collider[] colliders = Volumes.GetComponentsInChildren<Collider>();

            Assert.That(colliders.OfType<BoxCollider>().Count(), Is.EqualTo(Map.Shapes.OfType<RectangleShape>().Count() + 4));
            Assert.That(colliders.OfType<CapsuleCollider>().Count(), Is.EqualTo(Map.Shapes.OfType<CircleShape>().Count()));
            Assert.That(
                colliders.OfType<MeshCollider>().Count(collider => collider.convex),
                Is.EqualTo(Map.Shapes.Count(shape => shape is EllipseShape || shape is ConvexPolygonShape)));
            Assert.That(colliders, Has.Length.EqualTo(Map.Shapes.Count + 4));
        }

        [Test]
        public void Volumes_ImmobilesSurLaCoucheObstacle_RegroupesParBlocs()
        {
            Collider[] colliders = Volumes.GetComponentsInChildren<Collider>();

            Assert.That(colliders.Select(collider => collider.gameObject.layer), Is.All.EqualTo(PhysicsLayers.Obstacle));
            Assert.That(Volumes.GetComponentsInChildren<Rigidbody>(), Is.Empty);
            foreach (Collider collider in colliders)
            {
                Vector3 local = collider.bounds.center - collider.transform.position;
                Assert.That(local.x, Is.InRange(-0.01f, ObstacleVolumes.BlockSize + 0.01f), collider.name);
                Assert.That(local.z, Is.InRange(-0.01f, ObstacleVolumes.BlockSize + 0.01f), collider.name);
            }
        }

        [TestCase("rectangles", 101)]
        [TestCase("cercles", 102)]
        [TestCase("ellipses", 103)]
        [TestCase("polygones", 104)]
        public void Balayage_ArretsJustes_AutourDes(string family, int seed)
        {
            CollisionShape[] shapes = Map.Shapes.Where(shape => FamilyOf(shape) == family).ToArray();
            var random = new System.Random(seed);

            CheckTrips(Map, Volumes, family, random, () =>
            {
                TileRect bounds = shapes[random.Next(shapes.Length)].Bounds;
                return new TilePoint(
                    Between(random, bounds.MinX - 1.5, bounds.MaxX + 1.5), Between(random, bounds.MinL - 1.5, bounds.MaxL + 1.5));
            }, 3, 0.2);
        }

        [Test]
        public void Balayage_ArretsJustes_AuBordDeLaCarte() => OnEmptyMap((map, volumes) =>
        {
            var random = new System.Random(105);
            CheckTrips(
                map, volumes, "bords", random, () => new TilePoint(Between(random, 1, 29), Between(random, 1, 29)), 20, 0.2);
        });

        [Test]
        public void Balayage_ArretsJustes_SurDeLongsTrajets()
        {
            var random = new System.Random(106);
            CheckTrips(
                Map, Volumes, "longs trajets", random, () => new TilePoint(Between(random, 1, 199), Between(random, 1, 199)), 40, 0.4);
        }

        [UnityTest]
        public IEnumerator Creation_CoutMesure()
        {
            var milliseconds = new List<double>();
            var nativeBytes = new List<long>();
            var managedBytes = new List<long>();
            for (int run = 0; run < 5; run++)
            {
                yield return null;
                yield return Resources.UnloadUnusedAssets();
                long managedBefore = GC.GetTotalMemory(true);
                long nativeBefore = Profiler.GetTotalAllocatedMemoryLong();
                var watch = Stopwatch.StartNew();

                ObstacleVolumes volumes = ObstacleVolumes.Create(Map);
                Physics.SyncTransforms();
                Physics.CheckSphere(Vector3.zero, 0.1f, ObstacleMask);

                milliseconds.Add(watch.Elapsed.TotalMilliseconds);
                nativeBytes.Add(Profiler.GetTotalAllocatedMemoryLong() - nativeBefore);
                managedBytes.Add(GC.GetTotalMemory(true) - managedBefore);
                Object.Destroy(volumes.gameObject);
            }

            TestContext.WriteLine(
                $"COUT {Map.Shapes.Count} formes : {string.Join(" / ", milliseconds.Select(ms => ms.ToString("0.0")))} ms ; " +
                $"natif {string.Join(" / ", nativeBytes.Select(bytes => bytes / 1024))} Ko ; " +
                $"géré {string.Join(" / ", managedBytes.Select(bytes => bytes / 1024))} Ko");
            Assert.That(milliseconds.OrderBy(ms => ms).ElementAt(2), Is.LessThan(1000));
            Assert.That(nativeBytes.OrderBy(bytes => bytes).ElementAt(2), Is.LessThan(20L << 20));
        }

        /// <summary>
        /// Trajets selon X puis selon L, comme un déplacement. Le second balayage part de l'arrêt du domaine : après un
        /// premier arrêt, il longe souvent l'obstacle à portée de la marge de PhysX.
        /// </summary>
        /// <param name="minimumStopped">Part de balayages arrêtés sous laquelle le test ne prouverait rien.</param>
        private void CheckTrips(
            CollisionMap map, ObstacleVolumes volumes, string name, System.Random random, Func<TilePoint> pickStart,
            double reach, double minimumStopped)
        {
            Footprint[] footprints = { Footprint.Player, Footprint.FromPixels(-16, -24, 32, 48) };
            var report = new SweepReport(name, map);
            for (int trip = 0; trip < Trips;)
            {
                CheckTime();
                TileRect start = footprints[trip % footprints.Length].At(pickStart());
                if (map.IsBlocked(start))
                {
                    continue;
                }

                trip++;
                double deltaX = Between(random, -reach, reach);
                double deltaL = Between(random, -reach, reach);
                Sweep(report, volumes, start, new TilePoint(Math.Sign(deltaX), 0), Math.Abs(deltaX));
                TileRect afterX = start.Translate(map.Move(start, deltaX, 0).DeltaX, 0);
                Sweep(report, volumes, afterX, new TilePoint(0, Math.Sign(deltaL)), Math.Abs(deltaL));
            }

            report.AssertRight(minimumStopped);
        }

        private static void Sweep(
            SweepReport report, ObstacleVolumes volumes, TileRect body, TilePoint direction, double length)
        {
            bool isStopped = volumes.TryGetContact(
                new Vector3((float)body.Center.X, ObstacleVolumes.Height / 2f, (float)body.Center.L),
                new Vector3((float)body.Width / 2f, HalfHeight, (float)body.Depth / 2f),
                new Vector3((float)direction.X, 0f, (float)direction.L), (float)length, out float distance);
            report.Add(body, HalfHeight, direction, length, isStopped ? distance : double.PositiveInfinity);
        }
    }
}
