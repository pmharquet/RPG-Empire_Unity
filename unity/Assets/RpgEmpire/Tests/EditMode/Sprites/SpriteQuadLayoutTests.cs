using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Animation;

namespace RpgEmpire.Tests.EditMode.Sprites
{
    public sealed class SpriteQuadLayoutTests
    {
        private const float Unit = 2f / 48f;

        private static readonly SpriteQuadLayout Player = new SpriteQuadLayout(64, 64, 32f, 20f, Unit);

        private static readonly SpriteQuadLayout Herb = new SpriteQuadLayout(64, 64, 32f, 20f, Unit, true);

        [TestCase(false)]
        [TestCase(true)]
        public void ImageProjeteeIdentiqueAuQuadPlatPourChaqueCalque(bool hasFlatLayer)
        {
            var layout = hasFlatLayer ? Herb : Player;
            for (var layer = 0; layer < 5; layer++)
            {
                for (var vertex = 0; vertex < SpriteQuadLayout.VerticesPerLayer; vertex++)
                {
                    layout.GetPosition(layer, vertex, out var x, out var y, out var z);
                    layout.GetUv(new SpriteCell(0, 0), 1f, 1f, vertex, out var u, out var v);

                    // y_écran = y + z ; l'art fait 64 px, pieds à 20 px du bas.
                    Assert.That(x, Is.EqualTo((u * 64f - 32f) * Unit).Within(1e-5));
                    Assert.That(y + z, Is.EqualTo((v * 64f - 20f) * Unit).Within(1e-5));
                }
            }
        }

        [Test]
        public void CalquesDeboutExactementSuperposesEtAuDessusDuSol()
        {
            for (var vertex = 0; vertex < SpriteQuadLayout.VerticesPerLayer; vertex++)
            {
                Player.GetPosition(0, vertex, out var x, out var y, out var z);
                Player.GetPosition(4, vertex, out var frontX, out var frontY, out var frontZ);

                Assert.That(y, Is.GreaterThanOrEqualTo(0f));
                Assert.That((frontX, frontY, frontZ), Is.EqualTo((x, y, z)));
            }
        }

        [Test]
        public void SeulLePremierCalqueEstAPlat()
        {
            Herb.GetPosition(0, 5, out _, out var groundY, out var groundZ);
            Herb.GetPosition(1, 5, out _, out var plantY, out _);

            Assert.That(groundY, Is.Zero);
            Assert.That(groundZ, Is.GreaterThan(1f));
            Assert.That(plantY, Is.GreaterThan(1f));
        }

        [Test]
        public void MotteEtPlanteAProfondeurEgaleDansLeShader()
        {
            for (var row = 0; row < 200 * 48; row += 7)
            {
                for (var height = 0f; height < 8f; height += 0.5f)
                {
                    for (var vertex = 0; vertex < SpriteQuadLayout.VerticesPerLayer; vertex++)
                    {
                        Assert.That(AboveFeet(1, vertex), Is.EqualTo(AboveFeet(0, vertex)), $"{row}, {height}, {vertex}");
                    }

                    // Même calcul que RpgGetDepthPosition, en simple précision.
                    float AboveFeet(int layer, int vertex)
                    {
                        Herb.GetPosition(layer, vertex, out _, out var y, out var z);
                        float feetZ = (row / 48f) - height;
                        float worldY = height + y;
                        float worldZ = feetZ + z;
                        return MathF.Round(((worldY - height) + (worldZ - feetZ)) * 1024f) / 1024f;
                    }
                }
            }
        }

        [Test]
        public void UvDuneCelluleLigneZeroEnHaut()
        {
            Player.GetUv(new SpriteCell(1, 3), 1f / 8f, 1f / 4f, 0, out var u, out var bottom);
            Player.GetUv(new SpriteCell(1, 3), 1f / 8f, 1f / 4f, 5, out var right, out var top);

            Assert.That(new[] { u, right, bottom, top }, Is.EqualTo(new[] { 0.375f, 0.5f, 0.5f, 0.75f }).Within(1e-6));
        }

        [Test]
        public void TrianglesTournesVersLaCamera()
        {
            var indices = new ushort[3 * SpriteQuadLayout.IndicesPerLayer];
            SpriteQuadLayout.WriteIndices(2, indices);

            for (var i = 2 * SpriteQuadLayout.IndicesPerLayer; i < indices.Length; i += 3)
            {
                var (ax, ay) = Screen(indices[i]);
                var (bx, by) = Screen(indices[i + 1]);
                var (cx, cy) = Screen(indices[i + 2]);

                // Aire signée négative : sens horaire à l'écran, donc face avant pour Unity.
                Assert.That((bx - ax) * (cy - ay) - (by - ay) * (cx - ax), Is.LessThan(0f));
            }

            (float, float) Screen(int index)
            {
                Assert.That(index / SpriteQuadLayout.VerticesPerLayer, Is.EqualTo(2));
                Player.GetPosition(2, index % SpriteQuadLayout.VerticesPerLayer, out var x, out var y, out var z);
                return (x, y + z);
            }
        }
    }
}
