using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Player
{
    /// <summary>Unity ignore sans rien dire une propriété absente du shader : un nom changé se verrait à peine.</summary>
    public sealed class ShaderPropertiesTests
    {
        [Test]
        public void EveryPropertyUsedByThePlayer_IsDeclaredByAShader()
        {
            string runtime = Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "..", "Runtime");
            string[] used = Read(Path.Combine(runtime, "Player"), "*.cs", @"PropertyToID\(""(\w+)""\)").ToArray();
            string[] declared = Read(
                Path.Combine(runtime, "Rendering", "Shaders"),
                "*.shader",
                @"(?m)^\s*(?:\[[^\]]*\]\s*)*(_\w+)\s*\(""").ToArray();

            Assert.That(used, Does.Contain("_HitFlash"));
            Assert.That(used.Except(declared), Is.Empty);
        }

        private static IEnumerable<string> Read(string folder, string files, string pattern) =>
            from file in Directory.GetFiles(folder, files)
            from Match match in Regex.Matches(File.ReadAllText(file), pattern)
            select match.Groups[1].Value;

        private static string ThisFile([CallerFilePath] string path = "") => path;
    }
}
