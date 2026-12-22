using System.Collections;
using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Pause, sauvegarde, menu, chargement à l'identique. Couvre BUG-11 et BUG-31.</summary>
    public static class SaveAndLoad
    {
        private const string FirstName = "Sauvegarde";
        private const string SecondName = "Autre";

        public static IEnumerator Run(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, FirstName);

            // Un état où rien n'a sa valeur de départ : nom, position, orientation, PV, set, objets, quêtes.
            yield return GoblinQuest.AcceptFromDuke(pilot);
            int rabbit = pilot.FindNearest(monster => monster.Type == "rabbit" && pilot.IsAlone(monster));
            Pilot.Check(rabbit >= 0, "il reste un lapin loin des monstres");
            yield return pilot.Defeat(rabbit, 2);
            yield return pilot.WaitUntil("peau de lapin ramassée", () => pilot.Count("peau-lapin") == 1, 3f);
            yield return GetHurt(pilot);
            yield return pilot.Face(LookDirection.Left);
            yield return null;

            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            IReadOnlyDictionary<string, string> saved = GameReport.Capture(pilot.View);
            yield return pilot.Wait(1.5f);
            Pilot.CheckEqual(string.Empty, GameReport.Compare(saved, GameReport.Capture(pilot.View)), "écarts pendant la pause");

            yield return pilot.ChooseOption("Sauvegarder");
            yield return pilot.WaitUntil("message de sauvegarde", () => pilot.View.Message.Length > 0, 5f);
            Pilot.CheckEqual("Partie sauvegardée !", pilot.View.Message, "message");
            yield return ReturnToMenu(pilot);
            yield return Load(pilot, saved, "écarts après le chargement");

            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            yield return ReturnToMenu(pilot);

            // BUG-11 : la nouvelle partie est vierge, et n'abîme pas la sauvegarde.
            yield return Opening.StartNewGame(pilot, SecondName);
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            yield return ReturnToMenu(pilot);
            yield return Load(pilot, saved, "écarts après une autre partie");
        }

        /// <summary>Depuis le menu, charge la partie et la compare à ce relevé, pris juste après la sauvegarde.</summary>
        public static IEnumerator Load(Pilot pilot, IReadOnlyDictionary<string, string> saved, string subject)
        {
            yield return pilot.ChooseOption("Charger");
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            Pilot.CheckEqual(string.Empty, GameReport.Compare(saved, GameReport.Capture(pilot.View)), subject);
        }

        /// <summary>Depuis la pause, partie déjà sauvegardée : sinon le jeu demande confirmation.</summary>
        public static IEnumerator ReturnToMenu(Pilot pilot)
        {
            yield return pilot.ChooseOption("Retour au menu");
            yield return pilot.WaitForScreen(ScreenKind.MainMenu);
            yield return pilot.WaitUntil("menu prêt", () => pilot.View.SelectedText.Length > 0);
        }

        private static IEnumerator GetHurt(Pilot pilot)
        {
            int healBelow = pilot.HealBelow;
            pilot.HealBelow = 0;
            int goblin = pilot.FindNearest(monster => monster.Type == "goblin");
            yield return pilot.WalkUntil(
                "un gobelin",
                position => pilot.View.Player.Health < pilot.View.Player.MaxHealth
                    || position.DistanceTo(pilot.View.Monsters[goblin].Center) <= 2f,
                pilot.View.Monsters[goblin].Center);
            yield return pilot.WaitUntil("une blessure", () => pilot.View.Player.Health < pilot.View.Player.MaxHealth, 8f);
            pilot.HealBelow = healBelow;
        }
    }
}
