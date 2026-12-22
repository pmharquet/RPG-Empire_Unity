using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using UnityEngine;
using UnityEngine.Rendering;
using ReliefGround = RpgEmpire.Runtime.Player.ReliefGround;

namespace RpgEmpire.Runtime.World
{
    /// <summary>Carte du jeu, lue dans les fichiers préparés par l'import.</summary>
    public sealed class ImportedWorldMap : IWorldMap
    {
        private const int SupportedVersion = 1;

        private readonly IReadOnlyList<WorldMesh> _meshes;

        /// <param name="objectsJson">Texte écrit par MapObjectsJson.</param>
        /// <param name="ground">Hauteurs écrites par GroundReliefFile.</param>
        public ImportedWorldMap(string objectsJson, byte[] ground, IReadOnlyList<WorldMesh> meshes)
        {
            _meshes = meshes;
            Ground = new ReliefGround(GroundReliefFile.Read(new MemoryStream(ground, false)));
            JObject objects = Parse(objectsJson);
            Collisions = ReadCollisions(objects);
            Zones = new ZoneMap(objects["zones"]!.Select(zone => new Zone((string)zone["name"]!, ReadPoints(zone))));
            Monsters = objects["monsters"]!.Select(monster => new MonsterSpawn(
                (string)monster["type"]!, new TileVector((float)monster["x"]!, (float)monster["y"]!))).ToArray();
        }

        public CollisionMap Collisions { get; }

        public IGroundHeight Ground { get; }

        public ZoneMap Zones { get; }

        public IReadOnlyList<MonsterSpawn> Monsters { get; }

        /// <summary>Lit la carte en arrière-plan, sans figer l'image. À appeler depuis le fil principal.</summary>
        public static Task<ImportedWorldMap> LoadAsync(WorldMapAsset asset)
        {
            // Unity n'autorise l'accès à ses objets que depuis le fil principal.
            string objects = asset.Objects.text;
            byte[] ground = asset.Ground.bytes;
            IReadOnlyList<WorldMesh> meshes = asset.Meshes;
            return Task.Run(() => new ImportedWorldMap(objects, ground, meshes));
        }

        /// <param name="area">Seuls les blocs qui touchent cette partie sont créés, en entier.</param>
        public void CreateDecor(Transform parent, TileArea? area)
        {
            foreach (WorldMesh source in _meshes)
            {
                if (area is TileArea shown && !Touches(source, shown))
                {
                    continue;
                }

                var part = new GameObject(source.Mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(parent, false);
                part.GetComponent<MeshFilter>().sharedMesh = source.Mesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = source.Material;
                renderer.shadowCastingMode =
                    source.IsShadowCaster ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off;
            }
        }

        private static bool Touches(WorldMesh source, TileArea area)
        {
            const int size = ReliefMeshBuilder.BlockSize;
            return source.X < area.X + area.Width && source.X + size > area.X
                && source.Line < area.Line + area.Height && source.Line + size > area.Line;
        }

        private static JObject Parse(string json)
        {
            JObject root = JObject.Parse(json);
            int? version = (int?)root["version"];
            return version == SupportedVersion
                ? root
                : throw new FormatException($"Objets de la carte : version {version} non prise en charge.");
        }

        private static CollisionMap ReadCollisions(JObject source)
        {
            var builder = new CollisionMapBuilder(new MapCoordinates((int)source["width"]!, (int)source["height"]!));
            foreach (JToken item in source["collisions"]!)
            {
                int id = (int)item["id"]!;
                string shape = (string)item["shape"]!;
                switch (shape)
                {
                    case "rectangle":
                        builder.AddRectangle(id, ReadBounds(item));
                        break;
                    case "ellipse":
                        builder.AddEllipse(id, ReadBounds(item));
                        break;
                    case "polygon":
                        builder.AddPolygon(id, ReadPoints(item));
                        break;
                    default:
                        throw new FormatException($"Collision {id} : forme « {shape} » inconnue.");
                }
            }

            return builder.Build();
        }

        private static TileRect ReadBounds(JToken item) => TileRect.FromBounds(
            (double)item["minX"]!, (double)item["minY"]!, (double)item["maxX"]!, (double)item["maxY"]!);

        private static IEnumerable<TilePoint> ReadPoints(JToken item) =>
            item["points"]!.Select(point => new TilePoint((double)point[0]!, (double)point[1]!));
    }
}
