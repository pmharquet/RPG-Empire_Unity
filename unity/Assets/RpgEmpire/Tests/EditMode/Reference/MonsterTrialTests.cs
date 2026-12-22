using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>
    /// Les mêmes rencontres, jouées dans le vrai jeu Java puis dans le nôtre : vitesse, repérage, coups, errance et
    /// laisse. Seuls les écarts numérotés de unity/tools/comportement/ecarts/monstres.txt sont admis.
    /// </summary>
    public sealed class MonsterTrialTests
    {
        private const int ReportedDifferences = 12;
        private const float SpeedTolerance = 0.005f;
        private const float TwoPercentTooFast = 1.02f;
        private const float Leash = 500f;

        private List<MonsterTrial> _trials = null!;
        private Dictionary<string, MonsterDifference> _differences = null!;
        private Dictionary<string, MonsterMeasures> _ours = null!;

        [OneTimeSetUp]
        public void PlayTrials()
        {
            var replay = new MonsterReplay();
            _trials = MonsterTrial.ReadAll();
            _differences = MonsterTrial.ReadDifferences();
            _ours = _trials.ToDictionary(trial => trial.Name, replay.Play);
        }

        [Test]
        public void EveryMonster_WalksAtTheJavaSpeed()
        {
            Dictionary<string, float> java = Speeds(trial => trial.Java);
            Dictionary<string, float> ours = Speeds(trial => _ours[trial.Name]);

            Assert.That(java.Count, Is.EqualTo(6));
            foreach (string species in java.Keys)
            {
                Assert.That(ours[species], Is.EqualTo(java[species]).Within(java[species] * SpeedTolerance), species);
            }
        }

        [Test]
        public void ASpeedTwoPercentTooHigh_IsReported()
        {
            var tooFast = new MonsterReplay(TwoPercentTooFast);
            Dictionary<string, float> java = Speeds(trial => trial.Java);
            Dictionary<string, float> ours = Speeds(tooFast.Play);

            foreach (string species in java.Keys)
            {
                Assert.That(
                    ours[species], Is.Not.EqualTo(java[species]).Within(java[species] * SpeedTolerance), species);
            }
        }

        [Test]
        public void EveryMonster_NoticesThePlayerLikeTheJava_ExceptDeclaredDifferences() => Check(
            "reperage",
            trial => _differences.TryGetValue(trial.Name, out MonsterDifference? difference)
                ? difference.Reacts
                : trial.Java.Reacts,
            measures => measures.Reacts,
            (expected, actual) => expected == actual);

        /// <summary>Instants à une image près, dégâts exacts.</summary>
        [Test]
        public void EveryMonster_StrikesLikeTheJava_ExceptDeclaredDifferences() => Check(
            "contact",
            trial => Strikes(_differences.TryGetValue(trial.Name, out MonsterDifference? difference)
                ? difference.Strikes
                : trial.Java.Strikes),
            measures => Strikes(measures.Strikes),
            (expected, actual) => expected.Count == actual.Count && expected.Zip(
                actual, (left, right) => Math.Abs(left.Image - right.Image) <= 1 && left.Damage == right.Damage).All(same => same));

        /// <summary>L'errance commence après la même attente, à une image près.</summary>
        [Test]
        public void EveryMonster_StartsWanderingAtTheJavaImage() => Check(
            "errance",
            trial => trial.Java.FirstMove,
            measures => measures.FirstMove,
            (expected, actual) => Math.Abs(expected - actual) <= 1);

        /// <summary>Le demi-tour se fait au même endroit, à un pas près.</summary>
        [Test]
        public void EveryChase_EndsAtTheJavaLeash()
        {
            List<MonsterTrial> leashed = _trials.Where(trial => trial.Is("laisse") && trial.Java.Farthest >= Leash).ToList();
            Assert.That(leashed, Is.Not.Empty);

            foreach (MonsterTrial trial in leashed)
            {
                float step = trial.Java.LongestStep;
                Assert.That(trial.Java.Farthest, Is.EqualTo(Leash).Within(step), trial.Name);
                Assert.That(_ours[trial.Name].Farthest, Is.EqualTo(Leash).Within(step), trial.Name);
            }
        }

        /// <summary>Un écart sans numéro ou périmé cacherait un retour en arrière.</summary>
        [Test]
        public void EveryDeclaredDifference_HasACause_AndChangesATrial()
        {
            Dictionary<string, MonsterTrial> trials = _trials.ToDictionary(trial => trial.Name);

            foreach (KeyValuePair<string, MonsterDifference> difference in _differences)
            {
                MonsterTrial trial = trials[difference.Key];
                Assert.That(difference.Value.Causes, Is.Not.Empty.And.All.Match("^(BUG|CHOIX)-[0-9]{2}"), trial.Name);
                Assert.That(
                    trial.Is("contact")
                        ? difference.Value.Strikes.SequenceEqual(trial.Java.Strikes)
                        : difference.Value.Reacts == trial.Java.Reacts,
                    Is.False,
                    trial.Name);
            }
        }

        private static List<(int Image, int Damage)> Strikes(IEnumerable<(int Image, int Damage)> strikes) => strikes.ToList();

        /// <summary>Vitesse de chaque espèce, en pixels par image, sur tous les essais où elle a marché.</summary>
        private Dictionary<string, float> Speeds(Func<MonsterTrial, MonsterMeasures> measure) => _trials
            .Where(trial => trial.Is("poursuite") || trial.Is("errance"))
            .GroupBy(trial => trial.Species)
            .ToDictionary(group => group.Key, group => group.Max(trial => measure(trial).LongestStep));

        private void Check<T>(
            string kind, Func<MonsterTrial, T> expect, Func<MonsterMeasures, T> measure, Func<T, T, bool> same)
        {
            List<MonsterTrial> trials = _trials.Where(trial => trial.Is(kind)).ToList();
            Assert.That(trials, Is.Not.Empty);

            List<string> errors = trials
                .Where(trial => !same(expect(trial), measure(_ours[trial.Name])))
                .Select(trial => $"{trial.Name} : attendu {Text(expect(trial))}, obtenu {Text(measure(_ours[trial.Name]))}")
                .ToList();

            Assert.That(
                errors.Count, Is.Zero, $"sur {trials.Count} :\n" + string.Join("\n", errors.Take(ReportedDifferences)));
        }

        private static string Text<T>(T value) =>
            value is IEnumerable<(int Image, int Damage)> strikes ? $"[{string.Join(", ", strikes)}]" : $"{value}";
    }
}
