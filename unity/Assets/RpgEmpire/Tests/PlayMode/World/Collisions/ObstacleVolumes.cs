using System;
using System.Collections.Generic;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>
    /// Volumes physiques des obstacles, pour contrôler <see cref="CollisionMap"/> dans l'éditeur. Le jeu ne les crée pas :
    /// le domaine décide seul des déplacements et des arrêts, et la physique ne donne pas toujours le même au contact.
    /// Un point au sol (x, L), à la hauteur h, s'interroge en (x, h, L), sans le recul de profondeur
    /// que <see cref="WorldProjection"/> applique au visuel.
    /// </summary>
    public sealed class ObstacleVolumes : MonoBehaviour
    {
        /// <summary>Hauteur couverte au-dessus du sol. Une requête doit rester entre 0 et cette valeur.</summary>
        public const float Height = 2f;

        /// <summary>Côté d'un bloc, en tuiles. Un objet par bloc porte tous ses volumes, en coordonnées locales.</summary>
        public const int BlockSize = 25;

        private const double BorderThickness = 1;

        /// <summary>Bien plus que la carte n'a d'obstacles sur un trajet de 40 tuiles.</summary>
        private const int MaxHits = 1024;

        private readonly Dictionary<(int, int), GameObject> _blocks = new Dictionary<(int, int), GameObject>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];

        public static ObstacleVolumes Create(CollisionMap map)
        {
            var root = new GameObject("Obstacles") { layer = PhysicsLayers.Obstacle };

            // Inactif pendant la construction : la physique n'enregistre les volumes qu'une fois, à la fin.
            root.SetActive(false);
            var volumes = root.AddComponent<ObstacleVolumes>();
            foreach (CollisionShape shape in map.Shapes)
            {
                volumes.Add(shape.Extrude(Height));
            }

            foreach (TileRect border in BordersOf(map.Bounds))
            {
                volumes.Add(new RectangleShape(border).Extrude(Height));
            }

            root.SetActive(true);
            return volumes;
        }

        /// <summary>Distance du premier volume rencontré par une boîte droite, nulle s'il la touche dès le départ.</summary>
        public bool TryGetContact(Vector3 center, Vector3 halfExtents, Vector3 direction, float length, out float distance)
        {
            // La variante à tableau est la seule qui signale, à distance nulle, un volume déjà recouvert au départ.
            int count = gameObject.scene.GetPhysicsScene().BoxCast(
                center, halfExtents, direction, _hits, Quaternion.identity, length, 1 << PhysicsLayers.Obstacle,
                QueryTriggerInteraction.Ignore);
            if (count == MaxHits)
            {
                throw new InvalidOperationException("Trop d'obstacles sur le trajet : le plus proche peut manquer.");
            }

            distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                distance = Math.Min(distance, _hits[i].distance);
            }

            return count > 0;
        }

        private static IEnumerable<TileRect> BordersOf(TileRect map)
        {
            double left = map.MinX - BorderThickness;
            double right = map.MaxX + BorderThickness;
            yield return TileRect.FromBounds(left, map.MinL - BorderThickness, right, map.MinL);
            yield return TileRect.FromBounds(left, map.MaxL, right, map.MaxL + BorderThickness);
            yield return TileRect.FromBounds(left, map.MinL, map.MinX, map.MaxL);
            yield return TileRect.FromBounds(map.MaxX, map.MinL, right, map.MaxL);
        }

        private void Add(ExtrudedPrimitive primitive)
        {
            TilePoint center = primitive.Footprint.Center;
            GameObject block = BlockAt(center);
            var middle = new Vector3(
                (float)(center.X - block.transform.localPosition.x),
                (float)(primitive.BaseHeight + (primitive.Height / 2)),
                (float)(center.L - block.transform.localPosition.z));

            switch (primitive.Kind)
            {
                case ExtrudedPrimitiveKind.Box:
                    var box = block.AddComponent<BoxCollider>();
                    box.center = middle;
                    box.size = new Vector3(
                        (float)primitive.Footprint.Width, (float)primitive.Height, (float)primitive.Footprint.Depth);
                    break;

                case ExtrudedPrimitiveKind.Cylinder:
                    // Une capsule rallongée de ses deux calottes est un cylindre exact sur toute la hauteur utile.
                    var capsule = block.AddComponent<CapsuleCollider>();
                    capsule.center = middle;
                    capsule.radius = (float)primitive.Radius;
                    capsule.height = (float)(primitive.Height + (2 * primitive.Radius));
                    break;

                case ExtrudedPrimitiveKind.ConvexPrism:
                    Mesh mesh = CreatePrism(primitive, block.transform.localPosition);
                    _meshes.Add(mesh);
                    var prism = block.AddComponent<MeshCollider>();
                    prism.convex = true;
                    prism.sharedMesh = mesh;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(primitive), primitive.Kind, "Volume inconnu.");
            }
        }

        private GameObject BlockAt(TilePoint point)
        {
            (int Column, int Row) key = ((int)Math.Floor(point.X / BlockSize), (int)Math.Floor(point.L / BlockSize));
            if (!_blocks.TryGetValue(key, out GameObject block))
            {
                block = new GameObject($"Bloc {key.Column},{key.Row}") { layer = PhysicsLayers.Obstacle };
                block.transform.SetParent(transform, false);
                block.transform.localPosition = new Vector3(key.Column * BlockSize, 0f, key.Row * BlockSize);
                _blocks.Add(key, block);
            }

            return block;
        }

        private static Mesh CreatePrism(ExtrudedPrimitive primitive, Vector3 origin)
        {
            IReadOnlyList<TilePoint> outline = primitive.Outline;
            int count = outline.Count;
            var vertices = new Vector3[count * 2];
            var triangles = new List<int>(((count * 2) + ((count - 2) * 2)) * 3);
            for (int i = 0; i < count; i++)
            {
                float x = (float)(outline[i].X - origin.x);
                float z = (float)(outline[i].L - origin.z);
                vertices[i] = new Vector3(x, (float)primitive.BaseHeight, z);
                vertices[count + i] = new Vector3(x, (float)(primitive.BaseHeight + primitive.Height), z);

                int next = (i + 1) % count;
                triangles.AddRange(new[] { i, count + i, count + next, i, count + next, next });
                if (i >= 1 && i < count - 1)
                {
                    triangles.AddRange(new[] { 0, i, i + 1, count, count + i + 1, count + i });
                }
            }

            var mesh = new Mesh { name = "Prisme" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in _meshes)
            {
                Destroy(mesh);
            }
        }
    }
}
