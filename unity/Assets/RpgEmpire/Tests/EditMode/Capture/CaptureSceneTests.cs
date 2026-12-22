using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Editor.Capture;
using RpgEmpire.Editor.Scenes;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.EditMode.Capture
{
    /// <summary>Vraie carte et vraie scène, remplie en mémoire et jamais enregistrée.</summary>
    public sealed class CaptureSceneTests
    {
        // La vue « nuit-lampadaire » : le jour, aucune lampe ne l'éclaire. Les feux et la lave restent allumés hors de
        // l'image.
        private static readonly CaptureView View = new CaptureView { Id = "lampadaire", X = 44f, Row = 33f };

        [TearDown]
        public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void Lamps_FollowTheHourOfEachCall_AndDecorIsCreatedOnce()
        {
            Scene scene = EditorSceneManager.OpenScene(BootstrapScene.ScenePath, OpenSceneMode.Single);
            Assert.That(BootstrapScene.Fill(scene), Is.Empty);

            CaptureScene.Prepare(View, CaptureCatalog.Night);
            int renderers = CountDecorRenderers();
            Assert.That(renderers, Is.GreaterThan(0));
            Assert.That(CaptureSession.Ground, Is.Not.Null);
            Assert.That(CountLitNightLamps(), Is.GreaterThan(0));

            CaptureScene.Prepare(View, CaptureCatalog.Day);
            Assert.That(CountLitNightLamps(), Is.Zero);
            Assert.That(CountDecorRenderers(), Is.EqualTo(renderers));
        }

        [Test]
        public void SceneWithoutSunOrLamps_StillGivesTheNeutralImage()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CaptureScene.Prepare(View, CaptureCatalog.Neutral);
            Assert.That(CountDecorRenderers(), Is.GreaterThan(0));
            Assert.That(
                () => CaptureScene.Prepare(View, CaptureCatalog.Night),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains(nameof(SunController)));
        }

        private static int CountDecorRenderers() =>
            Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.transform.parent != null);

        // Les feux et la lave brûlent aussi le jour : la réserve les tient allumés, même loin de l'image.
        private static int CountLitNightLamps()
        {
            var pool = Object.FindAnyObjectByType<PointLightPool>();
            return Enumerable.Range(0, PointLightPool.MaxLights).Count(index =>
                pool.TryGetLamp(index, out PointLightDefinition? source, out _, out Light? lamp)
                && lamp.enabled
                && source.Kind.Activation == LightActivation.Night);
        }
    }
}
