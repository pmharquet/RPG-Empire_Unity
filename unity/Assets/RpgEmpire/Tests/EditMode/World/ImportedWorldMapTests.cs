using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Domain.World;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tiled;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.EditMode.World
{
    public sealed class ImportedWorldMapTests
    {
        private const string Objects = "{'version':1,'width':3,'height':2,"
            + "'collisions':[{'id':1,'shape':'rectangle','minX':0,'minY':0,'maxX':1,'maxY':0.5}],"
            + "'monsters':[{'id':2,'type':'orc','x':1.5,'y':0.25}],"
            + "'zones':[{'id':3,'name':'Port','points':[[0,0],[2,0],[2,2],[0,2]]}]}";

        // La ligne du bas est plate, la première case du dessus monte de 1 à 2.
        private static readonly byte[] Ground = Write(new GroundRelief(
            3, 2, Enumerable.Range(0, 6).Select(i => i == 3 ? new TileSurface(1, 2, 2, 1) : default).ToArray(),
            Array.Empty<ReliefConflict>()));

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public void LitLesFichiersPrepares()
        {
            ImportedWorldMap map = Read(Objects, Ground);

            Assert.That(map.Collisions.Shapes.Single().Bounds.MaxL, Is.EqualTo(0.5));
            Assert.That(map.Zones.FindAt(new TilePoint(1, 1))!.Name, Is.EqualTo("Port"));
            Assert.That(map.Monsters.Single().TypeId, Is.EqualTo("orc"));
            Assert.That((map.Monsters.Single().Position.X, map.Monsters.Single().Position.Y),
                Is.EqualTo((1.5f, 0.25f)));

            Assert.That(map.Ground.HeightAt(new MapPosition(0.5f, 0.5f)), Is.Zero);
            Assert.That(map.Ground.HeightAt(new MapPosition(0.5f, 1.5f)), Is.EqualTo(1.5f));
            Assert.That(map.Ground.HeightAt(new MapPosition(2.5f, 1.5f)), Is.Zero);
        }

        [Test]
        public void RefuseUnFormatPerime()
        {
            Assert.That(
                () => Read(Objects.Replace("'version':1", "'version':2"), Ground),
                Throws.InstanceOf<FormatException>().With.Message.Contains("version 2"));
        }

        /// <summary>Passer par les fichiers préparés ne doit rien changer aux obstacles de la vraie carte.</summary>
        [Test]
        public void GardeLesObstaclesEtLesZonesDeTiled()
        {
            CollisionMap collisions = TmxTestMap.Instance.Collisions;
            TiledMap source = new TiledReader().ReadMap(TmxTestMap.FindInRepository("assets/rpg-map.tmx"));
            ImportedWorldMap map = Read(MapObjectsJson.Write(source), Ground);

            // Sans l'ordre : la fusion trie par aire, et l'arrondi des fichiers départage autrement deux aires égales.
            Assert.That(
                map.Collisions.Shapes,
                Is.EquivalentTo(collisions.Shapes).Using<CollisionShape>((a, b) => IsSame(a, b) ? 0 : 1));
            Assert.That(
                map.Zones.Zones.Select(zone => (zone.Name, zone.Outline.Count)),
                Is.EqualTo(source.GetObjectLayer("zone").Objects.Select(zone => (zone.Name, zone.Vertices.Count))));
        }

        /// <summary>
        /// Chaque monstre garde son type et sa place : la répartition par zone vérifiée sur la carte Tiled par
        /// <see cref="RealMapTests"/> est donc aussi celle du jeu (MAP-09).
        /// </summary>
        [Test]
        public void GardeLeTypeEtLaPlaceDesMonstresDeTiled()
        {
            TiledMap source = new TiledReader().ReadMap(TmxTestMap.FindInRepository("assets/rpg-map.tmx"));
            IReadOnlyList<TiledObject> expected = source.GetObjectLayer("mob").Objects;

            IReadOnlyList<MonsterSpawn> monsters = Read(MapObjectsJson.Write(source), Ground).Monsters;

            Assert.That(monsters.Select(monster => monster.TypeId), Is.EqualTo(expected.Select(point => point.Name)));
            Assert.That(
                monsters.Select(monster => monster.Position.X),
                Is.EqualTo(expected.Select(point => point.Bounds.X)).Within(1e-4));
            Assert.That(
                monsters.Select(monster => monster.Position.Y),
                Is.EqualTo(expected.Select(point => point.Bounds.Y)).Within(1e-4));
        }

        [Test]
        public void CreeLesBlocsDeLaPartieDemandee()
        {
            var asset = Create(ScriptableObject.CreateInstance<WorldMapAsset>());
            asset.Fill(new TextAsset(Objects), new TextAsset(Ground), new[]
            {
                Part("sol", 0, 0, false), Part("ombre", 0, 0, true), Part("voisin", 20, 0, false),
                Part("haut", 0, 20, false),
            });
            ImportedWorldMap map = ImportedWorldMap.LoadAsync(asset).GetAwaiter().GetResult();

            Assert.That(Decor(map, new TileArea(5, 5, 15, 15)), Is.EqualTo(new[] { "sol Off", "ombre ShadowsOnly" }));
            Assert.That(Decor(map, new TileArea(19, 19, 2, 1)), Has.Length.EqualTo(3).And.No.Member("haut Off"));
            Assert.That(Decor(map, null), Has.Length.EqualTo(4));
        }

        private static byte[] Write(GroundRelief ground)
        {
            using (var stream = new MemoryStream())
            {
                GroundReliefFile.Write(ground, stream);
                return stream.ToArray();
            }
        }

        private static ImportedWorldMap Read(string objects, byte[] ground) =>
            new ImportedWorldMap(objects, ground, Array.Empty<WorldMesh>());

        private static bool IsSame(CollisionShape a, CollisionShape b) =>
            a.GetType() == b.GetType() && Edges(a).Zip(Edges(b), (x, y) => Math.Abs(x - y)).All(gap => gap <= 1e-5);

        private static double[] Edges(CollisionShape shape) =>
            new[] { shape.Bounds.MinX, shape.Bounds.MinL, shape.Bounds.MaxX, shape.Bounds.MaxL };

        private WorldMesh Part(string name, int x, int line, bool isShadowCaster) =>
            new WorldMesh(x, line, Create(new Mesh { name = name }), null!, isShadowCaster);

        private string[] Decor(ImportedWorldMap map, TileArea? area)
        {
            Transform parent = Create(new GameObject("Decor")).transform;
            map.CreateDecor(parent, area);
            return parent.GetComponentsInChildren<MeshRenderer>()
                .Select(part => $"{part.GetComponent<MeshFilter>().sharedMesh.name} {part.shadowCastingMode}")
                .ToArray();
        }

        private T Create<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }
    }
}
