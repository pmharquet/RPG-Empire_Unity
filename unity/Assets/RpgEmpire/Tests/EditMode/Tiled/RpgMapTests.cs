using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tests.EditMode.Tiled
{
    /// <summary>Vérifie la vraie carte contre la section 8 de docs/inventaire-jeu-java.md.</summary>
    public sealed class RpgMapTests
    {
        private string _path = null!;
        private TiledMap _map = null!;

        [OneTimeSetUp]
        public void ReadMap()
        {
            _path = FindMap();
            _map = new TiledReader().ReadMap(_path);
        }

        [Test]
        public void HasExpectedSize()
        {
            Assert.That((_map.Width, _map.Height), Is.EqualTo((200, 200)));
            Assert.That((_map.TileWidth, _map.TileHeight), Is.EqualTo((48, 48)));
        }

        [Test]
        public void HasExpectedTilesPerLayer()
        {
            var expected = new[]
            {
                ("sol-1", 40000, 3), ("sol-2", 12929, 1), ("sol-3", 4499, 34), ("mur-1", 3019, 0),
                ("mur-2", 992, 12), ("mur-3", 273, 29), ("deco-1", 1781, 23), ("deco-2", 563, 11),
                ("deco-3", 2302, 56), ("toit-1", 7670, 23), ("toit-2", 4256, 969), ("toit-3", 8582, 135),
            };

            (string, int, int)[] actual = _map.TileLayers
                .Select(layer => (
                    layer.Name,
                    layer.EnumerateTiles().Count(),
                    layer.EnumerateTiles().Count(tile => tile.Tile.Flip != TileFlip.None)))
                .ToArray();

            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(actual.Sum(layer => layer.Item2), Is.EqualTo(86866));
            Assert.That(actual.Sum(layer => layer.Item3), Is.EqualTo(1296));
        }

        [Test]
        public void UsesEveryTilesetAndFindsItsImage()
        {
            Assert.That(_map.Tilesets.Count, Is.EqualTo(37));
            Assert.That(AllTiles().Select(tile => tile.TilesetIndex).Distinct().Count(), Is.EqualTo(37));
            Assert.That(_map.Tilesets.Select(tileset => tileset.Tileset.ImagePath), Is.All.Matches<string>(File.Exists));
        }

        [Test]
        public void HasExpectedAnimatedTiles()
        {
            var expected = new Dictionary<string, (int Animations, int Placed)>
            {
                ["A1_Liquids_And_Misc"] = (89, 8911),
                ["A1_Liquids_And_Misc_Red"] = (10, 172),
                ["Decoration_Vegetation"] = (36, 1641),
                ["Fantasy_Chimney"] = (12, 82),
                ["Decoration"] = (14, 70),
                ["Waterfall_Animation"] = (16, 30),
                ["Lamp"] = (1, 18),
                ["Waterwheel"] = (9, 9),
                ["Smith"] = (3, 3),
            };

            Dictionary<string, (int, int)> actual = AllTiles()
                .Where(tile => _map.Tilesets[tile.TilesetIndex].Tileset.Animations.ContainsKey(tile.LocalId))
                .GroupBy(tile => _map.Tilesets[tile.TilesetIndex].Tileset)
                .ToDictionary(
                    group => group.Key.Name,
                    group => (group.Select(tile => tile.LocalId).Distinct().Count(), group.Count()));

            Assert.That(actual, Is.EquivalentTo(expected));
        }

        [Test]
        public void HasExpectedCollisions()
        {
            IReadOnlyList<TiledObject> collisions = _map.GetObjectLayer("collision").Objects;

            Assert.That(collisions.Count, Is.EqualTo(2334));
            Assert.That(collisions.Count(o => o.Shape == TiledShape.Rectangle), Is.EqualTo(1791));
            Assert.That(collisions.Count(o => o.Shape == TiledShape.Ellipse), Is.EqualTo(470));
            Assert.That(collisions.Count(o => o.Shape == TiledShape.Polygon), Is.EqualTo(73));
            Assert.That(collisions.Single(o => o.Id == 1649).Bounds.Width, Is.Zero);
        }

        [Test]
        public void HasExpectedMonsters()
        {
            ObjectLayer layer = _map.GetObjectLayer("mob");

            Assert.That(layer.Visible, Is.False);
            Assert.That(layer.Objects.Count, Is.EqualTo(143));
            Assert.That(layer.Objects.All(o => o.Shape == TiledShape.Point), Is.True);
            Assert.That(
                layer.Objects.GroupBy(o => o.Name).ToDictionary(group => group.Key, group => group.Count()),
                Is.EquivalentTo(new Dictionary<string, int>
                {
                    ["goblin"] = 30, ["ogre"] = 31, ["orc"] = 10, ["lucas"] = 4, ["rabbit"] = 63, ["rabbit-horned"] = 5,
                }));
        }

        [Test]
        public void HasExpectedZonesInOrder()
        {
            ObjectLayer layer = _map.GetObjectLayer("zone");

            Assert.That(layer.Objects.All(o => o.Shape == TiledShape.Polygon), Is.True);
            Assert.That(layer.Objects.Select(o => o.Name), Is.EqualTo(new[]
            {
                "Ville", "Champs", "Forêt Sanglante", "Forêt Interdite", "Port", "Cimetière", "Montagne Ardente",
                "Île", "Village", "Forêt", "Plaine", "Petite Île", "Champs",
            }));
        }

        [Test]
        public void ReadsInLessThanOneSecond()
        {
            // Meilleur de trois essais, pour ne pas dépendre de la charge de la machine.
            long best = Enumerable.Range(0, 3).Min(_ =>
            {
                Stopwatch watch = Stopwatch.StartNew();
                new TiledReader().ReadMap(_path);
                return watch.ElapsedMilliseconds;
            });

            TestContext.WriteLine($"Lecture de la carte : {best} ms");
            Assert.That(best, Is.LessThan(1000));
        }

        private IEnumerable<TileRef> AllTiles() =>
            _map.TileLayers.SelectMany(layer => layer.EnumerateTiles()).Select(placed => placed.Tile);

        private static string FindMap([CallerFilePath] string source = "")
        {
            foreach (string? start in new[] { Path.GetDirectoryName(source), Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? folder = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start);
                    folder != null;
                    folder = folder.Parent)
                {
                    string candidate = Path.Combine(folder.FullName, "assets", "rpg-map.tmx");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            throw new FileNotFoundException("assets/rpg-map.tmx introuvable au-dessus du projet Unity.");
        }
    }
}
