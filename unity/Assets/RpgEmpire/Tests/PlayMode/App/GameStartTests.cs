using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Npc;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// La vraie scène, de l'intro à la marche au Port, puis retour au menu et nouvelle partie. Unity doit être lancé
    /// avec -rpgSaveDir et un dossier de test : sans lui, le jeu écrirait dans les sauvegardes du joueur.
    /// </summary>
    public sealed class GameStartTests : InputTestFixture
    {
        private const float LoadingSeconds = 120f;

        // Le champ du nom prend le focus à l'image qui suit son affichage.
        private const int FocusFrames = 3;
        private const string TypedName = "Wade";

        private static readonly TileArea Port = new TileArea(164, 48, 24, 26);

        private GameBootstrap _game = null!;
        private Keyboard _keyboard = null!;
        private ScreenPhoto? _screen;
        private bool _finished;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            Time.captureDeltaTime = 1f / 60f;
        }

        public override void TearDown()
        {
            if (!_finished && _screen != null)
            {
                _screen.Save("echec-ecran");
                if (_game != null && _game.World != null)
                {
                    ZonePhoto.Take(Port, "echec-port");
                }
            }

            _screen?.Dispose();
            Time.captureDeltaTime = 0f;
            base.TearDown();
        }

        // Après TearDown, qui photographie un échec.
        [UnityTearDown]
        public IEnumerator CloseGame() => EmptyScene.Open();

        // Une erreur au journal fait échouer le test d'office.
        [UnityTest]
        [Timeout(600_000)]
        public IEnumerator NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace()
        {
            Assert.That(
                SaveDirectory.Resolve(Environment.GetCommandLineArgs(), Application.persistentDataPath),
                Is.Not.EqualTo(Application.persistentDataPath),
                "Lancer Unity avec -rpgSaveDir et un dossier de test.");

            // Pas LoadSceneAsync : il a mis 274 s sur une machine saturée.
            var loading = new LoadingTime();
            SceneManager.LoadScene("Bootstrap", LoadSceneMode.Single);
            yield return null;
            loading.Log("scène chargée");
            _game = Object.FindAnyObjectByType<GameBootstrap>();
            _screen = new ScreenPhoto();
            float deadline = Time.realtimeSinceStartup + LoadingSeconds;
            while (!_game.IsReady && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            loading.Log("jeu prêt");
            Assert.That(_game.IsReady, Is.True, "Carte non lue à temps.");
            Assert.That(_game.Flow.Phase, Is.EqualTo(GamePhase.Intro));
            _game.Flow.FinishIntro();
            yield return null;
            yield return null;
            bool menuDrawn = _screen.Save("menu");
            yield return StartNewGame();

            // Images d'abord : un échec plus loin ne les fait pas perdre.
            var ports = new List<ZonePhoto> { ZonePhoto.Take(Port, "partie-port") };
            ScreenPhoto.RenderWorld();
            yield return null;
            yield return null;
            bool gameDrawn = _screen.Save("partie-ecran");
            yield return PhotographAt(19.75f, "partie-port-19h45", ports);
            yield return PhotographAt(24f, "partie-port-minuit", ports);
            Assert.That(menuDrawn, Is.True, "Menu vide.");
            ports.ForEach(port => port.AssertComplete());
            Assert.That(gameDrawn, Is.True, "Écran de la partie vide.");

            CheckContents();
            GameSession first = _game.Session!;
            TileVector origin = first.Position;
            Press(_keyboard.dKey);
            for (int i = 0; i < 120; i++)
            {
                yield return null;
            }

            Release(_keyboard.dKey);
            yield return null;
            Assert.That(first.Position.X, Is.GreaterThan(origin.X + 1f), "Le joueur n'a pas marché vers la droite.");

            yield return ReturnToWindow(first);
            yield return UseDebugMode(first);
            yield return PauseBesideAGoblin(first);
            yield return SaveThenLoad(first);

            // Journal ouvert sous la pause, comme quand on ferme la fenêtre : la partie suivante n'en hérite pas.
            yield return PressOnce(_keyboard.gKey);
            Assert.That(_game.Screens.BlocksGameplay, Is.True, "Journal non ouvert.");
            _game.Flow.Pause();
            yield return null;
            _game.Flow.ReturnToMenu();
            yield return null;
            Assert.That(_game.Session, Is.Null);
            Assert.That(_game.World, Is.Null);
            Assert.That(GameObject.Find("World") == null, Is.True, "Le monde de la partie finie est resté.");

            yield return StartNewGame();
            Assert.That(_game.Session, Is.Not.SameAs(first));
            Assert.That(_game.Session!.Position, Is.EqualTo(origin));
            Assert.That(_game.Screens.Current, Is.Null, "Un écran de la partie précédente est resté ouvert.");
            float time = _game.Session.Clock.TimeOfDay;
            yield return null;
            Assert.That(_game.Session.Clock.TimeOfDay, Is.GreaterThan(time), "La nouvelle partie n'avance pas.");

            // Scène quittée en pleine partie. Couper les entrées du jeu est la dernière étape de la fermeture : si elle
            // a eu lieu, aucune erreur n'a sauté les précédentes. La nouvelle scène, elle, n'a pas encore lu la carte.
            // Les actions qu'Unity crée pour l'interface, elles, restent actives d'une scène à l'autre.
            InputActionAsset input = Resources.FindObjectsOfTypeAll<InputActionAsset>()
                .Single(asset => asset.enabled && asset.FindActionMap("Jeu") != null);
            SceneManager.LoadScene("Bootstrap", LoadSceneMode.Single);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<GameBootstrap>().IsReady, Is.False);
            Assert.That(input.enabled, Is.False, "La fermeture s'est arrêtée en route.");
            _finished = true;
        }

        private void CheckContents()
        {
            int npcs = Object.FindObjectsByType<NpcView>(FindObjectsSortMode.None).Length;
            int monsters = _game.World!.Monsters.Simulation.Actors.Count;
            VisualElement? part = Object.FindAnyObjectByType<GameScreen>().Frame.Q("health-fill");
            bool showsHud = part != null;
            for (; part != null; part = part.parent)
            {
                showsHud &= part.resolvedStyle.display != DisplayStyle.None;
            }

            Assert.That((npcs, monsters, showsHud), Is.EqualTo((12, 143, true)), "PNJ, monstres, HUD visible.");
        }

        /// <summary>
        /// Le Port à cette heure. Une minute de jeu, soit une seconde, passe avant l'image : les lampes s'allument en
        /// fondu.
        /// </summary>
        private IEnumerator PhotographAt(float hour, string name, List<ZonePhoto> photos)
        {
            GameClock clock = _game.Session!.Clock;
            float before = clock.TimeOfDay;
            clock.Restore((hour - (1f / 60f)) / 24f);
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            photos.Add(ZonePhoto.Take(Port, name));
            clock.Restore(before);
        }

        /// <summary>L'image qui compte l'absence ne fait rien avancer, la suivante si.</summary>
        private IEnumerator ReturnToWindow(GameSession session)
        {
            float before = session.Clock.TimeOfDay;
            _game.SendMessage("OnApplicationFocus", true);
            Time.captureDeltaTime = 1f / 3f;
            yield return null;
            Assert.That(session.Clock.TimeOfDay, Is.EqualTo(before));

            Time.captureDeltaTime = 1f / 60f;
            yield return null;
            Assert.That(session.Clock.TimeOfDay, Is.GreaterThan(before));
        }

        /// <summary>F1 montre le mode debug, O blesse le joueur et P le soigne.</summary>
        private IEnumerator UseDebugMode(GameSession session)
        {
            yield return PressOnce(_keyboard.f1Key);
            Assert.That(Object.FindAnyObjectByType<GameScreen>().Frame.Q("debug-labels"), Is.Not.Null);
            _screen!.Save("mode-debug");

            int health = session.Health.Current;
            yield return PressOnce(_keyboard.oKey);
            Assert.That(session.Health.Current, Is.EqualTo(health - 5));
            yield return PressOnce(_keyboard.pKey);
            Assert.That(session.Health.Current, Is.EqualTo(health));

            yield return PressOnce(_keyboard.f1Key);
            Assert.That(Object.FindAnyObjectByType<GameScreen>().Frame.Q("debug-labels"), Is.Null);
        }

        /// <summary>
        /// Un gobelin frappe toutes les deux secondes : une pause plus longue fige l'heure, les places et les PV.
        /// </summary>
        private IEnumerator PauseBesideAGoblin(GameSession session)
        {
            TileVector before = session.Position;
            GameWorld world = _game.World!;
            MonsterActor goblin = world.Monsters.Simulation.Actors.First(actor => actor.Definition.Id == "goblin");
            world.Player.Simulation.Place(goblin.Position);
            yield return WaitForAHit(session);

            yield return PressOnce(_keyboard.escapeKey);
            Assert.That(_game.Flow.Phase, Is.EqualTo(GamePhase.Paused));
            object[] paused = DescribeWorld(session);
            for (int i = 0; i < 150; i++)
            {
                yield return null;
            }

            Assert.That(DescribeWorld(session), Is.EqualTo(paused), "Le monde a avancé pendant la pause.");
            yield return PressOnce(_keyboard.escapeKey);
            Assert.That(_game.Flow.Phase, Is.EqualTo(GamePhase.Playing));
            yield return WaitForAHit(session);
            world.Player.Simulation.Place(before);
            yield return null;
        }

        private static IEnumerator WaitForAHit(GameSession session)
        {
            int health = session.Health.Current;
            for (int i = 0; i < 300 && session.Health.Current == health; i++)
            {
                yield return null;
            }

            Assert.That(session.Health.Current, Is.LessThan(health), "Le gobelin n'a pas frappé.");
        }

        private object[] DescribeWorld(GameSession session) =>
            _game.World!.Monsters.Simulation.Actors
                .Select(actor => (object)(actor.Position, actor.Health, actor.State))
                .Append((session.Clock.TimeOfDay, session.Position, session.Health.Current))
                .ToArray();

        /// <summary>
        /// « Sauvegarder » en pause, puis « Charger la dernière partie » : le joueur reprend sa place dans un monde
        /// neuf, où le monstre tué est revenu, et la barre de vie montre aussitôt les PV sauvegardés (SAV-03). Les
        /// écrans ne servent qu'une action par image.
        /// </summary>
        private IEnumerator SaveThenLoad(GameSession saved)
        {
            TileVector position = saved.Position;
            MonsterSimulation monsters = _game.World!.Monsters.Simulation;
            int count = monsters.Actors.Count;
            monsters.Damage(0, 10_000);
            Assert.That(monsters.Actors[0].IsAlive, Is.False);
            saved.Health.Revive();
            saved.Health.TakeDamage(saved.Health.Max / 3);
            int health = saved.Health.Current;

            _game.Flow.Pause();
            yield return null;
            _game.Screens.Handle(UiAction.Down);
            yield return null;
            _game.Screens.Handle(UiAction.Submit);

            // Guéri après la sauvegarde : une barre restée à la partie d'avant serait pleine.
            saved.Health.Revive();
            yield return null;
            Assert.That(ReadHealthGauge(), Is.EqualTo(1f));
            _game.Flow.ReturnToMenu();
            yield return null;
            _game.Screens.Handle(UiAction.Down);
            yield return null;
            _game.Screens.Handle(UiAction.Submit);
            yield return null;

            Assert.That(_game.Flow.Phase, Is.EqualTo(GamePhase.Playing), "Partie non chargée.");
            Assert.That(_game.Session, Is.Not.SameAs(saved));
            Assert.That(_game.Session!.Position.DistanceTo(position), Is.LessThan(0.01f));
            Assert.That(_game.Session.Health.Current, Is.EqualTo(health));
            Assert.That(ReadHealthGauge(), Is.EqualTo((float)health / _game.Session.Health.Max).Within(0.001f));
            monsters = _game.World!.Monsters.Simulation;
            Assert.That(monsters.Actors.Count, Is.EqualTo(count));
            Assert.That(monsters.Actors.All(monster => monster.IsAlive), Is.True, "Le monstre tué n'est pas revenu.");
        }

        private static float ReadHealthGauge() =>
            Object.FindAnyObjectByType<GameScreen>().Frame.Q("health-fill").style.width.value.value / 100f;

        // Mis en file, l'appui est lu par la prochaine image du jeu ; sinon il serait déjà passé.
        private IEnumerator PressOnce(KeyControl key)
        {
            Press(key, queueEventOnly: true);
            yield return null;
            Release(key, queueEventOnly: true);
            yield return null;
        }

        /// <summary>« Nouvelle partie », puis le nom proposé.</summary>
        private IEnumerator StartNewGame()
        {
            yield return null;
            Assert.That(_game.Flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            _game.Screens.Handle(UiAction.Submit);
            for (int i = 0; i < FocusFrames; i++)
            {
                yield return null;
            }

            yield return TypeName();
            _game.Screens.Handle(UiAction.Submit);
            yield return null;
            Assert.That(_game.Flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(_game.Session, Is.Not.Null);
            Assert.That(_game.Session!.PlayerName, Is.EqualTo(TypedName), "Des lettres du nom se perdent.");
            Assert.That(_game.World, Is.Not.Null);
        }

        // Un clavier virtuel ne donne aucun caractère : ils vont au panneau, qui les passe à l'élément qui a le focus.
        private static IEnumerator TypeName()
        {
            IPanel panel = Object.FindAnyObjectByType<GameScreen>().Frame.panel;
            foreach (char letter in TypedName)
            {
                using (KeyDownEvent typed = KeyDownEvent.GetPooled(letter, KeyCode.None, EventModifiers.None))
                {
                    panel.visualTree.SendEvent(typed);
                }

                yield return null;
            }
        }

        /// <summary>
        /// Durée et temps processeur d'Unity, tous fils compris : peu de calcul pour une longue durée veut dire que le
        /// chargement attendait la machine.
        /// </summary>
        private sealed class LoadingTime
        {
            private readonly Stopwatch _elapsed = Stopwatch.StartNew();
            private readonly TimeSpan _processor = ProcessorTime();

            public void Log(string step) =>
                Debug.Log(
                    $"[chargement] {step} : {_elapsed.Elapsed.TotalSeconds:F1} s, dont " +
                    $"{(ProcessorTime() - _processor).TotalSeconds:F1} s de calcul");

            private static TimeSpan ProcessorTime()
            {
                using Process process = Process.GetCurrentProcess();
                return process.TotalProcessorTime;
            }
        }
    }
}
