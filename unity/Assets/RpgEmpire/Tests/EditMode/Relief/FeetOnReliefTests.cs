using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>
    /// Sur la vraie carte, la caméra du jeu voit les pieds et la tuile à la position de la carte et à la hauteur
    /// relevée. Une image ne montre pas la hauteur : c'est la distance à la caméra qui la vérifie.
    /// </summary>
    public sealed class FeetOnReliefTests
    {
        private const float Tolerance = 0.01f;
        private const float HalfTile = 0.5f;

        /// <summary>
        /// Pour la tuile seulement : le maillage avance chaque calque de 1/256 de tuile vers la caméra, en y et en z, pour
        /// les trier. Douze calques font 0,066 en distance, bien moins que les 0,7 d'une hauteur fausse d'une demi-tuile.
        /// </summary>
        private const float TileTolerance = 0.08f;

        /// <summary>Position, hauteur du sol, hauteur de la tuile vue ; lues dans le relevé et non calculées.</summary>
        private static readonly object[] Places =
        {
            new object[] { "quai du Port", 172.5f, 50.25f, 0f, 0f },
            new object[] { "mer au bord du quai", 174.5f, 50.25f, -0.25f, -0.25f },
            new object[] { "escalier du château", 182.5f, 63.25f, 3.25f, 3.25f },
            new object[] { "falaise du Port", 189.5f, 69.5f, 1.5f, 1.5f },
            new object[] { "plateau du Port", 189.5f, 70.5f, 2f, 2f },
            new object[] { "sous l'auvent de la forge", 27.5f, 40.5f, 0f, 2.25f },
        };

        private RenderTexture _image = null!;
        private Camera _camera = null!;

        [SetUp]
        public void SetUp()
        {
            _image = new RenderTexture(WorldCamera.ImageWidth, WorldCamera.ImageHeight, 24);
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.targetTexture = _image;
            WorldProjection.Configure(_camera, _image.width, _image.height);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_camera.gameObject);
            Object.DestroyImmediate(_image);
        }

        [TestCaseSource(nameof(Places))]
        public void FeetAndTileAreSeenAtTheirPlaceAndHeight(string name, float x, float line, float ground, float drawn)
        {
            Vector3 feet = Feet(x, line);
            Vector3 tile = SeenTile(x, line);

            Assert.That(Error(feet, x, line, ground), Is.LessThan(Tolerance), $"pieds {feet}");
            Assert.That(Error(tile, x, line, drawn), Is.LessThan(TileTolerance), $"tuile {tile}");
        }

        /// <summary>
        /// Contre-épreuve : une hauteur fausse d'une demi-tuile est vue, que z la compense (distance) ou non (24 pixels).
        /// </summary>
        [TestCaseSource(nameof(Places))]
        public void HeightWrongByHalfATileIsDetected(string name, float x, float line, float ground, float drawn)
        {
            var place = new MapPosition(x, line);
            float height = GameMap.Instance.Ground.HeightAt(x, line);
            foreach (float error in new[] { -HalfTile, HalfTile })
            {
                Vector3 compensated = WorldProjection.ToWorld(place, height + error);
                Vector3 raised = Feet(x, line) + (Vector3.up * error);

                Assert.That(Error(compensated, x, line, ground), Is.GreaterThan(HalfTile), $"hauteur {height + error}");
                Assert.That(Error(raised, x, line, ground), Is.EqualTo(24f).Within(Tolerance));
                Assert.That(Error(SeenTile(x, line) + (Vector3.up * error), x, line, drawn), Is.EqualTo(24f).Within(Tolerance));
            }
        }

        private static Vector3 Feet(float x, float line) =>
            WorldProjection.ToWorld(new MapPosition(x, line), GameMap.Instance.Ground.HeightAt(x, line));

        /// <summary>Point du maillage à cette position, sur la tuile la plus en avant.</summary>
        private static Vector3 SeenTile(float x, float line)
        {
            int column = Mathf.FloorToInt(x);
            int row = Mathf.FloorToInt(line);
            (ReliefMeshPart seen, int start) = GameMap.Instance.Blocks
                .Where(block => column >= block.X && column < block.X + ReliefMeshBuilder.BlockSize
                    && row >= block.Line && row < block.Line + ReliefMeshBuilder.BlockSize)
                .SelectMany(block => block.Parts)
                .SelectMany(part => Enumerable.Range(0, part.Tiles.Count).Select(tile => (part, first: tile * 4)))
                .Where(quad => IsAt(quad.part.Positions[quad.first], column, row))
                .OrderByDescending(quad => quad.part.DepthOffsets[quad.first])
                .First();
            Vector3 Corner(int index) => new Vector3(
                seen.Positions[start + index].X, seen.Positions[start + index].Y, seen.Positions[start + index].Z);

            Vector3 left = Vector3.Lerp(Corner(0), Corner(1), line - row);
            Vector3 right = Vector3.Lerp(Corner(3), Corner(2), line - row);
            return Vector3.Lerp(left, right, x - column);
        }

        private static bool IsAt(Point3 corner, int column, int row) =>
            Math.Abs(corner.X - column) < Tolerance && Math.Abs(corner.Y + corner.Z - row) < Tolerance;

        /// <summary>
        /// Plus grand écart, en pixels ou en tuiles de distance, avec ce que doit voir une caméra à 45° placée à 40
        /// tuiles d'un point voisin. Calculé ici sans WorldProjection.
        /// </summary>
        private float Error(Vector3 world, float x, float line, float height)
        {
            const float right = 1.25f;
            const float up = -0.75f;
            _camera.transform.position = WorldProjection.CameraPosition(new MapPosition(x - right, line - up));
            Vector3 seen = _camera.WorldToScreenPoint(world);
            float distance = 40f + ((up - (2f * height)) / Mathf.Sqrt(2f));
            return Mathf.Max(
                Mathf.Abs(seen.x - (480f + (48f * right))), Mathf.Abs(seen.y - (270f + (48f * up))),
                Mathf.Abs(seen.z - distance));
        }
    }
}
