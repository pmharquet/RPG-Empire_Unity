using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>
    /// Départ commun des tests qui lisent une image : un soleil laissé par un autre test s'ajouterait à celui du test et
    /// fausserait la mesure. Fin commune des tests qui ouvrent la scène du jeu : son menu garderait le clavier.
    /// </summary>
    public static class EmptyScene
    {
        // PlaymodeTestsController.kPlaymodeTestControllerName, interne à Unity Test Framework.
        private const string TestRunner = "Code-based tests runner";

        /// <summary>
        /// Ouvre une scène vide et ferme toutes les autres. À parcourir depuis un UnitySetUp, avant de régler la
        /// lumière, car l'ambiance appartient à la scène active, ou depuis un UnityTearDown, pour fermer le jeu.
        /// </summary>
        public static IEnumerator Open()
        {
            // Le lanceur de tests vit dans une des scènes à fermer. Détruit avec elle, il figerait la suite sans erreur
            // ni limite de temps.
            GameObject runner = GameObject.Find(TestRunner);
            Assert.That(runner, Is.Not.Null, "lanceur de tests introuvable : fermer sa scène figerait la suite");
            Object.DontDestroyOnLoad(runner);

            Scene empty = SceneManager.CreateScene($"Rendu {Guid.NewGuid()}");
            SceneManager.SetActiveScene(empty);
            Scene[] others = Enumerable.Range(0, SceneManager.sceneCount)
                .Select(SceneManager.GetSceneAt)
                .Where(scene => scene != empty && scene.isLoaded)
                .ToArray();
            foreach (Scene other in others)
            {
                yield return SceneManager.UnloadSceneAsync(other);
            }
        }
    }
}
