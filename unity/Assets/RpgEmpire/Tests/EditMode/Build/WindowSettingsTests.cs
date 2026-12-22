using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Build
{
    /// <summary>SYS-01: title, borderless full screen at the desktop resolution, and vsync, read as text.</summary>
    public sealed class WindowSettingsTests
    {
        private static readonly string Project = Path.GetFullPath(Path.Combine(SourceFolder(), "../../../../.."));

        [TestCase("productName", "RPG Empire")]
        [TestCase("fullscreenMode", "1")]
        [TestCase("defaultIsNativeResolution", "1")]
        public void Project_OpensTheSameWindowAsTheOriginal(string setting, string expected)
        {
            Assert.That(ValuesOf("ProjectSettings/ProjectSettings.asset", setting), Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void VSync_IsOnAtEveryQualityLevel()
        {
            string[] counts = ValuesOf("ProjectSettings/QualitySettings.asset", "vSyncCount");

            Assert.That(counts, Is.Not.Empty);
            Assert.That(counts, Is.All.EqualTo("1"));
        }

        /// <summary>The build writes its own values over those of the project.</summary>
        [TestCase("string ProductName = \"RPG Empire\";")]
        [TestCase("PlayerSettings.productName = ProductName;")]
        [TestCase("PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;")]
        [TestCase("PlayerSettings.defaultIsNativeResolution = true;")]
        [TestCase("SetVSync(_ => 1);")]
        public void Build_KeepsTheSameWindow(string statement)
        {
            Assert.That(Read("Assets/RpgEmpire/Editor/Build/PlayerSettingsScope.cs"), Does.Contain(statement));
        }

        private static string[] ValuesOf(string file, string setting) =>
            Regex.Matches(Read(file), $@"^ +{setting}: (.*?)\r?$", RegexOptions.Multiline)
                .Cast<Match>()
                .Select(match => match.Groups[1].Value)
                .ToArray();

        private static string Read(string file) => File.ReadAllText(Path.Combine(Project, file));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
