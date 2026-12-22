using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>Le maillage vu par la vraie caméra est comparé au pixel à la superposition 2D des calques.</summary>
    public sealed class MeshRenderTests
    {
        private static (ReliefSurfaces Surfaces, List<ReliefMeshBlock> Blocks) Mesh(ReliefMap map)
        {
            ReliefSurfaces surfaces = ReliefSurfaces.Build(map, GroundSolver.Solve(map));
            return (surfaces, ReliefMeshBuilder.Build(map, surfaces));
        }

        [Test]
        public void RandomMapsMatchThePaintedLayers([Range(1, 6)] int seed, [Values] bool offsets)
        {
            ReliefMap map = SyntheticMap.Random(seed, 23, 21);
            var view = new View(0, 0, 23, 21);

            uint[] expected = LayerComposer.Compose(map, view, SyntheticMap.Texel);
            uint[] actual = SoftwareRasterizer.Render(
                Mesh(map).Blocks, view, SyntheticMap.Texel, offsets ? DepthMode.Offsets : DepthMode.Positions);

            Assert.That(Pixels.CountDifferences(expected, actual), Is.Zero);
        }

        [Test]
        public void DepthLevelsLeaveRoomForEveryKindOfElement()
        {
            const int layers = 12;
            Assert.That(
                DepthOrder.TileLevel(layers, false), Is.LessThan(DepthOrder.CharacterLevel - DepthOrder.MaxBelowFeet));
            Assert.That(
                DepthOrder.CharacterLevel + DepthOrder.MaxAboveFeet + DepthOrder.PlayerBias,
                Is.LessThan(DepthOrder.OverheadLevel));
            Assert.That(
                DepthOrder.OverheadLevel + layers * DepthOrder.LayerStep, Is.LessThan(DepthOrder.TileLevel(0, true)));
            Assert.That(
                new[] { DepthOrder.MonsterBias, DepthOrder.NpcBias, DepthOrder.PlayerBias }, Is.Ordered.Ascending);
        }

        /// <summary>Témoin : la comparaison voit bien deux calques inversés.</summary>
        [Test]
        public void ComparisonDetectsSwappedLayers()
        {
            ReliefMap map = SyntheticMap.Random(1, 23, 21);
            List<ReliefLayer> layers = map.Layers.ToList();
            (layers[2], layers[3]) = (layers[3], layers[2]);
            var view = new View(0, 0, 23, 21);

            uint[] expected = LayerComposer.Compose(map, view, SyntheticMap.Texel);
            uint[] actual = SoftwareRasterizer.Render(
                Mesh(new ReliefMap(layers)).Blocks, view, SyntheticMap.Texel, DepthMode.Positions);

            Assert.That(Pixels.CountDifferences(expected, actual), Is.GreaterThan(1000));
        }

        [Test]
        public void EachLayerIsAtLeastAsHighAsTheOneBelow([Range(1, 4)] int seed)
        {
            ReliefMap map = SyntheticMap.Random(seed, 40, 40);
            ReliefSurfaces surfaces = Mesh(map).Surfaces;
            for (int cell = 0; cell < 1600; cell++)
            {
                TileSurface ground = surfaces.Ground[cell % 40, cell / 40];
                TileSurface below = ground;
                bool onlyWater = ground.IsUpright;
                for (int layer = 0; layer < map.Layers.Count; layer++)
                {
                    if (map.Layers[layer][cell % 40, cell / 40].IsEmpty)
                    {
                        continue;
                    }

                    // L'eau vue derrière un mur est au niveau de l'eau, donc sous le mur ; ce qui la couvre n'y est plus.
                    TileSurface surface = surfaces[layer, cell % 40, cell / 40];
                    TileKind kind = map.Layers[layer][cell % 40, cell / 40].Definition.Kind;
                    if (onlyWater && kind == TileKind.Water && surface.IsFlat)
                    {
                        Assert.That(surface.Highest, Is.LessThanOrEqualTo(ground.Lowest));
                        continue;
                    }

                    onlyWater &= kind == TileKind.Water;
                    Assert.That(TileSurface.Max(surface, below), Is.EqualTo(surface));
                    below = surface;
                }
            }
        }

        [Test]
        public void EveryVertexProjectsExactlyOnItsTileCorner()
        {
            ReliefMap map = SyntheticMap.Random(9, 40, 40);
            foreach (ReliefMeshPart part in Mesh(map).Blocks.SelectMany(block => block.Parts))
            {
                for (int first = 0; first < part.Positions.Count; first += 4)
                {
                    float x = part.Positions[first].X;
                    float line = part.Positions[first].Y + part.Positions[first].Z;
                    Assert.That((x % 1, line % 1), Is.EqualTo((0f, 0f)));
                    Assert.That(
                        part.Positions.GetRange(first, 4).Select(corner => (corner.X, corner.Y + corner.Z)),
                        Is.EqualTo(new[] { (x, line), (x, line + 1), (x + 1, line + 1), (x + 1, line) }));
                }

                Assert.That(part.Normals.All(normal => normal.Y - normal.Z > 0));
            }
        }

        [Test]
        public void TilesUnderAnOpaqueTileAreNotGenerated()
        {
            ReliefMap map = SyntheticMap.Parse(("sol", ".."), ("mur", "Ww"));

            Assert.That(Mesh(map).Blocks.Single().Parts.Sum(part => part.Tiles.Count), Is.EqualTo(3));
        }

        [Test]
        public void TileWithBothKindsOfPixelsIsCutOutThenBlendedAtTheSameDepth()
        {
            ReliefMap map = SyntheticMap.Parse(("sol", "..../.p__"), ("deco", "mmvv/____"), ("^toit", "vm__/____"));
            IReadOnlyList<ReliefMeshPart> parts = Mesh(map).Blocks.Single().Parts;

            // L'ombre ovale d'un personnage se dessine entre les deux mélanges.
            Assert.That(
                parts.Select(part => (part.Blended, part.AboveCharacters, part.Layer)),
                Is.EqualTo(new[] { (false, false, -1), (true, false, 0), (true, true, 1) }));
            Assert.That(parts[0].Tiles.Select(tile => tile.Opacity), Has.None.EqualTo(TileOpacity.Translucent));
            Assert.That(parts[0].Tiles, Has.Exactly(3).EqualTo(SyntheticMap.Tile('m')));
            Assert.That(parts.Select(part => part.Tiles.Count).Skip(1), Is.EqualTo(new[] { 4, 2 }));

            // Même quad dans les deux listes : mêmes sommets, même avance.
            var cutout = Enumerable.Range(0, parts[0].Positions.Count)
                .Select(i => (parts[0].Positions[i], parts[0].DepthOffsets[i], parts[0].TilePositions[i])).ToHashSet();
            foreach (ReliefMeshPart part in parts.Skip(1))
            {
                for (int i = 0; i < part.Positions.Count; i++)
                {
                    if (part.Tiles[i / 4].Opacity == TileOpacity.Blended)
                    {
                        Assert.That(cutout, Does.Contain(
                            (part.Positions[i], part.DepthOffsets[i], part.TilePositions[i])));
                    }
                }
            }
        }

        [TestCase(new byte[] { 255, 255 }, TileOpacity.Opaque)]
        [TestCase(new byte[] { 0, 255 }, TileOpacity.Cutout)]
        [TestCase(new byte[] { 0, 0 }, TileOpacity.Cutout)]
        [TestCase(new byte[] { 0, 254, 255 }, TileOpacity.Blended)]
        [TestCase(new byte[] { 0, 1 }, TileOpacity.Translucent)]
        public void OpacityComesFromTheAlphaOfThePixels(byte[] alphas, TileOpacity expected)
        {
            Assert.That(TileAlpha.Classify(alphas), Is.EqualTo(expected));
            Assert.That(TileAlpha.OpaqueThreshold, Is.GreaterThan(254 / 255f).And.LessThan(1));
        }

        [Test]
        public void PaintedShadowsAreRemoved()
        {
            ReliefMap map = SyntheticMap.Parse(("sol", ".."), ("^toit", "xx"));

            Assert.That(
                Mesh(map).Blocks.Single().Parts.SelectMany(part => part.Tiles).Select(tile => tile.Kind),
                Is.EqualTo(new[] { TileKind.Floor, TileKind.Floor }));
        }

        /// <summary>Sprite de 2,7 tuiles face à un mur, sur un escalier, au bord d'un plateau, sous un toit.</summary>
        [Test]
        public void TallCharacterIsOrderedAsInTheOriginal(
            [Values(1.4, 2.5, 4.5, 7.2, 9.6)] double x,
            [Values(0.3, 1.99, 2.0, 2.7, 3.6, 4.5, 5.98, 7.1)] double line)
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", @"
                    ............
                    ............
                    ............
                    ............
                    ............
                    ............
                    ####ss######
                    ####ss######
                    ............
                    ............"),
                ("mur", @"
                    ____________
                    ____________
                    ____________
                    ______wwww__
                    __p___WWWW__
                    ____________
                    ____________
                    ____________
                    _p__________
                    ____________"),
                ("^toit", @"
                    ____________
                    ______RRRR__
                    _ccc__RRRR__
                    _ccc________
                    ____________
                    ____________
                    ____________
                    ______pp____
                    ____________
                    ____________"));
            AssertCharacterOrder(map, new Sprite(x, line, 2.67, 2.7));
        }

        [Test]
        public void OrderHoldsEvenWhenTheReliefIsNonsense([Range(1, 8)] int seed)
        {
            var random = new System.Random(seed);
            AssertCharacterOrder(
                SyntheticMap.Random(seed, 12, 10),
                new Sprite(2 + random.NextDouble() * 8, 1 + random.NextDouble() * 6, 2.67, 2.7, 0.8));
        }

        /// <summary>Témoin : sans les avances de profondeur, la comparaison voit des pixels faux.</summary>
        [Test]
        public void ComparisonDetectsACharacterBehindTheWrongTiles()
        {
            var sprite = new Sprite(6, 3, 2.67, 2.7, 0.8);

            int wrong = Enumerable.Range(1, 8).Sum(
                seed => CheckCharacter(SyntheticMap.Random(seed, 12, 10), sprite, DepthMode.Positions).WrongPixels);

            Assert.That(wrong, Is.GreaterThan(1000));
        }

        private static CharacterCheck CheckCharacter(ReliefMap map, Sprite sprite, DepthMode mode)
        {
            (ReliefSurfaces surfaces, List<ReliefMeshBlock> blocks) = Mesh(map);
            var view = new View(0, 0, map.Width, map.Height);
            return CharacterCheck.Run(map, surfaces.Ground, blocks, view, SyntheticMap.Texel, mode, sprite);
        }

        private static void AssertCharacterOrder(ReliefMap map, Sprite sprite)
        {
            CharacterCheck check = CheckCharacter(map, sprite, DepthMode.Offsets);

            Assert.That(check.VisiblePixels, Is.GreaterThan(0));
            Assert.That(check.WrongPixels, Is.Zero);
        }
    }
}
