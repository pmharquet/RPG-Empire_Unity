using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Input
{
    /// <summary>BUG-37 : Alt+Tab reculait d'une image dans le diaporama, car Alt gauche agit dès l'appui.</summary>
    public sealed class AltKeyTests
    {
        private JToken[] _bindings = null!;

        [OneTimeSetUp]
        public void Load()
        {
            string path = Path.Combine(SourceFolder(), "../../../Runtime/Input/RpgEmpire.inputactions");
            _bindings = JObject.Parse(File.ReadAllText(path))["maps"]!.SelectMany(map => map["bindings"]!).ToArray();
        }

        [Test]
        public void AucuneAction_NEstSurAlt()
        {
            Assert.That(_bindings.Select(binding => ((string)binding["path"]!).ToLowerInvariant()),
                Has.None.Match(@"/(left|right)?alt\b"));
        }

        [Test]
        public void ImagePrecedente_EstSurRetourArriere()
        {
            string[] keys = _bindings
                .Where(binding => (string)binding["action"]! == "ImagePrecedente")
                .Select(binding => (string)binding["path"]!)
                .Where(path => path.StartsWith("<Keyboard>"))
                .ToArray();

            Assert.That(keys, Is.EqualTo(new[] { "<Keyboard>/backspace" }));
        }

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
