using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.Lighting;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    /// <summary>
    /// Aucune lampe ne clignote quand la caméra se déplace, sur les vraies lumières de la carte et avec les réglages de
    /// PointLightPool : tout halo est déjà allumé en entrant dans l'image, et une ombre n'apparaît ni ne disparaît d'un coup.
    /// </summary>
    public sealed class LightTransitionTests
    {
        private const float Night = 1f;
        private const float ViewWidth = 20f;
        private const float ViewHeight = 11.25f;

        [TestCase(60, 1d)]
        [TestCase(20, 1d)]
        [TestCase(60, 9d, Description = "Allure du parcours de mesure, près d'une tuile par image.")]
        public void EnLongeantLesLampadairesRienNeClignote(int framesPerSecond, double timesRunSpeed)
        {
            var lights = MapLights();
            var route = new LampRoute(lights);
            Follow(lights, time => route.At(time * timesRunSpeed), route.Seconds / timesRunSpeed, framesPerSecond);
        }

        [Test]
        public void EnTournantDansLaVilleLaPlusEclaireeRienNeClignote()
        {
            const double Seconds = 60d;
            const double Radius = 14d;
            var turn = LampRoute.RunSpeed / Radius;
            Follow(
                MapLights(),
                time => (19.5f + (float)(Radius * Math.Cos(turn * time)), 18f + (float)(Radius * Math.Sin(turn * time))),
                Seconds,
                60);
        }

        [Test]
        public void ToutesLesLampesDeLImageOntUnePlace()
        {
            var lights = MapLights();
            var budget = new LightBudget(lights, PointLightPool.MaxLights, PointLightPool.MaxShadows, PointLightPool.FadeSeconds);
            for (var row = 0.5f; row < 200f; row += 2f)
            {
                for (var x = 0.5f; x < 200f; x += 2f)
                {
                    budget.Snap(x, row, Night);
                    var held = Held(budget);
                    var missing = Enumerable.Range(0, lights.Count)
                        .Where(i => !held.ContainsKey(i) && Gap(lights[i], (x, row)) <= 0f)
                        .Select(i => lights[i].Id);
                    Assert.That(missing, Is.Empty, $"caméra en ({x} ; {row})");
                }
            }
        }

        [Test]
        public void LeTrajetPasseParTousLesLampadairesALaVitesseDeCourse()
        {
            var lights = MapLights();
            var route = new LampRoute(lights);
            var points = Enumerable.Range(0, (int)(route.Seconds * 60d) + 2).Select(i => route.At(i / 60d)).ToArray();
            foreach (var lamp in lights.Where(light => light.Kind.Name == "lamp"))
            {
                Assert.That(points.Min(point => Distance(point, (lamp.X, lamp.Y))), Is.LessThan(0.06d), lamp.Id);
            }

            for (var i = 1; i < points.Length; i++)
            {
                Assert.That(Distance(points[i - 1], points[i]), Is.LessThan((LampRoute.RunSpeed / 60d) + 0.001d));
            }
        }

        private static void Follow(
            IReadOnlyList<PointLightDefinition> lights, Func<double, (float X, float Row)> path, double seconds, int framesPerSecond)
        {
            var delta = 1f / framesPerSecond;
            var largestStep = (delta / PointLightPool.FadeSeconds) + 0.001f;
            var budget = new LightBudget(lights, PointLightPool.MaxLights, PointLightPool.MaxShadows, PointLightPool.FadeSeconds);
            var start = path(0d);
            budget.Snap(start.X, start.Row, Night);
            var before = Held(budget);
            for (var frame = 1; frame <= seconds * framesPerSecond; frame++)
            {
                var center = path(frame / (double)framesPerSecond);
                budget.Tick(center.X, center.Row, Night, delta);
                var after = Held(budget);
                for (var i = 0; i < lights.Count; i++)
                {
                    var was = before.TryGetValue(i, out var old) ? old : LightSlot.Empty;
                    var now = after.TryGetValue(i, out var current) ? current : LightSlot.Empty;
                    if (Gap(lights[i], center) <= 0f && now.Fade < 1f)
                    {
                        Assert.Fail($"{lights[i].Id} à {now.Fade:P0} dans l'image, caméra en ({center.X:0.0} ; {center.Row:0.0})");
                    }

                    if (Math.Abs(now.Shadow - was.Shadow) >= largestStep)
                    {
                        Assert.Fail($"ombre de {lights[i].Id} : {was.Shadow:0.00} puis {now.Shadow:0.00}");
                    }
                }

                Assert.That(after.Values.Count(slot => slot.Shadow > 0f), Is.LessThanOrEqualTo(PointLightPool.MaxShadows));
                before = after;
            }
        }

        private static float Gap(PointLightDefinition light, (float X, float Row) center) =>
            light.GapToView(center.X, center.Row, ViewWidth, ViewHeight);

        private static Dictionary<int, LightSlot> Held(LightBudget budget) =>
            Enumerable.Range(0, budget.SlotCount).Select(budget.GetSlot).Where(slot => !slot.IsEmpty)
                .ToDictionary(slot => slot.LightIndex);

        private static double Distance((float X, float Row) a, (float X, float Row) b) =>
            Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Row - b.Row) * (a.Row - b.Row)));

        private static IReadOnlyList<PointLightDefinition> MapLights([CallerFilePath] string source = "") =>
            LightCatalogParser.Parse(File.ReadAllText(
                Path.Combine(Path.GetDirectoryName(source), "..", "..", "..", "Data", "lights.json")));
    }
}
