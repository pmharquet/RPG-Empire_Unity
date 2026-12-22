using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Une herbe de soin cueillie, son étiquette, un rechargement qui ne la fait pas repousser, puis sa repousse après
    /// 120 s de jeu (OBJ-02, CHOIX-34).
    /// </summary>
    public static class Herbs
    {
        public const string Item = "herbe-soin";

        private const int SpotCount = 12;
        private const float RegrowthSeconds = 120f;

        // Une image pour cueillir, une pour redessiner, autant pour reprendre la partie, et une de marge.
        private const float Tolerance = 5f / Pilot.FramesPerSecond;

        public static IEnumerator Run(Pilot pilot, IHerbWatch herbs)
        {
            yield return Opening.StartNewGame(pilot);
            Pilot.CheckEqual(SpotCount, herbs.Spots.Count, "herbes sur la carte");
            Pilot.Check(herbs.Spots.All(spot => herbs.LooksGrown(spot.Id)), "toutes les herbes sont poussées au départ");
            PlaceView herb = FindNearest(pilot, herbs);

            // Seul le temps passé en jeu compte : un repas, la pause et le menu arrêtent la repousse.
            int regrowing = 0;
            Action count = () =>
            {
                // Au menu, il n'y a pas d'herbe à regarder.
                if (pilot.View.Screen == ScreenKind.Playing && !herbs.LooksGrown(herb.Id))
                {
                    regrowing++;
                }
            };
            pilot.FrameEnded += count;
            yield return Harvest(pilot, herbs, herb);
            yield return PickAgain(pilot, herbs, herb);
            yield return Reload(pilot);
            yield return PickAgain(pilot, herbs, herb);

            // Au Port, loin des monstres.
            yield return pilot.WalkTo("le Port", Opening.Port, 1f);
            yield return pilot.WaitUntil("repousse", () => herbs.LooksGrown(herb.Id), RegrowthSeconds + 5f);
            pilot.FrameEnded -= count;
            float seconds = regrowing / (float)Pilot.FramesPerSecond;
            Pilot.Check(
                Math.Abs(seconds - RegrowthSeconds) <= Tolerance, $"repousse en {RegrowthSeconds} s, pas en {seconds:0.00} s");

            yield return Harvest(pilot, herbs, herb);
            Pilot.CheckEqual(2, pilot.Count(Item), "herbes après deux récoltes au même endroit");
        }

        /// <summary>Plus proche herbe à cueillir.</summary>
        public static PlaceView FindNearest(Pilot pilot, IHerbWatch herbs)
        {
            PlaceView[] grown = herbs.Spots.Where(spot => herbs.LooksGrown(spot.Id)).ToArray();
            Pilot.Check(grown.Length > 0, "il reste une herbe à cueillir");
            return grown.OrderBy(spot => spot.Position.DistanceTo(pilot.View.Player.Position)).First();
        }

        /// <summary>Rejoint l'herbe, la cueille avec F et vérifie ce que le joueur voit.</summary>
        public static IEnumerator Harvest(Pilot pilot, IHerbWatch herbs, PlaceView herb)
        {
            yield return pilot.WalkTo($"l'herbe {herb.Id}", herb.Position, Pilot.InteractionReach);
            yield return pilot.WaitUntil("invite F sur l'herbe", () => herbs.PromptedSpot == herb.Id, 1f);
            int count = pilot.Count(Item);
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitUntil("herbe dans l'inventaire", () => pilot.Count(Item) == count + 1, 1f);
            Pilot.Check(!herbs.LooksGrown(herb.Id), "l'herbe est dessinée cueillie");
            Pilot.CheckEqual(string.Empty, herbs.PromptedSpot, "invite F sur une herbe cueillie");

            // Deux récoltes rapprochées se partagent une étiquette, dont la quantité augmente.
            string name = pilot.View.ItemName(Item);
            Pilot.Check(
                herbs.Labels.Any(label => label.StartsWith("+", StringComparison.Ordinal)
                    && label.EndsWith($" {name}", StringComparison.Ordinal)),
                $"étiquette « +1 {name} », affichées : « {string.Join(" », « ", herbs.Labels)} »");
        }

        private static IEnumerator Reload(Pilot pilot)
        {
            pilot.Note("sauvegarde, puis recharge la partie");
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            yield return pilot.ChooseOption("Sauvegarder");
            yield return pilot.WaitUntil("message de sauvegarde", () => pilot.View.Message.Length > 0, 5f);
            IReadOnlyDictionary<string, string> saved = GameReport.Capture(pilot.View);
            yield return SaveAndLoad.ReturnToMenu(pilot);
            yield return SaveAndLoad.Load(pilot, saved, "écarts après le rechargement");
        }

        private static IEnumerator PickAgain(Pilot pilot, IHerbWatch herbs, PlaceView herb)
        {
            pilot.Note($"insiste sur {herb.Id}");
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.Wait(0.5f);
            Pilot.CheckEqual(1, pilot.Count(Item), "herbes après un second F sur une herbe cueillie");
            Pilot.CheckEqual(ScreenKind.Playing, pilot.View.Screen, "écran après un second F");
            Pilot.Check(!herbs.LooksGrown(herb.Id), "l'herbe reste dessinée cueillie");
        }
    }
}
