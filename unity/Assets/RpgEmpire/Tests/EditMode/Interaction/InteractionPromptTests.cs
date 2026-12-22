#nullable enable

using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Interaction;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>L'invite avec la vraie découpe de key-f et la vraie police.</summary>
    public sealed class InteractionPromptTests
    {
        private const string ImagePath = "Assets/RpgEmpire/Content/Sprites/Characters/Textures/key-f.png";

        // La lettre est presque blanche (220 à 255), le reste de la touche ne dépasse pas 132.
        private const float LetterBrightness = 0.7f;

        private static readonly MapPosition Somewhere = new MapPosition(52f, 47.5f);

        private TestSprites _sprites = null!;
        private GameObject _view = null!;
        private InteractionPrompt _prompt = null!;

        [SetUp]
        public void SetUp()
        {
            _sprites = new TestSprites();
            _view = new GameObject("Prompt");
            _prompt = _view.AddComponent<InteractionPrompt>();
            _prompt.Initialize(_sprites.Create(WorldSpriteIds.KeyF), TestSprites.LoadPromptFont());
        }

        [TearDown]
        public void TearDown()
        {
            TestSprites.DestroyViews(_view);
            _sprites.Dispose();
        }

        [Test]
        public void F_GardeLImageDuJeuJava()
        {
            _prompt.SetLabel("F");
            _prompt.ShowAt(Somewhere);

            Assert.That(_prompt.GetComponent<MeshRenderer>().enabled, Is.True);
            Assert.That(IsKeyShown(), Is.False);
        }

        [TestCase("A")]
        [TestCase("Croix")]
        [TestCase("Page préc.")]
        public void AutreNom_RecouvreLImageEtTientDansLaTouche(string label)
        {
            _prompt.SetLabel(label);
            Assert.That(IsKeyShown(), Is.False, "cachée jusqu'à ShowAt");
            _prompt.ShowAt(Somewhere);

            Assert.That(IsKeyShown(), Is.True);
            Assert.That(Text().text, Is.EqualTo(label));
            float image = _view.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
            float key = KeyMesh().bounds.size.x;
            Assert.That(key, Is.GreaterThanOrEqualTo(image - 0.001f), "la lettre F dépasserait");
            Assert.That(TextWidth(label), Is.GreaterThan(0f).And.LessThan(key - (image / 3f)), "le nom déborde");

            _prompt.Hide();
            Assert.That(IsKeyShown(), Is.False);
            Assert.That(_prompt.IsShown, Is.False);
        }

        [Test]
        public void RevenirAF_RetireLeNomPrecedent()
        {
            _prompt.SetLabel("A");
            _prompt.ShowAt(Somewhere);
            _prompt.SetLabel("F");
            _prompt.ShowAt(Somewhere);

            Assert.That(IsKeyShown(), Is.False);
        }

        /// <summary>La touche vide est découpée dans l'image : aucun morceau de la lettre ne doit y rester.</summary>
        [Test]
        public void ToucheVide_NeReprendAucunMorceauDeLaLettre()
        {
            _prompt.SetLabel("A");
            Texture2D image = LoadImage();
            try
            {
                Assert.That(Brightest(image, 0, image.width - 1), Is.GreaterThan(LetterBrightness), "l'image a une lettre");

                Vector2[] uvs = KeyMesh().uv;
                Assert.That(uvs, Has.Length.EqualTo(12));
                for (int slice = 0; slice < 3; slice++)
                {
                    float left = uvs[slice * 4].x * image.width;
                    float right = uvs[(slice * 4) + 1].x * image.width;
                    int first = Mathf.FloorToInt(left + 0.01f);
                    int last = Mathf.Max(first, Mathf.CeilToInt(right - 0.01f) - 1);
                    Assert.That(Brightest(image, first, last), Is.LessThan(LetterBrightness), $"colonnes {first} à {last}");
                }
            }
            finally
            {
                Object.DestroyImmediate(image);
            }
        }

        private static Texture2D LoadImage()
        {
            var image = new Texture2D(2, 2);
            Assert.That(image.LoadImage(File.ReadAllBytes(ImagePath)), Is.True, ImagePath);
            return image;
        }

        private static float Brightest(Texture2D image, int firstColumn, int lastColumn) =>
            image.GetPixels(firstColumn, 0, lastColumn - firstColumn + 1, image.height)
                .Max(pixel => pixel.grayscale * pixel.a);

        private static float TextWidth(string label)
        {
            Font font = TestSprites.LoadPromptFont();
            const int size = 14;
            font.RequestCharactersInTexture(label, size);
            int pixels = label.Sum(character => font.GetCharacterInfo(character, out CharacterInfo info, size)
                ? info.advance
                : throw new AssertionException($"« {character} » absent de la police"));
            return (float)pixels / MapPosition.PixelsPerTile;
        }

        private TextMesh Text() => _view.GetComponentInChildren<TextMesh>(true);

        private Mesh KeyMesh() => _view.transform.Find("Key").GetComponent<MeshFilter>().sharedMesh;

        private bool IsKeyShown() => _view.transform.Find("Key").gameObject.activeInHierarchy;
    }
}
