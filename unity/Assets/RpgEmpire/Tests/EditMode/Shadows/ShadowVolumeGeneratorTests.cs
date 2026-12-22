using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Shadows;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    /// <summary>Petites cartes de synthèse. Ombres attendues calculées à la main : (+0,5 h ; +h) au sol.</summary>
    public sealed class ShadowVolumeGeneratorTests
    {
        private const int Size = 24;

        [TestCase(2d / 3d, "sol et façade")]
        [TestCase(1d / 3d, "face ouest")]
        [TestCase(0.2357, "pan est d'un toit à 45°")]
        public void Setback_CoversShadowMapPrecision(double cosine, string face)
        {
            // Carte de 4096 sur la sphère qui entoure le champ : 20 × 8 × 80 unités (docs/volumes-ombre.md).
            double texel = 2d * Math.Sqrt((10d * 10d) + (4d * 4d) + (40d * 40d)) / 4096d;
            double setback = SunGeometry.DefaultSetback * SunGeometry.DirectionLength;

            Assert.That(setback, Is.GreaterThan(SunGeometry.MinimumRayOffset(texel, cosine)), face);
        }

        [Test]
        public void Setback_NeverMovesTheShadowOnTheGround()
        {
            // Bord est du plateau en x = 10 : hauteur 2, donc 1 tuile d'ombre, avec ou sans retrait.
            ShadowSources sources = WithPlateau(2);
            foreach (float setback in new[] { 0f, SunGeometry.DefaultSetback, 0.25f })
            {
                ObliqueRayCaster sun = Sun(sources, setback);
                Assert.That(sun.IsBlocked(10.99, 0, 7), Is.True, $"retrait {setback}");
                Assert.That(sun.IsBlocked(11.01, 0, 7), Is.False, $"retrait {setback}");
            }
        }

        [Test]
        public void Plateau_ShadesNeitherItsFloorNorItsCliff()
        {
            ObliqueRayCaster sun = Sun(WithPlateau(3));

            foreach (double x in Steps(5, 10))
            {
                foreach (double z in Steps(5, 9))
                {
                    Assert.That(sun.IsBlocked(x, 3, z), Is.False, $"sol du plateau ({x} ; {z})");
                }

                foreach (double y in Steps(0, 3))
                {
                    Assert.That(sun.IsBlocked(x, y, 5), Is.False, $"falaise ({x} ; {y})");
                }

                Assert.That(sun.IsBlocked(x, 0, 4.99), Is.False, $"sol devant la falaise ({x})");
            }
        }

        [Test]
        public void Plateau_HasNoGapBetweenColumns()
        {
            // Bord en dents de scie : beaucoup de boîtes, dont les frontières tombent sur les abscisses entières.
            ShadowSources sources = Flat();
            string[] levels = sources.Levels.ToArray();
            for (int x = 4; x < 16; x++)
            {
                int front = 4 + (x % 3);
                SetColumn(levels, x, front, '#', 2);
                SetColumn(levels, x, front + 2, '2', 8 - (x % 2));
            }

            sources.Levels = levels;
            var ground = new GroundHeightField(sources);
            ObliqueRayCaster sun = Sun(sources, 0f);
            foreach (double x in Steps(3, 19))
            {
                foreach (double step in Steps(3, 16))
                {
                    // Décalage hors de la grille des x : aucun rayon ne passe exactement par un coin.
                    double z = step + 0.0071;
                    if (ground.TryGet((int)x, (int)z, out int level, out _) && level == 0)
                    {
                        Assert.That(
                            sun.IsBlocked(x, 0, z), Is.EqualTo(IsShadedByGround(ground, x, 0, z)), $"({x} ; {z})");
                    }
                }
            }
        }

        [Test]
        public void Plateau_NeverCoversAVisibleLowerFloor()
        {
            // Falaise d'une seule ligne pour un dénivelé de 3 : le plateau déborderait de 2 tuiles sur le bas.
            ShadowSources sources = Flat();
            string[] levels = sources.Levels.ToArray();
            for (int x = 5; x < 10; x++)
            {
                SetColumn(levels, x, 5, '|', 1);
                SetColumn(levels, x, 6, '3', 6);
            }

            sources.Levels = levels;
            ObliqueRayCaster sun = Sun(sources);

            Assert.That(sun.IsBlocked(7.5, 0, 4.5), Is.False, "sol dessiné devant la falaise");
            Assert.That(sun.IsBlocked(10.5, 0, 6.5), Is.True, "ombre à l'est du plateau");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DiagonalCliff_DoesNotShadeItself(bool climbsEastwards)
        {
            // Oblique relevée : une ligne de face de plus que le dénivelé, et un pied décalé d'une case par colonne.
            ShadowSources sources = Flat();
            string[] levels = sources.Levels.ToArray();
            for (int x = 5; x < 11; x++)
            {
                int foot = climbsEastwards ? x : 16 - x;
                SetColumn(levels, x, foot, '|', 3);
                SetColumn(levels, x, foot + 3, '2', 17 - foot);
            }

            sources.Levels = levels;
            ObliqueRayCaster sun = Sun(sources);
            // Au-delà de la première colonne, éperon ouvert des deux côtés, qui ombre réellement sa voisine.
            foreach (double x in climbsEastwards ? Steps(7, 10) : Steps(6, 9))
            {
                // Paroi d'un coin à l'autre de la case, ou penchée dans chaque colonne comme la bâtit le relief.
                double oblique = climbsEastwards ? x : 17 - x;
                double foot = climbsEastwards ? Math.Floor(x) : 16 - Math.Floor(x);
                foreach (double y in Steps(0, 2))
                {
                    Assert.That(sun.IsBlocked(x, y, oblique), Is.False, $"paroi oblique ({x} ; {y})");
                    Assert.That(sun.IsBlocked(x, y, foot + (y / 2)), Is.False, $"colonne penchée ({x} ; {y})");
                }

                Assert.That(sun.IsBlocked(x, 2, foot + 1.05), Is.False, $"bord du plateau ({x})");
            }
        }

        [Test]
        public void SunkenWater_OnAPlateauStaysLit()
        {
            ShadowSources sources = WithPlateau(2);
            string[] cover = sources.Cover.ToArray();
            SetColumn(cover, 7, 7, GroundCover.SunkenWater, 4);
            sources.Cover = cover;

            ObliqueRayCaster sun = Sun(sources);
            foreach (double z in Steps(5, 9))
            {
                Assert.That(sun.IsBlocked(7.05, 1.75, z), Is.False, $"rive ouest, z {z}");
                Assert.That(sun.IsBlocked(6.5, 2, z), Is.False, $"berge, z {z}");
            }
        }

        [Test]
        public void SunkenWater_StaysLitUpToItsNorthBank()
        {
            // Mare de deux cases, z 5 à 7. À 0,25 sous la berge, elle se dessine jusqu'à z = 7,25.
            ShadowSources sources = WithPlateau(2);
            string[] cover = sources.Cover.ToArray();
            SetColumn(cover, 7, 7, GroundCover.SunkenWater, 2);
            sources.Cover = cover;

            ObliqueRayCaster sun = Sun(sources);
            foreach (double x in Steps(7, 8))
            {
                Assert.That(sun.IsBlocked(x, 1.75, 7.2), Is.False, $"dernière bande d'eau ({x})");
                Assert.That(sun.IsBlocked(x, 2, 7.5), Is.False, $"berge nord ({x})");
            }
        }

        [TestCase(RoofKind.EastWestRidge)]
        [TestCase(RoofKind.NorthSouthRidge)]
        [TestCase(RoofKind.Crenellated)]
        [TestCase(RoofKind.None)]
        public void Building_LeavesItsFacadeAndRoofLit(RoofKind roof)
        {
            BuildingSurvey house = House(roof);
            ShadowSources sources = Flat();
            sources.Buildings = new[] { house };
            ObliqueRayCaster sun = Sun(sources);
            ObliqueRayCaster camera = ObliqueRayCaster.TowardsCamera(ShadowVolumeGenerator.Generate(sources, 20, 0f));

            foreach (double x in Steps(5, 9))
            {
                foreach (double y in Steps(0, 4))
                {
                    Assert.That(sun.IsBlocked(x, y, 5), Is.False, $"façade ({x} ; {y})");
                }

                foreach (double row in Steps(5, 12))
                {
                    double y = camera.TopAlongRay(x, 0, row);
                    if (y > 0)
                    {
                        Assert.That(sun.IsBlocked(x, y, row - y), Is.False, $"vu à l'écran ({x} ; {row})");
                    }
                }

                Assert.That(sun.IsBlocked(x, 0, 4.99), Is.False, "seuil");
            }
        }

        [TestCase(RoofKind.EastWestRidge, 6.0, 9.5)]
        [TestCase(RoofKind.EastWestRidge, 9.0, 11.0)]
        [TestCase(RoofKind.NorthSouthRidge, 6.0, 9.5)]
        [TestCase(RoofKind.NorthSouthRidge, 9.5, 10.6875)]
        public void Building_ShadowGoesRightByHalfTheHeight(RoofKind roof, double row, double shadowEnd)
        {
            // Bord droit en x = 9. Au sol, l'ombre de la ligne d'écran « row » finit à 9 + (hauteur de la ligne) / 2.
            // Le pignon déborde de 9 pixels à la hauteur 3 : 9,1875 + 1,5.
            ShadowSources sources = Flat();
            sources.Buildings = new[] { House(roof) };
            ObliqueRayCaster sun = Sun(sources);

            Assert.That(sun.IsBlocked(shadowEnd - 0.03, 0, row), Is.True);
            Assert.That(sun.IsBlocked(shadowEnd + 0.03, 0, row), Is.False);
            Assert.That(sun.IsBlocked(4.4, 0, row), Is.False, "rien à gauche");
        }

        /// <summary>
        /// Pignon arrière en z = 8, égout à 4, faîte à 6 en x = 7. À la ligne 12, celle de l'égout, l'ombre du vrai
        /// toit va de x = 7 à x = 11 ; derrière, elle monte de 2 pour 3 à gauche et de 2 pour 1 à droite.
        /// </summary>
        [Test]
        public void Gable_ShadowFollowsTheTrueRidge()
        {
            ShadowSources sources = Flat();
            sources.Buildings = new[] { House(RoofKind.NorthSouthRidge) };
            ObliqueRayCaster sun = Sun(sources);

            foreach (double row in Steps(11.2, 14.5))
            {
                double left = 7 + ((row < 12 ? 0.5 : 1.5) * (row - 12));
                double right = 11 - (0.5 * Math.Max(0, row - 12));
                foreach (double x in Steps(5, 13))
                {
                    if (x < left - 0.03 || x > right + 0.03)
                    {
                        Assert.That(sun.IsBlocked(x, 0, row), Is.False, $"au-delà du vrai toit ({x} ; {row})");
                    }
                    else if (row < 13.5 && x > left + 0.25 && x < right - (16d / 48))
                    {
                        Assert.That(sun.IsBlocked(x, 0, row), Is.True, $"sous le vrai toit ({x} ; {row})");
                    }
                }
            }
        }

        /// <summary>Marches du relief : égout à 4 en x = 5 et 8, 5 au milieu, débord à 3 de chaque côté.</summary>
        [Test]
        public void Gable_LeavesTheReliefStepsLit()
        {
            ShadowSources sources = Flat();
            sources.Buildings = new[] { House(RoofKind.NorthSouthRidge) };
            ObliqueRayCaster sun = Sun(sources);
            ObliqueRayCaster camera = ObliqueRayCaster.TowardsCamera(ShadowVolumeGenerator.Generate(sources));

            foreach (double x in Steps(4.7, 9.3))
            {
                double slope = 4 + Math.Min(x - 5, 9 - x);
                double height = Math.Floor(slope);
                foreach (double row in Steps(6 + height, 8 + slope - 0.05))
                {
                    double z = row - height;
                    Assert.That(sun.IsBlocked(x, height, z), Is.False, $"marche ({x} ; {row})");
                    Assert.That(camera.TopAlongRay(x, height, z), Is.LessThanOrEqualTo(height), $"({x} ; {row})");
                }
            }
        }

        /// <summary>
        /// Coin avant droit, égout à 4 en x = 9 et z = 5 : l'ombre du vrai toit s'arrête en x = 9 + (ligne − 5) / 2.
        /// La tuile de débord, à la hauteur 3, reste au soleil.
        /// </summary>
        [Test]
        public void Gable_ShadesTheGroundUpToTheEavesAndLeavesTheOverhangLit()
        {
            ShadowSources sources = Flat();
            sources.Buildings = new[] { House(RoofKind.NorthSouthRidge) };
            ObliqueRayCaster sun = Sun(sources);

            foreach (double row in Steps(8, 9))
            {
                double right = 9 + (0.5 * (row - 5));
                foreach (double x in Steps(9, right - (16d / 48)))
                {
                    Assert.That(sun.IsBlocked(x, 0, row), Is.True, $"sous l'égout ({x} ; {row})");
                }

                Assert.That(sun.IsBlocked(right + 0.03, 0, row), Is.False, $"au-delà de l'égout, ligne {row}");
                foreach (double x in Steps(9, 9.46))
                {
                    Assert.That(sun.IsBlocked(x, 3, row - 3), Is.False, $"débord ({x} ; {row})");
                }
            }
        }

        /// <summary>Mur voisin en z = 7, collé au flanc droit : l'égout l'ombre jusqu'en x = 9 + (4 − y) / 2.</summary>
        [Test]
        public void Gable_ShadesTheWallThatTouchesItsRightSide()
        {
            ShadowSources sources = Flat();
            BuildingSurvey beside = House(RoofKind.None);
            beside.Id = "à côté";
            beside.X0 = 9;
            beside.X1 = 12;
            beside.FootRow = 7;
            sources.Buildings = new[] { House(RoofKind.NorthSouthRidge), beside };
            ObliqueRayCaster sun = Sun(sources);

            foreach (double y in Steps(3.05, 3.5))
            {
                double right = 9 + (0.5 * (4 - y));
                Assert.That(sun.IsBlocked(right - (12d / 48), y, 7), Is.True, $"sous l'égout, hauteur {y}");
                Assert.That(sun.IsBlocked(right + 0.03, y, 7), Is.False, $"au-delà de l'égout, hauteur {y}");
            }
        }

        [Test]
        public void GableInsideAnotherRoof_StopsAtItsBack()
        {
            ShadowSources sources = Flat();
            BuildingSurvey behind = House(RoofKind.EastWestRidge);
            behind.Id = "derrière";
            behind.FootRow = 7;
            sources.Buildings = new[] { House(RoofKind.NorthSouthRidge), behind };

            float ridge = ShadowVolumeGenerator.Generate(sources, setback: 0f)
                .SelectMany(block => block.Mesh.Vertices).Where(vertex => vertex.X == 7f).Max(vertex => vertex.Z);

            Assert.That(ridge, Is.EqualTo(8f), "faîte arrêté au pignon arrière, pas sur le toit voisin");
        }

        /// <summary>L'eau enfoncée devant une maison se dessine jusque sous sa façade, en z = 5.</summary>
        [TestCase(RoofKind.EastWestRidge)]
        [TestCase(RoofKind.NorthSouthRidge)]
        [TestCase(RoofKind.Crenellated)]
        public void Building_StopsAtItsFoot(RoofKind roof)
        {
            ShadowSources sources = Flat();
            sources.Buildings = new[] { House(roof) };

            float bottom = ShadowVolumeGenerator.Generate(sources, setback: 0f)
                .SelectMany(block => block.Mesh.Vertices).Min(vertex => vertex.Y);

            Assert.That(bottom, Is.EqualTo(0f));
        }

        [Test]
        public void BuildingCutByTheMapEdge_StartsBelowTheMap()
        {
            ShadowSources sources = Flat();
            sources.Buildings = new[]
            {
                new BuildingSurvey
                {
                    X0 = 5, X1 = 8, FacadeHeight = null, Roof = RoofKind.EastWestRidge, RoofTopRow = 3, RoofRows = 3,
                },
            };

            ObliqueRayCaster camera = ObliqueRayCaster.TowardsCamera(ShadowVolumeGenerator.Generate(sources, 20, 0f));
            Assert.That(camera.TopAlongRay(7, 0, 1), Is.EqualTo(4d).Within(1e-5), "égout à la ligne 1");
            Assert.That(camera.TopAlongRay(7, 0, 3.99), Is.GreaterThan(5.4), "faîtage en haut du toit");
        }

        [Test]
        public void Terrace_ComesFromTheReliefAlone()
        {
            ShadowSources sources = Flat();
            sources.Buildings = new[] { House(RoofKind.Terrace) };

            Assert.That(Triangles(sources), Is.Zero);
        }

        [Test]
        public void Bridge_StaysOpenUnderneath()
        {
            ShadowSources sources = Flat();
            string[] levels = sources.Levels.ToArray();
            for (int x = 5; x < 15; x++)
            {
                SetColumn(levels, x, 10, '2', 2);
            }

            sources.Levels = levels;
            sources.Bridges = new[]
            {
                new BridgeSurvey { X0 = 5, X1 = 14, Row0 = 10, Row1 = 11, DeckLevel = 2, UnderLevel = 0 },
            };

            IReadOnlyList<ShadowBlock> blocks = ShadowVolumeGenerator.Generate(sources, 20, 0f);
            float lowest = blocks.SelectMany(block => block.Mesh.Vertices).Min(vertex => vertex.Y);
            Assert.That(lowest, Is.EqualTo(2f - ShadowVolumeGenerator.DeckThickness), "rien sous le tablier");

            // Tablier en z 8 à 10, à 2 de haut : son ombre tombe en z 10 à 12, le sol dessous reste au soleil.
            ObliqueRayCaster sun = Sun(sources);
            Assert.That(sun.IsBlocked(10, 2, 9), Is.False, "tablier");
            Assert.That(sun.IsBlocked(10, 0, 9), Is.False, "sous le tablier");
            Assert.That(sun.IsBlocked(10, 0, 11), Is.True, "ombre du tablier");
        }

        [Test]
        public void Slope_StaysBelowItsSteps()
        {
            ShadowSources sources = Flat();
            sources.Slopes = new[]
            {
                new SlopeSurvey { X0 = 5, X1 = 6, Row0 = 5, Row1 = 8, SouthLevel = 0, NorthLevel = 2 },
            };

            // Quatre lignes pour deux niveaux : la pente va de (z 5, y 0) à (z 7, y 2).
            ObliqueRayCaster sun = Sun(sources);
            Assert.That(sun.IsBlocked(6, 1, 6), Is.False, "milieu de la pente");
            Assert.That(sun.IsBlocked(7.4, 0, 7.5), Is.True, "ombre à droite");
        }

        [Test]
        public void VerticalStairs_AddNothing()
        {
            ShadowSources sources = Flat();
            sources.Slopes = new[]
            {
                new SlopeSurvey { X0 = 5, X1 = 6, Row0 = 5, Row1 = 10, SouthLevel = 0, NorthLevel = 6 },
            };

            Assert.That(Triangles(sources), Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Tower_LeavesItsShaftLit(bool cone)
        {
            ShadowSources sources = Flat();
            sources.Towers = new[] { new TowerSurvey { X0 = 8, X1 = 9, FootRow = 6, ShaftHeight = 4, HasCone = cone } };
            ObliqueRayCaster sun = Sun(sources);

            foreach (double x in Steps(8, 10))
            {
                foreach (double y in Steps(0, 4))
                {
                    Assert.That(sun.IsBlocked(x, y, 6), Is.False, $"fût ({x} ; {y})");
                }
            }

            Assert.That(sun.IsBlocked(10.9, 0, 9), Is.True, "ombre à droite");
        }

        [Test]
        public void SouthGate_LetsTheSunThrough()
        {
            ShadowSources sources = Flat();
            sources.Walls = new[]
            {
                new WallSurvey { Id = "rempart-sud", X0 = 44, X1 = 59, Row0 = 23, Row1 = 24, Height = 3 },
            };
            ObliqueRayCaster sun = Sun(sources);

            // Façade en z = 20, passage en 51 et 52, haut de 2.
            Assert.That(sun.IsBlocked(52, 0, 20.5), Is.False, "seuil");
            Assert.That(sun.IsBlocked(52, 0, 22.5), Is.True, "ombre du dessus de porte");
            Assert.That(sun.IsBlocked(50, 0, 21.5), Is.True, "mur plein");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Awning_StaysOpenUnderneath(bool sloped)
        {
            // Poteaux en z = 6, bord avant haut de 2, deux lignes de toit : 2 de profondeur à plat, 1 en pente.
            ShadowSources sources = Flat();
            sources.Awnings = new[]
            {
                new AwningSurvey
                {
                    Id = "essai", X0 = 4, X1 = 9, FootRow = 6, Height = 2, IsSloped = sloped, RoofTopRow = 9,
                },
            };
            ObliqueRayCaster sun = Sun(sources);

            Assert.That(sun.IsBlocked(10.5, 0, 9), Is.True, "ombre à l'est");
            Assert.That(sun.IsBlocked(7, 0, 6.5), Is.False, "soleil sous le toit");
            foreach (double row in Steps(8, 10))
            {
                double rise = sloped ? (row - 8) / 2 : 0;
                Assert.That(sun.IsBlocked(7, 2 + rise, row - 2 - rise), Is.False, $"toit, ligne {row}");
            }
        }

        [Test]
        public void StraightWall_StandsBehindItsFacade()
        {
            // Chemin de ronde aux lignes 9 et 10, haut de 3 : façade en z = 6.
            ShadowSources sources = Flat();
            sources.Walls = new[] { new WallSurvey { Id = "essai", X0 = 4, X1 = 12, Row0 = 9, Row1 = 10, Height = 3 } };
            ObliqueRayCaster sun = Sun(sources);

            foreach (double x in Steps(4, 13))
            {
                Assert.That(sun.IsBlocked(x, 1.5, 6), Is.False, "façade");
                Assert.That(sun.IsBlocked(x, 3, 7), Is.False, "chemin de ronde");
            }

            Assert.That(sun.IsBlocked(14.4, 0, 9), Is.True, "ombre à l'est");
        }

        [TestCase(false, 2f, 7f)]
        [TestCase(true, 0f, 9f)]
        public void Tree_StandsWhereItsTrunkIs(bool mirrored, float height, float z)
        {
            // Motif de 4 cases à cheval sur le bord est du plateau, en x = 10. Tronc à 1,55 de la gauche du dessin.
            ShadowSources sources = WithPlateau(2);
            sources.Objects = new[]
            {
                new ObjectPlacement
                {
                    Id = "petit-chene-rouge", X = 8, FootRow = 9, Width = 4, Height = 5, Mirrored = mirrored,
                },
            };

            CutoutPlate plate = ShadowVolumeGenerator.Generate(sources, setback: 0f)
                .SelectMany(block => block.Plates).Single();

            Assert.That((plate.Bottom, plate.Z), Is.EqualTo((height, z)));
        }

        [TestCase(4, 0f, 8f)]
        [TestCase(9, 0f, 8f)]
        [TestCase(6, 2f, 6f)]
        public void ObjectBetweenTwoColumns_StandsOnTheLowerOne(int x, float height, float z)
        {
            // Motif de deux cases : son milieu tombe sur un bord du plateau, puis en plein dessus.
            ShadowSources sources = WithPlateau(2);
            sources.Objects = new[]
            {
                new ObjectPlacement { Id = "caisse-inclinee", X = x, FootRow = 8, Width = 2, Height = 2 },
            };

            CutoutPlate plate = ShadowVolumeGenerator.Generate(sources, setback: 0f)
                .SelectMany(block => block.Plates).Single();

            Assert.That((plate.Bottom, plate.Z), Is.EqualTo((height, z)));
        }

        [Test]
        public void RedVariants_FollowTheOriginal()
        {
            Assert.That(ObjectShadowCatalog.CastsShadow("chene-rond-rouge"), Is.True);
            Assert.That(ObjectShadowCatalog.CastsShadow("auvent-rouge"), Is.True, "id complet, pas une variante");
            Assert.That(ObjectShadowCatalog.CastsShadow("herbes-rouge"), Is.False);
        }

        [TestCase("fleur-bleue")]
        [TestCase("herbes-2-rouge")]
        [TestCase("champignon")]
        [TestCase("rocher-plat")]
        [TestCase("inconnu")]
        public void FlatObject_CastsNothing(string id)
        {
            IReadOnlyList<ShadowBlock> blocks = ShadowVolumeGenerator.Generate(WithObject(id, 1, false));

            Assert.That(blocks.Sum(block => block.Mesh.TriangleCount + block.Plates.Count), Is.Zero);
        }

        [TestCase("sacs")]
        [TestCase("caisse-fermee")]
        [TestCase("banc")]
        [TestCase("tabouret")]
        public void SmallObject_CastsItsOwnDrawing(string id)
        {
            CutoutPlate[] plates = ShadowVolumeGenerator.Generate(WithObject(id, 1, false))
                .SelectMany(block => block.Plates).ToArray();

            Assert.That(plates.Select(plate => (plate.ObjectId, plate.Height)), Is.EqualTo(new[] { (id, 2) }));
        }

        [Test]
        public void LampPost_IsACutoutPlateJustBehindItsSprite()
        {
            ShadowSources sources = WithObject("lampadaire", 1, true);
            sources.Objects[0].Height = 3;
            sources.Objects[0].FootPixels = 12;

            CutoutPlate plate = ShadowVolumeGenerator.Generate(sources).SelectMany(block => block.Plates).Single();

            Assert.That(plate.ObjectId, Is.EqualTo("lampadaire"));
            Assert.That(plate.X, Is.EqualTo(6f + (1f / 48f)).Within(1e-5));
            Assert.That(plate.Bottom, Is.EqualTo(-0.25f - (1f / 24f)).Within(1e-5));
            Assert.That(plate.Z, Is.EqualTo(6.25f + (1f / 24f)).Within(1e-5));
            Assert.That(plate.Height, Is.EqualTo(3));
            Assert.That(plate.Mirrored, Is.True);
        }

        [Test]
        public void ObjectOnAPlateauOrACliff_StandsWhereItIsDrawn()
        {
            var ground = new GroundHeightField(WithPlateau(2));

            Assert.That(ground.StandAt(7, 8.5f), Is.EqualTo((2f, 6.5f)), "plateau");
            Assert.That(ground.StandAt(7, 6.25f), Is.EqualTo((1.25f, 5f)), "paroi");
            Assert.That(ground.StandAt(2, 8.5f), Is.EqualTo((0f, 8.5f)), "plaine");
        }

        [Test]
        public void Blocks_GroupVolumesByTheirFoot()
        {
            ShadowSources sources = Flat();
            sources.Buildings = new[] { House(RoofKind.EastWestRidge) };
            sources.Objects = new[]
            {
                new ObjectPlacement { Id = "sapin", X = 20, FootRow = 21, Width = 3, Height = 6 },
            };

            IReadOnlyList<ShadowBlock> blocks = ShadowVolumeGenerator.Generate(sources);

            Assert.That(blocks.Select(block => (block.Column, block.Row)), Is.EqualTo(new[] { (0, 0), (1, 1) }));
        }

        [Test]
        public void Ground_IsSplitAtBlockBoundaries()
        {
            ShadowSources sources = Flat();
            string[] levels = sources.Levels.ToArray();
            for (int x = 15; x < 23; x++)
            {
                SetColumn(levels, x, 15, '#', 1);
                SetColumn(levels, x, 16, '1', 7);
            }

            sources.Levels = levels;
            foreach (ShadowBlock block in ShadowVolumeGenerator.Generate(sources, 20, 0f))
            {
                Assert.That(block.Mesh.Vertices.Min(vertex => vertex.X), Is.GreaterThanOrEqualTo(20 * block.Column));
                Assert.That(block.Mesh.Vertices.Max(vertex => vertex.X), Is.LessThanOrEqualTo(20 * (block.Column + 1)));
            }
        }

        [Test]
        public void EveryVolume_IsClosed()
        {
            ShadowSources sources = WithPlateau(2);
            sources.Buildings = new[]
            {
                House(RoofKind.EastWestRidge), House(RoofKind.NorthSouthRidge), House(RoofKind.Crenellated),
            };
            sources.Towers = new[] { new TowerSurvey { X0 = 8, X1 = 9, FootRow = 6, ShaftHeight = 4, HasCone = true } };
            sources.Slopes = new[] { new SlopeSurvey { X0 = 1, X1 = 2, Row0 = 5, Row1 = 8, NorthLevel = 2 } };

            foreach (ShadowBlock block in ShadowVolumeGenerator.Generate(sources))
            {
                ShadowMeshChecks.AssertClosed(block.Mesh, $"bloc {block.Column}, {block.Row}");
            }
        }

        [Test]
        public void MissingCover_IsRejected()
        {
            ShadowSources sources = Flat();
            sources.Cover = Array.Empty<string>();

            Assert.Throws<ArgumentException>(() => ShadowVolumeGenerator.Generate(sources));
        }

        private static bool IsShadedByGround(GroundHeightField ground, double x, double y, double z)
        {
            // De bord de case en bord de case : un pas fixe sauterait un coin à peine effleuré.
            double s = 0d;
            while (s < 16d)
            {
                double column = x - (0.5 * s);
                double row = z - s;
                double next = s + Math.Max(
                    1e-9, Math.Min(2d * (column - Math.Ceiling(column) + 1d), row - Math.Ceiling(row) + 1d));
                double middle = (s + next) / 2d;
                int cellX = (int)Math.Floor(x - (0.5 * middle));
                int cellZ = (int)Math.Floor(z - middle);
                if (ground.TryGet(cellX, cellZ, out int level, out float top) && level > 0 && top > y + s)
                {
                    return true;
                }

                s = next;
            }

            return false;
        }

        /// <summary>Points réguliers, décalés des demi-tuiles où tombent les limites d'ombre.</summary>
        private static IEnumerable<double> Steps(double from, double to)
        {
            for (double value = from + 0.03; value < to; value += 0.1002)
            {
                yield return value;
            }
        }

        private static ObliqueRayCaster Sun(ShadowSources sources, float setback = SunGeometry.DefaultSetback) =>
            ObliqueRayCaster.TowardsSun(ShadowVolumeGenerator.Generate(sources, 20, setback));

        private static int Triangles(ShadowSources sources) =>
            ShadowVolumeGenerator.Generate(sources).Sum(block => block.Mesh.TriangleCount);

        private static ShadowSources Flat() => new ShadowSources
        {
            Levels = Enumerable.Repeat(new string('0', Size), Size).ToArray(),
            Cover = Enumerable.Repeat(new string(GroundCover.None, Size), Size).ToArray(),
        };

        private static ShadowSources WithObject(string id, int width, bool mirrored)
        {
            ShadowSources sources = Flat();
            sources.Objects = new[]
            {
                new ObjectPlacement { Id = id, X = 6, FootRow = 6, Width = width, Height = 2, Mirrored = mirrored },
            };
            return sources;
        }

        /// <summary>Plateau en x 5 à 10, z 5 à 9, à la hauteur donnée, falaise au sud.</summary>
        private static ShadowSources WithPlateau(int level)
        {
            ShadowSources sources = Flat();
            string[] levels = sources.Levels.ToArray();
            for (int x = 5; x < 10; x++)
            {
                SetColumn(levels, x, 5, '|', level);
                SetColumn(levels, x, 5 + level, (char)('0' + level), 4);
            }

            sources.Levels = levels;
            return sources;
        }

        private static BuildingSurvey House(RoofKind roof) => new BuildingSurvey
        {
            Id = "maison", X0 = 5, X1 = 8, FootRow = 5, FacadeHeight = 4, Roof = roof, RoofTopRow = 11, RoofRows = 3,
            GableHeight = 2, Depth = 3,
        };

        private static void SetColumn(string[] grid, int x, int row, char symbol, int count)
        {
            for (int i = row; i < row + count; i++)
            {
                grid[i] = grid[i].Substring(0, x) + symbol + grid[i].Substring(x + 1);
            }
        }
    }
}
