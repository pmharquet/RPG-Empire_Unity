using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Player;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Une soirée de jeu d'une traite : marcher, tuer, parler, ouvrir l'inventaire, sauvegarder, revenir au menu,
    /// charger, recommencer. Chaque partie doit disparaître en entier au retour au menu.
    /// </summary>
    internal static class FullGame
    {
        private const string Villager = "jean";
        private const string Prey = "rabbit";
        private const string PreySkin = "peau-lapin";
        private const int Sword = 1;

        // Le ramasse-miettes de Unity peut prendre une vieille valeur de la pile pour une référence.
        private const int MaxHeldGames = 2;

        public static IEnumerator Run(Pilot pilot)
        {
            var games = new List<WeakReference>();
            yield return Opening.StartNewGame(pilot, "Premiere");
            Remember(games);
            yield return Play(pilot);
            IReadOnlyDictionary<string, string> saved = GameReport.Capture(pilot.View);
            yield return Save(pilot);
            yield return ReturnToMenu(pilot);
            yield return Load(pilot, saved, games);
            yield return ReturnToMenu(pilot);

            // Tout ce que le jeu ne crée qu'une fois existe maintenant : la suite ne doit plus rien ajouter.
            yield return Opening.StartNewGame(pilot, "Deuxieme");
            Remember(games);
            SceneInventory before = SceneInventory.Take();
            yield return Pause(pilot);
            yield return ReturnToMenu(pilot);
            yield return Load(pilot, saved, games);
            yield return ReturnToMenu(pilot);
            yield return Opening.StartNewGame(pilot, "Troisieme");
            Remember(games);
            Pilot.CheckEqual(string.Empty, SceneInventory.Take().GrowthSince(before), "restes des parties précédentes");
            CheckReleased(games);
        }

        private static IEnumerator Play(Pilot pilot)
        {
            MapPosition start = pilot.View.Player.Position;
            yield return pilot.TalkTo(pilot.Npc(Villager));
            Pilot.Check(pilot.View.Player.Position.DistanceTo(start) > 1f, "le joueur a marché jusqu'au PNJ");
            Pilot.CheckEqual(pilot.Npc(Villager).DisplayName, pilot.View.Speaker, "nom affiché par le dialogue");
            yield return pilot.ReadDialogue();
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);

            int prey = pilot.FindNearest(monster => monster.Type == Prey && pilot.IsAlone(monster));
            Pilot.Check(prey >= 0, "il reste un lapin loin des monstres");
            yield return pilot.Defeat(prey, Sword);
            Pilot.Check(!pilot.View.Monsters[prey].IsAlive, "le lapin est mort, pas le joueur");
            yield return pilot.WaitUntil("peau de lapin ramassée", () => pilot.Count(PreySkin) == 1, 3f);

            yield return pilot.OpenInventory();
            yield return pilot.CloseWith(PhysicalKey.E);
            yield return Pause(pilot);
        }

        private static IEnumerator Pause(Pilot pilot)
        {
            pilot.StopWalking();
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
        }

        private static IEnumerator Save(Pilot pilot)
        {
            yield return pilot.ChooseOption("Sauvegarder");
            yield return pilot.WaitUntil("message de sauvegarde", () => pilot.View.Message.Length > 0);
            Pilot.CheckEqual("Partie sauvegardée !", pilot.View.Message, "message");
        }

        private static IEnumerator ReturnToMenu(Pilot pilot)
        {
            yield return pilot.ChooseOption("Retour au menu");
            yield return pilot.WaitForScreen(ScreenKind.MainMenu);
            yield return pilot.WaitUntil("menu prêt", () => pilot.View.SelectedText.Length > 0);
            Pilot.CheckEqual(0, CountPlayers(), "joueurs dans la scène au menu");
        }

        /// <summary>Charge la partie, la compare à la sauvegarde, puis la met en pause.</summary>
        private static IEnumerator Load(
            Pilot pilot, IReadOnlyDictionary<string, string> saved, List<WeakReference> games)
        {
            yield return pilot.ChooseOption("Charger");
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            Remember(games);
            Pilot.CheckEqual(
                string.Empty, GameReport.Compare(saved, GameReport.Capture(pilot.View)), "écarts après le chargement");
            yield return Pause(pilot);
        }

        private static int CountPlayers() => Object.FindObjectsByType<PlayerActor>(
            UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length;

        // Jamais intégrée à l'appelant : la partie resterait sinon tenue par le parcours lui-même.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Remember(List<WeakReference> games)
        {
            Pilot.CheckEqual(1, CountPlayers(), "joueurs dans la scène en jeu");
            games.Add(new WeakReference(Object.FindAnyObjectByType<PlayerActor>().Simulation));
        }

        /// <summary>Un abonnement oublié ne laisse aucun objet dans la scène, mais tient la partie en mémoire.</summary>
        private static void CheckReleased(List<WeakReference> games)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            int held = games.Count(game => game.IsAlive);
            Pilot.Check(held <= MaxHeldGames, $"{held} parties sur {games.Count} encore tenues, {MaxHeldGames} au plus");
        }
    }
}
