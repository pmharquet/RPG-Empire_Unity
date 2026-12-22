using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Tests.PlayMode.Journeys;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.App
{
    public sealed partial class PlayerGestureTests
    {
        private const string Duke = "duc-michel";
        private const int DukeQuest = 1;
        private const string RabbitHunt = "Chasse aux lapins";
        private const int RabbitQuest = 3;
        private const float LoadingSeconds = 120f;

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Mouse_AnswersTheDuke() => PlayWithMouse("gestes-dialogue", AnswerByMouse);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Mouse_AcceptsAndReadsAQuest() => PlayWithMouse("gestes-quetes", AcceptThenReadByMouse);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator DamagedSave_AnnouncesItsBackupThenPlaysIt()
        {
            int saved = 0;
            yield return Play("gestes-secours", pilot => SaveTwice(pilot, health => saved = health));
            File.WriteAllText(Path.Combine(_saves!.Path, SaveRepository.FileName), "{");
            yield return LoadBackup(saved);
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Keyboard_SpareKeysWork() => Play("gestes-clavier", UseSpareKeys);

        private IEnumerator AnswerByMouse(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, name: null);
            yield return StandBeside(pilot, pilot.Npc(Duke).Position);
            yield return ReachTheQuestion(pilot);
            yield return ClickWord("Non");
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            Pilot.CheckEqual(QuestStage.Available, pilot.View.Quest(DukeQuest), "quête du Duc après « Non »");

            yield return ReachTheQuestion(pilot);
            yield return ClickWord("Oui");
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            Pilot.CheckEqual(QuestStage.Accepted, pilot.View.Quest(DukeQuest), "quête du Duc après « Oui »");
            yield return CheckOnlyTheNextClickStrikes(pilot);
        }

        private IEnumerator ReachTheQuestion(Pilot pilot)
        {
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitForScreen(ScreenKind.Dialogue, 2f);
            for (int i = 0; !pilot.View.CanAnswer; i++)
            {
                Pilot.Check(i < MaxTries && pilot.View.Screen == ScreenKind.Dialogue, "les clics mènent à la question");
                yield return _devices.ClickAt(Frame, OutsideWindow);
            }
        }

        private IEnumerator AcceptThenReadByMouse(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, name: null);
            yield return StandBeside(pilot, pilot.View.QuestBoard);
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitForScreen(ScreenKind.QuestBoard, 2f);
            yield return _devices.Click(Row(RabbitHunt));
            CheckDetailIsShown();
            Pilot.CheckEqual(QuestStage.Available, pilot.View.Quest(RabbitQuest), "quête après un clic sur sa ligne");
            yield return _devices.Click(Find("action"));
            Pilot.CheckEqual(QuestStage.Accepted, pilot.View.Quest(RabbitQuest), "quête après « accepter »");
            yield return _devices.ClickAt(Frame, OutsideWindow);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);

            yield return pilot.Tap(PhysicalKey.G);
            yield return pilot.WaitForScreen(ScreenKind.QuestJournal, 2f);
            yield return _devices.Click(Row(RabbitHunt));
            CheckDetailIsShown();
            yield return _devices.Click(Find("close"));
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            yield return CheckOnlyTheNextClickStrikes(pilot);
        }

        private static void CheckDetailIsShown() =>
            Pilot.Check(((Label)Find("description")).text.Length > 0, "le clic montre le détail de la quête");

        /// <summary>La copie de secours est la première des deux.</summary>
        private static IEnumerator SaveTwice(Pilot pilot, Action<int> reportFirst)
        {
            yield return Opening.StartNewGame(pilot, name: null);
            yield return Pause(pilot);
            for (int i = 0; i < 2; i++)
            {
                Game.Session!.Health.TakeDamage(10);
                if (i == 0)
                {
                    reportFirst(Game.Session.Health.Current);
                }

                yield return pilot.ChooseOption("Sauvegarder");
                Pilot.CheckEqual("Partie sauvegardée !", pilot.View.Message, "message");
            }
        }

        /// <summary>Jeu relancé, sans le pilote : il ne connaît pas cet écran.</summary>
        private IEnumerator LoadBackup(int savedHealth)
        {
            LogAssert.ignoreFailingMessages = false;
            SceneManager.LoadScene("Bootstrap", LoadSceneMode.Single);
            yield return null;
            float limit = Time.realtimeSinceStartup + LoadingSeconds;
            while (!Game.IsReady && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.That(Game.IsReady, Is.True, "Jeu pas prêt à temps.");
            for (int i = 0; Game.Flow.Phase == GamePhase.Intro && i < MaxTries; i++)
            {
                yield return _devices.Tap(Key.Escape);
                yield return WaitFrames(12);
            }

            Assert.That(Game.Flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            yield return _devices.Tap(Key.DownArrow);
            yield return _devices.Tap(Key.Enter);
            yield return WaitFrames(12);
            Assert.That(Game.Flow.Phase, Is.EqualTo(GamePhase.MainMenu), "La copie est annoncée avant de jouer.");
            Assert.That(Game.Screens.Current, Is.InstanceOf<LoadFailurePresenter>());
            var notice = (LoadFailurePresenter)Game.Screens.Current!;
            Assert.That(notice.Explanation, Is.EqualTo(LoadFailurePresenter.BackupLoadedText));
            Assert.That(FindRow(LoadFailurePresenter.ContinueLabel), Is.Not.Null, "« Continuer » n'est pas affiché.");

            yield return _devices.Tap(Key.Enter);
            yield return WaitFrames(12);
            Assert.That(Game.Flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(Game.Screens.Current, Is.Null);
            Assert.That(Game.Session!.Health.Current, Is.EqualTo(savedHealth), "PV de la première sauvegarde.");
        }

        private IEnumerator UseSpareKeys(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, name: null);

            // F dès l'apparition : le joueur naît sur le carré du diaporama.
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitForScreen(ScreenKind.Slideshow, 2f);
            yield return pilot.Tap(PhysicalKey.Space);
            Pilot.CheckEqual("2 / 6", pilot.View.SelectedText, "image après Espace");
            yield return pilot.Tap(PhysicalKey.Backspace);
            Pilot.CheckEqual("1 / 6", pilot.View.SelectedText, "image après Retour arrière");
            yield return _devices.Tap(Key.RightArrow);
            Pilot.CheckEqual("2 / 6", pilot.View.SelectedText, "image après la flèche droite");
            yield return pilot.CloseWith(PhysicalKey.F);

            yield return WalkByArrow(pilot, Key.LeftArrow, LookDirection.Left);
            yield return WalkByArrow(pilot, Key.RightArrow, LookDirection.Right);
            yield return WalkByArrow(pilot, Key.UpArrow, LookDirection.Up);
            yield return WalkByArrow(pilot, Key.DownArrow, LookDirection.Down);

            yield return _devices.Tap(Key.PageDown);
            Pilot.CheckEqual(2, pilot.View.Player.WeaponSet, "arme après Page suivante");
            yield return _devices.Tap(Key.PageUp);
            Pilot.CheckEqual(1, pilot.View.Player.WeaponSet, "arme après Page précédente");

            // « Reprendre » est choisi à l'ouverture.
            yield return Pause(pilot);
            yield return _devices.Tap(Key.NumpadEnter);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
        }

        /// <summary>Marche, puis court avec la touche Maj de droite.</summary>
        private IEnumerator WalkByArrow(Pilot pilot, Key arrow, LookDirection direction)
        {
            MapPosition start = pilot.View.Player.Position;
            _devices.Hold(arrow, true);
            yield return pilot.WaitUntil($"un pas avec {arrow}", () => IsAt(PlayerState.Walking), 1f);
            _devices.Hold(Key.RightShift, true);
            yield return pilot.WaitUntil($"une course avec {arrow}", () => IsAt(PlayerState.Running), 1f);
            yield return pilot.WaitUntil(
                "une demi-tuile", () => pilot.View.Player.Position.DistanceTo(start) > 0.5f, 1f);
            _devices.Hold(Key.RightShift, false);
            _devices.Hold(arrow, false);
            yield return pilot.Wait(0.2f);
            Pilot.CheckEqual(direction, pilot.View.Player.Facing, $"orientation après {arrow}");
        }

        private static bool IsAt(PlayerState state) => Game.World!.Player.Simulation.State == state;

        private static IEnumerator WaitFrames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        /// <summary>Clique sur un mot du dialogue ; ses retours à la ligne sont déjà dans le texte.</summary>
        private IEnumerator ClickWord(string word)
        {
            var label = (Label)Find("text");
            string[] lines = Regex.Replace(label.text, "<[^>]*>", string.Empty).Split('\n');
            int line = Array.FindLastIndex(lines, text => text.Contains(word));
            Pilot.Check(line >= 0, $"« {word} » est proposé");
            string start = lines[line].Substring(0, lines[line].LastIndexOf(word, StringComparison.Ordinal));
            float middle = (Measure(label, start).x + Measure(label, start + word).x) / 2f;
            float height = Measure(label, string.Join("\n", lines)).y / lines.Length;
            Rect content = label.contentRect;
            return _devices.ClickAt(label, new Vector2(content.x + middle, content.y + ((line + 0.5f) * height)));
        }

        private static Vector2 Measure(Label label, string text) =>
            label.MeasureTextSize(
                text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
    }
}
