using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Scenes;
using RpgEmpire.Runtime.Audio;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Audio
{
    /// <summary>
    /// La vraie scène. Le limiteur se pose sur l'objet de l'AudioListener : une source sur ce même objet le recevrait à
    /// sa place, et le reste du mélange sortirait sans limite.
    /// </summary>
    public sealed class ListenerSceneTests
    {
        [SetUp]
        public void Open() => EditorSceneManager.OpenScene(BootstrapScene.ScenePath, OpenSceneMode.Single);

        [TearDown]
        public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void LAudioListenerEstSeulEtLoinDesSources()
        {
            AudioListener listener = FindAll<AudioListener>().Single();

            // AudioRoot pose toutes les sources du jeu sur son propre objet.
            Assert.That(FindAll<AudioRoot>().Single().gameObject, Is.Not.SameAs(listener.gameObject));
            Assert.That(FindAll<AudioSource>(), Is.Empty);
        }

        private static T[] FindAll<T>() where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }
}
