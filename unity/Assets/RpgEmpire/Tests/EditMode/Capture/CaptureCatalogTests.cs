using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Editor.Capture;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Capture
{
    public sealed class CaptureCatalogTests
    {
        private const string OpenView = "{\"id\":\"a\",\"x\":30,\"row\":43,\"lightings\":[\"neutral\"]";
        private const string ValidView = OpenView + "}";
        private const string Point =
            "{\"id\":\"p\",\"lighting\":\"19:45\",\"x\":31,\"row\":43,\"color\":[99.5,108,124],"
            + "\"tolerance\":0.08,\"reason\":\"lune\"}";

        [Test]
        public void ProjectCatalog_IsValid_AndCoversEveryZone()
        {
            CaptureCatalog catalog = CaptureCatalog.Parse(File.ReadAllText(CatalogPath()));

            CaptureView[] zones =
                catalog.Views.Where(view => view.Id.StartsWith("zone-", StringComparison.Ordinal)).ToArray();
            Assert.That(zones, Has.Length.EqualTo(12));
            Assert.That(zones.SelectMany(view => view.Lightings).Distinct(),
                Is.EqualTo(new[] { "neutral", "day", "19:45", "night", "06:00" }));
            Assert.That(zones.All(view => view.Lightings.Count == 5), Is.True);
            Assert.That(catalog.Screens, Is.Not.Empty);
            Assert.That(catalog.Views.Count(view => view.Witnesses.Any(w => w.MeasureShadow)), Is.EqualTo(1));
            Assert.That((float)catalog.Criteria["shadowRatio"]!, Is.EqualTo(WorldLighting.Ambient));
        }

        [Test]
        public void MapViews_CoverEveryTileOnce()
        {
            var seen = new int[200, 200];
            CaptureCatalog catalog = CaptureCatalog.Parse(File.ReadAllText(CatalogPath()));
            foreach (CaptureView view in catalog.Views.Where(v => v.Id.StartsWith("carte-", StringComparison.Ordinal)))
            {
                Assert.That(view.Lightings, Is.EqualTo(new[] { CaptureCatalog.Neutral }), view.Id);
                Assert.That(view.Characters, Is.False, view.Id);
                for (float row = view.Row - (view.Height / 2f); row < view.Row + (view.Height / 2f); row++)
                {
                    for (float x = view.X - (view.Width / 2f); x < view.X + (view.Width / 2f); x++)
                    {
                        seen[(int)x, (int)row]++;
                    }
                }
            }

            Assert.That(seen.Cast<int>(), Is.All.EqualTo(1));
        }

        [Test]
        public void Skies_AreThoseOfTheDayNightCurve()
        {
            var curve = new DayNightCurve(WorldLighting.Ambient);
            CaptureCatalog catalog = CaptureCatalog.Parse(File.ReadAllText(CatalogPath()));

            foreach ((string lighting, CaptureSky sky) in catalog.Skies.Select(pair => (pair.Key, pair.Value)))
            {
                CaptureCatalog.TryGetHour(lighting, out float hour);
                SkyLighting expected = curve.Evaluate(hour / 24f);
                LightColor lit = expected.SurfaceLight;
                Assert.That(sky.Lit, Is.EqualTo(new[] { lit.R, lit.G, lit.B }).Within(0.0002f), lighting);
                LightColor shade = expected.Ambient;
                Assert.That(sky.Shade, Is.EqualTo(new[] { shade.R, shade.G, shade.B }).Within(0.0002f), lighting);
            }
        }

        [Test]
        public void FirstView_IsTheValidationAreaOfTheHarbor()
        {
            CaptureView view = CaptureCatalog.Parse(File.ReadAllText(CatalogPath())).Views[0];

            Assert.That(view.X - (view.Width / 2f), Is.EqualTo(164f));
            Assert.That(view.Row - (view.Height / 2f), Is.EqualTo(48f));
            Assert.That((view.PixelWidth, view.PixelHeight), Is.EqualTo((24 * 48, 26 * 48)));
            Assert.That(view.Lightings, Is.EqualTo(new[] { CaptureCatalog.Neutral, CaptureCatalog.Day }));
        }

        [Test]
        public void View_DefaultsToGameScreen_AndHumanSizedWitness()
        {
            CaptureView view = Parse(
                OpenView + ",\"witnesses\":[{\"id\":\"w\",\"x\":30,\"row\":43}]}")
                .Views[0];

            Assert.That((view.PixelWidth, view.PixelHeight), Is.EqualTo((960, 540)));
            Assert.That(view.Witnesses[0].Width, Is.EqualTo(1f));
            Assert.That(view.Witnesses[0].Height, Is.EqualTo(1.5f));
        }

        [Test]
        public void Screens_AreFullHd_ExceptOneNarrowAndOneWide()
        {
            CaptureCatalog catalog = CaptureCatalog.Parse(File.ReadAllText(CatalogPath()));
            float[] others = catalog.Screens.Where(screen => (screen.Width, screen.Height) != (1920, 1080))
                .Select(screen => (float)screen.Width / screen.Height).ToArray();

            Assert.That(others, Is.EqualTo(new[] { 4f / 3f, 64f / 27f }).Within(0.001f));
        }

        [TestCase("day", 12f)]
        [TestCase("night", 0f)]
        [TestCase("19:45", 19.75f)]
        public void Lighting_FixesTheHour(string lighting, float expected)
        {
            Assert.That(CaptureCatalog.TryGetHour(lighting, out float hour), Is.True);
            Assert.That(hour, Is.EqualTo(expected));
        }

        [TestCase("neutral")]
        [TestCase("24:00")]
        [TestCase("9:30")]
        public void Lighting_WithoutValidHour_HasNone(string lighting)
        {
            Assert.That(CaptureCatalog.TryGetHour(lighting, out _), Is.False);
        }

        [Test]
        public void Point_IsReadWithItsDefaultSize()
        {
            CapturePoint point = Parse(TimedView(Point)).Views[0].Points[0];

            Assert.That(point.Color, Is.EqualTo(new[] { 99.5f, 108f, 124f }));
            Assert.That(point.Radius, Is.EqualTo(3));
        }

        [TestCase("\"tolerance\":0.08", "\"tolerance\":0.1", "tolérance")]
        [TestCase("\"x\":31", "\"x\":40", "hors de l'image")]
        [TestCase("[99.5,108,124]", "[99.5,108]", "couleur")]
        [TestCase("[99.5,108,124]", "[99.5,108,256]", "couleur")]
        [TestCase("\"reason\":\"lune\"", "\"reason\":\"\"", "raison")]
        [TestCase("\"lighting\":\"19:45\"", "\"lighting\":\"night\"", "19:45")]
        [TestCase(Point, Point + "," + Point, "double")]
        public void InvalidPoint_IsRejectedWithItsCause(string valid, string invalid, string cause)
        {
            string view = TimedView(Point.Replace(valid, invalid));

            Assert.That(() => Parse(view), Throws.TypeOf<FormatException>().With.Message.Contains(cause));
        }

        [TestCase("  m_LightsUseLinearIntensity: 1\n", true)]
        [TestCase("  m_LightsUseLinearIntensity: 1\r\n  m_Other: 0\r\n", true)]
        [TestCase("  m_LightsUseLinearIntensity: 0\n  m_Other: 1\n", false)]
        [TestCase("", false)]
        public void LinearIntensity_IsReadFromTheProjectSettings(string settings, bool expected)
        {
            Assert.That(CaptureSession.UsesLinearIntensity(settings), Is.EqualTo(expected));
        }

        [TestCase("{\"id\":\"Pont A\",\"x\":30,\"row\":43,\"lightings\":[\"neutral\"]}", "identifiant")]
        [TestCase("{\"id\":\"a\",\"x\":30.01,\"row\":43,\"lightings\":[\"neutral\"]}", "hors pixel")]
        [TestCase("{\"id\":\"a\",\"x\":30,\"row\":43,\"lightings\":[\"day\"]}", "neutre")]
        [TestCase("{\"id\":\"a\",\"x\":30,\"row\":43,\"lightings\":[\"neutral\",\"dusk\"]}", "dusk")]
        [TestCase("{\"id\":\"a\",\"x\":30,\"row\":43,\"lightings\":[\"neutral\",\"night\"]}", "ciel")]
        [TestCase("{\"id\":\"a\",\"x\":30,\"row\":43,\"lightings\":[\"neutral\",\"19:45\"]}", "points")]
        [TestCase(OpenView + ",\"width\":20.02}", "taille")]
        [TestCase(OpenView + ",\"height\":0}", "taille")]
        [TestCase(OpenView + ",\"witnesses\":[{\"id\":\"w\",\"x\":40,\"row\":43}]}", "hors de l'image")]
        [TestCase(OpenView + ",\"zoom\":2}", "zoom")]
        [TestCase(ValidView + "," + ValidView, "double")]
        public void InvalidView_IsRejectedWithItsCause(string views, string cause)
        {
            Assert.That(() => Parse(views), Throws.TypeOf<FormatException>().With.Message.Contains(cause));
        }

        [TestCase("\"skies\":{\"25:00\":{\"lit\":[1,1,1],\"shade\":[0.5,0.5,0.5]}}", "heure")]
        [TestCase("\"skies\":{\"day\":{\"lit\":[1,1],\"shade\":[0.5,0.5]}}", "trois canaux")]
        [TestCase("\"skies\":{\"day\":{\"lit\":[0.4,1,1],\"shade\":[0.5,0.5,0.5]}}", "shade < lit")]
        [TestCase("\"screens\":[{\"id\":\"a\",\"x\":1,\"row\":1}]", "double")]
        [TestCase("\"screens\":[{\"id\":\"s\",\"x\":1,\"row\":1,\"lighting\":\"neutral\"}]", "heure")]
        [TestCase("\"screens\":[{\"id\":\"s\",\"x\":1,\"row\":1,\"width\":0}]", "taille")]
        public void InvalidSkyOrScreen_IsRejectedWithItsCause(string section, string cause)
        {
            Assert.That(() => Parse(ValidView, section), Throws.TypeOf<FormatException>().With.Message.Contains(cause));
        }

        [TestCase(null, "a,b-1,b-2", "s-1")]
        [TestCase("b-2, a", "a,b-2", "")]
        [TestCase("b-*", "b-1,b-2", "")]
        [TestCase("*-1", "b-1", "s-1")]
        [TestCase("s-*", "", "s-1")]
        public void Select_KeepsCatalogOrder_AndExpandsStars(string? filter, string views, string screens)
        {
            (string foundViews, string foundScreens) = Selected(filter);

            Assert.That((foundViews, foundScreens), Is.EqualTo((views, screens)));
        }

        [TestCase("c")]
        [TestCase("a,c-*")]
        [TestCase("b")]
        public void Select_RejectsWhatMatchesNothing(string filter)
        {
            Assert.That(() => Selected(filter), Throws.ArgumentException);
        }

        [Test]
        public void Report_SurvivesTheReloadBeforePlayMode()
        {
            var report = new CaptureReport("C:/sortie");
            report.Files.Add("a_neutral.png");
            report.Errors["b"] = "« cause »";
            report.Seconds["a"] = 1.25;
            report.Times["a_neutral.png"] = 12.345;

            CaptureReport read = CaptureReport.FromJson(report.ToJson());

            Assert.That(read.Folder, Is.EqualTo(report.Folder));
            Assert.That(read.Files, Is.EqualTo(report.Files));
            Assert.That(read.Errors, Is.EqualTo(report.Errors));
            Assert.That(read.Seconds, Is.EqualTo(report.Seconds));
            Assert.That(read.Times, Is.EqualTo(report.Times));
        }

        [Test]
        public void ReadOption_ReturnsFollowingArgument()
        {
            string[] arguments = { "Unity.exe", "-captureOutput", "C:/sortie", "-captureViews" };

            Assert.That(CaptureCommands.ReadOption(arguments, "-captureOutput"), Is.EqualTo("C:/sortie"));
            Assert.That(CaptureCommands.ReadOption(arguments, "-captureViews"), Is.Null);
        }

        // Hors Unity, Application n'existe pas, mais le chemin de ce fichier est alors absolu.
        private static string CatalogPath([CallerFilePath] string source = "")
        {
            string assets = Path.IsPathRooted(source)
                ? Path.Combine(Path.GetDirectoryName(source)!, "../../../..")
                : Application.dataPath;
            return Path.Combine(assets, CaptureCatalog.PathInAssets);
        }

        private static string TimedView(string points) =>
            OpenView.Replace("[\"neutral\"]", "[\"neutral\",\"19:45\"]") + ",\"points\":[" + points + "]}";

        private static (string Views, string Screens) Selected(string? filter)
        {
            CaptureCatalog catalog = Parse(
                string.Join(",", new[] { "a", "b-1", "b-2" }.Select(id => ValidView.Replace("\"a\"", $"\"{id}\""))),
                "\"screens\":[{\"id\":\"s-1\",\"x\":1,\"row\":1}]");
            var found = CaptureCommands.Select(catalog, filter);
            return (string.Join(",", found.Views.Select(v => v.Id)), string.Join(",", found.Screens.Select(s => s.Id)));
        }

        private static CaptureCatalog Parse(string views, string section = "\"screens\":[]") => CaptureCatalog.Parse(
            "{\"version\":1,\"scene\":\"s\"," + section + ",\"views\":[" + views + "]}");
    }
}
