using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>Le relevé des constructions prime sur ce que les tuiles laissent deviner.</summary>
    public sealed class SurveyedConstructionTests
    {
        [Test]
        public void TouchingRoofsEachRiseFromTheirOwnFacade()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../..../..../...."),
                ("mur", "____/____/__WW/__WW/WW__/WW__/____"),
                ("^toit", "__RR/__RR/RR__/RR__/____/____/____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 0, 1, 1, 0, 2, 4, 2),
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 2, 3, 3, 0, 2, 6, 2));

            Assert.That(surfaces[2, 0, 3], Is.EqualTo(TileSurface.Slope(2, 2.5f)));
            Assert.That(surfaces[2, 1, 4], Is.EqualTo(TileSurface.Slope(2.5f, 3)));
            Assert.That(surfaces[2, 2, 5], Is.EqualTo(TileSurface.Slope(2, 2.5f)));
            Assert.That(surfaces[2, 3, 6], Is.EqualTo(TileSurface.Slope(2.5f, 3)));
        }

        /// <summary>Façade de 2, pignon de 2 : 2 et 3 selon la colonne, 1 dans le débord.</summary>
        [Test]
        public void GabledRoofKeepsOneHeightPerColumn()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "....../....../....../....../....../......"),
                ("mur", "______/______/__WW__/_WWWW_/_WWWW_/______"),
                ("^toit", "__RR__/_RRRR_/RR__RR/RR__RR/______/______"));
            ReliefSurfaces surfaces = Build(
                map, SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 1, 4, 1, 0, 2, 5, null, 2));

            Assert.That(
                Enumerable.Range(0, 6).Select(x => surfaces[2, x, x == 2 || x == 3 ? 5 : 3].TopLeft),
                Is.EqualTo(new[] { 1, 2, 3, 3, 2, 1 }));
            Assert.That(surfaces[2, 1, 4], Is.EqualTo(TileSurface.Flat(2)));
        }

        /// <summary>
        /// Un pignon devant un toit est-ouest : aux cases communes, chaque calque garde son toit. Si le toit de devant
        /// continue après la fin de celui de derrière, il passe par-dessus et lui donne sa hauteur.
        /// </summary>
        [Test]
        public void RoofUnderAnotherRoofBelongsToTheBuildingBehind([Values(4, 5)] int lastLine)
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../..../...."),
                ("mur", "____/____/____/WWWW/WWWW/____"),
                ("^toit-1", "____/RRRR/RRRR/____/____/____"),
                ("^toit-2", "____/RRRR/RRRR/____/____/____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 0, 3, 1, 0, 1, lastLine, null, 2),
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 0, 3, 2, 0, 1, 4, 2));

            bool passesOver = lastLine == 5;
            Assert.That(
                surfaces[2, 1, 3], Is.EqualTo(passesOver ? TileSurface.Flat(2) : TileSurface.Slope(1, 1.5f)));
            Assert.That(
                surfaces[2, 1, 4], Is.EqualTo(passesOver ? TileSurface.Flat(2) : TileSurface.Slope(1.5f, 2)));
            Assert.That(surfaces[3, 1, 4], Is.EqualTo(TileSurface.Flat(2)));
        }

        /// <summary>Le débord d'un pignon, peint sur le toit d'un voisin plus au nord et plus bas.</summary>
        [Test]
        public void OverhangPaintedOnALowerRoofBelongsToTheBuildingInFront()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../..../...."),
                ("mur", "____/____/____/WWWW/__WW/__WW"),
                ("^toit-1", "____/RR__/RR__/____/____/____"),
                ("^toit-2", "__RR/_RRR/__RR/__RR/____/____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 0, 1, 2, 0, 1, 4, 2),
                SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 2, 3, 0, 0, 3, 5, null, 1));

            Assert.That(surfaces[2, 1, 4], Is.EqualTo(TileSurface.Slope(1.5f, 2)), "toit du voisin");
            Assert.That(surfaces[3, 1, 4], Is.EqualTo(TileSurface.Flat(2)), "débord");
            Assert.That(surfaces[2, 1, 3], Is.EqualTo(TileSurface.Slope(1, 1.5f)));
        }

        /// <summary>
        /// Le versant de droite est peint derrière l'aile à pignon jusqu'à la première colonne. Là où l'aile est seule,
        /// ligne 1, elle garde sa hauteur.
        /// </summary>
        [Test]
        public void SlopeContinuesBehindTheGableNextToIt()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "...../...../...../....."),
                ("mur", "_____/_____/_____/_WWWW"),
                ("^toit-1", "_____/RRRRR/_RRRR/_____"),
                ("^toit-2", "_____/_RR__/_____/_____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 1, 2, 0, 0, 1, 2, null, 1),
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 3, 4, 0, 0, 1, 2, 2));

            Assert.That(
                Enumerable.Range(0, 5).Select(x => surfaces[2, x, 2]), Is.All.EqualTo(TileSurface.Slope(1.5f, 2)));
            Assert.That(surfaces[2, 2, 1], Is.EqualTo(TileSurface.Flat(1)), "aile");
            Assert.That(surfaces[2, 3, 1], Is.EqualTo(TileSurface.Slope(1, 1.5f)));
        }

        /// <summary>Petit toit peint sur un pignon, sous le vrai toit.</summary>
        [Test]
        public void RoofPaintedOnAGableFollowsItsPlane()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "...../...../...../...../....."),
                ("mur", "_____/_____/WW_WW/WWWWW/WWWWW"),
                ("^toit", "RRRRR/RRRRR/__R__/_____/_____"));
            ReliefSurfaces surfaces = Build(
                map, SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 0, 4, 0, 0, 2, 4, null, 3));

            Assert.That(surfaces[2, 2, 2], Is.EqualTo(TileSurface.Slope(2, 3)));
        }

        /// <summary>Une aile bute contre le toit de derrière : là où leurs hauteurs se croisent, la tuile monte.</summary>
        [Test]
        public void RoofBehindTakesOverWhereItRisesAboveTheWing()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../...."),
                ("mur", "____/____/__WW/WWWW/WW__"),
                ("^toit", "RRRR/RRRR/RR__/____/____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 0, 1, 0, 0, 2, 3, null, 1),
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 0, 3, 1, 0, 2, 4, 2));

            Assert.That(surfaces[2, 0, 2], Is.EqualTo(TileSurface.Flat(2)));
            Assert.That(surfaces[2, 0, 3], Is.EqualTo(TileSurface.Slope(2, 2.5f)));
            Assert.That(surfaces[2, 0, 4], Is.EqualTo(TileSurface.Slope(2.5f, 3)));
        }

        /// <summary>Le relevé donne au cône plus de lignes qu'il n'en est peint : au-dessus, le toit est au voisin.</summary>
        [Test]
        public void ConeLeavesTheOtherLayersToTheirRoofs()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../..../...."),
                ("mur", "____/____/____/WWWW/WWWW/WWWW"),
                ("^toit-1", "RRRR/RRRR/RRRR/____/____/____"),
                ("^toit-2", "____/____/____/_RR_/_RR_/____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Tower(1, 2, 0, 0, 2, cone: true),
                SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 0, 3, 0, 0, 3, 5, null, 1));

            Assert.That(
                Enumerable.Range(0, 4).Select(x => surfaces[2, x, 5]), Is.All.EqualTo(TileSurface.Flat(3)));
        }

        /// <summary>Le bas d'un toit mord sur sa façade ; le débord du voisin, plus haut, passe devant.</summary>
        [Test]
        public void NeighborOverhangHidesTheBottomOfARoof()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../...."),
                ("mur", "____/____/WWWW/WW__"),
                ("^toit", "RRRR/RRRR/__R_/____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 0, 1, 0, 0, 2, 3, null, 1),
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 2, 3, 1, 0, 1, 3, 2));

            Assert.That(surfaces[2, 2, 1], Is.EqualTo(TileSurface.Flat(1)));
            Assert.That(surfaces[2, 2, 2], Is.EqualTo(TileSurface.Slope(1, 1.5f)));
        }

        [Test]
        public void TowerEndsWithItsCrownOrItsCone([Values] bool cone)
        {
            string top = cone ? "RRRR/RRRR/RRRR" : "_nn_/_nn_/_WW_";
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../..../...."),
                ("mur", "____/____/____/_WW_/_WW_/____"),
                ("^toit", top + "/____/____/____"));
            ReliefSurfaces surfaces = Build(map, SurveyedConstruction.Tower(1, 2, 1, 0, 2, cone));

            Assert.That(surfaces[2, 1, 3], Is.EqualTo(TileSurface.Slope(2, cone ? 2.5f : 3)));
            Assert.That(surfaces[2, 1, 4], Is.EqualTo(cone ? TileSurface.Slope(2.5f, 3) : TileSurface.Flat(3)));
            Assert.That(surfaces[2, 1, 5], Is.EqualTo(cone ? TileSurface.Slope(3, 3.5f) : TileSurface.Flat(3)));
            Assert.That(surfaces[2, 0, 3].BottomLeft, Is.EqualTo(cone ? 2 : 0));
        }

        /// <summary>Auvent de 2, une tuile en avant d'une façade de 3.</summary>
        [Test]
        public void CanopyStandsInFrontOfTheFacadeBehind([Values] bool sloped)
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "../../../../../.."),
                ("mur", "__/__/WW/WW/WW/WW"),
                ("^toit", "RR/RR/RR/RR/__/__"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 0, 1, 1, 0, 3, 5, 2),
                SurveyedConstruction.Canopy(0, 1, 0, 0, 2, sloped, 3));

            Assert.That(surfaces[1, 0, 0], Is.EqualTo(TileSurface.Slope(0, 1)), "poteau");
            Assert.That(surfaces[1, 0, 3], Is.EqualTo(TileSurface.Slope(2, 3)), "façade");
            Assert.That(surfaces[2, 0, 2], Is.EqualTo(sloped ? TileSurface.Slope(2, 2.5f) : TileSurface.Flat(2)));
            Assert.That(surfaces[2, 0, 3], Is.EqualTo(TileSurface.Slope(sloped ? 2.5f : 2, 3)));
            Assert.That(surfaces[2, 0, 4], Is.EqualTo(TileSurface.Slope(3, 3.5f)), "toit du bâtiment");
        }

        [Test]
        public void NeighborOverhangHidesALowerCanopy()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../...."),
                ("mur", "____/____/WW__/WW__/WW__"),
                ("^toit", "RR__/RR__/RRRR/__RR/____"));
            ReliefSurfaces surfaces = Build(
                map,
                SurveyedConstruction.Building(ConstructionTop.NorthSouthRidge, 0, 1, 0, 0, 3, 4, null, 1),
                SurveyedConstruction.Canopy(2, 3, 0, 0, 1, true, 2));

            Assert.That(surfaces[2, 2, 1], Is.EqualTo(TileSurface.Slope(1, 1.5f)));
            Assert.That(surfaces[2, 2, 2], Is.EqualTo(TileSurface.Flat(2)), "débord du voisin");
            Assert.That(surfaces[2, 3, 2], Is.EqualTo(TileSurface.Slope(1.5f, 2)));
        }

        /// <summary>Façade de 3, créneaux compris ; des pointes sortent de part et d'autre, sans mur dessous.</summary>
        [Test]
        public void HornsBesideACrenellatedBuildingFollowItsFacade()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../..../...."),
                ("mur", "____/____/____/_WW_/_WW_"),
                ("^toit", "W__W/WWWW/WWWW/____/____"));
            ReliefSurfaces surfaces = Build(
                map, SurveyedConstruction.Building(ConstructionTop.Crown, 1, 2, 0, 0, 3, 3));

            Assert.That(surfaces[2, 0, 2], Is.EqualTo(TileSurface.Slope(2, 3)));
            Assert.That(surfaces[2, 1, 2], Is.EqualTo(TileSurface.Slope(2, 3)), "créneaux");
            Assert.That(surfaces[2, 3, 3], Is.EqualTo(TileSurface.Slope(3, 4)));
            Assert.That(surfaces[2, 1, 3], Is.EqualTo(TileSurface.Flat(3)), "terrasse");
            Assert.That(surfaces[2, 0, 4], Is.EqualTo(TileSurface.Slope(4, 5)));
        }

        /// <summary>L'anneau d'une tour à cône est peint à plat, par-dessus le chemin de ronde qu'elle traverse.</summary>
        [Test]
        public void RingUnderAConeIsAtTheTopOfTheShaft()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", ".../.../.../..."),
                ("^ronde", "___/___/nnn/___"),
                ("^tour", "___/___/_n_/_W_"),
                ("^toit", "_R_/_R_/___/___"));
            ReliefSurfaces surfaces = Build(
                map, SurveyedConstruction.Tower(1, 1, 0, 0, 2, cone: true),
                SurveyedConstruction.Rampart(0, 2, 1, 1, 0, 1));

            Assert.That(surfaces[1, 1, 1], Is.EqualTo(TileSurface.Flat(1)), "chemin de ronde");
            Assert.That(surfaces[2, 1, 1], Is.EqualTo(TileSurface.Slope(1, 2)), "anneau");
        }

        /// <summary>Sans façade peinte ; la moitié est, hors de la boîte relevée, suit la case la plus proche.</summary>
        [Test]
        public void WalkwayIsLevelEvenWithoutAPaintedFacade()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "....../....../......"), ("^toit", "______/.s..__/______"));
            ReliefSurfaces surfaces = Build(map, SurveyedConstruction.Rampart(0, 1, 1, 1, 0, 2));

            Assert.That(
                Enumerable.Range(0, 6).Select(x => surfaces[1, x, 1]),
                Is.EqualTo(new[] { 2, 2, 2, 2, 0, 0 }.Select(height => TileSurface.Flat(height))));
            Assert.That(surfaces.Ground.HeightAt(0.5, 1.5), Is.Zero, "le personnage passe dessous");
        }

        /// <summary>Le haut d'une porte, peint sans mur dessous, reste dans la façade ; le parapet la prolonge.</summary>
        [Test]
        public void WallAboveARampartGateStaysInTheFacade([Values] bool hasFacade)
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "../../../../.."), ("^toit", "__/WW/WW/__/__"));
            ReliefSurfaces surfaces = Build(map, SurveyedConstruction.Rampart(0, 1, 3, 3, 0, 3, hasFacade));

            Assert.That(surfaces[1, 0, 2], Is.EqualTo(hasFacade ? TileSurface.Slope(2, 3) : TileSurface.Slope(0, 1)));
            Assert.That(surfaces[1, 0, 3], Is.EqualTo(hasFacade ? TileSurface.Slope(3, 4) : TileSurface.Slope(1, 2)));
        }

        [Test]
        public void UpperWallContinuesTheWallOfALowerLayer()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "../../../.."), ("mur", "__/WW/WW/__"), ("^toit", "WW/__/__/__"));

            var survey = new ReliefSurvey(new[] { "00", "##", "##", "00" });
            GroundRelief ground = GroundSolver.Solve(map, survey);
            ReliefSurfaces surfaces = ReliefSurfaces.Build(map, ground);

            Assert.That(ground[0, 3], Is.EqualTo(TileSurface.Flat(0)), "le sol derrière le mur est en bas");
            Assert.That(surfaces[1, 0, 2].TopLeft, Is.EqualTo(2));
            Assert.That(surfaces[2, 0, 3], Is.EqualTo(TileSurface.Slope(2, 3)));
        }

        [Test]
        public void HouseCutByTheSouthEdgeIsPlacedByItsRoof()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "../../.."), ("mur", "__/__/WW"), ("^toit", "RR/RR/__"));
            ReliefSurfaces surfaces = Build(
                map, SurveyedConstruction.Building(ConstructionTop.EastWestRidge, 0, 1, 0, 0, null, 2, 2));

            Assert.That(surfaces[1, 0, 0], Is.EqualTo(TileSurface.Slope(3, 4)));
            Assert.That(surfaces[2, 0, 1], Is.EqualTo(TileSurface.Slope(4, 4.5f)));
        }

        /// <summary>Un volume d'ombre suit constructions.json : une tuile posée plus bas serait à l'ombre à tort.</summary>
        [Test]
        public void NoRoofOrWalkwayOfTheGameMapIsBelowItsSurvey()
        {
            var low = new List<string>();
            int count = 0;
            JObject root = GameMap.Instance.ConstructionData;
            foreach (JToken item in root["batiments"])
            {
                if (!((string)item["toit"]).StartsWith("deux-pans", StringComparison.Ordinal))
                {
                    continue;
                }

                int level = (int)item["niveauPied"] + ((int?)item["hauteurFacade"] ?? 4);
                int last = (int)item["toitL1"];
                if ((int?)item["lignesToit"] is int lines)
                {
                    int first = last + 1 - lines;
                    Check(item, (int)item["x0"], (int)item["x1"], first, last, line => level + (line - first) / 2f, 0.5f);
                }
                else
                {
                    int gable = (int)item["hauteurPignon"];
                    int width = (int)item["x1"] - (int)item["x0"] + 1;

                    // Une maison coupée par le bord ouest de la carte a son faîte dans la première colonne.
                    int ridge = gable * 2 > width ? (int)item["x0"] : (int)item["x0"] + (width - 1) / 2;
                    int first = (int)item["pied"] - (int)item["niveauPied"] + level + gable;
                    Check(item, ridge, ridge, first, last, line => level + gable - 1);
                }
            }

            foreach (JToken item in root["tours"])
            {
                int first = (int)item["pied"] + (int)item["hauteurFut"];
                int level = (int)item["niveauPied"] + (int)item["hauteurFut"];
                Check(item, (int)item["x0"], (int)item["x1"], first, first + 2, line => level);
            }

            foreach (JToken item in root["remparts"])
            {
                Check(
                    item, (int)item["x0"], (int)item["x1"], (int)item["l0"], (int)item["l1"],
                    line => (int)item["niveauPied"] + (int)item["hauteur"]);
            }

            foreach (JToken item in root["auvents"] ?? new JArray())
            {
                int first = (int)item["pied"] + (int)item["hauteur"];
                int level = (int)item["niveauPied"] + (int)item["hauteur"];
                float pitch = (string)item["toit"] == "pan" ? 0.5f : 0;
                Check(
                    item, (int)item["x0"], (int)item["x1"], first, (int)item["toitL1"],
                    line => level + (line - first) * pitch, pitch);
            }

            Assert.That(low, Is.Empty);
            Assert.That(count, Is.GreaterThan(1000));

            // La tuile du dessus seulement : dessous, le toit peut être celui du bâtiment de derrière.
            // Les deux bords comptent : à plat au lieu de monter, une tuile a le bon bord bas et passe à l'ombre.
            void Check(
                JToken item, int x0, int x1, int first, int last, Func<int, float> expected, float rise = 0)
            {
                bool rampart = item["l0"] != null;
                GameMap game = GameMap.Instance;
                for (int cell = 0; cell < (x1 - x0 + 1) * Math.Max(0, last - first + 1); cell++)
                {
                    int x = x0 + cell % (x1 - x0 + 1);
                    int line = first + cell / (x1 - x0 + 1);
                    int layer = game.Map.Layers.Count - 1;
                    while (layer >= 0 && !IsExpected(game.Map.Layers[layer], x, line, rampart))
                    {
                        layer--;
                    }

                    count += layer >= 0 ? 1 : 0;
                    if (layer >= 0 && (game.Surfaces[layer, x, line].BottomLeft < expected(line)
                        || game.Surfaces[layer, x, line].TopLeft < expected(line) + rise))
                    {
                        low.Add($"{item["id"]} ({x}, {line}) : {game.Surfaces[layer, x, line]}, attendu {expected(line)}");
                    }
                }
            }
        }

        private static bool IsExpected(ReliefLayer layer, int x, int line, bool rampart) =>
            layer[x, line].Definition is TileDefinition tile
            && (rampart ? layer.AboveCharacters && tile.Kind.IsFlat() : tile.Kind == TileKind.Roof);

        private static ReliefSurfaces Build(ReliefMap map, params SurveyedConstruction[] constructions) =>
            ReliefSurfaces.Build(map, GroundSolver.Solve(map), null, constructions);
    }
}
