// Les symboles d'une version de développement, à l'inverse de DebugRootFinalTests.
#undef UNITY_EDITOR
#define DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    /// <summary>
    /// F1 en version de développement. Son effet est vérifié par <see cref="DebugControlsTests"/>, et dans l'éditeur
    /// par GameStartTests (DBG-01, CHOIX-44).
    /// </summary>
    public sealed class DebugRootDevelopmentTests
    {
        /// <summary>Sans objet, un appel gardé par le compilateur lève une exception.</summary>
        [Test]
        public void DevelopmentVersion_KeepsEveryCall_SoF1IsRead()
        {
            DebugRoot absent = null!;

            Assert.Throws<NullReferenceException>(() => absent.Initialize(null!));
            Assert.Throws<NullReferenceException>(() => absent.Tick());
            Assert.Throws<NullReferenceException>(() => absent.Clear());
        }

        /// <summary>
        /// Le code qui lit F1 est compilé pour l'éditeur et les versions de développement, et nulle part ailleurs. Les
        /// tests tournent dans l'éditeur : seul le texte du code dit ce que contiennent les autres versions.
        /// </summary>
        [Test]
        public void F1_IsReadOnlyByCodeLeftOutOfTheFinalVersion()
        {
            string runtime = Path.GetFullPath(Path.Combine(SourceFolder(), "../../../Runtime"));
            string[] readers = Directory.GetFiles(runtime, "*.cs", SearchOption.AllDirectories)
                .Where(file => Path.GetFileName(Path.GetDirectoryName(file)) != "Input")
                .Where(file => Regex.IsMatch(File.ReadAllText(file), "DebugTogglePressed|DebugControls"))
                .ToArray();

            Assert.That(
                readers.Select(Path.GetFileName), Is.EquivalentTo(new[] { "DebugControls.cs", "DebugRoot.cs" }));
            foreach (string reader in readers)
            {
                IEnumerable<string> conditions =
                    File.ReadAllLines(reader).Where(line => line.StartsWith("#if")).Distinct();
                Assert.That(conditions, Is.EqualTo(new[] { "#if UNITY_EDITOR || DEVELOPMENT_BUILD" }), reader);
            }
        }

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
