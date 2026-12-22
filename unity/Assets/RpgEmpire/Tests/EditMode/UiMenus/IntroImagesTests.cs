using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    /// <summary>
    /// BUG-29: the original loaded the 152 images of its intro, about 700 MB, once more when the game started. It also
    /// loaded the logo at every frame of the menu, and two fonts at every frame of the pause.
    /// </summary>
    public sealed class IntroImagesTests
    {
        private const int BytesPerPixel = 4;

        private static readonly string Content = Path.GetFullPath(Path.Combine(SourceFolder(), "../../../Content"));
        private static readonly string Code = Path.GetFullPath(Path.Combine(SourceFolder(), "../../../Runtime"));

        [Test]
        public void Intro_IsOneVideo()
        {
            Assert.That(Files("*.mp4").Select(Path.GetFileName), Is.EqualTo(new[] { "intro.mp4" }));
        }

        [Test]
        public void MenuImages_AreFarLighterThanTheOriginalIntro()
        {
            long bytes = Files("*.png").Where(file => file.Contains("Menus")).Sum(UncompressedSize);

            Assert.That(bytes, Is.InRange(1, 70_000_000));
        }

        /// <summary>
        /// The styles load each file once, with the screens. The game itself never loads an image or a font.
        /// </summary>
        [Test]
        public void LogoAndPauseFont_AreLoadedByTheStyles_NeverByTheCode()
        {
            Assert.That(Style("Menus/Menus.uss"), Does.Contain("background-image: url(\"logo-rpg-empire.png\");"));
            Assert.That(
                Style("Common/Variables.uss"), Does.Contain("--rpg-font-title: url(\"Fonts/SinisterRegular.ttf\");"));

            const string loading = @"new ([\w.]+\.)?(Texture2D|Font)\b|Resources\.Load|LoadImage\(|WebRequest"
                + @"|CreateFontAsset|CreateDynamicFont";
            IEnumerable<string> loaders = Directory.EnumerateFiles(Code, "*.cs", SearchOption.AllDirectories)
                .Where(file => Regex.IsMatch(File.ReadAllText(file), loading));
            Assert.That(loaders, Is.Empty);
        }

        private static string Style(string file) => File.ReadAllText(Path.Combine(Content, "UI", file));

        private static IEnumerable<string> Files(string pattern) =>
            Directory.EnumerateFiles(Path.Combine(Content, "UI"), pattern, SearchOption.AllDirectories);

        /// <summary>Width and height are the 32-bit big-endian numbers at byte 16 of a PNG.</summary>
        private static long UncompressedSize(string file)
        {
            byte[] header = new byte[24];
            using FileStream stream = File.OpenRead(file);
            Assert.That(stream.Read(header, 0, header.Length), Is.EqualTo(header.Length), file);
            return (long)Number(header, 16) * Number(header, 20) * BytesPerPixel;
        }

        private static int Number(byte[] bytes, int start) =>
            (bytes[start] << 24) | (bytes[start + 1] << 16) | (bytes[start + 2] << 8) | bytes[start + 3];

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
