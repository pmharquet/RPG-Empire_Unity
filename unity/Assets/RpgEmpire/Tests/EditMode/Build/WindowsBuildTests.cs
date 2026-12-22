using System.IO;
using NUnit.Framework;
using RpgEmpire.Editor.Build;
using RpgEmpire.Editor.Map;
using RpgEmpire.Editor.Scenes;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.EditMode.Build
{
    /// <summary>Contrôles d'avant construction, sur de vrais fichiers importés dans un dossier temporaire.</summary>
    public sealed class WindowsBuildTests
    {
        private const string FolderName = "WindowsBuildTests";
        private const string Folder = "Assets/" + FolderName;

        [SetUp]
        public void CreateFolder() => AssetDatabase.CreateFolder("Assets", FolderName);

        [TearDown]
        public void DeleteFolder()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void CompleteContent_IsAccepted()
        {
            Assert.That(() => Prepare(), Throws.Nothing);
        }

        [Test]
        public void ChangedTiledFiles_AreImportedBeforeReturning()
        {
            string path = Write("probe." + TiledProbeImporter.Extension, "");
            try
            {
                // Unity connaît l'empreinte d'une autre carte, comme après un changement fait éditeur fermé.
                AssetDatabase.RegisterCustomDependency(TiledSources.Dependency, new Hash128(1, 2));
                AssetDatabase.ImportAsset(path);
                string before = AssetDatabase.LoadAssetAtPath<TextAsset>(path).text;

                Prepare();

                Assert.That(AssetDatabase.LoadAssetAtPath<TextAsset>(path).text, Is.Not.EqualTo(before));
            }
            finally
            {
                TiledSources.Refresh();
            }
        }

        [Test]
        public void MapThatFailsToImport_IsRefused()
        {
            LogAssert.ignoreFailingMessages = true; // l'erreur d'import est voulue
            string path = Write("broken.worldmap", "{ \"map\": \"assets/absente.tmx\" }");

            AssertRefused(() => Prepare(map: path), path);
        }

        [Test]
        public void MissingMap_IsRefused()
        {
            AssertRefused(() => Prepare(map: Folder + "/absent.worldmap"), "absent.worldmap");
        }

        [Test]
        public void MissingCharacters_AreRefused()
        {
            AssertRefused(() => Prepare(characters: Folder + "/absent.spritelibrary"), "absent.spritelibrary");
        }

        [Test]
        public void SceneWithAnEmptyField_IsRefused()
        {
            string path = Folder + "/incomplete.unity";
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Probe").AddComponent<CharacterSpriteRenderer>();
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);

            AssertRefused(() => Prepare(scene: path), "Probe/CharacterSpriteRenderer._asset");
        }

        private static void Prepare(
            string map = WorldMapImporter.AssetPath,
            string characters = CharacterSpriteImporter.LibraryPath,
            string scene = BootstrapScene.ScenePath) =>
            WindowsBuild.PrepareContent(map, characters, new[] { scene });

        private static void AssertRefused(TestDelegate prepare, string expected) =>
            Assert.That(prepare, Throws.TypeOf<BuildFailedException>().With.Message.Contains(expected));

        private static string Write(string name, string content)
        {
            string path = $"{Folder}/{name}";
            File.WriteAllText(path, content);
            AssetDatabase.ImportAsset(path);
            return path;
        }
    }
}
