using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    /// <summary>
    /// BUG-27: the open quest board drew a second exclamation mark. The world draws the only one, so no screen may.
    /// </summary>
    public sealed class QuestBoardImageTests
    {
        [Test]
        public void NoScreen_DrawsTheExclamationMark()
        {
            string root = Path.GetFullPath(Path.Combine(SourceFolder(), "../../.."));
            string[] files = new[] { "Content/UI", "Runtime/UI" }
                .SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
                .ToArray();

            Assert.That(files.Select(Path.GetFileName), Has.None.Contains("exclamation").IgnoreCase);
            Assert.That(
                files.Where(file => file.EndsWith(".uxml") || file.EndsWith(".uss") || file.EndsWith(".cs"))
                    .Where(file => File.ReadAllText(file).ToLowerInvariant().Contains("exclamation")),
                Is.Empty);
        }

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
