using System.IO;
using NUnit.Framework;
using RpgEmpire.Editor.Capture;
using RpgEmpire.Runtime.World;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Capture
{
    /// <summary>Rend une vue, donc exige un GPU.</summary>
    public sealed class CaptureSessionTests
    {
        private const string Catalog =
            "{\"version\":1,\"scene\":\"Assets/Scenes/Bootstrap.unity\",\"views\":["
            + "{\"id\":\"a\",\"x\":30,\"row\":43,\"width\":2,\"height\":2,\"lightings\":[\"neutral\"]}]}";

        /// <summary>Ni le magenta des trous et des shaders en erreur, ni le cyan des shaders en cours de compilation.</summary>
        private static readonly Color32 ContentColor = new Color32(255, 255, 0, 255);

        private string _folder = null!;
        private Material? _material;
        private Light? _lamp;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            CaptureSession.Preparing += CreateContent;
        }

        [TearDown]
        public void TearDown()
        {
            CaptureSession.Preparing -= CreateContent;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Object.DestroyImmediate(_material);
            Directory.Delete(_folder, true);
        }

        [Test]
        public void ContentCreatedWhilePreparing_IsRendered_AndItsLampSwitchedOffInNeutral()
        {
            CaptureCatalog catalog = CaptureCatalog.Parse(Catalog);
            using var session = new CaptureSession(catalog);

            Assert.That(session.Capture(catalog.Views[0], _folder), Is.EqualTo(new[] { "a_neutral.png" }));

            var image = new Texture2D(2, 2);
            image.LoadImage(File.ReadAllBytes(Path.Combine(_folder, "a_neutral.png")));
            var center = (Color32)image.GetPixel(image.width / 2, image.height / 2);
            Object.DestroyImmediate(image);
            Assert.That(center, Is.EqualTo(ContentColor));
            Assert.That(_lamp!.enabled, Is.False);
        }

        /// <summary>Un panneau collé à la caméra : le décor chargé par un autre abonné ne peut pas le cacher.</summary>
        private void CreateContent(CaptureView view, string lighting)
        {
            // Créé ici et pas avant : ouvrir la scène détruit les objets en mémoire que rien n'utilise encore.
            _material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            _material.SetColor("_BaseColor", ContentColor);

            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.GetComponent<MeshRenderer>().sharedMaterial = _material;
            panel.transform.rotation = WorldProjection.CameraRotation;
            panel.transform.position =
                WorldProjection.CameraPosition(view.Center) + (WorldProjection.CameraRotation * Vector3.forward);
            panel.transform.localScale = Vector3.one * 10f;

            _lamp = new GameObject("Lamp").AddComponent<Light>();
            _lamp.type = LightType.Point;
        }
    }
}
