using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>
    /// Réglages dont dépendent les couleurs. On lit les fichiers et non l'API : URP force ces valeurs en mémoire à
    /// chaque rendu normal, ce qui cacherait un mauvais réglage. Une image demandée par SubmitRenderRequest, elle,
    /// part des fichiers : le soleil y serait lu en gamma et un blanc sortirait à 239.
    /// </summary>
    public sealed class ColorSettingsTests
    {
        [TestCase("GraphicsSettings.asset", "m_LightsUseLinearIntensity: 1")]
        [TestCase("GraphicsSettings.asset", "m_LightsUseColorTemperature: 1")]
        [TestCase("ProjectSettings.asset", "m_ActiveColorSpace: 1")]
        public void Setting_IsSavedInProject(string file, string expected)
        {
            string settings = File.ReadAllText(Path.Combine(ProjectFolder(), "ProjectSettings", file));

            Assert.That(settings, Does.Match($@"(?m)^\s*{expected}\r?$"));
        }

        // Ce fichier est dans Assets/RpgEmpire/Tests/EditMode/World ; son chemin est relatif au projet dans l'éditeur.
        private static string ProjectFolder([CallerFilePath] string path = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "..", "..", ".."));
    }
}
