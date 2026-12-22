using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Bugs majeurs du jeu Java que les autres parcours ne traversent pas.</summary>
    public static class JavaRegressions
    {
        /// <summary>BUG-08 : second coup jusqu'à 0,5 s après le premier, clics en trop ignorés.</summary>
        public static IEnumerator Combo(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            var attacks = new List<string>();
            string last = string.Empty;
            pilot.FrameEnded += () =>
            {
                string attack = pilot.View.Player.AttackId;
                if (attack != last && attack.Length > 0)
                {
                    attacks.Add(attack);
                }

                last = attack;
            };

            pilot.Note("trois clics rapides");
            for (int i = 0; i < 3; i++)
            {
                yield return pilot.Tap(PhysicalKey.MouseLeft);
            }

            yield return pilot.Wait(1f);
            Pilot.CheckEqual(2, attacks.Count, "coups pour trois clics rapides");
            Pilot.Check(attacks[0] != attacks[1], "le second coup est celui du combo");
            yield return pilot.Wait(1.5f);

            pilot.Note("second clic 0,3 s après la fin du premier coup");
            string[] combo = attacks.ToArray();
            attacks.Clear();
            yield return pilot.Tap(PhysicalKey.MouseLeft);
            yield return pilot.WaitUntil("fin du premier coup", () => pilot.View.Player.AttackId.Length == 0, 1f);
            yield return pilot.Wait(0.3f);
            yield return pilot.Tap(PhysicalKey.MouseLeft);
            yield return pilot.Wait(0.5f);
            Pilot.CheckEqual(string.Join(", ", combo), string.Join(", ", attacks), "coups avec un second clic tardif");
        }

        /// <summary>BUG-15 : le tableau vidé de ses quêtes répond toujours.</summary>
        public static IEnumerator EmptyQuestBoard(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return OpenQuestBoard(pilot);
            for (int accepted = 0; ; accepted++)
            {
                yield return pilot.Tap(PhysicalKey.S);
                if (pilot.View.SelectedText.Length == 0)
                {
                    break;
                }

                Pilot.Check(accepted < GameReport.QuestCount, "le tableau se vide");
                yield return pilot.Tap(PhysicalKey.Enter);
            }

            for (int id = 2; id <= GameReport.QuestCount; id++)
            {
                Pilot.CheckEqual(QuestStage.Accepted, pilot.View.Quest(id), $"quête {id}");
            }

            foreach (PhysicalKey key in new[] { PhysicalKey.W, PhysicalKey.S, PhysicalKey.S, PhysicalKey.Enter })
            {
                yield return pilot.Tap(key);
                Pilot.CheckEqual(ScreenKind.QuestBoard, pilot.View.Screen, "écran du tableau vide");
                Pilot.CheckEqual(string.Empty, pilot.View.SelectedText, "sélection du tableau vide");
            }

            yield return pilot.CloseWith(PhysicalKey.F);
        }

        /// <summary>BUG-24 : un écran ouvert coupe les entrées de jeu et fige le monde.</summary>
        public static IEnumerator BlockingScreens(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return pilot.OpenInventory();
            yield return CheckWorldIsFrozen(pilot, ScreenKind.Inventory);
            yield return pilot.CloseWith(PhysicalKey.E);

            yield return pilot.TalkTo(pilot.Npc("jean"));
            yield return CheckWorldIsFrozen(pilot, ScreenKind.Dialogue);
            yield return pilot.ReadDialogue();
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);

            yield return OpenQuestBoard(pilot);
            yield return CheckWorldIsFrozen(pilot, ScreenKind.QuestBoard);
            yield return pilot.CloseWith(PhysicalKey.F);

            yield return pilot.TalkTo(pilot.Npc("jean-benoit"));
            yield return CheckWorldIsFrozen(pilot, ScreenKind.Shop);
            yield return pilot.CloseWith(PhysicalKey.F);
        }

        private static IEnumerator OpenQuestBoard(Pilot pilot)
        {
            yield return pilot.WalkTo("le tableau de quêtes", pilot.View.QuestBoard, Pilot.InteractionReach);
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitForScreen(ScreenKind.QuestBoard, 2f);
        }

        private static IEnumerator CheckWorldIsFrozen(Pilot pilot, ScreenKind screen)
        {
            pilot.Note($"touches de jeu pendant l'écran {screen}");
            string before = DescribeWorld(pilot.View);
            pilot.Hold(PhysicalKey.LeftShift, true);
            foreach (PhysicalKey key in new[]
            {
                PhysicalKey.MouseLeft, PhysicalKey.MouseRight, PhysicalKey.Digit3, PhysicalKey.W, PhysicalKey.S
            })
            {
                pilot.Hold(key, true);
                yield return pilot.Wait(0.3f);
                Pilot.CheckEqual(before, DescribeWorld(pilot.View), $"monde après {key}, écran {screen} ouvert");
                pilot.Hold(key, false);
                yield return null;
            }

            pilot.ReleaseAll();
            Pilot.CheckEqual(screen, pilot.View.Screen, "écran après des touches de jeu");
        }

        private static string DescribeWorld(IGameView view)
        {
            return string.Join(", ", GameReport.Capture(view).Select(entry => $"{entry.Key} {entry.Value}"))
                + $", attaque « {view.Player.AttackId} », monstres "
                + string.Join(" ", view.Monsters.Select(monster => $"{monster.Center}:{monster.Health}"));
        }
    }
}
