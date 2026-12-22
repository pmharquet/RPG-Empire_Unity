using System.Collections;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Une partie jouée sans toucher au clavier ni à la souris.</summary>
    public static class GamepadOnly
    {
        private const int SlideCount = 6;
        private const float SlideshowReach = 0.4f;

        public static IEnumerator Run(Pilot pilot)
        {
            pilot.Controls = PilotControls.Gamepad;

            // Manger passe par des touches du clavier.
            pilot.HealBelow = 0;
            yield return Opening.StartNewGame(pilot, name: null);
            yield return RefuseThenAccept(pilot);
            yield return BrowseSlideshow(pilot);
        }

        private static IEnumerator RefuseThenAccept(Pilot pilot)
        {
            PlaceView duke = pilot.Npc("duc-michel");
            yield return pilot.TalkTo(duke);
            yield return pilot.ReadDialogue();
            Pilot.Check(pilot.View.CanAnswer, "le Duc attend une réponse");
            yield return pilot.Tap(pilot.Controls.Refuse);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            Pilot.CheckEqual(QuestStage.Available, pilot.View.Quest(1), "quête 1 refusée");

            yield return pilot.TalkTo(duke);
            yield return pilot.ReadDialogue();
            yield return pilot.Tap(pilot.Controls.Accept);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            Pilot.CheckEqual(QuestStage.Accepted, pilot.View.Quest(1), "quête 1 acceptée");
        }

        private static IEnumerator BrowseSlideshow(Pilot pilot)
        {
            yield return pilot.WalkTo("le diaporama", pilot.View.Slideshow, SlideshowReach);
            yield return pilot.Tap(pilot.Controls.Interact);
            yield return pilot.WaitForScreen(ScreenKind.Slideshow, 2f);
            CheckSlide(pilot, 1);

            yield return pilot.Tap(pilot.Controls.Confirm);
            yield return pilot.Tap(pilot.Controls.Confirm);
            CheckSlide(pilot, 3);
            yield return pilot.Tap(pilot.Controls.PreviousImage);
            CheckSlide(pilot, 2);
            yield return pilot.Tap(pilot.Controls.PreviousImage);
            yield return pilot.Tap(pilot.Controls.PreviousImage);
            CheckSlide(pilot, 1);

            for (int slide = 2; slide <= SlideCount; slide++)
            {
                yield return pilot.Tap(pilot.Controls.Confirm);
                CheckSlide(pilot, slide);
            }

            yield return pilot.Tap(pilot.Controls.Confirm);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
        }

        private static void CheckSlide(Pilot pilot, int slide)
        {
            Pilot.CheckEqual($"{slide} / {SlideCount}", pilot.View.SelectedText, "image du diaporama");
        }
    }
}
