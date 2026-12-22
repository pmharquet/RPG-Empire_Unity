using System;
using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.App;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Base de chaque famille de parcours : joue le vrai jeu, du lancement à la fin du parcours. Règles communes dans
    /// <c>docs/parcours.md</c>.
    /// </summary>
    [Category("Parcours")]
    public abstract class JourneyFixture
    {
        // Chargement compris : sur une machine saturée, la scène a déjà mis 274 s à se lire.
        protected const int MaxMilliseconds = 20 * 60 * 1000;
        private const float LoadingSeconds = 120f;

        private VirtualHands? _hands;
        private string? _error;
        private int _vSync;
        private int _frameRate;
        private float _volume;

        /// <summary>
        /// Vrai pour suivre l'horloge réelle, comme en partie : son, vidéo, focus. Sinon le temps avance de 1/60 s par
        /// image, aussi vite que la machine le permet.
        /// </summary>
        protected virtual bool IsRealTime => false;

        [SetUp]
        public void SetUp()
        {
            _error = null;
            _vSync = QualitySettings.vSyncCount;
            _frameRate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = IsRealTime ? Pilot.FramesPerSecond : -1;
            Time.captureDeltaTime = IsRealTime ? 0f : 1f / Pilot.FramesPerSecond;
            Application.logMessageReceived += OnLog;

            // Muet pour qui travaille sur la machine : les sources jouent toujours et gardent leur volume.
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;

            // Une erreur au journal arrête déjà le parcours, avec son constat : Unity ne doit pas le couper avant.
            LogAssert.ignoreFailingMessages = true;
            _hands = new VirtualHands();
        }

        [TearDown]
        public void TearDown()
        {
            _hands?.Dispose();
            Application.logMessageReceived -= OnLog;
            LogAssert.ignoreFailingMessages = false;
            AudioListener.volume = _volume;
            Time.captureDeltaTime = 0f;
            QualitySettings.vSyncCount = _vSync;
            Application.targetFrameRate = _frameRate;
        }

        /// <summary>
        /// Ferme le jeu, réussite ou échec : le test suivant du même lancement trouverait deux menus, et le premier
        /// garderait le clavier.
        /// </summary>
        [UnityTearDown]
        public IEnumerator CloseGame() => EmptyScene.Open();

        /// <param name="name">Nom des constats d'échec, unique parmi les parcours.</param>
        /// <param name="journey">Étapes du parcours.</param>
        protected IEnumerator Play(string name, Func<Pilot, IEnumerator> journey)
        {
            SaveSandbox.Require();
            float start = Time.realtimeSinceStartup;
            SceneManager.LoadScene("Bootstrap", LoadSceneMode.Single);
            yield return null;
            TestContext.WriteLine($"Scène chargée en {Time.realtimeSinceStartup - start:F1} s");
            GameBootstrap game = Object.FindAnyObjectByType<GameBootstrap>();
            Assert.That(game != null, Is.True, "La scène Bootstrap ne contient pas le jeu.");

            // Un jeu resté ouvert disputerait le clavier à celui-ci.
            int games = Object.FindObjectsByType<GameBootstrap>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Assert.That(games, Is.EqualTo(1), "Un autre jeu est encore ouvert.");

            // La carte se lit hors du temps du jeu : seul le temps réel borne cette attente.
            float limit = Time.realtimeSinceStartup + LoadingSeconds;
            while (!game!.IsReady && _error == null && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.That(_error, Is.Null, "Erreur au lancement du jeu.");
            Assert.That(game.IsReady, Is.True, $"Jeu pas prêt après {LoadingSeconds} s.");
            TestContext.WriteLine($"Jeu prêt en {Time.realtimeSinceStartup - start:F1} s");

            var pilot = new Pilot(new GameLink(game), _hands!);
            pilot.FrameEnded += () => pilot.FrameSeconds = Time.deltaTime;
            yield return JourneyRunner.Run(
                pilot, journey(pilot), () => _error, failure => FailureReport.Save(name, failure));
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _error ??= $"{message}\n{stackTrace}";
            }
        }
    }
}
