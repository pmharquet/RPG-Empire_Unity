using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>
    /// Les mêmes gestes, joués dans le vrai jeu Java puis dans le nôtre : menu principal, tableau, journal, dialogues,
    /// inventaire, boutique, pause, sauvegarde et endroits où F agit. Seuls les écarts numérotés de
    /// unity/tools/comportement/ecarts sont admis.
    /// </summary>
    public sealed class MenuGestureTests
    {
        private const int ReportedDifferences = 12;

        private static readonly Dictionary<(string Name, int Step), string[]> NoDifference =
            new Dictionary<(string Name, int Step), string[]>();

        [TestCase("quetes")]
        [TestCase("sac")]
        [TestCase("zones")]
        public void EveryGesture_GivesTheJavaState_ExceptDeclaredDifferences(string subject)
        {
            List<MenuRecording> recordings = MenuRecording.Read(subject);
            Assert.That(recordings, Is.Not.Empty);

            List<string> errors = recordings
                .SelectMany(recording => Play(recording, MenuRecording.ReadDifferences(subject)))
                .ToList();

            Assert.That(errors.Count, Is.Zero, string.Join("\n", errors.Take(ReportedDifferences)));
        }

        /// <summary>Un écart périmé cacherait un retour en arrière.</summary>
        [TestCase("quetes")]
        [TestCase("sac")]
        [TestCase("zones")]
        public void EveryDeclaredDifference_ChangesARecordedGesture(string subject)
        {
            Dictionary<string, MenuRecording> recordings = MenuRecording.Read(subject).ToDictionary(item => item.Name);

            foreach (KeyValuePair<(string Name, int Step), string[]> difference in MenuRecording.ReadDifferences(subject))
            {
                MenuState java = recordings[difference.Key.Name].Steps[difference.Key.Step].Java;
                Assert.That(java.Compare(java.With(difference.Value)), Is.Not.Empty, difference.Key.ToString());
            }
        }

        /// <summary>La comparaison voit un seul geste différent : ici, un prix de revente que rien ne déclare.</summary>
        [Test]
        public void AnUndeclaredDifference_IsReported()
        {
            MenuRecording recording = MenuRecording.Read("sac").Single(item => item.Name == "vente-puis-achat");

            Assert.That(Play(recording, NoDifference), Has.Some.Contains("piece-astrale=125"));
        }

        private static List<string> Play(
            MenuRecording recording, IReadOnlyDictionary<(string Name, int Step), string[]> differences)
        {
            var errors = new List<string>();
            using (var game = new MenuGame(recording.StartingItems, recording.Steps[0].X, recording.Steps[0].Y))
            {
                for (int index = 0; index < recording.Steps.Count; index++)
                {
                    MenuStep step = recording.Steps[index];
                    if (index > 0)
                    {
                        game.Do(step.Gesture, step.X, step.Y);
                    }

                    MenuState expected = differences.TryGetValue((recording.Name, index), out string[]? columns)
                        ? step.Java.With(columns)
                        : step.Java;
                    string difference = expected.Compare(game.State);
                    if (difference.Length > 0)
                    {
                        errors.Add($"{recording.Name}, geste {index} ({step.Gesture}) : {difference}");
                    }
                }

                // BUG-31 : le Java perd le nom saisi.
                Assert.That(game.PlayerName, Is.EqualTo(MenuGame.StartingName).Or.Null, recording.Name);
            }

            return errors;
        }
    }
}
