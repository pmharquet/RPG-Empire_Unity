using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>
    /// Une panne volontaire des volumes doit se voir à chaque tir de face, sur chaque obstacle de la vraie carte pris seul :
    /// la borne de <see cref="PrismTolerance"/> ne doit pas la cacher.
    /// </summary>
    [Timeout(180_000)]
    public sealed class VolumeFaultTests : RealMapFixture
    {
        private const double Shrinkage = 0.01;
        private const float Radius = 0.1f;

        [TestCase("rectangles")]
        [TestCase("cercles")]
        [TestCase("ellipses")]
        [TestCase("polygones")]
        public void ObstacleRetreciDUnCentieme_VuAChaqueTir(string family) =>
            CheckFault(family, "rétrécis de 0,01", shape => FaultyShapes.Shrink(shape, Shrinkage));

        [TestCase("rectangles")]
        [TestCase("cercles")]
        [TestCase("ellipses")]
        [TestCase("polygones")]
        public void ObstacleManquant_VuAChaqueTir(string family) => CheckFault(family, "manquants", _ => null);

        /// <param name="damage">Volume posé à la place de l'obstacle, ou rien.</param>
        private void CheckFault(string family, string fault, Func<CollisionShape, CollisionShape?> damage)
        {
            int shapes = 0;
            int tooThin = 0;
            int missed = 0;
            double smallestShare = double.PositiveInfinity;
            foreach (CollisionShape shape in Map.Shapes.Where(shape => FamilyOf(shape) == family))
            {
                CheckTime();
                CollisionMap expected = SweepRule.AsVolumes(new CollisionMap(AreaAround(shape), new[] { shape }));
                CollisionShape volume = expected.Shapes[0];
                if (PrismTolerance.ShareOf(volume, volume.Bounds) <= 1)
                {
                    // Plus mince que la borne : PhysX peut le perdre sans que ce soit une panne.
                    tooThin++;
                    continue;
                }

                shapes++;
                CollisionShape? damaged = damage(shape);
                var actual = new CollisionMap(expected.Bounds, damaged == null ? Array.Empty<CollisionShape>() : new[] { damaged });
                OnMap(actual, volumes =>
                {
                    foreach (TilePoint direction in new[]
                        { new TilePoint(1, 0), new TilePoint(-1, 0), new TilePoint(0, 1), new TilePoint(0, -1) })
                    {
                        double share = ShootAt(expected, volume, direction, volumes)?.Share ?? 0;
                        missed += share > 1 ? 0 : 1;
                        smallestShare = Math.Min(smallestShare, share);
                    }
                });
            }

            TestContext.WriteLine(
                $"PANNE {family} {fault} : {shapes} obstacles, {4 * shapes} tirs, {missed} pannes non vues, au moins {SweepGap.FormatShare(smallestShare)} ; {tooThin} obstacles plus minces que la borne");
            Assert.That(shapes, Is.GreaterThan(0));
            Assert.That(missed, Is.Zero);
            Assert.That(tooThin, Is.LessThanOrEqualTo(1), "la borne cache trop d'obstacles");
        }

        /// <summary>Tir qui part une demi-tuile avant l'obstacle et finirait une demi-tuile après.</summary>
        private static SweepGap? ShootAt(CollisionMap expected, CollisionShape target, TilePoint direction, ObstacleVolumes volumes)
        {
            TilePoint inside = FaultyShapes.InsideOf(target);
            double before = 0.5 + Radius + (direction.X + direction.L > 0
                ? (direction.X * (inside.X - target.Bounds.MinX)) + (direction.L * (inside.L - target.Bounds.MinL))
                : (-direction.X * (target.Bounds.MaxX - inside.X)) - (direction.L * (target.Bounds.MaxL - inside.L)));
            var start = new Vector3(
                (float)(inside.X - (direction.X * before)), ObstacleVolumes.Height / 2f, (float)(inside.L - (direction.L * before)));
            float length = 1f + (float)Math.Abs((direction.X * target.Bounds.Width) + (direction.L * target.Bounds.Depth));
            bool isStopped = volumes.TryGetContact(
                start, Vector3.one * Radius, new Vector3((float)direction.X, 0f, (float)direction.L), length, out float distance);
            return SweepRule.FindGap(
                expected, TileRect.FromCenter(start.x, start.z, 2d * Radius, 2d * Radius), Radius, direction, length,
                isStopped ? distance : double.PositiveInfinity);
        }

        private static TileRect AreaAround(CollisionShape shape) => TileRect.FromBounds(
            shape.Bounds.MinX - 3, shape.Bounds.MinL - 3, shape.Bounds.MaxX + 3, shape.Bounds.MaxL + 3);
    }
}
