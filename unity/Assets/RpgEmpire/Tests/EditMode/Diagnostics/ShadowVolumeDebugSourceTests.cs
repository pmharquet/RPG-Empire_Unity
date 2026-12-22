using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.App.DebugSources;
using RpgEmpire.Runtime.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    /// <summary>Arêtes montrées pour les volumes d'ombre, jusqu'à la lecture d'un maillage importé.</summary>
    public sealed class ShadowVolumeDebugSourceTests
    {
        private static readonly Vector3 Min = new Vector3(2f, 0f, 5f);
        private static readonly Vector3 Size = new Vector3(2f, 3f, 1f);

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _created)
            {
                Object.DestroyImmediate(item);
            }

            _created.Clear();
        }

        [Test]
        public void Box_KeepsItsTwelveEdges_WithoutTheDiagonals()
        {
            (Vector3[] positions, int[] triangles) = Box();

            Assert.That(LengthsOf(SharpEdges.Find(positions, triangles)), Is.EqualTo(BoxLengths()).Within(1e-4f));
        }

        [Test]
        public void FlatFaces_KeepOnlyTheirOutline()
        {
            // Deux carreaux côte à côte, vus des deux côtés : seul le trait commun disparaît, avec les diagonales.
            Vector3[] positions =
            {
                Vector3.zero, Vector3.right, 2f * Vector3.right,
                Vector3.up, Vector3.up + Vector3.right, Vector3.up + (2f * Vector3.right)
            };
            int[] front = { 0, 3, 4, 0, 4, 1, 1, 4, 5, 1, 5, 2 };

            Vector3[] edges = SharpEdges.Find(positions, front.Concat(front.Reverse()).ToArray());

            Assert.That(edges, Has.Length.EqualTo(2 * 6));
            Assert.That(LengthsOf(edges), Is.All.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Source_ShowsOnlyTheShadowVolumes_ReadFromTheGraphicsCard()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Assert.Ignore("Demande une carte graphique : lancer Unity sans -nographics.");
            }

            Transform decor = Track(new GameObject("Decor")).transform;
            Mesh volume = AddPart(decor, ShadowCastingMode.ShadowsOnly);
            AddPart(decor, ShadowCastingMode.Off);
            Assert.That(volume.isReadable, Is.False, "le maillage doit être fermé, comme ceux de l'import");
            var canvas = new DebugCanvas();
            canvas.Begin(new MapArea(0f, 0f, 20f, 15f));

            new ShadowVolumeDebugSource(decor).Draw(canvas);

            DebugVertex[] drawn = canvas.Lines.Vertices.Take(canvas.Lines.Count).ToArray();
            Assert.That(drawn.Select(vertex => vertex.Color), Is.All.EqualTo(DebugPalette.ShadowVolume));
            Vector3[] points = drawn.Select(vertex => vertex.Position).ToArray();
            Assert.That(LengthsOf(points), Is.EqualTo(BoxLengths()).Within(1e-4f));
            Assert.That(points.Min(point => point.x), Is.EqualTo(Min.x).Within(1e-4f));
            Assert.That(points.Max(point => point.y), Is.EqualTo(Min.y + Size.y).Within(1e-4f));
            Assert.That(points.Max(point => point.z), Is.EqualTo(Min.z + Size.z).Within(1e-4f));
        }

        private static float[] BoxLengths() => new[] { 1f, 1f, 1f, 1f, 2f, 2f, 2f, 2f, 3f, 3f, 3f, 3f };

        private static float[] LengthsOf(Vector3[] edges) => Enumerable.Range(0, edges.Length / 2)
            .Select(i => Vector3.Distance(edges[2 * i], edges[(2 * i) + 1]))
            .OrderBy(length => length)
            .ToArray();

        /// <summary>Six faces sans sommet commun, comme les écrit l'import.</summary>
        private static (Vector3[] Positions, int[] Triangles) Box()
        {
            var positions = new List<Vector3>();
            var triangles = new List<int>();
            for (int axis = 0; axis < 3; axis++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int first = positions.Count;
                    foreach ((int a, int b) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) })
                    {
                        Vector3 corner = Vector3.zero;
                        corner[axis] = side;
                        corner[(axis + 1) % 3] = a;
                        corner[(axis + 2) % 3] = b;
                        positions.Add(Min + Vector3.Scale(corner, Size));
                    }

                    triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }
            }

            return (positions.ToArray(), triangles.ToArray());
        }

        private Mesh AddPart(Transform decor, ShadowCastingMode mode)
        {
            (Vector3[] positions, int[] triangles) = Box();
            Mesh mesh = Track(new Mesh());
            mesh.SetVertices(positions);
            mesh.SetNormals(positions);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(markNoLongerReadable: true);

            var part = new GameObject("Block", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(decor, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().shadowCastingMode = mode;
            return mesh;
        }

        private T Track<T>(T item)
            where T : Object
        {
            _created.Add(item);
            return item;
        }
    }
}
