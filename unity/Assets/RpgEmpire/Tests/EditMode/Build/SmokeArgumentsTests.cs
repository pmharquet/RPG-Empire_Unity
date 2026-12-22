using NUnit.Framework;
using RpgEmpire.Smoke;

namespace RpgEmpire.Tests.EditMode.Build
{
    public sealed class SmokeArgumentsTests
    {
        private const string Script = "-rpgSmokeScript";

        [Test]
        public void ScriptWithTestDirectory_IsAccepted()
        {
            Assert.That(Find("jeu.exe", Script, "etapes.txt", "-rpgSaveDir", "essai"), Is.EqualTo("etapes.txt"));
        }

        [Test]
        public void ScriptWithoutTestDirectory_IsRefused_ToProtectThePlayerSaves()
        {
            string[] arguments = { "jeu.exe", Script, "etapes.txt" };

            Assert.That(SmokeArguments.IsRequested(arguments, Script), Is.True);
            Assert.That(SmokeArguments.FindValue(arguments, Script), Is.Null);
        }

        [Test]
        public void MisspelledTestDirectory_IsRefused()
        {
            Assert.That(Find("jeu.exe", Script, "etapes.txt", "-rpgSaveDirectory", "essai"), Is.Null);
        }

        [Test]
        public void ScriptWithoutFile_IsRefused()
        {
            Assert.That(Find("jeu.exe", Script, "-rpgSaveDir", "essai"), Is.Null);
            Assert.That(Find("jeu.exe", "-rpgSaveDir", "essai", Script), Is.Null);
        }

        [Test]
        public void OtherSmokeArgument_DoesNotStartTheScript()
        {
            Assert.That(SmokeArguments.IsRequested(new[] { "jeu.exe", "-rpgSmoke", "images" }, Script), Is.False);
        }

        private static string? Find(params string[] arguments) => SmokeArguments.FindValue(arguments, Script);
    }
}
