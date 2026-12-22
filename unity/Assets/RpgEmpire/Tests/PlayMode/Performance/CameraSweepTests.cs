using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics.Performance;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Parcourt toute la carte et compare les mesures au budget, voir docs/performances.md. Lancé seulement par
    /// sa catégorie : sur une machine occupée, le verdict n'aurait pas de sens.
    /// </summary>
    public sealed class CameraSweepTests
    {
        private PerformanceMeasure _measure = null!;

        [SetUp]
        public void SetUp() => _measure = new PerformanceMeasure();

        [TearDown]
        public void TearDown() => _measure.Dispose();

        [UnityTest]
        [Explicit("Mesure à lancer par -testCategory Performance.")]
        [Category("Performance")]
        [Timeout(PerformanceMeasure.TestMilliseconds)]
        public IEnumerator CameraSweep_StaysWithinBudget()
        {
            var scenario = new BootstrapScenario();
            var path = new SweepPath(
                scenario.MapWidth, scenario.MapHeight, PerformanceMeasure.ViewWidth, PerformanceMeasure.ViewHeight);
            yield return _measure.Run(scenario, fraction => scenario.LookAt(path.At(fraction)));
            Assert.That(scenario.IsPlaying, Is.True, "la partie s'est arrêtée pendant la mesure");
        }
    }
}
