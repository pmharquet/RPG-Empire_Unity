using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>
    /// Les mêmes entrées, jouées dans le vrai jeu Java puis dans le nôtre : trajets, états et coups du joueur. Seuls les
    /// écarts numérotés de unity/tools/comportement/ecarts/joueur.txt sont admis.
    /// </summary>
    public sealed class PlayerTrialTests
    {
        private const int ReportedDifferences = 12;
        private const float TwoPercentTooFast = 1.02f;

        private List<PlayerTrial> _trials = null!;
        private Dictionary<string, (string[] Causes, ActorTrack Track)> _differences = null!;

        [OneTimeSetUp]
        public void ReadTrials()
        {
            _trials = PlayerTrial.ReadAll();
            _differences = PlayerTrial.ReadDifferences(_trials);
        }

        [Test]
        public void EveryTrial_GivesTheJavaTrack_ExceptDeclaredDifferences()
        {
            var replay = new PlayerReplay();
            Assert.That(_trials, Is.Not.Empty);

            List<string> errors = _trials
                .Select(trial => (trial.Name, Difference: Expected(trial).Compare(replay.Play(trial))))
                .Where(result => result.Difference.Length > 0)
                .Select(result => $"{result.Name} : {result.Difference}")
                .ToList();

            Assert.That(
                errors.Count, Is.Zero, $"sur {_trials.Count} :\n" + string.Join("\n", errors.Take(ReportedDifferences)));
        }

        /// <summary>Un écart sans numéro ou périmé cacherait un retour en arrière.</summary>
        [Test]
        public void EveryDeclaredDifference_HasACause_AndChangesATrial()
        {
            Dictionary<string, PlayerTrial> trials = _trials.ToDictionary(trial => trial.Name);

            foreach (KeyValuePair<string, (string[] Causes, ActorTrack Track)> difference in _differences)
            {
                Assert.That(difference.Value.Causes, Is.Not.Empty.And.All.Match("^(BUG|CHOIX)-[0-9]{2}"), difference.Key);
                Assert.That(
                    trials[difference.Key].Java.Compare(difference.Value.Track), Is.Not.Empty, difference.Key);
            }
        }

        /// <summary>La comparaison voit un joueur 2 % trop rapide, en marche comme en course, dans les huit directions.</summary>
        [Test]
        public void ASpeedTwoPercentTooHigh_IsReported()
        {
            var replay = new PlayerReplay();
            List<PlayerTrial> openGround = _trials
                .Where(trial => trial.Name.StartsWith("libre-", StringComparison.Ordinal))
                .ToList();
            Assert.That(openGround.Count, Is.EqualTo(16));

            foreach (PlayerTrial trial in openGround)
            {
                Assert.That(Expected(trial).Compare(replay.Play(trial)), Is.Empty, trial.Name);
                Assert.That(Expected(trial).Compare(replay.Play(trial, TwoPercentTooFast)), Is.Not.Empty, trial.Name);
            }
        }

        private ActorTrack Expected(PlayerTrial trial) =>
            _differences.TryGetValue(trial.Name, out (string[] Causes, ActorTrack Track) difference)
                ? difference.Track
                : trial.Java;
    }
}
