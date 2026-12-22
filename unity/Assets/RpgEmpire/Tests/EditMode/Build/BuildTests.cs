using System;
using NUnit.Framework;
using RpgEmpire.Editor.Build;

namespace RpgEmpire.Tests.EditMode.Build
{
    public sealed class BuildTests
    {
        [Test]
        public void Arguments_DefaultWhenAbsent()
        {
            BuildArguments arguments = BuildArguments.Parse(new[] { "Unity.exe", "-batchmode" });

            Assert.AreEqual(BuildArguments.DefaultOutput, arguments.Output);
            Assert.AreEqual(BuildArguments.DefaultVersion, arguments.Version);
        }

        [Test]
        public void Arguments_AreReadAmongUnityOnes()
        {
            BuildArguments arguments = BuildArguments.Parse(new[]
            {
                "Unity.exe", "-rpgVersion", "1.2.0", "-batchmode", "-rpgOutput", "D:/sortie/RPG Empire.exe"
            });

            Assert.AreEqual("1.2.0", arguments.Version);
            Assert.AreEqual("D:/sortie/RPG Empire.exe", arguments.Output);
        }

        [TestCase("-rpgVersion")]
        [TestCase("-rpgVersion", "-batchmode")]
        public void Arguments_RejectMissingValue(params string[] arguments)
        {
            Assert.Throws<ArgumentException>(() => BuildArguments.Parse(arguments));
        }

        [Test]
        public void Il2Cpp_IsUsedOnlyWhenItsPlayerIsInstalled()
        {
            Assert.IsFalse(BuildChoices.HasIl2Cpp(new[] { "mono", "win64_player_nondevelopment_mono" }));
            Assert.IsFalse(BuildChoices.HasIl2Cpp(new[] { "win_arm64_player_nondevelopment_il2cpp" }));
            Assert.IsTrue(BuildChoices.HasIl2Cpp(new[] { "win64_player_nondevelopment_il2cpp" }));
        }

        [TestCase(1024, 128)]
        [TestCase(128, 128)]
        [TestCase(48, 64)]
        [TestCase(16, 16)]
        public void Icon_IsTheSmallestLargeEnough(int requested, int expected)
        {
            Assert.AreEqual(expected, BuildChoices.PickIconSize(new[] { 16, 32, 64, 128 }, requested));
        }

        [TestCase("D:/jeu/unity/Builds/Windows", true)]
        [TestCase("d:/JEU/unity/builds", true)]
        [TestCase("D:/ailleurs", true)]
        [TestCase("D:/jeu-publie", true)]
        [TestCase("D:/jeu", false)]
        [TestCase("D:/jeu/docs", false)]
        [TestCase("D:/jeu/unity", false)]
        [TestCase("D:/jeu/unity/Assets", false)]
        [TestCase("D:/jeu/unity/Builds/../Assets", false)]
        [TestCase("D:/jeu/unity/BuildsAnciens", false)]
        public void Output_IsNeverIgnoredAmongSources(string output, bool expected)
        {
            Assert.AreEqual(expected, BuildChoices.CanIgnoreOutput("D:/jeu/unity", output));
        }
    }
}
