#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Npc;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.EditMode.UiHud;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>
    /// PNJ créés comme en jeu, avec la bibliothèque importée, puis comparés pixel par pixel à l'image du jeu Java. Lit
    /// le maillage affiché et ne se sert ni du pivot ni du décalage des pieds, qui peuvent se tromper ensemble.
    /// </summary>
    public sealed class NpcImageTests
    {
        // PNJ.render : première case de 48 px de la planche, agrandie deux fois.
        private const int JavaCell = 48;
        private const int JavaScale = 2;
        private const int Margin = 4;

        private readonly List<Texture2D> _images = new List<Texture2D>();
        private GameObject _parent = null!;

        [SetUp]
        public void SetUp()
        {
            var ui = new FakeInteractionUi();
            _parent = new GameObject("World");
            InteractionsRoot.Create(
                _parent.transform,
                InteractionData.LoadNpcs(),
                new DialogueCatalog(InteractionData.LoadDialogues()),
                InteractionData.LoadHerbs(),
                new FakeItemStore(),
                CharacterSpriteImporter.LoadLibrary(),
                TestSprites.LoadShadow(),
                TestSprites.LoadPromptFont(),
                new FlatGround(),
                new FakePlayerInput(),
                () => new MapPosition(0f, 0f),
                ui,
                ui);
        }

        [TearDown]
        public void TearDown()
        {
            TestSprites.DestroyViews(_parent);
            _images.ForEach(Object.DestroyImmediate);
            _images.Clear();
        }

        /// <summary>Coin bas gauche de l'image dans le jeu Java, en pixels de carte (PNJ-01).</summary>
        [TestCase("duc-michel", 8520, 3240)]
        [TestCase("jean-benoit", 1265, 1831)]
        [TestCase("damien", 750, 2550)]
        [TestCase("morgane", 1200, 3145)]
        [TestCase("fostine", 900, 580)]
        [TestCase("pierre", 5300, 4600)]
        [TestCase("marie", 5700, 4250)]
        [TestCase("jean", 8250, 2800)]
        [TestCase("luc", 8400, 2350)]
        [TestCase("paul", 7950, 2600)]
        [TestCase("claude", 5350, 2400)]
        [TestCase("gaspard", 6350, 3000)]
        public void Image_IdentiqueAuJeuJava(string id, int cornerX, int cornerY)
        {
            NpcView view = Find(id);
            NpcDefinition npc = InteractionData.LoadNpcs().Single(candidate => candidate.Id == id);
            Texture2D sheet = Load(Path.Combine(Application.dataPath, "../../assets", npc.Image));
            Texture2D atlas = Load(Path.Combine(
                Application.dataPath, "..", CharacterSpriteImporter.TextureFolder, id + ".png"));

            Mesh mesh = view.GetComponent<MeshFilter>().sharedMesh;
            Vector2[] points = mesh.vertices.Select(vertex => ToMapPixels(view.transform, vertex)).ToArray();
            Vector2[] uvs = mesh.uv;

            int different = 0;
            int size = JavaCell * JavaScale;
            for (int y = -Margin; y < size + Margin; y++)
            {
                for (int x = -Margin; x < size + Margin; x++)
                {
                    bool isInside = x >= 0 && x < size && y >= 0 && y < size;
                    Color32 expected = isInside
                        ? (Color32)sheet.GetPixel(x / JavaScale, sheet.height - JavaCell + (y / JavaScale))
                        : default;
                    var center = new Vector2(cornerX + x + 0.5f, cornerY + y + 0.5f);
                    if (!AreAlike(expected, Sample(points, uvs, atlas, center)))
                    {
                        different++;
                    }
                }
            }

            Assert.That(different, Is.Zero, "pixels différents");
        }

        [Test]
        public void Ombre_LaMemePourTousAuxPieds()
        {
            NpcView[] npcs = _parent.GetComponentsInChildren<NpcView>();
            Assert.That(npcs, Has.Length.EqualTo(12));
            foreach (NpcView npc in npcs)
            {
                Transform shadow = npc.transform.GetChild(0);
                Assert.That(shadow.position, Is.EqualTo(npc.transform.position), npc.name);
                Assert.That(
                    shadow.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(TestSprites.LoadShadow()), npc.name);
            }
        }

        private static Vector2 ToMapPixels(Transform view, Vector3 vertex)
        {
            MapPosition shown = WorldProjection.ToMap(view.TransformPoint(vertex));
            return new Vector2(shown.X, shown.Row) * MapPosition.PixelsPerTile;
        }

        /// <summary>Pixel affiché en ce point de la carte par les deux bandes du sprite, sous les pieds et au-dessus.</summary>
        private static Color32 Sample(Vector2[] points, Vector2[] uvs, Texture2D atlas, Vector2 at)
        {
            for (int low = 0; low <= 2; low += 2)
            {
                int high = low + 3;
                float across = (at.x - points[low].x) / (points[high].x - points[low].x);
                float up = (at.y - points[low].y) / (points[high].y - points[low].y);
                if (across > 0f && across < 1f && up > 0f && up < 1f)
                {
                    float u = Mathf.Lerp(uvs[low].x, uvs[high].x, across);
                    float v = Mathf.Lerp(uvs[low].y, uvs[high].y, up);
                    return atlas.GetPixel((int)(u * atlas.width), (int)(v * atlas.height));
                }
            }

            return default;
        }

        private static bool AreAlike(Color32 expected, Color32 shown) => expected.a < 128
            ? shown.a < 128
            : shown.a >= 128 && expected.r == shown.r && expected.g == shown.g && expected.b == shown.b;

        private NpcView Find(string id) =>
            _parent.GetComponentsInChildren<NpcView>().Single(view => view.name == id);

        private Texture2D Load(string path)
        {
            var image = new Texture2D(2, 2);
            _images.Add(image);
            Assert.That(image.LoadImage(File.ReadAllBytes(path)), Is.True, path);
            return image;
        }

        private sealed class FlatGround : IGroundHeight
        {
            public float HeightAt(MapPosition position) => 1.5f;
        }
    }
}
