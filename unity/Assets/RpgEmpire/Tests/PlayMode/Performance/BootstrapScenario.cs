using System;
using System.Collections;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Une partie neuve, lancée depuis la scène de démarrage : la carte et les personnages n'existent qu'en partie.
    /// Le joueur reste au Port.
    /// </summary>
    internal sealed class BootstrapScenario : IPerformanceScenario
    {
        private const string Scene = "Bootstrap";
        private const float ReadySeconds = 120f;

        private GameBootstrap _game = null!;
        private WorldCamera _camera = null!;

        public float MapWidth => 200f;

        public float MapHeight => 200f;

        /// <summary>Le jeu, connu après <see cref="Load"/>.</summary>
        public GameBootstrap Game => _game;

        /// <summary>Faux si une mort ou un écran a figé le monde : la mesure ne vaudrait plus rien.</summary>
        public bool IsPlaying => _game.Flow.WorldAdvances;

        public IEnumerator Load()
        {
            // Une partie neuve n'écrit rien, mais l'éditeur lirait les réglages du joueur. Un exécutable de test ne
            // reçoit pas d'argument.
            if (Application.isEditor)
            {
                Assert.That(
                    SaveDirectory.Resolve(Environment.GetCommandLineArgs(), Application.persistentDataPath),
                    Is.Not.EqualTo(Application.persistentDataPath),
                    $"Lancer Unity avec {SaveDirectory.Argument} et un dossier de test.");
            }

            // Pas LoadSceneAsync : il a mis 274 s sur une machine saturée.
            SceneManager.LoadScene(Scene, LoadSceneMode.Single);
            yield return null;
            _game = Object.FindAnyObjectByType<GameBootstrap>();
            Assert.That(_game != null, Is.True, $"la scène {Scene} ne contient pas le jeu");
            float limit = Time.realtimeSinceStartup + ReadySeconds;
            while (!_game!.IsReady && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.That(_game.IsReady, Is.True, $"jeu pas prêt après {ReadySeconds} s");
            _game.Flow.FinishIntro();
            yield return null;

            // « Nouvelle partie », puis le nom proposé.
            _game.Screens.Handle(UiAction.Submit);
            yield return null;
            _game.Screens.Handle(UiAction.Submit);
            yield return null;
            Assert.That(_game.World, Is.Not.Null, "la partie n'a pas commencé");
            _camera = Object.FindAnyObjectByType<WorldCamera>();
            Assert.That(_camera != null, Is.True, $"aucune WorldCamera dans la scène {Scene}");
        }

        /// <summary>À rappeler à chaque image : la partie replace la caméra sur le joueur.</summary>
        public void LookAt(MapPosition center) => _camera.Follow(center);
    }
}
