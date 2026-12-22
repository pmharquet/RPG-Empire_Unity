using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Scène éclairée en plein soleil et lecture de l'image du monde. Exige un GPU.</summary>
    public abstract class ShaderRenderingTest
    {
        protected const int Tile = MapPosition.PixelsPerTile;

        protected static readonly MapPosition Focus = new MapPosition(12f, 6f);

        /// <summary>Tuile de sol : bas gauche, haut gauche, bas droite, haut droite.</summary>
        private static readonly Vector3[] TileCorners =
        {
            Vector3.zero, Vector3.forward, Vector3.right, new Vector3(1f, 0f, 1f),
        };

        private readonly List<Object> _created = new List<Object>();
        private WorldCamera _camera = null!;

        protected Light Sun { get; private set; } = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            IEnumerator opening = EmptyScene.Open();
            while (opening.MoveNext())
            {
                yield return opening.Current;
            }

            Sun = Track(new GameObject("Sun")).AddComponent<Light>();
            WorldLighting.Apply(Sun);
            GameObject cameraObject = Track(new GameObject("Camera"));
            var unityCamera = cameraObject.AddComponent<Camera>();
            unityCamera.clearFlags = CameraClearFlags.SolidColor;
            unityCamera.backgroundColor = Color.magenta; // aucun test n'attend cette couleur : un trou se voit
            _camera = cameraObject.AddComponent<WorldCamera>();
            _camera.Follow(Focus);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
        }

        /// <summary>Indice, dans l'image, du pixel situé à cette distance en pixels du point visé.</summary>
        protected static int PixelAt(int right, int up) =>
            (((WorldCamera.ImageHeight / 2) + up) * WorldCamera.ImageWidth) + (WorldCamera.ImageWidth / 2) + right;

        /// <summary>Met ce point au centre de l'image, à la place de Focus.</summary>
        protected void LookAt(MapPosition focus) => _camera.Follow(focus);

        protected Color32[] RenderImage()
        {
            // Rendu demandé : en mode batch, WaitForEndOfFrame n'est jamais rappelé.
            RenderPipeline.SubmitRenderRequest(
                _camera.GetComponent<Camera>(),
                new UniversalRenderPipeline.SingleCameraRequest { destination = _camera.Image });
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _camera.Image;
            Texture2D copy = Track(
                new Texture2D(WorldCamera.ImageWidth, WorldCamera.ImageHeight, TextureFormat.RGBA32, false));
            copy.ReadPixels(new Rect(0, 0, copy.width, copy.height), 0, 0);
            RenderTexture.active = previous;
            Color32[] image = copy.GetPixels32();
            Assert.That(image.Distinct().Count(), Is.GreaterThan(1), "image uniforme : rien n'a été rendu");
            return image;
        }

        /// <summary>Matériau dont la texture aligne une tuile unie par couleur.</summary>
        protected Material NewMaterial(string shader, params Color[] tiles) =>
            NewMaterial(shader, tiles.Length, (x, y) => tiles[x / Tile]);

        protected Material NewMaterial(string shader, int tileCount, System.Func<int, int, Color32> texel)
        {
            Texture2D texture = Track(new Texture2D(Tile * tileCount, Tile, TextureFormat.RGBA32, false));
            texture.SetPixels32(
                Enumerable.Range(0, texture.width * Tile)
                    .Select(i => texel(i % texture.width, i / texture.width))
                    .ToArray());
            texture.Apply();
            Material material = Track(new Material(Shader.Find(shader)));
            material.mainTexture = texture;
            return material;
        }

        /// <summary>
        /// Tuiles de sol toutes posées au point visé, dessinées dans cet ordre, au format de docs/rendu.md.
        /// </summary>
        protected GameObject AddTiles(Material material, params (int Tile, float DepthOffset)[] tiles)
        {
            int[] vertices = Enumerable.Range(0, tiles.Length * 4).ToArray();
            Mesh mesh = Track(new Mesh());
            mesh.SetVertices(vertices.Select(i => TileCorners[i % 4]).ToList());
            mesh.SetNormals(vertices.Select(i => Vector3.up).ToList());
            mesh.SetUVs(0, vertices.Select(i => new Vector4(i % 4 / 2, i % 2, 1f, 0f)).ToList());
            mesh.SetUVs(1, vertices.Select(i => new Vector4(tiles[i / 4].Tile, 0f, 0f, 0f)).ToList());
            mesh.SetUVs(2, vertices.Select(i => new Vector3(0f, 0f, tiles[i / 4].DepthOffset)).ToList());
            mesh.SetTriangles(
                tiles.SelectMany((_, i) => new[] { 0, 1, 2, 2, 1, 3 }.Select(corner => (i * 4) + corner)).ToList(), 0);
            GameObject drawn = AddMesh(mesh, material);
            drawn.transform.position = WorldProjection.ToWorld(Focus, 0f);
            return drawn;
        }

        /// <summary>Quad blanc d'une tuile, debout, centré sur les pieds.</summary>
        protected void AddCharacter(MapPosition feet)
        {
            Mesh mesh = Track(new Mesh());
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f), new Vector3(-0.5f, 1f), new Vector3(0.5f, 0f), new Vector3(0.5f, 1f),
            };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one };
            mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            AddMesh(mesh, NewMaterial("RpgEmpire/Character", Color.white)).transform.position =
                WorldProjection.ToWorld(feet, 0f);
        }

        protected void TurnOffTheSky()
        {
            Sun.intensity = 0f;
            RenderSettings.ambientLight = Color.black;
        }

        protected GameObject AddMesh(Mesh mesh, Material material)
        {
            GameObject drawn = Track(new GameObject("Mesh", typeof(MeshFilter), typeof(MeshRenderer)));
            drawn.GetComponent<MeshFilter>().sharedMesh = mesh;
            drawn.GetComponent<MeshRenderer>().sharedMaterial = material;
            return drawn;
        }

        protected T Track<T>(T created)
            where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
