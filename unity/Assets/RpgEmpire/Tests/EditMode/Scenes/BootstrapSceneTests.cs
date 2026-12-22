using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Scenes;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RpgEmpire.Tests.EditMode.Scenes
{
    /// <summary>Remplit la vraie scène en mémoire, sans jamais l'enregistrer.</summary>
    public sealed class BootstrapSceneTests
    {
        private Scene _scene;

        [SetUp]
        public void Open() => _scene = EditorSceneManager.OpenScene(BootstrapScene.ScenePath, OpenSceneMode.Single);

        [TearDown]
        public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void Remplissage_CompletEtSansDoublonAuSecondPassage()
        {
            Assert.That(BootstrapScene.Fill(_scene), Is.Empty);
            int count = CountComponents();

            Assert.That(BootstrapScene.Fill(_scene), Is.Empty);
            Assert.That(CountComponents(), Is.EqualTo(count));
        }

        [Test]
        public void Remplissage_SignaleUnObjetAbsent()
        {
            Object.DestroyImmediate(_scene.GetRootGameObjects().Single(root => root.name == "Sun"));

            Assert.That(BootstrapScene.Fill(_scene), Has.Some.StartsWith("objet « Sun » absent"));
        }

        private int CountComponents() =>
            _scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Component>(true).Length);
    }
}
