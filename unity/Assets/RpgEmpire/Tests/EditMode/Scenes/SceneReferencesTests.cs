#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Scenes;
using RpgEmpire.Runtime.Animation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RpgEmpire.Tests.EditMode.Scenes
{
    /// <summary>
    /// Ouvre chaque scène du projet : aucun script manquant, aucun champ obligatoire vide, surcharges de prefab
    /// comprises. Même règle que unity/tools/references.py, qui la vérifie sans l'éditeur : un champ sérialisé est
    /// obligatoire sauf s'il est annulable (« Light? _lamp »).
    /// </summary>
    public sealed class SceneReferencesTests
    {
        private static IEnumerable<string> Scenes =>
            AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath);

        [TestCaseSource(nameof(Scenes))]
        public void Scene_SansScriptManquantNiChampVide(string path)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Assert.That(SceneReferences.FindDefects(scene), Is.Empty);
        }

        [Test]
        public void Composant_ChampObligatoireVide()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var item = new GameObject("Sonde");
            item.AddComponent<CharacterSpriteRenderer>();
            Assert.That(SceneReferences.FindDefects(item), Is.EqualTo(new[] { "Sonde/CharacterSpriteRenderer._asset" }));
        }

        [Test]
        public void ChampsVides_SeulsLesObligatoiresSontSignales()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Transform filled = new GameObject("Rempli").transform;
            var probe = new Probe();
            Assert.That(SceneReferences.FindEmptyFields(probe, typeof(Probe)),
                Is.EquivalentTo(new[] { "required", "list (liste vide)", "nested.required" }));

            probe.required = filled;
            probe.nested.required = filled;
            probe.list = new[] { filled, null! };
            Assert.That(SceneReferences.FindEmptyFields(probe, typeof(Probe)), Is.EqualTo(new[] { "list[1]" }));

            probe.list[1] = filled;
            Assert.That(SceneReferences.FindEmptyFields(probe, typeof(Probe)), Is.Empty);
        }

        [Serializable]
        private sealed class Probe
        {
            public Transform required = null!;
            public Transform? optional;
            public Transform[] list = null!;
            public Transform?[] holes = new Transform?[1];
            public Nested nested = new Nested();
        }

        [Serializable]
        private sealed class Nested
        {
            public Transform required = null!;
            public Transform? optional;
        }
    }
}
