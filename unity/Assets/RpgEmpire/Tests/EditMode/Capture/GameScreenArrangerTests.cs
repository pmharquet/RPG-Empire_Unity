using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Capture;
using RpgEmpire.Editor.Scenes;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Save;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.EditMode.Capture
{
    /// <summary>Le vrai jeu, en mode Play. Unity doit être lancé avec -rpgSaveDir et un dossier de test.</summary>
    public sealed class GameScreenArrangerTests
    {
        private const float LoadingSeconds = 120f;

        [UnityTearDown]
        public IEnumerator Stop()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            if (EditorApplication.isPlaying)
            {
                yield return new ExitPlayMode();
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Screens_AreReachedOneAfterTheOther_InTheSameGame()
        {
            Assert.That(
                SaveDirectory.Resolve(Environment.GetCommandLineArgs(), Application.persistentDataPath),
                Is.Not.EqualTo(Application.persistentDataPath),
                "Lancer Unity avec -rpgSaveDir et un dossier de test.");
            EditorSceneManager.OpenScene(BootstrapScene.ScenePath, OpenSceneMode.Single);
            yield return new EnterPlayMode();

            // Entrer en mode Play recharge les scripts : rien de ce qui précède n'est gardé.
            var evening = new CaptureScreen { Id = "soir", X = 171.5f, Row = 56f, Lighting = "19:45" };
            var inventory = new CaptureScreen { Id = "inventaire", X = 45.5f, Row = 31.75f, Open = "inventory" };
            float limit = Time.realtimeSinceStartup + LoadingSeconds;
            while (!GameScreenArranger.Arrange(evening) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            GameBootstrap game = Object.FindAnyObjectByType<GameBootstrap>();
            object session = game.Session!;
            AssertShown(game, evening, 19.75f);
            Assert.That(game.Screens.Current, Is.Null);
            string lamps = DescribeLamps();
            Assert.That(lamps, Is.Not.Empty, "Aucune lampe allumée au Port le soir.");

            while (!GameScreenArranger.Arrange(inventory) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            AssertShown(game, inventory, 12f);
            Assert.That(game.Screens.Current, Is.Not.Null);
            Assert.That(game.Session, Is.SameAs(session));

            foreach (string id in new[] { "pause", "pause-encore" })
            {
                var pause = new CaptureScreen { Id = id, X = 171.5f, Row = 56f, Open = "pause" };
                while (!GameScreenArranger.Arrange(pause) && Time.realtimeSinceStartup < limit)
                {
                    yield return null;
                }

                AssertShown(game, pause, 12f);
                Assert.That(game.Flow.Phase, Is.EqualTo(GamePhase.Paused), id);
                Assert.That(game.Screens.Current, Is.Not.Null, id);
            }

            while (!GameScreenArranger.Arrange(evening) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            AssertShown(game, evening, 19.75f);
            Assert.That(game.Flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(game.Screens.Current, Is.Null, "Un écran est resté ouvert.");
            Assert.That(DescribeLamps(), Is.EqualTo(lamps), "Les lampes changent d'une prise à l'autre.");
        }

        private static string DescribeLamps() => string.Join("\n",
            Object.FindAnyObjectByType<PointLightPool>().GetComponentsInChildren<Light>()
                .Where(lamp => lamp.enabled)
                .Select(lamp => $"{lamp.transform.position:F3} {lamp.intensity:R} {lamp.shadows}"));

        private static void AssertShown(GameBootstrap game, CaptureScreen screen, float hour)
        {
            Assert.That(game.Session, Is.Not.Null, "Partie non commencée à temps.");
            Assert.That(game.Session!.Position.X, Is.EqualTo(screen.X), screen.Id);
            Assert.That(game.Session.Position.Y, Is.EqualTo(screen.Row), screen.Id);

            // Figé : rien ne dépend du moment de la prise.
            Assert.That(Time.deltaTime, Is.Zero, screen.Id);
            Assert.That(GameScreenArranger.NextStep(Time.timeAsDouble), Is.Zero, $"{screen.Id} : tuiles animées");
            Assert.That(game.Session.Clock.Hour, Is.EqualTo(hour).Within(0.001f), screen.Id);
            foreach (MonsterActor monster in game.World!.Monsters.Simulation.Actors)
            {
                Assert.That(monster.Position, Is.EqualTo(monster.SpawnPosition), $"{screen.Id} : monstre déplacé");
            }

            foreach (CharacterSpriteRenderer sprite in
                Object.FindObjectsByType<CharacterSpriteRenderer>(FindObjectsSortMode.None).Where(s => s.Asset != null))
            {
                Assert.That(sprite.Animator.Elapsed, Is.Zero, $"{screen.Id} : {sprite.name} animé");
            }
        }
    }
}
