using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>Le relief relu du fichier vaut celui du solveur, au bit près.</summary>
    public sealed class GroundReliefFileTests
    {
        private static readonly float[] Heights = { 0, -0.25f, 1f / 3, 6, -1, 0.1f, float.Epsilon, 1e9f };

        [Test]
        public void EveryCornerKeepsItsBits()
        {
            GroundRelief ground = Create(3, 2, cell => new TileSurface(
                Heights[cell], Heights[cell + 1], Heights[cell + 2], Heights[(cell + 3) % Heights.Length]));
            byte[] written = Write(ground);

            GroundRelief read = GroundReliefFile.Read(new MemoryStream(written));

            Assert.That(written, Has.Length.EqualTo(16 + 3 * 2 * 16));
            Assert.That((read.Width, read.Height), Is.EqualTo((3, 2)));
            Assert.That(read[1, 1], Is.EqualTo(ground[1, 1]));
            Assert.That(Write(read), Is.EqualTo(written));
        }

        [Test]
        public void StreamStaysOpenAndStopsAfterTheRelief()
        {
            var stream = new MemoryStream();
            GroundReliefFile.Write(Create(2, 2, cell => TileSurface.Flat(cell)), stream);
            stream.WriteByte(42);
            stream.Position = 0;

            GroundReliefFile.Read(stream);

            Assert.That(stream.ReadByte(), Is.EqualTo(42));
        }

        [Test]
        public void BrokenFilesAreRejected()
        {
            byte[] written = Write(Create(2, 2, cell => TileSurface.Flat(cell)));
            byte[] otherVersion = written.ToArray();
            otherVersion[4]++;
            byte[] noWidth = written.ToArray();
            noWidth[8] = 0;

            Assert.Throws<EndOfStreamException>(() => Read(written.Take(written.Length - 1)));
            Assert.Throws<InvalidDataException>(() => Read(otherVersion));
            Assert.Throws<InvalidDataException>(() => Read(noWidth));
            Assert.Throws<InvalidDataException>(() => Read(new byte[16]));
        }

        [Test]
        public void GameMapReadBackGivesTheSameGroundAndTheSameMeshes()
        {
            GameMap game = GameMap.Instance;
            byte[] written = Write(game.Ground);
            GroundRelief read = Read(written);

            Assert.That(Write(read).SequenceEqual(written), "fichier réécrit");
            for (int i = 0; i < 1600 * 1600; i++)
            {
                (double x, double line) = (i % 1600 / 8.0 + 0.03, i / 1600 / 8.0 + 0.05);
                if (Bits(read.HeightAt(x, line)) != Bits(game.Ground.HeightAt(x, line)))
                {
                    Assert.Fail($"hauteur en ({x}, {line})");
                }
            }

            List<ReliefMeshBlock> blocks = ReliefMeshBuilder.Build(
                game.Map, ReliefSurfaces.Build(game.Map, read, game.Objects, game.Constructions));
            Assert.That(blocks.Count, Is.EqualTo(game.Blocks.Count));
            for (int i = 0; i < blocks.Count; i++)
            {
                Assert.That(Numbers(blocks[i]).SequenceEqual(Numbers(game.Blocks[i])), $"bloc {i}");
            }
        }

        private static GroundRelief Create(int width, int height, Func<int, TileSurface> surface) => new GroundRelief(
            width, height, Enumerable.Range(0, width * height).Select(surface).ToArray(), Array.Empty<ReliefConflict>());

        private static byte[] Write(GroundRelief ground)
        {
            var stream = new MemoryStream();
            GroundReliefFile.Write(ground, stream);
            return stream.ToArray();
        }

        private static GroundRelief Read(IEnumerable<byte> bytes) =>
            GroundReliefFile.Read(new MemoryStream(bytes.ToArray()));

        private static int Bits(float value) => BitConverter.ToInt32(BitConverter.GetBytes(value), 0);

        /// <summary>Tout le contenu d'un bloc, flottants compris, en entiers.</summary>
        private static IEnumerable<int> Numbers(ReliefMeshBlock block)
        {
            foreach (ReliefMeshPart part in block.Parts)
            {
                yield return part.Tileset;
                yield return part.Layer;
                yield return part.Blended ? 1 : 0;
                foreach (int index in part.Indices)
                {
                    yield return index;
                }

                for (int i = 0; i < part.Positions.Count; i++)
                {
                    yield return Bits(part.Positions[i].X);
                    yield return Bits(part.Positions[i].Y);
                    yield return Bits(part.Positions[i].Z);
                    yield return Bits(part.Normals[i].X);
                    yield return Bits(part.Normals[i].Y);
                    yield return Bits(part.Normals[i].Z);
                    yield return Bits(part.TilePositions[i].X);
                    yield return Bits(part.TilePositions[i].Y);
                    yield return Bits(part.DepthOffsets[i]);
                    yield return part.Tiles[i / 4].LocalId;
                }
            }
        }
    }
}
