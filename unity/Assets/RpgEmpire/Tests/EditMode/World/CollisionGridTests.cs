using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Tests.EditMode.Monsters;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>La grille des monstres, en exemples réduits puis sur la vraie carte.</summary>
    public class CollisionGridTests
    {
        // Pénétration que Footprint tolère dans une tuile bloquée, pour passer un couloir d'une tuile.
        private const double Tolerance = 0.021;

        private static readonly MonsterCatalog Catalog = MonsterTestKit.LoadCatalog();
        private static readonly Lazy<CollisionGrid> RealGrid = new Lazy<CollisionGrid>(() => new CollisionGrid(Map.Collisions));

        private static TmxTestMap Map => TmxTestMap.Instance;

        [Test]
        public void Bords_BloquesDeTousLesCotes()
        {
            CollisionGrid grid = RealGrid.Value;
            for (int i = -1; i <= 200; i++)
            {
                Assert.That(grid.IsWalkable(-1, i) || grid.IsWalkable(200, i), Is.False, $"colonne extérieure, ligne {i}");
                Assert.That(grid.IsWalkable(i, -1) || grid.IsWalkable(i, 200), Is.False, $"ligne extérieure, colonne {i}");
            }

            Assert.That(grid.IsWalkable(int.MinValue, int.MaxValue) || grid.IsWalkable(int.MaxValue, int.MinValue), Is.False);
        }

        [Test]
        public void Bords_LaDerniereTuileResteUtilisable()
        {
            CollisionGrid grid = GridWith(4, 3);

            Assert.That(grid.IsWalkable(0, 0) && grid.IsWalkable(3, 2), Is.True);
            Assert.That(grid.IsWalkable(4, 2) || grid.IsWalkable(3, 3), Is.False);
        }

        [Test]
        public void Tuile_BloqueeDesQuUnObstacleLaTouche_PasParSimpleContact()
        {
            CollisionGrid grid = GridWith(4, 3, new RectangleShape(TileRect.FromBounds(1.95, 1, 2, 1.05)));

            Assert.That(grid.IsWalkable(1, 1), Is.False);
            Assert.That(grid.IsWalkable(2, 1), Is.True);
            Assert.That(grid.IsWalkable(1, 0), Is.True);
        }

        [Test]
        public void MurFin_AChevalSurDeuxTuiles_LesBloqueToutesLesDeux()
        {
            CollisionGrid grid = GridWith(10, 10, new RectangleShape(TileRect.FromBounds(4.95, 0, 5.05, 10)));

            Assert.That(grid.IsWalkable(4, 5) || grid.IsWalkable(5, 5), Is.False);
            Assert.That(grid.IsWalkable(3, 5) && grid.IsWalkable(6, 5), Is.True);
        }

        [Test]
        public void Ellipse_FormeExacte_NiCercleNiBoite()
        {
            CollisionGrid grid = GridWith(10, 10, new EllipseShape(new TilePoint(5, 5), 3, 1.05));

            Assert.That(grid.IsWalkable(2, 5), Is.False, "le cercle du jeu Java laissait cette tuile libre");
            Assert.That(grid.IsWalkable(2, 6), Is.True, "coin de la boîte englobante, hors de l'ellipse");
        }

        // MAP-07 et BUG-19 sur les 29 ellipses non rondes de la carte.
        [Test]
        public void EllipsesDeLaCarte_BloquentToutesLesTuilesQuEllesTouchent()
        {
            TmxObject[] ellipses = Map.CollisionObjects.Where(o => o.Kind == "ellipse" && o.Width != o.Height).ToArray();
            int missedByJava = 0;
            foreach (TmxObject item in ellipses)
            {
                TilePoint center = Map.Coordinates.FromTiled(item.X + (item.Width / 2), item.Y + (item.Height / 2));
                double radiusX = item.Width / 96;
                double radiusL = item.Height / 96;
                double javaRadius = Math.Min(radiusX, radiusL);
                foreach ((int x, int y) in TilesAround(center, radiusX, radiusL))
                {
                    if (!Samples(x, y).Any(p => Inside(p, center, radiusX, radiusL)))
                    {
                        continue;
                    }

                    Assert.That(RealGrid.Value.IsWalkable(x, y), Is.False, $"objet {item.Id}, tuile ({x}, {y})");
                    missedByJava += Samples(x, y).Any(p => Inside(p, center, javaRadius, javaRadius)) ? 0 : 1;
                }
            }

            TestContext.WriteLine($"GRILLE {ellipses.Length} ellipses, {missedByJava} tuiles que le cercle Java manquait");
            Assert.That(ellipses, Has.Length.EqualTo(29));
            Assert.That(missedByJava, Is.GreaterThan(0));
        }

        [Test]
        public void Diagonale_NeCoupePasUnCoin()
        {
            var body = new Footprint(Catalog.Get("rabbit").BoxSize);
            CollisionGrid oneCorner = GridWith(2, 2, new RectangleShape(TileRect.FromBounds(1, 0, 2, 1)));
            CollisionGrid pinched = GridWith(
                2, 2, new RectangleShape(TileRect.FromBounds(1, 0, 2, 1)), new RectangleShape(TileRect.FromBounds(0, 1, 1, 2)));
            var from = new TileVector(0.5f, 0.5f);
            var to = new TileVector(1.5f, 1.5f);
            var path = new TilePath();

            Assert.That(body.CanSweep(GridWith(2, 2), from, to), Is.True);
            Assert.That(body.CanSweep(oneCorner, from, to), Is.False);
            Assert.That(body.CanSweep(pinched, from, to), Is.False);
            Assert.That(new PathFinder(oneCorner).Find(from, to, body, 50, path), Is.EqualTo(PathResult.Complete), "en contournant");
            Assert.That(path.Count, Is.EqualTo(3));
            Assert.That(new PathFinder(pinched).Find(from, to, body, 50, path), Is.EqualTo(PathResult.None));
        }

        [Test]
        public void Diagonale_AucunCoinDeLaCarteNEstCoupe()
        {
            CollisionGrid grid = RealGrid.Value;
            var bodies = new[] { new Footprint(Catalog.Get("rabbit").BoxSize), new Footprint(Catalog.Get("orc").BoxSize) };
            int corners = 0;
            for (int x = 0; x < 199; x++)
            {
                for (int y = 0; y < 199; y++)
                {
                    corners += CheckDiagonal(grid, bodies, x, y, x + 1, y + 1);
                    corners += CheckDiagonal(grid, bodies, x, y + 1, x + 1, y);
                }
            }

            TestContext.WriteLine($"GRILLE {corners} coins vérifiés");
            Assert.That(corners, Is.GreaterThan(1000));
        }

        /// <summary>Ce que la grille autorise en ligne droite est libre dans la géométrie exacte.</summary>
        [Test]
        public void TrajetsAutorises_LibresDansLaGeometrieExacte()
        {
            var random = new Random(77);
            int allowed = 0;
            for (int i = 0; i < 40000; i++)
            {
                TileVector size = Catalog.Get(i % 2 == 0 ? "rabbit" : "ogre").BoxSize;
                var from = new TileVector((float)(200 * random.NextDouble()), (float)(200 * random.NextDouble()));
                var to = new TileVector(from.X + (float)(8 * random.NextDouble()) - 4, from.Y + (float)(8 * random.NextDouble()) - 4);
                if (!new Footprint(size).CanSweep(RealGrid.Value, from, to))
                {
                    continue;
                }

                allowed++;
                for (int step = 0; step <= 40; step++)
                {
                    TileVector at = from + ((to - from) * (step / 40f));
                    Assert.That(Map.Collisions.IsBlocked(BodyAt(at, size)), Is.False, $"{from} vers {to}, en {at}");
                }
            }

            TestContext.WriteLine($"GRILLE {allowed} trajets autorisés vérifiés");
            Assert.That(allowed, Is.GreaterThan(5000));
        }

        [Test]
        public void Apparitions_Les143MonstresTiennentHorsDesMurs()
        {
            var finder = new PathFinder(RealGrid.Value);
            Dictionary<string, TileVector> feetOffsets = ReadFeetOffsets();
            var moved = new List<string>();
            foreach (TmxObject mob in Map.Mobs)
            {
                MonsterDefinition definition = Catalog.Get(mob.Name);
                TilePoint point = Map.Coordinates.FromTiled(mob.X, mob.Y);
                TileVector feet = new TileVector((float)point.X, (float)point.L) + feetOffsets[definition.Id];

                var monster = new Monster(definition, Catalog.Ai, feet, finder, new ScriptedRandom());

                TileVector spawn = monster.SpawnPosition;
                string label = $"{mob.Name} {mob.Id}, pieds demandés {feet}, obtenus {spawn}";
                Assert.That(Map.Collisions.IsBlocked(BodyAt(spawn, definition.BoxSize)), Is.False, label);
                Assert.That(new Footprint(definition.BoxSize).CanSweep(RealGrid.Value, spawn, spawn), Is.True, label);
                if (!spawn.Equals(feet))
                {
                    Assert.That(spawn.DistanceTo(feet), Is.LessThan(1.5f), label);
                    moved.Add(label);
                }
            }

            TestContext.WriteLine($"GRILLE {moved.Count} apparitions replacées sur {Map.Mobs.Count}");
            moved.ForEach(TestContext.WriteLine);
            Assert.That(Map.Mobs.Count, Is.EqualTo(143));
            Assert.That(moved.Count, Is.EqualTo(68), "apparitions replacées (BUG-35)");
        }

        // Des pieds par rapport au point du calque « mob » : la même donnée que les sprites.
        private static Dictionary<string, TileVector> ReadFeetOffsets()
        {
            string path = TmxTestMap.FindInRepository("unity/Assets/RpgEmpire/Data/animations.json");
            return JObject.Parse(File.ReadAllText(path))["characters"]!
                .Where(character => (string?)character["kind"] == "monster")
                .ToDictionary(
                    character => (string)character["id"]!,
                    character => new TileVector((float)character["feetOffset"]![0]!, (float)character["feetOffset"]![1]!));
        }

        private static CollisionGrid GridWith(int width, int height, params CollisionShape[] shapes) =>
            new CollisionGrid(new CollisionMap(TileRect.FromBounds(0, 0, width, height), shapes));

        private static TileRect BodyAt(TileVector center, TileVector size) =>
            TileRect.FromCenter(center.X, center.Y, size.X - (2 * Tolerance), size.Y - (2 * Tolerance));

        private static int CheckDiagonal(CollisionGrid grid, Footprint[] bodies, int x, int y, int toX, int toY)
        {
            bool isCorner = grid.IsWalkable(x, y) && grid.IsWalkable(toX, toY) &&
                !(grid.IsWalkable(x, toY) && grid.IsWalkable(toX, y));
            if (!isCorner)
            {
                return 0;
            }

            foreach (Footprint body in bodies)
            {
                Assert.That(
                    body.CanSweep(grid, Footprint.CenterOf(x, y), Footprint.CenterOf(toX, toY)), Is.False, $"({x}, {y}) vers ({toX}, {toY})");
            }

            return 1;
        }

        private static IEnumerable<(int X, int Y)> TilesAround(TilePoint center, double radiusX, double radiusL) =>
            from x in Enumerable.Range((int)Math.Floor(center.X - radiusX), (int)Math.Ceiling(2 * radiusX) + 1)
            from y in Enumerable.Range((int)Math.Floor(center.L - radiusL), (int)Math.Ceiling(2 * radiusL) + 1)
            select (x, y);

        private static IEnumerable<TilePoint> Samples(int x, int y) =>
            from i in Enumerable.Range(0, 40)
            from j in Enumerable.Range(0, 40)
            select new TilePoint(x + ((i + 0.5) / 40), y + ((j + 0.5) / 40));

        private static bool Inside(TilePoint point, TilePoint center, double radiusX, double radiusL)
        {
            double x = (point.X - center.X) / radiusX;
            double l = (point.L - center.L) / radiusL;
            return (x * x) + (l * l) < 1;
        }
    }
}
