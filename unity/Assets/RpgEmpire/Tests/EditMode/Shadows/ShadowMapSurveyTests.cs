using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Shadows;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    /// <summary>Volumes de la carte réelle, contrôlés par lancer de rayons vers le soleil.</summary>
    public sealed class ShadowMapSurveyTests
    {
        /// <summary>Budget annoncé dans docs/volumes-ombre.md, objets compris.</summary>
        private const int TriangleBudget = 30000;

        private const int BlockTriangleBudget = 1500;

        private ShadowSources _sources = null!;
        private IReadOnlyList<ShadowBlock> _blocks = null!;
        private bool _hasObjects;

        [OneTimeSetUp]
        public void ReadMap()
        {
            _sources = SurveyReader.ReadMap(out _hasObjects);
            _blocks = ShadowVolumeGenerator.Generate(_sources);
        }

        [Test]
        public void Map_StaysWithinBudget()
        {
            int triangles = _blocks.Sum(block => block.Mesh.TriangleCount);
            int plates = _blocks.Sum(block => block.Plates.Count);
            TestContext.WriteLine(
                $"{_blocks.Count} blocs, {triangles} triangles, {plates} plaques, "
                + $"bloc le plus lourd {_blocks.Max(block => block.Mesh.TriangleCount)}, objets : {_hasObjects}");

            Assert.That(triangles + (2 * plates), Is.LessThanOrEqualTo(TriangleBudget));
            Assert.That(_blocks.Max(block => block.Mesh.TriangleCount), Is.LessThanOrEqualTo(BlockTriangleBudget));
            Assert.That(_blocks.Count, Is.LessThanOrEqualTo(100));
        }

        [Test]
        public void Map_VolumesAreClosed()
        {
            foreach (ShadowBlock block in _blocks)
            {
                ShadowMeshChecks.AssertClosed(block.Mesh, $"bloc {block.Column}, {block.Row}");
            }
        }

        [Test]
        public void Ground_ShadesExactlyLikeTheHeightField()
        {
            // Relief seul, sans les constructions.
            var relief = new ShadowSources
            {
                Levels = _sources.Levels, Cover = _sources.Cover, Bridges = _sources.Bridges,
            };
            var ground = new GroundHeightField(relief);
            ObliqueRayCaster sun = Sun(relief);
            var bridges = new HashSet<(int X, int Z)>(_sources.Bridges.SelectMany(NearBridge));
            var wrong = new List<string>();
            int shaded = 0;
            for (int row = 0; row < ground.Rows; row++)
            {
                for (int x = 0; x < ground.Width; x++)
                {
                    if (!GroundHeightField.TryParseLevel(_sources.Levels[row][x], out int level)
                        || _sources.Cover[row][x] != GroundCover.None || bridges.Contains((x, row - level)))
                    {
                        continue;
                    }

                    // Pas au centre : une dénivellation impaire y fait tomber la limite de l'ombre.
                    double z = row + 0.45 - level;
                    bool expected = IsShaded(ground, x + 0.45, level, z);
                    shaded += expected ? 1 : 0;
                    if (sun.IsBlocked(x + 0.45, level, z) != expected)
                    {
                        wrong.Add($"({x}, L{row})");
                    }
                }
            }

            TestContext.WriteLine($"{shaded} cases de sol à l'ombre du relief");
            Assert.That(shaded, Is.GreaterThan(250));
            Assert.That(wrong, Is.Empty);
        }

        [Test]
        public void Facades_AreNeverShadedByTheirOwnVolume()
        {
            var wrong = new List<string>();
            foreach (BuildingSurvey building in _sources.Buildings.Where(item => item.FacadeHeight != null))
            {
                ObliqueRayCaster sun = Sun(Only(source => source.Buildings = new[] { building }));
                Check(sun, building.Id, building.X0, building.X1, building.FootRow, building.FootLevel,
                    building.FacadeHeight!.Value, wrong);
            }

            foreach (TowerSurvey tower in _sources.Towers)
            {
                ObliqueRayCaster sun = Sun(Only(source => source.Towers = new[] { tower }));
                Check(sun, tower.Id, tower.X0, tower.X1, tower.FootRow, tower.FootLevel, tower.ShaftHeight, wrong);
            }

            Assert.That(wrong, Is.Empty);
        }

        [Test]
        public void VisibleRoofsAndTops_AreNeverShadedByTheirOwnVolume()
        {
            var wrong = new List<string>();
            foreach (BuildingSurvey building in _sources.Buildings)
            {
                CheckVisible(Only(source => source.Buildings = new[] { building }), building.Id, wrong);
            }

            foreach (TowerSurvey tower in _sources.Towers)
            {
                CheckVisible(Only(source => source.Towers = new[] { tower }), tower.Id, wrong);
            }

            Assert.That(wrong, Is.Empty);
        }

        [Test]
        public void Walls_NeverShadeThemselves()
        {
            var shaded = new List<string>();
            foreach (WallSurvey wall in _sources.Walls)
            {
                CheckVisible(Only(source => source.Walls = new[] { wall }), wall.Id, shaded);
            }

            Assert.That(shaded, Is.Empty);
        }

        [Test]
        public void Terraces_AreCoveredByTheRelief()
        {
            var ground = new GroundHeightField(_sources);
            foreach (BuildingSurvey terrace in _sources.Buildings.Where(item => item.Roof == RoofKind.Terrace))
            {
                int height = terrace.FootLevel + terrace.FacadeHeight!.Value;

                // Deux lignes derrière le bord avant, sinon la dernière : le reste passe sous le donjon.
                int z = Math.Min(terrace.RoofTopRow!.Value - height, terrace.FootRow - terrace.FootLevel + 2);
                for (int x = terrace.X0; x <= terrace.X1; x++)
                {
                    Assert.That(ground.TryGet(x, z, out int level, out _), Is.True);
                    Assert.That(level, Is.EqualTo(height), $"{terrace.Id}, x {x}, z {z}");
                }
            }
        }

        [Test]
        public void CastleEastBlock_ShadesFromItsDrawnFoot()
        {
            ObliqueRayCaster sun = ObliqueRayCaster.TowardsSun(_blocks);

            // Escalier dressé en z = 60. Le mur finit en biais de (181 ; 58) à (182 ; 59) : l'ombre fait 0,5 et non 1.
            Assert.That(sun.IsBlocked(182.35, 2, 59.99), Is.True, "ombre sur l'escalier");
            Assert.That(sun.IsBlocked(182.7, 2, 59.99), Is.False, "au-delà du biais");

            // Bord est du plateau en x = 184, dès z = 60 : à z = 61,5, l'ombre va jusqu'à x = 184,75.
            Assert.That(sun.IsBlocked(184.7, -0.25, 61.5), Is.True, "ombre sur l'eau");
            Assert.That(sun.IsBlocked(184.8, -0.25, 61.5), Is.False, "eau au soleil");
        }

        /// <summary>
        /// Une demi-ligne sous la pointe de l'ombre, 16 pixels à l'intérieur du bord du vrai toit. L'aile ouest du
        /// château finit dans le toit de son annexe.
        /// </summary>
        [Test]
        public void EveryGable_ShadesUpToItsTrueRidge()
        {
            ObliqueRayCaster sun = ObliqueRayCaster.TowardsSun(_blocks);
            BuildingSurvey[] houses = _sources.Buildings
                .Where(house => house.Roof == RoofKind.NorthSouthRidge && house.Id != "chateau-aile-ouest").ToArray();
            string[] missing = houses
                .Where(house =>
                {
                    double row = house.GableHeight - 0.5;
                    double back = house.FootRow - house.FootLevel + house.Depth!.Value;
                    double eaves = house.FootLevel + house.FacadeHeight!.Value;
                    return !sun.IsBlocked(house.X1 + 1 - (0.5 * row) - (16d / 48), eaves, back + row);
                })
                .Select(house => house.Id).ToArray();

            Assert.That(houses, Has.Length.EqualTo(27));
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        [Test]
        public void EveryObject_HasAKnownShape()
        {
            if (!_hasObjects)
            {
                Assert.Ignore("objets.json absent de cette branche : " + SurveyReader.ObjectsPath);
            }

            var known = new HashSet<string>(_sources.Objects.Select(item => item.Id));
            string[] orphans = ObjectShadowCatalog.Ids.Where(id => !known.Contains(id)).ToArray();
            string[] flat = known.Where(id => !ObjectShadowCatalog.CastsShadow(id)).OrderBy(id => id).ToArray();
            TestContext.WriteLine("Sans ombre : " + string.Join(", ", flat));

            Assert.That(orphans, Is.Empty);
        }

        [Test]
        public void MillWheel_StandsInOnePlane()
        {
            CutoutPlate[] wheel = _blocks.SelectMany(block => block.Plates)
                .Where(plate => plate.ObjectId.StartsWith("Waterwheel:", StringComparison.Ordinal))
                .ToArray();

            Assert.That(wheel.Length, Is.EqualTo(9));
            Assert.That(wheel.Select(plate => plate.Z).Distinct().Count(), Is.EqualTo(1));
            Assert.That(
                wheel.Select(plate => plate.Bottom).Distinct().OrderBy(bottom => bottom),
                Is.EqualTo(new[] { -0.25f, 0.75f, 1.75f }).Within(SunGeometry.DefaultSetback * 1.01f));
        }

        /// <summary>
        /// Écrit l'ombre portée vue par la caméra, 8 points par tuile, à superposer à la carte. Les hauteurs vues
        /// viennent des volumes sans retrait, les ombres des volumes livrés. Hauteur 0 : rien de connu à cet endroit.
        /// </summary>
        [Test]
        [Explicit("Écrit des images dans le dossier de travail.")]
        public void ExportShadowImage()
        {
            const int Samples = 8;
            var ground = new GroundHeightField(_sources);
            ObliqueRayCaster camera = ObliqueRayCaster.TowardsCamera(ShadowVolumeGenerator.Generate(_sources, 20, 0f));
            ObliqueRayCaster sun = ObliqueRayCaster.TowardsSun(_blocks);
            int width = ground.Width * Samples;
            int height = ground.Rows * Samples;
            var shade = new byte[width * height];
            var heights = new byte[width * height];
            for (int j = 0; j < height; j++)
            {
                for (int i = 0; i < width; i++)
                {
                    double x = (i + 0.5) / Samples;
                    double row = ground.Rows - ((j + 0.5) / Samples);
                    double y = Math.Max(camera.TopAlongRay(x, 0, row), DrawnLevel((int)x, (int)row));
                    bool unknown = double.IsNegativeInfinity(y);
                    shade[(j * width) + i] = (byte)(!unknown && sun.IsBlocked(x, y, row - y) ? 0 : 255);
                    heights[(j * width) + i] = (byte)(unknown ? 0 : Math.Clamp((y + 2) * 12, 0, 255));
                }
            }

            WriteImage("ombre-portee.pgm", width, height, shade);
            WriteImage("hauteurs-vues.pgm", width, height, heights);
            File.WriteAllLines(
                Path.Combine(TestContext.CurrentContext.WorkDirectory, "plaques.csv"),
                _blocks.SelectMany(block => block.Plates).Select(plate => string.Format(
                    CultureInfo.InvariantCulture, "{0};{1};{2};{3};{4}", plate.ObjectId, plate.X, plate.Bottom, plate.Z,
                    plate.Mirrored)));
            File.WriteAllLines(
                Path.Combine(TestContext.CurrentContext.WorkDirectory, "couverture.txt"), _sources.Cover);
        }

        private double DrawnLevel(int x, int row)
        {
            float sunken = _sources.Cover[row][x] == GroundCover.SunkenWater ? _sources.WaterDepth : 0f;
            return GroundHeightField.TryParseLevel(_sources.Levels[row][x], out int level)
                ? level - sunken
                : double.NegativeInfinity;
        }

        private static void WriteImage(string name, int width, int height, byte[] pixels)
        {
            string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, name);
            using (FileStream file = File.Create(path))
            {
                byte[] header = System.Text.Encoding.ASCII.GetBytes($"P5\n{width} {height}\n255\n");
                file.Write(header, 0, header.Length);
                file.Write(pixels, 0, pixels.Length);
            }

            TestContext.WriteLine(path);
        }

        private static void Check(
            ObliqueRayCaster sun, string id, int x0, int x1, int footRow, int footLevel, int height, List<string> wrong)
        {
            for (double x = x0 + 0.1; x < x1 + 1; x += 0.2)
            {
                for (double y = 0.1; y < height; y += 0.2)
                {
                    if (sun.IsBlocked(x, footLevel + y, footRow - footLevel))
                    {
                        wrong.Add(FormattableString.Invariant($"{id} ({x:0.0} ; {y:0.0})"));
                    }
                }
            }
        }

        private static void CheckVisible(ShadowSources only, string id, List<string> wrong)
        {
            ObliqueRayCaster camera = ObliqueRayCaster.TowardsCamera(ShadowVolumeGenerator.Generate(only, 20, 0f));
            IReadOnlyList<ShadowBlock> blocks = ShadowVolumeGenerator.Generate(only);
            ObliqueRayCaster sun = ObliqueRayCaster.TowardsSun(blocks);
            ShadowVertex[] vertices = blocks.SelectMany(block => block.Mesh.Vertices).ToArray();
            if (vertices.Length == 0)
            {
                return;
            }

            for (double x = Math.Floor(vertices.Min(v => v.X)) + 0.06; x < vertices.Max(v => v.X); x += 0.25)
            {
                for (double row = 0.06; row < vertices.Max(v => v.Y + v.Z); row += 0.25)
                {
                    double y = camera.TopAlongRay(x, 0, row);
                    if (y > 0 && sun.IsBlocked(x, y, row - y))
                    {
                        wrong.Add(FormattableString.Invariant($"{id} ({x:0.0} ; L{row:0.0})"));
                    }
                }
            }
        }

        private static IEnumerable<(int X, int Z)> NearBridge(BridgeSurvey bridge)
        {
            for (int z = bridge.Row0 - bridge.DeckLevel - 2; z <= bridge.Row1 - bridge.DeckLevel + 2; z++)
            {
                for (int x = bridge.X0 - 1; x <= bridge.X1 + 2; x++)
                {
                    yield return (x, z);
                }
            }
        }

        private static bool IsShaded(GroundHeightField ground, double x, double y, double z)
        {
            for (double s = 0.005; s < 16d; s += 0.01)
            {
                double alongX = x - (0.5 * s);
                double alongZ = z - s;
                int column = (int)Math.Floor(alongX);
                int cell = (int)Math.Floor(alongZ);
                double fromSide = alongX - column;
                if (ground.TryGet(column, cell, out _, out float top) && top > y + s
                    && alongZ - cell >= ground.FrontOffset(column, cell)
                    && (!ground.IsObliqueCorner(column, cell, out bool openOnEast)
                        || alongZ - cell > (openOnEast ? fromSide : 1d - fromSide)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Plaine d'une seule ligne, qui ne projette rien, avec le seul élément choisi.</summary>
        private ShadowSources Only(Action<ShadowSources> add)
        {
            int width = _sources.Levels[0].Length;
            var result = new ShadowSources
            {
                Levels = new[] { new string('0', width) },
                Cover = new[] { new string(GroundCover.None, width) },
            };
            add(result);
            return result;
        }

        private static ObliqueRayCaster Sun(ShadowSources sources) =>
            ObliqueRayCaster.TowardsSun(ShadowVolumeGenerator.Generate(sources));
    }
}
