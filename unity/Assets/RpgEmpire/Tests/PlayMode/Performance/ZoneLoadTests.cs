using System.Collections;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Le jeu à l'endroit le plus chargé de la Plaine et de la Forêt, monstres actifs, à midi et à minuit, et sous les
    /// lampes de la Ville à minuit. Voir « Ce qui est mesuré » dans docs/performances.md.
    /// </summary>
    public sealed class ZoneLoadTests
    {
        private const string Reason = "Mesure à lancer par -testCategory Performance.";
        private const float Noon = 12f;
        private const float Midnight = 0f;

        private PerformanceMeasure _measure = null!;
        private ZoneScenario? _scenario;

        [SetUp]
        public void SetUp() => _measure = new PerformanceMeasure();

        [TearDown]
        public void TearDown()
        {
            _scenario?.Dispose();
            _scenario = null;
            _measure.Dispose();
        }

        [UnityTest]
        [Explicit(Reason)]
        [Category("Performance")]
        [Timeout(PerformanceMeasure.TestMilliseconds)]
        public IEnumerator BusiestPlace_StaysWithinBudget(
            [Values("Plaine", "Forêt")] string zone, [Values(Noon, Midnight)] float hour)
        {
            _scenario = new ZoneScenario(zone, hour);
            string name = zone == "Plaine" ? "plaine" : "foret";
            yield return _measure.Run(
                _scenario,
                _ => _scenario.Run(),
                $"zone-{name}-{(hour == Noon ? "midi" : "minuit")}",
                _scenario.Describe);
            Assert.That(_scenario.IsPlaying, Is.True, "la partie s'est arrêtée pendant la mesure");
            Assert.That(_scenario.ActiveMonsters, Is.Positive, "aucun monstre actif : la mesure ne prouve rien");
        }

        /// <summary>
        /// Vue où le plus de lampes touchent l'image. Son centre est dans un bâtiment et aucun monstre n'agit autour :
        /// la caméra y est posée sans le joueur.
        /// </summary>
        [UnityTest]
        [Explicit(Reason)]
        [Category("Performance")]
        [Timeout(PerformanceMeasure.TestMilliseconds)]
        public IEnumerator MostLampsInTown_StaysWithinBudget() =>
            MeasureNightView(new MapPosition(19.5f, 17.5f), 35, "zone-ville-minuit");

        /// <summary>Vue où les lampes à ombre redessinent le plus d'objets.</summary>
        [UnityTest]
        [Explicit(Reason)]
        [Category("Performance")]
        [Timeout(PerformanceMeasure.TestMilliseconds)]
        public IEnumerator MostLampShadows_StaysWithinBudget() =>
            MeasureNightView(new MapPosition(45.5f, 55.5f), 10, "nuit-ombres-de-lampe");

        /// <param name="view">Centre de l'image, d'après unity/tools/lights/light_cost.py.</param>
        /// <param name="lamps">Lampes dont le halo touche cette image, d'après le même calcul.</param>
        private IEnumerator MeasureNightView(MapPosition view, int lamps, string reportName)
        {
            var scenario = new NightScenario();
            int shown = 0;
            yield return _measure.Run(
                scenario,
                _ => scenario.LookAt(view),
                reportName,
                report =>
                {
                    shown = scenario.Lights.Count(lamp => lamp.GapToView(
                        view.X, view.Row, PerformanceMeasure.ViewWidth, PerformanceMeasure.ViewHeight) <= 0f);
                    report["place"] = view.ToString();
                    report["lampesDansLImage"] = shown.ToString(CultureInfo.InvariantCulture);
                });
            Assert.That(shown, Is.EqualTo(lamps), "les lampes ont changé : rechercher la pire vue avec light_cost.py");
        }
    }
}
